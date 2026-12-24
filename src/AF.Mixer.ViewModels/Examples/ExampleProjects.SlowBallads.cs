using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>
/// Zwei langsame Balladen, eigene Kompositionen: „Winterlicht“, eine Klavierballade mit Streicher-Schwarm und warmem Horn,
/// und „Briefe um Mitternacht“, ein ruhiger Walzer mit E-Piano, Flöte und Orgel.
/// </summary>
public static partial class ExampleProjects
{
    // ── Klavierballade: „Winterlicht“ (D-Dur, 66 BPM) ────────────────────────────────────────────────────────────────
    private static ProjectDocument CreatePianoBallad(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 66, keyRoot: 2, isMinor: false);
        builder.Section("intro", "D A Bm G");
        builder.Section("verse", "D A Bm G D A G A");
        builder.Section("chorus", "G A F#m Bm G A D D");
        builder.Section("verse", "D A Bm G");
        builder.Section("chorus", "G A F#m Bm G A D D");
        builder.Section("outro", "G A D D");

        // Klavier: gebrochene Akkorde in Achteln, darüber die Melodie von Intro, Strophe und Schluss.
        TrackDefinition piano = builder.Melody("Example_Track_Piano", InstrumentKind.Keys, "keys.ballad-grand", "track-blue", -4.0);
        piano.SendLevels = [0.35, 0.0];
        builder.Arpeggio(piano, 0, 34, "0-1-2-3-4-3-2-1-", 50, 0.42);
        builder.Arpeggio(piano, 34, 35, "0-1-2-3-4-------", 50, 0.4);
        const string verse = "0:2:F#4 2:1:E4 3:1:D4 4:3:E4 7:1:C#4 8:2:D4 10:1:F#4 11:1:A4 12:3:B4 15:1:A4";
        const string verseEnd = "0:2:F#4 2:1:A4 3:1:D5 4:3:C#5 7:1:A4 8:2:B4 10:1:A4 11:1:G4 12:3:E4 15:1:A4";
        builder.Play(piano, 0, "0:3:F#4 3:1:A4 4:4:E4 8:3:D4 11:1:F#4 12:4:G4");
        builder.Play(piano, 4, verse);
        builder.Play(piano, 8, verseEnd);
        builder.Play(piano, 20, verse);
        builder.Play(piano, 32, "0:2:B4 2:2:G4 4:2:A4 6:2:C#5 8:4:D5");

        // Warmes Horn aus AF Poly: der Refrain, in Akkorden.
        TrackDefinition horn = builder.Melody("Example_Track_Melody", InstrumentKind.Poly, "poly.p5-soft-horn-brass", "track-orange", -10.5);
        horn.SendLevels = [0.35, 0.0];
        const string chorus = "0:2:B4 2:1:A4 3:1:B4 4:2:C#5 6:1:B4 7:1:A4 8:2:A4 10:2:C#5 12:3:B4 15:1:F#4"
            + " 16:2:G4 18:1:A4 19:1:B4 20:2:C#5 22:2:E5 24:3:D5 27:1:A4 28:4:F#4";
        builder.Play(horn, 12, chorus);
        builder.Play(horn, 24, chorus);
        builder.Harmonize(horn);

        // Streicher aus AF Schwarm: jede Stimme gleitet zum nächsten Akkord. Erst im Refrain, danach bis zum Schluss.
        TrackDefinition strings = builder.ChordTrack("Example_Track_Strings", InstrumentKind.Swarm, "swarm.great-strings", "track-teal", -11.0, 60, ChordPattern.Sustain);
        strings.Clips.RemoveAll(clip => clip.StartBeat < builder.SectionStart(2));
        Legato(strings);
        EndBefore(strings, builder.BarStart(35));
        strings.InstrumentMacros["attack"] = 350;
        strings.InstrumentMacros["light"] = 48;

        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.MonoSynth, "mono.smooth-bass", "track-violet", -9.0);
        builder.Riff(bass, 8, 12, "R---------------", 33, 0.7);
        builder.Riff(bass, 12, 20, "R-------R-----F-", 33, 0.75);
        builder.Riff(bass, 20, 24, "R---------------", 33, 0.7);
        builder.Riff(bass, 24, 32, "R-------R-----F-", 33, 0.75);
        builder.Riff(bass, 32, 35, "R---------------", 33, 0.65);

        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.acoustic-songwriter", "track-red", -14.5);
        foreach (int start in (int[])[12, 24])
        {
            builder.Drums(drums, start, start + 8, (Kick, "x.......o.o....."), (Snare, "....o.......o..."), (HatClosed, "o.g.o.g.o.g.o.g."));
        }

        builder.Drums(drums, 20, 24, (Kick, "o.......o......."), (Rim, "....g.......g..."), (HatClosed, "g...g...g...g..."));
        return builder.Finish();
    }

    // ── Walzer: „Briefe um Mitternacht“ (a-Moll, 76 BPM, 3/4) ────────────────────────────────────────────────────────
    private static ProjectDocument CreateWaltz(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 76, keyRoot: 9, isMinor: true);
        const string verseChords = "Am:3 Em:3 F:3 C:3 Dm:3 Am:3 Bm7b5:3 E:3";
        const string chorusChords = "F:3 G:3 C:3 Am:3 F:3 Dm:3 E:3 E:3";
        builder.Section("intro", "Am:3 F:3 C:3 E:3");
        builder.Section("verse", verseChords);
        builder.Section("chorus", chorusChords);
        builder.Section("verse", verseChords);
        builder.Section("breakdown", "F:3 C:3 Dm:3 E:3");
        builder.Section("chorus", chorusChords);
        builder.Section("outro", "Am:3 F:3 Am:3 Am:3");

        // E-Piano: der Walzer selbst – auf Zwei und Drei ein leiser Akkord, die Eins gehört dem Bass.
        TrackDefinition keys = builder.Melody("Example_Track_Keys", InstrumentKind.Keys, "keys.suitcase-tine", "track-blue", -6.0);
        keys.SendLevels = [0.3, 0.0];
        foreach (string voice in (string[])["....0---0---....", "....1---1---....", "....2---2---...."])
        {
            builder.Arpeggio(keys, 0, 42, voice, 59, 0.5);
        }

        builder.Arpeggio(keys, 42, 43, "0-1-2-------....", 59, 0.5);
        builder.Play(keys, 0, "0:3:E5 3:3:C5 6:2:G4 8:1:C5 9:3:B4");
        builder.Play(keys, 28, "0:3:A4 3:3:G4 6:2:F4 8:1:A4 9:3:G#4");

        // Flöte aus AF Poly mit einer zweiten Stimme darunter.
        TrackDefinition flute = builder.Melody("Example_Track_Flute", InstrumentKind.Poly, "poly.juno60-flute", "track-green", -7.0);
        flute.SendLevels = [0.4, 0.15];
        const string verse = "0:2:C5 2:1:B4 3:2:B4 5:1:G4 6:2:A4 8:1:C5 9:3:G4 12:2:F4 14:1:A4 15:2:E4 17:1:A4 18:2:D5 20:1:B4 21:3:G#4";
        const string chorus = "0:2:C5 2:1:A4 3:2:D5 5:1:B4 6:2:E5 8:1:D5 9:3:C5 12:2:A4 14:1:C5 15:2:D5 17:1:A4 18:3:B4 21:2:G#4 23:1:B4";
        builder.Play(flute, 4, verse);
        builder.Play(flute, 12, chorus);
        builder.Play(flute, 20, verse);
        builder.Play(flute, 32, chorus);
        builder.Play(flute, 40, "0:2:C5 2:1:B4 3:3:A4 6:3:A4");
        builder.Harmonize(flute, 1);

        // Fläche aus AF Schwarm in Strophe zwei, Refrain und Schluss.
        TrackDefinition pad = builder.ChordTrack("Example_Track_Pad", InstrumentKind.Swarm, "swarm.velvet", "track-teal", -14.0, 60, ChordPattern.Sustain);
        KeepSections(builder.Project, pad, "chorus", "breakdown", "outro");
        Legato(pad);
        EndBefore(pad, builder.BarStart(43));

        TrackDefinition organ = builder.ChordTrack("Example_Track_Organ", InstrumentKind.Organ, "organ.soft-ballad", "track-amber", -17.0, 62, ChordPattern.Sustain);
        KeepSections(builder.Project, organ, "chorus");
        organ.SendLevels = [0.3, 0.0];

        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.MonoSynth, "mono.smooth-bass", "track-violet", -9.0);
        builder.Riff(bass, 4, 12, "R-----------....", 33, 0.75);
        builder.Riff(bass, 12, 20, "R-------F---....", 33, 0.75);
        builder.Riff(bass, 20, 28, "R-----------....", 33, 0.75);
        builder.Riff(bass, 32, 40, "R-------F---....", 33, 0.75);
        builder.Riff(bass, 40, 43, "R-----------....", 33, 0.7);

        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.acoustic-jazz", "track-red", -12.5);
        foreach ((int from, int to) in ((int, int)[])[(12, 20), (20, 28), (32, 40)])
        {
            builder.Drums(drums, from, to, (Kick, "o..............."), (HatClosed, "....o...o......."), (Ride, "o...g.g.g......."));
        }

        return builder.Finish();
    }
}
