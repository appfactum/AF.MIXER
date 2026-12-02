namespace AF.Mixer.Engine.Audio;

/// <summary>Ein erkannter Ton einer einstimmigen Aufnahme.</summary>
/// <param name="StartSeconds">Beginn in Sekunden ab Anfang der Aufnahme.</param>
/// <param name="EndSeconds">Ende.</param>
/// <param name="Pitch">Tonhöhe als MIDI-Notennummer mit Nachkommastellen (69 = a′ = 440 Hz; 0,01 = 1 Cent).</param>
public readonly record struct DetectedNote(double StartSeconds, double EndSeconds, double Pitch);

/// <summary>
/// Tonhöhenerkennung für einstimmiges Material (Gesang, Bass, Solo-Instrument) – Grundlage der Tonhöhen-Ebene im
/// Audio-Editor. Verfahren (YIN): Für jeden Zeitschritt wird geprüft, um wie viele Proben verschoben das Signal sich
/// selbst am ähnlichsten ist; diese Verschiebung ist die Periode des Tons. Zu leise oder zu unklare Schritte gelten
/// als „kein Ton“. Aus den Schritten werden Töne gebildet: Ein neuer Ton beginnt nach einer Pause oder wenn die
/// Tonhöhe deutlich springt.
/// </summary>
public static class PitchDetector
{
    /// <summary>Zeitschritt der Analyse in Sekunden.</summary>
    public const double HopSeconds = 0.01;

    private const double MinimumFrequency = 60.0;
    private const double MaximumFrequency = 1100.0;
    private const double ClarityThreshold = 0.15;
    private const double MinimumNoteSeconds = 0.06;
    private const double NoteChangeSemitones = 0.8;

    /// <summary>Tonhöhe je Zeitschritt als MIDI-Notennummer; <see cref="double.NaN"/> = kein Ton.</summary>
    /// <param name="source">Aufnahme.</param>
    public static double[] Track(AudioSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Für die Periode genügt die halbe Abtastrate – das rechnet viermal so schnell.
        int decimation = source.SampleRate >= 32_000 ? 2 : 1;
        double sampleRate = source.SampleRate / decimation;
        int length = source.FrameCount / decimation;
        if (length < 64 || sampleRate <= 0.0)
        {
            return [];
        }

        float[] mono = new float[length];
        for (int index = 0; index < length; index++)
        {
            int at = index * decimation;
            mono[index] = decimation == 2
                ? (source.Left[at] + source.Right[at] + source.Left[at + 1] + source.Right[at + 1]) * 0.25f
                : (source.Left[at] + source.Right[at]) * 0.5f;
        }

        int window = (int)(0.04 * sampleRate);
        int minimumLag = Math.Max(2, (int)(sampleRate / MaximumFrequency));
        int maximumLag = (int)(sampleRate / MinimumFrequency);
        int hop = Math.Max(1, (int)Math.Round(HopSeconds * sampleRate));
        int frameCount = Math.Max(0, (length - window - maximumLag) / hop);
        double[] pitches = new double[frameCount];
        double[] difference = new double[maximumLag + 2];
        for (int frame = 0; frame < frameCount; frame++)
        {
            int start = frame * hop;
            double energy = 0.0;
            for (int index = start; index < start + window; index++)
            {
                energy += mono[index] * mono[index];
            }

            pitches[frame] = double.NaN;
            if (energy / window < 1e-6)
            {
                continue;
            }

            // Differenzfunktion und ihr laufender Mittelwert (normiert: kleine Werte = sehr ähnlich).
            double runningSum = 0.0;
            difference[0] = 1.0;
            int best = -1;
            for (int lag = 1; lag <= maximumLag; lag++)
            {
                double sum = 0.0;
                for (int index = start; index < start + window; index++)
                {
                    float delta = mono[index] - mono[index + lag];
                    sum += delta * delta;
                }

                runningSum += sum;
                difference[lag] = runningSum <= 0.0 ? 1.0 : sum * lag / runningSum;
                // Erste Verschiebung unter der Schwelle, dort bis ins Tal weitergehen.
                if (best < 0 && lag > minimumLag && difference[lag - 1] < ClarityThreshold && difference[lag] > difference[lag - 1])
                {
                    best = lag - 1;
                    break;
                }
            }

            if (best < minimumLag)
            {
                continue;
            }

            // Zwischen den Proben genauer: Scheitel einer Parabel durch die drei Nachbarwerte.
            double before = difference[best - 1];
            double at2 = difference[best];
            double after = difference[best + 1];
            double denominator = before - (2.0 * at2) + after;
            double exact = Math.Abs(denominator) < 1e-12 ? best : best + (0.5 * (before - after) / denominator);
            double frequency = sampleRate / exact;
            if (frequency >= MinimumFrequency && frequency <= MaximumFrequency)
            {
                pitches[frame] = 69.0 + (12.0 * Math.Log2(frequency / 440.0));
            }
        }

        return pitches;
    }

    /// <summary>Findet die Töne einer einstimmigen Aufnahme.</summary>
    /// <param name="source">Aufnahme.</param>
    public static IReadOnlyList<DetectedNote> DetectNotes(AudioSource source) => Segment(Track(source));

    /// <summary>Bildet Töne aus der Tonhöhe je Zeitschritt (<see cref="Track"/>).</summary>
    /// <param name="pitches">Tonhöhe je Schritt, NaN = kein Ton.</param>
    public static IReadOnlyList<DetectedNote> Segment(IReadOnlyList<double> pitches)
    {
        ArgumentNullException.ThrowIfNull(pitches);
        List<DetectedNote> notes = [];
        List<double> current = [];
        int noteStart = 0;
        int silentFrames = 0;
        // Ein Ton zeigt in den Schritten um 40 ms (halbe Fensterlänge) nach seinem wahren Beginn schon seine Höhe.
        const double WindowLead = 0.0;

        void Close(int endFrame)
        {
            double seconds = (endFrame - noteStart) * HopSeconds;
            if (current.Count > 0 && seconds >= MinimumNoteSeconds)
            {
                List<double> sorted = [.. current.Order()];
                notes.Add(new DetectedNote((noteStart * HopSeconds) + WindowLead, (endFrame * HopSeconds) + WindowLead, sorted[sorted.Count / 2]));
            }

            current.Clear();
        }

        for (int frame = 0; frame < pitches.Count; frame++)
        {
            double pitch = pitches[frame];
            if (double.IsNaN(pitch))
            {
                silentFrames++;
                if (silentFrames == 2 && current.Count > 0)
                {
                    Close(frame - 1);
                }

                continue;
            }

            silentFrames = 0;
            if (current.Count == 0)
            {
                noteStart = frame;
                current.Add(pitch);
                continue;
            }

            // Sprung gegenüber der bisherigen Mitte des Tons: neuer Ton (zwei Schritte in Folge, damit ein Ausreißer nicht trennt).
            double middle = current[current.Count / 2];
            bool jumps = Math.Abs(pitch - middle) > NoteChangeSemitones;
            bool nextJumps = frame + 1 < pitches.Count && !double.IsNaN(pitches[frame + 1]) && Math.Abs(pitches[frame + 1] - middle) > NoteChangeSemitones;
            if (jumps && nextJumps)
            {
                Close(frame);
                noteStart = frame;
            }

            if (!jumps || nextJumps)
            {
                current.Add(pitch);
            }
        }

        Close(pitches.Count);
        return notes;
    }
}
