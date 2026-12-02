using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Ein Modulationsplatz: Quelle × Via → Ziel mit Stärke (Zeile im Reiter „Busse“ bzw. „Matrix“).</summary>
public sealed class MonoSlotViewModel : ObservableObject
{
    private readonly MonoEditorViewModel _editor;

    internal MonoSlotViewModel(MonoEditorViewModel editor, int slotIndex)
    {
        _editor = editor;
        SlotIndex = slotIndex;
        string prefix = "slot" + slotIndex.ToString(CultureInfo.InvariantCulture) + ".";
        MonoModulationSlot Slot(MonoSynthParameters sound) => sound.ModulationSlots[slotIndex];
        Title = slotIndex < 2
            ? string.Format(editor.Culture, editor.Text("Mono_Bus"), slotIndex + 1)
            : string.Format(editor.Culture, editor.Text("Mono_Slot"), slotIndex - 1);
        Source = new MonoChoiceViewModel(editor, "Mono_Source", sound => (int)Slot(sound).Source, (sound, value) => Slot(sound).Source = (MonoModulationSource)value,
            MonoEditorViewModel.EnumCount<MonoModulationSource>(), editor.EnumNames<MonoModulationSource>(), helpKey: "Help_Mono_ModSlot", mergeKey: prefix + "source");
        Via = new MonoChoiceViewModel(editor, "Mono_Via", sound => (int)Slot(sound).Via, (sound, value) => Slot(sound).Via = (MonoModulationSource)value,
            MonoEditorViewModel.EnumCount<MonoModulationSource>(), editor.EnumNames<MonoModulationSource>(), helpKey: "Help_Mono_ModVia", mergeKey: prefix + "via");
        Destination = new MonoChoiceViewModel(editor, "Mono_Destination", sound => (int)Slot(sound).Destination, (sound, value) => Slot(sound).Destination = (MonoModulationDestination)value,
            MonoEditorViewModel.EnumCount<MonoModulationDestination>(), editor.EnumNames<MonoModulationDestination>(), helpKey: "Help_Mono_ModSlot", mergeKey: prefix + "destination");
        Amount = new MonoKnobViewModel(editor, "Mono_Amount", sound => Slot(sound).Amount, (sound, value) => Slot(sound).Amount = value,
            new MonoKnobScale(-1.0, 1.0, Step: 0.01), editor.SignedPercent, helpKey: "Help_Mono_ModAmount", mergeKey: prefix + "amount");
        RemoveCommand = new RelayCommand(() => editor.Modulation.RemoveSlot(slotIndex), () => !IsEmpty);
    }

    /// <summary>0–1 = Busse, 2–9 = Matrix.</summary>
    public int SlotIndex { get; }

    /// <summary>„Bus 1“, „Platz 3“.</summary>
    public string Title { get; }

    /// <summary>Quelle.</summary>
    public MonoChoiceViewModel Source { get; }

    /// <summary>Zweite Quelle, die die Stärke steuert (z. B. das Mod-Rad).</summary>
    public MonoChoiceViewModel Via { get; }

    /// <summary>Ziel.</summary>
    public MonoChoiceViewModel Destination { get; }

    /// <summary>Stärke −100 … +100 %.</summary>
    public MonoKnobViewModel Amount { get; }

    /// <summary>Nummer in der Matrix („1“ … „10“).</summary>
    public string Number => (SlotIndex + 1).ToString(CultureInfo.CurrentCulture);

    /// <summary>Einer der zwei Busse (auch im Standard-Modus zu sehen).</summary>
    public bool IsBus => SlotIndex < MonoEditorViewModel.BusCount;

    /// <summary>Weder Quelle noch Ziel gewählt (Zeile gedimmt).</summary>
    public bool IsEmpty => !MonoModulationEditorViewModel.IsUsed(Slot);

    /// <summary>Eine Steuerung („× Mod-Rad“) ist gewählt.</summary>
    public bool HasVia => Slot.Via != MonoModulationSource.None;

    /// <summary>Quelle ist eine Pad-Achse (blau umrandet).</summary>
    public bool IsPadSource => MonoEditorViewModel.IsPadSource(Slot.Source);

    /// <summary>Farbe der Quellengruppe (Streifen am Zeilenanfang).</summary>
    public string ColorKey => MonoEditorViewModel.SourceColorKey(Slot.Source);

    /// <summary>Platz zu einer gewählten Verbindung (Akzentrahmen).</summary>
    public bool IsHighlighted => _editor.HighlightedSlot == SlotIndex;

    /// <summary>Platz leeren.</summary>
    public IRelayCommand RemoveCommand { get; }

    /// <summary>Der Platz im bearbeiteten Klang.</summary>
    internal MonoModulationSlot Slot => _editor.Sound.ModulationSlots[SlotIndex];

    internal void Refresh()
    {
        Source.Refresh();
        Via.Refresh();
        Destination.Refresh();
        Amount.Refresh();
        RemoveCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(HasVia));
        OnPropertyChanged(nameof(IsPadSource));
        OnPropertyChanged(nameof(ColorKey));
        OnPropertyChanged(nameof(IsHighlighted));
    }
}

/// <summary>Ein Ziel einer Pad-Achse.</summary>
public sealed class MonoPadAssignmentViewModel : ObservableObject
{
    internal MonoPadAssignmentViewModel(MonoEditorViewModel editor, int assignmentIndex)
    {
        AssignmentIndex = assignmentIndex;
        string prefix = "pad" + assignmentIndex.ToString(CultureInfo.InvariantCulture) + ".";
        PadAssignment Assignment(MonoSynthParameters sound) => sound.PadAssignments[assignmentIndex];
        Axis = (PadAxis)(assignmentIndex / 3);
        Destination = new MonoChoiceViewModel(editor, "Mono_Destination", sound => (int)Assignment(sound).Destination, (sound, value) =>
            {
                // Ein neu gewähltes Ziel wirkt sofort mit voller Stärke.
                PadAssignment assignment = Assignment(sound);
                assignment.Destination = (MonoModulationDestination)value;
                if (assignment.Destination != MonoModulationDestination.None && assignment.Amount == 0.0)
                {
                    assignment.Amount = 1.0;
                }
            },
            MonoEditorViewModel.EnumCount<MonoModulationDestination>(), editor.EnumNames<MonoModulationDestination>(), helpKey: "Help_Mono_PadAssignment", mergeKey: prefix + "destination");
        Amount = new MonoKnobViewModel(editor, "Mono_Amount", sound => Assignment(sound).Amount, (sound, value) => Assignment(sound).Amount = value,
            new MonoKnobScale(-1.0, 1.0, Step: 0.01), editor.SignedPercent, helpKey: "Help_Mono_PadAssignment", mergeKey: prefix + "amount");
        if (Axis != PadAxis.Z)
        {
            // Im Morph-Modus überblenden X und Y die vier Ecken; ihre Ziele wirken dann nicht (Z bleibt).
            static bool Applies(object sound) => sound is not MonoSynthParameters mono || mono.PadMode != PadMode.Morph || mono.MorphCorners.Any(corner => corner is null);
            static void Assign(object sound) => ((MonoSynthParameters)sound).PadMode = PadMode.Assign;
            Destination.Requires(Applies, "Pad_ReasonMorphXY", "Pad_FixAssign", Assign);
            Amount.Requires(Applies, "Pad_ReasonMorphXY", "Pad_FixAssign", Assign);
        }
    }

    /// <summary>Platz mit fertigen Bedienelementen (AF Organ).</summary>
    internal MonoPadAssignmentViewModel(int assignmentIndex, MonoChoiceViewModel destination, MonoKnobViewModel amount)
    {
        AssignmentIndex = assignmentIndex;
        Axis = (PadAxis)(assignmentIndex / 3);
        Destination = destination;
        Amount = amount;
    }

    /// <summary>Platz 0–8 (je drei für X, Y, Z).</summary>
    public int AssignmentIndex { get; }

    /// <summary>Achse.</summary>
    public PadAxis Axis { get; }

    /// <summary>„X“, „Y“, „Z“ – nur beim ersten Platz der Achse.</summary>
    public string AxisText => AssignmentIndex % 3 == 0 ? Axis.ToString() : string.Empty;

    /// <summary>Ziel.</summary>
    public MonoChoiceViewModel Destination { get; }

    /// <summary>Bereich −100 … +100 % (Achse 0 … 1 × Bereich).</summary>
    public MonoKnobViewModel Amount { get; }

    /// <summary>Kein Ziel gewählt (Zeile gedimmt; das erste Ziel jeder Liste ist „kein Ziel“).</summary>
    public bool IsEmpty => Destination.Index == 0;

    internal void Refresh()
    {
        Destination.Refresh();
        Amount.Refresh();
        OnPropertyChanged(nameof(IsEmpty));
    }
}

/// <summary>Eine Ecke des Morph-Modus.</summary>
public sealed class MonoMorphCornerViewModel : ObservableObject
{
    private readonly MonoEditorViewModel _editor;

    internal MonoMorphCornerViewModel(MonoEditorViewModel editor, int cornerIndex)
    {
        _editor = editor;
        CornerIndex = cornerIndex;
        StoreCommand = new RelayCommand(() => editor.Modulation.StoreCorner(cornerIndex));
        ClearCommand = new RelayCommand(() => editor.Change("corner.clear", sound => sound.MorphCorners[cornerIndex] = null), () => IsSet);
    }

    /// <summary>0 = links unten, 1 = rechts unten, 2 = links oben, 3 = rechts oben.</summary>
    public int CornerIndex { get; }

    /// <summary>„Links unten“.</summary>
    public string Title => _editor.Text("Mono_Corner" + CornerIndex.ToString(CultureInfo.InvariantCulture));

    /// <summary>Die Ecke hat einen Klang.</summary>
    public bool IsSet => _editor.Sound.MorphCorners[CornerIndex] is not null;

    /// <summary>Name des Klangs in der Ecke oder „leer“.</summary>
    public string SoundText => _editor.Sound.MorphCorners[CornerIndex] is { } corner
        ? (string.IsNullOrWhiteSpace(corner.Name) ? _editor.Text("Mono_CornerSet") : corner.Name)
        : _editor.Text("Mono_CornerEmpty");

    /// <summary>Den gerade gehörten Grundklang in diese Ecke legen.</summary>
    public IRelayCommand StoreCommand { get; }

    /// <summary>Ecke leeren.</summary>
    public IRelayCommand ClearCommand { get; }

    internal void Refresh()
    {
        OnPropertyChanged(string.Empty);
        ClearCommand.NotifyCanExecuteChanged();
    }
}

/// <summary>
/// Modulation des AF Mono (Inhalte der Modulationsleiste): LFO 1 und 2, Mod-Mix und Rad, die zehn Plätze (zwei Busse und
/// acht weitere), die Pad-Ziele und die Morph-Ecken.
/// </summary>
public sealed class MonoModulationEditorViewModel : ObservableObject
{
    private List<MonoSlotViewModel>? _visibleSlots;
    private readonly MonoEditorViewModel _editor;
    private readonly IReadOnlyList<MonoSlotViewModel> _slots;

    internal MonoModulationEditorViewModel(MonoEditorViewModel editor)
    {
        _editor = editor;
        Sections = [BuildLfo(1), BuildLfo(2), BuildModWheel(), BuildPadSettings()];
        _slots = [.. Enumerable.Range(0, MonoSynthParameters.ModulationSlotCount).Select(index => new MonoSlotViewModel(editor, index))];
        PadAssignments = [.. Enumerable.Range(0, MonoSynthParameters.PadAssignmentCount).Select(index => new MonoPadAssignmentViewModel(editor, index))];
        Corners = [.. Enumerable.Range(0, 4).Select(index => new MonoMorphCornerViewModel(editor, index))];
        ClearCornersCommand = new RelayCommand(() => editor.Change("corner.clearAll", sound => sound.MorphCorners = new MonoSynthParameters?[4]), () => Corners.Any(corner => corner.IsSet));
    }

    /// <summary>Kästen: LFO 1, LFO 2, Mod-Rad, Pad.</summary>
    public IReadOnlyList<MonoSectionViewModel> Sections { get; }

    /// <summary>Alle zehn Plätze als feste Zeilen.</summary>
    public IReadOnlyList<MonoSlotViewModel> AllSlots => _slots;

    /// <summary>Sichtbare Modulationsplätze: ab Standard die zwei Busse, Experte alle zehn.</summary>
    public IReadOnlyList<MonoSlotViewModel> VisibleSlots
    {
        get
        {
            // Dieselbe Liste behalten, solange die Stufe gleich bleibt (sonst verlöre ein gezogener Regler die Maus).
            List<MonoSlotViewModel> current = _editor.IsExpert ? [.. _slots] : [.. _slots.Take(MonoEditorViewModel.BusCount)];
            if (_visibleSlots is null || !current.SequenceEqual(_visibleSlots))
            {
                _visibleSlots = current;
            }

            return _visibleSlots;
        }
    }

    private IReadOnlyList<OrganPadAxisGroup>? _padAxisGroups;

    /// <summary>Ziele der Pad-Achsen (je drei für X, Y, Z).</summary>
    public IReadOnlyList<MonoPadAssignmentViewModel> PadAssignments { get; }

    /// <summary>Die Pad-Ziele nach Achsen gruppiert: X, Y und Z nebeneinander (breit statt hoch, wie bei der Orgel).</summary>
    public IReadOnlyList<OrganPadAxisGroup> PadAxisGroups => _padAxisGroups ??=
        [.. Enumerable.Range(0, 3).Select(axis => new OrganPadAxisGroup(((PadAxis)axis).ToString(), [.. PadAssignments.Skip(axis * 3).Take(3)]))];

    /// <summary>Die vier Ecken des Morph-Modus.</summary>
    public IReadOnlyList<MonoMorphCornerViewModel> Corners { get; }

    /// <summary>Morph-Modus gewählt (Ecken zeigen, Zuweisungen von X/Y ohne Wirkung).</summary>
    public bool IsMorphMode => _editor.Sound.PadMode == PadMode.Morph;

    /// <summary>Alle Ecken leeren.</summary>
    public IRelayCommand ClearCornersCommand { get; }

    /// <summary>Legt den Grundklang (mit den Reglern der Karte) in eine Ecke.</summary>
    internal void StoreCorner(int cornerIndex)
    {
        MonoSynthParameters snapshot = _editor.Sound.Clone();
        snapshot.PadMode = PadMode.Assign;
        snapshot.MorphCorners = new MonoSynthParameters?[4];
        snapshot.Name = _editor.Sound.Name;
        _editor.Change("corner.store", sound => sound.MorphCorners[cornerIndex] = snapshot);
    }

    /// <summary>Weder Quelle noch Ziel gewählt: frei für „+ Modulation“ und Ziehen.</summary>
    internal static bool IsUsed(MonoModulationSlot slot) => slot.Source != MonoModulationSource.None || slot.Destination != MonoModulationDestination.None;

    /// <summary>Erster freier Platz, den die Stufe belegen darf (Standard: die zwei Busse, Experte: alle zehn); −1 = keiner.</summary>
    internal int FreeSlot()
    {
        MonoModulationSlot[] slots = _editor.Sound.ModulationSlots;
        for (int index = 0; index < Math.Min(_editor.UsableSlotCount, slots.Length); index++)
        {
            if (!IsUsed(slots[index]))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>
    /// Eine gezogene Quelle auf ein Ziel legen (erster freier Platz, Busse zuerst; ein Rückgängig-Schritt). Gibt den Platz
    /// zurück, −1, wenn nichts angelegt wurde (keine Quelle, schon verbunden oder alle Plätze der Stufe belegt).
    /// </summary>
    internal int Assign(MonoModulationSource source, MonoModulationDestination destination)
    {
        MonoModulationSlot[] slots = _editor.Sound.ModulationSlots;
        if (source == MonoModulationSource.None || destination == MonoModulationDestination.None
            || slots.Any(slot => slot.Source == source && slot.Destination == destination))
        {
            return -1;
        }

        int free = FreeSlot();
        if (free < 0)
        {
            _editor.ReportStatus(_editor.Text(_editor.IsExpert ? "Mono_MatrixFull" : "Mono_BusesFull"));
            return -1;
        }

        double amount = StartAmount(destination);
        _editor.Change("slot.assign", sound => sound.ModulationSlots[free] = new MonoModulationSlot { Source = source, Destination = destination, Amount = amount });
        return free;
    }

    /// <summary>
    /// Legt ein Pad-Ziel auf einer Achse an (Ziehen der Achse aus dem Reiter „Pad-Ziele“ auf einen Regler): erster freier
    /// der drei Plätze, Stärke 50 % (Tonhöhe ein Achtel). Schon verbunden: nichts; alle drei belegt: Hinweis.
    /// </summary>
    internal bool AssignPad(PadAxis axis, MonoModulationDestination destination)
    {
        PadAssignment[] assignments = _editor.Sound.PadAssignments;
        int first = (int)axis * 3;
        static bool IsActive(PadAssignment assignment) => assignment.Destination != MonoModulationDestination.None && assignment.Amount != 0.0;
        if (destination == MonoModulationDestination.None || Enumerable.Range(first, 3).Any(index => IsActive(assignments[index]) && assignments[index].Destination == destination))
        {
            return false;
        }

        int free = Enumerable.Range(first, 3).FirstOrDefault(index => !IsActive(assignments[index]), -1);
        if (free < 0)
        {
            _editor.ReportStatus(string.Format(CultureInfo.CurrentCulture, _editor.Text("Pad_AxisFull"),
                string.Format(CultureInfo.CurrentCulture, _editor.Text("Mono_PadAxisSource"), axis)));
            return false;
        }

        double amount = StartAmount(destination);
        _editor.Change("pad.assign", sound =>
        {
            sound.PadAssignments[free].Destination = destination;
            sound.PadAssignments[free].Amount = amount;
        });
        return true;
    }

    /// <summary>Was <see cref="Assign"/> täte: schon verbunden, sonst die Startstärke; null ohne Quelle oder Ziel.</summary>
    internal ModulationDropPlan? Plan(MonoModulationSource source, MonoModulationDestination destination)
        => source == MonoModulationSource.None || destination == MonoModulationDestination.None
            ? null
            : new ModulationDropPlan(_editor.Sound.ModulationSlots.Any(slot => slot.Source == source && slot.Destination == destination), StartAmount(destination));

    /// <summary>Was <see cref="AssignPad"/> täte: schon ein Pad-Ziel dieser Achse, sonst die Startstärke.</summary>
    internal ModulationDropPlan? PlanPad(PadAxis axis, MonoModulationDestination destination)
    {
        if (destination == MonoModulationDestination.None)
        {
            return null;
        }

        PadAssignment[] assignments = _editor.Sound.PadAssignments;
        int first = (int)axis * 3;
        bool linked = Enumerable.Range(first, 3).Any(index => assignments[index].Destination == destination && assignments[index].Amount != 0.0);
        return new ModulationDropPlan(linked, StartAmount(destination));
    }

    /// <summary>
    /// Startstärke einer per Ziehen angelegten Verbindung: Tonhöhe ein Achtel (= ±3 Halbtöne) statt der Hälfte, damit
    /// der erste Zug musikalisch bleibt.
    /// </summary>
    internal static double StartAmount(MonoModulationDestination destination)
        => destination is MonoModulationDestination.Pitch or MonoModulationDestination.Oscillator1Pitch
            or MonoModulationDestination.Oscillator2Pitch or MonoModulationDestination.Oscillator3Pitch ? 0.125 : 0.5;

    internal void ScaleSlot(int slotIndex, double factor)
        => _editor.Change("slot" + slotIndex.ToString(CultureInfo.InvariantCulture) + ".amount",
            sound => sound.ModulationSlots[slotIndex].Amount = Math.Clamp(Math.Round(sound.ModulationSlots[slotIndex].Amount * factor, 2), -1.0, 1.0));

    internal void RemoveSlot(int slotIndex)
        => _editor.Change("slot.remove", sound => sound.ModulationSlots[slotIndex] = new MonoModulationSlot());

    internal void ScalePadAssignment(int assignmentIndex, double factor)
        => _editor.Change("pad" + assignmentIndex.ToString(CultureInfo.InvariantCulture) + ".amount",
            sound => sound.PadAssignments[assignmentIndex].Amount = Math.Clamp(Math.Round(sound.PadAssignments[assignmentIndex].Amount * factor, 2), -1.0, 1.0));

    internal void ClearPadAssignment(int assignmentIndex)
        => _editor.Change("pad.remove", sound => sound.PadAssignments[assignmentIndex].Destination = MonoModulationDestination.None);

    /// <summary>Zeilen neu lesen (Hervorhebung, Farbe).</summary>
    internal void RefreshSlots()
    {
        foreach (MonoSlotViewModel slot in _slots)
        {
            slot.Refresh();
        }
    }

    internal void Refresh()
    {
        foreach (MonoSectionViewModel section in Sections)
        {
            section.Refresh();
        }

        RefreshSlots();

        foreach (MonoPadAssignmentViewModel assignment in PadAssignments)
        {
            assignment.Refresh();
        }

        foreach (MonoMorphCornerViewModel corner in Corners)
        {
            corner.Refresh();
        }

        ClearCornersCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(VisibleSlots));
        OnPropertyChanged(nameof(IsMorphMode));
    }

    private MonoSectionViewModel BuildLfo(int number)
    {
        string prefix = "lfo" + number.ToString(CultureInfo.InvariantCulture) + ".";
        MonoLfoSettings Lfo(MonoSynthParameters sound) => number == 1 ? sound.Lfo1 : sound.Lfo2;
        MonoEditorViewModel editor = _editor;
        return new MonoSectionViewModel(editor, "Mono_Lfo" + number.ToString(CultureInfo.InvariantCulture),
        [
            new MonoChoiceViewModel(editor, "Mono_LfoWaveform", sound => (int)Lfo(sound).Waveform, (sound, value) => Lfo(sound).Waveform = (MonoLfoWaveform)value,
                MonoEditorViewModel.EnumCount<MonoLfoWaveform>(), editor.EnumNames<MonoLfoWaveform>(), helpKey: "Help_Mono_Lfo", mergeKey: prefix + "wave"),

            // Rate und Teilung teilen sich einen Platz: mit Sync zählt die Teilung.
            editor.Shared(
                new MonoKnobViewModel(editor, "Mono_LfoRate", sound => Lfo(sound).RateHz, (sound, value) => Lfo(sound).RateHz = value,
                    new MonoKnobScale(MonoLfoSettings.MinimumRateHz, MonoLfoSettings.MaximumRateHz, true), editor.Hertz, helpKey: "Help_Mono_Lfo", mergeKey: prefix + "rate")
                    .ModulatedAs((int)(number == 1 ? MonoModulationDestination.Lfo1Rate : MonoModulationDestination.Lfo2Rate)),
                new MonoChoiceViewModel(editor, "Mono_LfoDivision", sound => Lfo(sound).SyncDivision, (sound, value) => Lfo(sound).SyncDivision = value,
                    FmLfoSettings.SyncDivisionNames.Length, index => FmLfoSettings.SyncDivisionNames[index], helpKey: "Help_Mono_Lfo", mergeKey: prefix + "division"),
                sound => Lfo(sound).IsTempoSynced),
            new MonoToggleViewModel(editor, "Mono_LfoSync", sound => Lfo(sound).IsTempoSynced, (sound, value) => Lfo(sound).IsTempoSynced = value,
                helpKey: "Help_Mono_Lfo", mergeKey: prefix + "sync"),
            new MonoToggleViewModel(editor, "Mono_LfoKeyReset", sound => Lfo(sound).IsKeyReset, (sound, value) => Lfo(sound).IsKeyReset = value,
                helpKey: "Help_Mono_Lfo", mergeKey: prefix + "reset"),
            new MonoKnobViewModel(editor, "Mono_LfoFade", sound => Lfo(sound).FadeInMilliseconds, (sound, value) => Lfo(sound).FadeInMilliseconds = value,
                new MonoKnobScale(0.0, 5_000.0, Step: 1.0), editor.Milliseconds, MonoControlLevel.Expert, "Help_Mono_Lfo", mergeKey: prefix + "fade"),
        ]);
    }

    private MonoSectionViewModel BuildModWheel()
    {
        MonoEditorViewModel editor = _editor;
        return new MonoSectionViewModel(editor, "Mono_ModWheel",
        [
            new MonoKnobViewModel(editor, "Mono_ModMixNoise", sound => sound.ModMixNoise, (sound, value) => sound.ModMixNoise = value,
                new MonoKnobScale(0.0, 1.0), editor.Percent),
            new MonoKnobViewModel(editor, "Mono_WheelPitch", sound => sound.ModWheelPitchSemitones, (sound, value) => sound.ModWheelPitchSemitones = value,
                new MonoKnobScale(0.0, 12.0, Step: 0.1), value => value.ToString("0.0", editor.Culture) + " " + editor.Text("Mono_UnitSemitones")),
            new MonoKnobViewModel(editor, "Mono_WheelFilter", sound => sound.ModWheelFilterOctaves, (sound, value) => sound.ModWheelFilterOctaves = value,
                new MonoKnobScale(0.0, 6.0, Step: 0.05), editor.Octaves),
        ]);
    }

    private MonoSectionViewModel BuildPadSettings()
    {
        MonoEditorViewModel editor = _editor;
        return new MonoSectionViewModel(editor, "Mono_PadSettings",
        [
            new MonoChoiceViewModel(editor, "Mono_PadModeChoice", sound => (int)sound.PadMode, (sound, value) => sound.PadMode = (PadMode)value,
                MonoEditorViewModel.EnumCount<PadMode>(), editor.EnumNames<PadMode>()),
            MonoEditorViewModel.When(new MonoKnobViewModel(editor, "Mono_PadSpring", sound => sound.PadSpringMilliseconds, (sound, value) => sound.PadSpringMilliseconds = value,
                new MonoKnobScale(20.0, 3_000.0, true), editor.Milliseconds, mergeKey: "pad.spring"),
                sound => sound.PadReleaseBehavior != PadReleaseBehavior.Hold, "Poly_ReasonPadHolds", "Poly_FixPadSpring", sound => sound.PadReleaseBehavior = PadReleaseBehavior.SpringToCenter),
        ]);
    }
}
