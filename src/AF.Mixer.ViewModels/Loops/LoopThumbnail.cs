using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Loops;

/// <summary>Eine Note im kleinen Bild eines Loops: Beginn, Länge und Höhe jeweils 0 … 1.</summary>
/// <param name="Start">Beginn, 0 = Anfang des Loops.</param>
/// <param name="Length">Länge als Anteil des Loops.</param>
/// <param name="Row">Höhe: 0 = tiefste, 1 = höchste Note des Loops.</param>
public readonly record struct LoopThumbnailNote(double Start, double Length, double Row);

/// <summary>
/// Das kleine Bild eines Loops in der Liste des Browsers: Noten (mitgelieferte Muster, eigene MIDI-Dateien) oder die
/// Wellenform (eigene Audiodateien). So lässt sich schon vor dem Vorhören sehen, wie dicht und wie lang ein Loop ist.
/// </summary>
public sealed class LoopThumbnail
{
    /// <summary>Säulen der Wellenform.</summary>
    public const int PeakCount = 42;

    private LoopThumbnail(IReadOnlyList<LoopThumbnailNote> notes, IReadOnlyList<double> peaks)
    {
        Notes = notes;
        Peaks = peaks;
    }

    /// <summary>Noten (leer bei Audio).</summary>
    public IReadOnlyList<LoopThumbnailNote> Notes { get; }

    /// <summary>Ausschläge der Wellenform 0 … 1 (leer bei Noten).</summary>
    public IReadOnlyList<double> Peaks { get; }

    /// <summary>True für ein Notenbild.</summary>
    public bool IsNotes => Notes.Count > 0;

    /// <summary>Bild aus Noten. Liefert null ohne Noten oder ohne Länge.</summary>
    /// <param name="notes">Noten des Loops.</param>
    /// <param name="lengthBeats">Länge des Loops in Schlägen.</param>
    public static LoopThumbnail? FromNotes(IReadOnlyList<NoteDefinition> notes, double lengthBeats)
    {
        ArgumentNullException.ThrowIfNull(notes);
        if (notes.Count == 0 || lengthBeats <= 0.0)
        {
            return null;
        }

        int lowest = notes.Min(note => note.NoteNumber);
        int highest = notes.Max(note => note.NoteNumber);
        double range = Math.Max(1, highest - lowest);
        List<LoopThumbnailNote> rows = [.. notes
            .Where(note => note.StartBeat < lengthBeats)
            .OrderBy(note => note.StartBeat)
            .Select(note => new LoopThumbnailNote(
                Math.Clamp(note.StartBeat / lengthBeats, 0.0, 1.0),
                Math.Clamp(Math.Min(note.LengthBeats, lengthBeats - note.StartBeat) / lengthBeats, 0.0, 1.0),
                highest == lowest ? 0.5 : (note.NoteNumber - lowest) / range))];
        return rows.Count == 0 ? null : new LoopThumbnail(rows, []);
    }

    /// <summary>Bild aus Audio: der größte Ausschlag je Säule, auf den lautesten bezogen. Liefert null bei Stille oder leerer Datei.</summary>
    /// <param name="source">Audio.</param>
    public static LoopThumbnail? FromAudio(AudioSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int frames = source.FrameCount;
        if (frames < PeakCount)
        {
            return null;
        }

        double[] peaks = new double[PeakCount];
        double loudest = 0.0;
        for (int column = 0; column < PeakCount; column++)
        {
            int from = (int)((long)frames * column / PeakCount);
            int to = (int)((long)frames * (column + 1) / PeakCount);
            // Jede dritte Probe genügt für ein 2 px breites Säulchen und hält lange Dateien schnell.
            float peak = 0f;
            for (int frame = from; frame < to; frame += 3)
            {
                peak = Math.Max(peak, Math.Max(Math.Abs(source.Left[frame]), Math.Abs(source.Right[frame])));
            }

            peaks[column] = peak;
            loudest = Math.Max(loudest, peak);
        }

        if (loudest < 1e-5)
        {
            return null;
        }

        for (int column = 0; column < PeakCount; column++)
        {
            peaks[column] /= loudest;
        }

        return new LoopThumbnail([], peaks);
    }
}
