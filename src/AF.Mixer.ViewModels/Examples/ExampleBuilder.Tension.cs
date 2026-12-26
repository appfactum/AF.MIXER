using System.Globalization;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>Spannungsbögen und geführte Begleitung für die Beispielprojekte.</summary>
internal sealed partial class ExampleBuilder
{
    /// <summary>
    /// Wirbel mit steigender Tonhöhe: Jeder Wert in <paramref name="intervals"/> ist der Abstand der Schläge eines Takts
    /// (1 = Viertel, 0,125 = Zweiunddreißigstel, 0 = Pause). Tonhöhe und Anschlag steigen über die ganze Strecke.
    /// </summary>
    public void RisingRoll(TrackDefinition track, int bar, int note, double semitones, params double[] intervals)
    {
        double start = BarStart(bar);
        double length = BarStart(bar + intervals.Length) - start;
        List<(double Beat, double Length, int Note, double Velocity)> notes = [];
        for (int index = 0; index < intervals.Length; index++)
        {
            for (double beat = 0.0; intervals[index] > 0.0 && beat < 4.0 - 1e-6; beat += intervals[index])
            {
                double position = BarStart(bar + index) + beat;
                double accent = beat % 1.0 < 1e-6 ? 1.0 : 0.84;
                notes.Add((position, 0.12, note, (0.3 + (0.7 * (position - start) / length)) * accent));
            }
        }

        AddNotes(track, notes);
        foreach ((double beat, _, _, _) in notes)
        {
            NoteAt(track, beat, note).Locks = new NoteParameterLocks { Pitch = semitones * (beat - start) / length };
        }
    }

    /// <summary>
    /// Tonpuls: je Takt ein Ton und der Abstand seiner Wiederholungen in Schlägen („Ton:Abstand …“); die Töne klingen halb
    /// so lang wie ihr Abstand.
    /// </summary>
    public void Pulse(TrackDefinition track, int bar, double fromVelocity, double toVelocity, string steps)
    {
        string[] bars = steps.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        List<(double Beat, double Length, int Note, double Velocity)> notes = [];
        for (int index = 0; index < bars.Length; index++)
        {
            string[] parts = bars[index].Split(':');
            double interval = double.Parse(parts[1], CultureInfo.InvariantCulture);
            double velocity = fromVelocity + ((toVelocity - fromVelocity) * index / bars.Length);
            for (double beat = 0.0; beat < 4.0 - 1e-6; beat += interval)
            {
                notes.Add((BarStart(bar + index) + beat, interval * 0.5, ParseNote(parts[0]), velocity));
            }
        }

        AddNotes(track, notes);
    }

    /// <summary>
    /// Begleitung mit Stimmführung (ein Zeichen je Sechzehntel, wiederholt): C Akkord, c leiser Akkord, S Akkord mit
    /// Vorschlag (die Terz rutscht von einem Ganzton tiefer hinein, wie im Country-Klavier), B Grundton im Bass, b Quinte
    /// im Bass, . Pause, - verlängert. Jeder Akkord nimmt die Lage, die dem vorigen am nächsten liegt.
    /// </summary>
    public void Comp(TrackDefinition track, int fromBar, int toBar, string pattern, int center, double velocity = 0.72)
    {
        const double graceBeats = 0.14;
        List<(double Beat, double Length, int Note, double Velocity)> notes = [];
        int[] previous = [];
        for (int bar = fromBar; bar < Math.Min(toBar, _bars.Count); bar++)
        {
            (double start, double beats, Chord chord) = _bars[bar];
            int[] voicing = closestVoicing(chord, previous, center);
            previous = voicing;
            int root = 36 + (((chord.RootPitchClass - 36) % 12) + 12) % 12;
            int steps = (int)Math.Round(beats * 4.0);
            for (int step = 0; step < steps; step++)
            {
                char symbol = pattern[(((bar - fromBar) * 16) + step) % pattern.Length];
                if (symbol is '.' or '-')
                {
                    continue;
                }

                int length = 1;
                while (step + length < steps && pattern[(((bar - fromBar) * 16) + step + length) % pattern.Length] == '-')
                {
                    length++;
                }

                double beat = start + (step * 0.25);
                double duration = (length * 0.25) - 0.03;
                if (symbol is 'B' or 'b')
                {
                    notes.Add((beat, duration, symbol == 'B' ? root : root > 42 ? root - 5 : root + 7, velocity * 1.05));
                    continue;
                }

                foreach (int note in voicing)
                {
                    bool isThird = (((note - chord.RootPitchClass) % 12) + 12) % 12 is 3 or 4;
                    if (symbol == 'S' && isThird)
                    {
                        notes.Add((beat, graceBeats, note - 2, velocity * 0.8));
                        notes.Add((beat + graceBeats, duration - graceBeats, note, velocity));
                    }
                    else
                    {
                        notes.Add((beat, duration, note, velocity * (symbol == 'c' ? 0.68 : 0.92)));
                    }
                }
            }
        }

        AddNotes(track, notes);
    }

    /// <summary>
    /// Bass im Wechselschlag: je Takt Grundton, bei stehendem Akkord im Folgetakt die Quinte, und vor jedem Wechsel auf der
    /// letzten Viertel ein Leitton zum nächsten Grundton.
    /// </summary>
    public void SteppingBass(TrackDefinition track, int fromBar, int toBar, int lowestRoot, bool withFifthOnThree = false)
    {
        List<(double Beat, double Length, int Note, double Velocity)> notes = [];
        for (int bar = fromBar; bar < Math.Min(toBar, _bars.Count); bar++)
        {
            (double start, _, Chord chord) = _bars[bar];
            int rootOf(Chord other) => lowestRoot + (((other.RootPitchClass - lowestRoot) % 12) + 12) % 12;
            int root = rootOf(chord);
            int fifthInterval = chord.Quality is ChordQuality.HalfDiminished7 or ChordQuality.Diminished ? 6 : 7;
            int fifth = root + fifthInterval - (root - lowestRoot >= 5 ? 12 : 0);
            bool isHeld = bar > fromBar && _bars[bar - 1].Chord == chord;
            Chord next = bar + 1 < _bars.Count ? _bars[bar + 1].Chord : chord;
            bool changes = next != chord;
            notes.Add((start, withFifthOnThree ? 1.7 : changes ? 2.7 : 3.5, isHeld && !withFifthOnThree ? fifth : root, 0.86));
            if (withFifthOnThree)
            {
                notes.Add((start + 2.0, changes ? 0.9 : 1.7, fifth, 0.76));
            }

            if (changes)
            {
                int target = rootOf(next);
                notes.Add((start + 3.0, 0.85, target + (target > root ? -1 : target < root ? 1 : -2), 0.7));
            }
        }

        AddNotes(track, notes);
    }

    // Alle Umkehrungen um die Mitte prüfen: kleinste Bewegung zum vorigen Akkord, dazu ein leichter Zug zur Mitte.
    private static int[] closestVoicing(Chord chord, int[] previous, int center)
    {
        int[] best = [];
        double bestCost = double.MaxValue;
        int[] pitchClasses = [.. chord.Intervals.Select(interval => (chord.RootPitchClass + interval) % 12).Distinct()];
        for (int lowest = center - 12; lowest <= center + 2; lowest++)
        {
            if (!pitchClasses.Contains(lowest % 12))
            {
                continue;
            }

            int[] candidate = [.. pitchClasses.Select(pitchClass => lowest + ((((pitchClass - lowest) % 12) + 12) % 12)).Order()];
            double cost = Math.Abs(candidate.Average() - center) * 0.6;
            if (previous.Length > 0)
            {
                cost += candidate.Sum(note => previous.Min(other => Math.Abs(other - note)));
            }

            if (cost < bestCost)
            {
                (best, bestCost) = (candidate, cost);
            }
        }

        return best;
    }
}
