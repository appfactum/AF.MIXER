using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Signalweg, Detailfeld und Leiste des FM-Synth: elf Felder (Algorithmus, OP 1–8 als Operator-Mixer mit Ratio und Pegel,
/// Filter, Ausgang), neun Reiter (Hüllkurven, LFO 1–3, Makros, Spielhilfen, Matrix, Pad-Ziele, Morph-Ecken; LFO 3 nur im
/// Experten-Modus, die Matrix mit 8 bzw. 16 Plätzen) und die Modulation der Regler über die Matrix. Jede Quellengruppe hat
/// ihre Farbe: Hüllkurven bernstein, LFOs violett, Makros grün, Spielhilfen orange, Pad blau.
/// </summary>
public sealed partial class FmEditorViewModel : ISoundModulationHost
{
    /// <summary>Plätze der Matrix im Standard-Modus (Experte: alle 16).</summary>
    public const int StandardSlotCount = 8;

    private static readonly FmModulationSource[] EnvelopeSources = [FmModulationSource.ModEnvelope1, FmModulationSource.ModEnvelope2];

    private static readonly FmModulationSource[] MacroSources = [FmModulationSource.Macro1, FmModulationSource.Macro2, FmModulationSource.Macro3, FmModulationSource.Macro4];

    private static readonly FmModulationSource[] PerformanceSources =
    [
        FmModulationSource.Velocity, FmModulationSource.KeyTrack, FmModulationSource.ModWheel, FmModulationSource.PitchBend,
        FmModulationSource.Aftertouch, FmModulationSource.Breath, FmModulationSource.Slide, FmModulationSource.Random,
    ];

    private static readonly FmModulationSource[] PadSources = [FmModulationSource.PadX, FmModulationSource.PadY, FmModulationSource.PadZ];

    private readonly List<ModulationSourceChipViewModel> _sourceChips = [];
    private int _highlightedSlot = -1;
    private List<InstrumentMacroViewModel>? _macros;
    private IReadOnlyList<OrganPadAxisGroup>? _padAxisGroups;
    private ModulatorSetViewModel _envelopes = null!;

    /// <summary>Die Felder in der Reihenfolge des Signals; das gewählte zeigt das Detailfeld.</summary>
    public SignalPathViewModel SignalPath { get; private set; } = null!;

    /// <summary>Die Leiste unten mit ihren Reitern.</summary>
    public ModulationStripViewModel ModulationStrip { get; private set; } = null!;

    /// <summary>Großes Bild des Algorithmus (Diagramm, Vorlage, Experte: 8 × 8-Verschaltung).</summary>
    public FmAlgorithmDisplayViewModel AlgorithmDisplay { get; private set; } = null!;

    /// <summary>Großes Bild je Operator (Hüllkurve zum Ziehen, Rolle, Solo).</summary>
    public IReadOnlyList<FmOperatorDisplayViewModel> OperatorDisplays { get; private set; } = [];

    /// <summary>Hüllkurven (Tonhöhe, Mod 1, Mod 2) in einem Reiter.</summary>
    public ModulatorSetViewModel Envelopes => _envelopes;

    /// <summary>Hervorgehobener Platz der Matrix (nach „+ Modulation“ oder Klick auf eine Verbindung), sonst −1.</summary>
    public int HighlightedSlot => _highlightedSlot;

    /// <summary>Die vier Makros der Gerätekarte (automatisierbar; Quellen der Matrix).</summary>
    public IReadOnlyList<InstrumentMacroViewModel> MacroControls
    {
        get
        {
            List<InstrumentMacroViewModel> current = [.. Enumerable.Range(0, FmPatch.MacroCount)
                .Select(index => _card.Macros.FirstOrDefault(macro => macro.Identifier == Engine.Playback.InstrumentMacros.FmMacroIdentifier(index))).OfType<InstrumentMacroViewModel>()];
            if (_macros is null || !current.SequenceEqual(_macros))
            {
                _macros = current;
            }

            return _macros;
        }
    }

    /// <summary>Die Pad-Ziele nach Achsen gruppiert, je Achse ein Ziehgriff.</summary>
    public IReadOnlyList<OrganPadAxisGroup> PadAxisGroups => _padAxisGroups ??=
        [.. Enumerable.Range(0, 3).Select(axis => new OrganPadAxisGroup(((PadAxis)axis).ToString(), [.. PadAssignments.Skip(axis * 3).Take(3)], PadAxisChip((PadAxis)axis)))];

    /// <summary>Die in dieser Stufe gezeigten Plätze der Matrix (Standard 8, Experte 16).</summary>
    public IReadOnlyList<FmMatrixSlotViewModel> VisibleSlots => IsExpert ? Slots : [.. Slots.Take(StandardSlotCount)];

    ISoundModulationHost? ISoundEditor.ModulationHost => this;

    /// <inheritdoc />
    IReadOnlyList<ModulationLinkViewModel> ISoundModulationHost.LinksTo(IReadOnlyCollection<int> destinations)
        => Links(slot => destinations.Contains((int)slot.Destination));

    /// <inheritdoc />
    double ISoundModulationHost.AmountTo(int destination)
        => Math.Clamp(_sound.ModulationSlots.Where(slot => slot.IsActive && (int)slot.Destination == destination).Sum(slot => slot.Amount), -1.0, 1.0);

    /// <inheritdoc />
    string ISoundModulationHost.ColorTo(int destination)
        => _sound.ModulationSlots.FirstOrDefault(slot => slot.IsActive && (int)slot.Destination == destination) is { } slot ? SourceColorKey(slot.Source) : "Brush.Modulation";

    /// <inheritdoc />
    bool ISoundModulationHost.IsHighlighted(int destination)
    {
        if (ModulationStrip?.SelectedTab?.Id == "matrix")
        {
            return _highlightedSlot >= 0 && _sound.ModulationSlots[_highlightedSlot].IsActive && (int)_sound.ModulationSlots[_highlightedSlot].Destination == destination;
        }

        FmModulationSource[] sources = SelectedSources();
        return sources.Length > 0 && _sound.ModulationSlots.Any(slot => slot.IsActive && (int)slot.Destination == destination && sources.Contains(slot.Source));
    }

    /// <inheritdoc />
    IReadOnlyList<MenuEntryViewModel> ISoundModulationHost.MenuFor(int destination)
    {
        List<MenuEntryViewModel> entries = [];
        FmModulationSlot[] slots = _sound.ModulationSlots;
        for (int index = 0; index < slots.Length; index++)
        {
            FmModulationSlot slot = slots[index];
            if (!slot.IsActive || (int)slot.Destination != destination)
            {
                continue;
            }

            int slotIndex = index;
            entries.Add(MenuEntryViewModel.Submenu(SourceName(slot.Source) + "  " + AmountText(slot.Destination, slot.Amount),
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
        FmModulationSource from = (FmModulationSource)ModulationDrop.SourceIdOf(source);

        // Achse aus dem Reiter „Pad-Ziele“: höchstens drei Ziele je Achse (so viele zeigt ihre Spalte).
        if (source is ModulationSourceChipViewModel { Axis: not null }
            && _sound.ModulationSlots.Count(slot => slot.Source == from && slot.Destination != FmModulationDestination.None) >= 3
            && !_sound.ModulationSlots.Any(slot => slot.Source == from && slot.Destination == (FmModulationDestination)destination))
        {
            ReportStatus(string.Format(CultureInfo.CurrentCulture, Text("Pad_AxisFull"), SourceName(from)));
            return;
        }

        Assign(from, (FmModulationDestination)destination);
    }

    /// <inheritdoc />
    ModulationDropPlan? ISoundModulationHost.PlanAssign(IModulationDragSource source, int destination)
    {
        FmModulationSource from = (FmModulationSource)ModulationDrop.SourceIdOf(source);
        FmModulationDestination to = (FmModulationDestination)destination;
        return from == FmModulationSource.None || to == FmModulationDestination.None
            ? null
            : new ModulationDropPlan(_sound.ModulationSlots.Any(slot => slot.Source == from && slot.Destination == to), StartAmount(from, to));
    }

    /// <summary>Startstärke einer per Ziehen angelegten Verbindung (Pad-Achsen 50 %, sonst je Ziel).</summary>
    internal static double StartAmount(FmModulationSource source, FmModulationDestination destination) => IsPadSource(source) ? 0.5 : DefaultAmount(destination);

    /// <inheritdoc />
    void ISoundModulationHost.AddModulation(int destination)
    {
        int free = Array.FindIndex(_sound.ModulationSlots, slot => !IsUsed(slot));
        if (free < 0 || (!IsExpert && free >= StandardSlotCount))
        {
            ReportStatus(Text(IsExpert ? "Fm_MatrixFull" : "Fm_MatrixFullStandard"));
            return;
        }

        Change("matrix.add" + free.ToString(CultureInfo.InvariantCulture), sound => sound.ModulationSlots[free] = new FmModulationSlot
        {
            Destination = (FmModulationDestination)destination,
            Amount = DefaultAmount((FmModulationDestination)destination),
        });
        ShowSlot(free);
    }

    /// <summary>Hörbare, aber nicht übertriebene Startstärke je Ziel.</summary>
    internal static double DefaultAmount(FmModulationDestination destination) => destination switch
    {
        FmModulationDestination.Pitch => 0.02,
        >= FmModulationDestination.Operator1Pitch and <= FmModulationDestination.Operator8Pitch => 0.02,
        FmModulationDestination.FilterCutoff => 0.3,
        FmModulationDestination.Volume => -0.25,
        FmModulationDestination.ModulatorLevels => 0.25,
        >= FmModulationDestination.Operator1Level and <= FmModulationDestination.Operator8Level => 0.25,
        _ => 0.5,
    };

    /// <summary>Platz belegt (Quelle oder Ziel gesetzt).</summary>
    internal static bool IsUsed(FmModulationSlot slot) => slot.Source != FmModulationSource.None || slot.Destination != FmModulationDestination.None;

    /// <summary>Quelle gehört zum Pad.</summary>
    internal static bool IsPadSource(FmModulationSource source) => PadSources.Contains(source);

    /// <summary>Meldung in der Statuszeile.</summary>
    internal void ReportStatus(string text) => _services?.ReportStatus(text);

    /// <summary>
    /// Weist eine Quelle einem Ziel zu (Ziehen und Ablegen): erster freier Platz der Matrix (im Standard-Modus unter den
    /// ersten acht), Startstärke je Ziel; schon verbunden: nichts.
    /// </summary>
    internal void Assign(FmModulationSource source, FmModulationDestination destination)
    {
        if (source == FmModulationSource.None || destination == FmModulationDestination.None
            || _sound.ModulationSlots.Any(slot => slot.Source == source && slot.Destination == destination))
        {
            return;
        }

        int limit = IsExpert ? FmPatch.ModulationSlotCount : StandardSlotCount;
        int free = Array.FindIndex(_sound.ModulationSlots, 0, limit, slot => !IsUsed(slot));
        if (free < 0)
        {
            ReportStatus(Text(IsExpert ? "Fm_MatrixFull" : "Fm_MatrixFullStandard"));
            return;
        }

        double amount = StartAmount(source, destination);
        Change("matrix.assign", sound => sound.ModulationSlots[free] = new FmModulationSlot { Source = source, Destination = destination, Amount = amount });
    }

    /// <summary>Zeigt einen Platz in der Matrix (Reiter „Matrix“, Platz hervorgehoben).</summary>
    internal void ShowSlot(int slotIndex)
    {
        _highlightedSlot = slotIndex;
        ModulationStrip.Select("matrix");
        RefreshModulationViews();
    }

    /// <summary>Wählt das Feld eines Operators (Klick im Diagramm).</summary>
    internal void SelectOperator(int number) => SignalPath.Select("op" + Math.Clamp(number, 1, FmPatch.OperatorCount).ToString(CultureInfo.InvariantCulture));

    /// <summary>Nummer des gewählten Operators (0, wenn ein anderes Feld gewählt ist).</summary>
    internal int SelectedOperatorNumber => SignalPath?.SelectedModule?.Id is { } id && id.StartsWith("op", StringComparison.Ordinal)
        ? int.Parse(id.AsSpan(2), CultureInfo.InvariantCulture) : 0;

    internal void ScaleSlot(int slotIndex, double factor)
        => Change("matrix" + slotIndex.ToString(CultureInfo.InvariantCulture) + ".amount",
            sound => sound.ModulationSlots[slotIndex].Amount = Math.Clamp(Math.Round(sound.ModulationSlots[slotIndex].Amount * factor, 3), -1.0, 1.0));

    internal void RemoveSlot(int slotIndex)
    {
        if (_highlightedSlot == slotIndex)
        {
            _highlightedSlot = -1;
        }

        Change("matrix.remove", sound => sound.ModulationSlots[slotIndex] = new FmModulationSlot());
    }

    // Platz der n-ten Zuweisung einer Pad-Achse (−1 = keiner).
    private static int PadSlot(FmPatch sound, PadAxis axis, int place)
    {
        FmModulationSource source = PadSource(axis);
        int found = -1;
        for (int index = 0; index < sound.ModulationSlots.Length; index++)
        {
            if (sound.ModulationSlots[index].Source == source && ++found == place)
            {
                return index;
            }
        }

        return -1;
    }

    private MonoPadAssignmentViewModel CreatePadAssignment(int assignmentIndex)
    {
        PadAxis axis = (PadAxis)(assignmentIndex / 3);
        int place = assignmentIndex % 3;
        string prefix = "pad" + assignmentIndex.ToString(CultureInfo.InvariantCulture) + ".";
        FmModulationDestination[] destinations = Enum.GetValues<FmModulationDestination>();
        MonoChoiceViewModel destination = Choice("Mono_Destination",
            sound => PadSlot(sound, axis, place) is int slot and >= 0 ? (int)sound.ModulationSlots[slot].Destination : 0,
            (sound, value) =>
            {
                int slot = PadSlot(sound, axis, place);
                FmModulationDestination chosen = (FmModulationDestination)value;
                if (chosen == FmModulationDestination.None)
                {
                    if (slot >= 0)
                    {
                        sound.ModulationSlots[slot] = new FmModulationSlot();
                    }

                    return;
                }

                if (slot < 0)
                {
                    slot = Array.FindIndex(sound.ModulationSlots, candidate => !IsUsed(candidate));
                    if (slot < 0)
                    {
                        return;
                    }

                    sound.ModulationSlots[slot] = new FmModulationSlot { Source = PadSource(axis), Amount = 1.0 };
                }

                sound.ModulationSlots[slot].Destination = chosen;
                if (sound.ModulationSlots[slot].Amount == 0.0)
                {
                    sound.ModulationSlots[slot].Amount = 1.0;
                }
            },
            destinations.Length, index => DestinationName(destinations[index]), helpKey: "Help_Fm_PadAssignment", mergeKey: prefix + "destination");
        MonoKnobViewModel amount = Knob("Mono_Amount",
            sound => PadSlot(sound, axis, place) is int slot and >= 0 ? sound.ModulationSlots[slot].Amount : 0.0,
            (sound, value) =>
            {
                if (PadSlot(sound, axis, place) is int slot and >= 0)
                {
                    sound.ModulationSlots[slot].Amount = value;
                }
            },
            new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Fm_PadAssignment", mergeKey: prefix + "amount");
        if (axis != PadAxis.Z)
        {
            // Im Morph-Modus überblenden X und Y die vier Ecken; ihre Ziele wirken dann nicht (Z bleibt).
            static bool Applies(FmPatch sound) => !sound.IsMorphActive;
            static void AssignMode(FmPatch sound) => sound.PadMode = PadMode.Assign;
            When(destination, Applies, "Fm_ReasonMorphXY", "Pad_FixAssign", AssignMode);
            When(amount, Applies, "Fm_ReasonMorphXY", "Pad_FixAssign", AssignMode);
        }

        return new MonoPadAssignmentViewModel(assignmentIndex, destination, amount);
    }

    private void BuildModules()
    {
        AlgorithmDisplay = new FmAlgorithmDisplayViewModel(this);
        OperatorDisplays = [.. Enumerable.Range(1, FmPatch.OperatorCount).Select(number => new FmOperatorDisplayViewModel(this, number))];
        static MonoControlViewModel Control(MonoSectionViewModel section, string labelKey) => section.AllControls.First(control => control.LabelKey == labelKey);
        SoundModuleViewModel Module(string id, string shortTitleKey, MonoSectionViewModel section, MonoControlViewModel[] primary, Func<ModuleVisualData> visual, Func<string> describe,
            FmModulationDestination[] destinations, object? display = null, IReadOnlyList<MonoControlViewModel>? head = null, Func<string?>? tileValue = null, Func<string>? tileCaption = null,
            Func<string>? status = null, object? headDisplay = null)
            => new(this, id, shortTitleKey, section, primary, new ModuleVisualViewModel(visual), describe, [.. destinations.Select(destination => (int)destination)], null,
                module => SignalPath.Select(module))
            {
                Display = display,
                HeadDisplay = headDisplay,
                HeadControls = head ?? [],
                TileValueOf = tileValue,
                TileCaptionOf = tileCaption,
                StatusOf = status,
            };

        SoundModuleViewModel Operator(int number)
        {
            MonoSectionViewModel section = OperatorSections[number - 1];
            FmOperatorDisplayViewModel display = OperatorDisplays[number - 1];
            return Module("op" + number.ToString(CultureInfo.InvariantCulture), "Fm_ModuleOp" + number.ToString(CultureInfo.InvariantCulture), section,
                [section.AllControls[1], Control(section, "Fm_OpLevel")], () => FmModuleVisuals.Operator(_effectiveSound.Operator(number)), display.Describe,
                [FmModulationDestination.Operator1Level + (number - 1), FmModulationDestination.Operator1Pitch + (number - 1)], display, OperatorHeads[number - 1],
                status: () => display.RoleTag, headDisplay: display).WithGroups(OperatorGroups[number - 1]);
        }

        SignalPath = new SignalPathViewModel(
        [
            Module("algorithm", "Fm_ModuleAlgorithm", AlgorithmSection, [], () => FmModuleVisuals.Algorithm(_effectiveSound), AlgorithmDisplay.Describe,
                [FmModulationDestination.ModulatorLevels, FmModulationDestination.Feedback], AlgorithmDisplay, tileValue: () => AlgorithmDisplay.ShortName,
                tileCaption: () => AlgorithmDisplay.CarrierText),
            .. Enumerable.Range(1, FmPatch.OperatorCount).Select(Operator),
            Module("filter", "Fm_ModuleFilter", FilterSection, [Control(FilterSection, "Fm_FilterCutoff"), Control(FilterSection, "Fm_FilterResonance")],
                () => FmModuleVisuals.Filter(_effectiveSound.Filter), DescribeFilter, [FmModulationDestination.FilterCutoff, FmModulationDestination.FilterResonance], head: FilterHead),
            Module("output", "Fm_ModuleOutput", OutputSection, [Control(OutputSection, "Fm_Volume"), Control(OutputSection, "Fm_Vintage")],
                () => FmModuleVisuals.Output(_effectiveSound), DescribeOutput, [FmModulationDestination.Volume, FmModulationDestination.Pitch, FmModulationDestination.Pan])
                .WithGroups(OutputGroups),
        ]);
        SignalPath.Select("op1");
        SignalPath.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(SignalPathViewModel.SelectedModule))
            {
                AlgorithmDisplay.Refresh();
            }
        };

        // Hüllkurven: Tonhöhe (wirkt fest auf die Tonhöhe), Mod 1 und Mod 2 (Quellen der Matrix).
        ModulatorViewModel pitch = new((int)FmModulationSource.None, Text("Fm_PitchEnvelopeShort"), Text("Fm_PitchEnvelopeTargets"), PitchEnvelopeSection,
            new ModuleVisualViewModel(() => FmModuleVisuals.PitchEnvelope(_effectiveSound)), () => [], "Brush.Track.Amber")
        {
            IsDraggable = false,
        };
        List<ModulatorViewModel> envelopes =
        [
            pitch,
            .. EnvelopeSources.Select((source, index) => new ModulatorViewModel((int)source, SourceName(source), TargetsOf(source), ModEnvelopeSections[index],
                new ModuleVisualViewModel(() => FmModuleVisuals.ModEnvelope(index == 0 ? _effectiveSound.ModEnvelope1 : _effectiveSound.ModEnvelope2)), () => LinksFrom(source),
                SourceColorKey(source))),
        ];
        _envelopes = new ModulatorSetViewModel(envelopes);
        _envelopes.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ModulatorSetViewModel.Selected))
            {
                RefreshModulationViews();
            }
        };

        ModulatorViewModel Lfo(int index)
        {
            FmModulationSource source = FmModulationSource.Lfo1 + index;
            return new ModulatorViewModel((int)source, SourceName(source), TargetsOf(source), LfoSections[index],
                new ModuleVisualViewModel(() => index == 0 ? FmModuleVisuals.Dx7Lfo(_effectiveSound) : FmModuleVisuals.Lfo(index == 1 ? _effectiveSound.Lfo2 : _effectiveSound.Lfo3)),
                () => LinksFrom(source), SourceColorKey(source));
        }

        ModulatorViewModel[] lfos = [Lfo(0), Lfo(1), Lfo(2)];
        ModulationGroupViewModel macros = new([], [.. MacroSources.Select(SourceChip)], "Fm_MacrosHint", Text, () => MacroControls);
        ModulationGroupViewModel performance = new([], [.. PerformanceSources.Select(SourceChip)], "Poly_DragSourceHint", Text);
        ModulationMatrixViewModel matrix = new([.. Slots], () => VisibleSlots.Count(slot => slot.IsUsed), Text, () => VisibleSlots);
        PadModulationTabViewModel pad = new(PadAxisGroups, PadSection, Pad);
        PadModeTabViewModel padMode = new(pad.Settings, pad.Pad);
        MorphCornersTabViewModel morph = new([.. MorphCorners], () => _sound.PadMode == PadMode.Morph, () => Change("pad.mode", sound => sound.PadMode = PadMode.Morph), Text)
        {
            Access = MorphAccess,
        };
        ModulationStrip = new ModulationStripViewModel(
        [
            Tab("envelopes", "Fm_TabEnvelopes", _envelopes, () => EnvelopeSources.Any(IsUsed) || _effectiveSound.PitchLevels.Any(level => level != 50), _envelopes.Refresh,
                colorKey: SourceColorKey(FmModulationSource.ModEnvelope1)),
            Tab("lfo1", "Fm_TabLfo1", lfos[0], () => IsUsed(FmModulationSource.Lfo1) || _effectiveSound.LfoPitchDepth > 0 || _effectiveSound.LfoAmplitudeDepth > 0, lfos[0].Refresh,
                colorKey: lfos[0].ColorKey),
            Tab("lfo2", "Fm_TabLfo2", lfos[1], () => IsUsed(FmModulationSource.Lfo2), lfos[1].Refresh, colorKey: lfos[1].ColorKey),
            Tab("lfo3", "Fm_TabLfo3", lfos[2], () => IsUsed(FmModulationSource.Lfo3), lfos[2].Refresh, () => IsExpert, lfos[2].ColorKey),
            Tab("macros", "Fm_TabMacros", macros, () => MacroSources.Any(IsUsed), macros.Refresh, colorKey: SourceColorKey(FmModulationSource.Macro1)),
            Tab("performance", "Fm_TabPerformance", performance, () => PerformanceSources.Any(IsUsed), performance.Refresh, colorKey: SourceColorKey(FmModulationSource.Velocity)),
            Tab("matrix", "Fm_TabMatrix", matrix, () => _sound.ModulationSlots.Any(slot => slot.IsActive), matrix.Refresh),
            Tab("pad", "Fm_TabPad", pad, () => PadSources.Any(IsUsed), colorKey: SourceColorKey(FmModulationSource.PadX)),
            Tab("padmode", "PadMode_Tab", padMode, () => padMode.Pad.IsPhysics, colorKey: SourceColorKey(FmModulationSource.PadX)),
            Tab("morph", "Fm_TabMorph", morph, () => _sound.MorphCorners.Any(corner => corner is not null), morph.Refresh),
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

    private ModulationTabViewModel Tab(string id, string titleKey, object content, Func<bool> isUsed, Action? refresh = null, Func<bool>? isVisible = null, string colorKey = "Brush.Modulation")
        => new(this, id, titleKey, content, isUsed, tab => ModulationStrip.Select(tab), refresh, isVisible, colorKey);

    private string TargetsOf(FmModulationSource source) => string.Format(CultureInfo.CurrentCulture, Text("Poly_TargetsOf"), SourceName(source));

    private ModulationSourceChipViewModel SourceChip(FmModulationSource source)
    {
        ModulationSourceChipViewModel chip = new((int)source, SourceName(source), () => IsUsed(source), SourceColorKey(source));
        _sourceChips.Add(chip);
        return chip;
    }

    // Achse als Quelle über ihrer Spalte im Reiter „Pad-Ziele“ (blau): Ablegen legt einen Platz der Matrix mit dieser Achse an.
    private ModulationSourceChipViewModel PadAxisChip(PadAxis axis)
    {
        FmModulationSource source = PadSource(axis);
        ModulationSourceChipViewModel chip = new((int)source, SourceName(source), () => IsUsed(source), SourceColorKey(source)) { Axis = axis };
        _sourceChips.Add(chip);
        return chip;
    }

    private bool IsUsed(FmModulationSource source) => _sound.ModulationSlots.Any(slot => slot.IsActive && (slot.Source == source || slot.Via == source));

    private List<ModulationLinkViewModel> LinksFrom(FmModulationSource source) => Links(slot => slot.Source == source);

    private List<ModulationLinkViewModel> Links(Func<FmModulationSlot, bool> predicate)
    {
        List<ModulationLinkViewModel> links = [];
        FmModulationSlot[] slots = _sound.ModulationSlots;
        for (int index = 0; index < slots.Length; index++)
        {
            FmModulationSlot slot = slots[index];
            if (!slot.IsActive || !predicate(slot))
            {
                continue;
            }

            int slotIndex = index;
            links.Add(new ModulationLinkViewModel(slotIndex, SourceName(slot.Source), DestinationName(slot.Destination),
                slot.Via == FmModulationSource.None ? string.Empty : "× " + SourceName(slot.Via), slot.Amount, AmountText(slot.Destination, slot.Amount),
                IsPadSource(slot.Source), () => ShowSlot(slotIndex), () => RemoveSlot(slotIndex), SourceColorKey(slot.Source)));
        }

        return links;
    }

    // Quellen des gewählten Reiters (für die Hervorhebung der Regler).
    private FmModulationSource[] SelectedSources() => ModulationStrip?.SelectedTab?.Id switch
    {
        "envelopes" => _envelopes.Selected.SourceId == (int)FmModulationSource.None ? [] : [(FmModulationSource)_envelopes.Selected.SourceId],
        "lfo1" => [FmModulationSource.Lfo1],
        "lfo2" => [FmModulationSource.Lfo2],
        "lfo3" => [FmModulationSource.Lfo3],
        "macros" => MacroSources,
        "performance" => PerformanceSources,
        "pad" => PadSources,
        _ => [],
    };

    // Felder, Bilder, Reiter und Quellen neu lesen (nach jeder Änderung; Kästen frischt RefreshControls auf).
    private void RefreshModuleSummaries()
    {
        AlgorithmDisplay?.Refresh();
        foreach (FmOperatorDisplayViewModel display in OperatorDisplays)
        {
            display.Refresh();
        }

        SignalPath?.Refresh();
        ModulationStrip?.Refresh();
        foreach (ModulationSourceChipViewModel chip in _sourceChips)
        {
            chip.Refresh();
        }

        OnPropertyChanged(nameof(MacroControls));
        OnPropertyChanged(nameof(VisibleSlots));
    }

    // Dazu Plätze und modulierbare Regler (Hervorhebung beim Reiterwechsel, gewählter Platz).
    private void RefreshModulationViews()
    {
        RefreshModuleSummaries();
        foreach (FmMatrixSlotViewModel slot in Slots)
        {
            slot.Refresh();
        }

        foreach (MonoKnobViewModel knob in AllSections.SelectMany(section => section.AllControls).SelectMany(Flatten).OfType<MonoKnobViewModel>().Where(knob => knob.IsModulatable))
        {
            knob.Refresh();
        }
    }

    private static IEnumerable<MonoControlViewModel> Flatten(MonoControlViewModel control)
        => control is MonoSharedSlotViewModel shared ? [shared.Primary, shared.Alternative] : [control];

    private string DescribeFilter()
    {
        FmFilterSettings filter = _effectiveSound.Filter;
        return filter.Type == FmFilterType.Off
            ? Text("Fm_DescFilterOff")
            : string.Format(Culture, Text("Fm_DescFilter"), Text("FmFilter_" + filter.Type), Hertz(filter.CutoffHz), Percent(filter.Resonance));
    }

    private string DescribeOutput()
    {
        FmPatch sound = _effectiveSound;
        string voices = Text("FmPlay_" + sound.PlayMode);
        return string.Format(Culture, Text("Fm_DescOutput"), Decibels(sound.VolumeDecibels), voices, sound.UnisonVoices, Text("FmVelocity_" + sound.VelocityCurve));
    }
}
