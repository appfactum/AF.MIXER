using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>
/// Die fünf Stil-Beispiele Pop, Elektronisch, Lo-Fi, Funk und Jazz – gebaut wie Stücke des jeweiligen Stils: wenige
/// Spuren, ein Erkennungszeichen je Song (Klavier-Motiv, House-Akkordriff, E-Piano-Schleife, Clavinet und Bläser,
/// Orgel-Thema), Melodien mit Motiven und Pausen statt auf- und abwärts laufender Tonfolgen. Jedes Schlagzeug ist ein
/// Kit von AF Pads mit Grooves je Abschnitt, Fills und Übergängen.
/// </summary>
public static partial class ExampleProjects
{
    // Weitere Pads der Kits (General MIDI).
    private const int PedalHat = 44;
    private const int Ride = 51;
    private const int RideBell = 53;
    private const int Bongo = 60;
    private const int CongaHigh = 62;
    private const int CongaLow = 63;
    private const int Riser = 96;
    private const int Impact = 98;

    // ── Pop: „Morgenlicht“ (C-Dur, 104 BPM) ─────────────────────────────────────────────────────────────────────────
    private static ProjectDocument CreatePop(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 104, keyRoot: 0, isMinor: false);
        builder.Section("intro", "C G Am F");
        builder.Section("verse", "Am F C G Am F C G");
        builder.Section("prechorus", "Dm Em F G");
        builder.Section("chorus", "C G Am F C G F G");
        builder.Section("verse", "Am F C G Am F C G");
        builder.Section("prechorus", "Dm Em F G");
        builder.Section("chorus", "C G Am F C G F G");
        builder.Section("bridge", "F G Em Am");
        builder.Section("chorus", "C G Am F C G F G");
        builder.Section("outro", "F G C C");

        // Schlagzeug: Pop-Kit, Strophe mit Rimshot, Refrain mit Snare und Clap, Fills an jedem Abschnittsende.
        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.pop-radio", "track-red", -8.0);
        drums.SendLevels = [0.12, 0.0];
        builder.Drums(drums, 0, 4, (Kick, "X..............."), (Shaker, "..x...x...x...x."));
        foreach (int verseStart in (int[])[4, 24])
        {
            builder.Drums(drums, verseStart, verseStart + 8, (Kick, "X.....x.X......."), (Rim, "....x.......x..."), (HatClosed, "x.o.x.o.x.o.x.o."));
            builder.Drums(drums, verseStart + 8, verseStart + 12, (Kick, "X.......X.x....."), (Snare, "....x.......x..."), (HatClosed, "x.x.x.x.x.x.x.x."), (Tambourine, "....x.......x..."));
            builder.Drums(drums, verseStart + 11, verseStart + 12, (Snare, "........oxxXRRRR"));
        }

        foreach (int chorusStart in (int[])[16, 36, 48])
        {
            builder.Drums(drums, chorusStart, chorusStart + 8, (Kick, "X.....x.X..x...."), (Snare, "....X.......X..."), (Clap, "....x.......x..."), (HatClosed, "x.x.x.x.x.x.x.o."), (HatOpen, "..............x."));
            builder.Hits(drums, chorusStart, "0:49:0.9");
            PopFill(builder, drums, chorusStart + 7);
        }

        builder.Drums(drums, 44, 48, (Kick, "X..............."), (Snare, "........x......."), (Ride, "x...x...x...x..."));
        PopFill(builder, drums, 47);
        builder.Drums(drums, 56, 59, (Kick, "X.......X......."), (Rim, "....x.......x..."), (Shaker, "..x...x...x...x."));
        builder.Drums(drums, 59, 60, (Kick, "X..............."), (Crash, "X..............."));

        // Bass: Achtel im Refrain, luftig in der Strophe, lange Töne in der Bridge.
        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.MonoSynth, "mono.round-bass", "track-violet", -6.0);
        builder.Riff(bass, 4, 12, "R-----R-R---F---", 28);
        builder.Riff(bass, 12, 16, "R.R.R.R.R.R.R.RO", 28, 0.76);
        builder.Riff(bass, 16, 24, "R.RRR.R.R.RRO.F.", 28);
        builder.Riff(bass, 24, 32, "R-----R-R---F---", 28);
        builder.Riff(bass, 32, 36, "R.R.R.R.R.R.R.RO", 28, 0.76);
        builder.Riff(bass, 36, 44, "R.RRR.R.R.RRO.F.", 28);
        builder.Riff(bass, 44, 48, "R-------F-------", 28, 0.74);
        builder.Riff(bass, 48, 56, "R.RRR.R.R.RRO.F.", 28);
        builder.Riff(bass, 56, 60, "R---------------", 28, 0.7);

        // Klavier trägt den Song; Intro und Schluss gehören seinem Motiv (ein Bogen pro Akkord, die Spitze fällt).
        TrackDefinition piano = builder.ChordTrack("Example_Track_Piano", InstrumentKind.Keys, "piano.bright-pop", "track-blue", -7.0, 62, ChordPattern.PopPiano);
        KeepSections(builder.Project, piano, "verse", "prechorus", "chorus", "bridge");
        piano.SendLevels = [0.22, 0.0];
        const string pianoHook = "0:0.5:E5 0.5:0.5:G5 1:1.5:C6 2.5:1.5:G5 4:0.5:D5 4.5:0.5:G5 5:1.5:B5 6.5:1.5:G5"
            + " 8:0.5:C5 8.5:0.5:E5 9:1.5:A5 10.5:1.5:E5 12:0.5:A4 12.5:0.5:C5 13:3:F5";
        builder.Play(piano, 0, pianoHook);
        builder.Play(piano, 0, "0:4:C3 4:4:G2 8:4:A2 12:4:F2");
        builder.Play(piano, 56, "0:0.5:A4 0.5:0.5:C5 1:3:F5 4:0.5:B4 4.5:0.5:D5 5:3:G5 8:0.5:E5 8.5:0.5:G5 9:7:C6");

        // Juno-Streicher mit Chorus II in Refrain, Bridge und Schluss.
        TrackDefinition strings = builder.ChordTrack("Example_Track_Strings", InstrumentKind.Poly, "poly.juno60-strings-2", "track-teal", -14.0, 67, ChordPattern.Sustain);
        KeepSections(builder.Project, strings, "chorus", "bridge", "outro");
        strings.Pan = -0.2;
        strings.SendLevels = [0.3, 0.0];

        // Melodie wie eine Gesangsstimme: Strophe auf wiederholten Tönen, Vor-Refrain in gleichen Schritten aufwärts,
        // Refrain mit einer fallenden Zeile, die zweimal kommt und dann zur Spitze A5 springt.
        TrackDefinition melody = builder.Melody("Example_Track_Melody", InstrumentKind.Poly, "poly.p5-poly-lead", "track-green", -17.0);
        ShapeWarmLead(melody);
        melody.Effects = [Effect("chorus", ("mix", 25))];
        melody.SendLevels = [0.3, 0.2];
        const string verse = "0.5:0.5:E4 1:0.5:E4 1.5:0.5:E4 2:1:D4 3:1:C4 4.5:0.5:C4 5:0.5:D4 5.5:2.5:E4"
            + " 8.5:0.5:G4 9:0.5:G4 9.5:0.5:G4 10:1:A4 11:1:G4 12.5:0.5:E4 13:0.5:D4 13.5:2.5:D4"
            + " 16.5:0.5:E4 17:0.5:E4 17.5:0.5:E4 18:1:D4 19:1:C4 20.5:0.5:C4 21:0.5:D4 21.5:2.5:E4"
            + " 24.5:0.5:G4 25:0.5:G4 25.5:0.5:A4 26:1:C5 27:1:B4 28.5:0.5:A4 29:0.5:G4 29.5:2.5:G4";
        const string prechorus = "0:1:F4 1:1:A4 2:2:A4 4:1:G4 5:1:B4 6:2:B4 8:1:A4 9:1:C5 10:2:C5 12:1:B4 13:1:D5 14:2:D5";
        const string chorus = "0:1.5:E5 1.5:0.5:D5 2:2:C5 4:1.5:D5 5.5:0.5:C5 6:2:B4 8:1:C5 9:1:E5 10:1.5:A5 11.5:0.5:G5 12:4:F5"
            + " 16:1.5:E5 17.5:0.5:D5 18:2:C5 20:1.5:D5 21.5:0.5:C5 22:2:B4 24:1:A4 25:1:C5 26:2:F5 28:2:E5 30:1.5:D5";
        foreach (int verseBar in (int[])[4, 24])
        {
            builder.Play(melody, verseBar, verse);
            builder.Play(melody, verseBar + 8, prechorus);
        }

        foreach (int chorusBar in (int[])[16, 36, 48])
        {
            builder.Play(melody, chorusBar, chorus);
        }

        builder.Play(melody, 44, "0:3:A4 3:1:G4 4:4:B4 8:3:G4 11:1:E4 12:4:A4");

        ExampleBuilder.LowerHighSections(melody);
        builder.Harmonize(melody);

        // Ausblenden im Schluss: Master-Automation.
        double outroStart = builder.SectionStart(9);
        builder.Project.MasterAutomation.Add(new AutomationLaneDefinition
        {
            TargetKey = RoutingKeys.Volume,
            Points =
            [
                new AutomationPoint { Beat = outroStart, Value = 0.0 },
                new AutomationPoint { Beat = outroStart + 16, Value = -24.0, Shape = AutomationCurveShape.Curve, Tension = 0.4 },
            ],
        });
        return builder.Finish();
    }

    // Pop-Fill über die Toms in der zweiten Hälfte eines Takts.
    private static void PopFill(ExampleBuilder builder, TrackDefinition drums, int bar)
        => builder.Hits(drums, bar, "2.5:48:0.7 2.75:48:0.72 3:45:0.8 3.25:45:0.82 3.5:41:0.9 3.75:41:0.95");

    // ── Elektronisch: „Nachtfahrt“ (a-Moll, 124 BPM) ───────────────────────────────────────────────────────────────
    private static ProjectDocument CreateElectronic(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 124, keyRoot: 9, isMinor: true);
        builder.Section("intro", "Am F C G Am F C G");
        builder.Section("breakdown", "F G Am Am F G E E");
        builder.Section("drop", "Am F C G Am F C G Am F C G Am F C G");
        builder.Section("breakdown", "F G Am Am F G E E");
        builder.Section("drop", "Am F C G Am F C G Am F C G Am F C G");
        builder.Section("outro", "Am F C G Am F C G");
        int[] drops = [16, 40];
        int[] breakdowns = [8, 32];

        // Schlagzeug: Deep-House-Kit; Riser vor jedem Drop, Impact und Becken auf der Eins, Snare-Wirbel als Aufbau.
        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.house-deep", "track-red", -7.0);
        drums.SendLevels = [0.08, 0.0];
        builder.Drums(drums, 0, 4, (Kick, "X...X...X...X..."), (HatClosed, "..x...x...x...x."));
        builder.Drums(drums, 4, 8, (Kick, "X...X...X...X..."), (HatClosed, "..x...x...x...x."), (Shaker, "g.x.g.x.g.x.g.x."), (Clap, "....x.......x..."));
        foreach (int breakdown in breakdowns)
        {
            builder.Drums(drums, breakdown, breakdown + 4, (Clap, "....x.......x..."), (Shaker, "g.x.g.x.g.x.g.x."));
            builder.Drums(drums, breakdown + 4, breakdown + 6, (Kick, "X...X...X...X..."), (Snare, "x...x...x...x..."), (Shaker, "g.x.g.x.g.x.g.x."));
            builder.Drums(drums, breakdown + 6, breakdown + 7, (Kick, "X...X...X...X..."), (Snare, "x.x.x.x.x.x.x.x."));
            builder.Drums(drums, breakdown + 7, breakdown + 8, (Snare, "xxxxxxxxRRRRRRRR"));
            builder.Hits(drums, breakdown + 6, $"0:{Riser}:0.85");
        }

        foreach (int drop in drops)
        {
            builder.Hits(drums, drop, $"0:{Impact}:0.9 0:{Crash}:0.95");
            builder.Drums(drums, drop, drop + 16, (Kick, "X...X...X...X..."), (Clap, "....X.......X..."), (HatOpen, "..x...x...x...x."), (HatClosed, "o.g.o.g.o.g.o.g."), (Shaker, "g.x.g.x.g.x.g.x."));
            builder.Hits(drums, drop + 8, $"0:{Crash}:0.85");
        }

        builder.Drums(drums, 40, 56, (RideBell, "..x...x...x...x."));
        builder.Drums(drums, 56, 63, (Kick, "X...X...X...X..."), (HatOpen, "..x...x...x...x."), (Clap, "....x.......x..."));
        builder.Drums(drums, 63, 64, (Kick, "X..............."), (Crash, "X..............."));

        // Bass: rollender Saw-Bass in den Drops, Acid-Linie kommt im zweiten Drop dazu.
        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.Supersaw, "saw.bass.rolling", "track-violet", -7.0);
        builder.Riff(bass, 4, 8, "..R...R...R...R.", 33, 0.75);
        foreach (int drop in drops)
        {
            builder.Riff(bass, drop, drop + 16, "..R.R.R...R.R.RO", 33);
        }

        builder.Riff(bass, 56, 64, "..R...R...R...R.", 33, 0.75);
        TrackDefinition acid = builder.Melody("Example_Track_Acid", InstrumentKind.MonoSynth, "mono.acid-bass", "track-green", -12.0);
        acid.Pan = 0.15;
        acid.SendLevels = [0.0, 0.2];
        builder.Riff(acid, 40, 56, "R.OR.TR.ORF.SOR.", 45, 0.8);

        // Das Erkennungszeichen: ein synkopiertes House-Akkordriff (Juno-Akkordklang) – im Intro gefiltert allein, in den
        // Drops voll.
        TrackDefinition stabs = builder.ChordTrack("Example_Track_Chords", InstrumentKind.Poly, "poly.ju60-house-chord", "track-amber", -10.0, 64, ChordPattern.HouseRiff);
        KeepSections(builder.Project, stabs, "intro", "drop", "outro");
        stabs.SendLevels = [0.15, 0.25];

        // Arpeggiator auf gehaltenen Akkorden nur in den Breakdowns, mit Hochpass-Aufbau zum Drop.
        TrackDefinition arp = builder.ChordTrack("Example_Track_Arp", InstrumentKind.Supersaw, "saw.pluck.echo", "track-violet", -14.0, 64, ChordPattern.Sustain);
        KeepSections(builder.Project, arp, "breakdown");
        arp.Arpeggiator = new ArpeggiatorDefinition { IsEnabled = true, Mode = 2, RateIndex = 2, Octaves = 2, Gate = 0.55 };
        arp.SendLevels = [0.2, 0.3];
        EffectDefinition buildFilter = Effect("filter", ("type", 1), ("cutoff", 20), ("resonance", 30));
        arp.Effects = [buildFilter];
        AutomationLaneDefinition sweep = new() { TargetKey = RoutingKeys.EffectParameter(buildFilter.Identifier, "cutoff") };
        foreach (int breakdown in breakdowns)
        {
            double end = builder.BarStart(breakdown + 8);
            sweep.Points.Add(new AutomationPoint { Beat = end - 16, Value = 20 });
            sweep.Points.Add(new AutomationPoint { Beat = end - 0.01, Value = 2_500, Shape = AutomationCurveShape.Curve, Tension = 0.6 });
            sweep.Points.Add(new AutomationPoint { Beat = end, Value = 20 });
        }

        arp.AutomationLanes.Add(sweep);

        // Fläche, von der Bassdrum geduckt (Sidechain), mit einem langsamen LFO auf dem Cutoff (Instrument-Regler).
        TrackDefinition pad = builder.ChordTrack("Example_Track_Pad", InstrumentKind.Supersaw, "saw.pad.warm", "track-teal", -15.0, 60, ChordPattern.Sustain);
        KeepSections(builder.Project, pad, "breakdown", "drop");
        pad.InstrumentMacros["cutoff"] = 3_000;
        ModulatorDefinition breath = new() { Name = "LFO 1", Shape = ModulatorShape.Triangle, PeriodBeats = 8.0 };
        breath.Targets.Add(new ModulatorTarget { TargetKey = RoutingKeys.InstrumentMacro("cutoff"), Depth = 0.35 });
        pad.Modulators.Add(breath);
        pad.Effects =
        [
            new EffectDefinition
            {
                Kind = "compressor",
                SidechainSourceIdentifier = drums.Identifier,
                SidechainFilter = SidechainFilter.LowPass,
                Parameters = new() { ["threshold"] = -30, ["ratio"] = 8, ["attack"] = 2, ["release"] = 140, ["makeup"] = 2 },
            },
        ];
        pad.SendLevels = [0.35, 0.0];

        // Im Breakdown eine einzelne gehaltene Linie, die zum Drop zieht.
        TrackDefinition lead = builder.Melody("Example_Track_Lead", InstrumentKind.Supersaw, "saw.pad.shimmer", "track-orange", -16.0);
        lead.SendLevels = [0.4, 0.2];
        foreach (int breakdown in breakdowns)
        {
            builder.Play(lead, breakdown, "0:8:C5 8:8:D5 16:8:E5 24:8:G#4");
        }

        return builder.Finish();
    }

    // ── Lo-Fi: „Regentag“ (d-Moll, 84 BPM) ─────────────────────────────────────────────────────────────────────────
    private static ProjectDocument CreateLoFi(Func<string, string> text)
    {
        const double LaidBackSwing = 58.0;
        ExampleBuilder builder = new(text, tempo: 84, keyRoot: 2, isMinor: true);
        builder.Section("intro", "Dm7 Gm7 Cmaj7 Fmaj7");
        builder.Section("verse", "Dm7 Gm7 Cmaj7 Fmaj7 Bbmaj7 Gm7 A7 A7");
        builder.Section("chorus", "Gm7 A7 Dm7 Dm7 Gm7 A7 Dm7 Dm7");
        builder.Section("verse", "Dm7 Gm7 Cmaj7 Fmaj7 Bbmaj7 Gm7 A7 A7");
        builder.Section("bridge", "Bbmaj7 A7 Gm7 A7");
        builder.Section("chorus", "Gm7 A7 Dm7 Dm7 Gm7 A7 Dm7 Dm7");
        builder.Section("outro", "Dm7 Gm7 Cmaj7 Fmaj7");

        // Schlagzeug: staubiges Lo-Fi-Kit, Boom-Bap mit Swing; im Intro und in der Bridge nur Rim und Hi-Hats.
        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.hiphop-lofi-study", "track-red", -8.0);
        drums.Effects = [Effect("filter", ("type", 0), ("cutoff", 7_000), ("resonance", 0)), Effect("saturation", ("drive", 5), ("character", 0))];
        builder.Drums(drums, 0, 4, (Rim, "....x.......x..."), (HatClosed, "x.o.x.o.x.o.x.o."));
        foreach ((int from, int to) in (ReadOnlySpan<(int, int)>)[(4, 12), (12, 20), (20, 28), (32, 40)])
        {
            builder.Drums(drums, from, to, (Kick, "X......X..X....."), (Snare, "....X.......X..g"), (HatClosed, "x.o.x.o.x.oxx.o."), (HatOpen, "..............x."));
            builder.Hits(drums, to - 1, "3:38:0.5 3.5:38:0.6 3.75:38:0.7");
        }

        builder.Drums(drums, 28, 32, (Rim, "....x.......x..."), (Shaker, "x.g.x.g.x.g.x.g."), (Kick, "X..............."));
        builder.Drums(drums, 40, 44, (Kick, "X......X........"), (Rim, "....x.......x..."), (HatClosed, "x.o.x.o.x.o.x.o."));
        ExampleBuilder.Swing(drums, LaidBackSwing);

        // E-Piano durch Band-Sättigung, Tiefpass und Chorus: der warme, leicht verwaschene Klang.
        TrackDefinition keys = builder.ChordTrack("Example_Track_Keys", InstrumentKind.Keys, "keys.suitcase-tine", "track-teal", -6.0, 60, ChordPattern.LaidBack);
        keys.Effects = [Effect("saturation", ("drive", 8), ("character", 0), ("tone", -2)), Effect("filter", ("type", 0), ("cutoff", 3_200), ("resonance", 10)), Effect("chorus", ("rate", 0.35), ("depth", 6), ("mix", 40))];
        keys.SendLevels = [0.3, 0.0];
        ExampleBuilder.Swing(keys, LaidBackSwing);

        // Sub-Bass mit Pausen; in der Bridge nur Grundtöne.
        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.MonoSynth, "mono.sub-thump", "track-violet", -5.0);
        builder.Riff(bass, 4, 28, "R-----R...F.....", 33);
        builder.Riff(bass, 28, 32, "R---------------", 33, 0.74);
        builder.Riff(bass, 32, 40, "R-----R...F.....", 33);
        builder.Riff(bass, 40, 44, "R---------------", 33, 0.7);
        ExampleBuilder.Swing(bass, LaidBackSwing);

        // Das Motiv: eine kurze Mallet-Figur wie ein Sample, alle zwei Takte wiederholt, beim zweiten Mal mit anderem Ende.
        TrackDefinition melody = builder.Melody("Example_Track_Melody", InstrumentKind.Wavetable, "wave.mallet", "track-amber", -8.0);
        melody.InstrumentMacros["brightness"] = -45;
        melody.SendLevels = [0.35, 0.3];
        const string motif = "0.5:0.5:A4 1:1:D5 2.5:0.5:C5 3:1.5:A4 6:0.5:F4 6.5:1.5:G4";
        const string motifTurn = "0.5:0.5:A4 1:1:D5 2.5:0.5:C5 3:1.5:A4 6:0.5:E4 6.5:1.5:C#4";
        foreach (int start in (int[])[0, 4, 20])
        {
            for (int bar = start; bar < start + (start == 0 ? 4 : 8); bar += 4)
            {
                builder.Play(melody, bar, motif);
                builder.Play(melody, bar + 2, motifTurn);
            }
        }

        builder.Play(melody, 40, motif);

        // Juno-Flöte im Refrain: lange Töne, wenige Schritte.
        TrackDefinition flute = builder.Melody("Example_Track_Flute", InstrumentKind.Poly, "poly.juno60-flute", "track-blue", -12.0);
        flute.Pan = 0.25;
        flute.SendLevels = [0.4, 0.3];
        const string chorus = "0:3:D5 3:1:C5 4:4:C#5 8:3:F5 11:1:E5 12:4:D5 16:3:D5 19:1:C5 20:4:E5 24:8:F5";
        builder.Play(flute, 12, chorus);
        builder.Play(flute, 32, chorus);
        builder.Play(flute, 28, "0:4:F5 4:4:E5 8:4:D5 12:4:E5");
        return builder.Finish();
    }

    // ── Funk: „Groove-Küche“ (e-Moll, 108 BPM) ─────────────────────────────────────────────────────────────────────
    private static ProjectDocument CreateFunk(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 108, keyRoot: 4, isMinor: true);
        builder.Section("intro", "Em7 Em7 A7 A7");
        builder.Section("verse", "Em7 Em7 A7 A7 Em7 Em7 A7 A7");
        builder.Section("chorus", "Cmaj7 D7 Em7 Em7 Cmaj7 D7 B7 B7");
        builder.Section("verse", "Em7 Em7 A7 A7 Em7 Em7 A7 A7");
        builder.Section("chorus", "Cmaj7 D7 Em7 Em7 Cmaj7 D7 B7 B7");
        builder.Section("breakdown", "Em7 Em7 Em7 Em7");
        builder.Section("chorus", "Cmaj7 D7 Em7 Em7 Cmaj7 D7 B7 B7");
        builder.Section("outro", "Em7 Em7 A7 Em7");
        int[] choruses = [12, 28, 40];

        // Schlagzeug: Vintage-Funk-Kit mit Ghost-Notes, Congas im Refrain, Fills vor jedem Refrain.
        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.acoustic-vintage-funk", "track-red", -7.0);
        drums.Effects = [Effect("compressor", ("threshold", -20), ("ratio", 4), ("attack", 15), ("release", 80), ("makeup", 3))];
        drums.SendLevels = [0.1, 0.0];
        const string kick = "X..X..X...X..X..";
        const string snare = "....X..g.g..X..g";
        const string hats = "xoxoxoxoxoxoxox.";
        builder.Drums(drums, 0, 4, (Kick, kick), (Snare, snare), (HatClosed, hats), (HatOpen, "...............x"));
        foreach (int verse in (int[])[4, 20])
        {
            builder.Drums(drums, verse, verse + 8, (Kick, kick), (Snare, snare), (HatClosed, hats), (HatOpen, "...............x"));
            builder.Hits(drums, verse + 7, "2:38:0.7 2.25:38:0.5 2.5:48:0.8 2.75:48:0.7 3:45:0.85 3.25:45:0.75 3.5:41:0.9 3.75:41:0.95");
        }

        foreach (int chorus in choruses)
        {
            builder.Hits(drums, chorus, $"0:{Crash}:0.9");
            builder.Drums(drums, chorus, chorus + 8, (Kick, kick), (Snare, snare), (HatClosed, hats), (HatOpen, "......x........x"), (CongaHigh, "..x..x....x..x.."), (CongaLow, "x.......x.....x."), (Cowbell, "x...x...x...x..."));
        }

        builder.Drums(drums, 36, 40, (Kick, "X..X......X....."), (Snare, "....X..g.g..X.gg"), (HatClosed, "x.x.x.x.x.x.x.x."));
        builder.Drums(drums, 39, 40, (Snare, "........xxXXRRRR"));
        builder.Drums(drums, 48, 51, (Kick, kick), (Snare, snare), (HatClosed, hats));
        builder.Drums(drums, 51, 52, (Kick, "X..............."), (Crash, "X..............."), (Snare, "X..............."));

        // Bass: Oktaven und Septimen, synkopiert; im Breakdown allein mit dem Schlagzeug.
        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.MonoSynth, "mono.funk-pulse", "track-violet", -5.0);
        builder.Riff(bass, 0, 36, "R..RO.R.R.SR.ORF", 28);
        builder.Riff(bass, 36, 40, "R..R.ORSR..RO.SO", 28, 0.9);
        builder.Riff(bass, 40, 51, "R..RO.R.R.SR.ORF", 28);
        builder.Riff(bass, 51, 52, "R---------------", 28);

        // Clavinet: gedämpfte Sechzehntel-Akkorde; setzt im Breakdown aus.
        TrackDefinition clav = builder.ChordTrack("Example_Track_Clav", InstrumentKind.Keys, "keys.funk-clav", "track-amber", -10.0, 62, ChordPattern.Clav16);
        KeepSections(builder.Project, clav, "intro", "verse", "chorus", "outro");
        clav.Pan = -0.3;
        clav.Effects = [Effect("phaser", ("rate", 0.4), ("depth", 50), ("mix", 30))];

        // Orgel hält im Refrain die Akkorde – nur dort, damit die Strophe dem Clavinet gehört.
        TrackDefinition organ = builder.ChordTrack("Example_Track_Organ", InstrumentKind.Organ, "organ.jazz-funk", "track-amber", -15.0, 64, ChordPattern.Sustain);
        KeepSections(builder.Project, organ, "chorus");
        organ.Pan = 0.25;
        organ.SendLevels = [0.15, 0.0];

        // Bläser-Riffs im Refrain (erste Hälfte über Cmaj7 D7 Em7 Em7, zweite über Cmaj7 D7 B7 B7).
        TrackDefinition brass = builder.Melody("Example_Track_Brass", InstrumentKind.Poly, "poly.obx-fat-brass", "track-orange", -10.0);
        brass.InstrumentMacros["brightness"] = -25;
        brass.Pan = 0.15;
        brass.SendLevels = [0.25, 0.15];
        const string riffHome = "0:0.25:G5 0.5:0.25:G5 0.75:0.5:E5 1.5:0.5:G5 2.5:0.25:A5 2.75:0.75:B5 4:0.25:A5 4.5:0.25:A5 4.75:0.5:F#5 5.5:0.5:A5 6.5:1.5:E5 8:0.25:G5 8.5:0.25:G5 8.75:0.5:E5 9.5:0.5:G5 10.5:0.25:A5 10.75:0.75:B5 12:0.5:E5 12.5:0.5:G5 13:1:B5 14:1:A5 15:1:G5";
        const string riffTurn = "0:0.25:G5 0.5:0.25:G5 0.75:0.5:E5 1.5:0.5:G5 2.5:0.25:A5 2.75:0.75:B5 4:0.25:A5 4.5:0.25:A5 4.75:0.5:F#5 5.5:0.5:A5 6.5:1.5:E5 8:0.25:F#5 8.5:0.25:F#5 8.75:0.5:D#5 9.5:0.5:F#5 10.5:0.25:A5 10.75:0.75:B5 12:0.5:D#5 12.5:0.5:F#5 13:1:B5 14:1:A5 15:1:F#5";
        foreach (int chorus in choruses)
        {
            builder.Play(brass, chorus, riffHome);
            builder.Play(brass, chorus + 4, riffTurn);
        }

        builder.Play(brass, 48, "0:0.25:E5 0.5:0.25:E5 0.75:0.5:G5 1.5:0.5:B5 2.5:5.5:E6");
        ExampleBuilder.LowerHighSections(brass);
        builder.Harmonize(brass);

        return builder.Finish();
    }

    // ── Jazz: „Spätvorstellung“ (F-Dur, 132 BPM, Swing) ─────────────────────────────────────────────────────────────
    private static ProjectDocument CreateJazz(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 132, keyRoot: 5, isMinor: false);
        builder.Section("intro", "Gm7 C7 Fmaj7 Fmaj7");
        builder.Section("verse", "Gm7 C7 Fmaj7 Dm7 Gm7 C7 Am7 D7");
        builder.Section("verse", "Gm7 C7 Fmaj7 Dm7 Bbmaj7 C7 Fmaj7 Fmaj7");
        builder.Section("chorus", "Am7 D7 Gm7 C7 Am7 D7 Gm7 C7");
        builder.Section("bridge", "Gm7 C7 Fmaj7 Dm7 Gm7 C7 Fmaj7 Fmaj7");
        builder.Section("verse", "Gm7 C7 Fmaj7 Dm7 Bbmaj7 C7 Fmaj7 Fmaj7");
        builder.Section("outro", "Gm7 C7 Fmaj7 Fmaj7");

        // Orgel-Trio: Melodie auf der Tonrad-Orgel, Klavier begleitet im Charleston, Bass läuft, Hi-Hat-Pedal auf 2 und 4.
        TrackDefinition organ = builder.Melody("Example_Track_Organ", InstrumentKind.Organ, "organ.jazz-trio", "track-amber", -6.0);
        organ.SendLevels = [0.2, 0.0];

        // Swing-Achtel: die zweite Achtel jeder Zählzeit liegt auf der dritten Triole (0,67).
        const string head = "0:0.67:D5 0.67:0.33:F5 1:1:A5 2:0.67:G5 2.67:1.33:F5 4:0.67:E5 4.67:0.33:G5 5:1:Bb5 6:0.67:A5 6.67:1.33:G5 8:3:A5 11:0.67:C5 11.67:0.33:D5 12:0.67:F5 12.67:0.33:E5 13:1:D5 14:2:A4";
        const string headEnd = "0:0.67:D5 0.67:0.33:F5 1:1:A5 2:0.67:G5 2.67:1.33:F5 4:0.67:E5 4.67:0.33:G5 5:1:Bb5 6:0.67:A5 6.67:1.33:G5 8:1:A5 9:1:F5 10:0.67:E5 10.67:0.33:D5 11:1:C5 12:4:F5";
        const string bridge = "0:0.67:E5 0.67:0.33:G5 1:1:C6 2:1:B5 3:1:A5 4:0.67:F#5 4.67:0.33:A5 5:1:C6 6:2:A5 8:0.67:D5 8.67:0.33:F5 9:1:Bb5 10:1:A5 11:1:G5 12:0.67:E5 12.67:0.33:G5 13:1:Bb5 14:2:G5";
        builder.Play(organ, 4, head);
        builder.Play(organ, 8, "0:0.67:D5 0.67:0.33:F5 1:1:A5 2:0.67:G5 2.67:1.33:F5 4:0.67:E5 4.67:0.33:G5 5:1:Bb5 6:0.67:A5 6.67:1.33:G5 8:1:E5 9:1:G5 10:2:C5 12:0.67:F#5 12.67:0.33:A5 13:1:C6 14:2:A5");
        builder.Play(organ, 12, head);
        builder.Play(organ, 16, headEnd);
        builder.Play(organ, 20, bridge);
        builder.Play(organ, 24, bridge);
        builder.Play(organ, 36, head);
        builder.Play(organ, 40, headEnd);
        builder.Play(organ, 44, "0:2:Bb5 2:2:A5 4:2:G5 6:2:E5 8:8:F5");

        // Vibraphon (AF Wave) improvisiert über die zweite A-Runde (Solo-Chorus), die Orgel macht Pause.
        TrackDefinition vibes = builder.Melody("Example_Track_Vibes", InstrumentKind.Wavetable, "wave.mallet", "track-teal", -7.5);
        vibes.InstrumentMacros["brightness"] = -45;
        vibes.Pan = -0.3;
        vibes.SendLevels = [0.35, 0.0];
        builder.Play(vibes, 28, "0:0.67:A4 0.67:0.33:Bb4 1:0.67:D5 1.67:0.33:F5 2:1:E5 3:0.67:D5 3.67:0.33:C5 4:2:E5 6:0.67:G5 6.67:0.33:F5 7:1:E5"
            + " 8:0.67:A5 8.67:0.33:G5 9:0.67:F5 9.67:0.33:E5 10:1:D5 11:1:F5 12:0.67:E5 12.67:0.33:C5 13:1:A4 14:2:C5");
        builder.Play(vibes, 32, "0:0.67:D5 0.67:0.33:F5 1:1:A5 2:0.67:G5 2.67:0.33:F5 3:1:D5 4:0.67:E5 4.67:0.33:G5 5:1:Bb5 6:2:G5"
            + " 8:0.67:A5 8.67:0.33:F5 9:0.67:E5 9.67:0.33:C5 10:2:A4 12:4:F5");

        // Klavier: Charleston-Comping, im Intro und Schluss liegende Akkorde.
        TrackDefinition piano = builder.ChordTrack("Example_Track_Piano", InstrumentKind.Keys, "keys.chamber-grand", "track-blue", -9.0, 60, ChordPattern.Charleston);
        piano.Pan = 0.25;
        piano.SendLevels = [0.3, 0.0];

        // Laufender Bass in Vierteln, im Intro nur Grundtöne.
        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.MonoSynth, "mono.smooth-bass", "track-violet", -5.0);
        builder.Riff(bass, 0, 4, "R-------F-------", 29, 0.75);
        builder.Walk(bass, 4, 44, 29);
        builder.Riff(bass, 44, 48, "R-------F-------", 29, 0.72);

        // Schlagzeug: Das Hi-Hat-Pedal trägt den Swing auf 2 und 4, jeden zweiten Takt mit einem leisen Auftakt auf der
        // dritten Triole; dazu leise Bassdrum und Snare-Kommentare. Kein durchlaufendes Ride.
        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.acoustic-jazz", "track-red", -9.0);
        drums.SendLevels = [0.15, 0.0];
        for (int bar = 0; bar < 48; bar++)
        {
            bool isSoft = bar < 4 || bar >= 44;
            double pedal = isSoft ? 0.8 : 1.0;
            builder.Hits(drums, bar, FormattableString.Invariant($"1:{PedalHat}:{pedal} 3:{PedalHat}:{pedal} 0:{Kick}:0.24 2:{Kick}:0.22"));
            if (!isSoft && bar % 2 == 0)
            {
                builder.Hits(drums, bar, $"3.67:{PedalHat}:0.5");
            }

            if (!isSoft && bar % 4 == 3)
            {
                builder.Hits(drums, bar, $"2.67:{Snare}:0.36 3.67:{Snare}:0.48");
            }
            else if (!isSoft && bar % 2 == 1)
            {
                builder.Hits(drums, bar, $"3.67:{Snare}:0.28");
            }
        }

        builder.Hits(drums, 4, $"0:{Crash}:0.7");
        builder.Hits(drums, 28, $"0:{Crash}:0.75");
        builder.Hits(drums, 36, $"0:{Crash}:0.75");
        builder.Hits(drums, 47, $"0:{Crash}:0.6");
        builder.Project.ReturnBuses[0].Effects = [Effect("reverb", ("size", 50), ("decay", 1.8), ("damping", 20), ("preDelay", 10), ("lowCut", 250), ("mix", 100))];
        return builder.Finish();
    }
}
