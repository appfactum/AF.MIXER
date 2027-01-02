using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Launcher;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Recording;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Etappe 7: Audiospuren, Eingänge, Audio-Aufnahme, Wellenformen und Audio-Dateien im Projekt.</summary>
public sealed partial class MainViewModel
{
    private readonly List<AudioRecordingSession> _audioRecordings = [];
    private readonly Dictionary<string, (float[] Peaks, double SampleRate, float[] Rms)> _waveformCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _waveformsLoading = new(StringComparer.OrdinalIgnoreCase);
    private AudioClipEditorViewModel? _selectedAudioClip;
    private bool _isClipLauncherOpen;

    /// <summary>Latenz messen (Ersteinrichtung, Einstellungen).</summary>
    public LatencyMeasurementViewModel LatencyMeasurement { get; private set; } = null!;

    /// <summary>Hinweis zum Ausgabegerät: Kopfhörer erkannt bzw. Lautsprecher – beim Aufnehmen Kopfhörer nutzen.</summary>
    public string HeadphoneHintText => _audioOutputService.IsHeadphoneOutput switch
    {
        true => _localizationService["Audio_HeadphonesDetected"],
        false => _localizationService["Audio_SpeakersDetected"],
        _ => string.Empty,
    };

    /// <summary>True, wenn ein Kopfhörer-Hinweis gezeigt wird.</summary>
    public bool HasHeadphoneHint => _audioOutputService.IsHeadphoneOutput is not null;

    /// <summary>True, wenn Lautsprecher erkannt wurden (Hinweis als Warnung).</summary>
    public bool IsSpeakerOutput => _audioOutputService.IsHeadphoneOutput == false;

    /// <summary>Clip-Launcher (Experte).</summary>
    public ClipLauncherViewModel ClipLauncher { get; private set; } = null!;

    /// <summary>Clip-Launcher geöffnet (wird nur in der Stufe Experte gezeigt).</summary>
    public bool IsClipLauncherOpen
    {
        get => _isClipLauncherOpen;
        set
        {
            if (SetProperty(ref _isClipLauncherOpen, value))
            {
                OnPropertyChanged(nameof(IsClipLauncherVisible));
                RebuildMainMenu();
            }
        }
    }

    /// <summary>Standardbreite der Spurköpfe je Stufe (wie Size.TrackHeader.* in den Design-Tokens).</summary>
    public const double DefaultTrackHeaderWidthBeginner = 240, DefaultTrackHeaderWidthStandard = 220, DefaultTrackHeaderWidthExpert = 220;

    /// <summary>Kleinste Breite der Spurköpfe.</summary>
    public const double MinimumTrackHeaderWidth = 160;

    /// <summary>Größte Breite der Spurköpfe.</summary>
    public const double MaximumTrackHeaderWidth = 640;

    /// <summary>
    /// Breite der Spurköpfe (und der Werkzeugleiste darüber) in der aktuellen Stufe des Arrangements; am rechten Rand der
    /// Spurköpfe ziehbar, je Stufe gemerkt.
    /// </summary>
    public double TrackHeaderWidth
    {
        get
        {
            (double stored, double fallback) = Complexity.Arrangement.IsBeginner ? (_settings.TrackHeaderWidthBeginner, DefaultTrackHeaderWidthBeginner)
                : Complexity.Arrangement.IsExpert ? (_settings.TrackHeaderWidthExpert, DefaultTrackHeaderWidthExpert)
                : (_settings.TrackHeaderWidthStandard, DefaultTrackHeaderWidthStandard);
            return Math.Clamp(stored > 0 ? stored : fallback, MinimumTrackHeaderWidth, MaximumTrackHeaderWidth);
        }

        set
        {
            double clamped = Math.Clamp(value, MinimumTrackHeaderWidth, MaximumTrackHeaderWidth);
            if (Math.Abs(clamped - TrackHeaderWidth) < 0.5)
            {
                return;
            }

            if (Complexity.Arrangement.IsBeginner)
            {
                _settings.TrackHeaderWidthBeginner = clamped;
            }
            else if (Complexity.Arrangement.IsExpert)
            {
                _settings.TrackHeaderWidthExpert = clamped;
            }
            else
            {
                _settings.TrackHeaderWidthStandard = clamped;
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(IsTrackHeaderWide));
        }
    }

    /// <summary>Spurköpfe breit genug für beschriftete Knöpfe in der Werkzeugleiste (sonst nur Symbole).</summary>
    public bool IsTrackHeaderWide => TrackHeaderWidth >= 300;

    /// <summary>Breite der Spurköpfe nach dem Ziehen speichern.</summary>
    public void CommitTrackHeaderWidth() => SaveSettings();

    /// <summary>Kleinste Breite der Launcher-Spalte.</summary>
    public const double MinimumLauncherColumnWidth = 160;

    /// <summary>Größte Breite der Launcher-Spalte.</summary>
    public const double MaximumLauncherColumnWidth = 1_200;

    /// <summary>Breite der Launcher-Spalte (am rechten Rand ziehen; wird gemerkt).</summary>
    public double LauncherColumnWidth
    {
        get => Math.Clamp(_settings.LauncherColumnWidth, MinimumLauncherColumnWidth, MaximumLauncherColumnWidth);
        set
        {
            double clamped = Math.Clamp(value, MinimumLauncherColumnWidth, MaximumLauncherColumnWidth);
            if (Math.Abs(clamped - _settings.LauncherColumnWidth) > 0.5)
            {
                _settings.LauncherColumnWidth = clamped;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Breite der Launcher-Spalte nach dem Ziehen speichern.</summary>
    public void CommitLauncherColumnWidth() => SaveSettings();

    /// <summary>True, wenn die Launcher-Spalte im Arrangement zu sehen ist.</summary>
    public bool IsClipLauncherVisible => _isClipLauncherOpen && Complexity.Arrangement.IsExpert;

    /// <summary>Launcher ein-/ausblenden.</summary>
    public IRelayCommand ToggleClipLauncherCommand { get; private set; } = null!;

    /// <summary>Übersicht über das ganze Stück über dem Taktlineal (Standard: ein; wird in den Einstellungen gemerkt).</summary>
    public bool IsArrangementOverviewVisible
    {
        get => _settings.ShowArrangementOverview;
        set
        {
            if (_settings.ShowArrangementOverview != value)
            {
                _settings.ShowArrangementOverview = value;
                SaveSettings();
                RefreshSongInfo();
                OnPropertyChanged();
                RebuildMainMenu();
            }
        }
    }

    /// <summary>Übersicht ein-/ausblenden.</summary>
    public IRelayCommand ToggleArrangementOverviewCommand { get; private set; } = null!;

    /// <summary>Ordner für Aufnahmen ohne gespeichertes Projekt.</summary>
    public static string UnsavedRecordingsFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AF.MIXER", "Recordings");

    /// <summary>Inspektor-Abschnitt des ausgewählten Audio-Clips; null bei MIDI-Clips oder ohne Auswahl.</summary>
    public AudioClipEditorViewModel? SelectedAudioClip
    {
        get => _selectedAudioClip;
        private set
        {
            if (SetProperty(ref _selectedAudioClip, value))
            {
                Inspector.RefreshAudioClip();
            }
        }
    }

    /// <summary>Teilt den ausgewählten Clip an der Abspielposition (Strg+T).</summary>
    public IRelayCommand SplitClipCommand { get; private set; } = null!;

    /// <summary>Neue Audiospur.</summary>
    public IRelayCommand AddAudioTrackCommand { get; private set; } = null!;

    /// <summary>Ordner, in den die Audio-Dateien des Projekts gehören („&lt;Projekt&gt; Audio“ neben der Projektdatei).</summary>
    public static string AudioFolderFor(string projectFilePath)
    {
        ArgumentNullException.ThrowIfNull(projectFilePath);
        string directory = Path.GetDirectoryName(Path.GetFullPath(projectFilePath)) ?? string.Empty;
        return Path.Combine(directory, Path.GetFileNameWithoutExtension(projectFilePath) + " Audio");
    }

    /// <summary>Löst einen Pfad aus dem Projekt auf (relativ zur Projektdatei).</summary>
    public string ResolveAudioPath(string storedPath)
    {
        if (string.IsNullOrEmpty(storedPath) || Path.IsPathRooted(storedPath) || _projectFilePath is null)
        {
            return storedPath;
        }

        string directory = Path.GetDirectoryName(Path.GetFullPath(_projectFilePath)) ?? string.Empty;
        return Path.GetFullPath(Path.Combine(directory, storedPath));
    }

    /// <summary>Menü „Instrument“ (Einstieg): ein Eintrag je Instrument.</summary>
    public IReadOnlyList<MenuEntryViewModel> AddInstrumentMenu
    {
        get
        {
            List<MenuEntryViewModel> entries = [.. InstrumentCatalog.Kinds.Select(kindInfo => MenuEntryViewModel.Item(
                kindInfo.Name.ForCulture(_localizationService.CurrentCulture),
                new RelayCommand(() => AddTrack(kindInfo.Kind))))];
            IReadOnlyList<MenuEntryViewModel> plugins = PluginInstrumentMenu;
            if (plugins.Count > 0)
            {
                entries.Add(MenuEntryViewModel.Separator());
                entries.Add(MenuEntryViewModel.Submenu(_localizationService["Plugins_Menu"], plugins));
            }

            return entries;
        }
    }

    /// <summary>Menü „Loop“ (Einstieg): Loops nach Kategorie, Klick legt eine neue Audiospur mit dem Loop an.</summary>
    public IReadOnlyList<MenuEntryViewModel> AddLoopMenu
        => [.. Browser.Loops.AllLoops.GroupBy(loop => loop.CategoryName).Select(group => MenuEntryViewModel.Submenu(
            group.Key,
            [.. group.Select(loop => MenuEntryViewModel.Item(loop.Name, new RelayCommand(() => Browser.Loops.AddAsNewTrackCommand.Execute(loop))))]))];

    /// <summary>Fügt eine Audiospur hinzu (Eingang 1, mono).</summary>
    public void AddAudioTrack() => AddTrack(InstrumentKind.Audio);

    /// <summary>
    /// Kopiert alle Audio-Dateien, die noch nicht im Audio-Ordner des Projekts liegen (Aufnahmen, Loops, eigene Dateien),
    /// dorthin und speichert die Pfade relativ – so lässt sich der Projektordner als Ganzes weitergeben.
    /// </summary>
    public static void CollectAudioFiles(ProjectDocument project, string projectFilePath, Func<string, string> resolve)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(resolve);
        string projectDirectory = Path.GetDirectoryName(Path.GetFullPath(projectFilePath)) ?? string.Empty;
        string audioFolder = Projects.ProjectFolders.AudioFolder(project, projectFilePath) ?? AudioFolderFor(projectFilePath);
        Dictionary<string, string> copied = new(StringComparer.OrdinalIgnoreCase);
        IEnumerable<MidiClipDefinition> clips = project.Tracks.SelectMany(track => track.Clips.Concat(track.LauncherSlots.Select(slot => slot.Clip)));
        foreach (AudioTakeDefinition take in clips.Where(clip => clip.Audio is not null).SelectMany(clip => clip.Audio!.Takes))
        {
            take.FilePath = Collect(take.FilePath);
            if (take.Ara is { RenderedFilePath.Length: > 0 } ara)
            {
                // Das gerechnete Ergebnis einer ARA-Bearbeitung gehört genauso zum Projekt wie die Aufnahme.
                ara.RenderedFilePath = Collect(ara.RenderedFilePath);
            }
        }

        // Audio-Loops der Audio-Körper im Spielplatz.
        foreach (PlaygroundSlotDefinition slot in project.Playground.Bodies.SelectMany(body => body.Slots).Where(slot => slot.IsAudio))
        {
            slot.AudioFilePath = Collect(slot.AudioFilePath);
        }

        // Aufnahmen und getippte Sätze als Stimme von Vocodern.
        foreach (VoiceSourceDefinition voice in project.AllVoices())
        {
            voice.FilePath = Collect(voice.FilePath);
        }

        string Collect(string storedPath)
        {
            if (string.IsNullOrEmpty(storedPath))
            {
                return storedPath;
            }

            string absolutePath = Path.GetFullPath(resolve(storedPath));
            if (!copied.TryGetValue(absolutePath, out string? targetPath))
            {
                targetPath = absolutePath;
                bool isInsideAudioFolder = absolutePath.StartsWith(audioFolder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
                if (!isInsideAudioFolder && File.Exists(absolutePath))
                {
                    Directory.CreateDirectory(audioFolder);
                    targetPath = UniquePath(Path.Combine(audioFolder, Path.GetFileName(absolutePath)), absolutePath);
                    if (!File.Exists(targetPath))
                    {
                        File.Copy(absolutePath, targetPath);
                    }
                }

                copied[absolutePath] = targetPath;
            }

            return targetPath.StartsWith(projectDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                ? Path.GetRelativePath(projectDirectory, targetPath)
                : targetPath;
        }
    }

    private static string UniquePath(string desiredPath, string sourcePath)
    {
        if (!File.Exists(desiredPath) || new FileInfo(desiredPath).Length == new FileInfo(sourcePath).Length)
        {
            return desiredPath;
        }

        string directory = Path.GetDirectoryName(desiredPath) ?? string.Empty;
        string name = Path.GetFileNameWithoutExtension(desiredPath);
        string extension = Path.GetExtension(desiredPath);
        for (int number = 2; ; number++)
        {
            string candidate = Path.Combine(directory, $"{name} ({number}){extension}");
            if (!File.Exists(candidate))
            {
                return candidate;
            }
        }
    }

    private void InitializeAudioCommands()
    {
        SplitClipCommand = new RelayCommand(SplitSelectedClip);
        AddAudioTrackCommand = new RelayCommand(AddAudioTrack);
        LatencyMeasurement = new LatencyMeasurementViewModel(
            () => _playbackEngine,
            () => _settings.RecordingOffsetMilliseconds,
            offset => SettingsPage.RecordingOffsetMilliseconds = offset,
            _localizationService);
        AudioEditor = new AudioEditorViewModel(this, _localizationService);
        ToggleClipLauncherCommand = new RelayCommand(() => IsClipLauncherOpen = !IsClipLauncherOpen, () => Complexity.Arrangement.IsExpert);
        ToggleArrangementOverviewCommand = new RelayCommand(() => IsArrangementOverviewVisible = !IsArrangementOverviewVisible);
        ClipLauncher = new ClipLauncherViewModel(() => _playbackEngine, () => _project, () => Arrangement.SelectedClip, InsertLauncherClipIntoArrangement, _localizationService, UndoHistory);
        ConnectLauncherEditing();
        connectRondo();
        Arrangement.BusLayoutChanged = MarkProjectChanged;
        Arrangement.PropertyChanged += (_, eventArguments) =>
        {
            if (eventArguments.PropertyName == nameof(ArrangementViewModel.SelectedClip))
            {
                RefreshSelectedAudioClip();
                if (IsPianoRollShown)
                {
                    ShowSelectedClipInPianoRoll();
                }

                OnSelectedClipChangedForEditorTab();
            }
        };
    }

    /// <summary>
    /// True, wenn „Schreibe“ für diesen Audio-Clip etwas zu tun hat: Es gibt Reparaturen, Tonhöhenkorrekturen, eine
    /// Pegelkurve oder Änderungen am Timing (Warp, Marker, Transponieren, rückwärts). Clips, die aus mehreren Takes
    /// zusammengesetzt sind, lassen sich nicht schreiben.
    /// </summary>
    /// <param name="clip">Der Audio-Clip.</param>
    public static bool CanWriteAudioClip(ClipViewModel clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        return clip.Definition.Audio is { ActiveTake.FilePath.Length: > 0, CompSegments.Count: 0 } audio
               && (audio.ActiveTake.Ara is { RenderedFilePath.Length: > 0 } || audio.Repairs.Count > 0 || audio.PitchEdits.Count > 0 || audio.GainPoints.Count > 0 || audio.WarpMarkers.Count > 0
                   || audio.IsWarped || audio.IsReversed || audio.TransposeSemitones != 0);
    }

    /// <summary>
    /// „Schreibe“: rechnet den Clip so, wie er klingt (Reparaturen, Tonhöhe, Timing, Pegelkurve), in eine neue
    /// Audiodatei und setzt den Clip auf diese Datei. Pegel und Blenden des Clips bleiben einstellbar. Danach ist der
    /// Verlauf leer – der Schritt lässt sich nicht rückgängig machen; die ursprüngliche Datei bleibt auf der Festplatte.
    /// </summary>
    /// <param name="clip">Der Audio-Clip.</param>
    /// <returns>True, wenn geschrieben wurde.</returns>
    public bool WriteAudioClip(ClipViewModel clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (!CanWriteAudioClip(clip) || clip.Definition.Audio is not { ActiveTake: { } take } audio)
        {
            return false;
        }

        if (!_dialogService.Confirm(_localizationService["AudioEditor_WriteTitle"], string.Format(_localizationService.CurrentCulture, _localizationService["AudioEditor_WriteQuestion"], clip.Name)))
        {
            return false;
        }

        string writtenPath;
        try
        {
            AudioSource file = AudioSourceCache.Shared.Load(take.PlaybackPath(ResolveAudioPath));
            int takeIndex = audio.ActiveTakeIndex;
            List<AudioRepair> repairs = [.. audio.Repairs.Where(repair => repair.TakeIndex == takeIndex)];
            List<(double StartSeconds, double EndSeconds, double Semitones)> pitchEdits =
                [.. audio.PitchEdits.Where(edit => edit.TakeIndex == takeIndex).OrderBy(edit => edit.StartSeconds).Select(edit => (edit.StartSeconds, edit.EndSeconds, edit.ShiftSemitones))];
            AudioSource edited = ClipAudioRenderer.ApplyEdits(file, repairs, pitchEdits);
            TempoMap tempoMap = TempoTrack.TempoMap;
            double rate = edited.SampleRate;
            AudioSource rendered = ClipAudioRenderer.RenderAligned(edited, take.FileOffsetSeconds + audio.SourceOffsetSeconds, audio, clip.StartBeat, clip.LengthBeats, tempoMap, rate);
            if (audio.GainPoints.Count > 0)
            {
                // Pegelkurve einrechnen (alle 16 Proben ein neuer Wert, dazwischen gleitend).
                long startSample = tempoMap.BeatToSample(clip.StartBeat, rate);
                float[] left = (float[])rendered.Left.Clone();
                float[] right = (float[])rendered.Right.Clone();
                float gain = GainAt(0);
                for (int index = 0; index < left.Length; index += 16)
                {
                    float next = GainAt(index + 16);
                    int end = Math.Min(left.Length, index + 16);
                    for (int sample = index; sample < end; sample++)
                    {
                        float factor = gain + ((next - gain) * (sample - index) / 16f);
                        left[sample] *= factor;
                        right[sample] *= factor;
                    }

                    gain = next;
                }

                rendered = new AudioSource(left, right, rate);

                float GainAt(int sample)
                    => (float)Math.Pow(10.0, GainEnvelope.DecibelsAt(audio.GainPoints, tempoMap.SampleToBeat(startSample + sample, rate) - clip.StartBeat) / 20.0);
            }

            string folder = Projects.ProjectFolders.AudioFolder(_project, _projectFilePath) ?? UnsavedRecordingsFolder;
            Directory.CreateDirectory(folder);
            string baseName = string.Concat((string.IsNullOrWhiteSpace(clip.Name) ? "Audio" : clip.Name).Split(Path.GetInvalidFileNameChars())).Trim();
            if (baseName.Length == 0)
            {
                baseName = "Audio";
            }

            int number = 1;
            do
            {
                writtenPath = Path.Combine(folder, string.Format(CultureInfo.InvariantCulture, "{0} ({1} {2}).wav", baseName, _localizationService["AudioEditor_WrittenSuffix"], number++));
            }
            while (File.Exists(writtenPath));

            Loops.LoopLibrary.WriteWave(rendered, writtenPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException or ArgumentException)
        {
            ShowStatus(string.Format(_localizationService.CurrentCulture, _localizationService["AudioEditor_WriteFailed"], exception.Message));
            return false;
        }

        double tempoAtClip = TempoTrack.TempoMap.TempoAt(clip.StartBeat);
        clip.Track.EditClip(
            clip,
            definition =>
            {
                AudioClipContent content = definition.Audio!;
                content.Takes = [new AudioTakeDefinition { Name = take.Name, FilePath = writtenPath, FileOffsetSeconds = 0.0 }];
                content.ActiveTakeIndex = 0;
                content.SourceOffsetSeconds = 0.0;
                content.IsWarped = false;
                content.IsReversed = false;
                content.TransposeSemitones = 0;
                content.SourceTempoBeatsPerMinute = tempoAtClip;
                content.WarpMarkers.Clear();
                content.GainPoints.Clear();
                content.PitchEdits.Clear();
                content.Repairs.Clear();
                content.CompSegments.Clear();
            },
            "Edit_WriteAudio");
        // Ab hier gibt es kein Zurück: der Verlauf beginnt neu.
        UndoHistory.Clear();
        CloseUnusedAraSessions();
        _ = _playbackEngine?.RefreshAudioClipsAsync(clip.Track.Runtime);
        RefreshSelectedAudioClip();
        ShowStatus(string.Format(_localizationService.CurrentCulture, _localizationService["AudioEditor_WriteDone"], Path.GetFileName(writtenPath)));
        return true;
    }

    private void RefreshSelectedAudioClip()
    {
        ClipViewModel? clip = Arrangement.SelectedClip;
        SelectedAudioClip = clip is { IsAudio: true }
            ? new AudioClipEditorViewModel(
                clip,
                _localizationService,
                track => _ = _playbackEngine?.RefreshAudioClipsAsync(track.Runtime),
                () => _playbackEngine?.PositionBeats ?? 0.0,
                definition => _playbackEngine?.MeasurePeakDecibels(definition))
            : null;
        AudioEditor.Attach(SelectedAudioClip);
    }

    private void SplitSelectedClip()
    {
        if (Arrangement.SelectedClip is not ClipViewModel clip || _playbackEngine is null)
        {
            StatusText = _localizationService["Status_SplitHint"];
            return;
        }

        double splitBeat = _playbackEngine.PositionBeats;
        if (clip.Track.SplitClip(clip, splitBeat) is ClipViewModel back)
        {
            Arrangement.SelectClip(back);
            StatusText = _localizationService["Status_ClipSplit"];
        }
        else
        {
            StatusText = _localizationService["Status_SplitHint"];
        }
    }

    /// <summary>Zeigt einen Hinweis in der Statuszeile (für Unteransichten).</summary>
    public void ShowStatus(string text) => StatusText = text;

    /// <summary>
    /// Fügt einen Loop als Audio-Clip ein: in die gewählte Audiospur (sonst bzw. mit <paramref name="newTrack"/> in eine
    /// neue), taktgenau an der Abspielposition, dem Projekttempo folgend.
    /// </summary>
    public ClipViewModel? InsertAudioLoop(string name, string filePath, double sourceTempo, double lengthBeats, string generatedIdentifier, bool newTrack)
    {
        TrackViewModel? target = !newTrack && _selectedTrack is { IsAudioTrack: true } selected ? selected : null;
        if (target is null)
        {
            TrackDefinition loopTrack = new()
            {
                Name = name,
                InstrumentKind = InstrumentKind.Audio,
                ColorToken = InstrumentCatalog.AudioTrackInfo.DefaultColorToken,
                VolumeDecibels = -6.0,
                AudioInputChannel = -1,
            };
            target = AddNewTrackDefinition(loopTrack);
            if (target is null)
            {
                return null;
            }
        }

        double beatsPerBar = MeterMap.FromProject(_project).StartBeatsPerBar;
        double startBeat = Math.Floor((_playbackEngine?.PositionBeats ?? 0.0) / beatsPerBar) * beatsPerBar;
        while (target.Clips.Any(clip => clip.StartBeat < startBeat + lengthBeats - 1e-6 && clip.EndBeat > startBeat + 1e-6))
        {
            double blockingEnd = target.Clips.Where(clip => clip.StartBeat < startBeat + lengthBeats - 1e-6 && clip.EndBeat > startBeat + 1e-6).Max(clip => clip.EndBeat);
            startBeat = Math.Ceiling((blockingEnd - 1e-6) / beatsPerBar) * beatsPerBar;
        }

        return AddLoopClip(target, name, filePath, sourceTempo, lengthBeats, generatedIdentifier, startBeat);
    }

    /// <summary>Legt eine neue Audiospur mit einem fertigen Clip an (ein Rückgängig-Schritt).</summary>
    /// <param name="clip">Clip; gehört danach der neuen Spur.</param>
    /// <param name="name">Name der Spur.</param>
    /// <returns>True, wenn die Spur angelegt wurde.</returns>
    internal bool AddAudioTrackWithClip(MidiClipDefinition clip, string name)
        => AddNewTrackDefinition(new TrackDefinition
        {
            Name = name,
            InstrumentKind = InstrumentKind.Audio,
            ColorToken = InstrumentCatalog.AudioTrackInfo.DefaultColorToken,
            VolumeDecibels = -6.0,
            AudioInputChannel = -1,
            Clips = [clip],
        }) is not null;

    /// <summary>
    /// Legt einen Loop als Audio-Clip genau an eine Stelle einer Audiospur (Ablegen aus dem Browser). Liegt dort schon ein
    /// Clip, überlappen sich beide und werden überblendet.
    /// </summary>
    /// <returns>Der neue Clip; null, wenn die Spur keine Audiospur ist.</returns>
    public ClipViewModel? InsertAudioLoopAt(TrackViewModel track, string name, string filePath, double sourceTempo, double lengthBeats, string generatedIdentifier, double startBeat)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (!track.IsAudioTrack || !Tracks.Contains(track))
        {
            return null;
        }

        SelectTrack(track);
        return AddLoopClip(track, name, filePath, sourceTempo, lengthBeats, generatedIdentifier, Math.Max(0.0, startBeat));
    }

    /// <summary>
    /// Fügt die Noten eines Loops als MIDI-Clip ein (in der Tonart des Projekts): auf <paramref name="track"/>, sonst auf
    /// eine neue Spur mit dem Instrument und Klang des Loops. Ohne <paramref name="startBeat"/> taktgenau an der
    /// Abspielposition (hinter Clips, die dort liegen).
    /// </summary>
    /// <returns>Der neue Clip; null, wenn die Spur eine Audiospur ist.</returns>
    public ClipViewModel? InsertMidiLoop(TrackViewModel? track, Loops.GeneratedLoopDefinition loop, string name, double? startBeat)
    {
        ArgumentNullException.ThrowIfNull(loop);
        if (track is not null && (track.IsAudioTrack || !Tracks.Contains(track)))
        {
            return null;
        }

        TrackViewModel? target = track;
        if (target is null)
        {
            InstrumentKindInfo kindInfo = InstrumentCatalog.Info(loop.InstrumentKind);
            TrackDefinition loopTrack = new()
            {
                Name = name,
                InstrumentKind = loop.InstrumentKind,
                PresetIdentifier = string.IsNullOrEmpty(loop.PresetIdentifier) ? kindInfo.DefaultPresetIdentifier : loop.PresetIdentifier,
                ColorToken = kindInfo.DefaultColorToken,
                VolumeDecibels = -6.0,
            };
            target = AddNewTrackDefinition(loopTrack);
            if (target is null)
            {
                return null;
            }
        }

        double lengthBeats = loop.LengthBeats;
        double start;
        if (startBeat is double wanted)
        {
            start = Math.Max(0.0, wanted);
        }
        else
        {
            double beatsPerBar = MeterMap.FromProject(_project).StartBeatsPerBar;
            start = Math.Floor((_playbackEngine?.PositionBeats ?? 0.0) / beatsPerBar) * beatsPerBar;
            while (target.Clips.Any(clip => clip.StartBeat < start + lengthBeats - 1e-6 && clip.EndBeat > start + 1e-6))
            {
                double blockingEnd = target.Clips.Where(clip => clip.StartBeat < start + lengthBeats - 1e-6 && clip.EndBeat > start + 1e-6).Max(clip => clip.EndBeat);
                start = Math.Ceiling((blockingEnd - 1e-6) / beatsPerBar) * beatsPerBar;
            }
        }

        MidiClipDefinition clipDefinition = CreateMidiLoopClip(loop, name, start);
        SelectTrack(target);
        ClipViewModel clip = target.AddClip(clipDefinition, "Edit_AddLoop");
        Arrangement.SelectClip(clip);
        StatusText = _localizationService["Status_LoopAdded"] + " " + name;
        return clip;
    }

    /// <summary>Audio-Clip eines Loops (folgt dem Projekttempo).</summary>
    public static MidiClipDefinition CreateAudioLoopClip(string name, string filePath, double sourceTempo, double lengthBeats, string generatedIdentifier, double startBeat) => new()
    {
        Name = name,
        StartBeat = startBeat,
        LengthBeats = lengthBeats,
        Audio = new AudioClipContent
        {
            Takes = [new AudioTakeDefinition { Name = name, FilePath = filePath }],
            IsWarped = true,
            SourceTempoBeatsPerMinute = sourceTempo,
            GeneratedLoopIdentifier = generatedIdentifier,
        },
    };

    /// <summary>MIDI-Clip eines Loops mit seinen Noten in der Tonart des Projekts.</summary>
    public MidiClipDefinition CreateMidiLoopClip(Loops.GeneratedLoopDefinition loop, string name, double startBeat)
    {
        ArgumentNullException.ThrowIfNull(loop);
        return new MidiClipDefinition
        {
            Name = name,
            StartBeat = startBeat,
            LengthBeats = loop.LengthBeats,
            SwingPercent = loop.SwingPercent,
            Notes = loop.CreateNotes(((_project.KeyRootPitchClass % 12) + 12) % 12, _project.KeyIsMinor),
        };
    }

    private ClipViewModel AddLoopClip(TrackViewModel target, string name, string filePath, double sourceTempo, double lengthBeats, string generatedIdentifier, double startBeat)
    {
        MidiClipDefinition clipDefinition = CreateAudioLoopClip(name, filePath, sourceTempo, lengthBeats, generatedIdentifier, startBeat);
        ClipViewModel clip = target.AddClip(clipDefinition, "Edit_AddLoop");
        Arrangement.SelectClip(clip);
        StatusText = _localizationService["Status_LoopAdded"] + " " + name;
        return clip;
    }

    private void InsertLauncherClipIntoArrangement(TrackViewModel track, MidiClipDefinition clip)
    {
        double beatsPerBar = MeterMap.FromProject(_project).StartBeatsPerBar;
        clip.StartBeat = Math.Floor((_playbackEngine?.PositionBeats ?? 0.0) / beatsPerBar) * beatsPerBar;
        Arrangement.SelectClip(track.AddClip(clip, "Edit_LauncherToArrangement"));
    }

    /// <summary>Fügt eine Audio-Datei in die gewählte Audiospur ein (Tempo aus Dateiname oder Länge, folgt dem Projekttempo).</summary>
    public async Task InsertAudioFileAsync(string filePath)
    {
        Loops.LoopItemViewModel item = Browser.Loops.CreateFileItem(filePath);
        try
        {
            (string path, double sourceTempo, double lengthBeats) = await Browser.Loops.PrepareAsync(item).ConfigureAwait(true);
            InsertAudioLoop(Path.GetFileNameWithoutExtension(path), path, sourceTempo, lengthBeats, string.Empty, newTrack: false);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException)
        {
            StatusText = _localizationService["Status_LoopFailed"] + " " + exception.Message;
        }
    }

    // ===== Engine-Anbindung =====

    /// <summary>Nach dem Erzeugen der Engine (Projekt geladen).</summary>
    private void ConnectAudioEngine(PlaybackEngine playbackEngine)
    {
        playbackEngine.AudioFileResolver = ResolveAudioPath;
        ClipLauncher.Load([.. Tracks]);
        RefreshAudioInputMenus();
        RefreshLaneHints();
        RefreshSelectedAudioClip();
        foreach (TrackViewModel track in Tracks.Where(track => track.IsAudioTrack))
        {
            LoadWaveforms(track);
        }
    }

    /// <summary>Nach dem Start der Audioausgabe: Eingangslatenz übernehmen, Audio-Clips laden.</summary>
    private void OnAudioStarted(PlaybackEngine playbackEngine)
    {
        ApplyRecordingOffset();
        playbackEngine.RefreshCueMix();
        RefreshMidiOutputs();
        OnRecordingAudioStarted();
        RefreshAudioInputMenus();
        Routing?.Refresh();
        RaiseCueChanged();
        OnPropertyChanged(nameof(HeadphoneHintText));
        OnPropertyChanged(nameof(HasHeadphoneHint));
        OnPropertyChanged(nameof(IsSpeakerOutput));
        _ = LoadAudioClipsAsync(playbackEngine);
    }

    private async Task LoadAudioClipsAsync(PlaybackEngine playbackEngine)
    {
        await playbackEngine.LoadAllAudioAsync().ConfigureAwait(true);
        if (playbackEngine.AudioLoadProblems.Count > 0 && ReferenceEquals(playbackEngine, _playbackEngine))
        {
            StatusText = _localizationService["Status_AudioFileMissing"] + " " + playbackEngine.AudioLoadProblems[0];
        }
    }

    private void OnAudioTrackClipsEdited(TrackViewModel track)
    {
        RefreshLaneHints();
        if (_playbackEngine is null || !track.IsAudioTrack && track.Clips.All(clip => !clip.IsAudio))
        {
            return;
        }

        showRenderingWhile(track, _playbackEngine.RefreshAudioClipsAsync(track.Runtime));
        LoadWaveforms(track);
        if (SelectedAudioClip is { } editor && !track.Clips.Contains(editor.Clip))
        {
            RefreshSelectedAudioClip();
        }
        else
        {
            // Gedehnt im Arranger, Rückgängig …: Der Inspector zeigt Faktor und Länge sofort neu.
            SelectedAudioClip?.RefreshStretch();
        }
    }

    private readonly Dictionary<TrackViewModel, int> _renderingVersions = [];

    // Gedehnte Clips zeigen einen dünnen Balken, bis ihre Fassung fertig gerechnet ist (bis dahin spielt die alte).
    private void showRenderingWhile(TrackViewModel track, Task loading)
    {
        List<ClipViewModel> stretchedClips = [.. track.Clips.Where(clip => clip.IsStretched)];
        if (stretchedClips.Count == 0 || loading.IsCompleted)
        {
            return;
        }

        int version = _renderingVersions.GetValueOrDefault(track) + 1;
        _renderingVersions[track] = version;
        foreach (ClipViewModel clip in stretchedClips)
        {
            clip.IsRenderingAudio = true;
        }

        SynchronizationContext? context = SynchronizationContext.Current;
        _ = loading.ContinueWith(_ =>
        {
            void finish()
            {
                if (_renderingVersions.GetValueOrDefault(track) != version)
                {
                    return;
                }

                foreach (ClipViewModel clip in stretchedClips)
                {
                    clip.IsRenderingAudio = false;
                }
            }

            if (context is null)
            {
                finish();
            }
            else
            {
                context.Post(_ => finish(), null);
            }
        }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
    }

    /// <summary>Lädt die Wellenformen der Audio-Clips einer Spur (im Hintergrund, je Datei einmal).</summary>
    private void LoadWaveforms(TrackViewModel track)
    {
        foreach (ClipViewModel clip in track.Clips.Where(clip => clip.IsAudio && clip.WaveformPeaks.Count == 0))
        {
            if (clip.Definition.Audio?.ActiveTake is not { FilePath.Length: > 0 } waveformTake)
            {
                continue;
            }

            string path = waveformTake.PlaybackPath(ResolveAudioPath);
            if (_waveformCache.TryGetValue(path, out (float[] Peaks, double SampleRate, float[] Rms) cached))
            {
                clip.SetWaveform(cached.Peaks, cached.SampleRate, cached.Rms);
            }
            else if (_waveformsLoading.Add(path))
            {
                _ = LoadWaveformAsync(path);
            }
        }
    }

    private async Task LoadWaveformAsync(string path)
    {
        try
        {
            (float[] Peaks, double SampleRate, float[] Rms) result = await Task.Run(() =>
            {
                AudioSource source = AudioSourceCache.Shared.Load(path);
                return (source.CalculatePeaks(ClipViewModel.WaveformFramesPerPeak), source.SampleRate, source.CalculateRms(ClipViewModel.WaveformFramesPerPeak));
            }).ConfigureAwait(true);
            _waveformCache[path] = result;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException)
        {
            _waveformCache[path] = ([], 48_000, []);
        }
        finally
        {
            _waveformsLoading.Remove(path);
        }

        foreach (ClipViewModel clip in Tracks.SelectMany(track => track.Clips))
        {
            if (clip.Definition.Audio?.ActiveTake is { FilePath.Length: > 0 } loadedTake && string.Equals(loadedTake.PlaybackPath(ResolveAudioPath), path, StringComparison.OrdinalIgnoreCase))
            {
                clip.SetWaveform(_waveformCache[path].Peaks, _waveformCache[path].SampleRate, _waveformCache[path].Rms);
            }
        }
    }

    /// <summary>Hinweise auf leeren Audiospuren im Einstieg („Hier nimmst du Strophe 1 auf“).</summary>
    private void RefreshLaneHints()
    {
        bool isBeginner = Complexity.Arrangement.IsBeginner;
        string sectionName = Arrangement.Sections.FirstOrDefault()?.DisplayName ?? _localizationService["Lane_YourSong"];
        foreach (TrackViewModel track in Tracks)
        {
            track.EmptyLaneHint = isBeginner && track.IsAudioTrack && track.Clips.Count == 0
                ? string.Format(_localizationService.CurrentCulture, _localizationService["Lane_RecordHere"], sectionName)
                : string.Empty;
        }
    }

    // ===== Eingänge =====

    /// <summary>Baut die Eingangsauswahl aller Audiospuren neu (Kanäle des Audiogeräts: Mono und Stereopaare).</summary>
    private void RefreshAudioInputMenus()
    {
        IReadOnlyList<string> channelNames = _audioOutputService.InputChannelNames;
        foreach (TrackViewModel track in Tracks.Where(track => track.IsAudioTrack))
        {
            TrackDefinition definition = track.Runtime.Definition;
            bool isInterface = definition.RecordingSource.Kind == RecordingSourceKind.Interface;
            List<MenuEntryViewModel> entries =
            [
                MenuEntryViewModel.Item(_localizationService["Audio_InputNone"], new RelayCommand(() => SetTrackAudioInput(track, -1, false)), isInterface && definition.AudioInputChannel < 0),
            ];
            if (channelNames.Count > 0)
            {
                entries.Add(MenuEntryViewModel.Separator());
            }

            for (int channel = 0; channel < channelNames.Count; channel++)
            {
                int channelIndex = channel;
                entries.Add(MenuEntryViewModel.Item(
                    InputName(channelNames, channelIndex, false),
                    new RelayCommand(() => SetTrackAudioInput(track, channelIndex, false)),
                    isInterface && definition.AudioInputChannel == channelIndex && !definition.IsAudioInputStereo));
            }

            if (channelNames.Count > 1)
            {
                entries.Add(MenuEntryViewModel.Separator());
                for (int channel = 0; channel + 1 < channelNames.Count; channel += 2)
                {
                    int channelIndex = channel;
                    entries.Add(MenuEntryViewModel.Item(
                        InputName(channelNames, channelIndex, true),
                        new RelayCommand(() => SetTrackAudioInput(track, channelIndex, true)),
                        isInterface && definition.AudioInputChannel == channelIndex && definition.IsAudioInputStereo));
                }
            }

            if (!isInterface)
            {
                // Eine weitere Quelle ist gewählt: Sie steht markiert oben, kein Interface-Kanal ist markiert.
                entries.Insert(0, MenuEntryViewModel.Item(RecordingSourceText(track), new RelayCommand(() => OpenRecordingWindow(track)), true));
                entries.Insert(1, MenuEntryViewModel.Separator());
            }

            entries.Add(MenuEntryViewModel.Separator());
            entries.Add(MenuEntryViewModel.Item(_localizationService["Menu_RecordingSource"], new RelayCommand(() => OpenRecordingWindow(track))));
            track.AudioInputMenu = entries;
            track.SoundMenu = entries;
            track.AudioInputText = !isInterface
                ? RecordingSourceText(track)
                : definition.AudioInputChannel < 0
                ? _localizationService["Audio_InputNone"]
                : definition.AudioInputChannel < channelNames.Count
                    ? InputName(channelNames, definition.AudioInputChannel, definition.IsAudioInputStereo)
                    : string.Format(_localizationService.CurrentCulture, _localizationService["Audio_InputUnavailable"], definition.AudioInputChannel + 1);
        }
    }

    private string InputName(IReadOnlyList<string> channelNames, int channel, bool isStereo)
        => isStereo && channel + 1 < channelNames.Count
            ? string.Format(_localizationService.CurrentCulture, _localizationService["Audio_InputStereo"], channelNames[channel], channelNames[channel + 1])
            : string.Format(_localizationService.CurrentCulture, _localizationService["Audio_InputMono"], channelNames[Math.Min(channel, channelNames.Count - 1)]);

    /// <summary>Beschreibung des Audio-Eingangs („Mikrofon · 2 Kanäle · 5 ms“).</summary>
    public string AudioInputDescription => _audioOutputService.InputDescription.Length > 0 ? _audioOutputService.InputDescription : _localizationService["Audio_NoInputAvailable"];

    /// <summary>Übernimmt den Feinabgleich der Aufnahme aus den Einstellungen.</summary>
    public void ApplyRecordingOffset()
    {
        if (_playbackEngine is not null)
        {
            _playbackEngine.InputLatencySeconds = _audioOutputService.InputLatencySeconds + (_settings.RecordingOffsetMilliseconds / 1000.0);
        }
    }

    /// <summary>Kanalnamen der Audio-Eingänge des Geräts.</summary>
    public IReadOnlyList<string> AudioInputChannelNames => _audioOutputService.InputChannelNames;

    /// <summary>Setzt den Eingang einer Audiospur (−1 = keiner) und aktualisiert Menüs und Routing.</summary>
    public void SetTrackAudioInput(TrackViewModel track, int channel, bool isStereo)
    {
        ArgumentNullException.ThrowIfNull(track);
        track.SetAudioInput(channel, isStereo);
        RefreshAudioInputMenus();
        Routing?.Refresh();
    }

    // ===== Aufnahme =====

    /// <summary>Startet die Aufnahme aller aufnahmebereiten Audiospuren. Liefert die Anzahl.</summary>
    private int StartAudioRecordings()
    {
        if (_playbackEngine is null)
        {
            return 0;
        }

        // Aufnahmen gehen ins Arbeitsverzeichnis des Projekts („Audio“), sonst neben die Projektdatei.
        string folder = Projects.ProjectFolders.AudioFolder(_project, _projectFilePath) ?? UnsavedRecordingsFolder;
        foreach (TrackViewModel track in Tracks.Where(track => track.IsAudioTrack && track.IsRecordArmed))
        {
            try
            {
                if (AudioRecordingSession.Start(_playbackEngine, track.Runtime, folder) is AudioRecordingSession session)
                {
                    _audioRecordings.Add(session);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                StatusText = _localizationService["Status_RecordingFailed"] + " " + exception.Message;
            }
        }

        // Quellen, die erst mit der Aufnahme starten (Audio-CD in Echtzeit), jetzt abspielen.
        RecordingSources.StartRealtime(_audioRecordings.Select(session => session.Track.Definition.RecordingSource));
        return _audioRecordings.Count;
    }

    /// <summary>Beendet alle Audio-Aufnahmen und legt die Clips an (ein Rückgängig-Schritt je Spur). Liefert die Anzahl.</summary>
    private int FinishAudioRecordings()
    {
        if (_playbackEngine is null || _audioRecordings.Count == 0)
        {
            return 0;
        }

        RecordingSources.StopRealtime();
        int clipCount = 0;
        long droppedFrames = 0;
        ClipViewModel? lastClip = null;
        foreach (AudioRecordingSession session in _audioRecordings)
        {
            droppedFrames += session.DroppedFrames;
            // Jede Quelle hat ihre eigene Verzögerung (Interface, Gerät, Programm …).
            long latencyFrames = _playbackEngine.RecordingLatencyFramesFor(session.Track);
            MidiClipDefinition? clip = null;
            try
            {
                clip = session.Finish(latencyFrames, _localizationService["Clip_AudioRecordingName"], _localizationService["Clip_TakeName"]);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                StatusText = _localizationService["Status_RecordingFailed"] + " " + exception.Message;
            }

            session.Dispose();
            if (clip is not null && Tracks.FirstOrDefault(track => ReferenceEquals(track.Runtime, session.Track)) is TrackViewModel track)
            {
                lastClip = track.AddClip(clip, "Edit_RecordAudio");
                clipCount++;
            }
        }

        _audioRecordings.Clear();
        if (lastClip is not null)
        {
            Arrangement.SelectClip(lastClip);
        }

        if (droppedFrames > 0)
        {
            StatusText = _localizationService["Status_RecordingDropouts"];
        }

        return clipCount;
    }

    private void CancelAudioRecordings()
    {
        RecordingSources.StopRealtime();
        foreach (AudioRecordingSession session in _audioRecordings)
        {
            session.Dispose();
        }

        _audioRecordings.Clear();
    }
}
