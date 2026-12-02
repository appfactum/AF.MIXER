using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Poly;

/// <summary>Quelle der Pulsbreite am Juno-60 (Schalter PWM).</summary>
public enum Juno60PulseWidthSource
{
    /// <summary>LFO: die Breite pendelt zwischen Rechteck und der Stellung des Reglers.</summary>
    Lfo,

    /// <summary>MAN: feste Breite nach dem Regler.</summary>
    Manual,

    /// <summary>ENV: die Hüllkurve öffnet die Breite bis zur Stellung des Reglers.</summary>
    Envelope,
}

/// <summary>
/// Ein Klang in den Stellungen des Bedienfelds eines Roland Juno-60: alle Schieber 0 … 10 wie auf dem Gerät und in
/// den Klangtabellen des Herstellers. <see cref="ToParameters"/> rechnet ihn mit <see cref="Juno60Calibration"/> in
/// einen Klang von AF Poly (Modell JU-60) um – so lassen sich Klangtabellen eins zu eins eintragen.
/// </summary>
public sealed class Juno60Patch
{
    /// <summary>Fußlage des DCO: −1 = 16', 0 = 8', +1 = 4'.</summary>
    public int Range { get; set; }

    /// <summary>LFO RATE 0 … 10.</summary>
    public double LfoRate { get; set; }

    /// <summary>LFO DELAY TIME 0 … 10.</summary>
    public double LfoDelay { get; set; }

    /// <summary>LFO TRIG MODE auf MAN: der LFO wirkt nur, solange der Spieler ihn zuschaltet (in AF Poly: Modulationsrad).</summary>
    public bool IsLfoManual { get; set; }

    /// <summary>DCO LFO (Vibrato) 0 … 10.</summary>
    public double DcoLfo { get; set; }

    /// <summary>DCO PWM 0 … 10.</summary>
    public double Pwm { get; set; }

    /// <summary>Schalter PWM: LFO, MAN oder ENV.</summary>
    public Juno60PulseWidthSource PwmSource { get; set; } = Juno60PulseWidthSource.Manual;

    /// <summary>Puls eingeschaltet.</summary>
    public bool HasPulse { get; set; }

    /// <summary>Sägezahn eingeschaltet.</summary>
    public bool HasSaw { get; set; }

    /// <summary>SUB OSC 0 … 10 (0 = aus).</summary>
    public double Sub { get; set; }

    /// <summary>NOISE 0 … 10.</summary>
    public double Noise { get; set; }

    /// <summary>HPF-Stufe 0 … 3.</summary>
    public int HighPass { get; set; }

    /// <summary>VCF FREQ 0 … 10.</summary>
    public double Cutoff { get; set; }

    /// <summary>VCF RES 0 … 10.</summary>
    public double Resonance { get; set; }

    /// <summary>VCF ENV 0 … 10.</summary>
    public double FilterEnvelope { get; set; }

    /// <summary>Polarität der Hüllkurve am Filter umgekehrt (Schalter auf dem unteren Symbol).</summary>
    public bool IsFilterEnvelopeInverted { get; set; }

    /// <summary>VCF LFO 0 … 10.</summary>
    public double FilterLfo { get; set; }

    /// <summary>VCF KYBD 0 … 10.</summary>
    public double KeyFollow { get; set; }

    /// <summary>VCA auf GATE statt ENV.</summary>
    public bool IsGated { get; set; }

    /// <summary>VCA LEVEL −5 … +5 (Mitte = 0).</summary>
    public double Level { get; set; }

    /// <summary>ENV A 0 … 10.</summary>
    public double Attack { get; set; }

    /// <summary>ENV D 0 … 10.</summary>
    public double Decay { get; set; }

    /// <summary>ENV S 0 … 10.</summary>
    public double Sustain { get; set; }

    /// <summary>ENV R 0 … 10.</summary>
    public double Release { get; set; }

    /// <summary>CHORUS: 0 = aus, 1 = I, 2 = II, 3 = I+II.</summary>
    public int Chorus { get; set; }

    /// <summary>Rechnet die Stellungen in einen Klang von AF Poly um.</summary>
    /// <param name="calibration">Abgleich (null = Standard, an Aufnahmen eines Juno-60 ausgerichtet).</param>
    public PolyParameters ToParameters(Juno60Calibration? calibration = null)
    {
        Juno60Calibration cal = calibration ?? Juno60Calibration.Default;
        PolyParameters sound = PolyModels.Apply(new PolyParameters(), PolyModel.Ju60);

        // ---- DCO ----
        PolyOscillatorSettings oscillator = sound.Oscillators[0];
        bool hasOscillator = HasSaw || HasPulse;
        oscillator.Level = hasOscillator ? 1.0 : 0.0;
        oscillator.Saw = HasSaw ? 1.0 : 0.0;
        oscillator.Pulse = HasPulse ? cal.PulseLevel : 0.0;
        oscillator.Triangle = 0.0;
        oscillator.IsPulseInverted = cal.IsPulseInverted;
        oscillator.Octave = Math.Clamp(Range, -1, 1);
        double pwm = Unit(Pwm);

        // Der umgekehrte Puls ist so lange oben, wie der gewöhnliche unten ist: die Breite läuft dann von 50 % abwärts.
        double widthDirection = cal.IsPulseInverted ? -1.0 : 1.0;
        double widthRange = widthDirection * Juno60Calibration.InterpolateLinear(cal.PulseWidthOffset, Pwm);
        oscillator.PulseWidth = PwmSource switch
        {
            Juno60PulseWidthSource.Manual => 0.5 + widthRange,
            Juno60PulseWidthSource.Lfo => 0.5 + (0.5 * widthRange),
            _ => 0.5,
        };
        sound.SubLevel = cal.SubLevel * Math.Pow(Unit(Sub), cal.SubExponent);
        sound.SubOctaves = 1;
        sound.NoiseLevel = cal.NoiseLevel * Math.Pow(Unit(Noise), cal.NoiseExponent);
        sound.NoiseCutoffHz = cal.NoiseCutoffHz;
        sound.IsMixerSumming = true;
        sound.HighPassHz = cal.HighPassHz[Math.Clamp(HighPass, 0, 3)];

        // ---- VCF ----
        sound.FilterType = PolyFilterType.Ota24;
        sound.FilterCutoffHz = Math.Pow(2.0, Juno60Calibration.InterpolateLinear(cal.CutoffOctaves, Cutoff));
        sound.FilterResonance = Math.Clamp(Juno60Calibration.InterpolateLinear(cal.ResonanceAmount, Resonance), 0.0, 1.0);
        sound.FilterEnvelopeOctaves = (IsFilterEnvelopeInverted ? -1.0 : 1.0) * Juno60Calibration.InterpolateLinear(cal.EnvelopeOctaves, FilterEnvelope);
        sound.FilterKeyTracking = Unit(KeyFollow);
        sound.FilterVelocityOctaves = 0.0;
        sound.FilterHeadroomDecibels = cal.FilterHeadroomDecibels;
        sound.FilterDrive = 0.0;
        sound.MixerDrive = 0.0;

        // ---- ENV und VCA: eine Hüllkurve für Filter und Lautstärke ----
        double decayCurve = MonoSynth.MonoEnvelope.DecayCurveFor(cal.DecayTargetRatio);
        foreach (MonoSynth.EnvelopeSettings envelope in (MonoSynth.EnvelopeSettings[])[sound.FilterEnvelope, sound.AmplitudeEnvelope])
        {
            envelope.AttackMilliseconds = Juno60Calibration.Interpolate(cal.AttackMilliseconds, Attack);
            envelope.DecayMilliseconds = Juno60Calibration.Interpolate(cal.DecayMilliseconds, Decay);
            envelope.SustainLevel = Unit(Sustain);
            envelope.ReleaseMilliseconds = Juno60Calibration.Interpolate(cal.DecayMilliseconds, Release);
            envelope.Curve = cal.EnvelopeCurve;
            envelope.DecayCurve = decayCurve;
        }

        sound.IsAmplitudeGated = IsGated;
        sound.VelocityToAmplitude = 0.0;
        sound.OutputGainDecibels = cal.OutputDecibels + (cal.LevelDecibelsPerStep * Level);

        // ---- LFO: einer für alle Stimmen, Verzögerung ab der ersten Taste ----
        WaveLfoSettings lfo = sound.Lfos[0];
        lfo.Shape = cal.LfoShape;
        lfo.RateHz = Juno60Calibration.Interpolate(cal.LfoRateHz, LfoRate);
        lfo.IsPerVoice = false;
        lfo.IsRetriggered = false;
        lfo.IsTempoSynced = false;
        lfo.IsUnipolar = false;
        lfo.DelayMilliseconds = Juno60Calibration.InterpolateLinear(cal.LfoDelayMilliseconds, LfoDelay);
        lfo.FadeMilliseconds = Juno60Calibration.InterpolateLinear(cal.LfoFadeMilliseconds, LfoDelay);
        sound.IsLfoDelayShared = true;
        PolyModSource via = IsLfoManual ? PolyModSource.ModWheel : PolyModSource.None;
        if (DcoLfo > 0.0)
        {
            PolyPresets.Mod(sound, PolyModSource.Lfo1, PolyModDestination.Pitch, cal.VibratoSemitones * Juno60Calibration.InterpolateLinear(cal.LfoDepth, DcoLfo) / 24.0, via);
        }

        if (FilterLfo > 0.0)
        {
            PolyPresets.Mod(sound, PolyModSource.Lfo1, PolyModDestination.Cutoff, cal.FilterLfoOctaves * Juno60Calibration.InterpolateLinear(cal.LfoDepth, FilterLfo) / 5.0, via);
        }

        if (HasPulse && pwm > 0.0 && PwmSource == Juno60PulseWidthSource.Lfo)
        {
            // PWM = LFO greift den LFO vor seiner Verzögerung ab und wirkt immer (auch bei LFO TRIG auf MAN): dafür
            // läuft LFO 2 im selben Tempo ohne Verzögerung mit.
            WaveLfoSettings pulseLfo = sound.Lfos[1];
            pulseLfo.Shape = cal.LfoShape;
            pulseLfo.RateHz = lfo.RateHz;
            pulseLfo.IsPerVoice = false;
            pulseLfo.IsRetriggered = false;
            pulseLfo.IsTempoSynced = false;
            pulseLfo.DelayMilliseconds = 0.0;
            pulseLfo.FadeMilliseconds = 0.0;
            PolyPresets.Mod(sound, PolyModSource.Lfo2, PolyModDestination.Oscillator1PulseWidth, 0.5 * widthRange / 0.45);
        }
        else if (HasPulse && pwm > 0.0 && PwmSource == Juno60PulseWidthSource.Envelope)
        {
            PolyPresets.Mod(sound, PolyModSource.FilterEnvelope, PolyModDestination.Oscillator1PulseWidth, widthRange / 0.45);
        }

        // ---- Chorus ----
        sound.Effects.Chorus.Mode = Chorus switch
        {
            1 => PolyChorusMode.One,
            2 => PolyChorusMode.Two,
            3 => PolyChorusMode.Both,
            _ => PolyChorusMode.Off,
        };
        sound.Effects.Chorus.Mix = cal.ChorusMix;

        // ---- Stimmen: sechs am Gerät, in AF Poly die kleinste Stufe; DCO und Filter streuen kaum ----
        sound.VoiceCount = 8;
        sound.Vintage = cal.Vintage;
        sound.PanSpread = 0.0;
        sound.UnisonVoices = 1;
        return sound.Normalize();
    }

    private static double Unit(double slider) => Math.Clamp(double.IsFinite(slider) ? slider : 0.0, 0.0, 10.0) / 10.0;
}

/// <summary>
/// Abgleich zwischen den Schiebern eines Juno-60 und den Größen von AF Poly. Die Zeiten stammen aus Messungen am Gerät
/// (Schieber 0, 2,5, 5, 7,5 und 10), die übrigen Werte sind an Aufnahmen der Werksklänge ausgerichtet.
/// </summary>
public sealed class Juno60Calibration
{
    /// <summary>Der Standard-Abgleich.</summary>
    public static Juno60Calibration Default { get; } = new();

    /// <summary>Dauer des Anstiegs in ms bei Schieber 0, 2,5, 5, 7,5 und 10.</summary>
    public double[] AttackMilliseconds { get; set; } = [1.0, 30.0, 240.0, 650.0, 3_250.0];

    /// <summary>Dauer von Abfall und Ausklang in ms (bis das Gerät verstummt) bei Schieber 0, 2,5, 5, 7,5 und 10.</summary>
    public double[] DecayMilliseconds { get; set; } = [2.0, 106.0, 1_180.0, 5_340.0, 21_760.0];

    /// <summary>Tempo des LFO in Hz bei Schieber 0, 2,5, 5, 7,5 und 10.</summary>
    public double[] LfoRateHz { get; set; } = [0.3, 0.85, 3.39, 11.49, 22.22];

    /// <summary>Verzögerung des LFO in ms bei Schieber 0, 2,5, 5, 7,5 und 10.</summary>
    public double[] LfoDelayMilliseconds { get; set; } = [0.0, 30.0, 370.0, 1_000.0, 2_500.0];

    /// <summary>Einblendzeit des LFO in ms bei Schieber 0, 2,5, 5, 7,5 und 10.</summary>
    public double[] LfoFadeMilliseconds { get; set; } = [0.0, 60.0, 220.0, 540.0, 1_250.0];

    /// <summary>Form des LFO.</summary>
    public WaveLfoShape LfoShape { get; set; } = WaveLfoShape.Triangle;

    /// <summary>Anteil der vollen LFO-Tiefe bei DCO LFO bzw. VCF LFO 0, 2,5, 5, 7,5 und 10 (die Schieber greifen unten sanfter).</summary>
    public double[] LfoDepth { get; set; } = [0.0, 0.14, 0.43, 0.73, 1.0];

    /// <summary>
    /// Grenzfrequenz (−12 dB, ohne Tastaturverfolgung) als log2(Hz) bei VCF FREQ 0, 2,5, 5, 7,5 und 10; gemessen
    /// 63 Hz, 1,3 kHz und 16 kHz in der Mitte, die Enden fortgeschrieben.
    /// </summary>
    public double[] CutoffOctaves { get; set; } = [1.0, 6.5, 9.62, 13.99, 16.74];

    /// <summary>Resonanz von AF Poly bei VCF RES 0, 2,5, 5, 7,5 und 10 (bei 10 schwingt das Filter).</summary>
    public double[] ResonanceAmount { get; set; } = [0.0, 0.2, 0.62, 0.86, 1.0];

    /// <summary>Reserve des Filters in dB: um so viel steht die Resonanz über dem Pegel, bei dem AF Poly sie sonst begrenzt.</summary>
    public double FilterHeadroomDecibels { get; set; } = 12.0;

    /// <summary>
    /// Oktaven der Hüllkurve bei VCF ENV 0, 2,5, 5, 7,5 und 10 (gemessen 5,5 Oktaven bei 5 und knapp 13 bei 10; der
    /// obere Teil ist an den Bläser-Klängen ausgerichtet). AF Poly begrenzt auf zwölf Oktaven.
    /// </summary>
    public double[] EnvelopeOctaves { get; set; } = [0.0, 2.25, 5.4, 9.0, 15.8];

    /// <summary>Oktaven des LFO am Filter bei VCF LFO 10 (je Richtung).</summary>
    public double FilterLfoOctaves { get; set; } = 3.0;

    /// <summary>Halbtöne des Vibratos bei DCO LFO 10 (je Richtung).</summary>
    public double VibratoSemitones { get; set; } = 2.25;

    /// <summary>Abstand der Pulsbreite von 50 % bei PWM 0, 2,5, 5, 7,5 und 10 (gemessen: 50, 45, 31, 17 und 5 %).</summary>
    public double[] PulseWidthOffset { get; set; } = [0.0, 0.06, 0.21, 0.35, 0.446];

    /// <summary>Der Puls ist im späten Teil der Sägezahn-Rampe oben (Komparator am Sägezahn).</summary>
    public bool IsPulseInverted { get; set; } = true;

    /// <summary>Pegel des Pulses neben dem Sägezahn.</summary>
    public double PulseLevel { get; set; } = 1.0;

    /// <summary>Pegel des Sub-Oszillators bei SUB 10.</summary>
    public double SubLevel { get; set; } = 0.9;

    /// <summary>Kennlinie des Schiebers SUB (1 = linear).</summary>
    public double SubExponent { get; set; } = 1.3;

    /// <summary>Pegel des Rauschens bei NOISE 10 (vor dem Tiefpass so laut wie der Puls).</summary>
    public double NoiseLevel { get; set; } = 1.78;

    /// <summary>Kennlinie des Schiebers NOISE (1 = linear).</summary>
    public double NoiseExponent { get; set; } = 1.2;

    /// <summary>Tiefpass hinter dem Rauschgenerator in Hz.</summary>
    public double NoiseCutoffHz { get; set; } = 6_000.0;

    /// <summary>Grenzfrequenz des Hochpasses je Stufe 0 … 3 in Hz (10 = aus).</summary>
    public double[] HighPassHz { get; set; } = [10.0, 250.0, 555.0, 1_170.0];

    /// <summary>Form der Hüllkurven (trifft die gemessene Kurve des Anstiegs).</summary>
    public double EnvelopeCurve { get; set; } = 0.929;

    /// <summary>Ausgangspegel bei VCA LEVEL 0 in dB (gleicht die Reserve des Filters und den addierenden Mixer aus).</summary>
    public double OutputDecibels { get; set; } = -9.0;

    /// <summary>dB je Schritt von VCA LEVEL.</summary>
    public double LevelDecibelsPerStep { get; set; } = 2.0;

    /// <summary>Anteil des Chorus.</summary>
    public double ChorusMix { get; set; } = 1.0;

    /// <summary>Vintage (Streuung der Stimmen).</summary>
    public double Vintage { get; set; } = 0.2;

    /// <summary>
    /// Ziel von Abfall und Ausklang unter null (Anteil des Wegs): Das Gerät läuft auf 2,5 % unter null zu und endet bei
    /// null, die gemessenen Dauern gelten bis dorthin.
    /// </summary>
    public double DecayTargetRatio { get; set; } = 0.02;

    /// <summary>Wert zwischen den fünf Messpunkten (Schieber 0, 2,5, 5, 7,5, 10), geometrisch – Zeiten und Tempi wachsen exponentiell.</summary>
    public static double Interpolate(double[] table, double slider)
    {
        (int index, double fraction) = Locate(table, slider);
        double low = Math.Max(1e-6, table[index]);
        double high = Math.Max(1e-6, table[Math.Min(index + 1, table.Length - 1)]);
        return low * Math.Pow(high / low, fraction);
    }

    /// <summary>Wert zwischen den fünf Messpunkten, linear (für Tabellen, die bei null beginnen).</summary>
    public static double InterpolateLinear(double[] table, double slider)
    {
        (int index, double fraction) = Locate(table, slider);
        double low = table[index];
        double high = table[Math.Min(index + 1, table.Length - 1)];
        return low + ((high - low) * fraction);
    }

    private static (int Index, double Fraction) Locate(double[] table, double slider)
    {
        ArgumentNullException.ThrowIfNull(table);
        double position = Math.Clamp(double.IsFinite(slider) ? slider : 0.0, 0.0, 10.0) / 10.0 * (table.Length - 1);
        int index = Math.Min((int)position, table.Length - 2);
        return (index, position - index);
    }
}
