using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Rack;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Seiten des Editors von AF.Rack.</summary>
public enum RackEditorPage
{
    /// <summary>Das Rack mit Modul-Browser und Tastatur.</summary>
    Rack,

    /// <summary>Werks- und eigene Patches.</summary>
    Presets,
}

/// <summary>Preset-Bibliothek und Dialoge für den Editor von AF.Rack.</summary>
/// <param name="Library">Eigene Patches (Presets\Rack).</param>
/// <param name="Dialogs">Dialoge (Namen eingeben, Fragen).</param>
/// <param name="ReportStatus">Meldung in der Statuszeile.</param>
/// <param name="Voice">Auswahl der Stimme für das Modul „Stimme“.</param>
public sealed record RackEditorServices(RackPresetLibrary Library, IDialogService Dialogs, Action<string> ReportStatus, Voices.VoiceSourceViewModel? Voice = null);

/// <summary>Ein Modultyp im Browser (ziehen oder doppelklicken setzt ihn ein).</summary>
public sealed class RackBrowserItemViewModel
{
    internal RackBrowserItemViewModel(RackModuleDescriptor descriptor, CultureInfo culture, Action<RackBrowserItemViewModel> add)
    {
        Descriptor = descriptor;
        Name = descriptor.Name.ForCulture(culture);
        Description = descriptor.Description.ForCulture(culture);
        WidthText = descriptor.WidthHp.ToString(CultureInfo.InvariantCulture) + " HP";
        AddCommand = new RelayCommand(() => add(this));
    }

    /// <summary>Beschreibung des Modultyps.</summary>
    public RackModuleDescriptor Descriptor { get; }

    /// <summary>Typname (für Ziehen und Ablegen).</summary>
    public string Type => Descriptor.Type;

    /// <summary>Angezeigter Name.</summary>
    public string Name { get; }

    /// <summary>Kurze Beschreibung.</summary>
    public string Description { get; }

    /// <summary>Breite als Text („10 HP“).</summary>
    public string WidthText { get; }

    /// <summary>Breite in HP.</summary>
    public int WidthHp => Descriptor.WidthHp;

    /// <summary>Breite des kleinen Frontplattenbilds in Pixeln (3 je HP).</summary>
    public double PlateWidth => Descriptor.WidthHp * 3.0;

    /// <summary>An der nächsten freien Stelle einsetzen.</summary>
    public IRelayCommand AddCommand { get; }
}

/// <summary>Eine Gruppe im Modul-Browser.</summary>
/// <param name="Title">Name der Gruppe.</param>
/// <param name="Items">Modultypen.</param>
public sealed record RackBrowserGroupViewModel(string Title, IReadOnlyList<RackBrowserItemViewModel> Items);

/// <summary>
/// Editor von AF.Rack im Instrumentfenster. Seite „Rack“: links der Modul-Browser (Suche, Gruppen), rechts das Rack
/// mit drei Reihen, so breit wie der sichtbare Bereich (<see cref="AvailableWidthHp"/>). Die Frontplatten zeichnet die Ansicht
/// aus den Modulbeschreibungen; dieses Modell führt alle Änderungen aus (Module einsetzen, verschieben, löschen, Kabel
/// stecken, Regler drehen) – jede ist ein Rückgängig-Schritt, schnelle Folgeänderungen desselben Reglers verschmelzen.
/// Seite „Klänge“: Werks- und eigene Patches; Name und Notizen werden beim Speichern eingegeben.
/// </summary>
public sealed partial class RackEditorViewModel : ObservableObject, ISoundPresetHost
{
    /// <summary>Kleinster Zoom.</summary>
    public const double MinimumZoom = 0.5;

    /// <summary>Größter Zoom.</summary>
    public const double MaximumZoom = 2.0;

    private readonly TrackViewModel _track;
    private readonly InstrumentCardViewModel _card;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private readonly RackEditorServices? _services;
    private int _changeCount;
    private RackPatch _patch;
    private string _patchData;
    private RackEditorPage _page;
    private string _moduleSearch = string.Empty;
    private IReadOnlyList<RackBrowserGroupViewModel> _browserGroups = [];
    private RackBrowserItemViewModel? _selectedBrowserItem;
    private string _cpuText = string.Empty;
    private double _cpuLoad;

    /// <summary>Erzeugt den Editor für eine Spur mit AF.Rack.</summary>
    public RackEditorViewModel(TrackViewModel track, InstrumentCardViewModel card, ILocalizationService localizationService, UndoHistory undoHistory, AreaLevel level, RackEditorServices? services = null)
    {
        _track = track;
        _card = card;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
        _services = services;
        Level = level;
        _patch = loadStoredPatch();
        _patchData = RackSerializer.Encode(_patch);
        Presets = new SoundPresetBrowserViewModel(this, services?.Library, services?.Dialogs, services?.ReportStatus);
        rebuildBrowser();
        track.SoundChanged += (_, _) => Reload();
        _localizationService.CultureChanged += (_, _) =>
        {
            rebuildBrowser();
            OnPropertyChanged(string.Empty);
        };
    }

    /// <summary>Patch geändert (Aufbau oder Reglerwerte): die Ansicht zeichnet neu.</summary>
    public event EventHandler? PatchChanged;

    /// <summary>Komplexitätsstufe des Bereichs „Editor“.</summary>
    public AreaLevel Level { get; }

    /// <summary>Aktuelle Sprache.</summary>
    public CultureInfo Culture => _localizationService.CurrentCulture;

    /// <summary>Bearbeiteter Patch. Nur lesen; ändern über die Methoden des Editors.</summary>
    public RackPatch Patch => _patch;

    /// <summary>Das Instrument in der Engine (für LCDs, LEDs und das Oszilloskop; nur lesen) oder null.</summary>
    public RackInstrument? Live => _track.Runtime.InstrumentNode.Instrument as RackInstrument;

    /// <summary>Auswahl der Stimme; null ohne Hauptfenster.</summary>
    public Voices.VoiceSourceViewModel? VoiceSource => _services?.Voice;

    /// <summary>Der Patch enthält das Modul „Stimme“: die Auswahl in der Kopfleiste zeigen.</summary>
    public bool ShowsVoiceSource => VoiceSource is not null && _patch.Modules.Any(module => module.Type == RackInstrument.VoiceModuleType);

    /// <summary>Werks- und eigene Patches.</summary>
    public SoundPresetBrowserViewModel Presets { get; }

    /// <summary>Gezeigte Seite.</summary>
    public RackEditorPage Page
    {
        get => _page;
        set
        {
            if (SetProperty(ref _page, value))
            {
                OnPropertyChanged(nameof(IsRackPage));
                OnPropertyChanged(nameof(IsPresetsPage));
            }
        }
    }

    /// <summary>Seite „Rack“ gewählt.</summary>
    public bool IsRackPage
    {
        get => _page == RackEditorPage.Rack;
        set
        {
            if (value)
            {
                Page = RackEditorPage.Rack;
            }
        }
    }

    /// <summary>Seite „Klänge“ gewählt.</summary>
    public bool IsPresetsPage
    {
        get => _page == RackEditorPage.Presets;
        set
        {
            if (value)
            {
                Page = RackEditorPage.Presets;
            }
        }
    }

    /// <summary>Suchtext des Modul-Browsers.</summary>
    public string ModuleSearch
    {
        get => _moduleSearch;
        set
        {
            if (SetProperty(ref _moduleSearch, value ?? string.Empty))
            {
                rebuildBrowser();
            }
        }
    }

    /// <summary>Gruppen des Modul-Browsers (nach der Suche gefiltert).</summary>
    public IReadOnlyList<RackBrowserGroupViewModel> BrowserGroups => _browserGroups;

    /// <summary>Gewählter Eintrag im Browser (zeigt seine Beschreibung).</summary>
    public RackBrowserItemViewModel? SelectedBrowserItem
    {
        get => _selectedBrowserItem;
        set => SetProperty(ref _selectedBrowserItem, value);
    }

    /// <summary>Zoom des Racks (50 bis 200 %).</summary>
    public double Zoom
    {
        get;
        set
        {
            double clamped = Math.Clamp(double.IsFinite(value) ? value : 1.0, MinimumZoom, MaximumZoom);
            if (SetProperty(ref field, clamped))
            {
                OnPropertyChanged(nameof(ZoomText));
            }
        }
    } = 1.0;

    /// <summary>Zoom als Text („100 %“).</summary>
    public string ZoomText => (Zoom * 100.0).ToString("0", Culture) + " %";

    /// <summary>Deckkraft der Kabel (20 bis 100 %).</summary>
    public double CableOpacity
    {
        get;
        set => SetProperty(ref field, Math.Clamp(double.IsFinite(value) ? value : 0.85, 0.2, 1.0));
    } = 0.85;

    /// <summary>Normalverbindungen gestrichelt zeigen.</summary>
    public bool ShowNormals
    {
        get;
        set => SetProperty(ref field, value);
    }

    /// <summary>Rechenlast des Racks als Text („CPU 2,4 %“), von <see cref="RefreshLive"/> fortgeschrieben.</summary>
    public string CpuText
    {
        get => _cpuText;
        private set => SetProperty(ref _cpuText, value);
    }

    /// <summary>Rechenlast 0 bis 1 (Anteil der Blockzeit eines Kerns).</summary>
    public double CpuLoad
    {
        get => _cpuLoad;
        private set
        {
            if (SetProperty(ref _cpuLoad, value))
            {
                OnPropertyChanged(nameof(CpuBarWidth));
                OnPropertyChanged(nameof(IsCpuHigh));
            }
        }
    }

    /// <summary>Breite des Balkens der CPU-Anzeige in Pixeln (60 = Vollast; ab 1 % sichtbar).</summary>
    public double CpuBarWidth => Math.Clamp(_cpuLoad, 0.0, 1.0) * 60.0;

    /// <summary>Hohe Last (ab 50 %): Balken rot statt grün.</summary>
    public bool IsCpuHigh => _cpuLoad >= 0.5;

    /// <summary>
    /// Breite der Reihen in HP, wie sie das Fenster gerade zeigt (setzt die Ansicht). Neue Module kommen an freie Stellen
    /// innerhalb dieser Breite; Module, die nach einem Verkleinern außerhalb liegen, bleiben, wo sie sind.
    /// </summary>
    public int AvailableWidthHp
    {
        get;
        set => SetProperty(ref field, Math.Clamp(value, 8, RackPatch.MaximumRowWidthHp));
    } = RackPatch.DefaultRowWidthHp;

    /// <summary>Wirksame Breite der Reihen: sichtbare Breite, mindestens bis zum rechten Rand des äußersten Moduls.</summary>
    public int RowWidthHp => Math.Max(AvailableWidthHp, _patch.Modules.Count == 0 ? 0 : _patch.Modules.Max(module => module.Position + widthOf(module)));

    /// <summary>Belegung („13 Module · 10 Kabel · 110 von 312 HP belegt“).</summary>
    public string StatusText
    {
        get
        {
            int usedHp = _patch.Modules.Sum(module => widthOf(module));
            return string.Format(Culture, Text("Rack_Status"), _patch.Modules.Count, _patch.Cables.Count, usedHp, RackPatch.RowCount * RowWidthHp);
        }
    }

    /// <summary>Name des Patches (Kopfleiste).</summary>
    public string SoundName => string.IsNullOrWhiteSpace(_patch.Name) ? InstrumentCatalog.DescribeSound(Definition, Culture) : _patch.Name;

    /// <summary>Notizen des Patches (nur lesen; bearbeitet werden sie beim Speichern auf der Seite „Klänge“).</summary>
    public string Notes => _patch.Notes;

    /// <summary>True, wenn der Patch Notizen hat (Kopfleiste).</summary>
    public bool HasNotes => _patch.Notes.Length > 0;

    InstrumentKind ISoundPresetHost.Kind => InstrumentKind.Rack;

    ILocalizationService ISoundPresetHost.Localization => _localizationService;

    string ISoundPresetHost.CurrentPresetIdentifier => Definition.PresetIdentifier;

    private TrackDefinition Definition => _track.Runtime.Definition;

    /// <summary>Text zu einem Schlüssel.</summary>
    public string Text(string key) => _localizationService[key];

    // ---- Abfragen für die Ansicht ----

    /// <summary>Wert eines Reglers, wie er klingt: beim Makro-Modul gelten die Makros der Instrumentkarte.</summary>
    public double ParameterValue(RackModuleState module, RackParameterDescriptor parameter)
    {
        ArgumentNullException.ThrowIfNull(module);
        ArgumentNullException.ThrowIfNull(parameter);
        if (module.Type == RackModuleCatalog.MacroType)
        {
            int macroIndex = Array.IndexOf(RackMacroProcessor.MacroNames, parameter.Name);
            if (macroIndex >= 0 && Definition.InstrumentMacros.TryGetValue(RackMacros.MacroIdentifier(macroIndex), out double cardValue))
            {
                return parameter.Clamp(cardValue / 100.0);
            }
        }

        return module.GetParameter(parameter.Name, parameter.Default);
    }

    /// <summary>Kabel an einem Eingang oder null.</summary>
    public RackCable? CableAt(int moduleId, string inputName) => _patch.Cables.FirstOrDefault(cable => cable.ToModule == moduleId && cable.ToPort == inputName);

    /// <summary>True, wenn das Modul an diese Stelle passt (ohne andere zu verschieben).</summary>
    public bool IsFree(int row, int position, int widthHp, int ignoredModuleId = 0) => RackLayout.IsFree(_patch, row, position, widthHp, ignoredModuleId, RowWidthHp);

    // ---- Änderungen ----

    /// <summary>
    /// Setzt ein Modul ein; ist die Stelle belegt, rücken die Module rechts davon in derselben Reihe zur Seite (wenn Platz
    /// ist). Liefert die Kennung oder null, wenn es nicht passt.
    /// </summary>
    public int? AddModule(string type, int row, int position)
    {
        RackModuleDescriptor? descriptor = RackModuleCatalog.Find(type);
        if (descriptor is null || !canAdd(descriptor))
        {
            return null;
        }

        int moduleId = _patch.NextModuleId();
        int rowWidth = RowWidthHp;
        bool isPlaced = false;
        Change("add." + moduleId.ToString(CultureInfo.InvariantCulture), patch =>
        {
            RackModuleState state = descriptor.CreateState(moduleId, row, position);
            state.Row = -1;
            patch.Modules.Add(state);
            isPlaced = TryPlace(patch, state, row, position, rowWidth);
            if (!isPlaced)
            {
                patch.Modules.Remove(state);
            }
        });
        return isPlaced ? moduleId : null;
    }

    /// <summary>Setzt ein Modul an der ersten freien Stelle ein (Doppelklick im Browser); null, wenn das Rack voll ist.</summary>
    public int? AddModuleAtFreeSpot(string type)
    {
        RackModuleDescriptor? descriptor = RackModuleCatalog.Find(type);
        if (descriptor is null || !canAdd(descriptor))
        {
            return null;
        }

        if (freeSpot(descriptor.WidthHp) is not { } spot)
        {
            _services?.ReportStatus(Text("Rack_Full"));
            return null;
        }

        return AddModule(type, spot.Row, spot.Position);
    }

    /// <summary>Verschiebt ein Modul (Nachbarn rücken zur Seite, wenn nötig); false, wenn es nicht passt.</summary>
    public bool MoveModule(int moduleId, int row, int position)
    {
        RackModuleState? module = _patch.FindModule(moduleId);
        if (module is null || (module.Row == row && module.Position == position))
        {
            return false;
        }

        bool isPlaced = false;
        int rowWidth = RowWidthHp;
        Change("move." + moduleId.ToString(CultureInfo.InvariantCulture), patch =>
        {
            RackModuleState moved = patch.FindModule(moduleId)!;
            isPlaced = TryPlace(patch, moved, row, position, rowWidth);
        });
        return isPlaced;
    }

    /// <summary>Löscht ein Modul samt seiner Kabel (MIDI und Ausgang bleiben).</summary>
    public void RemoveModule(int moduleId)
    {
        RackModuleState? module = _patch.FindModule(moduleId);
        if (module is null || RackModuleCatalog.Find(module.Type)?.IsFixed == true)
        {
            return;
        }

        Change("remove." + moduleId.ToString(CultureInfo.InvariantCulture), patch =>
        {
            patch.Modules.RemoveAll(candidate => candidate.Id == moduleId);
            patch.Cables.RemoveAll(cable => cable.FromModule == moduleId || cable.ToModule == moduleId);
        });
    }

    /// <summary>Verdoppelt ein Modul mit seinen Reglern (an die nächste freie Stelle).</summary>
    public int? DuplicateModule(int moduleId)
    {
        RackModuleState? module = _patch.FindModule(moduleId);
        RackModuleDescriptor? descriptor = RackModuleCatalog.Find(module?.Type);
        if (module is null || descriptor is null || !canAdd(descriptor) || freeSpot(descriptor.WidthHp) is not { } spot)
        {
            return null;
        }

        int copyId = _patch.NextModuleId();
        Change("duplicate." + copyId.ToString(CultureInfo.InvariantCulture), patch =>
        {
            RackModuleState copy = module.Clone();
            copy.Id = copyId;
            copy.Row = spot.Row;
            copy.Position = spot.Position;
            patch.Modules.Add(copy);
        });
        return copyId;
    }

    /// <summary>Setzt alle Regler eines Moduls auf die Vorgabe.</summary>
    public void ResetModule(int moduleId)
    {
        RackModuleState? module = _patch.FindModule(moduleId);
        RackModuleDescriptor? descriptor = RackModuleCatalog.Find(module?.Type);
        if (module is null || descriptor is null)
        {
            return;
        }

        Change("reset." + moduleId.ToString(CultureInfo.InvariantCulture), patch =>
        {
            RackModuleState target = patch.FindModule(moduleId)!;
            foreach (RackParameterDescriptor parameter in descriptor.Parameters.Where(parameter => !parameter.IsView))
            {
                target.Parameters[parameter.Name] = parameter.Default;
            }
        });
    }

    /// <summary>Stellt mehrere Regler eines Moduls in einem Rückgängig-Schritt (z. B. eine ganze Reihe des Matrix-Sequenzers).</summary>
    public void SetParameters(int moduleId, IReadOnlyDictionary<string, double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        RackModuleState? module = _patch.FindModule(moduleId);
        RackModuleDescriptor? descriptor = RackModuleCatalog.Find(module?.Type);
        if (module is null || descriptor is null)
        {
            return;
        }

        Dictionary<string, double> clamped = [];
        foreach ((string name, double value) in values)
        {
            int index = descriptor.FindParameter(name);
            if (index >= 0 && !descriptor.Parameters[index].IsView)
            {
                clamped[name] = descriptor.Parameters[index].Clamp(value);
                Live?.SetParameter(moduleId, name, clamped[name]);
            }
        }

        _changeCount++;
        Change("params." + moduleId.ToString(CultureInfo.InvariantCulture) + "." + _changeCount.ToString(CultureInfo.InvariantCulture), patch =>
        {
            RackModuleState target = patch.FindModule(moduleId)!;
            foreach ((string name, double value) in clamped)
            {
                target.Parameters[name] = value;
            }
        });
    }

    /// <summary>
    /// Wählt die bearbeitete Reihe eines Moduls mit Reihen (Matrix-Sequenzer) und schaltet „Folgen“ aus, damit die Wahl
    /// stehen bleibt.
    /// </summary>
    public void SelectViewRow(int moduleId, int row)
    {
        RackModuleDescriptor? descriptor = RackModuleCatalog.Find(_patch.FindModule(moduleId)?.Type);
        if (descriptor?.ViewRowParameter is not { } rowName)
        {
            return;
        }

        Dictionary<string, double> values = new(StringComparer.Ordinal) { [rowName] = row };
        if (descriptor.ViewFollowParameter is { } followName)
        {
            values[followName] = 0.0;
        }

        SetParameters(moduleId, values);
    }

    /// <summary>Kopiert die Regler einer Reihe (Tonhöhen und Gates) in die Ablage für Reihen.</summary>
    public void CopyRow(int moduleId, int row)
    {
        RackModuleState? module = _patch.FindModule(moduleId);
        RackModuleDescriptor? descriptor = RackModuleCatalog.Find(module?.Type);
        if (module is null || descriptor is null)
        {
            return;
        }

        // Je Ansicht (Regler 1–16, Gates 1–16) der Wert der Reihe.
        RowClipboard = descriptor.Parameters.Where(parameter => parameter.IsView)
            .ToDictionary(parameter => parameter.Name, parameter => ParameterValue(module, descriptor.ResolveView(parameter, row)), StringComparer.Ordinal);
    }

    /// <summary>True, wenn eine kopierte Reihe zum Einfügen bereitliegt.</summary>
    public static bool CanPasteRow => RowClipboard is not null;

    /// <summary>Fügt die kopierte Reihe in eine Reihe ein (ein Rückgängig-Schritt).</summary>
    public void PasteRow(int moduleId, int row)
    {
        if (RowClipboard is { } clipboard)
        {
            setRow(moduleId, row, view => clipboard.TryGetValue(view.Name, out double value) ? value : null);
        }
    }

    /// <summary>Leert eine Reihe: alle Tonhöhen auf 0, alle Gates aus (ein Rückgängig-Schritt).</summary>
    public void ClearRow(int moduleId, int row) => setRow(moduleId, row, _ => 0.0);

    // Ablage für Reihen (Ansicht → Wert), gemeinsam für alle Racks, damit Reihen zwischen Sounds wandern können.
    private static Dictionary<string, double>? RowClipboard { get; set; }

    // Setzt die Regler einer Reihe aus Werten je Ansicht (null = unverändert).
    private void setRow(int moduleId, int row, Func<RackParameterDescriptor, double?> valueOf)
    {
        RackModuleDescriptor? descriptor = RackModuleCatalog.Find(_patch.FindModule(moduleId)?.Type);
        if (descriptor is null)
        {
            return;
        }

        Dictionary<string, double> values = new(StringComparer.Ordinal);
        foreach (RackParameterDescriptor view in descriptor.Parameters.Where(parameter => parameter.IsView))
        {
            if (valueOf(view) is double value)
            {
                values[descriptor.ResolveView(view, row).Name] = value;
            }
        }

        SetParameters(moduleId, values);
    }

    /// <summary>
    /// Stellt einen Regler. Schnelle Folgeänderungen desselben Reglers sind ein Rückgängig-Schritt. Wirkt sofort im
    /// laufenden Instrument; beim Makro-Modul folgt der Makro-Regler der Instrumentkarte.
    /// </summary>
    public void SetParameter(int moduleId, string parameterName, double value)
    {
        RackModuleState? module = _patch.FindModule(moduleId);
        RackModuleDescriptor? descriptor = RackModuleCatalog.Find(module?.Type);
        int parameterIndex = descriptor?.FindParameter(parameterName) ?? -1;
        if (module is null || descriptor is null || parameterIndex < 0)
        {
            return;
        }

        double clamped = descriptor.Parameters[parameterIndex].Clamp(value);
        Live?.SetParameter(moduleId, parameterName, clamped);
        if (module.Type == RackModuleCatalog.MacroType)
        {
            int macroIndex = Array.IndexOf(RackMacroProcessor.MacroNames, parameterName);
            if (macroIndex >= 0)
            {
                // Der Regler im Rack und der Makro-Regler der Karte sind derselbe: der Wert der Karte entfällt.
                Definition.InstrumentMacros.Remove(RackMacros.MacroIdentifier(macroIndex));
            }
        }

        Change("param." + moduleId.ToString(CultureInfo.InvariantCulture) + "." + parameterName, patch => patch.FindModule(moduleId)!.Parameters[parameterName] = clamped);
    }

    /// <summary>
    /// Steckt ein Kabel von einem Ausgang zu einem Eingang; ein Kabel, das dort schon steckt, wird ersetzt. Die Farbe
    /// kommt reihum aus der Palette. False, wenn die Buchsen nicht passen.
    /// </summary>
    public bool Connect(int fromModule, string fromPort, int toModule, string toPort)
    {
        RackModuleDescriptor? source = RackModuleCatalog.Find(_patch.FindModule(fromModule)?.Type);
        RackModuleDescriptor? target = RackModuleCatalog.Find(_patch.FindModule(toModule)?.Type);
        if (source is null || target is null || source.FindOutput(fromPort) < 0 || target.FindInput(toPort) < 0)
        {
            return false;
        }

        RackCable? existing = CableAt(toModule, toPort);
        if (existing is not null && existing.FromModule == fromModule && existing.FromPort == fromPort)
        {
            return true;
        }

        int color = _patch.Cables.Count == 0 ? 0 : (_patch.Cables[^1].Color + 1) % RackCable.PaletteSize;
        Change("cable", patch =>
        {
            patch.Cables.RemoveAll(cable => cable.ToModule == toModule && cable.ToPort == toPort);
            patch.Cables.Add(new RackCable(fromModule, fromPort, toModule, toPort, existing?.Color ?? color));
        });
        return true;
    }

    /// <summary>Zieht das Kabel an einem Eingang ab.</summary>
    public void Disconnect(int toModule, string toPort)
    {
        if (CableAt(toModule, toPort) is not null)
        {
            Change("cable", patch => patch.Cables.RemoveAll(cable => cable.ToModule == toModule && cable.ToPort == toPort));
        }
    }

    /// <summary>Steckt das Kabel eines Eingangs auf einen anderen Eingang um.</summary>
    public bool MoveCable(int fromInputModule, string fromInputPort, int toModule, string toPort)
    {
        RackCable? cable = CableAt(fromInputModule, fromInputPort);
        RackModuleDescriptor? target = RackModuleCatalog.Find(_patch.FindModule(toModule)?.Type);
        if (cable is null || target is null || target.FindInput(toPort) < 0)
        {
            return false;
        }

        Change("cable", patch =>
        {
            patch.Cables.RemoveAll(candidate => (candidate.ToModule == fromInputModule && candidate.ToPort == fromInputPort) || (candidate.ToModule == toModule && candidate.ToPort == toPort));
            patch.Cables.Add(cable with { ToModule = toModule, ToPort = toPort });
        });
        return true;
    }

    /// <summary>Färbt das Kabel an einem Eingang um.</summary>
    public void SetCableColor(int toModule, string toPort, int color)
    {
        if (CableAt(toModule, toPort) is { } cable && cable.Color != color)
        {
            Change("cable.color", patch =>
            {
                int index = patch.Cables.FindIndex(candidate => candidate.ToModule == toModule && candidate.ToPort == toPort);
                patch.Cables[index] = cable with { Color = Math.Clamp(color, 0, RackCable.PaletteSize - 1) };
            });
        }
    }

    /// <summary>
    /// Liest die Engine (etwa 30-mal je Sekunde aus der Ansicht): Rechenlast des Racks. LEDs, LCDs und Oszilloskop liest
    /// die Ansicht direkt aus <see cref="Live"/>.
    /// </summary>
    public void RefreshLive()
    {
        VoiceSource?.RefreshLive();
        if (Live?.CurrentPlan is not { } plan)
        {
            CpuText = string.Empty;
            CpuLoad = 0.0;
            return;
        }

        // Ticks je Block aller Module → Anteil an der Blockdauer (Block = 32 interne Samples).
        double ticks = plan.Processors.Sum(processor => processor.AverageTicksPerBlock);
        double blockSeconds = RackModuleProcessor.BlockSize / Math.Max(1.0, Live.Context.SampleRate);
        double load = ticks / Stopwatch.Frequency / blockSeconds;
        CpuLoad = load;
        CpuText = "CPU " + (load * 100.0).ToString("0.0", Culture) + " %";
    }

    /// <summary>Liest den Patch neu aus der Spur (anderer Patch, Rückgängig).</summary>
    public void Reload()
    {
        _patch = loadStoredPatch();
        _patchData = RackSerializer.Encode(_patch);
        raiseChanged();
        Presets.Refresh();
        OnPropertyChanged(nameof(SoundName));
    }

    /// <summary>Ändert den Patch (ein Rückgängig-Schritt; schnelle Folgeänderungen mit gleichem Schlüssel verschmelzen).</summary>
    internal void Change(string mergeKey, Action<RackPatch> apply)
    {
        RackPatch changed = _patch.Clone();
        apply(changed);
        changed.Normalize();
        string newData = RackSerializer.Encode(changed);
        if (newData == _patchData)
        {
            return;
        }

        string previousData = Definition.InstrumentData;
        storeData(newData);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "rack." + mergeKey, previousData, newData, storeData, "Edit_RackPatch"));
    }

    /// <summary>
    /// Setzt ein Modul an eine Stelle im Patch: frei → direkt; sonst rücken die Module ab dieser Stelle in derselben Reihe
    /// nach rechts, soweit die Reihe (<paramref name="rowWidthHp"/>) reicht. False, wenn es nicht passt (der Patch bleibt
    /// dann unverändert).
    /// </summary>
    public static bool TryPlace(RackPatch patch, RackModuleState module, int row, int position, int rowWidthHp)
    {
        ArgumentNullException.ThrowIfNull(patch);
        ArgumentNullException.ThrowIfNull(module);
        int width = widthOf(module);
        if (row < 0 || row >= RackPatch.RowCount || width > rowWidthHp)
        {
            return false;
        }

        position = Math.Clamp(position, 0, rowWidthHp - width);
        if (RackLayout.IsFree(patch, row, position, width, module.Id, rowWidthHp))
        {
            module.Row = row;
            module.Position = position;
            return true;
        }

        // Ein Modul, das links beginnt und in die Stelle hineinragt, bleibt: eingefügt wird hinter ihm.
        List<RackModuleState> others = [.. patch.Modules.Where(other => other.Id != module.Id && other.Row == row).OrderBy(other => other.Position)];
        foreach (RackModuleState other in others)
        {
            if (other.Position < position && other.Position + widthOf(other) > position)
            {
                position = other.Position + widthOf(other);
            }
        }

        int cursor = position + width;
        List<(RackModuleState Module, int Position)> shifts = [];
        foreach (RackModuleState other in others.Where(other => other.Position + widthOf(other) > position))
        {
            int newPosition = Math.Max(other.Position, cursor);
            shifts.Add((other, newPosition));
            cursor = newPosition + widthOf(other);
        }

        if (cursor > rowWidthHp || position + width > rowWidthHp)
        {
            return false;
        }

        foreach ((RackModuleState other, int newPosition) in shifts)
        {
            other.Position = newPosition;
        }

        module.Row = row;
        module.Position = position;
        return true;
    }

    // Freie Stelle: zuerst im sichtbaren Bereich, sonst bis zum äußersten Modul.
    private (int Row, int Position)? freeSpot(int widthHp)
        => RackLayout.FindFreeSpot(_patch, widthHp, AvailableWidthHp) ?? RackLayout.FindFreeSpot(_patch, widthHp, RowWidthHp);

    // Breite eines Moduls in HP (unbekannte Module: Leerplatz).
    private static int widthOf(RackModuleState module) => RackModuleCatalog.Find(module.Type)?.WidthHp ?? RackModuleCatalog.BlankWidthHp;

    // Feste Module nur einmal, Makro höchstens einmal.
    private bool canAdd(RackModuleDescriptor descriptor)
    {
        if ((descriptor.IsFixed || descriptor.IsSingleton) && _patch.Modules.Any(module => module.Type == descriptor.Type))
        {
            _services?.ReportStatus(string.Format(Culture, Text("Rack_OnlyOnce"), descriptor.Name.ForCulture(Culture)));
            return false;
        }

        if (_patch.Modules.Count >= RackPatch.MaximumModules)
        {
            _services?.ReportStatus(Text("Rack_Full"));
            return false;
        }

        return true;
    }

    void ISoundPresetHost.LoadSound(TrackSoundState sound, string descriptionKey) => _ = _track.ApplySoundAsync(sound, descriptionKey);

    string ISoundPresetHost.EncodeSoundForSaving(string name) => RackSerializer.Encode(patchWithCardMacros(name.Trim()));

    bool ISoundPresetHost.HasNotes => true;

    string ISoundPresetHost.EncodeSoundForSaving(string name, string notes)
    {
        RackPatch named = patchWithCardMacros(name.Trim());
        named.Notes = notes ?? string.Empty;
        return RackSerializer.Encode(named);
    }

    void ISoundPresetHost.UseUserPreset(UserPreset preset)
    {
        Definition.InstrumentData = preset.Data;
        Definition.PresetIdentifier = preset.Identifier;
        Definition.InstrumentMacros.Clear();
        _card.RefreshEngine();
        Reload();
    }

    // Der Patch so, wie er klingt: mit den Makros und der Lautstärke der Instrumentkarte.
    private RackPatch patchWithCardMacros(string name)
    {
        RackPatch named = _patch.Clone();
        named.Name = name;
        Dictionary<string, double> macros = Definition.InstrumentMacros;
        RackMacros.Apply(named, (identifier, fallback) => macros.TryGetValue(identifier, out double value) ? value : fallback);
        return named.Normalize();
    }

    // Patch der Spur: eigene Daten oder der Werks-Patch, dessen Pegelabgleich dabei in den Patch wandert (bleibt beim
    // Bearbeiten gleich laut).
    private RackPatch loadStoredPatch()
    {
        TrackDefinition definition = Definition;
        if (RackSerializer.TryDecode(definition.InstrumentData) is { } stored)
        {
            return stored;
        }

        RackPatch preset = (RackPresets.FindByIdentifier(definition.PresetIdentifier) ?? RackPresets.Default).CreateParameters();
        preset.OutputTrimDecibels += InstrumentLevelCalibration.TrimDecibels(definition);
        if (string.IsNullOrEmpty(preset.Name))
        {
            preset.Name = InstrumentCatalog.DescribeSound(definition, Culture);
        }

        return preset.Normalize();
    }

    // Übernimmt Daten in die Spur und die Engine.
    private void storeData(string instrumentData)
    {
        Definition.InstrumentData = instrumentData;
        _patch = loadStoredPatch();
        _patchData = RackSerializer.Encode(_patch);
        _card.RefreshEngine();
        raiseChanged();
    }

    // Ansicht und abhängige Texte aktualisieren.
    private void raiseChanged()
    {
        PatchChanged?.Invoke(this, EventArgs.Empty);
        OnPropertyChanged(nameof(Patch));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(Notes));
        OnPropertyChanged(nameof(HasNotes));
        OnPropertyChanged(nameof(ShowsVoiceSource));
        OnPropertyChanged(nameof(SoundName));
        OnPropertyChanged(nameof(RowWidthHp));
    }

    // Browser nach Suche und Gruppen neu aufbauen.
    private void rebuildBrowser()
    {
        string search = _moduleSearch.Trim();
        _browserGroups =
        [
            .. RackModuleCatalog.All
                .Where(descriptor => !descriptor.IsFixed)
                .Select(descriptor => new RackBrowserItemViewModel(descriptor, Culture, item => AddModuleAtFreeSpot(item.Type)))
                .Where(item => search.Length == 0 || item.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase) || item.Description.Contains(search, StringComparison.CurrentCultureIgnoreCase))
                .GroupBy(item => item.Descriptor.Group)
                .OrderBy(group => group.Key)
                .Select(group => new RackBrowserGroupViewModel(RackModuleCatalog.GroupName(group.Key).ForCulture(Culture), [.. group])),
        ];
        OnPropertyChanged(nameof(BrowserGroups));
    }
}
