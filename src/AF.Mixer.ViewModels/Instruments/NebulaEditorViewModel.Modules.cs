using System.Globalization;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Instruments.Nebula;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Signalweg, Detailfeld und Modulationsleiste von AF Nebula: neun Karten von Aufnahme bis Ausgang, elf Reiter und die
/// Modulation der Regler über die Matrix.
/// </summary>
public sealed partial class NebulaEditorViewModel : ISoundModulationHost
{
    private static readonly NebulaModSource[] MacroSources = [.. Enumerable.Range(0, NebulaParameters.MacroCount).Select(index => NebulaModSource.Macro1 + index)];

    private static readonly NebulaModSource[] PerformanceSources =
        [NebulaModSource.Velocity, NebulaModSource.KeyTrack, NebulaModSource.Aftertouch, NebulaModSource.ModWheel, NebulaModSource.PitchBend, NebulaModSource.Breath, NebulaModSource.Slide, NebulaModSource.RandomPerNote, NebulaModSource.Place, NebulaModSource.LiveLevel];

    private static readonly NebulaModSource[] PadSources = [NebulaModSource.PadX, NebulaModSource.PadY, NebulaModSource.PadZ];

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

        NebulaModSource[] sources = SelectedSources();
        return sources.Length > 0 && Layer.Matrix.Any(slot => slot.IsActive && (int)slot.Destination == destination && sources.Contains(slot.Source));
    }

    /// <inheritdoc />
    IReadOnlyList<MenuEntryViewModel> ISoundModulationHost.MenuFor(int destination)
    {
        List<MenuEntryViewModel> entries = [];
        NebulaModulationSlot[] matrix = Layer.Matrix;
        for (int index = 0; index < matrix.Length; index++)
        {
            NebulaModulationSlot slot = matrix[index];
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
        NebulaModSource from = (NebulaModSource)ModulationDrop.SourceIdOf(source);

        // Achse aus dem Reiter „Pad-Ziele“: höchstens drei Ziele je Achse (so viele zeigt ihre Spalte).
        if (source is ModulationSourceChipViewModel { Axis: { } }
            && Layer.Matrix.Count(slot => slot.Source == from && slot.Destination != NebulaModDestination.None) >= 3
            && !Layer.Matrix.Any(slot => slot.Source == from && slot.Destination == (NebulaModDestination)destination))
        {
            _services?.ReportStatus(string.Format(CultureInfo.CurrentCulture, Text("Pad_AxisFull"), EnumName(from)));
            return;
        }

        AssignModulation(from, (NebulaModDestination)destination);
    }

    /// <inheritdoc />
    ModulationDropPlan? ISoundModulationHost.PlanAssign(IModulationDragSource source, int destination)
    {
        NebulaModSource from = (NebulaModSource)ModulationDrop.SourceIdOf(source);
        NebulaModDestination to = (NebulaModDestination)destination;
        return from == NebulaModSource.None || to == NebulaModDestination.None
            ? null
            : new ModulationDropPlan(Layer.Matrix.Any(slot => slot.Source == from && slot.Destination == to), AssignAmount);
    }

    /// <summary>Startstärke einer per Ziehen angelegten Verbindung.</summary>
    private const double AssignAmount = 0.5;

    /// <inheritdoc />
    void ISoundModulationHost.AddModulation(int destination)
    {
        int free = Array.FindIndex(Layer.Matrix, slot => slot.Source == NebulaModSource.None && slot.Destination == NebulaModDestination.None);
        if (free < 0)
        {
            _services?.ReportStatus(Text("Poly_MatrixFull"));
            return;
        }

        Change("matrix.add" + free.ToString(CultureInfo.InvariantCulture), layer =>
        {
            layer.Matrix[free].Destination = (NebulaModDestination)destination;
            layer.Matrix[free].Amount = 0.5;
        });
        ShowSlot(free);
    }

    /// <summary>Legt eine Quelle auf ein Ziel (ein Rückgängig-Schritt); vorhandene Verbindungen bleiben einmalig.</summary>
    internal void AssignModulation(NebulaModSource source, NebulaModDestination destination)
    {
        if (source == NebulaModSource.None || destination == NebulaModDestination.None
            || Layer.Matrix.Any(slot => slot.Source == source && slot.Destination == destination))
        {
            return;
        }

        int free = Array.FindIndex(Layer.Matrix, slot => slot.Source == NebulaModSource.None && slot.Destination == NebulaModDestination.None);
        if (free < 0)
        {
            _services?.ReportStatus(Text("Poly_MatrixFull"));
            return;
        }

        Change("matrix.assign", layer => layer.Matrix[free] = new NebulaModulationSlot { Source = source, Destination = destination, Amount = AssignAmount });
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
            NebulaModDestination[] destinations, NebulaModSource dragSource = NebulaModSource.None)
        {
            MonoSectionViewModel section = Synth(sectionKey);
            return new SoundModuleViewModel(this, id, shortTitleKey, section, [.. primary.Select(label => Control(section, label))], new ModuleVisualViewModel(visual), describe,
                [.. destinations.Select(destination => (int)destination)],
                dragSource == NebulaModSource.None ? null : SourceChip(dragSource), module => SignalPath.Select(module));
        }

        SignalPath = new SignalPathViewModel(
        [
            Module("recording", "Nebula_ModuleRecording", "Nebula_Recording", ["Nebula_Level", "Nebula_Begin"], () => NebulaModuleVisuals.Recording(selectedRecording(), selected(Layer)), describeRecording,
                [.. Enumerable.Range(0, NebulaParameters.CloudCount).Select(index => NebulaModDestination.Level1 + index)]),
            Module("place", "Nebula_ModulePlace", "Nebula_Place", ["Nebula_Position", "Nebula_Scan"], () => NebulaModuleVisuals.Place(selectedRecording(), selected(Layer)), () => Text("Nebula_DescPlace"),
                [NebulaModDestination.Position, .. Enumerable.Range(0, NebulaParameters.CloudCount).Select(index => NebulaModDestination.Position1 + index), NebulaModDestination.Scan, NebulaModDestination.Spray, NebulaModDestination.Texture], NebulaModSource.Place),
            Module("grains", "Nebula_ModuleGrains", "Nebula_Grains", ["Nebula_Size", "Nebula_Density"], () => NebulaModuleVisuals.Grains(selected(Layer)), () => Text("Nebula_Desc" + selected(_sound).Flow),
                [NebulaModDestination.GrainSize, NebulaModDestination.Density, .. Enumerable.Range(0, NebulaParameters.CloudCount).SelectMany(index => (NebulaModDestination[])[NebulaModDestination.Size1 + index, NebulaModDestination.Density1 + index]), NebulaModDestination.Softness, NebulaModDestination.Tilt]),
            Module("tuning", "Nebula_ModuleTuning", "Nebula_Tuning", ["Nebula_Core", "Nebula_Formant"], () => NebulaModuleVisuals.Tuning(selectedRecording(), selected(Layer)), describeTuning,
                [NebulaModDestination.Pitch, NebulaModDestination.Formant, NebulaModDestination.Core]),
            Module("scatter", "Nebula_ModuleScatter", "Nebula_Scattering", ["Nebula_IntervalChance", "Nebula_Spread"], () => NebulaModuleVisuals.Scatter(selected(Layer)), () => Text("Nebula_DescScatter"),
                [NebulaModDestination.Interval, NebulaModDestination.Detune, NebulaModDestination.Reverse, NebulaModDestination.Spread]),
            Module("filter", "Poly_ModuleFilter", "Mono_Filter", ["Mono_Cutoff", "Mono_Resonance"], () => NebulaModuleVisuals.Filter(Layer), () => Text("Nebula_DescFilter"),
                [NebulaModDestination.Cutoff, NebulaModDestination.Resonance, NebulaModDestination.FilterDrive]),
            Module("amplifier", "Nebula_ModuleAmplifier", "Mono_AmplitudeEnvelope", ["Mono_Attack", "Mono_Release"], () => PolyModuleVisuals.Envelope(Layer.AmplitudeEnvelope),
                () => Text("Nebula_DescAmplifier"), [], NebulaModSource.AmplitudeEnvelope),
            Module("voices", "Poly_ModuleVoices", "Poly_Voices", ["Nebula_Unison", "Mono_GlideTime"], () => NebulaModuleVisuals.Voices(Layer), describeVoices,
                [NebulaModDestination.Pan]),
            Module("output", "Poly_ModuleOutput", "Mono_Output", ["Mono_Volume", "Nebula_Width"], () => NebulaModuleVisuals.Output(Layer), () => Text("Poly_DescOutput"),
                [NebulaModDestination.Amplitude]),
        ]);
        bindCloudKnobs();
        SignalPath.Select("recording");
        SignalPath.PropertyChanged += (_, _) => OnPropertyChanged(nameof(StageView));
        ModulatorViewModel Modulator(NebulaModSource source, string sectionKey, Func<ModuleVisualData> visual, IBarEditor? bars = null)
            => new((int)source, EnumName(source), TargetsOf(source), Modulation(sectionKey), new ModuleVisualViewModel(visual), () => LinksFrom(source)) { BarEditor = bars };
        _modulators =
        [
            Modulator(NebulaModSource.Envelope1, "Nebula_Envelope1", () => PolyModuleVisuals.Envelope(Layer.ModulationEnvelopes[0])),
            Modulator(NebulaModSource.Envelope2, "Nebula_Envelope2", () => PolyModuleVisuals.Envelope(Layer.ModulationEnvelopes[1])),
            Modulator(NebulaModSource.Lfo1, "Wave_Lfo1", () => PolyModuleVisuals.Lfo(Layer.Lfos[0])),
            Modulator(NebulaModSource.Lfo2, "Wave_Lfo2", () => PolyModuleVisuals.Lfo(Layer.Lfos[1])),
            Modulator(NebulaModSource.Lfo3, "Wave_Lfo3", () => PolyModuleVisuals.Lfo(Layer.Lfos[2])),
            Modulator(NebulaModSource.Steps, "Wave_StepModulator", () => WaveModuleVisuals.Steps(Layer.Steps), StepEditor),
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
            Tab("envelope1", "Nebula_TabEnvelope1", _modulators[0], () => IsUsed(NebulaModSource.Envelope1) || (Layer.Filter.IsEnabled && Layer.Filter.EnvelopeOctaves != 0.0), _modulators[0].Refresh),
            Tab("envelope2", "Nebula_TabEnvelope2", _modulators[1], () => IsUsed(NebulaModSource.Envelope2), _modulators[1].Refresh),
            Tab("lfo1", "Wave_Lfo1", _modulators[2], () => IsUsed(NebulaModSource.Lfo1), _modulators[2].Refresh),
            Tab("lfo2", "Wave_Lfo2", _modulators[3], () => IsUsed(NebulaModSource.Lfo2), _modulators[3].Refresh),
            Tab("lfo3", "Wave_Lfo3", _modulators[4], () => IsUsed(NebulaModSource.Lfo3), _modulators[4].Refresh),
            Tab("steps", "Wave_TabSteps", _modulators[5], () => IsUsed(NebulaModSource.Steps), _modulators[5].Refresh),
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

    private string TargetsOf(NebulaModSource source) => string.Format(CultureInfo.CurrentCulture, Text("Poly_TargetsOf"), EnumName(source));

    private ModulationSourceChipViewModel SourceChip(NebulaModSource source)
    {
        ModulationSourceChipViewModel chip = new((int)source, EnumName(source), () => IsUsed(source));
        _sourceChips.Add(chip);
        return chip;
    }

    // Achse als Quelle über ihrer Spalte im Reiter „Pad-Ziele“ (blau): Ablegen legt einen Matrix-Platz mit dieser Achse an.
    private ModulationSourceChipViewModel PadAxisChip(PadAxis axis)
    {
        NebulaModSource source = PadSources[(int)axis];
        ModulationSourceChipViewModel chip = new((int)source, EnumName(source), () => IsUsed(source), "Brush.Track.Blue") { Axis = axis };
        _sourceChips.Add(chip);
        return chip;
    }

    private bool IsUsed(NebulaModSource source) => Layer.Matrix.Any(slot => slot.IsActive && slot.Source == source);

    private List<ModulationLinkViewModel> LinksFrom(NebulaModSource source) => Links(slot => slot.Source == source);

    private List<ModulationLinkViewModel> Links(Func<NebulaModulationSlot, bool> predicate)
    {
        List<ModulationLinkViewModel> links = [];
        NebulaModulationSlot[] matrix = Layer.Matrix;
        for (int index = 0; index < matrix.Length; index++)
        {
            NebulaModulationSlot slot = matrix[index];
            if (!slot.IsActive || !predicate(slot))
            {
                continue;
            }

            int slotIndex = index;
            links.Add(new ModulationLinkViewModel(slotIndex, EnumName(slot.Source), EnumName(slot.Destination),
                slot.Via == NebulaModSource.None ? string.Empty : "× " + EnumName(slot.Via), slot.Amount, SignedPercent(slot.Amount),
                PadSources.Contains(slot.Source), () => ShowSlot(slotIndex), () => RemoveSlot(slotIndex)));
        }

        return links;
    }

    // Quellen des gewählten Reiters (für die Hervorhebung der Regler).
    private NebulaModSource[] SelectedSources() => ModulationStrip?.SelectedTab?.Id switch
    {
        "envelope1" => [NebulaModSource.Envelope1],
        "envelope2" => [NebulaModSource.Envelope2],
        "lfo1" => [NebulaModSource.Lfo1],
        "lfo2" => [NebulaModSource.Lfo2],
        "lfo3" => [NebulaModSource.Lfo3],
        "steps" => [NebulaModSource.Steps],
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

        Change("matrix.remove" + slotIndex.ToString(CultureInfo.InvariantCulture), layer => layer.Matrix[slotIndex] = new NebulaModulationSlot());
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
        foreach (NebulaSlotViewModel slot in Slots)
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
