using AF.Mixer.Dsp.Instruments.Keys;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Signalweg, Detailfeld und Leiste der AF Keys: acht Module in der Reihenfolge des Klangs (Instrument, Mechanik,
/// Resonanz, Geräusche, Preamp/EQ, Vari-Pan, Effekte, Raum), fünf Reiter (Pad-Ziele, Morph-Ecken, Tastatur,
/// Anschlag, Stimmung) und die Pad-Ziele als Modulation der Regler: Pad X, Y und Z sind blaue Ziehgriffe; auf einen
/// Regler gezogen, legen sie ein Pad-Ziel an. Ring, Punkt und „Bewegt von“ zeigen es in Blau. Pad-Ziele, Raum,
/// Anschlag und Stimmung gelten für beide Schichten; die übrigen Module zeigen die Schicht im Kopf.
/// </summary>
public sealed partial class KeysEditorViewModel : ISoundModulationHost
{
    private const string PadColorKey = "Brush.Track.Blue";
    private readonly List<ModulationSourceChipViewModel> _padSources = [];
    private IReadOnlyList<OrganPadAxisGroup>? _padAxisGroups;
    private KeysInstrumentDisplayViewModel _instrumentDisplay = null!;
    private KeysMechanicsDisplayViewModel _mechanicsDisplay = null!;

    /// <summary>Die Module in der Reihenfolge des Klangs; das gewählte zeigt das Detailfeld.</summary>
    public SignalPathViewModel SignalPath { get; private set; } = null!;

    /// <summary>Die Leiste unten: Pad-Ziele, Morph-Ecken, Tastatur, Anschlag, Stimmung.</summary>
    public ModulationStripViewModel ModulationStrip { get; private set; } = null!;

    /// <summary>Reiter „Tastatur“.</summary>
    public KeysKeyboardTabViewModel KeyboardTab { get; private set; } = null!;

    /// <summary>Reiter „Anschlag“.</summary>
    public KeysTouchTabViewModel TouchTab { get; private set; } = null!;

    /// <summary>Reiter „Stimmung“.</summary>
    public KeysTuningTabViewModel TuningTab { get; private set; } = null!;

    /// <summary>Die drei Achsen des Pads als Quellen zum Ziehen.</summary>
    public IReadOnlyList<ModulationSourceChipViewModel> PadSources => _padSources;

    /// <summary>Die Pad-Ziele nach Achsen gruppiert: X, Y und Z nebeneinander (breit statt hoch).</summary>
    public IReadOnlyList<OrganPadAxisGroup> PadAxisGroups => _padAxisGroups ??=
        [.. Enumerable.Range(0, 3).Select(axis => new OrganPadAxisGroup(((PadAxis)axis).ToString(), [.. PadAssignments.Skip(axis * 3).Take(3)], PadSource((PadAxis)axis)))];

    ISoundModulationHost? ISoundEditor.ModulationHost => this;

    /// <inheritdoc />
    bool ISoundModulationHost.CanAddModulation => false;

    /// <inheritdoc />
    IReadOnlyList<ModulationLinkViewModel> ISoundModulationHost.LinksTo(IReadOnlyCollection<int> destinations)
        => PadLinks(assignment => destinations.Contains((int)assignment.Target));

    /// <inheritdoc />
    double ISoundModulationHost.AmountTo(int destination)
    {
        double travel = KnobTravel((KeysPadTarget)destination);
        return Math.Clamp(_sound.PadAssignments.Where(assignment => IsActive(assignment) && (int)assignment.Target == destination).Sum(assignment => assignment.Amount) * travel, -1.0, 1.0);
    }

    /// <summary>Weg des Reglers je Einheit Pad: Ausklang ×3 auf 0,3 … 3 (log), Rate ×4 auf 0,1 … 12 Hz (log), Lautstärke auf 0 … 150 %.</summary>
    private static double KnobTravel(KeysPadTarget target) => target switch
    {
        KeysPadTarget.Decay => Math.Log(3.0) / Math.Log(10.0),
        KeysPadTarget.VariPanRate => Math.Log(4.0) / Math.Log(120.0),
        KeysPadTarget.Volume => 1.0 / 1.5,
        _ => 1.0,
    };

    /// <inheritdoc />
    string ISoundModulationHost.ColorTo(int destination) => PadColorKey;

    /// <inheritdoc />
    bool ISoundModulationHost.IsHighlighted(int destination)
        => ModulationStrip?.SelectedTab?.Id == "pad" && _sound.PadAssignments.Any(assignment => IsActive(assignment) && (int)assignment.Target == destination);

    /// <inheritdoc />
    IReadOnlyList<MenuEntryViewModel> ISoundModulationHost.MenuFor(int destination)
    {
        List<MenuEntryViewModel> entries = [];
        KeysPadAssignment[] assignments = _sound.PadAssignments;
        for (int index = 0; index < assignments.Length; index++)
        {
            KeysPadAssignment assignment = assignments[index];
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
    void ISoundModulationHost.Assign(IModulationDragSource source, int destination) => AssignPad(source, (KeysPadTarget)destination);

    /// <inheritdoc />
    ModulationDropPlan? ISoundModulationHost.PlanAssign(IModulationDragSource source, int destination)
    {
        KeysPadTarget target = (KeysPadTarget)destination;
        if (source is not ModulationSourceChipViewModel { Axis: { } axis } || target == KeysPadTarget.None)
        {
            return null;
        }

        int first = (int)axis * 3;
        bool linked = Enumerable.Range(first, 3).Any(index => IsActive(_sound.PadAssignments[index]) && _sound.PadAssignments[index].Target == target);
        return new ModulationDropPlan(linked, PadStartAmount, PadStartAmount * KnobTravel(target));
    }

    /// <summary>Startstärke eines Pad-Ziels.</summary>
    private const double PadStartAmount = 0.5;

    /// <inheritdoc />
    void ISoundModulationHost.AddModulation(int destination)
    {
        // Ohne Matrix: Pad-Ziele entstehen durch Ziehen einer Pad-Achse.
    }

    /// <summary>
    /// Eine gezogene Pad-Achse auf ein Ziel legen: erster freier Platz der Achse, Stärke 50 % (ein Rückgängig-Schritt).
    /// Schon verbunden: nichts; alle drei Plätze der Achse belegt: Hinweis in der Statuszeile.
    /// </summary>
    internal void AssignPad(IModulationDragSource source, KeysPadTarget target)
    {
        if (source is not ModulationSourceChipViewModel { Axis: { } axis } || target == KeysPadTarget.None)
        {
            return;
        }

        KeysPadAssignment[] assignments = _sound.PadAssignments;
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

    /// <summary>Verbindungen des Pads zu einem Ziel („Pad Y → Deckel −40 %“).</summary>
    internal IReadOnlyList<ModulationLinkViewModel> PadLinksTo(KeysPadTarget target) => PadLinks(assignment => assignment.Target == target);

    /// <summary>Kurztext der Pad-Ziele auf ein Ziel („Y −40 %“).</summary>
    internal string PadAmountsTo(KeysPadTarget target)
        => string.Join("  ", _sound.PadAssignments.Where(assignment => IsActive(assignment) && assignment.Target == target)
            .Select(assignment => assignment.Axis.ToString() + " " + SignedPercent(assignment.Amount)));

    /// <summary>Zeigt den Reiter Pad-Ziele.</summary>
    internal void ShowPadTargets() => ModulationStrip.Select("pad");

    private static bool IsActive(KeysPadAssignment assignment) => assignment.Target != KeysPadTarget.None && assignment.Amount != 0.0;

    private string PadName(PadAxis axis) => string.Format(Culture, Text("Mono_PadAxisSource"), axis);

    private string TargetName(KeysPadTarget target) => Text("Keys_KeysPadTarget_" + target);

    private void ScalePadAssignment(int index, double factor)
        => Change("pad" + index.ToString(CultureInfo.InvariantCulture) + ".amount",
            sound => sound.PadAssignments[index].Amount = Math.Clamp(Math.Round(sound.PadAssignments[index].Amount * factor, 2), -1.0, 1.0));

    private void ClearPadAssignment(int index) => Change("pad.remove", sound => sound.PadAssignments[index].Target = KeysPadTarget.None);

    private List<ModulationLinkViewModel> PadLinks(Func<KeysPadAssignment, bool> filter)
    {
        List<ModulationLinkViewModel> links = [];
        KeysPadAssignment[] assignments = _sound.PadAssignments;
        for (int index = 0; index < assignments.Length; index++)
        {
            KeysPadAssignment assignment = assignments[index];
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
        _instrumentDisplay = new KeysInstrumentDisplayViewModel(this);
        _mechanicsDisplay = new KeysMechanicsDisplayViewModel(this);
        MonoControlViewModel Control(MonoSectionViewModel section, string labelKey) => section.AllControls.First(control => control.LabelKey == labelKey);
        MonoControlViewModel[] Pick(MonoSectionViewModel section, params string[] labelKeys) => [.. labelKeys.Select(label => Control(section, label))];

        SoundModuleViewModel Module(string id, string shortTitleKey, MonoSectionViewModel section, MonoControlViewModel[] primary, Func<ModuleVisualData> visual,
            Func<string> describe, KeysPadTarget[] destinations, object? display = null, Func<string?>? tileValue = null, Func<string>? tileCaption = null,
            Func<IReadOnlyList<MonoControlViewModel>>? primaryOf = null)
            => new(this, id, shortTitleKey, section, primary, new ModuleVisualViewModel(visual), describe, [.. destinations.Select(target => (int)target)], null,
                module => SignalPath.Select(module))
            {
                Display = display,
                TileValueOf = tileValue,
                TileCaptionOf = tileCaption,
                PrimaryOf = primaryOf,
            };

        MonoControlViewModel[] hammerTile = Pick(MechanicsSection, "Keys_Lid", "Keys_Unison");
        MonoControlViewModel[] tineTile = Pick(MechanicsSection, "Keys_Bell", "Keys_Voicing");
        SignalPath = new SignalPathViewModel(
        [
            Module("instrument", "Keys_ModuleInstrument", InstrumentSection, Pick(InstrumentSection, "Keys_Brightness", "Keys_Decay"),
                () => KeysModuleVisuals.Instrument(CurrentLayer), DescribeInstrument, [KeysPadTarget.Brightness, KeysPadTarget.Decay], _instrumentDisplay,
                () => ModelName(CurrentLayer.Model), () => Text("Keys_KeysFamily_" + CurrentFamily)),
            Module("mechanics", "Keys_ModuleMechanics", MechanicsSection, hammerTile, () => KeysModuleVisuals.Mechanics(CurrentLayer), DescribeMechanics,
                [KeysPadTarget.Lid], _mechanicsDisplay, () => IsHammered || IsElectric ? null : MechanicsTileValue(), MechanicsTileCaption,
                () => IsElectric ? tineTile : hammerTile),
            Module("resonance", "Keys_ModuleResonance", ResonanceSection, Pick(ResonanceSection, "Keys_StringResonance", "Keys_DamperResonance"),
                () => KeysModuleVisuals.Resonance(CurrentLayer), () => Text("Keys_DescResonance"), [KeysPadTarget.Resonance], null,
                () => IsHarpsichord ? Percent(CurrentLayer.Cabinet) : null, () => IsHarpsichord ? Text("Keys_TileCabinet") : string.Empty),
            Module("noises", "Keys_ModuleNoises", NoiseSection, Pick(NoiseSection, "Keys_HammerNoise", "Keys_PedalNoise"), () => KeysModuleVisuals.Noises(CurrentLayer),
                () => Text("Keys_DescNoises"), []),
            Module("preamp", "Keys_ModulePreamp", PreampSection, Pick(PreampSection, "Keys_Bark", "Keys_Wah"), () => KeysModuleVisuals.Equalizer(CurrentLayer),
                () => Text(IsClavinet ? "Keys_DescPreampClav" : "Keys_DescPreamp"), [KeysPadTarget.Drive, KeysPadTarget.Wah]),
            Module("varipan", "Keys_ModuleVariPan", VariPanSection, Pick(VariPanSection, "Keys_VariPanDepth", "Keys_VariPanRate"), () => KeysModuleVisuals.VariPan(CurrentLayer),
                DescribeVariPan, [KeysPadTarget.VariPanDepth, KeysPadTarget.VariPanRate]),
            Module("effects", "Keys_ModuleEffects", EffectsSection, [], () => KeysModuleVisuals.Effects(CurrentLayer), DescribeEffects,
                [KeysPadTarget.ModulationDepth, KeysPadTarget.DelayMix], null, EffectsTileValue, EffectsTileCaption).WithGroups(EffectGroups),
            Module("room", "Keys_ModuleRoom", RoomSection, Pick(RoomSection, "Keys_RoomAmount", "Keys_Distance"), () => KeysModuleVisuals.Room(_effectiveSound),
                DescribeRoom, [KeysPadTarget.Room, KeysPadTarget.Volume]),
        ]);
        SignalPath.Select("instrument");

        KeyboardTab = new KeysKeyboardTabViewModel(this, LayersSection);
        TouchTab = new KeysTouchTabViewModel(TouchSection);
        TuningTab = new KeysTuningTabViewModel(this, TuningSection, KeyTuning);
        PadModulationTabViewModel pad = new(PadAxisGroups, PadSettings, Pad);
        PadModeTabViewModel padMode = new(pad.Settings, pad.Pad);
        MorphCornersTabViewModel morph = new([.. MorphCorners], () => _sound.PadMode == PadMode.Morph, () => Change("pad.mode", sound => sound.PadMode = PadMode.Morph), Text)
        {
            Access = MorphAccess,
        };
        ModulationStrip = new ModulationStripViewModel(
        [
            new ModulationTabViewModel(this, "pad", "Keys_TabPad", pad, () => _sound.PadAssignments.Any(IsActive), tab => ModulationStrip.Select(tab), colorKey: PadColorKey),
            new ModulationTabViewModel(this, "padmode", "PadMode_Tab", padMode, () => padMode.Pad.IsPhysics, tab => ModulationStrip.Select(tab), colorKey: PadColorKey),
            new ModulationTabViewModel(this, "morph", "Keys_TabMorph", morph, () => _sound.MorphCorners.Any(corner => corner is not null), tab => ModulationStrip.Select(tab),
                morph.Refresh),
            new ModulationTabViewModel(this, "keyboard", "Keys_TabKeyboard", KeyboardTab, () => HasSecondLayer, tab => ModulationStrip.Select(tab), KeyboardTab.Refresh),
            new ModulationTabViewModel(this, "touch", "Keys_TabTouch", TouchTab, () => _sound.VelocityCurve != KeysVelocityCurve.Normal, tab => ModulationStrip.Select(tab),
                TouchTab.Refresh),
            new ModulationTabViewModel(this, "tuning", "Keys_TabTuning", TuningTab, () => KeyTuning.ChangedKeyCount > 0 || _sound.Temperament != KeysTemperament.Equal,
                tab => ModulationStrip.Select(tab), TuningTab.Refresh),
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
        _instrumentDisplay?.Refresh();
        _mechanicsDisplay?.Refresh();
        SignalPath?.Refresh();
        ModulationStrip?.Refresh();
        KeyboardTab?.Refresh();
        TouchTab?.Refresh();
        TuningTab?.Refresh();
        foreach (ModulationSourceChipViewModel chip in _padSources)
        {
            chip.Refresh();
        }
    }

    private string DescribeInstrument()
        => string.Format(Culture, Text("Keys_DescInstrument"), ModelName(CurrentLayer.Model), Text("Keys_ModelHint_" + CurrentLayer.Model));

    private string DescribeMechanics()
    {
        KeysLayerParameters layer = CurrentLayer;
        if (layer.IsHammered)
        {
            return string.Format(Culture, Text("Keys_DescMechanicsHammered"), Percent(layer.Lid), Cents(layer.UnisonDetuneCents));
        }

        if (IsElectric)
        {
            return string.Format(Culture, Text("Keys_DescMechanicsTine"), Percent(layer.Bell), Percent(layer.Voicing));
        }

        return IsClavinet
            ? string.Format(Culture, Text("Keys_DescMechanicsClav"), ClavFilterText(), Text("Keys_KeysClavPickup_" + layer.ClavPickup), Percent(layer.ClavMute))
            : string.Format(Culture, Text("Keys_DescMechanicsHarpsichord"), RegisterText());
    }

    private string MechanicsTileValue() => IsClavinet ? ClavFilterText() : RegisterText();

    private string MechanicsTileCaption()
        => IsClavinet ? string.Format(Culture, Text("Keys_TileClavCaption"), Text("Keys_KeysClavPickup_" + CurrentLayer.ClavPickup), Percent(CurrentLayer.ClavMute))
            : IsHarpsichord ? Text("Keys_TileRegisters") : string.Empty;

    private string ClavFilterText()
    {
        string[] on = [.. ClavFilterTabs.Where(tab => tab.IsChecked).Select(tab => tab.Label)];
        return on.Length == 0 ? Text("Keys_ClavNoFilter") : string.Join(" · ", on);
    }

    private string RegisterText()
    {
        string[] on = [.. RegisterTabs.Where(tab => tab.IsChecked).Select(tab => tab.Label)];
        return on.Length == 0 ? Text("Keys_NoRegister") : string.Join(" · ", on);
    }

    private string DescribeVariPan()
    {
        KeysLayerParameters layer = CurrentLayer;
        string rate = layer.IsVariPanSynced ? NoteDivisionText(layer.VariPanBeats) : Hertz(layer.VariPanRateHz);
        return string.Format(Culture, Text("Keys_DescVariPan"), Text("Keys_KeysVariPanMode_" + layer.VariPanMode), Text("Keys_KeysVariPanWave_" + layer.VariPanWave), rate,
            Percent(layer.VariPanDepth));
    }

    private string DescribeEffects()
    {
        KeysLayerParameters layer = CurrentLayer;
        return string.Format(Culture, Text("Keys_DescEffects"), Text(layer.IsCompressorOn ? "Keys_On" : "Keys_Off"),
            Text("Keys_KeysModulationEffect_" + layer.ModulationEffect), Text(layer.IsDelayOn ? "Keys_On" : "Keys_Off"));
    }

    private string EffectsTileValue()
    {
        KeysLayerParameters layer = CurrentLayer;
        List<string> on = [];
        if (layer.ModulationEffect != KeysModulationEffect.Off)
        {
            on.Add(Text("Keys_KeysModulationEffect_" + layer.ModulationEffect));
        }

        if (layer.IsDelayOn)
        {
            on.Add(Text("Keys_Delay"));
        }

        if (layer.IsCompressorOn)
        {
            on.Add(Text("Keys_TileCompressor"));
        }

        return on.Count == 0 ? Text("Keys_Off") : string.Join(" · ", on.Take(2));
    }

    private string EffectsTileCaption()
    {
        KeysLayerParameters layer = CurrentLayer;
        List<string> off = [];
        if (!layer.IsCompressorOn)
        {
            off.Add(Text("Keys_TileCompressor"));
        }

        if (layer.ModulationEffect == KeysModulationEffect.Off)
        {
            off.Add(Text("Keys_TileModulation"));
        }

        if (!layer.IsDelayOn)
        {
            off.Add(Text("Keys_Delay"));
        }

        return off.Count == 0 ? string.Empty : string.Format(Culture, Text("Keys_TileOff"), string.Join(" · ", off));
    }

    private string DescribeRoom()
        => string.Format(Culture, Text("Keys_DescRoom"), Text("Keys_KeysRoomType_" + _effectiveSound.RoomType), Percent(_effectiveSound.RoomAmount), Percent(_effectiveSound.Volume));

    private string NoteDivisionText(double beats)
    {
        int index = Dsp.Effects.NoteDivisions.IndexOf(beats);
        return Dsp.Effects.NoteDivisions.All[index].Name.ForCulture(Culture);
    }
}
