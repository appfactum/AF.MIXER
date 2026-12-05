using System.Globalization;
using System.Text;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Audio;

/// <summary>
/// Rechnet die Audio-Fassung eines Clips, die genau auf der Zeitleiste liegt: gewarptes Audio folgt der Tempokarte (auch
/// Tempowechseln und Rampen innerhalb des Clips) und den Warp-Markern in einem einzigen WSOLA-Durchgang; rückwärts
/// gespielte Clips werden hier umgedreht. Ausgabe-Frame 0 ist der Clipanfang.
/// </summary>
public static class ClipAudioRenderer
{
    private const double DefaultSourceTempo = 120.0;

    /// <summary>Gültige Warp-Marker: nach Schlag sortiert, Quellzeit streng steigend, mit dem Clipanfang (0, 0) als Anker.</summary>
    public static IReadOnlyList<WarpMarker> EffectiveMarkers(AudioClipContent audio)
    {
        ArgumentNullException.ThrowIfNull(audio);
        List<WarpMarker> markers = [new WarpMarker { Beat = 0.0, SourceSeconds = 0.0 }];
        foreach (WarpMarker marker in audio.WarpMarkers.Where(marker => marker.Beat > 1e-9).OrderBy(marker => marker.Beat))
        {
            if (marker.SourceSeconds > markers[^1].SourceSeconds + 1e-6 && marker.Beat > markers[^1].Beat + 1e-9)
            {
                markers.Add(marker);
            }
        }

        return markers;
    }

    /// <summary>Sekunden je Schlag der Quelle (aus ihrem Tempo).</summary>
    public static double SourceSecondsPerBeat(AudioClipContent audio)
    {
        ArgumentNullException.ThrowIfNull(audio);
        return 60.0 / (audio.SourceTempoBeatsPerMinute > 0 ? audio.EffectiveSourceTempoBeatsPerMinute : DefaultSourceTempo * Math.Max(1e-3, audio.StretchFactor));
    }

    /// <summary>Schlag des Clips → Stelle in der Quelle (Sekunden ab Clip-Beginn in der Quelle).</summary>
    public static double BeatToSourceSeconds(AudioClipContent audio, double beat)
    {
        IReadOnlyList<WarpMarker> markers = EffectiveMarkers(audio);
        double secondsPerBeat = SourceSecondsPerBeat(audio);
        if (beat <= 0.0)
        {
            return beat * secondsPerBeat;
        }

        for (int index = 1; index < markers.Count; index++)
        {
            if (beat <= markers[index].Beat)
            {
                WarpMarker previous = markers[index - 1];
                WarpMarker next = markers[index];
                double fraction = (beat - previous.Beat) / (next.Beat - previous.Beat);
                return previous.SourceSeconds + (fraction * (next.SourceSeconds - previous.SourceSeconds));
            }
        }

        WarpMarker last = markers[^1];
        return last.SourceSeconds + ((beat - last.Beat) * secondsPerBeat);
    }

    /// <summary>Stelle in der Quelle → Schlag des Clips (Umkehrung von <see cref="BeatToSourceSeconds"/>).</summary>
    public static double SourceSecondsToBeat(AudioClipContent audio, double seconds)
    {
        IReadOnlyList<WarpMarker> markers = EffectiveMarkers(audio);
        double secondsPerBeat = SourceSecondsPerBeat(audio);
        if (seconds <= 0.0)
        {
            return seconds / secondsPerBeat;
        }

        for (int index = 1; index < markers.Count; index++)
        {
            if (seconds <= markers[index].SourceSeconds)
            {
                WarpMarker previous = markers[index - 1];
                WarpMarker next = markers[index];
                double fraction = (seconds - previous.SourceSeconds) / (next.SourceSeconds - previous.SourceSeconds);
                return previous.Beat + (fraction * (next.Beat - previous.Beat));
            }
        }

        WarpMarker last = markers[^1];
        return last.Beat + ((seconds - last.SourceSeconds) / secondsPerBeat);
    }

    /// <summary>True, wenn der Tempo im Bereich gleich bleibt (kein Wechsel, keine Rampe).</summary>
    public static bool IsTempoConstant(TempoMap tempoMap, double startBeat, double endBeat)
    {
        ArgumentNullException.ThrowIfNull(tempoMap);
        if (Math.Abs(tempoMap.TempoAt(startBeat) - tempoMap.TempoAt(endBeat)) > 1e-9)
        {
            return false;
        }

        for (int pointIndex = 1; pointIndex < tempoMap.PointCount; pointIndex++)
        {
            double pointBeat = tempoMap.PointBeat(pointIndex);
            if (pointBeat > startBeat + 1e-9 && pointBeat < endBeat - 1e-9)
            {
                return false;
            }

            if (tempoMap.PointIsRamp(pointIndex) && pointBeat > startBeat && tempoMap.PointBeat(pointIndex - 1) < endBeat)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Schlüssel für die Bearbeitungen an der Datei (Reparaturen, Tonhöhe); leer ohne Bearbeitung.</summary>
    /// <param name="repairs">Reparaturen des Takes.</param>
    /// <param name="pitchEdits">Tonhöhenkorrekturen des Takes.</param>
    public static string EditKey(IReadOnlyList<AudioRepair> repairs, IReadOnlyList<(double StartSeconds, double EndSeconds, double Semitones)> pitchEdits)
    {
        ArgumentNullException.ThrowIfNull(repairs);
        ArgumentNullException.ThrowIfNull(pitchEdits);
        if (repairs.Count == 0 && pitchEdits.Count == 0)
        {
            return string.Empty;
        }

        StringBuilder key = new();
        CultureInfo invariant = CultureInfo.InvariantCulture;
        foreach (AudioRepair repair in repairs)
        {
            key.Append(invariant, $"|r{(int)repair.Kind}:{repair.StartSeconds:R}:{repair.EndSeconds:R}:{repair.LowHertz:R}:{repair.HighHertz:R}:{repair.Amount:R}");
            if (repair.Stroke.Count > 0)
            {
                key.Append(invariant, $":b{repair.BrushSeconds:R}:{repair.BrushOctaves:R}");
                foreach (AudioBrushPoint point in repair.Stroke)
                {
                    key.Append(invariant, $",{point.Seconds:R}/{point.Hertz:R}");
                }
            }
        }

        foreach ((double startSeconds, double endSeconds, double semitones) in pitchEdits)
        {
            key.Append(invariant, $"|p{startSeconds:R}:{endSeconds:R}:{semitones:R}");
        }

        return key.ToString();
    }

    /// <summary>Die Bearbeitungen an der Datei: erst die Reparaturen, dann die Tonhöhenkorrekturen.</summary>
    /// <param name="source">Datei (unverändert gelassen).</param>
    /// <param name="repairs">Reparaturen.</param>
    /// <param name="pitchEdits">Tonhöhenkorrekturen.</param>
    public static AudioSource ApplyEdits(AudioSource source, IReadOnlyList<AudioRepair> repairs, IReadOnlyList<(double StartSeconds, double EndSeconds, double Semitones)> pitchEdits)
    {
        ArgumentNullException.ThrowIfNull(pitchEdits);
        AudioSource repaired = AudioRepairProcessor.Apply(source, repairs);
        return pitchEdits.Count == 0 ? repaired : AudioProcessing.ShiftSegments(repaired, pitchEdits);
    }

    /// <summary>
    /// True, wenn der Clip eine eigene, auf die Zeitleiste gerechnete Fassung braucht (rückwärts; Warp mit Markern oder
    /// mit Tempowechseln im Clip). Sonst genügt die einfache, mit anderen Clips geteilte Fassung.
    /// </summary>
    public static bool NeedsAlignedRendering(AudioClipContent audio, TempoMap tempoMap, double clipStartBeat, double clipLengthBeats)
    {
        ArgumentNullException.ThrowIfNull(audio);
        return audio.IsReversed
               || (audio.IsWarped && (EffectiveMarkers(audio).Count > 1 || !IsTempoConstant(tempoMap, clipStartBeat, clipStartBeat + clipLengthBeats)));
    }

    /// <summary>
    /// Fassung für den Clip ab seinem Anfang: <paramref name="resampled"/> ist die Datei in der Abtastrate der Engine,
    /// <paramref name="sourceStartSeconds"/> die Stelle darin, an der der Clip beginnt.
    /// </summary>
    public static AudioSource RenderAligned(AudioSource resampled, double sourceStartSeconds, AudioClipContent audio, double clipStartBeat, double clipLengthBeats, TempoMap tempoMap, double sampleRate)
    {
        ArgumentNullException.ThrowIfNull(resampled);
        ArgumentNullException.ThrowIfNull(audio);
        ArgumentNullException.ThrowIfNull(tempoMap);
        long startSample = tempoMap.BeatToSample(clipStartBeat, sampleRate);
        int frameCount = (int)Math.Max(1, tempoMap.BeatToSample(clipStartBeat + clipLengthBeats, sampleRate) - startSample);
        AudioSource rendered;
        if (audio.IsWarped)
        {
            double pitchFactor = Math.Pow(2.0, audio.TransposeSemitones / 12.0);
            int stretchedLength = (int)Math.Ceiling(frameCount * pitchFactor);
            double rate = resampled.SampleRate;
            AudioSource stretched = AudioProcessing.StretchToMap(
                resampled,
                outputFrame =>
                {
                    double timelineSample = startSample + (outputFrame / pitchFactor);
                    double beat = tempoMap.SampleToBeat(timelineSample, sampleRate) - clipStartBeat;
                    return (sourceStartSeconds + BeatToSourceSeconds(audio, beat)) * rate;
                },
                stretchedLength,
                audio.StretchMode);
            rendered = Math.Abs(pitchFactor - 1.0) < 1e-9 ? stretched : AudioProcessing.Resample(stretched, rate, pitchFactor);
        }
        else
        {
            int startFrame = (int)Math.Round(sourceStartSeconds * resampled.SampleRate);
            rendered = startFrame >= 0
                ? resampled.Slice(startFrame, frameCount)
                : Pad(resampled.Slice(0, Math.Max(0, frameCount + startFrame)), -startFrame, frameCount);

            if (audio.TransposeSemitones != 0)
            {
                rendered = AudioProcessing.StretchAndTranspose(rendered, 1.0, audio.TransposeSemitones);
            }
        }

        rendered = Pad(rendered, 0, frameCount);
        return audio.IsReversed ? AudioProcessing.Reverse(rendered) : rendered;
    }

    /// <summary>Schlüssel für den Zwischenspeicher: alle Werte, die das Ergebnis bestimmen.</summary>
    public static string CacheKey(double sourceStartSeconds, AudioClipContent audio, double clipStartBeat, double clipLengthBeats, TempoMap tempoMap, double sampleRate)
    {
        ArgumentNullException.ThrowIfNull(audio);
        ArgumentNullException.ThrowIfNull(tempoMap);
        StringBuilder key = new();
        CultureInfo invariant = CultureInfo.InvariantCulture;
        key.Append(invariant, $"{sampleRate:R}|{sourceStartSeconds:R}|{clipStartBeat:R}|{clipLengthBeats:R}|{audio.IsWarped}|{audio.IsReversed}|{audio.EffectiveSourceTempoBeatsPerMinute:R}|{audio.TransposeSemitones}|");
        key.Append(invariant, $"s{(int)audio.StretchMode};");
        foreach (WarpMarker marker in EffectiveMarkers(audio))
        {
            key.Append(invariant, $"m{marker.Beat:R}:{marker.SourceSeconds:R};");
        }

        if (audio.IsWarped)
        {
            for (int pointIndex = 0; pointIndex < tempoMap.PointCount; pointIndex++)
            {
                key.Append(invariant, $"t{tempoMap.PointBeat(pointIndex):R}:{tempoMap.PointTempo(pointIndex):R}:{tempoMap.PointIsRamp(pointIndex)};");
            }
        }

        return key.ToString();
    }

    private static AudioSource Pad(AudioSource source, int leadingFrames, int totalFrames)
    {
        if (leadingFrames == 0 && source.FrameCount == totalFrames)
        {
            return source;
        }

        float[] left = new float[Math.Max(0, totalFrames)];
        float[] right = ReferenceEquals(source.Left, source.Right) ? left : new float[left.Length];
        int count = Math.Min(source.FrameCount, Math.Max(0, totalFrames - leadingFrames));
        Array.Copy(source.Left, 0, left, leadingFrames, count);
        if (!ReferenceEquals(left, right))
        {
            Array.Copy(source.Right, 0, right, leadingFrames, count);
        }

        return new AudioSource(left, right, source.SampleRate);
    }
}
