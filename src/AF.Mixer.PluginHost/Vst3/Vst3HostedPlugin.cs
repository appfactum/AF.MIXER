using AF.Mixer.PluginInterop;

namespace AF.Mixer.PluginHost.Vst3;

/// <summary>Eine VST3-Datei bzw. ein VST3-Bundle.</summary>
internal sealed unsafe class Vst3Module : HostedModule
{
    private const string AudioModuleClass = "Audio Module Class";
    private const string AraMainFactoryClass = "ARA Main Factory Class";

    private readonly IntPtr _library;
    private readonly IntPtr _factory;
    private readonly IntPtr _factory2;
    private readonly List<PluginDescription> _classes = [];
    private readonly Dictionary<string, byte[]> _classIds = [];
    private readonly Dictionary<string, byte[]> _araFactories = new(StringComparer.Ordinal);

    public Vst3Module(string path)
    {
        Path = path;
        HostApplication = new Vst3HostApplication();
        _library = NativeLibrary.Load(BinaryPath(path));
        if (OperatingSystem.IsWindows())
        {
            if (NativeLibrary.TryGetExport(_library, "InitDll", out IntPtr initDll))
            {
                ((delegate* unmanaged<byte>)initDll)();
            }
        }
        else if (NativeLibrary.TryGetExport(_library, "ModuleEntry", out IntPtr moduleEntry))
        {
            if (((delegate* unmanaged<IntPtr, byte>)moduleEntry)(_library) == 0)
            {
                throw new InvalidDataException("VST3 ModuleEntry failed.");
            }
        }

        if (!NativeLibrary.TryGetExport(_library, "GetPluginFactory", out IntPtr getFactory))
        {
            throw new InvalidDataException("Not a VST3 plugin (no GetPluginFactory).");
        }

        _factory = ((delegate* unmanaged<IntPtr>)getFactory)();
        if (_factory == IntPtr.Zero)
        {
            throw new InvalidDataException("VST3 factory missing.");
        }

        IntPtr factory3 = Com.Query(_factory, Vst3Iids.PluginFactory3);
        if (factory3 != IntPtr.Zero)
        {
            Com.CallPointer(factory3, 9, HostApplication.Pointer);
            Com.Release(factory3);
        }

        _factory2 = Com.Query(_factory, Vst3Iids.PluginFactory2);
        PFactoryInfo factoryInfo = default;
        ((delegate* unmanaged<IntPtr, PFactoryInfo*, int>)Com.Method(_factory, 3))(_factory, &factoryInfo);
        string factoryVendor = NativeText.FromUtf8(factoryInfo.Vendor, 64);
        int count = ((delegate* unmanaged<IntPtr, int>)Com.Method(_factory, 4))(_factory);
        for (int index = 0; index < count; index++)
        {
            string category;
            string name;
            string subCategories = string.Empty;
            string vendor = factoryVendor;
            string version = string.Empty;
            byte[] cid;
            if (_factory2 != IntPtr.Zero)
            {
                PClassInfo2 info = default;
                if (((delegate* unmanaged<IntPtr, int, PClassInfo2*, int>)Com.Method(_factory2, 7))(_factory2, index, &info) != Vst3Result.Ok)
                {
                    continue;
                }

                category = NativeText.FromUtf8(info.Category, 32);
                name = NativeText.FromUtf8(info.Name, 64);
                subCategories = NativeText.FromUtf8(info.SubCategories, 128);
                string classVendor = NativeText.FromUtf8(info.Vendor, 64);
                vendor = classVendor.Length > 0 ? classVendor : vendor;
                version = NativeText.FromUtf8(info.Version, 64);
                cid = new ReadOnlySpan<byte>(info.Cid, 16).ToArray();
            }
            else
            {
                PClassInfo info = default;
                if (((delegate* unmanaged<IntPtr, int, PClassInfo*, int>)Com.Method(_factory, 5))(_factory, index, &info) != Vst3Result.Ok)
                {
                    continue;
                }

                category = NativeText.FromUtf8(info.Category, 32);
                name = NativeText.FromUtf8(info.Name, 64);
                cid = new ReadOnlySpan<byte>(info.Cid, 16).ToArray();
            }

            if (category == AraMainFactoryClass)
            {
                // ARA-Fabrik der Datei: gehört zur Audio-Klasse gleichen Namens.
                _araFactories[name] = cid;
                continue;
            }

            if (category != AudioModuleClass)
            {
                continue;
            }

            string classId = Convert.ToHexString(cid);
            _classIds[classId] = cid;
            _classes.Add(new PluginDescription
            {
                Format = PluginFormat.Vst3,
                Path = path,
                ClassId = classId,
                Name = name,
                Vendor = vendor,
                Version = version,
                Category = subCategories,
                Kind = IsInstrumentCategory(subCategories) ? PluginKind.Instrument : PluginKind.Effect,
            });
        }
    }

    public string Path { get; }

    public Vst3HostApplication HostApplication { get; }

    // „Instrument“, „Instrument|Synth“, „Instrument|Sampler“ … und Generatoren; „Fx|…“ bleibt Effekt.
    private static bool IsInstrumentCategory(string subCategories)
        => subCategories.Split('|').Any(part => part.Trim() is { } category
            && (category.Equals("Instrument", StringComparison.OrdinalIgnoreCase)
                || category.Equals("Synth", StringComparison.OrdinalIgnoreCase)
                || category.Equals("Sampler", StringComparison.OrdinalIgnoreCase)
                || category.Equals("Generator", StringComparison.OrdinalIgnoreCase)))
           && !subCategories.StartsWith("Fx", StringComparison.OrdinalIgnoreCase);

    public IntPtr Factory => _factory;

    public override IReadOnlyList<PluginDescription> Classes => _classes;

    /// <summary>Pfad der Programmbibliothek in einem Bundle (oder die Datei selbst).</summary>
    public static string BinaryPath(string path)
    {
        if (!Directory.Exists(path))
        {
            return path;
        }

        string architecture = RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.Arm64 => OperatingSystem.IsWindows() ? "arm64-win" : "aarch64-linux",
            _ => OperatingSystem.IsWindows() ? "x86_64-win" : "x86_64-linux",
        };
        string folder = System.IO.Path.Combine(path, "Contents", architecture);
        string name = System.IO.Path.GetFileNameWithoutExtension(path.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar));
        string expected = System.IO.Path.Combine(folder, name + (OperatingSystem.IsWindows() ? ".vst3" : ".so"));
        if (File.Exists(expected))
        {
            return expected;
        }

        return Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder).FirstOrDefault(file => file.EndsWith(".vst3", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".so", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
              ?? throw new FileNotFoundException("No binary in VST3 bundle.", path)
            : throw new FileNotFoundException("VST3 bundle has no folder for this platform.", folder);
    }

    /// <summary>
    /// Liest die ARA-Angaben einer Klasse: Die Datei bietet dafür eine eigene „ARA Main Factory“-Klasse an, die zur
    /// Audio-Klasse gleichen Namens gehört (gibt es je genau eine, gehören sie zusammen).
    /// </summary>
    public override AraFactoryInfo? ReadAraInfo(string classId)
    {
        PluginDescription? description = _classes.FirstOrDefault(candidate => string.Equals(candidate.ClassId, classId, StringComparison.OrdinalIgnoreCase));
        if (description is null || _araFactories.Count == 0)
        {
            return null;
        }

        if (!_araFactories.TryGetValue(description.Name, out byte[]? factoryClass))
        {
            if (_araFactories.Count != 1 || _classes.Count != 1)
            {
                return null;
            }

            factoryClass = _araFactories.Values.First();
        }

        IntPtr mainFactory = CreateAraMainFactory(factoryClass, out IntPtr araFactory);
        if (mainFactory == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            return AraFactoryInfo.Read(araFactory);
        }
        finally
        {
            Com.Release(mainFactory);
        }
    }

    /// <summary>
    /// Holt die ARA-Fabrik einer Klasse für eine Sitzung. Liefert das Fabrik-Objekt (am Ende mit Com.Release
    /// freigeben) und in <paramref name="araFactory"/> den Zeiger auf die ARAFactory, der so lange gilt wie das Objekt.
    /// </summary>
    public IntPtr AcquireAraFactory(string classId, out IntPtr araFactory)
    {
        araFactory = IntPtr.Zero;
        PluginDescription description = _classes.FirstOrDefault(candidate => string.Equals(candidate.ClassId, classId, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException("Unknown VST3 class " + classId);
        if (!_araFactories.TryGetValue(description.Name, out byte[]? factoryClass))
        {
            if (_araFactories.Count != 1 || _classes.Count != 1)
            {
                throw new InvalidDataException("Plug-in offers no ARA.");
            }

            factoryClass = _araFactories.Values.First();
        }

        IntPtr mainFactory = CreateAraMainFactory(factoryClass, out araFactory);
        return mainFactory != IntPtr.Zero && araFactory != IntPtr.Zero ? mainFactory : throw new InvalidDataException("Plug-in's ARA factory could not be created.");
    }

    private IntPtr CreateAraMainFactory(byte[] factoryClass, out IntPtr araFactory)
    {
        araFactory = IntPtr.Zero;
        IntPtr mainFactory = IntPtr.Zero;
        fixed (byte* cid = factoryClass)
        {
            if (((delegate* unmanaged<IntPtr, byte*, byte*, IntPtr*, int>)Com.Method(_factory, 6))(_factory, cid, Vst3Iids.AraMainFactory, &mainFactory) != Vst3Result.Ok
                || mainFactory == IntPtr.Zero)
            {
                return IntPtr.Zero;
            }
        }

        // IMainFactory::getFactory (erste Methode nach FUnknown): Zeiger auf die ARAFactory, gültig solange das Objekt lebt.
        araFactory = ((delegate* unmanaged<IntPtr, IntPtr>)Com.Method(mainFactory, 3))(mainFactory);
        return mainFactory;
    }

    public override HostedPlugin CreateInstance(string classId, HostThreads threads)
    {
        PluginDescription template = _classes.FirstOrDefault(description => string.Equals(description.ClassId, classId, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException("Unknown VST3 class " + classId);
        return new Vst3HostedPlugin(this, _classIds[template.ClassId], template, threads);
    }

    public override void Dispose()
    {
        Com.Release(_factory2);
        Com.Release(_factory);
        if (OperatingSystem.IsWindows())
        {
            if (NativeLibrary.TryGetExport(_library, "ExitDll", out IntPtr exitDll))
            {
                ((delegate* unmanaged<byte>)exitDll)();
            }
        }
        else if (NativeLibrary.TryGetExport(_library, "ModuleExit", out IntPtr moduleExit))
        {
            ((delegate* unmanaged<byte>)moduleExit)();
        }

        HostApplication.Dispose();
        NativeLibrary.Free(_library);
    }
}

/// <summary>Eine VST3-Instanz: Prozessor (IComponent + IAudioProcessor) und Controller (IEditController).</summary>
internal sealed unsafe class Vst3HostedPlugin : HostedPlugin
{
    private const int MediaAudio = 0;
    private const int MediaEvent = 1;
    private const int DirectionInput = 0;
    private const int DirectionOutput = 1;
    private const ulong Stereo = 3;
    private const ulong Mono = 1UL << 19;
    private const int MaximumBuses = 8;
    private const int MaximumChannels = 8;

    private static readonly byte* EditorViewType = NativeText.Permanent("editor");
    private static readonly byte* PlatformHwnd = NativeText.Permanent("HWND");

    private readonly HostThreads _threads;
    private readonly PluginDescription _description;
    private readonly IntPtr _component;
    private readonly IntPtr _processor;
    private readonly IntPtr _controller;
    private readonly bool _isSeparateController;
    private readonly IntPtr _componentConnection;
    private readonly IntPtr _controllerConnection;
    private readonly Vst3ComponentHandler _handler = new();
    private readonly Vst3ParameterChanges _inputChanges = new();
    private readonly Vst3ParameterChanges _outputChanges = new();
    private readonly Vst3EventList _events = new();
    private readonly Vst3PlugFrame _frame = new();
    private readonly SingleProducerQueue<PluginParameterChange> _guiEdits = new(4_096);
    private readonly SingleProducerQueue<PluginParameterChange> _toController = new(8_192);
    private const int AfterTouchController = 128;
    private const int PitchBendController = 129;
    private const int MappedControllers = 130;
    private const uint UnmappedParameter = uint.MaxValue;

    private readonly bool[] _heldKeys = new bool[128];
    private readonly int[] _noteIds = new int[128];
    private readonly NoteExpressionMemory _expression = new();
    private readonly uint[] _controllerParameters = new uint[MappedControllers];
    private int _nextNoteId;
    private readonly int[] _inputChannelCounts = new int[MaximumBuses];
    private readonly int[] _outputChannelCounts = new int[MaximumBuses];
    private readonly int _inputBusCount;
    private readonly int _outputBusCount;
    private readonly int _eventBusCount;
    private readonly ProcessData* _data;
    private readonly ProcessContext* _context;
    private readonly AudioBusBuffers* _inputBuffers;
    private readonly AudioBusBuffers* _outputBuffers;
    private readonly float** _channelPointers;
    private float* _audioMemory;
    private int _maximumFrames;
    private double _sampleRate = 48_000;
    private bool _isActive;
    private bool _isProcessing;
    private volatile bool _stopRequested;
    private IntPtr _view;
    private bool _canResize;

    // Erst nach dem Aufbau dürfen Rückrufe (restartComponent, performEdit) auf Beschreibung und Parameter zugreifen:
    // JUCE-Plugins rufen restartComponent schon während setComponentState auf.
    private readonly bool _isReady;

    public Vst3HostedPlugin(Vst3Module module, byte[] classId, PluginDescription template, HostThreads threads)
    {
        _threads = threads;
        IntPtr hostContext = module.HostApplication.Pointer;
        IntPtr factory = module.Factory;
        fixed (byte* cid = classId)
        {
            IntPtr component;
            if (((delegate* unmanaged<IntPtr, byte*, byte*, IntPtr*, int>)Com.Method(factory, 6))(factory, cid, Vst3Iids.Component, &component) != Vst3Result.Ok || component == IntPtr.Zero)
            {
                throw new InvalidDataException("VST3 component could not be created.");
            }

            _component = component;
        }

        if (Com.CallPointer(_component, 3, hostContext) != Vst3Result.Ok)
        {
            Com.Release(_component);
            throw new InvalidDataException("VST3 component did not initialize.");
        }

        _processor = Com.Query(_component, Vst3Iids.AudioProcessor);
        if (_processor == IntPtr.Zero)
        {
            throw new InvalidDataException("VST3 component has no audio processor.");
        }

        // Controller: im selben Objekt oder als eigene Klasse.
        _controller = Com.Query(_component, Vst3Iids.EditController);
        if (_controller == IntPtr.Zero)
        {
            byte* controllerId = stackalloc byte[16];
            if (((delegate* unmanaged<IntPtr, byte*, int>)Com.Method(_component, 5))(_component, controllerId) == Vst3Result.Ok)
            {
                IntPtr controller;
                if (((delegate* unmanaged<IntPtr, byte*, byte*, IntPtr*, int>)Com.Method(factory, 6))(factory, controllerId, Vst3Iids.EditController, &controller) == Vst3Result.Ok
                    && controller != IntPtr.Zero)
                {
                    if (Com.CallPointer(controller, 3, hostContext) == Vst3Result.Ok)
                    {
                        _controller = controller;
                        _isSeparateController = true;
                    }
                    else
                    {
                        Com.Release(controller);
                    }
                }
            }
        }

        if (_isSeparateController)
        {
            _componentConnection = Com.Query(_component, Vst3Iids.ConnectionPoint);
            _controllerConnection = Com.Query(_controller, Vst3Iids.ConnectionPoint);
            if (_componentConnection != IntPtr.Zero && _controllerConnection != IntPtr.Zero)
            {
                Com.CallPointer(_componentConnection, 3, _controllerConnection);
                Com.CallPointer(_controllerConnection, 3, _componentConnection);
            }
        }

        _handler.Edited = OnEditedFromEditor;
        _handler.RestartRequested = OnRestartRequested;
        _frame.ResizeRequested = (width, height) => RaiseEditorResize(width, height);
        if (_controller != IntPtr.Zero)
        {
            Com.CallPointer(_controller, 16, _handler.Pointer);
        }

        ReadControllerMapping();

        SynchronizeControllerWithComponent();

        _description = new PluginDescription
        {
            Format = PluginFormat.Vst3,
            Path = template.Path,
            ClassId = template.ClassId,
            Name = template.Name,
            Vendor = template.Vendor,
            Version = template.Version,
            Category = template.Category,
            Kind = template.Kind,
        };

        // Busse
        _inputBusCount = Math.Min(MaximumBuses, BusCount(MediaAudio, DirectionInput));
        _outputBusCount = Math.Min(MaximumBuses, BusCount(MediaAudio, DirectionOutput));
        _eventBusCount = BusCount(MediaEvent, DirectionInput);
        ulong* inputArrangements = stackalloc ulong[Math.Max(1, _inputBusCount)];
        ulong* outputArrangements = stackalloc ulong[Math.Max(1, _outputBusCount)];
        for (int bus = 0; bus < _inputBusCount; bus++)
        {
            _inputChannelCounts[bus] = Math.Clamp(BusChannels(DirectionInput, bus), 0, MaximumChannels);
            inputArrangements[bus] = bus == 0 ? (_inputChannelCounts[bus] == 1 ? Mono : Stereo) : Arrangement(DirectionInput, bus);
            ((delegate* unmanaged<IntPtr, int, int, int, byte, int>)Com.Method(_component, 10))(_component, MediaAudio, DirectionInput, bus, bus == 0 ? (byte)1 : (byte)0);
        }

        for (int bus = 0; bus < _outputBusCount; bus++)
        {
            _outputChannelCounts[bus] = Math.Clamp(BusChannels(DirectionOutput, bus), 0, MaximumChannels);
            outputArrangements[bus] = bus == 0 ? (_outputChannelCounts[bus] == 1 ? Mono : Stereo) : Arrangement(DirectionOutput, bus);
            ((delegate* unmanaged<IntPtr, int, int, int, byte, int>)Com.Method(_component, 10))(_component, MediaAudio, DirectionOutput, bus, bus == 0 ? (byte)1 : (byte)0);
        }

        if (_eventBusCount > 0)
        {
            ((delegate* unmanaged<IntPtr, int, int, int, byte, int>)Com.Method(_component, 10))(_component, MediaEvent, DirectionInput, 0, 1);
        }

        int arrangementResult = ((delegate* unmanaged<IntPtr, ulong*, int, ulong*, int, int>)Com.Method(_processor, 3))(_processor, inputArrangements, _inputBusCount, outputArrangements, _outputBusCount);
        if (arrangementResult != Vst3Result.Ok)
        {
            // Plugin bleibt bei seiner Anordnung: Kanalzahl daraus ablesen.
            for (int bus = 0; bus < _inputBusCount; bus++)
            {
                _inputChannelCounts[bus] = Math.Clamp(BitCount(Arrangement(DirectionInput, bus)), 0, MaximumChannels);
            }

            for (int bus = 0; bus < _outputBusCount; bus++)
            {
                _outputChannelCounts[bus] = Math.Clamp(BitCount(Arrangement(DirectionOutput, bus)), 0, MaximumChannels);
            }
        }
        else
        {
            if (_inputBusCount > 0)
            {
                _inputChannelCounts[0] = inputArrangements[0] == Mono ? 1 : 2;
            }

            if (_outputBusCount > 0)
            {
                _outputChannelCounts[0] = outputArrangements[0] == Mono ? 1 : 2;
            }
        }

        _description.InputChannels = _inputBusCount > 0 ? _inputChannelCounts[0] : 0;
        _description.OutputChannels = _outputBusCount > 0 ? _outputChannelCounts[0] : 0;
        if (_inputBusCount == 0 && _eventBusCount > 0)
        {
            _description.Kind = PluginKind.Instrument;
        }

        _data = (ProcessData*)NativeMemory.AllocZeroed((nuint)sizeof(ProcessData));
        _context = (ProcessContext*)NativeMemory.AllocZeroed((nuint)sizeof(ProcessContext));
        _inputBuffers = (AudioBusBuffers*)NativeMemory.AllocZeroed((nuint)(MaximumBuses * sizeof(AudioBusBuffers)));
        _outputBuffers = (AudioBusBuffers*)NativeMemory.AllocZeroed((nuint)(MaximumBuses * sizeof(AudioBusBuffers)));
        _channelPointers = (float**)NativeMemory.AllocZeroed((nuint)(2 * MaximumBuses * MaximumChannels * sizeof(void*)));
        ReadParameters();
        // Nie zur Probe eine Oberfläche erzeugen: JUCE-Plugins bauen dabei ihr ganzes Fenster (dauert, und solange
        // es besteht, liefert createView keine zweite). Ob es klappt, zeigt sich beim ersten „Editor öffnen“.
        _description.HasEditor = OperatingSystem.IsWindows() && _controller != IntPtr.Zero;
        _isReady = true;
    }

    public override PluginDescription Description => _description;

    /// <summary>Nicht in Echtzeit rechnen (ARA: Ergebnis in eine Datei) – vor <see cref="Activate"/> setzen.</summary>
    public bool IsOfflineProcessing { get; set; }

    /// <summary>
    /// Bindet die Instanz an ein ARA-Dokument (IPlugInEntryPoint2::bindToDocumentControllerWithRoles). Nur einmal,
    /// vor dem ersten Aktivieren, vor setState und vor dem Erzeugen der Oberfläche. Liefert den Zeiger auf die
    /// ARAPlugInExtensionInstance oder null.
    /// </summary>
    public IntPtr BindToAra(IntPtr documentControllerRef, int knownRoles, int assignedRoles)
    {
        IntPtr entryPoint = Com.Query(_component, Vst3Iids.AraPlugInEntryPoint2);
        if (entryPoint == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        try
        {
            return ((delegate* unmanaged<IntPtr, IntPtr, int, int, IntPtr>)Com.Method(entryPoint, 3))(entryPoint, documentControllerRef, knownRoles, assignedRoles);
        }
        finally
        {
            Com.Release(entryPoint);
        }
    }

    public override bool CanResizeEditor => _view != IntPtr.Zero && _canResize;

    public override void Activate(double sampleRate, int maximumFrames)
    {
        if (_isActive)
        {
            Deactivate();
        }

        _sampleRate = sampleRate;
        AllocateAudio(maximumFrames);
        ProcessSetup setup = new() { ProcessMode = IsOfflineProcessing ? 2 : 0, SymbolicSampleSize = 0, MaxSamplesPerBlock = maximumFrames, SampleRate = sampleRate };
        ((delegate* unmanaged<IntPtr, ProcessSetup*, int>)Com.Method(_processor, 7))(_processor, &setup);
        Com.CallInt(_component, 11, 1);
        _description.LatencySamples = (int)Com.CallUInt(_processor, 6);
        _isActive = true;
        Gate.Open();
    }

    public override void Deactivate() => TryDeactivate(5_000);

    // Deaktiviert; liefert false (und lässt alles, wie es ist), wenn der Audio-Thread in der Zeit nicht aus dem Rechnen
    // des Plugins herauskommt.
    private bool TryDeactivate(int timeoutMilliseconds)
    {
        if (!_isActive)
        {
            return true;
        }

        _stopRequested = true;
        long deadline = Environment.TickCount64 + 500;
        while (_isProcessing && Environment.TickCount64 < deadline)
        {
            Thread.Sleep(1);
        }

        if (!Gate.TryClose(timeoutMilliseconds))
        {
            _stopRequested = false;
            return false;
        }

        if (_isProcessing)
        {
            Com.CallInt(_processor, 8, 0);
            _isProcessing = false;
        }

        Com.CallInt(_component, 11, 0);
        _isActive = false;
        _stopRequested = false;
        return true;
    }

    public override void AudioThreadIdle()
    {
        if (_stopRequested && _isProcessing && Gate.TryEnter())
        {
            try
            {
                Com.CallInt(_processor, 8, 0);
                _isProcessing = false;
            }
            finally
            {
                Gate.Exit();
            }
        }
    }

    public override byte[] SaveState()
    {
        byte[] componentState = ReadState(_component, 13);
        byte[] controllerState = _isSeparateController ? ReadState(_controller, 7) : [];
        using MemoryStream container = new();
        using BinaryWriter writer = new(container);
        writer.Write("AFV3"u8);
        writer.Write(componentState.Length);
        writer.Write(componentState);
        writer.Write(controllerState.Length);
        writer.Write(controllerState);
        writer.Flush();
        return container.ToArray();
    }

    public override void LoadState(byte[] state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Length == 0)
        {
            return;
        }

        byte[] componentState = state;
        byte[] controllerState = [];
        if (state.Length >= 12 && state.AsSpan(0, 4).SequenceEqual("AFV3"u8))
        {
            using BinaryReader reader = new(new MemoryStream(state));
            reader.ReadBytes(4);
            componentState = reader.ReadBytes(reader.ReadInt32());
            controllerState = reader.ReadBytes(reader.ReadInt32());
        }

        Gate.Close();
        try
        {
            WriteState(_component, 12, componentState);
            if (_controller != IntPtr.Zero)
            {
                WriteState(_controller, 5, componentState);
                if (controllerState.Length > 0)
                {
                    WriteState(_controller, 6, controllerState);
                }
            }
        }
        finally
        {
            if (_isActive)
            {
                Gate.Open();
            }
        }
    }

    public override string ValueToText(uint parameterId, double value)
    {
        if (_controller == IntPtr.Zero)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        char* text = stackalloc char[128];
        text[0] = '\0';
        int status = ((delegate* unmanaged<IntPtr, uint, double, char*, int>)Com.Method(_controller, 10))(_controller, parameterId, value, text);
        return status == Vst3Result.Ok ? NativeText.FromUtf16(text, 128) : value.ToString("0.###", CultureInfo.InvariantCulture);
    }

    public override bool AttachEditor(IntPtr parentWindow, out int width, out int height)
    {
        width = 0;
        height = 0;
        EditorError = string.Empty;
        if (_controller == IntPtr.Zero || !OperatingSystem.IsWindows())
        {
            EditorError = "no edit controller";
            return false;
        }

        // Eine alte, nicht gelöste Oberfläche verhindert bei JUCE eine neue (createView liefert dann nichts).
        DetachEditor();
        IntPtr view = ((delegate* unmanaged<IntPtr, byte*, IntPtr>)Com.Method(_controller, 17))(_controller, EditorViewType);
        if (view == IntPtr.Zero)
        {
            EditorError = "createView returned no view";
            return false;
        }

        if (((delegate* unmanaged<IntPtr, byte*, int>)Com.Method(view, 3))(view, PlatformHwnd) != Vst3Result.Ok)
        {
            Com.Release(view);
            EditorError = "HWND not supported";
            return false;
        }

        Com.CallPointer(view, 12, _frame.Pointer);
        ViewRect rect = new() { Right = 640, Bottom = 400 };
        ((delegate* unmanaged<IntPtr, ViewRect*, int>)Com.Method(view, 9))(view, &rect);
        int attachResult = ((delegate* unmanaged<IntPtr, IntPtr, byte*, int>)Com.Method(view, 4))(view, parentWindow, PlatformHwnd);
        if (attachResult != Vst3Result.Ok)
        {
            Com.CallPointer(view, 12, IntPtr.Zero);
            Com.Release(view);
            EditorError = "attached() failed (" + attachResult.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")";
            return false;
        }

        _view = view;
        _canResize = Com.Call(view, 13) == Vst3Result.Ok;

        // Manche Plugins kennen ihre Größe erst nach dem Anhängen (Skalierung): nochmals fragen.
        ViewRect attachedRect = rect;
        if (((delegate* unmanaged<IntPtr, ViewRect*, int>)Com.Method(view, 9))(view, &attachedRect) == Vst3Result.Ok
            && attachedRect.Right - attachedRect.Left > 0 && attachedRect.Bottom - attachedRect.Top > 0)
        {
            rect = attachedRect;
        }

        width = Math.Max(1, rect.Right - rect.Left);
        height = Math.Max(1, rect.Bottom - rect.Top);
        return true;
    }

    public override void ResizeEditor(int width, int height)
    {
        if (_view == IntPtr.Zero)
        {
            return;
        }

        ViewRect rect = new() { Right = width, Bottom = height };
        if (_canResize)
        {
            ((delegate* unmanaged<IntPtr, ViewRect*, int>)Com.Method(_view, 14))(_view, &rect);
        }

        ((delegate* unmanaged<IntPtr, ViewRect*, int>)Com.Method(_view, 10))(_view, &rect);
    }

    public override void DetachEditor()
    {
        if (_view == IntPtr.Zero)
        {
            return;
        }

        IntPtr view = _view;
        _view = IntPtr.Zero;
        Com.Call(view, 5);
        Com.CallPointer(view, 12, IntPtr.Zero);
        Com.Release(view);
    }

    public override void Idle()
    {
        ApplyPendingRestart();

        // Werte vom Host (Automation, LFO) und Rückmeldungen des Prozessors an den Controller, damit die Oberfläche folgt.
        if (_controller == IntPtr.Zero)
        {
            return;
        }

        while (_toController.TryDequeue(out PluginParameterChange change))
        {
            ((delegate* unmanaged<IntPtr, uint, double, int>)Com.Method(_controller, 15))(_controller, change.Id, change.Value);
        }
    }

    protected override void ProcessCore(ref ProcessRequest request)
    {
        int frames = Math.Min(request.Frames, _maximumFrames);
        if (!_isActive || frames <= 0)
        {
            Clear(ref request);
            return;
        }

        if (!_isProcessing)
        {
            _threads.AudioThreadId = Environment.CurrentManagedThreadId;
            Com.CallInt(_processor, 8, 1);
            _isProcessing = true;
        }

        // Parameter: vom Host und aus der Oberfläche
        _inputChanges.Reset();
        foreach (PluginParameterChange change in request.ParameterChanges)
        {
            _inputChanges.Add(change.Id, Math.Clamp(change.Offset, 0, frames - 1), change.Value);
            _toController.TryEnqueue(change);
        }

        while (_guiEdits.TryDequeue(out PluginParameterChange edit))
        {
            _inputChanges.Add(edit.Id, 0, edit.Value);
        }

        _outputChanges.Reset();

        // Noten
        _events.Reset();
        foreach (PluginEvent pluginEvent in request.Events)
        {
            switch (pluginEvent.Type)
            {
                case PluginEvent.NoteOn:
                case PluginEvent.NoteOff:
                    AddNote(pluginEvent.Offset, pluginEvent.Type == PluginEvent.NoteOn, pluginEvent.Number, pluginEvent.Value);
                    break;
                case PluginEvent.NotePitch or PluginEvent.NoteTimbre or PluginEvent.NoteVolume or PluginEvent.NotePan:
                    _expression.Set(pluginEvent.Type, pluginEvent.Number, pluginEvent.Value);
                    if (_heldKeys[pluginEvent.Number & 127])
                    {
                        AddExpression(pluginEvent.Offset, pluginEvent.Type, pluginEvent.Number, pluginEvent.Value);
                    }

                    break;
                case PluginEvent.PolyPressure when _heldKeys[pluginEvent.Number & 127]:
                    AddPressure(pluginEvent.Offset, pluginEvent.Number, pluginEvent.Value);
                    break;
                case PluginEvent.Controller:
                    AddController(pluginEvent.Number, Math.Clamp(pluginEvent.Offset, 0, frames - 1), pluginEvent.Value);
                    break;
                case PluginEvent.ChannelPressure:
                    AddController(AfterTouchController, Math.Clamp(pluginEvent.Offset, 0, frames - 1), pluginEvent.Value);
                    break;
                case PluginEvent.PitchBend:
                    AddController(PitchBendController, Math.Clamp(pluginEvent.Offset, 0, frames - 1), (pluginEvent.Value + 1.0) * 0.5);
                    break;
                case PluginEvent.AllNotesOff:
                    _expression.Reset();
                    for (short key = 0; key < 128; key++)
                    {
                        if (_heldKeys[key])
                        {
                            AddNote(pluginEvent.Offset, false, key, 0f);
                        }
                    }

                    break;
            }
        }

        // Audio
        for (int bus = 0; bus < _inputBusCount; bus++)
        {
            for (int channel = 0; channel < _inputChannelCounts[bus]; channel++)
            {
                float* destination = _inputBuffers[bus].ChannelBuffers32[channel];
                if (bus == 0)
                {
                    if (_inputChannelCounts[0] == 1)
                    {
                        for (int frame = 0; frame < frames; frame++)
                        {
                            destination[frame] = 0.5f * (request.InputLeft[frame] + request.InputRight[frame]);
                        }
                    }
                    else
                    {
                        Buffer.MemoryCopy(channel == 1 ? request.InputRight : request.InputLeft, destination, frames * sizeof(float), frames * sizeof(float));
                    }
                }
                else
                {
                    new Span<float>(destination, frames).Clear();
                }
            }
        }

        FillContext(request.Transport);
        _data->ProcessMode = IsOfflineProcessing ? 2 : 0;
        _data->SymbolicSampleSize = 0;
        _data->NumSamples = frames;
        _data->NumInputs = _inputBusCount;
        _data->NumOutputs = _outputBusCount;
        _data->Inputs = _inputBusCount > 0 ? _inputBuffers : null;
        _data->Outputs = _outputBuffers;
        _data->InputParameterChanges = _inputChanges.Pointer;
        _data->OutputParameterChanges = _outputChanges.Pointer;
        _data->InputEvents = _eventBusCount > 0 ? _events.Pointer : IntPtr.Zero;
        _data->OutputEvents = IntPtr.Zero;
        _data->Context = _context;
        ((delegate* unmanaged<IntPtr, ProcessData*, int>)Com.Method(_processor, 9))(_processor, _data);

        if (_outputBusCount > 0 && _outputChannelCounts[0] > 0)
        {
            float* left = _outputBuffers[0].ChannelBuffers32[0];
            float* right = _outputChannelCounts[0] > 1 ? _outputBuffers[0].ChannelBuffers32[1] : left;
            Buffer.MemoryCopy(left, request.OutputLeft, frames * sizeof(float), frames * sizeof(float));
            Buffer.MemoryCopy(right, request.OutputRight, frames * sizeof(float), frames * sizeof(float));
        }
        else
        {
            Clear(ref request);
        }

        // Rückmeldungen des Prozessors (Anzeigen) an den Controller weiterreichen.
        for (int index = 0; index < _outputChanges.Count; index++)
        {
            Vst3ParamValueQueue queue = _outputChanges.QueueAt(index);
            if (queue.Count > 0)
            {
                _toController.TryEnqueue(new PluginParameterChange(queue.ParameterId, 0, queue.LastValue));
            }
        }
    }

    protected override void DisposeCore()
    {
        DetachEditor();
        if (_isActive)
        {
            Gate.Open();
            Deactivate();
        }

        if (_componentConnection != IntPtr.Zero && _controllerConnection != IntPtr.Zero)
        {
            Com.CallPointer(_componentConnection, 4, _controllerConnection);
            Com.CallPointer(_controllerConnection, 4, _componentConnection);
        }

        Com.Release(_componentConnection);
        Com.Release(_controllerConnection);
        if (_controller != IntPtr.Zero)
        {
            Com.CallPointer(_controller, 16, IntPtr.Zero);
            if (_isSeparateController)
            {
                Com.Call(_controller, 4);
            }

            Com.Release(_controller);
        }

        Com.Release(_processor);
        Com.Call(_component, 4);
        Com.Release(_component);
        _handler.Dispose();
        _inputChanges.Dispose();
        _outputChanges.Dispose();
        _events.Dispose();
        _frame.Dispose();
        NativeMemory.Free(_data);
        NativeMemory.Free(_context);
        NativeMemory.Free(_inputBuffers);
        NativeMemory.Free(_outputBuffers);
        NativeMemory.Free(_channelPointers);
        if (_audioMemory != null)
        {
            NativeMemory.Free(_audioMemory);
        }
    }

    private static int BitCount(ulong arrangement) => System.Numerics.BitOperations.PopCount(arrangement);

    private static void Clear(ref ProcessRequest request)
    {
        new Span<float>(request.OutputLeft, request.Frames).Clear();
        new Span<float>(request.OutputRight, request.Frames).Clear();
    }

    private static byte[] ReadState(IntPtr instance, int slot)
    {
        if (instance == IntPtr.Zero)
        {
            return [];
        }

        using Vst3Stream stream = new();
        return Com.CallPointer(instance, slot, stream.Pointer) == Vst3Result.Ok ? stream.Memory.ToArray() : [];
    }

    private static void WriteState(IntPtr instance, int slot, byte[] state)
    {
        using Vst3Stream stream = new(state);
        Com.CallPointer(instance, slot, stream.Pointer);
    }

    private int BusCount(int mediaType, int direction)
        => ((delegate* unmanaged<IntPtr, int, int, int>)Com.Method(_component, 7))(_component, mediaType, direction);

    private int BusChannels(int direction, int index)
    {
        BusInfo info = default;
        return ((delegate* unmanaged<IntPtr, int, int, int, BusInfo*, int>)Com.Method(_component, 8))(_component, MediaAudio, direction, index, &info) == Vst3Result.Ok
            ? info.ChannelCount
            : 2;
    }

    private ulong Arrangement(int direction, int index)
    {
        ulong arrangement = Stereo;
        ((delegate* unmanaged<IntPtr, int, int, ulong*, int>)Com.Method(_processor, 4))(_processor, direction, index, &arrangement);
        return arrangement;
    }

    private void SynchronizeControllerWithComponent()
    {
        if (!_isSeparateController || _controller == IntPtr.Zero)
        {
            return;
        }

        byte[] state = ReadState(_component, 13);
        if (state.Length > 0)
        {
            WriteState(_controller, 5, state);
        }
    }

    private void ReadParameters()
    {
        _description.Parameters.Clear();
        if (_controller == IntPtr.Zero)
        {
            return;
        }

        int count = ((delegate* unmanaged<IntPtr, int>)Com.Method(_controller, 8))(_controller);
        for (int index = 0; index < count; index++)
        {
            ParameterInfo info = default;
            if (((delegate* unmanaged<IntPtr, int, ParameterInfo*, int>)Com.Method(_controller, 9))(_controller, index, &info) != Vst3Result.Ok)
            {
                continue;
            }

            _description.Parameters.Add(new PluginParameterDescription
            {
                Id = info.Id,
                Name = NativeText.FromUtf16(info.Title, 128),
                Units = NativeText.FromUtf16(info.Units, 128),
                Minimum = 0,
                Maximum = 1,
                DefaultValue = info.DefaultNormalizedValue,
                StepCount = Math.Max(0, info.StepCount),
                IsAutomatable = (info.Flags & ParameterInfo.CanAutomate) != 0,
                IsReadOnly = (info.Flags & ParameterInfo.IsReadOnly) != 0,
                IsHidden = (info.Flags & ParameterInfo.IsHidden) != 0,
                IsBypass = (info.Flags & ParameterInfo.IsBypass) != 0,
            });
        }
    }

    private void AllocateAudio(int maximumFrames)
    {
        if (_audioMemory != null && maximumFrames == _maximumFrames)
        {
            return;
        }

        if (_audioMemory != null)
        {
            NativeMemory.Free(_audioMemory);
        }

        _maximumFrames = maximumFrames;
        int totalChannels = 0;
        for (int bus = 0; bus < _inputBusCount; bus++)
        {
            totalChannels += _inputChannelCounts[bus];
        }

        for (int bus = 0; bus < _outputBusCount; bus++)
        {
            totalChannels += _outputChannelCounts[bus];
        }

        _audioMemory = (float*)NativeMemory.AllocZeroed((nuint)(Math.Max(1, totalChannels) * maximumFrames * sizeof(float)));
        float* next = _audioMemory;
        float** pointers = _channelPointers;
        for (int bus = 0; bus < _inputBusCount; bus++)
        {
            _inputBuffers[bus].NumChannels = _inputChannelCounts[bus];
            _inputBuffers[bus].ChannelBuffers32 = pointers;
            for (int channel = 0; channel < _inputChannelCounts[bus]; channel++)
            {
                pointers[channel] = next;
                next += maximumFrames;
            }

            pointers += MaximumChannels;
        }

        for (int bus = 0; bus < _outputBusCount; bus++)
        {
            _outputBuffers[bus].NumChannels = _outputChannelCounts[bus];
            _outputBuffers[bus].ChannelBuffers32 = pointers;
            for (int channel = 0; channel < _outputChannelCounts[bus]; channel++)
            {
                pointers[channel] = next;
                next += maximumFrames;
            }

            pointers += MaximumChannels;
        }
    }

    private void FillContext(in PluginTransport transport)
    {
        *_context = default;
        double tempo = transport.Tempo > 0 ? transport.Tempo : 120.0;
        int numerator = Math.Max(1, transport.TimeSignatureNumerator);
        int denominator = Math.Max(1, transport.TimeSignatureDenominator);
        double beatsPerBar = numerator * 4.0 / denominator;
        _context->State = ProcessContext.TempoValid | ProcessContext.TimeSigValid | ProcessContext.ProjectTimeMusicValid | ProcessContext.BarPositionValid
            | (transport.IsPlaying ? ProcessContext.Playing : 0);
        _context->SampleRate = _sampleRate;
        _context->ProjectTimeSamples = transport.TimelineSample;
        _context->ProjectTimeMusic = transport.BeatPosition;
        _context->BarPositionMusic = Math.Floor(transport.BeatPosition / beatsPerBar) * beatsPerBar;
        _context->Tempo = tempo;
        _context->TimeSigNumerator = numerator;
        _context->TimeSigDenominator = denominator;
    }

    // VST3 kennt keine MIDI-Controller: Das Plugin nennt zu jedem den Parameter, den er bewegt.
    private void ReadControllerMapping()
    {
        Array.Fill(_controllerParameters, UnmappedParameter);
        IntPtr mapping = _controller == IntPtr.Zero ? IntPtr.Zero : Com.Query(_controller, Vst3Iids.MidiMapping);
        if (mapping == IntPtr.Zero)
        {
            return;
        }

        for (short controller = 0; controller < MappedControllers; controller++)
        {
            uint parameter = UnmappedParameter;
            if (((delegate* unmanaged<IntPtr, int, short, short, uint*, int>)Com.Method(mapping, 3))(mapping, 0, 0, controller, &parameter) == Vst3Result.Ok)
            {
                _controllerParameters[controller] = parameter;
            }
        }

        Com.Release(mapping);
    }

    private void AddController(int controller, int offset, double value)
    {
        if ((uint)controller < MappedControllers && _controllerParameters[controller] != UnmappedParameter)
        {
            double normalized = Math.Clamp(value, 0.0, 1.0);
            _inputChanges.Add(_controllerParameters[controller], offset, normalized);
            _toController.TryEnqueue(new PluginParameterChange(_controllerParameters[controller], offset, normalized));
        }
    }

    private void AddPressure(int offset, short key, float value)
    {
        Vst3Event item = default;
        item.SampleOffset = Math.Max(0, offset);
        item.Type = Vst3Event.PolyPressureType;
        item.Pitch = key;
        item.Pressure = value;
        item.PressureNoteId = _noteIds[key & 127];
        _events.Add(item);
    }

    // Ausdruck einer Note als normierter Wert: Lautstärke 0,25 = unverändert, Tonhöhe 0,5 = unverstimmt bei ±120 Halbtönen.
    private void AddExpression(int offset, short type, short key, float value)
    {
        Vst3Event item = default;
        item.SampleOffset = Math.Max(0, offset);
        item.Type = Vst3Event.NoteExpressionValueType;
        (item.ExpressionTypeId, item.ExpressionValue) = type switch
        {
            PluginEvent.NotePitch => (Vst3Event.TuningExpression, Math.Clamp(0.5 + (value / 240.0), 0.0, 1.0)),
            PluginEvent.NoteTimbre => (Vst3Event.BrightnessExpression, value < 0f ? 0.5 : value),
            PluginEvent.NoteVolume => (Vst3Event.VolumeExpression, value * 0.25),
            _ => (Vst3Event.PanExpression, (value + 1.0) * 0.5),
        };
        item.ExpressionNoteId = _noteIds[key & 127];
        _events.Add(item);
    }

    private void AddNote(int offset, bool isOn, short key, float velocity)
    {
        if ((uint)key >= 128)
        {
            return;
        }

        _heldKeys[key] = isOn;
        Vst3Event item = default;
        item.BusIndex = 0;
        item.SampleOffset = Math.Max(0, offset);
        item.Type = isOn ? Vst3Event.NoteOnType : Vst3Event.NoteOffType;
        item.Channel = 0;
        item.Pitch = key;
        if (isOn)
        {
            item.OnVelocity = velocity;
            _noteIds[key] = _nextNoteId = (_nextNoteId + 1) & 0x3FFF_FFFF;
            item.OnNoteId = _noteIds[key];
        }
        else
        {
            item.OffVelocity = velocity;
            item.OffNoteId = _noteIds[key];
        }

        _events.Add(item);
        for (short type = NoteExpressionMemory.Kinds.First; isOn && type <= NoteExpressionMemory.Kinds.Last; type++)
        {
            if (_expression.TryGet(type, key, out float value))
            {
                AddExpression(offset, type, key, value);
            }
        }
    }

    private void OnEditedFromEditor(uint id, double value, int gesture)
    {
        if (!_isReady)
        {
            return;
        }

        if (gesture == 0)
        {
            _guiEdits.TryEnqueue(new PluginParameterChange(id, 0, value));
        }

        RaiseParameterEdited(id, value, gesture);
    }

    private int _pendingRestartFlags;

    private void OnRestartRequested(int flags)
    {
        if (!_isReady)
        {
            return;
        }

        // Latenz (8), Werte (4), Titel (16), Ein-/Ausgänge (2)
        // Der Neustart wegen geänderter Latenz wird NICHT hier ausgeführt: Dieser Aufruf kommt mitten aus dem Code des
        // Plugins (und nicht immer aus dem Hauptthread). Hält das Plugin dabei eine Sperre, die auch sein Rechnen im
        // Audio-Thread braucht, wartete der Neustart hier ewig auf den Audio-Thread und der auf diese Sperre. Deshalb
        // nur vormerken; Idle() führt ihn im Hauptthread aus, wenn das Plugin wieder zurückgekehrt ist.
        bool isMainThread = Environment.CurrentManagedThreadId == _threads.MainThreadId;
        HostWatch.Note("restartComponent flags " + flags + (isMainThread ? " (main thread)" : " (other thread)"));
        if ((flags & 8) != 0 || !isMainThread)
        {
            Interlocked.Or(ref _pendingRestartFlags, isMainThread ? 8 : flags);
            if (isMainThread && (flags & ~8) == 0)
            {
                return;
            }
        }

        if (!isMainThread)
        {
            return;
        }

        if ((flags & (4 | 16)) != 0)
        {
            ReadParameters();
        }

        RaiseDescriptionChanged();
    }

    // Im Hauptthread, außerhalb des Plugins: vorgemerkte Neustarts ausführen.
    private void ApplyPendingRestart()
    {
        int flags = Interlocked.Exchange(ref _pendingRestartFlags, 0);
        if (flags == 0 || !_isReady)
        {
            return;
        }

        if ((flags & 8) != 0 && _isActive)
        {
            HostWatch.Step("restart after latency change");
            if (TryDeactivate(2_000))
            {
                Activate(_sampleRate, _maximumFrames);
                RaiseLog("restarted after a latency change, latency now " + _description.LatencySamples + " samples");
            }
            else
            {
                RaiseLog("restart skipped: the plug-in did not leave its audio processing within 2 s");
            }
        }

        if ((flags & (4 | 16)) != 0)
        {
            ReadParameters();
        }

        RaiseDescriptionChanged();
    }
}
