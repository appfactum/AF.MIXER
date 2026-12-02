using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Eine Stufe der Hüllkurve eines Operators (Rate 0–99 = Tempo, Pegel 0–99).</summary>
public sealed class FmEnvelopeStageViewModel : ObservableObject
{
    private readonly FmOperatorDisplayViewModel _operator;
    private readonly int _stageIndex;

    internal FmEnvelopeStageViewModel(FmOperatorDisplayViewModel op, int stageIndex)
    {
        _operator = op;
        _stageIndex = stageIndex;
    }

    /// <summary>„1“ bis „4“.</summary>
    public string Label => (_stageIndex + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>Rate 0–99 (99 = sofort).</summary>
    public double Rate
    {
        get => _operator.Settings.Rates[_stageIndex];
        set => _operator.ChangeEnvelope("rate" + Label, op => op.Rates[_stageIndex] = (int)Math.Round(Math.Clamp(value, 0.0, 99.0)));
    }

    /// <summary>Pegel 0–99.</summary>
    public double Level
    {
        get => _operator.Settings.Levels[_stageIndex];
        set => _operator.ChangeEnvelope("level" + Label, op => op.Levels[_stageIndex] = (int)Math.Round(Math.Clamp(value, 0.0, 99.0)));
    }

    /// <summary>Setzt Rate und Pegel zusammen (Ziehen eines Punkts) – ein Rückgängig-Schritt pro Zug.</summary>
    public void SetRateAndLevel(double rate, double level)
        => _operator.ChangeEnvelope("point" + Label, op =>
        {
            op.Rates[_stageIndex] = (int)Math.Round(Math.Clamp(rate, 0.0, 99.0));
            op.Levels[_stageIndex] = (int)Math.Round(Math.Clamp(level, 0.0, 99.0));
        });

    internal void Refresh()
    {
        OnPropertyChanged(nameof(Rate));
        OnPropertyChanged(nameof(Level));
    }
}

/// <summary>
/// Großes Bild eines Operators im Detailfeld: die DX7-Hüllkurve zum Ziehen (waagerecht die Rate, senkrecht der Pegel), die
/// Rolle im Algorithmus („Träger“, „Mod → OP 1“) und Solo zum Abhören. Gesperrt, solange der Operator aus oder nicht
/// verschaltet ist.
/// </summary>
public sealed class FmOperatorDisplayViewModel : ObservableObject
{
    private readonly FmEditorViewModel _editor;

    internal FmOperatorDisplayViewModel(FmEditorViewModel editor, int number)
    {
        _editor = editor;
        Number = number;
        EnvelopeStages = [.. Enumerable.Range(0, 4).Select(stageIndex => new FmEnvelopeStageViewModel(this, stageIndex))];
        ToggleSoloCommand = new RelayCommand(() => editor.ToggleSolo(this));
    }

    /// <summary>Nummer 1–8.</summary>
    public int Number { get; }

    /// <summary>Werte des Operators, wie die Regler sie zeigen.</summary>
    public FmOperatorSettings Settings => _editor.ShownSound.Operator(Number);

    /// <summary>Die vier Stufen der Hüllkurve.</summary>
    public IReadOnlyList<FmEnvelopeStageViewModel> EnvelopeStages { get; }

    /// <summary>Kennung der Form (die Anzeige zeichnet neu, wenn sie sich ändert).</summary>
    public string EnvelopeSignature => FmEnvelopeShape.PreviewPath(Settings.Rates, Settings.Levels, 100.0, 40.0);

    /// <summary>„R 95 50 35 78 · L 99 75 0 0“.</summary>
    public string EnvelopeText => "R " + string.Join(" ", Settings.Rates) + " · L " + string.Join(" ", Settings.Levels);

    /// <summary>Hörbar (Träger).</summary>
    public bool IsCarrier => Settings.IsCarrier;

    /// <summary>Wirkt: an und (bei OP 7 und 8) verschaltet.</summary>
    public bool IsActive => Settings.IsEnabled && (Number <= 6 || FmEditorViewModel.IsWired(_editor.ShownSound, Number));

    /// <summary>Gesperrt (Bild gedimmt, nicht zu ziehen).</summary>
    public bool IsLocked => !IsActive;

    /// <summary>Etikett im Feld: „TRÄGER“ oder „MOD“ (leer, solange der Operator nicht wirkt).</summary>
    public string RoleTag => !IsActive ? string.Empty : _editor.Text(IsCarrier ? "Fm_TagCarrier" : "Fm_TagModulator");

    /// <summary>Rolle im Kopf: „Träger“ bzw. „Mod → OP 1“ (alle Ziele).</summary>
    public string RouteText
    {
        get
        {
            if (IsCarrier)
            {
                return _editor.Text("Fm_TagCarrier");
            }

            int[] targets = Targets();
            return targets.Length == 0 ? _editor.Text("Fm_TagUnused")
                : _editor.Text("Fm_TagModulator") + " → " + string.Join(", ", targets.Select(target => "OP " + target.ToString(CultureInfo.InvariantCulture)));
        }
    }

    /// <summary>Gerade allein zu hören.</summary>
    public bool IsSoloed => ReferenceEquals(_editor.SoloOperator, this);

    /// <summary>Nur diesen Operator hören (bis zum nächsten Klick oder Schließen des Fensters).</summary>
    public IRelayCommand ToggleSoloCommand { get; }

    /// <summary>Zeile über dem Detailfeld: „Modulator von OP 1 · Ratio 14,00 · Sinus“.</summary>
    internal string Describe()
    {
        FmOperatorSettings op = Settings;
        string frequency = op.IsFixedFrequency
            ? FmKnobScales.FormatHertz(op.FixedFrequencyHz, _editor.Culture)
            : string.Format(_editor.Culture, _editor.Text("Fm_DescRatio"), op.Ratio.ToString("0.00", _editor.Culture));
        string role = IsCarrier ? _editor.Text("Fm_DescCarrier")
            : Targets() is { Length: > 0 } targets ? string.Format(_editor.Culture, _editor.Text("Fm_DescModulatorOf"), string.Join(", ", targets.Select(target => "OP " + target.ToString(CultureInfo.InvariantCulture))))
            : _editor.Text("Fm_DescUnused");
        string text = role + " · " + frequency + " · " + _editor.Text("FmWave_" + op.Waveform);
        if (_editor.IsExpert && op.Mode != FmOperatorMode.FrequencyModulation)
        {
            text += " · " + _editor.Text("FmMode_" + op.Mode);
        }

        return text;
    }

    /// <summary>Ändert die Hüllkurve (wie die Regler: mit herausgerechnetem Ausklang der Karte).</summary>
    internal void ChangeEnvelope(string mergeKey, Action<FmOperatorSettings> apply)
    {
        if (IsActive)
        {
            _editor.ChangeShown("op" + Number.ToString(CultureInfo.InvariantCulture) + "." + mergeKey, sound => apply(sound.Operator(Number)));
        }
    }

    internal void Refresh()
    {
        foreach (FmEnvelopeStageViewModel stage in EnvelopeStages)
        {
            stage.Refresh();
        }

        OnPropertyChanged(string.Empty);
    }

    // Operatoren, die dieser moduliert.
    private int[] Targets() => [.. Enumerable.Range(1, FmPatch.OperatorCount).Where(target => target != Number && _editor.ShownSound.ModulationDepth(Number, target) > 0.0)];
}

/// <summary>
/// Großes Bild des Algorithmus im Detailfeld: Diagramm (Träger auf der Ausgangslinie, Modulatoren darüber; Klick wählt den
/// Operator), Vorlage mit ◂ ▸ (DX7 1–32 und zwölf für acht Operatoren) und im Experten-Modus die 8 × 8-Verschaltung zum
/// Klicken (Zeile moduliert Spalte).
/// </summary>
public sealed class FmAlgorithmDisplayViewModel : ObservableObject
{
    private readonly FmEditorViewModel _editor;
    private bool _isWiringShown;

    internal FmAlgorithmDisplayViewModel(FmEditorViewModel editor)
    {
        _editor = editor;
        PreviousCommand = new RelayCommand(() => Step(-1));
        NextCommand = new RelayCommand(() => Step(+1));
        SelectOperatorCommand = new RelayCommand<int>(editor.SelectOperator);
        MatrixCells = [.. Enumerable.Range(1, FmPatch.OperatorCount)
            .SelectMany(modulator => Enumerable.Range(1, FmPatch.OperatorCount).Select(target => new FmMatrixCellViewModel(editor, modulator, target)))];
    }

    /// <summary>Passende Vorlage (null = frei verschaltet).</summary>
    public FmAlgorithm? Matching => FmAlgorithms.Matching(_editor.ShownSound);

    /// <summary>Name der Vorlage („DX7-Algorithmus 5“, „Zwei Viererstapel“) oder „Frei verschaltet“.</summary>
    public string Name => Matching is { } algorithm ? algorithm.Name.ForCulture(_editor.Culture) : _editor.Text("FmEditor_FreeRouting");

    /// <summary>Kurzname im Feld („DX7 5“, „Vier Paare“, „Frei“).</summary>
    public string ShortName => Matching switch
    {
        { OperatorCount: 6 } dx7 => "DX7 " + dx7.Identifier[(dx7.Identifier.IndexOf('.', StringComparison.Ordinal) + 1)..],
        { } eight => eight.Name.ForCulture(_editor.Culture),
        _ => _editor.Text("Fm_Free"),
    };

    /// <summary>„3 Träger“.</summary>
    public string CarrierText => string.Format(_editor.Culture, _editor.Text("Fm_CarrierCount"), _editor.ShownSound.Operators.Count(op => op.IsCarrier && op.IsEnabled));

    /// <summary>Vorige Vorlage.</summary>
    public IRelayCommand PreviousCommand { get; }

    /// <summary>Nächste Vorlage.</summary>
    public IRelayCommand NextCommand { get; }

    /// <summary>Alle Vorlagen: DX7 1–32 und die für acht Operatoren.</summary>
    public IReadOnlyList<MenuEntryViewModel> Menu
    {
        get
        {
            FmAlgorithm? current = Matching;
            MenuEntryViewModel Entry(FmAlgorithm algorithm)
                => MenuEntryViewModel.Item(algorithm.Name.ForCulture(_editor.Culture), new RelayCommand(() => Apply(algorithm)), ReferenceEquals(algorithm, current));
            return
            [
                MenuEntryViewModel.Submenu(_editor.Text("FmEditor_Dx7Algorithms"), [.. FmAlgorithms.All.Where(algorithm => algorithm.OperatorCount == 6).Select(Entry)]),
                MenuEntryViewModel.Submenu(_editor.Text("FmEditor_EightOperatorAlgorithms"), [.. FmAlgorithms.EightOperator.Select(Entry)]),
            ];
        }
    }

    /// <summary>Knoten des Diagramms (der Operator im Detailfeld hervorgehoben).</summary>
    public IReadOnlyList<FmDiagramNode> DiagramNodes => FmDiagramLayout.Nodes(_editor.ShownSound, _editor.SelectedOperatorNumber);

    /// <summary>Verbindungen des Diagramms (mit der Rückkopplung).</summary>
    public IReadOnlyList<FmDiagramEdge> DiagramEdges => FmDiagramLayout.Edges(_editor.ShownSound);

    /// <summary>Wählt einen Operator (Klick im Diagramm).</summary>
    public IRelayCommand<int> SelectOperatorCommand { get; }

    /// <summary>Verschaltung 8 × 8 (Zeile = Modulator; Experte).</summary>
    public IReadOnlyList<FmMatrixCellViewModel> MatrixCells { get; }

    /// <summary>Die Verschaltung zum Klicken gibt es (Experte).</summary>
    public bool ShowsMatrix => _editor.IsExpert;

    /// <summary>Statt des Diagramms die Verschaltung 8 × 8 zeigen (Umschalter im Bild, Experte).</summary>
    public bool IsWiringShown
    {
        get => _isWiringShown && ShowsMatrix;
        set
        {
            if (SetProperty(ref _isWiringShown, value))
            {
                OnPropertyChanged(nameof(ShowsDiagram));
            }
        }
    }

    /// <summary>Das Diagramm zeigen (sonst die Verschaltung).</summary>
    public bool ShowsDiagram => !IsWiringShown;

    /// <summary>Zeile über dem Detailfeld: „Drei Paare · Träger 1, 3, 5 · Rückkopplung OP 6“.</summary>
    internal string Describe()
    {
        FmPatch sound = _editor.ShownSound;
        string carriers = string.Join(", ", Enumerable.Range(1, FmPatch.OperatorCount).Where(number => sound.Operator(number).IsCarrier && sound.Operator(number).IsEnabled)
            .Select(number => number.ToString(CultureInfo.InvariantCulture)));
        string text = Name + " · " + string.Format(_editor.Culture, _editor.Text("Fm_DescCarriers"), carriers);
        return sound.FeedbackAmount > 0.0
            ? text + " · " + string.Format(_editor.Culture, _editor.Text("Fm_DescFeedback"), sound.FeedbackSource, sound.FeedbackTarget)
            : text;
    }

    internal void Refresh()
    {
        foreach (FmMatrixCellViewModel cell in MatrixCells)
        {
            cell.Refresh();
        }

        OnPropertyChanged(string.Empty);
    }

    private void Apply(FmAlgorithm algorithm) => _editor.ChangeShown("algorithm", algorithm.ApplyTo);

    private void Step(int direction)
    {
        IReadOnlyList<FmAlgorithm> all = FmAlgorithms.All;
        FmAlgorithm? current = Matching ?? FmAlgorithms.Find(_editor.ShownSound.AlgorithmIdentifier);
        int index = current is null ? (direction > 0 ? -1 : 0) : all.ToList().IndexOf(current);
        Apply(all[((index + direction) % all.Count + all.Count) % all.Count]);
    }
}

/// <summary>Eine Zelle der Verschaltung: Zeile = Modulator, Spalte = Ziel. Klick schaltet, das Mausrad ändert die Tiefe.</summary>
public sealed class FmMatrixCellViewModel : ObservableObject
{
    private readonly FmEditorViewModel _editor;

    internal FmMatrixCellViewModel(FmEditorViewModel editor, int modulator, int target)
    {
        _editor = editor;
        Modulator = modulator;
        Target = target;
        ToggleCommand = new RelayCommand(() => Depth = Depth > 0.0 ? 0.0 : 1.0);
    }

    /// <summary>Modulator (Zeile).</summary>
    public int Modulator { get; }

    /// <summary>Ziel (Spalte).</summary>
    public int Target { get; }

    /// <summary>Tiefe 0 … 2 (0 = keine Verbindung).</summary>
    public double Depth
    {
        get => _editor.ShownSound.ModulationDepth(Modulator, Target);
        set => _editor.Change("depth." + Modulator.ToString(CultureInfo.InvariantCulture) + Target.ToString(CultureInfo.InvariantCulture),
            sound => sound.SetModulationDepth(Modulator, Target, Math.Round(value, 2)));
    }

    /// <summary>Verbindung besteht.</summary>
    public bool IsActive => Depth > 0.0;

    /// <summary>Selbstmodulation (auf der Diagonalen).</summary>
    public bool IsDiagonal => Modulator == Target;

    /// <summary>Wert des vorigen Samples (Ziel hat keine kleinere Nummer als der Modulator).</summary>
    public bool IsDelayed => Target >= Modulator;

    /// <summary>„0,85“, leer ohne Verbindung.</summary>
    public string DepthText => IsActive ? Depth.ToString("0.00", _editor.Culture) : string.Empty;

    /// <summary>Deckkraft der Füllung (stärkere Verbindung = kräftiger).</summary>
    public double FillOpacity => IsActive ? 0.25 + (0.75 * Math.Min(1.0, Depth / FmPatch.MaximumModulationDepth * 1.5)) : 0.0;

    /// <summary>Verbindung an/aus (Klick).</summary>
    public IRelayCommand ToggleCommand { get; }

    /// <summary>Tiefe in Schritten ändern (Mausrad: ±0,05).</summary>
    public void Nudge(int steps) => Depth = Math.Clamp(Depth + (steps * 0.05), 0.0, FmPatch.MaximumModulationDepth);

    internal void Refresh()
    {
        OnPropertyChanged(nameof(Depth));
        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(DepthText));
        OnPropertyChanged(nameof(FillOpacity));
    }
}

/// <summary>Ein Platz der Modulationsmatrix: Quelle × Steuerquelle → Ziel, Stärke in der Einheit des Ziels.</summary>
public sealed class FmMatrixSlotViewModel : ObservableObject
{
    private readonly FmEditorViewModel _editor;

    internal FmMatrixSlotViewModel(FmEditorViewModel editor, int slotIndex)
    {
        _editor = editor;
        SlotIndex = slotIndex;
        string prefix = "slot" + slotIndex.ToString(CultureInfo.InvariantCulture) + ".";
        FmModulationSlot Slot(FmPatch sound) => sound.ModulationSlots[slotIndex];
        FmModulationSource[] sources = Enum.GetValues<FmModulationSource>();
        FmModulationDestination[] destinations = Enum.GetValues<FmModulationDestination>();
        Source = editor.Choice("Fm_SlotSource", sound => (int)Slot(sound).Source, (sound, value) =>
            {
                FmModulationSlot slot = Slot(sound);
                slot.Source = sources[value];
                if (slot.Amount == 0.0 && slot.Source != FmModulationSource.None && slot.Destination != FmModulationDestination.None)
                {
                    slot.Amount = FmEditorViewModel.DefaultAmount(slot.Destination);
                }
            }, sources.Length, index => editor.SourceName(sources[index]), helpKey: "Help_FmSlotSource", mergeKey: prefix + "source");
        Via = editor.Choice("Fm_SlotVia", sound => (int)Slot(sound).Via, (sound, value) => Slot(sound).Via = sources[value], sources.Length,
            index => index == 0 ? "—" : editor.SourceName(sources[index]), helpKey: "Help_FmSlotVia", mergeKey: prefix + "via");
        Destination = editor.Choice("Fm_SlotDestination", sound => (int)Slot(sound).Destination, (sound, value) =>
            {
                FmModulationSlot slot = Slot(sound);
                slot.Destination = destinations[value];
                if (slot.Amount == 0.0 && slot.Destination != FmModulationDestination.None)
                {
                    slot.Amount = FmEditorViewModel.DefaultAmount(slot.Destination);
                }
            }, destinations.Length, index => editor.DestinationName(destinations[index]), helpKey: "Help_FmSlotDestination", mergeKey: prefix + "destination");
        Amount = editor.Knob("Fm_SlotAmount", sound => Slot(sound).Amount, (sound, value) => Slot(sound).Amount = value, new MonoKnobScale(-1.0, 1.0, Step: 0.005),
            value => editor.AmountText(editor.ShownSound.ModulationSlots[slotIndex].Destination, value), helpKey: "Help_FmSlotAmount", mergeKey: prefix + "amount");
        RemoveCommand = new RelayCommand(() => editor.RemoveSlot(slotIndex), () => IsUsed);
    }

    /// <summary>0 … 15.</summary>
    public int SlotIndex { get; }

    /// <summary>„1“ … „16“.</summary>
    public string Number => (SlotIndex + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>Quelle oder Ziel gesetzt.</summary>
    public bool IsUsed => FmEditorViewModel.IsUsed(Settings);

    /// <summary>Weder Quelle noch Ziel (gedimmt, „frei“).</summary>
    public bool IsEmpty => !IsUsed;

    /// <summary>Der Platz wirkt (Quelle, Ziel, Stärke).</summary>
    public bool IsActive => Settings.IsActive;

    /// <summary>Eine zweite Quelle skaliert die Stärke.</summary>
    public bool HasVia => Settings.Via != FmModulationSource.None;

    /// <summary>Quelle ist das Pad (blau umrandet).</summary>
    public bool IsPadSource => FmEditorViewModel.IsPadSource(Settings.Source);

    /// <summary>Nach „+ Modulation“ oder einem Klick auf eine Verbindung hervorgehoben.</summary>
    public bool IsHighlighted => _editor.HighlightedSlot == SlotIndex;

    /// <summary>Farbe der Quelle.</summary>
    public string ColorKey => FmEditorViewModel.SourceColorKey(Settings.Source);

    /// <summary>Quelle.</summary>
    public MonoChoiceViewModel Source { get; }

    /// <summary>Steuerquelle (skaliert die Stärke, z. B. Mod-Rad).</summary>
    public MonoChoiceViewModel Via { get; }

    /// <summary>Ziel.</summary>
    public MonoChoiceViewModel Destination { get; }

    /// <summary>Stärke.</summary>
    public MonoKnobViewModel Amount { get; }

    /// <summary>Leeren.</summary>
    public IRelayCommand RemoveCommand { get; }

    private FmModulationSlot Settings => _editor.ShownSound.ModulationSlots[SlotIndex];

    internal void Refresh()
    {
        foreach (MonoControlViewModel control in (MonoControlViewModel[])[Source, Via, Destination, Amount])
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
        RemoveCommand.NotifyCanExecuteChanged();
    }
}

/// <summary>Eine Ecke des Morph-Modus (wie das Morph-Quadrat des FM8): ein ganzer Klang.</summary>
public sealed class FmMorphCornerViewModel : ObservableObject
{
    private readonly FmEditorViewModel _editor;

    internal FmMorphCornerViewModel(FmEditorViewModel editor, int cornerIndex)
    {
        _editor = editor;
        CornerIndex = cornerIndex;
        StoreCommand = new RelayCommand(() => editor.StoreMorphCorner(cornerIndex));
        ClearCommand = new RelayCommand(() => editor.ClearMorphCorner(cornerIndex), () => IsSet);
    }

    /// <summary>0 = links unten, 1 = rechts unten, 2 = links oben, 3 = rechts oben.</summary>
    public int CornerIndex { get; }

    /// <summary>„Links unten“.</summary>
    public string Title => _editor.Text("Mono_Corner" + CornerIndex.ToString(CultureInfo.InvariantCulture));

    /// <summary>Die Ecke hat einen Klang.</summary>
    public bool IsSet => _editor.Patch.MorphCorners[CornerIndex] is not null;

    /// <summary>Name des Klangs in der Ecke oder „leer“.</summary>
    public string SoundText => _editor.Patch.MorphCorners[CornerIndex] is { } corner
        ? (string.IsNullOrWhiteSpace(corner.Name) ? _editor.Text("Mono_CornerSet") : corner.Name)
        : _editor.Text("Mono_CornerEmpty");

    /// <summary>Den aktuellen Klang in diese Ecke legen.</summary>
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
/// Kleine Bilder des FM-Synth, aus den Reglern berechnet: je Operator die Welle unter ihrer Hüllkurve, der Algorithmus als
/// Stapel je Träger, der Frequenzgang des Filters, Ausgang und Stimmen, die Hüllkurven und LFO-Formen der Leiste.
/// </summary>
internal static class FmModuleVisuals
{
    private const int LinePoints = 96;

    /// <summary>Welle des Operators unter seiner Hüllkurve (aus: flache Linie).</summary>
    internal static ModuleVisualData Operator(FmOperatorSettings op)
    {
        if (!op.IsEnabled)
        {
            return Line(_ => 0.5, hasCenterLine: true);
        }

        IReadOnlyList<(double Seconds, int Level)> points = FmEnvelopeShape.Points(op.Rates, op.Levels, 0.3);
        double total = Math.Max(1e-6, Math.Sqrt(points[^1].Seconds));
        double Envelope(double x)
        {
            double seconds = Math.Pow(x * total, 2.0);
            for (int index = 1; index < points.Count; index++)
            {
                if (seconds <= points[index].Seconds)
                {
                    double span = Math.Max(1e-9, points[index].Seconds - points[index - 1].Seconds);
                    double t = (seconds - points[index - 1].Seconds) / span;
                    return (points[index - 1].Level + ((points[index].Level - points[index - 1].Level) * t)) / 99.0;
                }
            }

            return points[^1].Level / 99.0;
        }

        return Line(x => 0.5 + (0.45 * Envelope(x) * Wave(op.Waveform, x * 8.0)), hasCenterLine: true);
    }

    /// <summary>Algorithmus als Balken: je Träger die Zahl der Operatoren in seinem Stapel.</summary>
    internal static ModuleVisualData Algorithm(FmPatch sound)
    {
        List<double> bars = [];
        for (int number = 1; number <= FmPatch.OperatorCount; number++)
        {
            if (sound.Operator(number).IsCarrier && sound.Operator(number).IsEnabled)
            {
                bars.Add(StackSize(sound, number, new bool[FmPatch.OperatorCount + 1]) / 6.0);
            }
        }

        return ModuleVisualData.BarsOf(bars.Count == 0 ? [0.0] : bars);
    }

    /// <summary>Frequenzgang des Filters (aus: gerade Linie).</summary>
    internal static ModuleVisualData Filter(FmFilterSettings filter)
    {
        double damping = 2.0 - (1.96 * filter.Resonance);
        return Line(x =>
        {
            double frequency = 20.0 * Math.Pow(1_000.0, x);
            double decibels = filter.Type == FmFilterType.Off ? 0.0
                : 20.0 * Math.Log10(Math.Max(1e-6, FmFilterResponse.Magnitude(filter.Type, frequency / filter.CutoffHz, damping)));
            return (Math.Clamp(decibels, -36.0, 18.0) + 36.0) / 54.0;
        });
    }

    /// <summary>Ausgang: Lautstärke, Vintage, Unisono.</summary>
    internal static ModuleVisualData Output(FmPatch sound)
        => ModuleVisualData.BarsOf([(sound.VolumeDecibels + 24.0) / 36.0, sound.VintageAmount, sound.UnisonVoices / 8.0]);

    /// <summary>Tonhöhen-Hüllkurve (Mitte = keine Verstimmung).</summary>
    internal static ModuleVisualData PitchEnvelope(FmPatch sound)
    {
        IReadOnlyList<(double Seconds, int Level)> points = FmEnvelopeShape.Points(sound.PitchRates, sound.PitchLevels, 0.3);
        double total = Math.Max(1e-6, Math.Sqrt(points[^1].Seconds));
        return ModuleVisualData.Line([.. points.Select(point => new VisualPoint(Math.Sqrt(point.Seconds) / total, point.Level / 99.0))], hasCenterLine: true);
    }

    /// <summary>Modulations-Hüllkurve: Verzögerung, Anstieg, Halten, Abfall, Haltepegel, Ausklang.</summary>
    internal static ModuleVisualData ModEnvelope(FmEnvelopeSettings envelope)
    {
        double[] times = [envelope.DelaySeconds, envelope.AttackSeconds, envelope.HoldSeconds, envelope.DecaySeconds, 0.5, envelope.ReleaseSeconds];
        double[] scaled = [.. times.Select(seconds => Math.Sqrt(Math.Max(0.0, seconds)))];
        double total = Math.Max(1e-6, scaled.Sum());
        double[] levels = [0.0, 0.0, 1.0, 1.0, envelope.Sustain, envelope.Sustain, 0.0];
        List<VisualPoint> points = [new(0.0, 0.0)];
        double x = 0.0;
        for (int index = 0; index < scaled.Length; index++)
        {
            x += scaled[index] / total;
            points.Add(new VisualPoint(x, levels[index + 1]));
        }

        return ModuleVisualData.Line(points, fillsArea: true);
    }

    /// <summary>LFO 2 oder 3: zwei Perioden, mit Verzögerung und Einblenden.</summary>
    internal static ModuleVisualData Lfo(FmLfoSettings lfo)
    {
        double delay = Math.Min(0.4, (lfo.DelaySeconds + lfo.FadeSeconds) / 10.0);
        double fade = Math.Min(0.4, lfo.FadeSeconds / 10.0);
        return Line(x =>
        {
            if (x < delay - fade)
            {
                return 0.5;
            }

            double gain = fade > 0.0 ? Math.Clamp((x - (delay - fade)) / fade, 0.0, 1.0) : 1.0;
            return 0.5 + (0.42 * gain * LfoShape(lfo.Waveform, ((x - delay) * 3.0) + lfo.StartPhase));
        }, hasCenterLine: true);
    }

    /// <summary>LFO 1 wie beim DX7: Welle 0–5, Verzögerung 0–99.</summary>
    internal static ModuleVisualData Dx7Lfo(FmPatch sound)
    {
        FmLfoWaveform waveform = sound.LfoWaveform switch
        {
            0 => FmLfoWaveform.Triangle,
            1 => FmLfoWaveform.SawDown,
            2 => FmLfoWaveform.SawUp,
            3 => FmLfoWaveform.Square,
            5 => FmLfoWaveform.SampleAndHold,
            _ => FmLfoWaveform.Sine,
        };
        double delay = sound.LfoDelay / 99.0 * 0.4;
        return Line(x => x < delay ? 0.5 : 0.5 + (0.42 * Math.Clamp((x - delay) / 0.12, 0.0, 1.0) * LfoShape(waveform, (x - delay) * 4.0)), hasCenterLine: true);
    }

    private static ModuleVisualData Line(Func<double, double> y, bool fillsArea = false, bool hasCenterLine = false)
        => ModuleVisualData.Line([.. Enumerable.Range(0, LinePoints).Select(index =>
        {
            double x = index / (double)(LinePoints - 1);
            return new VisualPoint(x, Math.Clamp(y(x), 0.0, 1.0));
        })], null, fillsArea, hasCenterLine);

    // Grundwelle −1 … +1 an der Phase (in Perioden).
    private static double Wave(FmWaveform waveform, double phase)
    {
        double p = phase - Math.Floor(phase);
        double sine = Math.Sin(2.0 * Math.PI * p);
        return waveform switch
        {
            FmWaveform.Sine12Bit => Math.Round(sine * 8.0) / 8.0,
            FmWaveform.Sine8Bit => Math.Round(sine * 3.0) / 3.0,
            FmWaveform.Triangle => 1.0 - (4.0 * Math.Abs(p - 0.5)),
            FmWaveform.Saw or FmWaveform.SpectralAll => (2.0 * p) - 1.0,
            FmWaveform.Square or FmWaveform.SpectralOdd => p < 0.5 ? 1.0 : -1.0,
            FmWaveform.SpectralResonant => 0.6 * (sine + (0.6 * Math.Sin(2.0 * Math.PI * p * 5.0))),
            FmWaveform.Additive12 => 0.7 * (sine + Math.Sin(4.0 * Math.PI * p)),
            FmWaveform.Additive13 => 0.7 * (sine + Math.Sin(6.0 * Math.PI * p)),
            FmWaveform.Additive15 => 0.7 * (sine + Math.Sin(10.0 * Math.PI * p)),
            FmWaveform.Additive12345 => 0.4 * Enumerable.Range(1, 5).Sum(harmonic => Math.Sin(2.0 * Math.PI * p * harmonic)),
            FmWaveform.Noise => Noise(phase * 12.0),
            FmWaveform.NoiseSampleAndHold => Noise(Math.Floor(phase * 2.0)),
            _ => sine,
        };
    }

    private static double LfoShape(FmLfoWaveform waveform, double phase)
    {
        double p = phase - Math.Floor(phase);
        return waveform switch
        {
            FmLfoWaveform.Triangle => 1.0 - (4.0 * Math.Abs(p - 0.5)),
            FmLfoWaveform.SawUp => (2.0 * p) - 1.0,
            FmLfoWaveform.SawDown => 1.0 - (2.0 * p),
            FmLfoWaveform.Square => p < 0.5 ? 1.0 : -1.0,
            FmLfoWaveform.SampleAndHold => Noise(Math.Floor(phase * 2.0)),
            FmLfoWaveform.SmoothRandom => Math.Sin(2.0 * Math.PI * phase * 0.7) * Math.Cos(2.0 * Math.PI * phase * 0.31),
            _ => Math.Sin(2.0 * Math.PI * p),
        };
    }

    // Feste Pseudo-Zufallswerte −1 … +1 (das Bild bleibt beim Neuzeichnen gleich).
    private static double Noise(double position)
    {
        double value = Math.Sin(Math.Floor(position) * 12.9898) * 43_758.5453;
        return ((value - Math.Floor(value)) * 2.0) - 1.0;
    }

    // Zahl der Operatoren im Stapel über einem Operator (er selbst und alle, die ihn mittelbar modulieren).
    private static int StackSize(FmPatch sound, int number, bool[] visited)
    {
        if (visited[number])
        {
            return 0;
        }

        visited[number] = true;
        int size = 1;
        for (int modulator = 1; modulator <= FmPatch.OperatorCount; modulator++)
        {
            if (modulator != number && sound.ModulationDepth(modulator, number) > 0.0 && sound.Operator(modulator).IsEnabled)
            {
                size += StackSize(sound, modulator, visited);
            }
        }

        return size;
    }
}
