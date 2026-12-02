namespace AF.Mixer.Dsp.Instruments.Fm;

/// <summary>Kategorien der AF.MIXER-Werks-Presets (im Klangmenü und im Preset-Browser).</summary>
public static class FmPresetCategories
{
    /// <summary>E-Pianos, Clavinet, Orgeln.</summary>
    public const string Keys = "AF.MIXER · Keys";

    /// <summary>Bässe.</summary>
    public const string Bass = "AF.MIXER · Bass";

    /// <summary>Solo-Klänge.</summary>
    public const string Lead = "AF.MIXER · Lead";

    /// <summary>Flächen.</summary>
    public const string Pad = "AF.MIXER · Pad";

    /// <summary>Glocken und Mallets.</summary>
    public const string Bells = "AF.MIXER · Bells";

    /// <summary>Bläser und Streicher.</summary>
    public const string BrassStrings = "AF.MIXER · Brass & Strings";

    /// <summary>Effekte und Klänge für MPE-Controller.</summary>
    public const string Expressive = "AF.MIXER · FX & MPE";

    /// <summary>Alle Kategorien in Menü-Reihenfolge.</summary>
    public static IReadOnlyList<string> All { get; } = [Keys, Bass, Lead, Pad, Bells, BrassStrings, Expressive];
}

/// <summary>
/// Werks-Bibliothek mit acht Operatoren (Etappe 6): Klänge, die Filter, Unisono, Mono/Legato, Portamento, LFOs,
/// Modulationsmatrix und MPE nutzen. Einige bauen auf bewährten DX7-ROM-Voices auf und erweitern sie.
/// </summary>
public static class FmFactoryPresets
{
    /// <summary>Vintage-E-Piano: DX7-Tines mit Vintage-Charakter, Auto-Pan und Druck auf die Helligkeit.</summary>
    public static InstrumentPreset<FmPatch> VintageTines { get; } = new(
        "fm8.vintage-tines",
        new LocalizedName("Vintage Tines", "Vintage-Tines"),
        () =>
        {
            FmPatch patch = FmPatch.FromDx7(FmPresets.TineElectricPiano.CreateParameters());
            patch.Name = "VINTAGE EP";
            patch.VintageAmount = 0.45;
            patch.VelocityCurve = FmVelocityCurve.Soft;
            patch.Lfo2.RateHz = 4.2;
            Route(patch, FmModulationSource.Lfo2, FmModulationDestination.Pan, 0.45);
            Route(patch, FmModulationSource.Aftertouch, FmModulationDestination.ModulatorLevels, 0.15);
            return patch;
        });

    /// <summary>Clavinet mit Hüllkurven-Filter („Auto-Wah“), Druck öffnet weiter.</summary>
    public static InstrumentPreset<FmPatch> FunkClavWah { get; } = new(
        "fm8.funk-clav-wah",
        new LocalizedName("Funk Clav Wah", "Funk-Clav-Wah"),
        () =>
        {
            FmPatch patch = Rom("dx7rom.funk-clav");
            patch.Name = "CLAV WAH";
            patch.Filter.Type = FmFilterType.LowPass12;
            patch.Filter.CutoffHz = 900.0;
            patch.Filter.Resonance = 0.45;
            patch.Filter.EnvelopeAmount = 0.45;
            patch.Filter.VelocityAmount = 0.4;
            patch.Filter.KeyTracking = 0.4;
            patch.ModEnvelope1.AttackSeconds = 0.0;
            patch.ModEnvelope1.DecaySeconds = 0.25;
            patch.ModEnvelope1.Sustain = 0.15;
            patch.ModEnvelope1.ReleaseSeconds = 0.15;
            Route(patch, FmModulationSource.Aftertouch, FmModulationDestination.FilterCutoff, 0.3);
            return patch;
        });

    /// <summary>Orgel aus Zugriegel-FM mit leichtem Chorus-Vibrato und langsam kreisendem Panorama.</summary>
    public static InstrumentPreset<FmPatch> StageOrgan { get; } = new(
        "fm8.stage-organ",
        new LocalizedName("Stage Organ", "Bühnenorgel"),
        () =>
        {
            FmPatch patch = FmPatch.FromDx7(FmPresets.DrawbarFm.CreateParameters());
            patch.Name = "STAGE ORGAN";
            patch.Lfo2.RateHz = 6.6;
            patch.Lfo3.RateHz = 0.8;
            patch.Lfo3.Waveform = FmLfoWaveform.Sine;
            Route(patch, FmModulationSource.Lfo2, FmModulationDestination.Pitch, 0.003);
            Route(patch, FmModulationSource.Lfo3, FmModulationDestination.Pan, 0.3);
            Route(patch, FmModulationSource.ModWheel, FmModulationDestination.Lfo3Rate, 0.6);
            return patch;
        });

    /// <summary>Acid-Bass: Sägezahn mit FM-Biss, resonanter 24-dB-Filter, Mono-Legato mit Portamento.</summary>
    public static InstrumentPreset<FmPatch> AcidFmBass { get; } = new(
        "fm8.acid-fm-bass",
        new LocalizedName("Acid FM Bass", "Acid-FM-Bass"),
        () =>
        {
            FmPatch patch = Empty("ACID BASS");
            Operator(patch, 1, op =>
            {
                op.IsCarrier = true;
                op.Waveform = FmWaveform.Saw;
                op.Rates = [99, 99, 99, 70];
                op.Levels = [99, 99, 99, 0];
                op.OutputLevel = 96;
            });
            Operator(patch, 2, op =>
            {
                op.Rates = [99, 60, 40, 60];
                op.Levels = [99, 40, 0, 0];
                op.OutputLevel = 58;
                op.VelocitySensitivity = 3;
            });
            patch.SetModulationDepth(2, 1, 1.0);
            patch.PlayMode = PolyphonicPlayMode.Legato;
            patch.PortamentoSeconds = 0.07;
            patch.IsPortamentoLegatoOnly = true;
            patch.TransposeSemitones = -12;
            patch.Filter.Type = FmFilterType.LowPass24;
            patch.Filter.CutoffHz = 280.0;
            patch.Filter.Resonance = 0.65;
            patch.Filter.EnvelopeAmount = 0.75;
            patch.Filter.KeyTracking = 0.3;
            patch.Filter.VelocityAmount = 0.4;
            patch.Filter.Drive = 0.35;
            patch.ModEnvelope1.AttackSeconds = 0.0;
            patch.ModEnvelope1.DecaySeconds = 0.22;
            patch.ModEnvelope1.Sustain = 0.05;
            patch.ModEnvelope1.ReleaseSeconds = 0.1;
            Route(patch, FmModulationSource.Macro1, FmModulationDestination.FilterCutoff, 0.5);
            Route(patch, FmModulationSource.Macro2, FmModulationDestination.FilterResonance, 0.35);
            return patch;
        });

    /// <summary>Tiefer Sub-Bass mit kurzem FM-Anschlag, mono.</summary>
    public static InstrumentPreset<FmPatch> DeepSub { get; } = new(
        "fm8.deep-sub",
        new LocalizedName("Deep Sub", "Tiefer Sub"),
        () =>
        {
            FmPatch patch = Empty("DEEP SUB");
            Operator(patch, 1, op =>
            {
                op.IsCarrier = true;
                op.Rates = [99, 50, 99, 75];
                op.Levels = [99, 94, 94, 0];
                op.OutputLevel = 99;
            });
            Operator(patch, 2, op =>
            {
                op.Rates = [99, 75, 50, 70];
                op.Levels = [99, 0, 0, 0];
                op.OutputLevel = 62;
                op.VelocitySensitivity = 4;
            });
            patch.SetModulationDepth(2, 1, 1.0);
            patch.PlayMode = PolyphonicPlayMode.Mono;
            patch.TransposeSemitones = -12;
            patch.VelocityCurve = FmVelocityCurve.Soft;
            patch.Filter.Type = FmFilterType.LowPass12;
            patch.Filter.CutoffHz = 900.0;
            patch.Filter.KeyTracking = 0.0;
            return patch;
        });

    /// <summary>Wobble-Bass: Synth-Bass durch resonanten Filter, LFO im Songtempo (Achtel).</summary>
    public static InstrumentPreset<FmPatch> WobbleBass { get; } = new(
        "fm8.wobble-bass",
        new LocalizedName("Wobble Bass", "Wobble-Bass"),
        () =>
        {
            FmPatch patch = Rom("dx7rom.syn-bass-1");
            patch.Name = "WOBBLE";
            patch.PlayMode = PolyphonicPlayMode.Mono;
            patch.Filter.Type = FmFilterType.LowPass24;
            patch.Filter.CutoffHz = 350.0;
            patch.Filter.Resonance = 0.5;
            patch.Filter.KeyTracking = 0.3;
            patch.Filter.Drive = 0.25;
            patch.Lfo2.IsTempoSynced = true;
            patch.Lfo2.SyncDivision = 10;
            patch.Lfo2.IsKeySyncOn = true;
            Route(patch, FmModulationSource.Lfo2, FmModulationDestination.FilterCutoff, 0.4);
            Route(patch, FmModulationSource.ModWheel, FmModulationDestination.Lfo2Rate, 0.25);
            Route(patch, FmModulationSource.Macro1, FmModulationDestination.FilterCutoff, 0.4);
            return patch;
        });

    /// <summary>Breiter Sägezahn-Lead: zwei Sägezähne, Unisono, Legato-Portamento, Vibrato übers Modulationsrad.</summary>
    public static InstrumentPreset<FmPatch> SawLead { get; } = new(
        "fm8.saw-lead",
        new LocalizedName("Wide Saw Lead", "Breiter Säge-Lead"),
        () =>
        {
            FmPatch patch = Empty("SAW LEAD");
            foreach ((int number, int detune, double pan) in new[] { (1, 4, -0.3), (3, 10, 0.3) })
            {
                Operator(patch, number, op =>
                {
                    op.IsCarrier = true;
                    op.Waveform = FmWaveform.Saw;
                    op.Rates = [99, 70, 99, 72];
                    op.Levels = [99, 92, 92, 0];
                    op.OutputLevel = 92;
                    op.Detune = detune;
                    op.Pan = pan;
                });
            }

            Operator(patch, 2, op =>
            {
                op.Coarse = 2;
                op.Rates = [99, 55, 40, 60];
                op.Levels = [99, 50, 30, 0];
                op.OutputLevel = 50;
            });
            patch.SetModulationDepth(2, 1, 1.0);
            patch.PlayMode = PolyphonicPlayMode.Legato;
            patch.PortamentoSeconds = 0.05;
            patch.IsPortamentoLegatoOnly = true;
            patch.UnisonVoices = 3;
            patch.UnisonDetuneCents = 18.0;
            patch.UnisonSpread = 0.5;
            patch.Filter.Type = FmFilterType.LowPass12;
            patch.Filter.CutoffHz = 5_000.0;
            patch.Filter.EnvelopeAmount = 0.2;
            patch.ModEnvelope1.DecaySeconds = 0.5;
            patch.ModEnvelope1.Sustain = 0.3;
            patch.Lfo2.RateHz = 5.5;
            patch.Lfo2.DelaySeconds = 0.25;
            patch.Lfo2.FadeSeconds = 0.4;
            Route(patch, FmModulationSource.Lfo2, FmModulationDestination.Pitch, 0.015, FmModulationSource.ModWheel);
            Route(patch, FmModulationSource.Aftertouch, FmModulationDestination.FilterCutoff, 0.25);
            return patch;
        });

    /// <summary>Hohler Lead für Blaswandler oder Aftertouch: beide öffnen den Filter.</summary>
    public static InstrumentPreset<FmPatch> BreathLead { get; } = new(
        "fm8.breath-lead",
        new LocalizedName("Hollow Breath Lead", "Hohler Hauch-Lead"),
        () =>
        {
            FmPatch patch = Empty("BREATH LEAD");
            Operator(patch, 1, op =>
            {
                op.IsCarrier = true;
                op.Waveform = FmWaveform.SpectralOdd;
                op.Skirt = 3;
                op.Rates = [80, 60, 99, 65];
                op.Levels = [99, 95, 95, 0];
                op.OutputLevel = 95;
            });
            Operator(patch, 2, op =>
            {
                op.Rates = [70, 50, 40, 60];
                op.Levels = [99, 70, 60, 0];
                op.OutputLevel = 45;
            });
            Operator(patch, 3, op =>
            {
                op.Waveform = FmWaveform.Noise;
                op.Rates = [90, 70, 99, 60];
                op.Levels = [99, 50, 50, 0];
                op.OutputLevel = 38;
                op.IsCarrier = true;
            });
            patch.SetModulationDepth(2, 1, 1.0);
            patch.PlayMode = PolyphonicPlayMode.Legato;
            patch.PortamentoSeconds = 0.04;
            patch.IsPortamentoLegatoOnly = true;
            patch.Filter.Type = FmFilterType.LowPass12;
            patch.Filter.CutoffHz = 1_800.0;
            patch.Filter.Resonance = 0.3;
            patch.Lfo2.RateHz = 5.0;
            patch.Lfo2.DelaySeconds = 0.4;
            patch.Lfo2.FadeSeconds = 0.5;
            Route(patch, FmModulationSource.Breath, FmModulationDestination.FilterCutoff, 0.4);
            Route(patch, FmModulationSource.Aftertouch, FmModulationDestination.FilterCutoff, 0.4);
            Route(patch, FmModulationSource.Lfo2, FmModulationDestination.Pitch, 0.006);
            return patch;
        });

    /// <summary>Breite Sägezahn-Fläche: vier Sägezähne, Unisono, langsamer Filter und weicher Zufall.</summary>
    public static InstrumentPreset<FmPatch> SawEnsemblePad { get; } = new(
        "fm8.saw-ensemble-pad",
        new LocalizedName("Saw Ensemble Pad", "Säge-Ensemble-Fläche"),
        () =>
        {
            FmPatch patch = Empty("SAW PAD");
            int[] detunes = [3, 11, 6, 8];
            double[] pans = [-0.6, -0.2, 0.2, 0.6];
            for (int index = 0; index < 4; index++)
            {
                int detune = detunes[index];
                double pan = pans[index];
                Operator(patch, (index * 2) + 1, op =>
                {
                    op.IsCarrier = true;
                    op.Waveform = FmWaveform.Saw;
                    op.Rates = [45, 30, 25, 38];
                    op.Levels = [99, 95, 92, 0];
                    op.OutputLevel = 90;
                    op.Detune = detune;
                    op.Pan = pan;
                });
            }

            patch.UnisonVoices = 2;
            patch.UnisonDetuneCents = 10.0;
            patch.UnisonSpread = 0.8;
            patch.Filter.Type = FmFilterType.LowPass24;
            patch.Filter.CutoffHz = 2_200.0;
            patch.Filter.Resonance = 0.25;
            patch.Filter.EnvelopeAmount = 0.2;
            patch.ModEnvelope1.AttackSeconds = 1.2;
            patch.ModEnvelope1.DecaySeconds = 2.0;
            patch.ModEnvelope1.Sustain = 0.6;
            patch.ModEnvelope1.ReleaseSeconds = 1.5;
            patch.Lfo3.RateHz = 0.15;
            patch.Lfo3.Waveform = FmLfoWaveform.SmoothRandom;
            patch.Lfo3.IsKeySyncOn = false;
            Route(patch, FmModulationSource.Lfo3, FmModulationDestination.FilterCutoff, 0.08);
            Route(patch, FmModulationSource.Aftertouch, FmModulationDestination.FilterCutoff, 0.2);
            return patch;
        });

    /// <summary>Bewegte Spektral-Fläche: Zufall auf der Helligkeit, kreisendes Panorama, Druck macht heller.</summary>
    public static InstrumentPreset<FmPatch> MotionPad { get; } = new(
        "fm8.motion-pad",
        new LocalizedName("Motion Pad", "Bewegte Fläche"),
        () =>
        {
            FmPatch patch = FmPresets.SpectralPad.CreateParameters();
            patch.Name = "MOTION PAD";
            patch.Lfo2.RateHz = 0.3;
            patch.Lfo2.Waveform = FmLfoWaveform.SmoothRandom;
            patch.Lfo3.RateHz = 0.11;
            patch.Lfo3.Waveform = FmLfoWaveform.Triangle;
            patch.Lfo3.IsKeySyncOn = false;
            Route(patch, FmModulationSource.Lfo2, FmModulationDestination.ModulatorLevels, 0.12);
            Route(patch, FmModulationSource.Lfo3, FmModulationDestination.Pan, 0.4);
            Route(patch, FmModulationSource.Aftertouch, FmModulationDestination.ModulatorLevels, 0.2);
            return patch;
        });

    /// <summary>Luftiger Chor aus resonanten Spektralformen mit spät einsetzendem Vibrato.</summary>
    public static InstrumentPreset<FmPatch> AirChoir { get; } = new(
        "fm8.air-choir",
        new LocalizedName("Air Choir", "Luftiger Chor"),
        () =>
        {
            FmPatch patch = Empty("AIR CHOIR");
            int[] resonances = [2, 4, 3];
            double[] pans = [-0.4, 0.4, 0.0];
            int[] detunes = [5, 9, 7];
            for (int index = 0; index < 3; index++)
            {
                int resonance = resonances[index];
                double pan = pans[index];
                int detune = detunes[index];
                Operator(patch, index + 1, op =>
                {
                    op.IsCarrier = true;
                    op.Waveform = FmWaveform.SpectralResonant;
                    op.Skirt = 3;
                    op.Resonance = resonance;
                    op.Rates = [40, 30, 99, 35];
                    op.Levels = [99, 96, 96, 0];
                    op.OutputLevel = 88;
                    op.Detune = detune;
                    op.Pan = pan;
                });
            }

            Operator(patch, 4, op =>
            {
                op.Waveform = FmWaveform.Noise;
                op.IsCarrier = true;
                op.Rates = [35, 30, 99, 35];
                op.Levels = [99, 90, 90, 0];
                op.OutputLevel = 40;
            });
            patch.UnisonVoices = 2;
            patch.UnisonDetuneCents = 12.0;
            patch.UnisonSpread = 0.7;
            patch.Filter.Type = FmFilterType.LowPass12;
            patch.Filter.CutoffHz = 3_500.0;
            patch.Lfo2.RateHz = 5.2;
            patch.Lfo2.DelaySeconds = 0.5;
            patch.Lfo2.FadeSeconds = 0.8;
            Route(patch, FmModulationSource.Lfo2, FmModulationDestination.Pitch, 0.006);
            return patch;
        });

    /// <summary>Spieluhr: hohe, unharmonische Glöckchen mit kurzem Nachklang.</summary>
    public static InstrumentPreset<FmPatch> MusicBox { get; } = new(
        "fm8.music-box",
        new LocalizedName("Music Box", "Spieluhr"),
        () =>
        {
            FmPatch patch = Empty("MUSIC BOX");
            Operator(patch, 1, op =>
            {
                op.IsCarrier = true;
                op.Rates = [99, 40, 30, 45];
                op.Levels = [99, 0, 0, 0];
                op.OutputLevel = 96;
                op.VelocitySensitivity = 3;
                op.BreakPoint = 48;
                op.RightDepth = 30;
                op.RightCurve = 1;
            });
            Operator(patch, 2, op =>
            {
                op.Coarse = 3;
                op.Fine = 50;
                op.Rates = [99, 55, 40, 50];
                op.Levels = [99, 0, 0, 0];
                op.OutputLevel = 70;
                op.VelocitySensitivity = 5;
            });
            Operator(patch, 3, op =>
            {
                op.IsCarrier = true;
                op.Coarse = 4;
                op.Rates = [99, 50, 35, 50];
                op.Levels = [99, 0, 0, 0];
                op.OutputLevel = 72;
            });
            patch.SetModulationDepth(2, 1, 1.0);
            patch.TransposeSemitones = 12;
            patch.VintageAmount = 0.2;
            return patch;
        });

    /// <summary>Röhrenglocken, verdoppelt und langsam im Stereofeld kreisend.</summary>
    public static InstrumentPreset<FmPatch> TubularShimmer { get; } = new(
        "fm8.tubular-shimmer",
        new LocalizedName("Tubular Shimmer", "Röhrenglocken-Schimmer"),
        () =>
        {
            FmPatch patch = Rom("dx7rom.tub-bells");
            patch.Name = "TUB SHIMMER";
            patch.UnisonVoices = 2;
            patch.UnisonDetuneCents = 6.0;
            patch.UnisonSpread = 0.8;
            patch.Lfo2.RateHz = 0.25;
            patch.Lfo2.IsKeySyncOn = false;
            Route(patch, FmModulationSource.Lfo2, FmModulationDestination.Pan, 0.35);
            return patch;
        });

    /// <summary>Breite Streicher: DX7-Streicher mit Unisono, Druck öffnet den Filter, verzögertes Vibrato.</summary>
    public static InstrumentPreset<FmPatch> WideStrings { get; } = new(
        "fm8.wide-strings",
        new LocalizedName("Wide Strings", "Breite Streicher"),
        () =>
        {
            FmPatch patch = Rom("dx7rom.strings-1");
            patch.Name = "WIDE STRGS";
            patch.UnisonVoices = 3;
            patch.UnisonDetuneCents = 14.0;
            patch.UnisonSpread = 0.9;
            patch.Filter.Type = FmFilterType.LowPass12;
            patch.Filter.CutoffHz = 6_000.0;
            patch.Lfo2.RateHz = 5.2;
            patch.Lfo2.DelaySeconds = 0.4;
            patch.Lfo2.FadeSeconds = 0.6;
            Route(patch, FmModulationSource.Aftertouch, FmModulationDestination.FilterCutoff, 0.25);
            Route(patch, FmModulationSource.Lfo2, FmModulationDestination.Pitch, 0.004);
            return patch;
        });

    /// <summary>Bläser mit anschwellendem Filter; Blaswandler und Anschlag machen heller.</summary>
    public static InstrumentPreset<FmPatch> BrassSwell { get; } = new(
        "fm8.brass-swell",
        new LocalizedName("Brass Swell", "Bläser-Anschwellen"),
        () =>
        {
            FmPatch patch = Rom("dx7rom.brass-1");
            patch.Name = "BRASS SWELL";
            patch.Filter.Type = FmFilterType.LowPass24;
            patch.Filter.CutoffHz = 900.0;
            patch.Filter.Resonance = 0.2;
            patch.Filter.EnvelopeAmount = 0.55;
            patch.Filter.VelocityAmount = 0.4;
            patch.ModEnvelope1.AttackSeconds = 0.35;
            patch.ModEnvelope1.DecaySeconds = 0.8;
            patch.ModEnvelope1.Sustain = 0.5;
            patch.ModEnvelope1.ReleaseSeconds = 0.3;
            Route(patch, FmModulationSource.Breath, FmModulationDestination.FilterCutoff, 0.35);
            return patch;
        });

    /// <summary>Glas-Fläche für MPE: Druck macht heller, Slide öffnet den Filter, jede Note hat ihr eigenes Rad.</summary>
    public static InstrumentPreset<FmPatch> MpeGlass { get; } = new(
        "fm8.mpe-glass",
        new LocalizedName("MPE Glass", "MPE-Glas"),
        () =>
        {
            FmPatch patch = FmPatch.FromDx7(FmPresets.GlassPad.CreateParameters());
            patch.Name = "MPE GLASS";
            patch.IsMpeEnabled = true;
            patch.MpePitchBendRange = 48;
            patch.Filter.Type = FmFilterType.LowPass12;
            patch.Filter.CutoffHz = 2_500.0;
            patch.Filter.Resonance = 0.3;
            Route(patch, FmModulationSource.Aftertouch, FmModulationDestination.ModulatorLevels, 0.3);
            Route(patch, FmModulationSource.Slide, FmModulationDestination.FilterCutoff, 0.4);
            return patch;
        });

    /// <summary>Rauschfahne: Bandpass fährt langsam hoch, das Rauschen wandert durchs Stereofeld.</summary>
    public static InstrumentPreset<FmPatch> NoiseSweep { get; } = new(
        "fm8.noise-sweep",
        new LocalizedName("Noise Sweep", "Rausch-Fahne"),
        () =>
        {
            FmPatch patch = Empty("NOISE SWEEP");
            Operator(patch, 1, op =>
            {
                op.IsCarrier = true;
                op.Waveform = FmWaveform.Noise;
                op.Rates = [72, 20, 99, 30];
                op.Levels = [99, 96, 96, 0];
                op.OutputLevel = 99;
            });
            patch.Filter.Type = FmFilterType.BandPass;
            patch.Filter.CutoffHz = 400.0;
            patch.Filter.Resonance = 0.8;
            patch.Filter.KeyTracking = 0.5;
            patch.Filter.EnvelopeAmount = 0.8;
            patch.ModEnvelope1.AttackSeconds = 2.5;
            patch.ModEnvelope1.DecaySeconds = 3.0;
            patch.ModEnvelope1.Sustain = 0.0;
            patch.ModEnvelope1.ReleaseSeconds = 1.0;
            patch.Lfo2.RateHz = 0.5;
            Route(patch, FmModulationSource.Lfo2, FmModulationDestination.Pan, 0.6);
            return patch;
        });

    /// <summary>Kurzer Zupfklang mit Filterhüllkurve – passt zum Arpeggiator.</summary>
    public static InstrumentPreset<FmPatch> ArpPluck { get; } = new(
        "fm8.arp-pluck",
        new LocalizedName("Arp Pluck", "Arp-Zupfer"),
        () =>
        {
            FmPatch patch = Empty("ARP PLUCK");
            Operator(patch, 1, op =>
            {
                op.IsCarrier = true;
                op.Rates = [99, 50, 40, 60];
                op.Levels = [99, 60, 0, 0];
                op.OutputLevel = 97;
            });
            Operator(patch, 2, op =>
            {
                op.Coarse = 2;
                op.Rates = [99, 70, 45, 60];
                op.Levels = [99, 30, 0, 0];
                op.OutputLevel = 72;
                op.VelocitySensitivity = 4;
            });
            patch.SetModulationDepth(2, 1, 1.0);
            patch.FeedbackSource = 2;
            patch.FeedbackTarget = 2;
            patch.FeedbackAmount = 3;
            patch.Filter.Type = FmFilterType.LowPass12;
            patch.Filter.CutoffHz = 600.0;
            patch.Filter.EnvelopeAmount = 0.6;
            patch.Filter.VelocityAmount = 0.4;
            patch.ModEnvelope1.AttackSeconds = 0.0;
            patch.ModEnvelope1.DecaySeconds = 0.18;
            patch.ModEnvelope1.Sustain = 0.0;
            patch.ModEnvelope1.ReleaseSeconds = 0.1;
            return patch;
        });

    /// <summary>Alle neuen Klänge mit Kategorie, in Menü-Reihenfolge.</summary>
    public static IReadOnlyList<(InstrumentPreset<FmPatch> Preset, string Category)> All { get; } =
    [
        (VintageTines, FmPresetCategories.Keys),
        (FunkClavWah, FmPresetCategories.Keys),
        (StageOrgan, FmPresetCategories.Keys),
        (AcidFmBass, FmPresetCategories.Bass),
        (DeepSub, FmPresetCategories.Bass),
        (WobbleBass, FmPresetCategories.Bass),
        (SawLead, FmPresetCategories.Lead),
        (BreathLead, FmPresetCategories.Lead),
        (SawEnsemblePad, FmPresetCategories.Pad),
        (MotionPad, FmPresetCategories.Pad),
        (AirChoir, FmPresetCategories.Pad),
        (MusicBox, FmPresetCategories.Bells),
        (TubularShimmer, FmPresetCategories.Bells),
        (WideStrings, FmPresetCategories.BrassStrings),
        (BrassSwell, FmPresetCategories.BrassStrings),
        (MpeGlass, FmPresetCategories.Expressive),
        (NoiseSweep, FmPresetCategories.Expressive),
        (ArpPluck, FmPresetCategories.Expressive),
    ];

    private static FmPatch Rom(string identifier) => FmPatch.FromDx7(Dx7RomPresets.All.First(rom => rom.Identifier == identifier).CreateVoice());

    // Leerer Klang: alle Operatoren aus, kein Algorithmus.
    private static FmPatch Empty(string name)
    {
        FmPatch patch = new() { Name = name, LfoPitchDepth = 0, PitchModulationSensitivity = 3 };
        foreach (FmOperatorSettings op in patch.Operators)
        {
            op.IsEnabled = false;
            op.OutputLevel = 0;
        }

        return patch;
    }

    private static void Operator(FmPatch patch, int operatorNumber, Action<FmOperatorSettings> configure)
    {
        FmOperatorSettings op = patch.Operator(operatorNumber);
        op.IsEnabled = true;
        configure(op);
    }

    private static void Route(FmPatch patch, FmModulationSource source, FmModulationDestination destination, double amount, FmModulationSource via = FmModulationSource.None)
    {
        int index = patch.FirstFreeModulationSlot();
        FmModulationSlot slot = patch.ModulationSlots[index];
        slot.Source = source;
        slot.Via = via;
        slot.Destination = destination;
        slot.Amount = amount;
    }
}
