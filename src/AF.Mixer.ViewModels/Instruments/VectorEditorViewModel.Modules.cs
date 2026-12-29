using System.Globalization;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Instruments.Vectors;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Signalweg, Detailfeld und Modulationsleiste von AF Vector: neun Karten von Quelle bis Ausgang, elf Reiter und die
/// Modulation der Regler über die Matrix.
/// </summary>
public sealed partial class VectorEditorViewModel : ISoundModulationHost
{
    private static readonly VectorModSource[] MacroSources = [.. Enumerable.Range(0, VectorParameters.MacroCount).Select(index => VectorModSource.Macro1 + index)];

    private static readonly VectorModSource[] PerformanceSources =
        [VectorModSource.Velocity, VectorModSource.KeyTrack, VectorModSource.Aftertouch, VectorModSource.ModWheel, VectorModSource.PitchBend, VectorModSource.Breath, VectorModSource.Slide, VectorModSource.RandomPerNote, VectorModSource.PlaceX, VectorModSource.PlaceY, .. Enumerable.Range(0, VectorParameters.SourceCount).Select(index => VectorModSource.Near1 + index)];

    private static readonly VectorModSource[] PadSources = [VectorModSource.PadX, VectorModSource.PadY, VectorModSource.PadZ];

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

        VectorModSource[] sources = SelectedSources();
        return sources.Length > 0 && Layer.Matrix.Any(slot => slot.IsActive && (int)slot.Destination == destination && sources.Contains(slot.Source));
    }

    /// <inheritdoc />
    IReadOnlyList<MenuEntryViewModel> ISoundModulationHost.MenuFor(int destination)
    {
        List<MenuEntryViewModel> entries = [];
        VectorModulationSlot[] matrix = Layer.Matrix;
        for (int index = 0; index < matrix.Length; index++)
        {
            VectorModulationSlot slot = matrix[index];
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
        VectorModSource from = (VectorModSource)ModulationDrop.SourceIdOf(source);

        // Achse aus dem Reiter „Pad-Ziele“: höchstens drei Ziele je Achse (so viele zeigt ihre Spalte).
        if (source is ModulationSourceChipViewModel { Axis: { } }
            && Layer.Matrix.Count(slot => slot.Source == from && slot.Destination != VectorModDestination.None) >= 3
            && !Layer.Matrix.Any(slot => slot.Source == from && slot.Destination == (VectorModDestination)destination))
        {
            _services?.ReportStatus(string.Format(CultureInfo.CurrentCulture, Text("Pad_AxisFull"), EnumName(from)));
            return;
        }

        AssignModulation(from, (VectorModDestination)destination);
    }

    /// <inheritdoc />
    ModulationDropPlan? ISoundModulationHost.PlanAssign(IModulationDragSource source, int destination)
    {
        VectorModSource from = (VectorModSource)ModulationDrop.SourceIdOf(source);
        VectorModDestination to = (VectorModDestination)destination;
        return from == VectorModSource.None || to == VectorModDestination.None
            ? null
            : new ModulationDropPlan(Layer.Matrix.Any(slot => slot.Source == from && slot.Destination == to), AssignAmount);
    }

    /// <summary>Startstärke einer per Ziehen angelegten Verbindung.</summary>
    private const double AssignAmount = 0.5;

    /// <inheritdoc />
    void ISoundModulationHost.AddModulation(int destination)
    {
        int free = Array.FindIndex(Layer.Matrix, slot => slot.Source == VectorModSource.None && slot.Destination == VectorModDestination.None);
        if (free < 0)
        {
            _services?.ReportStatus(Text("Poly_MatrixFull"));
            return;
        }

        Change("matrix.add" + free.ToString(CultureInfo.InvariantCulture), layer =>
        {
            layer.Matrix[free].Destination = (VectorModDestination)destination;
            layer.Matrix[free].Amount = 0.5;
        });
        ShowSlot(free);
    }

    /// <summary>Legt eine Quelle auf ein Ziel (ein Rückgängig-Schritt); vorhandene Verbindungen bleiben einmalig.</summary>
    internal void AssignModulation(VectorModSource source, VectorModDestination destination)
    {
        if (source == VectorModSource.None || destination == VectorModDestination.None
            || Layer.Matrix.Any(slot => slot.Source == source && slot.Destination == destination))
        {
            return;
        }

        int free = Array.FindIndex(Layer.Matrix, slot => slot.Source == VectorModSource.None && slot.Destination == VectorModDestination.None);
        if (free < 0)
        {
            _services?.ReportStatus(Text("Poly_MatrixFull"));
            return;
        }

        Change("matrix.assign", layer => layer.Matrix[free] = new VectorModulationSlot { Source = source, Destination = destination, Amount = AssignAmount });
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
            VectorModDestination[] destinations, VectorModSource dragSource = VectorModSource.None)
        {
            MonoSectionViewModel section = Synth(sectionKey);
            return new SoundModuleViewModel(this, id, shortTitleKey, section, [.. primary.Select(label => Control(section, label))], new ModuleVisualViewModel(visual), describe,
                [.. destinations.Select(destination => (int)destination)],
                dragSource == VectorModSource.None ? null : SourceChip(dragSource), module => SignalPath.Select(module));
        }

        SignalPath = new SignalPathViewModel(
        [
            Module("source", "Vector_ModuleSource", "Vector_Source", ["Vector_Position", "Vector_Level"], () => VectorModuleVisuals.Source(Layer.Sources[_selectedSource]), describeSource,
                [VectorModDestination.WavePosition, .. Enumerable.Range(0, VectorParameters.SourceCount).SelectMany(index => (VectorModDestination[])[VectorModDestination.Wave1 + index, VectorModDestination.Level1 + index]), VectorModDestination.Space, VectorModDestination.Pitch]),
            Module("sequence", "Vector_ModuleSequence", "Vector_Sequence", ["Vector_StepCount", "Vector_Crossfade"], () => VectorModuleVisuals.Sequence(Layer.Sources[_selectedSource].Sequence), describeSequence, []),
            Module("map", "Vector_ModuleMap", "Vector_Map", ["Vector_Sharpness", "Vector_Depth"], () => VectorModuleVisuals.Map(Layer, _selectedSource), () => Text("Vector_DescMap"),
                [VectorModDestination.PlaceX, VectorModDestination.PlaceY, VectorModDestination.Sharpness, VectorModDestination.Depth], VectorModSource.PlaceX),
            Module("path", "Vector_ModulePath", "Vector_Path", ["Vector_Smoothness", "Vector_Spread"], () => VectorModuleVisuals.Path(Layer.Path), () => string.Empty, [VectorModDestination.PathSpeed]),
            Module("orbit", "Vector_ModuleOrbit", "Vector_Orbit", ["Vector_OrbitSize", "Vector_OrbitRate"], () => VectorModuleVisuals.Orbit(Layer.Orbit), () => Text("Vector_DescOrbit"),
                [VectorModDestination.OrbitSize, VectorModDestination.OrbitSpeed]),
            Module("filter", "Poly_ModuleFilter", "Mono_Filter", ["Mono_Cutoff", "Mono_Resonance"], () => VectorModuleVisuals.Filter(Layer.Filter), () => Text("Vector_DescFilter"),
                [VectorModDestination.Cutoff, VectorModDestination.Resonance, VectorModDestination.FilterDrive]),
            Module("amplifier", "Vector_ModuleAmplifier", "Mono_AmplitudeEnvelope", ["Mono_Attack", "Mono_Release"], () => PolyModuleVisuals.Envelope(Layer.AmplitudeEnvelope),
                () => Text("Vector_DescAmplifier"), [], VectorModSource.AmplitudeEnvelope),
            Module("voices", "Poly_ModuleVoices", "Poly_Voices", ["Vector_Unison", "Mono_GlideTime"], () => VectorModuleVisuals.Voices(Layer), describeVoices,
                [VectorModDestination.Pan]),
            Module("output", "Poly_ModuleOutput", "Mono_Output", ["Mono_Volume", "Vector_Width"], () => VectorModuleVisuals.Output(Layer), () => Text("Poly_DescOutput"),
                [VectorModDestination.Amplitude]),
        ]);
        bindSourceKnobs();
        SignalPath.Select("source");
        SignalPath.PropertyChanged += (_, _) => OnPropertyChanged(nameof(StageView));
        ModulatorViewModel Modulator(VectorModSource source, string sectionKey, Func<ModuleVisualData> visual, IBarEditor? bars = null)
            => new((int)source, EnumName(source), TargetsOf(source), Modulation(sectionKey), new ModuleVisualViewModel(visual), () => LinksFrom(source)) { BarEditor = bars };
        _modulators =
        [
            Modulator(VectorModSource.Envelope1, "Vector_Envelope1", () => PolyModuleVisuals.Envelope(Layer.ModulationEnvelopes[0])),
            Modulator(VectorModSource.Envelope2, "Vector_Envelope2", () => PolyModuleVisuals.Envelope(Layer.ModulationEnvelopes[1])),
            Modulator(VectorModSource.Lfo1, "Wave_Lfo1", () => PolyModuleVisuals.Lfo(Layer.Lfos[0])),
            Modulator(VectorModSource.Lfo2, "Wave_Lfo2", () => PolyModuleVisuals.Lfo(Layer.Lfos[1])),
            Modulator(VectorModSource.Lfo3, "Wave_Lfo3", () => PolyModuleVisuals.Lfo(Layer.Lfos[2])),
            Modulator(VectorModSource.Steps, "Wave_StepModulator", () => WaveModuleVisuals.Steps(Layer.Steps), StepEditor),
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
            Tab("envelope1", "Vector_TabEnvelope1", _modulators[0], () => IsUsed(VectorModSource.Envelope1) || (Layer.Filter.IsEnabled && Layer.Filter.EnvelopeOctaves != 0.0), _modulators[0].Refresh),
            Tab("envelope2", "Vector_TabEnvelope2", _modulators[1], () => IsUsed(VectorModSource.Envelope2), _modulators[1].Refresh),
            Tab("lfo1", "Wave_Lfo1", _modulators[2], () => IsUsed(VectorModSource.Lfo1), _modulators[2].Refresh),
            Tab("lfo2", "Wave_Lfo2", _modulators[3], () => IsUsed(VectorModSource.Lfo2), _modulators[3].Refresh),
            Tab("lfo3", "Wave_Lfo3", _modulators[4], () => IsUsed(VectorModSource.Lfo3), _modulators[4].Refresh),
            Tab("steps", "Wave_TabSteps", _modulators[5], () => IsUsed(VectorModSource.Steps), _modulators[5].Refresh),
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

    private string TargetsOf(VectorModSource source) => string.Format(CultureInfo.CurrentCulture, Text("Poly_TargetsOf"), EnumName(source));

    private ModulationSourceChipViewModel SourceChip(VectorModSource source)
    {
        ModulationSourceChipViewModel chip = new((int)source, EnumName(source), () => IsUsed(source));
        _sourceChips.Add(chip);
        return chip;
    }

    // Achse als Quelle über ihrer Spalte im Reiter „Pad-Ziele“ (blau): Ablegen legt einen Matrix-Platz mit dieser Achse an.
    private ModulationSourceChipViewModel PadAxisChip(PadAxis axis)
    {
        VectorModSource source = PadSources[(int)axis];
        ModulationSourceChipViewModel chip = new((int)source, EnumName(source), () => IsUsed(source), "Brush.Track.Blue") { Axis = axis };
        _sourceChips.Add(chip);
        return chip;
    }

    private bool IsUsed(VectorModSource source) => Layer.Matrix.Any(slot => slot.IsActive && slot.Source == source);

    private List<ModulationLinkViewModel> LinksFrom(VectorModSource source) => Links(slot => slot.Source == source);

    private List<ModulationLinkViewModel> Links(Func<VectorModulationSlot, bool> predicate)
    {
        List<ModulationLinkViewModel> links = [];
        VectorModulationSlot[] matrix = Layer.Matrix;
        for (int index = 0; index < matrix.Length; index++)
        {
            VectorModulationSlot slot = matrix[index];
            if (!slot.IsActive || !predicate(slot))
            {
                continue;
            }

            int slotIndex = index;
            links.Add(new ModulationLinkViewModel(slotIndex, EnumName(slot.Source), EnumName(slot.Destination),
                slot.Via == VectorModSource.None ? string.Empty : "× " + EnumName(slot.Via), slot.Amount, SignedPercent(slot.Amount),
                PadSources.Contains(slot.Source), () => ShowSlot(slotIndex), () => RemoveSlot(slotIndex)));
        }

        return links;
    }

    // Quellen des gewählten Reiters (für die Hervorhebung der Regler).
    private VectorModSource[] SelectedSources() => ModulationStrip?.SelectedTab?.Id switch
    {
        "envelope1" => [VectorModSource.Envelope1],
        "envelope2" => [VectorModSource.Envelope2],
        "lfo1" => [VectorModSource.Lfo1],
        "lfo2" => [VectorModSource.Lfo2],
        "lfo3" => [VectorModSource.Lfo3],
        "steps" => [VectorModSource.Steps],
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

        Change("matrix.remove" + slotIndex.ToString(CultureInfo.InvariantCulture), layer => layer.Matrix[slotIndex] = new VectorModulationSlot());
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
        foreach (VectorSlotViewModel slot in Slots)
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

    private string describeVoices() => string.Format(Culture, Text("Saw_DescVoices"), _sound.VoiceCount, Text("Wave_PolyphonicPlayMode_" + _sound.PlayMode));
}
