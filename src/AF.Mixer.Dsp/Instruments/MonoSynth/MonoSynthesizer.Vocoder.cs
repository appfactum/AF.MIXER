using AF.Mixer.Dsp.Vocoder;

namespace AF.Mixer.Dsp.Instruments.MonoSynth;

/// <summary>
/// Vocoder von AF Mono hinter der Ausgangsstufe. Auf Wunsch singt der Synth die Melodie der Stimme mit: Ein laufendes
/// Signal (Spur, Mikrofon) spielt die Töne dann selbst, ohne Taste; bei einer Aufnahme bestimmen die Tasten, wann sie
/// klingt. Pegel, Zischlaute und Tonhöhe der Stimme sind zugleich Quellen der Modulationsplätze.
/// </summary>
public sealed partial class MonoSynthesizer : IVoiceInputInstrument
{
    private const int VoiceStepFrames = 64;
    private const int VoiceKey = 60;
    private const double VoiceOnLevel = 0.28;
    private const double VoiceOffLevel = 0.14;
    private const double SnapHysteresis = 0.2;

    private readonly VocoderUnit _vocoder = new();
    private bool _usesVoice;
    private bool _isVoiceKeyDown;
    private double _voicePitchOffset;
    private double _voicePitchTarget;
    private double _voicePitchGlide = 0.002;
    private double _voicePitchSource;
    private double _expressionCenter = double.NaN;
    private int _snappedNote = int.MinValue;

    /// <inheritdoc />
    public VoiceInput? VoiceInput
    {
        get => _vocoder.Input;
        set => _vocoder.Input = value;
    }

    /// <inheritdoc />
    public bool UsesVoice => _usesVoice;

    /// <inheritdoc />
    public int VoiceLatencySamples => _usesVoice ? _vocoder.LatencySamples : 0;

    /// <inheritdoc />
    public VoiceMeter VoiceMeter => _vocoder.Meter;

    /// <inheritdoc />
    public void BeginVoiceBlock(long timelineSample) => _vocoder.BeginBlock(timelineSample);

    private VocoderPitchMode VoicePitchMode => _parameters.Vocoder.IsEnabled ? _parameters.Vocoder.PitchMode : VocoderPitchMode.Keys;

    private void loadVocoder()
    {
        VocoderSettings settings = _parameters.Vocoder;
        _vocoder.Load(settings);
        bool usesPitch = usesSource(MonoModulationSource.VoicePitch, MonoModulationSource.VoicePitch);
        _usesVoice = settings.IsEnabled || usesSource(MonoModulationSource.VoiceLevel, MonoModulationSource.VoicePitch);
        _vocoder.TracksPitch = usesPitch || VoicePitchMode != VocoderPitchMode.Keys;
        _voicePitchGlide = 1.0 - Math.Exp(-1_000.0 / (12.0 * _sampleRate));
        if (VoicePitchMode == VocoderPitchMode.Keys)
        {
            _voicePitchTarget = 0.0;
        }

        if (_isVoiceKeyDown && !(VoicePitchMode == VocoderPitchMode.Voice && _vocoder.HasSignal))
        {
            releaseVoiceKey();
        }
    }

    private bool usesSource(MonoModulationSource first, MonoModulationSource last)
    {
        foreach (MonoModulationSlot slot in _parameters.ModulationSlots)
        {
            if (slot.IsActive && ((slot.Source >= first && slot.Source <= last) || (slot.Via >= first && slot.Via <= last)))
            {
                return true;
            }
        }

        return false;
    }

    // In kleinen Schritten: Stimme messen → Ton setzen → Synth → Vocoder.
    private void renderWithVoice(Span<float> leftChannel, Span<float> rightChannel)
    {
        VocoderCore core = _vocoder.Core;
        for (int position = 0; position < leftChannel.Length; position += VoiceStepFrames)
        {
            int count = Math.Min(VoiceStepFrames, leftChannel.Length - position);
            Span<float> left = leftChannel.Slice(position, count);
            Span<float> right = rightChannel.Slice(position, count);
            _vocoder.AnalyzeVoice(count);
            followVoice(count);
            renderSynth(left, right);
            core.FormantModulation = Destination(MonoModulationDestination.VocoderFormant) * 12.0;
            core.ClarityModulation = Destination(MonoModulationDestination.VocoderClarity);
            core.UnvoicedModulation = Destination(MonoModulationDestination.VocoderUnvoiced);
            core.OriginalModulation = Destination(MonoModulationDestination.VocoderOriginal);
            _vocoder.Process(left, right);
        }
    }

    private void followVoice(int frameCount)
    {
        double note = _vocoder.Note;
        _voicePitchSource = double.IsNaN(note) ? 0.0 : Math.Clamp((note - 60.0) / 24.0, -1.0, 1.0);
        VocoderPitchMode mode = VoicePitchMode;
        if (mode == VocoderPitchMode.Keys || double.IsNaN(note))
        {
            return;
        }

        if (mode == VocoderPitchMode.KeysWithExpression)
        {
            // Abweichung vom gleitenden Mittel: Vibrato und Schleifer, aber nicht die Melodie.
            double glide = 1.0 - Math.Exp(-frameCount / (0.25 * _sampleRate));
            _expressionCenter = double.IsNaN(_expressionCenter) || Math.Abs(note - _expressionCenter) > 1.5 ? note : _expressionCenter + (glide * (note - _expressionCenter));
            _voicePitchTarget = _vocoder.IsVoiced ? Math.Clamp(note - _expressionCenter, -1.5, 1.5) : 0.0;
            return;
        }

        VocoderSettings settings = _parameters.Vocoder;
        double wanted = note + (settings.PitchSnap * (snapToKey(note) - note)) + (settings.PitchOctave * 12.0);
        bool starts = false;
        if (_vocoder.HasSignal)
        {
            double level = _vocoder.Level;
            if (!_isVoiceKeyDown && _vocoder.IsVoiced && level > VoiceOnLevel)
            {
                _isVoiceKeyDown = true;
                starts = true;
                StartNote(VoiceKey, 0.8f);
            }
            else if (_isVoiceKeyDown && level < VoiceOffLevel)
            {
                releaseVoiceKey();
            }
        }

        _voicePitchTarget = wanted - _keyNote;
        if (starts)
        {
            _voicePitchOffset = _voicePitchTarget;
        }
    }

    // Nächster Ton der Tonart; der bisherige bleibt, bis ein anderer deutlich näher liegt (kein Flattern an der Grenze).
    private int snapToKey(double note)
    {
        int mask = (_vocoder.Input?.ScaleMask) ?? 0xFFF;
        int nearest = (int)Math.Round(note);
        double smallest = double.MaxValue;
        for (int candidate = (int)Math.Floor(note) - 2; candidate <= (int)Math.Ceiling(note) + 2; candidate++)
        {
            double distance = Math.Abs(note - candidate);
            if ((mask & (1 << (((candidate % 12) + 12) % 12))) != 0 && distance < smallest)
            {
                smallest = distance;
                nearest = candidate;
            }
        }

        if (_snappedNote == int.MinValue || Math.Abs(note - _snappedNote) > smallest + SnapHysteresis)
        {
            _snappedNote = nearest;
        }

        return _snappedNote;
    }

    private double nextVoicePitch()
    {
        _voicePitchOffset += _voicePitchGlide * (_voicePitchTarget - _voicePitchOffset);
        return _voicePitchOffset;
    }

    private void releaseVoiceKey()
    {
        _isVoiceKeyDown = false;
        StopNote(VoiceKey);
    }

    private void resetVoice()
    {
        _vocoder.Reset();
        _isVoiceKeyDown = false;
        _voicePitchOffset = 0.0;
        _voicePitchTarget = 0.0;
        _voicePitchSource = 0.0;
        _expressionCenter = double.NaN;
        _snappedNote = int.MinValue;
    }
}
