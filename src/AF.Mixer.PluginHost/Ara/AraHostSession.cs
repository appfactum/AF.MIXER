using System.IO.MemoryMappedFiles;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using AF.Mixer.PluginHost.Vst3;
using AF.Mixer.PluginInterop;

namespace AF.Mixer.PluginHost.Ara;

/// <summary>Angaben zum Öffnen einer ARA-Sitzung.</summary>
internal sealed record AraOpenRequest(
    string ClassId,
    string AudioPath,
    long Frames,
    double SampleRate,
    string Name,
    string PersistentKey,
    double Tempo,
    int TimeSignatureNumerator,
    int TimeSignatureDenominator,
    byte[] Archive,
    double LiveSampleRate,
    int LiveFrames);

/// <summary>
/// Eine ARA-Sitzung im Plugin-Prozess: ein Dokument mit genau einer Aufnahme (Audioquelle), ihrer Bearbeitung
/// (Audio-Modifikation) und einem Wiedergabe-Bereich über die ganze Aufnahme. Das Plugin liest die Aufnahme über
/// Rückrufe aus einer Datei mit rohen Abtastwerten (float, Kanal für Kanal), zeigt seinen Editor und rechnet auf
/// Anforderung das Ergebnis der Bearbeitung in eine Datei gleichen Aufbaus. Der Stand der Bearbeitung lässt sich als
/// Archiv holen und beim nächsten Öffnen wieder einsetzen.
/// Zwei Instanzen des Plugins teilen sich das Dokument: Die eine trägt den Editor und läuft in Echtzeit mit der
/// Wiedergabe von AF.MIXER mit (Abspielposition im Editor, Anspielen von Noten); an ihr hängt kein Wiedergabe-Bereich,
/// sie gibt also nur das aus, was der Editor hören lässt. Die andere rechnet – nicht in Echtzeit – das Ergebnis.
/// Ein Prozess führt höchstens eine Sitzung – die Rückrufe des Plugins landen deshalb bei <see cref="s_current"/>.
/// </summary>
internal sealed unsafe class AraHostSession : IDisposable
{
    private const int RenderBlock = 1024;

    private static AraHostSession? s_current;
    private static void* s_assertFunction;

    private readonly IntPtr _mainFactory;
    private readonly byte* _factory;
    private readonly MemoryMappedFile _audioFile;
    private readonly MemoryMappedViewAccessor _audioView;
    private readonly float* _samples;
    private readonly long _frames;
    private readonly double _sampleRate;
    private readonly double _tempo;
    private readonly byte[] _restoreArchive;
    private readonly MemoryStream _storeArchive = new();
    private readonly byte* _archiveId;
    private readonly AraContentTempoEntry* _tempoEntries;
    private readonly AraContentBarSignature* _barSignature;
    private readonly List<IntPtr> _nativeBlocks = [];
    private readonly IntPtr _controllerRef;
    private readonly byte* _controllerInterface;
    private readonly nuint _controllerInterfaceSize;
    private IntPtr _musicalContext;
    private IntPtr _regionSequence;
    private IntPtr _audioSource;
    private IntPtr _audioModification;
    private IntPtr _playbackRegion;
    private readonly AraPlugInExtensionInstance* _extension;
    private readonly Vst3HostedPlugin _renderPlugin;
    private Thread? _renderThread;
    private volatile bool _cancelRender;
    private volatile bool _isChanged;
    private long _lastChangeTicks;
    private long _lastModelUpdateTicks;
    private bool _isInitialized;

    /// <summary>Öffnet die Sitzung: ARA starten, Dokument anlegen (oder aus dem Archiv wiederherstellen), Instanz binden.</summary>
    public AraHostSession(Vst3Module module, AraOpenRequest request, HostThreads threads)
    {
        if (s_current is not null)
        {
            throw new InvalidOperationException("ARA session already open in this process.");
        }

        _mainFactory = module.AcquireAraFactory(request.ClassId, out IntPtr factory);
        _factory = (byte*)factory;
        AraFactoryInfo info = AraFactoryInfo.Read(factory) ?? throw new InvalidDataException("Plug-in offers no usable ARA factory.");
        if (info.HighestGeneration < AraConstants.Generation20Final || info.LowestGeneration > AraConstants.Generation20Final)
        {
            Com.Release(_mainFactory);
            throw new InvalidDataException("Plug-in does not support ARA 2.0 (generations " + info.LowestGeneration + "–" + info.HighestGeneration + ").");
        }

        _frames = request.Frames;
        _sampleRate = request.SampleRate;
        _tempo = request.Tempo > 0 ? request.Tempo : 120.0;
        _restoreArchive = request.Archive;
        _archiveId = Text(info.DocumentArchiveId);
        _audioFile = MemoryMappedFile.CreateFromFile(request.AudioPath, FileMode.Open, null, 0, MemoryMappedFileAccess.Read);
        _audioView = _audioFile.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
        byte* mapped = null;
        _audioView.SafeMemoryMappedViewHandle.AcquirePointer(ref mapped);
        _samples = (float*)(mapped + _audioView.PointerOffset);
        if ((long)_audioView.SafeMemoryMappedViewHandle.ByteLength < _frames * 2 * sizeof(float))
        {
            throw new InvalidDataException("Audio data for ARA is shorter than announced.");
        }

        // Tempo und Taktart des Projekts (für Raster und Taktlineal des Plugins).
        _tempoEntries = (AraContentTempoEntry*)Allocate(2 * sizeof(AraContentTempoEntry));
        _tempoEntries[0] = new AraContentTempoEntry { TimePosition = 0.0, QuarterPosition = 0.0 };
        _tempoEntries[1] = new AraContentTempoEntry { TimePosition = 600.0, QuarterPosition = 600.0 * _tempo / 60.0 };
        _barSignature = (AraContentBarSignature*)Allocate(sizeof(AraContentBarSignature));
        *_barSignature = new AraContentBarSignature { Numerator = Math.Max(1, request.TimeSignatureNumerator), Denominator = Math.Max(1, request.TimeSignatureDenominator), Position = 0.0 };

        s_current = this;

        // 1. ARA starten.
        s_assertFunction = (delegate* unmanaged[Cdecl]<int, void*, byte*, void>)&OnAssert;
        void** assertAddress = (void**)Allocate(sizeof(void*));
        *assertAddress = s_assertFunction;
        AraInterfaceConfiguration* configuration = (AraInterfaceConfiguration*)Allocate(sizeof(AraInterfaceConfiguration));
        configuration->StructSize = (nuint)sizeof(AraInterfaceConfiguration);
        configuration->DesiredApiGeneration = AraConstants.Generation20Final;
        configuration->AssertFunctionAddress = assertAddress;
        ((delegate* unmanaged[Cdecl]<AraInterfaceConfiguration*, void>)(*(void**)(_factory + 24)))(configuration);
        _isInitialized = true;

        // 2. Dokument mit den Rückrufen des Hosts.
        AraDocumentControllerHostInstance* host = (AraDocumentControllerHostInstance*)Allocate(sizeof(AraDocumentControllerHostInstance));
        host->StructSize = (nuint)sizeof(AraDocumentControllerHostInstance);
        host->AudioAccessControllerHostRef = 1;
        host->AudioAccessControllerInterface = Table(
            (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int, IntPtr>)&CreateAudioReader,
            (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, long, long, void**, int>)&ReadAudioSamples,
            (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, void>)&DestroyAudioReader);
        host->ArchivingControllerHostRef = 1;
        host->ArchivingControllerInterface = Table(
            (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, nuint>)&GetArchiveSize,
            (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, nuint, nuint, byte*, int>)&ReadBytesFromArchive,
            (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, nuint, nuint, byte*, int>)&WriteBytesToArchive,
            (delegate* unmanaged[Cdecl]<IntPtr, float, void>)&IgnoreProgress,
            (delegate* unmanaged[Cdecl]<IntPtr, float, void>)&IgnoreProgress,
            (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, byte*>)&GetDocumentArchiveId);
        host->ContentAccessControllerHostRef = 1;
        host->ContentAccessControllerInterface = Table(
            (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int, int>)&IsMusicalContextContentAvailable,
            (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int, int>)&GetMusicalContextContentGrade,
            (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int, void*, IntPtr>)&CreateMusicalContextContentReader,
            (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int, int>)&NoAudioSourceContent,
            (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int, int>)&NoAudioSourceContent,
            (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int, void*, IntPtr>)&NoAudioSourceContentReader,
            (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int>)&GetContentReaderEventCount,
            (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int, void*>)&GetContentReaderDataForEvent,
            (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, void>)&DestroyContentReader);
        host->ModelUpdateControllerHostRef = 1;
        host->ModelUpdateControllerInterface = Table(
            (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int, float, void>)&OnAnalysisProgress,
            (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, void*, int, void>)&OnSourceContentChanged,
            (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, void*, int, void>)&OnSignalContentChanged,
            (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, void*, int, void>)&OnSignalContentChanged,
            (delegate* unmanaged[Cdecl]<IntPtr, void>)&OnDocumentDataChanged);
        host->PlaybackControllerHostRef = 1;
        host->PlaybackControllerInterface = Table(
            (delegate* unmanaged[Cdecl]<IntPtr, void>)&OnRequestStart,
            (delegate* unmanaged[Cdecl]<IntPtr, void>)&OnRequestStop,
            (delegate* unmanaged[Cdecl]<IntPtr, double, void>)&OnRequestPosition,
            (delegate* unmanaged[Cdecl]<IntPtr, double, double, void>)&OnRequestCycleRange,
            (delegate* unmanaged[Cdecl]<IntPtr, int, void>)&OnRequestEnableCycle);

        byte* name = Text(request.Name);
        AraDocumentProperties* documentProperties = (AraDocumentProperties*)Allocate(sizeof(AraDocumentProperties));
        documentProperties->StructSize = (nuint)sizeof(AraDocumentProperties);
        documentProperties->Name = name;
        AraDocumentControllerInstance* controller =
            ((delegate* unmanaged[Cdecl]<AraDocumentControllerHostInstance*, AraDocumentProperties*, AraDocumentControllerInstance*>)(*(void**)(_factory + 72)))(host, documentProperties);
        if (controller == null || controller->DocumentControllerInterface == null)
        {
            throw new InvalidDataException("Plug-in did not create an ARA document controller.");
        }

        _controllerRef = controller->DocumentControllerRef;
        _controllerInterface = controller->DocumentControllerInterface;
        _controllerInterfaceSize = *(nuint*)_controllerInterface;
        if (!Has(AraConstants.StoreObjectsToArchive))
        {
            throw new InvalidDataException("Plug-in's ARA document controller is older than ARA 2.0.");
        }

        // 3. Inhalt: Takt-Zusammenhang, Spur, Aufnahme, Bearbeitung, Wiedergabe-Bereich – alles in einem Änderungsblock.
        double duration = _frames / _sampleRate;
        Call(AraConstants.BeginEditing);
        AraMusicalContextProperties context = new() { StructSize = (nuint)sizeof(AraMusicalContextProperties), Name = name };
        _musicalContext = ((delegate* unmanaged[Cdecl]<IntPtr, IntPtr, AraMusicalContextProperties*, IntPtr>)Function(AraConstants.CreateMusicalContext))(_controllerRef, 1, &context);
        AraRegionSequenceProperties sequence = new() { StructSize = (nuint)sizeof(AraRegionSequenceProperties), Name = name, MusicalContextRef = _musicalContext };
        _regionSequence = ((delegate* unmanaged[Cdecl]<IntPtr, IntPtr, AraRegionSequenceProperties*, IntPtr>)Function(AraConstants.CreateRegionSequence))(_controllerRef, 1, &sequence);
        AraAudioSourceProperties source = new()
        {
            StructSize = (nuint)sizeof(AraAudioSourceProperties),
            Name = name,
            PersistentId = Text("afmixer.source." + request.PersistentKey),
            SampleCount = _frames,
            SampleRate = _sampleRate,
            ChannelCount = 2,
        };
        _audioSource = ((delegate* unmanaged[Cdecl]<IntPtr, IntPtr, AraAudioSourceProperties*, IntPtr>)Function(AraConstants.CreateAudioSource))(_controllerRef, 1, &source);
        AraAudioModificationProperties modification = new()
        {
            StructSize = (nuint)sizeof(AraAudioModificationProperties),
            Name = name,
            PersistentId = Text("afmixer.modification." + request.PersistentKey),
        };
        _audioModification = ((delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, AraAudioModificationProperties*, IntPtr>)Function(AraConstants.CreateAudioModification))(_controllerRef, _audioSource, 1, &modification);
        AraPlaybackRegionProperties region = new()
        {
            StructSize = (nuint)sizeof(AraPlaybackRegionProperties),
            TransformationFlags = 0,
            StartInModificationTime = 0.0,
            DurationInModificationTime = duration,
            StartInPlaybackTime = 0.0,
            DurationInPlaybackTime = duration,
            RegionSequenceRef = _regionSequence,
            Name = name,
        };
        _playbackRegion = ((delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, AraPlaybackRegionProperties*, IntPtr>)Function(AraConstants.CreatePlaybackRegion))(_controllerRef, _audioModification, 1, &region);
        bool isRestored = true;
        if (_restoreArchive.Length > 0)
        {
            // Stand der letzten Sitzung einsetzen (Filter NULL = alles).
            isRestored = ((delegate* unmanaged[Cdecl]<IntPtr, IntPtr, void*, int>)Function(AraConstants.RestoreObjectsFromArchive))(_controllerRef, 1, null) != 0;
        }

        Call(AraConstants.EndEditing);
        IsArchiveRestored = isRestored;
        ((delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int, void>)Function(AraConstants.EnableAudioSourceSamplesAccess))(_controllerRef, _audioSource, 1);

        // 4. Instanzen erzeugen und an das Dokument binden – jeweils vor dem Aktivieren.
        const int Roles = AraConstants.RolePlaybackRenderer | AraConstants.RoleEditorRenderer | AraConstants.RoleEditorView;
        if (request.LiveFrames <= 0 || request.LiveSampleRate <= 0)
        {
            // Ohne Mitlaufen in Echtzeit: eine einzige Instanz in allen Rollen, die nur auf Anforderung – nicht in
            // Echtzeit – das Ergebnis rechnet.
            Vst3HostedPlugin single = (Vst3HostedPlugin)module.CreateInstance(request.ClassId, threads);
            Plugin = single;
            _renderPlugin = single;
            _extension = (AraPlugInExtensionInstance*)single.BindToAra(_controllerRef, Roles, Roles);
            if (_extension == null)
            {
                throw new InvalidDataException("Plug-in instance could not be bound to the ARA document.");
            }

            if (_extension->PlaybackRendererInterface != null)
            {
                ((delegate* unmanaged[Cdecl]<IntPtr, IntPtr, void>)(*(void**)(_extension->PlaybackRendererInterface + 8)))(_extension->PlaybackRendererRef, _playbackRegion);
            }

            single.IsOfflineProcessing = true;
            single.Activate(_sampleRate, RenderBlock);
            return;
        }

        // a) Editor-Instanz, in Echtzeit: alle Rollen, aber ohne Wiedergabe-Bereich – sie bekommt die Abspielposition
        //    und gibt nur aus, was der Editor hören lässt (Anspielen von Noten).
        Vst3HostedPlugin plugin = (Vst3HostedPlugin)module.CreateInstance(request.ClassId, threads);
        Plugin = plugin;
        _extension = (AraPlugInExtensionInstance*)plugin.BindToAra(_controllerRef, Roles, Roles);
        if (_extension == null)
        {
            throw new InvalidDataException("Plug-in instance could not be bound to the ARA document.");
        }

        if (_extension->EditorRendererInterface != null)
        {
            // addPlaybackRegion: erste Funktion nach structSize.
            ((delegate* unmanaged[Cdecl]<IntPtr, IntPtr, void>)(*(void**)(_extension->EditorRendererInterface + 8)))(_extension->EditorRendererRef, _playbackRegion);
        }

        plugin.Activate(request.LiveSampleRate > 0 ? request.LiveSampleRate : _sampleRate, request.LiveFrames > 0 ? request.LiveFrames : RenderBlock);

        // b) Rechen-Instanz, nicht in Echtzeit: nur die Rolle Wiedergabe, mit dem Wiedergabe-Bereich. Sie darf beim
        //    Rechnen warten, bis sie die Aufnahme gelesen hat. Eigene Thread-Kennungen (sie rechnet in einem eigenen Thread).
        _renderPlugin = (Vst3HostedPlugin)module.CreateInstance(request.ClassId, new HostThreads { MainThreadId = threads.MainThreadId });
        AraPlugInExtensionInstance* renderExtension = (AraPlugInExtensionInstance*)_renderPlugin.BindToAra(_controllerRef, Roles, AraConstants.RolePlaybackRenderer);
        if (renderExtension == null || renderExtension->PlaybackRendererInterface == null)
        {
            throw new InvalidDataException("Plug-in instance for rendering could not be bound to the ARA document.");
        }

        ((delegate* unmanaged[Cdecl]<IntPtr, IntPtr, void>)(*(void**)(renderExtension->PlaybackRendererInterface + 8)))(renderExtension->PlaybackRendererRef, _playbackRegion);
        _renderPlugin.IsOfflineProcessing = true;
        _renderPlugin.Activate(_sampleRate, RenderBlock);
    }

    /// <summary>Die Plugin-Instanz mit dem Editor (läuft in Echtzeit mit).</summary>
    public HostedPlugin Plugin { get; }

    /// <summary>False, wenn das Plugin das mitgegebene Archiv nicht lesen konnte.</summary>
    public bool IsArchiveRestored { get; }

    /// <summary>Meldung: Der Klang hat sich geändert (nach einer kurzen Ruhezeit).</summary>
    public event Action? Changed;

    /// <summary>Meldung: Fortschritt der Analyse (0 = begonnen, 1 = läuft, 2 = fertig; Wert 0 … 1).</summary>
    public event Action<int, float>? AnalysisProgress;

    /// <summary>Meldung: Das Plugin bittet um Start, Stopp oder eine Abspielposition („start“, „stop“, „position“ + Sekunden).</summary>
    public event Action<string, double>? TransportRequested;

    /// <summary>Meldung fürs Protokoll.</summary>
    public event Action<string>? Logged;

    /// <summary>True, solange gerechnet wird.</summary>
    public bool IsRendering => _renderThread is { IsAlive: true };

    /// <summary>Regelmäßig im Hauptthread: Meldungen des Plugins abholen und Änderungen weitergeben.</summary>
    public void Idle()
    {
        // Die Rechen-Instanz bekommt ihre Hauptthread-Zeit hier (vorgemerkte Neustarts) – nicht mitten im Rechnen.
        if (!IsRendering && !ReferenceEquals(_renderPlugin, Plugin))
        {
            _renderPlugin.Idle();
        }

        long now = Environment.TickCount64;
        if (now - _lastModelUpdateTicks >= 50)
        {
            _lastModelUpdateTicks = now;
            Call(AraConstants.NotifyModelUpdates);
        }

        // Erst melden, wenn 400 ms lang nichts Neues kam (beim Ziehen einer Note kommen viele Meldungen).
        if (_isChanged && now - Volatile.Read(ref _lastChangeTicks) >= 400)
        {
            _isChanged = false;
            Changed?.Invoke();
        }
    }

    /// <summary>Zeigt dem Editor des Plugins, welcher Bereich gemeint ist (nach dem Öffnen des Editors).</summary>
    public void SelectRegionInEditor()
    {
        if (_extension == null || _extension->EditorViewInterface == null)
        {
            return;
        }

        IntPtr region = _playbackRegion;
        AraViewSelection selection = new() { StructSize = (nuint)sizeof(AraViewSelection), PlaybackRegionRefsCount = 1, PlaybackRegionRefs = &region };
        ((delegate* unmanaged[Cdecl]<IntPtr, AraViewSelection*, void>)(*(void**)(_extension->EditorViewInterface + 8)))(_extension->EditorViewRef, &selection);
    }

    /// <summary>Holt den Stand der Bearbeitung als Archiv.</summary>
    public byte[] Store(out string archiveId)
    {
        archiveId = NativeText.FromUtf8(_archiveId);
        _storeArchive.SetLength(0);
        bool isStored = ((delegate* unmanaged[Cdecl]<IntPtr, IntPtr, void*, int>)Function(AraConstants.StoreObjectsToArchive))(_controllerRef, 1, null) != 0;
        if (!isStored)
        {
            throw new InvalidDataException("Plug-in could not store its ARA state.");
        }

        return _storeArchive.ToArray();
    }

    /// <summary>
    /// Rechnet das Ergebnis der Bearbeitung über die ganze Aufnahme in eine Datei (float, erst alle Werte links, dann
    /// rechts) – in einem eigenen Thread; <paramref name="done"/> meldet Erfolg oder den Fehler.
    /// </summary>
    public void Render(string outputPath, Action<bool, string> done)
    {
        if (IsRendering)
        {
            done(false, "render already running");
            return;
        }

        _cancelRender = false;
        _renderThread = new Thread(() =>
        {
            try
            {
                // Kurz warten, bis ein gerade laufender Echtzeit-Block der Editor-Instanz fertig ist.
                Thread.Sleep(30);
                long started = Environment.TickCount64;
                Logged?.Invoke("ARA render: start, " + _frames + " frames");
                RenderCore(outputPath);
                Logged?.Invoke("ARA render: done after " + (Environment.TickCount64 - started) + " ms");
                done(!_cancelRender, _cancelRender ? "cancelled" : string.Empty);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                done(false, exception.Message);
            }
        })
        { IsBackground = true, Name = "AF.MIXER ARA render" };
        _renderThread.Start();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _cancelRender = true;
        _renderThread?.Join(3_000);
        if (!ReferenceEquals(_renderPlugin, Plugin))
        {
            _renderPlugin?.Dispose();
        }

        Plugin?.Dispose();
        if (_controllerInterface != null)
        {
            if (_audioSource != IntPtr.Zero)
            {
                ((delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int, void>)Function(AraConstants.EnableAudioSourceSamplesAccess))(_controllerRef, _audioSource, 0);
            }

            Call(AraConstants.BeginEditing);
            Destroy(AraConstants.DestroyPlaybackRegion, ref _playbackRegion);
            Destroy(AraConstants.DestroyAudioModification, ref _audioModification);
            Destroy(AraConstants.DestroyAudioSource, ref _audioSource);
            Destroy(AraConstants.DestroyRegionSequence, ref _regionSequence);
            Destroy(AraConstants.DestroyMusicalContext, ref _musicalContext);
            Call(AraConstants.EndEditing);
            Call(AraConstants.DestroyDocumentController);
        }

        if (_isInitialized)
        {
            // uninitializeARA
            ((delegate* unmanaged[Cdecl]<void>)(*(void**)(_factory + 32)))();
            _isInitialized = false;
        }

        Com.Release(_mainFactory);
        if (ReferenceEquals(s_current, this))
        {
            s_current = null;
        }

        _audioView.SafeMemoryMappedViewHandle.ReleasePointer();
        _audioView.Dispose();
        _audioFile.Dispose();
        _storeArchive.Dispose();
        foreach (IntPtr block in _nativeBlocks)
        {
            NativeMemory.Free((void*)block);
        }

        _nativeBlocks.Clear();
    }

    private void RenderCore(string outputPath)
    {
        float[] left = new float[_frames];
        float[] right = new float[_frames];
        float* silence = (float*)NativeMemory.AllocZeroed(RenderBlock * sizeof(float));
        float* outputLeft = (float*)NativeMemory.AllocZeroed(RenderBlock * sizeof(float));
        float* outputRight = (float*)NativeMemory.AllocZeroed(RenderBlock * sizeof(float));
        try
        {
            // Meldet das Plugin eine Verzögerung, kommt das Ergebnis um so viele Abtastwerte später: Diese
            // Vorlaufzeit wird mitgerechnet und am Anfang verworfen, damit das Ergebnis genau auf der Aufnahme liegt.
            int latency = Math.Clamp(_renderPlugin.Description.LatencySamples, 0, 1 << 20);
            long total = _frames + latency;
            for (long position = 0; position < total && !_cancelRender; position += RenderBlock)
            {
                int frames = (int)Math.Min(RenderBlock, total - position);
                ProcessRequest request = new()
                {
                    Frames = frames,
                    InputLeft = silence,
                    InputRight = silence,
                    OutputLeft = outputLeft,
                    OutputRight = outputRight,
                    Transport = new PluginTransport(_tempo, position / _sampleRate * _tempo / 60.0, position, true, _barSignature->Numerator, _barSignature->Denominator),
                };
                if (!_renderPlugin.TryProcess(ref request))
                {
                    throw new InvalidOperationException("plug-in is not processing");
                }

                for (int index = 0; index < frames; index++)
                {
                    long target = position + index - latency;
                    if (target >= 0 && target < _frames)
                    {
                        left[target] = outputLeft[index];
                        right[target] = outputRight[index];
                    }
                }
            }
        }
        finally
        {
            NativeMemory.Free(silence);
            NativeMemory.Free(outputLeft);
            NativeMemory.Free(outputRight);
        }

        if (_cancelRender)
        {
            return;
        }

        using FileStream stream = new(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);
        stream.Write(MemoryMarshal.AsBytes(left.AsSpan()));
        stream.Write(MemoryMarshal.AsBytes(right.AsSpan()));
    }

    private bool Has(int slot) => _controllerInterfaceSize >= (nuint)(8 + (8 * (slot + 1)));

    private void* Function(int slot)
        => Has(slot) ? *(void**)(_controllerInterface + 8 + (8 * slot)) : throw new InvalidDataException("ARA function " + slot + " is missing.");

    private void Call(int slot)
    {
        if (_controllerInterface != null && Has(slot))
        {
            ((delegate* unmanaged[Cdecl]<IntPtr, void>)Function(slot))(_controllerRef);
        }
    }

    private void Destroy(int slot, ref IntPtr reference)
    {
        if (reference != IntPtr.Zero && Has(slot))
        {
            ((delegate* unmanaged[Cdecl]<IntPtr, IntPtr, void>)Function(slot))(_controllerRef, reference);
        }

        reference = IntPtr.Zero;
    }

    private void* Allocate(int bytes)
    {
        void* block = NativeMemory.AllocZeroed((nuint)bytes);
        _nativeBlocks.Add((IntPtr)block);
        return block;
    }

    private byte* Text(string text)
    {
        byte* pointer = NativeText.Permanent(text);
        _nativeBlocks.Add((IntPtr)pointer);
        return pointer;
    }

    // Tabelle einer Host-Schnittstelle: structSize, dann die Funktionen.
    private void* Table(params void*[] functions)
    {
        nuint* table = (nuint*)Allocate((functions.Length + 1) * sizeof(nuint));
        table[0] = (nuint)((functions.Length + 1) * sizeof(nuint));
        for (int index = 0; index < functions.Length; index++)
        {
            table[index + 1] = (nuint)functions[index];
        }

        return table;
    }

    private void MarkChanged()
    {
        Volatile.Write(ref _lastChangeTicks, Environment.TickCount64);
        _isChanged = true;
    }

    // ---- Rückrufe des Plugins -------------------------------------------------------------------------------

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnAssert(int category, void* problematicArgument, byte* diagnosis)
        => s_current?.Logged?.Invoke("ARA assert (" + category + "): " + NativeText.FromUtf8(diagnosis));

    // Leser: 1 = float, 2 = double.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static IntPtr CreateAudioReader(IntPtr controller, IntPtr audioSource, int use64BitSamples) => use64BitSamples != 0 ? 2 : 1;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ReadAudioSamples(IntPtr controller, IntPtr reader, long samplePosition, long samplesPerChannel, void** buffers)
    {
        AraHostSession? session = s_current;
        if (session is null || buffers == null || samplesPerChannel < 0)
        {
            return 0;
        }

        for (int channel = 0; channel < 2; channel++)
        {
            float* source = session._samples + (channel * session._frames);
            if (reader == 2)
            {
                double* destination = (double*)buffers[channel];
                for (long index = 0; index < samplesPerChannel; index++)
                {
                    long at = samplePosition + index;
                    destination[index] = at >= 0 && at < session._frames ? source[at] : 0.0;
                }
            }
            else
            {
                float* destination = (float*)buffers[channel];
                for (long index = 0; index < samplesPerChannel; index++)
                {
                    long at = samplePosition + index;
                    destination[index] = at >= 0 && at < session._frames ? source[at] : 0f;
                }
            }
        }

        return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void DestroyAudioReader(IntPtr controller, IntPtr reader)
    {
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint GetArchiveSize(IntPtr controller, IntPtr reader) => (nuint)(s_current?._restoreArchive.Length ?? 0);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ReadBytesFromArchive(IntPtr controller, IntPtr reader, nuint position, nuint length, byte* buffer)
    {
        byte[]? archive = s_current?._restoreArchive;
        if (archive is null || buffer == null || position + length > (nuint)archive.Length)
        {
            return 0;
        }

        archive.AsSpan((int)position, (int)length).CopyTo(new Span<byte>(buffer, (int)length));
        return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteBytesToArchive(IntPtr controller, IntPtr writer, nuint position, nuint length, byte* buffer)
    {
        MemoryStream? archive = s_current?._storeArchive;
        if (archive is null || (buffer == null && length > 0) || position + length > int.MaxValue)
        {
            return 0;
        }

        archive.Position = (long)position;
        archive.Write(new ReadOnlySpan<byte>(buffer, (int)length));
        return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void IgnoreProgress(IntPtr controller, float value)
    {
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static byte* GetDocumentArchiveId(IntPtr controller, IntPtr reader) => s_current is { } session ? session._archiveId : null;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int IsMusicalContextContentAvailable(IntPtr controller, IntPtr musicalContext, int contentType)
        => contentType is AraConstants.ContentTypeTempoEntries or AraConstants.ContentTypeBarSignatures ? 1 : 0;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int GetMusicalContextContentGrade(IntPtr controller, IntPtr musicalContext, int contentType) => AraConstants.ContentGradeApproved;

    // Leser für Inhalte: die Art des Inhalts ist zugleich die Kennung.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static IntPtr CreateMusicalContextContentReader(IntPtr controller, IntPtr musicalContext, int contentType, void* range) => contentType;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int NoAudioSourceContent(IntPtr controller, IntPtr audioSource, int contentType) => 0;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static IntPtr NoAudioSourceContentReader(IntPtr controller, IntPtr audioSource, int contentType, void* range) => IntPtr.Zero;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int GetContentReaderEventCount(IntPtr controller, IntPtr reader)
        => reader == AraConstants.ContentTypeTempoEntries ? 2 : reader == AraConstants.ContentTypeBarSignatures ? 1 : 0;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void* GetContentReaderDataForEvent(IntPtr controller, IntPtr reader, int eventIndex)
    {
        AraHostSession? session = s_current;
        if (session is null)
        {
            return null;
        }

        if (reader == AraConstants.ContentTypeTempoEntries && eventIndex is 0 or 1)
        {
            return session._tempoEntries + eventIndex;
        }

        return reader == AraConstants.ContentTypeBarSignatures && eventIndex == 0 ? session._barSignature : null;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void DestroyContentReader(IntPtr controller, IntPtr reader)
    {
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnAnalysisProgress(IntPtr controller, IntPtr audioSource, int state, float value) => s_current?.AnalysisProgress?.Invoke(state, value);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnSourceContentChanged(IntPtr controller, IntPtr audioSource, void* range, int flags)
    {
    }

    // Bearbeitung oder Wiedergabe-Bereich geändert: neu rechnen, wenn sich der Klang geändert haben kann.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnSignalContentChanged(IntPtr controller, IntPtr reference, void* range, int flags)
    {
        if ((flags & AraConstants.UpdateSignalScopeRemainsUnchanged) == 0)
        {
            s_current?.MarkChanged();
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnDocumentDataChanged(IntPtr controller)
    {
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnRequestStart(IntPtr controller) => s_current?.TransportRequested?.Invoke("start", 0.0);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnRequestStop(IntPtr controller) => s_current?.TransportRequested?.Invoke("stop", 0.0);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnRequestPosition(IntPtr controller, double timePosition) => s_current?.TransportRequested?.Invoke("position", timePosition);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnRequestCycleRange(IntPtr controller, double startTime, double duration)
    {
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnRequestEnableCycle(IntPtr controller, int enable)
    {
    }
}
