using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Gezeichnete Form eines LFO: Punkte setzen, ziehen und entfernen; die Ansicht zeichnet die Kurve.</summary>
public interface IShapeEditor
{
    /// <summary>Punkte (X 0 … 1, Y −1 … +1), nach X sortiert.</summary>
    IReadOnlyList<(double X, double Y)> Points { get; }

    /// <summary>Kann gezeichnet werden (Form „Gezeichnet“).</summary>
    bool IsEditable { get; }

    /// <summary>Wert der Form an einer Phase (−1 … +1).</summary>
    double ValueAt(double phase);

    /// <summary>Verschiebt einen Punkt.</summary>
    void MovePoint(int index, double x, double y);

    /// <summary>Setzt einen neuen Punkt; liefert seinen Index.</summary>
    int AddPoint(double x, double y);

    /// <summary>Entfernt einen Punkt (mindestens zwei bleiben).</summary>
    void RemovePoint(int index);

    /// <summary>Krümmt den Abschnitt hinter einem Punkt (Mausrad).</summary>
    void BendSegment(int index, double delta);
}

/// <summary>Ein LFO von AF Wave: Regler und, bei der Form „Gezeichnet“, die Zeichenfläche mit Vorlagen.</summary>
public sealed class WaveLfoCardViewModel : ObservableObject, IShapeEditor
{
    private readonly WaveEditorViewModel _editor;

    internal WaveLfoCardViewModel(WaveEditorViewModel editor, int index)
    {
        _editor = editor;
        Index = index;
        string prefix = "lfo" + index.ToString(CultureInfo.InvariantCulture) + ".";
        WaveLfoSettings Lfo(WaveParameters sound) => sound.Lfos[index];
        Section = editor.Section("Wave_Lfo" + (index + 1).ToString(CultureInfo.InvariantCulture),
        [
            editor.Choice("Wave_LfoShape", sound => (int)Lfo(sound).Shape, (sound, value) => Lfo(sound).Shape = (WaveLfoShape)value,
                WaveEditorViewModel.EnumCount<WaveLfoShape>(), editor.EnumNames<WaveLfoShape>(), mergeKey: prefix + "shape"),

            // Rate und Teilung teilen sich einen Platz: mit Sync zählt die Teilung.
            editor.Shared(
                editor.Knob("Wave_LfoRate", sound => Lfo(sound).RateHz, (sound, value) => Lfo(sound).RateHz = value, new MonoKnobScale(0.01, 1_000.0, true), editor.Hertz,
                    mergeKey: prefix + "rate", destination: (WaveModDestination)((int)WaveModDestination.Lfo1Rate + index)),
                editor.Choice("Wave_LfoDivision", sound => (int)Lfo(sound).Division, (sound, value) => Lfo(sound).Division = (WaveSyncDivision)value,
                    WaveEditorViewModel.EnumCount<WaveSyncDivision>(), editor.EnumNames<WaveSyncDivision>(), mergeKey: prefix + "division"),
                sound => Lfo(sound).IsTempoSynced),
            editor.Toggle("Wave_LfoSync", sound => Lfo(sound).IsTempoSynced, (sound, value) => Lfo(sound).IsTempoSynced = value, mergeKey: prefix + "sync"),
            editor.Toggle("Wave_LfoPerVoice", sound => Lfo(sound).IsPerVoice, (sound, value) => Lfo(sound).IsPerVoice = value, MonoControlLevel.Expert, mergeKey: prefix + "perVoice"),
            WaveEditorViewModel.When(editor.Toggle("Wave_LfoRetrigger", sound => Lfo(sound).IsRetriggered, (sound, value) => Lfo(sound).IsRetriggered = value, MonoControlLevel.Expert,
                mergeKey: prefix + "retrigger"), sound => Lfo(sound).IsPerVoice, "Poly_ReasonLfoNotPerVoice", "Poly_FixLfoPerVoice", sound => Lfo(sound).IsPerVoice = true),
            editor.Toggle("Wave_LfoUnipolar", sound => Lfo(sound).IsUnipolar, (sound, value) => Lfo(sound).IsUnipolar = value, MonoControlLevel.Expert, mergeKey: prefix + "unipolar"),
            editor.Knob("Wave_LfoPhase", sound => Lfo(sound).Phase, (sound, value) => Lfo(sound).Phase = value, new MonoKnobScale(0.0, 1.0),
                value => (value * 360.0).ToString("0", editor.Culture) + "°", MonoControlLevel.Expert, mergeKey: prefix + "phase"),
            editor.Knob("Wave_LfoDelay", sound => Lfo(sound).DelayMilliseconds, (sound, value) => Lfo(sound).DelayMilliseconds = value, new MonoKnobScale(0.0, 5_000.0, Step: 1.0), editor.Milliseconds,
                MonoControlLevel.Expert, mergeKey: prefix + "delay"),
            editor.Knob("Wave_LfoFade", sound => Lfo(sound).FadeMilliseconds, (sound, value) => Lfo(sound).FadeMilliseconds = value, new MonoKnobScale(0.0, 5_000.0, Step: 1.0), editor.Milliseconds,
                MonoControlLevel.Expert, mergeKey: prefix + "fade"),
        ], index < 2 ? MonoControlLevel.Standard : MonoControlLevel.Expert);
    }

    /// <summary>0 … 3.</summary>
    public int Index { get; }

    /// <summary>Regler.</summary>
    public MonoSectionViewModel Section { get; }

    /// <summary>Zu sehen (LFO 3 und 4 nur für Experten).</summary>
    public bool IsVisible => Index < 2 || _editor.IsExpert;

    /// <summary>Die Einstellungen im Klang (für das Bild).</summary>
    internal WaveLfoSettings Settings => _editor.Sound.Lfos[Index];

    /// <inheritdoc />
    public IReadOnlyList<(double X, double Y)> Points => [.. Settings.Points.Select(point => (point.X, point.Y))];

    /// <inheritdoc />
    public bool IsEditable => Settings.Shape == WaveLfoShape.Drawn;

    /// <summary>Vorlagen für die gezeichnete Form.</summary>
    public IReadOnlyList<MenuEntryViewModel> TemplateMenu =>
    [
        MenuEntryViewModel.Item(_editor.Text("Wave_LfoTemplateTriangle"), new RelayCommand(() => SetPoints([(0.0, -1.0), (0.5, 1.0)]))),
        MenuEntryViewModel.Item(_editor.Text("Wave_LfoTemplateRamp"), new RelayCommand(() => SetPoints([(0.0, -1.0), (0.98, 1.0)]))),
        MenuEntryViewModel.Item(_editor.Text("Wave_LfoTemplateSteps"), new RelayCommand(() => SetPoints([(0.0, -1.0), (0.24, -1.0), (0.25, 0.0), (0.49, 0.0), (0.5, 1.0), (0.74, 1.0), (0.75, 0.3), (0.99, 0.3)]))),
        MenuEntryViewModel.Item(_editor.Text("Wave_LfoTemplatePluck"), new RelayCommand(() => SetPoints([(0.0, 1.0), (0.15, -0.2), (0.6, -0.9)], curve: 0.6))),
        MenuEntryViewModel.Item(_editor.Text("Wave_LfoTemplateGate"), new RelayCommand(() => SetPoints([(0.0, 1.0), (0.45, 1.0), (0.5, -1.0), (0.95, -1.0)]))),
    ];

    private string MergeKey => "lfo" + Index.ToString(CultureInfo.InvariantCulture) + ".points";

    /// <inheritdoc />
    public double ValueAt(double phase) => WaveLfoPreview.ValueAt(Settings, phase);

    /// <inheritdoc />
    public void MovePoint(int index, double x, double y)
        => EditPoints(points =>
        {
            if ((uint)index < (uint)points.Count)
            {
                points[index].X = Math.Clamp(x, 0.0, 1.0);
                points[index].Y = Math.Clamp(y, -1.0, 1.0);
            }
        });

    /// <inheritdoc />
    public int AddPoint(double x, double y)
    {
        EditPoints(points => points.Add(new WaveLfoPoint { X = Math.Clamp(x, 0.0, 1.0), Y = Math.Clamp(y, -1.0, 1.0) }));
        WaveLfoPoint[] sorted = Settings.Points;
        int nearest = 0;
        for (int index = 1; index < sorted.Length; index++)
        {
            if (Math.Abs(sorted[index].X - x) < Math.Abs(sorted[nearest].X - x))
            {
                nearest = index;
            }
        }

        return nearest;
    }

    /// <inheritdoc />
    public void RemovePoint(int index)
        => EditPoints(points =>
        {
            if (points.Count > 2 && (uint)index < (uint)points.Count)
            {
                points.RemoveAt(index);
            }
        });

    /// <inheritdoc />
    public void BendSegment(int index, double delta)
        => EditPoints(points =>
        {
            if ((uint)index < (uint)points.Count)
            {
                points[index].Curve = Math.Clamp(points[index].Curve + delta, -1.0, 1.0);
            }
        });

    internal void Refresh()
    {
        Section.Refresh();
        OnPropertyChanged(string.Empty);
    }

    private void SetPoints((double X, double Y)[] points, double curve = 0.0)
        => _editor.Change(MergeKey + ".template", sound =>
        {
            WaveLfoSettings lfo = sound.Lfos[Index];
            lfo.Shape = WaveLfoShape.Drawn;
            lfo.Points = [.. points.Select(point => new WaveLfoPoint { X = point.X, Y = point.Y, Curve = curve })];
        });

    private void EditPoints(Action<List<WaveLfoPoint>> edit)
        => _editor.Change(MergeKey, sound =>
        {
            WaveLfoSettings lfo = sound.Lfos[Index];
            List<WaveLfoPoint> points = [.. lfo.Points.Select(point => point.Clone())];
            edit(points);
            lfo.Points = [.. points];
        });
}

/// <summary>Der 16-Schritt-Modulator: Balken zeichnen, Länge, Notenwert, Gleiten; beim Spielen ist der laufende Schritt hervorgehoben.</summary>
public sealed class WaveStepEditorViewModel : ObservableObject, IBarEditor
{
    private readonly WaveEditorViewModel _editor;
    private int _highlightedIndex = -1;

    internal WaveStepEditorViewModel(WaveEditorViewModel editor)
    {
        _editor = editor;
        Section = editor.Section("Wave_StepModulator",
        [
            editor.Knob("Wave_StepLength", sound => sound.StepModulator.Length, (sound, value) => sound.StepModulator.Length = (int)value, new MonoKnobScale(1.0, 16.0, Step: 1.0), editor.Count,
                mergeKey: "step.length"),
            editor.Choice("Wave_StepDivision", sound => (int)sound.StepModulator.Division, (sound, value) => sound.StepModulator.Division = (WaveSyncDivision)value,
                WaveEditorViewModel.EnumCount<WaveSyncDivision>(), editor.EnumNames<WaveSyncDivision>(), mergeKey: "step.division"),
            editor.Knob("Wave_StepGlide", sound => sound.StepModulator.Glides.Take(sound.StepModulator.Length).DefaultIfEmpty(0.0).Average(),
                (sound, value) => Array.Fill(sound.StepModulator.Glides, value), new MonoKnobScale(0.0, 1.0), editor.Percent, mergeKey: "step.glide"),
            editor.Toggle("Wave_StepPerVoice", sound => sound.StepModulator.IsPerVoice, (sound, value) => sound.StepModulator.IsPerVoice = value, MonoControlLevel.Expert, mergeKey: "step.perVoice"),
        ]);
    }

    /// <summary>Regler.</summary>
    public MonoSectionViewModel Section { get; }

    /// <inheritdoc />
    public IReadOnlyList<double> Values => [.. _editor.Sound.StepModulator.Values.Take(_editor.Sound.StepModulator.Length)];

    /// <inheritdoc />
    public bool IsBipolar => true;

    /// <inheritdoc />
    public int HighlightedIndex => _highlightedIndex;

    /// <inheritdoc />
    public void SetValue(int index, double value)
    {
        if ((uint)index >= (uint)_editor.Sound.StepModulator.Length)
        {
            return;
        }

        double rounded = Math.Round(Math.Clamp(value, -1.0, 1.0), 2);
        _editor.Change("step.values", sound => sound.StepModulator.Values[index] = rounded);
    }

    /// <inheritdoc />
    public void EndEdit()
    {
    }

    /// <summary>Laufender Schritt beim Spielen (−1 = keiner); true, wenn er sich änderte.</summary>
    internal bool UpdateLive(int step)
    {
        if (step == _highlightedIndex)
        {
            return false;
        }

        _highlightedIndex = step;
        OnPropertyChanged(nameof(HighlightedIndex));
        return true;
    }

    internal void Refresh()
    {
        Section.Refresh();
        OnPropertyChanged(nameof(Values));
    }
}

/// <summary>Ein Platz der Modulationsmatrix: an/aus, Quelle × über-Quelle → Ziel, Stärke, Kurve, Reihenfolge.</summary>
public sealed class WaveMatrixSlotViewModel : ObservableObject
{
    private readonly WaveEditorViewModel _editor;

    internal WaveMatrixSlotViewModel(WaveEditorViewModel editor, int slotIndex)
    {
        _editor = editor;
        SlotIndex = slotIndex;
        string prefix = "matrix" + slotIndex.ToString(CultureInfo.InvariantCulture) + ".";
        WaveModulationSlot Slot(WaveParameters sound) => sound.Matrix[slotIndex];
        IsOn = editor.Toggle("Wave_MatrixOn", sound => Slot(sound).IsEnabled, (sound, value) => Slot(sound).IsEnabled = value, helpKey: "Help_Wave_Matrix", mergeKey: prefix + "on");
        Source = editor.Choice("Wave_Source", sound => (int)Slot(sound).Source, (sound, value) =>
            {
                WaveModulationSlot slot = Slot(sound);
                slot.Source = (WaveModSource)value;
                if (slot.Source != WaveModSource.None && slot.Amount == 0.0)
                {
                    slot.Amount = 0.5;
                }
            }, WaveEditorViewModel.EnumCount<WaveModSource>(), index => editor.SourceName((WaveModSource)index), helpKey: "Help_Wave_Matrix", mergeKey: prefix + "source");
        Via = editor.Choice("Wave_Via", sound => (int)Slot(sound).Via, (sound, value) => Slot(sound).Via = (WaveModSource)value,
            WaveEditorViewModel.EnumCount<WaveModSource>(), index => editor.SourceName((WaveModSource)index), helpKey: "Help_Wave_MatrixVia", mergeKey: prefix + "via");
        Destination = editor.Choice("Wave_Destination", sound => (int)Slot(sound).Destination, (sound, value) => Slot(sound).Destination = (WaveModDestination)value,
            WaveEditorViewModel.EnumCount<WaveModDestination>(), index => editor.DestinationName((WaveModDestination)index), helpKey: "Help_Wave_Matrix", mergeKey: prefix + "destination");
        Amount = editor.Knob("Wave_Amount", sound => Slot(sound).Amount, (sound, value) => Slot(sound).Amount = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), editor.SignedPercent,
            helpKey: "Help_Wave_Matrix", mergeKey: prefix + "amount");
        Curve = editor.Choice("Wave_Curve", sound => (int)Slot(sound).Curve, (sound, value) => Slot(sound).Curve = (WaveModCurve)value,
            WaveEditorViewModel.EnumCount<WaveModCurve>(), editor.EnumNames<WaveModCurve>(), helpKey: "Help_Wave_MatrixCurve", mergeKey: prefix + "curve");
        MoveUpCommand = new RelayCommand(() => editor.Modulation.MoveSlot(slotIndex, -1), () => slotIndex > 0 && IsUsed);
        MoveDownCommand = new RelayCommand(() => editor.Modulation.MoveSlot(slotIndex, +1), () => slotIndex < WaveParameters.MatrixSize - 1 && IsUsed);
        RemoveCommand = new RelayCommand(() => editor.Modulation.RemoveSlot(slotIndex), () => IsUsed);
    }

    /// <summary>0 … 31.</summary>
    public int SlotIndex { get; }

    /// <summary>„1“ … „32“.</summary>
    public string Number => (SlotIndex + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>Platz ist belegt.</summary>
    public bool IsUsed => _editor.Sound.Matrix[SlotIndex] is { } slot && (slot.Source != WaveModSource.None || slot.Destination != WaveModDestination.None);

    /// <summary>Weder Quelle noch Ziel (gedimmt, „frei“).</summary>
    public bool IsEmpty => !IsUsed;

    /// <summary>Der Platz wirkt (an, Quelle, Ziel, Stärke).</summary>
    public bool IsActive => _editor.Sound.Matrix[SlotIndex].IsActive;

    /// <summary>Eine zweite Quelle skaliert die Stärke.</summary>
    public bool HasVia => _editor.Sound.Matrix[SlotIndex].Via != WaveModSource.None;

    /// <summary>Quelle ist das Pad (blau umrandet).</summary>
    public bool IsPadSource => WaveEditorViewModel.IsPadSource(_editor.Sound.Matrix[SlotIndex].Source);

    /// <summary>Nach „+ Modulation“ oder einem Klick auf eine Verbindung hervorgehoben.</summary>
    public bool IsHighlighted => _editor.HighlightedSlot == SlotIndex;

    /// <summary>Farbe der Quelle.</summary>
    public string ColorKey => WaveEditorViewModel.SourceColorKey(_editor.Sound.Matrix[SlotIndex].Source);

    /// <summary>An/aus.</summary>
    public MonoToggleViewModel IsOn { get; }

    /// <summary>Quelle.</summary>
    public MonoChoiceViewModel Source { get; }

    /// <summary>Über-Quelle (steuert die Stärke).</summary>
    public MonoChoiceViewModel Via { get; }

    /// <summary>Ziel.</summary>
    public MonoChoiceViewModel Destination { get; }

    /// <summary>Stärke.</summary>
    public MonoKnobViewModel Amount { get; }

    /// <summary>Kurve.</summary>
    public MonoChoiceViewModel Curve { get; }

    /// <summary>Nach oben.</summary>
    public IRelayCommand MoveUpCommand { get; }

    /// <summary>Nach unten.</summary>
    public IRelayCommand MoveDownCommand { get; }

    /// <summary>Leeren.</summary>
    public IRelayCommand RemoveCommand { get; }

    internal void Refresh()
    {
        foreach (MonoControlViewModel control in (MonoControlViewModel[])[IsOn, Source, Via, Destination, Amount, Curve])
        {
            control.Refresh();
        }

        OnPropertyChanged(nameof(IsUsed));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(HasVia));
        OnPropertyChanged(nameof(IsPadSource));
        OnPropertyChanged(nameof(IsHighlighted));
        OnPropertyChanged(nameof(ColorKey));
        MoveUpCommand.NotifyCanExecuteChanged();
        MoveDownCommand.NotifyCanExecuteChanged();
        RemoveCommand.NotifyCanExecuteChanged();
    }
}

/// <summary>Eine Ecke des Morph-Modus von AF Wave.</summary>
public sealed class WaveMorphCornerViewModel : ObservableObject
{
    private readonly WaveEditorViewModel _editor;

    internal WaveMorphCornerViewModel(WaveEditorViewModel editor, int cornerIndex)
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

    /// <summary>Den Grundklang in diese Ecke legen.</summary>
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
/// Inhalte der Modulationsleiste von AF Wave: LFOs mit Zeichenfläche, Schritt-Modulator, Matrix mit 32 Plätzen,
/// Pad-Ziele (als Matrix-Plätze mit Pad-Quelle) und Morph-Ecken. Zuweisen per Ziehen und Ablegen legt einen
/// Matrix-Platz an.
/// </summary>
public sealed class WaveModulationViewModel : ObservableObject
{
    private readonly WaveEditorViewModel _editor;
    private IReadOnlyList<OrganPadAxisGroup>? _padAxisGroups;

    internal WaveModulationViewModel(WaveEditorViewModel editor)
    {
        _editor = editor;
        Lfos = [.. Enumerable.Range(0, WaveParameters.LfoCount).Select(index => new WaveLfoCardViewModel(editor, index))];
        Steps = new WaveStepEditorViewModel(editor);
        Slots = [.. Enumerable.Range(0, WaveParameters.MatrixSize).Select(index => new WaveMatrixSlotViewModel(editor, index))];
        PadAssignments = [.. Enumerable.Range(0, 9).Select(CreatePadAssignment)];
        Corners = [.. Enumerable.Range(0, 4).Select(index => new WaveMorphCornerViewModel(editor, index))];
        ClearCornersCommand = new RelayCommand(() => editor.Change("corner.clearAll", sound => sound.MorphCorners = new WaveParameters?[4]), () => Corners.Any(corner => corner.IsSet));
        PadSection = editor.Section("Wave_PadSettings",
        [
            editor.Choice("Mono_PadModeChoice", sound => (int)sound.PadMode, (sound, value) => sound.PadMode = (PadMode)value,
                Enum.GetValues<PadMode>().Length, index => editor.Text("Mono_PadMode_" + (PadMode)index), mergeKey: "pad.mode"),
            WaveEditorViewModel.When(editor.Knob("Mono_PadSpring", sound => sound.PadSpringMilliseconds, (sound, value) => sound.PadSpringMilliseconds = value,
                new MonoKnobScale(20.0, 3_000.0, true), editor.Milliseconds, mergeKey: "pad.spring"),
                sound => sound.PadReleaseBehavior != PadReleaseBehavior.Hold, "Poly_ReasonPadHolds", "Poly_FixPadSpring", sound => sound.PadReleaseBehavior = PadReleaseBehavior.SpringToCenter),
        ]);
    }

    /// <summary>Die vier LFOs.</summary>
    public IReadOnlyList<WaveLfoCardViewModel> Lfos { get; }

    /// <summary>Schritt-Modulator.</summary>
    public WaveStepEditorViewModel Steps { get; }

    /// <summary>Alle 32 Plätze der Matrix als feste Zeilen (Reiter „Matrix“, nur Experte).</summary>
    public IReadOnlyList<WaveMatrixSlotViewModel> Slots { get; }

    /// <summary>Pad-Verhalten.</summary>
    public MonoSectionViewModel PadSection { get; }

    /// <summary>Ziele der Pad-Achsen (je drei für X, Y, Z; als Matrix-Plätze gespeichert).</summary>
    public IReadOnlyList<MonoPadAssignmentViewModel> PadAssignments { get; }

    /// <summary>Pad-Ziele nach Achsen gruppiert.</summary>
    public IReadOnlyList<OrganPadAxisGroup> PadAxisGroups => _padAxisGroups ??=
        [.. Enumerable.Range(0, 3).Select(axis => new OrganPadAxisGroup(((PadAxis)axis).ToString(), [.. PadAssignments.Skip(axis * 3).Take(3)]))];

    /// <summary>Die vier Ecken des Morph-Modus.</summary>
    public IReadOnlyList<WaveMorphCornerViewModel> Corners { get; }

    /// <summary>Morph-Modus gewählt.</summary>
    public bool IsMorphMode => _editor.Sound.PadMode == PadMode.Morph;

    /// <summary>Alle Ecken leeren.</summary>
    public IRelayCommand ClearCornersCommand { get; }

    /// <summary>Weist eine Quelle einem Ziel zu (Ziehen und Ablegen); schon vorhanden: nichts tun.</summary>
    internal void Assign(WaveModSource source, WaveModDestination destination)
    {
        if (source == WaveModSource.None || destination == WaveModDestination.None
            || _editor.Sound.Matrix.Any(slot => slot.Source == source && slot.Destination == destination))
        {
            return;
        }

        int free = Array.FindIndex(_editor.Sound.Matrix, slot => !IsUsed(slot));
        if (free < 0)
        {
            _editor.ReportStatus(_editor.Text("Wave_MatrixFull"));
            return;
        }

        double amount = StartAmount(destination);
        _editor.Change("matrix.assign", sound =>
        {
            WaveModulationSlot slot = sound.Matrix[free];
            slot.IsEnabled = true;
            slot.Source = source;
            slot.Destination = destination;
            slot.Amount = amount;
            slot.Via = WaveModSource.None;
            slot.Curve = WaveModCurve.Linear;
        });
    }

    /// <summary>
    /// Startstärke einer per Ziehen angelegten Verbindung: Tonhöhe ein Viertel (= ±6 Halbtöne) statt der Hälfte, damit
    /// der erste Zug musikalisch bleibt.
    /// </summary>
    internal static double StartAmount(WaveModDestination destination)
        => destination is WaveModDestination.Pitch or WaveModDestination.PitchA or WaveModDestination.PitchB or WaveModDestination.PitchC ? 0.25 : 0.5;

    internal void ScaleSlot(int slotIndex, double factor)
        => _editor.Change("matrix" + slotIndex.ToString(CultureInfo.InvariantCulture) + ".amount",
            sound => sound.Matrix[slotIndex].Amount = Math.Clamp(Math.Round(sound.Matrix[slotIndex].Amount * factor, 2), -1.0, 1.0));

    internal void RemoveSlot(int slotIndex)
        => _editor.Change("matrix.remove", sound => sound.Matrix[slotIndex] = new WaveModulationSlot());

    internal void MoveSlot(int slotIndex, int direction)
    {
        int target = slotIndex + direction;
        if ((uint)target >= WaveParameters.MatrixSize)
        {
            return;
        }

        _editor.Change("matrix.move", sound => (sound.Matrix[slotIndex], sound.Matrix[target]) = (sound.Matrix[target], sound.Matrix[slotIndex]));
    }

    /// <summary>Legt den Grundklang in eine Ecke.</summary>
    internal void StoreCorner(int cornerIndex)
    {
        WaveParameters snapshot = _editor.Sound.Clone();
        snapshot.PadMode = PadMode.Assign;
        snapshot.MorphCorners = new WaveParameters?[4];
        _editor.Change("corner.store", sound => sound.MorphCorners[cornerIndex] = snapshot);
    }

    internal void Refresh()
    {
        foreach (WaveLfoCardViewModel lfo in Lfos)
        {
            lfo.Refresh();
        }

        Steps.Refresh();
        foreach (WaveMatrixSlotViewModel slot in Slots)
        {
            slot.Refresh();
        }

        foreach (MonoPadAssignmentViewModel assignment in PadAssignments)
        {
            assignment.Refresh();
        }

        foreach (WaveMorphCornerViewModel corner in Corners)
        {
            corner.Refresh();
        }

        PadSection.Refresh();
        ClearCornersCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(IsMorphMode));
    }

    internal static bool IsUsed(WaveModulationSlot slot) => slot.Source != WaveModSource.None || slot.Destination != WaveModDestination.None;

    private static WaveModSource PadSource(PadAxis axis) => axis switch
    {
        PadAxis.X => WaveModSource.PadX,
        PadAxis.Y => WaveModSource.PadY,
        _ => WaveModSource.PadZ,
    };

    // Platz der n-ten Zuweisung einer Achse (−1 = keiner).
    private static int PadSlot(WaveParameters sound, PadAxis axis, int place)
    {
        WaveModSource source = PadSource(axis);
        int found = -1;
        for (int index = 0; index < sound.Matrix.Length; index++)
        {
            if (sound.Matrix[index].Source == source && ++found == place)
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
        WaveEditorViewModel editor = _editor;
        MonoChoiceViewModel destination = new(editor, "Mono_Destination",
            sound => PadSlot((WaveParameters)sound, axis, place) is int slot and >= 0 ? (int)((WaveParameters)sound).Matrix[slot].Destination : 0,
            (sound, value) =>
            {
                WaveParameters wave = (WaveParameters)sound;
                int slot = PadSlot(wave, axis, place);
                WaveModDestination chosen = (WaveModDestination)value;
                if (chosen == WaveModDestination.None)
                {
                    if (slot >= 0)
                    {
                        wave.Matrix[slot] = new WaveModulationSlot();
                    }

                    return;
                }

                if (slot < 0)
                {
                    slot = Array.FindIndex(wave.Matrix, candidate => !IsUsed(candidate));
                    if (slot < 0)
                    {
                        return;
                    }

                    wave.Matrix[slot] = new WaveModulationSlot { Source = PadSource(axis), Amount = 1.0 };
                }

                wave.Matrix[slot].Destination = chosen;
                if (wave.Matrix[slot].Amount == 0.0)
                {
                    wave.Matrix[slot].Amount = 1.0;
                }
            },
            WaveEditorViewModel.EnumCount<WaveModDestination>(), index => editor.DestinationName((WaveModDestination)index), MonoControlLevel.Standard,
            "Help_Wave_PadAssignment", null, prefix + "destination");
        MonoKnobViewModel amount = new(editor, "Mono_Amount",
            sound => PadSlot((WaveParameters)sound, axis, place) is int slot and >= 0 ? ((WaveParameters)sound).Matrix[slot].Amount : 0.0,
            (sound, value) =>
            {
                WaveParameters wave = (WaveParameters)sound;
                if (PadSlot(wave, axis, place) is int slot and >= 0)
                {
                    wave.Matrix[slot].Amount = value;
                }
            },
            new MonoKnobScale(-1.0, 1.0, Step: 0.01), editor.SignedPercent, MonoControlLevel.Standard, "Help_Wave_PadAssignment", null, prefix + "amount");
        return new MonoPadAssignmentViewModel(assignmentIndex, destination, amount);
    }
}
