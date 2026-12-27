using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Vocoder;

/// <summary>
/// Der komplette Vocoder eines Instruments oder Effekts: holt die Stimme (Spur, Mikrofon, Aufnahme oder mitgelieferter
/// Satz), misst Pegel, Zischlaute und Tonhöhe und formt damit den Synth. Aufruf je Abschnitt: erst
/// <see cref="AnalyzeVoice"/>, dann <see cref="Process"/>. Alles ohne Allokation.
/// </summary>
public sealed class VocoderUnit
{
    /// <summary>Raster der Modulationswerte in Samples.</summary>
    public const int ModulationChunk = 8;

    private const int MinimumCapacity = 4_096;
    private const double RetriggerGuardSeconds = 0.03;
    private const double SilenceSeconds = 0.5;

    private readonly VocoderCore _core = new();
    private readonly VoicePitchTracker _pitch = new();
    private readonly VoiceSamplePlayer _player = new();
    private VocoderSettings _settings = new();
    private VoiceInput? _input;
    private float[] _voice = new float[MinimumCapacity];
    private float[] _levels = new float[(MinimumCapacity / ModulationChunk) + 1];
    private double _sampleRate = 48_000.0;
    private double _tempo = 120.0;
    private long _timelineSample;
    private long _framesSinceStart;
    private long _silentFrames;
    private ulong _lowKeys;
    private ulong _highKeys;
    private double _levelEnvelope;
    private int _analyzedFrames;
    private bool _wasActive;

    /// <summary>Stimme; null = der mitgelieferte Satz.</summary>
    public VoiceInput? Input
    {
        get => Volatile.Read(ref _input);
        set => Volatile.Write(ref _input, value);
    }

    /// <summary>Einstellungen.</summary>
    public VocoderSettings Settings => _settings;

    /// <summary>Rechenkern (für die Modulation einzelner Regler).</summary>
    public VocoderCore Core => _core;

    /// <summary>Messwerte für die Anzeige.</summary>
    public VoiceMeter Meter { get; } = new();

    /// <summary>Tonhöhe der Stimme als MIDI-Note; NaN = noch kein Ton erkannt.</summary>
    public double Note => _pitch.Note;

    /// <summary>Gerade ist ein Ton zu hören.</summary>
    public bool IsVoiced => _pitch.IsVoiced;

    /// <summary>Zischlaut 0 … 1.</summary>
    public double Unvoiced => _core.UnvoicedAmount;

    /// <summary>Pegel der Stimme 0 … 1 (geglättet mit Anstieg und Abfall der Modulationsquelle).</summary>
    public double Level => _levelEnvelope;

    /// <summary>Tonhöhe messen (kostet etwas Rechenzeit; nur wenn ein Klang sie braucht).</summary>
    public bool TracksPitch { get; set; }

    /// <summary>Die Stimme kommt als laufendes Signal (Spur oder Mikrofon).</summary>
    public bool HasSignal => Input?.Signal is not null;

    /// <summary>Verzögerung des Synths, damit er zur Stimme passt.</summary>
    public int LatencySamples => Input?.LatencySamples ?? 0;

    /// <summary>Bereitet den Vocoder vor (nicht im Audio-Thread).</summary>
    public void Prepare(double sampleRate, int maximumBlockSize)
    {
        _sampleRate = sampleRate;
        int capacity = Math.Max(MinimumCapacity, maximumBlockSize);
        _voice = new float[capacity];
        _levels = new float[(capacity / ModulationChunk) + 1];
        _core.Prepare(sampleRate);
        _pitch.Prepare(sampleRate);
        _player.Prepare(sampleRate);
        _ = BuiltInVoices.DefaultInput;
        Reset();
    }

    /// <summary>Übernimmt Einstellungen (Audio-Thread).</summary>
    public void Load(VocoderSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        _core.Configure(settings);
    }

    /// <summary>Löscht alle Zustände.</summary>
    public void Reset()
    {
        _core.Reset();
        _pitch.Reset();
        _player.Stop();
        _lowKeys = _highKeys = 0;
        _levelEnvelope = 0.0;
        _framesSinceStart = long.MaxValue / 2;
        _silentFrames = 0;
        _analyzedFrames = 0;
    }

    /// <summary>Tempo in BPM.</summary>
    public void SetTempo(double beatsPerMinute) => _tempo = Math.Clamp(double.IsFinite(beatsPerMinute) ? beatsPerMinute : 120.0, 20.0, 400.0);

    /// <summary>Beginn eines Blocks auf der Zeitleiste.</summary>
    public void BeginBlock(long timelineSample) => _timelineSample = timelineSample;

    /// <summary>Tasten starten die Aufnahme.</summary>
    public void HandleEvent(in MidiEvent midiEvent)
    {
        switch (midiEvent.EventType)
        {
            case MidiEventType.NoteOn when midiEvent.Velocity > 0f:
                bool isFirst = (_lowKeys | _highKeys) == 0;
                setKey(midiEvent.NoteNumber, true);
                VoiceInput input = Input ?? BuiltInVoices.DefaultInput;
                if (input.Sample is not null && (isFirst || input.IsRetriggered) && _framesSinceStart > RetriggerGuardSeconds * _sampleRate)
                {
                    _player.Start();
                    _framesSinceStart = 0;
                }

                break;
            case MidiEventType.NoteOn:
            case MidiEventType.NoteOff:
                setKey(midiEvent.NoteNumber, false);
                break;
            case MidiEventType.AllNotesOff:
                _lowKeys = _highKeys = 0;
                break;
            default:
                break;
        }
    }

    /// <summary>Holt die Stimme eines Abschnitts und misst sie. Tasten bestimmen, wann eine Aufnahme spielt.</summary>
    public void AnalyzeVoice(int frameCount)
    {
        int count = Math.Min(frameCount, _voice.Length);
        Span<float> voice = _voice.AsSpan(0, count);
        VoiceInput input = Input ?? BuiltInVoices.DefaultInput;
        if (input.Signal is { } signal)
        {
            readSignal(signal, voice);
        }
        else if (input.Sample is { } sample)
        {
            (double speed, double beats) = input.IsTempoFitted ? VoiceSamplePlayer.Fit(sample, _tempo) : (1.0, sample.DurationSeconds * _tempo / 60.0);
            _player.Render(sample, speed, input.IsLooped ? (long)(beats * 60.0 / _tempo * _sampleRate) : 0, voice);
        }
        else
        {
            voice.Clear();
        }

        _framesSinceStart += count;
        finishAnalysis(count);
    }

    /// <summary>Wie <see cref="AnalyzeVoice"/>, für Effekte: Eine Aufnahme läuft im Takt des Songs mit statt nach Tasten.</summary>
    public void AnalyzeVoiceOnTimeline(int frameCount, in EffectTiming timing)
    {
        VoiceInput input = Input ?? BuiltInVoices.DefaultInput;
        if (input.Sample is not { } sample)
        {
            AnalyzeVoice(frameCount);
            return;
        }

        int count = Math.Min(frameCount, _voice.Length);
        Span<float> voice = _voice.AsSpan(0, count);
        double tempo = _sampleRate * 60.0 / Math.Max(1.0, timing.SamplesPerBeat);
        double durationBeats = Math.Max(0.01, sample.DurationSeconds * tempo / 60.0);
        (double speed, double cycleBeats) = input.IsTempoFitted ? VoiceSamplePlayer.Fit(sample, tempo) : (1.0, Math.Ceiling(durationBeats / 4.0) * 4.0);
        double samplesPerBeat = sample.Samples.Length / durationBeats * speed;
        double beat = timing.IsPlaying ? Math.Max(0.0, timing.BeatPosition) : _framesSinceStart / timing.SamplesPerBeat;
        int position = 0;
        while (position < count)
        {
            double current = beat + (position / timing.SamplesPerBeat);
            double phase = input.IsLooped || !timing.IsPlaying ? current % cycleBeats : current;
            int untilEnd = phase >= cycleBeats ? count - position : Math.Max(1, (int)Math.Ceiling((cycleBeats - phase) * timing.SamplesPerBeat));
            int length = Math.Min(count - position, untilEnd);
            double wanted = phase * samplesPerBeat;
            if (wanted >= sample.Samples.Length)
            {
                _player.Stop();
            }
            else if (!_player.IsPlaying || Math.Abs(_player.Position - wanted) > sample.SampleRate * RetriggerGuardSeconds)
            {
                _player.StartAt(wanted);
            }

            _player.Render(sample, speed, 0, voice.Slice(position, length));
            position += length;
        }

        _framesSinceStart = timing.IsPlaying ? 0 : _framesSinceStart > long.MaxValue / 4 ? count : _framesSinceStart + count;
        finishAnalysis(count);
    }

    /// <summary>Pegel der Stimme 0 … 1 in einem Teilstück von acht Samples des laufenden Abschnitts.</summary>
    public double LevelAt(int chunkIndex) => _levels[Math.Clamp(chunkIndex, 0, _levels.Length - 1)];

    /// <summary>
    /// Formt den Synth mit der Stimme des zuletzt analysierten Abschnitts. Ist der Vocoder aus, bleibt das Signal
    /// unverändert (nur die Verzögerung für die Stimme gilt weiter).
    /// </summary>
    public void Process(Span<float> leftChannel, Span<float> rightChannel)
    {
        int frameCount = Math.Min(Math.Min(leftChannel.Length, rightChannel.Length), _analyzedFrames);
        leftChannel = leftChannel[..frameCount];
        rightChannel = rightChannel[..frameCount];
        Input?.DelayCarrier(leftChannel, rightChannel);
        if (!_settings.IsEnabled)
        {
            _wasActive = false;
            return;
        }

        if (!_wasActive)
        {
            _core.Reset();
            _wasActive = true;
        }

        // Synth stumm und Filter ausgeklungen: nichts zu rechnen.
        _silentFrames = isSilent(leftChannel) && isSilent(rightChannel) ? _silentFrames + frameCount : 0;
        if (_silentFrames > SilenceSeconds * _sampleRate)
        {
            leftChannel.Clear();
            rightChannel.Clear();
            if (Meter.IsWatched)
            {
                // Im Fenster sind die Bänder schon zu sehen, bevor die erste Taste gedrückt ist (Mikrofon einpegeln).
                _core.Process(_voice.AsSpan(0, frameCount), leftChannel, rightChannel);
                leftChannel.Clear();
                rightChannel.Clear();
                Meter.Update(_core.MeterBands, _levelEnvelope, _core.UnvoicedAmount, _pitch.IsVoiced ? _pitch.Note : double.NaN);
                return;
            }

            Meter.Update([], _levelEnvelope, 0.0, _pitch.IsVoiced ? _pitch.Note : double.NaN);
            return;
        }

        _core.Process(_voice.AsSpan(0, frameCount), leftChannel, rightChannel);
        Meter.Update(_core.MeterBands, _levelEnvelope, _core.UnvoicedAmount, _pitch.IsVoiced ? _pitch.Note : double.NaN);
    }

    private void readSignal(ISidechainSignal signal, Span<float> voice)
    {
        if (signal.TryGetBlock(_timelineSample, voice.Length, out ReadOnlySpan<float> left, out ReadOnlySpan<float> right))
        {
            for (int frame = 0; frame < voice.Length; frame++)
            {
                voice[frame] = 0.5f * (left[frame] + right[frame]);
            }
        }
        else
        {
            voice.Clear();
        }

        _timelineSample += voice.Length;
    }

    private void finishAnalysis(int count)
    {
        _analyzedFrames = count;
        double attack = 1.0 - Math.Exp(-ModulationChunk * 1_000.0 / (_settings.ModulationAttackMilliseconds * _sampleRate));
        double release = 1.0 - Math.Exp(-ModulationChunk * 1_000.0 / (_settings.ModulationReleaseMilliseconds * _sampleRate));
        double gain = AudioMath.DecibelsToGain(_settings.VoiceGainDecibels);
        for (int chunk = 0; chunk * ModulationChunk < count; chunk++)
        {
            float peak = 0f;
            foreach (float sample in _voice.AsSpan(chunk * ModulationChunk, Math.Min(ModulationChunk, count - (chunk * ModulationChunk))))
            {
                peak = Math.Max(peak, Math.Abs(sample));
            }

            // −48 dB … −6 dB werden 0 … 1.
            double decibels = AudioMath.GainToDecibels(Math.Max(1e-6, peak * gain));
            double target = Math.Clamp((decibels + 48.0) / 42.0, 0.0, 1.0);
            _levelEnvelope += (target > _levelEnvelope ? attack : release) * (target - _levelEnvelope);
            _levels[chunk] = (float)_levelEnvelope;
        }

        if (TracksPitch)
        {
            _pitch.Process(_voice.AsSpan(0, count));
        }
    }

    private void setKey(int noteNumber, bool isDown)
    {
        ulong bit = 1UL << (noteNumber & 63);
        ref ulong keys = ref (noteNumber & 127) < 64 ? ref _lowKeys : ref _highKeys;
        keys = isDown ? keys | bit : keys & ~bit;
    }

    private static bool isSilent(ReadOnlySpan<float> samples) => samples.IndexOfAnyExceptInRange(-1e-7f, 1e-7f) < 0;
}
