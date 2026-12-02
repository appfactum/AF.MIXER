using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>
/// Eingebaute Effekte von AF Wave hinter der Summe aller Stimmen: Verzerrung → Chorus → Delay → Hall. Sie nutzen die
/// Bausteine der Geräte-Kette. Modulation der Effekte (Matrix-Ziele „FX …“) kommt von der zuletzt angeschlagenen Stimme,
/// wie bei Serum; klingt keine Stimme mehr, bleibt der letzte Wert stehen, damit Fahnen nicht springen.
/// </summary>
public sealed partial class WavetableSynthesizer
{
    private const int DriveSlot = 0;
    private const int ChorusSlot = 1;
    private const int DelaySlot = 2;
    private const int ReverbSlot = 3;

    private readonly SaturationEffect _drive = new();
    private readonly ChorusEffect _chorus = new();
    private readonly DelayEffect _delay = new();
    private readonly ReverbEffect _reverb = new();
    private readonly double[] _effectModulation = new double[4];
    private readonly double[] _sentValues = new double[32];
    private double _effectSampleRate = 48_000.0;

    /// <summary>Raum-Makro und Matrix: wie viel Hall gerade wirkt (0 … 1, für Anzeige und Tests).</summary>
    internal double EffectiveReverbMix { get; private set; }

    /// <summary>Modulation eines Effekts von der zuletzt angeschlagenen Stimme (Tests).</summary>
    internal double EffectModulation(WaveModDestination destination) => destination switch
    {
        WaveModDestination.FxDrive => _effectModulation[DriveSlot],
        WaveModDestination.FxChorus => _effectModulation[ChorusSlot],
        WaveModDestination.FxDelay => _effectModulation[DelaySlot],
        WaveModDestination.FxReverb => _effectModulation[ReverbSlot],
        _ => 0.0,
    };

    /// <summary>
    /// Position, die ein Oszillator der zuletzt angeschlagenen Stimme gerade spielt (0 … 1, mit Modulation); NaN, wenn
    /// keine Stimme klingt. Für die Wellenanzeige im Editor (beliebiger Thread, nur lesend).
    /// </summary>
    public double LivePosition(int oscillatorIndex)
    {
        if ((uint)oscillatorIndex >= WaveParameters.OscillatorCount)
        {
            return double.NaN;
        }

        return NewestVoice()?.CurrentPosition(oscillatorIndex) ?? double.NaN;
    }

    partial void ConstructMore() => Array.Fill(_sentValues, double.NaN);

    partial void PrepareOutput(double sampleRate, int maximumBlockSize)
    {
        _effectSampleRate = sampleRate;
        _drive.Prepare(sampleRate, maximumBlockSize);
        _chorus.Prepare(sampleRate, maximumBlockSize);
        _delay.Prepare(sampleRate, maximumBlockSize);
        _reverb.Prepare(sampleRate, maximumBlockSize);
        Array.Fill(_sentValues, double.NaN);
    }

    partial void ResetMore()
    {
        _drive.RequestReset();
        _chorus.RequestReset();
        _delay.RequestReset();
        _reverb.RequestReset();
        Array.Clear(_effectModulation);
    }

    partial void ProcessEffects(Span<float> leftChannel, Span<float> rightChannel)
    {
        WaveParameters parameters = _parameters;
        WaveEffectSettings effects = parameters.Effects;
        UpdateEffectModulation();
        double samplesPerBeat = _effectSampleRate * 60.0 / _tempo;
        EffectTiming timing = new(_effectSampleRate, samplesPerBeat, 0, true);

        // Verzerrung.
        WaveDriveSettings drive = effects.Drive;
        double driveAmount = Math.Clamp(drive.Amount + _effectModulation[DriveSlot], 0.0, 1.0);
        Send(_drive, 0, "drive", driveAmount * 36.0);
        Send(_drive, 1, "character", (double)drive.Type);
        Send(_drive, 2, "tone", drive.Tone * 12.0);
        Send(_drive, 3, "output", 0.0);
        Send(_drive, 4, "mix", drive.Mix * 100.0);
        _drive.IsBypassed = !drive.IsEnabled;
        _drive.Process(leftChannel, rightChannel, timing);

        // Chorus.
        WaveChorusSettings chorus = effects.Chorus;
        Send(_chorus, 5, "rate", chorus.RateHz);
        Send(_chorus, 6, "depth", 0.1 * Math.Pow(100.0, chorus.Depth));
        Send(_chorus, 7, "delay", 7.0 + (chorus.Depth * 8.0));
        Send(_chorus, 8, "feedback", chorus.Feedback * 100.0);
        Send(_chorus, 9, "mix", Math.Clamp(chorus.Mix + _effectModulation[ChorusSlot], 0.0, 1.0) * 100.0);
        _chorus.IsBypassed = !chorus.IsEnabled;
        _chorus.Process(leftChannel, rightChannel, timing);

        // Delay (synchron: Zeit aus dem Songtempo).
        WaveDelaySettings delay = effects.Delay;
        double delayMilliseconds = delay.IsTempoSynced
            ? Math.Clamp(WaveSync.Beats(delay.Division) * 60_000.0 / _tempo, 1.0, 2_000.0)
            : delay.TimeMilliseconds;
        double space = parameters.SpaceOffset;
        Send(_delay, 10, "sync", NoteDivisions.All.Count);
        Send(_delay, 11, "time", delayMilliseconds);
        Send(_delay, 12, "feedback", delay.Feedback * 100.0);
        Send(_delay, 13, "pingPong", delay.IsPingPong ? 1.0 : 0.0);
        Send(_delay, 14, "lowCut", 150.0);
        Send(_delay, 15, "highCut", delay.HighCutHz);
        Send(_delay, 16, "mix", Math.Clamp(delay.Mix + _effectModulation[DelaySlot] + (space * 0.15), 0.0, 1.0) * 100.0);
        _delay.IsBypassed = !delay.IsEnabled;
        _delay.Process(leftChannel, rightChannel, timing);

        // Hall; der Raum-Makro schaltet ihn bei Bedarf mit seinen Grundwerten zu.
        WaveReverbSettings reverb = effects.Reverb;
        double reverbMix = (reverb.IsEnabled ? reverb.Mix : 0.0) + _effectModulation[ReverbSlot] + (space * 0.35);
        reverbMix = Math.Clamp(reverbMix, 0.0, 1.0);
        bool isReverbOn = reverb.IsEnabled ? reverbMix > 0.0 : reverbMix > 0.001;
        EffectiveReverbMix = isReverbOn ? reverbMix : 0.0;
        Send(_reverb, 17, "size", reverb.Size * 100.0);
        Send(_reverb, 18, "decay", reverb.DecaySeconds);
        Send(_reverb, 19, "damping", reverb.Damping * 100.0);
        Send(_reverb, 20, "preDelay", reverb.PreDelayMilliseconds);
        Send(_reverb, 21, "lowCut", reverb.LowCutHz);
        Send(_reverb, 22, "width", 100.0);
        Send(_reverb, 23, "mix", reverbMix * 100.0);
        _reverb.IsBypassed = !isReverbOn;
        _reverb.Process(leftChannel, rightChannel, timing);
    }

    // Nur Geänderte weitergeben: jedes Setzen lässt den Effekt seine Koeffizienten neu berechnen.
    private void Send(AudioEffect effect, int slot, string identifier, double value)
    {
        if (_sentValues[slot] != value)
        {
            _sentValues[slot] = value;
            effect.SetParameter(identifier, value);
        }
    }

    private void UpdateEffectModulation()
    {
        if (NewestVoice() is not { } newest)
        {
            return;
        }

        _effectModulation[DriveSlot] = newest.ModulationOf(WaveModDestination.FxDrive);
        _effectModulation[ChorusSlot] = newest.ModulationOf(WaveModDestination.FxChorus);
        _effectModulation[DelaySlot] = newest.ModulationOf(WaveModDestination.FxDelay);
        _effectModulation[ReverbSlot] = newest.ModulationOf(WaveModDestination.FxReverb);
    }
}
