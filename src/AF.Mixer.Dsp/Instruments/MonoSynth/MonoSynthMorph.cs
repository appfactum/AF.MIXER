namespace AF.Mixer.Dsp.Instruments.MonoSynth;

/// <summary>
/// Morph-Modus des Pads: überblendet die vier Klänge in den Ecken nach der Pad-Lage (bilinear). Frequenzen und Zeiten
/// werden logarithmisch überblendet, Schalter, Fußlagen, Filtercharakter und Modulationsplätze kommen aus der
/// nächstgelegenen Ecke. Läuft außerhalb des Echtzeit-Threads (beim Erzeugen der Parameter).
/// </summary>
public static class MonoSynthMorph
{
    /// <summary>
    /// Ergebnis für den Synth: im Morph-Modus der überblendete Klang (als normaler Klang ohne X/Y-Ziele, Z-Ziele bleiben),
    /// sonst die Parameter unverändert.
    /// </summary>
    public static MonoSynthParameters Resolve(MonoSynthParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.PadMode != PadMode.Morph || parameters.MorphCorners.Any(corner => corner is null))
        {
            return parameters;
        }

        double x = Math.Clamp(parameters.PadX, 0.0, 1.0);
        double y = Math.Clamp(parameters.PadY, 0.0, 1.0);
        double[] weights = [(1.0 - x) * (1.0 - y), x * (1.0 - y), (1.0 - x) * y, x * y];
        MonoSynthParameters[] corners = [.. parameters.MorphCorners.Select(corner => corner!)];
        int nearest = Array.IndexOf(weights, weights.Max());
        MonoSynthParameters result = corners[nearest].Clone();

        double Linear(Func<MonoSynthParameters, double> read) => corners.Select((corner, index) => read(corner) * weights[index]).Sum();
        double Logarithmic(Func<MonoSynthParameters, double> read)
            => Math.Exp(corners.Select((corner, index) => Math.Log(Math.Max(1e-6, read(corner))) * weights[index]).Sum());

        for (int oscillatorIndex = 0; oscillatorIndex < 3; oscillatorIndex++)
        {
            int index = oscillatorIndex;
            OscillatorSettings target = result.Oscillators[index];
            target.Level = Linear(corner => corner.Oscillators[index].Level);
            target.FineTuneCents = Linear(corner => corner.Oscillators[index].FineTuneCents);
            target.PulseWidth = Linear(corner => corner.Oscillators[index].PulseWidth);
            target.Shape = Linear(corner => ShapeOf(corner.Oscillators[index]));
        }

        result.NoiseLevel = Linear(corner => corner.NoiseLevel);
        result.SubOscillatorLevel = Linear(corner => corner.SubOscillatorLevel);
        result.RingModulatorLevel = Linear(corner => corner.RingModulatorLevel);
        result.FeedbackLevel = Linear(corner => corner.FeedbackLevel);
        result.MixerDrive = Linear(corner => corner.MixerDrive);
        result.Oscillator2FmAmount = Linear(corner => corner.Oscillator2FmAmount);
        result.FilterCutoffHz = Logarithmic(corner => corner.FilterCutoffHz);
        result.FilterResonance = Linear(corner => corner.FilterResonance);
        result.FilterDrive = Linear(corner => corner.FilterDrive);
        result.FilterSpacingOctaves = Linear(corner => corner.FilterSpacingOctaves);
        result.HighPassCutoffHz = Logarithmic(corner => corner.HighPassCutoffHz);
        result.HighPassResonance = Linear(corner => corner.HighPassResonance);
        result.MultimodeMorph = Linear(corner => corner.MultimodeMorph);
        result.FilterEnvelopeAmountOctaves = Linear(corner => corner.FilterEnvelopeAmountOctaves);
        result.FilterKeyTracking = Linear(corner => corner.FilterKeyTracking);
        BlendEnvelope(result.FilterEnvelope, corners.Select(corner => corner.FilterEnvelope).ToArray(), weights);
        BlendEnvelope(result.AmplitudeEnvelope, corners.Select(corner => corner.AmplitudeEnvelope).ToArray(), weights);
        result.GlideMilliseconds = Linear(corner => corner.GlideMilliseconds);
        result.VelocityToAmplitude = Linear(corner => corner.VelocityToAmplitude);
        result.VelocityToFilterOctaves = Linear(corner => corner.VelocityToFilterOctaves);
        result.AnalogDriftAmount = Linear(corner => corner.AnalogDriftAmount);
        result.OutputGainDecibels = Linear(corner => corner.OutputGainDecibels);
        result.Lfo1.RateHz = Logarithmic(corner => corner.Lfo1.RateHz);
        result.Lfo2.RateHz = Logarithmic(corner => corner.Lfo2.RateHz);
        result.ModMixNoise = Linear(corner => corner.ModMixNoise);
        result.ModWheelPitchSemitones = Linear(corner => corner.ModWheelPitchSemitones);
        result.ModWheelFilterOctaves = Linear(corner => corner.ModWheelFilterOctaves);
        result.StereoWidth = Linear(corner => corner.StereoWidth);
        result.AnalogBleed = Linear(corner => corner.AnalogBleed);
        result.AnalogNoiseFloor = Linear(corner => corner.AnalogNoiseFloor);

        // Pad-Angaben des Morph-Klangs; die Z-Achse kann weiter Ziele steuern.
        result.PadX = parameters.PadX;
        result.PadY = parameters.PadY;
        result.PadZ = parameters.PadZ;
        result.PadMode = PadMode.Assign;
        result.PadAssignments = [.. parameters.PadAssignments.Select(assignment => assignment.Axis == PadAxis.Z
            ? assignment.Clone()
            : new PadAssignment { Axis = assignment.Axis })];
        result.MorphCorners = new MonoSynthParameters?[4];
        return result.Normalize();
    }

    /// <summary>Wirksame Wellenform eines Oszillators (auch bei alten Presets ohne Form).</summary>
    public static double ShapeOf(OscillatorSettings oscillator)
    {
        ArgumentNullException.ThrowIfNull(oscillator);
        return oscillator.Shape ?? oscillator.Waveform switch
        {
            Waveform.Triangle => 0.0,
            Waveform.Pulse => 3.0,
            _ => 2.0,
        };
    }

    private static void BlendEnvelope(EnvelopeSettings target, EnvelopeSettings[] corners, double[] weights)
    {
        double Log(Func<EnvelopeSettings, double> read)
            => Math.Exp(corners.Select((corner, index) => Math.Log(Math.Max(0.01, read(corner))) * weights[index]).Sum());
        double Linear(Func<EnvelopeSettings, double> read) => corners.Select((corner, index) => read(corner) * weights[index]).Sum();

        target.AttackMilliseconds = Log(corner => corner.AttackMilliseconds);
        target.DecayMilliseconds = Log(corner => corner.DecayMilliseconds);
        target.SustainLevel = Linear(corner => corner.SustainLevel);
        target.ReleaseMilliseconds = Log(corner => corner.ReleaseMilliseconds);
        target.DelayMilliseconds = Linear(corner => corner.DelayMilliseconds);
        target.HoldMilliseconds = Linear(corner => corner.HoldMilliseconds);
        target.Curve = Linear(corner => corner.Curve);
    }
}
