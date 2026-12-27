using System.Globalization;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

// Bausteine der kompakten Instrument-Oberfläche (zuerst AF Poly, später alle eigenen Instrumente): Signalweg aus
// Modulen mit je zwei Hauptreglern und einem kleinen Bild, ein Detailfeld mit allen Reglern des gewählten Moduls und
// eine Modulationsleiste mit Reitern. Die Instrumente liefern nur noch Inhalte (Kästen, Bilder, Ziele).

/// <summary>Eine Quelle, die man auf einen Regler ziehen kann (LFO, Hüllkurve, Mod-Rad …).</summary>
public interface IModulationDragSource
{
    /// <summary>Name der Quelle („LFO 1“).</summary>
    string Name { get; }

    /// <summary>Farbe der Quelle (Ressourcenschlüssel, z. B. „Brush.Modulation“).</summary>
    string ColorKey { get; }
}

/// <summary>
/// Was die Regler eines Instruments über die Modulation wissen müssen: wer sie bewegt, wie stark, und wie man eine
/// Quelle zuweist. Ziele und Quellen sind Zahlen des Instruments (z. B. <c>PolyModDestination</c>).
/// </summary>
internal interface ISoundModulationHost
{
    /// <summary>Alle wirksamen Verbindungen zu diesen Zielen.</summary>
    IReadOnlyList<ModulationLinkViewModel> LinksTo(IReadOnlyCollection<int> destinations);

    /// <summary>Summe der Stärken auf ein Ziel (−1 … +1, Anteil des Reglerwegs).</summary>
    double AmountTo(int destination);

    /// <summary>Die gewählte Quelle der Modulationsleiste bewegt dieses Ziel.</summary>
    bool IsHighlighted(int destination);

    /// <summary>Rechtsklick auf den Ring: je Quelle stärker, schwächer, umkehren, entfernen.</summary>
    IReadOnlyList<MenuEntryViewModel> MenuFor(int destination);

    /// <summary>Eine gezogene Quelle auf ein Ziel legen (ein Rückgängig-Schritt).</summary>
    void Assign(IModulationDragSource source, int destination);

    /// <summary>„+ Modulation“: einen freien Platz der Matrix mit diesem Ziel vorbereiten und die Matrix zeigen.</summary>
    void AddModulation(int destination);

    /// <summary>Was die Modulation gerade auf ein Ziel gibt (zuletzt angeschlagene Stimme, Anteil des Reglerwegs); NaN ohne klingende Stimme.</summary>
    double LiveModulation(int destination) => double.NaN;

    /// <summary>Farbe des Rings an einem Ziel (Ressourcenschlüssel; AF Wave färbt nach der Gruppe der ersten Quelle).</summary>
    string ColorTo(int destination) => "Brush.Modulation";

    /// <summary>„+ Modulation“ anbieten (braucht die Matrix; AF Wave zeigt sie nur im Experten-Modus).</summary>
    bool CanAddModulation => true;

    /// <summary>
    /// Was <see cref="Assign"/> mit dieser Quelle auf diesem Ziel täte: schon verbunden, Startstärke; null = die Quelle
    /// passt nicht (AF Keys und AF Organ nehmen nur Pad-Achsen, AF Pads nur bei einem Pad mit Klang).
    /// </summary>
    ModulationDropPlan? PlanAssign(IModulationDragSource source, int destination);
}

/// <summary>Was das Ablegen einer Quelle auf einem Ziel bewirkt (siehe <see cref="ISoundModulationHost.PlanAssign"/>).</summary>
/// <param name="IsLinked">Die Quelle bewegt das Ziel schon.</param>
/// <param name="Amount">Startstärke einer neuen Verbindung.</param>
/// <param name="Travel">Dieselbe Stärke als Anteil des Reglerwegs (für den Ring), wenn sie anders gemessen wird (AF Keys, AF Pads).</param>
internal readonly record struct ModulationDropPlan(bool IsLinked, double Amount, double? Travel = null);

/// <summary>Schild und Vorschau beim Ziehen einer Quelle auf ein Ziel, für alle Instrumente gleich.</summary>
internal static class ModulationDrop
{
    /// <summary>Vorschau für ein Ziel mit diesem Namen; null, wenn die Quelle nicht passt.</summary>
    internal static ModulationDropPreview? Preview(ISoundEditor editor, object source, string targetName, Func<IModulationDragSource, ModulationDropPlan?> plan)
    {
        if (source is not IModulationDragSource dragged || plan(dragged) is not { } result)
        {
            return null;
        }

        string text = result.IsLinked
            ? string.Format(CultureInfo.CurrentCulture, editor.Text("Mod_DropLinked"), dragged.Name, targetName)
            : string.Format(CultureInfo.CurrentCulture, editor.Text("Mod_DropPreview"), dragged.Name, targetName, SignedPercent(result.Amount));
        return new ModulationDropPreview(text, result.IsLinked, result.Amount, Math.Clamp(result.Travel ?? result.Amount, -1.0, 1.0));
    }

    /// <summary>Stärke mit Vorzeichen („+50 %“, „+2 %“, „−25 %“, „+12,5 %“).</summary>
    internal static string SignedPercent(double amount) => (amount * 100.0).ToString("+0.#;−0.#;0", CultureInfo.CurrentCulture) + " %";

    /// <summary>Quelle als Zahl des Instruments (Modulator der Leiste oder Chip); 0 = keine.</summary>
    internal static int SourceIdOf(IModulationDragSource source) => source switch
    {
        ModulatorViewModel modulator => modulator.SourceId,
        ModulationSourceChipViewModel chip => chip.SourceId,
        _ => 0,
    };

    /// <summary>Ziele unter diesen Bedienelementen (geteilte Plätze: das gezeigte; Bilder mit eigenen Zielen: deren Ziele).</summary>
    internal static IEnumerable<IModulationDropTarget> TargetsIn(IEnumerable<object?> items)
    {
        foreach (object? item in items)
        {
            switch (item)
            {
                case MonoSharedSlotViewModel shared:
                    if (shared.Current is IModulationDropTarget current)
                    {
                        yield return current;
                    }

                    break;
                case IModulationDropTarget target:
                    yield return target;
                    break;
                case IModulationDropTargetSet set:
                    foreach (IModulationDropTarget inner in set.DropTargets)
                    {
                        yield return inner;
                    }

                    break;
            }
        }
    }

    /// <summary>Ziele für diese Quelle, die noch nicht mit ihr verbunden sind.</summary>
    internal static int CountOpen(IEnumerable<IModulationDropTarget> targets, object source)
        => targets.Distinct().Count(target => target.PreviewModulation(source) is { CanDrop: true });

    /// <summary>Zähler im Feld („1 Ziel“, „3 Ziele“).</summary>
    internal static string CountText(ISoundEditor editor, int count)
        => count == 1 ? editor.Text("Mod_DropTargetsOne") : string.Format(CultureInfo.CurrentCulture, editor.Text("Mod_DropTargetsMany"), count);
}

/// <summary>Punkt eines Modul-Bilds in 0 … 1 (x nach rechts, y nach oben).</summary>
/// <param name="X">Waagerecht.</param>
/// <param name="Y">Senkrecht.</param>
public readonly record struct VisualPoint(double X, double Y);

/// <summary>Art eines Modul-Bilds.</summary>
public enum ModuleVisualKind
{
    /// <summary>Kein Bild.</summary>
    None,

    /// <summary>Linie (Wellenform, Frequenzgang, Hüllkurve, LFO-Form).</summary>
    Line,

    /// <summary>Balken (Pegel, Stimmen).</summary>
    Bars,

    /// <summary>Striche mit Kopf an frei gewählten Stellen (Wellen eines Stapels im Stereobild).</summary>
    Stems,
}

/// <summary>Inhalt eines Modul-Bilds.</summary>
/// <param name="Kind">Art.</param>
/// <param name="Points">Punkte der Linie.</param>
/// <param name="Bars">Höhen der Balken (0 … 1).</param>
/// <param name="Marker">Griff (z. B. Cutoff und Resonanz), sonst null.</param>
/// <param name="FillsArea">Fläche unter der Linie füllen.</param>
/// <param name="HasCenterLine">Mittellinie zeigen (Wellenformen).</param>
/// <param name="HighlightedBar">Hervorgehobener Balken (z. B. der laufende Schritt), −1 = keiner.</param>
public sealed record ModuleVisualData(ModuleVisualKind Kind, IReadOnlyList<VisualPoint> Points, IReadOnlyList<double> Bars, VisualPoint? Marker = null, bool FillsArea = false, bool HasCenterLine = false,
    int HighlightedBar = -1)
{
    /// <summary>Kein Bild.</summary>
    public static ModuleVisualData Empty { get; } = new(ModuleVisualKind.None, [], []);

    /// <summary>Linie.</summary>
    public static ModuleVisualData Line(IReadOnlyList<VisualPoint> points, VisualPoint? marker = null, bool fillsArea = false, bool hasCenterLine = false)
        => new(ModuleVisualKind.Line, points, [], marker, fillsArea, hasCenterLine);

    /// <summary>Balken.</summary>
    public static ModuleVisualData BarsOf(IReadOnlyList<double> bars, int highlightedBar = -1)
        => new(ModuleVisualKind.Bars, [], [.. bars.Select(bar => Math.Clamp(double.IsFinite(bar) ? bar : 0.0, 0.0, 1.0))], HighlightedBar: highlightedBar);

    /// <summary>Striche: X = Stelle 0 … 1, Y = Höhe 0 … 1; der Strich am Griff wird hervorgehoben.</summary>
    public static ModuleVisualData StemsOf(IReadOnlyList<VisualPoint> stems, VisualPoint? marker = null) => new(ModuleVisualKind.Stems, stems, [], marker);
}

/// <summary>Bild eines Moduls; wird bei jeder Änderung des Klangs neu berechnet.</summary>
public sealed class ModuleVisualViewModel : ObservableObject
{
    private readonly Func<ModuleVisualData> _compute;
    private ModuleVisualData _data;

    internal ModuleVisualViewModel(Func<ModuleVisualData> compute)
    {
        _compute = compute;
        _data = compute();
    }

    /// <summary>Art.</summary>
    public ModuleVisualKind Kind => _data.Kind;

    /// <summary>Punkte der Linie.</summary>
    public IReadOnlyList<VisualPoint> Points => _data.Points;

    /// <summary>Balken.</summary>
    public IReadOnlyList<double> Bars => _data.Bars;

    /// <summary>Es gibt einen Griff.</summary>
    public bool HasMarker => _data.Marker is not null;

    /// <summary>Lage des Griffs.</summary>
    public VisualPoint Marker => _data.Marker ?? default;

    /// <summary>Fläche unter der Linie füllen.</summary>
    public bool FillsArea => _data.FillsArea;

    /// <summary>Hervorgehobener Balken, −1 = keiner.</summary>
    public int HighlightedBar => _data.HighlightedBar;

    /// <summary>Mittellinie zeigen.</summary>
    public bool HasCenterLine => _data.HasCenterLine;

    /// <summary>Zählt jede Neuberechnung (die Ansicht zeichnet daraufhin neu).</summary>
    public int Version { get; private set; }

    internal void Refresh()
    {
        _data = _compute();
        Version++;
        OnPropertyChanged(string.Empty);
    }
}

/// <summary>Eine Verbindung Quelle → Ziel („LFO 1 → Cutoff +35 %“).</summary>
public sealed class ModulationLinkViewModel
{
    internal ModulationLinkViewModel(int slotIndex, string sourceName, string destinationName, string viaName, double amount, string amountText, bool isPadSource, Action select, Action remove,
        string colorKey = "Brush.Modulation")
    {
        SlotIndex = slotIndex;
        ColorKey = colorKey;
        SourceName = sourceName;
        DestinationName = destinationName;
        ViaName = viaName;
        Amount = amount;
        AmountText = amountText;
        IsPadSource = isPadSource;
        SelectCommand = new RelayCommand(select);
        RemoveCommand = new RelayCommand(remove);
    }

    /// <summary>Platz in der Matrix.</summary>
    public int SlotIndex { get; }

    /// <summary>Quelle.</summary>
    public string SourceName { get; }

    /// <summary>Ziel.</summary>
    public string DestinationName { get; }

    /// <summary>Steuerung („× Anschlag“) oder leer.</summary>
    public string ViaName { get; }

    /// <summary>Es gibt eine Steuerung.</summary>
    public bool HasVia => ViaName.Length > 0;

    /// <summary>Stärke −1 … +1.</summary>
    public double Amount { get; }

    /// <summary>„+35 %“.</summary>
    public string AmountText { get; }

    /// <summary>Kommt vom Pad (violett umrandet).</summary>
    public bool IsPadSource { get; }

    /// <summary>Farbe der Quelle (Punkt, Stärke).</summary>
    public string ColorKey { get; }

    /// <summary>Zeigt den Platz in der Matrix.</summary>
    public IRelayCommand SelectCommand { get; }

    /// <summary>Entfernt die Verbindung (ein Rückgängig-Schritt).</summary>
    public IRelayCommand RemoveCommand { get; }
}

/// <summary>Eine Quelle als ziehbarer Chip (Mod-Rad, Anschlag, Makro …).</summary>
public sealed class ModulationSourceChipViewModel : ObservableObject, IModulationDragSource
{
    private readonly Func<bool> _isUsed;

    internal ModulationSourceChipViewModel(int sourceId, string name, Func<bool> isUsed, string colorKey = "Brush.Modulation")
    {
        SourceId = sourceId;
        Name = name;
        _isUsed = isUsed;
        ColorKey = colorKey;
    }

    /// <summary>Kennung der Quelle im Instrument.</summary>
    public int SourceId { get; }

    /// <inheritdoc />
    public string Name { get; }

    /// <inheritdoc />
    public string ColorKey { get; }

    /// <summary>Die Quelle bewegt schon etwas.</summary>
    public bool IsUsed => _isUsed();

    /// <summary>
    /// Achse des Pads, wenn der Chip im Reiter „Pad-Ziele“ über ihrer Spalte steht: Ablegen auf einem Regler legt dort ein
    /// Pad-Ziel dieser Achse an (statt einer Verbindung in der Matrix).
    /// </summary>
    internal PadAxis? Axis { get; init; }

    internal void Refresh() => OnPropertyChanged(nameof(IsUsed));
}

/// <summary>
/// Ein Modul des Signalwegs (Oszillator, Filter, Hüllkurve …): Kasten mit allen Reglern, zwei Hauptregler für die
/// Leiste, ein Bild, Ziele für die Modulation und – bei Hüllkurven – eine Quelle zum Ziehen.
/// </summary>
public sealed class SoundModuleViewModel : ObservableObject, IModulationDropGroup
{
    /// <summary>So viele Regler passen ins Detailfeld (5 × 2); mehr gibt es nur in Gruppen.</summary>
    internal const int MaxDetailControls = 10;

    private readonly ISoundEditor _editor;
    private readonly Func<string> _describe;
    private IReadOnlyList<ModuleGroupViewModel> _groups = [];
    private ModuleGroupViewModel? _selectedGroup;
    private readonly IReadOnlyList<MonoControlViewModel> _primaryControls;
    private IReadOnlyList<MonoControlViewModel> _headControls = [];
    private IReadOnlyList<MonoControlViewModel> _visibleHeadControls = [];
    private bool _isSelected;

    internal SoundModuleViewModel(ISoundEditor editor, string id, string shortTitleKey, MonoSectionViewModel section, IReadOnlyList<MonoControlViewModel> primaryControls,
        ModuleVisualViewModel visual, Func<string> describe, IReadOnlyList<int> destinations, IModulationDragSource? dragSource, Action<SoundModuleViewModel> select)
    {
        _editor = editor;
        Id = id;
        ShortTitleKey = shortTitleKey;
        Section = section;
        _primaryControls = primaryControls;
        Visual = visual;
        _describe = describe;
        Destinations = destinations;
        DragSource = dragSource;
        SelectCommand = new RelayCommand(() => select(this));
        AddModulationCommand = new RelayCommand(AddModulation, () => ShowsAddModulation);
    }

    /// <summary>Feste Kennung („filter“).</summary>
    public string Id { get; }

    /// <summary>Überschrift („Filter“).</summary>
    public string Title => Section.Title;

    /// <summary>Kurzer Name in der Leiste („FILTER“, „OSZ 1“).</summary>
    public string ShortTitle => _editor.Text(ShortTitleKey);

    /// <summary>Super-Tipp.</summary>
    public string HelpKey => Section.HelpKey;

    /// <summary>Alle Regler des Moduls.</summary>
    public MonoSectionViewModel Section { get; }

    /// <summary>Die zwei Hauptregler in der Leiste (dieselben wie im Detailfeld).</summary>
    public IReadOnlyList<MonoControlViewModel> PrimaryControls => PrimaryOf?.Invoke() ?? _primaryControls;

    /// <summary>
    /// Hauptregler, die dem Klang folgen (AF Keys: Deckel und Unisono beim Flügel, Bell und Voicing beim E-Piano);
    /// null = die festen.
    /// </summary>
    internal Func<IReadOnlyList<MonoControlViewModel>>? PrimaryOf { get; init; }

    /// <summary>Bild (Welle, Frequenzgang, Hüllkurve, Pegel).</summary>
    public ModuleVisualViewModel Visual { get; }

    /// <summary>Eine Zeile über dem Detailfeld („Curtis-Tiefpass · 24 dB/Okt.“).</summary>
    public string Description => _describe();

    /// <summary>In der Leiste gewählt (zeigt sich im Detailfeld).</summary>
    public bool IsSelected
    {
        get => _isSelected;
        internal set => SetProperty(ref _isSelected, value);
    }

    /// <summary>Wählt das Modul.</summary>
    public IRelayCommand SelectCommand { get; }

    /// <summary>Das Modul wirkt gerade (sonst gedimmt, mit Grund).</summary>
    public bool IsActive => Section.IsActive;

    /// <summary>Gesperrt.</summary>
    public bool IsLocked => Section.IsLocked;

    /// <summary>Warum das Modul gerade nicht wirkt.</summary>
    public string InactiveReason => Section.InactiveReason;

    /// <summary>Ziele dieses Moduls in der Modulation (Zahlen des Instruments).</summary>
    public IReadOnlyList<int> Destinations { get; }

    /// <summary>Das Modul lässt sich modulieren.</summary>
    public bool HasModulationTargets => Destinations.Count > 0 && _editor.ModulationHost is not null;

    /// <summary>Was dieses Modul bewegt („Bewegt von“).</summary>
    public IReadOnlyList<ModulationLinkViewModel> Modulations => _editor.ModulationHost?.LinksTo([.. Destinations]) ?? [];

    /// <summary>Wird moduliert (Punkt in der Leiste).</summary>
    public bool IsModulated => Modulations.Count > 0;

    /// <summary>Farbe des Punkts in der Leiste: die der ersten Quelle (AF Wave nach Quellengruppe).</summary>
    public string ModulationColorKey => Modulations.Count > 0 ? Modulations[0].ColorKey : "Brush.Modulation";

    /// <summary>Bewegt noch nichts – Hinweis im Detailfeld.</summary>
    public bool HasNoModulations => HasModulationTargets && Modulations.Count == 0;

    /// <summary>Einen freien Platz der Matrix mit dem ersten Ziel dieses Moduls vorbereiten.</summary>
    public IRelayCommand AddModulationCommand { get; }

    /// <summary>„+ Modulation“ zeigen (es gibt Ziele, und die Matrix ist in dieser Stufe zu sehen).</summary>
    public bool ShowsAddModulation => HasModulationTargets && _editor.ModulationHost!.CanAddModulation;

    /// <summary>Ohne „+ Modulation“: Hinweis, dass man eine Quelle auf einen Regler zieht.</summary>
    public bool ShowsDragHint => HasModulationTargets && !_editor.ModulationHost!.CanAddModulation;

    /// <summary>
    /// Bedienelemente im Kopf des Detailfelds (AF Wave: Ein/Aus, Filtertyp, Verschaltung). Sie gehören keinem Kasten an,
    /// damit sie nicht mitgesperrt werden, wenn das Modul aus ist – mit ihnen schaltet man es ja wieder ein. Zu sehen sind
    /// die der Stufe (FM-Synth: der Operator-Modus nur im Experten-Modus); dieselbe Liste bleibt, solange sie gleich ist.
    /// </summary>
    public IReadOnlyList<MonoControlViewModel> HeadControls
    {
        get
        {
            List<MonoControlViewModel> visible = [.. _headControls.Where(control => control.Level == MonoControlLevel.Standard || _editor.IsExpert)];
            if (!visible.SequenceEqual(_visibleHeadControls))
            {
                _visibleHeadControls = visible;
            }

            return _visibleHeadControls;
        }

        init => _headControls = value;
    }

    /// <summary>Es gibt Bedienelemente im Kopf.</summary>
    public bool HasHeadControls => HeadControls.Count > 0;

    /// <summary>
    /// Kurzer Zustand im Feld, ohne das Modul zu sperren (AF Mono: „stumm“ bei Pegel 0 %, weil Osz 3 weiter moduliert und
    /// Osz 1 die FM treibt); null = keiner.
    /// </summary>
    internal Func<string>? StatusOf { get; init; }

    /// <summary>Zustand im Feld („stumm“) oder leer.</summary>
    public string StatusText => StatusOf?.Invoke() ?? string.Empty;

    /// <summary>
    /// Wert, den das Feld statt der zwei Hauptregler zeigt (AF Organ: die Registrierung „88 8000 000“, „3. · schnell“);
    /// null – als Funktion oder als ihr Ergebnis – = Hauptregler.
    /// </summary>
    internal Func<string?>? TileValueOf { get; init; }

    /// <summary>Zeile unter dem Wert im Feld („Registrierung A“); null = keine.</summary>
    internal Func<string>? TileCaptionOf { get; init; }

    /// <summary>Wert im Feld (statt der Hauptregler).</summary>
    public string TileValue => TileValueOf?.Invoke() ?? string.Empty;

    /// <summary>Zeile unter dem Wert.</summary>
    public string TileCaption => TileCaptionOf?.Invoke() ?? string.Empty;

    /// <summary>Das Feld zeigt einen Wert statt der Hauptregler.</summary>
    public bool HasTileValue => TileValueOf?.Invoke() is not null;

    /// <summary>Weiteres im Kopf des Detailfelds, nicht mitgesperrt (AF Organ: der Leslie-Halbmond); null = nichts.</summary>
    public object? HeadDisplay { get; init; }

    /// <summary>Es gibt weiteres im Kopf.</summary>
    public bool HasHeadDisplay => HeadDisplay is not null;

    /// <summary>Es gibt einen Zustand im Feld.</summary>
    public bool HasStatus => StatusText.Length > 0;

    /// <summary>Quelle zum Ziehen (Hüllkurven), sonst null.</summary>
    public IModulationDragSource? DragSource { get; }

    /// <summary>Das Modul ist selbst eine Quelle.</summary>
    public bool HasDragSource => DragSource is not null;

    /// <summary>Wird nicht bewegt, ist aber selbst eine Quelle (Hinweis „ziehe es auf einen Regler“).</summary>
    public bool ShowsSourceOnlyHint => !HasModulationTargets && HasDragSource;

    /// <summary>Weder modulierbar noch Quelle (Hinweis „nicht modulierbar“).</summary>
    public bool ShowsNotModulatableHint => !HasModulationTargets && !HasDragSource;

    /// <summary>
    /// Eigenes großes Bild des Instruments im Detailfeld (AF Wave: der Oszillator mit 3D-Wellenstapel und Tabellenwahl);
    /// null = das allgemeine Bild.
    /// </summary>
    public object? Display { get; init; }

    /// <summary>Es gibt ein eigenes großes Bild.</summary>
    public bool HasDisplay => Display is not null;

    /// <summary>Feste Gruppen, wenn das Modul mehr Regler hat, als ins Detailfeld passen (AF Wave: Welle, Warp, Unison, Tonhöhe).</summary>
    public IReadOnlyList<ModuleGroupViewModel> Groups => _groups;

    /// <summary>Gruppen zeigen: Es gibt welche, und in dieser Stufe sind mehr Regler zu sehen, als ins Detailfeld passen.</summary>
    public bool ShowsGroups => _groups.Count > 0 && Section.VisibleControls.Count > MaxDetailControls;

    /// <summary>Gewählte Gruppe.</summary>
    public ModuleGroupViewModel? SelectedGroup => _selectedGroup;

    /// <summary>Regler im Detailfeld: die der gewählten Gruppe oder alle des Moduls.</summary>
    public IReadOnlyList<MonoControlViewModel> DetailControls => ShowsGroups && _selectedGroup is { } group ? group.Controls : Section.VisibleControls;

    internal string ShortTitleKey { get; }

    /// <summary>Legt die Gruppen fest (je Überschrift die Regler; die erste ist gewählt).</summary>
    internal SoundModuleViewModel WithGroups(IReadOnlyList<(string TitleKey, IReadOnlyList<MonoControlViewModel> Controls)> groups)
    {
        _groups = [.. groups.Select(group => new ModuleGroupViewModel(_editor, this, group.TitleKey, group.Controls))];
        SelectGroup(_groups.Count > 0 ? _groups[0] : null);
        return this;
    }

    /// <summary>Wählt eine Gruppe.</summary>
    public void SelectGroup(ModuleGroupViewModel? group)
    {
        foreach (ModuleGroupViewModel candidate in _groups)
        {
            candidate.IsSelected = ReferenceEquals(candidate, group);
        }

        _selectedGroup = group;
        OnPropertyChanged(nameof(SelectedGroup));
        OnPropertyChanged(nameof(DetailControls));
    }

    // Den Kasten frischt der Editor selbst auf (er gehört auch zu dessen Liste); hier nur Bild und eigene Angaben.
    internal void Refresh()
    {
        Visual.Refresh();
        foreach (ModuleGroupViewModel group in _groups)
        {
            group.Refresh();
        }

        foreach (MonoControlViewModel control in _headControls)
        {
            control.Refresh();
        }

        OnPropertyChanged(string.Empty);
        AddModulationCommand.NotifyCanExecuteChanged();
    }

    private void AddModulation()
    {
        if (HasModulationTargets)
        {
            _editor.ModulationHost!.AddModulation(Destinations[0]);
        }
    }

    /// <inheritdoc />
    public bool IsDropGroupOpen => IsSelected;

    /// <inheritdoc />
    public int CountDropTargets(object source)
        => ModulationDrop.CountOpen(ModulationDrop.TargetsIn([.. Section.VisibleControls, .. HeadControls, Display, HeadDisplay]), source);

    /// <inheritdoc />
    public string DropTargetsText(int count) => ModulationDrop.CountText(_editor, count);

    /// <inheritdoc />
    public void OpenDropGroup()
    {
        if (!IsSelected)
        {
            SelectCommand.Execute(null);
        }
    }
}

/// <summary>Die Leiste der Module (Signalweg) mit dem gewählten Modul.</summary>
public sealed class SignalPathViewModel : ObservableObject
{
    private SoundModuleViewModel? _selectedModule;

    internal SignalPathViewModel(IReadOnlyList<SoundModuleViewModel> modules) => Modules = modules;

    /// <summary>Module in der Reihenfolge des Signals.</summary>
    public IReadOnlyList<SoundModuleViewModel> Modules { get; }

    /// <summary>Im Detailfeld gezeigtes Modul.</summary>
    public SoundModuleViewModel? SelectedModule
    {
        get => _selectedModule;
        private set => SetProperty(ref _selectedModule, value);
    }

    /// <summary>Wählt ein Modul.</summary>
    public void Select(SoundModuleViewModel module)
    {
        foreach (SoundModuleViewModel candidate in Modules)
        {
            candidate.IsSelected = ReferenceEquals(candidate, module);
        }

        SelectedModule = module;
    }

    /// <summary>Wählt ein Modul nach Kennung („filter“).</summary>
    public void Select(string id)
    {
        if (Modules.FirstOrDefault(module => module.Id == id) is { } module)
        {
            Select(module);
        }
    }

    internal void Refresh()
    {
        foreach (SoundModuleViewModel module in Modules)
        {
            module.Refresh();
        }
    }
}

/// <summary>Ein Modulator in der Modulationsleiste (LFO): seine Regler, sein Bild und wohin er wirkt.</summary>
public sealed class ModulatorViewModel : ObservableObject, IModulationDragSource
{
    private readonly Func<IReadOnlyList<ModulationLinkViewModel>> _targets;
    private bool _isSelected;

    internal ModulatorViewModel(int sourceId, string name, string targetsTitle, MonoSectionViewModel section, ModuleVisualViewModel visual, Func<IReadOnlyList<ModulationLinkViewModel>> targets, string colorKey = "Brush.Modulation")
    {
        SourceId = sourceId;
        Name = name;
        TargetsTitle = targetsTitle;
        Section = section;
        Visual = visual;
        _targets = targets;
        ColorKey = colorKey;
    }

    /// <summary>Kennung der Quelle im Instrument.</summary>
    public int SourceId { get; }

    /// <inheritdoc />
    public string Name { get; }

    /// <inheritdoc />
    public string ColorKey { get; }

    /// <summary>Überschrift der Zielliste („Ziele von LFO 1“).</summary>
    public string TargetsTitle { get; }

    /// <summary>Regler.</summary>
    public MonoSectionViewModel Section { get; }

    /// <summary>Form.</summary>
    public ModuleVisualViewModel Visual { get; }

    /// <summary>Wohin der Modulator wirkt.</summary>
    public IReadOnlyList<ModulationLinkViewModel> Targets => _targets();

    /// <summary>Wirkt schon irgendwohin.</summary>
    public bool HasTargets => Targets.Count > 0;

    /// <summary>Gezeichnete Form statt Bild (AF Wave: LFO mit Punkten); null = nur das Bild.</summary>
    public IShapeEditor? ShapeEditor { get; init; }

    /// <summary>Balken zum Zeichnen statt Bild (Schritt-Modulator); null = nur das Bild.</summary>
    public IBarEditor? BarEditor { get; init; }

    /// <summary>Vorlagen für die gezeichnete Form (leer ohne).</summary>
    public IReadOnlyList<MenuEntryViewModel> TemplateMenu { get; init; } = [];

    /// <summary>Lässt sich auf Regler ziehen (FM-Synth: die Tonhöhen-Hüllkurve wirkt fest auf die Tonhöhe, nicht über die Matrix).</summary>
    public bool IsDraggable { get; init; } = true;

    /// <summary>Weitere Quellen dieses Reiters zum Ziehen (AF Mono: Osz 3 und Rauschen neben dem Mod-Mix); leer ohne.</summary>
    public IReadOnlyList<ModulationSourceChipViewModel> ExtraSources { get; init; } = [];

    /// <summary>Es gibt weitere Quellen.</summary>
    public bool HasExtraSources => ExtraSources.Count > 0;

    /// <summary>Es gibt eine Zeichenfläche.</summary>
    public bool HasShapeEditor => ShapeEditor is not null;

    /// <summary>Es gibt Balken zum Zeichnen.</summary>
    public bool HasBarEditor => BarEditor is not null;

    /// <summary>Nur das Bild (weder Zeichenfläche noch Balken).</summary>
    public bool HasPlainVisual => ShapeEditor is null && BarEditor is null;

    /// <summary>Es gibt Vorlagen.</summary>
    public bool HasTemplates => TemplateMenu.Count > 0;

    /// <summary>In einer Reihe mehrerer Modulatoren gewählt (Hüllkurven 2–4).</summary>
    public bool IsSelected
    {
        get => _isSelected;
        internal set => SetProperty(ref _isSelected, value);
    }

    /// <summary>Wählt den Modulator in seiner Reihe.</summary>
    public IRelayCommand? SelectCommand { get; internal set; }

    internal void Refresh()
    {
        Visual.Refresh();
        OnPropertyChanged(nameof(Targets));
        OnPropertyChanged(nameof(HasTargets));
    }
}

/// <summary>Ein Reiter mit mehreren gleichartigen Modulatoren (AF Wave: Hüllkurven 2–4), einer ist gezeigt.</summary>
public sealed class ModulatorSetViewModel : ObservableObject
{
    private readonly Func<IReadOnlyList<ModulatorViewModel>> _visibleItems;
    private ModulatorViewModel _selected;

    internal ModulatorSetViewModel(IReadOnlyList<ModulatorViewModel> items, Func<IReadOnlyList<ModulatorViewModel>>? visibleItems = null)
    {
        Items = items;
        _visibleItems = visibleItems ?? (() => items);
        _selected = items[0];
        foreach (ModulatorViewModel item in items)
        {
            item.SelectCommand = new RelayCommand(() => Select(item));
        }

        Select(_selected);
    }

    /// <summary>Alle Modulatoren.</summary>
    public IReadOnlyList<ModulatorViewModel> Items { get; }

    /// <summary>Die in dieser Stufe zu sehenden Modulatoren (Umschalter).</summary>
    public IReadOnlyList<ModulatorViewModel> VisibleItems => _visibleItems();

    /// <summary>Mehr als einer zu sehen (Umschalter zeigen).</summary>
    public bool ShowsChoice => VisibleItems.Count > 1;

    /// <summary>Gezeigter Modulator.</summary>
    public ModulatorViewModel Selected => _selected;

    /// <summary>Zeigt einen Modulator.</summary>
    public void Select(ModulatorViewModel item)
    {
        foreach (ModulatorViewModel candidate in Items)
        {
            candidate.IsSelected = ReferenceEquals(candidate, item);
        }

        _selected = item;
        OnPropertyChanged(nameof(Selected));
    }

    internal void Refresh()
    {
        if (!VisibleItems.Contains(_selected))
        {
            Select(VisibleItems[0]);
        }

        foreach (ModulatorViewModel item in Items)
        {
            item.Refresh();
        }

        OnPropertyChanged(nameof(VisibleItems));
        OnPropertyChanged(nameof(ShowsChoice));
    }
}

/// <summary>Eine feste Gruppe von Reglern eines Moduls (AF Wave: Welle, Warp, Unison, Tonhöhe und Phase).</summary>
public sealed class ModuleGroupViewModel : ObservableObject, IModulationDropGroup
{
    private readonly ISoundEditor _editor;
    private readonly SoundModuleViewModel _module;
    private readonly string _titleKey;
    private readonly IReadOnlyList<MonoControlViewModel> _controls;
    private bool _isSelected;

    internal ModuleGroupViewModel(ISoundEditor editor, SoundModuleViewModel module, string titleKey, IReadOnlyList<MonoControlViewModel> controls)
    {
        _editor = editor;
        _module = module;
        _titleKey = titleKey;
        _controls = controls;
        SelectCommand = new RelayCommand(() => module.SelectGroup(this));
    }

    /// <summary>Überschrift („Warp“).</summary>
    public string Title => _editor.Text(_titleKey);

    /// <summary>Super-Tipp.</summary>
    public string HelpKey => "Help_" + _titleKey;

    /// <summary>
    /// Die in dieser Stufe zu sehenden Regler der Gruppe, in fester Reihenfolge. Solange sich die Auswahl nicht ändert,
    /// ist es dieselbe Liste: Eine neue Liste ließe die Oberfläche alle Regler der Gruppe neu aufbauen – ein Regler, der
    /// gerade gezogen wird, verlöre dabei die Maus (jede Wertänderung frischt das Modul auf).
    /// </summary>
    public IReadOnlyList<MonoControlViewModel> Controls => _visibleControls.Get(_controls.Where(_module.Section.VisibleControls.Contains));

    private readonly StableList<MonoControlViewModel> _visibleControls = new();

    /// <summary>Gewählt.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        internal set => SetProperty(ref _isSelected, value);
    }

    /// <summary>Etwas in der Gruppe wird moduliert (Punkt am Reiter).</summary>
    public bool IsModulated => ModulatedKnob is not null;

    /// <summary>Farbe des Punkts (die erste modulierte Quelle).</summary>
    public string ModulationColorKey => ModulatedKnob?.ModulationColorKey ?? "Brush.Modulation";

    /// <summary>Wählt die Gruppe.</summary>
    public IRelayCommand SelectCommand { get; }

    /// <inheritdoc />
    public bool IsDropGroupOpen => IsSelected;

    /// <inheritdoc />
    public int CountDropTargets(object source) => ModulationDrop.CountOpen(ModulationDrop.TargetsIn(Controls), source);

    /// <inheritdoc />
    public string DropTargetsText(int count) => ModulationDrop.CountText(_editor, count);

    /// <inheritdoc />
    public void OpenDropGroup()
    {
        if (!IsSelected)
        {
            SelectCommand.Execute(null);
        }
    }

    private MonoKnobViewModel? ModulatedKnob => _controls
        .SelectMany(control => control is MonoSharedSlotViewModel shared ? [shared.Primary, shared.Alternative] : (MonoControlViewModel[])[control])
        .OfType<MonoKnobViewModel>().FirstOrDefault(knob => knob.HasModulation);

    internal void Refresh()
    {
        OnPropertyChanged(nameof(Controls));
        OnPropertyChanged(nameof(IsModulated));
        OnPropertyChanged(nameof(ModulationColorKey));
    }
}

/// <summary>Eine Gruppe in der Modulationsleiste: Kästen und ziehbare Quellen (Makros, Spielhilfen, Pad).</summary>
public sealed class ModulationGroupViewModel : ObservableObject
{
    internal ModulationGroupViewModel(IReadOnlyList<MonoSectionViewModel> sections, IReadOnlyList<ModulationSourceChipViewModel> sources, string hintKey, Func<string, string> text,
        Func<IReadOnlyList<InstrumentMacroViewModel>>? macros = null)
    {
        Sections = sections;
        Sources = sources;
        Hint = hintKey.Length > 0 ? text(hintKey) : string.Empty;
        _macros = macros ?? (() => []);
    }

    private readonly Func<IReadOnlyList<InstrumentMacroViewModel>> _macros;

    /// <summary>Schnellregler der Karte als Regler (AF Wave: Makros 1–8, automatisierbar).</summary>
    public IReadOnlyList<InstrumentMacroViewModel> Macros => _macros();

    /// <summary>Es gibt Schnellregler.</summary>
    public bool HasMacros => Macros.Count > 0;

    /// <summary>Kästen mit Reglern.</summary>
    public IReadOnlyList<MonoSectionViewModel> Sections { get; }

    /// <summary>Quellen zum Ziehen.</summary>
    public IReadOnlyList<ModulationSourceChipViewModel> Sources { get; }

    /// <summary>Es gibt Kästen mit Reglern.</summary>
    public bool HasSections => Sections.Count > 0;

    /// <summary>Es gibt Quellen zum Ziehen.</summary>
    public bool HasSources => Sources.Count > 0;

    /// <summary>Hinweis unter den Quellen.</summary>
    public string Hint { get; }

    internal void Refresh()
    {
        foreach (ModulationSourceChipViewModel source in Sources)
        {
            source.Refresh();
        }

        OnPropertyChanged(nameof(Macros));
        OnPropertyChanged(nameof(HasMacros));
    }
}

/// <summary>Ein Reiter der Modulationsleiste.</summary>
public sealed class ModulationTabViewModel : ObservableObject
{
    private readonly ISoundEditor _editor;
    private readonly string _titleKey;
    private readonly Func<bool> _isUsed;
    private readonly Action? _refresh;
    private readonly Func<bool> _isVisible;
    private bool _isSelected;

    internal ModulationTabViewModel(ISoundEditor editor, string id, string titleKey, object content, Func<bool> isUsed, Action<ModulationTabViewModel> select, Action? refresh = null,
        Func<bool>? isVisible = null, string colorKey = "Brush.Modulation")
    {
        _editor = editor;
        Id = id;
        _titleKey = titleKey;
        Content = content;
        _isUsed = isUsed;
        _refresh = refresh;
        _isVisible = isVisible ?? (() => true);
        ColorKey = colorKey;
        SelectCommand = new RelayCommand(() => select(this));
        if (content is MorphCornersTabViewModel morph)
        {
            morph.KeepsCornersChanged += (_, _) => OnPropertyChanged(nameof(ShowsLock));
        }
    }

    /// <summary>In dieser Stufe zu sehen (AF Wave: LFO 3/4 und Matrix nur im Experten-Modus).</summary>
    public bool IsVisible => _isVisible();

    /// <summary>Farbe des Punkts am Reiter (Quellengruppe).</summary>
    public string ColorKey { get; }

    /// <summary>Feste Kennung („lfo1“, „matrix“).</summary>
    public string Id { get; }

    /// <summary>Beschriftung.</summary>
    public string Title => _editor.Text(TitleKey);

    /// <summary>Super-Tipp.</summary>
    public string HelpKey => "Help_" + TitleKey;

    /// <summary>Wechselnde Beschriftung je nach Stufe (AF Mono: „Busse“ im Standard-, „Matrix“ im Experten-Modus); null = fest.</summary>
    internal Func<string>? TitleKeyOf { get; init; }

    private string TitleKey => TitleKeyOf?.Invoke() ?? _titleKey;

    /// <summary>Inhalt (Modulator, Gruppe, Matrix …; die Ansicht wählt die Vorlage nach Typ).</summary>
    public object Content { get; }

    /// <summary>Gewählt.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        internal set => SetProperty(ref _isSelected, value);
    }

    /// <summary>Wird schon genutzt (Punkt am Reiter).</summary>
    public bool IsUsed => _isUsed();

    /// <summary>Wählt den Reiter.</summary>
    public IRelayCommand SelectCommand { get; }

    internal void Refresh()
    {
        _refresh?.Invoke();
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(IsUsed));
        OnPropertyChanged(nameof(IsVisible));
        OnPropertyChanged(nameof(ShowsLock));
    }

    /// <summary>Schloss am Reiter: „Ecken behalten“ ist an (Reiter Morph-Ecken).</summary>
    public bool ShowsLock => Content is MorphCornersTabViewModel { KeepsCorners: true };
}

/// <summary>Die Modulationsleiste: Reiter je Quelle oder Werkzeug, einer ist gewählt.</summary>
public sealed class ModulationStripViewModel : ObservableObject
{
    private ModulationTabViewModel? _selectedTab;

    internal ModulationStripViewModel(IReadOnlyList<ModulationTabViewModel> tabs) => Tabs = tabs;

    /// <summary>Reiter.</summary>
    public IReadOnlyList<ModulationTabViewModel> Tabs { get; }

    /// <summary>Die in dieser Stufe zu sehenden Reiter.</summary>
    public IReadOnlyList<ModulationTabViewModel> VisibleTabs => [.. Tabs.Where(tab => tab.IsVisible)];

    /// <summary>Gewählter Reiter.</summary>
    public ModulationTabViewModel? SelectedTab
    {
        get => _selectedTab;
        private set => SetProperty(ref _selectedTab, value);
    }

    /// <summary>Wählt einen Reiter.</summary>
    public void Select(ModulationTabViewModel tab)
    {
        foreach (ModulationTabViewModel candidate in Tabs)
        {
            candidate.IsSelected = ReferenceEquals(candidate, tab);
        }

        SelectedTab = tab;
    }

    /// <summary>Wählt einen Reiter nach Kennung.</summary>
    public void Select(string id)
    {
        if (Tabs.FirstOrDefault(tab => tab.Id == id) is { } tab)
        {
            Select(tab);
        }
    }

    internal void Refresh()
    {
        foreach (ModulationTabViewModel tab in Tabs)
        {
            tab.Refresh();
        }

        // Der gewählte Reiter ist in dieser Stufe nicht mehr zu sehen: den ersten zeigen.
        if (_selectedTab is { IsVisible: false } && VisibleTabs.Count > 0)
        {
            Select(VisibleTabs[0]);
        }

        OnPropertyChanged(nameof(VisibleTabs));
    }
}

/// <summary>Reiter „Matrix“: alle Plätze als feste Zeilen, belegte und freie.</summary>
public sealed class ModulationMatrixViewModel : ObservableObject
{
    private readonly Func<int> _usedCount;
    private readonly Func<string, string> _text;
    private readonly Func<IReadOnlyList<object>>? _visibleSlots;

    internal ModulationMatrixViewModel(IReadOnlyList<object> slots, Func<int> usedCount, Func<string, string> text, Func<IReadOnlyList<object>>? visibleSlots = null)
    {
        Slots = slots;
        _usedCount = usedCount;
        _text = text;
        _visibleSlots = visibleSlots;
    }

    /// <summary>Plätze (Vorlage nach Typ des Instruments).</summary>
    public IReadOnlyList<object> Slots { get; }

    /// <summary>
    /// Die in dieser Stufe gezeigten Plätze (AF Mono: im Standard-Modus die zwei Busse, im Experten-Modus alle zehn);
    /// ohne Angabe alle.
    /// </summary>
    public IReadOnlyList<object> VisibleSlots => _visibleSlots?.Invoke() ?? Slots;

    /// <summary>Belegte Plätze (unter den gezeigten).</summary>
    public int UsedCount => _usedCount();

    /// <summary>„5 von 16 belegt“.</summary>
    public string SummaryText => string.Format(CultureInfo.CurrentCulture, _text("Mono_MatrixUsed"), UsedCount, VisibleSlots.Count);

    internal void Refresh()
    {
        OnPropertyChanged(nameof(VisibleSlots));
        OnPropertyChanged(nameof(UsedCount));
        OnPropertyChanged(nameof(SummaryText));
    }
}

/// <summary>Reiter „Pad“: je Achse feste Ziel-Plätze und die Einstellungen des Pads.</summary>
public sealed class PadModulationTabViewModel
{
    internal PadModulationTabViewModel(IReadOnlyList<OrganPadAxisGroup> axisGroups, MonoSectionViewModel settings, SoundPadViewModel pad)
    {
        AxisGroups = axisGroups;
        Settings = settings;
        Pad = pad;
    }

    /// <summary>Das Pad (Skala, Grundton, Physik im Experten-Modus).</summary>
    public SoundPadViewModel Pad { get; }

    /// <summary>Achsen X, Y, Z mit ihren Zielen.</summary>
    public IReadOnlyList<OrganPadAxisGroup> AxisGroups { get; }

    /// <summary>Pad-Modus und Federn.</summary>
    public MonoSectionViewModel Settings { get; }
}

/// <summary>
/// Reiter „Pad-Modus“: alles, was den Modus des Pads betrifft – Pad-Modus und Zurückfedern, dazu (Experte) die Physik.
/// Der Reiter „Pad-Ziele“ zeigt nur noch die Ziele der Achsen X, Y und Z.
/// </summary>
public sealed class PadModeTabViewModel
{
    internal PadModeTabViewModel(MonoSectionViewModel settings, SoundPadViewModel pad)
    {
        Settings = settings;
        Pad = pad;
    }

    /// <summary>Pad-Modus und Federn.</summary>
    public MonoSectionViewModel Settings { get; }

    /// <summary>Das Pad (Physik).</summary>
    public SoundPadViewModel Pad { get; }
}

/// <summary>Reiter „Morph-Ecken“: vier Ecken; wirkt nur im Pad-Modus Morph (sonst gesperrt mit Lösung).</summary>
public sealed class MorphCornersTabViewModel : ObservableObject
{
    private readonly Func<bool> _isActive;
    private readonly Func<string, string> _text;

    internal MorphCornersTabViewModel(IReadOnlyList<object> corners, Func<bool> isActive, Action activate, Func<string, string> text)
    {
        Corners = corners;
        _isActive = isActive;
        _text = text;
        FixCommand = new RelayCommand(activate, () => !IsActive);
    }

    /// <summary>Ecken (Vorlage nach Typ des Instruments).</summary>
    public IReadOnlyList<object> Corners { get; }

    /// <summary>Der Pad-Modus ist Morph.</summary>
    public bool IsActive => _isActive();

    /// <summary>Gesperrt.</summary>
    public bool IsLocked => !IsActive;

    /// <summary>Grund.</summary>
    public string InactiveReason => IsActive ? string.Empty : _text("Mono_ReasonNotMorph");

    /// <summary>Lösung.</summary>
    public string FixText => _text("Mono_FixMorph");

    /// <summary>Pad-Modus auf Morph stellen.</summary>
    public IRelayCommand FixCommand { get; }

    /// <summary>Preset-Felder der Ecken (links unten, rechts unten, links oben, rechts oben); leer ohne Zugriff.</summary>
    public IReadOnlyList<MorphCornerPickerViewModel> Pickers => Access?.Pickers ?? [];

    /// <summary>Die Ecken in der Anordnung des Pads: oben links oben, rechts oben; unten links unten, rechts unten.</summary>
    public IReadOnlyList<MorphCornerPickerViewModel> PickersAsOnPad => Pickers.Count == 4 ? [Pickers[2], Pickers[3], Pickers[0], Pickers[1]] : Pickers;

    /// <summary>Ecken beim Presetwechsel behalten (Einstellung der Spur).</summary>
    public bool KeepsCorners
    {
        get => Access?.KeepsCorners ?? false;
        set
        {
            if (Access is not null && Access.KeepsCorners != value)
            {
                Access.KeepsCorners = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(KeepsCornersText));
                KeepsCornersChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>Erklärung zum Schalter, je nach Stellung.</summary>
    public string KeepsCornersText => _text(KeepsCorners ? "Morph_KeepOn" : "Morph_KeepOff");

    /// <summary>Lage des Pads waagerecht (0 … 1) für das kleine Pad.</summary>
    public double PadX => Access?.Accessors.PadPosition().X ?? 0.0;

    /// <summary>Lage des Pads senkrecht (0 … 1, unten = 0).</summary>
    public double PadY => Access?.Accessors.PadPosition().Y ?? 0.0;

    /// <summary>Alle vier Ecken belegt: die Anteile gelten (sonst klingt Morph nicht).</summary>
    public bool HasWeights => Access?.AreAllSet ?? false;

    /// <summary>Beschreibung des kleinen Pads für Bildschirmleser („Pad-Lage X 35 %, Y 30 % …“).</summary>
    public string PadDescription => string.Format(CultureInfo.CurrentCulture, _text("Morph_PadDescription"),
        (PadX * 100.0).ToString("0", CultureInfo.CurrentCulture), (PadY * 100.0).ToString("0", CultureInfo.CurrentCulture),
        string.Join(", ", Pickers.Select(picker => picker.Title + " " + picker.WeightText)));

    /// <summary>„Ecken behalten“ wurde umgeschaltet (Schloss am Reiter auffrischen).</summary>
    internal event EventHandler? KeepsCornersChanged;

    internal MorphCornerAccess? Access { get; init; }

    internal void Refresh()
    {
        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(IsLocked));
        OnPropertyChanged(nameof(InactiveReason));
        OnPropertyChanged(nameof(KeepsCorners));
        OnPropertyChanged(nameof(KeepsCornersText));
        OnPropertyChanged(nameof(PadX));
        OnPropertyChanged(nameof(PadY));
        OnPropertyChanged(nameof(HasWeights));
        OnPropertyChanged(nameof(PadDescription));
        FixCommand.NotifyCanExecuteChanged();
        Access?.Refresh();
    }
}

/// <summary>Ein Bereich der Tastatur für das Bild im Reiter Tastatur (AF Organ: Pedal und Manuale; AF Keys: die Schichten).</summary>
/// <param name="Name">„Pedal“, „A · Konzertflügel“.</param>
/// <param name="Range">„C2 – H2“.</param>
/// <param name="Width">Breite in px (Anteil an der Tastatur).</param>
/// <param name="ColorKey">Farbe (Ressourcenschlüssel).</param>
public sealed record KeyboardZone(string Name, string Range, double Width, string ColorKey);
