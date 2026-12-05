using AF.Mixer.Model;

namespace AF.Mixer.ViewModels;

/// <summary>
/// Dehnen und Stauchen von Audio-Clips im Arranger: Der Clip wird länger oder kürzer, sein Inhalt mit ihm (Time-Stretch
/// bzw. „Band“ mit Tonhöhe). Technisch ändert sich nur der Dehnfaktor des Clips; Warp-Marker, Blenden, Pegelkurve und
/// Comp-Bereiche rücken im selben Verhältnis mit. Ein noch nicht gewarpter Clip folgt ab dann dem Projekttempo.
/// </summary>
public sealed partial class TrackViewModel
{
    /// <summary>Kleinster Dehnfaktor (vierfache Geschwindigkeit).</summary>
    public const double MinimumStretchFactor = 0.25;

    /// <summary>Größter Dehnfaktor (Viertel der Geschwindigkeit).</summary>
    public const double MaximumStretchFactor = 4.0;

    /// <summary>Ab dieser Dehnung (bzw. unter ihrem Kehrwert) leidet der Klang hörbar.</summary>
    public const double StretchQualityLimit = 2.0;

    /// <summary>Schläge eines Takts (aus der Taktart des Projekts).</summary>
    public double BeatsPerBar
    {
        get
        {
            ProjectDocument project = _playbackEngine.Project;
            return Math.Max(1.0, project.TimeSignatureNumerator * 4.0 / Math.Max(1, project.TimeSignatureDenominator));
        }
    }

    /// <summary>
    /// Dehnt einen Audio-Clip auf <paramref name="newLengthBeats"/> (Teil einer Bearbeitung, z. B. beim Ziehen).
    /// Ausgangspunkt ist <paramref name="origin"/> (Kopie vom Beginn der Geste). Mit <paramref name="keepEnd"/> bleibt das
    /// Ende stehen (linker Rand), sonst der Anfang. Der Faktor bleibt zwischen 0,25 und 4.
    /// </summary>
    /// <returns>Der neue Dehnfaktor oder null, wenn der Clip kein Audio-Clip dieser Spur ist.</returns>
    public double? StretchClip(ClipViewModel clip, MidiClipDefinition origin, double newLengthBeats, bool keepEnd)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(origin);
        if (!ReferenceEquals(clip.Track, this) || origin.Audio is not AudioClipContent originAudio || clip.Definition.Audio is not AudioClipContent audio
            || origin.LengthBeats <= 1e-9)
        {
            return null;
        }

        double originFactor = originAudio.IsWarped ? Math.Max(1e-3, originAudio.StretchFactor) : 1.0;
        double factor = Math.Clamp(originFactor * Math.Max(1e-6, newLengthBeats) / origin.LengthBeats, MinimumStretchFactor, MaximumStretchFactor);
        double ratio = factor / originFactor;
        double lengthBeats = Math.Max(ClipViewModel.MinimumLengthBeats, origin.LengthBeats * ratio);
        double originEnd = origin.StartBeat + origin.LengthBeats;
        if (keepEnd && originEnd - lengthBeats < 0.0)
        {
            // Links nicht über den Anfang des Songs hinaus.
            lengthBeats = originEnd;
            ratio = lengthBeats / origin.LengthBeats;
            factor = originFactor * ratio;
        }

        audio.IsWarped = true;
        audio.SourceTempoBeatsPerMinute = originAudio.IsWarped && originAudio.SourceTempoBeatsPerMinute > 0
            ? originAudio.SourceTempoBeatsPerMinute
            : Math.Max(1.0, ProjectTempoBeatsPerMinute);
        audio.StretchFactor = factor;
        audio.WarpMarkers = originAudio.IsWarped
            ? [.. originAudio.WarpMarkers.Select(marker => new WarpMarker { SourceSeconds = marker.SourceSeconds, Beat = marker.Beat * ratio })]
            : [];
        audio.FadeInBeats = originAudio.FadeInBeats * ratio;
        audio.FadeOutBeats = originAudio.FadeOutBeats * ratio;
        audio.CrossfadeInsetStartBeats = originAudio.CrossfadeInsetStartBeats * ratio;
        audio.CrossfadeInsetEndBeats = originAudio.CrossfadeInsetEndBeats * ratio;
        audio.GainPoints = [.. originAudio.GainPoints.Select(point =>
        {
            GainPoint scaled = point.Clone();
            scaled.Beat = point.Beat * ratio;
            return scaled;
        })];
        audio.CompSegments = [.. originAudio.CompSegments.Select(segment =>
        {
            AudioCompSegment scaled = segment.Clone();
            scaled.StartBeat = segment.StartBeat * ratio;
            return scaled;
        })];

        clip.StartBeat = keepEnd ? originEnd - lengthBeats : origin.StartBeat;
        clip.LengthBeats = lengthBeats;
        clip.RefreshAudio();
        return factor;
    }

    /// <summary>Dehnt einen Audio-Clip auf eine neue Länge (eigener Rückgängig-Schritt; Menü und Inspector).</summary>
    public void StretchClipTo(ClipViewModel clip, double newLengthBeats, string descriptionKey = "Edit_StretchClip")
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (clip.Definition.Audio is null || !ReferenceEquals(clip.Track, this))
        {
            return;
        }

        BeginClipEdit();
        StretchClip(clip, clip.Definition.Clone(), newLengthBeats, keepEnd: false);
        CommitClipEdit(descriptionKey);
    }

    /// <summary>Setzt den Dehnfaktor eines Audio-Clips (eigener Rückgängig-Schritt); 1 = Originallänge.</summary>
    public void SetClipStretchFactor(ClipViewModel clip, double factor, string descriptionKey = "Edit_StretchClip")
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (clip.Definition.Audio is not AudioClipContent audio)
        {
            return;
        }

        double currentFactor = audio.IsWarped ? Math.Max(1e-3, audio.StretchFactor) : 1.0;
        StretchClipTo(clip, clip.LengthBeats * Math.Clamp(factor, MinimumStretchFactor, MaximumStretchFactor) / currentFactor, descriptionKey);
    }

    /// <summary>
    /// Rundet die Länge auf eine sinnvolle Zahl ganzer Takte (1, 2, 4, 8 … – bei längeren Clips die nächste ganze Zahl),
    /// für Loops mit leicht falschem Tempo (eigener Rückgängig-Schritt).
    /// </summary>
    public void FitClipToBars(ClipViewModel clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        StretchClipTo(clip, FittedBarLength(clip.LengthBeats, BeatsPerBar), "Edit_StretchClip");
    }

    /// <summary>Passende Länge in ganzen Takten: Zweierpotenzen bis 8 Takte, darüber die nächste ganze Zahl.</summary>
    public static double FittedBarLength(double lengthBeats, double beatsPerBar)
    {
        double bars = lengthBeats / Math.Max(1e-6, beatsPerBar);
        double fittedBars = bars <= 8.5 ? Math.Pow(2.0, Math.Round(Math.Log2(Math.Max(0.25, bars)))) : Math.Round(bars);
        return Math.Max(1.0, fittedBars) * beatsPerBar;
    }
}
