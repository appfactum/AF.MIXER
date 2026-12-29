using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Art des Instruments für die Auswahl der Klangbeispiele.</summary>
public enum DemoFamily
{
    /// <summary>Tasteninstrument (Flügel, Klavier, E-Piano, Clavinet).</summary>
    Keys,

    /// <summary>Orgel.</summary>
    Organ,

    /// <summary>Einstimmiger Synthesizer (Bass, Lead).</summary>
    Mono,

    /// <summary>Mehrstimmiger Synthesizer (Flächen, Akkorde, Sequenzen).</summary>
    Poly,

    /// <summary>FM-Synthesizer (Glocken, E-Pianos, Bässe).</summary>
    Fm,

    /// <summary>AF Schwarm (Ankünfte, Flüge, Melodien).</summary>
    Swarm,

    /// <summary>AF Materia (Nachklang, Muster, gehaltene Töne).</summary>
    Materia,

    /// <summary>AF Vector (Wanderung, Linie, Takt).</summary>
    Vector,

    /// <summary>AF Nebula (Nebelfeld, Licht, Glut).</summary>
    Nebula,

    /// <summary>AF Prisma (Morgenlicht, Mosaik, Puls).</summary>
    Prisma,

    /// <summary>Schlagzeug und Pads.</summary>
    Drums,

    /// <summary>Alles Übrige (Sampler, Plugins).</summary>
    General,
}

/// <summary>Ein Klangbeispiel: Titel (Schlüssel), Noten und Tempo.</summary>
/// <param name="TitleKey">Schlüssel des Titels.</param>
/// <param name="Clip">Noten des Beispiels (rund 15 Sekunden, schleifenfähig).</param>
/// <param name="BeatsPerMinute">Tempo.</param>
public sealed record InstrumentDemo(string TitleKey, MidiClipDefinition Clip, double BeatsPerMinute)
{
    /// <summary>Dauer eines Durchgangs in Sekunden.</summary>
    public double Seconds => Clip.LengthBeats * 60.0 / BeatsPerMinute;
}

/// <summary>
/// Drei kurze Klangbeispiele je Instrument-Art – eigene Phrasen, bewusst verschieden (Akkorde, Melodie, Rhythmus), damit
/// sie die typischen Seiten eines Klangs zeigen: Ausklang und Dynamik, Anschlag und Beweglichkeit, Tiefe und Höhe.
/// </summary>
public static class InstrumentDemos
{
    private const int Kick = 36;
    private const int Rim = 37;
    private const int Snare = 38;
    private const int Clap = 39;
    private const int LowTom = 41;
    private const int ClosedHat = 42;
    private const int MidTom = 45;
    private const int OpenHat = 46;
    private const int HighTom = 48;
    private const int Crash = 49;
    private const int Cowbell = 56;

    /// <summary>Die drei Beispiele einer Instrument-Art.</summary>
    public static IReadOnlyList<InstrumentDemo> For(DemoFamily family) => family switch
    {
        DemoFamily.Keys => [KeysBallad(), KeysGroove(), KeysRun()],
        DemoFamily.Organ => [OrganChorale(), OrganGroove(), OrganSolo()],
        DemoFamily.Mono => [MonoBass(), MonoLead(), MonoSequence()],
        DemoFamily.Poly => [PolyPad(), PolyArpeggio(), PolyStabs()],
        DemoFamily.Fm => [FmChords(), FmBells(), FmBass()],
        DemoFamily.Swarm => [SwarmJourney(), SwarmProgression(), SwarmMelody()],
        DemoFamily.Materia => [MateriaResonance(), MateriaPattern(), MateriaSinging()],
        DemoFamily.Vector => [VectorWander(), VectorLine(), VectorPulse()],
        DemoFamily.Nebula => [NebulaField(), NebulaLight(), NebulaEmber()],
        DemoFamily.Prisma => [PrismaDawn(), PrismaMosaic(), PrismaPulse()],
        DemoFamily.Drums => [DrumsRock(), DrumsFunk(), DrumsElectro()],
        _ => [GeneralChords(), GeneralMelody(), GeneralRange()],
    };

    // ----- AF Materia ----------------------------------------------------------------------------------------------

    // Nachklang in d-Moll, 76 BPM: gebrochene Quinten und einzelne hohe Töne mit viel Platz dazwischen.
    private static InstrumentDemo MateriaResonance()
    {
        Phrase phrase = new(20);
        int[][] figures = [[38, 45, 53, 57], [34, 41, 50, 57], [41, 48, 57, 60], [36, 43, 52, 55], [38, 45, 53, 62]];
        int[] answers = [74, 77, 72, 76, 69];
        for (int bar = 0; bar < figures.Length; bar++)
        {
            double start = bar * 4.0;
            for (int step = 0; step < 4; step++)
            {
                phrase.Add(start + (step * 0.5), 3.2 - (step * 0.5), figures[bar][step], 0.5 + (step * 0.07));
            }

            phrase.Add(start + 2.5, 1.4, answers[bar], bar % 2 == 0 ? 0.85 : 0.6);
        }

        return phrase.Build("Demo_MateriaResonance", 76);
    }

    // Muster in a-Moll, 112 BPM: Achtel gegen eine Dreierfigur, die Betonung wandert – jeder Anschlag klingt anders.
    private static InstrumentDemo MateriaPattern()
    {
        Phrase phrase = new(28);
        int[][] tones = [[57, 60, 64, 69], [53, 60, 65, 69], [55, 59, 62, 67], [52, 59, 64, 67]];
        for (int step = 0; step < 112; step++)
        {
            int[] chord = tones[step / 16 % 4];
            if (step % 16 == 0)
            {
                phrase.Add(step * 0.25, 3.0, chord[0] - 12, 0.8);
            }

            if (step % 3 == 0 || step % 8 == 4)
            {
                double velocity = step % 12 == 0 ? 0.95 : 0.42 + (step % 5 * 0.07);
                phrase.Add(step * 0.25, 0.3, chord[step % 4] + (step % 6 == 3 ? 12 : 0), velocity);
            }
        }

        return phrase.Build("Demo_MateriaPattern", 112);
    }

    // Gesang in g-Moll, 66 BPM: lange Melodietöne über gehaltenen Bässen – für Bogen, Atem und Flächen.
    private static InstrumentDemo MateriaSinging()
    {
        Phrase phrase = new(16);
        foreach ((double start, double length, int[] notes) in ((double, double, int[])[])[(0, 4, [43, 50]), (4, 4, [39, 46]), (8, 4, [36, 48]), (12, 4, [38, 45])])
        {
            phrase.AddChord(start, length - 0.1, notes, 0.55);
        }

        phrase.AddRange(
        [
            (0, 2.9, 67, 0.7), (3, 0.9, 70, 0.6), (4, 2.4, 74, 0.8), (6.5, 1.4, 72, 0.65), (8, 2.9, 67, 0.7), (11, 0.9, 65, 0.55), (12, 1.9, 66, 0.75), (14, 1.7, 69, 0.6),
        ]);
        return phrase.Build("Demo_MateriaSinging", 66);
    }

    // ----- AF Vector -----------------------------------------------------------------------------------------------

    // Wanderung in e-Moll, 76 BPM: gehaltene Akkorde, die sich Ton für Ton aufbauen – genug Zeit für den ganzen Weg.
    private static InstrumentDemo VectorWander()
    {
        Phrase phrase = new(20);
        int[][] chords = [[40, 47, 55, 59, 66], [36, 48, 55, 59, 64], [43, 50, 57, 59, 66], [38, 45, 54, 57, 64]];
        for (int bar = 0; bar < chords.Length; bar++)
        {
            for (int voice = 0; voice < 5; voice++)
            {
                phrase.Add((bar * 4.0) + (voice * 0.25), 3.9 - (voice * 0.25), chords[bar][voice], 0.55 + (voice * 0.06));
            }
        }

        return phrase.Build("Demo_VectorWander", 76);
    }

    // Linie in c-Moll, 88 BPM: kurze und lange Töne wechseln – jeder Anschlag beginnt seine eigene Reise.
    private static InstrumentDemo VectorLine()
    {
        Phrase phrase = new(24);
        phrase.AddRange(
        [
            (0, 1.4, 60, 0.8), (1.5, 0.45, 63, 0.6), (2, 1.9, 67, 0.85), (4, 0.9, 68, 0.75), (5, 0.9, 67, 0.65), (6, 1.9, 63, 0.7),
            (8, 1.4, 62, 0.8), (9.5, 0.45, 65, 0.6), (10, 1.9, 70, 0.9), (12, 0.9, 68, 0.75), (13, 0.9, 65, 0.65), (14, 1.9, 67, 0.75),
            (16, 0.45, 72, 0.9), (16.5, 0.45, 70, 0.7), (17, 0.9, 67, 0.75), (18, 1.9, 63, 0.7), (20, 1.9, 60, 0.8), (22, 1.8, 48, 0.85),
        ]);
        return phrase.Build("Demo_VectorLine", 88);
    }

    // Takt in d-Moll, 118 BPM: gehaltene Quinten für alles, was sich im Takt bewegt, darüber Achtel auf wechselnden Stufen.
    private static InstrumentDemo VectorPulse()
    {
        Phrase phrase = new(28);
        int[] roots = [38, 38, 34, 36, 38, 38, 31];
        int[] steps = [24, 27, 31, 24, 36, 31, 27, 34];
        for (int bar = 0; bar < roots.Length; bar++)
        {
            double start = bar * 4.0;
            phrase.AddChord(start, 3.8, [roots[bar], roots[bar] + 7], 0.7);
            for (int step = 0; step < steps.Length; step++)
            {
                if (bar % 2 == 1 || step % 3 == 0)
                {
                    phrase.Add(start + (step * 0.5), 0.4, 38 + steps[step], step % 4 == 0 ? 0.85 : 0.55);
                }
            }
        }

        return phrase.Build("Demo_VectorPulse", 118);
    }

    // ----- AF Prisma -----------------------------------------------------------------------------------------------

    // Morgenlicht in C-Dur, 72 BPM: Akkorde mit liegenden Tönen – der Magnet rastet bei jedem Wechsel neu ein.
    private static InstrumentDemo PrismaDawn()
    {
        Phrase phrase = new(16);
        phrase.AddRange(
        [
            (0, 3.9, 48, 0.7), (0, 7.9, 60, 0.55), (0.25, 7.6, 64, 0.55), (0.5, 3.4, 67, 0.55), (4, 3.9, 45, 0.7), (4, 3.9, 69, 0.55),
            (8, 3.9, 41, 0.7), (8, 3.9, 60, 0.55), (8.25, 3.6, 65, 0.55), (8.5, 3.4, 69, 0.55), (12, 3.9, 43, 0.7), (12, 3.9, 59, 0.55),
            (12.25, 3.6, 62, 0.55), (12.5, 3.4, 67, 0.6), (6, 1.9, 76, 0.5), (10, 1.9, 72, 0.5), (14, 1.9, 74, 0.5),
        ]);
        return phrase.Build("Demo_PrismaDawn", 72);
    }

    // Mosaik in e-Moll, 92 BPM: eine Melodie durch alle Lagen – zeigt Anschlag, Ausklang und Formant.
    private static InstrumentDemo PrismaMosaic()
    {
        Phrase phrase = new(20);
        phrase.AddRange(
        [
            (0, 1.4, 64, 0.8), (1.5, 0.5, 67, 0.6), (2, 1.9, 71, 0.75), (4, 0.9, 74, 0.7), (5, 0.9, 72, 0.6), (6, 1.9, 69, 0.7),
            (8, 1.4, 60, 0.75), (9.5, 0.5, 64, 0.6), (10, 1.9, 67, 0.7), (12, 0.9, 78, 0.85), (13, 0.9, 76, 0.65), (14, 1.9, 74, 0.7), (16, 3.6, 76, 0.75),
            (0, 3.6, 40, 0.6), (4, 3.6, 45, 0.6), (8, 3.6, 36, 0.6), (12, 3.6, 47, 0.6), (16, 3.6, 40, 0.65),
        ]);
        return phrase.Build("Demo_PrismaMosaic", 92);
    }

    // Puls in d-Moll, 112 BPM: Bass auf den Zählzeiten, kurze Akkorde gegen den Takt.
    private static InstrumentDemo PrismaPulse()
    {
        Phrase phrase = new(28);
        int[] roots = [38, 34, 41, 36, 38, 34, 38];
        int[][] chords = [[62, 65, 69], [62, 65, 70], [60, 65, 69], [60, 64, 67], [62, 65, 69], [62, 65, 70], [62, 65, 69]];
        for (int bar = 0; bar < roots.Length; bar++)
        {
            double start = bar * 4.0;
            phrase.Add(start, 1.4, roots[bar], 0.85);
            phrase.Add(start + 1.5, 0.45, roots[bar], 0.6);
            phrase.Add(start + 2.5, 1.2, roots[bar] + 12, 0.7);
            phrase.AddChord(start + 0.5, 0.4, chords[bar], 0.55);
            phrase.AddChord(start + 2.0, 0.4, chords[bar], 0.65);
        }

        return phrase.Build("Demo_PrismaPulse", 112);
    }

    // ----- AF Nebula -----------------------------------------------------------------------------------------------

    // Nebelfeld in a-Moll, 66 BPM: weite, lang gehaltene Akkorde, bei denen immer ein Ton liegen bleibt.
    private static InstrumentDemo NebulaField()
    {
        Phrase phrase = new(16);
        phrase.AddRange(
        [
            (0, 7.9, 45, 0.7), (0, 7.9, 52, 0.55), (0.5, 7.4, 60, 0.6), (1, 6.9, 71, 0.55), (4, 3.9, 64, 0.5),
            (8, 3.9, 41, 0.7), (8, 3.9, 57, 0.55), (8.25, 3.7, 60, 0.6), (8.5, 3.4, 67, 0.55),
            (12, 3.9, 43, 0.7), (12, 3.9, 55, 0.55), (12.25, 3.7, 62, 0.6), (12.5, 3.4, 69, 0.6),
            (6, 1.9, 67, 0.45), (10, 1.9, 72, 0.45), (14, 1.9, 74, 0.5),
        ]);
        return phrase.Build("Demo_NebulaField", 66);
    }

    // Licht in D-Dur, 80 BPM: einzelne Töne mit Pausen – zeigt Einschwingen, Ausklang und verschiedene Lagen.
    private static InstrumentDemo NebulaLight()
    {
        Phrase phrase = new(20);
        phrase.AddRange(
        [
            (0, 1.9, 62, 0.7), (2, 0.9, 69, 0.6), (3, 2.4, 74, 0.8), (6, 1.4, 73, 0.6), (8, 0.9, 71, 0.65), (9, 2.4, 66, 0.75),
            (12, 1.9, 78, 0.85), (14, 0.9, 76, 0.6), (15, 0.9, 74, 0.6), (16, 3.6, 69, 0.75), (16, 3.6, 50, 0.7),
            (0, 3.6, 50, 0.5), (4, 3.6, 47, 0.5), (8, 3.6, 43, 0.5), (12, 3.6, 45, 0.5), (18, 1.8, 74, 0.5),
        ]);
        return phrase.Build("Demo_NebulaLight", 80);
    }

    // Glut in f-Moll, 100 BPM: gehaltener Bass, darüber kurze Akkorde gegen den Takt.
    private static InstrumentDemo NebulaEmber()
    {
        Phrase phrase = new(24);
        int[] roots = [41, 37, 44, 39, 41, 36];
        int[][] chords = [[60, 63, 68], [60, 65, 68], [63, 67, 72], [58, 63, 67], [60, 65, 68], [58, 64, 67]];
        for (int bar = 0; bar < roots.Length; bar++)
        {
            double start = bar * 4.0;
            phrase.Add(start, 3.8, roots[bar], 0.75);
            foreach (double beat in (ReadOnlySpan<double>)[0.5, 1.5, 2.75])
            {
                phrase.AddChord(start + beat, 0.6, chords[bar], beat > 2.0 ? 0.7 : 0.5);
            }
        }

        return phrase.Build("Demo_NebulaEmber", 100);
    }

    // ----- Tasten ---------------------------------------------------------------------------------------------------

    // Ballade in D-Dur, 72 BPM: gebrochene Akkorde links, ruhige Melodie rechts – zeigt Ausklang und leise Anschläge.
    private static InstrumentDemo KeysBallad()
    {
        Phrase phrase = new(18);
        (int Bass, int[] Chord)[] bars = [(38, [57, 62, 66]), (35, [54, 59, 62]), (43, [55, 59, 62]), (45, [57, 61, 64])];
        for (int bar = 0; bar < 4; bar++)
        {
            double start = bar * 4.0;
            phrase.Add(start, 3.9, bars[bar].Bass, 0.55);
            for (int step = 0; step < 6; step++)
            {
                phrase.Add(start + 0.5 + (step * 0.5), 0.9, bars[bar].Chord[step % 3] + (step >= 3 ? 12 : 0) - 12, 0.38 + (step * 0.02));
            }
        }

        (double Start, double Length, int Note, double Velocity)[] melody =
        [
            (0, 1.5, 78, 0.62), (1.5, 0.5, 76, 0.5), (2, 2, 74, 0.58), (4, 1, 71, 0.55), (5, 1, 74, 0.6), (6, 2, 78, 0.68),
            (8, 1.5, 79, 0.7), (9.5, 0.5, 78, 0.55), (10, 1, 74, 0.58), (11, 1, 71, 0.5), (12, 3, 73, 0.6), (15, 1, 69, 0.45),
        ];
        phrase.AddRange(melody);
        phrase.Add(16, 2, 38, 0.5).Add(16, 2, 62, 0.45).Add(16, 2, 66, 0.45).Add(16, 2, 74, 0.55);
        return phrase.Build("Demo_KeysBallad", 72);
    }

    // Groove in e-Moll, 104 BPM: synkopierte Akkorde mit kurzen Bassnoten – zeigt Anschlag, Biss und kurze Töne.
    private static InstrumentDemo KeysGroove()
    {
        Phrase phrase = new(24);
        int[][] chords = [[62, 67, 71], [62, 66, 69], [60, 64, 67], [59, 63, 66]];
        int[] roots = [40, 38, 36, 35];
        for (int bar = 0; bar < 6; bar++)
        {
            double start = bar * 4.0;
            int[] chord = chords[bar % 4];
            int root = roots[bar % 4];
            foreach (double hit in (double[])[0, 0.75, 1.5, 2.5, 3.25])
            {
                phrase.AddChord(start + hit, hit == 1.5 ? 0.7 : 0.22, chord, hit is 0 or 2.5 ? 0.82 : 0.62);
            }

            phrase.Add(start, 0.4, root, 0.85).Add(start + 1.0, 0.25, root, 0.6).Add(start + 2.0, 0.4, root + 12, 0.7).Add(start + 3.5, 0.3, root + 7, 0.7);
        }

        return phrase.Build("Demo_KeysGroove", 104);
    }

    // Läufe über vier Oktaven, 120 BPM: auf und ab durch die ganze Tastatur – zeigt Tiefe, Höhe und schnelle Wiederholung.
    private static InstrumentDemo KeysRun()
    {
        Phrase phrase = new(30);
        int[] scale = [0, 2, 3, 5, 7, 8, 10];
        for (int step = 0; step < 56; step++)
        {
            int index = step < 28 ? step : 55 - step;
            int note = 33 + (12 * (index / 7)) + scale[index % 7];
            phrase.Add(step * 0.5, 0.45, note, 0.5 + (0.3 * Math.Abs(Math.Sin(step * 0.4))));
        }

        phrase.AddChord(28, 2, [45, 57, 60, 64, 69], 0.75);
        return phrase.Build("Demo_KeysRun", 120);
    }

    // ----- Orgel ----------------------------------------------------------------------------------------------------

    // Choral in F-Dur, 66 BPM: liegende vierstimmige Akkorde – zeigt Register, Chorus und Leslie im Ausklang.
    private static InstrumentDemo OrganChorale()
    {
        Phrase phrase = new(16);
        int[][] chords = [[41, 60, 65, 69], [38, 62, 65, 69], [46, 58, 62, 65], [36, 60, 64, 67], [41, 57, 60, 65], [43, 58, 62, 67], [36, 55, 60, 64], [41, 60, 65, 72]];
        for (int index = 0; index < chords.Length; index++)
        {
            phrase.AddChord(index * 2.0, 1.95, chords[index], 0.7);
        }

        return phrase.Build("Demo_OrganChorale", 66);
    }

    // Groove in C, 112 BPM: kurze Akkord-Tupfer über einem laufenden Bass – zeigt Perkussion und Tastenklick.
    private static InstrumentDemo OrganGroove()
    {
        Phrase phrase = new(28);
        int[] walk = [36, 40, 43, 45, 46, 45, 43, 40, 41, 45, 48, 50, 43, 47, 50, 47];
        for (int beat = 0; beat < 28; beat++)
        {
            phrase.Add(beat, 0.8, walk[beat % walk.Length], 0.8);
        }

        int[][] chords = [[64, 67, 70], [65, 69, 72], [65, 69, 72], [62, 65, 71]];
        for (int bar = 0; bar < 7; bar++)
        {
            double start = bar * 4.0;
            int[] chord = chords[(bar / 2) % 4];
            phrase.AddChord(start + 0.5, 0.2, chord, 0.75).AddChord(start + 1.5, 0.2, chord, 0.7).AddChord(start + 2.75, 0.2, chord, 0.75).AddChord(start + 3.5, 0.4, chord, 0.8);
        }

        return phrase.Build("Demo_OrganGroove", 112);
    }

    // Solo in g-Moll, 96 BPM: schnelle Linie mit gehaltenem Akkord – zeigt die hohen Register und das Schwellen des Leslie.
    private static InstrumentDemo OrganSolo()
    {
        Phrase phrase = new(24);
        phrase.AddChord(0, 11.9, [43, 55, 58, 62], 0.6).AddChord(12, 11.9, [39, 55, 58, 63], 0.6);
        int[] line = [67, 70, 72, 74, 77, 74, 72, 70, 74, 72, 70, 67, 65, 67, 70, 72, 79, 77, 74, 72, 75, 74, 72, 70, 67, 70, 74, 79, 82, 79, 77, 74];
        for (int step = 0; step < line.Length; step++)
        {
            phrase.Add(step * 0.5, 0.42, line[step], 0.78);
        }

        phrase.Add(16, 3.5, 86, 0.85).Add(19.5, 0.5, 84, 0.7).Add(20, 3.8, 79, 0.8);
        return phrase.Build("Demo_OrganSolo", 96);
    }

    // ----- Einstimmig -----------------------------------------------------------------------------------------------

    // Basslauf in e-Moll, 108 BPM: Sechzehntel mit Oktavsprüngen und Pausen – zeigt Druck, Filter und Hüllkurve.
    private static InstrumentDemo MonoBass()
    {
        Phrase phrase = new(28);
        int[] roots = [28, 28, 31, 26, 28, 28, 33, 35];
        string pattern = "x-xx-ox-x-ox-xo-";
        for (int bar = 0; bar < 7; bar++)
        {
            int root = roots[bar % roots.Length];
            for (int step = 0; step < 16; step++)
            {
                char mark = pattern[step];
                if (mark != '-')
                {
                    phrase.Add((bar * 4.0) + (step * 0.25), 0.2, mark == 'o' ? root + 12 : root, step % 4 == 0 ? 0.95 : 0.7);
                }
            }
        }

        return phrase.Build("Demo_MonoBass", 108);
    }

    // Lead in a-Moll, 92 BPM: gebundene Linie mit überlappenden Tönen – zeigt Gleiten, Vibrato und lange Haltetöne.
    private static InstrumentDemo MonoLead()
    {
        Phrase phrase = new(24);
        (double Start, double Length, int Note)[] line =
        [
            (0, 1.6, 69), (1.5, 0.6, 72), (2, 2.1, 76), (4, 1.1, 74), (5, 1.1, 72), (6, 2, 71),
            (8, 1.6, 72), (9.5, 0.6, 76), (10, 2.1, 81), (12, 1.1, 79), (13, 0.6, 76), (13.5, 0.6, 74), (14, 2, 76),
            (16, 0.6, 81), (16.5, 0.6, 79), (17, 0.6, 76), (17.5, 0.6, 74), (18, 2.1, 72), (20, 3.6, 69),
        ];
        foreach ((double start, double length, int note) in line)
        {
            phrase.Add(start, length, note, 0.8);
        }

        return phrase.Build("Demo_MonoLead", 92);
    }

    // Sequenz in d-Moll, 126 BPM: laufende Sechzehntel mit Akzenten – zeigt, wie der Klang als Sequenzer-Linie wirkt.
    private static InstrumentDemo MonoSequence()
    {
        Phrase phrase = new(32);
        int[] steps = [38, 50, 45, 38, 53, 50, 45, 57, 38, 50, 41, 38, 52, 50, 45, 48];
        int[] shifts = [0, 0, -2, -2, 3, 3, -5, -5];
        for (int bar = 0; bar < 8; bar++)
        {
            for (int step = 0; step < 16; step++)
            {
                phrase.Add((bar * 4.0) + (step * 0.25), step % 4 == 3 ? 0.24 : 0.14, steps[step] + shifts[bar], step % 4 == 0 ? 0.95 : step % 2 == 0 ? 0.7 : 0.5);
            }
        }

        return phrase.Build("Demo_MonoSequence", 126);
    }

    // ----- Mehrstimmig ----------------------------------------------------------------------------------------------

    // Fläche in c-Moll, 70 BPM: weite, lange Akkorde – zeigt Einschwingen, Bewegung und Ausklang.
    private static InstrumentDemo PolyPad()
    {
        Phrase phrase = new(16);
        int[][] chords = [[36, 55, 58, 63, 67], [44, 56, 60, 63, 68], [39, 55, 58, 62, 70], [43, 55, 59, 62, 67]];
        for (int index = 0; index < 4; index++)
        {
            phrase.AddChord(index * 4.0, 3.9, chords[index], 0.65);
        }

        phrase.Add(2, 1.8, 75, 0.5).Add(6, 1.8, 72, 0.5).Add(10, 1.8, 77, 0.55).Add(14, 1.8, 74, 0.5);
        return phrase.Build("Demo_PolyPad", 70);
    }

    // Arpeggio in fis-Moll, 118 BPM: gebrochene Akkorde über drei Oktaven – zeigt Anschlag und Stereobreite.
    private static InstrumentDemo PolyArpeggio()
    {
        Phrase phrase = new(28);
        int[][] chords = [[54, 57, 61, 64], [50, 54, 57, 61], [52, 56, 59, 64], [49, 52, 56, 61], [54, 57, 61, 66], [50, 54, 57, 62], [47, 54, 59, 62]];
        for (int bar = 0; bar < 7; bar++)
        {
            int[] chord = chords[bar];
            phrase.Add(bar * 4.0, 3.8, chord[0] - 24, 0.7);
            for (int step = 0; step < 16; step++)
            {
                int cycle = step % 6;
                int index = cycle < 4 ? cycle : 6 - cycle;
                phrase.Add((bar * 4.0) + (step * 0.25), 0.3, chord[index] + (step >= 8 ? 12 : 0), 0.5 + (cycle == 0 ? 0.3 : 0.1));
            }
        }

        return phrase.Build("Demo_PolyArpeggio", 118);
    }

    // Stabs in g-Moll, 124 BPM: kurze, laute Akkorde gegen einen Achtel-Bass – zeigt Druck und kurze Hüllkurven.
    private static InstrumentDemo PolyStabs()
    {
        Phrase phrase = new(32);
        int[][] chords = [[58, 62, 65, 69], [58, 62, 65, 69], [60, 63, 67, 70], [57, 62, 65, 72]];
        int[] roots = [31, 31, 27, 26];
        for (int bar = 0; bar < 8; bar++)
        {
            double start = bar * 4.0;
            int root = roots[bar % 4];
            for (int eighth = 0; eighth < 8; eighth++)
            {
                phrase.Add(start + (eighth * 0.5), 0.35, eighth % 2 == 0 ? root : root + 12, eighth % 2 == 0 ? 0.85 : 0.6);
            }

            int[] chord = chords[bar % 4];
            phrase.AddChord(start + 0.75, 0.2, chord, 0.9).AddChord(start + 1.5, 0.2, chord, 0.75).AddChord(start + 2.75, 0.2, chord, 0.9).AddChord(start + 3.25, 0.5, chord, 0.8);
        }

        return phrase.Build("Demo_PolyStabs", 124);
    }

    // ----- FM -------------------------------------------------------------------------------------------------------

    // Akkorde in Es-Dur, 80 BPM: weich und laut im Wechsel – FM-Klänge ändern ihre Farbe mit der Anschlagstärke.
    private static InstrumentDemo FmChords()
    {
        Phrase phrase = new(20);
        int[][] chords = [[51, 58, 62, 67], [48, 58, 63, 67], [44, 56, 60, 63], [46, 56, 62, 65], [51, 58, 63, 70]];
        for (int index = 0; index < 5; index++)
        {
            double start = index * 4.0;
            phrase.AddChord(start, 1.8, chords[index], 0.4).AddChord(start + 2.0, 0.9, chords[index], 0.85).AddChord(start + 3.0, 0.9, chords[index], 0.6);
            phrase.Add(start, 3.8, chords[index][0] - 12, 0.7);
        }

        return phrase.Build("Demo_FmChords", 80);
    }

    // Glockenspiel in A-Dur, 100 BPM: einzelne hohe Töne mit viel Raum – zeigt Obertöne und langen Ausklang.
    private static InstrumentDemo FmBells()
    {
        Phrase phrase = new(24);
        (double Start, int Note, double Velocity)[] hits =
        [
            (0, 81, 0.85), (1, 76, 0.6), (1.5, 73, 0.55), (2, 78, 0.7), (3.5, 85, 0.8), (4, 83, 0.6), (5, 80, 0.55), (6, 76, 0.7),
            (8, 88, 0.9), (9, 85, 0.6), (9.5, 81, 0.55), (10, 83, 0.7), (11.5, 80, 0.6), (12, 78, 0.75), (13, 73, 0.55), (14, 76, 0.65),
            (16, 69, 0.8), (16.5, 73, 0.6), (17, 76, 0.65), (17.5, 81, 0.7), (18, 85, 0.8), (18.5, 88, 0.85), (19, 93, 0.9), (20, 81, 0.6),
        ];
        foreach ((double start, int note, double velocity) in hits)
        {
            phrase.Add(start, 1.5, note, velocity);
        }

        phrase.Add(0, 7.5, 57, 0.5).Add(8, 7.5, 54, 0.5).Add(16, 7.5, 57, 0.55);
        return phrase.Build("Demo_FmBells", 100);
    }

    // Bass und Akzente in h-Moll, 110 BPM: synkopierter Bass mit kurzen Einwürfen oben – zeigt den harten FM-Anschlag.
    private static InstrumentDemo FmBass()
    {
        Phrase phrase = new(28);
        int[] roots = [35, 35, 31, 33, 35, 38, 31];
        for (int bar = 0; bar < 7; bar++)
        {
            double start = bar * 4.0;
            int root = roots[bar];
            foreach ((double offset, int shift, double velocity) in ((double, int, double)[])[(0, 0, 0.95), (0.75, 0, 0.7), (1.5, 12, 0.8), (2.25, 0, 0.75), (3, 7, 0.8), (3.5, 10, 0.7)])
            {
                phrase.Add(start + offset, 0.3, root + shift, velocity);
            }

            if (bar % 2 == 1)
            {
                phrase.AddChord(start + 2.5, 0.25, [root + 36, root + 39, root + 43], 0.8);
            }
        }

        return phrase.Build("Demo_FmBass", 110);
    }

    // ----- Schlagzeug -----------------------------------------------------------------------------------------------

    // Rock, 100 BPM: gerader Achtel-Beat mit Fill über die Toms.
    private static InstrumentDemo DrumsRock()
    {
        Phrase phrase = new(24);
        for (int bar = 0; bar < 6; bar++)
        {
            double start = bar * 4.0;
            bool isFill = bar == 5;
            for (int eighth = 0; eighth < (isFill ? 4 : 8); eighth++)
            {
                phrase.Add(start + (eighth * 0.5), 0.2, ClosedHat, eighth % 2 == 0 ? 0.75 : 0.5);
            }

            phrase.Add(start, 0.2, Kick, 0.95).Add(start + 1, 0.2, Snare, 0.9).Add(start + (bar % 2 == 0 ? 2.5 : 2), 0.2, Kick, 0.85);
            if (!isFill)
            {
                phrase.Add(start + 2 + (bar % 2 == 0 ? 0 : 0.5), 0.2, Kick, 0.8).Add(start + 3, 0.2, Snare, 0.9);
            }
            else
            {
                int[] toms = [HighTom, HighTom, MidTom, MidTom, LowTom, LowTom, Snare, Snare];
                for (int step = 0; step < 8; step++)
                {
                    phrase.Add(start + 2 + (step * 0.25), 0.2, toms[step], 0.65 + (step * 0.04));
                }
            }
        }

        phrase.Add(0, 0.5, Crash, 0.8).Add(16, 0.5, Crash, 0.7).Add(7.5, 0.4, OpenHat, 0.6).Add(15.5, 0.4, OpenHat, 0.6);
        return phrase.Build("Demo_DrumsRock", 100);
    }

    // Funk, 96 BPM: Sechzehntel auf der Hi-Hat mit leisen Zwischenschlägen und versetzter Bassdrum.
    private static InstrumentDemo DrumsFunk()
    {
        Phrase phrase = new(24) { SwingPercent = 56 };
        for (int bar = 0; bar < 6; bar++)
        {
            double start = bar * 4.0;
            for (int step = 0; step < 16; step++)
            {
                if (step is 6 or 14 && bar % 2 == 1)
                {
                    phrase.Add(start + (step * 0.25), 0.3, OpenHat, 0.6);
                }
                else
                {
                    phrase.Add(start + (step * 0.25), 0.12, ClosedHat, step % 4 == 0 ? 0.75 : step % 2 == 0 ? 0.55 : 0.35);
                }
            }

            foreach (double kick in (double[])[0, 0.75, 2.5, 3.25])
            {
                phrase.Add(start + kick, 0.2, Kick, kick == 0 ? 0.95 : 0.8);
            }

            phrase.Add(start + 1, 0.2, Snare, 0.92).Add(start + 3, 0.2, Snare, 0.92);
            foreach (double ghost in (double[])[1.75, 2.25, 3.75])
            {
                phrase.Add(start + ghost, 0.1, Snare, 0.28);
            }

            if (bar % 2 == 1)
            {
                phrase.Add(start + 3.5, 0.2, Rim, 0.6);
            }
        }

        return phrase.Build("Demo_DrumsFunk", 96);
    }

    // Elektro, 124 BPM: vier auf dem Boden mit Klatschen, Off-Beat-Hi-Hat und Cowbell-Figur.
    private static InstrumentDemo DrumsElectro()
    {
        Phrase phrase = new(32);
        for (int bar = 0; bar < 8; bar++)
        {
            double start = bar * 4.0;
            for (int beat = 0; beat < 4; beat++)
            {
                phrase.Add(start + beat, 0.25, Kick, 0.95).Add(start + beat + 0.5, 0.2, bar >= 4 && beat == 3 ? OpenHat : ClosedHat, 0.7);
                if (bar >= 2)
                {
                    phrase.Add(start + beat + 0.25, 0.1, ClosedHat, 0.4).Add(start + beat + 0.75, 0.1, ClosedHat, 0.4);
                }
            }

            phrase.Add(start + 1, 0.2, Clap, 0.85).Add(start + 3, 0.2, Clap, 0.85);
            if (bar >= 4)
            {
                foreach (double hit in (double[])[0.75, 1.5, 2.25, 3.5])
                {
                    phrase.Add(start + hit, 0.15, Cowbell, 0.55);
                }
            }

            if (bar is 3 or 7)
            {
                for (int step = 0; step < 4; step++)
                {
                    phrase.Add(start + 3 + (step * 0.25), 0.1, Snare, 0.5 + (step * 0.12));
                }
            }
        }

        phrase.Add(0, 0.5, Crash, 0.75).Add(16, 0.5, Crash, 0.75);
        return phrase.Build("Demo_DrumsElectro", 124);
    }

    // ----- Schwarm --------------------------------------------------------------------------------------------------

    // Reise in a-Moll, 96 BPM: Aus einer dichten Tontraube (Spannung) landet der Schwarm auf Am, fliegt durch die Tonart, reibt
    // sich noch einmal und kommt auf A-Dur an.
    private static InstrumentDemo SwarmJourney()
    {
        Phrase phrase = new(24);
        phrase.AddChord(0, 4, [56, 57, 59, 60, 62], 0.55);
        (double Start, double Length, int[] Notes, double Velocity)[] chords =
        [
            (4, 4, [57, 60, 64], 0.9), (8, 4, [53, 57, 60], 0.8), (12, 4, [55, 59, 62], 0.85), (16, 3, [56, 57, 59, 62, 65], 0.75),
            (19, 5, [57, 61, 64, 69], 1.0),
        ];
        foreach ((double start, double length, int[] notes, double velocity) in chords)
        {
            phrase.AddChord(start, length, notes, velocity);
        }

        return phrase.Build("Demo_SwarmJourney", 96);
    }

    // Akkordfolge in d-Moll, 108 BPM: jeder Akkord ein Flug, am Ende zwei Wechsel je Takt.
    private static InstrumentDemo SwarmProgression()
    {
        Phrase phrase = new(28);
        int[][] chords = [[57, 62, 65], [58, 62, 65], [53, 57, 60], [55, 60, 64], [57, 62, 65]];
        for (int index = 0; index < chords.Length; index++)
        {
            phrase.AddChord(index * 4.0, 4, chords[index], 0.8);
        }

        phrase.AddChord(20, 2, [55, 58, 62], 0.85).AddChord(22, 2, [57, 61, 64], 0.85).AddChord(24, 4, [57, 62, 65, 69], 0.95);
        return phrase.Build("Demo_SwarmProgression", 108);
    }

    // Melodie in C-Dur, 92 BPM: einzelne Töne bündeln den ganzen Schwarm, an den Phrasenenden öffnet er sich zum Akkord.
    private static InstrumentDemo SwarmMelody()
    {
        Phrase phrase = new(24);
        (double Start, double Length, int Note)[] line =
        [
            (0, 1, 67), (1, 1, 72), (2, 1.5, 76), (3.5, 0.5, 74), (4, 1, 72), (5, 1, 69),
            (8, 1, 69), (9, 1, 72), (10, 1.5, 77), (11.5, 0.5, 76), (12, 1, 74), (13, 1, 71),
            (16, 1, 72), (17, 1, 76), (18, 1.5, 79), (19.5, 0.5, 77),
        ];
        foreach ((double start, double length, int note) in line)
        {
            phrase.Add(start, length, note, 0.85);
        }

        phrase.AddChord(6, 2, [60, 65, 69], 0.75).AddChord(14, 2, [59, 62, 67], 0.75).AddChord(20, 4, [60, 64, 67, 76], 0.9);
        return phrase.Build("Demo_SwarmMelody", 92);
    }

    // ----- Allgemein ------------------------------------------------------------------------------------------------

    // Akkorde in G-Dur, 84 BPM: vier Griffe in mittlerer Lage, erst gehalten, dann angeschlagen.
    private static InstrumentDemo GeneralChords()
    {
        Phrase phrase = new(20);
        int[][] chords = [[43, 59, 62, 67], [40, 59, 64, 67], [36, 60, 64, 67], [38, 57, 62, 66], [43, 59, 62, 71]];
        for (int index = 0; index < 5; index++)
        {
            double start = index * 4.0;
            phrase.AddChord(start, 1.9, chords[index], 0.6).AddChord(start + 2, 0.9, chords[index], 0.75).AddChord(start + 3, 0.9, chords[index], 0.55);
        }

        return phrase.Build("Demo_GeneralChords", 84);
    }

    // Melodie in d-Moll, 96 BPM: einstimmige Linie mit kurzen und langen Tönen.
    private static InstrumentDemo GeneralMelody()
    {
        Phrase phrase = new(24);
        (double Start, double Length, int Note)[] line =
        [
            (0, 1, 62), (1, 0.5, 65), (1.5, 0.5, 69), (2, 2, 74), (4, 1, 72), (5, 0.5, 69), (5.5, 0.5, 65), (6, 2, 67),
            (8, 1, 69), (9, 0.5, 72), (9.5, 0.5, 74), (10, 2, 77), (12, 0.5, 76), (12.5, 0.5, 74), (13, 0.5, 72), (13.5, 0.5, 69), (14, 2, 70),
            (16, 1, 69), (17, 1, 65), (18, 1, 64), (19, 1, 61), (20, 3.8, 62),
        ];
        foreach ((double start, double length, int note) in line)
        {
            phrase.Add(start, length * 0.95, note, 0.75);
        }

        return phrase.Build("Demo_GeneralMelody", 96);
    }

    // Tonumfang, 100 BPM: einzelne Töne von tief nach hoch und zurück, leise und laut – zeigt, wo der Klang trägt.
    private static InstrumentDemo GeneralRange()
    {
        Phrase phrase = new(25);
        int[] notes = [36, 43, 48, 55, 60, 67, 72, 79, 84, 79, 72, 67, 60, 55, 48, 43];
        for (int index = 0; index < notes.Length; index++)
        {
            phrase.Add(index * 1.5, 1.3, notes[index], index % 2 == 0 ? 0.85 : 0.5);
        }

        return phrase.Build("Demo_GeneralRange", 100);
    }

    /// <summary>Baut die Noten eines Beispiels.</summary>
    private sealed class Phrase(double lengthBeats)
    {
        private readonly List<NoteDefinition> _notes = [];

        public double SwingPercent { get; init; } = NoteTiming.StraightSwingPercent;

        public Phrase Add(double start, double length, int note, double velocity)
        {
            if (start < lengthBeats)
            {
                _notes.Add(new NoteDefinition { StartBeat = start, LengthBeats = Math.Min(length, lengthBeats - start), NoteNumber = Math.Clamp(note, 0, 127), Velocity = Math.Clamp(velocity, 0.05, 1.0) });
            }

            return this;
        }

        public Phrase AddChord(double start, double length, int[] notes, double velocity)
        {
            foreach (int note in notes)
            {
                Add(start, length, note, velocity);
            }

            return this;
        }

        public void AddRange((double Start, double Length, int Note, double Velocity)[] notes)
        {
            foreach ((double start, double length, int note, double velocity) in notes)
            {
                Add(start, length, note, velocity);
            }
        }

        public InstrumentDemo Build(string titleKey, double beatsPerMinute)
            => new(titleKey, new MidiClipDefinition { Name = titleKey, LengthBeats = lengthBeats, Notes = _notes, SwingPercent = SwingPercent }, beatsPerMinute);
    }
}
