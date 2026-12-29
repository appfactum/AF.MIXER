using System.Globalization;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Projects;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>
/// Projekt-Einstellungen: Assistent bei „Neu“, später änderbar (Name, Arbeitsverzeichnis, Tempo, Taktart, Tonart);
/// Tempo, Taktart und Tonart auch direkt in der Kopfzeile.
/// </summary>
public sealed partial class MainViewModel
{
    private static readonly double[] TempoPresets = [70, 80, 90, 100, 110, 120, 128, 140, 160, 174];

    private IRelayCommand? _openProjectSettingsCommand;
    private bool _isMovingWorkFolder;

    /// <summary>Projekt-Einstellungen bzw. Assistent für ein neues Projekt.</summary>
    public ProjectSettingsViewModel ProjectSettings { get; private set; } = null!;

    /// <summary>Öffnet die Einstellungen des offenen Projekts.</summary>
    public IRelayCommand OpenProjectSettingsCommand => _openProjectSettingsCommand ??= new RelayCommand(() => ProjectSettings.OpenForCurrentProject(_project));

    /// <summary>
    /// Arbeitsordner (Einstellung; leer = Dokumente\AF.MIXER): neue Projekte bekommen hier einen eigenen Unterordner,
    /// eigene Presets liegen in „Presets“.
    /// </summary>
    public string ProjectsFolder => _settings.ProjectsFolder.Length > 0 ? _settings.ProjectsFolder : ProjectFolders.DefaultProjectsRoot;

    /// <summary>Der Arbeitsordner wird gerade umgezogen.</summary>
    public bool IsMovingWorkFolder
    {
        get => _isMovingWorkFolder;
        private set => SetProperty(ref _isMovingWorkFolder, value);
    }

    /// <summary>Ordner der eigenen FM-Presets in einem Arbeitsordner.</summary>
    public static string FmPresetFolderFor(string workFolder) => Path.Combine(workFolder, "Presets", "FM");

    /// <summary>Ordner der eigenen AF-Mono-Klänge im Arbeitsordner.</summary>
    public static string MonoPresetFolderFor(string workFolder) => Path.Combine(workFolder, "Presets", "Analog");

    /// <summary>Ordner der eigenen Klänge der AF Organ im Arbeitsordner.</summary>
    public static string OrganPresetFolderFor(string workFolder) => Path.Combine(workFolder, "Presets", "Orgel");

    /// <summary>Ordner der eigenen Klänge der AF Keys im Arbeitsordner.</summary>
    public static string KeysPresetFolderFor(string workFolder) => Path.Combine(workFolder, "Presets", "Keys");

    /// <summary>Ordner der eigenen Klänge von AF Wave im Arbeitsordner.</summary>
    public static string WavePresetFolderFor(string workFolder) => Path.Combine(workFolder, "Presets", "Wavetable");

    /// <summary>Ordner der eigenen Klänge von AF Poly im Arbeitsordner.</summary>
    public static string PolyPresetFolderFor(string workFolder) => Path.Combine(workFolder, "Presets", "Poly");

    /// <summary>Ordner der eigenen Patches von AF.Rack in einem Arbeitsordner.</summary>
    public static string RackPresetFolderFor(string workFolder) => Path.Combine(workFolder, "Presets", "Rack");

    /// <summary>Ordner der eigenen Klänge von AF Schwarm in einem Arbeitsordner.</summary>
    public static string SwarmPresetFolderFor(string workFolder) => Path.Combine(workFolder, "Presets", "Schwarm");

    /// <summary>Ordner der eigenen Klänge von AF Materia in einem Arbeitsordner.</summary>
    public static string MateriaPresetFolderFor(string workFolder) => Path.Combine(workFolder, "Presets", "Materia");

    /// <summary>Ordner der eigenen Klänge von AF Vector in einem Arbeitsordner.</summary>
    public static string VectorPresetFolderFor(string workFolder) => Path.Combine(workFolder, "Presets", "Vector");

    /// <summary>Ordner der eigenen Klänge von AF Nebula in einem Arbeitsordner.</summary>
    public static string NebulaPresetFolderFor(string workFolder) => Path.Combine(workFolder, "Presets", "Nebula");

    /// <summary>Ordner der eigenen Klänge von AF Prisma in einem Arbeitsordner.</summary>
    public static string PrismaPresetFolderFor(string workFolder) => Path.Combine(workFolder, "Presets", "Prisma");

    /// <summary>Ordner der eigenen Klänge von AF Saw in einem Arbeitsordner.</summary>
    public static string SawPresetFolderFor(string workFolder) => Path.Combine(workFolder, "Presets", "Saw");

    /// <summary>Ordner der eigenen Kits von AF Pads in einem Arbeitsordner.</summary>
    public static string PadsPresetFolderFor(string workFolder) => Path.Combine(workFolder, "Presets", "Pads");

    /// <summary>Ordner der eigenen Klänge des AF Sampler in einem Arbeitsordner.</summary>
    public static string SamplerPresetFolderFor(string workFolder) => Path.Combine(workFolder, "Presets", "Sampler");

    /// <summary>
    /// Wechselt den Arbeitsordner. Liegt im bisherigen Ordner etwas, wird nach Bestätigung alles in den neuen Ordner
    /// verschoben und die Pfade in den Projekten (auch im offenen) werden angepasst. False bei Abbruch oder Fehler.
    /// </summary>
    public async Task<bool> ChangeWorkFolderAsync(string? newFolder)
    {
        string trimmed = (newFolder ?? string.Empty).Trim();
        string target = trimmed.Length == 0 ? ProjectFolders.DefaultProjectsRoot : trimmed;
        if (_isMovingWorkFolder)
        {
            return false;
        }

        if (!Path.IsPathFullyQualified(target))
        {
            StatusText = _localizationService["WorkFolder_Invalid"];
            return false;
        }

        string current = ProjectsFolder;
        if (!WorkFolderMover.IsSameFolder(current, target))
        {
            if (WorkFolderMover.IsNested(current, target))
            {
                StatusText = _localizationService["WorkFolder_Nested"];
                return false;
            }

            if (WorkFolderMover.HasContent(current) && !await MoveWorkFolderContentAsync(current, target).ConfigureAwait(true))
            {
                return false;
            }
        }

        _settings.ProjectsFolder = WorkFolderMover.IsSameFolder(target, ProjectFolders.DefaultProjectsRoot) ? string.Empty : WorkFolderMover.Normalize(target);
        SaveSettings();
        ApplyWorkFolderToLibraries();
        OnPropertyChanged(nameof(ProjectsFolder));
        OnPropertyChanged(nameof(WorkingDirectoryText));
        return true;
    }

    private async Task<bool> MoveWorkFolderContentAsync(string current, string target)
    {
        if (_isRecording)
        {
            StatusText = _localizationService["WorkFolder_NotWhileRecording"];
            return false;
        }

        CultureInfo culture = _localizationService.CurrentCulture;
        if (!_dialogService.Confirm(_localizationService["WorkFolder_MoveTitle"], string.Format(culture, _localizationService["WorkFolder_MoveMessage"], current, target)))
        {
            return false;
        }

        if (IsPlaying)
        {
            Stop();
        }

        IsMovingWorkFolder = true;
        StatusText = _localizationService["WorkFolder_Moving"];
        WorkFolderMoveResult result;
        try
        {
            result = await Task.Run(() => WorkFolderMover.Move(current, target)).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            StatusText = _localizationService["WorkFolder_MoveFailed"] + " " + exception.Message;
            return false;
        }
        finally
        {
            IsMovingWorkFolder = false;
        }

        // Offenes Projekt und Einstellungen zeigen ab jetzt in den neuen Ordner.
        WorkFolderMover.RemapProject(_project, current, target);
        if (_projectFilePath is not null)
        {
            _projectFilePath = WorkFolderMover.Remap(_projectFilePath, current, target);
            OnPropertyChanged(nameof(ProjectFilePath));
        }

        for (int index = 0; index < _settings.SoundFolders.Count; index++)
        {
            _settings.SoundFolders[index] = WorkFolderMover.Remap(_settings.SoundFolders[index], current, target);
        }

        for (int index = 0; index < _settings.LoopFolders.Count; index++)
        {
            _settings.LoopFolders[index] = WorkFolderMover.Remap(_settings.LoopFolders[index], current, target);
        }

        StatusText = result.FailedPaths.Count == 0
            ? string.Format(culture, _localizationService["WorkFolder_Moved"], target)
            : string.Format(culture, _localizationService["WorkFolder_MovedWithErrors"], result.FailedPaths.Count, current);
        return true;
    }

    private void ApplyWorkFolderToLibraries()
    {
        string presetFolder = FmPresetFolderFor(ProjectsFolder);
        if (!string.Equals(FmPresetLibrary.FolderPath, presetFolder, StringComparison.OrdinalIgnoreCase))
        {
            FmPresetLibrary.FolderPath = presetFolder;
        }

        string monoFolder = MonoPresetFolderFor(ProjectsFolder);
        if (!string.Equals(MonoPresetLibrary.FolderPath, monoFolder, StringComparison.OrdinalIgnoreCase))
        {
            MonoPresetLibrary.FolderPath = monoFolder;
        }

        string organFolder = OrganPresetFolderFor(ProjectsFolder);
        if (!string.Equals(OrganPresetLibrary.FolderPath, organFolder, StringComparison.OrdinalIgnoreCase))
        {
            OrganPresetLibrary.FolderPath = organFolder;
        }

        string keysFolder = KeysPresetFolderFor(ProjectsFolder);
        if (!string.Equals(KeysPresetLibrary.FolderPath, keysFolder, StringComparison.OrdinalIgnoreCase))
        {
            KeysPresetLibrary.FolderPath = keysFolder;
        }

        string waveFolder = WavePresetFolderFor(ProjectsFolder);
        if (!string.Equals(WavePresetLibrary.FolderPath, waveFolder, StringComparison.OrdinalIgnoreCase))
        {
            WavePresetLibrary.FolderPath = waveFolder;
        }

        string polyFolder = PolyPresetFolderFor(ProjectsFolder);
        if (!string.Equals(PolyPresetLibrary.FolderPath, polyFolder, StringComparison.OrdinalIgnoreCase))
        {
            PolyPresetLibrary.FolderPath = polyFolder;
        }

        string sawFolder = SawPresetFolderFor(ProjectsFolder);
        if (!string.Equals(SawPresetLibrary.FolderPath, sawFolder, StringComparison.OrdinalIgnoreCase))
        {
            SawPresetLibrary.FolderPath = sawFolder;
        }

        string rackFolder = RackPresetFolderFor(ProjectsFolder);
        if (!string.Equals(RackPresetLibrary.FolderPath, rackFolder, StringComparison.OrdinalIgnoreCase))
        {
            RackPresetLibrary.FolderPath = rackFolder;
        }

        string swarmFolder = SwarmPresetFolderFor(ProjectsFolder);
        if (!string.Equals(SwarmPresetLibrary.FolderPath, swarmFolder, StringComparison.OrdinalIgnoreCase))
        {
            SwarmPresetLibrary.FolderPath = swarmFolder;
        }

        string materiaFolder = MateriaPresetFolderFor(ProjectsFolder);
        if (!string.Equals(MateriaPresetLibrary.FolderPath, materiaFolder, StringComparison.OrdinalIgnoreCase))
        {
            MateriaPresetLibrary.FolderPath = materiaFolder;
        }

        string vectorFolder = VectorPresetFolderFor(ProjectsFolder);
        if (!string.Equals(VectorPresetLibrary.FolderPath, vectorFolder, StringComparison.OrdinalIgnoreCase))
        {
            VectorPresetLibrary.FolderPath = vectorFolder;
        }

        string nebulaFolder = NebulaPresetFolderFor(ProjectsFolder);
        if (!string.Equals(NebulaPresetLibrary.FolderPath, nebulaFolder, StringComparison.OrdinalIgnoreCase))
        {
            NebulaPresetLibrary.FolderPath = nebulaFolder;
        }

        string prismaFolder = PrismaPresetFolderFor(ProjectsFolder);
        if (!string.Equals(PrismaPresetLibrary.FolderPath, prismaFolder, StringComparison.OrdinalIgnoreCase))
        {
            PrismaPresetLibrary.FolderPath = prismaFolder;
        }

        string padsFolder = PadsPresetFolderFor(ProjectsFolder);
        if (!string.Equals(PadsPresetLibrary.FolderPath, padsFolder, StringComparison.OrdinalIgnoreCase))
        {
            PadsPresetLibrary.FolderPath = padsFolder;
        }

        string samplerFolder = SamplerPresetFolderFor(ProjectsFolder);
        if (!string.Equals(SamplerPresetLibrary.FolderPath, samplerFolder, StringComparison.OrdinalIgnoreCase))
        {
            SamplerPresetLibrary.FolderPath = samplerFolder;
        }
    }

    /// <summary>Projektdatei (null, solange nie gespeichert).</summary>
    public string? ProjectFilePath => _projectFilePath;

    /// <summary>Arbeitsverzeichnis des Projekts (Anzeige; leer = keins).</summary>
    public string WorkingDirectoryText => _project.WorkingDirectory;

    /// <summary>Menü der Tonart in der Kopfzeile: Grundton in Dur oder Moll.</summary>
    public IReadOnlyList<MenuEntryViewModel> KeyMenu
    {
        get
        {
            CultureInfo culture = _localizationService.CurrentCulture;
            IReadOnlyList<MenuEntryViewModel> KeysFor(bool isMinor) => [.. Enumerable.Range(0, 12).Select(root => MenuEntryViewModel.Item(
                KeyNameFormatter.Format(root, isMinor, culture),
                new RelayCommand(() => ChangeKey(root, isMinor)),
                _project.KeyRootPitchClass == root && _project.KeyIsMinor == isMinor))];
            return
            [
                MenuEntryViewModel.Submenu(_localizationService["ProjectSettings_Major"], KeysFor(isMinor: false)),
                MenuEntryViewModel.Submenu(_localizationService["ProjectSettings_Minor"], KeysFor(isMinor: true)),
                MenuEntryViewModel.Separator(),
                MenuEntryViewModel.Item(_localizationService["Menu_ProjectSettings"], OpenProjectSettingsCommand),
            ];
        }
    }

    /// <summary>Menü der Taktart in der Kopfzeile.</summary>
    public IReadOnlyList<MenuEntryViewModel> TimeSignatureMenu
    {
        get
        {
            MeterSegment current = TempoTrack.MeterMap.SegmentAtBeat(_playbackEngine?.PositionBeats ?? 0.0);
            return
            [
                .. ProjectSettings.TimeSignatureChoices.Select(choice => MenuEntryViewModel.Item(
                    choice.Title,
                    new RelayCommand(() => ChangeTimeSignature(choice.Value / 100, choice.Value % 100)),
                    (current.Numerator * 100) + current.Denominator == choice.Value)),
                MenuEntryViewModel.Separator(),
                MenuEntryViewModel.Item(_localizationService["Tempo_ShowTrack"], TempoTrack.ToggleVisibilityCommand, TempoTrack.IsVisible),
                MenuEntryViewModel.Item(_localizationService["Menu_ProjectSettings"], OpenProjectSettingsCommand),
            ];
        }
    }

    /// <summary>Menü des Tempos in der Kopfzeile: übliche Werte, eigener Wert in den Projekt-Einstellungen.</summary>
    public IReadOnlyList<MenuEntryViewModel> TempoMenu =>
    [
        .. TempoPresets.Select(tempo => MenuEntryViewModel.Item(
            tempo.ToString("0", _localizationService.CurrentCulture) + " BPM",
            new RelayCommand(() => ChangeTempo(tempo)),
            Math.Abs(CurrentTempo - tempo) < 0.01)),
        MenuEntryViewModel.Separator(),
        MenuEntryViewModel.Item(_localizationService["Tempo_AddChangeAtPlayhead"], new RelayCommand(() => TempoTrack.AddPoint(_playbackEngine?.PositionBeats ?? 0.0))),
        MenuEntryViewModel.Item(_localizationService["Tempo_ShowTrack"], TempoTrack.ToggleVisibilityCommand, TempoTrack.IsVisible),
        MenuEntryViewModel.Separator(),
        MenuEntryViewModel.Item(_localizationService["ProjectSettings_OtherTempo"], OpenProjectSettingsCommand),
    ];

    /// <summary>Tempo ändern (Kopfzeile, Mausrad, Projekt-Einstellungen); rückgängig zu machen.</summary>
    public void ChangeTempo(double tempo)
    {
        double clamped = Math.Clamp(Math.Round(tempo, 2), ProjectSettingsViewModel.MinimumTempo, ProjectSettingsViewModel.MaximumTempo);
        if (_project.TempoChanges.Count > 0)
        {
            // Mit Tempospur: das Tempo, das an der Wiedergabeposition gilt.
            TempoTrack.SetTempoAt(_playbackEngine?.PositionBeats ?? 0.0, clamped);
            return;
        }

        if (Math.Abs(clamped - _project.TempoBeatsPerMinute) < 0.001)
        {
            return;
        }

        ProjectValues before = ProjectValues.From(_project);
        ApplyProjectValues(before with { Tempo = clamped });
        UndoHistory.Record(new ProjectValuesEdit(this, before, ProjectValues.From(_project), "Edit_ChangeTempo"));
    }

    /// <summary>Tonart ändern; rückgängig zu machen.</summary>
    public void ChangeKey(int rootPitchClass, bool isMinor)
    {
        if (_project.KeyRootPitchClass == rootPitchClass && _project.KeyIsMinor == isMinor)
        {
            return;
        }

        ProjectValues before = ProjectValues.From(_project);
        ApplyProjectValues(before with { KeyRoot = rootPitchClass, IsMinor = isMinor });
        UndoHistory.Record(new ProjectValuesEdit(this, before, ProjectValues.From(_project), "Edit_ChangeKey"));
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_KeyChanged"], KeyText);
    }

    /// <summary>Taktart ändern (baut das Projekt neu auf: Metronom, Raster).</summary>
    public void ChangeTimeSignature(int numerator, int denominator)
    {
        // Gilt für den Taktartabschnitt an der Wiedergabeposition (ohne Wechsel: die Anfangstaktart); rückgängig zu machen.
        MeterSegment current = TempoTrack.MeterMap.SegmentAtBeat(_playbackEngine?.PositionBeats ?? 0.0);
        if (current.Numerator == numerator && current.Denominator == denominator)
        {
            return;
        }

        TempoTrack.SetTimeSignature(current.StartBar, numerator, denominator);
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_TimeSignatureChanged"], TimeSignatureText);
    }

    /// <summary>Neues Projekt aus dem Assistenten.</summary>
    internal void CreateProjectFromSettings(ProjectSettingsViewModel settings)
    {
        ProjectDocument project = ProjectTemplates.Create(settings.Purpose, settings.Name.Trim(), _localizationService.CurrentCulture);
        settings.ApplyTo(project);
        LoadProject(project, projectFilePath: null);
        try
        {
            Directory.CreateDirectory(project.WorkingDirectory);
            Directory.CreateDirectory(Path.Combine(project.WorkingDirectory, ProjectFolders.AudioFolderName));
            StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_ProjectCreated"], project.Name, project.WorkingDirectory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            StatusText = _localizationService["Status_SaveFailed"] + " " + exception.Message;
        }

        // Gleich anlegen, damit Aufnahmen und Autosave einen Ort haben.
        markEdited();
        _ = SaveProjectAsync(alwaysAskForPath: false);
    }

    /// <summary>Übernimmt geänderte Projekt-Einstellungen.</summary>
    internal void ApplyProjectSettings(ProjectSettingsViewModel settings)
    {
        ProjectValues before = ProjectValues.From(_project);
        bool isSignatureChanged = settings.TimeSignature != (_project.TimeSignatureNumerator * 100) + _project.TimeSignatureDenominator;
        bool isLocationChanged = !string.Equals(settings.Name.Trim(), _project.Name, StringComparison.Ordinal)
                                 || !string.Equals(settings.WorkingDirectory, _project.WorkingDirectory, StringComparison.OrdinalIgnoreCase);
        _project.Name = settings.Name.Trim();
        _project.WorkingDirectory = settings.WorkingDirectory;
        OnPropertyChanged(nameof(ProjectName));
        OnPropertyChanged(nameof(WorkingDirectoryText));
        if (isSignatureChanged)
        {
            ChangeTimeSignature(settings.TimeSignature / 100, settings.TimeSignature % 100);
        }

        ProjectValues after = ProjectValues.From(_project) with { Tempo = settings.Tempo ?? _project.TempoBeatsPerMinute, KeyRoot = settings.KeyRoot, IsMinor = settings.IsMinor };
        if (after != ProjectValues.From(_project))
        {
            ApplyProjectValues(after);
            if (!isSignatureChanged)
            {
                UndoHistory.Record(new ProjectValuesEdit(this, before with { Numerator = after.Numerator, Denominator = after.Denominator }, after, "Edit_ProjectSettings"));
            }
        }

        MarkProjectChanged();

        // Neuer Ort: gleich dort speichern (Projektdatei, Audio wird eingesammelt).
        if (isLocationChanged && _project.WorkingDirectory.Length > 0)
        {
            _ = SaveProjectAsync(alwaysAskForPath: false);
        }
    }

    // Tempo und Tonart live setzen (ohne Neuaufbau): Position bleibt auf demselben Schlag, Audio wird neu gedehnt.
    private void ApplyProjectValues(ProjectValues values)
    {
        bool isTempoChanged = Math.Abs(values.Tempo - _project.TempoBeatsPerMinute) > 0.0001;
        double positionBeats = _playbackEngine?.PositionBeats ?? 0.0;
        _project.TempoBeatsPerMinute = values.Tempo;
        _project.KeyRootPitchClass = values.KeyRoot;
        _project.KeyIsMinor = values.IsMinor;
        if (isTempoChanged)
        {
            TempoTrack.Reload();
        }

        if (isTempoChanged && _playbackEngine is not null)
        {
            _playbackEngine.RefreshTempoMap();
            foreach (TrackViewModel track in Tracks.Where(track => track.IsAudioTrack))
            {
                _ = _playbackEngine.RefreshAudioClipsAsync(track.Runtime);
            }

            _playbackEngine.RefreshAutomation();
            _playbackEngine.RefreshSongEnd();
        }

        PianoRoll.RefreshProjectKey(_project);
        RefreshSamplerProjectKeys();
        Browser.Loops.RefreshProject();
        _playbackEngine?.RefreshMidiEffects();

        // Mitsingende Vocoder rasten auf der neuen Tonart ein.
        _playbackEngine?.RefreshVoices();
        foreach (DeviceTargetViewModel target in _devices?.Targets ?? [])
        {
            target.MidiEffects?.Refresh();
        }

        RefreshTempoAndMeterTexts(positionBeats, force: true);
        OnPropertyChanged(nameof(TempoText));
        OnPropertyChanged(nameof(KeyText));
        SyncVirtualKeyboard();
        OnPropertyChanged(nameof(KeyMenu));
        OnPropertyChanged(nameof(TempoMenu));
        RefreshTimeAndPerformance(positionBeats);
        MarkProjectChanged();
    }

    private void InitializeProjectSettings() => ProjectSettings = new ProjectSettingsViewModel(this, _localizationService, _fileDialogService);

    /// <summary>Tempo, Taktart und Tonart (für Rückgängig).</summary>
    private sealed record ProjectValues(double Tempo, int Numerator, int Denominator, int KeyRoot, bool IsMinor)
    {
        public static ProjectValues From(ProjectDocument project)
            => new(project.TempoBeatsPerMinute, project.TimeSignatureNumerator, project.TimeSignatureDenominator, project.KeyRootPitchClass, project.KeyIsMinor);
    }

    private sealed class ProjectValuesEdit(MainViewModel main, ProjectValues before, ProjectValues after, string descriptionKey) : IUndoableEdit
    {
        public string DescriptionKey => descriptionKey;

        public void Undo() => main.ApplyProjectValues(before);

        public void Redo() => main.ApplyProjectValues(after);
    }
}
