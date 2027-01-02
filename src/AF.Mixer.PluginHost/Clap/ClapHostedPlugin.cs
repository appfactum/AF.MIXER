using System.Collections.Concurrent;
using AF.Mixer.Midi;
using AF.Mixer.PluginInterop;

namespace AF.Mixer.PluginHost.Clap;

/// <summary>Eine CLAP-Datei.</summary>
internal sealed unsafe class ClapModule : HostedModule
{
    private readonly IntPtr _library;
    private readonly ClapPluginEntry* _entry;
    private readonly ClapPluginFactory* _factory;
    private readonly List<PluginDescription> _classes = [];

    public ClapModule(string path)
    {
        Path = path;
        _library = NativeLibrary.Load(path);
        if (!NativeLibrary.TryGetExport(_library, "clap_entry", out IntPtr entry))
        {
            NativeLibrary.Free(_library);
            throw new InvalidDataException("Not a CLAP plugin (no clap_entry).");
        }

        _entry = (ClapPluginEntry*)entry;
        if (_entry->Version.Major < 1)
        {
            throw new InvalidDataException("Unsupported CLAP version.");
        }

        byte* pathText = NativeText.Permanent(path);
        if (_entry->Init(pathText) == 0)
        {
            throw new InvalidDataException("CLAP entry init failed.");
        }

        byte* factoryId = NativeText.Permanent("clap.plugin-factory");
        _factory = (ClapPluginFactory*)_entry->GetFactory(factoryId);
        if (_factory == null)
        {
            throw new InvalidDataException("CLAP file has no plugin factory.");
        }

        uint count = _factory->GetPluginCount(_factory);
        for (uint index = 0; index < count; index++)
        {
            ClapPluginDescriptor* descriptor = _factory->GetPluginDescriptor(_factory, index);
            if (descriptor == null)
            {
                continue;
            }

            List<string> features = [];
            for (byte** feature = descriptor->Features; feature != null && *feature != null; feature++)
            {
                features.Add(NativeText.FromUtf8(*feature));
            }

            _classes.Add(new PluginDescription
            {
                Format = PluginFormat.Clap,
                Path = path,
                ClassId = NativeText.FromUtf8(descriptor->Id),
                Name = NativeText.FromUtf8(descriptor->Name),
                Vendor = NativeText.FromUtf8(descriptor->Vendor),
                Version = NativeText.FromUtf8(descriptor->PluginVersion),
                Category = string.Join(' ', features),
                Kind = features.Any(feature => feature is "instrument" or "synthesizer" or "sampler" or "drum-machine") ? PluginKind.Instrument : PluginKind.Effect,
            });
        }
    }

    public string Path { get; }

    public override IReadOnlyList<PluginDescription> Classes => _classes;

    public override HostedPlugin CreateInstance(string classId, HostThreads threads)
    {
        PluginDescription template = _classes.FirstOrDefault(description => description.ClassId == classId)
            ?? throw new InvalidDataException("Unknown CLAP plugin id " + classId);
        return new ClapHostedPlugin(_factory, template, threads);
    }

    public override void Dispose()
    {
        _entry->Deinit();
        NativeLibrary.Free(_library);
    }
}

/// <summary>Eine CLAP-Instanz.</summary>
internal sealed unsafe class ClapHostedPlugin : HostedPlugin
{
    private const int MaximumEvents = 2_048;
    private const int EventSlotSize = 64;
    private const int MaximumPorts = 8;
    private const int MaximumChannels = 8;

    private static readonly byte* HostName = NativeText.Permanent("AF.MIXER");
    private static readonly byte* HostVendor = NativeText.Permanent("AF.MIXER contributors");
    private static readonly byte* HostUrl = NativeText.Permanent("https://github.com/");
    private static readonly byte* HostVersionText = NativeText.Permanent("0.9");
    private static readonly byte* ApiWin32 = NativeText.Permanent("win32");
    private static readonly byte* ApiX11 = NativeText.Permanent("x11");
    private static readonly byte* ExtParams = NativeText.Permanent("clap.params");
    private static readonly byte* ExtState = NativeText.Permanent("clap.state");
    private static readonly byte* ExtAudioPorts = NativeText.Permanent("clap.audio-ports");
    private static readonly byte* ExtLatency = NativeText.Permanent("clap.latency");
    private static readonly byte* ExtNotePorts = NativeText.Permanent("clap.note-ports");
    private static readonly byte* ExtGui = NativeText.Permanent("clap.gui");

    private static readonly ClapHostLog* HostLog;
    private static readonly ClapHostThreadCheck* HostThreadCheck;
    private static readonly ClapHostParams* HostParams;
    private static readonly ClapHostLatency* HostLatency;
    private static readonly ClapHostGui* HostGui;
    private static readonly ClapHostState* HostState;
    private static readonly ClapHostAudioPorts* HostAudioPorts;

    private readonly HostThreads _threads;
    private readonly PluginDescription _description;
    private readonly ClapHost* _host;
    private readonly ClapPlugin* _plugin;
    private readonly GCHandle _self;
    private readonly ClapPluginParams* _params;
    private readonly ClapPluginState* _state;
    private readonly ClapPluginAudioPorts* _audioPorts;
    private readonly ClapPluginLatency* _latency;
    private readonly ClapPluginGui* _gui;
    private readonly ConcurrentQueue<Action> _mainThreadWork = new();
    private readonly SingleProducerQueue<PluginParameterChange> _editsFromAudio = new(4_096);
    private readonly bool[] _heldKeys = new bool[128];
    private readonly NoteExpressionMemory _expression = new();
    private readonly uint _noteDialects = ClapNotePortInfo.Clap | ClapNotePortInfo.Midi;

    // Verarbeitung
    private readonly ClapProcess* _process;
    private readonly ClapEventTransport* _transport;
    private readonly ClapInputEvents* _inEvents;
    private readonly ClapOutputEvents* _outEvents;
    private readonly byte* _eventStorage;
    private readonly ClapEventHeader** _eventPointers;
    private readonly ClapAudioBuffer* _inputBuffers;
    private readonly ClapAudioBuffer* _outputBuffers;
    private readonly float** _channelPointers;
    private uint _inputPortCount;
    private uint _outputPortCount;
    private int _mainInputPort = -1;
    private int _mainOutputPort;
    private int _eventCount;
    private float* _audioMemory;
    private int _maximumFrames;
    private bool _isActive;
    private bool _isProcessing;
    private volatile bool _stopRequested;
    private volatile bool _callbackRequested;
    private volatile bool _flushRequested;
    private volatile bool _restartRequested;
    private long _steadyTime;
    private bool _isEditorOpen;

    static ClapHostedPlugin()
    {
        HostLog = Alloc<ClapHostLog>();
        HostLog->Log = &OnLog;
        HostThreadCheck = Alloc<ClapHostThreadCheck>();
        HostThreadCheck->IsMainThread = &OnIsMainThread;
        HostThreadCheck->IsAudioThread = &OnIsAudioThread;
        HostParams = Alloc<ClapHostParams>();
        HostParams->Rescan = &OnParamsRescan;
        HostParams->Clear = &OnParamsClear;
        HostParams->RequestFlush = &OnRequestFlush;
        HostLatency = Alloc<ClapHostLatency>();
        HostLatency->Changed = &OnLatencyChanged;
        HostGui = Alloc<ClapHostGui>();
        HostGui->ResizeHintsChanged = &OnResizeHintsChanged;
        HostGui->RequestResize = &OnRequestResize;
        HostGui->RequestShow = &OnRequestShowHide;
        HostGui->RequestHide = &OnRequestShowHide;
        HostGui->Closed = &OnGuiClosed;
        HostState = Alloc<ClapHostState>();
        HostState->MarkDirty = &OnMarkDirty;
        HostAudioPorts = Alloc<ClapHostAudioPorts>();
        HostAudioPorts->IsRescanFlagSupported = &OnIsRescanFlagSupported;
        HostAudioPorts->Rescan = &OnAudioPortsRescan;
    }

    public ClapHostedPlugin(ClapPluginFactory* factory, PluginDescription template, HostThreads threads)
    {
        _threads = threads;
        _self = GCHandle.Alloc(this);
        _host = Alloc<ClapHost>();
        _host->Version = ClapVersion.Current;
        _host->HostData = (void*)GCHandle.ToIntPtr(_self);
        _host->Name = HostName;
        _host->Vendor = HostVendor;
        _host->Url = HostUrl;
        _host->HostVersion = HostVersionText;
        _host->GetExtension = &OnGetExtension;
        _host->RequestRestart = &OnRequestRestart;
        _host->RequestProcess = &OnRequestProcess;
        _host->RequestCallback = &OnRequestCallback;

        byte* id = NativeText.Permanent(template.ClassId);
        _plugin = factory->CreatePlugin(factory, _host, id);
        if (_plugin == null || _plugin->Init(_plugin) == 0)
        {
            throw new InvalidDataException("CLAP plugin could not be created.");
        }

        _params = (ClapPluginParams*)_plugin->GetExtension(_plugin, ExtParams);
        _state = (ClapPluginState*)_plugin->GetExtension(_plugin, ExtState);
        _audioPorts = (ClapPluginAudioPorts*)_plugin->GetExtension(_plugin, ExtAudioPorts);
        _latency = (ClapPluginLatency*)_plugin->GetExtension(_plugin, ExtLatency);
        ClapPluginNotePorts* notePorts = (ClapPluginNotePorts*)_plugin->GetExtension(_plugin, ExtNotePorts);
        ClapNotePortInfo notePort = default;
        if (notePorts != null && notePorts->Count(_plugin, 1) > 0 && notePorts->Get(_plugin, 0, 1, &notePort) != 0 && notePort.SupportedDialects != 0)
        {
            _noteDialects = notePort.SupportedDialects;
        }

        _gui = (ClapPluginGui*)_plugin->GetExtension(_plugin, ExtGui);

        _process = Alloc<ClapProcess>();
        _transport = Alloc<ClapEventTransport>();
        _inEvents = Alloc<ClapInputEvents>();
        _inEvents->Context = (void*)GCHandle.ToIntPtr(_self);
        _inEvents->Size = &OnEventsSize;
        _inEvents->Get = &OnEventsGet;
        _outEvents = Alloc<ClapOutputEvents>();
        _outEvents->Context = (void*)GCHandle.ToIntPtr(_self);
        _outEvents->TryPush = &OnEventsTryPush;
        _eventStorage = (byte*)NativeMemory.AllocZeroed((nuint)(MaximumEvents * EventSlotSize));
        _eventPointers = (ClapEventHeader**)NativeMemory.AllocZeroed((nuint)(MaximumEvents * sizeof(void*)));
        _inputBuffers = (ClapAudioBuffer*)NativeMemory.AllocZeroed((nuint)(MaximumPorts * sizeof(ClapAudioBuffer)));
        _outputBuffers = (ClapAudioBuffer*)NativeMemory.AllocZeroed((nuint)(MaximumPorts * sizeof(ClapAudioBuffer)));
        _channelPointers = (float**)NativeMemory.AllocZeroed((nuint)(2 * MaximumPorts * MaximumChannels * sizeof(void*)));

        _description = new PluginDescription
        {
            Format = PluginFormat.Clap,
            Path = template.Path,
            ClassId = template.ClassId,
            Name = template.Name,
            Vendor = template.Vendor,
            Version = template.Version,
            Category = template.Category,
            Kind = template.Kind,
        };
        ReadPorts();
        ReadParameters();
        _description.LatencySamples = _latency != null ? (int)_latency->Get(_plugin) : 0;
        _description.HasEditor = _gui != null && (OperatingSystem.IsWindows() ? _gui->IsApiSupported(_plugin, ApiWin32, 0) != 0 : false);
    }

    public override PluginDescription Description => _description;

    public override bool CanResizeEditor => _gui != null && _isEditorOpen && _gui->CanResize(_plugin) != 0;

    public override void Activate(double sampleRate, int maximumFrames)
    {
        if (_isActive)
        {
            Deactivate();
        }

        AllocateAudio(maximumFrames);
        _lastSampleRate = sampleRate;
        if (_plugin->Activate(_plugin, sampleRate, 1, (uint)maximumFrames) == 0)
        {
            throw new InvalidOperationException("CLAP plugin refused to activate.");
        }

        _isActive = true;
        _description.LatencySamples = _latency != null ? (int)_latency->Get(_plugin) : 0;
        Gate.Open();
    }

    public override void Deactivate()
    {
        if (!_isActive)
        {
            return;
        }

        // stop_processing gehört in den Audio-Thread: dort erledigen lassen, kurz warten.
        _stopRequested = true;
        long deadline = Environment.TickCount64 + 500;
        while (_isProcessing && Environment.TickCount64 < deadline)
        {
            Thread.Sleep(1);
        }

        Gate.Close();
        if (_isProcessing)
        {
            _plugin->StopProcessing(_plugin);
            _isProcessing = false;
        }

        _plugin->Deactivate(_plugin);
        _isActive = false;
        _stopRequested = false;
    }

    /// <summary>Audio-Thread im Leerlauf: angeforderte Pause erledigen.</summary>
    public override void AudioThreadIdle()
    {
        if (_stopRequested && _isProcessing && Gate.TryEnter())
        {
            try
            {
                _plugin->StopProcessing(_plugin);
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
        if (_state == null)
        {
            return [];
        }

        MemoryStream memory = new();
        GCHandle handle = GCHandle.Alloc(memory);
        try
        {
            ClapOStream stream = new() { Context = (void*)GCHandle.ToIntPtr(handle), Write = &OnStreamWrite };
            return _state->Save(_plugin, &stream) != 0 ? memory.ToArray() : [];
        }
        finally
        {
            handle.Free();
        }
    }

    public override void LoadState(byte[] state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (_state == null || state.Length == 0)
        {
            return;
        }

        StreamReaderState reader = new(state);
        GCHandle handle = GCHandle.Alloc(reader);
        Gate.Close();
        try
        {
            ClapIStream stream = new() { Context = (void*)GCHandle.ToIntPtr(handle), Read = &OnStreamRead };
            _state->Load(_plugin, &stream);
        }
        finally
        {
            handle.Free();
            if (_isActive)
            {
                Gate.Open();
            }
        }
    }

    public override string ValueToText(uint parameterId, double value)
    {
        if (_params == null || _params->ValueToText == null)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        byte* buffer = stackalloc byte[256];
        buffer[0] = 0;
        return _params->ValueToText(_plugin, parameterId, value, buffer, 256) != 0
            ? NativeText.FromUtf8(buffer, 256)
            : value.ToString("0.###", CultureInfo.InvariantCulture);
    }

    public override bool AttachEditor(IntPtr parentWindow, out int width, out int height)
    {
        width = 0;
        height = 0;
        byte* api = OperatingSystem.IsWindows() ? ApiWin32 : ApiX11;
        if (_gui == null || _gui->IsApiSupported(_plugin, api, 0) == 0 || _gui->Create(_plugin, api, 0) == 0)
        {
            return false;
        }

        uint guiWidth = 640;
        uint guiHeight = 400;
        _gui->GetSize(_plugin, &guiWidth, &guiHeight);
        ClapWindow window = new() { Api = api, Handle = parentWindow };
        if (_gui->SetParent(_plugin, &window) == 0)
        {
            _gui->Destroy(_plugin);
            return false;
        }

        _gui->Show(_plugin);
        _isEditorOpen = true;
        width = (int)guiWidth;
        height = (int)guiHeight;
        return true;
    }

    public override void ResizeEditor(int width, int height)
    {
        if (_gui == null || !_isEditorOpen)
        {
            return;
        }

        uint adjustedWidth = (uint)Math.Max(1, width);
        uint adjustedHeight = (uint)Math.Max(1, height);
        _gui->AdjustSize(_plugin, &adjustedWidth, &adjustedHeight);
        _gui->SetSize(_plugin, adjustedWidth, adjustedHeight);
    }

    public override void DetachEditor()
    {
        if (_gui == null || !_isEditorOpen)
        {
            return;
        }

        _isEditorOpen = false;
        _gui->Hide(_plugin);
        _gui->Destroy(_plugin);
    }

    public override void Idle()
    {
        while (_mainThreadWork.TryDequeue(out Action? work))
        {
            work();
        }

        while (_editsFromAudio.TryDequeue(out PluginParameterChange edit))
        {
            RaiseParameterEdited(edit.Id, edit.Value, edit.Offset switch { -1 => 1, -2 => 2, _ => 0 });
        }

        if (_callbackRequested)
        {
            _callbackRequested = false;
            _plugin->OnMainThread(_plugin);
        }

        if (_flushRequested && !_isProcessing && _params != null && _params->Flush != null)
        {
            _flushRequested = false;
            _eventCount = 0;
            _params->Flush(_plugin, _inEvents, _outEvents);
            while (_editsFromAudio.TryDequeue(out PluginParameterChange edit))
            {
                RaiseParameterEdited(edit.Id, edit.Value, edit.Offset switch { -1 => 1, -2 => 2, _ => 0 });
            }
        }

        if (_restartRequested && _isActive)
        {
            _restartRequested = false;
            double sampleRate = _lastSampleRate;
            Deactivate();
            Activate(sampleRate, _maximumFrames);
            RaiseDescriptionChanged();
        }
    }

    private double _lastSampleRate = 48_000;

    protected override void ProcessCore(ref ProcessRequest request)
    {
        if (!_isActive || request.Frames <= 0)
        {
            ClearOutput(ref request);
            return;
        }

        if (!_isProcessing)
        {
            _threads.AudioThreadId = Environment.CurrentManagedThreadId;
            _isProcessing = _plugin->StartProcessing(_plugin) != 0;
            if (!_isProcessing)
            {
                ClearOutput(ref request);
                return;
            }
        }

        int frames = Math.Min(request.Frames, _maximumFrames);
        FillTransport(request.Transport, frames);
        BuildEvents(ref request);

        // Eingänge
        for (uint port = 0; port < _inputPortCount; port++)
        {
            ClapAudioBuffer* buffer = &_inputBuffers[port];
            for (uint channel = 0; channel < buffer->ChannelCount; channel++)
            {
                float* destination = buffer->Data32[channel];
                if ((int)port == _mainInputPort)
                {
                    if (buffer->ChannelCount == 1)
                    {
                        for (int frame = 0; frame < frames; frame++)
                        {
                            destination[frame] = 0.5f * (request.InputLeft[frame] + request.InputRight[frame]);
                        }
                    }
                    else
                    {
                        Buffer.MemoryCopy(channel == 0 ? request.InputLeft : channel == 1 ? request.InputRight : request.InputLeft, destination, frames * sizeof(float), frames * sizeof(float));
                    }
                }
                else
                {
                    new Span<float>(destination, frames).Clear();
                }
            }
        }

        _process->SteadyTime = _steadyTime;
        _process->FramesCount = (uint)frames;
        _process->Transport = _transport;
        _process->AudioInputs = _inputPortCount > 0 ? _inputBuffers : null;
        _process->AudioOutputs = _outputBuffers;
        _process->AudioInputsCount = _inputPortCount;
        _process->AudioOutputsCount = _outputPortCount;
        _process->InEvents = _inEvents;
        _process->OutEvents = _outEvents;
        _plugin->Process(_plugin, _process);
        _steadyTime += frames;

        if (_outputPortCount > 0)
        {
            ClapAudioBuffer* output = &_outputBuffers[_mainOutputPort];
            float* left = output->Data32[0];
            float* right = output->ChannelCount > 1 ? output->Data32[1] : left;
            Buffer.MemoryCopy(left, request.OutputLeft, frames * sizeof(float), frames * sizeof(float));
            Buffer.MemoryCopy(right, request.OutputRight, frames * sizeof(float), frames * sizeof(float));
        }
        else
        {
            ClearOutput(ref request);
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

        _plugin->Destroy(_plugin);
        NativeMemory.Free(_eventStorage);
        NativeMemory.Free(_eventPointers);
        NativeMemory.Free(_inputBuffers);
        NativeMemory.Free(_outputBuffers);
        NativeMemory.Free(_channelPointers);
        if (_audioMemory != null)
        {
            NativeMemory.Free(_audioMemory);
        }

        NativeMemory.Free(_process);
        NativeMemory.Free(_transport);
        NativeMemory.Free(_inEvents);
        NativeMemory.Free(_outEvents);
        NativeMemory.Free(_host);
        _self.Free();
    }

    private static T* Alloc<T>()
        where T : unmanaged => (T*)NativeMemory.AllocZeroed((nuint)sizeof(T));

    private static ClapHostedPlugin? From(ClapHost* host)
        => host == null || host->HostData == null ? null : GCHandle.FromIntPtr((IntPtr)host->HostData).Target as ClapHostedPlugin;

    private static ClapHostedPlugin? FromContext(void* context)
        => context == null ? null : GCHandle.FromIntPtr((IntPtr)context).Target as ClapHostedPlugin;

    private static void ClearOutput(ref ProcessRequest request)
    {
        new Span<float>(request.OutputLeft, request.Frames).Clear();
        new Span<float>(request.OutputRight, request.Frames).Clear();
    }

    private void ReadPorts()
    {
        _inputPortCount = _audioPorts != null ? Math.Min(MaximumPorts, _audioPorts->Count(_plugin, 1)) : (_description.Kind == PluginKind.Instrument ? 0u : 1u);
        _outputPortCount = _audioPorts != null ? Math.Min(MaximumPorts, _audioPorts->Count(_plugin, 0)) : 1u;
        float** pointers = _channelPointers;
        for (int direction = 0; direction < 2; direction++)
        {
            bool isInput = direction == 0;
            uint count = isInput ? _inputPortCount : _outputPortCount;
            ClapAudioBuffer* buffers = isInput ? _inputBuffers : _outputBuffers;
            for (uint port = 0; port < count; port++)
            {
                uint channels = 2;
                bool isMain = port == 0;
                if (_audioPorts != null)
                {
                    ClapAudioPortInfo info = default;
                    if (_audioPorts->Get(_plugin, port, isInput ? (byte)1 : (byte)0, &info) != 0)
                    {
                        channels = Math.Clamp(info.ChannelCount, 1, MaximumChannels);
                        isMain = (info.Flags & 1) != 0;
                    }
                }

                if (isMain && isInput && _mainInputPort < 0)
                {
                    _mainInputPort = (int)port;
                }
                else if (isMain && !isInput)
                {
                    _mainOutputPort = (int)port;
                }

                buffers[port].ChannelCount = channels;
                buffers[port].Data32 = pointers;
                pointers += MaximumChannels;
                if (isInput && port == _mainInputPort)
                {
                    _description.InputChannels = (int)channels;
                }
                else if (!isInput && port == _mainOutputPort)
                {
                    _description.OutputChannels = (int)channels;
                }
            }
        }

        if (_inputPortCount > 0 && _mainInputPort < 0)
        {
            _mainInputPort = 0;
            _description.InputChannels = (int)_inputBuffers[0].ChannelCount;
        }

        if (_inputPortCount == 0 && _description.Kind == PluginKind.Effect)
        {
            _description.Kind = PluginKind.Instrument;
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
        for (uint port = 0; port < _inputPortCount; port++)
        {
            totalChannels += (int)_inputBuffers[port].ChannelCount;
        }

        for (uint port = 0; port < _outputPortCount; port++)
        {
            totalChannels += (int)_outputBuffers[port].ChannelCount;
        }

        _audioMemory = (float*)NativeMemory.AllocZeroed((nuint)(Math.Max(1, totalChannels) * maximumFrames * sizeof(float)));
        float* next = _audioMemory;
        for (uint port = 0; port < _inputPortCount; port++)
        {
            for (uint channel = 0; channel < _inputBuffers[port].ChannelCount; channel++)
            {
                _inputBuffers[port].Data32[channel] = next;
                next += maximumFrames;
            }
        }

        for (uint port = 0; port < _outputPortCount; port++)
        {
            for (uint channel = 0; channel < _outputBuffers[port].ChannelCount; channel++)
            {
                _outputBuffers[port].Data32[channel] = next;
                next += maximumFrames;
            }
        }
    }

    private void ReadParameters()
    {
        _description.Parameters.Clear();
        if (_params == null)
        {
            return;
        }

        uint count = _params->Count(_plugin);
        for (uint index = 0; index < count; index++)
        {
            ClapParamInfo info = default;
            if (_params->GetInfo(_plugin, index, &info) == 0)
            {
                continue;
            }

            bool isStepped = (info.Flags & ClapParamInfo.IsStepped) != 0;
            _description.Parameters.Add(new PluginParameterDescription
            {
                Id = info.Id,
                Name = NativeText.FromUtf8(info.Name, 256),
                Group = NativeText.FromUtf8(info.Module, 1024),
                Minimum = info.MinValue,
                Maximum = info.MaxValue,
                DefaultValue = info.DefaultValue,
                StepCount = isStepped ? (int)Math.Round(info.MaxValue - info.MinValue) : 0,
                IsAutomatable = (info.Flags & ClapParamInfo.IsAutomatable) != 0,
                IsHidden = (info.Flags & ClapParamInfo.IsHidden) != 0,
                IsReadOnly = (info.Flags & ClapParamInfo.IsReadOnly) != 0,
                IsBypass = (info.Flags & ClapParamInfo.IsBypass) != 0,
            });
        }
    }

    private void FillTransport(in PluginTransport transport, int frames)
    {
        _ = frames;
        *_transport = default;
        _transport->Header.Size = (uint)sizeof(ClapEventTransport);
        _transport->Header.Type = 9;
        _transport->Flags = ClapEventTransport.HasTempo | ClapEventTransport.HasBeatsTimeline | ClapEventTransport.HasSecondsTimeline | ClapEventTransport.HasTimeSignature
            | (transport.IsPlaying ? ClapEventTransport.IsPlaying : 0);
        _transport->Tempo = transport.Tempo > 0 ? transport.Tempo : 120.0;
        _transport->SongPositionBeats = (long)(transport.BeatPosition * ClapEventTransport.BeatTimeFactor);
        _transport->SongPositionSeconds = (long)(transport.BeatPosition * 60.0 / _transport->Tempo * ClapEventTransport.SecondsTimeFactor);
        int numerator = Math.Max(1, transport.TimeSignatureNumerator);
        int denominator = Math.Max(1, transport.TimeSignatureDenominator);
        double beatsPerBar = numerator * 4.0 / denominator;
        double bar = Math.Floor(transport.BeatPosition / beatsPerBar);
        _transport->BarNumber = (int)bar;
        _transport->BarStart = (long)(bar * beatsPerBar * ClapEventTransport.BeatTimeFactor);
        _transport->TimeSignatureNumerator = (ushort)numerator;
        _transport->TimeSignatureDenominator = (ushort)denominator;
    }

    // Ereignisse und Parameter nach Sample zusammenführen.
    private void BuildEvents(ref ProcessRequest request)
    {
        _eventCount = 0;
        ReadOnlySpan<PluginEvent> events = request.Events;
        ReadOnlySpan<PluginParameterChange> parameters = request.ParameterChanges;
        int eventIndex = 0;
        int parameterIndex = 0;
        while ((eventIndex < events.Length || parameterIndex < parameters.Length) && _eventCount < MaximumEvents - 128)
        {
            bool takeParameter = parameterIndex < parameters.Length
                && (eventIndex >= events.Length || parameters[parameterIndex].Offset <= events[eventIndex].Offset);
            if (takeParameter)
            {
                PluginParameterChange change = parameters[parameterIndex++];
                ClapEventParamValue* value = (ClapEventParamValue*)NextEventSlot();
                *value = default;
                value->Header = Header((uint)sizeof(ClapEventParamValue), change.Offset, ClapEventHeader.ParamValue);
                value->ParamId = change.Id;
                value->NoteId = -1;
                value->PortIndex = -1;
                value->Channel = -1;
                value->Key = -1;
                value->Value = change.Value;
                continue;
            }

            PluginEvent pluginEvent = events[eventIndex++];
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
                case PluginEvent.Controller when SpeaksMidi2:
                    AddMidi2(pluginEvent.Offset, UniversalMidiPacket.ControlChange(0, pluginEvent.Number, MidiScaling.FromUnit32(pluginEvent.Value)));
                    break;
                case PluginEvent.PitchBend when SpeaksMidi2:
                    AddMidi2(pluginEvent.Offset, UniversalMidiPacket.PitchBend(0, MidiScaling.FromBipolar32(pluginEvent.Value)));
                    break;
                case PluginEvent.ChannelPressure when SpeaksMidi2:
                    AddMidi2(pluginEvent.Offset, UniversalMidiPacket.ChannelPressure(0, MidiScaling.FromUnit32(pluginEvent.Value)));
                    break;
                case PluginEvent.PolyPressure when SpeaksMidi2:
                    AddMidi2(pluginEvent.Offset, UniversalMidiPacket.PolyPressure(0, pluginEvent.Number, MidiScaling.FromUnit32(pluginEvent.Value)));
                    break;
                case PluginEvent.Controller:
                    AddMidi(pluginEvent.Offset, 0xB0, (byte)Math.Clamp((int)pluginEvent.Number, 0, 127), (byte)Math.Clamp((int)Math.Round(pluginEvent.Value * 127), 0, 127));
                    break;
                case PluginEvent.PitchBend:
                    int bend = Math.Clamp((int)Math.Round((pluginEvent.Value + 1.0) * 8192.0), 0, 16_383);
                    AddMidi(pluginEvent.Offset, 0xE0, (byte)(bend & 0x7F), (byte)(bend >> 7));
                    break;
                case PluginEvent.ChannelPressure:
                    AddMidi(pluginEvent.Offset, 0xD0, (byte)Math.Clamp((int)Math.Round(pluginEvent.Value * 127), 0, 127), 0);
                    break;
                case PluginEvent.PolyPressure:
                    AddMidi(pluginEvent.Offset, 0xA0, (byte)Math.Clamp((int)pluginEvent.Number, 0, 127), (byte)Math.Clamp((int)Math.Round(pluginEvent.Value * 127), 0, 127));
                    break;
            }
        }
    }

    private void AddMidi(int offset, byte status, byte data1, byte data2)
    {
        ClapEventMidi* midi = (ClapEventMidi*)NextEventSlot();
        *midi = default;
        midi->Header = Header((uint)sizeof(ClapEventMidi), offset, ClapEventHeader.Midi);
        midi->Data[0] = status;
        midi->Data[1] = data1;
        midi->Data[2] = data2;
    }

    // Regler in voller Auflösung, wenn das Plugin MIDI 2.0 versteht.
    private bool SpeaksMidi2 => (_noteDialects & ClapNotePortInfo.Midi2) != 0;

    // Noten im CLAP-eigenen Format, sonst als MIDI 2.0 oder MIDI 1.0.
    private bool SpeaksClapNotes => (_noteDialects & ClapNotePortInfo.Clap) != 0 || (_noteDialects & (ClapNotePortInfo.Midi | ClapNotePortInfo.Midi2)) == 0;

    private void AddMidi2(int offset, in UniversalMidiPacket packet)
    {
        ClapEventMidi2* midi = (ClapEventMidi2*)NextEventSlot();
        *midi = default;
        midi->Header = Header((uint)sizeof(ClapEventMidi2), offset, ClapEventHeader.Midi2);
        midi->Data[0] = packet.Word0;
        midi->Data[1] = packet.Word1;
    }

    private void AddExpression(int offset, short type, short key, float value)
    {
        if (!SpeaksClapNotes)
        {
            if (SpeaksMidi2)
            {
                AddMidi2(offset, type switch
                {
                    PluginEvent.NotePitch => UniversalMidiPacket.PerNotePitchBend(0, key, MidiScaling.FromBipolar32(value / 48.0)),
                    PluginEvent.NoteTimbre => UniversalMidiPacket.RegisteredPerNoteController(0, key, PerNoteControllers.Brightness, MidiScaling.FromUnit32(value < 0f ? 0.5 : value)),
                    PluginEvent.NoteVolume => UniversalMidiPacket.RegisteredPerNoteController(0, key, PerNoteControllers.Expression, MidiScaling.FromUnit32(value)),
                    _ => UniversalMidiPacket.RegisteredPerNoteController(0, key, PerNoteControllers.Pan, MidiScaling.FromBipolar32(value)),
                });
            }

            return;
        }

        ClapEventNoteExpression* expression = (ClapEventNoteExpression*)NextEventSlot();
        *expression = default;
        expression->Header = Header((uint)sizeof(ClapEventNoteExpression), offset, ClapEventHeader.NoteExpression);
        (expression->ExpressionId, expression->Value) = type switch
        {
            PluginEvent.NotePitch => (ClapEventNoteExpression.Tuning, Math.Clamp(value, -120.0, 120.0)),
            PluginEvent.NoteTimbre => (ClapEventNoteExpression.Brightness, value < 0f ? 0.5 : value),
            PluginEvent.NoteVolume => (ClapEventNoteExpression.Volume, Math.Max(1e-4, value)),
            _ => (ClapEventNoteExpression.Pan, (value + 1.0) * 0.5),
        };
        expression->NoteId = -1;
        expression->PortIndex = 0;
        expression->Channel = 0;
        expression->Key = key;
    }

    private void AddNote(int offset, bool isOn, short key, float velocity)
    {
        if ((uint)key >= 128)
        {
            return;
        }

        _heldKeys[key] = isOn;
        if (!SpeaksClapNotes)
        {
            if (SpeaksMidi2)
            {
                AddMidi2(offset, isOn ? UniversalMidiPacket.NoteOn(0, key, MidiScaling.FromUnit16(velocity)) : UniversalMidiPacket.NoteOff(0, key, MidiScaling.FromUnit16(velocity)));
            }
            else
            {
                AddMidi(offset, (byte)(isOn ? 0x90 : 0x80), (byte)key, (byte)Math.Clamp((int)Math.Round(velocity * 127), isOn ? 1 : 0, 127));
            }

            AddHeldExpression(offset, isOn, key);
            return;
        }

        ClapEventNote* note = (ClapEventNote*)NextEventSlot();
        *note = default;
        note->Header = Header((uint)sizeof(ClapEventNote), offset, isOn ? ClapEventHeader.NoteOn : ClapEventHeader.NoteOff);
        note->NoteId = -1;
        note->PortIndex = 0;
        note->Channel = 0;
        note->Key = key;
        note->Velocity = velocity;
        AddHeldExpression(offset, isOn, key);
    }

    private void AddHeldExpression(int offset, bool isOn, short key)
    {
        for (short type = NoteExpressionMemory.Kinds.First; isOn && type <= NoteExpressionMemory.Kinds.Last; type++)
        {
            if (_expression.TryGet(type, key, out float value))
            {
                AddExpression(offset, type, key, value);
            }
        }
    }

    private static ClapEventHeader Header(uint size, int offset, ushort type)
        => new() { Size = size, Time = (uint)Math.Max(0, offset), SpaceId = 0, Type = type, Flags = 0 };

    private byte* NextEventSlot()
    {
        byte* slot = _eventStorage + (_eventCount * EventSlotSize);
        _eventPointers[_eventCount] = (ClapEventHeader*)slot;
        _eventCount++;
        return slot;
    }

    private sealed class StreamReaderState(byte[] data)
    {
        public byte[] Data { get; } = data;

        public int Position { get; set; }
    }

    // ── Rückrufe ───────────────────────────────────────────────────────────────────────────────────────────────

    [UnmanagedCallersOnly]
    private static void* OnGetExtension(ClapHost* host, byte* id)
    {
        string name = NativeText.FromUtf8(id);
        return name switch
        {
            "clap.log" => HostLog,
            "clap.thread-check" => HostThreadCheck,
            "clap.params" => HostParams,
            "clap.latency" => HostLatency,
            "clap.gui" => HostGui,
            "clap.state" => HostState,
            "clap.audio-ports" => HostAudioPorts,
            _ => null,
        };
    }

    [UnmanagedCallersOnly]
    private static void OnRequestRestart(ClapHost* host)
    {
        if (From(host) is ClapHostedPlugin plugin)
        {
            plugin._restartRequested = true;
        }
    }

    [UnmanagedCallersOnly]
    private static void OnRequestProcess(ClapHost* host)
    {
    }

    [UnmanagedCallersOnly]
    private static void OnRequestCallback(ClapHost* host)
    {
        if (From(host) is ClapHostedPlugin plugin)
        {
            plugin._callbackRequested = true;
        }
    }

    [UnmanagedCallersOnly]
    private static void OnLog(ClapHost* host, int severity, byte* message)
    {
        if (From(host) is ClapHostedPlugin plugin)
        {
            string text = NativeText.FromUtf8(message);
            plugin._mainThreadWork.Enqueue(() => plugin.RaiseLog(text));
        }
    }

    [UnmanagedCallersOnly]
    private static byte OnIsMainThread(ClapHost* host)
        => From(host) is ClapHostedPlugin plugin && plugin._threads.MainThreadId == Environment.CurrentManagedThreadId ? (byte)1 : (byte)0;

    [UnmanagedCallersOnly]
    private static byte OnIsAudioThread(ClapHost* host)
        => From(host) is ClapHostedPlugin plugin && plugin._threads.AudioThreadId == Environment.CurrentManagedThreadId ? (byte)1 : (byte)0;

    [UnmanagedCallersOnly]
    private static void OnParamsRescan(ClapHost* host, uint flags)
    {
        if (From(host) is ClapHostedPlugin plugin)
        {
            plugin._mainThreadWork.Enqueue(() =>
            {
                plugin.ReadParameters();
                plugin.RaiseDescriptionChanged();
            });
        }
    }

    [UnmanagedCallersOnly]
    private static void OnParamsClear(ClapHost* host, uint parameterId, uint flags)
    {
    }

    [UnmanagedCallersOnly]
    private static void OnRequestFlush(ClapHost* host)
    {
        if (From(host) is ClapHostedPlugin plugin)
        {
            plugin._flushRequested = true;
        }
    }

    [UnmanagedCallersOnly]
    private static void OnLatencyChanged(ClapHost* host)
    {
        if (From(host) is ClapHostedPlugin plugin)
        {
            plugin._mainThreadWork.Enqueue(() =>
            {
                plugin._description.LatencySamples = plugin._latency != null ? (int)plugin._latency->Get(plugin._plugin) : 0;
                plugin.RaiseDescriptionChanged();
            });
        }
    }

    [UnmanagedCallersOnly]
    private static void OnResizeHintsChanged(ClapHost* host)
    {
    }

    [UnmanagedCallersOnly]
    private static byte OnRequestResize(ClapHost* host, uint width, uint height)
    {
        if (From(host) is ClapHostedPlugin plugin)
        {
            plugin._mainThreadWork.Enqueue(() => plugin.RaiseEditorResize((int)width, (int)height));
            return 1;
        }

        return 0;
    }

    [UnmanagedCallersOnly]
    private static byte OnRequestShowHide(ClapHost* host) => 0;

    [UnmanagedCallersOnly]
    private static void OnGuiClosed(ClapHost* host, byte wasDestroyed)
    {
        if (From(host) is ClapHostedPlugin plugin)
        {
            plugin._mainThreadWork.Enqueue(plugin.RaiseEditorClosed);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnMarkDirty(ClapHost* host)
    {
    }

    [UnmanagedCallersOnly]
    private static byte OnIsRescanFlagSupported(ClapHost* host, uint flag) => 0;

    [UnmanagedCallersOnly]
    private static void OnAudioPortsRescan(ClapHost* host, uint flags)
    {
    }

    [UnmanagedCallersOnly]
    private static uint OnEventsSize(ClapInputEvents* list) => FromContext(list->Context) is ClapHostedPlugin plugin ? (uint)plugin._eventCount : 0u;

    [UnmanagedCallersOnly]
    private static ClapEventHeader* OnEventsGet(ClapInputEvents* list, uint index)
        => FromContext(list->Context) is ClapHostedPlugin plugin && index < (uint)plugin._eventCount ? plugin._eventPointers[index] : null;

    [UnmanagedCallersOnly]
    private static byte OnEventsTryPush(ClapOutputEvents* list, ClapEventHeader* header)
    {
        if (FromContext(list->Context) is not ClapHostedPlugin plugin || header == null || header->SpaceId != 0)
        {
            return 1;
        }

        switch (header->Type)
        {
            case ClapEventHeader.ParamValue:
                ClapEventParamValue* value = (ClapEventParamValue*)header;
                plugin._editsFromAudio.TryEnqueue(new PluginParameterChange(value->ParamId, 0, value->Value));
                break;
            case ClapEventHeader.ParamGestureBegin:
                plugin._editsFromAudio.TryEnqueue(new PluginParameterChange(((ClapEventParamGesture*)header)->ParamId, -1, 0));
                break;
            case ClapEventHeader.ParamGestureEnd:
                plugin._editsFromAudio.TryEnqueue(new PluginParameterChange(((ClapEventParamGesture*)header)->ParamId, -2, 0));
                break;
        }

        return 1;
    }

    [UnmanagedCallersOnly]
    private static long OnStreamWrite(ClapOStream* stream, void* buffer, ulong size)
    {
        if (GCHandle.FromIntPtr((IntPtr)stream->Context).Target is not MemoryStream memory)
        {
            return -1;
        }

        memory.Write(new ReadOnlySpan<byte>(buffer, (int)Math.Min(size, int.MaxValue)));
        return (long)size;
    }

    [UnmanagedCallersOnly]
    private static long OnStreamRead(ClapIStream* stream, void* buffer, ulong size)
    {
        if (GCHandle.FromIntPtr((IntPtr)stream->Context).Target is not StreamReaderState reader)
        {
            return -1;
        }

        int count = (int)Math.Min(size, (ulong)(reader.Data.Length - reader.Position));
        reader.Data.AsSpan(reader.Position, count).CopyTo(new Span<byte>(buffer, count));
        reader.Position += count;
        return count;
    }
}
