namespace AF.Mixer.Dsp.Instruments.Fm;

/// <summary>
/// Baut DX7-Voices lesbar im Code zusammen. Ausgangspunkt ist die „Init Voice“ des Originals:
/// nur Operator 1 hörbar, alle Raten 99, Pegel 99/99/99/0.
/// </summary>
public sealed class Dx7VoiceBuilder
{
    private readonly byte[] _parameters = new byte[Dx7VoiceData.ParameterCount];

    /// <summary>Beginnt mit der Init Voice.</summary>
    public Dx7VoiceBuilder(string voiceName)
    {
        for (int operatorNumber = 1; operatorNumber <= Dx7VoiceData.OperatorCount; operatorNumber++)
        {
            int operatorOffset = Dx7VoiceData.OperatorOffset(operatorNumber);
            for (int stageIndex = 0; stageIndex < 4; stageIndex++)
            {
                _parameters[operatorOffset + Dx7VoiceData.RateOffset + stageIndex] = 99;
                _parameters[operatorOffset + Dx7VoiceData.LevelOffset + stageIndex] = (byte)(stageIndex < 3 ? 99 : 0);
            }

            _parameters[operatorOffset + Dx7VoiceData.BreakPointOffset] = 39;
            _parameters[operatorOffset + Dx7VoiceData.RightCurveOffset] = 0;
            _parameters[operatorOffset + Dx7VoiceData.OutputLevelOffset] = (byte)(operatorNumber == 1 ? 99 : 0);
            _parameters[operatorOffset + Dx7VoiceData.FrequencyCoarseOffset] = 1;
            _parameters[operatorOffset + Dx7VoiceData.DetuneOffset] = 7;
        }

        for (int stageIndex = 0; stageIndex < 4; stageIndex++)
        {
            _parameters[Dx7VoiceData.PitchRateIndex + stageIndex] = 99;
            _parameters[Dx7VoiceData.PitchLevelIndex + stageIndex] = 50;
        }

        _parameters[Dx7VoiceData.OscillatorKeySyncIndex] = 1;
        _parameters[Dx7VoiceData.LfoSpeedIndex] = 35;
        _parameters[Dx7VoiceData.LfoKeySyncIndex] = 1;
        _parameters[Dx7VoiceData.LfoWaveformIndex] = 4;
        _parameters[Dx7VoiceData.PitchModulationSensitivityIndex] = 3;
        _parameters[Dx7VoiceData.TransposeIndex] = 24;
        string paddedName = voiceName.PadRight(Dx7VoiceData.NameLength)[..Dx7VoiceData.NameLength];
        for (int characterIndex = 0; characterIndex < Dx7VoiceData.NameLength; characterIndex++)
        {
            _parameters[Dx7VoiceData.NameIndex + characterIndex] = (byte)paddedName[characterIndex];
        }
    }

    /// <summary>Algorithmus 1 bis 32 und Rückkopplung 0 bis 7.</summary>
    public Dx7VoiceBuilder Algorithm(int algorithmNumber, int feedback)
    {
        _parameters[Dx7VoiceData.AlgorithmIndex] = (byte)(Math.Clamp(algorithmNumber, 1, 32) - 1);
        _parameters[Dx7VoiceData.FeedbackIndex] = (byte)Math.Clamp(feedback, 0, 7);
        return this;
    }

    /// <summary>LFO: Tempo, Verzögerung, Tonhöhen- und Lautstärketiefe, Wellenform (0 Dreieck … 4 Sinus, 5 S&amp;H).</summary>
    public Dx7VoiceBuilder Lfo(int speed, int delay, int pitchDepth, int amplitudeDepth, int waveform, int pitchSensitivity)
    {
        _parameters[Dx7VoiceData.LfoSpeedIndex] = (byte)speed;
        _parameters[Dx7VoiceData.LfoDelayIndex] = (byte)delay;
        _parameters[Dx7VoiceData.LfoPitchModulationDepthIndex] = (byte)pitchDepth;
        _parameters[Dx7VoiceData.LfoAmplitudeModulationDepthIndex] = (byte)amplitudeDepth;
        _parameters[Dx7VoiceData.LfoWaveformIndex] = (byte)waveform;
        _parameters[Dx7VoiceData.PitchModulationSensitivityIndex] = (byte)pitchSensitivity;
        return this;
    }

    /// <summary>Transponierung in Halbtönen (0 = keine).</summary>
    public Dx7VoiceBuilder Transpose(int semitones)
    {
        _parameters[Dx7VoiceData.TransposeIndex] = (byte)Math.Clamp(24 + semitones, 0, 48);
        return this;
    }

    /// <summary>Stellt einen Operator ein.</summary>
    public Dx7VoiceBuilder Operator(int operatorNumber, Action<OperatorSettings> configure)
    {
        configure(new OperatorSettings(_parameters, Dx7VoiceData.OperatorOffset(operatorNumber)));
        return this;
    }

    /// <summary>Fertige Voice.</summary>
    public Dx7VoiceData Build() => new(_parameters);

    /// <summary>Einstellungen eines Operators.</summary>
    public sealed class OperatorSettings
    {
        private readonly byte[] _parameters;
        private readonly int _operatorOffset;

        internal OperatorSettings(byte[] parameters, int operatorOffset)
        {
            _parameters = parameters;
            _operatorOffset = operatorOffset;
        }

        /// <summary>Hüllkurvenraten R1–R4.</summary>
        public OperatorSettings Rates(int firstRate, int secondRate, int thirdRate, int fourthRate)
            => SetFour(Dx7VoiceData.RateOffset, firstRate, secondRate, thirdRate, fourthRate);

        /// <summary>Hüllkurvenpegel L1–L4.</summary>
        public OperatorSettings Levels(int firstLevel, int secondLevel, int thirdLevel, int fourthLevel)
            => SetFour(Dx7VoiceData.LevelOffset, firstLevel, secondLevel, thirdLevel, fourthLevel);

        /// <summary>Ausgangspegel 0–99.</summary>
        public OperatorSettings OutputLevel(int outputLevel) => Set(Dx7VoiceData.OutputLevelOffset, outputLevel);

        /// <summary>Frequenzverhältnis (Grob 0 = ×0,5, sonst ×Grob; Fein in Prozent).</summary>
        public OperatorSettings Ratio(int coarse, int fine = 0)
        {
            Set(Dx7VoiceData.OscillatorModeOffset, 0);
            Set(Dx7VoiceData.FrequencyCoarseOffset, coarse);
            return Set(Dx7VoiceData.FrequencyFineOffset, fine);
        }

        /// <summary>Feste Frequenz: 10^(Grob mod 4) · 10^(Fein/100) Hz.</summary>
        public OperatorSettings Fixed(int coarse, int fine)
        {
            Set(Dx7VoiceData.OscillatorModeOffset, 1);
            Set(Dx7VoiceData.FrequencyCoarseOffset, coarse);
            return Set(Dx7VoiceData.FrequencyFineOffset, fine);
        }

        /// <summary>Verstimmung −7 bis +7.</summary>
        public OperatorSettings Detune(int detune) => Set(Dx7VoiceData.DetuneOffset, detune + 7);

        /// <summary>Anschlagempfindlichkeit 0–7.</summary>
        public OperatorSettings VelocitySensitivity(int sensitivity) => Set(Dx7VoiceData.VelocitySensitivityOffset, sensitivity);

        /// <summary>Ratenskalierung 0–7.</summary>
        public OperatorSettings RateScaling(int rateScaling) => Set(Dx7VoiceData.RateScalingOffset, rateScaling);

        /// <summary>Empfindlichkeit für LFO-Lautstärkemodulation 0–3.</summary>
        public OperatorSettings AmplitudeModulationSensitivity(int sensitivity) => Set(Dx7VoiceData.AmplitudeModulationSensitivityOffset, sensitivity);

        /// <summary>Tastatur-Pegelskalierung (Kurven 0 = −LIN, 1 = −EXP, 2 = +EXP, 3 = +LIN).</summary>
        public OperatorSettings LevelScaling(int breakPoint, int leftDepth, int rightDepth, int leftCurve, int rightCurve)
        {
            Set(Dx7VoiceData.BreakPointOffset, breakPoint);
            Set(Dx7VoiceData.LeftDepthOffset, leftDepth);
            Set(Dx7VoiceData.RightDepthOffset, rightDepth);
            Set(Dx7VoiceData.LeftCurveOffset, leftCurve);
            return Set(Dx7VoiceData.RightCurveOffset, rightCurve);
        }

        private OperatorSettings Set(int parameterOffset, int value)
        {
            _parameters[_operatorOffset + parameterOffset] = (byte)Math.Max(0, value);
            return this;
        }

        private OperatorSettings SetFour(int parameterOffset, int firstValue, int secondValue, int thirdValue, int fourthValue)
        {
            Set(parameterOffset, firstValue);
            Set(parameterOffset + 1, secondValue);
            Set(parameterOffset + 2, thirdValue);
            return Set(parameterOffset + 3, fourthValue);
        }
    }
}

/// <summary>
/// Werks-Presets des FM-Synthesizers: eigene Klänge von AF.MIXER (sechs und acht Operatoren) und die DX7-Voices der
/// mitgelieferten Bänke (<see cref="Dx7RomPresets"/>). Weitere Klänge: beliebige DX7-.syx-Dateien laden.
/// </summary>
public static class FmPresets
{
    /// <summary>Glockiges E-Piano mit „Tine“-Anschlag (Algorithmus 5).</summary>
    public static InstrumentPreset<Dx7VoiceData> TineElectricPiano { get; } = new(
        "fm.tine-epiano",
        new LocalizedName("Tine E-Piano", "Tine-E-Piano"),
        () => new Dx7VoiceBuilder("TINE EP")
            .Algorithm(5, 6)
            .Lfo(30, 0, 4, 0, 4, 2)
            .Operator(1, op => op.Ratio(1).Rates(96, 25, 25, 67).Levels(99, 75, 0, 0).OutputLevel(99).VelocitySensitivity(2).RateScaling(3))
            .Operator(2, op => op.Ratio(1).Rates(95, 50, 35, 78).Levels(99, 75, 0, 0).OutputLevel(60).VelocitySensitivity(7).RateScaling(3).LevelScaling(48, 0, 30, 0, 0))
            .Operator(3, op => op.Ratio(1).Detune(3).Rates(95, 20, 20, 50).Levels(99, 95, 0, 0).OutputLevel(99).VelocitySensitivity(2).RateScaling(3))
            .Operator(4, op => op.Ratio(14).Rates(95, 29, 20, 50).Levels(99, 95, 0, 0).OutputLevel(58).VelocitySensitivity(6).RateScaling(3).LevelScaling(41, 0, 40, 0, 0))
            .Operator(5, op => op.Ratio(1).Detune(-7).Rates(95, 20, 20, 50).Levels(99, 95, 0, 0).OutputLevel(82).VelocitySensitivity(0).RateScaling(3))
            .Operator(6, op => op.Ratio(1).Detune(7).Rates(95, 29, 20, 50).Levels(99, 95, 0, 0).OutputLevel(66).VelocitySensitivity(6).RateScaling(3))
            .Build());

    /// <summary>Knackiger, perkussiver FM-Bass (Algorithmus 16).</summary>
    public static InstrumentPreset<Dx7VoiceData> PunchBass { get; } = new(
        "fm.punch-bass",
        new LocalizedName("Punch Bass", "Punch-Bass"),
        () => new Dx7VoiceBuilder("PUNCH BASS")
            .Algorithm(16, 5)
            .Transpose(-12)
            .Operator(1, op => op.Ratio(1).Rates(99, 50, 35, 60).Levels(99, 88, 72, 0).OutputLevel(99).VelocitySensitivity(2))
            .Operator(2, op => op.Ratio(1).Rates(99, 60, 40, 60).Levels(99, 72, 55, 0).OutputLevel(74).VelocitySensitivity(4))
            .Operator(3, op => op.Ratio(3).Rates(99, 75, 30, 60).Levels(99, 40, 0, 0).OutputLevel(70).VelocitySensitivity(6))
            .Operator(4, op => op.Ratio(1).OutputLevel(0))
            .Operator(5, op => op.Ratio(1).Rates(99, 70, 40, 60).Levels(99, 60, 0, 0).OutputLevel(62).VelocitySensitivity(3))
            .Operator(6, op => op.Ratio(1).Rates(99, 80, 40, 60).Levels(99, 50, 0, 0).OutputLevel(60))
            .Build());

    /// <summary>Kristallklare, lang ausklingende Glocken (unharmonisches Verhältnis 3,5).</summary>
    public static InstrumentPreset<Dx7VoiceData> CrystalBells { get; } = new(
        "fm.crystal-bells",
        new LocalizedName("Crystal Bells", "Kristallglocken"),
        () => new Dx7VoiceBuilder("CRYSTAL")
            .Algorithm(5, 3)
            .Operator(1, op => op.Ratio(1).Rates(99, 30, 22, 30).Levels(99, 70, 0, 0).OutputLevel(99).VelocitySensitivity(3).RateScaling(2))
            .Operator(2, op => op.Ratio(3, 50).Rates(99, 40, 25, 35).Levels(99, 60, 0, 0).OutputLevel(72).VelocitySensitivity(5).RateScaling(2))
            .Operator(3, op => op.Ratio(2).Detune(4).Rates(99, 28, 20, 30).Levels(99, 65, 0, 0).OutputLevel(86).VelocitySensitivity(3).RateScaling(2))
            .Operator(4, op => op.Ratio(7).Rates(99, 45, 25, 35).Levels(99, 50, 0, 0).OutputLevel(66).VelocitySensitivity(5).RateScaling(2))
            .Operator(5, op => op.Ratio(4).Detune(-4).Rates(99, 35, 22, 30).Levels(99, 55, 0, 0).OutputLevel(70).RateScaling(2))
            .Operator(6, op => op.Fixed(2, 60).Rates(99, 80, 40, 40).Levels(99, 0, 0, 0).OutputLevel(55))
            .Build());

    /// <summary>Kräftige Bläsersektion mit weichem Einsatz (Algorithmus 22).</summary>
    public static InstrumentPreset<Dx7VoiceData> BrassSection { get; } = new(
        "fm.brass-section",
        new LocalizedName("Brass Section", "Bläsersatz"),
        () => new Dx7VoiceBuilder("BRASS SECT")
            .Algorithm(22, 7)
            .Lfo(35, 33, 5, 0, 4, 3)
            .Operator(1, op => op.Ratio(1).Rates(72, 76, 99, 71).Levels(99, 88, 96, 0).OutputLevel(96).VelocitySensitivity(2))
            .Operator(2, op => op.Ratio(1).Rates(62, 51, 29, 71).Levels(82, 95, 96, 0).OutputLevel(80).VelocitySensitivity(5))
            .Operator(3, op => op.Ratio(1).Detune(2).Rates(72, 76, 99, 71).Levels(99, 88, 96, 0).OutputLevel(94).VelocitySensitivity(2))
            .Operator(4, op => op.Ratio(1).Detune(-2).Rates(72, 76, 99, 71).Levels(99, 88, 96, 0).OutputLevel(94).VelocitySensitivity(2))
            .Operator(5, op => op.Ratio(1).Detune(5).Rates(72, 76, 99, 71).Levels(99, 88, 96, 0).OutputLevel(88).VelocitySensitivity(2))
            .Operator(6, op => op.Ratio(1).Rates(53, 41, 30, 70).Levels(85, 92, 90, 0).OutputLevel(80).VelocitySensitivity(5))
            .Build());

    /// <summary>Holziges Marimba mit kurzem Anschlagsgeräusch.</summary>
    public static InstrumentPreset<Dx7VoiceData> Marimba { get; } = new(
        "fm.marimba",
        new LocalizedName("Marimba", "Marimba"),
        () => new Dx7VoiceBuilder("MARIMBA")
            .Algorithm(7, 0)
            .Operator(1, op => op.Ratio(1).Rates(99, 45, 35, 45).Levels(99, 0, 0, 0).OutputLevel(99).VelocitySensitivity(3).RateScaling(4))
            .Operator(2, op => op.Ratio(4).Rates(99, 75, 50, 60).Levels(99, 0, 0, 0).OutputLevel(66).VelocitySensitivity(6).RateScaling(4))
            .Operator(3, op => op.Ratio(4).Rates(99, 70, 50, 60).Levels(99, 0, 0, 0).OutputLevel(70).VelocitySensitivity(4).RateScaling(4))
            .Operator(4, op => op.Ratio(10).Rates(99, 85, 60, 70).Levels(99, 0, 0, 0).OutputLevel(58).VelocitySensitivity(7))
            .Operator(5, op => op.Ratio(3).Rates(99, 80, 60, 70).Levels(99, 0, 0, 0).OutputLevel(50).VelocitySensitivity(7))
            .Operator(6, op => op.OutputLevel(0))
            .Build());

    /// <summary>Weiche, schwebende Fläche mit langsamem Einsatz.</summary>
    public static InstrumentPreset<Dx7VoiceData> GlassPad { get; } = new(
        "fm.glass-pad",
        new LocalizedName("Glass Pad", "Glasfläche"),
        () => new Dx7VoiceBuilder("GLASS PAD")
            .Algorithm(5, 2)
            .Lfo(25, 40, 6, 10, 0, 2)
            .Operator(1, op => op.Ratio(1).Rates(45, 30, 20, 35).Levels(99, 92, 85, 0).OutputLevel(96).AmplitudeModulationSensitivity(1))
            .Operator(2, op => op.Ratio(2).Rates(40, 25, 20, 35).Levels(90, 80, 70, 0).OutputLevel(58))
            .Operator(3, op => op.Ratio(1).Detune(6).Rates(42, 30, 20, 35).Levels(99, 92, 85, 0).OutputLevel(92).AmplitudeModulationSensitivity(1))
            .Operator(4, op => op.Ratio(3).Rates(38, 25, 20, 35).Levels(90, 80, 70, 0).OutputLevel(52))
            .Operator(5, op => op.Ratio(2).Detune(-6).Rates(48, 30, 20, 35).Levels(99, 90, 85, 0).OutputLevel(80))
            .Operator(6, op => op.Ratio(5).Rates(35, 25, 20, 35).Levels(80, 70, 60, 0).OutputLevel(44))
            .Build());

    /// <summary>Orgelartiger FM-Klang aus sechs Teiltönen (Algorithmus 32).</summary>
    public static InstrumentPreset<Dx7VoiceData> DrawbarFm { get; } = new(
        "fm.drawbar",
        new LocalizedName("FM Organ", "FM-Orgel"),
        () => new Dx7VoiceBuilder("FM ORGAN")
            .Algorithm(32, 4)
            .Lfo(50, 0, 6, 0, 4, 2)
            .Operator(1, op => op.Ratio(0).Rates(99, 99, 99, 85).Levels(99, 99, 99, 0).OutputLevel(92))
            .Operator(2, op => op.Ratio(1).Rates(99, 99, 99, 85).Levels(99, 99, 99, 0).OutputLevel(97))
            .Operator(3, op => op.Ratio(2).Rates(99, 99, 99, 85).Levels(99, 99, 99, 0).OutputLevel(88))
            .Operator(4, op => op.Ratio(3).Rates(99, 99, 99, 85).Levels(99, 99, 99, 0).OutputLevel(82))
            .Operator(5, op => op.Ratio(4).Rates(99, 99, 99, 85).Levels(99, 99, 99, 0).OutputLevel(80))
            .Operator(6, op => op.Ratio(8).Rates(99, 99, 99, 85).Levels(99, 99, 99, 0).OutputLevel(70))
            .Build());

    /// <summary>Alle Werks-Presets.</summary>
    public static IReadOnlyList<InstrumentPreset<Dx7VoiceData>> All { get; } =
        [TineElectricPiano, PunchBass, CrystalBells, BrassSection, Marimba, GlassPad, DrawbarFm];

    /// <summary>Sucht ein Preset über seinen Bezeichner.</summary>
    public static InstrumentPreset<Dx7VoiceData>? FindByIdentifier(string identifier)
        => All.FirstOrDefault(preset => preset.Identifier == identifier);

    /// <summary>E-Piano mit acht Operatoren: Tine-Klang plus Hammergeräusch aus Rauschen und glasigem Oberton.</summary>
    public static InstrumentPreset<FmPatch> GlassElectricPiano { get; } = new(
        "fm8.glass-epiano",
        new LocalizedName("Glass E-Piano (8 op)", "Glas-E-Piano (8 Op)"),
        () =>
        {
            FmPatch patch = FmPatch.FromDx7(TineElectricPiano.CreateParameters());
            patch.Name = "GLASS EP 8";
            FmAlgorithms.Find("fm8.pairs")!.ApplyTo(patch);
            patch.FeedbackSource = 6;
            patch.FeedbackTarget = 6;
            Configure(patch.Operator(2), op => op.Waveform = FmWaveform.Additive13);
            Configure(patch.Operator(7), op =>
            {
                op.Waveform = FmWaveform.Noise;
                op.Rates = [99, 82, 60, 80];
                op.Levels = [99, 0, 0, 0];
                op.OutputLevel = 60;
                op.VelocitySensitivity = 7;
            });
            Configure(patch.Operator(8), op => op.OutputLevel = 0);
            return patch;
        });

    /// <summary>Breite Fläche aus Spektralformen, vier Paare im Stereofeld verteilt.</summary>
    public static InstrumentPreset<FmPatch> SpectralPad { get; } = new(
        "fm8.spectral-pad",
        new LocalizedName("Spectral Pad", "Spektral-Fläche"),
        () =>
        {
            FmPatch patch = new() { Name = "SPECTRAL PAD", LfoSpeed = 22, LfoPitchDepth = 4, LfoWaveform = 0, PitchModulationSensitivity = 2 };
            FmAlgorithms.Find("fm8.pairs")!.ApplyTo(patch);
            patch.FeedbackAmount = 3;
            double[] pans = [-0.7, -0.25, 0.25, 0.7];
            FmWaveform[] forms = [FmWaveform.SpectralAll, FmWaveform.SpectralOdd, FmWaveform.SpectralAll, FmWaveform.SpectralResonant];
            int[] detunes = [4, 9, 6, 10];
            for (int pairIndex = 0; pairIndex < 4; pairIndex++)
            {
                int carrier = (pairIndex * 2) + 1;
                Configure(patch.Operator(carrier), op =>
                {
                    op.Waveform = forms[pairIndex];
                    op.Skirt = 4 + (pairIndex % 2);
                    op.Resonance = 3;
                    op.Rates = [38 + pairIndex, 30, 25, 40];
                    op.Levels = [99, 94, 90, 0];
                    op.OutputLevel = 86;
                    op.Detune = detunes[pairIndex];
                    op.Coarse = pairIndex == 3 ? 2 : 1;
                    op.Pan = pans[pairIndex];
                    op.AmplitudeModulationSensitivity = 1;
                });
                Configure(patch.Operator(carrier + 1), op =>
                {
                    op.Rates = [30, 28, 20, 40];
                    op.Levels = [90, 80, 72, 0];
                    op.OutputLevel = 48;
                    op.Coarse = pairIndex + 1;
                });
            }

            return patch;
        });

    /// <summary>Metallische Glocken: Träger im Ringmodulations-Modus mit unharmonischen Modulatoren.</summary>
    public static InstrumentPreset<FmPatch> RingBells { get; } = new(
        "fm8.ring-bells",
        new LocalizedName("Ring Bells", "Ring-Glocken"),
        () =>
        {
            FmPatch patch = new() { Name = "RING BELLS" };
            FmAlgorithms.Find("fm8.pairs")!.ApplyTo(patch);
            int[] modulatorCoarse = [3, 7, 5, 11];
            int[] modulatorFine = [50, 10, 27, 0];
            for (int pairIndex = 0; pairIndex < 4; pairIndex++)
            {
                int carrier = (pairIndex * 2) + 1;
                Configure(patch.Operator(carrier), op =>
                {
                    op.Mode = FmOperatorMode.RingModulation;
                    op.Coarse = pairIndex + 1;
                    op.Rates = [99, 32 - (pairIndex * 3), 25, 30];
                    op.Levels = [99, 60, 0, 0];
                    op.OutputLevel = 92 - (pairIndex * 4);
                    op.VelocitySensitivity = 3;
                    op.RateScaling = 3;
                    op.Pan = (pairIndex - 1.5) * 0.4;
                });
                Configure(patch.Operator(carrier + 1), op =>
                {
                    op.Coarse = modulatorCoarse[pairIndex];
                    op.Fine = modulatorFine[pairIndex];
                    op.Rates = [99, 40, 30, 35];
                    op.Levels = [99, 70, 0, 0];
                    op.OutputLevel = 96;
                });
            }

            return patch;
        });

    /// <summary>Druckvoller Bass: der Träger faltet seine Welle, ein Unteroktav-Sinus gibt Fundament.</summary>
    public static InstrumentPreset<FmPatch> FoldBass { get; } = new(
        "fm8.fold-bass",
        new LocalizedName("Fold Bass", "Falt-Bass"),
        () =>
        {
            FmPatch patch = new() { Name = "FOLD BASS", TransposeSemitones = -12 };
            FmAlgorithms.Find("fm8.two-stacks")!.ApplyTo(patch);
            patch.FeedbackAmount = 2;
            Configure(patch.Operator(1), op =>
            {
                op.Mode = FmOperatorMode.WaveFolder;
                op.ModeAmount = 0.35;
                op.Rates = [99, 55, 40, 70];
                op.Levels = [99, 85, 75, 0];
                op.OutputLevel = 92;
                op.VelocitySensitivity = 3;
            });
            Configure(patch.Operator(2), op =>
            {
                op.Rates = [99, 60, 35, 70];
                op.Levels = [99, 55, 30, 0];
                op.OutputLevel = 80;
                op.VelocitySensitivity = 5;
            });
            Configure(patch.Operator(3), op => op.OutputLevel = 0);
            Configure(patch.Operator(4), op => op.OutputLevel = 0);
            Configure(patch.Operator(5), op =>
            {
                op.Coarse = 0;
                op.Rates = [99, 40, 30, 70];
                op.Levels = [99, 92, 88, 0];
                op.OutputLevel = 82;
            });
            for (int operatorNumber = 6; operatorNumber <= 8; operatorNumber++)
            {
                Configure(patch.Operator(operatorNumber), op => op.OutputLevel = 0);
            }

            return patch;
        });

    /// <summary>Lead mit Sägezahn durch resonanten Filter, dessen Eckfrequenz ein Modulator bewegt (Filter-FM).</summary>
    public static InstrumentPreset<FmPatch> FilterFmLead { get; } = new(
        "fm8.filter-lead",
        new LocalizedName("Filter-FM Lead", "Filter-FM-Lead"),
        () =>
        {
            FmPatch patch = new() { Name = "FILTER LEAD", LfoSpeed = 40, LfoDelay = 30, LfoPitchDepth = 6, PitchModulationSensitivity = 3 };
            FmAlgorithms.Find("fm8.pairs")!.ApplyTo(patch);
            for (int pairIndex = 0; pairIndex < 2; pairIndex++)
            {
                int carrier = (pairIndex * 2) + 1;
                Configure(patch.Operator(carrier), op =>
                {
                    op.Waveform = FmWaveform.Saw;
                    op.Mode = FmOperatorMode.FilterFm;
                    op.ModeAmount = 0.45;
                    op.Rates = [95, 40, 35, 60];
                    op.Levels = [99, 92, 88, 0];
                    op.OutputLevel = 90;
                    op.Detune = pairIndex == 0 ? 5 : 9;
                    op.Pan = pairIndex == 0 ? -0.35 : 0.35;
                });
                Configure(patch.Operator(carrier + 1), op =>
                {
                    op.Coarse = 2;
                    op.Rates = [99, 45, 30, 60];
                    op.Levels = [99, 50, 20, 0];
                    op.OutputLevel = 84;
                    op.VelocitySensitivity = 4;
                });
            }

            for (int operatorNumber = 5; operatorNumber <= 8; operatorNumber++)
            {
                patch.Operator(operatorNumber).IsEnabled = false;
            }

            return patch;
        });

    // Kategorie der ersten AF.MIXER-Klänge (DX7-Presets und die ersten Klänge mit acht Operatoren).
    private static readonly Dictionary<string, string> s_firstPresetCategories = new(StringComparer.Ordinal)
    {
        ["fm.tine-epiano"] = FmPresetCategories.Keys,
        ["fm.drawbar"] = FmPresetCategories.Keys,
        ["fm8.glass-epiano"] = FmPresetCategories.Keys,
        ["fm.punch-bass"] = FmPresetCategories.Bass,
        ["fm8.fold-bass"] = FmPresetCategories.Bass,
        ["fm8.filter-lead"] = FmPresetCategories.Lead,
        ["fm.glass-pad"] = FmPresetCategories.Pad,
        ["fm8.spectral-pad"] = FmPresetCategories.Pad,
        ["fm.crystal-bells"] = FmPresetCategories.Bells,
        ["fm.marimba"] = FmPresetCategories.Bells,
        ["fm8.ring-bells"] = FmPresetCategories.Bells,
        ["fm.brass-section"] = FmPresetCategories.BrassStrings,
    };

    private static readonly Dictionary<string, string> s_categories = CreateCategoryMap();

    /// <summary>
    /// Alle Werks-Presets als FM-Klänge, nach Kategorie: zuerst die AF.MIXER-Bibliothek (DX7-Presets unverändert
    /// umgerechnet, Klänge mit acht Operatoren), dann die acht DX7-ROM-Bänke.
    /// </summary>
    public static IReadOnlyList<InstrumentPreset<FmPatch>> Catalog { get; } = CreateCatalog();

    /// <summary>Gruppe eines Presets im Klangmenü: „AF.MIXER · Keys“ usw., bei ROM-Klängen die Bank („ROM 1A“).</summary>
    public static string CategoryOf(string identifier)
        => s_categories.TryGetValue(identifier, out string? category) ? category
            : Dx7RomPresets.All.FirstOrDefault(rom => rom.Identifier == identifier)?.Bank ?? FmPresetCategories.Keys;

    /// <summary>Sucht einen Klang über den Bezeichner des Presets.</summary>
    public static InstrumentPreset<FmPatch>? FindPatch(string identifier)
        => Catalog.FirstOrDefault(preset => preset.Identifier == identifier);

    private static void Configure(FmOperatorSettings op, Action<FmOperatorSettings> configure) => configure(op);

    private static Dictionary<string, string> CreateCategoryMap()
    {
        Dictionary<string, string> categories = new(s_firstPresetCategories, StringComparer.Ordinal);
        foreach ((InstrumentPreset<FmPatch> preset, string category) in FmFactoryPresets.All)
        {
            categories[preset.Identifier] = category;
        }

        return categories;
    }

    private static List<InstrumentPreset<FmPatch>> CreateCatalog()
    {
        List<InstrumentPreset<FmPatch>> library =
        [
            .. All.Select(preset => new InstrumentPreset<FmPatch>(preset.Identifier, preset.Name, () => FmPatch.FromDx7(preset.CreateParameters()))),
            GlassElectricPiano,
            SpectralPad,
            RingBells,
            FoldBass,
            FilterFmLead,
            .. FmFactoryPresets.All.Select(entry => entry.Preset),
        ];

        // Stabil nach Kategorie sortiert (Reihenfolge innerhalb einer Kategorie bleibt).
        List<InstrumentPreset<FmPatch>> catalog = [.. library.OrderBy(preset => IndexOfCategory(preset.Identifier))];
        catalog.AddRange(Dx7RomPresets.All.Select(rom => new InstrumentPreset<FmPatch>(rom.Identifier, new LocalizedName(rom.Name, rom.Name), () => FmPatch.FromDx7(rom.CreateVoice()))));
        return catalog;
    }

    private static int IndexOfCategory(string identifier)
    {
        int index = ((IList<string>)FmPresetCategories.All).IndexOf(CategoryOf(identifier));
        return index < 0 ? int.MaxValue : index;
    }
}
