using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Engine.Stems;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Stems;

namespace AF.Mixer.ViewModels;

/// <summary>
/// „In Chops zerlegen“ im Kontextmenü eines Audio-Clips: trennt die Aufnahme wie der AF Sampler in bis zu vier Stems
/// (Gesang, Melodie, Bass, Drums) und legt je gewähltem Stem eine Audiospur direkt unter der Spur des Clips an – mit einem
/// Clip an derselben Stelle, gleich lang und gleich eingestellt (Ausschnitt, Warp, Blenden, Lautstärke).
/// </summary>
/// <remarks>
/// Die Stems entstehen einmal je Datei (Ordner nach den Stem-Einstellungen, wie beim AF Sampler) und werden danach
/// wiederverwendet. Läuft die Trennung noch, merkt sich AF.MIXER den Auftrag und legt die Spuren an, sobald sie fertig ist.
/// Die Original-Spur bleibt unverändert.
/// </remarks>
public sealed partial class MainViewModel
{
    /// <summary>Reihenfolge der Chops im Dialog und der neuen Spuren.</summary>
    internal static readonly SamplerStem[] ChopStems = [SamplerStem.Vocals, SamplerStem.Melody, SamplerStem.Bass, SamplerStem.Drums];

    private static readonly string[] ChopColorTokens = ["track-red", "track-violet", "track-blue", "track-amber"];

    private readonly List<PendingClipChops> _pendingClipChops = [];

    /// <summary>Der Clip ist ein Audio-Clip mit lesbarer Aufnahme (kein erzeugter Loop ohne Datei).</summary>
    public bool CanSplitClipIntoChops(ClipViewModel clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        return ChopSourcePath(clip.Definition) is not null && !IsSeparatingClip(clip);
    }

    /// <summary>Dialog „In Chops zerlegen“, dann trennen (oder vorhandene Stems nehmen) und die Spuren anlegen.</summary>
    public void SplitClipIntoChops(ClipViewModel clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (ChopSourcePath(clip.Definition) is not { } sourcePath)
        {
            StatusText = _localizationService["Chops_NoAudioFile"];
            return;
        }

        string[] names = [.. ChopStems.Select(stem => _localizationService["Sampler_Stem" + stem])];
        IReadOnlyList<bool>? checkedStems = _dialogService.ShowMultiChoice(
            _localizationService["Chops_DialogTitle"],
            string.Format(_localizationService.CurrentCulture, _localizationService["Chops_DialogMessage"], clip.Name),
            names,
            [true, true, true, true]);
        if (checkedStems is null)
        {
            return;
        }

        SamplerStem[] chosen = [.. ChopStems.Where((_, index) => index < checkedStems.Count && checkedStems[index])];
        if (chosen.Length == 0)
        {
            return;
        }

        StemService stems = Stems;
        string folder = StemFiles.FolderFor(sourcePath, stems.Settings.Location, ProjectFolderForStems());
        PendingClipChops pending = new(clip.Track.Runtime.Definition.Identifier, clip.Definition, chosen, folder);
        if (StemFiles.HasFinalStems(folder))
        {
            CreateChopTracks(pending);
            return;
        }

        // Läuft für diese Datei schon eine Trennung (z. B. aus dem AF Sampler), wartet der Auftrag einfach mit.
        if (stems.FindJob(folder) is not { IsRunning: true })
        {
            if (!stems.EnsureModel())
            {
                return;
            }

            stems.Start(sourcePath, folder, SamplerZoneBuilder.LoadFile(sourcePath)?.SampleRate ?? 0.0);
        }

        _pendingClipChops.Add(pending);
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Chops_Separating"], clip.Name);
    }

    // Stems fertig (oder Trennung fehlgeschlagen): wartende Aufträge dieser Datei erledigen.
    private void CompletePendingClipChops(StemJobViewModel job)
    {
        if (job.IsRunning)
        {
            if (_pendingClipChops.Any(pending => SameFolder(pending.StemsFolder, job.OutputFolder)))
            {
                StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Chops_Progress"], job.PercentText);
            }

            return;
        }

        List<PendingClipChops> finished = [.. _pendingClipChops.Where(pending => SameFolder(pending.StemsFolder, job.OutputFolder))];
        foreach (PendingClipChops pending in finished)
        {
            _pendingClipChops.Remove(pending);
            if (job.IsDone && StemFiles.HasFinalStems(pending.StemsFolder))
            {
                CreateChopTracks(pending);
            }
            else
            {
                StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Chops_Failed"], job.ErrorText);
            }
        }
    }

    // Je Stem eine Audiospur direkt unter der Spur des Clips, ein Schritt im Verlauf.
    private void CreateChopTracks(PendingClipChops pending)
    {
        int sourceIndex = _project.Tracks.FindIndex(track => track.Identifier == pending.TrackIdentifier);
        if (sourceIndex < 0)
        {
            StatusText = _localizationService["Chops_TrackGone"];
            return;
        }

        TrackDefinition source = _project.Tracks[sourceIndex];
        List<TrackDefinition> created = [];
        foreach (SamplerStem stem in pending.Stems)
        {
            if (SamplerZoneBuilder.StemFilePath(pending.StemsFolder, stem) is not { } stemPath)
            {
                continue;
            }

            string stemName = _localizationService["Sampler_Stem" + stem];
            MidiClipDefinition clip = pending.Clip.Clone();
            clip.Name = (pending.Clip.Name.Length > 0 ? pending.Clip.Name : source.Name) + " – " + stemName;
            if (clip.Audio is { } audio)
            {
                // Alle Takes (und ein Comp) auf die eine Stem-Datei: der Clip klingt an derselben Stelle wie das Original.
                foreach (AudioTakeDefinition take in audio.Takes)
                {
                    take.FilePath = stemPath;
                    take.Name = stemName;
                }
            }

            created.Add(new TrackDefinition
            {
                Name = source.Name + " – " + stemName,
                InstrumentKind = InstrumentKind.Audio,
                ColorToken = ChopColorTokens[Array.IndexOf(ChopStems, stem) % ChopColorTokens.Length],
                VolumeDecibels = source.VolumeDecibels,
                Pan = source.Pan,
                AudioInputChannel = -1,
                Clips = [clip],
            });
        }

        if (created.Count == 0)
        {
            StatusText = _localizationService["Chops_NoStemFiles"];
            return;
        }

        ChangeStructure("Edit_SplitIntoChops", () => _project.Tracks.InsertRange(sourceIndex + 1, created), () => sourceIndex + 1);
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Chops_Done"], created.Count, source.Name);
    }

    private bool IsSeparatingClip(ClipViewModel clip)
        => _pendingClipChops.Any(pending => ReferenceEquals(pending.Clip, clip.Definition));

    // Aufnahme des Clips: die aktive Aufnahme (bei Comps die erste), wenn die Datei da ist. Aufnahmen stehen im Projekt
    // oft relativ zum Projektordner („Audio/Take 1.wav“) – wie die Wiedergabe über ResolveAudioPath auflösen.
    private string? ChopSourcePath(MidiClipDefinition clip)
    {
        if (clip.Audio is not { } audio)
        {
            return null;
        }

        string storedPath = (audio.ActiveTake ?? audio.Takes.FirstOrDefault())?.FilePath ?? string.Empty;
        if (storedPath.Length == 0)
        {
            return null;
        }

        string path = ResolveAudioPath(storedPath);
        return File.Exists(path) ? path : null;
    }

    private string? ProjectFolderForStems()
        => Projects.ProjectFolders.HasWorkingDirectory(_project) ? _project.WorkingDirectory
            : _projectFilePath is null ? null : Path.GetDirectoryName(_projectFilePath);

    private static bool SameFolder(string first, string second)
        => string.Equals(Path.GetFullPath(first).TrimEnd(Path.DirectorySeparatorChar), Path.GetFullPath(second).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);

    private sealed record PendingClipChops(Guid TrackIdentifier, MidiClipDefinition Clip, IReadOnlyList<SamplerStem> Stems, string StemsFolder);
}
