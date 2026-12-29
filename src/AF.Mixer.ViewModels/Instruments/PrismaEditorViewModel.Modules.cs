using System.Globalization;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Instruments.Prisma;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Signalweg, Detailfeld und Modulationsleiste von AF Prisma: neun Karten von den Quellen bis zum Ausgang, zwölf Reiter und die
/// Modulation der Regler über die Matrix.
/// </summary>
public sealed partial class PrismaEditorViewModel : ISoundModulationHost
{
    private static readonly PrismaModSource[] MacroSources = [.. Enumerable.Range(0, PrismaParameters.MacroCount).Select(index => PrismaModSource.Macro1 + index)];

    private static readonly PrismaModSource[] PerformanceSources =
        [PrismaModSource.Velocity, PrismaModSource.KeyTrack, PrismaModSource.Aftertouch, PrismaModSource.ModWheel, PrismaModSource.PitchBend, PrismaModSource.Breath, PrismaModSource.Slide, PrismaModSource.RandomPerNote, PrismaModSource.Place, PrismaModSource.LiveLevel];

    private static readonly PrismaModSource[] PadSources = [PrismaModSource.PadX, PrismaModSource.PadY, PrismaModSource.PadZ];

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

        PrismaModSource[] sources = SelectedSources();
        return sources.Length > 0 && Layer.Matrix.Any(slot => slot.IsActive && (int)slot.Destination == destination && sources.Contains(slot.Source));
    }

    /// <inheritdoc />
    IReadOnlyList<MenuEntryViewModel> ISoundModulationHost.MenuFor(int destination)
    {
        List<MenuEntryViewModel> entries = [];
        PrismaModulationSlot[] matrix = Layer.Matrix;
        for (int index = 0; index < matrix.Length; index++)
        {
            PrismaModulationSlot slot = matrix[index];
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
        PrismaModSource from = (PrismaModSource)ModulationDrop.SourceIdOf(source);

        // Achse aus dem Reiter „Pad-Ziele“: höchstens drei Ziele je Achse (so viele zeigt ihre Spalte).
        if (source is ModulationSourceChipViewModel { Axis: { } }
            && Layer.Matrix.Count(slot => slot.Source == from && slot.Destination != PrismaModDestination.None) >= 3
            && !Layer.Matrix.Any(slot => slot.Source == from && slot.Destination == (PrismaModDestination)destination))
        {
            _services?.ReportStatus(string.Format(CultureInfo.CurrentCulture, Text("Pad_AxisFull"), EnumName(from)));
            return;
        }

        AssignModulation(from, (PrismaModDestination)destination);
    }

    /// <inheritdoc />
    ModulationDropPlan? ISoundModulationHost.PlanAssign(IModulationDragSource source, int destination)
    {
        PrismaModSource from = (PrismaModSource)ModulationDrop.SourceIdOf(source);
        PrismaModDestination to = (PrismaModDestination)destination;
        return from == PrismaModSource.None || to == PrismaModDestination.None
            ? null
            : new ModulationDropPlan(Layer.Matrix.Any(slot => slot.Source == from && slot.Destination == to), AssignAmount);
    }

    /// <summary>Startstärke einer per Ziehen angelegten Verbindung.</summary>
    private const double AssignAmount = 0.5;

    /// <inheritdoc />
    void ISoundModulationHost.AddModulation(int destination)
    {
        int free = Array.FindIndex(Layer.Matrix, slot => slot.Source == PrismaModSource.None && slot.Destination == PrismaModDestination.None);
        if (free < 0)
        {
            _services?.ReportStatus(Text("Poly_MatrixFull"));
            return;
        }

        Change("matrix.add" + free.ToString(CultureInfo.InvariantCulture), layer =>
        {
            layer.Matrix[free].Destination = (PrismaModDestination)destination;
            layer.Matrix[free].Amount = 0.5;
        });
        ShowSlot(free);
    }

    /// <summary>Legt eine Quelle auf ein Ziel (ein Rückgängig-Schritt); vorhandene Verbindungen bleiben einmalig.</summary>
    internal void AssignModulation(PrismaModSource source, PrismaModDestination destination)
    {
        if (source == PrismaModSource.None || destination == PrismaModDestination.None
            || Layer.Matrix.Any(slot => slot.Source == source && slot.Destination == destination))
        {
            return;
        }

        int free = Array.FindIndex(Layer.Matrix, slot => slot.Source == PrismaModSource.None && slot.Destination == PrismaModDestination.None);
        if (free < 0)
        {
            _services?.ReportStatus(Text("Poly_MatrixFull"));
            return;
        }

        Change("matrix.assign", layer => layer.Matrix[free] = new PrismaModulationSlot { Source = source, Destination = destination, Amount = AssignAmount });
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
            PrismaModDestination[] destinations, PrismaModSource dragSource = PrismaModSource.None)
        {
            MonoSectionViewModel section = Synth(sectionKey);
            return new SoundModuleViewModel(this, id, shortTitleKey, section, [.. primary.Select(label => Control(section, label))], new ModuleVisualViewModel(visual), describe,
                [.. destinations.Select(destination => (int)destination)],
                dragSource == PrismaModSource.None ? null : SourceChip(dragSource), module => SignalPath.Select(module));
        }

        SignalPath = new SignalPathViewModel(
        [
            Module("sources", "Prisma_ModuleSources", "Prisma_Source", ["Prisma_Position", "Prisma_Tone"], () => PrismaModuleVisuals.Source(selectedSpectrum()), describeSource,
                [PrismaModDestination.Position, PrismaModDestination.PositionA, PrismaModDestination.PositionB, PrismaModDestination.Scan, PrismaModDestination.ToneA, PrismaModDestination.ToneB, PrismaModDestination.Noise, PrismaModDestination.Formant, PrismaModDestination.Pitch], PrismaModSource.Place),
            Module("morph", "Prisma_ModuleMorph", "Prisma_Morphing", ["Prisma_Morph", "Prisma_MorphNoise"], () => PrismaModuleVisuals.Morph(Layer), () => Text(_sound.IsMorphSplit ? "Prisma_DescMorphSplit" : "Prisma_DescMorphTogether"),
                [PrismaModDestination.Morph, PrismaModDestination.MorphPitch, PrismaModDestination.MorphColor, PrismaModDestination.MorphMotion, PrismaModDestination.MorphNoise]),
            Module("refraction", "Prisma_ModuleRefraction", "Prisma_Refraction", ["Prisma_Stretch", "Prisma_Magnet"], () => PrismaModuleVisuals.Refraction(Layer, spectra()), () => Text("Prisma_DescMagnet" + _sound.MagnetTarget),
                [PrismaModDestination.Stretch, PrismaModDestination.Shift, PrismaModDestination.Magnet, PrismaModDestination.OddEven, PrismaModDestination.Jitter]),
            Module("relief", "Prisma_ModuleRelief", "Prisma_Relief", ["Prisma_Cutoff", "Prisma_Slope"], () => PrismaModuleVisuals.Relief(Layer), () => Text("Prisma_DescRelief" + _sound.Relief),
                [PrismaModDestination.Cutoff, PrismaModDestination.Slope, PrismaModDestination.Resonance]),
            Module("fade", "Prisma_ModuleFade", "Prisma_Fade", ["Prisma_Rise", "Prisma_Damping"], () => PrismaModuleVisuals.Fade(Layer), () => Text("Prisma_DescFade"),
                [PrismaModDestination.Rise, PrismaModDestination.Damping, PrismaModDestination.Blur, PrismaModDestination.Tilt]),
            Module("fan", "Prisma_ModuleFan", "Prisma_Fan", ["Prisma_Spread", "Prisma_Wander"], () => PrismaModuleVisuals.Fan(Layer), () => Text("Prisma_DescFan"),
                [PrismaModDestination.Spread, PrismaModDestination.Wander, PrismaModDestination.Beating]),
            Module("amplifier", "Prisma_ModuleAmplifier", "Mono_AmplitudeEnvelope", ["Mono_Attack", "Mono_Release"], () => PolyModuleVisuals.Envelope(Layer.AmplitudeEnvelope),
                () => Text("Prisma_DescAmplifier"), [], PrismaModSource.AmplitudeEnvelope),
            Module("voices", "Poly_ModuleVoices", "Poly_Voices", ["Prisma_Unison", "Mono_GlideTime"], () => PrismaModuleVisuals.Voices(Layer), describeVoices,
                [PrismaModDestination.Pan]),
            Module("output", "Poly_ModuleOutput", "Mono_Output", ["Mono_Volume", "Prisma_Width"], () => PrismaModuleVisuals.Output(Layer), () => Text("Poly_DescOutput"),
                [PrismaModDestination.Amplitude]),
        ]);
        bindSourceKnobs();
        SignalPath.Select("morph");
        SignalPath.PropertyChanged += (_, _) => OnPropertyChanged(nameof(DetailPicture));
        ModulatorViewModel Modulator(PrismaModSource source, string sectionKey, Func<ModuleVisualData> visual, IBarEditor? bars = null)
            => new((int)source, EnumName(source), TargetsOf(source), Modulation(sectionKey), new ModuleVisualViewModel(visual), () => LinksFrom(source)) { BarEditor = bars };
        _modulators =
        [
            Modulator(PrismaModSource.Envelope1, "Prisma_Envelope1", () => PolyModuleVisuals.Envelope(Layer.ModulationEnvelopes[0])),
            Modulator(PrismaModSource.Envelope2, "Prisma_Envelope2", () => PolyModuleVisuals.Envelope(Layer.ModulationEnvelopes[1])),
            Modulator(PrismaModSource.Lfo1, "Wave_Lfo1", () => PolyModuleVisuals.Lfo(Layer.Lfos[0])),
            Modulator(PrismaModSource.Lfo2, "Wave_Lfo2", () => PolyModuleVisuals.Lfo(Layer.Lfos[1])),
            Modulator(PrismaModSource.Lfo3, "Wave_Lfo3", () => PolyModuleVisuals.Lfo(Layer.Lfos[2])),
            Modulator(PrismaModSource.Steps, "Wave_StepModulator", () => WaveModuleVisuals.Steps(Layer.Steps), StepEditor),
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
            Tab("envelope1", "Prisma_TabEnvelope1", _modulators[0], () => IsUsed(PrismaModSource.Envelope1) || Layer.EnvelopeOctaves != 0.0, _modulators[0].Refresh),
            Tab("envelope2", "Prisma_TabEnvelope2", _modulators[1], () => IsUsed(PrismaModSource.Envelope2), _modulators[1].Refresh),
            Tab("lfo1", "Wave_Lfo1", _modulators[2], () => IsUsed(PrismaModSource.Lfo1), _modulators[2].Refresh),
            Tab("lfo2", "Wave_Lfo2", _modulators[3], () => IsUsed(PrismaModSource.Lfo2), _modulators[3].Refresh),
            Tab("lfo3", "Wave_Lfo3", _modulators[4], () => IsUsed(PrismaModSource.Lfo3), _modulators[4].Refresh),
            Tab("steps", "Wave_TabSteps", _modulators[5], () => IsUsed(PrismaModSource.Steps), _modulators[5].Refresh),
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

    private string TargetsOf(PrismaModSource source) => string.Format(CultureInfo.CurrentCulture, Text("Poly_TargetsOf"), EnumName(source));

    private ModulationSourceChipViewModel SourceChip(PrismaModSource source)
    {
        ModulationSourceChipViewModel chip = new((int)source, EnumName(source), () => IsUsed(source));
        _sourceChips.Add(chip);
        return chip;
    }

    // Achse als Quelle über ihrer Spalte im Reiter „Pad-Ziele“ (blau): Ablegen legt einen Matrix-Platz mit dieser Achse an.
    private ModulationSourceChipViewModel PadAxisChip(PadAxis axis)
    {
        PrismaModSource source = PadSources[(int)axis];
        ModulationSourceChipViewModel chip = new((int)source, EnumName(source), () => IsUsed(source), "Brush.Track.Blue") { Axis = axis };
        _sourceChips.Add(chip);
        return chip;
    }

    private bool IsUsed(PrismaModSource source) => Layer.Matrix.Any(slot => slot.IsActive && slot.Source == source);

    private List<ModulationLinkViewModel> LinksFrom(PrismaModSource source) => Links(slot => slot.Source == source);

    private List<ModulationLinkViewModel> Links(Func<PrismaModulationSlot, bool> predicate)
    {
        List<ModulationLinkViewModel> links = [];
        PrismaModulationSlot[] matrix = Layer.Matrix;
        for (int index = 0; index < matrix.Length; index++)
        {
            PrismaModulationSlot slot = matrix[index];
            if (!slot.IsActive || !predicate(slot))
            {
                continue;
            }

            int slotIndex = index;
            links.Add(new ModulationLinkViewModel(slotIndex, EnumName(slot.Source), EnumName(slot.Destination),
                slot.Via == PrismaModSource.None ? string.Empty : "× " + EnumName(slot.Via), slot.Amount, SignedPercent(slot.Amount),
                PadSources.Contains(slot.Source), () => ShowSlot(slotIndex), () => RemoveSlot(slotIndex)));
        }

        return links;
    }

    // Quellen des gewählten Reiters (für die Hervorhebung der Regler).
    private PrismaModSource[] SelectedSources() => ModulationStrip?.SelectedTab?.Id switch
    {
        "envelope1" => [PrismaModSource.Envelope1],
        "envelope2" => [PrismaModSource.Envelope2],
        "lfo1" => [PrismaModSource.Lfo1],
        "lfo2" => [PrismaModSource.Lfo2],
        "lfo3" => [PrismaModSource.Lfo3],
        "steps" => [PrismaModSource.Steps],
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

        Change("matrix.remove" + slotIndex.ToString(CultureInfo.InvariantCulture), layer => layer.Matrix[slotIndex] = new PrismaModulationSlot());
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
        foreach (PrismaSlotViewModel slot in Slots)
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
