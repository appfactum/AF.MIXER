using System.ComponentModel;
using AF.Mixer.Dsp.Instruments.Swarm;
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

/// <summary>Seiten des Editors von AF Schwarm.</summary>
public enum SwarmEditorPage
{
    /// <summary>Bühne, Hauptregler, Flug, Schichten und Raum.</summary>
    Swarm,

    /// <summary>Werks- und eigene Klänge.</summary>
    Presets,
}

/// <summary>Preset-Bibliothek und Dialoge für den Editor von AF Schwarm.</summary>
/// <param name="Library">Eigene Klänge (Presets\Schwarm).</param>
/// <param name="Dialogs">Dialoge (Namen eingeben, Fragen).</param>
/// <param name="ReportStatus">Meldung in der Statuszeile.</param>
/// <param name="ProjectKey">Tonart des Projekts (Grundton, Moll) für die Akkorde zum Ausprobieren; null = a-Moll.</param>
public sealed record SwarmEditorServices(SwarmPresetLibrary Library, IDialogService Dialogs, Action<string> ReportStatus, Func<(int RootPitchClass, bool IsMinor)>? ProjectKey = null);

/// <summary>
/// Editor von AF Schwarm im Instrumentfenster: oben die Bühne mit allen 64 Stimmen (greifen zieht den Schwarm), darunter
/// Akkorde zum Ausprobieren, die sechs Hauptregler und die Kästen Flug, Schichten, Puls und Raum. Alle Drehregler sind Regler der
/// Gerätekarte (automatisierbar, mit LFO belegbar); Klangquellen, Flugweise, Muster und Akkordhilfe gehören zum Klang.
/// Jede Änderung ist ein Rückgängig-Schritt.
/// </summary>
public sealed class SwarmEditorViewModel : ObservableObject, ISoundPresetHost
{
    private const double PreviewVelocity = 0.85;
    private static readonly string[] s_mainMacros = ["tension", "size", "light", "pulse", "drive", "voices"];
    private static readonly string[] s_spaceMacros = ["reverb", "echo", "air", "attack", "release", "volume"];
    private static readonly (double Beats, string Key)[] s_flights =
    [
        (SwarmParameters.MinimumFlightBeats, "Swarm_FlightNow"), (0.5, "Swarm_FlightHalf"), (1.0, "Swarm_FlightOne"),
        (2.0, "Swarm_FlightTwo"), (4.0, "Swarm_FlightBar"), (8.0, "Swarm_FlightTwoBars"),
    ];

    private readonly TrackViewModel _track;
    private readonly InstrumentCardViewModel _card;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private readonly SwarmEditorServices? _services;
    private readonly List<int> _previewNotes = [];
    private string _soundData;
    private bool _isStagePreview;

    /// <summary>Erzeugt den Editor für eine Spur mit AF Schwarm.</summary>
    public SwarmEditorViewModel(TrackViewModel track, InstrumentCardViewModel card, ILocalizationService localizationService, UndoHistory undoHistory, AreaLevel level, SwarmEditorServices? services = null)
    {
        _track = track;
        _card = card;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
        _services = services;
        Level = level;
        Sound = loadStoredSound();
        _soundData = SwarmSerializer.Encode(Sound);
        Presets = new SoundPresetBrowserViewModel(this, services?.Library, services?.Dialogs, services?.ReportStatus);
        Layers = [new(this, 0), new(this, 1), new(this, 2)];
        bindMacros();
        PatternSteps = [.. Enumerable.Range(0, SwarmParameters.PatternLength).Select(stepIndex => new SwarmPatternStepViewModel(this, stepIndex))];
        FlightOptions = [.. s_flights.Select(flight => new SwarmOptionViewModel(() => Text(flight.Key), () => Flight is not null && Math.Abs(Flight.Value - flight.Beats) < 0.01, () => selectFlight(flight.Beats)))];
        WayOptions = [.. Enum.GetValues<SwarmFlightWay>().Select(way => new SwarmOptionViewModel(() => Text("Swarm_Way" + way), () => Sound.Way == way, () => Change("way", sound => sound.Way = way)))];
        EntryOptions = [.. Enum.GetValues<SwarmEntry>().Select(entry => new SwarmOptionViewModel(() => Text("Swarm_Entry" + entry), () => Sound.Entry == entry, () => Change("entry", sound => sound.Entry = entry)))];
        RevertToPresetCommand = new RelayCommand(revertToPreset, () => IsEdited);
        StopCommand = new RelayCommand(EndAudition, () => _previewNotes.Count > 0);
        Chords = createChords();
        track.SoundChanged += (_, _) => Reload();
        card.PropertyChanged += (_, eventArguments) =>
        {
            if (eventArguments.PropertyName is nameof(InstrumentCardViewModel.AllKnobMacros))
            {
                // Die Karte hat ihre Regler neu angelegt.
                bindMacros();
                refreshOptions();
            }
        };
        _localizationService.CultureChanged += (_, _) =>
        {
            Chords = createChords();
            OnPropertyChanged(string.Empty);
            refreshOptions();
        };
    }

    /// <summary>Komplexitätsstufe des Bereichs „Editor“ (Einsteiger sehen Bühne, Akkorde und Hauptregler).</summary>
    public AreaLevel Level { get; }

    /// <summary>Aktuelle Sprache.</summary>
    public CultureInfo Culture => _localizationService.CurrentCulture;

    /// <summary>Bearbeiteter Klang. Nur lesen; ändern über <see cref="Change"/>.</summary>
    public SwarmParameters Sound { get; private set; }

    /// <summary>Das Instrument in der Engine (für die Bühne) oder null.</summary>
    public SwarmSynthesizer? Live => _track.Runtime.InstrumentNode.Instrument as SwarmSynthesizer;

    /// <summary>Werks- und eigene Klänge.</summary>
    public SoundPresetBrowserViewModel Presets { get; }

    /// <summary>Die sechs Hauptregler: Spannung, Größe, Licht, Puls, Druck, Stimmen.</summary>
    public IReadOnlyList<InstrumentMacroViewModel> MainMacros { get; private set => SetProperty(ref field, value); } = [];

    /// <summary>Raum und Verlauf: Hall, Echo, Luft, Einschwingen, Ausklang, Lautstärke.</summary>
    public IReadOnlyList<InstrumentMacroViewModel> SpaceMacros { get; private set => SetProperty(ref field, value); } = [];

    /// <summary>Einschlag bei der Ankunft und Magnet (Kraft, Tonhöhe, Panorama; für Automation).</summary>
    public IReadOnlyList<InstrumentMacroViewModel> ArrivalMacros { get; private set => SetProperty(ref field, value); } = [];

    /// <summary>Flugzeit in Schlägen.</summary>
    public InstrumentMacroViewModel? Flight
    {
        get;
        private set
        {
            InstrumentMacroViewModel? previous = field;
            if (SetProperty(ref field, value))
            {
                if (previous is not null)
                {
                    previous.PropertyChanged -= onFlightChanged;
                }

                if (value is not null)
                {
                    value.PropertyChanged += onFlightChanged;
                }
            }
        }
    }

    /// <summary>Flugzeit als Text („2 Schläge“).</summary>
    public string FlightText => Flight is null ? string.Empty : string.Format(Culture, Text("Swarm_FlightBeats"), Flight.Value.ToString("0.##", Culture));

    /// <summary>Die drei Schichten.</summary>
    public IReadOnlyList<SwarmLayerViewModel> Layers { get; }

    /// <summary>Muster der mittleren Schicht (16 Schritte).</summary>
    public IReadOnlyList<SwarmPatternStepViewModel> PatternSteps { get; }

    /// <summary>Flugzeiten zum Anklicken.</summary>
    public IReadOnlyList<SwarmOptionViewModel> FlightOptions { get; }

    /// <summary>Flugweisen.</summary>
    public IReadOnlyList<SwarmOptionViewModel> WayOptions { get; }

    /// <summary>Beginn nach Stille.</summary>
    public IReadOnlyList<SwarmOptionViewModel> EntryOptions { get; }

    /// <summary>Akkorde zum Ausprobieren in der Tonart des Projekts.</summary>
    public IReadOnlyList<SwarmChordViewModel> Chords { get; private set => SetProperty(ref field, value); }

    /// <summary>Beendet den gehaltenen Akkord.</summary>
    public IRelayCommand StopCommand { get; }

    /// <summary>Gezeigte Seite.</summary>
    public SwarmEditorPage Page
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(IsSwarmPage));
                OnPropertyChanged(nameof(IsPresetsPage));
            }
        }
    }

    /// <summary>Seite „Schwarm“ gewählt.</summary>
    public bool IsSwarmPage
    {
        get => Page == SwarmEditorPage.Swarm;
        set => Page = value ? SwarmEditorPage.Swarm : Page;
    }

    /// <summary>Seite „Klänge“ gewählt.</summary>
    public bool IsPresetsPage
    {
        get => Page == SwarmEditorPage.Presets;
        set => Page = value ? SwarmEditorPage.Presets : Page;
    }

    /// <summary>Name der gewählten Akkordhilfe.</summary>
    public string ChordHelperName => Text("Swarm_Chord" + Sound.ChordHelper);

    /// <summary>Auswahl der Akkordhilfe.</summary>
    public IReadOnlyList<MenuEntryViewModel> ChordHelperMenu =>
        [.. Enum.GetValues<SwarmChordHelper>().Select(helper => MenuEntryViewModel.Item(
            Text("Swarm_Chord" + helper), new RelayCommand(() => Change("chord", sound => sound.ChordHelper = helper)), helper == Sound.ChordHelper))];

    InstrumentKind ISoundPresetHost.Kind => InstrumentKind.Swarm;

    ILocalizationService ISoundPresetHost.Localization => _localizationService;

    string ISoundPresetHost.CurrentPresetIdentifier => Definition.PresetIdentifier;

    /// <summary>Name des Klangs.</summary>
    public string SoundName => string.IsNullOrWhiteSpace(Sound.Name) ? InstrumentCatalog.DescribeSound(Definition, Culture) : Sound.Name;

    private TrackDefinition Definition => _track.Runtime.Definition;

    /// <summary>Der Werksklang wurde im Editor verändert.</summary>
    public bool IsEdited => _card.IsEditedPreset
        || (_services?.Library.Find(Definition.PresetIdentifier) is { } own && !string.Equals(own.Data, Definition.InstrumentData, StringComparison.Ordinal));

    /// <summary>Zurück zum unveränderten Preset (rückgängig zu machen).</summary>
    public IRelayCommand RevertToPresetCommand { get; }

    /// <summary>Text zu einem Schlüssel.</summary>
    public string Text(string key) => _localizationService[key];

    /// <summary>
    /// Greift den Schwarm auf der Bühne; er folgt dem Zeiger. Klingt gerade nichts, spielt solange der erste Akkord.
    /// </summary>
    /// <param name="pitch">Tonhöhe unter dem Zeiger.</param>
    /// <param name="pan">Stereoposition unter dem Zeiger.</param>
    public void GrabStage(double pitch, double pan)
    {
        if (Live is not { } swarm)
        {
            return;
        }

        if (!swarm.IsGateOpen && _previewNotes.Count == 0)
        {
            _isStagePreview = true;
            startPreview(Chords[0]);
        }

        swarm.HoldMagnet(pitch, pan);
    }

    /// <summary>Lässt den Schwarm los: Er fliegt zurück zum Akkord.</summary>
    public void ReleaseStage()
    {
        Live?.ReleaseMagnet();
        if (_isStagePreview)
        {
            EndAudition();
        }
    }

    /// <summary>Beendet alles, was der Editor selbst spielt (Fenster zu, anderes Instrument).</summary>
    public void EndAudition()
    {
        Live?.ReleaseMagnet();
        _isStagePreview = false;
        int[] notes = [.. _previewNotes];
        _previewNotes.Clear();
        foreach (int note in notes)
        {
            _track.SendLiveNote(false, note, 0.0);
        }

        foreach (SwarmChordViewModel chord in Chords)
        {
            chord.IsPlaying = false;
        }

        StopCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Liest den Klang neu (nach Preset-Wechsel, Rückgängig, Projekt laden).</summary>
    public void Reload()
    {
        Sound = loadStoredSound();
        _soundData = SwarmSerializer.Encode(Sound);
        raiseChanged();
        Presets.Refresh();
    }

    internal void ToggleChord(SwarmChordViewModel chord)
    {
        if (chord.IsPlaying)
        {
            EndAudition();
            return;
        }

        startPreview(chord);
    }

    /// <summary>Ändert den Klang (ein Rückgängig-Schritt; schnelle Folgeänderungen mit gleichem Schlüssel verschmelzen).</summary>
    internal void Change(string mergeKey, Action<SwarmParameters> apply)
    {
        SwarmParameters changed = Sound.Clone();
        apply(changed);
        string newData = SwarmSerializer.Encode(changed.Normalize());
        if (newData == _soundData)
        {
            return;
        }

        string previousData = Definition.InstrumentData;
        storeData(newData);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "swarm." + mergeKey, previousData, newData, storeData, "Edit_SwarmSound"));
    }

    void ISoundPresetHost.LoadSound(TrackSoundState sound, string descriptionKey) => _ = _track.ApplySoundAsync(sound, descriptionKey);

    string ISoundPresetHost.EncodeSoundForSaving(string name)
    {
        SwarmParameters named = Sound.Clone();
        named.Name = name.Trim();
        Dictionary<string, double> macros = Definition.InstrumentMacros;
        SwarmMacros.Apply(named, (identifier, fallback) => macros.TryGetValue(identifier, out double value) ? value : fallback);
        return SwarmSerializer.Encode(named);
    }

    void ISoundPresetHost.UseUserPreset(UserPreset preset)
    {
        Definition.InstrumentData = preset.Data;
        Definition.PresetIdentifier = preset.Identifier;
        Definition.InstrumentMacros.Clear();
        _card.RefreshEngine();
        Reload();
    }

    private void revertToPreset()
    {
        string presetData = _services?.Library.Find(Definition.PresetIdentifier)?.Data ?? string.Empty;
        string previousData = Definition.InstrumentData;
        storeData(presetData);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "swarm.revert", previousData, presetData, storeData, "Edit_SwarmSound"));
    }

    // Zuerst die neuen Töne, dann die alten loslassen: Der Schwarm fliegt weiter, statt neu zu beginnen.
    private void startPreview(SwarmChordViewModel chord)
    {
        int[] previous = [.. _previewNotes];
        _previewNotes.Clear();
        foreach (int note in chord.Notes)
        {
            if (!previous.Contains(note))
            {
                _track.SendLiveNote(true, note, PreviewVelocity);
            }

            _previewNotes.Add(note);
        }

        foreach (int note in previous)
        {
            if (!_previewNotes.Contains(note))
            {
                _track.SendLiveNote(false, note, 0.0);
            }
        }

        foreach (SwarmChordViewModel other in Chords)
        {
            other.IsPlaying = ReferenceEquals(other, chord) && !_isStagePreview;
        }

        StopCommand.NotifyCanExecuteChanged();
    }

    // Acht Akkorde der Tonart, eng beieinander gesetzt, damit die Flüge kurz und schön bleiben.
    private SwarmChordViewModel[] createChords()
    {
        (int root, bool isMinor) = _services?.ProjectKey?.Invoke() ?? (9, true);
        (int Offset, bool IsMinor)[] steps = isMinor
            ? [(0, true), (8, false), (3, false), (10, false), (5, true), (7, true), (7, false), (0, false)]
            : [(0, false), (7, false), (9, true), (5, false), (2, true), (4, true), (10, false), (5, true)];
        return [.. steps.Select(step =>
        {
            int pitchClass = (root + step.Offset) % 12;
            int[] notes = [.. ((int[])[0, step.IsMinor ? 3 : 4, 7]).Select(interval => 53 + ((pitchClass + interval - 5 + 12) % 12)).Order()];
            return new SwarmChordViewModel(this, ChordTheory.PitchClassName(pitchClass, Culture) + (step.IsMinor ? "m" : string.Empty), notes);
        })];
    }

    // Regler der Gerätekarte zuordnen (fehlen sie, hat die Spur gerade ein anderes Instrument).
    private void bindMacros()
    {
        Dictionary<string, InstrumentMacroViewModel> macros = _card.Macros.ToDictionary(macro => macro.Identifier, StringComparer.Ordinal);
        if (!SwarmMacros.Definitions.All(definition => macros.ContainsKey(definition.Identifier)))
        {
            return;
        }

        MainMacros = [.. s_mainMacros.Select(identifier => macros[identifier])];
        SpaceMacros = [.. s_spaceMacros.Select(identifier => macros[identifier])];
        ArrivalMacros = [macros["impact"], macros["pull"], macros["pullPitch"], macros["pullPan"]];
        Flight = macros["flight"];
        Layers[0].Level = macros["low"];
        Layers[1].Level = macros["middle"];
        Layers[2].Level = macros["high"];
    }

    private void onFlightChanged(object? sender, PropertyChangedEventArgs eventArguments) => refreshFlight();

    private void selectFlight(double beats)
    {
        if (Flight is { } flight)
        {
            flight.KnobPosition = flight.Info.ToNormalized(beats);
            refreshFlight();
        }
    }

    // Klang der Spur: eigene Daten oder der Werksklang (mit seinem Namen, damit ein geänderter Klang ihn behält).
    private SwarmParameters loadStoredSound()
    {
        if (SwarmSerializer.TryDecode(Definition.InstrumentData) is { } stored)
        {
            return stored;
        }

        SwarmParameters preset = (SwarmPresets.FindByIdentifier(Definition.PresetIdentifier) ?? SwarmPresets.Default).CreateParameters();
        preset.Name = InstrumentCatalog.DescribeSound(Definition, Culture);
        return preset;
    }

    // Übernimmt Daten in die Spur und die Engine.
    private void storeData(string instrumentData)
    {
        Definition.InstrumentData = instrumentData;
        Sound = loadStoredSound();
        _soundData = SwarmSerializer.Encode(Sound);
        _card.RefreshEngine();
        raiseChanged();
    }

    private void raiseChanged()
    {
        OnPropertyChanged(nameof(Sound));
        OnPropertyChanged(nameof(SoundName));
        OnPropertyChanged(nameof(ChordHelperName));
        OnPropertyChanged(nameof(ChordHelperMenu));
        OnPropertyChanged(nameof(IsEdited));
        RevertToPresetCommand.NotifyCanExecuteChanged();
        refreshOptions();
    }

    private void refreshOptions()
    {
        foreach (SwarmLayerViewModel layer in Layers)
        {
            layer.Refresh();
        }

        foreach (SwarmPatternStepViewModel step in PatternSteps)
        {
            step.Refresh();
        }

        foreach (SwarmOptionViewModel option in WayOptions.Concat(EntryOptions))
        {
            option.Refresh();
        }

        refreshFlight();
    }

    private void refreshFlight()
    {
        OnPropertyChanged(nameof(FlightText));
        foreach (SwarmOptionViewModel option in FlightOptions)
        {
            option.Refresh();
        }
    }
}
