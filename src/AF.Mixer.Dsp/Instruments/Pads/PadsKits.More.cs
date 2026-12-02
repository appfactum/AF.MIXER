using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>
/// Die Werks-Kits aus den Werks-One-Shots (Etappe D6): 48 Kits in acht Kategorien. Jedes Kit belegt alle 64 Pads nach
/// General MIDI (Bank A: Kick, Snare, Hi-Hats in Choke-Gruppe 1, Toms, Becken; Bank B und C: Percussion von China bis
/// Tamburin), Bank D trägt die 808 auf allen zwölf Tönen (Hip-Hop, Trap; Choke-Gruppe 2) oder Varianten, die letzten vier
/// Pads Effekte. Busse und Summen-Effekt je Kategorie: Hall als Send, bei Trap ein eigener Bus für die 808.
/// </summary>
public static partial class PadsKits
{
    // Notennummern der 808-Töne C … H in Bank D.
    private const int First808Note = 84;

    private static readonly Profile s_hipHop = new("Hip-Hop", ["kick-boom", "kick-round", "kick-lofi", "kick-acoustic"], ["snare-fat", "snare-lofi", "snare-crack", "snare-acoustic"],
        ["clap", "clap-room", "snap"], ["hat-lofi", "hat-closed"], ["hat-open"], ["tom-acoustic", "tom-electro"], Mix.HipHop, Has808: true);

    private static readonly Profile s_trap = new("Trap", ["kick-punch", "kick-sub", "kick-hard"], ["snare-crack", "snare-electro"],
        ["clap-stack", "clap", "snap"], ["hat-trap", "hat-metal"], ["hat-open-metal", "hat-open"], ["tom-electro", "tom-synth"], Mix.Trap, Has808: true);

    private static readonly Profile s_house = new("House", ["kick-round", "kick-punch", "kick-sub"], ["snare-electro", "snare-fat"],
        ["clap", "clap-room", "clap-stack"], ["hat-closed", "hat-metal"], ["hat-open", "hat-open-metal"], ["tom-synth", "tom-electro"], Mix.House);

    private static readonly Profile s_techno = new("Techno", ["kick-hard", "kick-punch", "kick-boom"], ["snare-electro", "snare-crack"],
        ["clap-room", "clap"], ["hat-metal", "hat-closed"], ["hat-open-metal"], ["tom-synth"], Mix.Techno);

    private static readonly Profile s_breaks = new("Electro & Breaks", ["kick-punch", "kick-acoustic", "kick-round"], ["snare-crack", "snare-acoustic", "snare-electro"],
        ["clap", "snap"], ["hat-closed", "hat-metal"], ["hat-open"], ["tom-electro", "tom-acoustic"], Mix.Breaks);

    private static readonly Profile s_pop = new("Pop", ["kick-round", "kick-punch", "kick-acoustic"], ["snare-fat", "snare-electro", "snare-acoustic"],
        ["clap-stack", "clap", "snap"], ["hat-closed"], ["hat-open"], ["tom-acoustic", "tom-electro"], Mix.Pop);

    private static readonly Profile s_acoustic = new("Acoustic", ["kick-acoustic"], ["snare-acoustic"],
        ["clap-room", "snap"], ["hat-closed"], ["hat-open"], ["tom-acoustic"], Mix.Acoustic, IsAcoustic: true);

    /// <summary>Mischung einer Kategorie.</summary>
    private enum Mix
    {
        HipHop,
        Trap,
        House,
        Techno,
        Breaks,
        Pop,
        Acoustic,
        Effects,
    }

    /// <summary>Kategorien der Werks-Kits in der Reihenfolge des Klangmenüs.</summary>
    public static IReadOnlyList<string> Categories { get; } = ["Hip-Hop", "Trap", "House", "Techno", "Electro & Breaks", "Pop", "Acoustic", "FX"];

    static partial void AddMore()
    {
        Factory("pads.hiphop-boom-bap", "Boom Bap", "Boom Bap", s_hipHop, 0);
        Factory("pads.hiphop-dusty-vinyl", "Dusty Vinyl", "Staubiges Vinyl", s_hipHop, 1);
        Factory("pads.hiphop-golden-era", "Golden Era", "Goldene Ära", s_hipHop, 2);
        Factory("pads.hiphop-lofi-study", "Lo-Fi Study", "Lo-Fi zum Lernen", s_hipHop, 3);
        Factory("pads.hiphop-jazz-hop", "Jazz Hop", "Jazz-Hop", s_hipHop, 4);
        Factory("pads.hiphop-west-coast", "West Coast", "Westküste", s_hipHop, 5);
        Factory("pads.hiphop-head-nod", "Head Nod", "Kopfnicker", s_hipHop, 6);
        Factory("pads.hiphop-basement-tape", "Basement Tape", "Kellerband", s_hipHop, 7);

        Factory("pads.trap-atlanta", "Atlanta Night", "Nacht in Atlanta", s_trap, 0);
        Factory("pads.trap-drill", "Drill", "Drill", s_trap, 1);
        Factory("pads.trap-cloud", "Cloud Trap", "Wolken-Trap", s_trap, 2);
        Factory("pads.trap-hard-808", "Hard 808", "Harte 808", s_trap, 3);
        Factory("pads.trap-dark", "Dark Trap", "Dunkler Trap", s_trap, 4);

        Factory("pads.house-deep", "Deep House", "Deep House", s_house, 0);
        Factory("pads.house-disco", "Disco House", "Disco-House", s_house, 1);
        Factory("pads.house-garage", "Garage", "Garage", s_house, 2);
        Factory("pads.house-tech", "Tech House", "Tech-House", s_house, 3);
        Factory("pads.house-chicago", "Classic Chicago", "Chicago klassisch", s_house, 4);

        Factory("pads.techno-berlin", "Berlin Warehouse", "Berliner Halle", s_techno, 0);
        Factory("pads.techno-minimal", "Minimal", "Minimal", s_techno, 1);
        Factory("pads.techno-industrial", "Industrial", "Industrial", s_techno, 2);
        Factory("pads.techno-acid-club", "Acid Club", "Acid-Club", s_techno, 3);
        Factory("pads.techno-hypnotic", "Hypnotic", "Hypnotisch", s_techno, 4);
        Factory("pads.techno-peak-time", "Peak Time", "Höhepunkt", s_techno, 5);

        Factory("pads.breaks-breakbeat", "Breakbeat", "Breakbeat", s_breaks, 0);
        Factory("pads.breaks-dnb", "Drum & Bass", "Drum & Bass", s_breaks, 1);
        Factory("pads.breaks-jungle", "Jungle", "Jungle", s_breaks, 2);
        Factory("pads.breaks-electro-funk", "Electro Funk", "Electro-Funk", s_breaks, 3);
        Factory("pads.breaks-big-beat", "Big Beat", "Big Beat", s_breaks, 4);

        Factory("pads.pop-radio", "Radio Pop", "Radio-Pop", s_pop, 0);
        Factory("pads.pop-indie", "Indie Pop", "Indie-Pop", s_pop, 1);
        Factory("pads.pop-synth", "Synth Pop", "Synthpop", s_pop, 2);
        Factory("pads.pop-dance", "Dance Pop", "Dance-Pop", s_pop, 3);
        Factory("pads.pop-ballad", "Ballad", "Ballade", s_pop, 4);
        Factory("pads.pop-funk", "Funk Pop", "Funk-Pop", s_pop, 5);

        Factory("pads.acoustic-studio", "Studio Kit", "Studio-Kit", s_acoustic, 0);
        Factory("pads.acoustic-jazz", "Jazz Kit", "Jazz-Kit", s_acoustic, 1);
        Factory("pads.acoustic-rock-room", "Rock Room", "Rock-Raum", s_acoustic, 2);
        Factory("pads.acoustic-vintage-funk", "Vintage Funk", "Vintage-Funk", s_acoustic, 3);
        Factory("pads.acoustic-latin", "Latin Percussion", "Latin-Percussion", s_acoustic, 4);
        Factory("pads.acoustic-songwriter", "Singer-Songwriter", "Liedermacher", s_acoustic, 5);

        AddEffectsKit("pads.fx-cinematic", "Cinematic Hits", "Film-Schläge", 0);
        AddEffectsKit("pads.fx-glitch-box", "Glitch Box", "Glitch-Kiste", 1);
        AddEffectsKit("pads.fx-transitions", "Transitions", "Übergänge", 2);
        AddEffectsKit("pads.fx-sci-fi", "Sci-Fi", "Science-Fiction", 3);
    }

    private static void Factory(string identifier, string english, string german, Profile profile, int variant)
        => Add(identifier, english, german, profile.Category, () => FactoryKit(profile, variant));

    private static void AddEffectsKit(string identifier, string english, string german, int variant)
        => Add(identifier, english, german, "FX", () => EffectsKit(variant));

    // Wählt die Nummer eines Klangs in einer Familie: je Kit und Rolle verschieden, immer gleich.
    private static string Pick(IReadOnlyList<string> families, int variant, int salt)
    {
        string family = families[(variant + salt) % families.Count];
        int count = Math.Max(1, PadsContent.CountOf(family));
        return PadsContent.Key(family, 1 + (((variant * 3) + (salt * 5)) % count));
    }

    private static string Pick(string family, int variant, int salt) => Pick([family], variant, salt);

    // Nachbar in derselben Familie (für Reihum-Ebenen).
    private static string Neighbor(string key, int offset)
    {
        int dash = key.LastIndexOf('-');
        string family = key[..dash];
        int number = int.Parse(key[(dash + 1)..], System.Globalization.CultureInfo.InvariantCulture);
        int count = PadsContent.CountOf(family);
        return PadsContent.Key(family, 1 + ((number - 1 + offset) % count));
    }

    private static PadsParameters FactoryKit(Profile profile, int variant)
    {
        PadsParameters kit = new() { OutputGainDecibels = 0.0 };
        PadSettings Pad(int note, string key, double levelDecibels, double pan = 0.0, double tune = 0.0)
        {
            PadSettings pad = kit.Pads[note - PadsParameters.FirstNote];
            pad.Name = PadsContent.NameOf(key) ?? GeneralMidiName(note);
            pad.Layers = [PadsContent.Layer(key)];
            pad.LevelDecibels = levelDecibels;
            pad.Pan = pan;
            pad.TuneSemitones = tune;
            return pad;
        }

        // ---- Bank A nach General MIDI ----
        string kick = Pick(profile.Kicks, variant, 0);
        Pad(36, kick, 0.0, tune: ((variant * 7) % 5) - 2);
        Pad(37, Pick("rim", variant, 1), -6.0, 0.1);
        string snare = Pick(profile.Snares, variant, 2);
        PadSettings snarePad = Pad(38, snare, -2.5, 0.05);
        snarePad.VelocityToFilter = 0.35;
        if (profile.IsAcoustic)
        {
            snarePad.Layers = [PadsContent.Layer(snare), PadsContent.Layer(Neighbor(snare, 1))];
            snarePad.LayerMode = PadLayerMode.RoundRobin;
        }

        Pad(39, Pick(profile.Claps, variant, 3), -3.0, -0.05);
        Pad(40, Pick(profile.Snares, variant, 4), -3.0, 0.05, tune: 1.0);

        // Toms: aus einer Familie von tief nach hoch.
        string tomFamily = profile.Toms[variant % profile.Toms.Count];
        int toms = PadsContent.CountOf(tomFamily);
        (int Note, double Pan)[] tomPads = [(41, -0.35), (43, -0.25), (45, -0.1), (47, 0.1), (48, 0.3), (50, 0.4)];
        for (int tom = 0; tom < tomPads.Length; tom++)
        {
            int number = 1 + (int)Math.Round(tom * (toms - 1) / (double)(tomPads.Length - 1));
            Pad(tomPads[tom].Note, PadsContent.Key(tomFamily, number), profile.IsAcoustic ? 0.0 : 1.0, tomPads[tom].Pan);
        }

        // Hi-Hats: geschlossen reihum aus drei Nachbarn, alle in Choke-Gruppe 1.
        string hat = Pick(profile.Hats, variant, 5);
        PadSettings closed = Pad(42, hat, -7.0, 0.25);
        closed.Layers = [PadsContent.Layer(hat), PadsContent.Layer(Neighbor(hat, 1), -0.5), PadsContent.Layer(Neighbor(hat, 2), -1.0)];
        closed.LayerMode = PadLayerMode.RoundRobin;
        closed.VelocityToFilter = 0.3;
        Pad(44, Pick("hat-pedal", variant, 6), -8.0, 0.25);
        Pad(46, Pick(profile.OpenHats, variant, 7), -7.5, 0.25);
        foreach (int note in (int[])[42, 44, 46])
        {
            kit.Pads[note - PadsParameters.FirstNote].ChokeGroup = 1;
        }

        Pad(49, Pick("crash", variant, 8), -8.0, -0.3);
        Pad(51, Pick("ride", variant, 9), -10.0, 0.3);

        // ---- Bank B und C: Percussion nach General MIDI ----
        Pad(52, Pick("china", variant, 10), -10.0, -0.35);
        Pad(53, Pick("ride-bell", variant, 11), -11.0, 0.3);
        Pad(54, Pick("tambourine", variant, 12), -9.0, 0.2);
        Pad(55, Pick("splash", variant, 13), -9.0, 0.35);
        Pad(56, Pick("cowbell", variant, 14), -12.0, -0.2);
        Pad(57, Pick("crash", variant, 15), -8.0, 0.3);
        Pad(58, Pick("snap", variant, 16), -6.0, -0.15);
        Pad(59, Pick("ride", variant, 17), -10.0, -0.2);
        Pad(60, Pick("bongo", variant, 18), -6.0, 0.25);
        Pad(61, Neighbor(Pick("bongo", variant, 18), 3), -6.0, 0.2, tune: -4.0);
        Pad(62, Pick("conga", variant, 19), -6.0, -0.25);
        Pad(63, Neighbor(Pick("conga", variant, 19), 1), -6.0, -0.2);
        Pad(64, Neighbor(Pick("conga", variant, 19), 4), -5.0, -0.3, tune: -5.0);
        Pad(65, Pick("timbale", variant, 20), -8.0, 0.3);
        Pad(66, Neighbor(Pick("timbale", variant, 20), 2), -8.0, 0.25, tune: -4.0);
        Pad(67, Pick("agogo", variant, 21), -10.0, 0.2);
        Pad(68, Neighbor(Pick("agogo", variant, 21), 3), -10.0, 0.15, tune: -3.0);
        Pad(69, Pick("cabasa", variant, 22), -10.0, -0.3);
        Pad(70, Pick("shaker", variant, 23), -9.0, 0.3);
        Pad(71, Neighbor(Pick("shaker", variant, 23), 2), -9.0, -0.3);
        Pad(72, Pick(profile.Claps, variant, 24), -4.0, 0.0);
        Pad(73, Pick(profile.Kicks, variant, 25), -1.0);
        Pad(74, Pick(profile.Snares, variant, 26), -3.0, -0.05);
        Pad(75, Pick("clave", variant, 27), -9.0, 0.25);
        Pad(76, Pick("woodblock", variant, 28), -9.0, 0.2);
        Pad(77, Neighbor(Pick("woodblock", variant, 28), 3), -9.0, 0.15, tune: -3.0);
        Pad(78, Pick("rim", variant, 29), -6.0, -0.1);
        Pad(79, Pick("clap-stack", variant, 30), -4.0, 0.05);
        PadSettings muted = Pad(80, Pick("triangle", variant, 31), -12.0, 0.35);
        muted.EnvelopeMode = PadEnvelopeMode.Ahd;
        muted.AttackMilliseconds = 0.5;
        muted.HoldMilliseconds = 0.0;
        muted.DecayMilliseconds = 120.0;
        muted.ChokeGroup = 3;
        Pad(81, Pick("triangle", variant, 31), -12.0, 0.35).ChokeGroup = 3;
        Pad(82, Pick("shaker", variant, 32), -9.0, 0.0);
        Pad(83, Pick("tambourine", variant, 33), -10.0, -0.2);

        // ---- Bank D: 808 auf allen zwölf Tönen oder Varianten, dann vier Effekte ----
        if (profile.Has808)
        {
            bool isDirty = variant % 2 == 1;
            for (int semitone = 0; semitone < 12; semitone++)
            {
                PadSettings bass = Pad(First808Note + semitone, PadsContent.Key("808", 1 + semitone + (isDirty ? 12 : 0)), -1.0);
                bass.ChokeGroup = 2;
            }
        }
        else
        {
            Pad(84, Pick(profile.Kicks, variant, 34), -1.0);
            Pad(85, Pick(profile.Kicks, variant, 35), -1.0);
            Pad(86, Pick(profile.Snares, variant, 36), -3.0);
            Pad(87, Pick(profile.Snares, variant, 37), -3.0);
            Pad(88, Pick(profile.Claps, variant, 38), -4.0);
            Pad(89, Pick(profile.Hats, variant, 39), -7.0, 0.25).ChokeGroup = 1;
            Pad(90, Pick(profile.OpenHats, variant, 40), -7.5, 0.25).ChokeGroup = 1;
            Pad(91, Pick("tom-synth", variant, 41), 0.0, -0.2);
            Pad(92, Pick("conga", variant, 42), -6.0, 0.2);
            Pad(93, Pick("rim", variant, 43), -6.0, -0.1);
            Pad(94, Pick("snap", variant, 44), -6.0, 0.1);
            Pad(95, Pick("crash", variant, 45), -8.0, -0.25);
        }

        Pad(96, Pick("riser", variant, 46), -8.0);
        Pad(97, Pick("downlifter", variant, 47), -8.0);
        Pad(98, Pick("impact", variant, 48), -6.0);
        Pad(99, Pick("zap", variant, 49), -8.0);

        ApplyMix(kit, profile.Mix, variant);
        return kit;
    }

    // Effekt-Kits: Bank A und B voller Effekte, Bank C große Schläge und Toms, Bank D Wiederholungen tiefer gestimmt.
    private static PadsParameters EffectsKit(int variant)
    {
        PadsParameters kit = new() { OutputGainDecibels = 0.0 };
        string[][] focus =
        [
            ["impact", "reverse-cymbal", "riser", "downlifter", "noise-sweep", "zap", "glitch"],
            ["glitch", "zap", "noise-sweep", "impact", "riser", "reverse-cymbal", "downlifter"],
            ["riser", "downlifter", "reverse-cymbal", "noise-sweep", "impact", "zap", "glitch"],
            ["zap", "glitch", "riser", "impact", "downlifter", "noise-sweep", "reverse-cymbal"],
        ];
        string[] families = focus[variant % focus.Length];
        int pad = 0;
        for (int round = 0; pad < 32; round++)
        {
            foreach (string family in families)
            {
                if (pad >= 32)
                {
                    break;
                }

                int count = PadsContent.CountOf(family);
                string key = PadsContent.Key(family, 1 + ((round + variant + pad) % count));
                PadSettings settings = kit.Pads[pad];
                settings.Name = PadsContent.NameOf(key) ?? key;
                settings.Layers = [PadsContent.Layer(key)];
                settings.LevelDecibels = family is "impact" ? -4.0 : -7.0;
                settings.Pan = ((pad % 5) - 2) * 0.15;
                pad++;
            }
        }

        string[] hits = ["kick-boom", "tom-acoustic", "tom-synth", "kick-hard", "snare-fat", "clap-room", "crash", "china"];
        for (int index = 0; index < 32; index++)
        {
            string family = hits[index % hits.Length];
            int count = PadsContent.CountOf(family);
            string key = PadsContent.Key(family, 1 + ((index + (variant * 3)) % count));
            PadSettings settings = kit.Pads[32 + index];
            settings.Name = PadsContent.NameOf(key) ?? key;
            settings.Layers = [PadsContent.Layer(key)];
            settings.LevelDecibels = family is "crash" or "china" ? -8.0 : -2.0;
            settings.TuneSemitones = index >= 16 ? -5.0 : 0.0;
            settings.Pan = ((index % 7) - 3) * 0.1;
        }

        ApplyMix(kit, Mix.Effects, variant);
        return kit;
    }

    // Busse, Sends und Summen-Effekt je Kategorie. Hall-Busse sind ganz nass (sie bekommen nur Sends).
    private static void ApplyMix(PadsParameters kit, Mix mix, int variant)
    {
        PadsBusSettings Bus(int index, string name, double levelDecibels, params PadEffectSettings[] effects)
        {
            PadsBusSettings bus = kit.Buses[index];
            bus.Name = name;
            bus.LevelDecibels = levelDecibels;
            bus.Effects = [.. effects];
            return bus;
        }

        void Send(int bus, double amount, params int[] notes)
        {
            foreach (int note in notes)
            {
                kit.Pads[note - PadsParameters.FirstNote].Sends[bus] = amount;
            }
        }

        PadEffectSettings room = Wet(Effect(ReverbEffect.Kind, "Room"));
        PadEffectSettings plate = Wet(Effect(ReverbEffect.Kind, "Plate"));
        PadEffectSettings hall = Wet(Effect(ReverbEffect.Kind, "Hall"));
        switch (mix)
        {
            case Mix.HipHop:
                kit.MasterEffects = [Effect(CompressorEffect.Kind, "Punchy drums")];
                Bus(0, "Room", 0.0, variant % 2 == 0 ? room : plate);
                Send(0, 0.12, 38, 40);
                Send(0, 0.15, 39, 72);
                break;
            case Mix.Trap:
                Bus(0, "808", 0.0, Effect(SaturationEffect.Kind, "Warm tape"));
                Bus(1, "Plate", 0.0, plate);
                for (int note = First808Note; note < First808Note + 12; note++)
                {
                    kit.Pads[note - PadsParameters.FirstNote].OutputBus = 1;
                }

                Send(1, 0.15, 39, 72, 79);
                Send(1, 0.1, 38, 40);
                break;
            case Mix.House:
                kit.MasterEffects = [Effect(CompressorEffect.Kind, "Gentle")];
                Bus(0, "Room", 0.0, room);
                Bus(1, "Delay", -3.0, Wet(Effect(DelayEffect.Kind, "Dotted eighth")));
                Send(0, 0.2, 39, 72);
                Send(0, 0.1, 46);
                Send(1, 0.15, 37, 62, 63, 76);
                break;
            case Mix.Techno:
                kit.MasterEffects = [Effect(CompressorEffect.Kind, "Punchy drums")];
                Bus(0, "Hall", -2.0, hall);
                Bus(1, "Delay", -4.0, Wet(Effect(DelayEffect.Kind, "Ping-pong eighth")));
                Send(0, 0.2, 39, 37);
                Send(1, 0.2, 37, 56);
                Send(1, 0.05, 42);
                break;
            case Mix.Breaks:
                kit.MasterEffects = [Effect(CompressorEffect.Kind, "Punchy drums")];
                Bus(0, "Room", 0.0, room);
                Send(0, 0.1, 38, 40, 39);
                break;
            case Mix.Pop:
                kit.MasterEffects = [Effect(CompressorEffect.Kind, "Gentle")];
                Bus(0, "Plate", 0.0, plate);
                Send(0, 0.2, 38, 39, 40, 72);
                Send(0, 0.08, 41, 43, 45, 47, 48, 50);
                break;
            case Mix.Acoustic:
                kit.MasterEffects = [Effect(CompressorEffect.Kind, "Gentle")];
                Bus(0, "Room", 0.0, variant % 2 == 0 ? room : hall);
                Send(0, 0.05, 36);
                Send(0, 0.15, 38, 40, 41, 43, 45, 47, 48, 50);
                Send(0, 0.1, 42, 44, 46, 49, 51);
                break;
            default:
                kit.MasterEffects = [Effect(LimiterEffect.Kind, "Safety")];
                Bus(0, "Hall", -2.0, Wet(Effect(ReverbEffect.Kind, "Huge space")));
                Bus(1, "Delay", -4.0, Wet(Effect(DelayEffect.Kind, "Ping-pong eighth")));
                for (int pad = 0; pad < 32; pad++)
                {
                    kit.Pads[pad].Sends[0] = 0.25;
                    kit.Pads[pad].Sends[1] = pad % 3 == 0 ? 0.15 : 0.0;
                }

                break;
        }
    }

    // Effekt mit den Werten eines Katalog-Presets (nach englischem Namen).
    private static PadEffectSettings Effect(string kind, string presetName)
    {
        EffectKindInfo? info = EffectCatalog.Find(kind);
        int index = info is null ? 0 : Math.Max(0, info.Presets.ToList().FindIndex(preset => preset.Name.English == presetName));
        return PadsMixing.Effect(kind, index);
    }

    private static PadEffectSettings Wet(PadEffectSettings effect)
    {
        effect.Parameters["mix"] = 100.0;
        return effect;
    }

    // Klangauswahl und Mischung einer Kategorie.
    private sealed record Profile(string Category, IReadOnlyList<string> Kicks, IReadOnlyList<string> Snares, IReadOnlyList<string> Claps,
        IReadOnlyList<string> Hats, IReadOnlyList<string> OpenHats, IReadOnlyList<string> Toms, Mix Mix, bool Has808 = false, bool IsAcoustic = false);
}
