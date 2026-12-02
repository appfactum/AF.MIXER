using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Organ;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Signalweg, Detailfeld und Leiste der AF Organ: sieben Module (Oberes Manual, Unteres Manual, Pedal, Perkussion,
/// Vibrato, Vorstufe, Leslie), drei Reiter (Pad-Ziele, Morph-Registrierungen, Tastatur) und die Pad-Ziele als
/// Modulation der Regler: Pad X, Y und Z sind blaue Ziehgriffe; auf einen Regler, eine Zugriegel-Gruppe oder den
/// Leslie-Schalter gezogen, legen sie ein Pad-Ziel an. Ring, Punkt und „Bewegt von“ zeigen es in Blau.
/// </summary>
public sealed partial class OrganEditorViewModel : ISoundModulationHost
{
    private const string PadColorKey = "Brush.Track.Blue";
    private readonly List<ModulationSourceChipViewModel> _padSources = [];
    private OrganUpperVoiceViewModel _upperVoice = null!;
    private OrganManualDisplayViewModel _lowerDisplay = null!;
    private OrganManualDisplayViewModel _pedalDisplay = null!;

    /// <summary>Die Module in der Reihenfolge des Signals; das gewählte zeigt das Detailfeld.</summary>
    public SignalPathViewModel SignalPath { get; private set; } = null!;

    /// <summary>Die Leiste unten: Pad-Ziele, Morph-Registrierungen, Tastatur.</summary>
    public ModulationStripViewModel ModulationStrip { get; private set; } = null!;

    /// <summary>Reiter „Tastatur“.</summary>
    public OrganKeyboardTabViewModel KeyboardTab { get; private set; } = null!;

    /// <summary>Die drei Achsen des Pads als Quellen zum Ziehen.</summary>
    public IReadOnlyList<ModulationSourceChipViewModel> PadSources => _padSources;

    ISoundModulationHost? ISoundEditor.ModulationHost => this;

    /// <inheritdoc />
    bool ISoundModulationHost.CanAddModulation => false;

    /// <inheritdoc />
    IReadOnlyList<ModulationLinkViewModel> ISoundModulationHost.LinksTo(IReadOnlyCollection<int> destinations)
        => PadLinks(assignment => destinations.Contains((int)assignment.Target));

    /// <inheritdoc />
    double ISoundModulationHost.AmountTo(int destination)
    {
        double travel = KnobTravel((OrganPadTarget)destination);
        return Math.Clamp(_sound.PadAssignments.Where(assignment => IsActive(assignment) && (int)assignment.Target == destination).Sum(assignment => assignment.Amount) * travel, -1.0, 1.0);
    }

    /// <inheritdoc />
    string ISoundModulationHost.ColorTo(int destination) => PadColorKey;

    /// <inheritdoc />
    bool ISoundModulationHost.IsHighlighted(int destination)
        => ModulationStrip?.SelectedTab?.Id == "pad" && _sound.PadAssignments.Any(assignment => IsActive(assignment) && (int)assignment.Target == destination);

    /// <inheritdoc />
    IReadOnlyList<MenuEntryViewModel> ISoundModulationHost.MenuFor(int destination)
    {
        List<MenuEntryViewModel> entries = [];
        OrganPadAssignment[] assignments = _sound.PadAssignments;
        for (int index = 0; index < assignments.Length; index++)
        {
            OrganPadAssignment assignment = assignments[index];
            if (!IsActive(assignment) || (int)assignment.Target != destination)
            {
                continue;
            }

            int assignmentIndex = index;
            entries.Add(MenuEntryViewModel.Submenu(PadName(assignment.Axis) + "  " + SignedPercent(assignment.Amount),
            [
                MenuEntryViewModel.Item(Text("Wave_ModMore"), new RelayCommand(() => ScalePadAssignment(assignmentIndex, 1.25))),
                MenuEntryViewModel.Item(Text("Wave_ModLess"), new RelayCommand(() => ScalePadAssignment(assignmentIndex, 0.8))),
                MenuEntryViewModel.Item(Text("Wave_ModInvert"), new RelayCommand(() => ScalePadAssignment(assignmentIndex, -1.0))),
                MenuEntryViewModel.Item(Text("Wave_ModRemove"), new RelayCommand(() => ClearPadAssignment(assignmentIndex))),
            ]));
        }

        return entries;
    }

    /// <inheritdoc />
    void ISoundModulationHost.Assign(IModulationDragSource source, int destination) => AssignPad(source, (OrganPadTarget)destination);

    /// <inheritdoc />
    ModulationDropPlan? ISoundModulationHost.PlanAssign(IModulationDragSource source, int destination) => PlanPad(source, (OrganPadTarget)destination);

    /// <summary>Was <see cref="AssignPad"/> täte: nur Pad-Achsen; schon verbunden, sonst 50 %.</summary>
    internal ModulationDropPlan? PlanPad(IModulationDragSource source, OrganPadTarget target)
    {
        if (source is not ModulationSourceChipViewModel { Axis: { } axis } || target == OrganPadTarget.None)
        {
            return null;
        }

        int first = (int)axis * 3;
        bool linked = Enumerable.Range(first, 3).Any(index => IsActive(_sound.PadAssignments[index]) && _sound.PadAssignments[index].Target == target);
        return new ModulationDropPlan(linked, PadStartAmount, PadStartAmount * KnobTravel(target));
    }

    /// <inheritdoc />
    void ISoundModulationHost.AddModulation(int destination)
    {
        // Ohne Matrix: Pad-Ziele entstehen durch Ziehen einer Pad-Achse.
    }

    /// <summary>
    /// Eine gezogene Pad-Achse auf ein Ziel legen: erster freier Platz der Achse, Stärke 50 % (ein Rückgängig-Schritt).
    /// Schon verbunden: nichts; alle drei Plätze der Achse belegt: Hinweis in der Statuszeile.
    /// </summary>
    internal void AssignPad(IModulationDragSource source, OrganPadTarget target)
    {
        if (source is not ModulationSourceChipViewModel { Axis: { } axis } || target == OrganPadTarget.None)
        {
            return;
        }

        OrganPadAssignment[] assignments = _sound.PadAssignments;
        int first = (int)axis * 3;
        if (Enumerable.Range(first, 3).Any(index => IsActive(assignments[index]) && assignments[index].Target == target))
        {
            return;
        }

        int free = Enumerable.Range(first, 3).FirstOrDefault(index => !IsActive(assignments[index]), -1);
        if (free < 0)
        {
            _services?.ReportStatus(string.Format(CultureInfo.CurrentCulture, Text("Pad_AxisFull"), PadName(axis)));
            return;
        }

        Change("pad.assign", sound =>
        {
            sound.PadAssignments[free].Target = target;
            sound.PadAssignments[free].Amount = PadStartAmount;
        });
    }

    /// <summary>Verbindungen des Pads zu einem Ziel („Pad Z → Glanz +60 %“).</summary>
    internal IReadOnlyList<ModulationLinkViewModel> PadLinksTo(OrganPadTarget target) => PadLinks(assignment => assignment.Target == target);

    /// <summary>Kurztext der Pad-Ziele auf ein Ziel („Z +50 %  X −25 %“).</summary>
    internal string PadAmountsTo(OrganPadTarget target)
        => string.Join("  ", _sound.PadAssignments.Where(assignment => IsActive(assignment) && assignment.Target == target)
            .Select(assignment => assignment.Axis.ToString() + " " + SignedPercent(assignment.Amount)));

    /// <summary>Zeigt den Reiter Pad-Ziele.</summary>
    internal void ShowPadTargets() => ModulationStrip.Select("pad");

    private static bool IsActive(OrganPadAssignment assignment) => assignment.Target != OrganPadTarget.None && assignment.Amount != 0.0;

    private string PadName(PadAxis axis) => string.Format(Culture, Text("Mono_PadAxisSource"), axis);

    internal string TargetName(OrganPadTarget target) => Text("Organ_OrganPadTarget_" + target);

    /// <summary>Startstärke eines Pad-Ziels.</summary>
    private const double PadStartAmount = 0.5;

    /// <summary>Weg des Reglers je Einheit Pad: die Horn/Trommel-Balance reicht von −1 bis +1, ein Pad-Ziel bewegt sie um die halbe Strecke.</summary>
    private static double KnobTravel(OrganPadTarget target) => target == OrganPadTarget.LeslieBalance ? 0.5 : 1.0;

    private void ScalePadAssignment(int index, double factor)
        => Change("pad" + index.ToString(CultureInfo.InvariantCulture) + ".amount",
            sound => sound.PadAssignments[index].Amount = Math.Clamp(Math.Round(sound.PadAssignments[index].Amount * factor, 2), -1.0, 1.0));

    private void ClearPadAssignment(int index) => Change("pad.remove", sound => sound.PadAssignments[index].Target = OrganPadTarget.None);

    private List<ModulationLinkViewModel> PadLinks(Func<OrganPadAssignment, bool> filter)
    {
        List<ModulationLinkViewModel> links = [];
        OrganPadAssignment[] assignments = _sound.PadAssignments;
        for (int index = 0; index < assignments.Length; index++)
        {
            OrganPadAssignment assignment = assignments[index];
            if (!IsActive(assignment) || !filter(assignment))
            {
                continue;
            }

            int assignmentIndex = index;
            links.Add(new ModulationLinkViewModel(assignmentIndex, PadName(assignment.Axis), TargetName(assignment.Target), string.Empty, assignment.Amount,
                SignedPercent(assignment.Amount), true, ShowPadTargets, () => ClearPadAssignment(assignmentIndex), PadColorKey));
        }

        return links;
    }

    private ModulationSourceChipViewModel PadSource(PadAxis axis)
    {
        ModulationSourceChipViewModel chip = new((int)axis, PadName(axis), () => _sound.PadAssignments.Any(assignment => assignment.Axis == axis && IsActive(assignment)), PadColorKey)
        {
            Axis = axis,
        };
        _padSources.Add(chip);
        return chip;
    }

    private void BuildModules()
    {
        OrganDrawbarGroupViewModel Group(string nameKey, string feet, OrganPadTarget target) => new(this, nameKey, feet, target);
        OrganDrawbarGroupViewModel[] tonewheelGroups =
        [
            Group("Organ_GroupFoundation", "16′ · 8′", OrganPadTarget.DrawbarsFoundation),
            Group("Organ_GroupFifths", "5⅓′ · 2⅔′", OrganPadTarget.DrawbarsFifths),
            Group("Organ_GroupOctaves", "4′ · 2′", OrganPadTarget.DrawbarsOctaves),
            Group("Organ_GroupBrilliance", "1⅗′ · 1⅓′ · 1′", OrganPadTarget.DrawbarsBrilliance),
        ];
        OrganDrawbarGroupViewModel[] voxGroups =
        [
            Group("Organ_GroupFoundation", "16′ · 8′", OrganPadTarget.DrawbarsFoundation),
            Group("Organ_GroupOctaves", "4′", OrganPadTarget.DrawbarsOctaves),
            Group("Organ_GroupBrilliance", "IV", OrganPadTarget.DrawbarsBrilliance),
            Group("Organ_GroupVoxTone", "∿ · ∧", OrganPadTarget.VoxTone),
        ];
        _upperVoice = new OrganUpperVoiceViewModel(this, tonewheelGroups, voxGroups);
        _lowerDisplay = new OrganManualDisplayViewModel(LowerManual, tonewheelGroups, () => LowerSection.IsLocked);
        _pedalDisplay = new OrganManualDisplayViewModel(Pedal, [], () => PedalSection.IsLocked);
        int[] drawbarTargets = [(int)OrganPadTarget.DrawbarsFoundation, (int)OrganPadTarget.DrawbarsFifths, (int)OrganPadTarget.DrawbarsOctaves, (int)OrganPadTarget.DrawbarsBrilliance];

        SoundModuleViewModel Module(string id, string shortTitleKey, MonoSectionViewModel section, string[] primary, Func<ModuleVisualData> visual, Func<string> describe,
            int[] destinations, object? display = null, Func<string>? tileValue = null, Func<string>? tileCaption = null,
            IReadOnlyList<MonoControlViewModel>? head = null, object? headDisplay = null)
            => new(this, id, shortTitleKey, section, [.. primary.Select(label => section.AllControls.First(control => control.LabelKey == label))], new ModuleVisualViewModel(visual),
                describe, destinations, null, module => SignalPath.Select(module))
            {
                Display = display,
                TileValueOf = tileValue,
                TileCaptionOf = tileCaption,
                HeadControls = head ?? [],
                HeadDisplay = headDisplay,
            };
        string TonewheelOnly(Func<string> text) => IsTonewheel ? text() : "—";
        string TonewheelCaption(Func<string> text) => IsTonewheel ? text() : Text("Organ_TileTonewheelOnly");
        string Registration(OrganDrawbarSetViewModel set) => string.Format(Culture, Text("Organ_TileRegistration"), set.RegistrationText);

        SignalPath = new SignalPathViewModel(
        [
            Module("upper", "Organ_ModuleUpper", UpperSection, [], () => OrganModuleVisuals.Upper(_effectiveSound), DescribeUpper,
                [.. drawbarTargets, (int)OrganPadTarget.VoxTone, (int)OrganPadTarget.FarfisaBrilliance], _upperVoice, () => _upperVoice.Readout,
                () => IsTonewheel ? Registration(UpperManual) : Text("Organ_ModelShort_" + _sound.Model)),
            Module("lower", "Organ_ModuleLower", LowerSection, [], () => OrganModuleVisuals.Drawbars(_effectiveSound.ActiveLowerDrawbars), () => Text("Organ_DescLower"),
                drawbarTargets, _lowerDisplay, () => TonewheelOnly(() => LowerManual.Readout), () => TonewheelCaption(() => Registration(LowerManual))),
            Module("pedal", "Organ_ModulePedal", PedalSection, [], () => OrganModuleVisuals.Drawbars(_effectiveSound.PedalDrawbars), () => Text("Organ_DescPedal"),
                [], _pedalDisplay, () => TonewheelOnly(() => Pedal.Readout.Length == 2 ? Pedal.Readout[0] + " · " + Pedal.Readout[1] : Pedal.Readout),
                () => TonewheelCaption(() => "16′ · 8′")),
            Module("percussion", "Organ_ModulePercussion", PercussionSection, [], () => OrganModuleVisuals.Percussion(_effectiveSound), () => Text("Organ_DescPercussion"),
                [(int)OrganPadTarget.PercussionLevel], null, () => TonewheelOnly(DescribePercussionTile), () => TonewheelCaption(() => Text("Organ_TileUpperManual"))),
            Module("vibrato", "Organ_ModuleVibrato", VibratoSection, [], () => OrganModuleVisuals.Vibrato(_effectiveSound), () => Text("Organ_DescVibrato"),
                [(int)OrganPadTarget.VibratoDepth], new OrganVibratoDisplayViewModel(VibratoSwitch), () => TonewheelOnly(VibratoShortName),
                () => TonewheelCaption(DescribeVibratoManuals)),
            Module("preamp", "Organ_ModulePreamp", PreampSection, ["Organ_KeyClick", "Organ_Drive"], () => OrganModuleVisuals.Preamp(_effectiveSound), () => Text("Organ_DescPreamp"),
                [(int)OrganPadTarget.KeyClick, (int)OrganPadTarget.Drive, (int)OrganPadTarget.Expression, (int)OrganPadTarget.SpringReverb, (int)OrganPadTarget.Leakage])
                .WithGroups(PreampGroups),
            Module("leslie", "Organ_ModuleLeslie", LeslieSection, [], () => OrganModuleVisuals.Leslie(Leslie), DescribeLeslie,
                [(int)OrganPadTarget.LeslieTempo, (int)OrganPadTarget.LeslieBalance, (int)OrganPadTarget.MicrophoneWidth, (int)OrganPadTarget.LeslieDrive], Leslie,
                () => Leslie.StateText, () => Text("Organ_OrganLeslieModel_" + _effectiveSound.LeslieModel), LeslieHead, Leslie).WithGroups(LeslieGroups),
        ]);
        SignalPath.Select("upper");

        KeyboardTab = new OrganKeyboardTabViewModel(this, KeyboardSection);
        PadModulationTabViewModel pad = new(PadAxisGroups, PadSettings, Pad);
        PadModeTabViewModel padMode = new(pad.Settings, pad.Pad);
        MorphCornersTabViewModel morph = new([.. MorphCorners], () => _sound.PadMode == PadMode.Morph, () => Change("pad.mode", sound => sound.PadMode = PadMode.Morph), Text)
        {
            Access = MorphAccess,
        };
        ModulationStrip = new ModulationStripViewModel(
        [
            new ModulationTabViewModel(this, "pad", "Organ_TabPad", pad, () => _sound.PadAssignments.Any(IsActive), tab => ModulationStrip.Select(tab), colorKey: PadColorKey),
            new ModulationTabViewModel(this, "padmode", "PadMode_Tab", padMode, () => padMode.Pad.IsPhysics, tab => ModulationStrip.Select(tab), colorKey: PadColorKey),
            new ModulationTabViewModel(this, "morph", "Organ_TabMorph", morph, () => _sound.MorphCorners.Any(corner => corner is not null), tab => ModulationStrip.Select(tab),
                morph.Refresh),
            new ModulationTabViewModel(this, "keyboard", "Organ_TabKeyboard", KeyboardTab, () => IsTonewheel && _sound.KeyboardMode != OrganKeyboardMode.Whole,
                tab => ModulationStrip.Select(tab), KeyboardTab.Refresh),
        ]);
        ModulationStrip.Select("pad");
        ModulationStrip.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ModulationStripViewModel.SelectedTab))
            {
                RefreshControls();
            }
        };
    }

    // Felder, Bilder, Reiter und Quellen neu lesen.
    private void RefreshModuleSummaries()
    {
        _upperVoice?.Refresh();
        _lowerDisplay?.Refresh();
        _pedalDisplay?.Refresh();
        SignalPath?.Refresh();
        ModulationStrip?.Refresh();
        KeyboardTab?.Refresh();
        foreach (ModulationSourceChipViewModel chip in _padSources)
        {
            chip.Refresh();
        }
    }

    private string DescribeUpper()
    {
        if (IsFarfisa)
        {
            string[] voices = [.. Enum.GetValues<FarfisaVoice>().Where(voice => _sound.FarfisaVoices[(int)voice]).Select(voice => Text("Organ_FarfisaVoice_" + voice))];
            return voices.Length == 0 ? Text("Organ_DescFarfisaSilent") : string.Join(", ", voices);
        }

        return IsVox ? Text("Organ_DescVox") : string.Format(Culture, Text("Organ_DescUpper"), UpperManual.RegistrationText, UpperManual.Readout);
    }

    private string DescribePercussionTile()
    {
        TonewheelOrganParameters sound = _effectiveSound;
        if (!sound.IsPercussionEnabled)
        {
            return Text("Organ_Off");
        }

        return (sound.IsPercussionThirdHarmonic ? "3." : "2.") + " · " + Text(sound.IsPercussionFast ? "Organ_PercussionFast" : "Organ_PercussionSlowTime");
    }

    private string VibratoShortName()
    {
        string[] labels = Text("Organ_VibratoShortLabels").Split('|');
        int index = (int)_effectiveSound.VibratoMode;
        return _effectiveSound.VibratoMode == OrganVibratoMode.Off || index >= labels.Length ? Text("Organ_Off") : labels[index];
    }

    private string DescribeVibratoManuals()
    {
        TonewheelOrganParameters sound = _effectiveSound;
        return (sound.IsUpperVibratoOn, sound.IsLowerVibratoOn) switch
        {
            (true, true) => Text("Organ_TileVibratoBoth"),
            (true, false) => Text("Organ_TileUpperManual"),
            (false, true) => Text("Organ_TileLowerManual"),
            _ => Text("Organ_TileVibratoNone"),
        };
    }

    private string DescribeLeslie() => string.Format(Culture, Text("Organ_DescLeslie"), Leslie.HornTargetRpm.ToString("0", Culture), Leslie.DrumTargetRpm.ToString("0", Culture));
}
