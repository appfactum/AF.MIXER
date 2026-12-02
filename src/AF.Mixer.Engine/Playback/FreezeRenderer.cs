using AF.Mixer.Engine.Nodes;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Playback;

/// <summary>
/// Rechnet eine Spur für die Vorausberechnung: Instrument und Inserts (mit deren Automation) über den ganzen Song plus
/// Ausklang, abgegriffen vor dem Fader – so bleiben Lautstärke, Panorama, Mute, Solo und Sends live bedienbar.
/// Läuft in einem Hintergrund-Thread mit einer eigenen Engine ohne Worker-Threads.
/// </summary>
public static class FreezeRenderer
{
    /// <summary>Ausklang nach dem letzten Clip.</summary>
    public const double TailSeconds = 3.0;

    /// <summary>Längster Song, der vorausberechnet wird (Speicher).</summary>
    public const double MaximumSeconds = 8 * 60;

    /// <summary>Rechnet die Spur; null, wenn sie zu lang ist oder nichts klingt.</summary>
    public static FrozenTrackAudio? Render(ProjectDocument project, Guid trackIdentifier, double sampleRate, string contentKey, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        ProjectDocument copy = ProjectSerializer.FromJson(ProjectSerializer.ToJson(project));
        TrackDefinition? track = copy.Tracks.FirstOrDefault(candidate => candidate.Identifier == trackIdentifier);
        if (track is null || track.Clips.Count == 0)
        {
            return null;
        }

        copy.Tracks.Clear();
        copy.Tracks.Add(track);
        copy.GroupBuses.Clear();
        copy.IsLoopEnabled = false;
        track.OutputBusIdentifier = Guid.Empty;
        track.VcaGroupIdentifier = Guid.Empty;
        track.IsMuted = false;
        track.IsSoloed = false;
        track.IsRecordArmed = false;
        double endBeat = track.Clips.Max(clip => clip.StartBeat + clip.LengthBeats);
        double seconds = TempoMap.FromProject(copy).BeatToSeconds(endBeat) + TailSeconds;
        if (seconds > MaximumSeconds)
        {
            return null;
        }

        const int blockSize = 512;
        long totalFrames = (long)Math.Ceiling(seconds * sampleRate);
        float[] left = new float[totalFrames];
        float[] right = new float[totalFrames];
        using PlaybackEngine engine = PlaybackEngine.CreateOffline(copy, workerThreadCount: 0);
        engine.AppliesMacrosSynchronously = true;
        engine.Prepare(sampleRate, blockSize);
        engine.StopsAtSongEnd = false;
        TrackRuntime runtime = engine.Tracks[0];
        runtime.ChannelStrip.IsPreFaderTapNeeded = true;
        engine.Play();
        float[] interleaved = new float[blockSize * 2];
        bool hasSound = false;
        for (long position = 0; position < totalFrames; position += blockSize)
        {
            cancellationToken.ThrowIfCancellationRequested();
            engine.RenderInterleaved(interleaved);
            int frames = (int)Math.Min(blockSize, totalFrames - position);
            ReadOnlySpan<float> tapLeft = runtime.ChannelStrip.PreFaderBuffer.GetChannel(0, blockSize);
            ReadOnlySpan<float> tapRight = runtime.ChannelStrip.PreFaderBuffer.GetChannel(1, blockSize);
            tapLeft[..frames].CopyTo(left.AsSpan((int)position, frames));
            tapRight[..frames].CopyTo(right.AsSpan((int)position, frames));
            if (!hasSound)
            {
                foreach (float sample in tapLeft[..frames])
                {
                    if (MathF.Abs(sample) > 1e-5f)
                    {
                        hasSound = true;
                        break;
                    }
                }
            }
        }

        return hasSound ? new FrozenTrackAudio(left, right, sampleRate, contentKey) : null;
    }
}
