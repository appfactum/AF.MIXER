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
public sealed record RackEditorServices(RackPresetLibrary Library, IDialogService Dialogs, Action<string> ReportStatus);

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

/// <summary>Ein Patch in der Auswahlliste der Kopfleiste.</summary>
/// <param name="Identifier">Kennung („rack.basic“, „user:…“).</param>
/// <param name="Name">Name.</param>
/// <param name="Data">Daten eigener Patches (leer bei Werks-Patches).</param>
public sealed record RackPatchChoice(string Identifier, string Name, string Data)
{
    /// <inheritdoc />
    public override string ToString() => Name;
}

/// <summary>
/// Editor von AF.Rack im Instrumentfenster. Seite „Rack“: links der Modul-Browser (Suche, Gruppen), rechts das Rack
/// mit zwei bis vier Reihen zu 104 HP, unten eine kleine Tastatur und die Belegung. Die Frontplatten zeichnet die Ansicht
/// aus den Modulbeschreibungen; dieses Modell führt alle Änderungen aus (Module einsetzen, verschieben, löschen, Kabel
/// stecken, Regler drehen) – jede ist ein Rückgängig-Schritt, schnelle Folgeänderungen desselben Reglers verschmelzen.
/// Seite „Klänge“: Werks- und eigene Patches.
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
    private RackPatch _patch;
    private string _patchData;
    private RackEditorPage _page;
    private string _moduleSearch = string.Empty;
    private IReadOnlyList<RackBrowserGroupViewModel> _browserGroups = [];
    private RackBrowserItemViewModel? _selectedBrowserItem;
    private string _cpuText = string.Empty;
    private int _heldNote = -1;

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
        UndoCommand = new RelayCommand(() => _undoHistory.Undo());
        RedoCommand = new RelayCommand(() => _undoHistory.Redo());
        PreviousPatchCommand = new RelayCommand(() => stepPatch(-1));
        NextPatchCommand = new RelayCommand(() => stepPatch(1));
        SavePatchCommand = new RelayCommand(() => Page = RackEditorPage.Presets);
        AddRowCommand = new RelayCommand(() => Change("rows", patch => patch.Rows++), () => _patch.Rows < RackPatch.MaximumRows);
        RemoveRowCommand = new RelayCommand(removeLastRow, () => _patch.Rows > RackPatch.MinimumRows);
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

    /// <summary>Belegung („13 Module · 10 Kabel · 110 von 208 HP belegt“).</summary>
    public string StatusText
    {
        get
        {
            int usedHp = _patch.Modules.Sum(module => widthOf(module));
            return string.Format(Culture, Text("Rack_Status"), _patch.Modules.Count, _patch.Cables.Count, usedHp, _patch.Rows * RackPatch.RowWidthHp);
        }
    }

    /// <summary>Name des Patches (Kopfleiste).</summary>
    public string SoundName => string.IsNullOrWhiteSpace(_patch.Name) ? InstrumentCatalog.DescribeSound(Definition, Culture) : _patch.Name;

    /// <summary>Notizen des Patches (änderbar, ein Rückgängig-Schritt je Bearbeitung).</summary>
    public string Notes
    {
        get => _patch.Notes;
        set
        {
            string text = value ?? string.Empty;
            if (text != _patch.Notes)
            {
                Change("notes", patch => patch.Notes = text);
            }
        }
    }

    /// <summary>Werks- und eigene Patches für die Auswahl in der Kopfleiste.</summary>
    public IReadOnlyList<RackPatchChoice> PatchChoices =>
    [
        .. RackPresets.Factory.Select(entry => new RackPatchChoice(entry.Preset.Identifier, entry.Preset.Name.ForCulture(Culture), string.Empty)),
        .. (_services?.Library.Presets ?? []).Select(preset => new RackPatchChoice(preset.Identifier, preset.Name, preset.Data)),
    ];

    /// <summary>Der gespielte Patch in der Auswahl (setzen lädt einen anderen, rückgängig zu machen).</summary>
    public RackPatchChoice? SelectedPatchChoice
    {
        get => PatchChoices.FirstOrDefault(choice => choice.Identifier == Definition.PresetIdentifier);
        set
        {
            if (value is not null && value.Identifier != Definition.PresetIdentifier)
            {
                loadChoice(value);
            }
        }
    }

    /// <summary>Rückgängig.</summary>
    public IRelayCommand UndoCommand { get; }

    /// <summary>Wiederholen.</summary>
    public IRelayCommand RedoCommand { get; }

    /// <summary>Vorheriger Patch.</summary>
    public IRelayCommand PreviousPatchCommand { get; }

    /// <summary>Nächster Patch.</summary>
    public IRelayCommand NextPatchCommand { get; }

    /// <summary>Speichern: öffnet die Seite „Klänge“ mit Namensfeld.</summary>
    public IRelayCommand SavePatchCommand { get; }

    /// <summary>Eine Reihe anfügen (höchstens vier).</summary>
    public IRelayCommand AddRowCommand { get; }

    /// <summary>Die letzte Reihe entfernen, wenn sie leer ist (mindestens zwei).</summary>
    public IRelayCommand RemoveRowCommand { get; }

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
    public bool IsFree(int row, int position, int widthHp, int ignoredModuleId = 0) => RackLayout.IsFree(_patch, row, position, widthHp, ignoredModuleId);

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
        bool isPlaced = false;
        Change("add." + moduleId.ToString(CultureInfo.InvariantCulture), patch =>
        {
            RackModuleState state = descriptor.CreateState(moduleId, row, position);
            patch.Modules.Add(state);
            isPlaced = TryPlace(patch, state, row, position);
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

        if (RackLayout.FindFreeSpot(_patch, descriptor.WidthHp) is not { } spot)
        {
            if (_patch.Rows >= RackPatch.MaximumRows)
            {
                _services?.ReportStatus(Text("Rack_Full"));
                return null;
            }

            spot = (_patch.Rows, 0);
            Change("rows", patch => patch.Rows++);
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
        Change("move." + moduleId.ToString(CultureInfo.InvariantCulture), patch =>
        {
            RackModuleState moved = patch.FindModule(moduleId)!;
            isPlaced = TryPlace(patch, moved, row, position);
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
        if (module is null || descriptor is null || !canAdd(descriptor) || RackLayout.FindFreeSpot(_patch, descriptor.WidthHp) is not { } spot)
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
            foreach (RackParameterDescriptor parameter in descriptor.Parameters)
            {
                target.Parameters[parameter.Name] = parameter.Default;
            }
        });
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
        if (Live?.CurrentPlan is not { } plan)
        {
            CpuText = string.Empty;
            return;
        }

        // Ticks je Block aller Module → Anteil an der Blockdauer (Block = 32 interne Samples).
        double ticks = plan.Processors.Sum(processor => processor.AverageTicksPerBlock);
        double blockSeconds = RackModuleProcessor.BlockSize / Math.Max(1.0, Live.Context.SampleRate);
        double load = ticks / Stopwatch.Frequency / blockSeconds;
        CpuText = "CPU " + (load * 100.0).ToString("0.0", Culture) + " %";
    }

    /// <summary>Spielt eine Taste der kleinen Tastatur (an) oder lässt sie los (aus).</summary>
    public void PlayNote(int noteNumber, bool isNoteOn)
    {
        if (isNoteOn)
        {
            if (_heldNote >= 0 && _heldNote != noteNumber)
            {
                _track.SendLiveNote(false, _heldNote, 0.0);
            }

            _heldNote = noteNumber;
            _track.SendLiveNote(true, noteNumber, 0.8);
        }
        else if (_heldNote == noteNumber)
        {
            _track.SendLiveNote(false, noteNumber, 0.0);
            _heldNote = -1;
        }
    }

    /// <summary>Fenster geschlossen: eine gehaltene Taste der Tastatur beenden.</summary>
    public void EndAudition()
    {
        if (_heldNote >= 0)
        {
            _track.SendLiveNote(false, _heldNote, 0.0);
            _heldNote = -1;
        }
    }

    /// <summary>Liest den Patch neu aus der Spur (anderer Patch, Rückgängig).</summary>
    public void Reload()
    {
        _patch = loadStoredPatch();
        _patchData = RackSerializer.Encode(_patch);
        raiseChanged();
        Presets.Refresh();
        OnPropertyChanged(nameof(SoundName));
        OnPropertyChanged(nameof(PatchChoices));
        OnPropertyChanged(nameof(SelectedPatchChoice));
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
    /// nach rechts, soweit die Reihe reicht. False, wenn es nicht passt (der Patch bleibt dann unverändert).
    /// </summary>
    public static bool TryPlace(RackPatch patch, RackModuleState module, int row, int position)
    {
        ArgumentNullException.ThrowIfNull(patch);
        ArgumentNullException.ThrowIfNull(module);
        int width = widthOf(module);
        if (row < 0 || row >= patch.Rows)
        {
            return false;
        }

        position = Math.Clamp(position, 0, RackPatch.RowWidthHp - width);
        if (RackLayout.IsFree(patch, row, position, width, module.Id))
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

        if (cursor > RackPatch.RowWidthHp || position + width > RackPatch.RowWidthHp)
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

    // Letzte Reihe entfernen – nur wenn sie leer ist.
    private void removeLastRow()
    {
        int lastRow = _patch.Rows - 1;
        if (_patch.Modules.Any(module => module.Row == lastRow))
        {
            _services?.ReportStatus(Text("Rack_RowNotEmpty"));
            return;
        }

        Change("rows", patch => patch.Rows--);
    }

    // Vorheriger/nächster Patch der Auswahl.
    private void stepPatch(int direction)
    {
        IReadOnlyList<RackPatchChoice> choices = PatchChoices;
        if (choices.Count == 0)
        {
            return;
        }

        int index = choices.ToList().FindIndex(choice => choice.Identifier == Definition.PresetIdentifier);
        int next = ((index < 0 ? 0 : index + direction) + choices.Count) % choices.Count;
        loadChoice(choices[next]);
    }

    // Lädt einen Patch der Auswahl (rückgängig zu machen).
    private void loadChoice(RackPatchChoice choice)
        => ((ISoundPresetHost)this).LoadSound(new TrackSoundState(InstrumentKind.Rack, choice.Identifier, choice.Data, string.Empty, 0), "Edit_ChangeSound");

    void ISoundPresetHost.LoadSound(TrackSoundState sound, string descriptionKey) => _ = _track.ApplySoundAsync(sound, descriptionKey);

    string ISoundPresetHost.EncodeSoundForSaving(string name) => RackSerializer.Encode(patchWithCardMacros(name.Trim()));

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
        OnPropertyChanged(nameof(SoundName));
        AddRowCommand.NotifyCanExecuteChanged();
        RemoveRowCommand.NotifyCanExecuteChanged();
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
