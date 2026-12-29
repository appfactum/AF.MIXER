using System.Globalization;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Instruments.Materia;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Signalweg, Detailfeld und Modulationsleiste von AF Materia: neun Karten von Schlag bis Ausgang, elf Reiter und die
/// Modulation der Regler über die Matrix.
/// </summary>
public sealed partial class MateriaEditorViewModel : ISoundModulationHost
{
    private static readonly MateriaModSource[] MacroSources = [.. Enumerable.Range(0, MateriaParameters.MacroCount).Select(index => MateriaModSource.Macro1 + index)];

    private static readonly MateriaModSource[] PerformanceSources =
        [MateriaModSource.Velocity, MateriaModSource.KeyTrack, MateriaModSource.Aftertouch, MateriaModSource.ModWheel, MateriaModSource.PitchBend, MateriaModSource.Breath, MateriaModSource.Slide, MateriaModSource.RandomPerNote, MateriaModSource.EnergyA, MateriaModSource.EnergyB];

    private static readonly MateriaModSource[] PadSources = [MateriaModSource.PadX, MateriaModSource.PadY, MateriaModSource.PadZ];

    private int _highlightedSlot = -1;
    private List<ModulatorViewModel> _modulators = [];
    private readonly List<ModulationSourceChipViewModel> _sourceChips = [];
    private ModulationMatrixViewModel? _matrix;
    private MorphCornersTabViewModel? _morphTab;

    /// <summary>Die Module in der Reihenfolge des Signals; das gewählte zeigt das Detailfeld.</summary>
    public SignalPathViewModel SignalPath { get; private set; } = null!;

    /// <summary>Die Modulationsleiste mit ihren Reitern.</summary>
    public ModulationStripViewModel ModulationStrip { get; private set; } = null!;

    /// <summary>Hervorgehobener Platz der Matrix (nach „+ Modulation“ oder Klick auf eine Verbindung), sonst −1.</summary>
    public int HighlightedSlot => _highlightedSlot;

    ISoundModulationHost? ISoundEditor.ModulationHost => this;

    /// <inheritdoc />
    IReadOnlyList<ModulationLinkViewModel> ISoundModulationHost.LinksTo(IReadOnlyCollection<int> destinations)
        => Links(slot => destinations.Contains((int)slot.Destination));

    /// <inheritdoc />
    double ISoundModulationHost.AmountTo(int destination)
        => Math.Clamp(Layer.Matrix.Where(slot => slot.IsActive && (int)slot.Destination == destination).Sum(slot => slot.Amount), -1.0, 1.0);

    /// <inheritdoc />
    bool ISoundModulationHost.IsHighlighted(int destination)
    {
        if (ModulationStrip?.SelectedTab?.Id == "matrix")
        {
            return _highlightedSlot >= 0 && Layer.Matrix[_highlightedSlot].IsActive && (int)Layer.Matrix[_highlightedSlot].Destination == destination;
        }

        MateriaModSource[] sources = SelectedSources();
        return sources.Length > 0 && Layer.Matrix.Any(slot => slot.IsActive && (int)slot.Destination == destination && sources.Contains(slot.Source));
    }

    /// <inheritdoc />
    IReadOnlyList<MenuEntryViewModel> ISoundModulationHost.MenuFor(int destination)
    {
        List<MenuEntryViewModel> entries = [];
        MateriaModulationSlot[] matrix = Layer.Matrix;
        for (int index = 0; index < matrix.Length; index++)
        {
            MateriaModulationSlot slot = matrix[index];
            if (!slot.IsActive || (int)slot.Destination != destination)
            {
                continue;
            }

            int slotIndex = index;
            entries.Add(MenuEntryViewModel.Submenu(EnumName(slot.Source) + "  " + SignedPercent(slot.Amount),
            [
                MenuEntryViewModel.Item(Text("Wave_ModMore"), new RelayCommand(() => ScaleSlot(slotIndex, 1.25))),
                MenuEntryViewModel.Item(Text("Wave_ModLess"), new RelayCommand(() => ScaleSlot(slotIndex, 0.8))),
                MenuEntryViewModel.Item(Text("Wave_ModInvert"), new RelayCommand(() => ScaleSlot(slotIndex, -1.0))),
                MenuEntryViewModel.Item(Text("Wave_ModRemove"), new RelayCommand(() => RemoveSlot(slotIndex))),
            ]));
        }

        return entries;
    }

    /// <inheritdoc />
    void ISoundModulationHost.Assign(IModulationDragSource source, int destination)
    {
        MateriaModSource from = (MateriaModSource)ModulationDrop.SourceIdOf(source);

        // Achse aus dem Reiter „Pad-Ziele“: höchstens drei Ziele je Achse (so viele zeigt ihre Spalte).
        if (source is ModulationSourceChipViewModel { Axis: { } }
            && Layer.Matrix.Count(slot => slot.Source == from && slot.Destination != MateriaModDestination.None) >= 3
            && !Layer.Matrix.Any(slot => slot.Source == from && slot.Destination == (MateriaModDestination)destination))
        {
            _services?.ReportStatus(string.Format(CultureInfo.CurrentCulture, Text("Pad_AxisFull"), EnumName(from)));
            return;
        }

        AssignModulation(from, (MateriaModDestination)destination);
    }

    /// <inheritdoc />
    ModulationDropPlan? ISoundModulationHost.PlanAssign(IModulationDragSource source, int destination)
    {
        MateriaModSource from = (MateriaModSource)ModulationDrop.SourceIdOf(source);
        MateriaModDestination to = (MateriaModDestination)destination;
        return from == MateriaModSource.None || to == MateriaModDestination.None
            ? null
            : new ModulationDropPlan(Layer.Matrix.Any(slot => slot.Source == from && slot.Destination == to), AssignAmount);
    }

    /// <summary>Startstärke einer per Ziehen angelegten Verbindung.</summary>
    private const double AssignAmount = 0.5;

    /// <inheritdoc />
    void ISoundModulationHost.AddModulation(int destination)
    {
        int free = Array.FindIndex(Layer.Matrix, slot => slot.Source == MateriaModSource.None && slot.Destination == MateriaModDestination.None);
        if (free < 0)
        {
            _services?.ReportStatus(Text("Poly_MatrixFull"));
            return;
        }

        Change("matrix.add" + free.ToString(CultureInfo.InvariantCulture), layer =>
        {
            layer.Matrix[free].Destination = (MateriaModDestination)destination;
            layer.Matrix[free].Amount = 0.5;
        });
        ShowSlot(free);
    }

    /// <summary>Legt eine Quelle auf ein Ziel (ein Rückgängig-Schritt); vorhandene Verbindungen bleiben einmalig.</summary>
    internal void AssignModulation(MateriaModSource source, MateriaModDestination destination)
    {
        if (source == MateriaModSource.None || destination == MateriaModDestination.None
            || Layer.Matrix.Any(slot => slot.Source == source && slot.Destination == destination))
        {
            return;
        }

        int free = Array.FindIndex(Layer.Matrix, slot => slot.Source == MateriaModSource.None && slot.Destination == MateriaModDestination.None);
        if (free < 0)
        {
            _services?.ReportStatus(Text("Poly_MatrixFull"));
            return;
        }

        Change("matrix.assign", layer => layer.Matrix[free] = new MateriaModulationSlot { Source = source, Destination = destination, Amount = AssignAmount });
    }

    /// <summary>Zeigt einen Platz in der Matrix (Reiter „Matrix“, Platz hervorgehoben).</summary>
    internal void ShowSlot(int slotIndex)
    {
        _highlightedSlot = slotIndex;
        ModulationStrip.Select("matrix");
        RefreshModulationViews();
    }

    private void BuildModules()
    {
        MonoSectionViewModel Synth(string key) => SynthSections.First(section => section.LayoutKey == key);
        MonoSectionViewModel Modulation(string key) => ModulationSections.First(section => section.LayoutKey == key);
        static MonoControlViewModel Control(MonoSectionViewModel section, string labelKey) => section.AllControls.First(control => control.LabelKey == labelKey);
        SoundModuleViewModel Module(string id, string shortTitleKey, string sectionKey, string[] primary, Func<ModuleVisualData> visual, Func<string> describe,
            MateriaModDestination[] destinations, MateriaModSource dragSource = MateriaModSource.None)
        {
            MonoSectionViewModel section = Synth(sectionKey);
            return new SoundModuleViewModel(this, id, shortTitleKey, section, [.. primary.Select(label => label == MaterialSectionKey
                    ? Modulation(MaterialSectionKey).AllControls.ElementAt(id == "bodyA" ? 0 : 1)
                    : Control(section, label))], new ModuleVisualViewModel(visual), describe,
                [.. destinations.Select(destination => (int)destination)],
                dragSource == MateriaModSource.None ? null : SourceChip(dragSource), module => SignalPath.Select(module));
        }

        SignalPath = new SignalPathViewModel(
        [
            Module("strike", "Materia_ModuleStrike", "Materia_Strike", ["Materia_Hardness", "Materia_Noise"], () => MateriaModuleVisuals.Strike(Layer.Strike), () => Text("Materia_DescStrike"),
                [MateriaModDestination.StrikeLevel, MateriaModDestination.Hardness, MateriaModDestination.StrikeNoise]),
            Module("friction", "Materia_ModuleFriction", "Materia_Friction", ["Materia_Level", "Materia_Pressure"], () => MateriaModuleVisuals.Friction(Layer.Friction), () => Text("Materia_DescFriction"),
                [MateriaModDestination.FrictionLevel, MateriaModDestination.FrictionPressure, MateriaModDestination.FrictionSpeed], MateriaModSource.FrictionEnvelope),
            Module("bodyA", "Materia_ModuleBodyA", "Materia_BodyA", ["Materia_Material", "Materia_Decay"], () => MateriaModuleVisuals.Body(Layer.Bodies[0]), () => string.Empty,
                [MateriaModDestination.MaterialA, MateriaModDestination.DecayA, MateriaModDestination.PitchA, MateriaModDestination.DetuneA, MateriaModDestination.PositionA, MateriaModDestination.DampingA, MateriaModDestination.PickupA, MateriaModDestination.Pitch],
                MateriaModSource.EnergyA),
            Module("link", "Materia_ModuleCoupling", "Materia_Coupling", ["Materia_Amount", "Materia_Balance"], () => MateriaModuleVisuals.Coupling(Amplitudes), describeCoupling,
                [MateriaModDestination.Coupling, MateriaModDestination.Balance, MateriaModDestination.Contact, MateriaModDestination.Sympathetic]),
            Module("bodyB", "Materia_ModuleBodyB", "Materia_BodyB", ["Materia_Material", "Materia_Decay"], () => MateriaModuleVisuals.Body(Layer.Bodies[1]), () => string.Empty,
                [MateriaModDestination.MaterialB, MateriaModDestination.DecayB, MateriaModDestination.PitchB, MateriaModDestination.DetuneB, MateriaModDestination.PositionB, MateriaModDestination.DampingB, MateriaModDestination.PickupB, MateriaModDestination.Pitch],
                MateriaModSource.EnergyB),
            Module("filter", "Poly_ModuleFilter", "Mono_Filter", ["Mono_Cutoff", "Mono_Resonance"], () => MateriaModuleVisuals.Filter(Layer), () => Text("Materia_DescFilter"),
                [MateriaModDestination.Cutoff, MateriaModDestination.Resonance, MateriaModDestination.FilterDrive]),
            Module("amplifier", "Materia_ModuleAmplifier", "Mono_AmplitudeEnvelope", ["Mono_Attack", "Mono_Release"], () => PolyModuleVisuals.Envelope(Layer.AmplitudeEnvelope),
                () => Text("Materia_DescAmplifier"), [], MateriaModSource.AmplitudeEnvelope),
            Module("voices", "Poly_ModuleVoices", "Poly_Voices", ["Materia_Unison", "Mono_GlideTime"], () => MateriaModuleVisuals.Voices(Layer), describeVoices,
                [MateriaModDestination.Pan]),
            Module("output", "Poly_ModuleOutput", "Mono_Output", ["Mono_Volume", "Materia_Width"], () => MateriaModuleVisuals.Output(Layer, Amplitudes), () => Text("Poly_DescOutput"),
                [MateriaModDestination.Amplitude]),
        ]);
        SignalPath.Select("bodyA");
        ModulatorViewModel Modulator(MateriaModSource source, string sectionKey, Func<ModuleVisualData> visual, IBarEditor? bars = null)
            => new((int)source, EnumName(source), TargetsOf(source), Modulation(sectionKey), new ModuleVisualViewModel(visual), () => LinksFrom(source)) { BarEditor = bars };
        _modulators =
        [
            Modulator(MateriaModSource.Envelope1, "Materia_Envelope1", () => PolyModuleVisuals.Envelope(Layer.ModulationEnvelopes[0])),
            Modulator(MateriaModSource.Envelope2, "Materia_Envelope2", () => PolyModuleVisuals.Envelope(Layer.ModulationEnvelopes[1])),
            Modulator(MateriaModSource.Lfo1, "Wave_Lfo1", () => PolyModuleVisuals.Lfo(Layer.Lfos[0])),
            Modulator(MateriaModSource.Lfo2, "Wave_Lfo2", () => PolyModuleVisuals.Lfo(Layer.Lfos[1])),
            Modulator(MateriaModSource.Lfo3, "Wave_Lfo3", () => PolyModuleVisuals.Lfo(Layer.Lfos[2])),
            Modulator(MateriaModSource.Steps, "Wave_StepModulator", () => WaveModuleVisuals.Steps(Layer.Steps), StepEditor),
        ];
        ModulationGroupViewModel macros = new([Modulation("Poly_Macros")], [.. MacroSources.Select(SourceChip)], "Poly_DragSourceHint", Text);
        ModulationGroupViewModel performance = new([Modulation("Poly_VibratoSection"), Modulation("Wave_Mpe")], [.. PerformanceSources.Select(SourceChip)], "Poly_DragSourceHint", Text);
        _matrix = new ModulationMatrixViewModel([.. Slots], () => Layer.Matrix.Count(slot => slot.IsActive), Text);
        PadModulationTabViewModel pad = new([.. PadAxisGroups.Select(group => group with { Source = PadAxisChip(Enum.Parse<PadAxis>(group.AxisName)) })],
            Modulation("Mono_PadSettings"), Pad);
        PadModeTabViewModel padMode = new(pad.Settings, pad.Pad);
        _morphTab = new MorphCornersTabViewModel([.. Corners], () => _sound.PadMode == PadMode.Morph, () => ChangeWhole("pad.mode", sound => sound.PadMode = PadMode.Morph), Text)
        {
            Access = MorphAccess,
        };
        ModulationStrip = new ModulationStripViewModel(
        [
            Tab("envelope1", "Materia_TabEnvelope1", _modulators[0], () => IsUsed(MateriaModSource.Envelope1) || (Layer.Filter.IsEnabled && Layer.Filter.EnvelopeOctaves != 0.0), _modulators[0].Refresh),
            Tab("envelope2", "Materia_TabEnvelope2", _modulators[1], () => IsUsed(MateriaModSource.Envelope2), _modulators[1].Refresh),
            Tab("lfo1", "Wave_Lfo1", _modulators[2], () => IsUsed(MateriaModSource.Lfo1), _modulators[2].Refresh),
            Tab("lfo2", "Wave_Lfo2", _modulators[3], () => IsUsed(MateriaModSource.Lfo2), _modulators[3].Refresh),
            Tab("lfo3", "Wave_Lfo3", _modulators[4], () => IsUsed(MateriaModSource.Lfo3), _modulators[4].Refresh),
            Tab("steps", "Wave_TabSteps", _modulators[5], () => IsUsed(MateriaModSource.Steps), _modulators[5].Refresh),
            Tab("macros", "Poly_TabMacros", macros, () => MacroSources.Any(IsUsed), macros.Refresh),
            Tab("performance", "Poly_TabPerformance", performance, () => PerformanceSources.Any(IsUsed) || Layer.ModWheelVibrato > 0.0 || _sound.IsMpeEnabled, performance.Refresh),
            Tab("matrix", "Poly_TabMatrix", _matrix, () => Layer.Matrix.Any(slot => slot.IsActive), _matrix.Refresh),
            Tab("pad", "Poly_TabPad", pad, () => PadSources.Any(source => _sound.Matrix.Any(slot => slot.IsActive && slot.Source == source))),
            Tab("padmode", "PadMode_Tab", padMode, () => padMode.Pad.IsPhysics),
            Tab("morph", "Poly_TabMorph", _morphTab, () => _sound.MorphCorners.Any(corner => corner is not null), _morphTab.Refresh),
        ]);
        ModulationStrip.Select("lfo1");
        ModulationStrip.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ModulationStripViewModel.SelectedTab))
            {
                RefreshModulationViews();
            }
        };
    }

    private ModulationTabViewModel Tab(string id, string titleKey, object content, Func<bool> isUsed, Action? refresh = null)
        => new(this, id, titleKey, content, isUsed, tab => ModulationStrip.Select(tab), refresh);

    private string TargetsOf(MateriaModSource source) => string.Format(CultureInfo.CurrentCulture, Text("Poly_TargetsOf"), EnumName(source));

    private ModulationSourceChipViewModel SourceChip(MateriaModSource source)
    {
        ModulationSourceChipViewModel chip = new((int)source, EnumName(source), () => IsUsed(source));
        _sourceChips.Add(chip);
        return chip;
    }

    // Achse als Quelle über ihrer Spalte im Reiter „Pad-Ziele“ (blau): Ablegen legt einen Matrix-Platz mit dieser Achse an.
    private ModulationSourceChipViewModel PadAxisChip(PadAxis axis)
    {
        MateriaModSource source = PadSources[(int)axis];
        ModulationSourceChipViewModel chip = new((int)source, EnumName(source), () => IsUsed(source), "Brush.Track.Blue") { Axis = axis };
        _sourceChips.Add(chip);
        return chip;
    }

    private bool IsUsed(MateriaModSource source) => Layer.Matrix.Any(slot => slot.IsActive && slot.Source == source);

    private List<ModulationLinkViewModel> LinksFrom(MateriaModSource source) => Links(slot => slot.Source == source);

    private List<ModulationLinkViewModel> Links(Func<MateriaModulationSlot, bool> predicate)
    {
        List<ModulationLinkViewModel> links = [];
        MateriaModulationSlot[] matrix = Layer.Matrix;
        for (int index = 0; index < matrix.Length; index++)
        {
            MateriaModulationSlot slot = matrix[index];
            if (!slot.IsActive || !predicate(slot))
            {
                continue;
            }

            int slotIndex = index;
            links.Add(new ModulationLinkViewModel(slotIndex, EnumName(slot.Source), EnumName(slot.Destination),
                slot.Via == MateriaModSource.None ? string.Empty : "× " + EnumName(slot.Via), slot.Amount, SignedPercent(slot.Amount),
                PadSources.Contains(slot.Source), () => ShowSlot(slotIndex), () => RemoveSlot(slotIndex)));
        }

        return links;
    }

    // Quellen des gewählten Reiters (für die Hervorhebung der Regler).
    private MateriaModSource[] SelectedSources() => ModulationStrip?.SelectedTab?.Id switch
    {
        "envelope1" => [MateriaModSource.Envelope1],
        "envelope2" => [MateriaModSource.Envelope2],
        "lfo1" => [MateriaModSource.Lfo1],
        "lfo2" => [MateriaModSource.Lfo2],
        "lfo3" => [MateriaModSource.Lfo3],
        "steps" => [MateriaModSource.Steps],
        "macros" => MacroSources,
        "performance" => PerformanceSources,
        "pad" => PadSources,
        _ => [],
    };

    private void ScaleSlot(int slotIndex, double factor)
        => Change("matrix.scale" + slotIndex.ToString(CultureInfo.InvariantCulture), layer => layer.Matrix[slotIndex].Amount = Math.Clamp(layer.Matrix[slotIndex].Amount * factor, -1.0, 1.0));

    private void RemoveSlot(int slotIndex)
    {
        if (_highlightedSlot == slotIndex)
        {
            _highlightedSlot = -1;
        }

        Change("matrix.remove" + slotIndex.ToString(CultureInfo.InvariantCulture), layer => layer.Matrix[slotIndex] = new MateriaModulationSlot());
    }

    // Leiste, Bilder und Reiter neu lesen (nach jeder Änderung; Kästen und Plätze frischt RefreshAll selbst auf).
    private void RefreshModuleSummaries()
    {
        SignalPath?.Refresh();
        ModulationStrip?.Refresh();
        foreach (ModulationSourceChipViewModel chip in _sourceChips)
        {
            chip.Refresh();
        }
    }

    // Dazu Plätze und modulierbare Regler (Hervorhebung beim Reiterwechsel, gewählter Platz).
    private void RefreshModulationViews()
    {
        RefreshModuleSummaries();
        foreach (MateriaSlotViewModel slot in Slots)
        {
            slot.Refresh();
        }

        foreach (MonoSectionViewModel section in SynthSections.Concat(ModulationSections))
        {
            foreach (MonoKnobViewModel knob in section.AllControls.SelectMany(Flatten).OfType<MonoKnobViewModel>().Where(knob => knob.IsModulatable))
            {
                knob.Refresh();
            }
        }
    }

    private static IEnumerable<MonoControlViewModel> Flatten(MonoControlViewModel control)
        => control is MonoSharedSlotViewModel shared ? [shared.Primary, shared.Alternative] : [control];

    private string describeCoupling() => Text(Layer.Bodies[1].IsEnabled ? "Materia_Desc" + Layer.Coupling : "Materia_DescCouplingOff");

    private string describeVoices() => string.Format(Culture, Text("Saw_DescVoices"), _sound.VoiceCount, Text("Wave_PolyphonicPlayMode_" + _sound.PlayMode));
}
