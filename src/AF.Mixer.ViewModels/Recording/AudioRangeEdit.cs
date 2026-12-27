using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Recording;

/// <summary>
/// Pegel, Blenden und Tonhöhe eines markierten Bereichs. Die Werte gelten gegenüber dem Stand beim Öffnen der Karte und
/// werden bei jeder Bewegung daraus neu gerechnet, damit sich nichts aufsummiert. In die Datei wird nichts geschrieben.
/// </summary>
/// <param name="startBeat">Beginn in Schlägen ab Clip-Anfang.</param>
/// <param name="endBeat">Ende.</param>
internal sealed class AudioRangeEdit(double startBeat, double endBeat)
{
    private List<GainPoint> _originalPoints = [];
    private List<GainPoint>? _appliedPoints;
    private List<PitchEdit> _originalPitchEdits = [];
    private List<PitchEdit>? _appliedPitchEdits;

    /// <summary>Beginn in Schlägen ab Clip-Anfang.</summary>
    internal double StartBeat { get; } = startBeat;

    /// <summary>Ende.</summary>
    internal double EndBeat { get; } = endBeat;

    /// <summary>Anhebung (+) oder Absenkung (−) in dB.</summary>
    internal double Decibels { get; private set; }

    /// <summary>Einblendung in Schlägen.</summary>
    internal double FadeInBeats { get; private set; }

    /// <summary>Ausblendung in Schlägen.</summary>
    internal double FadeOutBeats { get; private set; }

    /// <summary>Tonhöhe in Halbtönen.</summary>
    internal double Semitones { get; private set; }

    /// <summary>Übernimmt den Stand vor einer Bewegung; hat inzwischen etwas anderes die Kurve geändert, zählt ab jetzt diese.</summary>
    /// <param name="audio">Inhalt des Clips.</param>
    internal void Begin(AudioClipContent audio)
    {
        if (_appliedPoints is null || !audio.GainPoints.Select(point => (point.Beat, point.Decibels)).SequenceEqual(_appliedPoints.Select(point => (point.Beat, point.Decibels))))
        {
            _originalPoints = [.. audio.GainPoints.Select(point => point.Clone())];
            (Decibels, FadeInBeats, FadeOutBeats) = (0.0, 0.0, 0.0);
        }

        if (_appliedPitchEdits is null || !audio.PitchEdits.Select(pitchKey).SequenceEqual(_appliedPitchEdits.Select(pitchKey)))
        {
            _originalPitchEdits = [.. audio.PitchEdits.Select(edit => edit.Clone())];
            Semitones = 0.0;
        }
    }

    /// <summary>Setzt Pegel und Blenden und schreibt die neue Pegelkurve.</summary>
    /// <param name="clip">Clip.</param>
    /// <param name="decibels">Anhebung in dB oder null (bleibt).</param>
    /// <param name="fadeInBeats">Einblendung oder null.</param>
    /// <param name="fadeOutBeats">Ausblendung oder null.</param>
    internal void ApplyLevel(AudioClipEditorViewModel clip, double? decibels = null, double? fadeInBeats = null, double? fadeOutBeats = null)
    {
        Decibels = decibels ?? Decibels;
        FadeInBeats = fadeInBeats ?? FadeInBeats;
        FadeOutBeats = fadeOutBeats ?? FadeOutBeats;
        List<GainPoint> points = [.. _originalPoints.Select(point => point.Clone())];
        double lengthBeats = clip.Clip.LengthBeats;
        GainEnvelope.OffsetRange(points, StartBeat, EndBeat, Decibels, lengthBeats);
        GainEnvelope.FadeRange(points, StartBeat, EndBeat, FadeInBeats, FadeOutBeats, lengthBeats);
        clip.ReplaceGainPoints(points);
        _appliedPoints = points;
    }

    /// <summary>
    /// Setzt die Tonhöhe des Bereichs. Schon korrigierte Töne darin behalten ihre Korrektur und rücken mit; dazwischen
    /// wird der Rest verschoben.
    /// </summary>
    /// <param name="clip">Clip.</param>
    /// <param name="semitones">Halbtöne.</param>
    /// <param name="startSeconds">Beginn in Sekunden ab Anfang der Datei.</param>
    /// <param name="endSeconds">Ende.</param>
    /// <param name="takeIndex">Take.</param>
    internal void ApplyPitch(AudioClipEditorViewModel clip, double semitones, double startSeconds, double endSeconds, int takeIndex)
    {
        Semitones = semitones;
        List<PitchEdit> edits = [.. _originalPitchEdits.Select(edit => edit.Clone())];
        if (Math.Abs(semitones) > 1e-6)
        {
            double cursorSeconds = startSeconds;
            List<PitchEdit> fillingEdits = [];
            foreach (PitchEdit edit in edits.Where(edit => edit.TakeIndex == takeIndex && edit.StartSeconds < endSeconds && edit.EndSeconds > startSeconds).OrderBy(edit => edit.StartSeconds))
            {
                if (edit.StartSeconds - cursorSeconds > 0.001)
                {
                    fillingEdits.Add(createEdit(cursorSeconds, edit.StartSeconds));
                }

                // Ragt ein korrigierter Ton über den Rand, bleibt er, wie er ist.
                if (edit.StartSeconds >= startSeconds - 0.001 && edit.EndSeconds <= endSeconds + 0.001)
                {
                    edit.ShiftSemitones = Math.Clamp(edit.ShiftSemitones + semitones, -AudioClipEditorViewModel.MaximumPitchShift, AudioClipEditorViewModel.MaximumPitchShift);
                }

                cursorSeconds = Math.Max(cursorSeconds, edit.EndSeconds);
            }

            if (endSeconds - cursorSeconds > 0.001)
            {
                fillingEdits.Add(createEdit(cursorSeconds, endSeconds));
            }

            edits.AddRange(fillingEdits);
        }

        clip.ReplacePitchEdits(edits);
        _appliedPitchEdits = edits;

        PitchEdit createEdit(double fromSeconds, double toSeconds)
            => new() { TakeIndex = takeIndex, StartSeconds = fromSeconds, EndSeconds = toSeconds, ShiftSemitones = semitones };
    }

    private static (int TakeIndex, double StartSeconds, double EndSeconds, double Semitones) pitchKey(PitchEdit edit)
        => (edit.TakeIndex, edit.StartSeconds, edit.EndSeconds, edit.ShiftSemitones);
}
