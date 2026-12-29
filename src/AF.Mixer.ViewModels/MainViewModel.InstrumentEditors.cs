using System.Collections.ObjectModel;
using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Engine.Stems;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;
using AF.Mixer.ViewModels.Stems;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Instrument-Fenster: eines je Spur, mit dem Projekt gespeichert und nach dem Laden wieder geöffnet.</summary>
public sealed partial class MainViewModel
{
    private RelayCommand? _openInstrumentEditorCommand;
    private RelayCommand<TrackViewModel>? _openTrackInstrumentCommand;

    /// <summary>Offene Instrument-Fenster (das Hauptfenster erzeugt und schließt die echten Fenster dazu).</summary>
    public ObservableCollection<InstrumentEditorViewModel> InstrumentEditors { get; } = [];

    /// <summary>Ein schon offenes Instrument-Fenster soll nach vorn kommen.</summary>
    public event EventHandler<InstrumentEditorViewModel>? InstrumentEditorActivationRequested;

    /// <summary>Öffnet das Instrument-Fenster der gewählten Spur.</summary>
    public IRelayCommand OpenInstrumentEditorCommand => _openInstrumentEditorCommand ??= new RelayCommand(
        () => OpenInstrumentEditor(_selectedTrack),
        () => _selectedTrack is { IsAudioTrack: false });

    /// <summary>Die Bibliotheken eigener Klänge aller Instrumente.</summary>
    public IReadOnlyList<UserPresetLibrary> PresetLibraries =>
        [FmPresetLibrary, MonoPresetLibrary, OrganPresetLibrary, KeysPresetLibrary, WavePresetLibrary, PolyPresetLibrary, SawPresetLibrary, PadsPresetLibrary, SamplerPresetLibrary, RackPresetLibrary, SwarmPresetLibrary, MateriaPresetLibrary, VectorPresetLibrary, NebulaPresetLibrary, PrismaPresetLibrary];

    /// <summary>Bibliothek eigener Klänge eines Instruments (null: das Instrument hat keine).</summary>
    public UserPresetLibrary? PresetLibraryFor(InstrumentKind kind) => PresetLibraries.FirstOrDefault(library => library.Instrument == kind);

    /// <summary>Öffnet das Instrument-Fenster der übergebenen Spur (Schaltfläche im Spurkopf); wählt die Spur dabei aus.</summary>
    public IRelayCommand<TrackViewModel> OpenTrackInstrumentCommand => _openTrackInstrumentCommand ??= new RelayCommand<TrackViewModel>(
        track =>
        {
            if (track is { IsAudioTrack: false })
            {
                SelectTrack(track);
                OpenInstrumentEditor(track);
            }
        },
        track => track is { IsAudioTrack: false });

    /// <summary>Öffnet das Instrument-Fenster einer Spur oder holt es nach vorn.</summary>
    public void OpenInstrumentEditor(TrackViewModel? track)
    {
        if (track is null || track.IsAudioTrack)
        {
            return;
        }

        InstrumentEditorViewModel? existing = InstrumentEditors.FirstOrDefault(editor => ReferenceEquals(editor.Track, track));
        if (existing is not null)
        {
            InstrumentEditorActivationRequested?.Invoke(this, existing);
            return;
        }

        if (CreateInstrumentEditor(track) is InstrumentEditorViewModel editor)
        {
            editor.WindowState.IsOpen = true;
            InstrumentEditors.Add(editor);
        }
    }

    /// <summary>Schließt ein Instrument-Fenster (der Nutzer hat es geschlossen).</summary>
    public void CloseInstrumentEditor(InstrumentEditorViewModel editor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        editor.WindowState.IsOpen = false;
        editor.OnWindowClosed();
        InstrumentEditors.Remove(editor);
    }

    /// <summary>Das Instrument-Fenster wurde aktiviert: seine Spur wählen (Tastatur und MIDI spielen sie).</summary>
    public void OnInstrumentEditorActivated(InstrumentEditorViewModel editor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        if (Tracks.Contains(editor.Track) && !ReferenceEquals(_selectedTrack, editor.Track))
        {
            SelectTrack(editor.Track);
        }
    }

    // Im Signalweg gewählte Module, die ein Neuaufbau wieder zeigen soll (vor dem Einfrieren des Verlaufs gemerkt).
    private Dictionary<Guid, string>? _modulesToRestore;

    private Dictionary<Guid, string> rememberSelectedModules()
        => InstrumentEditors.Where(editor => editor.SelectedModuleId.Length > 0).DistinctBy(editor => editor.TrackIdentifier)
            .ToDictionary(editor => editor.TrackIdentifier, editor => editor.SelectedModuleId);

    // Nach dem Laden bzw. Neuaufbau: die Fenster der Spuren wieder öffnen, die im Projekt offen waren.
    private void ReopenInstrumentEditors()
    {
        Dictionary<Guid, string> selectedModules = _modulesToRestore ?? rememberSelectedModules();
        _modulesToRestore = null;
        foreach (InstrumentEditorViewModel previousEditor in InstrumentEditors)
        {
            previousEditor.OnWindowClosed();
        }

        InstrumentEditors.Clear();
        foreach (TrackViewModel track in Tracks)
        {
            if (Devices?.TargetFor(track)?.InstrumentCard is InstrumentCardViewModel card)
            {
                card.OpenWindowCommand = new RelayCommand(() => OpenInstrumentEditor(track));
            }

            if (track.Runtime.Definition.InstrumentEditor.IsOpen && !track.IsAudioTrack && CreateInstrumentEditor(track) is InstrumentEditorViewModel editor)
            {
                if (selectedModules.TryGetValue(editor.TrackIdentifier, out string? moduleId))
                {
                    editor.SelectedModuleId = moduleId;
                }

                InstrumentEditors.Add(editor);
            }
        }
    }

    /// <summary>Eigene FM-Presets (Dokumente\AF.MIXER\Presets\FM).</summary>
    public FmPresetLibrary FmPresetLibrary { get; } = new();

    /// <summary>Eigene Klänge des AF Mono (Dokumente\AF.MIXER\Presets\Analog).</summary>
    public MonoPresetLibrary MonoPresetLibrary { get; } = new();

    /// <summary>Eigene Klänge der AF Organ (Dokumente\AF.MIXER\Presets\Orgel).</summary>
    public OrganPresetLibrary OrganPresetLibrary { get; } = new();

    /// <summary>Eigene Klänge der AF Keys (Dokumente\AF.MIXER\Presets\Keys).</summary>
    public KeysPresetLibrary KeysPresetLibrary { get; } = new();

    /// <summary>Eigene Klänge von AF Wave (Dokumente\AF.MIXER\Presets\Wavetable).</summary>
    public WavePresetLibrary WavePresetLibrary { get; } = new();

    /// <summary>Eigene Klänge von AF Poly (Dokumente\AF.MIXER\Presets\Poly).</summary>
    public PolyPresetLibrary PolyPresetLibrary { get; } = new();

    /// <summary>Eigene Patches von AF.Rack (Dokumente\AF.MIXER\Presets\Rack).</summary>
    public RackPresetLibrary RackPresetLibrary { get; } = new();

    /// <summary>Eigene Klänge von AF Schwarm (Dokumente\AF.MIXER\Presets\Schwarm).</summary>
    public SwarmPresetLibrary SwarmPresetLibrary { get; } = new();

    /// <summary>Eigene Klänge von AF Materia (Dokumente\AF.MIXER\Presets\Materia).</summary>
    public MateriaPresetLibrary MateriaPresetLibrary { get; } = new();

    /// <summary>Eigene Klänge von AF Vector (Dokumente\AF.MIXER\Presets\Vector).</summary>
    public VectorPresetLibrary VectorPresetLibrary { get; } = new();

    /// <summary>Eigene Klänge von AF Nebula (Dokumente\AF.MIXER\Presets\Nebula).</summary>
    public NebulaPresetLibrary NebulaPresetLibrary { get; } = new();

    /// <summary>Eigene Klänge von AF Prisma (Dokumente\AF.MIXER\Presets\Prisma).</summary>
    public PrismaPresetLibrary PrismaPresetLibrary { get; } = new();

    /// <summary>Eigene Klänge von AF Saw (Dokumente\AF.MIXER\Presets\Saw).</summary>
    public SawPresetLibrary SawPresetLibrary { get; } = new();

    /// <summary>Eigene Kits von AF Pads (Dokumente\AF.MIXER\Presets\Pads).</summary>
    public PadsPresetLibrary PadsPresetLibrary { get; } = new();

    /// <summary>Eigene Klänge des AF Sampler (Dokumente\AF.MIXER\Presets\Sampler).</summary>
    public SamplerPresetLibrary SamplerPresetLibrary { get; } = new();

    private InstrumentEditorViewModel? CreateInstrumentEditor(TrackViewModel track)
    {
        Voices.VoiceSourceViewModel voice = CreateVoiceSource(track);
        return Devices?.TargetFor(track)?.InstrumentCard is InstrumentCardViewModel card
            ? new InstrumentEditorViewModel(track, card, _localizationService, CloseInstrumentEditor, UndoHistory, Complexity.Editor,
                new FmEditorServices(FmPresetLibrary, _fileDialogService, _dialogService, text => StatusText = text),
                new MonoEditorServices(MonoPresetLibrary, _dialogService, text => StatusText = text, voice),
                new OrganEditorServices(OrganPresetLibrary, _dialogService, text => StatusText = text),
                _editorLayoutStore ??= new SettingsEditorLayoutStore(this),
                new KeysEditorServices(KeysPresetLibrary, _dialogService, text => StatusText = text),
                new WaveEditorServices(WavePresetLibrary, _fileDialogService, _dialogService, text => StatusText = text),
                new PolyEditorServices(PolyPresetLibrary, _dialogService, text => StatusText = text, voice),
                CreatePadsServices(),
                CreateSamplerServices(),
                new SawEditorServices(SawPresetLibrary, _dialogService, text => StatusText = text),
                CreateGmServices(),
                new RackEditorServices(RackPresetLibrary, _dialogService, text => StatusText = text, voice),
                new SwarmEditorServices(SwarmPresetLibrary, _dialogService, text => StatusText = text, () => (_project.KeyRootPitchClass, _project.KeyIsMinor)),
                new MateriaEditorServices(MateriaPresetLibrary, _dialogService, text => StatusText = text),
                new VectorEditorServices(VectorPresetLibrary, _dialogService, _fileDialogService, text => StatusText = text),
                new NebulaEditorServices(NebulaPresetLibrary, _dialogService, _fileDialogService, text => StatusText = text, voice, () => nebulaSourcesOf(track)),
                new PrismaEditorServices(PrismaPresetLibrary, _dialogService, _fileDialogService, text => StatusText = text, voice, () => nebulaSourcesOf(track)))
            : null;
    }

    // Dienste des Editors des AF Sampler: Dialoge, Projekttonart, Projektordner (für die Stems), Stem-Trennung.
    private SamplerEditorServices CreateSamplerServices() => new(
        _dialogService,
        _fileDialogService,
        text => StatusText = text,
        () => (_project.KeyRootPitchClass, _project.KeyIsMinor),
        () => Projects.ProjectFolders.HasWorkingDirectory(_project) ? _project.WorkingDirectory
            : _projectFilePath is null ? null : Path.GetDirectoryName(_projectFilePath),
        Stems,
        AddSamplerAudioTrack,
        SamplerPresetLibrary);

    // „Stem als Audiospur“: neue Audiospur mit der Datei an der Abspielposition (folgt dem Projekttempo, wenn das Tempo
    // des Songs bekannt ist).
    private void AddSamplerAudioTrack(string path, string name, double tempo, double seconds)
    {
        double sourceTempo = tempo > 0.0 ? tempo : _project.TempoBeatsPerMinute;
        double lengthBeats = Math.Max(0.25, seconds * sourceTempo / 60.0);
        _ = InsertAudioLoop(name, path, sourceTempo, lengthBeats, string.Empty, newTrack: true);
    }

    private StemService? _stems;
    private StemSettingsViewModel? _stemSettings;
    private readonly Dictionary<string, DateTime> _stemRefreshTimes = new(StringComparer.OrdinalIgnoreCase);

    private Samples.SampleLibraryViewModel? _sampleLibrary;

    /// <summary>Sample-Bibliothek (VCSL): Pakete laden und entfernen (Einstellungen, Ersteinrichtung).</summary>
    public Samples.SampleLibraryViewModel SampleLibrary => _sampleLibrary ??= new Samples.SampleLibraryViewModel(
        new Engine.Samples.VcslLibrary(), _localizationService, _dialogService, () => Browser.RefreshLibrarySounds());

    /// <summary>Stem-Trennung des AF Sampler (Modelle, laufende Trennungen).</summary>
    public StemService Stems => _stems ??= CreateStemService();

    /// <summary>Einstellungen › KI-Modelle.</summary>
    public StemSettingsViewModel StemSettings => _stemSettings ??= new StemSettingsViewModel(Stems, _localizationService, _dialogService, _fileDialogService);

    private StemService CreateStemService()
    {
        StemService service = new(_localizationService, _dialogService, new StemModelStore(StemModelStore.DefaultRoot), () => _settings.Stems, SaveSettings);
        service.JobChanged += OnStemJobChanged;
        return service;
    }

    // Fortschritt einer Trennung: Spuren mit diesem Stem-Ordner neu laden – während der Trennung höchstens alle vier
    // Sekunden (die fertigen Abschnitte werden spielbar), am Ende sofort.
    private void OnStemJobChanged(object? sender, StemJobViewModel job)
    {
        CompletePendingClipChops(job);
        if (job.IsRunning)
        {
            if (!job.HasPartialStems || job.ReadySeconds <= 0.0)
            {
                return;
            }

            DateTime now = DateTime.UtcNow;
            if (_stemRefreshTimes.TryGetValue(job.OutputFolder, out DateTime last) && now - last < TimeSpan.FromSeconds(4))
            {
                return;
            }

            _stemRefreshTimes[job.OutputFolder] = now;
        }
        else
        {
            _stemRefreshTimes.Remove(job.OutputFolder);
        }

        foreach (TrackViewModel track in Tracks.Where(track => track.InstrumentKind == InstrumentKind.Sampler))
        {
            if (SamplerSerializer.TryDecode(track.Runtime.Definition.InstrumentData) is { } sound
                && string.Equals(sound.Song.StemsFolder, job.OutputFolder, StringComparison.OrdinalIgnoreCase))
            {
                Devices?.TargetFor(track)?.InstrumentCard?.RefreshEngine();
            }
        }

        if (job.HasFailed)
        {
            StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Sampler_StemsFailed"], job.ErrorText);
        }
        else if (job.IsDone)
        {
            StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_StemsDone"], Path.GetFileName(job.SongPath));
        }
    }

    // Projekttonart geändert: Chops, die ihr folgen, bekommen den neuen kleinsten Schritt (gehört zur Tonartänderung).
    private void RefreshSamplerProjectKeys()
    {
        foreach (TrackViewModel track in Tracks.Where(track => track.InstrumentKind == InstrumentKind.Sampler))
        {
            TrackDefinition definition = track.Runtime.Definition;
            if (SamplerSerializer.TryDecode(definition.InstrumentData) is not { Mode: SamplerMode.Chops } sound
                || !SamplerSongAnalysis.UpdateProjectKeyShift(sound, _project.KeyRootPitchClass, _project.KeyIsMinor))
            {
                continue;
            }

            definition.InstrumentData = SamplerSerializer.Encode(sound);
            Devices?.TargetFor(track)?.InstrumentCard?.RefreshEngine();
            InstrumentEditors.FirstOrDefault(editor => ReferenceEquals(editor.Track, track))?.SamplerEditor?.Reload();
        }
    }

    // Dienste des Editors von AF Pads: Kits, Dialoge, Klang-Ordner, Tonart und Tempo, Bus-Kanäle, Vorhören.
    private PadsEditorServices CreatePadsServices() => new(
        PadsPresetLibrary,
        _dialogService,
        _fileDialogService,
        text => StatusText = text,
        () => Path.Combine(Projects.ProjectFolders.AudioFolder(_project, _projectFilePath) ?? UnsavedRecordingsFolder, "AF Pads"),
        () => (_project.KeyRootPitchClass, _project.KeyIsMinor),
        () => _project.TempoBeatsPerMinute,
        SetPadsBusChannel,
        sample => _playbackEngine?.Preview.StartAudio(
            new Engine.Audio.AudioSource(sample.Left, sample.Right ?? sample.Left, sample.SampleRate), 0, isLooping: false),
        () => _playbackEngine?.EnablePadsCapture());

    private SettingsEditorLayoutStore? _editorLayoutStore;

    // Anordnungen der Instrument-Fenster: dauerhaft in den Programmeinstellungen.
    private sealed class SettingsEditorLayoutStore(MainViewModel owner) : IEditorLayoutStore
    {
        public IReadOnlyList<EditorLayoutItem>? Load(string scope)
            => owner._settings.EditorLayouts.TryGetValue(scope, out List<EditorLayoutItem>? items) ? items : null;

        public void Save(string scope, IReadOnlyList<EditorLayoutItem> items)
        {
            owner._settings.EditorLayouts[scope] = [.. items];
            owner.SaveSettings();
        }

        public void Clear(string scope)
        {
            if (owner._settings.EditorLayouts.Remove(scope))
            {
                owner.SaveSettings();
            }
        }
    }

    private void RefreshInstrumentEditorTexts()
    {
        foreach (InstrumentEditorViewModel editor in InstrumentEditors)
        {
            editor.RefreshLocalization();
        }

        _stems?.RefreshLocalization();
        _stemSettings?.Refresh();
    }
}
