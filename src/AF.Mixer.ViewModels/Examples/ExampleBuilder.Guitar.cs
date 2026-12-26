using AF.Mixer.ViewModels.Editing;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>Gitarrenbegleitung und Wirbel für die Beispielprojekte.</summary>
internal sealed partial class ExampleBuilder
{
    // Zeitversatz zwischen zwei Saiten eines Anschlags in Schlägen.
    private const double StringDelayBeats = 0.022;

    /// <summary>
    /// Akkordgitarre (ein Zeichen je Sechzehntel, wiederholt): B Grundton im Bass, F Quinte im Bass, D Abschlag über alle
    /// Saiten, d leiser Abschlag, U Aufschlag über die oberen Saiten, . nichts, - verlängert. Takte von
    /// <paramref name="fromBar"/> bis vor <paramref name="toBar"/>.
    /// </summary>
    public void Strum(TrackDefinition track, int fromBar, int toBar, string pattern, double velocity = 0.8)
    {
        const int lowestString = 40;
        const int highestString = 68;
        List<(double Beat, double Length, int Note, double Velocity)> notes = [];
        for (int bar = fromBar; bar < Math.Min(toBar, _bars.Count); bar++)
        {
            (double start, double beats, Chord chord) = _bars[bar];
            int root = lowestString + (((chord.RootPitchClass - lowestString) % 12) + 12) % 12;
            List<int> strings = [root, root + 7];
            for (int note = root + 12; note <= highestString && strings.Count < 6; note++)
            {
                if (chord.Intervals.Any(interval => (chord.RootPitchClass + interval - note) % 12 == 0))
                {
                    strings.Add(note);
                }
            }

            int steps = (int)Math.Round(beats * 4.0);
            for (int step = 0; step < steps; step++)
            {
                char symbol = pattern[step % pattern.Length];
                if (symbol is '.' or '-')
                {
                    continue;
                }

                int length = 1;
                while (step + length < steps && pattern[(step + length) % pattern.Length] == '-')
                {
                    length++;
                }

                double beat = start + (step * 0.25);
                double duration = (length * 0.25) - 0.02;
                switch (symbol)
                {
                    case 'B':
                        notes.Add((beat, duration, root, velocity));
                        break;
                    case 'F':
                        notes.Add((beat, duration, root + 7 > 50 ? root - 5 : root + 7, velocity * 0.92));
                        break;
                    case 'U':
                        for (int index = 0; index < 3 && index < strings.Count; index++)
                        {
                            notes.Add((beat + (index * StringDelayBeats), duration, strings[^(index + 1)], velocity * (0.62 - (index * 0.05))));
                        }

                        break;
                    default:
                        for (int index = 0; index < strings.Count; index++)
                        {
                            notes.Add((beat + (index * StringDelayBeats), duration, strings[index], velocity * (symbol == 'd' ? 0.6 : 0.85)));
                        }

                        break;
                }
            }
        }

        AddNotes(track, notes);
    }

    /// <summary>
    /// Wirbel, der sich verdichtet: über <paramref name="bars"/> Takte erst Viertel, dann Achtel, Sechzehntel und zuletzt
    /// Zweiunddreißigstel, der Anschlag steigt. Die letzten <paramref name="gapBeats"/> Schläge bleiben leer.
    /// </summary>
    public void AcceleratingRoll(TrackDefinition track, int bar, int bars, int note, double gapBeats)
    {
        double start = BarStart(bar);
        double length = BarStart(bar + bars) - start;
        List<(double Beat, double Length, int Note, double Velocity)> notes = [];
        double position = 0.0;
        while (position < length - gapBeats - 1e-6)
        {
            double progress = position / length;
            notes.Add((start + position, 0.12, note, 0.4 + (0.6 * progress)));
            position += progress < 0.5 ? 1.0 : progress < 0.75 ? 0.5 : progress < 0.875 ? 0.25 : 0.125;
        }

        AddNotes(track, notes);
    }
}
