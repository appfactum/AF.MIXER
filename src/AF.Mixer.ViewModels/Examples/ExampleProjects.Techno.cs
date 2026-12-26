using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>Drei Techno-Stücke mit langem Spannungsbogen: „Schwerkraft“, „Sog“ und „Alarmstufe“.</summary>
public static partial class ExampleProjects
{
    /// <summary>
    /// „Schwerkraft“ (f-Moll, 134 BPM): Techno mit einem einzigen Motiv, das fällt wie ein springender Ball. Nach fast einer Minute
    /// Build-up wechseln sich im Drop zwei Takte Ruf und zwei Takte nur Kick und Bass ab.
    /// </summary>
    private static ProjectDocument CreateGravity(Func<string, string> text)
    {
        ExampleBuilder builder = tensionForm(text, 134, 5, "Fm", "Fm Fm Dbmaj7 Dbmaj7 Bbm Bbm C C", "Fm Fm Gb Fm");
        TrackDefinition kick = builder.Melody("Example_Track_Kick", InstrumentKind.Pads, "pads.techno-peak-time", "track-red", -10.5);
        builder.Drums(kick, 0, 16, (Kick, "X...X...X...X..."));
        builder.Drums(kick, 48, 63, (Kick, "X...X...X...X..."));
        builder.Drums(kick, 64, 80, (Kick, "X...X...X...X..."));

        // Je acht Takte höchstens zwei Klänge aus dem Schlagzeug.
        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.techno-peak-time", "track-orange", -11.0);
        builder.Drums(drums, 4, 8, (HatOpen, "..x...x...x...x."));
        builder.Drums(drums, 12, 16, (HatOpen, "..x...x...x...x."), (Clap, "............x..."));
        builder.Hits(drums, 16, "0:97:0.7 0:98:0.8");
        builder.RisingRoll(drums, 32, Snare, 14, 2, 2, 1, 1, 1, 1, 0.5, 0.5, 0.5, 0.5, 0.25, 0.25, 0.25, 0.125, 0.125);
        builder.Hits(drums, 40, "0:96:0.8");
        builder.Hits(drums, 48, "0:98:1 0:49:0.9");
        builder.Drums(drums, 52, 56, (HatOpen, "..X...X...X...X."));
        builder.Drums(drums, 56, 60, (HatClosed, "x.xxx.xxx.xxx.xx"));
        builder.Hits(drums, 60, "0:49:0.8");
        builder.Drums(drums, 60, 63, (HatOpen, "..X...X...X...X."), (Clap, "....X.......X..."));
        builder.Hits(drums, 64, "0:98:1 0:49:0.9");
        builder.Drums(drums, 64, 72, (HatOpen, "..X...X...X...X."), (Clap, "....X.......X..."));
        builder.Drums(drums, 72, 76, (HatClosed, "x.xxx.xxx.xxx.xx"));

        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.MonoSynth, "mono.driven-bass", "track-violet", 3.0);
        builder.Riff(bass, 0, 12, "..RR..RR..RR..RR", 29, 0.85);
        builder.Riff(bass, 48, 63, "..RR..RR..RR..RO", 29, 0.95);
        builder.Riff(bass, 64, 76, "..RR..RR..RR..RO", 29, 0.95);

        // Das Motiv: fällt wie ein Ball, der ausspringt.
        TrackDefinition motif = builder.Melody("Example_Track_Motif", InstrumentKind.Supersaw, "saw.pluck.dark", "track-amber", -4.0);
        const string bounce = "0:0.4:C5 1.5:0.4:Ab4 2.5:0.3:F4 3.25:0.3:F4 3.75:0.2:F4 4:0.4:F4";
        for (int bar = 8; bar < 32; bar += 2)
        {
            builder.Play(motif, bar, bar % 8 == 6 ? "0:0.4:Db5 1.5:0.4:Bb4 2.5:0.3:G4 3.25:0.3:E4 3.75:0.2:E4 4:0.4:E4" : bounce);
        }

        builder.Play(motif, 47, "0:0.4:C5 1.5:0.4:Ab4 2.5:0.3:F4 3.25:0.2:F4");
        for (int bar = 72; bar < 80; bar += 2)
        {
            builder.Play(motif, bar, bounce);
        }

        TrackDefinition pad = builder.Melody("Example_Track_Pad", InstrumentKind.Supersaw, "saw.pad.dark", "track-teal", -5.0);
        builder.Comp(pad, 20, 46, "C---------------", 60, 0.75);

        // Der Puls springt an, wird schneller und steigt: erst Halbe auf F, am Ende Zweiunddreißigstel zwei Oktaven höher.
        TrackDefinition pulse = builder.Melody("Example_Track_Pulse", InstrumentKind.Supersaw, "saw.pluck.short", "track-blue", -10.0);
        builder.Pulse(pulse, 32, 0.6, 1.0, "F4:2 F4:2 F4:1 F4:1 Ab4:1 Ab4:1 Bb4:0.5 Bb4:0.5 C5:0.5 C5:0.5 Db5:0.25 Eb5:0.25 F5:0.25 G5:0.125 Ab5:0.125");

        // Drop: zwei Takte Ruf, zwei Takte nur Kick und Bass.
        TrackDefinition riff = builder.Melody("Example_Track_Riff", InstrumentKind.Supersaw, "saw.lead.festival", "track-green", -6.0);
        const string shout = "0:0.4:C5 0.75:0.2:C5 1.5:0.45:Ab4 2.25:0.2:C5 2.5:0.45:F5 3.25:0.45:Eb5 4:0.4:C5 4.75:0.2:Bb4 5.5:0.45:Ab4 6.25:0.2:Ab4 6.5:0.45:Bb4 7.25:0.45:G4";
        const string answer = "0:0.4:C5 0.75:0.2:C5 1.5:0.45:Ab4 2.25:0.2:C5 2.5:0.45:F5 3.25:0.45:Ab5 4:0.9:G5 5.5:0.45:F5 6.25:0.2:Eb5 6.5:0.9:C5";
        foreach ((int bar, string phrase) in (ReadOnlySpan<(int, string)>)[(48, shout), (52, shout), (60, answer), (64, shout), (66, answer), (68, shout), (70, answer)])
        {
            builder.Play(riff, bar, phrase);
        }

        builder.Harmonize(riff);
        return builder.Finish();
    }

    private static void produceGravity(SongProducer song)
    {
        TrackDefinition bass = song.Track("Example_Track_Bass");
        TrackDefinition motif = song.Track("Example_Track_Motif");
        TrackDefinition pad = song.Track("Example_Track_Pad");
        TrackDefinition pulse = song.Track("Example_Track_Pulse");
        TrackDefinition riff = song.Track("Example_Track_Riff");
        song.Hall(90, 4.5, 20);
        song.Echo(6, 55, 4_500);
        powerKick(song, 18);
        techDrums(song);
        SongProducer.Chain(bass, 0.0, Effect("overdrive", ("drive", 16), ("character", 1), ("level", -6)), Effect("eq", ("lowCut", 34), ("midFrequency", 700), ("midGain", 3), ("highCut", 5_000)), pump(100, 30));
        SongProducer.Chain(motif, 0.0, clean(200, -2, 2));
        SongProducer.Sends(motif, 0.15, 0.2);
        automate(motif.AutomationLanes, RoutingKeys.Send(0), (0, 0.15), (15.9, 0.15), (16, 0.6), (31, 0.7), (46.9, 0.7), (47, 0.05), (71, 0.05), (72, 0.3));
        EffectDefinition opening = lowPass(400, 30);
        EffectDefinition chopper = Effect("tremolo", ("sync", 8), ("depth", 0), ("shape", 0), ("smooth", 12), ("stereo", 0));
        SongProducer.Chain(pad, 0.0, clean(150, -2, 3), opening, chopper, widen(35, 5));
        automate(pad, opening, "cutoff", (0, 300), (20, 300), (32, 900), (40, 2_600), (46, 14_000));
        automate(pad, chopper, "depth", (0, 0), (24, 0), (28, 90), (46, 100));
        automate(pad, chopper, "sync", (0, 8), (35.99, 8), (36, 5), (39.99, 5), (40, 2), (43.99, 2), (44, 0));
        SongProducer.Sends(pad, 0.4, 0.0);
        automate(pad.AutomationLanes, RoutingKeys.Volume, (0, -14), (20, -14), (28, -8), (40, -4), (46, 0));
        SongProducer.Chain(pulse, 0.0, clean(300, 0, 0), widen(30));
        SongProducer.Sends(pulse, 0.35, 0.3);
        SongProducer.Chain(riff, 0.0, Effect("saturation", ("drive", 9), ("character", 0), ("output", -3)), clean(200, -2, 2), pump(70, 40));
        SongProducer.Sends(riff, 0.2, 0.14);
        tensionMaster(song, 14, 5, 6, (0, -3), (15.9, -2.5), (16, -5), (24, -5), (32, -4), (40, -3), (46.9, -1), (47, -8), (47.98, -8), (48, 0), (71.9, 0), (72, -2), (80, -4));
    }

    /// <summary>
    /// „Sog“ (h-Moll, 130 BPM): Ein Arpeggio zieht durch den ganzen Build-up nach oben. Ein falscher Drop reißt nach zwei Takten
    /// ab, dann folgt der echte.
    /// </summary>
    private static ProjectDocument CreateUndertow(Func<string, string> text)
    {
        ExampleBuilder builder = tensionForm(text, 130, 11, "Bm", "Bm Bm G#m7b5 G#m7b5 Gmaj7 Gmaj7 F#7 F#7", "Bm Bm Bm G Bm Bm Em F#");
        TrackDefinition kick = builder.Melody("Example_Track_Kick", InstrumentKind.Pads, "pads.techno-berlin", "track-red", -10.0);
        builder.Drums(kick, 0, 16, (Kick, "X...X...X...X..."));
        builder.Drums(kick, 40, 42, (Kick, "X...X...X...X..."));
        builder.Drums(kick, 48, 55, (Kick, "X...X...X...X..."));
        builder.Drums(kick, 55, 56, (Kick, "X...X..........."));
        builder.Drums(kick, 56, 80, (Kick, "X...X...X...X..."));

        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.techno-berlin", "track-orange", -11.0);
        builder.Drums(drums, 0, 8, (HatClosed, "..x...x...x...x."));
        builder.Drums(drums, 8, 16, (Rim, "...x..x....x..x."));
        builder.Hits(drums, 16, "0:98:0.8");
        builder.RisingRoll(drums, 32, Clap, 7, 4, 4, 2, 2, 1, 1, 0.5, 0.25);
        builder.Hits(drums, 40, "0:98:0.9");
        builder.RisingRoll(drums, 42, Snare, 16, 0.5, 0.5, 0.25, 0.25, 0.125);
        builder.Hits(drums, 42, "0:96:0.9");
        builder.Hits(drums, 48, "0:98:1 0:49:0.9");
        builder.Drums(drums, 48, 55, (HatOpen, "..X...X...X...X."), (Clap, "....X.......X..."));
        builder.Drums(drums, 56, 64, (HatClosed, "xoXoxoXoxoXoxoXo"));
        builder.Hits(drums, 64, "0:98:0.9 0:49:0.9");
        builder.Drums(drums, 64, 72, (HatOpen, "..X...X...X...X."), (Clap, "....X.......X..."));
        builder.Drums(drums, 72, 80, (HatClosed, "..x...x...x...x."));

        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.MonoSynth, "mono.sine-sub", "track-violet", -3.0);
        builder.Riff(bass, 0, 16, "..R-..R-..R-..R-", 35, 0.85);
        builder.Riff(bass, 40, 42, "..R-..R-..R-..R-", 30, 0.9);
        builder.Riff(bass, 48, 55, "..RR..RR..RR..RR", 30, 0.95);
        builder.Riff(bass, 56, 76, "..RR..RR..RR..RR", 30, 0.95);

        // Das Arpeggio läuft allein durch Stille und Build-up; jede Runde setzt eine Umkehrung höher an.
        TrackDefinition arp = builder.Melody("Example_Track_Arp", InstrumentKind.Supersaw, "saw.pluck.soft", "track-green", -8.0);
        builder.Arpeggio(arp, 16, 24, "0...2...1...2...", 59, 0.6);
        builder.Arpeggio(arp, 24, 32, "0.2.1.3.2.4.3.2.", 59, 0.68);
        builder.Arpeggio(arp, 32, 40, "0213243524132435", 59, 0.78);
        builder.Arpeggio(arp, 42, 45, "3546576835465768", 59, 0.88);
        builder.Arpeggio(arp, 45, 47, "6879687968796879", 59, 1.0);

        TrackDefinition acid = builder.Melody("Example_Track_Acid", InstrumentKind.MonoSynth, "mono.acid-bass", "track-amber", -10.0);
        const string line = "0:0.2:B2 0.5:0.45:B3 1.25:0.2:B2 1.75:0.45:A3 2.5:0.2:F#3 3.25:0.45:D3";
        foreach (int bar in Enumerable.Range(8, 8).Concat(Enumerable.Range(56, 3)).Concat(Enumerable.Range(60, 2)).Concat(Enumerable.Range(72, 8)))
        {
            builder.Play(acid, bar, line);
        }

        acid.AutomationLanes.Add(new AutomationLaneDefinition
        {
            TargetKey = RoutingKeys.InstrumentMacro("cutoff"),
            Points = [new AutomationPoint { Beat = 32, Value = 220 }, new AutomationPoint { Beat = 64, Value = 1_600 }, new AutomationPoint { Beat = 224, Value = 400 }, new AutomationPoint { Beat = 254, Value = 4_500 }, new AutomationPoint { Beat = 288, Value = 1_400 }, new AutomationPoint { Beat = 318, Value = 220 }],
        });

        TrackDefinition strings = builder.Melody("Example_Track_Strings", InstrumentKind.Supersaw, "saw.pad.strings", "track-teal", -9.0);
        builder.Comp(strings, 24, 40, "C---------------", 62, 0.72);
        builder.Comp(strings, 42, 47, "C---------------", 69, 0.85);

        // Der Drop hat eine Melodie mit Luft: Sie setzt nach der Eins ein und lässt jeden vierten Takt frei.
        TrackDefinition hymn = builder.Melody("Example_Track_Lead", InstrumentKind.Supersaw, "saw.lead.anthem", "track-blue", -4.5);
        const string melody = "0.5:0.9:D5 1.5:0.45:C#5 2:0.9:F#4 3.5:0.45:B4 4.5:0.9:D5 5.5:0.45:E5 6:1.4:F#5 7.5:0.45:D5 8.5:0.9:C#5 9.5:0.45:B4 10:1.9:F#4";
        const string high = "0.5:0.9:F#5 1.5:0.45:E5 2:0.9:D5 3.5:0.45:B4 4.5:0.9:D5 5.5:0.45:E5 6:1.4:F#5 7.5:0.45:D5 8.5:0.9:G5 9.5:0.45:F#5 10:1.4:E5 11.5:0.45:B4 12.5:0.9:C#5 13.5:0.45:A#4 14:1.4:F#4";
        builder.Play(hymn, 48, melody);
        builder.Play(hymn, 52, high);
        builder.Play(hymn, 64, melody);
        builder.Play(hymn, 68, high);
        builder.Harmonize(hymn);
        return builder.Finish();
    }

    private static void produceUndertow(SongProducer song)
    {
        TrackDefinition bass = song.Track("Example_Track_Bass");
        TrackDefinition arp = song.Track("Example_Track_Arp");
        TrackDefinition acid = song.Track("Example_Track_Acid");
        TrackDefinition strings = song.Track("Example_Track_Strings");
        TrackDefinition hymn = song.Track("Example_Track_Lead");
        song.Hall(92, 5.0, 24);
        song.Echo(6, 55, 5_000);
        powerKick(song, 16);
        techDrums(song);
        SongProducer.Chain(bass, 0.0, Effect("saturation", ("drive", 18), ("character", 1), ("output", -5)), Effect("eq", ("lowCut", 32), ("midFrequency", 500), ("midGain", 4), ("highCut", 4_000)), pump(90, 35));
        EffectDefinition opening = lowPass(500, 35);
        SongProducer.Chain(arp, 0.0, clean(180, -2, 2), opening, widen(30));
        automate(arp, opening, "cutoff", (0, 350), (16, 350), (32, 1_100), (40, 5_000), (42, 1_800), (47, 16_000));
        SongProducer.Sends(arp, 0.4, 0.4);
        SongProducer.Chain(acid, 0.0, Effect("overdrive", ("drive", 20), ("character", 0), ("level", -8)), clean(130, -2, 1), pump(50, 40));
        SongProducer.Sends(acid, 0.12, 0.25);
        EffectDefinition chopper = Effect("tremolo", ("sync", 5), ("depth", 0), ("shape", 0), ("smooth", 12), ("stereo", 0));
        SongProducer.Chain(strings, 0.0, clean(190, -2, 4), chopper, widen(35, 4));
        automate(strings, chopper, "depth", (0, 0), (41.99, 0), (42, 90), (47, 100));
        automate(strings, chopper, "sync", (0, 5), (43.99, 5), (44, 2), (45.99, 2), (46, 0));
        automate(strings.AutomationLanes, RoutingKeys.Volume, (0, -30), (24, -30), (32, -13), (40, -9), (47, -7));
        SongProducer.Sends(strings, 0.5, 0.0);
        SongProducer.Chain(hymn, 0.0, clean(220, -2, 1), widen(30), pump(60, 45));
        SongProducer.Sends(hymn, 0.3, 0.25);
        tensionMaster(song, 14, 4, 5, (0, -3), (15.9, -2.5), (16, -5), (32, -5), (39.7, -2.5), (39.75, -30), (39.98, -30), (40, -1.5), (41.9, -1.5), (42, -5), (46.9, -1), (47, -32), (47.98, -32), (48, 0), (71.9, 0), (72, -2), (80, -4));
    }

    /// <summary>
    /// „Alarmstufe“ (d-Moll, 144 BPM): harter Techno. Die Kick selbst wird zum Build-up, dazu steigt eine Sirene in Halbtönen.
    /// </summary>
    private static ProjectDocument CreateRedAlert(Func<string, string> text)
    {
        ExampleBuilder builder = tensionForm(text, 144, 2, "Dm", "Dm Dm Dm Dm Ebmaj7 Ebmaj7 C#dim C#dim", "Dm Dm Eb Dm");
        TrackDefinition kick = builder.Melody("Example_Track_Kick", InstrumentKind.Pads, "pads.techno-industrial", "track-red", -11.5);
        builder.Drums(kick, 0, 16, (Kick, "X...X...X...X..."));
        builder.Hits(kick, 24, "0:36:0.7");
        builder.Hits(kick, 26, "0:36:0.7");
        builder.Hits(kick, 28, "0:36:0.75");
        builder.Hits(kick, 30, "0:36:0.75");
        builder.RisingRoll(kick, 32, Kick, 9, 4, 4, 2, 2, 1, 1, 1, 1, 0.5, 0.5, 0.5, 0.25, 0.25, 0.125, 0.125);
        builder.Drums(kick, 48, 59, (Kick, "X...X...X...X..."));
        builder.Drums(kick, 59, 60, (Kick, "X...X...X.X.XXXX"));
        builder.Drums(kick, 60, 80, (Kick, "X...X...X...X..."));

        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.techno-industrial", "track-orange", -11.0);
        builder.Drums(drums, 0, 8, (HatClosed, "..x...x...x...x."));
        builder.Drums(drums, 12, 16, (HatClosed, "xoxoxoxoxoxoxoxo"));
        builder.Hits(drums, 16, "0:98:0.9");
        builder.Hits(drums, 38, "0:96:0.9");
        builder.RisingRoll(drums, 40, Snare, 14, 1, 1, 0.5, 0.5, 0.25, 0.25, 0.125);
        builder.Hits(drums, 48, "0:98:1 0:49:1");
        builder.Drums(drums, 48, 56, (HatOpen, "..X...X...X...X."));
        builder.Drums(drums, 56, 59, (HatClosed, "xoxoxoxoxoxoxoxo"), (Clap, "....X.......X..."));
        builder.Hits(drums, 60, "0:98:1 0:49:1");
        builder.Drums(drums, 60, 72, (HatOpen, "..X...X...X...X."), (Clap, "....X.......X..."));

        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.MonoSynth, "mono.driven-bass", "track-violet", -3.0);
        builder.Riff(bass, 4, 16, ".RRR.RRR.RRR.RRR", 26, 0.85);
        builder.Riff(bass, 48, 59, ".RRR.RRR.RRR.RRO", 26, 0.95);
        builder.Riff(bass, 60, 76, ".RRR.RRR.RRR.RRO", 26, 0.95);

        // Die Sirene: ein Halbton hin und her, wird schneller und steigt.
        TrackDefinition siren = builder.Melody("Example_Track_Siren", InstrumentKind.Rack, "rack.rave-hoover", "track-amber", -9.0);
        builder.Play(siren, 8, "0:3.8:D4 8:3.8:Eb4 16:3.8:D4 24:3.8:Eb4");
        builder.Play(siren, 16, "0:7.8:D4 8:7.8:Eb4 16:7.8:D4 24:7.8:C#4");
        builder.Play(siren, 24, "0:3.9:D4 4:3.9:Eb4 8:3.9:D4 12:3.9:Eb4 16:3.9:Eb4 20:3.9:D4 24:3.9:E4 28:3.9:C#4");
        for (int bar = 32; bar < 47; bar++)
        {
            double step = bar < 36 ? 2.0 : bar < 40 ? 1.0 : bar < 44 ? 0.5 : 0.25;
            int lift = bar - 32;
            for (double beat = 0.0; beat < 4.0; beat += step * 2.0)
            {
                builder.Play(siren, bar, FormattableString.Invariant($"{beat}:{step * 0.95}:D4 {beat + step}:{step * 0.95}:Eb4"), lift);
            }
        }

        TrackDefinition drone = builder.Melody("Example_Track_Drone", InstrumentKind.Supersaw, "saw.pad.fifths", "track-teal", -8.0);
        builder.Riff(drone, 16, 47, "R---------------", 50, 0.7);

        // Drop: der Hoover ruft einen Takt, die Kick antwortet einen.
        TrackDefinition rave = builder.Melody("Example_Track_Stabs", InstrumentKind.Supersaw, "saw.chords.hard", "track-green", -2.0);
        const string call = "0:0.3:D4 0.75:0.3:D4 1.5:0.3:F4 2.25:0.3:D4 3:0.6:A4";
        const string turn = "0:0.3:G4 0.75:0.3:G4 1.5:0.3:Bb4 2.25:0.3:G4 3:0.6:Eb4";
        for (int bar = 48; bar < 72; bar += 4)
        {
            if (bar != 56)
            {
                builder.Play(rave, bar, call);
                builder.Play(rave, bar + 2, turn);
            }
        }

        builder.Harmonize(rave);
        builder.Play(siren, 64, "4:1.9:D5 6:1.9:C5 12:1.9:A4 14:1.9:F4 20:1.9:D5 22:1.9:F5 28:3.8:D5");
        return builder.Finish();
    }

    private static void produceRedAlert(SongProducer song)
    {
        TrackDefinition kick = song.Track("Example_Track_Kick");
        TrackDefinition bass = song.Track("Example_Track_Bass");
        TrackDefinition siren = song.Track("Example_Track_Siren");
        TrackDefinition drone = song.Track("Example_Track_Drone");
        TrackDefinition rave = song.Track("Example_Track_Stabs");
        song.Hall(88, 4.0, 14);
        song.Echo(3, 50, 4_500);
        powerKick(song, 24);
        EffectDefinition thin = Effect("filter", ("type", 1), ("cutoff", 20), ("resonance", 15));
        SongProducer.Chain(kick, 0.0, thin);
        automate(kick, thin, "cutoff", (0, 20), (32, 20), (40, 90), (46, 420), (47, 420), (47.5, 20));
        techDrums(song);
        SongProducer.Chain(bass, 0.0, Effect("overdrive", ("drive", 24), ("character", 1), ("level", -8)), Effect("eq", ("lowCut", 34), ("midFrequency", 800), ("midGain", 3), ("highCut", 5_500)), pump(100, 25));
        EffectDefinition opening = lowPass(600, 30);
        SongProducer.Chain(siren, 0.0, clean(180, -2, 0), opening, widen(35));
        automate(siren, opening, "cutoff", (0, 500), (16, 450), (32, 900), (46, 9_000), (64, 5_000));
        SongProducer.Sends(siren, 0.4, 0.25);
        EffectDefinition droneFilter = lowPass(300, 25);
        SongProducer.Chain(drone, 0.0, clean(60, -2, 2), droneFilter, Effect("phaser", ("rate", 0.1), ("depth", 70), ("feedback", 45), ("mix", 45)));
        automate(drone, droneFilter, "cutoff", (0, 220), (16, 220), (32, 600), (46, 8_000));
        SongProducer.Sends(drone, 0.35, 0.0);
        SongProducer.Chain(rave, 0.0, Effect("saturation", ("drive", 8), ("output", -3)), clean(180, -2, 1), pump(60, 35));
        SongProducer.Sends(rave, 0.24, 0.16);
        tensionMaster(song, 13, 6, 8, (0, -3), (15.9, -2.5), (16, -5), (32, -5), (46.9, -0.5), (47, -34), (47.98, -34), (48, 0), (71.9, 0), (72, -2), (80, -4));
    }

    // ── Bausteine ───────────────────────────────────────────────────────────────────────────────────────────

    // Form: 8 Kick und Bass, 8 mit Motiv, 8 Stille, 8 + 16 Build-up, 24 Drop, 8 Schluss.
    private static ExampleBuilder tensionForm(Func<string, string> text, double tempo, int key, string groove, string build, string drop)
    {
        ExampleBuilder builder = new(text, tempo, key, isMinor: true);
        string repeat(string chords, int bars) => string.Join(' ', Enumerable.Range(0, bars).Select(bar => chords.Split(' ')[bar % chords.Split(' ').Length]));
        builder.Section("intro", repeat(groove, 8));
        builder.Section("verse", repeat(groove, 8));
        builder.Section("breakdown", repeat(build, 8));
        builder.Section("bridge", repeat(build, 8));
        builder.Section("prechorus", repeat(build, 16));
        builder.Section("drop", repeat(drop, 24));
        builder.Section("outro", repeat(groove, 8));
        return builder;
    }

    // Summe der Techno-Stücke: Lautstärke und Build-up-Effekt folgen dem Spannungsbogen, der Takt vor dem Drop ist leer.
    private static void tensionMaster(SongProducer song, double inputGain, double glue, double warmth, params (double Bar, double Decibels)[] volume)
    {
        song.Master(0, 3, glue, inputGain, warmth);
        EffectDefinition buildup = Effect("buildup", ("amount", 0), ("filter", 520), ("resonance", 35), ("noise", 55), ("wash", 70));
        song.Project.MasterEffects.Insert(0, buildup);
        automate(song.Project.MasterAutomation, RoutingKeys.EffectParameter(buildup.Identifier, "amount"), (0, 0), (32, 0), (40, 28), (45, 72), (46.95, 100), (47, 0));
        automate(song.Project.MasterAutomation, RoutingKeys.Volume, volume);
    }

    private static TrackDefinition powerKick(SongProducer song, double drive)
    {
        TrackDefinition kick = song.Track("Example_Track_Kick");
        SongProducer.Chain(kick, 0.0,
            Effect("saturation", ("drive", drive), ("character", 0), ("output", -2)),
            Effect("eq", ("lowCut", 36), ("lowFrequency", 60), ("lowGain", -1), ("midFrequency", 150), ("midGain", 5), ("highFrequency", 4_000), ("highGain", 5)),
            Effect("compressor", ("threshold", -18), ("ratio", 4), ("attack", 22), ("release", 80), ("makeup", 4)));
        return kick;
    }

    private static void techDrums(SongProducer song)
    {
        TrackDefinition drums = song.Track("Example_Track_Drums");
        SongProducer.Chain(drums, 0.0, Effect("eq", ("lowCut", 150), ("midFrequency", 500), ("midGain", -2), ("highFrequency", 9_000), ("highGain", 3)), Effect("compressor", ("threshold", -28), ("ratio", 4), ("attack", 8), ("release", 70), ("makeup", 7), ("mix", 50)));
        SongProducer.Sends(drums, 0.06, 0.0);

        // Der Wirbel versinkt zum Schluss immer weiter im Hall.
        automate(drums.AutomationLanes, RoutingKeys.Send(0), (0, 0.06), (32, 0.1), (46, 0.6), (47, 0.6), (47.5, 0.06));
    }

    // Automation in Takten: gerade Linien von Punkt zu Punkt.
    private static void automate(List<AutomationLaneDefinition> lanes, string targetKey, params (double Bar, double Value)[] points)
        => lanes.Add(new AutomationLaneDefinition { TargetKey = targetKey, Points = [.. points.Select(point => new AutomationPoint { Beat = point.Bar * 4.0, Value = point.Value })] });

    private static void automate(TrackDefinition track, EffectDefinition effect, string parameter, params (double Bar, double Value)[] points)
        => automate(track.AutomationLanes, RoutingKeys.EffectParameter(effect.Identifier, parameter), points);
}
