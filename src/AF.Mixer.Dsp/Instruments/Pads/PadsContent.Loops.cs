namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>Ein Schlag in einem Werks-Loop: Sechzehntel ab dem Anfang, Pad-Note, Anschlag 0 … 1.</summary>
/// <param name="Step">Sechzehntel.</param>
/// <param name="NoteNumber">Note des Pads.</param>
/// <param name="Velocity">Anschlag.</param>
public readonly record struct PadsLoopHit(int Step, int NoteNumber, double Velocity);

/// <summary>Ein Werks-Loop: zwei Takte, gespielt von einem Werks-Kit.</summary>
/// <param name="Key">Schlüssel des Werks-Klangs („loop-01“).</param>
/// <param name="Name">Name mit Tempo.</param>
/// <param name="Category">Kategorie (wie die Kits).</param>
/// <param name="BeatsPerMinute">Tempo.</param>
/// <param name="KitIdentifier">Kit, das den Loop spielt.</param>
/// <param name="Hits">Schläge.</param>
public sealed record PadsLoop(string Key, string Name, string Category, double BeatsPerMinute, string KitIdentifier, IReadOnlyList<PadsLoopHit> Hits)
{
    /// <summary>Takte (4/4).</summary>
    public const int Bars = 2;

    /// <summary>Sechzehntel des Loops.</summary>
    public const int Steps = Bars * 16;

    /// <summary>Länge in Schlägen.</summary>
    public const double LengthBeats = Bars * 4.0;

    /// <summary>Länge in Samples bei einer Abtastrate.</summary>
    public int LengthSamples(int sampleRate) => (int)Math.Round(Steps * SamplesPerStep(sampleRate));

    /// <summary>Samples je Sechzehntel.</summary>
    public double SamplesPerStep(int sampleRate) => sampleRate * 60.0 / BeatsPerMinute / 4.0;

    /// <summary>Stellen der Schläge in Samples (jede Stelle einmal, aufsteigend).</summary>
    public IReadOnlyList<int> Onsets(int sampleRate)
    {
        double samplesPerStep = SamplesPerStep(sampleRate);
        return [.. Hits.Select(hit => (int)Math.Round(hit.Step * samplesPerStep)).Distinct().Order()];
    }
}

/// <summary>Die 24 Werks-Loops (80 … 174 BPM) und die Beispiel-Muster der Kit-Kategorien.</summary>
public static partial class PadsContent
{
    // Zeichen der Muster: X = 1,0, x = 0,8, o = 0,6, g = 0,4 (Geisternote), . = Pause; 16 Zeichen gelten für beide Takte.
    private static readonly Lazy<List<PadsLoop>> s_loops = new(CreateLoops);

    /// <summary>Alle Werks-Loops.</summary>
    public static IReadOnlyList<PadsLoop> Loops => s_loops.Value;

    /// <summary>Beispiel-Muster eines Kits: der erste Loop seiner Kategorie (Effekt-Kits: ein eigenes Muster).</summary>
    public static PadsLoop DemoPatternFor(string? kitIdentifier)
    {
        string category = PadsKits.CategoryOf(kitIdentifier ?? string.Empty) ?? "Hip-Hop";
        if (category == "FX")
        {
            return new PadsLoop("demo-fx", "FX Demo", "FX", 100.0, kitIdentifier ?? string.Empty, Pattern(
                (36, "X..............................."),
                (38, "........x.......X..............."),
                (40, "....................x.......x..."),
                (42, "............X..................."),
                (44, "........................X......."),
                (46, ".......................o........"),
                (48, "X..............................X")));
        }

        return Loops.FirstOrDefault(loop => loop.Category == category) ?? Loops[0];
    }

    private static List<PadsLoop> CreateLoops()
    {
        List<PadsLoop> loops = [];
        void Loop(string name, string kit, double beatsPerMinute, params (int Note, string Pattern)[] rows)
        {
            string key = FormattableString.Invariant($"loop-{loops.Count + 1:00}");
            string category = PadsKits.CategoryOf(kit) ?? "Hip-Hop";
            loops.Add(new PadsLoop(key, FormattableString.Invariant($"{name} {beatsPerMinute:0}"), category, beatsPerMinute, kit, Pattern(rows)));
        }

        // Hip-Hop
        Loop("Boom Bap", "pads.hiphop-boom-bap", 90.0,
            (36, "X.....x...X.....X.....x..x.x...."),
            (38, "....X.......X.......X.......X..."),
            (42, "x.o.x.o.x.o.x.o.x.o.x.o.x.o.xoxo"));
        Loop("Dusty", "pads.hiphop-dusty-vinyl", 86.0,
            (36, "X..x......X.x...X..x.......xX..."),
            (38, "....X..g....X.......X..g....X..."),
            (42, "x.xo..xox.xo..xox.xo..xox.xo..xo"),
            (46, ".....o.......o.......o.......o.."));
        Loop("Lo-Fi", "pads.hiphop-lofi-study", 94.0,
            (36, "X......XX.....x.X......X..x....."),
            (39, "....X.......X.......X.......X..."),
            (42, "x.x.x.x.x.x.x.x.x.x.x.x.x.x.x.o."),
            (70, ".o...o...o...o...o...o...o...o.."));

        // Trap (halbes Tempo: Snare auf der Drei)
        Loop("Trap", "pads.trap-atlanta", 140.0,
            (36, "X.........X.....X.....X...X....."),
            (39, "........X...............X......."),
            (42, "x.x.x.x.xxxxx.x.x.x.x.x.x.xxxxxx"),
            (84, "X.........X.....X..............."),
            (89, "......................X...X....."));
        Loop("Dark Trap", "pads.trap-dark", 145.0,
            (36, "X......X..X.....X.........X....."),
            (38, "........X...............X......."),
            (42, "x.x.xxx.x.x.x.x.x.x.xxx.x.x.xxxx"),
            (46, "..............o..............o.."),
            (85, "X......X..X....................."),
            (88, "................X.........X....."));
        Loop("Hard 808", "pads.trap-hard-808", 150.0,
            (36, "X.....X...X.......X.....X.X....."),
            (39, "........X...............X......."),
            (42, "x.x.x.x.x.x.xxx.x.x.x.x.x.x.xxxx"),
            (86, "X.....X...X.....................")
            , (91, "..................X.....X.X....."));

        // House
        Loop("House", "pads.house-tech", 124.0,
            (36, "X...X...X...X...X...X...X...X..."),
            (39, "....X.......X.......X.......X..."),
            (46, "..X...X...X...X...X...X...X...X."),
            (37, "..........x....."));
        Loop("Deep House", "pads.house-deep", 120.0,
            (36, "X...X...X...X...X...X...X...X..."),
            (37, "...x..x....x..x....x..x....x..x."),
            (46, "..o...o...o...o...o...o...o...o."),
            (70, "x.o.x.o.x.o.x.o.x.o.x.o.x.o.x.o."));
        Loop("Garage", "pads.house-garage", 126.0,
            (36, "X.......x.X.....X.........X....."),
            (38, "....X.......X.......X.......X..."),
            (42, "x.x.x.xxx.x.x.x.x.x.x.xxx.x.x.x."),
            (46, "...............o...............o"));

        // Techno
        Loop("Techno", "pads.techno-berlin", 128.0,
            (36, "X...X...X...X...X...X...X...X..."),
            (39, "....X.......X.......X.......X..."),
            (42, "oxoxoxoxoxoxoxoxoxoxoxoxoxoxoxox"),
            (46, "..X...X...X...X...X...X...X...X."));
        Loop("Minimal", "pads.techno-minimal", 132.0,
            (36, "X...X...X...X...X...X...X...X..."),
            (37, "..x..x....x..x....x..x....x..x.."),
            (42, "..x...x...x...x...x...x...x...x."),
            (39, "....................X..........."));
        Loop("Industrial", "pads.techno-industrial", 136.0,
            (36, "X..xX...X..xX...X..xX...X..xX.x."),
            (38, "....X.......X.......X.......X..."),
            (42, "xoxoxoxoxoxoxoxoxoxoxoxoxoxoxoxo"),
            (56, "......x.......x.......x.......x."));

        // Electro & Breaks
        Loop("Electro", "pads.analog-classic", 110.0,
            (36, "X......X..X.....X......X..X...X."),
            (38, "....X.......X..."),
            (42, "x.x.x.x.x.x.x.x."),
            (56, "..x.....x...x..."));
        Loop("Breakbeat", "pads.breaks-breakbeat", 130.0,
            (36, "X.X.......XX....X.X.......X....."),
            (38, "....X..X.X..X..X....X..X.X...X.."),
            (42, "x.x.x.x.x.x.x.x."),
            (49, "X..............................."));
        Loop("Drum & Bass", "pads.breaks-dnb", 174.0,
            (36, "X.........X.....X.......X.X....."),
            (38, "....X.......X.......X.......X..."),
            (42, "x.x.x.x.x.x.x.x."),
            (51, "..o...o...o...o...o...o...o...o."));

        // Pop
        Loop("Pop", "pads.pop-radio", 100.0,
            (36, "X.......X.x.....X.......X.x....."),
            (39, "....X.......X..."),
            (42, "x.x.x.x.x.x.x.x."),
            (54, "....x.......x..."));
        Loop("Indie", "pads.pop-indie", 108.0,
            (36, "X...X...X...X...X...X...X...X.x."),
            (38, "....X.......X..."),
            (42, "x.x.x.x.x.x.x.x.x.x.x.x.x.x.x..."),
            (46, "..............................X."));
        Loop("Dance Pop", "pads.pop-dance", 116.0,
            (36, "X...X...X...X..."),
            (39, "....X.......X.......X.......X.xx"),
            (46, "..o...o...o...o."),
            (54, ".......x.......x"));

        // Akustisch
        Loop("Ballad", "pads.acoustic-studio", 80.0,
            (36, "X.......X.......X.......X.x....."),
            (37, "....X.......X..."),
            (42, "o.o.o.o.o.o.o.o."),
            (49, "X..............................."));
        Loop("Funk", "pads.acoustic-vintage-funk", 96.0,
            (36, "X.x....x..X..x..X.x...x...X....."),
            (38, "....X..g.g..X..g....X..g.g..X.g."),
            (42, "xoxoxoxoxoxoxo..xoxoxoxoxoxoxo.."),
            (46, "..............o...............o."));
        Loop("Rock", "pads.acoustic-rock-room", 104.0,
            (36, "X.......X.X.....X.......X.X....."),
            (38, "....X.......X..."),
            (42, "..x...x...x...x."),
            (49, "X..............................."));

        // Percussion
        Loop("Latin", "pads.acoustic-latin", 98.0,
            (75, "X..X..X...X.X..."),
            (62, "..o...o...o...o."),
            (63, "...x..x....x..x."),
            (64, "x.......x......."),
            (70, "xoxoxoxoxoxoxoxo"));
        Loop("Afro", "pads.acoustic-latin", 112.0,
            (36, "X.......X.......X.......X..x...."),
            (60, "..x...x...x...x."),
            (61, "x...x.....x.x..."),
            (67, "X.x..x.x.x..x.x."),
            (70, "o.o.o.o.o.o.o.o."));
        Loop("Samba", "pads.acoustic-latin", 122.0,
            (41, "....X.......X..."),
            (54, "xoxoxoxoxoxoxoxo"),
            (67, "x..x..x.x.x..x.."),
            (68, "..x...x....x..x."),
            (36, "X.......X......."));
        return loops;
    }

    // Muster aus Zeilen (Note, Zeichen je Sechzehntel); kürzere Zeilen wiederholen sich bis zum Ende des Loops.
    private static IReadOnlyList<PadsLoopHit> Pattern(params (int Note, string Pattern)[] rows)
    {
        List<PadsLoopHit> hits = [];
        foreach ((int note, string pattern) in rows)
        {
            for (int step = 0; step < PadsLoop.Steps; step++)
            {
                double velocity = pattern[step % pattern.Length] switch
                {
                    'X' => 1.0,
                    'x' => 0.8,
                    'o' => 0.6,
                    'g' => 0.4,
                    _ => 0.0,
                };
                if (velocity > 0.0)
                {
                    hits.Add(new PadsLoopHit(step, note, velocity));
                }
            }
        }

        return [.. hits.OrderBy(hit => hit.Step).ThenBy(hit => hit.NoteNumber)];
    }

    private static int? LoopIndex(string? factoryKey)
        => factoryKey is { Length: 7 } && factoryKey.StartsWith("loop-", StringComparison.Ordinal)
            && int.TryParse(factoryKey.AsSpan(5), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int number)
            && number >= 1 && number <= Loops.Count
                ? number - 1
                : null;

    // Rechnet einen Loop mit seinem Kit (Stereo, ohne Sends). Was über das Ende hinausklingt, kommt an den Anfang, damit der Loop
    // nahtlos wiederholt; danach Spitze auf 0,8.
    private static PadSample RenderLoop(int index)
    {
        PadsLoop loop = Loops[index];
        int sampleRate = PadsFactorySynth.SampleRate;
        PadsParameters kit = PadsKits.FindByIdentifier(loop.KitIdentifier)?.CreateParameters() ?? PadsKits.Default.CreateParameters();

        // Trocken (ohne Hall- und Delay-Sends): gut zum Zerlegen, Räume kommen später auf die Busse.
        foreach (PadSettings pad in kit.Pads)
        {
            Array.Clear(pad.Sends);
        }

        PadsInstrument pads = new(kit);
        const int block = 256;
        pads.Prepare(sampleRate, block);
        if (pads is ITempoAwareInstrument tempoAware)
        {
            tempoAware.SetTempo(loop.BeatsPerMinute);
        }

        int length = loop.LengthSamples(sampleRate);
        int total = length + sampleRate;
        float[] left = new float[total];
        float[] right = new float[total];
        double samplesPerStep = loop.SamplesPerStep(sampleRate);
        int position = 0;
        void RenderUntil(int until)
        {
            while (position < until)
            {
                int count = Math.Min(block, until - position);
                pads.Render(left.AsSpan(position, count), right.AsSpan(position, count));
                position += count;
            }
        }

        foreach (IGrouping<int, PadsLoopHit> group in loop.Hits.GroupBy(hit => (int)Math.Round(hit.Step * samplesPerStep)).OrderBy(group => group.Key))
        {
            RenderUntil(group.Key);
            foreach (PadsLoopHit hit in group)
            {
                pads.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, hit.NoteNumber, (float)hit.Velocity));
            }
        }

        RenderUntil(total);
        float[] loopLeft = left[..length];
        float[] loopRight = right[..length];
        for (int sample = length; sample < total; sample++)
        {
            loopLeft[sample - length] += left[sample];
            loopRight[sample - length] += right[sample];
        }

        float peak = Math.Max(PadsFactorySynth.PeakOf(loopLeft), PadsFactorySynth.PeakOf(loopRight));
        if (peak > 0f)
        {
            float scale = PadsFactorySynth.Peak / peak;
            for (int sample = 0; sample < length; sample++)
            {
                loopLeft[sample] *= scale;
                loopRight[sample] *= scale;
            }
        }

        return new PadSample(loop.Name, loopLeft, loopRight, sampleRate);
    }
}
