using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>Entwürfe für drei weitere Beispielprojekte: Techno, Country und Klassik mit elektronischem Einschlag.</summary>
public static partial class ExampleProjects
{
    /// <summary>Erzeugt einen Entwurf (techno1 … klassik3).</summary>
    public static ProjectDocument CreateCandidate(string name)
    {
        ProjectDocument project = createCandidate(name);
        (double masterGain, double lift, (string Track, double Decibels)[] trims) = name switch
        {
            "techno1" => (0.0, 2.5, [("Kick", -5.5), ("Bass", 10), ("Drums", -3), ("Riff", 3.5), ("Pad", 7), ("Stab", 12.5), ("Siren", 1.5), ("Theme", 6.5)]),
            "techno2" => (0.0, 2.5, [("Kick", -5), ("Bass", 4), ("Drums", -3), ("Acid", 0), ("Chords", 3.5), ("Hymn", 4), ("Pad", 3)]),
            "techno3" => (0.0, 2.5, [("Kick", -7.5), ("Bass", 5), ("Drums", -3), ("Hoover", 5.5), ("Pad", 5), ("Siren", 1), ("Stab", 3.5), ("Theme", 9.5)]),
            "country1" => (-2.0, 0.0, [("Bass", -3), ("Drums", 0.5), ("Fiddle", -2), ("Guitar", 1.5), ("Harmonica", 3), ("Telecaster", -2.5)]),
            "country2" => (-2.5, 0.0, [("Bass", -3), ("Drums", 1.5), ("Fiddle", -2.5), ("Guitar", 2), ("Harmonica", 3), ("Piano", 5.5), ("Strings", 1)]),
            "country3" => (-3.0, 0.0, [("Bass", -3.5), ("Drums", 0.5), ("Fiddle", -0.5), ("Guitar", 2), ("Harmonica", 3), ("Banjo", -3)]),
            "klassik1" => (-1.0, 0.0, [("Piano", 2), ("Violins", -4), ("Spiccato", 3), ("Sub", 0.5), ("Sequence", 5), ("Pulse", 1)]),
            "klassik2" => (-2.0, 0.0, [("Violin", -1.5), ("Strings", -3.5), ("Sequence", 5), ("Pizzicato", 1.5), ("Breakbeat", -2)]),
            _ => (-2.0, 0.0, new (string Track, double Decibels)[] { ("Violins", -4), ("Strings", -1.5), ("Glass", 8), ("Beat", 2), ("Sub", -1), ("Piano", 1) }),
        };
        foreach ((string trackName, double decibels) in trims)
        {
            project.Tracks.Single(track => track.Name == trackName).VolumeDecibels += decibels;
        }

        project.MasterEffects.Single(effect => effect.Kind == "limiter").Parameters["inputGain"] += masterGain;
        if (lift > 0.0)
        {
            new SongProducer(project, same).Lift(lift);
            holdBreath(project, lift / 2.0);
        }

        return project;
    }

    // Der letzte Schlag vor jedem Drop bleibt fast leer: Nach der Stille trifft die Eins umso härter.
    private static void holdBreath(ProjectDocument project, double reduction)
    {
        AutomationLaneDefinition lane = project.MasterAutomation.Single(candidate => candidate.TargetKey == RoutingKeys.Volume);
        foreach (SongSection section in project.Sections.Where(section => section.KindKey == "drop"))
        {
            double drop = section.StartBeat;
            lane.Points.RemoveAll(point => point.Beat > drop - 1.0 && point.Beat < drop);
            lane.Points.Add(new AutomationPoint { Beat = drop - 1.0, Value = -reduction });
            lane.Points.Add(new AutomationPoint { Beat = drop - 0.9, Value = -32.0 });
            lane.Points.Add(new AutomationPoint { Beat = drop - 0.02, Value = -32.0 });
        }

        lane.Points.Sort(static (first, second) => first.Beat.CompareTo(second.Beat));
    }

    private static ProjectDocument createCandidate(string name) => name switch
    {
        "techno1" => createPressureWave(),
        "techno2" => createZeroPoint(),
        "techno3" => createSteelHeart(),
        "country1" => createDustyRoad(),
        "country2" => createBlueRidge(),
        "country3" => createBarnDance(),
        "klassik1" => createSilentMachine(),
        "klassik2" => createClockwork(),
        _ => createNightGarden(),
    };

    private static string same(string key) => key;

    // ── Techno: gemeinsames Gerüst ───────────────────────────────────────────────────────────────────────────

    // intro 8, verse 8, breakdown 8, prechorus 8 (Build-up), drop 16, breakdown 4, prechorus 4, drop 16, outro 8.
    private static ExampleBuilder technoForm(double tempo, int key, string groove, string theme, string drop)
    {
        ExampleBuilder builder = new(same, tempo, key, isMinor: true);
        string repeat(string chords, int times) => string.Join(' ', Enumerable.Repeat(chords, times));
        builder.Section("intro", repeat(groove, 8));
        builder.Section("verse", repeat(groove, 8));
        builder.Section("breakdown", repeat(theme, 2));
        builder.Section("prechorus", repeat(theme, 2));
        builder.Section("drop", repeat(drop, 4));
        builder.Section("breakdown", theme);
        builder.Section("prechorus", theme);
        builder.Section("drop", repeat(drop, 4));
        builder.Section("outro", repeat(groove, 8));
        return builder;
    }

    // Kick auf eigener Spur: nur Druck, kein Hall. In den letzten Takten der Build-ups schweigt sie.
    private static TrackDefinition technoKick(ExampleBuilder builder, string kit, double volume)
    {
        TrackDefinition kick = builder.Melody("Kick", InstrumentKind.Pads, kit, "track-red", volume);
        builder.Drums(kick, 0, 16, (Kick, "X...X...X...X..."));
        builder.Drums(kick, 24, 28, (Kick, "X...X...X...X..."));
        builder.Drums(kick, 32, 47, (Kick, "X...X...X...X..."));
        builder.Drums(kick, 47, 48, (Kick, "X...X...X...X.X."));
        builder.Drums(kick, 56, 71, (Kick, "X...X...X...X..."));
        builder.Drums(kick, 71, 80, (Kick, "X...X...X...X..."));
        return kick;
    }

    private static TrackDefinition technoPercussion(ExampleBuilder builder, string kit, double volume, string closed, string ride)
    {
        TrackDefinition drums = builder.Melody("Drums", InstrumentKind.Pads, kit, "track-orange", volume);
        builder.Drums(drums, 0, 4, (HatClosed, closed));
        builder.Drums(drums, 4, 16, (HatClosed, closed), (HatOpen, "..X...X...X...X."));
        builder.Drums(drums, 8, 16, (Clap, "....X.......X..."), (Shaker, "o.oxo.oxo.oxo.ox"));
        builder.Drums(drums, 20, 24, (HatClosed, "x.x.x.x.x.x.x.x."));
        builder.AcceleratingRoll(drums, 24, 8, Snare, 1.0);
        builder.Drums(drums, 24, 30, (HatClosed, closed));
        foreach ((int from, int to) in (ReadOnlySpan<(int, int)>)[(32, 48), (56, 72)])
        {
            builder.Drums(drums, from, to, (HatClosed, closed), (HatOpen, "..X...X...X...X."), (Clap, "....X.......X..."), (Shaker, "x.xXx.xXx.xXx.xX"));
            builder.Drums(drums, from + 8, to, (51, ride));
            builder.Drums(drums, from + 7, from + 8, (Snare, "........x.x.xxxx"));
            builder.Drums(drums, from, from + 1, (Crash, "X..............."), (Impact, "X..............."));
            builder.Drums(drums, from + 8, from + 9, (Crash, "X..............."));
        }

        builder.AcceleratingRoll(drums, 52, 4, Snare, 1.0);
        builder.Hits(drums, 28, "0:96:0.9");
        builder.Hits(drums, 53, "0:96:0.9");
        builder.Hits(drums, 48, "0:97:0.8");
        builder.Hits(drums, 16, "0:97:0.8 0:49:0.8");
        builder.Drums(drums, 72, 80, (HatClosed, closed), (HatOpen, "..X...X...X...X."));
        return drums;
    }

    // Gemeinsamer Druck: Kick mit Sättigung und Punch, alles andere duckt sich im Takt der Kick.
    private static void technoPower(SongProducer song, double kickDrive, double inputGain, double glue, double warmth)
    {
        SongProducer.Chain(song.Track("Kick"), 0.0,
            Effect("saturation", ("drive", kickDrive), ("character", 0), ("output", -2)),
            Effect("eq", ("lowCut", 38), ("lowFrequency", 60), ("lowGain", -1), ("midFrequency", 115), ("midGain", 5), ("highFrequency", 4_000), ("highGain", 5)),
            Effect("compressor", ("threshold", -18), ("ratio", 4), ("attack", 22), ("release", 80), ("makeup", 4)));
        TrackDefinition drums = song.Track("Drums");
        SongProducer.Chain(drums, 0.0, Effect("eq", ("lowCut", 170), ("midFrequency", 500), ("midGain", -2), ("highFrequency", 9_000), ("highGain", 4)), Effect("compressor", ("threshold", -28), ("ratio", 5), ("attack", 8), ("release", 70), ("makeup", 9), ("mix", 55)), Effect("saturation", ("drive", 7), ("output", -2)), pump(25, 35));
        SongProducer.Sends(drums, 0.08, 0.02);
        song.Master(1, 3, glue, inputGain, warmth);
        song.BuildUps(100, 24, "drop", noise: 45, wash: 60);
    }

    // Tiefer Sechzehntel-Bass zwischen den Kicks.
    private static TrackDefinition rumble(ExampleBuilder builder, string preset, InstrumentKind kind, double volume, string pattern, int lowest)
    {
        TrackDefinition bass = builder.Melody("Bass", kind, preset, "track-violet", volume);
        builder.Riff(bass, 4, 16, pattern, lowest, 0.9);
        builder.Riff(bass, 32, 48, pattern, lowest, 0.95);
        builder.Riff(bass, 56, 72, pattern, lowest, 0.95);
        builder.Riff(bass, 72, 76, pattern, lowest, 0.85);
        return bass;
    }

    // Aufsteigende Sirene über den Build-up: gehaltene Töne, je Takt höher.
    private static void climb(ExampleBuilder builder, TrackDefinition track, int bar, int bars, int firstNote, int[] steps)
    {
        for (int index = 0; index < bars; index++)
        {
            int note = firstNote + steps[index % steps.Length] + (12 * (index / steps.Length));
            string pattern = index < bars / 2 ? "R.R.R.R.R.R.R.R." : index < bars - 1 ? "RRRRRRRRRRRRRRRR" : "RRRRRRRRRRRR....";
            for (int step = 0; step < 16; step++)
            {
                if (pattern[step] == 'R')
                {
                    builder.Hits(track, bar + index, FormattableString.Invariant($"{step * 0.25}:{note}:{0.55 + (0.4 * index / bars)}"));
                }
            }
        }
    }

    // ── Techno 1: „Druckwelle“ – Peak-Time mit Big-Room-Riff ────────────────────────────────────────────────
    private static ProjectDocument createPressureWave()
    {
        ExampleBuilder builder = technoForm(136, 7, "Gm", "Gm Eb Bb F", "Gm Gm Eb F");
        technoKick(builder, "pads.techno-peak-time", -5.0);
        technoPercussion(builder, "pads.techno-peak-time", -13.0, "x.xxx.xxx.xxx.xx", "o.g.o.g.o.g.o.g.");
        rumble(builder, "mono.driven-bass", InstrumentKind.MonoSynth, -8.0, "..RR..RR..RR..RO", 31);

        // Minimal: ein einziger Akkord-Stich, der sich durch das ganze Stück zieht.
        TrackDefinition stab = builder.Melody("Stab", InstrumentKind.Supersaw, "saw.chords.dark", "track-amber", -13.0);
        foreach (int bar in Enumerable.Range(8, 8).Concat(Enumerable.Range(40, 8)).Concat(Enumerable.Range(72, 8)))
        {
            builder.Play(stab, bar, "0.75:0.2:G3 1.5:0.2:G3 2.75:0.2:Bb3");
        }

        builder.Harmonize(stab);

        // EDM-Drehung: das Riff der Drops.
        TrackDefinition riff = builder.Melody("Riff", InstrumentKind.Supersaw, "saw.lead.festival", "track-green", -10.0);
        const string hook = "0:0.4:G4 0.75:0.2:G4 1:0.4:Bb4 1.75:0.2:G4 2:0.4:D5 2.75:0.2:C5 3:0.45:Bb4 3.5:0.4:F4"
            + " 4:0.4:G4 4.75:0.2:G4 5:0.4:Bb4 5.75:0.2:C5 6:0.4:D5 6.75:0.2:F5 7:0.9:D5"
            + " 8:0.4:Eb5 8.75:0.2:Eb5 9:0.4:D5 9.75:0.2:Bb4 10:0.4:G4 10.75:0.2:Bb4 11:0.45:D5 11.5:0.4:Bb4"
            + " 12:0.4:C5 12.75:0.2:C5 13:0.4:A4 13.75:0.2:F4 14:0.4:A4 14.75:0.2:C5 15:0.9:F5";
        foreach (int bar in (int[])[32, 36, 40, 44, 56, 60, 64, 68])
        {
            builder.Play(riff, bar, hook);
        }

        builder.Harmonize(riff);

        TrackDefinition pad = builder.ChordTrack("Pad", InstrumentKind.Supersaw, "saw.pad.dark", "track-teal", -14.0, 60, ChordPattern.Sustain);
        KeepSections(builder.Project, pad, "breakdown", "prechorus", "drop");

        // Das Thema im Breakdown nimmt das Riff in langen Tönen vorweg.
        TrackDefinition theme = builder.Melody("Theme", InstrumentKind.Supersaw, "saw.lead.soft", "track-blue", -12.0);
        const string call = "0:3:G4 3:1:Bb4 4:3:D5 7:1:Bb4 8:2:D5 10:2:F5 12:3:C5 15:1:A4";
        foreach (int bar in (int[])[16, 20, 24, 28, 48, 52])
        {
            builder.Play(theme, bar, call);
        }

        TrackDefinition siren = builder.Melody("Siren", InstrumentKind.Supersaw, "saw.pluck.short", "track-amber", -15.0);
        climb(builder, siren, 24, 8, 67, [0, 3, 5, 7]);
        climb(builder, siren, 52, 4, 67, [0, 3, 5, 7]);
        ProjectDocument project = builder.Finish();

        SongProducer song = new(project, same);
        song.Hall(82, 3.2, 20);
        song.Echo(6, 45, 6_000);
        technoPower(song, 16, 15, 5, 6);
        SongProducer.Chain(song.Track("Bass"), 0.0, [Effect("overdrive", ("drive", 16), ("character", 1), ("level", -6)), Effect("eq", ("lowCut", 34), ("midFrequency", 700), ("midGain", 3), ("highCut", 5_000)), pump(100, 30)]);
        SongProducer.Chain(stab, 0.0, clean(180, -2, 2), pump(80, 45));
        SongProducer.Sends(stab, 0.3, 0.35);
        SongProducer.Chain(riff, 0.0, Effect("saturation", ("drive", 9), ("character", 0), ("output", -3)), clean(210, -2, 2), pump(85, 40));
        SongProducer.Sends(riff, 0.2, 0.12);
        EffectDefinition opening = lowPass(14_000, 20);
        SongProducer.Chain(pad, 0.0, clean(200, -2, 4), opening, widen(40, 5), pump(90, 55));
        song.BySection(pad, opening, "cutoff", 14_000, 16, ("breakdown", 1_600), ("prechorus", 5_000));
        SongProducer.Sends(pad, 0.4, 0.0);
        SongProducer.Chain(theme, 0.0, clean(220, -1, 2), widen(35));
        SongProducer.Sends(theme, 0.45, 0.3);
        SongProducer.Chain(siren, 0.0, clean(300, 0, 0), widen(30));
        SongProducer.Sends(siren, 0.35, 0.3);
        return project;
    }

    // ── Techno 2: „Nullpunkt“ – hypnotisch, Acid, melodischer Drop ───────────────────────────────────────────
    private static ProjectDocument createZeroPoint()
    {
        ExampleBuilder builder = technoForm(130, 9, "Am", "Am F C G", "Am F C G");
        technoKick(builder, "pads.techno-berlin", -5.0);
        technoPercussion(builder, "pads.techno-berlin", -13.0, "xoXoxoXoxoXoxoXo", "..o...o...o...o.");
        rumble(builder, "mono.sine-sub", InstrumentKind.MonoSynth, -7.0, "..R-..R-..R-..R-", 33);

        // Die Acid-Linie läuft fast durch; ihr Filter erzählt die Geschichte.
        TrackDefinition acid = builder.Melody("Acid", InstrumentKind.MonoSynth, "mono.acid-bass", "track-green", -10.0);
        const string line = "0:0.2:A2 0.25:0.2:A2 0.5:0.45:A3 1:0.2:C3 1.25:0.2:A2 1.75:0.45:G3 2.25:0.2:A2 2.5:0.2:E3 3:0.2:A2 3.25:0.45:D3 3.75:0.2:C3";
        foreach (int bar in Enumerable.Range(4, 12).Concat(Enumerable.Range(24, 7)).Concat(Enumerable.Range(40, 8)).Concat(Enumerable.Range(52, 3)).Concat(Enumerable.Range(64, 14)))
        {
            builder.Play(acid, bar, line);
        }

        acid.AutomationLanes.Add(new AutomationLaneDefinition
        {
            TargetKey = RoutingKeys.InstrumentMacro("cutoff"),
            Points =
            [
                new AutomationPoint { Beat = 16, Value = 260 },
                new AutomationPoint { Beat = 64, Value = 1_300 },
                new AutomationPoint { Beat = 96, Value = 300 },
                new AutomationPoint { Beat = 124, Value = 4_500 },
                new AutomationPoint { Beat = 160, Value = 900 },
                new AutomationPoint { Beat = 192, Value = 2_600 },
                new AutomationPoint { Beat = 208, Value = 400 },
                new AutomationPoint { Beat = 222, Value = 5_000 },
                new AutomationPoint { Beat = 256, Value = 1_500 },
                new AutomationPoint { Beat = 288, Value = 3_200 },
                new AutomationPoint { Beat = 312, Value = 300 },
            ],
        });

        // EDM-Drehung: gezupfte Hymne in den Drops, im Breakdown allein.
        TrackDefinition hymn = builder.Melody("Hymn", InstrumentKind.Supersaw, "saw.pluck.wide", "track-amber", -9.0);
        const string melody = "0:0.7:E5 0.75:0.7:C5 1.5:0.45:A4 2:0.7:B4 2.75:0.7:C5 3.5:0.45:E5"
            + " 4:0.7:F5 4.75:0.7:C5 5.5:0.45:A4 6:0.7:C5 6.75:0.7:F5 7.5:0.45:E5"
            + " 8:0.7:G5 8.75:0.7:E5 9.5:0.45:C5 10:0.7:D5 10.75:0.7:E5 11.5:0.45:G5"
            + " 12:0.7:D5 12.75:0.7:B4 13.5:0.45:G4 14:0.7:A4 14.75:0.7:B4 15.5:0.45:D5";
        foreach (int bar in (int[])[16, 20, 24, 28, 32, 36, 40, 44, 48, 52, 56, 60, 64, 68])
        {
            builder.Play(hymn, bar, melody);
        }

        builder.Harmonize(hymn, 1);
        TrackDefinition chords = builder.ChordTrack("Chords", InstrumentKind.Supersaw, "saw.chords.wide", "track-teal", -12.0, 62, ChordPattern.Offbeat);
        KeepSections(builder.Project, chords, "drop");
        TrackDefinition pad = builder.ChordTrack("Pad", InstrumentKind.Supersaw, "saw.pad.strings", "track-blue", -14.0, 60, ChordPattern.Sustain);
        KeepSections(builder.Project, pad, "breakdown", "prechorus", "drop");
        ProjectDocument project = builder.Finish();

        SongProducer song = new(project, same);
        song.Hall(86, 3.6, 24);
        song.Echo(6, 50, 5_500);
        technoPower(song, 14, 15, 4, 5);
        SongProducer.Chain(song.Track("Bass"), 0.0, [Effect("saturation", ("drive", 18), ("character", 1), ("output", -5)), Effect("eq", ("lowCut", 32), ("midFrequency", 500), ("midGain", 4), ("highCut", 4_000)), pump(90, 35)]);
        SongProducer.Chain(acid, 0.0, Effect("overdrive", ("drive", 20), ("character", 0), ("level", -8)), clean(130, -2, 1), pump(50, 40));
        SongProducer.Sends(acid, 0.12, 0.28);
        SongProducer.Chain(hymn, 0.0, clean(230, -2, 3), widen(30), pump(60, 45));
        SongProducer.Sends(hymn, 0.32, 0.34);
        SongProducer.Chain(chords, 0.0, clean(200, -2, 3), pump(90, 45));
        SongProducer.Sends(chords, 0.25, 0.1);
        EffectDefinition chopper = Effect("tremolo", ("sync", 2), ("depth", 0), ("shape", 0), ("smooth", 25), ("stereo", 40));
        SongProducer.Chain(pad, 0.0, clean(200, -2, 4), chopper, pump(85, 60));
        song.BySection(pad, chopper, "depth", 0, 8, ("prechorus", 85));
        SongProducer.Sends(pad, 0.42, 0.0);
        return project;
    }

    // ── Techno 3: „Stahlherz“ – hart und schnell, Rave-Hoover ──────────────────────────────────────────────
    private static ProjectDocument createSteelHeart()
    {
        ExampleBuilder builder = technoForm(142, 5, "Fm", "Fm Db Ab Eb", "Fm Fm Db Eb");
        technoKick(builder, "pads.techno-industrial", -4.0);
        technoPercussion(builder, "pads.techno-industrial", -13.0, "xxxxxxxxxxxxxxxx", "o...o...o...o...");
        rumble(builder, "mono.driven-bass", InstrumentKind.MonoSynth, -8.0, ".RRR.RRR.RRR.RRO", 29);

        TrackDefinition hoover = builder.Melody("Hoover", InstrumentKind.Rack, "rack.rave-hoover", "track-green", -11.0);
        const string rave = "0:0.7:F4 0.75:0.7:F4 1.5:0.45:Ab4 2:0.7:F4 2.75:0.45:Eb4 3.25:0.7:C4 4:0.7:F4 4.75:0.7:F4 5.5:0.45:Ab4 6:0.95:Bb4 7:0.45:C5 7.5:0.45:Ab4"
            + " 8:0.7:Db5 8.75:0.7:C5 9.5:0.45:Ab4 10:0.7:F4 10.75:0.45:Ab4 11.25:0.7:C5 12:0.7:Bb4 12.75:0.7:G4 13.5:0.45:Eb4 14:0.95:G4 15:0.95:Bb4";
        foreach (int bar in (int[])[32, 36, 40, 44, 56, 60, 64, 68])
        {
            builder.Play(hoover, bar, rave);
        }

        TrackDefinition stab = builder.ChordTrack("Stab", InstrumentKind.Supersaw, "saw.chords.hard", "track-amber", -11.0, 60, ChordPattern.HouseRiff);
        KeepSections(builder.Project, stab, "verse", "drop");
        TrackDefinition pad = builder.ChordTrack("Pad", InstrumentKind.Supersaw, "saw.pad.fifths", "track-teal", -14.0, 58, ChordPattern.Sustain);
        KeepSections(builder.Project, pad, "breakdown", "prechorus", "drop");
        TrackDefinition theme = builder.Melody("Theme", InstrumentKind.Supersaw, "saw.lead.anthem", "track-blue", -13.0);
        foreach (int bar in (int[])[16, 20, 24, 28, 48, 52])
        {
            builder.Play(theme, bar, "0:1.5:C5 1.5:0.5:Bb4 2:2:Ab4 4:1.5:F4 5.5:0.5:Ab4 6:2:Db5 8:1.5:C5 9.5:0.5:Bb4 10:1:Ab4 11:1:C5 12:3:Bb4 15:1:G4");
        }

        foreach (int bar in (int[])[64, 68])
        {
            builder.Play(theme, bar, "0:1.5:C5 1.5:0.5:Bb4 2:2:Ab4 4:1.5:F4 5.5:0.5:Ab4 6:2:C5 8:1.5:Db5 9.5:0.5:C5 10:1:Ab4 11:1:F4 12:3:Bb4 15:1:G4");
        }

        TrackDefinition siren = builder.Melody("Siren", InstrumentKind.Supersaw, "saw.pluck.short", "track-amber", -15.0);
        climb(builder, siren, 24, 8, 65, [0, 3, 7, 8]);
        climb(builder, siren, 52, 4, 65, [0, 3, 7, 8]);
        ProjectDocument project = builder.Finish();

        SongProducer song = new(project, same);
        song.Room(2, 1.8, 12);
        song.Echo(3, 48, 5_000);
        technoPower(song, 24, 16, 6, 8);
        SongProducer.Chain(song.Track("Bass"), 0.0, [Effect("overdrive", ("drive", 24), ("character", 1), ("level", -8)), Effect("eq", ("lowCut", 34), ("midFrequency", 800), ("midGain", 3), ("highCut", 5_500)), pump(100, 25)]);
        SongProducer.Chain(hoover, 0.0, Effect("saturation", ("drive", 8), ("output", -3)), clean(180, -2, 0), widen(35), pump(75, 35));
        SongProducer.Sends(hoover, 0.22, 0.14);
        SongProducer.Chain(stab, 0.0, clean(190, -2, 2), pump(85, 40));
        SongProducer.Sends(stab, 0.2, 0.12);
        SongProducer.Chain(pad, 0.0, clean(190, -2, 4), Effect("phaser", ("rate", 0.12), ("depth", 70), ("feedback", 45), ("mix", 45)), pump(90, 50));
        SongProducer.Sends(pad, 0.38, 0.0);
        SongProducer.Chain(theme, 0.0, clean(220, -2, 1), widen(30), pump(60, 45));
        SongProducer.Sends(theme, 0.38, 0.28);
        SongProducer.Chain(siren, 0.0, clean(300, 0, 0));
        SongProducer.Sends(siren, 0.3, 0.3);
        return project;
    }

    // ── Country: Bausteine ──────────────────────────────────────────────────────────────────────────────────

    private static void countryMix(SongProducer song, double inputGain)
    {
        song.Room(0, 1.1, 14);
        song.Echo(4, 18, 4_000);
        SongProducer.Chain(song.Track("Bass"), 0.0, Effect("saturation", ("drive", 9), ("character", 1), ("output", -2)), Effect("eq", ("lowCut", 38), ("midFrequency", 700), ("midGain", 2)), Effect("compressor", ("threshold", -24), ("ratio", 3), ("attack", 20), ("release", 120), ("makeup", 3)));
        TrackDefinition drums = song.Track("Drums");
        SongProducer.Chain(drums, 0.0, drumChain(2, 35, 3));
        SongProducer.Sends(drums, 0.16, 0.0);
        humanize(drums, 5, 0.15);
        song.Master(-1, 2, 1, inputGain, 3);
    }

    private static void acoustic(TrackDefinition track, double lowCut, double air, double reverb, double echo = 0.0)
    {
        SongProducer.Chain(track, 0.0, clean(lowCut, -3, air, 5_000), Effect("compressor", ("threshold", -24), ("ratio", 2.5), ("attack", 15), ("release", 120), ("makeup", 3)));
        SongProducer.Sends(track, reverb, echo);
        humanize(track, 6, 0.14);
    }

    // ── Country 1: „Staubige Straße“ – mittleres Tempo, Mundharmonika und Fiddle ────────────────────────────────
    private static ProjectDocument createDustyRoad()
    {
        ExampleBuilder builder = new(same, 108, 7, isMinor: false);
        const string verseChords = "G G C G G Em D D";
        const string chorusChords = "C D G Em C D G G";
        builder.Section("intro", "G C G D");
        builder.Section("verse", verseChords);
        builder.Section("chorus", chorusChords);
        builder.Section("verse", verseChords);
        builder.Section("chorus", chorusChords);
        builder.Section("bridge", "Em C G D");
        builder.Section("chorus", chorusChords);
        builder.Section("outro", "C D G G");

        TrackDefinition guitar = builder.Melody("Guitar", InstrumentKind.GmSynth, "gm.0.25", "track-amber", -8.0);
        builder.Strum(guitar, 0, 52, "B-..D-U-F-..D-U-", 0.82);
        TrackDefinition bass = builder.Melody("Bass", InstrumentKind.GmSynth, "gm.0.32", "track-violet", -7.0);
        builder.Riff(bass, 4, 52, "R-----..F-----..", 31, 0.85);
        TrackDefinition drums = builder.Melody("Drums", InstrumentKind.Pads, "pads.acoustic-songwriter", "track-red", -13.0);
        foreach ((int from, int to) in (ReadOnlySpan<(int, int)>)[(4, 12), (20, 28), (36, 40)])
        {
            builder.Drums(drums, from, to, (Kick, "X.......X......."), (Rim, "....x.......x..."), (HatClosed, "x.o.x.o.x.o.x.o."));
        }

        foreach ((int from, int to) in (ReadOnlySpan<(int, int)>)[(12, 20), (28, 36), (40, 51)])
        {
            builder.Drums(drums, from, to, (Kick, "X.......X.x....."), (Snare, "....X..g....X..g"), (HatClosed, "x.o.x.o.x.o.x.o."), (Tambourine, "..o...o...o...o."));
            builder.Drums(drums, from, from + 1, (Crash, "x..............."));
        }

        foreach (int bar in (int[])[11, 19, 27, 39])
        {
            builder.Hits(drums, bar, "3:38:0.6 3.25:38:0.65 3.5:45:0.75 3.75:41:0.8");
        }

        // Die Melodie: Strophe erzählt in kleinen Schritten, der Refrain springt auf und landet immer wieder auf G.
        TrackDefinition harmonica = builder.Melody("Harmonica", InstrumentKind.GmSynth, "gm.0.22", "track-green", -9.0);
        const string verse = "0.5:0.5:D4 1:0.5:E4 1.5:1:G4 2.5:0.5:A4 3:1:B4 4:1.5:A4 5.5:0.5:G4 6:1.5:E4 8.5:0.5:E4 9:0.5:G4 9.5:1:A4 10.5:0.5:G4 11:1:E4 12:3:D4"
            + " 16.5:0.5:D4 17:0.5:E4 17.5:1:G4 18.5:0.5:A4 19:1:B4 20:1.5:D5 21.5:0.5:B4 22:1.5:A4 23.5:0.5:G4 24:1.5:A4 25.5:0.5:G4 26:1:F#4 27:1:E4 28:3:D4";
        const string chorus = "0:1:E5 1:0.5:D5 1.5:0.5:C5 2:1.5:G4 3.5:0.5:A4 4:1:D5 5:0.5:B4 5.5:0.5:A4 6:2:F#4 8:1:G4 9:0.5:A4 9.5:0.5:B4 10:1.5:D5 11.5:0.5:B4 12:1.5:B4 13.5:0.5:A4 14:1.5:G4"
            + " 16:1:E5 17:0.5:D5 17.5:0.5:C5 18:1.5:G4 19.5:0.5:A4 20:1:D5 21:0.5:E5 21.5:0.5:F#5 22:1.5:F#5 23.5:0.5:E5 24:1.5:D5 25.5:0.5:B4 26:1:A4 27:1:B4 28:3:G4";
        builder.Play(harmonica, 4, verse);
        builder.Play(harmonica, 20, verse);
        builder.Play(harmonica, 40, chorus);
        TrackDefinition fiddle = builder.Melody("Fiddle", InstrumentKind.GmSynth, "gm.0.110", "track-orange", -11.0);
        builder.Play(fiddle, 0, "0:1:B4 1:0.5:D5 1.5:0.5:B4 2:2:G4 4:1:E5 5:0.5:D5 5.5:0.5:C5 6:2:G4 8:1:B4 9:0.5:A4 9.5:0.5:B4 10:2:D5 12:3:A4");
        foreach (int bar in (int[])[12, 28, 40])
        {
            builder.Play(fiddle, bar, chorus);
        }

        builder.Play(fiddle, 48, "0:1:E5 1:0.5:D5 1.5:0.5:C5 2:1.5:G4 3.5:0.5:A4 4:1:D5 5:0.5:B4 5.5:0.5:A4 6:2:F#4 8:6:G4");
        builder.Harmonize(fiddle, 1);

        // E-Gitarre: Antworten zwischen den Zeilen und das kleine Solo der Bridge.
        TrackDefinition twang = builder.Melody("Telecaster", InstrumentKind.GmSynth, "gm.0.27", "track-blue", -11.0);
        const string answer = "7.5:0.25:D4 7.75:0.25:E4 14.5:0.5:G4 15:0.25:A4 15.25:0.25:B4 15.5:0.5:D5 23.75:0.25:B4 30:0.5:A4 30.5:0.5:F#4 31:0.5:E4 31.5:0.5:D4";
        builder.Play(twang, 4, answer);
        builder.Play(twang, 20, answer);
        builder.Play(twang, 36, "0:0.5:E5 0.5:0.5:G5 1:0.5:E5 1.5:0.5:D5 2:1:B4 3:0.5:D5 3.5:0.5:B4 4:0.5:C5 4.5:0.5:E5 5:0.5:G5 5.5:0.5:E5 6:1.5:C5 7.5:0.5:A4 8:0.5:B4 8.5:0.5:D5 9:0.5:G5 9.5:0.5:D5 10:1:B4 11:0.5:A4 11.5:0.5:G4 12:0.5:A4 12.5:0.5:B4 13:0.5:C5 13.5:0.5:D5 14:0.5:E5 14.5:0.5:F#5 15:1:A5");
        ProjectDocument project = builder.Finish();

        SongProducer song = new(project, same);
        countryMix(song, 12);
        acoustic(guitar, 90, 4, 0.14);
        guitar.Pan = -0.3;
        acoustic(harmonica, 200, 0, 0.28, 0.12);
        acoustic(fiddle, 200, 1, 0.3);
        fiddle.Pan = 0.15;
        SongProducer.Chain(twang, 0.0, Effect("amp", ("model", 0), ("gain", 32), ("treble", 2), ("cabinet", 1), ("room", 20)), Effect("eq", ("lowCut", 130)));
        SongProducer.Sends(twang, 0.18, 0.2);
        twang.Pan = 0.35;
        song.Lift(1);
        return project;
    }

    // ── Country 2: „Blaue Berge“ – Walzer mit Fiddle und Mundharmonika ──────────────────────────────────────────
    private static ProjectDocument createBlueRidge()
    {
        ExampleBuilder builder = new(same, 96, 2, isMinor: false);
        static string three(string chords) => string.Join(' ', chords.Split(' ').Select(chord => chord + ":3"));
        string verseChords = three("D D G D D Bm A A D D G D Em A D D");
        string chorusChords = three("G A D Bm G A D D7 G A F#m Bm Em A D D");
        builder.Section("intro", three("D G A D"));
        builder.Section("verse", verseChords);
        builder.Section("chorus", chorusChords);
        builder.Section("bridge", three("G D A Bm G D A A7"));
        builder.Section("chorus", chorusChords);
        builder.Section("outro", three("G A D D"));

        TrackDefinition guitar = builder.Melody("Guitar", InstrumentKind.GmSynth, "gm.0.25", "track-amber", -8.0);
        builder.Strum(guitar, 0, 64, "B-..D-..D-U-", 0.78);
        TrackDefinition bass = builder.Melody("Bass", InstrumentKind.GmSynth, "gm.0.32", "track-violet", -7.0);
        for (int bar = 4; bar < 64; bar += 2)
        {
            builder.Riff(bass, bar, bar + 1, "R---------..", 33, 0.82);
            builder.Riff(bass, bar + 1, bar + 2, "R-------F-..", 33, 0.8);
        }

        TrackDefinition drums = builder.Melody("Drums", InstrumentKind.Pads, "pads.acoustic-songwriter", "track-red", -14.0);
        builder.Drums(drums, 4, 20, (Kick, "X..........."), (Rim, "....o...o..."), (HatClosed, "o...o...o..."));
        builder.Drums(drums, 20, 36, (Kick, "X.........o."), (Snare, "....x...x..."), (HatClosed, "x.o.x.o.x.o."));
        builder.Drums(drums, 36, 44, (Kick, "X..........."), (Rim, "....o...o..."), (Tambourine, "....o...o..."));
        builder.Drums(drums, 44, 62, (Kick, "X.........o."), (Snare, "....x...x..."), (HatClosed, "x.o.x.o.x.o."), (Tambourine, "....o...o..."));
        foreach (int bar in (int[])[20, 44, 60])
        {
            builder.Hits(drums, bar, "0:49:0.6");
        }

        const string verse = "0:2:F#4 2:1:A4 3:2:B4 5:1:A4 6:2:G4 8:1:B4 9:3:A4 12:2:F#4 14:1:A4 15:2:D5 17:1:B4 18:3:A4 21:2:E4"
            + " 24:2:F#4 26:1:A4 27:2:B4 29:1:A4 30:1:G4 31:1:B4 32:1:D5 33:3:A4 36:2:G4 38:1:F#4 39:2:E4 41:1:C#4 42:5:D4";
        const string chorus = "0:2:D5 2:1:B4 3:2:C#5 5:1:E5 6:2:D5 8:1:A4 9:3:B4 12:2:D5 14:1:B4 15:2:C#5 17:1:E5 18:2:F#5 20:1:E5 21:3:D5"
            + " 24:2:G5 26:1:F#5 27:2:E5 29:1:C#5 30:2:A4 32:1:C#5 33:3:D5 36:2:B4 38:1:G4 39:1:A4 40:1:B4 41:1:C#5 42:5:D5";
        TrackDefinition harmonica = builder.Melody("Harmonica", InstrumentKind.GmSynth, "gm.0.22", "track-green", -9.0);
        builder.Play(harmonica, 4, verse);
        builder.Play(harmonica, 44, chorus);
        TrackDefinition fiddle = builder.Melody("Fiddle", InstrumentKind.GmSynth, "gm.0.110", "track-orange", -10.0);
        builder.Play(fiddle, 0, "0:2:D5 2:1:A4 3:2:B4 5:1:D5 6:1:E5 7:1:D5 8:1:C#5 9:3:D5");
        builder.Play(fiddle, 20, chorus);
        builder.Play(fiddle, 44, chorus);
        builder.Play(fiddle, 60, "0:2:D5 2:1:B4 3:2:C#5 5:1:E5 6:6:D5");
        builder.Harmonize(fiddle, 1);
        TrackDefinition piano = builder.Melody("Piano", InstrumentKind.Keys, "keys.studio-upright", "track-blue", -11.0);
        builder.Play(piano, 36, "0:1:D5 1:0.5:B4 1.5:0.5:D5 2:1:G5 3:1.5:F#5 4.5:0.5:E5 5:1:D5 6:1:E5 7:0.5:C#5 7.5:0.5:E5 8:1:A5 9:2:F#5 11:1:D5 12:1:G5 13:0.5:F#5 13.5:0.5:E5 14:1:D5 15:1.5:A4 16.5:0.5:D5 17:1:F#5 18:1:E5 19:1:C#5 20:1:A4 21:1:C#5 22:1:E5 23:1:G5");
        builder.Harmonize(piano);
        TrackDefinition strings = builder.ChordTrack("Strings", InstrumentKind.GmSynth, "gm.0.48", "track-teal", -17.0, 62, ChordPattern.Sustain);
        KeepSections(builder.Project, strings, "chorus", "outro");
        ProjectDocument project = builder.Finish();

        SongProducer song = new(project, same);
        countryMix(song, 13);
        song.Room(1, 1.9, 22);
        acoustic(guitar, 90, 4, 0.16);
        guitar.Pan = -0.3;
        acoustic(harmonica, 200, 0, 0.32, 0.14);
        acoustic(fiddle, 200, 1, 0.34);
        fiddle.Pan = 0.15;
        acoustic(piano, 130, 4, 0.24);
        piano.Pan = 0.25;
        SongProducer.Chain(strings, 0.0, clean(220, -2, 3), widen(30));
        SongProducer.Sends(strings, 0.4, 0.0);
        song.Lift(1);
        return project;
    }

    // ── Country 3: „Scheunentanz“ – schneller Bluegrass mit Banjo ──────────────────────────────────────────────
    private static ProjectDocument createBarnDance()
    {
        ExampleBuilder builder = new(same, 124, 7, isMinor: false);
        const string partA = "G G C G G G D G";
        const string partB = "Em C G D C G D G";
        builder.Section("intro", "G G C D");
        builder.Section("verse", partA);
        builder.Section("verse", partA);
        builder.Section("chorus", partB);
        builder.Section("bridge", partA);
        builder.Section("chorus", partB);
        builder.Section("verse", partA);
        builder.Section("outro", "C G D G");

        TrackDefinition banjo = builder.Melody("Banjo", InstrumentKind.GmSynth, "gm.0.105", "track-amber", -9.0);
        builder.Arpeggio(banjo, 0, 55, "0231402302314023", 62, 0.8);
        builder.Play(banjo, 55, "0:0.25:G4 0.25:0.25:B4 0.5:0.25:D5 0.75:0.25:G5 1:0.5:G5 2:1:G4");
        TrackDefinition guitar = builder.Melody("Guitar", InstrumentKind.GmSynth, "gm.0.25", "track-blue", -9.0);
        builder.Strum(guitar, 2, 55, "B-..D-U-F-..D-U-", 0.82);
        builder.Strum(guitar, 55, 56, "D-......D-------", 0.9);
        TrackDefinition bass = builder.Melody("Bass", InstrumentKind.GmSynth, "gm.0.32", "track-violet", -6.0);
        builder.Riff(bass, 4, 55, "R---....F---....", 31, 0.88);
        builder.Riff(bass, 55, 56, "R-......R-------", 31, 0.9);
        TrackDefinition drums = builder.Melody("Drums", InstrumentKind.Pads, "pads.acoustic-songwriter", "track-red", -14.0);
        builder.Drums(drums, 4, 55, (Kick, "X.......X......."), (Snare, "ggxgggxgggxgggxg"));
        builder.Drums(drums, 20, 28, (Tambourine, "....x.......x..."));
        builder.Drums(drums, 36, 55, (Tambourine, "....x.......x..."));
        builder.Drums(drums, 55, 56, (Kick, "X.......X......."), (Snare, "X.......X......."), (Crash, "........x......."));

        const string tuneA = "0:0.5:G4 0.5:0.25:A4 0.75:0.25:B4 1:0.5:D5 1.5:0.5:B4 2:0.5:E5 2.5:0.5:D5 3:1:B4 4:0.5:G4 4.5:0.25:A4 4.75:0.25:B4 5:0.5:D5 5.5:0.5:B4 6:0.5:A4 6.5:0.5:G4 7:1:E4"
            + " 8:0.5:E5 8.5:0.5:G5 9:0.5:E5 9.5:0.5:C5 10:0.5:D5 10.5:0.5:E5 11:1:G5 12:0.5:D5 12.5:0.5:B4 13:0.5:G4 13.5:0.5:A4 14:1.5:B4"
            + " 16:0.5:G4 16.5:0.25:A4 16.75:0.25:B4 17:0.5:D5 17.5:0.5:B4 18:0.5:E5 18.5:0.5:D5 19:1:B4 20:0.5:G4 20.5:0.25:A4 20.75:0.25:B4 21:0.5:D5 21.5:0.5:E5 22:0.5:D5 22.5:0.5:B4 23:1:D5"
            + " 24:0.5:A4 24.5:0.5:F#4 25:0.5:A4 25.5:0.5:D5 26:0.5:C5 26.5:0.5:B4 27:1:A4 28:1:G4 29:0.5:B4 29.5:0.5:D5 30:1.5:G4";
        const string tuneB = "0:1:B4 1:0.5:E5 1.5:0.5:G5 2:1.5:F#5 3.5:0.5:E5 4:1:E5 5:0.5:D5 5.5:0.5:C5 6:1.5:G4 8:1:B4 9:0.5:D5 9.5:0.5:G5 10:1.5:D5 11.5:0.5:B4 12:3:A4"
            + " 16:1:C5 17:0.5:E5 17.5:0.5:G5 18:1.5:E5 19.5:0.5:D5 20:1:B4 21:0.5:D5 21.5:0.5:B4 22:1.5:G4 24:0.5:A4 24.5:0.5:B4 25:0.5:C5 25.5:0.5:D5 26:0.5:E5 26.5:0.5:F#5 27:1:A5 28:2.5:G5";
        TrackDefinition fiddle = builder.Melody("Fiddle", InstrumentKind.GmSynth, "gm.0.110", "track-orange", -9.0);
        foreach (int bar in (int[])[4, 12, 44])
        {
            builder.Play(fiddle, bar, tuneA);
        }

        builder.Play(fiddle, 20, tuneB);
        builder.Play(fiddle, 36, tuneB);
        builder.Play(fiddle, 52, "0:0.5:E5 0.5:0.5:G5 1:0.5:E5 1.5:0.5:C5 2:0.5:D5 2.5:0.5:E5 3:1:G5 4:0.5:D5 4.5:0.5:B4 5:0.5:G4 5.5:0.5:A4 6:1.5:B4 8:0.5:A4 8.5:0.5:B4 9:0.5:C5 9.5:0.5:D5 10:0.5:E5 10.5:0.5:F#5 11:1:A5 12:0.5:G5 14:1:G4");
        TrackDefinition harmonica = builder.Melody("Harmonica", InstrumentKind.GmSynth, "gm.0.22", "track-green", -11.0);
        builder.Play(harmonica, 28, tuneA);
        builder.Play(harmonica, 36, tuneB, -12);
        builder.Play(harmonica, 44, tuneA, -12);
        ProjectDocument project = builder.Finish();

        SongProducer song = new(project, same);
        countryMix(song, 12);
        acoustic(banjo, 180, 2, 0.14);
        banjo.Pan = 0.3;
        acoustic(guitar, 100, 4, 0.12);
        guitar.Pan = -0.3;
        acoustic(fiddle, 200, 1, 0.24);
        acoustic(harmonica, 200, 0, 0.24, 0.08);
        harmonica.Pan = -0.15;
        return project;
    }

    // ── Klassik: Bausteine ──────────────────────────────────────────────────────────────────────────────────

    // Streicher aus der Klangbank: langsamer Einsatz, Raum, Glanz.
    private static void orchestral(TrackDefinition track, double lowCut, double air, double pan, double reverb)
    {
        SongProducer.Chain(track, 0.0, clean(lowCut, -2, air, 5_000));
        SongProducer.Sends(track, reverb, 0.0);
        track.Pan = pan;
        humanize(track, 10, 0.12);
    }

    private static void concertPiano(TrackDefinition piano, double reverb)
    {
        SongProducer.Chain(piano, 0.0, Effect("saturation", ("drive", 6), ("character", 1), ("output", -1), ("mix", 50)), clean(60, -3, 6, 3_500));
        SongProducer.Sends(piano, reverb, 0.0);
        humanize(piano, 7, 0.16);
    }

    // ── Klassik 1: „Stille Maschine“ – Neoklassik, im zweiten Teil setzt ein Puls ein ────────────────────────────
    private static ProjectDocument createSilentMachine()
    {
        ExampleBuilder builder = new(same, 100, 0, isMinor: true);
        const string cycle = "Cm Gm Ab Eb Fm Cm G G";
        builder.Section("intro", "Cm Gm Ab G");
        builder.Section("verse", cycle);
        builder.Section("chorus", cycle);
        builder.Section("breakdown", "Fm Cm G G");
        builder.Section("drop", cycle);
        builder.Section("drop", cycle);
        builder.Section("bridge", "Ab Eb Fm G");
        builder.Section("chorus", cycle);
        builder.Section("outro", "Fm G Cm Cm");

        TrackDefinition piano = builder.Melody("Piano", InstrumentKind.Keys, "piano.concert-grand", "track-blue", -5.0);
        builder.Arpeggio(piano, 0, 12, "0.2.3.4.3.2.4.3.", 55, 0.62);
        builder.Arpeggio(piano, 12, 24, "0234324302343243", 55, 0.68);
        builder.Arpeggio(piano, 24, 40, "0234324302343243", 55, 0.72);
        builder.Arpeggio(piano, 40, 44, "0.2.3.4.3.2.4.3.", 55, 0.55);
        builder.Arpeggio(piano, 44, 52, "0234324302343243", 55, 0.72);
        builder.Arpeggio(piano, 52, 54, "0.2.3.4.3.2.4.3.", 55, 0.55);
        builder.Riff(piano, 0, 54, "R---------------", 36, 0.6);
        builder.Play(piano, 54, "0:7:C3 0:7:G3 0:7:Eb4 0:7:C5");
        const string motif = "0:3:G4 3:1:Eb4 4:3:D4 7:1:Bb3 8:2:C4 10:2:Eb4 12:4:Bb4 16:3:Ab4 19:1:G4 20:2:Eb4 22:2:C4 24:3:D4 27:1:Eb4 28:4:B3";
        builder.Play(piano, 4, motif, 12);

        TrackDefinition violin = builder.Melody("Violins", InstrumentKind.GmSynth, "gm.0.48", "track-orange", -10.0);
        foreach (int bar in (int[])[12, 32, 44])
        {
            builder.Play(violin, bar, motif, 12);
        }

        builder.Harmonize(violin);
        builder.Play(violin, 52, "0:4:Ab4 4:4:G4 8:7:G4");
        TrackDefinition cello = builder.Melody("Cello", InstrumentKind.GmSynth, "gm.0.42", "track-red", -9.0);
        builder.Riff(cello, 4, 12, "R---------------", 43, 0.6);
        builder.Riff(cello, 12, 24, "R-------F-------", 43, 0.72);
        builder.Riff(cello, 24, 40, "R-----F---R-----", 43, 0.75);
        builder.Riff(cello, 44, 54, "R-------F-------", 43, 0.72);
        TrackDefinition staccato = builder.Melody("Spiccato", InstrumentKind.Swarm, "swarm.spiccato", "track-teal", -14.0);
        builder.Arpeggio(staccato, 20, 40, "0.1.2.1.0.1.2.1.", 60, 0.7);
        builder.Arpeggio(staccato, 44, 52, "0.1.2.1.0.1.2.1.", 60, 0.65);

        // Der elektronische Einschlag: Puls, tiefer Bass und eine Sequenz, die aus dem Klavier herauswächst.
        TrackDefinition drums = builder.Melody("Pulse", InstrumentKind.Pads, "pads.house-deep", "track-grey", -12.0);
        builder.Drums(drums, 22, 24, (Kick, "o...o...o...o..."));
        builder.Drums(drums, 24, 40, (Kick, "X...X...X...X..."), (HatClosed, "..o...o...o...o."), (Shaker, "g.goG.gog.gog.go"));
        builder.Drums(drums, 32, 40, (Clap, "....o.......o..."));
        builder.Hits(drums, 24, "0:49:0.5");
        builder.Hits(drums, 32, "0:49:0.5");
        TrackDefinition sub = builder.Melody("Sub", InstrumentKind.Wavetable, "wave.sub-foundation", "track-violet", -9.0);
        builder.Riff(sub, 24, 40, "..R-..R-..R-..R-", 36, 0.8);
        TrackDefinition sequence = builder.Melody("Sequence", InstrumentKind.Supersaw, "saw.pluck.soft", "track-green", -14.0);
        builder.Arpeggio(sequence, 20, 40, "0432340323403234", 60, 0.72);
        builder.Arpeggio(sequence, 44, 48, "0432340323403234", 60, 0.5);
        ProjectDocument project = builder.Finish();

        SongProducer song = new(project, same);
        song.Room(1, 2.8, 30);
        song.Echo(6, 42, 5_000);
        concertPiano(piano, 0.3);
        orchestral(violin, 190, 3, -0.2, 0.42);
        orchestral(cello, 60, 2, 0.25, 0.32);
        orchestral(staccato, 200, 2, 0.1, 0.3);
        SongProducer.Chain(violin, 0.0, widen(25, 3));
        SongProducer.Chain(drums, 0.0, drumChain(3, 40, 4));
        SongProducer.Sends(drums, 0.12, 0.0);
        SongProducer.Chain(sub, 0.0, [.. bassChain(14, 4, -2), pump(60, 40)]);
        EffectDefinition opening = lowPass(9_000, 25);
        SongProducer.Chain(sequence, 0.0, clean(220, -2, 2), opening, pump(45));
        song.Sweep(sequence, opening, "cutoff", 3, 300, 6_000, 9_000);
        SongProducer.Sends(sequence, 0.25, 0.35);
        EffectDefinition breathing = pump(0);
        SongProducer.Chain(violin, 0.0, breathing);
        song.BySection(violin, breathing, "depth", 0, 1, ("drop", 45));
        song.Master(-1, 3, 1, 12, 3);
        song.Lift(1);
        return project;
    }

    // ── Klassik 2: „Uhrwerk“ – barocke Motorik, Quintfall, Breakbeat ───────────────────────────────────────────
    private static ProjectDocument createClockwork()
    {
        ExampleBuilder builder = new(same, 120, 2, isMinor: true);
        const string cycle = "Dm Gm C F Bb Em7b5 A Dm";
        builder.Section("intro", cycle);
        builder.Section("verse", cycle);
        builder.Section("chorus", cycle);
        builder.Section("breakdown", "Gm Dm A A");
        builder.Section("drop", cycle);
        builder.Section("drop", cycle);
        builder.Section("bridge", "Bb Gm Em7b5 A");
        builder.Section("chorus", cycle);
        builder.Section("outro", "Gm A Dm Dm");

        TrackDefinition piano = builder.Melody("Piano", InstrumentKind.Keys, "keys.chamber-grand", "track-blue", -5.0);
        builder.Arpeggio(piano, 0, 58, "0243423402434234", 62, 0.72);
        builder.Riff(piano, 0, 58, "R-------O-------", 38, 0.66);
        builder.Play(piano, 58, "0:6:D3 0:6:A3 0:6:F4 0:6:D5");
        TrackDefinition pizzicato = builder.Melody("Pizzicato", InstrumentKind.GmSynth, "gm.0.45", "track-amber", -8.0);
        builder.Arpeggio(pizzicato, 8, 28, "0...2.1.0...2.1.", 60, 0.78);
        builder.Arpeggio(pizzicato, 44, 58, "0...2.1.0...2.1.", 60, 0.78);

        // Die Melodie steigt in Sequenzen ab, wie im Quintfall üblich.
        TrackDefinition violin = builder.Melody("Violin", InstrumentKind.GmSynth, "gm.0.40", "track-orange", -9.0);
        const string melody = "0:2:F5 2:1:E5 3:1:D5 4:2:D5 6:2:Bb4 8:2:E5 10:1:D5 11:1:C5 12:2:C5 14:2:A4 16:2:D5 18:1:C5 19:1:Bb4 20:2:Bb4 22:2:G4 24:1:A4 25:1:C#5 26:1:E5 27:1:G5 28:4:F5";
        foreach (int bar in (int[])[16, 36, 48])
        {
            builder.Play(violin, bar, melody);
        }

        builder.Play(violin, 56, "0:2:D5 2:2:Bb4 4:2:C#5 6:2:E5 8:7:D5");
        TrackDefinition strings = builder.ChordTrack("Strings", InstrumentKind.GmSynth, "gm.0.48", "track-teal", -13.0, 60, ChordPattern.Sustain);
        KeepSections(builder.Project, strings, "chorus", "breakdown", "drop", "bridge", "outro");
        TrackDefinition cello = builder.Melody("Cello", InstrumentKind.GmSynth, "gm.0.42", "track-red", -9.0);
        builder.Riff(cello, 8, 28, "R---R---R---R---", 38, 0.72);
        builder.Riff(cello, 44, 58, "R---R---R---R---", 38, 0.72);

        TrackDefinition drums = builder.Melody("Breakbeat", InstrumentKind.Pads, "pads.breaks-big-beat", "track-grey", -12.0);
        builder.Drums(drums, 28, 44, (Kick, "X..x..X...X..x.."), (Snare, "....X..g.g..X..g"), (HatClosed, "x.x.x.x.x.x.x.x."));
        builder.Drums(drums, 36, 44, (HatOpen, "..o...o...o...o."));
        builder.Drums(drums, 26, 28, (HatClosed, "xxxxxxxxxxxxxxxx"));
        builder.Hits(drums, 27, "2:38:0.6 2.25:38:0.65 2.5:38:0.7 2.75:38:0.75 3:38:0.8 3.25:38:0.85 3.5:38:0.9 3.75:38:0.95");
        builder.Hits(drums, 28, "0:49:0.8");
        builder.Hits(drums, 36, "0:49:0.8");
        TrackDefinition reese = builder.Melody("Reese", InstrumentKind.Wavetable, "wave.reese-classic", "track-violet", -10.0);
        builder.Riff(reese, 28, 44, "R--R--R-R--R--F-", 38, 0.85);
        TrackDefinition sequence = builder.Melody("Sequence", InstrumentKind.Poly, "poly.ju60-arp-pulse", "track-green", -13.0);
        builder.Arpeggio(sequence, 24, 44, "0243423402434234", 62, 0.75);
        ProjectDocument project = builder.Finish();

        SongProducer song = new(project, same);
        song.Room(3, 1.8, 20);
        song.Echo(4, 35, 5_000);
        concertPiano(piano, 0.22);
        orchestral(pizzicato, 150, 4, 0.25, 0.3);
        orchestral(violin, 190, 1, -0.15, 0.38);
        orchestral(strings, 190, 3, 0.0, 0.4);
        orchestral(cello, 60, 2, 0.2, 0.28);
        SongProducer.Chain(drums, 0.0, drumChain(3, 55, 7));
        SongProducer.Sends(drums, 0.16, 0.0);
        SongProducer.Chain(reese, 0.0, [.. bassChain(14, 3, -1)]);
        EffectDefinition opening = lowPass(8_000, 30);
        SongProducer.Chain(sequence, 0.0, clean(200, -2, 2), opening, widen(35));
        song.Sweep(sequence, opening, "cutoff", 3, 250, 6_000, 8_000);
        SongProducer.Sends(sequence, 0.2, 0.3);
        song.Master(-1, 3, 2, 12, 4);
        song.Lift(1);
        return project;
    }

    // ── Klassik 3: „Nachtgarten“ – romantisch, Streicher werden zerhackt, tiefer Bass ─────────────────────────────
    private static ProjectDocument createNightGarden()
    {
        ExampleBuilder builder = new(same, 72, 3, isMinor: false);
        const string verseChords = "Eb Bb Cm Gm Ab Eb Fm7 Bb";
        const string chorusChords = "Ab Bb Gm Cm Ab Fm7 Bb Eb";
        builder.Section("intro", "Eb Cm Ab Bb");
        builder.Section("verse", verseChords);
        builder.Section("chorus", chorusChords);
        builder.Section("breakdown", "Cm Gm Ab Bb");
        builder.Section("chorus", chorusChords);
        builder.Section("outro", "Ab Bb Eb Eb");

        TrackDefinition piano = builder.Melody("Piano", InstrumentKind.Keys, "keys.hall-grand", "track-blue", -5.0);
        builder.Arpeggio(piano, 0, 34, "0.2.3.4.3.2.1.2.", 51, 0.5);
        builder.Riff(piano, 0, 34, "R---------------", 34, 0.55);
        builder.Play(piano, 0, "2:1:Bb4 3:1:G4 4:3:G4 7:1:Eb4 8:2:C5 10:2:Ab4 12:3:F4");
        const string verse = "0:2:G4 2:1:Bb4 3:1:Eb5 4:3:D5 7:1:C5 8:2:Eb5 10:1:D5 11:1:C5 12:4:Bb4 16:2:C5 18:1:Bb4 19:1:Ab4 20:2:G4 22:2:Bb4 24:1.5:Ab4 25.5:0.5:G4 26:2:C5 28:4:F4";
        const string chorus = "0:2:Eb5 2:1:C5 3:1:Eb5 4:2:F5 6:2:D5 8:2:G5 10:1:F5 11:1:D5 12:3:Eb5 15:1:C5 16:2:C5 18:1:Eb5 19:1:G5 20:3:Ab5 23:1:G5 24:1.5:F5 25.5:0.5:Eb5 26:1:D5 27:1:F5 28:4:Eb5";
        builder.Play(piano, 4, verse);
        builder.Play(piano, 12, chorus);
        builder.Play(piano, 24, chorus);
        builder.Play(piano, 32, "0:2:C5 2:2:Eb5 4:2:D5 6:2:F5 8:7:Eb5 8:7:Bb3 8:7:G4");
        TrackDefinition violin = builder.Melody("Violins", InstrumentKind.GmSynth, "gm.0.49", "track-orange", -11.0);
        builder.Play(violin, 12, chorus);
        builder.Play(violin, 24, chorus);
        builder.Harmonize(violin, 1);
        TrackDefinition strings = builder.ChordTrack("Strings", InstrumentKind.GmSynth, "gm.0.48", "track-teal", -11.0, 58, ChordPattern.Sustain);
        KeepSections(builder.Project, strings, "verse", "chorus", "breakdown", "outro");
        TrackDefinition cello = builder.Melody("Cello", InstrumentKind.GmSynth, "gm.0.42", "track-red", -9.0);
        builder.Play(cello, 4, "0:4:Eb3 4:4:D3 8:4:C3 12:4:Bb2 16:4:Ab2 20:4:G2 24:4:F2 28:2:Bb2 30:2:D3");
        builder.Riff(cello, 12, 20, "R-------F-------", 39, 0.7);
        builder.Riff(cello, 20, 32, "R-------F-------", 39, 0.7);

        // Elektronik: verschlepptes Schlagzeug, tiefer Bass, eine gläserne Sequenz.
        TrackDefinition drums = builder.Melody("Beat", InstrumentKind.Pads, "pads.hiphop-lofi-study", "track-grey", -12.0);
        builder.Drums(drums, 20, 24, (HatClosed, "x.o.x.oox.o.x.oo"), (Rim, "........x......."));
        builder.Drums(drums, 24, 32, (Kick, "X.....x...X....."), (Snare, "........X......."), (HatClosed, "x.o.x.oox.oxx.oo"), (Shaker, "..g...g...g...g."));
        ExampleBuilder.Swing(drums, 57);
        TrackDefinition sub = builder.Melody("Sub", InstrumentKind.Wavetable, "wave.sub-foundation", "track-violet", -8.0);
        builder.Riff(sub, 24, 32, "R-----R---R-----", 39, 0.8);
        TrackDefinition glass = builder.Melody("Glass", InstrumentKind.FmSynth, "fm8.music-box", "track-green", -13.0);
        builder.Arpeggio(glass, 20, 32, "4.2.3.24.2.3.4.2", 74, 0.55);
        ProjectDocument project = builder.Finish();

        SongProducer song = new(project, same);
        song.Room(1, 3.4, 36);
        song.Echo(6, 45, 4_500);
        concertPiano(piano, 0.34);
        orchestral(violin, 190, 2, -0.2, 0.45);
        EffectDefinition chopper = Effect("tremolo", ("sync", 5), ("depth", 0), ("shape", 0), ("smooth", 35), ("stereo", 60));
        orchestral(strings, 150, 3, 0.0, 0.42);
        SongProducer.Chain(strings, 0.0, chopper, widen(30, 4));
        song.BySection(strings, chopper, "depth", 0, 2, ("breakdown", 80));
        orchestral(cello, 60, 2, 0.2, 0.34);
        SongProducer.Chain(drums, 0.0, drumChain(2, 45, 5));
        SongProducer.Sends(drums, 0.2, 0.04);
        SongProducer.Chain(sub, 0.0, bassChain(14, 4, -2));
        SongProducer.Chain(glass, 0.0, clean(300, 0, 1), widen(30));
        SongProducer.Sends(glass, 0.35, 0.4);
        song.Master(-1, 3, 1, 13, 3);
        song.Lift(1);
        return project;
    }
}
