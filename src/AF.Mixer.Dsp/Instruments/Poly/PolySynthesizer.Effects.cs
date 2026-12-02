using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Poly;

/// <summary>
/// Eingebaute Effekte von AF Poly hinter der Summe aller Stimmen: Chorus (I, II, I+II, Ensemble) → Delay → Hall. Delay
/// und Hall sind die Bausteine der Geräte-Kette; der Raum-Makro mischt beide hinzu.
/// </summary>
public sealed partial class PolySynthesizer
{
    private readonly PolyChorus _chorus = new();
    private readonly DelayEffect _delay = new();
    private readonly ReverbEffect _reverb = new();
    private readonly double[] _sentValues = new double[16];
    private double _effectSampleRate = 48_000.0;

    /// <summary>Wie viel Hall gerade wirkt (0 … 1, für Anzeige und Tests).</summary>
    internal double EffectiveReverbMix { get; private set; }

    partial void ConstructMore() => Array.Fill(_sentValues, double.NaN);

    partial void PrepareOutput(double sampleRate, int maximumBlockSize)
    {
        _effectSampleRate = sampleRate;
        _chorus.Prepare(sampleRate);
        _delay.Prepare(sampleRate, maximumBlockSize);
        _reverb.Prepare(sampleRate, maximumBlockSize);
        Array.Fill(_sentValues, double.NaN);
        PrepareModulation(maximumBlockSize);
    }

    partial void ResetMore()
    {
        _chorus.Reset();
        _delay.RequestReset();
        _reverb.RequestReset();
    }

    partial void ProcessEffects(Span<float> leftChannel, Span<float> rightChannel)
    {
        PolyParameters parameters = _parameters;
        PolyEffectSettings effects = parameters.Effects;
        _chorus.Process(leftChannel, rightChannel, effects.Chorus.Mode, effects.Chorus.Mix, parameters.WidthScale);

        double samplesPerBeat = _effectSampleRate * 60.0 / _tempo;
        EffectTiming timing = new(_effectSampleRate, samplesPerBeat, 0, true);
        double space = parameters.SpaceOffset;

        // Delay (synchron: Zeit aus dem Songtempo); der Raum-Makro mischt etwas hinzu.
        WaveDelaySettings delay = effects.Delay;
        double delayMix = Math.Clamp((delay.IsEnabled ? delay.Mix : 0.0) + (space * 0.15), 0.0, 1.0);
        bool isDelayOn = delay.IsEnabled ? delayMix > 0.0 : delayMix > 0.001;
        double delayMilliseconds = delay.IsTempoSynced
            ? Math.Clamp(WaveSync.Beats(delay.Division) * 60_000.0 / _tempo, 1.0, 2_000.0)
            : delay.TimeMilliseconds;
        Send(_delay, 0, "sync", NoteDivisions.All.Count);
        Send(_delay, 1, "time", delayMilliseconds);
        Send(_delay, 2, "feedback", delay.Feedback * 100.0);
        Send(_delay, 3, "pingPong", delay.IsPingPong ? 1.0 : 0.0);
        Send(_delay, 4, "lowCut", 150.0);
        Send(_delay, 5, "highCut", delay.HighCutHz);
        Send(_delay, 6, "mix", delayMix * 100.0);
        _delay.IsBypassed = !isDelayOn;
        _delay.Process(leftChannel, rightChannel, timing);

        // Hall; der Raum-Makro schaltet ihn bei Bedarf mit seinen Grundwerten zu.
        WaveReverbSettings reverb = effects.Reverb;
        double reverbMix = Math.Clamp((reverb.IsEnabled ? reverb.Mix : 0.0) + (space * 0.35), 0.0, 1.0);
        bool isReverbOn = reverb.IsEnabled ? reverbMix > 0.0 : reverbMix > 0.001;
        EffectiveReverbMix = isReverbOn ? reverbMix : 0.0;
        Send(_reverb, 7, "size", reverb.Size * 100.0);
        Send(_reverb, 8, "decay", reverb.DecaySeconds);
        Send(_reverb, 9, "damping", reverb.Damping * 100.0);
        Send(_reverb, 10, "preDelay", reverb.PreDelayMilliseconds);
        Send(_reverb, 11, "lowCut", reverb.LowCutHz);
        Send(_reverb, 12, "width", 100.0);
        Send(_reverb, 13, "mix", reverbMix * 100.0);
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
}
