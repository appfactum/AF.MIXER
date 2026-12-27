using System.Globalization;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Loops;
using AF.Mixer.ViewModels.Playground;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>
/// Hauptfenster, Teil Spielplatz: die dritte Ansicht neben Arrangement und Mixer. Hier werden Ansicht, Engine,
/// MIDI-Eingang, Mitschnitt in die Audiospur „Spielplatz“ und das Sichern der letzten 60 Sekunden verbunden.
/// </summary>
public sealed partial class MainViewModel
{
    private PlaygroundViewModel? _playground;

    /// <summary>Spielplatz (wird beim ersten Zugriff angelegt und nach jedem Laden an die neue Engine gehängt).</summary>
    public PlaygroundViewModel Playground => _playground ??= CreatePlayground();

    // Spielplatz mit eigener Piano-Roll (wie im Arrangement verdrahtet: Vorhören, Texte, Stufe, Begleiter).
    private PlaygroundViewModel CreatePlayground()
    {
        PlaygroundViewModel playground = new(new PlaygroundContext
        {
            Localization = _localizationService,
            Engine = () => _playbackEngine,
            Project = () => _project,
            MarkChanged = MarkProjectChanged,
            ShowStatus = text => StatusText = text,
            ToggleRecording = TogglePlaygroundRecording,
            IsRecording = () => _isRecording,
            SaveRetroClip = SavePlaygroundRetroClip,
            SaveLoop = SavePlaygroundLoop,
            ResolveAudioPath = ResolveAudioPath,
            AudioFolder = () => Projects.ProjectFolders.AudioFolder(_project, _projectFilePath) ?? UnsavedRecordingsFolder,
            SaveAudioLoop = SavePlaygroundAudioLoop,
            ImportAudioLoop = ImportPlaygroundAudioFile,
            MeasureLatency = () => LatencyMeasurement.StartCommand.Execute(null),
        });
        PianoRollViewModel pianoRoll = playground.Sequence.PianoRoll;
        pianoRoll.PreviewNotes = (soundDefinition, notes) => _playbackEngine?.StartPreview(soundDefinition, notes);
        pianoRoll.OpenAccompanist = () => Accompanist.Open();
        pianoRoll.CultureProvider = () => _localizationService.CurrentCulture;
        pianoRoll.TextProvider = key => _localizationService[key];
        pianoRoll.DeletesOnRightClick = () => _settings.DeletesOnRightClick;
        pianoRoll.ShortcutTextProvider = ShortcutTextOf;
        pianoRoll.Level = Complexity.Editor.Level;
        playground.Sequence.DrumEditor.Level = Complexity.Editor.Level;
        return playground;
    }

    /// <summary>True, wenn der Spielplatz sichtbar ist.</summary>
    public bool IsPlaygroundActive => _activeView == WorkspaceView.Playground;

    /// <summary>Zeigt den Spielplatz.</summary>
    public IRelayCommand ShowPlaygroundCommand { get; }

    // Einmal je Bildschirmbild: Uhr, Szenen-Übergänge, Pegel und Countdown. Ohne Klangkörper nichts zu tun.
    private void RefreshPlayground()
    {
        if (_playground is { } playground && (playground.IsActive || playground.Bodies.Count > 0))
        {
            playground.RefreshLive();
        }
    }

    /// <summary>
    /// Mitschnitt an oder aus: legt bei Bedarf die Audiospur „Spielplatz“ (Quelle: Spielplatz-Summe) an, macht nur sie
    /// aufnahmebereit und startet die Aufnahme. Läuft schon eine Aufnahme, wird sie beendet.
    /// </summary>
    private void TogglePlaygroundRecording()
    {
        if (_playbackEngine is null)
        {
            return;
        }

        if (_isRecording)
        {
            ToggleRecording();
            return;
        }

        TrackViewModel? track = PlaygroundRecordingTrack() ?? CreatePlaygroundRecordingTrack();
        if (track is null)
        {
            return;
        }

        ArmOnly(track);
        SelectTrack(track);
        track.IsRecordArmed = true;
        ToggleRecording();
    }

    // Erste Audiospur, die die Spielplatz-Summe aufnimmt.
    private TrackViewModel? PlaygroundRecordingTrack()
        => Tracks.FirstOrDefault(track => track.IsAudioTrack && track.RecordingSource.Kind == RecordingSourceKind.Playground && track.RecordingSource.Identifier.Length == 0);

    private TrackViewModel? CreatePlaygroundRecordingTrack()
    {
        TrackDefinition definition = new()
        {
            Name = _localizationService["Play_TrackName"],
            InstrumentKind = InstrumentKind.Audio,
            ColorToken = "track-violet",
            AudioInputChannel = 0,
            IsAudioInputStereo = true,
            RecordingSource = new RecordingSourceDefinition { Kind = RecordingSourceKind.Playground, DisplayName = _localizationService["Rec_Playground_Sum"] },
        };
        ChangeStructure("Edit_AddTrack", () => _project.Tracks.Add(definition), () => _project.Tracks.Count - 1);
        return Tracks.FirstOrDefault(track => track.Runtime.Definition.Identifier == definition.Identifier);
    }

    /// <summary>
    /// Sichert die letzten Sekunden des Spielplatzes als WAV im Audio-Ordner des Projekts und legt sie als Clip hinten
    /// an die Spur „Spielplatz“ (auf den nächsten Taktanfang nach dem letzten Clip).
    /// </summary>
    private void SavePlaygroundRetroClip(float[] left, float[] right, double sampleRate)
    {
        if (_playbackEngine is null || left.Length == 0)
        {
            return;
        }

        CultureInfo culture = _localizationService.CurrentCulture;
        string folder = Projects.ProjectFolders.AudioFolder(_project, _projectFilePath) ?? UnsavedRecordingsFolder;
        string name = string.Format(culture, _localizationService["Play_RetroClipName"], DateTime.Now);
        string path;
        try
        {
            Directory.CreateDirectory(folder);
            path = Path.Combine(folder, "Spielplatz " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture) + ".wav");
            LoopLibrary.WriteWave(new AudioSource(left, right, sampleRate), path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            StatusText = string.Format(culture, _localizationService["Play_SaveFailed"], exception.Message);
            return;
        }

        TrackViewModel? track = PlaygroundRecordingTrack() ?? CreatePlaygroundRecordingTrack();
        if (track is null || _playbackEngine is not { } engine)
        {
            return;
        }

        double startBeat = PlaygroundRetroStartBeat(track);
        long startSample = engine.BeatToSample(startBeat);
        long endSample = startSample + (long)Math.Round(left.Length / sampleRate * engine.SampleRate);
        MidiClipDefinition clip = new()
        {
            Name = name,
            StartBeat = startBeat,
            LengthBeats = Math.Max(0.25, engine.SampleToBeat(endSample) - startBeat),
            Audio = new AudioClipContent
            {
                IsWarped = false,
                SourceTempoBeatsPerMinute = _project.TempoBeatsPerMinute,
                Takes = [new AudioTakeDefinition { Name = name, FilePath = path }],
            },
        };
        Arrangement.SelectClip(track.AddClip(clip, "Edit_PlaygroundRetro"));
        StatusText = string.Format(culture, _localizationService["Play_RetroSaved"], left.Length / sampleRate, track.Name);
    }

    // „In Meine Loops sichern“: MIDI-Datei im Ordner der eigenen Clip-Loops; der Ordner kommt zu den Loop-Ordnern des
    // Browsers, danach steht der Loop dort unter „Eigene“.
    private void SavePlaygroundLoop(TrackDefinition sound, MidiClipDefinition clip)
    {
        string name = SafeLoopName(clip.Name);
        if (name.Length == 0)
        {
            name = _localizationService["Play_TrackName"];
        }

        string folder = ClipLoopsFolder;
        Directory.CreateDirectory(folder);
        Model.Interchange.MidiFileExport.FromClip(_project, sound, clip).Save(UniqueFilePath(folder, name, ".mid"));
        if (!_settings.LoopFolders.Any(existing => string.Equals(Path.GetFullPath(existing), Path.GetFullPath(folder), StringComparison.OrdinalIgnoreCase)))
        {
            _settings.LoopFolders.Add(folder);
            SaveSettings();
        }

        Browser?.Loops.RescanFolders();
    }

    // Audio-Loop des Spielplatzes bei den eigenen Loops sichern (Kopie der Datei, Name mit Tempo und Tonart).
    private string? SavePlaygroundAudioLoop(string sourcePath, string fileName)
    {
        string name = SafeLoopName(fileName);
        if (name.Length == 0)
        {
            name = _localizationService["Play_TrackName"];
        }

        try
        {
            string folder = ClipLoopsFolder;
            Directory.CreateDirectory(folder);
            string target = UniqueFilePath(folder, name, Path.GetExtension(sourcePath));
            File.Copy(ResolveAudioPath(sourcePath), target);
            if (!_settings.LoopFolders.Any(existing => string.Equals(Path.GetFullPath(existing), Path.GetFullPath(folder), StringComparison.OrdinalIgnoreCase)))
            {
                _settings.LoopFolders.Add(folder);
                SaveSettings();
            }

            Browser?.Loops.RescanFolders();
            return target;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Play_SaveFailed"], exception.Message);
            return null;
        }
    }

    // Audiodatei aus dem Explorer: liegt sie schon in einem Loop-Ordner, bleibt sie dort; sonst kommt eine Kopie zu den
    // eigenen Loops (scheitert das, wird die Datei selbst verwendet).
    private string ImportPlaygroundAudioFile(string sourcePath)
    {
        string fullPath = Path.GetFullPath(sourcePath);
        foreach (string folder in _settings.LoopFolders)
        {
            string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar;
            if (fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                return fullPath;
            }
        }

        return SavePlaygroundAudioLoop(fullPath, Path.GetFileNameWithoutExtension(fullPath)) ?? fullPath;
    }

    // Nächster Taktanfang hinter dem letzten Clip der Spur (leere Spur: Anfang).
    private double PlaygroundRetroStartBeat(TrackViewModel track)
    {
        double end = 0.0;
        foreach (MidiClipDefinition existing in track.Runtime.Definition.Clips)
        {
            end = Math.Max(end, existing.StartBeat + existing.LengthBeats);
        }

        if (end <= 0.0)
        {
            return 0.0;
        }

        MeterMap meter = TempoTrack.MeterMap;
        int bar = meter.BarAtBeat(end);
        double barStart = meter.BarStartBeat(bar);
        return barStart >= end - 1e-9 ? barStart : meter.BarStartBeat(bar + 1);
    }
}
