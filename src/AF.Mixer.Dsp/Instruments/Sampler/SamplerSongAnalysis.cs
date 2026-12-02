using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Sampling;

namespace AF.Mixer.Dsp.Instruments.Sampler;

/// <summary>Ergebnis der Analyse eines Songs.</summary>
/// <param name="Tempo">Tempo mit Taktraster oder null.</param>
/// <param name="Key">Tonart oder null.</param>
public sealed record SamplerSongAnalysisResult(TempoEstimate? Tempo, KeyEstimate? Key);

/// <summary>Analysiert Songs für die Art Chops: Tempo, Taktraster, Tonart und die besten Stellen.</summary>
public static class SamplerSongAnalysis
{
    /// <summary>Tempo und Tonart eines Songs (außerhalb des Audio-Threads, einige Hundert Millisekunden).</summary>
    public static SamplerSongAnalysisResult Analyze(SampleData song)
    {
        ArgumentNullException.ThrowIfNull(song);
        float[] mono = AudioFeatures.Mono(song.Samples, song.RightSamples);
        return new SamplerSongAnalysisResult(TempoDetector.Detect(mono, song.SampleRate), KeyDetector.Detect(mono, song.SampleRate));
    }

    /// <summary>Überträgt die Analyse in den Song eines Klangs (Tempo, Lage der Eins, Tonart).</summary>
    public static void ApplyTo(SamplerSongSettings settings, SamplerSongAnalysisResult result)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(result);
        if (result.Tempo is { } tempo)
        {
            settings.TempoBeatsPerMinute = Math.Round(tempo.BeatsPerMinute, 2);
            settings.FirstBeatSeconds = tempo.FirstDownbeatSeconds;
        }

        if (result.Key is { } key)
        {
            settings.KeyRootPitchClass = key.RootPitchClass;
            settings.IsMinor = key.IsMinor;
        }
    }

    /// <summary>
    /// Kleinster Halbtonschritt von der Tonart des Songs in die Projekttonart (−6 … +6, Moll ↔ Dur über die
    /// Paralleltonart); 0, wenn die Tonart des Songs unbekannt ist.
    /// </summary>
    public static int ProjectKeyShift(SamplerSongSettings song, int projectRootPitchClass, bool isProjectMinor)
    {
        ArgumentNullException.ThrowIfNull(song);
        if (song.KeyRootPitchClass is < 0 or > 11 || projectRootPitchClass is < 0 or > 11)
        {
            return 0;
        }

        KeyEstimate songKey = new(song.KeyRootPitchClass, song.IsMinor, 1.0);
        return Math.Clamp(songKey.SemitonesTo(new KeyEstimate(projectRootPitchClass, isProjectMinor, 1.0)), -6, 6);
    }

    /// <summary>
    /// Trägt den Schritt in die Projekttonart in einen Klang ein (nur Art Chops mit „folgt der Projekttonart“); true,
    /// wenn sich etwas geändert hat.
    /// </summary>
    public static bool UpdateProjectKeyShift(SamplerParameters parameters, int projectRootPitchClass, bool isProjectMinor)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        int shift = parameters.Song.FollowsProjectKey ? ProjectKeyShift(parameters.Song, projectRootPitchClass, isProjectMinor) : 0;
        if (shift == parameters.Song.ProjectKeyShiftSemitones)
        {
            return false;
        }

        parameters.Song.ProjectKeyShiftSemitones = shift;
        return true;
    }

    /// <summary>Tempo eines Songs aus seinen Einstellungen (null, wenn unbekannt).</summary>
    public static TempoEstimate? TempoOf(SamplerSongSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.TempoBeatsPerMinute <= 0.0)
        {
            return null;
        }

        double beat = 60.0 / settings.TempoBeatsPerMinute;
        double firstBeat = settings.FirstBeatSeconds - (Math.Floor(settings.FirstBeatSeconds / beat) * beat);
        return new TempoEstimate(settings.TempoBeatsPerMinute, firstBeat, settings.FirstBeatSeconds, 1.0);
    }

    /// <summary>Findet Chops im Song eines Klangs und ersetzt die vorhandenen (höchstens 32).</summary>
    public static void FindChops(SamplerParameters parameters, SampleData song, ChopFindMode mode, int count = SamplerParameters.MaximumChops, double gridBeats = 4.0, long fromSample = 0, int seed = 1)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(song);
        float[] mono = AudioFeatures.Mono(song.Samples, song.RightSamples);
        IReadOnlyList<ChopRegion> regions = ChopFinder.Find(mono, song.SampleRate, mode, Math.Min(count, SamplerParameters.MaximumChops), TempoOf(parameters.Song), gridBeats, fromSample, seed);
        parameters.Chops = [.. regions.Select(region => new SamplerChopSettings { Start = region.Start, End = region.End })];
        parameters.KeyboardModeChop = -1;
    }
}
