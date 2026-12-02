using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using AF.Mixer.ViewModels.Stems;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Dienste für den Editor des AF Sampler.</summary>
/// <param name="Dialogs">Dialoge (Fragen, Auswahl, Modell laden).</param>
/// <param name="Files">Datei- und Ordner-Dialoge.</param>
/// <param name="ReportStatus">Meldung in der Statuszeile.</param>
/// <param name="ProjectKey">Tonart des Projekts (Grundton 0–11, Moll).</param>
/// <param name="ProjectFolder">Projektordner (für die Stems); null, solange das Projekt nicht gespeichert ist.</param>
/// <param name="Stems">Stem-Trennung (null = nicht verfügbar).</param>
/// <param name="AddAudioTrack">Legt eine Audiospur mit einer Datei an (Pfad, Name, Tempo der Datei, Länge in Sekunden).</param>
/// <param name="Library">Eigene Klänge (Seite Klänge).</param>
public sealed record SamplerEditorServices(
    IDialogService Dialogs,
    IFileDialogService Files,
    Action<string> ReportStatus,
    Func<(int Root, bool IsMinor)> ProjectKey,
    Func<string?> ProjectFolder,
    StemService? Stems = null,
    Action<string, string, double, double>? AddAudioTrack = null,
    SamplerPresetLibrary? Library = null);

/// <summary>
/// Editor des AF Sampler im Instrument-Fenster, Seite Sample (Variante A „Wellenform oben“). Kopf: Name, Art (Zonen
/// oder Chops), Stimmen (Poly/Mono) und Anschlag. Art Zonen: oben die gewählte Zone mit Ausschnitt und Schleife,
/// rechts ihre Werte, darunter beim Hineinziehen vier Ablageflächen, unten das Raster Taste × Anschlag mit den
/// Grundtönen auf den Tasten. Art Chops: Song, Tempo und Tonart, Stems mit Trennung. Jede Änderung ist sofort zu hören,
/// landet in den Klangdaten der Spur und lässt sich rückgängig machen.
/// </summary>
public sealed partial class SamplerEditorViewModel : ObservableObject, ISoundPresetHost
{
    private readonly TrackViewModel _track;
    private readonly InstrumentCardViewModel _card;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private readonly SamplerEditorServices? _services;
    private SamplerParameters _sound;
    private string _soundData;
    private int _heldNote = -1;
    private string _voicesText = string.Empty;
    private bool _isBusy;
    private string _busyText = string.Empty;
    private int _stepCounter;

    /// <summary>Erzeugt den Editor für eine Spur mit dem AF Sampler.</summary>
    public SamplerEditorViewModel(TrackViewModel track, InstrumentCardViewModel card, ILocalizationService localizationService, UndoHistory undoHistory, AreaLevel level, SamplerEditorServices? services = null)
    {
        _track = track ?? throw new ArgumentNullException(nameof(track));
        _card = card ?? throw new ArgumentNullException(nameof(card));
        _localizationService = localizationService;
        _undoHistory = undoHistory;
        _services = services;
        Level = level ?? throw new ArgumentNullException(nameof(level));
        _sound = LoadStoredSound();
        _soundData = SamplerSerializer.Encode(_sound);
        VelocityChoices =
        [
            new SamplerChoiceViewModel(this, "Sampler_VelocityFixed", () => IsVelocity(0.0), () => SetVelocity(0.0)),
            new SamplerChoiceViewModel(this, "Sampler_VelocitySoft", () => IsVelocity(0.35), () => SetVelocity(0.35)),
            new SamplerChoiceViewModel(this, "Sampler_VelocityNormal", () => IsVelocity(0.6), () => SetVelocity(0.6)),
            new SamplerChoiceViewModel(this, "Sampler_VelocityHard", () => IsVelocity(1.0), () => SetVelocity(1.0)),
        ];
        RevertToPresetCommand = new RelayCommand(RevertToPreset, () => IsEdited);
        InitializeZones();
        InitializeSong();
        InitializeChops();
        InitializeTone();
        Presets = new SoundPresetBrowserViewModel(this, services?.Library, services?.Dialogs, services?.ReportStatus);
        level.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(IsBeginner));
            OnPropertyChanged(nameof(IsExpert));
            OnPropertyChanged(nameof(ShowsStandardValues));
            RefreshAll();
        };
        track.SoundChanged += (_, _) => Reload();
    }

    /// <summary>Komplexitätsstufe des Bereichs „Editor“.</summary>
    public AreaLevel Level { get; }

    /// <summary>Einsteiger: Ablageflächen, Raster und die wichtigsten Werte.</summary>
    public bool IsBeginner => Level.IsBeginner;

    /// <summary>Experte: Feinstimmung, Blenden, Gruppen, Loslass-Zonen.</summary>
    public bool IsExpert => Level.IsExpert;

    /// <summary>Ab Standard: Wechselfolge, Pegel und Panorama, Bearbeiten-Menü.</summary>
    public bool ShowsStandardValues => !Level.IsBeginner;

    /// <summary>Aktuelle Sprache.</summary>
    public CultureInfo Culture => _localizationService.CurrentCulture;

    /// <summary>Bearbeiteter Klang (nur lesen; ändern über die Bedienelemente).</summary>
    public SamplerParameters Sound => _sound;

    /// <summary>Name des Klangs (leer: aus Datei, Song oder Bibliothek).</summary>
    public string SoundName
    {
        get => _sound.Name.Length > 0 ? _sound.Name : InstrumentCatalog.SamplerSoundName(Definition, Culture);
        set => ChangeSound("name", sound => sound.Name = (value ?? string.Empty).Trim());
    }

    /// <summary>„24 Zonen · 8 Grundtöne · 3 Schichten“, „SF2 · Grand Piano“, „Song · 92 BPM · a-Moll“.</summary>
    public string SoundSummary => _sound.Mode == SamplerMode.Chops ? SongSummary : ZonesSummary;

    /// <summary>Art Zonen.</summary>
    public bool IsZonesMode
    {
        get => _sound.Mode == SamplerMode.Zones;
        set
        {
            if (value)
            {
                ChangeSound("mode", sound => sound.Mode = SamplerMode.Zones);
            }
        }
    }

    /// <summary>Art Chops.</summary>
    public bool IsChopsMode
    {
        get => _sound.Mode == SamplerMode.Chops;
        set
        {
            if (value)
            {
                ChangeSound("mode", sound => sound.Mode = SamplerMode.Chops);
            }
        }
    }

    /// <summary>Mehrstimmig (Poly, 64 Stimmen).</summary>
    public bool IsPolyphonic
    {
        get => !_sound.IsMonophonic;
        set
        {
            if (value)
            {
                ChangeSound("voices", sound => sound.IsMonophonic = false);
            }
        }
    }

    /// <summary>Eine Note zur Zeit (Mono).</summary>
    public bool IsMonophonic
    {
        get => _sound.IsMonophonic;
        set
        {
            if (value)
            {
                ChangeSound("voices", sound => sound.IsMonophonic = true);
            }
        }
    }

    /// <summary>„Poly“ bzw. „Mono“.</summary>
    public string VoiceModeText => Text(_sound.IsMonophonic ? "Sampler_Mono" : "Sampler_Poly");

    /// <summary>„64“ bzw. „1“ (Stimmen).</summary>
    public string VoiceLimitText => _sound.IsMonophonic ? "1" : "64";

    /// <summary>Gleiten zwischen Noten (nur Mono) in Millisekunden.</summary>
    public double GlideMilliseconds
    {
        get => _sound.GlideMilliseconds;
        set => ChangeSound("glide", sound => sound.GlideMilliseconds = value);
    }

    /// <summary>„Glide 40 ms“.</summary>
    public string GlideText => string.Format(Culture, Text("Sampler_GlideValue"), _sound.GlideMilliseconds);

    /// <summary>Anschlag: fest, weich, normal, hart.</summary>
    public IReadOnlyList<SamplerChoiceViewModel> VelocityChoices { get; }

    /// <summary>Name der gewählten Anschlagskurve („normal“).</summary>
    public string VelocityText => VelocityChoices.FirstOrDefault(choice => choice.IsSelected)?.Name
        ?? string.Format(Culture, "{0:0} %", _sound.VelocitySensitivity * 100.0);

    /// <summary>„Stimmen 3 / 64“ (laufend aktualisiert).</summary>
    public string VoicesText
    {
        get => _voicesText;
        private set => SetProperty(ref _voicesText, value);
    }

    /// <summary>Arbeitet gerade (Dateien untersuchen, Song analysieren).</summary>
    public bool IsBusy
    {
        get => _isBusy;
        private set => SetProperty(ref _isBusy, value);
    }

    /// <summary>„12 Dateien werden untersucht …“.</summary>
    public string BusyText
    {
        get => _busyText;
        private set => SetProperty(ref _busyText, value);
    }

    /// <summary>Ladeproblem der Spur („Die Stems dieses Songs fehlen“), leer, wenn alles da ist.</summary>
    public string ProblemText => _track.HasLoadProblem ? _track.LoadProblemText : string.Empty;

    /// <summary>Der Klang weicht von einem Werksklang ab.</summary>
    public bool IsEdited => _card.IsEditedPreset;

    /// <summary>Zurück zum Werksklang.</summary>
    public IRelayCommand RevertToPresetCommand { get; }

    /// <summary>Werks- und eigene Klänge (Seite Klänge).</summary>
    public SoundPresetBrowserViewModel Presets { get; }

    /// <summary>Kennung des gespielten Klangs (eigene Klänge: „user:…“).</summary>
    public string CurrentPresetIdentifier => Definition.PresetIdentifier;

    InstrumentKind ISoundPresetHost.Kind => InstrumentKind.Sampler;

    ILocalizationService ISoundPresetHost.Localization => _localizationService;

    /// <summary>Das Instrument in der Engine (nur lesen).</summary>
    internal Sampler? Instrument => _track.Runtime.InstrumentNode.Instrument as Sampler;

    private TrackDefinition Definition => _track.Runtime.Definition;

    /// <summary>Text zu einem Schlüssel.</summary>
    public string Text(string key) => _localizationService[key];

    /// <summary>Notenname („C3“, „F♯2“).</summary>
    public static string NoteName(int note) => PadsEditorViewModel.NoteName(note);

    /// <summary>Farbe eines Stems im Design-System („Brush.Stem.Vocals“ …), überall dieselbe.</summary>
    public static string StemColorKey(SamplerStem stem) => "Brush.Stem." + stem.ToString();

    /// <summary>
    /// Liest einen Notennamen („C3“, „F#2“, „F♯2“, „Gb2“, „H3“) oder eine Notennummer („60“); null, wenn es keiner ist.
    /// </summary>
    public static int? ParseNote(string? text)
    {
        string value = (text ?? string.Empty).Trim().Replace('♯', '#').Replace('♭', 'b');
        if (value.Length == 0)
        {
            return null;
        }

        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number))
        {
            return number is >= 0 and <= 127 ? number : null;
        }

        int[] steps = [9, 11, 0, 2, 4, 5, 7];
        char letter = char.ToUpperInvariant(value[0]);
        int pitch = letter switch
        {
            >= 'A' and <= 'G' => steps[letter - 'A'],
            'H' => 11,
            _ => -1,
        };
        if (pitch < 0)
        {
            return null;
        }

        int index = 1;
        if (index < value.Length && value[index] == '#')
        {
            pitch++;
            index++;
        }
        else if (index < value.Length && value[index] == 'b' && index + 1 < value.Length && (char.IsDigit(value[index + 1]) || value[index + 1] == '-'))
        {
            pitch--;
            index++;
        }

        if (!int.TryParse(value[index..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int octave))
        {
            return null;
        }

        int note = ((octave + 1) * 12) + pitch;
        return note is >= 0 and <= 127 ? note : null;
    }

    /// <summary>Spielt eine Note über die Spur (Taste im Raster).</summary>
    public void PlayNote(int note, double velocity)
    {
        ReleaseNote();
        if (note is < 0 or > 127)
        {
            return;
        }

        _track.SendLiveNote(true, note, Math.Clamp(velocity, 0.05, 1.0));
        _heldNote = note;
    }

    /// <summary>Lässt die gespielte Note los.</summary>
    public void ReleaseNote()
    {
        if (_heldNote >= 0)
        {
            _track.SendLiveNote(false, _heldNote, 0.0);
            _heldNote = -1;
        }
    }

    /// <summary>Fenster geschlossen: eine gehaltene Note beenden, nicht mehr auf die Trennung hören.</summary>
    public void EndAudition()
    {
        ReleaseNote();
        UnsubscribeFromStems();
    }

    /// <summary>Stimmen und Fortschritt der Trennung (etwa 30-mal je Sekunde aus der Ansicht).</summary>
    public void RefreshLive()
    {
        int active = Instrument?.ActiveVoiceCount ?? 0;
        VoicesText = string.Format(Culture, Text("Sampler_VoicesValue"), active, VoiceLimitText);
        RefreshChopsLive();
    }

    /// <summary>Liest den Klang neu aus der Spur (anderer Klang, Rückgängig).</summary>
    public void Reload()
    {
        _sound = LoadStoredSound();
        _soundData = SamplerSerializer.Encode(_sound);
        RefreshAll();
    }

    /// <summary>Aktualisiert Texte nach einem Sprachwechsel.</summary>
    public void RefreshLocalization() => RefreshAll();

    /// <summary>Ändert den Klang (ein Rückgängig-Schritt; schnelle Folgeänderungen desselben Werts verschmelzen).</summary>
    internal void ChangeSound(string mergeKey, Action<SamplerParameters> apply)
    {
        // Schutz vor Rückkopplung: Eine Änderung, die beim Auffrischen der Oberfläche (Bindungen) eine weitere auslöst,
        // wird nicht verschachtelt ausgeführt.
        if (_isChangingSound)
        {
            return;
        }

        _isChangingSound = true;
        try
        {
            ChangeSoundCore(mergeKey, apply);
        }
        finally
        {
            _isChangingSound = false;
        }
    }

    private bool _isChangingSound;

    private void ChangeSoundCore(string mergeKey, Action<SamplerParameters> apply)
    {
        SamplerParameters changed = _sound.Clone();
        apply(changed);
        changed.Normalize();
        string newData = SamplerSerializer.Encode(changed);
        if (newData == _soundData)
        {
            RefreshAll();
            return;
        }

        string previousData = Definition.InstrumentData;
        StoreData(newData);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "sampler." + mergeKey, previousData, newData, StoreData, "Edit_SamplerSound"));
    }

    /// <summary>Eine einzelne Aktion (Ablegen, Löschen …): immer ein eigener Rückgängig-Schritt.</summary>
    internal void ChangeSoundStep(string key, Action<SamplerParameters> apply)
        => ChangeSound(key + "#" + (++_stepCounter).ToString(CultureInfo.InvariantCulture), apply);

    internal void RunBusy(string text, Func<Task> work)
    {
        _ = RunBusyAsync(text, work);
    }

    internal async Task RunBusyAsync(string text, Func<Task> work)
    {
        IsBusy = true;
        BusyText = text;
        try
        {
            await work().ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
            BusyText = string.Empty;
        }
    }

    internal void ReportStatus(string text) => _services?.ReportStatus(text);

    void ISoundPresetHost.LoadSound(TrackSoundState sound, string descriptionKey) => _ = _track.ApplySoundAsync(sound, descriptionKey);

    string ISoundPresetHost.EncodeSoundForSaving(string name)
    {
        SamplerParameters sound = _sound.Clone();
        sound.Name = name.Trim();
        return SamplerSerializer.Encode(sound.Normalize());
    }

    void ISoundPresetHost.UseUserPreset(UserPreset preset)
    {
        Definition.InstrumentData = preset.Data;
        Definition.PresetIdentifier = preset.Identifier;
        Definition.InstrumentMacros.Clear();
        _card.RefreshEngine();
        Reload();
    }

    private bool IsVelocity(double value) => Math.Abs(_sound.VelocitySensitivity - value) < 0.005;

    private void SetVelocity(double value) => ChangeSound("velocity", sound => sound.VelocitySensitivity = value);

    // Gespeicherter Klang, sonst Werksklang bzw. Bibliothek (wie die Engine).
    private SamplerParameters LoadStoredSound()
        => ((SamplerParameters)InstrumentFactory.CreatePresetParameters(Definition)).Normalize();

    // Zurück zum Werksklang: die eigenen Daten fallen weg (ein Rückgängig-Schritt).
    private void RevertToPreset()
    {
        if (!IsEdited)
        {
            return;
        }

        string previousData = Definition.InstrumentData;
        StoreData(string.Empty);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "sampler.revert", previousData, string.Empty, StoreData, "Edit_SamplerSound"));
    }

    private void StoreData(string instrumentData)
    {
        Definition.InstrumentData = instrumentData;
        _sound = LoadStoredSound();
        _soundData = SamplerSerializer.Encode(_sound);
        _card.RefreshEngine();
        RefreshAll();
    }

    private void RefreshAll()
    {
        foreach (SamplerChoiceViewModel choice in VelocityChoices)
        {
            choice.Refresh();
        }

        RefreshZones();
        RefreshSong();
        RefreshChops();
        RefreshTone();
        Presets?.Refresh();
        OnPropertyChanged(nameof(Sound));
        OnPropertyChanged(nameof(SoundName));
        OnPropertyChanged(nameof(SoundSummary));
        OnPropertyChanged(nameof(IsZonesMode));
        OnPropertyChanged(nameof(IsChopsMode));
        OnPropertyChanged(nameof(IsPolyphonic));
        OnPropertyChanged(nameof(IsMonophonic));
        OnPropertyChanged(nameof(VoiceModeText));
        OnPropertyChanged(nameof(VoiceLimitText));
        OnPropertyChanged(nameof(GlideMilliseconds));
        OnPropertyChanged(nameof(GlideText));
        OnPropertyChanged(nameof(VelocityText));
        OnPropertyChanged(nameof(ProblemText));
        OnPropertyChanged(nameof(IsEdited));
        RevertToPresetCommand.NotifyCanExecuteChanged();
        RefreshLive();
    }
}
