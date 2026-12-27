using System.Collections.ObjectModel;
using System.Diagnostics;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Recording;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>
/// Aufnahme-Fenster der Audiospuren (eines je Spur, nicht modal) und die weiteren Aufnahmequellen: Geräte, Programme
/// und Audio-CDs laufen nur, solange eine Spur sie braucht (scharf, „Immer mithören“ oder ein offenes Fenster).
/// </summary>
public sealed partial class MainViewModel
{
    private IRecordingSourceService _recordingSourceService = new NullRecordingSourceService();
    private RecordingSourceManager? _recordingSources;
    private RelayCommand? _openRecordingWindowCommand;
    private long _recordingTickTimestamp;
    private bool _isRecordingSyncPending;

    /// <summary>Weitere Aufnahmequellen neben dem Interface.</summary>
    public RecordingSourceManager RecordingSources => _recordingSources ??= new RecordingSourceManager(_recordingSourceService, () => _playbackEngine);

    /// <summary>Spitzenpegel der Eingangspuffer für die Aufnahme-Fenster.</summary>
    public RecordingPeakSampler RecordingPeaks { get; } = new();

    /// <summary>Offene Aufnahme-Fenster (das Hauptfenster erzeugt und schließt die echten Fenster dazu).</summary>
    public ObservableCollection<RecordingWindowViewModel> RecordingWindows { get; } = [];

    /// <summary>Ein schon offenes Aufnahme-Fenster soll nach vorn kommen.</summary>
    public event EventHandler<RecordingWindowViewModel>? RecordingWindowActivationRequested;

    /// <summary>Öffnet das Aufnahme-Fenster der gewählten Audiospur.</summary>
    public IRelayCommand OpenRecordingWindowCommand => _openRecordingWindowCommand ??= new RelayCommand(
        () => OpenRecordingWindow(_selectedTrack),
        () => _selectedTrack is { IsAudioTrack: true });

    /// <summary>Öffnet die Mikrofon-Einstellungen von Windows (vom Hauptfenster gesetzt).</summary>
    public Action? OpenMicrophonePrivacySettings { get; set; }

    /// <summary>
    /// Setzt den Dienst für weitere Quellen (Audio-Schicht unter Windows). Vor dem ersten Öffnen eines Projekts aufrufen;
    /// ohne ihn gibt es nur das Interface.
    /// </summary>
    public void UseRecordingSourceService(IRecordingSourceService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        _recordingSources?.Dispose();
        _recordingSources = null;
        _recordingSourceService.SourcesChanged -= OnRecordingSourcesChanged;
        _recordingSourceService = service;
        _recordingSourceService.SourcesChanged += OnRecordingSourcesChanged;
        SyncRecordingSources();
    }

    /// <summary>Öffnet das Aufnahme-Fenster einer Audiospur oder holt es nach vorn.</summary>
    public void OpenRecordingWindow(TrackViewModel? track)
    {
        if (track is null || !track.IsAudioTrack)
        {
            return;
        }

        RecordingWindowViewModel? existing = RecordingWindows.FirstOrDefault(window => ReferenceEquals(window.Track, track));
        if (existing is not null)
        {
            RecordingWindowActivationRequested?.Invoke(this, existing);
            return;
        }

        RecordingWindowViewModel created = CreateRecordingWindow(track);
        RecordingWindows.Add(created);
        SyncRecordingSources();
    }

    /// <summary>Schließt ein Aufnahme-Fenster (der Nutzer hat es geschlossen).</summary>
    public void CloseRecordingWindow(RecordingWindowViewModel window)
    {
        ArgumentNullException.ThrowIfNull(window);
        window.WantedSourcesChanged -= OnRecordingWindowWantedSourcesChanged;
        window.OnWindowClosed();
        RecordingWindows.Remove(window);
        SyncRecordingSources();
    }

    /// <summary>Das Aufnahme-Fenster wurde aktiviert: seine Spur wählen.</summary>
    public void OnRecordingWindowActivated(RecordingWindowViewModel window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (Tracks.Contains(window.Track) && !ReferenceEquals(_selectedTrack, window.Track))
        {
            SelectTrack(window.Track);
        }
    }

    private RecordingWindowViewModel CreateRecordingWindow(TrackViewModel track)
    {
        RecordingWindowViewModel window = new(track, new RecordingWindowContext
        {
            Localization = _localizationService,
            Sources = RecordingSources,
            Peaks = RecordingPeaks,
            Engine = () => _playbackEngine,
            IsAudioRunning = () => _isAudioOutputRunning,
            InterfaceChannelNames = () => _audioOutputService.InputChannelNames,
            InterfaceDescription = () => _audioOutputService.InputDescription,
            Level = Complexity.Editor,
            Close = CloseRecordingWindow,
            ShowAudioSettings = () => ShowAudioSettingsCommand.Execute(null),
            OpenMicrophonePrivacySettings = () => OpenMicrophonePrivacySettings?.Invoke(),
            CdTargetPath = CdTargetPath,
            Playground = () => _project.Playground,
            PlaceCdTracks = PlaceCdTracks,
            ReportStatus = text => StatusText = text,
        });
        window.WantedSourcesChanged += OnRecordingWindowWantedSourcesChanged;
        return window;
    }

    private void OnRecordingWindowWantedSourcesChanged(object? sender, EventArgs eventArguments) => SyncRecordingSources();

    // Nach dem Neuaufbau der Spuren: offene Fenster an die neuen Spuren hängen (gleiche Kennung), sonst schließen.
    private void ReattachRecordingWindows()
    {
        List<(Guid Identifier, RecordingPage Page)> open = [.. RecordingWindows.Select(window => (window.Track.Runtime.Definition.Identifier, window.SelectedPage))];
        foreach (RecordingWindowViewModel window in RecordingWindows.ToList())
        {
            window.WantedSourcesChanged -= OnRecordingWindowWantedSourcesChanged;
            window.OnWindowClosed();
            RecordingWindows.Remove(window);
        }

        foreach ((Guid identifier, RecordingPage page) in open)
        {
            if (Tracks.FirstOrDefault(track => track.IsAudioTrack && track.Runtime.Definition.Identifier == identifier) is TrackViewModel track)
            {
                RecordingWindowViewModel window = CreateRecordingWindow(track);
                window.SelectedPage = page;
                RecordingWindows.Add(window);
            }
        }

        SyncRecordingSources();
    }

    /// <summary>Gleicht die offenen weiteren Quellen mit den gebrauchten ab.</summary>
    private void SyncRecordingSources(bool retryFailed = false)
    {
        IEnumerable<RecordingSourceDefinition> wanted = Tracks
            .Where(track => track.IsAudioTrack && (track.IsRecordArmed || track.RecordingSource.MonitorsAlways))
            .Select(track => track.RecordingSource)
            .Concat(RecordingWindows.SelectMany(window => window.WantedSources))
            .Concat(wantedVoiceInputs());
        if (RecordingSources.Sync([.. wanted], retryFailed))
        {
            // „Quelle fehlt: …“ im Inspector und im Eingangsmenü.
            RefreshAudioInputMenus();
        }
    }

    // Aus beliebigem Thread: Gerät angesteckt, Programm gestartet, CD eingelegt.
    private void OnRecordingSourcesChanged(object? sender, EventArgs eventArguments)
    {
        if (_isRecordingSyncPending)
        {
            return;
        }

        _isRecordingSyncPending = true;
        _dialogService.RunOnUiThread(() =>
        {
            _isRecordingSyncPending = false;
            SyncRecordingSources(retryFailed: true);
            foreach (RecordingWindowViewModel window in RecordingWindows)
            {
                window.RefreshSources();
            }

            RefreshAudioInputMenus();
        });
    }

    // Nach dem Start der Audioausgabe: Quellen neu öffnen (neue Abtastrate), Fenster neu lesen (neue Kanäle).
    private void OnRecordingAudioStarted()
    {
        SyncRecordingSources(retryFailed: true);
        foreach (RecordingWindowViewModel window in RecordingWindows)
        {
            window.RefreshSources();
        }
    }

    // Einmal je Bildschirmbild: Spitzen abholen und die Fenster nachführen.
    private void RefreshRecordingWindows()
    {
        long now = Stopwatch.GetTimestamp();
        double elapsed = _recordingTickTimestamp == 0 ? 0 : Stopwatch.GetElapsedTime(_recordingTickTimestamp, now).TotalSeconds;
        _recordingTickTimestamp = now;
        if (RecordingWindows.Count == 0)
        {
            return;
        }

        List<LiveInputBuffer> buffers = [];
        if (_playbackEngine is not null)
        {
            buffers.Add(_playbackEngine.LiveInput);
        }

        foreach (string key in RecordingSources.OpenKeys)
        {
            if (_playbackEngine?.FindInputSource(key) is LiveInputBuffer buffer)
            {
                buffers.Add(buffer);
            }
        }

        RecordingPeaks.Sample(buffers);
        foreach (RecordingWindowViewModel window in RecordingWindows)
        {
            window.Tick(elapsed);
        }
    }

    // Freier Name im Ordner „Audio“ des Projekts (sonst neben den ungespeicherten Aufnahmen).
    private string CdTargetPath(string name)
    {
        string folder = Projects.ProjectFolders.AudioFolder(_project, _projectFilePath) ?? UnsavedRecordingsFolder;
        Directory.CreateDirectory(folder);
        string safe = string.Concat(name.Select(character => Path.GetInvalidFileNameChars().Contains(character) || character is '\\' or '/' or ':' ? '_' : character)).Trim();
        safe = safe.Length == 0 ? "CD" : safe[..Math.Min(safe.Length, 120)];
        string path = Path.Combine(folder, safe + ".wav");
        for (int number = 2; File.Exists(path); number++)
        {
            path = Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{safe} ({number}).wav"));
        }

        return path;
    }

    // Eingelesene CD-Titel ins Projekt: hintereinander auf die Spur ab der Abspielposition, je Titel eine neue
    // Audiospur oder nur im Ordner.
    private void PlaceCdTracks(TrackViewModel track, IReadOnlyList<CdImportedTrack> files, CdImportTarget target)
    {
        CultureInfo culture = _localizationService.CurrentCulture;
        if (files.Count == 0 || _playbackEngine is null)
        {
            return;
        }

        if (target == CdImportTarget.FolderOnly)
        {
            StatusText = string.Format(culture, _localizationService["Rec_Cd_SavedToFolder"], files.Count);
            return;
        }

        double startBeat = _playbackEngine.PositionBeats;
        if (target == CdImportTarget.AppendToTrack && Tracks.Contains(track))
        {
            double beat = startBeat;
            ClipViewModel? last = null;
            foreach (CdImportedTrack file in files)
            {
                MidiClipDefinition clip = CdClip(file, beat);
                last = track.AddClip(clip, "Edit_ImportCd");
                beat = clip.StartBeat + clip.LengthBeats;
            }

            if (last is not null)
            {
                Arrangement.SelectClip(last);
            }
        }
        else
        {
            foreach (CdImportedTrack file in files)
            {
                TrackDefinition definition = new()
                {
                    Name = file.Title,
                    InstrumentKind = InstrumentKind.Audio,
                    ColorToken = InstrumentCatalog.AudioTrackInfo.DefaultColorToken,
                    AudioInputChannel = -1,
                };
                ChangeStructure("Edit_AddTrack", () => _project.Tracks.Add(definition), () => _project.Tracks.Count - 1);
                if (Tracks.LastOrDefault(candidate => candidate.IsAudioTrack) is TrackViewModel added)
                {
                    Arrangement.SelectClip(added.AddClip(CdClip(file, startBeat), "Edit_ImportCd"));
                }
            }
        }

        StatusText = string.Format(culture, _localizationService["Rec_Cd_Imported"], files.Count);
    }

    private MidiClipDefinition CdClip(CdImportedTrack file, double startBeat)
    {
        PlaybackEngine engine = _playbackEngine!;
        long startSample = engine.BeatToSample(startBeat);
        long endSample = startSample + (long)Math.Round(file.Frames / (double)Engine.AudioCd.CdAudioFormat.SampleRate * engine.SampleRate);
        return new MidiClipDefinition
        {
            Name = file.Title,
            StartBeat = startBeat,
            LengthBeats = Math.Max(0.25, engine.SampleToBeat(endSample) - startBeat),
            Audio = new AudioClipContent
            {
                IsWarped = false,
                SourceTempoBeatsPerMinute = _project.TempoBeatsPerMinute,
                Takes = [new AudioTakeDefinition { Name = file.Title, FilePath = file.FilePath }],
            },
        };
    }

    // Quelle einer Spur gewechselt: Name im Inspector und im Eingangsmenü nachführen.
    private void OnTrackRecordingSourceChanged(object? sender, EventArgs eventArguments) => RefreshAudioInputMenus();

    // Scharf geschaltet ohne Eingang: das Fenster öffnet sich von selbst.
    private void OnTrackRecordArmedWithoutSource(object? sender, EventArgs eventArguments)
    {
        if (sender is TrackViewModel track)
        {
            OpenRecordingWindow(track);
        }
    }

    // Name der Quelle einer Spur für Inspector und Menü („Webcam – USB-Kamera (Mono)“, „Quelle fehlt: …“).
    private string RecordingSourceText(TrackViewModel track)
    {
        RecordingSourceDefinition source = track.RecordingSource;
        string name = source.DisplayName.Length > 0 ? source.DisplayName : source.Identifier;
        return RecordingSources.ProblemOf(source) != RecordingSourceProblem.Missing ? name
            : string.Format(_localizationService.CurrentCulture, _localizationService[source.Kind == RecordingSourceKind.Application ? "Rec_Track_Ended" : "Rec_Track_Missing"], name);
    }
}
