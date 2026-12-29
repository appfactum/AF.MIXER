using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Instrument-Fenster einer Spur: einheitlicher Rahmen (Spur, Preset mit Vor/Zurück, Vergleich mit dem Preset,
/// Zurücksetzen) und der Inhalt des Instruments. Eingebaute Instrumente zeigen alle Regler, Instrument-Plugins
/// ihren Zustand, die Plugin-Oberfläche (angedockt oder frei) und die Parametersuche.
/// </summary>
/// <remarks>
/// Es gibt höchstens ein Fenster je Spur. Ob es offen ist und wo es steht, speichert das Projekt
/// (<see cref="TrackDefinition.InstrumentEditor"/>); nach dem Laden öffnet AF.MIXER es wieder.
/// </remarks>
public sealed partial class InstrumentEditorViewModel : ObservableObject
{
    private readonly ILocalizationService _localizationService;
    private readonly Action<InstrumentEditorViewModel> _close;
    private readonly UndoHistory _undoHistory;
    private readonly FmEditorServices? _fmServices;
    private FmEditorViewModel? _fmEditor;
    private readonly MonoEditorServices? _monoServices;
    private MonoEditorViewModel? _monoEditor;
    private readonly OrganEditorServices? _organServices;
    private OrganEditorViewModel? _organEditor;
    private readonly KeysEditorServices? _keysServices;
    private KeysEditorViewModel? _keysEditor;
    private readonly WaveEditorServices? _waveServices;
    private readonly PolyEditorServices? _polyServices;
    private WaveEditorViewModel? _waveEditor;
    private PolyEditorViewModel? _polyEditor;
    private readonly SawEditorServices? _sawServices;
    private SawEditorViewModel? _sawEditor;
    private PadsEditorViewModel? _padsEditor;
    private readonly PadsEditorServices? _padsServices;
    private SamplerEditorViewModel? _samplerEditor;
    private readonly SamplerEditorServices? _samplerServices;
    private GmEditorViewModel? _gmEditor;
    private readonly RackEditorServices? _rackServices;
    private RackEditorViewModel? _rackEditor;
    private readonly GmEditorServices? _gmServices;
    private readonly SwarmEditorServices? _swarmServices;
    private SwarmEditorViewModel? _swarmEditor;
    private readonly MateriaEditorServices? _materiaServices;
    private MateriaEditorViewModel? _materiaEditor;
    private readonly VectorEditorServices? _vectorServices;
    private VectorEditorViewModel? _vectorEditor;
    private readonly NebulaEditorServices? _nebulaServices;
    private NebulaEditorViewModel? _nebulaEditor;
    private readonly PrismaEditorServices? _prismaServices;
    private PrismaEditorViewModel? _prismaEditor;

    /// <summary>Erzeugt das Fenster-Modell.</summary>
    /// <param name="track">Spur.</param>
    /// <param name="card">Instrument-Karte der Spur (Regler, Plugin-Zustand).</param>
    /// <param name="localizationService">Texte.</param>
    /// <param name="close">Schließt das Fenster (Hauptfenster entfernt es aus der Liste).</param>
    /// <param name="undoHistory">Rückgängig-Verlauf (Klangänderungen im Editor).</param>
    /// <param name="level">Komplexitätsstufe des Bereichs „Editor“.</param>
    /// <param name="fmServices">Preset-Bibliothek und Dialoge für den FM-Editor (optional).</param>
    /// <param name="monoServices">Preset-Bibliothek und Dialoge für den Editor des AF Mono (optional).</param>
    /// <param name="organServices">Preset-Bibliothek und Dialoge für den Editor der AF Organ (optional).</param>
    /// <param name="layoutStore">Speicher der frei angeordneten Reiter (optional; ohne: nur bis zum Schließen).</param>
    /// <param name="keysServices">Preset-Bibliothek und Dialoge für den Editor der AF Keys (optional).</param>
    /// <param name="waveServices">Preset-Bibliothek und Dialoge für den Editor von AF Wave (optional).</param>
    /// <param name="polyServices">Preset-Bibliothek und Dialoge für den Editor von AF Poly (optional).</param>
    /// <param name="padsServices">Kits, Dialoge und Projekt-Dienste für den Editor von AF Pads (optional).</param>
    /// <param name="samplerServices">Dialoge, Projekt-Dienste und Stem-Trennung für den Editor des AF Sampler (optional).</param>
    /// <param name="sawServices">Preset-Bibliothek und Dialoge für den Editor von AF Saw (optional).</param>
    /// <param name="gmServices">Klangbank des Projekts, Datei-Dialog und Favoriten für den Editor des AF GMSynth (optional).</param>
    public InstrumentEditorViewModel(TrackViewModel track, InstrumentCardViewModel card, ILocalizationService localizationService, Action<InstrumentEditorViewModel> close, UndoHistory undoHistory, AreaLevel level, FmEditorServices? fmServices = null, MonoEditorServices? monoServices = null, OrganEditorServices? organServices = null, IEditorLayoutStore? layoutStore = null, KeysEditorServices? keysServices = null, WaveEditorServices? waveServices = null, PolyEditorServices? polyServices = null, PadsEditorServices? padsServices = null, SamplerEditorServices? samplerServices = null, SawEditorServices? sawServices = null, GmEditorServices? gmServices = null, RackEditorServices? rackServices = null, SwarmEditorServices? swarmServices = null, MateriaEditorServices? materiaServices = null, VectorEditorServices? vectorServices = null, NebulaEditorServices? nebulaServices = null, PrismaEditorServices? prismaServices = null)
    {
        Layout = new EditorLayoutViewModel(layoutStore ?? new MemoryEditorLayoutStore());
        Track = track;
        Card = card;
        _localizationService = localizationService;
        _close = close;
        _undoHistory = undoHistory;
        _fmServices = fmServices;
        _monoServices = monoServices;
        _organServices = organServices;
        _keysServices = keysServices;
        _waveServices = waveServices;
        _polyServices = polyServices;
        _padsServices = padsServices;
        _samplerServices = samplerServices;
        _sawServices = sawServices;
        _gmServices = gmServices;
        _rackServices = rackServices;
        _swarmServices = swarmServices;
        _materiaServices = materiaServices;
        _vectorServices = vectorServices;
        _nebulaServices = nebulaServices;
        _prismaServices = prismaServices;
        Level = level;
        level.PropertyChanged += (_, _) =>
        {
            RaiseLayoutScopeIfChanged();
            OnPropertyChanged(nameof(ShowsFmEditor));
            OnPropertyChanged(nameof(ShowsMonoEditor));
            OnPropertyChanged(nameof(ShowsOrganEditor));
            OnPropertyChanged(nameof(ShowsKeysEditor));
            OnPropertyChanged(nameof(ShowsWaveEditor));
            OnPropertyChanged(nameof(ShowsPolyEditor));
            OnPropertyChanged(nameof(ShowsSawEditor));
            OnPropertyChanged(nameof(ShowsPadsEditor));
            OnPropertyChanged(nameof(ShowsSamplerEditor));
            OnPropertyChanged(nameof(ShowsGmEditor));
            OnPropertyChanged(nameof(ShowsRackEditor));
            OnPropertyChanged(nameof(ShowsSwarmEditor));
            OnPropertyChanged(nameof(ShowsMateriaEditor));
            OnPropertyChanged(nameof(ShowsVectorEditor));
            OnPropertyChanged(nameof(ShowsNebulaEditor));
            OnPropertyChanged(nameof(ShowsPrismaEditor));
            OnPropertyChanged(nameof(ShowsParameterList));
            OnPropertyChanged(nameof(ShowsGenericContent));
        };
        ResetCommand = new RelayCommand(ResetSound, CanResetSound);
        card.ResetCommand.CanExecuteChanged += (_, _) => ResetCommand.NotifyCanExecuteChanged();
        UpdateInstrumentEditor();
        PreviousPresetCommand = new RelayCommand(() => StepPreset(-1), () => HasPresets);
        NextPresetCommand = new RelayCommand(() => StepPreset(+1), () => HasPresets);
        CloseCommand = new RelayCommand(() => _close(this));
        TogglePluginDockCommand = new RelayCommand(() => IsPluginEditorDocked = !IsPluginEditorDocked);
        card.PropertyChanged += (_, eventArguments) => OnCardPropertyChanged(eventArguments.PropertyName);
        track.SoundChanged += (_, _) =>
        {
            RaiseSoundChanged();
            ResetCommand.NotifyCanExecuteChanged();
        };
        track.PropertyChanged += (_, eventArguments) =>
        {
            if (eventArguments.PropertyName is nameof(TrackViewModel.Name) or nameof(TrackViewModel.ColorResourceKey))
            {
                OnPropertyChanged(nameof(Title));
                OnPropertyChanged(nameof(TrackName));
                OnPropertyChanged(nameof(TrackColorKey));
            }
        };
    }

    /// <summary>Spur.</summary>
    public TrackViewModel Track { get; }

    /// <summary>
    /// Zurücksetzen im Kopf des Fensters: Schnellregler auf die Preset-Werte und – beim FM-Synthesizer – den im Editor
    /// geänderten Klang zurück auf das Preset. Beides rückgängig zu machen.
    /// </summary>
    public IRelayCommand ResetCommand { get; }

    /// <summary>Instrument-Karte der Spur (dieselben Regler wie in der Geräte-Kette).</summary>
    public InstrumentCardViewModel Card { get; }

    /// <summary>Kennung der Spur (ein Fenster je Spur).</summary>
    public Guid TrackIdentifier => Track.Runtime.Definition.Identifier;

    /// <summary>Gespeicherter Zustand des Fensters.</summary>
    public InstrumentEditorWindowState WindowState => Track.Runtime.Definition.InstrumentEditor;

    /// <summary>Fenstertitel („Keys – FM-Synth“).</summary>
    public string Title => Track.Name + " – " + Card.InstrumentName;

    /// <summary>Name der Spur.</summary>
    public string TrackName => Track.Name;

    /// <summary>Ressourcenschlüssel der Spurfarbe.</summary>
    public string TrackColorKey => Track.ColorResourceKey;

    /// <summary>True für Instrument-Plugins.</summary>
    public bool IsPlugin => Card.IsPlugin;

    /// <summary>True für eingebaute Instrumente ohne eigenen Editor (allgemeine Reglerliste).</summary>
    public bool IsBuiltIn => !Card.IsPlugin && _fmEditor is null && _monoEditor is null && _organEditor is null && _keysEditor is null && _waveEditor is null && _polyEditor is null && _sawEditor is null && _padsEditor is null && _samplerEditor is null && _gmEditor is null && _rackEditor is null && _swarmEditor is null && _materiaEditor is null && _vectorEditor is null && _nebulaEditor is null && _prismaEditor is null;

    /// <summary>Eingebautes Instrument (kein Plugin): Vergleich und Zurücksetzen in der Kopfzeile.</summary>
    public bool IsBuiltInInstrument => !Card.IsPlugin;

    /// <summary>Den FM-Editor zeigen (alle Stufen; Einsteiger sehen die großen Regler der Karte und das Pad).</summary>
    public bool ShowsFmEditor => _fmEditor is not null;

    /// <summary>Die allgemeine Reglerliste zeigen.</summary>
    public bool ShowsParameterList => !Card.IsPlugin && !ShowsFmEditor && !ShowsMonoEditor && !ShowsOrganEditor && !ShowsKeysEditor && !ShowsWaveEditor && !ShowsPolyEditor && !ShowsSawEditor && !ShowsPadsEditor && !ShowsSamplerEditor && !ShowsGmEditor && !ShowsRackEditor && !ShowsSwarmEditor && !ShowsMateriaEditor && !ShowsVectorEditor && !ShowsNebulaEditor && !ShowsPrismaEditor;

    /// <summary>Weder FM- noch AF-Mono-Editor: allgemeiner Inhalt (Reglerliste bzw. Plugin).</summary>
    public bool ShowsGenericContent => !ShowsFmEditor && !ShowsMonoEditor && !ShowsOrganEditor && !ShowsKeysEditor && !ShowsWaveEditor && !ShowsPolyEditor && !ShowsSawEditor && !ShowsPadsEditor && !ShowsSamplerEditor && !ShowsGmEditor && !ShowsRackEditor && !ShowsSwarmEditor && !ShowsMateriaEditor && !ShowsVectorEditor && !ShowsNebulaEditor && !ShowsPrismaEditor;

    /// <summary>Den Editor des AF GMSynth zeigen (alle Stufen).</summary>
    public bool ShowsGmEditor => _gmEditor is not null;

    /// <summary>AF.Rack: eigener Editor mit dem Rack.</summary>
    public bool ShowsRackEditor => _rackEditor is not null;

    /// <summary>Editor von AF.Rack (nur bei Spuren mit AF.Rack).</summary>
    public RackEditorViewModel? RackEditor => _rackEditor;

    /// <summary>Auswahl der Stimme (AF Mono, AF Poly, AF Rack); null ohne Hauptfenster.</summary>
    public Voices.VoiceSourceViewModel? VoiceSource => _polyServices?.Voice;

    /// <summary>Im Signalweg gewähltes Modul (AF Mono, AF Poly), damit es einen Neuaufbau übersteht; leer bei anderen.</summary>
    public string SelectedModuleId
    {
        get => _monoEditor?.SignalPath.SelectedModule?.Id ?? _polyEditor?.SignalPath.SelectedModule?.Id ?? string.Empty;
        set
        {
            _monoEditor?.SignalPath.Select(value);
            _polyEditor?.SignalPath.Select(value);
        }
    }

    /// <summary>AF Schwarm: eigener Editor mit der Bühne.</summary>
    public bool ShowsSwarmEditor => _swarmEditor is not null;

    /// <summary>Editor von AF Schwarm; null für andere Instrumente.</summary>
    public SwarmEditorViewModel? SwarmEditor => _swarmEditor;

    /// <summary>Editor des AF GMSynth; null für andere Instrumente.</summary>
    public GmEditorViewModel? GmEditor => _gmEditor;

    /// <summary>Den Editor des AF Mono zeigen (alle Stufen; Einsteiger sehen große Regler und das Pad).</summary>
    public bool ShowsMonoEditor => _monoEditor is not null;

    /// <summary>Layout-Modus und gespeicherte Anordnungen der Reiter.</summary>
    public EditorLayoutViewModel Layout { get; }

    /// <summary>
    /// Bereich der Anordnung: Instrument, Reiter, Stufe – jede Kombination hat ihre eigene Anordnung, weil dort andere
    /// Kästen zu sehen sind.
    /// </summary>
    public string LayoutScope
    {
        get
        {
            string page = _fmEditor is not null ? "Fm|" + _fmEditor.Page
                : _monoEditor is not null ? "Mono|" + _monoEditor.Page
                : _organEditor is not null ? "Organ|" + _organEditor.Page
                : _keysEditor is not null ? "Keys|" + _keysEditor.Page
                : _waveEditor is not null ? "Wave|" + _waveEditor.Page
                : _polyEditor is not null ? "Poly|" + _polyEditor.Page
                : _sawEditor is not null ? "Saw|" + _sawEditor.Page
                : _materiaEditor is not null ? "Materia|" + _materiaEditor.Page
                : _vectorEditor is not null ? "Vector|" + _vectorEditor.Page
                : _nebulaEditor is not null ? "Nebula|" + _nebulaEditor.Page
                : _prismaEditor is not null ? "Prisma|" + _prismaEditor.Page
                : _padsEditor is not null ? "Pads|" + _padsEditor.Page
                : _samplerEditor is not null ? "Sampler|" + _samplerEditor.Sound.Mode
                : Card.IsPlugin ? "Plugin" : "Generic";
            return Track.InstrumentKind + "|" + page + "|" + Level.Level;
        }
    }

    /// <summary>Eigener Editor des AF Mono; null bei anderen Instrumenten.</summary>
    public MonoEditorViewModel? MonoEditor => _monoEditor;

    /// <summary>Den Editor der AF Organ zeigen (alle Stufen; Einsteiger sehen oberes Manual, Leslie und Pad).</summary>
    public bool ShowsOrganEditor => _organEditor is not null;

    /// <summary>Eigener Editor der AF Organ; null bei anderen Instrumenten.</summary>
    public OrganEditorViewModel? OrganEditor => _organEditor;

    /// <summary>Den Editor der AF Keys zeigen (alle Stufen; Einsteiger sehen Modelle, große Regler und Pad).</summary>
    public bool ShowsKeysEditor => _keysEditor is not null;

    /// <summary>Eigener Editor der AF Keys; null bei anderen Instrumenten.</summary>
    public KeysEditorViewModel? KeysEditor => _keysEditor;

    /// <summary>Den Editor von AF Wave zeigen (alle Stufen; Einsteiger sehen große Regler, Wellen und Pad).</summary>
    public bool ShowsWaveEditor => _waveEditor is not null;

    /// <summary>Eigener Editor von AF Wave; null bei anderen Instrumenten.</summary>
    public WaveEditorViewModel? WaveEditor => _waveEditor;

    /// <summary>Den Editor von AF Poly zeigen (alle Stufen; Einsteiger sehen große Regler, Stimmen und Pad).</summary>
    public bool ShowsPolyEditor => _polyEditor is not null;

    /// <summary>Eigener Editor von AF Poly; null bei anderen Instrumenten.</summary>
    public PolyEditorViewModel? PolyEditor => _polyEditor;

    /// <summary>Den Editor von AF Saw zeigen (alle Stufen; Einsteiger sehen große Regler, Stimmen und Pad).</summary>
    public bool ShowsSawEditor => _sawEditor is not null;

    /// <summary>Eigener Editor von AF Saw; null bei anderen Instrumenten.</summary>
    public SawEditorViewModel? SawEditor => _sawEditor;

    /// <summary>Den Editor von AF Materia zeigen (auf allen Stufen dieselbe Oberfläche).</summary>
    public bool ShowsMateriaEditor => _materiaEditor is not null;

    /// <summary>Eigener Editor von AF Materia; null bei anderen Instrumenten.</summary>
    public MateriaEditorViewModel? MateriaEditor => _materiaEditor;

    /// <summary>Den Editor von AF Vector zeigen (auf allen Stufen dieselbe Oberfläche).</summary>
    public bool ShowsVectorEditor => _vectorEditor is not null;

    /// <summary>Eigener Editor von AF Vector; null bei anderen Instrumenten.</summary>
    public VectorEditorViewModel? VectorEditor => _vectorEditor;

    /// <summary>Den Editor von AF Nebula zeigen (auf allen Stufen dieselbe Oberfläche).</summary>
    public bool ShowsNebulaEditor => _nebulaEditor is not null;

    /// <summary>Eigener Editor von AF Nebula; null bei anderen Instrumenten.</summary>
    public NebulaEditorViewModel? NebulaEditor => _nebulaEditor;

    /// <summary>Den Editor von AF Prisma zeigen (auf allen Stufen dieselbe Oberfläche).</summary>
    public bool ShowsPrismaEditor => _prismaEditor is not null;

    /// <summary>Eigener Editor von AF Prisma; null bei anderen Instrumenten.</summary>
    public PrismaEditorViewModel? PrismaEditor => _prismaEditor;

    /// <summary>Editor von AF Pads anzeigen.</summary>
    public bool ShowsPadsEditor => _padsEditor is not null;

    /// <summary>Editor von AF Pads (null bei anderen Instrumenten).</summary>
    public PadsEditorViewModel? PadsEditor => _padsEditor;

    /// <summary>Editor des AF Sampler anzeigen (alle Stufen).</summary>
    public bool ShowsSamplerEditor => _samplerEditor is not null;

    /// <summary>Editor des AF Sampler (null bei anderen Instrumenten).</summary>
    public SamplerEditorViewModel? SamplerEditor => _samplerEditor;

    /// <summary>Komplexitätsstufe des Bereichs „Editor“.</summary>
    public AreaLevel Level { get; }

    /// <summary>Eigener Editor des FM-Synthesizers; null bei anderen Instrumenten.</summary>
    public FmEditorViewModel? FmEditor => _fmEditor;

    /// <summary>Der FM-Editor ist da.</summary>
    public bool HasFmEditor => _fmEditor is not null;

    /// <summary>Das Instrument hat Werks-Presets zum Durchblättern.</summary>
    public bool HasPresets => Presets.Count > 1;

    /// <summary>Vorheriges Preset.</summary>
    public IRelayCommand PreviousPresetCommand { get; }

    /// <summary>Nächstes Preset.</summary>
    public IRelayCommand NextPresetCommand { get; }

    /// <summary>Schließt das Fenster.</summary>
    public IRelayCommand CloseCommand { get; }

    /// <summary>Plugin-Oberfläche an- bzw. abdocken.</summary>
    public IRelayCommand TogglePluginDockCommand { get; }

    /// <summary>Klangmenü (Preset, Datei laden, Instrument wechseln).</summary>
    public IReadOnlyList<MenuEntryViewModel> SoundMenu => Track.SoundMenu;

    /// <summary>„3 von 12“ – Stelle des Presets in der Werksliste; leer bei eigenem Klang.</summary>
    public string PresetPositionText
    {
        get
        {
            int presetIndex = CurrentPresetIndex();
            return presetIndex < 0 || Presets.Count == 0
                ? string.Empty
                : string.Format(_localizationService.CurrentCulture, _localizationService["InstrumentEditor_PresetPosition"], presetIndex + 1, Presets.Count);
        }
    }

    /// <summary>„14 Regler“.</summary>
    public string ParameterCountText => string.Format(_localizationService.CurrentCulture, _localizationService["InstrumentEditor_ParameterCount"], Card.Macros.Count);

    /// <summary>Das Instrument hat keine Regler (z. B. ein Plugin ohne Parameter).</summary>
    public bool HasNoParameters => Card.Macros.Count == 0;

    /// <summary>Die Plugin-Oberfläche erscheint rechts am Fenster und bewegt sich mit.</summary>
    public bool IsPluginEditorDocked
    {
        get => WindowState.PluginEditorPlacement == PluginEditorPlacement.Docked;
        set
        {
            PluginEditorPlacement placement = value ? PluginEditorPlacement.Docked : PluginEditorPlacement.Separate;
            if (WindowState.PluginEditorPlacement != placement)
            {
                WindowState.PluginEditorPlacement = placement;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Merkt sich Lage und Größe des Fensters (geräteunabhängige Pixel).</summary>
    public void RememberBounds(double left, double top, double width, double height) => WindowState.Remember(left, top, width, height);

    /// <summary>Fenster wird geschlossen (vom Nutzer oder beim Laden eines anderen Projekts): Vergleich beenden.</summary>
    public void OnWindowClosed()
    {
        StopDemos();
        Card.SetComparingWithPreset(false);
        _fmEditor?.EndAudition();
        _monoEditor?.EndAudition();
        _organEditor?.EndAudition();
        _swarmEditor?.EndAudition();
        _keysEditor?.EndAudition();
        _waveEditor?.EndAudition();
        _polyEditor?.EndAudition();
        _sawEditor?.EndAudition();
        _padsEditor?.EndAudition();
        _samplerEditor?.EndAudition();
        _gmEditor?.EndAudition();
    }

    /// <summary>Aktualisiert Texte nach einem Sprachwechsel.</summary>
    public void RefreshLocalization()
    {
        _samplerEditor?.RefreshLocalization();
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(PresetPositionText));
        OnPropertyChanged(nameof(ParameterCountText));
    }

    private IReadOnlyList<InstrumentPresetInfo> Presets => InstrumentCatalog.PresetsFor(Track.InstrumentKind);

    private int CurrentPresetIndex()
    {
        TrackDefinition definition = Track.Runtime.Definition;
        if (!string.IsNullOrEmpty(definition.InstrumentData) || !string.IsNullOrEmpty(definition.SoundFilePath))
        {
            return -1;
        }

        IReadOnlyList<InstrumentPresetInfo> presets = Presets;
        for (int presetIndex = 0; presetIndex < presets.Count; presetIndex++)
        {
            if (presets[presetIndex].Identifier == definition.PresetIdentifier)
            {
                return presetIndex;
            }
        }

        return -1;
    }

    private void StepPreset(int direction)
    {
        IReadOnlyList<InstrumentPresetInfo> presets = Presets;
        if (presets.Count == 0)
        {
            return;
        }

        int currentIndex = CurrentPresetIndex();
        int newIndex = currentIndex < 0
            ? (direction > 0 ? 0 : presets.Count - 1)
            : ((currentIndex + direction) % presets.Count + presets.Count) % presets.Count;
        TrackSoundState newSound = new(Track.InstrumentKind, presets[newIndex].Identifier, string.Empty, string.Empty, 0);
        _ = Track.ApplySoundAsync(newSound, "Edit_ChangeSound");
    }

    private bool CanResetSound() => Card.ResetCommand.CanExecute(null) || _fmEditor?.IsEdited == true || _monoEditor?.IsEdited == true || _organEditor?.IsEdited == true || _keysEditor?.IsEdited == true || _waveEditor?.IsEdited == true || _polyEditor?.IsEdited == true || _sawEditor?.IsEdited == true || _padsEditor?.IsEdited == true || _samplerEditor?.IsEdited == true || _swarmEditor?.IsEdited == true || _materiaEditor?.IsEdited == true || _vectorEditor?.IsEdited == true || _nebulaEditor?.IsEdited == true || _prismaEditor?.IsEdited == true;

    private void ResetSound()
    {
        if (Card.ResetCommand.CanExecute(null))
        {
            Card.ResetCommand.Execute(null);
        }

        if (_fmEditor?.IsEdited == true)
        {
            _fmEditor.RevertToPresetCommand.Execute(null);
        }

        if (_monoEditor?.IsEdited == true)
        {
            _monoEditor.RevertToPresetCommand.Execute(null);
        }

        if (_organEditor?.IsEdited == true)
        {
            _organEditor.RevertToPresetCommand.Execute(null);
        }

        if (_waveEditor?.IsEdited == true)
        {
            _waveEditor.RevertToPresetCommand.Execute(null);
        }

        if (_polyEditor?.IsEdited == true)
        {
            _polyEditor.RevertToPresetCommand.Execute(null);
        }

        if (_materiaEditor?.IsEdited == true)
        {
            _materiaEditor.RevertToPresetCommand.Execute(null);
        }

        if (_vectorEditor?.IsEdited == true)
        {
            _vectorEditor.RevertToPresetCommand.Execute(null);
        }

        if (_nebulaEditor?.IsEdited == true)
        {
            _nebulaEditor.RevertToPresetCommand.Execute(null);
        }

        if (_prismaEditor?.IsEdited == true)
        {
            _prismaEditor.RevertToPresetCommand.Execute(null);
        }

        if (_sawEditor?.IsEdited == true)
        {
            _sawEditor.RevertToPresetCommand.Execute(null);
        }

        if (_padsEditor?.IsEdited == true)
        {
            _padsEditor.RevertToPresetCommand.Execute(null);
        }

        if (_keysEditor?.IsEdited == true)
        {
            _keysEditor.RevertToPresetCommand.Execute(null);
        }

        if (_samplerEditor?.IsEdited == true)
        {
            _samplerEditor.RevertToPresetCommand.Execute(null);
        }

        if (_swarmEditor?.IsEdited == true)
        {
            _swarmEditor.RevertToPresetCommand.Execute(null);
        }
    }

    private void OnCardPropertyChanged(string? propertyName)
    {
        ResetCommand?.NotifyCanExecuteChanged();
        switch (propertyName)
        {
            case nameof(InstrumentCardViewModel.InstrumentName):
                OnPropertyChanged(nameof(Title));
                break;
            case nameof(InstrumentCardViewModel.IsPlugin):
                OnPropertyChanged(nameof(IsPlugin));
                OnPropertyChanged(nameof(IsBuiltIn));
                OnPropertyChanged(nameof(IsBuiltInInstrument));
                OnPropertyChanged(nameof(ShowsParameterList));
                break;
            case nameof(InstrumentCardViewModel.AllKnobMacros):
                OnPropertyChanged(nameof(ParameterCountText));
                OnPropertyChanged(nameof(HasNoParameters));
                break;
        }
    }

    // FM- und AF-Mono-Spuren bekommen den eigenen Editor, alle anderen die allgemeine Reglerliste.
    private void UpdateInstrumentEditor()
    {
        UpdateMonoEditor();
        UpdateOrganEditor();
        UpdateKeysEditor();
        UpdateWaveEditor();
        UpdatePolyEditor();
        UpdateSawEditor();
        UpdatePadsEditor();
        UpdateSamplerEditor();
        UpdateGmEditor();
        UpdateRackEditor();
        UpdateSwarmEditor();
        UpdateMateriaEditor();
        UpdateVectorEditor();
        UpdateNebulaEditor();
        UpdatePrismaEditor();
        RaiseLayoutScopeIfChanged();
        bool isFm = Track.InstrumentKind == InstrumentKind.FmSynth && !Card.IsPlugin;
        if (isFm == _fmEditor is not null)
        {
            return;
        }

        _fmEditor = isFm ? new FmEditorViewModel(Track, Card, _localizationService, _undoHistory, Level, _fmServices) : null;
        if (_fmEditor is not null)
        {
            _fmEditor.PropertyChanged += (_, _) =>
            {
                ResetCommand?.NotifyCanExecuteChanged();
                RaiseLayoutScopeIfChanged();
            };
        }

        bool isFmNeverOpened = WindowState.Left is null && WindowState.Width <= InstrumentEditorWindowState.DefaultWidth;
        bool isFmOldDefault = WindowState.Width == InstrumentEditorWindowState.FmDefaultWidth && WindowState.Height == InstrumentEditorWindowState.FmDefaultHeight;
        if (isFm && (isFmNeverOpened || isFmOldDefault))
        {
            // Noch nie geöffnet oder nie in der Größe verändert (frühere Standardgröße): Platz für die elf Felder.
            WindowState.Width = InstrumentEditorWindowState.FmCompactDefaultWidth;
            WindowState.Height = InstrumentEditorWindowState.FmCompactDefaultHeight;
        }

        OnPropertyChanged(nameof(FmEditor));
        OnPropertyChanged(nameof(HasFmEditor));
        OnPropertyChanged(nameof(IsBuiltIn));
        OnPropertyChanged(nameof(ShowsFmEditor));
        OnPropertyChanged(nameof(ShowsParameterList));
        OnPropertyChanged(nameof(ShowsGenericContent));
        RaiseLayoutScopeIfChanged();
    }

    private void UpdateMonoEditor()
    {
        bool isMono = Track.InstrumentKind == InstrumentKind.MonoSynth && !Card.IsPlugin;
        if (isMono == _monoEditor is not null)
        {
            return;
        }

        _monoEditor?.EndAudition();
        _monoEditor = isMono ? new MonoEditorViewModel(Track, Card, _localizationService, _undoHistory, Level, _monoServices) : null;
        if (_monoEditor is not null)
        {
            _monoEditor.PropertyChanged += (_, _) =>
            {
                ResetCommand?.NotifyCanExecuteChanged();
                RaiseLayoutScopeIfChanged();
            };
        }

        if (isMono && WindowState.Left is null && WindowState.Width <= InstrumentEditorWindowState.DefaultWidth)
        {
            // Noch nie geöffnet: Platz für Signalweg und Pad.
            WindowState.Width = InstrumentEditorWindowState.MonoDefaultWidth;
            WindowState.Height = InstrumentEditorWindowState.MonoDefaultHeight;
        }

        OnPropertyChanged(nameof(MonoEditor));
        OnPropertyChanged(nameof(ShowsMonoEditor));
        OnPropertyChanged(nameof(IsBuiltIn));
        OnPropertyChanged(nameof(ShowsParameterList));
        OnPropertyChanged(nameof(ShowsGenericContent));
    }

    private void UpdateKeysEditor()
    {
        bool isKeys = Track.InstrumentKind == InstrumentKind.Keys && !Card.IsPlugin;
        if (isKeys == _keysEditor is not null)
        {
            return;
        }

        _keysEditor?.EndAudition();
        _keysEditor = isKeys ? new KeysEditorViewModel(Track, Card, _localizationService, _undoHistory, Level, _keysServices) : null;
        if (_keysEditor is not null)
        {
            _keysEditor.PropertyChanged += (_, _) =>
            {
                ResetCommand?.NotifyCanExecuteChanged();
                RaiseLayoutScopeIfChanged();
            };
        }

        if (isKeys && WindowState.Left is null && WindowState.Width <= InstrumentEditorWindowState.DefaultWidth)
        {
            // Noch nie geöffnet: Platz für Schichten, Modelle und Pad.
            WindowState.Width = InstrumentEditorWindowState.MonoDefaultWidth;
            WindowState.Height = InstrumentEditorWindowState.MonoDefaultHeight;
        }

        OnPropertyChanged(nameof(KeysEditor));
        OnPropertyChanged(nameof(ShowsKeysEditor));
        OnPropertyChanged(nameof(IsBuiltIn));
        OnPropertyChanged(nameof(ShowsParameterList));
        OnPropertyChanged(nameof(ShowsGenericContent));
    }

    private void UpdateWaveEditor()
    {
        bool isWave = Track.InstrumentKind == InstrumentKind.Wavetable && !Card.IsPlugin;
        if (isWave == _waveEditor is not null)
        {
            return;
        }

        _waveEditor?.EndAudition();
        _waveEditor = isWave ? new WaveEditorViewModel(Track, Card, _localizationService, _undoHistory, Level, _waveServices) : null;
        if (_waveEditor is not null)
        {
            _waveEditor.PropertyChanged += (_, _) =>
            {
                ResetCommand?.NotifyCanExecuteChanged();
                RaiseLayoutScopeIfChanged();
            };
        }

        bool isWaveNeverOpened = WindowState.Left is null && WindowState.Width <= InstrumentEditorWindowState.DefaultWidth;
        bool isWaveOldDefault = WindowState.Width == InstrumentEditorWindowState.FmDefaultWidth && WindowState.Height == InstrumentEditorWindowState.FmDefaultHeight;
        if (isWave && (isWaveNeverOpened || isWaveOldDefault))
        {
            // Noch nie geöffnet oder nie in der Größe verändert (alte Standardgröße): dieselbe kompakte Oberfläche wie
            // AF Poly – Signalweg, Detail, Pad und Modulationsleiste.
            WindowState.Width = InstrumentEditorWindowState.PolyDefaultWidth;
            WindowState.Height = InstrumentEditorWindowState.PolyDefaultHeight;
        }

        OnPropertyChanged(nameof(WaveEditor));
        OnPropertyChanged(nameof(ShowsWaveEditor));
        OnPropertyChanged(nameof(IsBuiltIn));
        OnPropertyChanged(nameof(ShowsParameterList));
        OnPropertyChanged(nameof(ShowsGenericContent));
    }

    private void UpdateSawEditor()
    {
        bool isSaw = Track.InstrumentKind == InstrumentKind.Supersaw && !Card.IsPlugin;
        if (isSaw == _sawEditor is not null)
        {
            return;
        }

        _sawEditor?.EndAudition();
        _sawEditor = isSaw ? new SawEditorViewModel(Track, Card, _localizationService, _undoHistory, Level, _sawServices) : null;
        if (_sawEditor is not null)
        {
            _sawEditor.PropertyChanged += (_, _) =>
            {
                ResetCommand?.NotifyCanExecuteChanged();
                RaiseLayoutScopeIfChanged();
            };
        }

        bool isNeverOpened = WindowState.Left is null && WindowState.Width <= InstrumentEditorWindowState.DefaultWidth;
        bool isOldDefault = WindowState.Width == InstrumentEditorWindowState.FmDefaultWidth && WindowState.Height == InstrumentEditorWindowState.FmDefaultHeight;
        if (isSaw && (isNeverOpened || isOldDefault))
        {
            // Noch nie geöffnet oder nie in der Größe verändert: Platz für Signalweg, Detail, Pad und Modulationsleiste.
            WindowState.Width = InstrumentEditorWindowState.PolyDefaultWidth;
            WindowState.Height = InstrumentEditorWindowState.PolyDefaultHeight;
        }

        OnPropertyChanged(nameof(SawEditor));
        OnPropertyChanged(nameof(ShowsSawEditor));
        OnPropertyChanged(nameof(IsBuiltIn));
        OnPropertyChanged(nameof(ShowsParameterList));
        OnPropertyChanged(nameof(ShowsGenericContent));
    }

    private void UpdatePolyEditor()
    {
        bool isPoly = Track.InstrumentKind == InstrumentKind.Poly && !Card.IsPlugin;
        if (isPoly == _polyEditor is not null)
        {
            return;
        }

        _polyEditor?.EndAudition();
        _polyEditor = isPoly ? new PolyEditorViewModel(Track, Card, _localizationService, _undoHistory, Level, _polyServices) : null;
        if (_polyEditor is not null)
        {
            _polyEditor.PropertyChanged += (_, _) =>
            {
                ResetCommand?.NotifyCanExecuteChanged();
                RaiseLayoutScopeIfChanged();
            };
        }

        bool isPolyNeverOpened = WindowState.Left is null && WindowState.Width <= InstrumentEditorWindowState.DefaultWidth;
        bool isPolyOldDefault = WindowState.Width == InstrumentEditorWindowState.FmDefaultWidth && WindowState.Height == InstrumentEditorWindowState.FmDefaultHeight;
        if (isPoly && (isPolyNeverOpened || isPolyOldDefault))
        {
            // Noch nie geöffnet oder nie in der Größe verändert (alte Standardgröße): Platz für Signalweg, Detail, Pad
            // und Modulationsleiste.
            WindowState.Width = InstrumentEditorWindowState.PolyDefaultWidth;
            WindowState.Height = InstrumentEditorWindowState.PolyDefaultHeight;
        }

        OnPropertyChanged(nameof(PolyEditor));
        OnPropertyChanged(nameof(ShowsPolyEditor));
        OnPropertyChanged(nameof(IsBuiltIn));
        OnPropertyChanged(nameof(ShowsParameterList));
        OnPropertyChanged(nameof(ShowsGenericContent));
    }

    private void UpdatePadsEditor()
    {
        bool isPads = Track.InstrumentKind == InstrumentKind.Pads && !Card.IsPlugin;
        if (isPads == _padsEditor is not null)
        {
            return;
        }

        _padsEditor?.EndAudition();
        _padsEditor = isPads ? new PadsEditorViewModel(Track, Card, _localizationService, _undoHistory, Level, _padsServices) : null;
        if (_padsEditor is not null)
        {
            _padsEditor.PropertyChanged += (_, _) =>
            {
                ResetCommand?.NotifyCanExecuteChanged();
                RaiseLayoutScopeIfChanged();
            };
        }

        bool isPadsNeverOpened = WindowState.Left is null && WindowState.Width <= InstrumentEditorWindowState.DefaultWidth;
        bool isPadsOldDefault = WindowState.Width == InstrumentEditorWindowState.FmDefaultWidth && WindowState.Height == InstrumentEditorWindowState.FmDefaultHeight;
        if (isPads && (isPadsNeverOpened || isPadsOldDefault))
        {
            // Noch nie geöffnet oder nie in der Größe verändert (frühere Standardgröße): dieselbe kompakte Oberfläche wie
            // AF Poly – acht Felder, Detail, die 16 Pads der Bank und die Leiste.
            WindowState.Width = InstrumentEditorWindowState.PolyDefaultWidth;
            WindowState.Height = InstrumentEditorWindowState.PolyDefaultHeight;
        }

        OnPropertyChanged(nameof(PadsEditor));
        OnPropertyChanged(nameof(ShowsPadsEditor));
        OnPropertyChanged(nameof(IsBuiltIn));
        OnPropertyChanged(nameof(ShowsParameterList));
        OnPropertyChanged(nameof(ShowsGenericContent));
    }

    private void UpdateGmEditor()
    {
        bool isGm = Track.InstrumentKind == InstrumentKind.GmSynth && !Card.IsPlugin;
        if (isGm == _gmEditor is not null)
        {
            return;
        }

        _gmEditor?.Dispose();
        _gmEditor = isGm ? new GmEditorViewModel(Track, Card, _localizationService, _undoHistory, Level, _gmServices) : null;
        bool isNeverOpened = WindowState.Left is null && WindowState.Width <= InstrumentEditorWindowState.DefaultWidth;
        if (isGm && isNeverOpened)
        {
            // Noch nie geöffnet: Platz für Gruppen, Klangliste und Einstellungen nebeneinander.
            WindowState.Width = InstrumentEditorWindowState.PolyDefaultWidth;
            WindowState.Height = InstrumentEditorWindowState.PolyDefaultHeight;
        }

        OnPropertyChanged(nameof(GmEditor));
        OnPropertyChanged(nameof(ShowsGmEditor));
        OnPropertyChanged(nameof(IsBuiltIn));
        OnPropertyChanged(nameof(ShowsParameterList));
        OnPropertyChanged(nameof(ShowsGenericContent));
    }

    private void UpdateRackEditor()
    {
        bool isRack = Track.InstrumentKind == InstrumentKind.Rack && !Card.IsPlugin;
        if (isRack == _rackEditor is not null)
        {
            return;
        }

        _rackEditor = isRack ? new RackEditorViewModel(Track, Card, _localizationService, _undoHistory, Level, _rackServices) : null;
        bool isNeverOpened = WindowState.Left is null && WindowState.Width <= InstrumentEditorWindowState.DefaultWidth;
        if (isRack && isNeverOpened)
        {
            // Noch nie geöffnet: Platz für Browser und zwei Reihen zu 104 HP.
            WindowState.Width = InstrumentEditorWindowState.RackDefaultWidth;
            WindowState.Height = InstrumentEditorWindowState.RackDefaultHeight;
        }

        OnPropertyChanged(nameof(RackEditor));
        OnPropertyChanged(nameof(ShowsRackEditor));
        OnPropertyChanged(nameof(IsBuiltIn));
        OnPropertyChanged(nameof(ShowsParameterList));
        OnPropertyChanged(nameof(ShowsGenericContent));
    }

    private void UpdateSwarmEditor()
    {
        bool isSwarm = Track.InstrumentKind == InstrumentKind.Swarm && !Card.IsPlugin;
        if (isSwarm == _swarmEditor is not null)
        {
            return;
        }

        _swarmEditor?.EndAudition();
        _swarmEditor = isSwarm ? new SwarmEditorViewModel(Track, Card, _localizationService, _undoHistory, Level, _swarmServices) : null;
        if (_swarmEditor is not null)
        {
            _swarmEditor.PropertyChanged += (_, _) => ResetCommand?.NotifyCanExecuteChanged();
        }

        bool isNeverOpened = WindowState.Left is null && WindowState.Width <= InstrumentEditorWindowState.DefaultWidth;
        if (isSwarm && isNeverOpened)
        {
            // Noch nie geöffnet: Platz für Bühne, Hauptregler und Schichten.
            WindowState.Width = InstrumentEditorWindowState.SwarmDefaultWidth;
            WindowState.Height = InstrumentEditorWindowState.SwarmDefaultHeight;
        }

        OnPropertyChanged(nameof(SwarmEditor));
        OnPropertyChanged(nameof(ShowsSwarmEditor));
        OnPropertyChanged(nameof(IsBuiltIn));
        OnPropertyChanged(nameof(ShowsParameterList));
        OnPropertyChanged(nameof(ShowsGenericContent));
    }

    private void UpdateMateriaEditor()
    {
        bool isMateria = Track.InstrumentKind == InstrumentKind.Materia && !Card.IsPlugin;
        if (isMateria == _materiaEditor is not null)
        {
            return;
        }

        _materiaEditor?.EndAudition();
        _materiaEditor = isMateria ? new MateriaEditorViewModel(Track, Card, _localizationService, _undoHistory, Level, _materiaServices) : null;
        if (_materiaEditor is not null)
        {
            _materiaEditor.PropertyChanged += (_, _) =>
            {
                ResetCommand?.NotifyCanExecuteChanged();
                RaiseLayoutScopeIfChanged();
            };
        }

        bool isNeverOpened = WindowState.Left is null && WindowState.Width <= InstrumentEditorWindowState.DefaultWidth;
        if (isMateria && isNeverOpened)
        {
            // Noch nie geöffnet: Platz für Signalweg, Bühne, Detailfeld und Modulationsleiste.
            WindowState.Width = InstrumentEditorWindowState.MateriaDefaultWidth;
            WindowState.Height = InstrumentEditorWindowState.MateriaDefaultHeight;
        }

        OnPropertyChanged(nameof(MateriaEditor));
        OnPropertyChanged(nameof(ShowsMateriaEditor));
        OnPropertyChanged(nameof(IsBuiltIn));
        OnPropertyChanged(nameof(ShowsParameterList));
        OnPropertyChanged(nameof(ShowsGenericContent));
    }

    private void UpdateVectorEditor()
    {
        bool isVector = Track.InstrumentKind == InstrumentKind.Vector && !Card.IsPlugin;
        if (isVector == _vectorEditor is not null)
        {
            return;
        }

        _vectorEditor?.EndAudition();
        _vectorEditor = isVector ? new VectorEditorViewModel(Track, Card, _localizationService, _undoHistory, Level, _vectorServices) : null;
        if (_vectorEditor is not null)
        {
            _vectorEditor.PropertyChanged += (_, _) =>
            {
                ResetCommand?.NotifyCanExecuteChanged();
                RaiseLayoutScopeIfChanged();
            };
        }

        bool isNeverOpened = WindowState.Left is null && WindowState.Width <= InstrumentEditorWindowState.DefaultWidth;
        if (isVector && isNeverOpened)
        {
            // Noch nie geöffnet: Platz für Signalweg, Bühne, Detailfeld und Modulationsleiste.
            WindowState.Width = InstrumentEditorWindowState.VectorDefaultWidth;
            WindowState.Height = InstrumentEditorWindowState.VectorDefaultHeight;
        }

        OnPropertyChanged(nameof(VectorEditor));
        OnPropertyChanged(nameof(ShowsVectorEditor));
        OnPropertyChanged(nameof(IsBuiltIn));
        OnPropertyChanged(nameof(ShowsParameterList));
        OnPropertyChanged(nameof(ShowsGenericContent));
    }

    private void UpdateNebulaEditor()
    {
        bool isNebula = Track.InstrumentKind == InstrumentKind.Nebula && !Card.IsPlugin;
        if (isNebula == _nebulaEditor is not null)
        {
            return;
        }

        _nebulaEditor?.EndAudition();
        _nebulaEditor = isNebula ? new NebulaEditorViewModel(Track, Card, _localizationService, _undoHistory, Level, _nebulaServices) : null;
        if (_nebulaEditor is not null)
        {
            _nebulaEditor.PropertyChanged += (_, _) =>
            {
                ResetCommand?.NotifyCanExecuteChanged();
                RaiseLayoutScopeIfChanged();
            };
        }

        bool isNeverOpened = WindowState.Left is null && WindowState.Width <= InstrumentEditorWindowState.DefaultWidth;
        if (isNebula && isNeverOpened)
        {
            // Noch nie geöffnet: Platz für Signalweg, Bühne, Detailfeld und Modulationsleiste.
            WindowState.Width = InstrumentEditorWindowState.NebulaDefaultWidth;
            WindowState.Height = InstrumentEditorWindowState.NebulaDefaultHeight;
        }

        OnPropertyChanged(nameof(NebulaEditor));
        OnPropertyChanged(nameof(ShowsNebulaEditor));
        OnPropertyChanged(nameof(IsBuiltIn));
        OnPropertyChanged(nameof(ShowsParameterList));
        OnPropertyChanged(nameof(ShowsGenericContent));
    }

    private void UpdatePrismaEditor()
    {
        bool isPrisma = Track.InstrumentKind == InstrumentKind.Prisma && !Card.IsPlugin;
        if (isPrisma == _prismaEditor is not null)
        {
            return;
        }

        _prismaEditor?.EndAudition();
        _prismaEditor = isPrisma ? new PrismaEditorViewModel(Track, Card, _localizationService, _undoHistory, Level, _prismaServices) : null;
        if (_prismaEditor is not null)
        {
            _prismaEditor.PropertyChanged += (_, _) =>
            {
                ResetCommand?.NotifyCanExecuteChanged();
                RaiseLayoutScopeIfChanged();
            };
        }

        bool isNeverOpened = WindowState.Left is null && WindowState.Width <= InstrumentEditorWindowState.DefaultWidth;
        if (isPrisma && isNeverOpened)
        {
            // Noch nie geöffnet: Platz für Signalweg, Bühne, Detailfeld und Modulationsleiste.
            WindowState.Width = InstrumentEditorWindowState.PrismaDefaultWidth;
            WindowState.Height = InstrumentEditorWindowState.PrismaDefaultHeight;
        }

        OnPropertyChanged(nameof(PrismaEditor));
        OnPropertyChanged(nameof(ShowsPrismaEditor));
        OnPropertyChanged(nameof(IsBuiltIn));
        OnPropertyChanged(nameof(ShowsParameterList));
        OnPropertyChanged(nameof(ShowsGenericContent));
    }

    private void UpdateSamplerEditor()
    {
        bool isSampler = Track.InstrumentKind == InstrumentKind.Sampler && !Card.IsPlugin;
        if (isSampler == _samplerEditor is not null)
        {
            return;
        }

        _samplerEditor?.EndAudition();
        _samplerEditor = isSampler ? new SamplerEditorViewModel(Track, Card, _localizationService, _undoHistory, Level, _samplerServices) : null;
        if (_samplerEditor is not null)
        {
            _samplerEditor.PropertyChanged += (_, _) => RaiseLayoutScopeIfChanged();
        }

        bool isSamplerNeverOpened = WindowState.Left is null && WindowState.Width <= InstrumentEditorWindowState.DefaultWidth;
        if (isSampler && isSamplerNeverOpened)
        {
            // Noch nie geöffnet: Platz für Wellenform, Werte und Raster.
            WindowState.Width = InstrumentEditorWindowState.PolyDefaultWidth;
            WindowState.Height = InstrumentEditorWindowState.PolyDefaultHeight;
        }

        OnPropertyChanged(nameof(SamplerEditor));
        OnPropertyChanged(nameof(ShowsSamplerEditor));
        OnPropertyChanged(nameof(IsBuiltIn));
        OnPropertyChanged(nameof(ShowsParameterList));
        OnPropertyChanged(nameof(ShowsGenericContent));
    }

    private void UpdateOrganEditor()
    {
        bool isOrgan = Track.InstrumentKind == InstrumentKind.Organ && !Card.IsPlugin;
        if (isOrgan == _organEditor is not null)
        {
            return;
        }

        _organEditor?.EndAudition();
        _organEditor = isOrgan ? new OrganEditorViewModel(Track, Card, _localizationService, _undoHistory, Level, _organServices) : null;
        if (_organEditor is not null)
        {
            _organEditor.PropertyChanged += (_, _) =>
            {
                ResetCommand?.NotifyCanExecuteChanged();
                RaiseLayoutScopeIfChanged();
            };
        }

        if (isOrgan && WindowState.Left is null && WindowState.Width <= InstrumentEditorWindowState.DefaultWidth)
        {
            // Noch nie geöffnet: Platz für Zugriegel und Pad.
            WindowState.Width = InstrumentEditorWindowState.MonoDefaultWidth;
            WindowState.Height = InstrumentEditorWindowState.MonoDefaultHeight;
        }

        OnPropertyChanged(nameof(OrganEditor));
        OnPropertyChanged(nameof(ShowsOrganEditor));
        OnPropertyChanged(nameof(IsBuiltIn));
        OnPropertyChanged(nameof(ShowsParameterList));
        OnPropertyChanged(nameof(ShowsGenericContent));
    }

    private void RaiseSoundChanged()
    {
        UpdateInstrumentEditor();
        OnPropertyChanged(nameof(Demos));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(SoundMenu));
        OnPropertyChanged(nameof(HasPresets));
        OnPropertyChanged(nameof(PresetPositionText));
        PreviousPresetCommand.NotifyCanExecuteChanged();
        NextPresetCommand.NotifyCanExecuteChanged();
    }

    private string? _lastLayoutScope;

    private void RaiseLayoutScopeIfChanged()
    {
        if (Layout is null)
        {
            return;
        }

        string scope = LayoutScope;
        if (scope != _lastLayoutScope)
        {
            _lastLayoutScope = scope;
            OnPropertyChanged(nameof(LayoutScope));
        }
    }

    // Ohne Programmeinstellungen (Tests): Anordnungen nur im Speicher.
    private sealed class MemoryEditorLayoutStore : IEditorLayoutStore
    {
        private readonly Dictionary<string, List<EditorLayoutItem>> _layouts = [];

        public IReadOnlyList<EditorLayoutItem>? Load(string scope) => _layouts.TryGetValue(scope, out List<EditorLayoutItem>? items) ? items : null;

        public void Save(string scope, IReadOnlyList<EditorLayoutItem> items) => _layouts[scope] = [.. items];

        public void Clear(string scope) => _layouts.Remove(scope);
    }
}
