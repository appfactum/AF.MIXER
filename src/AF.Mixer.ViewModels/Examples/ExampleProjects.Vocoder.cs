using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>Der Song mit den sprechenden Synthesizern: „Stromkreis“.</summary>
public static partial class ExampleProjects
{
    /// <summary>
    /// „Stromkreis“ (d-Moll, 112 BPM): Elektropop mit dem Vocoder in allen vier Formen. AF Mono spricht die Strophe, AF Poly singt
    /// den Refrain im Quintenzirkel, AF.Rack zerhackt den Build-up, und auf der Fläche formt der Effekt den Klang nach dem
    /// Schlagzeug.
    /// </summary>
    private static ProjectDocument CreateCircuit(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, 112, 2, isMinor: true);
        builder.Section("intro", "Dm7 Dm7 Bbmaj7 Bbmaj7 Gm7 Gm7 Em7b5 A7");
        builder.Section("verse", "Dm7 Dm7 Bbmaj7 Bbmaj7 Gm7 Gm7 Em7b5 A7");
        builder.Section("chorus", "Dm7 Gm7 C7 Fmaj7 Bbmaj7 Em7b5 A7 Dm7");
        builder.Section("bridge", "Fmaj7 Fmaj7 Dbmaj7 Dbmaj7 Gm7 Gm7 Asus4 A7");
        builder.Section("breakdown", "Bbmaj7 Bbmaj7 Am7 Am7 Gm7 Gm7 Ebmaj7 Ebmaj7");
        builder.Section("prechorus", "A7 A7 Bbmaj7 Bbmaj7 Gm7 Gm7 Em7b5 A7");
        builder.Section("chorus", "Dm7 Gm7 C7 Fmaj7 Bbmaj7 Em7b5 A7 Bbmaj7 Gm7 Ebmaj7 Asus4 A7");
        builder.Section("outro", "Dm7 Bbmaj7 Gm7 Dm");

        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.analog-classic", "track-red", -9.0);
        builder.Drums(drums, 4, 8, (HatClosed, "x.o.x.o.x.o.x.oo"));
        builder.Drums(drums, 8, 16, (Kick, "X.....X...X....."), (Snare, "....X.......X..."), (HatClosed, "x.o.x.o.x.o.x.oo"));
        builder.Drums(drums, 16, 24, (Kick, "X...X...X...X..."), (Clap, "....X.......X..."), (HatOpen, "..x...x...x...x."), (HatClosed, "x..ox..ox..ox..o"));
        builder.Drums(drums, 24, 32, (Kick, "X.....X...X....."), (Snare, "....X.......X..o"), (HatClosed, "x.o.x.o.x.o.x.oo"));
        builder.RisingRoll(drums, 40, Snare, 12, 2, 2, 1, 1, 0.5, 0.5, 0.25);
        builder.Hits(drums, 48, "0:49:0.8");
        builder.Drums(drums, 48, 60, (Kick, "X...X...X...X..."), (Clap, "....X.......X..."), (HatOpen, "..x...x...x...x."), (HatClosed, "x..ox..ox..ox..o"));
        builder.Drums(drums, 60, 63, (HatClosed, "x.o.x.o.x.o.x.oo"));

        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.MonoSynth, "mono.smooth-bass", "track-violet", -3.0);
        builder.Riff(bass, 8, 16, "R.RR..O.R.R...FO", 38, 0.82);
        builder.Riff(bass, 16, 24, "R.ORR.ORR.ORR.OR", 38, 0.86);
        builder.Riff(bass, 24, 32, "R.RR..O.R.R...FO", 38, 0.82);
        builder.Riff(bass, 40, 47, "R...R...R...R...", 38, 0.7);
        builder.Riff(bass, 48, 60, "R.ORR.ORR.ORR.OR", 38, 0.88);
        builder.Riff(bass, 60, 64, "R---------------", 38, 0.75);

        // Der Kreis: ein Muster, das durch das ganze Stück läuft und im Build-up nach oben wandert.
        TrackDefinition arp = builder.Melody("Example_Track_Arp", InstrumentKind.Supersaw, "saw.pluck.soft", "track-green", -7.0);
        builder.Arpeggio(arp, 0, 16, "0..2..1.3..2..1.", 57, 0.62);
        builder.Arpeggio(arp, 24, 32, "0..2..1.3..2..1.", 57, 0.62);
        builder.Arpeggio(arp, 40, 44, "0.2.1.3.2.4.3.2.", 57, 0.68);
        builder.Arpeggio(arp, 44, 47, "0213243524354657", 57, 0.82);
        builder.Arpeggio(arp, 60, 63, "0..2..1.3..2..1.", 57, 0.55);

        // Strophe: Der Roboter spricht auf dem Grundton, jeden zweiten Takt eine Zeile.
        TrackDefinition robot = builder.Melody("Example_Track_Robot", InstrumentKind.MonoSynth, "mono.vocoder-talking-robot", "track-blue", 1.0);
        robot.VoiceSource = spoken("engine-room", isRetriggered: true);
        foreach (int bar in (ReadOnlySpan<int>)[6, 8, 10, 12, 14, 62])
        {
            builder.Riff(robot, bar, bar + 1, "R--------------.", 43, 0.85);
        }

        TrackDefinition second = builder.Melody("Example_Track_Signal", InstrumentKind.MonoSynth, "mono.vocoder-expressive", "track-blue", 0.5);
        second.VoiceSource = spoken("signal", isRetriggered: true);
        builder.Play(second, 24, "0:1.9:A3 2:1.9:C4 8:1.9:Ab3 10:1.9:C4 16:1.9:Bb3 18:1.9:D4 24:1.9:A3 26:1.9:E4 28:3.6:C#4");

        // Refrain: zwei Chöre im Wechsel, jeder Takt ein Satz.
        TrackDefinition choir = builder.Melody("Example_Track_Choir", InstrumentKind.Poly, "poly.vocoder-machine-choir", "track-amber", 1.0);
        choir.VoiceSource = spoken("music");
        TrackDefinition answer = builder.Melody("Example_Track_Answer", InstrumentKind.Poly, "poly.vocoder-dance", "track-orange", 1.0);
        answer.VoiceSource = spoken("electric");
        foreach (int bar in (ReadOnlySpan<int>)[16, 20, 48, 52, 56])
        {
            builder.Comp(choir, bar, bar + 2, "C---------------", 60, 0.8);
            builder.Comp(answer, bar + 2, bar + 4, "C------.C------.", 62, 0.8);
        }

        TrackDefinition vowels = builder.Melody("Example_Track_Vowels", InstrumentKind.Poly, "poly.vocoder-frozen-vowels", "track-teal", -4.0);
        vowels.VoiceSource = spoken("vowels");
        builder.Comp(vowels, 32, 47, "C---------------", 60, 0.72);
        builder.Comp(vowels, 56, 64, "C---------------", 57, 0.6);

        // Build-up: Der Takt friert die Silben ein; der letzte Takt gehört der Stimme allein.
        TrackDefinition stutter = builder.Melody("Example_Track_Stutter", InstrumentKind.Rack, "rack.vocoder-stutter", "track-violet", -5.0);
        stutter.VoiceSource = spoken("synthesizer");
        builder.Play(stutter, 40, "0:7.8:A2 8:7.8:Bb2 16:7.8:D3 24:3.8:E3");
        TrackDefinition last = builder.Melody("Example_Track_Robot2", InstrumentKind.MonoSynth, "mono.vocoder-giant-bass", "track-blue", 4.0);
        last.VoiceSource = spoken("machine", isRetriggered: true);
        builder.Play(last, 47, "0:3.7:A2");

        // Fläche: Das Schlagzeug spricht durch den Vocoder-Effekt und spielt die Akkorde im eigenen Rhythmus.
        TrackDefinition pad = builder.Melody("Example_Track_Pad", InstrumentKind.Supersaw, "saw.pad.dark", "track-teal", -4.0);
        builder.Comp(pad, 4, 16, "C---------------", 60, 0.75);
        builder.Comp(pad, 24, 32, "C---------------", 60, 0.78);
        builder.Comp(pad, 48, 63, "C---------------", 64, 0.7);

        TrackDefinition motif = builder.Melody("Example_Track_Motif", InstrumentKind.Poly, "poly.obx-warm-strings", "track-green", -3.0);
        const string circle = "0:1.4:A4 1.5:0.45:C5 2:1.9:D5 4:1.4:C5 5.5:0.45:A4 6:1.9:G4 8:1.4:A4 9.5:0.45:C5 10:1.9:F4 12:1.4:G4 13.5:0.45:F4 14:1.9:D4";
        builder.Play(motif, 0, circle);
        builder.Play(motif, 28, "0:1.4:Bb4 1.5:0.45:D5 2:1.9:F4 4:1.4:G4 5.5:0.45:A4 6:1.9:Bb4 8:3.8:D5 12:3.8:C#5");
        builder.Play(motif, 60, circle);
        builder.Harmonize(motif, 1);
        return builder.Finish();
    }

    private static void produceCircuit(SongProducer song)
    {
        TrackDefinition drums = song.Track("Example_Track_Drums");
        song.Hall(80, 3.0, 24, 260);
        song.Echo(6, 42, 4_500);
        SongProducer.Chain(drums, 0.0, [Effect("eq", ("lowFrequency", 55), ("lowGain", -5)), .. drumChain(4, 40)]);
        SongProducer.Sends(drums, 0.05, 0.0);
        SongProducer.Chain(song.Track("Example_Track_Bass"), 0.0, bassChain(20, 4, -8));
        TrackDefinition arp = song.Track("Example_Track_Arp");
        EffectDefinition opening = lowPass(1_200, 20);
        SongProducer.Chain(arp, 0.0, clean(220, -2, 1), opening, widen(30));
        automate(arp, opening, "cutoff", (0, 500), (8, 1_800), (16, 2_400), (40, 700), (46.9, 9_000), (47, 1_500), (64, 600));
        SongProducer.Sends(arp, 0.22, 0.25);

        // Stimmen: in den Mitten Platz, Zischlaute gezähmt, damit nichts scharf wird.
        foreach ((string name, double hall, double echo) in (ReadOnlySpan<(string, double, double)>)[("Example_Track_Robot", 0.12, 0.12), ("Example_Track_Signal", 0.18, 0.2), ("Example_Track_Choir", 0.24, 0.08),
            ("Example_Track_Answer", 0.2, 0.16), ("Example_Track_Vowels", 0.3, 0.0), ("Example_Track_Stutter", 0.2, 0.2), ("Example_Track_Robot2", 0.4, 0.45)])
        {
            TrackDefinition voice = song.Track(name);
            SongProducer.Chain(voice, 0.0, Effect("eq", ("lowCut", 110), ("midFrequency", 2_200), ("midGain", 2), ("midQuality", 0.7), ("highFrequency", 5_500), ("highGain", 2.5)),
                Effect("compressor", ("threshold", -24), ("ratio", 2.5), ("attack", 10), ("release", 120), ("makeup", 3)));
            SongProducer.Sends(voice, hall, echo);
        }

        TrackDefinition pad = song.Track("Example_Track_Pad");
        EffectDefinition speaking = Effect("vocoder", ("bands", 4), ("character", 2), ("release", 140), ("attack", 4), ("width", 70), ("unvoiced", 25), ("mix", 80));
        speaking.VoiceSource = new VoiceSourceDefinition { Kind = VoiceSourceKind.Track, TrackIdentifier = drums.Identifier, IsPreFader = true };
        SongProducer.Chain(pad, 0.0, speaking, clean(180, -2, 1), widen(30));
        SongProducer.Sends(pad, 0.3, 0.1);
        TrackDefinition vowels = song.Track("Example_Track_Vowels");
        automate(vowels.AutomationLanes, RoutingKeys.Volume, (0, -10), (32, -10), (40, -5), (46.9, -3), (47, -40), (55.9, -40), (56, -9), (64, -9));
        TrackDefinition motif = song.Track("Example_Track_Motif");
        SongProducer.Chain(motif, 0.0, clean(200, -1, 0), widen(25));
        SongProducer.Sends(motif, 0.32, 0.15);

        song.Master(-1, 3, 4, 8, 4);
        EffectDefinition buildup = Effect("buildup", ("amount", 0), ("filter", 380), ("resonance", 25), ("noise", 30), ("wash", 60));
        song.Project.MasterEffects.Insert(0, buildup);
        automate(song.Project.MasterAutomation, RoutingKeys.EffectParameter(buildup.Identifier, "amount"), (0, 0), (40, 0), (44, 25), (46.95, 90), (47, 0));
        automate(song.Project.MasterAutomation, RoutingKeys.Volume, (0, -1), (8, -1.5), (15.9, -1.5), (16, 0), (24, -1.5), (32, -3), (40, -4), (46.9, -2.5), (47, -1), (48, 0), (59.9, 0), (60, -2), (64, -4));
    }

    // Mitgelieferter Satz als Stimme; frei laufend beginnt er mit jeder Wiederholung auf dem Schlag.
    private static VoiceSourceDefinition spoken(string identifier, bool isRetriggered = false)
        => new() { Kind = VoiceSourceKind.BuiltIn, BuiltInIdentifier = identifier, IsRetriggered = isRetriggered, IsLooped = !isRetriggered, IsTempoFitted = true };
}
