using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.PluginInterop;

namespace AF.Mixer.Plugins;

/// <summary>Ein Instrument-Plugin als Klangerzeuger einer Spur (Noten und Regler über die Sandbox).</summary>
public sealed class PluginInstrument : IInstrument, IBlockInstrument, ILatencyReporting, IExternalParameterTarget, IStatefulProcessor, IParameterTextProvider, IDisposable
{
    private const int MaximumEvents = 512;

    private readonly Dictionary<string, int> _indexByIdentifier;
    private readonly uint[] _parameterIds;
    private readonly double[] _sentValues;
    private readonly PluginParameterChange[] _changes;
    private readonly PluginEvent[] _events = new PluginEvent[MaximumEvents];
    private readonly MidiEvent[] _pendingEvents = new MidiEvent[MaximumEvents];
    private readonly Dictionary<(int Index, long Value), string> _textCache = [];
    private readonly Guid _ownerKey;
    private readonly bool _isOffline;
    private float[] _silence = new float[512];
    private int _pendingCount;
    private int _changeCount;
    private string? _pendingState;
    private bool _isDisposed;
    private long _previewPosition;
    private double _sampleRate = 48_000;

    /// <summary>Erzeugt das Instrument (Sandbox startet mit <see cref="Prepare"/>).</summary>
    public PluginInstrument(PluginDescription plugin, Guid ownerKey, bool isOffline)
    {
        ArgumentNullException.ThrowIfNull(plugin);
        Plugin = plugin;
        _ownerKey = ownerKey;
        _isOffline = isOffline;
        IReadOnlyList<EffectParameterInfo> infos = PluginParameters.Infos(plugin, out uint[] ids);
        _parameterIds = ids;
        _indexByIdentifier = infos.Select((info, index) => (info.Identifier, index)).ToDictionary(pair => pair.Identifier, pair => pair.index, StringComparer.Ordinal);
        _sentValues = [.. ids.Select(_ => double.NaN)];
        _changes = new PluginParameterChange[Math.Max(1, ids.Length)];
        Sandbox = isOffline ? new PluginSandbox(plugin, isOffline: true) : PluginInstancePool.Acquire(ownerKey, plugin, this);
        if (isOffline && PluginInstancePool.Live(ownerKey) is PluginSandbox live && live.GetState() is { Length: > 0 } liveState)
        {
            _pendingState = Convert.ToBase64String(liveState);
        }
    }

    /// <summary>Beschreibung.</summary>
    public PluginDescription Plugin { get; }

    /// <summary>Sandbox.</summary>
    public PluginSandbox Sandbox { get; }

    /// <inheritdoc />
    public int LatencySamples => Sandbox.LatencySamples;

    /// <inheritdoc />
    public string? FormatParameter(int parameterIndex, double value)
    {
        if ((uint)parameterIndex >= (uint)_parameterIds.Length)
        {
            return null;
        }

        (int, long) key = (parameterIndex, (long)Math.Round(value * 10_000));
        if (_textCache.TryGetValue(key, out string? cached))
        {
            return cached;
        }

        string? text = Sandbox.ValueText(_parameterIds[parameterIndex], value);
        if (text is not null)
        {
            if (_textCache.Count > 4_096)
            {
                _textCache.Clear();
            }

            _textCache[key] = text;
        }

        return text;
    }

    /// <inheritdoc />
    public void Prepare(double sampleRate, int maximumBlockSize)
    {
        _sampleRate = sampleRate;
        if (_silence.Length < maximumBlockSize)
        {
            _silence = new float[maximumBlockSize];
        }

        void ApplyPendingState()
        {
            if (_pendingState is { Length: > 0 } state)
            {
                try
                {
                    Sandbox.SetState(Convert.FromBase64String(state));
                }
                catch (FormatException)
                {
                }
            }
        }

        if (!_isOffline)
        {
            // Live: nicht auf das Laden warten (das Plugin kann Sekunden brauchen) – die Oberfläche bleibt bedienbar.
            _ = Sandbox.StartInBackground(sampleRate, maximumBlockSize, ApplyPendingState);
        }
        else
        {
            try
            {
                Sandbox.EnsureStarted(sampleRate, maximumBlockSize);
                ApplyPendingState();
            }
            catch (PluginLoadException)
            {
            }
        }

        Array.Fill(_sentValues, double.NaN);
    }

    /// <inheritdoc />
    public void HandleEvent(in MidiEvent midiEvent)
    {
        // Nur für das Vorhören (Teilblöcke): Ereignisse sammeln, mit dem nächsten Render senden.
        if (_pendingCount < MaximumEvents)
        {
            _pendingEvents[_pendingCount++] = midiEvent with { SampleOffset = 0 };
        }
    }

    /// <inheritdoc />
    public void Render(Span<float> leftChannel, Span<float> rightChannel)
    {
        ReadOnlySpan<MidiEvent> events = _pendingEvents.AsSpan(0, _pendingCount);
        RenderBlock(events, leftChannel, rightChannel, new EffectTiming(_sampleRate, _sampleRate / 2.0, _previewPosition, false));
        _pendingCount = 0;
        _previewPosition += leftChannel.Length;
    }

    /// <inheritdoc />
    public void RenderBlock(ReadOnlySpan<MidiEvent> events, Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        int eventCount = 0;
        foreach (MidiEvent midiEvent in events)
        {
            if (eventCount >= MaximumEvents)
            {
                break;
            }

            if (midiEvent.EventType == MidiEventType.ParameterLock)
            {
                // Parameter-Locks gelten nur für AF Pads.
                continue;
            }

            int offset = midiEvent.SampleOffset;
            _events[eventCount++] = midiEvent.EventType switch
            {
                MidiEventType.NoteOn when midiEvent.Velocity > 0 => new PluginEvent(offset, PluginEvent.NoteOn, (short)midiEvent.NoteNumber, midiEvent.Velocity),
                MidiEventType.NoteOn or MidiEventType.NoteOff => new PluginEvent(offset, PluginEvent.NoteOff, (short)midiEvent.NoteNumber, midiEvent.Velocity),
                MidiEventType.AllNotesOff => new PluginEvent(offset, PluginEvent.AllNotesOff, 0, 0f),
                MidiEventType.SustainPedal => new PluginEvent(offset, PluginEvent.Controller, 64, midiEvent.Velocity),
                MidiEventType.Breath => new PluginEvent(offset, PluginEvent.Controller, 2, midiEvent.Velocity),
                MidiEventType.Slide => new PluginEvent(offset, PluginEvent.Controller, 74, midiEvent.Velocity),
                MidiEventType.Expression => new PluginEvent(offset, PluginEvent.Controller, 11, midiEvent.Velocity),
                MidiEventType.SostenutoPedal => new PluginEvent(offset, PluginEvent.Controller, 66, midiEvent.Velocity),
                MidiEventType.SoftPedal => new PluginEvent(offset, PluginEvent.Controller, 67, midiEvent.Velocity),
                MidiEventType.PitchBend => new PluginEvent(offset, PluginEvent.PitchBend, 0, midiEvent.Velocity),
                MidiEventType.ChannelPressure => new PluginEvent(offset, PluginEvent.ChannelPressure, 0, midiEvent.Velocity),
                MidiEventType.PolyPressure => new PluginEvent(offset, PluginEvent.PolyPressure, (short)midiEvent.NoteNumber, midiEvent.Velocity),
                MidiEventType.NotePitch => new PluginEvent(offset, PluginEvent.NotePitch, (short)midiEvent.NoteNumber, midiEvent.Velocity),
                MidiEventType.NoteTimbre => new PluginEvent(offset, PluginEvent.NoteTimbre, (short)midiEvent.NoteNumber, midiEvent.Velocity),
                MidiEventType.NoteVolume => new PluginEvent(offset, PluginEvent.NoteVolume, (short)midiEvent.NoteNumber, midiEvent.Velocity),
                MidiEventType.NotePan => new PluginEvent(offset, PluginEvent.NotePan, (short)midiEvent.NoteNumber, midiEvent.Velocity),
                MidiEventType.ControlChange => new PluginEvent(offset, PluginEvent.Controller, (short)midiEvent.NoteNumber, midiEvent.Velocity),
                _ => new PluginEvent(offset, PluginEvent.Controller, 1, midiEvent.Velocity),
            };
        }

        int frames = Math.Min(leftChannel.Length, _silence.Length);
        ReadOnlySpan<float> silence = _silence.AsSpan(0, frames);
        Sandbox.Process(silence, silence, leftChannel, rightChannel, _events.AsSpan(0, eventCount), _changes.AsSpan(0, _changeCount), PluginParameters.Transport(timing));
        _changeCount = 0;
    }

    /// <inheritdoc />
    public void Reset() => HandleEvent(new MidiEvent(0, MidiEventType.AllNotesOff, 0, 0f));

    /// <inheritdoc />
    public void ApplyParameterValues(Dictionary<string, double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        foreach (KeyValuePair<string, double> pair in values)
        {
            if (_indexByIdentifier.TryGetValue(pair.Key, out int index) && pair.Value != _sentValues[index] && _changeCount < _changes.Length)
            {
                _changes[_changeCount++] = new PluginParameterChange(_parameterIds[index], 0, pair.Value);
                _sentValues[index] = pair.Value;
            }
        }
    }

    /// <summary>Wert aus der Plugin-Oberfläche übernehmen (nicht zurückschicken).</summary>
    public void AdoptEditedValue(uint parameterId, double value)
    {
        int index = Array.IndexOf(_parameterIds, parameterId);
        if (index >= 0)
        {
            Volatile.Write(ref _sentValues[index], value);
        }
    }

    /// <inheritdoc />
    public string? CaptureState()
        => Sandbox.GetState() is { Length: > 0 } state ? Convert.ToBase64String(state) : _pendingState;

    /// <inheritdoc />
    public void RestoreState(string state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!_isOffline || _pendingState is null)
        {
            _pendingState = state;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        if (_isOffline)
        {
            Sandbox.Dispose();
        }
        else
        {
            PluginInstancePool.Release(_ownerKey, this);
        }
    }
}
