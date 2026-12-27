using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Vocoder;

namespace AF.Mixer.Dsp.Effects;

/// <summary>
/// Vocoder als Effekt: Das Signal des Kanals ist der Träger, die Stimme kommt von einer anderen Spur, vom Mikrofon oder
/// aus einer Aufnahme (dann im Takt des Songs). Ohne gewählte Stimme spricht der mitgelieferte Satz.
/// </summary>
public sealed class VocoderEffect : AudioEffect
{
    /// <summary>Kennung.</summary>
    public const string Kind = "vocoder";

    private readonly VocoderUnit _unit = new();
    private readonly VocoderSettings _settings = new() { IsEnabled = true };

    /// <summary>Erzeugt den Vocoder.</summary>
    public VocoderEffect()
        : base(
        [
            new("bands", new("Bands", "Bänder"), 0, VocoderSettings.BandCounts.Count - 1, 3, ParameterUnit.Choice, Choices: [.. VocoderSettings.BandCounts.Select(count => count.ToString(CultureInfo.InvariantCulture)).Select(text => new LocalizedName(text, text))]),
            new("formant", new("Formant", "Formant"), -12, 12, 0, ParameterUnit.Semitones),
            new("unvoiced", new("S sounds", "S-Laute"), 0, 100, 70, ParameterUnit.Percent),
            new("clarity", new("Clarity", "Klarheit"), 0, 100, 70, ParameterUnit.Percent),
            new("width", new("Width", "Breite"), 0, 100, 30, ParameterUnit.Percent),
            new("attack", new("Attack", "Attack"), 0.5, 200, 3, ParameterUnit.Milliseconds, IsLogarithmic: true),
            new("release", new("Release", "Release"), 5, 2_000, 22, ParameterUnit.Milliseconds, IsLogarithmic: true),
            new("voiceGain", new("Voice level", "Stimme"), -24, 24, 0, ParameterUnit.Decibels),
            new("leveling", new("Leveling", "Angleichen"), 0, 100, 60, ParameterUnit.Percent),
            new("sensitivity", new("S detection", "S-Schwelle"), 0, 100, 50, ParameterUnit.Percent),
            new("character", new("Filter", "Filter"), 0, 2, 0, ParameterUnit.Choice, Choices: [new("Clear", "Klar"), new("Classic", "Klassisch"), new("Soft", "Weich")]),
            new("mapping", new("Band order", "Bandfolge"), 0, 2, 0, ParameterUnit.Choice, Choices: [new("Straight", "Gerade"), new("Reversed", "Gedreht"), new("Shuffled", "Gemischt")]),
            new("hold", new("Freeze", "Halten"), 0, 1, 0, ParameterUnit.Choice, Choices: [new("Off", "Aus"), new("On", "An")]),
            new("mix", new("Mix", "Mischung"), 0, 100, 100, ParameterUnit.Percent),
        ])
    {
        _unit.Load(_settings);
    }

    /// <inheritdoc />
    public override string KindIdentifier => Kind;

    /// <summary>Stimme; null = der mitgelieferte Satz (beliebiger Thread).</summary>
    public VoiceInput? VoiceInput
    {
        get => _unit.Input;
        set => _unit.Input = value;
    }

    /// <summary>Messwerte für die Anzeige.</summary>
    public VoiceMeter VoiceMeter => _unit.Meter;

    /// <inheritdoc />
    protected override int ProcessingLatencySamples => _unit.LatencySamples;

    /// <inheritdoc />
    protected override void OnPrepare(double sampleRate, int maximumBlockSize) => _unit.Prepare(sampleRate, maximumBlockSize);

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
        _settings.BandCount = VocoderSettings.BandCounts[ChoiceParameter(0)];
        _settings.FormantSemitones = GetParameter(1);
        _settings.Unvoiced = GetParameter(2) / 100.0;
        _settings.Clarity = GetParameter(3) / 100.0;
        _settings.Width = GetParameter(4) / 100.0;
        _settings.AttackMilliseconds = GetParameter(5);
        _settings.ReleaseMilliseconds = GetParameter(6);
        _settings.VoiceGainDecibels = GetParameter(7);
        _settings.Leveling = GetParameter(8) / 100.0;
        _settings.Sensitivity = GetParameter(9) / 100.0;
        _settings.Character = (VocoderCharacter)ChoiceParameter(10);
        _settings.Mapping = (VocoderBandMapping)ChoiceParameter(11);
        _settings.IsFrozen = ChoiceParameter(12) == 1;
        _settings.Original = 1.0 - (GetParameter(13) / 100.0);
        _unit.Load(_settings);
    }

    /// <inheritdoc />
    protected override void OnReset() => _unit.Reset();

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        _unit.BeginBlock(timing.TimelineSample);
        _unit.AnalyzeVoiceOnTimeline(leftChannel.Length, timing);
        _unit.Process(leftChannel, rightChannel);
    }
}
