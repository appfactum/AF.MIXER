using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Engine.Stems;
using AF.Mixer.ViewModels.Stems;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Art Chops: Song, Tempo und Tonart, Stems und ihre Trennung.</summary>
public sealed partial class SamplerEditorViewModel
{
    private StemJobViewModel? _stemJob;
    private bool _isSubscribedToStems;

    /// <summary>Es ist ein Song geladen.</summary>
    public bool HasSong => _sound.Song.FilePath.Length > 0;

    /// <summary>Dateiname des Songs.</summary>
    public string SongFileText => !HasSong ? Text("Sampler_NoSong")
        : SamplerFactorySounds.SoundOf(_sound.Song.FilePath) is { } factory ? factory.Name.ForCulture(Culture)
        : Path.GetFileName(_sound.Song.FilePath);

    /// <summary>Name des Songs ohne Endung (Werks-Song: sein Name).</summary>
    internal string SongName => SamplerFactorySounds.SoundOf(_sound.Song.FilePath) is { } factory ? factory.Name.ForCulture(Culture)
        : Path.GetFileNameWithoutExtension(_sound.Song.FilePath);

    /// <summary>„92 BPM · a-Moll · 3:41“.</summary>
    public string SongInfoText
    {
        get
        {
            if (!HasSong)
            {
                return string.Empty;
            }

            List<string> parts = [];
            if (_sound.Song.TempoBeatsPerMinute > 0)
            {
                parts.Add(string.Format(Culture, "{0:0.#} BPM", _sound.Song.TempoBeatsPerMinute));
            }

            if (_sound.Song.KeyRootPitchClass >= 0)
            {
                parts.Add(KeyNameFormatter.Format(_sound.Song.KeyRootPitchClass, _sound.Song.IsMinor, Culture));
            }

            if (SamplerZoneBuilder.LoadFile(_sound.Song.FilePath) is { SampleRate: > 0 } data)
            {
                TimeSpan length = TimeSpan.FromSeconds(Math.Round(data.Samples.Length / (double)data.SampleRate));
                parts.Add(length.ToString(length.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss", CultureInfo.InvariantCulture));
            }

            parts.Add(Count(_sound.Chops.Count, "Sampler_ChopOne", "Sampler_ChopMany"));
            return string.Join(" · ", parts);
        }
    }

    /// <summary>„+2 Halbtöne in die Projekttonart (C-Dur)“; leer, wenn kein Schritt nötig ist.</summary>
    public string ProjectKeyText
    {
        get
        {
            if (!HasSong || !_sound.Song.FollowsProjectKey || _sound.Song.KeyRootPitchClass < 0 || _services is null)
            {
                return string.Empty;
            }

            (int root, bool isMinor) = _services.ProjectKey();
            int shift = _sound.Song.ProjectKeyShiftSemitones;
            string key = KeyNameFormatter.Format(root, isMinor, Culture);
            return shift == 0
                ? string.Format(Culture, Text("Sampler_ProjectKeyMatches"), key)
                : string.Format(Culture, Text("Sampler_ProjectKeyShift"), shift, key);
        }
    }

    /// <summary>Chops folgen der Projekttonart (kleinster Schritt).</summary>
    public bool FollowsProjectKey
    {
        get => _sound.Song.FollowsProjectKey;
        set => ChangeSound("song.followkey", sound =>
        {
            sound.Song.FollowsProjectKey = value;
            ApplyProjectKey(sound);
        });
    }

    /// <summary>Chops folgen dem Projekttempo.</summary>
    public bool FollowsProjectTempo
    {
        get => _sound.Song.FollowsProjectTempo;
        set => ChangeSound("song.followtempo", sound => sound.Song.FollowsProjectTempo = value);
    }

    /// <summary>Die vier Stems des Songs (Gesang, Melodie, Bass, Drums) zum Ein- und Ausschalten.</summary>
    public IReadOnlyList<SamplerStemToggleViewModel> SongStems { get; private set; } = [];

    /// <summary>Die Stems des Songs liegen fertig vor.</summary>
    public bool HasStems => _sound.Song.StemsFolder.Length > 0 && StemFiles.HasFinalStems(_sound.Song.StemsFolder);

    /// <summary>Laufende (oder zuletzt beendete) Trennung dieses Songs.</summary>
    public StemJobViewModel? StemJob => _stemJob;

    /// <summary>Die Trennung läuft.</summary>
    public bool IsSeparating => _stemJob is { IsRunning: true };

    /// <summary>„Stems fertig · HTDemucs v4“, „Noch nicht getrennt“, „Trennung unterbrochen“.</summary>
    public string StemsStatusText
    {
        get
        {
            if (!HasSong)
            {
                return string.Empty;
            }

            if (_stemJob is { } job && (job.IsRunning || job.HasFailed))
            {
                return job.HasFailed ? string.Format(Culture, Text("Sampler_StemsFailed"), job.ErrorText) : job.StatusText;
            }

            if (HasStems)
            {
                string device = _stemJob is { IsDone: true } done ? StemJobViewModel.DeviceText(_localizationService, done.DeviceName) : string.Empty;
                return device.Length > 0 ? Text("Stems_JobDone") + " · " + device : Text("Stems_JobDone");
            }

            return _sound.Song.StemsFolder.Length > 0 && File.Exists(Path.Combine(_sound.Song.StemsFolder, SamplerStems.ProgressFileName))
                ? Text("Sampler_StemsInterrupted")
                : Text("Sampler_StemsNotSeparated");
        }
    }

    /// <summary>Stems trennen lässt sich starten.</summary>
    public bool CanSeparateStems => HasSong && !HasStems && !IsSeparating && _services?.Stems is not null;

    /// <summary>Song laden (Dateidialog).</summary>
    public IRelayCommand LoadSongCommand { get; private set; } = null!;

    /// <summary>Tempo und Tonart neu erkennen.</summary>
    public IRelayCommand AnalyzeSongCommand { get; private set; } = null!;

    /// <summary>Stems trennen (lädt beim ersten Mal das Modell).</summary>
    public IRelayCommand SeparateStemsCommand { get; private set; } = null!;

    private string SongSummary => HasSong
        ? Text("Sampler_SongSummary") + (SongInfoText.Length > 0 ? " · " + SongInfoText : string.Empty)
        : Text("Sampler_NoSong");

    /// <summary>
    /// Lädt einen Song für die Art Chops: Tempo, Eins und Tonart erkennen, die besten 16 Stellen als Chops legen, die
    /// Projekttonart berechnen und vorhandene Stems übernehmen.
    /// </summary>
    public Task LoadSongAsync(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return RunBusyAsync(Text("Sampler_AnalyzingSong"), async () =>
        {
            (SampleData? data, SamplerSongAnalysisResult? analysis) = await Task.Run(() =>
            {
                SampleData? song = SamplerZoneBuilder.LoadFile(path);
                return (song, song is null ? null : SamplerSongAnalysis.Analyze(song));
            }).ConfigureAwait(true);
            if (data is null || analysis is null)
            {
                ReportStatus(string.Format(Culture, Text("Sampler_SongUnreadable"), Path.GetFileName(path)));
                return;
            }

            string stemsFolder = FindExistingStems(path);
            ChangeSoundStep("song", sound =>
            {
                sound.Mode = SamplerMode.Chops;
                sound.Song = new SamplerSongSettings { FilePath = path, StemsFolder = stemsFolder };
                SamplerSongAnalysis.ApplyTo(sound.Song, analysis);
                ApplyProjectKey(sound);
                SamplerSongAnalysis.FindChops(sound, data, ChopFindMode.Best, 16);
            });
            ReportStatus(string.Format(Culture, Text("Sampler_SongLoaded"), Path.GetFileName(path), SongInfoText));
        });
    }

    /// <summary>
    /// Trennt den Song in Stems: Ordner nach Einstellung (Projektordner, neben dem Song, Zwischenspeicher), beim ersten
    /// Mal das Modell laden, dann im Helfer-Prozess rechnen. Fertige Abschnitte sind schon während der Trennung spielbar.
    /// </summary>
    public void SeparateStems()
    {
        if (!HasSong || _services?.Stems is not { } stems)
        {
            return;
        }

        string songPath = _sound.Song.FilePath;
        if (SamplerZoneBuilder.IsFactoryPath(songPath))
        {
            // Werks-Song: die Trennung braucht eine Datei; die Chops bleiben, wo sie sind.
            if (SamplerFactorySounds.ExportSong(songPath, _services.ProjectFolder()) is not { } exported)
            {
                ReportStatus(Text("Sampler_FactorySongExportFailed"));
                return;
            }

            songPath = exported;
            ChangeSoundStep("song.file", sound => sound.Song.FilePath = exported);
        }

        string folder = StemFiles.FolderFor(songPath, stems.Settings.Location, _services.ProjectFolder());
        if (StemFiles.HasFinalStems(folder))
        {
            ChangeSoundStep("stems", sound => sound.Song.StemsFolder = folder);
            return;
        }

        if (!stems.EnsureModel())
        {
            return;
        }

        SubscribeToStems();
        double rate = SamplerZoneBuilder.LoadFile(songPath)?.SampleRate ?? 0;
        _stemJob = stems.Start(songPath, folder, rate);
        ChangeSoundStep("stems", sound => sound.Song.StemsFolder = folder);
        RefreshSong();
    }

    /// <summary>Schaltet einen Stem für den ganzen Song ein oder aus.</summary>
    internal void SetSongStem(SamplerStem stem, bool isOn) => ChangeSound("song.stem" + (int)stem, sound =>
    {
        int bit = SamplerStems.Bit(stem);
        sound.Song.StemMask = isOn ? sound.Song.StemMask | bit : sound.Song.StemMask & ~bit;
    });

    /// <summary>Spielt einen Stem allein (alle anderen aus) bzw. wieder alle (Umschalt+Klick).</summary>
    internal void SoloSongStem(SamplerStem stem) => ChangeSound("song.solo", sound =>
    {
        int bit = SamplerStems.Bit(stem);
        sound.Song.StemMask = sound.Song.StemMask == bit ? SamplerStems.AllStems : bit;
    });

    private void InitializeSong()
    {
        SongStems =
        [
            new SamplerStemToggleViewModel(this, SamplerStem.Vocals, "Sampler_StemVocals", StemColorKey(SamplerStem.Vocals)),
            new SamplerStemToggleViewModel(this, SamplerStem.Melody, "Sampler_StemMelody", StemColorKey(SamplerStem.Melody)),
            new SamplerStemToggleViewModel(this, SamplerStem.Bass, "Sampler_StemBass", StemColorKey(SamplerStem.Bass)),
            new SamplerStemToggleViewModel(this, SamplerStem.Drums, "Sampler_StemDrums", StemColorKey(SamplerStem.Drums)),
        ];
        LoadSongCommand = new RelayCommand(ChooseSong);
        AnalyzeSongCommand = new RelayCommand(() => _ = LoadSongAsync(_sound.Song.FilePath), () => HasSong);
        SeparateStemsCommand = new RelayCommand(SeparateStems, () => CanSeparateStems);
        if (_services?.Stems is { } stems && _sound.Song.StemsFolder.Length > 0 && stems.FindJob(_sound.Song.StemsFolder) is { } job)
        {
            _stemJob = job;
            SubscribeToStems();
        }
    }

    private void ChooseSong()
    {
        if (_services?.Files.ShowOpenAudioFileDialog(Text("Sampler_LoadSong")) is { } path)
        {
            _ = LoadSongAsync(path);
        }
    }

    private string FindExistingStems(string songPath)
    {
        if (_services?.Stems is not { } stems)
        {
            return string.Empty;
        }

        string folder = StemFiles.FolderFor(songPath, stems.Settings.Location, _services.ProjectFolder());
        return StemFiles.HasFinalStems(folder) ? folder : string.Empty;
    }

    private void ApplyProjectKey(SamplerParameters sound)
    {
        if (_services is not null)
        {
            (int root, bool isMinor) = _services.ProjectKey();
            SamplerSongAnalysis.UpdateProjectKeyShift(sound, root, isMinor);
        }
    }

    private void SubscribeToStems()
    {
        if (!_isSubscribedToStems && _services?.Stems is { } stems)
        {
            stems.JobChanged += OnStemJobChanged;
            _isSubscribedToStems = true;
        }
    }

    private void UnsubscribeFromStems()
    {
        if (_isSubscribedToStems && _services?.Stems is { } stems)
        {
            stems.JobChanged -= OnStemJobChanged;
            _isSubscribedToStems = false;
        }
    }

    private void OnStemJobChanged(object? sender, StemJobViewModel job)
    {
        if (!string.Equals(job.OutputFolder, _sound.Song.StemsFolder, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _stemJob = job;
        if (!job.IsRunning)
        {
            // Das Hauptfenster hat die Spur schon neu geladen; hier nur die Anzeige.
            RefreshAll();
            return;
        }

        RefreshSong();
    }

    private void RefreshSong()
    {
        foreach (SamplerStemToggleViewModel toggle in SongStems)
        {
            toggle.Refresh();
        }

        OnPropertyChanged(nameof(HasSong));
        OnPropertyChanged(nameof(SongFileText));
        OnPropertyChanged(nameof(SongInfoText));
        OnPropertyChanged(nameof(ProjectKeyText));
        OnPropertyChanged(nameof(FollowsProjectKey));
        OnPropertyChanged(nameof(FollowsProjectTempo));
        OnPropertyChanged(nameof(HasStems));
        OnPropertyChanged(nameof(StemJob));
        OnPropertyChanged(nameof(IsSeparating));
        OnPropertyChanged(nameof(StemsStatusText));
        OnPropertyChanged(nameof(CanSeparateStems));
        AnalyzeSongCommand.NotifyCanExecuteChanged();
        SeparateStemsCommand.NotifyCanExecuteChanged();
    }
}
