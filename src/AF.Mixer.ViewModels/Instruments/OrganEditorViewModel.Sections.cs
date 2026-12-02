using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Organ;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Kästen der sieben Module der AF Organ und der Leiste. Was das Modell nicht hat (unteres Manual, Pedal, Perkussion,
/// Scanner-Vibrato und Tonrad-Charakter bei Vox und Farfisa) oder gerade nicht wirkt (Leise bei ausgeschalteter
/// Perkussion, Rotoren bei ausgeschaltetem Leslie …), bleibt gesperrt an seinem Platz und nennt Grund und Lösung.
/// </summary>
public sealed partial class OrganEditorViewModel
{
    private MonoControlViewModel[] _comboControls = [];
    private MonoControlViewModel[] _voxControls = [];
    private MonoControlViewModel[] _leslieHead = [];

    /// <summary>Oberes Manual: keine eigenen Regler im Raster (Zugriegel bzw. Register zeigt das Bild).</summary>
    internal MonoSectionViewModel UpperSection { get; private set; } = null!;

    /// <summary>Klang der Combo-Orgeln: Farfisa-Helligkeit und -Booster, Combo-Vibrato.</summary>
    internal MonoSectionViewModel ComboSection { get; private set; } = null!;

    /// <summary>Unteres Manual (nur Tonrad).</summary>
    internal MonoSectionViewModel LowerSection { get; private set; } = null!;

    /// <summary>Pedal (nur Tonrad).</summary>
    internal MonoSectionViewModel PedalSection { get; private set; } = null!;

    /// <summary>Perkussion (nur Tonrad).</summary>
    internal MonoSectionViewModel PercussionSection { get; private set; } = null!;

    /// <summary>Vibrato/Chorus des Scanners (nur Tonrad).</summary>
    internal MonoSectionViewModel VibratoSection { get; private set; } = null!;

    /// <summary>Vorstufe: Klick, Röhre, Schweller, Lautstärke, Federhall; Experte: Tonrad-Charakter.</summary>
    internal MonoSectionViewModel PreampSection { get; private set; } = null!;

    /// <summary>Leslie: Kabinett und Rotoren (gesperrt, solange das Leslie aus ist).</summary>
    internal MonoSectionViewModel LeslieSection { get; private set; } = null!;

    /// <summary>Tastatur: Verteilung auf Manuale und Pedal (nur Tonrad).</summary>
    internal MonoSectionViewModel KeyboardSection { get; private set; } = null!;

    /// <summary>Feste Gruppen der Vorstufe (Experte): Klang · Tonrad-Charakter.</summary>
    internal IReadOnlyList<(string TitleKey, IReadOnlyList<MonoControlViewModel> Controls)> PreampGroups { get; private set; } = [];

    /// <summary>Feste Gruppen des Leslie (Experte): Kabinett · Rotoren.</summary>
    internal IReadOnlyList<(string TitleKey, IReadOnlyList<MonoControlViewModel> Controls)> LeslieGroups { get; private set; } = [];

    /// <summary>Regler der Combo-Orgel im oberen Manual: Farfisa alle vier, Vox nur das Vibrato.</summary>
    public IReadOnlyList<MonoControlViewModel> ComboControls => IsFarfisa ? _comboControls : _voxControls;

    /// <summary>Kopf des Leslie: das Kabinett (nicht mitgesperrt, wenn das Leslie aus ist).</summary>
    internal IReadOnlyList<MonoControlViewModel> LeslieHead => _leslieHead;

    /// <summary>Alle Kästen (zum Auffrischen).</summary>
    internal IReadOnlyList<MonoSectionViewModel> AllSections { get; private set; } = [];

    /// <summary>Bedingung mit Grund und Lösung an ein Bedienelement hängen (gesperrt, solange sie nicht erfüllt ist).</summary>
    internal static TControl When<TControl>(TControl control, Func<TonewheelOrganParameters, bool> isMet, string reasonKey, string? fixKey = null,
        Action<TonewheelOrganParameters>? fix = null)
        where TControl : MonoControlViewModel
        => control.Requires(sound => isMet((TonewheelOrganParameters)sound), reasonKey, fixKey, fix is null ? null : sound => fix((TonewheelOrganParameters)sound));

    private static bool IsTonewheelSound(TonewheelOrganParameters sound) => sound.Model == OrganModel.Tonewheel;

    private static bool IsLeslieOn(TonewheelOrganParameters sound) => sound.IsRotarySpeakerEnabled;

    private static void LeslieSlow(TonewheelOrganParameters sound)
    {
        sound.IsRotarySpeakerEnabled = true;
        sound.RotarySpeed = RotarySpeed.Slow;
    }

    private static MonoSectionViewModel TonewheelOnly(MonoSectionViewModel section)
        => section.Requires(sound => IsTonewheelSound((TonewheelOrganParameters)sound), "Organ_ReasonTonewheelOnly", "Organ_FixTonewheel",
            sound => ((TonewheelOrganParameters)sound).Model = OrganModel.Tonewheel);

    private MonoKnobViewModel Knob(string labelKey, Func<TonewheelOrganParameters, double> read, Action<TonewheelOrganParameters, double> write, MonoKnobScale scale,
        Func<double, string> format, MonoControlLevel level = MonoControlLevel.Standard, OrganPadTarget target = OrganPadTarget.None, string? mergeKey = null)
    {
        MonoKnobViewModel knob = new(this, labelKey, read, write, scale, format, level, mergeKey: mergeKey);
        return target == OrganPadTarget.None ? knob : knob.ModulatedAs((int)target);
    }

    private MonoToggleViewModel Toggle(string labelKey, Func<TonewheelOrganParameters, bool> read, Action<TonewheelOrganParameters, bool> write,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null)
        => new(this, labelKey, read, write, level, helpKey);

    private void BuildSections()
    {
        static bool PercussionOn(TonewheelOrganParameters sound) => sound.IsPercussionEnabled;
        static void PercussionOnFix(TonewheelOrganParameters sound) => sound.IsPercussionEnabled = true;
        static T WhenPercussionOn<T>(T control)
            where T : MonoControlViewModel
            => When(control, PercussionOn, "Organ_ReasonPercussionOff", "Organ_FixPercussionOn", PercussionOnFix);

        UpperSection = new MonoSectionViewModel(this, "Organ_UpperManual", []);

        _comboControls =
        [
            Knob("Organ_FarfisaBrilliance", sound => sound.FarfisaBrilliance, (sound, value) => sound.FarfisaBrilliance = value, new MonoKnobScale(0.0, 1.0), Percent,
                target: OrganPadTarget.FarfisaBrilliance),
            Knob("Organ_FarfisaBooster", sound => sound.FarfisaBooster, (sound, value) => sound.FarfisaBooster = value, new MonoKnobScale(0.0, 1.0), Percent),
            new MonoChoiceViewModel(this, "Organ_ComboVibrato", sound => (int)sound.ComboVibrato, (sound, value) => sound.ComboVibrato = (ComboVibrato)value,
                Enum.GetValues<ComboVibrato>().Length, EnumNames<ComboVibrato>()),
            When(Toggle("Organ_ComboVibratoFast", sound => sound.IsComboVibratoFast, (sound, value) => sound.IsComboVibratoFast = value),
                sound => sound.ComboVibrato != ComboVibrato.Off, "Organ_ReasonComboVibratoOff", "Organ_FixComboVibrato", sound => sound.ComboVibrato = ComboVibrato.Light),
        ];
        _voxControls = _comboControls[2..];
        ComboSection = new MonoSectionViewModel(this, "Organ_ComboVoice", _comboControls);

        LowerSection = TonewheelOnly(new MonoSectionViewModel(this, "Organ_LowerManual", []));
        PedalSection = TonewheelOnly(new MonoSectionViewModel(this, "Organ_Pedal",
        [
            When(Toggle("Organ_PedalBypass", sound => sound.IsPedalBypassingLeslie, (sound, value) => sound.IsPedalBypassingLeslie = value, MonoControlLevel.Expert),
                IsLeslieOn, "Organ_ReasonLeslieOff", "Organ_FixLeslieSlow", LeslieSlow),
        ]));

        PercussionSection = TonewheelOnly(new MonoSectionViewModel(this, "Organ_Percussion",
        [
            Toggle("Organ_PercussionOn", PercussionOn, (sound, value) => sound.IsPercussionEnabled = value, helpKey: "Help_Organ_Percussion"),
            WhenPercussionOn(Toggle("Organ_PercussionSoft", sound => sound.IsPercussionSoft, (sound, value) => sound.IsPercussionSoft = value, helpKey: "Help_Organ_Percussion")),
            WhenPercussionOn(Toggle("Organ_PercussionFast", sound => sound.IsPercussionFast, (sound, value) => sound.IsPercussionFast = value, helpKey: "Help_Organ_Percussion")),
            WhenPercussionOn(Toggle("Organ_PercussionThird", sound => sound.IsPercussionThirdHarmonic, (sound, value) => sound.IsPercussionThirdHarmonic = value,
                helpKey: "Help_Organ_Percussion")),
            When(WhenPercussionOn(Knob("Organ_PercussionNormalLevel", sound => sound.PercussionNormalLevel, (sound, value) => sound.PercussionNormalLevel = value,
                new MonoKnobScale(0.0, 1.5), Percent, MonoControlLevel.Expert, OrganPadTarget.PercussionLevel)),
                sound => !sound.IsPercussionSoft, "Organ_ReasonPercussionSoft", "Organ_FixPercussionNormal", sound => sound.IsPercussionSoft = false),
            When(WhenPercussionOn(Knob("Organ_PercussionSoftLevel", sound => sound.PercussionSoftLevel, (sound, value) => sound.PercussionSoftLevel = value,
                new MonoKnobScale(0.0, 1.5), Percent, MonoControlLevel.Expert, OrganPadTarget.PercussionLevel)),
                sound => sound.IsPercussionSoft, "Organ_ReasonPercussionNormal", "Organ_FixPercussionSoft", sound => sound.IsPercussionSoft = true),
            When(WhenPercussionOn(Knob("Organ_PercussionFastTime", sound => sound.PercussionFastSeconds, (sound, value) => sound.PercussionFastSeconds = value,
                new MonoKnobScale(0.05, 2.0, true), Seconds, MonoControlLevel.Expert)),
                sound => sound.IsPercussionFast, "Organ_ReasonPercussionSlow", "Organ_FixPercussionFast", sound => sound.IsPercussionFast = true),
            When(WhenPercussionOn(Knob("Organ_PercussionSlowTime", sound => sound.PercussionSlowSeconds, (sound, value) => sound.PercussionSlowSeconds = value,
                new MonoKnobScale(0.2, 6.0, true), Seconds, MonoControlLevel.Expert)),
                sound => !sound.IsPercussionFast, "Organ_ReasonPercussionFast", "Organ_FixPercussionSlow", sound => sound.IsPercussionFast = false),
            WhenPercussionOn(Toggle("Organ_PercussionCancelsOneFoot", sound => sound.PercussionCancelsOneFoot, (sound, value) => sound.PercussionCancelsOneFoot = value,
                MonoControlLevel.Expert)),
            When(WhenPercussionOn(Toggle("Organ_PercussionLowersDrawbars", sound => sound.PercussionNormalLowersDrawbars,
                (sound, value) => sound.PercussionNormalLowersDrawbars = value, MonoControlLevel.Expert)),
                sound => !sound.IsPercussionSoft, "Organ_ReasonPercussionSoft", "Organ_FixPercussionNormal", sound => sound.IsPercussionSoft = false),
        ]));

        static bool VibratoOn(TonewheelOrganParameters sound) => sound.VibratoMode != OrganVibratoMode.Off;
        static void ChorusThree(TonewheelOrganParameters sound) => sound.VibratoMode = OrganVibratoMode.Chorus3;
        When(VibratoSwitch, IsTonewheelSound, "Organ_ReasonTonewheelOnly", "Organ_FixTonewheel", sound => sound.Model = OrganModel.Tonewheel);
        VibratoSection = TonewheelOnly(new MonoSectionViewModel(this, "Organ_VibratoChorus",
        [
            Toggle("Organ_VibratoUpper", sound => sound.IsUpperVibratoOn, (sound, value) => sound.IsUpperVibratoOn = value, helpKey: "Help_Organ_Vibrato"),
            Toggle("Organ_VibratoLower", sound => sound.IsLowerVibratoOn, (sound, value) => sound.IsLowerVibratoOn = value, helpKey: "Help_Organ_Vibrato"),
            When(Knob("Organ_VibratoDepth", sound => sound.VibratoDepth, (sound, value) => sound.VibratoDepth = value, new MonoKnobScale(0.0, 2.0), Percent,
                MonoControlLevel.Expert, OrganPadTarget.VibratoDepth), VibratoOn, "Organ_ReasonVibratoOff", "Organ_FixChorus3", ChorusThree),
            When(Knob("Organ_ScannerRate", sound => sound.ScannerRateHz, (sound, value) => sound.ScannerRateHz = value, new MonoKnobScale(3.0, 12.0, Step: 0.1), Hertz,
                MonoControlLevel.Expert), VibratoOn, "Organ_ReasonVibratoOff", "Organ_FixChorus3", ChorusThree),
        ]));

        static T WhenTonewheel<T>(T control)
            where T : MonoControlViewModel
            => When(control, IsTonewheelSound, "Organ_ReasonTonewheelOnly", "Organ_FixTonewheel", sound => sound.Model = OrganModel.Tonewheel);
        MonoControlViewModel[] soundControls =
        [
            Knob("Organ_KeyClick", sound => sound.KeyClick, (sound, value) => sound.KeyClick = value, new MonoKnobScale(0.0, 1.0), Percent, target: OrganPadTarget.KeyClick),
            Knob("Organ_Drive", sound => sound.Drive, (sound, value) => sound.Drive = value, new MonoKnobScale(0.0, 1.0), Percent, target: OrganPadTarget.Drive),
            Knob("Organ_Expression", sound => sound.Expression, (sound, value) => sound.Expression = value, new MonoKnobScale(0.0, 1.0), Percent, target: OrganPadTarget.Expression),
            Knob("Organ_Volume", sound => sound.Volume, (sound, value) => sound.Volume = value, new MonoKnobScale(0.0, 1.5), Percent),
            Knob("Organ_SpringReverb", sound => sound.SpringReverb, (sound, value) => sound.SpringReverb = value, new MonoKnobScale(0.0, 1.0), Percent,
                target: OrganPadTarget.SpringReverb),
        ];
        MonoControlViewModel[] character =
        [
            WhenTonewheel(Knob("Organ_Leakage", sound => sound.Leakage, (sound, value) => sound.Leakage = value, new MonoKnobScale(0.0, 1.0), Percent, MonoControlLevel.Expert,
                OrganPadTarget.Leakage)),
            WhenTonewheel(Knob("Organ_Crosstalk", sound => sound.Crosstalk, (sound, value) => sound.Crosstalk = value, new MonoKnobScale(0.0, 1.0), Percent, MonoControlLevel.Expert)),
            WhenTonewheel(Knob("Organ_Age", sound => sound.Age, (sound, value) => sound.Age = value, new MonoKnobScale(0.0, 1.0), Percent, MonoControlLevel.Expert)),
            WhenTonewheel(Knob("Organ_ContactSpread", sound => sound.ContactSpread, (sound, value) => sound.ContactSpread = value, new MonoKnobScale(0.0, 1.0), Percent,
                MonoControlLevel.Expert)),
            WhenTonewheel(Toggle("Organ_GearTuning", sound => sound.IsGearTuningOn, (sound, value) => sound.IsGearTuningOn = value, MonoControlLevel.Expert)),
        ];
        PreampGroups = [("Organ_GroupSound", soundControls), ("Organ_GroupCharacter", character)];
        PreampSection = new MonoSectionViewModel(this, "Organ_Preamp", [.. soundControls, .. character]);

        _leslieHead =
        [
            When(new MonoChoiceViewModel(this, "Organ_LeslieModel", sound => (int)sound.LeslieModel, (sound, value) => sound.LeslieModel = (OrganLeslieModel)value,
                Enum.GetValues<OrganLeslieModel>().Length, EnumNames<OrganLeslieModel>()), IsLeslieOn, "Organ_ReasonLeslieOff", "Organ_FixLeslieSlow", LeslieSlow),
        ];
        MonoControlViewModel[] cabinet =
        [
            Knob("Organ_LeslieBalance", sound => sound.LeslieBalance, (sound, value) => sound.LeslieBalance = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent,
                target: OrganPadTarget.LeslieBalance),
            Knob("Organ_MicrophoneWidth", sound => sound.MicrophoneWidth, (sound, value) => sound.MicrophoneWidth = value, new MonoKnobScale(0.0, 1.0), Percent,
                target: OrganPadTarget.MicrophoneWidth),
            Knob("Organ_MicrophoneDistance", sound => sound.MicrophoneDistance, (sound, value) => sound.MicrophoneDistance = value, new MonoKnobScale(0.0, 1.0), Percent),
            Knob("Organ_LeslieDrive", sound => sound.LeslieDrive, (sound, value) => sound.LeslieDrive = value, new MonoKnobScale(0.0, 1.0), Percent, MonoControlLevel.Expert,
                OrganPadTarget.LeslieDrive),
        ];
        MonoControlViewModel[] rotors =
        [
            Knob("Organ_HornSlow", sound => sound.HornSlowRpm, (sound, value) => sound.HornSlowRpm = value, new MonoKnobScale(10.0, 200.0, Step: 1.0), Rpm, MonoControlLevel.Expert),
            Knob("Organ_HornFast", sound => sound.HornFastRpm, (sound, value) => sound.HornFastRpm = value, new MonoKnobScale(200.0, 600.0, Step: 1.0), Rpm, MonoControlLevel.Expert),
            Knob("Organ_DrumSlow", sound => sound.DrumSlowRpm, (sound, value) => sound.DrumSlowRpm = value, new MonoKnobScale(10.0, 200.0, Step: 1.0), Rpm, MonoControlLevel.Expert),
            Knob("Organ_DrumFast", sound => sound.DrumFastRpm, (sound, value) => sound.DrumFastRpm = value, new MonoKnobScale(150.0, 500.0, Step: 1.0), Rpm, MonoControlLevel.Expert),
            Knob("Organ_HornRampUp", sound => sound.HornRampUpSeconds, (sound, value) => sound.HornRampUpSeconds = value, new MonoKnobScale(0.2, 8.0, true), Seconds,
                MonoControlLevel.Expert),
            Knob("Organ_HornRampDown", sound => sound.HornRampDownSeconds, (sound, value) => sound.HornRampDownSeconds = value, new MonoKnobScale(0.2, 10.0, true), Seconds,
                MonoControlLevel.Expert),
            Knob("Organ_DrumRampUp", sound => sound.DrumRampUpSeconds, (sound, value) => sound.DrumRampUpSeconds = value, new MonoKnobScale(0.5, 15.0, true), Seconds,
                MonoControlLevel.Expert),
            Knob("Organ_DrumRampDown", sound => sound.DrumRampDownSeconds, (sound, value) => sound.DrumRampDownSeconds = value, new MonoKnobScale(0.5, 20.0, true), Seconds,
                MonoControlLevel.Expert),
        ];
        LeslieGroups = [("Organ_GroupCabinet", cabinet), ("Organ_GroupRotors", rotors)];
        LeslieSection = new MonoSectionViewModel(this, "Organ_Leslie", [.. cabinet, .. rotors])
            .Requires(sound => IsLeslieOn((TonewheelOrganParameters)sound), "Organ_ReasonLeslieOff", "Organ_FixLeslieSlow", sound => LeslieSlow((TonewheelOrganParameters)sound));

        KeyboardSection = TonewheelOnly(new MonoSectionViewModel(this, "Organ_Keyboard",
        [
            new MonoChoiceViewModel(this, "Organ_KeyboardMode", sound => (int)sound.KeyboardMode, (sound, value) => sound.KeyboardMode = (OrganKeyboardMode)value,
                Enum.GetValues<OrganKeyboardMode>().Length, EnumNames<OrganKeyboardMode>()),
            When(Knob("Organ_SplitNote", sound => sound.SplitNote, (sound, value) => sound.SplitNote = (int)value, new MonoKnobScale(24.0, 108.0, Step: 1.0), NoteName),
                sound => sound.KeyboardMode != OrganKeyboardMode.Whole, "Organ_ReasonKeyboardWhole", "Organ_FixKeyboardSplit",
                sound => sound.KeyboardMode = OrganKeyboardMode.Split),
            When(Knob("Organ_PedalSplitNote", sound => sound.PedalSplitNote, (sound, value) => sound.PedalSplitNote = (int)value, new MonoKnobScale(12.0, 72.0, Step: 1.0), NoteName),
                sound => sound.KeyboardMode == OrganKeyboardMode.SplitWithPedal, "Organ_ReasonNoPedalSplit", "Organ_FixKeyboardSplitPedal",
                sound => sound.KeyboardMode = OrganKeyboardMode.SplitWithPedal),
            Toggle("Organ_MidiChannels", sound => sound.UsesMidiChannels, (sound, value) => sound.UsesMidiChannels = value, MonoControlLevel.Expert),
        ]));

        AllSections = [UpperSection, ComboSection, LowerSection, PedalSection, PercussionSection, VibratoSection, PreampSection, LeslieSection, KeyboardSection];
    }

    // Bedienelemente und Kästen neu lesen (Werte, Sperren, Ringe).
    private void RefreshControls()
    {
        foreach (MonoSectionViewModel section in AllSections)
        {
            section.Refresh();
        }

        foreach (MonoControlViewModel control in _leslieHead)
        {
            control.Refresh();
        }

        OnPropertyChanged(nameof(ComboControls));
    }
}
