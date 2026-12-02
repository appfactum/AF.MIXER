namespace AF.Mixer.Dsp.Instruments.MonoSynth;

/// <summary>
/// Baukasten für die Werks-Klänge des AF Mono: kurze, verkettbare Angaben statt langer Objekt-Initialisierer, dazu
/// die Standard-Pad-Belegung je Kategorie für Presets ohne eigene.
/// </summary>
public static class MonoPresetKit
{
    /// <summary>Neutraler Ausgangsklang: ein Sägezahn, Ladder offen, kurze Hüllkurven, etwas Drift.</summary>
    public static MonoSynthParameters Sound()
    {
        MonoSynthParameters sound = new()
        {
            Oscillators =
            [
                new OscillatorSettings { Shape = 2.0, Level = 1.0 },
                new OscillatorSettings { Shape = 2.0, Level = 0.0 },
                new OscillatorSettings { Shape = 2.0, Level = 0.0 },
            ],
            FilterCutoffHz = 2_000.0,
            FilterResonance = 0.2,
            FilterDrive = 1.5,
            FilterEnvelopeAmountOctaves = 0.0,
            FilterKeyTracking = 0.4,
            FilterEnvelope = new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 300.0, SustainLevel = 0.3, ReleaseMilliseconds = 200.0 },
            AmplitudeEnvelope = new EnvelopeSettings { AttackMilliseconds = 2.0, DecayMilliseconds = 400.0, SustainLevel = 0.85, ReleaseMilliseconds = 150.0 },
            GlideMode = GlideMode.Off,
            GlideMilliseconds = 0.0,
            AnalogDriftAmount = 0.4,
            OutputGainDecibels = 0.0,
            PadX = 0.0,
            PadY = 0.0,
        };
        return sound;
    }

    /// <summary>Oszillator mit stufenloser Welle (0 Dreieck, 2 Sägezahn, 3 Rechteck, 4 schmaler Puls).</summary>
    public static MonoSynthParameters Osc(this MonoSynthParameters sound, int index, double shape, int octave = 0, double level = 1.0, double fine = 0.0, int semitone = 0, double pulseWidth = 0.5)
    {
        ArgumentNullException.ThrowIfNull(sound);
        OscillatorSettings oscillator = sound.Oscillators[index];
        oscillator.Shape = shape;
        oscillator.OctaveOffset = octave;
        oscillator.Level = level;
        oscillator.FineTuneCents = fine;
        oscillator.SemitoneOffset = semitone;
        oscillator.PulseWidth = pulseWidth;
        return sound;
    }

    /// <summary>Oszillator als reiner Sinus.</summary>
    public static MonoSynthParameters Sine(this MonoSynthParameters sound, int index, int octave = 0, double level = 1.0, int semitone = 0)
    {
        ArgumentNullException.ThrowIfNull(sound);
        OscillatorSettings oscillator = sound.Oscillators[index];
        oscillator.Shape = null;
        oscillator.Waveform = Waveform.Sine;
        oscillator.OctaveOffset = octave;
        oscillator.SemitoneOffset = semitone;
        oscillator.Level = level;
        return sound;
    }

    /// <summary>Sub-Oszillator.</summary>
    public static MonoSynthParameters Sub(this MonoSynthParameters sound, double level, SubOscillatorMode mode = SubOscillatorMode.SquareOneOctaveDown)
    {
        ArgumentNullException.ThrowIfNull(sound);
        sound.SubOscillatorLevel = level;
        sound.SubOscillatorMode = mode;
        return sound;
    }

    /// <summary>Rauschen.</summary>
    public static MonoSynthParameters Noise(this MonoSynthParameters sound, double level, NoiseColor color = NoiseColor.White)
    {
        ArgumentNullException.ThrowIfNull(sound);
        sound.NoiseLevel = level;
        sound.NoiseColor = color;
        return sound;
    }

    /// <summary>Mixer: Sättigung, Rückkopplung, Ringmodulator.</summary>
    public static MonoSynthParameters Mix(this MonoSynthParameters sound, double drive, double feedback = 0.0, double ring = 0.0)
    {
        ArgumentNullException.ThrowIfNull(sound);
        sound.MixerDrive = drive;
        sound.FeedbackLevel = feedback;
        sound.RingModulatorLevel = ring;
        return sound;
    }

    /// <summary>Filter.</summary>
    public static MonoSynthParameters Filter(this MonoSynthParameters sound, double cutoffHz, double resonance, double drive = 1.5, FilterCharacter character = FilterCharacter.Ladder, double keyTracking = 0.4)
    {
        ArgumentNullException.ThrowIfNull(sound);
        sound.FilterCutoffHz = cutoffHz;
        sound.FilterResonance = resonance;
        sound.FilterDrive = drive;
        sound.FilterCharacter = character;
        sound.FilterKeyTracking = keyTracking;
        return sound;
    }

    /// <summary>Filter-Hüllkurve mit Hub in Oktaven.</summary>
    public static MonoSynthParameters FilterEnv(this MonoSynthParameters sound, double amountOctaves, double attack, double decay, double sustain, double release)
    {
        ArgumentNullException.ThrowIfNull(sound);
        sound.FilterEnvelopeAmountOctaves = amountOctaves;
        sound.FilterEnvelope = new EnvelopeSettings { AttackMilliseconds = attack, DecayMilliseconds = decay, SustainLevel = sustain, ReleaseMilliseconds = release };
        return sound;
    }

    /// <summary>Lautstärke-Hüllkurve.</summary>
    public static MonoSynthParameters AmpEnv(this MonoSynthParameters sound, double attack, double decay, double sustain, double release)
    {
        ArgumentNullException.ThrowIfNull(sound);
        sound.AmplitudeEnvelope = new EnvelopeSettings { AttackMilliseconds = attack, DecayMilliseconds = decay, SustainLevel = sustain, ReleaseMilliseconds = release };
        return sound;
    }

    /// <summary>Gleiten.</summary>
    public static MonoSynthParameters Glide(this MonoSynthParameters sound, double milliseconds, GlideMode mode = GlideMode.LegatoOnly, GlideCurve curve = GlideCurve.Exponential)
    {
        ArgumentNullException.ThrowIfNull(sound);
        sound.GlideMilliseconds = milliseconds;
        sound.GlideMode = mode;
        sound.GlideCurve = curve;
        return sound;
    }

    /// <summary>LFO 1 oder 2 (frei oder im Songtempo; Notenwert-Index wie beim FM-Synth, 7 = 1/4, 10 = 1/8, 13 = 1/16).</summary>
    public static MonoSynthParameters Lfo(this MonoSynthParameters sound, int number, MonoLfoWaveform waveform, double rateHz, int? syncDivision = null, bool keyReset = false, double fadeMilliseconds = 0.0)
    {
        ArgumentNullException.ThrowIfNull(sound);
        MonoLfoSettings lfo = number == 1 ? sound.Lfo1 : sound.Lfo2;
        lfo.Waveform = waveform;
        lfo.RateHz = rateHz;
        lfo.IsTempoSynced = syncDivision is not null;
        lfo.SyncDivision = syncDivision ?? lfo.SyncDivision;
        lfo.IsKeyReset = keyReset;
        lfo.FadeInMilliseconds = fadeMilliseconds;
        return sound;
    }

    /// <summary>Modulationsplatz (0–1 Busse, 2–9 Matrix).</summary>
    public static MonoSynthParameters Mod(this MonoSynthParameters sound, int slot, MonoModulationSource source, MonoModulationDestination destination, double amount, MonoModulationSource via = MonoModulationSource.None)
    {
        ArgumentNullException.ThrowIfNull(sound);
        return sound.WithModulation(slot, source, destination, amount, via);
    }

    /// <summary>Pad-Ziel (Achse, Platz 0–2).</summary>
    public static MonoSynthParameters Pad(this MonoSynthParameters sound, PadAxis axis, int place, MonoModulationDestination destination, double amount)
    {
        ArgumentNullException.ThrowIfNull(sound);
        return sound.WithPad(axis, place, destination, amount);
    }

    /// <summary>Startlage des Pads.</summary>
    public static MonoSynthParameters PadAt(this MonoSynthParameters sound, double x, double y, double z = 0.0)
    {
        ArgumentNullException.ThrowIfNull(sound);
        sound.PadX = x;
        sound.PadY = y;
        sound.PadZ = z;
        return sound;
    }

    /// <summary>Freie Einstellung.</summary>
    public static MonoSynthParameters With(this MonoSynthParameters sound, Action<MonoSynthParameters> change)
    {
        ArgumentNullException.ThrowIfNull(sound);
        ArgumentNullException.ThrowIfNull(change);
        change(sound);
        return sound;
    }

    /// <summary>Ausgang: Lautstärke, Breite, Färbung, Drift.</summary>
    public static MonoSynthParameters Out(this MonoSynthParameters sound, double gainDecibels, double width = 0.0, OutputColor color = OutputColor.Clean, double drift = 0.4)
    {
        ArgumentNullException.ThrowIfNull(sound);
        sound.OutputGainDecibels = gainDecibels;
        sound.StereoWidth = width;
        sound.OutputColor = color;
        sound.AnalogDriftAmount = drift;
        return sound;
    }

    /// <summary>
    /// Letzter Schritt jedes Werks-Presets: Ohne eigene Pad-Belegung bekommt es die seiner Kategorie, mit dem Punkt
    /// links unten (dort klingt es wie beschrieben; nach rechts und oben wird es heller und bewegter).
    /// </summary>
    public static MonoSynthParameters Finish(MonoSynthParameters sound, string category)
    {
        ArgumentNullException.ThrowIfNull(sound);
        bool hasPad = sound.PadAssignments.Any(assignment => assignment.Destination != MonoModulationDestination.None);
        if (hasPad || sound.PadMode == PadMode.Morph)
        {
            return sound.Normalize();
        }

        sound.PadX = 0.0;
        sound.PadY = 0.0;
        sound.PadZ = 0.0;
        switch (category)
        {
            case MonoPresetCategories.Lead:
                sound.Pad(PadAxis.X, 0, MonoModulationDestination.Cutoff, 0.7)
                    .Pad(PadAxis.Y, 0, MonoModulationDestination.Resonance, 0.8)
                    .Pad(PadAxis.Y, 1, MonoModulationDestination.MixerDrive, 0.8)
                    .Pad(PadAxis.Z, 0, MonoModulationDestination.Oscillator2Pitch, 0.04);
                break;
            case MonoPresetCategories.Sequence:
                sound.Pad(PadAxis.X, 0, MonoModulationDestination.Cutoff, 0.8)
                    .Pad(PadAxis.Y, 0, MonoModulationDestination.Resonance, 1.0)
                    .Pad(PadAxis.Z, 0, MonoModulationDestination.FilterDrive, 0.8);
                break;
            case MonoPresetCategories.PadDrone:
                sound.Pad(PadAxis.X, 0, MonoModulationDestination.Cutoff, 0.7)
                    .Pad(PadAxis.Y, 0, MonoModulationDestination.Shape, 0.8)
                    .Pad(PadAxis.Z, 0, MonoModulationDestination.Resonance, 0.8);
                break;
            case MonoPresetCategories.Percussion:
                sound.Pad(PadAxis.X, 0, MonoModulationDestination.Cutoff, 0.8)
                    .Pad(PadAxis.Y, 0, MonoModulationDestination.Resonance, 1.0)
                    .Pad(PadAxis.Z, 0, MonoModulationDestination.NoiseLevel, 1.0);
                break;
            case MonoPresetCategories.Effects:
                sound.Pad(PadAxis.X, 0, MonoModulationDestination.Pitch, 1.0)
                    .Pad(PadAxis.Y, 0, MonoModulationDestination.Cutoff, 1.0)
                    .Pad(PadAxis.Z, 0, MonoModulationDestination.Feedback, 1.0);
                break;
            default:
                sound.Pad(PadAxis.X, 0, MonoModulationDestination.Cutoff, 0.8)
                    .Pad(PadAxis.Y, 0, MonoModulationDestination.Resonance, 1.0)
                    .Pad(PadAxis.Z, 0, MonoModulationDestination.MixerDrive, 1.0);
                break;
        }

        return sound.Normalize();
    }
}
