using AF.Mixer.Dsp.Instruments.Wave;
using Group = AF.Mixer.Dsp.Instruments.Nebula.NebulaPresetCategories;
using Target = AF.Mixer.Dsp.Instruments.Nebula.NebulaModDestination;
using Origin = AF.Mixer.Dsp.Instruments.Nebula.NebulaModSource;

namespace AF.Mixer.Dsp.Instruments.Nebula;

/// <summary>Die 64 Werksklänge von AF Nebula.</summary>
public static partial class NebulaPresets
{
    // Pegelabgleich je Klang in dB (gemessen: der lautere von kurzem und gehaltenem C-Dur-Akkord, Ziel −20 LUFS).
    private static readonly Dictionary<string, double> s_trims = new(StringComparer.Ordinal)
    {
        ["star-mist"] = 0.6, // gemessen -20.6 LUFS
        ["velvet-orbit"] = -0.1, // gemessen -19.9 LUFS
        ["breathing-moon"] = -3.5, // gemessen -16.5 LUFS
        ["frozen-second"] = 8.0, // gemessen -28.0 LUFS
        ["slow-glacier"] = -1.6, // gemessen -18.4 LUFS; gehalten
        ["tape-memory"] = -5.2, // gemessen -14.8 LUFS
        ["cathedral-dust"] = -2.2, // gemessen -17.8 LUFS
        ["green-aurora"] = -2.6, // gemessen -17.4 LUFS
        ["golden-thread"] = -0.1, // gemessen -19.9 LUFS; gehalten
        ["vowel-tide"] = -2.0, // gemessen -18.0 LUFS; gehalten
        ["thousand-angels"] = -0.4, // gemessen -19.6 LUFS
        ["monks-at-dawn"] = -4.4, // gemessen -15.6 LUFS
        ["whispering-wall"] = 0.9, // gemessen -20.9 LUFS
        ["stutter-singer"] = -0.1, // gemessen -19.9 LUFS; gehalten
        ["overtone-road"] = 0.3, // gemessen -20.3 LUFS
        ["lost-lullaby"] = 3.7, // gemessen -23.7 LUFS
        ["bowed-horizon"] = -2.2, // gemessen -17.8 LUFS; gehalten
        ["solo-cello-cloud"] = 4.4, // gemessen -24.4 LUFS
        ["paper-orchestra"] = -0.4, // gemessen -19.6 LUFS
        ["bamboo-forest"] = -1.2, // gemessen -18.8 LUFS; gehalten
        ["harp-shower"] = 6.2, // gemessen -26.2 LUFS
        ["nylon-rain"] = 4.7, // gemessen -24.7 LUFS
        ["felt-snow"] = 9.9, // gemessen -29.9 LUFS
        ["reed-organ-ghost"] = -3.0, // gemessen -17.0 LUFS
        ["glass-rainbow"] = 6.2, // gemessen -26.2 LUFS
        ["music-box-dream"] = 2.9, // gemessen -22.9 LUFS
        ["temple-bowls"] = 5.4, // gemessen -25.4 LUFS
        ["bell-mist"] = 3.8, // gemessen -23.8 LUFS; gehalten
        ["ice-crystals"] = 6.0, // gemessen -26.0 LUFS
        ["finger-on-rim"] = 2.7, // gemessen -22.7 LUFS; gehalten
        ["kalimba-garden"] = 9.9, // gemessen -29.9 LUFS
        ["marimba-swarm"] = 5.1, // gemessen -25.1 LUFS
        ["solid-ground"] = 2.9, // gemessen -22.9 LUFS
        ["bowed-bass"] = 5.7, // gemessen -25.7 LUFS
        ["throat-bass"] = -2.6, // gemessen -17.4 LUFS
        ["grain-digger"] = -3.8, // gemessen -16.2 LUFS; gehalten
        ["pulse-of-earth"] = 6.2, // gemessen -26.2 LUFS
        ["felt-hammer-bass"] = 9.7, // gemessen -29.7 LUFS
        ["sub-choir"] = -0.7, // gemessen -19.3 LUFS
        ["magma"] = -9.8, // gemessen -11.0 LUFS; gehalten, schwankt um 1 dB
        ["silver-voice"] = 4.3, // gemessen -24.3 LUFS
        ["flute-of-dust"] = 1.5, // gemessen -21.5 LUFS
        ["violin-comet"] = 3.7, // gemessen -23.7 LUFS; gehalten
        ["horn-of-light"] = 0.5, // gemessen -20.5 LUFS; gehalten
        ["pocket-circuit"] = -0.5, // gemessen -19.5 LUFS
        ["clarinet-shadow"] = 2.8, // gemessen -22.8 LUFS; gehalten
        ["saw-meteor"] = -0.7, // gemessen -19.3 LUFS
        ["singing-glass"] = 5.4, // gemessen -25.4 LUFS
        ["grain-clock"] = 4.1, // gemessen -24.1 LUFS
        ["dust-engine"] = -0.6, // gemessen -19.4 LUFS
        ["marimba-machine"] = 4.1, // gemessen -24.1 LUFS; gehalten
        ["broken-harp"] = 4.6, // gemessen -24.6 LUFS; gehalten
        ["night-train"] = -0.8, // gemessen -19.2 LUFS; gehalten
        ["sparkling-steps"] = 3.1, // gemessen -23.1 LUFS; gehalten
        ["reverse-machine"] = 10.1, // gemessen -30.1 LUFS; gehalten
        ["choir-pulse"] = 0.2, // gemessen -20.2 LUFS
        ["rainy-night"] = -5.1, // gemessen -14.9 LUFS
        ["coastline"] = 0.8, // gemessen -20.8 LUFS; gehalten
        ["campfire-story"] = 2.3, // gemessen -22.3 LUFS
        ["cricket-meadow"] = 3.9, // gemessen -23.9 LUFS; gehalten
        ["shortwave-ghosts"] = 1.8, // gemessen -21.8 LUFS
        ["deep-space"] = 3.5, // gemessen -23.5 LUFS; gehalten
        ["particle-storm"] = 4.7, // gemessen -24.7 LUFS
        ["underwater-city"] = 4.3, // gemessen -24.3 LUFS; gehalten
    };

    private static IReadOnlyList<(InstrumentPreset<NebulaParameters>, string)> createAll() =>
    [
        // ---- Flächen ----
        create("star-mist", "Star Mist", "Sternennebel", Group.Pad, sound =>
        {
            cloud(sound, "voice.choir", 0.15, 290, 20).drift(0.12, 0.28).scatter(5, 0.95).leap(0.14);
            cloud(sound, "glass.harp", 0.1, 180, 12, 0.45).drift(0.1, 0.3).scatter(4, 1.0).leap(0.35, NebulaIntervals.Both);
            envelope(sound, 450, 1_000, 1.0, 1_800);
            filter(sound, 9_000);
            hall(sound, 0.28, 4.2, 0.8);
        }),
        create("velvet-orbit", "Velvet Orbit", "Samtene Umlaufbahn", Group.Pad, sound =>
        {
            cloud(sound, "strings.ensemble", 0.2, 380, 16).drift(0.08, 0.2).scatter(6, 0.9);
            cloud(sound, "electronic.saw", 0.18, 420, 12, 0.5).drift(0.03, 0.1).scatter(7, 0.7);
            envelope(sound, 600, 1_000, 1.0, 2_000);
            filter(sound, 3_600, 0.1);
            sway(sound, 0.13, Target.Cutoff, 0.12);
            chorus(sound, 0.3);
            hall(sound, 0.24, 3.2);
        }),
        create("breathing-moon", "Breathing Moon", "Atmender Mond", Group.Pad, sound =>
        {
            cloud(sound, "winds.flute", 0.3, 520, 12).drift(0.1, 0.3).scatter(5, 0.8);
            cloud(sound, "winds.horn", 0.3, 460, 10, 0.6).drift(0.06, 0.2).scatter(4, 0.6);
            cloud(sound, "nature.wind", 0.4, 700, 8, 0.22).drift(0.3, 0.6).scatter(0, 1.0);
            envelope(sound, 700, 1_000, 1.0, 1_900);
            sway(sound, 0.2, Target.Amplitude, 0.22);
            hall(sound, 0.26, 3.8, 0.75);
        }),
        create("frozen-second", "Frozen Second", "Gefrorene Sekunde", Group.Pad, sound =>
        {
            cloud(sound, "strings.piano", 0.05, 600, 14).drift(0.0, 0.06, noteOffset: 0.0).scatter(3, 0.9);
            cloud(sound, "glass.harp", 0.4, 480, 10, 0.4, 12).drift(0.05, 0.3).scatter(5, 1.0);
            envelope(sound, 260, 1_000, 1.0, 2_600);
            filter(sound, 6_500);
            hall(sound, 0.34, 5.5, 0.9);
        }),
        create("slow-glacier", "Slow Glacier", "Langsamer Gletscher", Group.Pad, sound =>
        {
            cloud(sound, "metal.bowl", 0.3, 800, 10).drift(0.04, 0.4).scatter(4, 1.0);
            cloud(sound, "strings.cello", 0.35, 700, 10, 0.6, -12).drift(0.05, 0.3).scatter(4, 0.6);
            cloud(sound, "voice.whisper", 0.2, 260, 18, 0.16).drift(0.2, 0.8).scatter(0, 1.0);
            envelope(sound, 1_200, 1_000, 1.0, 3_000);
            filter(sound, 4_800);
            hall(sound, 0.36, 6.5, 0.95);
        }),
        create("tape-memory", "Tape Memory", "Banderinnerung", Group.Pad, sound =>
        {
            cloud(sound, "electronic.tape", 0.1, 340, 18).drift(0.35, 0.12).scatter(9, 0.8).leap(0.08, NebulaIntervals.Fifth);
            envelope(sound, 300, 1_000, 1.0, 1_300);
            filter(sound, 4_200, 0.08);
            sway(sound, 0.45, Target.Pitch, 0.006);
            drive(sound, 0.18);
            hall(sound, 0.2, 2.6);
        }),
        create("cathedral-dust", "Cathedral Dust", "Kathedralenstaub", Group.Pad, sound =>
        {
            cloud(sound, "winds.organ", 0.3, 90, 70).drift(0.08, 0.5).scatter(5, 1.0, 0.5, 0.3);
            cloud(sound, "voice.choir", 0.5, 420, 12, 0.6).drift(0.06, 0.3).scatter(5, 0.8);
            envelope(sound, 380, 1_000, 1.0, 1_700);
            hall(sound, 0.4, 6.0, 0.95);
        }),
        create("green-aurora", "Green Aurora", "Grünes Polarlicht", Group.Pad, sound =>
        {
            sound.Order = NebulaOrder.Timbre;
            cloud(sound, "voice.woman", 0.3, 300, 18).drift(0.25, 0.25, NebulaTravel.PingPong).scatter(5, 0.9).mapped(0.35);
            cloud(sound, "strings.ensemble", 0.4, 340, 14, 0.7).drift(0.18, 0.3, NebulaTravel.PingPong).scatter(5, 1.0).mapped(0.5);
            cloud(sound, "glass.harp", 0.6, 260, 10, 0.4, 12).drift(0.3, 0.4, NebulaTravel.PingPong).scatter(3, 1.0).mapped(0.4);
            envelope(sound, 500, 1_000, 1.0, 1_900);
            sway(sound, 0.17, Target.Texture, 0.35);
            hall(sound, 0.28, 3.8, 0.8);
        }),

        // ---- Stimmen ----
        create("golden-thread", "Golden Thread", "Goldfaden", Group.Voice, sound =>
        {
            cloud(sound, "voice.woman", 0.06, 90, 50).drift(0.5, 0.02, noteOffset: 0.0).locked(0.7, 0.06).scatter(0, 0.3, 0.05);
            envelope(sound, 40, 600, 0.9, 260);
            echo(sound, 0.16);
            hall(sound, 0.2, 2.4);
        }),
        create("vowel-tide", "Vowel Tide", "Vokalflut", Group.Voice, sound =>
        {
            cloud(sound, "voice.woman", 0.1, 160, 34).drift(0.7, 0.06).locked(0.9).scatter(0, 0.7);
            cloud(sound, "voice.man", 0.3, 180, 28, 0.7).drift(0.55, 0.06).locked(0.9).scatter(0, 0.7);
            envelope(sound, 160, 1_000, 1.0, 700);
            unison(sound, 2, 9, 0.3);
            hall(sound, 0.24, 3.0);
        }),
        create("thousand-angels", "Thousand Angels", "Tausend Engel", Group.Voice, sound =>
        {
            cloud(sound, "voice.choir", 0.1, 340, 26).drift(0.15, 0.3).scatter(8, 1.0).leap(0.22);
            cloud(sound, "voice.woman", 0.2, 260, 16, 0.6, 12).drift(0.2, 0.4).scatter(9, 1.0);
            envelope(sound, 380, 1_000, 1.0, 1_600);
            hall(sound, 0.38, 5.0, 0.9);
        }),
        create("monks-at-dawn", "Monks at Dawn", "Mönche im Morgengrauen", Group.Voice, sound =>
        {
            cloud(sound, "voice.man", 0.2, 420, 16).drift(0.25, 0.12).locked(0.8, 0.1).scatter(0, 0.5);
            cloud(sound, "voice.throat", 0.3, 380, 14, 0.5).drift(0.3, 0.1).locked(0.6).scatter(0, 0.7);
            envelope(sound, 260, 1_000, 1.0, 900);
            unison(sound, 2, 11, 0.5);
            hall(sound, 0.36, 5.2, 0.9);
        }),
        create("whispering-wall", "Whispering Wall", "Flüsternde Wand", Group.Voice, sound =>
        {
            cloud(sound, "voice.whisper", 0.1, 130, 34, 0.7).drift(0.8, 0.5).scatter(0, 1.0, 0.4, 0.0, 0.2);
            cloud(sound, "voice.choir", 0.4, 360, 12, 0.6).drift(0.1, 0.3).scatter(5, 0.8);
            envelope(sound, 220, 1_000, 1.0, 1_100);
            sway(sound, 0.3, Target.Position1, 0.25, WaveLfoShape.SmoothRandom);
            hall(sound, 0.3, 3.6);
        }),
        create("stutter-singer", "Stutter Singer", "Stottersänger", Group.Voice, sound =>
        {
            cloud(sound, "voice.woman", 0.05, 120, 8).drift(0.5, 0.0, noteOffset: 0.0).locked(0.8).beat(WaveSyncDivision.Sixteenth, 0.9).shape(0.35, -0.2, 0.0).scatter(0, 0.5, 0.15);
            envelope(sound, 3, 600, 1.0, 180);
            echo(sound, 0.22, WaveSyncDivision.Eighth);
            hall(sound, 0.14, 1.8);
        }),
        create("overtone-road", "Overtone Road", "Obertonstraße", Group.Voice, sound =>
        {
            cloud(sound, "voice.throat", 0.05, 110, 44).drift(0.45, 0.02, noteOffset: 0.0).locked(0.0, 0.12).scatter(0, 0.4);
            envelope(sound, 60, 800, 1.0, 320);
            solo(sound, 90);
            echo(sound, 0.14);
            hall(sound, 0.2, 2.6);
        }),
        create("lost-lullaby", "Lost Lullaby", "Verlorenes Wiegenlied", Group.Voice, sound =>
        {
            cloud(sound, "voice.woman", 0.4, 240, 14).drift(0.2, 0.15).locked(1.0).shape(1.0, -0.4).scatter(0, 0.7, 0.4, 0.4);
            cloud(sound, "glass.musicbox", 0.0, 420, 4, 0.5, 12).drift(0.4, 0.4).plucked().scatter(3, 0.9, 0.3);
            envelope(sound, 90, 1_600, 0.7, 1_100);
            hall(sound, 0.32, 3.8);
        }),

        // ---- Saiten und Bläser ----
        create("bowed-horizon", "Bowed Horizon", "Gestrichener Horizont", Group.Acoustic, sound =>
        {
            cloud(sound, "strings.cello", 0.1, 260, 26).drift(0.35, 0.08).locked(0.5).scatter(0, 0.5);
            cloud(sound, "strings.violin", 0.2, 240, 22, 0.55).drift(0.3, 0.1).locked(0.5).scatter(0, 0.7);
            envelope(sound, 240, 1_000, 1.0, 800);
            unison(sound, 2, 8, 0.4);
            hall(sound, 0.24, 3.0);
        }),
        create("solo-cello-cloud", "Cello in the Mist", "Cello im Nebel", Group.Acoustic, sound =>
        {
            cloud(sound, "strings.cello", 0.06, 100, 48).drift(0.6, 0.015, noteOffset: 0.0).locked(0.4).scatter(0, 0.15, 0.05);
            cloud(sound, "strings.cello", 0.4, 420, 10, 0.4).drift(0.1, 0.4).scatter(6, 1.0).leap(0.3);
            envelope(sound, 70, 800, 1.0, 420);
            solo(sound, 60);
            hall(sound, 0.28, 3.2);
        }),
        create("paper-orchestra", "Paper Orchestra", "Papierorchester", Group.Acoustic, sound =>
        {
            cloud(sound, "strings.ensemble", 0.1, 60, 90).drift(0.4, 0.3).scatter(7, 1.0, 0.5, 0.4);
            cloud(sound, "winds.horn", 0.2, 80, 50, 0.6, -12).drift(0.3, 0.3).scatter(5, 0.8, 0.4, 0.3);
            envelope(sound, 120, 1_000, 1.0, 600);
            hall(sound, 0.22, 2.8);
        }),
        create("bamboo-forest", "Bamboo Forest", "Bambuswald", Group.Acoustic, sound =>
        {
            cloud(sound, "winds.bamboo", 0.02, 140, 38).drift(0.9, 0.02, noteOffset: 0.0).scatter(3, 0.3, 0.1);
            cloud(sound, "nature.brook", 0.3, 300, 14, 0.12).drift(0.5, 0.8).scatter(0, 1.0);
            envelope(sound, 20, 1_000, 1.0, 500);
            echo(sound, 0.18);
            hall(sound, 0.3, 3.4, 0.8);
        }),
        create("harp-shower", "Harp Shower", "Harfenschauer", Group.Acoustic, sound =>
        {
            cloud(sound, "strings.harp", 0.0, 420, 14).drift(0.4, 0.5).plucked().scatter(3, 1.0, 0.5).leap(0.4, NebulaIntervals.Both);
            envelope(sound, 3, 2_600, 0.55, 1_300);
            filter(sound, 7_500);
            hall(sound, 0.26, 3.0);
        }),
        create("nylon-rain", "Nylon Rain", "Saitenregen", Group.Acoustic, sound =>
        {
            cloud(sound, "strings.guitar", 0.0, 300, 11).drift(0.5, 0.6).plucked().scatter(4, 0.9, 0.5).leap(0.25);
            cloud(sound, "strings.guitar", 0.3, 520, 10, 0.4).drift(0.1, 0.4).scatter(5, 0.8);
            envelope(sound, 4, 2_200, 0.6, 900);
            filter(sound, 7_000);
            echo(sound, 0.16);
            hall(sound, 0.2, 2.4);
        }),
        create("felt-snow", "Felt Snow", "Filzschnee", Group.Acoustic, sound =>
        {
            cloud(sound, "strings.piano", 0.0, 520, 5).drift(0.3, 0.3).plucked().scatter(2, 0.8, 0.5, 0.5).leap(0.3);
            cloud(sound, "strings.piano", 0.2, 640, 9, 0.6).drift(0.06, 0.2).scatter(4, 0.9);
            envelope(sound, 8, 3_000, 0.7, 1_600);
            filter(sound, 7_000);
            hall(sound, 0.3, 4.0, 0.8);
        }),
        create("reed-organ-ghost", "Ghost of an Organ", "Orgelgeist", Group.Acoustic, sound =>
        {
            cloud(sound, "winds.organ", 0.2, 200, 30).drift(0.15, 0.1).locked().scatter(0, 0.7);
            cloud(sound, "winds.clarinet", 0.3, 260, 16, 0.5).drift(0.2, 0.2).locked(0.4).scatter(0, 0.8);
            envelope(sound, 90, 1_000, 1.0, 700);
            sway(sound, 5.4, Target.Amplitude, 0.1);
            hall(sound, 0.3, 4.2, 0.85);
        }),

        // ---- Glas und Glocken ----
        create("glass-rainbow", "Glass Rainbow", "Glasregenbogen", Group.Glass, sound =>
        {
            cloud(sound, "glass.chimes", 0.0, 380, 13).drift(0.6, 0.6).plucked().scatter(4, 1.0, 0.6).leap(0.35, NebulaIntervals.Both);
            envelope(sound, 3, 2_400, 0.6, 1_600);
            hall(sound, 0.3, 3.8, 0.8);
        }),
        create("music-box-dream", "Music Box Dream", "Spieluhrtraum", Group.Glass, sound =>
        {
            cloud(sound, "glass.musicbox", 0.0, 700, 3).drift(0.0, 0.0, noteOffset: 0.0).shape(0.95, -0.99, 0.0).scatter(1, 0.3, 0.1);
            cloud(sound, "glass.musicbox", 0.1, 240, 12, 0.4, 12).drift(0.3, 0.7).plucked().scatter(6, 1.0, 0.6);
            envelope(sound, 1, 1_900, 0.3, 1_200);
            hall(sound, 0.26, 3.0);
        }),
        create("temple-bowls", "Temple Bowls", "Tempelschalen", Group.Glass, sound =>
        {
            cloud(sound, "metal.bowl", 0.02, 900, 9).drift(0.25, 0.08).scatter(2, 0.9);
            cloud(sound, "metal.bell", 0.02, 800, 4, 0.4).drift(0.3, 0.1).shape(1.0, -0.8).scatter(2, 0.8);
            envelope(sound, 30, 3_500, 0.6, 2_800);
            hall(sound, 0.3, 5.0, 0.9);
        }),
        create("bell-mist", "Bell Mist", "Glockendunst", Group.Glass, sound =>
        {
            cloud(sound, "metal.bell", 0.05, 160, 34).drift(0.12, 0.35).scatter(4, 1.0, 0.4, 0.2).leap(0.2);
            cloud(sound, "glass.harp", 0.3, 400, 10, 0.5).drift(0.1, 0.3).scatter(3, 0.9);
            envelope(sound, 60, 1_800, 0.8, 1_900);
            hall(sound, 0.32, 4.4, 0.85);
        }),
        create("ice-crystals", "Ice Crystals", "Eiskristalle", Group.Glass, sound =>
        {
            cloud(sound, "glass.chimes", 0.2, 50, 60, 0.8, 12).drift(0.3, 0.8).shape(0.8, -0.9).scatter(8, 1.0, 0.7);
            cloud(sound, "glass.harp", 0.2, 500, 9, 0.5).drift(0.08, 0.3).scatter(3, 1.0);
            envelope(sound, 15, 1_600, 0.7, 1_500);
            echo(sound, 0.18, WaveSyncDivision.Eighth, 0.45);
            hall(sound, 0.32, 4.0);
        }),
        create("finger-on-rim", "Finger on the Rim", "Finger am Glasrand", Group.Glass, sound =>
        {
            cloud(sound, "glass.harp", 0.12, 220, 30).drift(0.3, 0.04).locked(0.0, 0.05).scatter(0, 0.6);
            envelope(sound, 280, 1_000, 1.0, 1_000);
            sway(sound, 4.6, Target.Amplitude, 0.08);
            hall(sound, 0.28, 3.6);
        }),
        create("kalimba-garden", "Kalimba Garden", "Kalimbagarten", Group.Glass, sound =>
        {
            cloud(sound, "wood.kalimba", 0.0, 480, 6).drift(0.6, 0.6).plucked().scatter(3, 0.9, 0.5).leap(0.3, NebulaIntervals.Scale);
            envelope(sound, 2, 1_700, 0.4, 800);
            echo(sound, 0.2);
            hall(sound, 0.18, 2.2);
        }),
        create("marimba-swarm", "Marimba Swarm", "Marimbaschwarm", Group.Glass, sound =>
        {
            cloud(sound, "wood.marimba", 0.0, 260, 16).drift(0.4, 0.8).plucked().scatter(4, 1.0, 0.6).leap(0.25);
            envelope(sound, 2, 2_000, 0.5, 700);
            hall(sound, 0.18, 2.0);
        }),

        // ---- Bässe ----
        create("solid-ground", "Solid Ground", "Fester Boden", Group.Bass, sound =>
        {
            cloud(sound, "electronic.saw", 0.22, 80, 60).drift(0.05, 0.01, noteOffset: 0.0).locked(0.0, 0.35).scatter(0, 0.2, 0.0);
            envelope(sound, 3, 500, 0.8, 120);
            filter(sound, 700, 0.2, 2.2);
            sweep(sound, 1, 260);
            solo(sound, 50);
        }),
        create("bowed-bass", "Bowed Bass", "Gestrichener Bass", Group.Bass, sound =>
        {
            cloud(sound, "strings.cello", 0.12, 120, 44).drift(0.5, 0.02, noteOffset: 0.0).locked(0.3, 0.3).scatter(0, 0.2, 0.05);
            envelope(sound, 25, 700, 0.9, 200);
            solo(sound, 60);
            hall(sound, 0.08, 1.6);
        }),
        create("throat-bass", "Throat Bass", "Kehlbass", Group.Bass, sound =>
        {
            cloud(sound, "voice.throat", 0.2, 90, 52).drift(0.8, 0.02, noteOffset: 0.0).locked(0.0, 0.4).scatter(0, 0.3, 0.0);
            envelope(sound, 5, 600, 0.9, 140);
            filter(sound, 2_600, 0.15);
            solo(sound, 45);
            drive(sound, 0.2);
        }),
        create("grain-digger", "Grain Digger", "Körnergräber", Group.Bass, sound =>
        {
            cloud(sound, "electronic.fm", 0.1, 60, 70).drift(1.0, 0.03, noteOffset: 0.0).locked(0.0, 0.3).scatter(0, 0.3, 0.0);
            envelope(sound, 2, 420, 0.75, 110);
            filter(sound, 1_500, 0.25, 1.8);
            sweep(sound, 1, 220);
            solo(sound, 40, PolyphonicPlayMode.Mono);
            drive(sound, 0.3);
        }),
        create("pulse-of-earth", "Pulse of the Earth", "Puls der Erde", Group.Bass, sound =>
        {
            cloud(sound, "electronic.saw", 0.3, 130, 8).drift(0.1, 0.0, noteOffset: 0.0).locked(0.0, 0.25).beat(WaveSyncDivision.Sixteenth).shape(0.6, -0.8, 0.0).scatter(0, 0.2, 0.1);
            envelope(sound, 2, 800, 1.0, 120);
            filter(sound, 1_100, 0.3);
            sway(sound, 0.25, Target.Cutoff, 0.2);
            solo(sound, 0, PolyphonicPlayMode.Mono);
        }),
        create("felt-hammer-bass", "Felt Hammer", "Filzhammer", Group.Bass, sound =>
        {
            cloud(sound, "strings.piano", 0.0, 900, 1.2).drift(0.0, 0.0, noteOffset: 0.0).locked(0.0, 0.25).shape(0.98, -1.0, 0.0).scatter(0, 0.1, 0.0);
            cloud(sound, "strings.piano", 0.03, 140, 30, 0.45).drift(0.1, 0.02, noteOffset: 0.0).locked().scatter(0, 0.3);
            envelope(sound, 1, 1_100, 0.45, 180);
            filter(sound, 1_900, 0.1, 1.2);
            sweep(sound, 1, 300);
            solo(sound, 0, PolyphonicPlayMode.Mono);
        }),
        create("sub-choir", "Sub Choir", "Tiefer Chor", Group.Bass, sound =>
        {
            cloud(sound, "voice.man", 0.25, 160, 36).drift(0.4, 0.05).locked(0.9, 0.45).scatter(0, 0.4, 0.05);
            envelope(sound, 30, 800, 1.0, 260);
            filter(sound, 1_800, 0.1);
            solo(sound, 80);
            hall(sound, 0.1, 2.0);
        }),
        create("magma", "Magma", "Magma", Group.Bass, sound =>
        {
            cloud(sound, "electronic.fm", 0.3, 240, 24).drift(0.3, 0.2).scatter(8, 0.8, 0.3);
            cloud(sound, "nature.fire", 0.2, 200, 16, 0.3, -24).drift(0.6, 0.6).scatter(0, 1.0);
            cloud(sound, "electronic.saw", 0.1, 100, 50, 0.6).drift(0.02, 0.01, noteOffset: 0.0).locked(0.0, 0.5).scatter(0, 0.1);
            envelope(sound, 30, 900, 1.0, 350);
            filter(sound, 1_300, 0.2);
            drive(sound, 0.32);
        }),

        // ---- Melodie ----
        create("silver-voice", "Silver Voice", "Silberstimme", Group.Lead, sound =>
        {
            cloud(sound, "voice.woman", 0.55, 80, 56).drift(0.3, 0.01, noteOffset: 0.0).locked(0.55, 0.08).scatter(0, 0.2, 0.0);
            envelope(sound, 25, 600, 0.9, 220);
            solo(sound, 70);
            echo(sound, 0.2);
            hall(sound, 0.18, 2.4);
        }),
        create("flute-of-dust", "Flute of Dust", "Staubflöte", Group.Lead, sound =>
        {
            cloud(sound, "winds.flute", 0.05, 70, 60).drift(0.7, 0.02, noteOffset: 0.0).locked().scatter(0, 0.2, 0.05);
            cloud(sound, "winds.bamboo", 0.0, 60, 40, 0.3).drift(0.5, 0.1).scatter(6, 0.8, 0.3);
            envelope(sound, 30, 600, 0.95, 260);
            echo(sound, 0.18);
            hall(sound, 0.24, 2.8);
        }),
        create("violin-comet", "Violin Comet", "Geigenkomet", Group.Lead, sound =>
        {
            cloud(sound, "strings.violin", 0.06, 90, 52).drift(0.7, 0.015, noteOffset: 0.0).locked(0.45).scatter(0, 0.15, 0.0);
            cloud(sound, "strings.violin", 0.3, 360, 12, 0.35).drift(0.2, 0.4).scatter(8, 1.0).leap(0.5);
            envelope(sound, 40, 700, 1.0, 380);
            solo(sound, 55);
            hall(sound, 0.26, 3.0);
        }),
        create("horn-of-light", "Horn of Light", "Lichthorn", Group.Lead, sound =>
        {
            cloud(sound, "winds.horn", 0.05, 110, 44).drift(0.5, 0.03, noteOffset: 0.0).locked(0.3, 0.1).scatter(0, 0.3, 0.05);
            envelope(sound, 45, 700, 1.0, 260);
            unison(sound, 2, 8, 0.2);
            filter(sound, 5_200, 0.1, 0.8);
            sweep(sound, 60, 600, 0.5);
            hall(sound, 0.2, 2.6);
        }),
        create("pocket-circuit", "Pocket Circuit", "Taschenschaltkreis", Group.Lead, sound =>
        {
            cloud(sound, "electronic.fm", 0.45, 40, 80).drift(1.4, 0.01, noteOffset: 0.0).locked().scatter(0, 0.3, 0.0);
            envelope(sound, 2, 500, 0.7, 160);
            solo(sound, 35, PolyphonicPlayMode.Mono);
            echo(sound, 0.22, WaveSyncDivision.Eighth);
            drive(sound, 0.15);
        }),
        create("clarinet-shadow", "Clarinet Shadow", "Klarinettenschatten", Group.Lead, sound =>
        {
            cloud(sound, "winds.clarinet", 0.05, 100, 48).drift(0.6, 0.02, noteOffset: 0.0).locked(0.3).scatter(0, 0.15, 0.0);
            cloud(sound, "winds.clarinet", 0.4, 300, 10, 0.35, -12).drift(0.1, 0.3).scatter(5, 0.9);
            envelope(sound, 30, 700, 1.0, 260);
            solo(sound, 50);
            hall(sound, 0.2, 2.4);
        }),
        create("saw-meteor", "Saw Meteor", "Sägezahnmeteor", Group.Lead, sound =>
        {
            cloud(sound, "electronic.saw", 0.42, 70, 60).drift(0.1, 0.02, noteOffset: 0.0).locked(0.0, 0.05).scatter(0, 0.4, 0.0);
            envelope(sound, 4, 600, 0.85, 240);
            unison(sound, 3, 14, 0.25);
            filter(sound, 6_500, 0.15, 1.0);
            sweep(sound, 1, 420, 0.3);
            echo(sound, 0.2);
            hall(sound, 0.16, 2.2);
        }),
        create("singing-glass", "Singing Glass", "Singendes Glas", Group.Lead, sound =>
        {
            cloud(sound, "glass.harp", 0.2, 120, 40).drift(0.4, 0.02, noteOffset: 0.0).locked().scatter(0, 0.2, 0.0);
            envelope(sound, 60, 700, 1.0, 420);
            solo(sound, 110);
            (sound.Lfos[2].RateHz, sound.ModWheelVibrato) = (5.4, 0.4);
            hall(sound, 0.28, 3.4);
        }),

        // ---- Rhythmus ----
        create("grain-clock", "Grain Clock", "Körnertakt", Group.Rhythm, sound =>
        {
            cloud(sound, "voice.choir", 0.3, 90, 8).drift(0.0, 0.5, noteOffset: 0.6).beat(WaveSyncDivision.Sixteenth, 0.85).shape(0.5, -0.7, 0.0).scatter(4, 0.9, 0.4, 0.0, 0.25).leap(0.2);
            cloud(sound, "glass.musicbox", 0.0, 340, 4, 0.55).drift(0.3, 0.1).beat(WaveSyncDivision.Eighth, 0.6).plucked().scatter(2, 0.8, 0.3).leap(0.5);
            envelope(sound, 2, 1_000, 1.0, 420);
            echo(sound, 0.16);
            hall(sound, 0.16, 2.0);
        }),
        create("dust-engine", "Dust Engine", "Staubmotor", Group.Rhythm, sound =>
        {
            cloud(sound, "electronic.circuit", 0.1, 90, 8, 0.7).drift(1.0, 0.3).beat(WaveSyncDivision.Sixteenth, 0.75).shape(0.25, -0.4, 0.0).scatter(0, 1.0, 0.5, 0.3);
            cloud(sound, "electronic.saw", 0.3, 140, 8, 0.6).drift(0.1, 0.1).locked().beat(WaveSyncDivision.Eighth).shape(0.4, -0.8, 0.0).scatter(0, 0.4, 0.2);
            envelope(sound, 1, 1_000, 1.0, 160);
            filter(sound, 5_000, 0.2);
            sway(sound, 0.3, Target.Cutoff, 0.18);
            drive(sound, 0.2);
        }),
        create("marimba-machine", "Marimba Machine", "Marimbamaschine", Group.Rhythm, sound =>
        {
            cloud(sound, "wood.marimba", 0.0, 320, 8).drift(0.0, 0.0, noteOffset: 0.0).beat(WaveSyncDivision.Sixteenth, 0.8).shape(0.95, -0.99, 0.0).scatter(1, 0.8, 0.5).leap(0.3, NebulaIntervals.Both);
            envelope(sound, 1, 1_000, 1.0, 260);
            echo(sound, 0.18, WaveSyncDivision.DottedEighth, 0.4);
            hall(sound, 0.12, 1.6);
        }),
        create("broken-harp", "Broken Harp", "Zerbrochene Harfe", Group.Rhythm, sound =>
        {
            cloud(sound, "strings.harp", 0.0, 380, 6).drift(0.4, 0.3).beat(WaveSyncDivision.EighthTriplet, 0.85).plucked().scatter(3, 1.0, 0.4, 0.0, 0.15).leap(0.45, NebulaIntervals.Both);
            envelope(sound, 1, 1_000, 1.0, 600);
            echo(sound, 0.16, WaveSyncDivision.QuarterTriplet);
            filter(sound, 7_500);
            hall(sound, 0.2, 2.6);
        }),
        create("night-train", "Night Train", "Nachtzug", Group.Rhythm, sound =>
        {
            cloud(sound, "electronic.tape", 0.1, 150, 8).drift(0.4, 0.05).beat(WaveSyncDivision.Eighth).shape(0.5, 0.6, 0.0).scatter(4, 0.6, 0.2, 0.0, 0.3);
            cloud(sound, "electronic.radio", 0.3, 60, 8, 0.22).drift(0.6, 0.5).beat(WaveSyncDivision.Sixteenth, 0.6).shape(0.3, -0.5, 0.0).scatter(0, 1.0, 0.5);
            cloud(sound, "strings.cello", 0.2, 300, 14, 0.5, -12).drift(0.2, 0.1).locked().scatter(0, 0.4);
            envelope(sound, 4, 1_000, 1.0, 300);
            filter(sound, 4_200, 0.12);
            hall(sound, 0.16, 2.2);
        }),
        create("sparkling-steps", "Sparkling Steps", "Funkelnde Schritte", Group.Rhythm, sound =>
        {
            cloud(sound, "glass.chimes", 0.0, 260, 8).drift(0.5, 0.5).beat(WaveSyncDivision.Sixteenth, 0.55).plucked().scatter(3, 1.0, 0.5).leap(0.4, NebulaIntervals.Scale);
            cloud(sound, "voice.woman", 0.3, 260, 14, 0.4).drift(0.3, 0.2).locked(0.8).scatter(0, 0.7);
            envelope(sound, 3, 1_000, 1.0, 700);
            echo(sound, 0.2);
            hall(sound, 0.22, 2.8);
        }),
        create("reverse-machine", "Reverse Machine", "Rückwärtsmaschine", Group.Rhythm, sound =>
        {
            cloud(sound, "strings.piano", 0.08, 230, 8).drift(0.2, 0.1).beat(WaveSyncDivision.Eighth).shape(0.9, 0.95, 0.0).scatter(2, 0.7, 0.2, 0.0, 1.0);
            cloud(sound, "strings.piano", 0.0, 300, 8, 0.6, 12).drift(0.3, 0.2).beat(WaveSyncDivision.DottedEighth, 0.8).plucked().scatter(2, 0.9, 0.3);
            envelope(sound, 2, 1_000, 1.0, 400);
            hall(sound, 0.2, 2.4);
        }),
        create("choir-pulse", "Choir Pulse", "Chorpuls", Group.Rhythm, sound =>
        {
            cloud(sound, "voice.choir", 0.15, 380, 20).drift(0.15, 0.2).scatter(5, 0.9);
            envelope(sound, 5, 1_000, 1.0, 380);
            sound.Steps.Division = WaveSyncDivision.Sixteenth;
            sound.Steps.Length = 16;
            sound.Steps.Values = [1.0, -0.7, 0.3, -0.8, 0.8, -0.8, 0.5, -0.4, 1.0, -0.8, 0.2, -0.8, 0.9, -0.3, 0.6, -0.8];
            sound.Modulate(Origin.Steps, Target.Amplitude, 0.75);
            filter(sound, 7_000, 0.12);
            hall(sound, 0.2, 2.6);
        }),

        // ---- Landschaften ----
        create("rainy-night", "Rainy Night", "Regennacht", Group.Landscape, sound =>
        {
            cloud(sound, "strings.cello", 0.3, 520, 14).drift(0.1, 0.15).scatter(4, 0.6);
            cloud(sound, "nature.rain", 0.3, 420, 14, 0.42).drift(0.9, 0.8).scatter(0, 1.0);
            cloud(sound, "glass.harp", 0.3, 380, 6, 0.35).drift(0.1, 0.4).scatter(3, 1.0).leap(0.4);
            envelope(sound, 420, 1_000, 1.0, 1_800);
            filter(sound, 7_000);
            hall(sound, 0.24, 3.6);
        }),
        create("coastline", "Coastline", "Küstenlinie", Group.Landscape, sound =>
        {
            cloud(sound, "nature.waves", 0.1, 900, 9, 0.55).drift(0.7, 0.15).scatter(0, 1.0);
            cloud(sound, "winds.horn", 0.3, 640, 9, 0.6).drift(0.06, 0.2).scatter(3, 0.5);
            cloud(sound, "voice.choir", 0.4, 460, 10, 0.45).drift(0.08, 0.3).scatter(5, 0.9);
            envelope(sound, 900, 1_000, 1.0, 2_600);
            hall(sound, 0.26, 4.0, 0.85);
        }),
        create("campfire-story", "Campfire Story", "Lagerfeuergeschichte", Group.Landscape, sound =>
        {
            cloud(sound, "strings.guitar", 0.0, 460, 6).drift(0.3, 0.4).plucked().scatter(2, 0.6, 0.4);
            cloud(sound, "nature.fire", 0.2, 500, 12, 0.38).drift(1.0, 0.6).scatter(0, 1.0);
            cloud(sound, "voice.whisper", 0.3, 200, 14, 0.12).drift(0.6, 0.6).scatter(0, 0.9);
            envelope(sound, 6, 2_600, 0.7, 1_300);
            hall(sound, 0.16, 2.0);
        }),
        create("cricket-meadow", "Cricket Meadow", "Grillenwiese", Group.Landscape, sound =>
        {
            cloud(sound, "nature.night", 0.2, 700, 9, 0.4).drift(0.8, 0.5).scatter(0, 1.0);
            cloud(sound, "winds.bamboo", 0.1, 420, 10, 0.7).drift(0.2, 0.3).scatter(4, 0.8);
            envelope(sound, 500, 1_000, 1.0, 1_900);
            hall(sound, 0.26, 3.4);
        }),
        create("shortwave-ghosts", "Shortwave Ghosts", "Kurzwellengeister", Group.Landscape, sound =>
        {
            cloud(sound, "electronic.radio", 0.1, 180, 22, 0.55).drift(0.5, 0.4).scatter(0, 1.0, 0.4, 0.0, 0.3);
            cloud(sound, "voice.man", 0.3, 220, 14, 0.6).drift(0.3, 0.4).locked(1.0).scatter(0, 0.9);
            envelope(sound, 240, 1_000, 1.0, 1_100);
            filter(sound, 3_800, 0.2);
            sway(sound, 0.35, Target.Cutoff, 0.25, WaveLfoShape.SmoothRandom);
            echo(sound, 0.22);
            hall(sound, 0.24, 3.0);
        }),
        create("deep-space", "Deep Space", "Tiefer Raum", Group.Landscape, sound =>
        {
            cloud(sound, "metal.gong", 0.1, 900, 9, 0.8).drift(0.15, 0.4).scatter(0, 1.0);
            cloud(sound, "electronic.saw", 0.12, 800, 8, 0.55, -12).drift(0.02, 0.1).scatter(6, 0.7);
            cloud(sound, "glass.harp", 0.2, 600, 6, 0.35, 12).drift(0.05, 0.6).scatter(6, 1.0).leap(0.4, NebulaIntervals.Both);
            envelope(sound, 1_500, 1_000, 1.0, 3_500);
            hall(sound, 0.42, 8.0, 1.0);
        }),
        create("particle-storm", "Particle Storm", "Teilchensturm", Group.Landscape, sound =>
        {
            sound.Order = NebulaOrder.Timbre;
            cloud(sound, "electronic.circuit", 0.4, 40, 90, 0.6).drift(0.9, 0.7).scatter(30, 1.0, 0.6, 0.3, 0.3).mapped(0.7);
            cloud(sound, "electronic.fm", 0.3, 90, 50, 0.7).drift(0.5, 0.6).scatter(12, 1.0, 0.5).leap(0.3, NebulaIntervals.Both).mapped(0.5);
            envelope(sound, 60, 1_000, 1.0, 700);
            filter(sound, 5_500, 0.2);
            sway(sound, 0.4, Target.Position, 0.35, WaveLfoShape.SmoothRandom);
            hall(sound, 0.24, 2.8);
        }),
        create("underwater-city", "Underwater City", "Stadt unter Wasser", Group.Landscape, sound =>
        {
            cloud(sound, "nature.brook", 0.2, 380, 16, 0.4, -12).drift(0.5, 0.7).scatter(0, 1.0);
            cloud(sound, "metal.bell", 0.05, 700, 6, 0.7).drift(0.1, 0.3).scatter(6, 0.9);
            cloud(sound, "voice.choir", 0.6, 520, 9, 0.5, -12).drift(0.06, 0.3).scatter(6, 0.9);
            envelope(sound, 600, 1_000, 1.0, 2_600);
            filter(sound, 1_900, 0.15);
            sway(sound, 0.22, Target.Cutoff, 0.16);
            hall(sound, 0.36, 5.5, 0.95);
        }),
    ];
}
