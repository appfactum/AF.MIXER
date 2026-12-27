using AF.Mixer.Dsp.Vocoder;

namespace AF.Mixer.Dsp.Instruments.Poly;

/// <summary>
/// Vocoder von AF Poly: formt die Summe aller Stimmen mit einer gesprochenen oder gesungenen Stimme, vor Chorus, Delay
/// und Hall. Pegel, Zischlaute und Tonhöhe der Stimme sind zugleich Quellen der Matrix.
/// </summary>
public sealed partial class PolySynthesizer : IVoiceInputInstrument
{
    private readonly VocoderUnit _vocoder = new();
    private bool _usesVoice;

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

    /// <summary>Pegel der Stimme in einem Abschnitt des laufenden Blocks 0 … 1.</summary>
    internal double VoiceLevel(int chunkIndex) => _usesVoice ? _vocoder.LevelAt(chunkIndex) : 0.0;

    /// <summary>Zischlaut der Stimme 0 … 1.</summary>
    internal double VoiceUnvoiced => _usesVoice ? _vocoder.Unvoiced : 0.0;

    /// <summary>Tonhöhe der Stimme −1 … +1 um C4 (0, solange kein Ton erkannt ist).</summary>
    internal double VoicePitch => !_usesVoice || double.IsNaN(_vocoder.Note) ? 0.0 : Math.Clamp((_vocoder.Note - 60.0) / 24.0, -1.0, 1.0);

    /// <inheritdoc />
    protected override void OnEventReceived(in MidiEvent midiEvent) => _vocoder.HandleEvent(in midiEvent);

    private void PrepareVocoder(double sampleRate, int maximumBlockSize)
    {
        LoadVocoder(_parameters);
        _vocoder.Prepare(sampleRate, maximumBlockSize);
        _vocoder.SetTempo(_tempo);
    }

    private void LoadVocoder(PolyParameters parameters)
    {
        _vocoder.Load(parameters.Vocoder);
        bool usesPitch = usesSource(parameters, PolyModSource.VoicePitch, PolyModSource.VoicePitch);
        _vocoder.TracksPitch = usesPitch;
        _usesVoice = parameters.Vocoder.IsEnabled || usesSource(parameters, PolyModSource.VoiceLevel, PolyModSource.VoicePitch);
    }

    private void AnalyzeVoice(int frameCount)
    {
        if (_usesVoice)
        {
            _vocoder.AnalyzeVoice(frameCount);
        }
    }

    private void ProcessVocoder(Span<float> leftChannel, Span<float> rightChannel)
    {
        if (!_usesVoice)
        {
            return;
        }

        // Es gibt nur einen Vocoder für alle Stimmen: die zuletzt angeschlagene bestimmt seine Modulation.
        PolyVoice? newest = null;
        foreach (PolyVoice voice in Voices)
        {
            if (voice.IsActive && (newest is null || voice.StartOrder > newest.StartOrder))
            {
                newest = voice;
            }
        }

        VocoderCore core = _vocoder.Core;
        core.FormantModulation = newest is null ? 0.0 : newest.Modulation(PolyModDestination.VocoderFormant) * 12.0;
        core.ClarityModulation = newest?.Modulation(PolyModDestination.VocoderClarity) ?? 0.0;
        core.UnvoicedModulation = newest?.Modulation(PolyModDestination.VocoderUnvoiced) ?? 0.0;
        core.OriginalModulation = newest?.Modulation(PolyModDestination.VocoderOriginal) ?? 0.0;
        _vocoder.Process(leftChannel, rightChannel);
    }

    private static bool usesSource(PolyParameters sound, PolyModSource first, PolyModSource last)
    {
        foreach (PolyModulationSlot slot in sound.Matrix)
        {
            if (slot.IsActive && ((slot.Source >= first && slot.Source <= last) || (slot.Via >= first && slot.Via <= last)))
            {
                return true;
            }
        }

        return sound.HasSecondLayer && sound.LayerB is { } second && usesSource(second, first, last);
    }
}
