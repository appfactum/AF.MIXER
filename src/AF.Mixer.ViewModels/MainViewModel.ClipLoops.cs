using System.Globalization;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Export;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Loops;

namespace AF.Mixer.ViewModels;

/// <summary>
/// „Als Loop speichern …“ im Kontextmenü eines Clips: fragt nach dem Namen und rechnet den Clip als nahtlosen Loop in den
/// Ordner „Loops“ im Arbeitsordner, der dafür als eigener Loop-Ordner eingetragen wird. Danach steht er im Loop-Browser.
/// </summary>
/// <remarks>
/// MIDI-Clips klingen mit dem Instrument, den MIDI-Effekten und allen aktiven Effekten der Spur (ausgeschaltete wirken
/// wie bei der Wiedergabe nicht); Lautstärke, Panorama, Sends, Busse und Automation der Spur bleiben außen vor. Audio-Clips
/// werden so gerechnet, wie sie im Clip klingen (Ausschnitt, Warp, Blenden, Clip-Lautstärke), ohne die Spureffekte.
/// Wie bei den erzeugten Loops läuft der Clip zweimal und der zweite Durchgang wird genommen – so enthält der Anfang die
/// Ausklänge des Endes. Tempo und Tonart stehen im Dateinamen („Groove - 92 BPM - Am“), damit der Browser sie erkennt.
/// </remarks>
public sealed partial class MainViewModel
{
    private static readonly string[] LoopKeyNames = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];

    /// <summary>Ordner für als Loop gespeicherte Clips.</summary>
    public string ClipLoopsFolder => Path.Combine(ProjectsFolder, "Loops");

    /// <summary>Name abfragen, Clip als Loop rechnen und in die Loop-Bibliothek legen.</summary>
    /// <returns>Pfad der Datei; null bei Abbruch oder Fehler.</returns>
    /// <param name="clip">Der Clip.</param>
    /// <param name="askForName">
    /// False: ohne Rückfrage unter dem Namen des Clips (Clip in den Loops-Reiter gezogen).
    /// </param>
    /// <remarks>Von einem MIDI-Clip wird zusätzlich die MIDI-Datei mit seinen Noten abgelegt – er steht dann auch als MIDI-Loop bereit.</remarks>
    public async Task<string?> SaveClipAsLoopAsync(ClipViewModel clip, bool askForName = true)
    {
        ArgumentNullException.ThrowIfNull(clip);
        string defaultName = clip.Name.Trim().Length > 0 ? clip.Name.Trim() : clip.Track.Runtime.Definition.Name;
        string? enteredName = askForName
            ? _dialogService.PromptText(_localizationService["ClipLoop_DialogTitle"], _localizationService["ClipLoop_DialogLabel"], defaultName)
            : defaultName;
        string name = SafeLoopName(enteredName);
        if (name.Length == 0)
        {
            return null;
        }

        CultureInfo culture = _localizationService.CurrentCulture;
        ProjectDocument loopProject = BuildClipLoopProject(clip);
        double loopLength = clip.LengthBeats;
        string folder = ClipLoopsFolder;
        string path = UniqueLoopPath(folder, name + " - " + LoopFileSuffix(clip));
        StatusText = string.Format(culture, _localizationService["ClipLoop_Rendering"], name);
        try
        {
            await Task.Run(() =>
            {
                AudioSource rendered = OfflineRenderer.RenderLoop(loopProject, loopLength);
                Directory.CreateDirectory(folder);
                LoopLibrary.WriteWave(rendered, path);
            }).ConfigureAwait(true);
            if (!clip.IsAudio)
            {
                // Die Noten dazu: als MIDI-Loop auf Instrument-Spuren ziehbar und bearbeitbar.
                Model.Interchange.MidiFileExport.FromClip(_project, clip.Track.Runtime.Definition, clip.Definition).Save(UniqueFilePath(folder, name, ".mid"));
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            StatusText = string.Format(culture, _localizationService["ClipLoop_Failed"], exception.Message);
            return null;
        }

        if (!_settings.LoopFolders.Any(existing => string.Equals(Path.GetFullPath(existing), Path.GetFullPath(folder), StringComparison.OrdinalIgnoreCase)))
        {
            _settings.LoopFolders.Add(folder);
            SaveSettings();
        }

        Browser?.Loops.RescanFolders();
        StatusText = string.Format(culture, _localizationService["ClipLoop_Saved"], name);
        return path;
    }

    /// <summary>
    /// Kleines Projekt nur mit diesem Clip: Kopie der Spur (Instrument, MIDI-Effekte, Effektkette) mit dem Clip zweimal ab
    /// Schlag 0; neutrale Lautstärke, ohne Sends, Busse und Automation. Audio-Clips ohne Spureffekte, Pfade aufgelöst.
    /// </summary>
    internal ProjectDocument BuildClipLoopProject(ClipViewModel clip) => BuildClipProject(clip, repeats: 2);

    /// <summary>
    /// Exportiert einen Clip als Datei in einen Ordner (Clip auf einen Ordner im Datei-Reiter gezogen): MIDI-Clips als
    /// MIDI-Datei mit ihren Noten, Audio-Clips als WAV, so wie sie im Clip klingen (Ausschnitt, Warp, Blenden,
    /// Clip-Lautstärke; ohne Spureffekte).
    /// </summary>
    /// <returns>Pfad der Datei; null bei einem Fehler.</returns>
    public async Task<string?> ExportClipToFolderAsync(ClipViewModel clip, string folder)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentException.ThrowIfNullOrEmpty(folder);
        CultureInfo culture = _localizationService.CurrentCulture;
        string name = SafeLoopName(clip.Name.Trim().Length > 0 ? clip.Name.Trim() : clip.Track.Runtime.Definition.Name);
        if (name.Length == 0)
        {
            name = "Clip";
        }

        try
        {
            Directory.CreateDirectory(folder);
            string path;
            if (clip.IsAudio)
            {
                path = UniqueFilePath(folder, name, ".wav");
                ProjectDocument clipProject = BuildClipProject(clip, repeats: 1);
                StatusText = string.Format(culture, _localizationService["ClipExport_Rendering"], name);
                await Task.Run(() =>
                {
                    string temporaryPath = path + ".part";
                    OfflineRenderer.RenderToWaveFile(clipProject, temporaryPath, tailSeconds: 0.25);
                    File.Move(temporaryPath, path, overwrite: true);
                }).ConfigureAwait(true);
            }
            else
            {
                path = UniqueFilePath(folder, name, ".mid");
                Model.Interchange.MidiFileExport.FromClip(_project, clip.Track.Runtime.Definition, clip.Definition).Save(path);
            }

            Browser?.RefreshLevel();
            StatusText = string.Format(culture, _localizationService["ClipExport_Saved"], Path.GetFileName(path), folder);
            return path;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or NotSupportedException)
        {
            StatusText = string.Format(culture, _localizationService["ClipExport_Failed"], exception.Message);
            return null;
        }
    }

    private static string UniqueFilePath(string folder, string baseName, string extension)
    {
        string path = Path.Combine(folder, baseName + extension);
        for (int number = 2; File.Exists(path); number++)
        {
            path = Path.Combine(folder, baseName + " (" + number.ToString(CultureInfo.InvariantCulture) + ")" + extension);
        }

        return path;
    }

    private ProjectDocument BuildClipProject(ClipViewModel clip, int repeats)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ProjectDocument wrapper = new();
        wrapper.Tracks.Add(clip.Track.Runtime.Definition);
        TrackDefinition track = ProjectSerializer.FromJson(ProjectSerializer.ToJson(wrapper)).Tracks[0];
        track.Clips.Clear();
        track.AutomationLanes.Clear();
        track.LauncherSlots.Clear();
        track.SendLevels.Clear();
        track.OutputBusIdentifier = Guid.Empty;
        track.VcaGroupIdentifier = Guid.Empty;
        track.VolumeDecibels = 0.0;
        track.Pan = 0.0;
        track.IsMuted = false;
        track.IsSoloed = false;
        track.IsRecordArmed = false;
        if (clip.IsAudio)
        {
            track.Effects.Clear();
        }

        for (int repeat = 0; repeat < repeats; repeat++)
        {
            MidiClipDefinition copy = clip.Definition.Clone();
            copy.StartBeat = repeat * clip.LengthBeats;
            if (copy.Audio is { } audio)
            {
                foreach (AudioTakeDefinition take in audio.Takes.Where(take => take.FilePath.Length > 0))
                {
                    take.FilePath = ResolveAudioPath(take.FilePath);
                }
            }

            track.Clips.Add(copy);
        }

        ProjectDocument project = new()
        {
            TempoBeatsPerMinute = _project.TempoBeatsPerMinute,
            KeyRootPitchClass = _project.KeyRootPitchClass,
            KeyIsMinor = _project.KeyIsMinor,
            TimeSignatureNumerator = _project.TimeSignatureNumerator,
            TimeSignatureDenominator = _project.TimeSignatureDenominator,
        };
        project.Tracks.Add(track);
        return project;
    }

    /// <summary>„92 BPM - Am“; bei Schlagzeug (Drum Machine, AF Pads, Drum-Loops) ohne Tonart.</summary>
    private string LoopFileSuffix(ClipViewModel clip)
    {
        string tempo = _project.TempoBeatsPerMinute.ToString("0.##", CultureInfo.InvariantCulture) + " BPM";
        bool isKeyless = clip.Track.Runtime.Definition.IsDrumTrack()
            || clip.Definition.Audio?.GeneratedLoopIdentifier is string loop && (loop.StartsWith("drums.", StringComparison.Ordinal) || loop.StartsWith("perc.", StringComparison.Ordinal));
        if (isKeyless)
        {
            return tempo;
        }

        return tempo + " - " + LoopKeyNames[((_project.KeyRootPitchClass % 12) + 12) % 12] + (_project.KeyIsMinor ? "m" : string.Empty);
    }

    // Eingabe als Dateiname: verbotene Zeichen weg, Leerraum gestrafft, höchstens 80 Zeichen.
    internal static string SafeLoopName(string? enteredName)
    {
        if (string.IsNullOrWhiteSpace(enteredName))
        {
            return string.Empty;
        }

        char[] invalid = [.. Path.GetInvalidFileNameChars(), '/', '\\', ':', '*', '?', '"', '<', '>', '|'];
        string cleaned = new([.. enteredName.Select(character => invalid.Contains(character) ? ' ' : character)]);
        cleaned = string.Join(' ', cleaned.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim().TrimEnd('.');
        return cleaned.Length > 80 ? cleaned[..80].Trim() : cleaned;
    }

    private static string UniqueLoopPath(string folder, string baseName)
    {
        string path = Path.Combine(folder, baseName + ".wav");
        for (int number = 2; File.Exists(path); number++)
        {
            path = Path.Combine(folder, baseName + " (" + number.ToString(CultureInfo.InvariantCulture) + ").wav");
        }

        return path;
    }
}
