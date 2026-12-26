using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Loops;

/// <summary>Musikrichtung eines mitgelieferten Loops (für Anzeige und Suche).</summary>
public enum LoopGenre
{
    /// <summary>Pop.</summary>
    Pop,

    /// <summary>Rock.</summary>
    Rock,

    /// <summary>Funk.</summary>
    Funk,

    /// <summary>Soul.</summary>
    Soul,

    /// <summary>Gospel.</summary>
    Gospel,

    /// <summary>Jazz.</summary>
    Jazz,

    /// <summary>Blues.</summary>
    Blues,

    /// <summary>Folk und Country.</summary>
    Folk,

    /// <summary>Hip-Hop.</summary>
    HipHop,

    /// <summary>Lo-Fi.</summary>
    LoFi,

    /// <summary>Trap.</summary>
    Trap,

    /// <summary>House.</summary>
    House,

    /// <summary>Techno.</summary>
    Techno,

    /// <summary>Trance.</summary>
    Trance,

    /// <summary>Drum &amp; Bass.</summary>
    DrumAndBass,

    /// <summary>Electro, Breaks, Chiptune.</summary>
    Electro,

    /// <summary>Synth-Pop.</summary>
    SynthPop,

    /// <summary>Disco.</summary>
    Disco,

    /// <summary>Reggae und Ska.</summary>
    Reggae,

    /// <summary>Latin.</summary>
    Latin,

    /// <summary>Klassik.</summary>
    Classical,

    /// <summary>Film.</summary>
    Cinematic,

    /// <summary>Ambient.</summary>
    Ambient,
}

/// <summary>
/// Die mitgelieferten Loops für die Instrumente von AF.MIXER (AF Pads, AF Mono, AF Keys, AF Organ, AF Poly, AF Wave, FM):
/// eigene Muster quer durch die Musikrichtungen, als Daten beschrieben und beim Vorhören oder Einfügen mit dem
/// genannten Klang in Tempo und Tonart des Projekts gerechnet. Erzeugt aus tools/gen_loops.py.
/// </summary>
public static partial class LoopLibrary
{
    private static List<GeneratedLoopDefinition> CreateFactoryLoops() =>
    [
        new("pads.rock-straight", new("Straight Rock", "Gerader Rock"), LoopCategory.Drums, InstrumentKind.Pads, "pads.acoustic-rock-room", 2, (root, minor) => Grid(2, [('K', "X.......x.x.....|X.......x.x...x."), ('S', "....X.......X...|....X.......X.xx"), ('H', "x.x.x.x.x.x.x.x.|x.x.x.x.x.x.x..."), ('Y', "X...............|................")]), LoopGenre.Rock, 50),
        new("pads.rock-halftime", new("Heavy Half-Time", "Schwerer Half-Time"), LoopCategory.Drums, InstrumentKind.Pads, "pads.acoustic-rock-room", 2, (root, minor) => Grid(2, [('K', "X.....x...x.....|X.....x..x.x...."), ('S', "........X.......|........X.....x."), ('D', "x...x...x...x...|x...x...x...x..."), ('Y', "X...............|................")]), LoopGenre.Rock, 50),
        new("pads.indie-drive", new("Indie Drive", "Indie-Antrieb"), LoopCategory.Drums, InstrumentKind.Pads, "pads.pop-indie", 1, (root, minor) => Grid(1, [('K', "X..x..x.X..x..x."), ('S', "....X.......X..."), ('H', "XxxxXxxxXxxxXxxx")]), LoopGenre.Rock, 50),
        new("pads.pop-radio", new("Radio Pop", "Radio-Pop"), LoopCategory.Drums, InstrumentKind.Pads, "pads.pop-radio", 1, (root, minor) => Grid(1, [('K', "X.....x.x.x....."), ('S', "....X.......X..."), ('H', "x.x.x.x.x.x.x.x."), ('C', "....x.......x...")]), LoopGenre.Pop, 50),
        new("pads.pop-ballad", new("Slow Ballad", "Langsame Ballade"), LoopCategory.Drums, InstrumentKind.Pads, "pads.pop-ballad", 2, (root, minor) => Grid(2, [('K', "X.........x.....|X.......x.x....."), ('R', "....x.......x...|....x.......x..."), ('H', "x...x...x...x...|x...x...x...x.x.")]), LoopGenre.Pop, 50),
        new("pads.pop-dance", new("Dance Pop", "Dance-Pop"), LoopCategory.Drums, InstrumentKind.Pads, "pads.pop-dance", 1, (root, minor) => Grid(1, [('K', "X...X...X...X.x."), ('C', "....X.......X..."), ('H', "..x...x...x...x."), ('A', "o.ooo.ooo.ooo.oo")]), LoopGenre.Pop, 50),
        new("pads.synthpop", new("Synth-Pop Beat", "Synthpop-Beat"), LoopCategory.Drums, InstrumentKind.Pads, "pads.pop-synth", 2, (root, minor) => Grid(2, [('K', "X...x...X...x...|X...x...X...x..."), ('S', "....X.......X...|....X.......X..."), ('H', "x.x.x.x.x.x.x.x.|x.x.x.x.x.x.x.x."), ('C', "............x...|............x..x"), ('T', "................|..............x."), ('M', "................|...............x")]), LoopGenre.SynthPop, 50),
        new("pads.funk-ghost", new("Ghost Note Funk", "Funk mit Ghost Notes"), LoopCategory.Drums, InstrumentKind.Pads, "pads.acoustic-vintage-funk", 2, (root, minor) => Grid(2, [('K', "X..x......x..x..|X..x...x..x....."), ('S', "....X..o.o..X..o|....X..o.o..X.oo"), ('H', "x.x.x.x.x.x.x.x.|x.x.x.x.x.x.x.x."), ('O', "..........x.....|..............x.")]), LoopGenre.Funk, 54),
        new("pads.funk-pocket", new("Pocket Funk", "Funk im Pocket"), LoopCategory.Drums, InstrumentKind.Pads, "pads.pop-funk", 1, (root, minor) => Grid(1, [('K', "X.....x..x.x...."), ('S', "....X..o....X..o"), ('H', "xxxxxxxxxxxxxxxx"), ('O', "......x.........")]), LoopGenre.Funk, 55),
        new("pads.disco", new("Disco Floor", "Disco-Parkett"), LoopCategory.Drums, InstrumentKind.Pads, "pads.house-disco", 1, (root, minor) => Grid(1, [('K', "X...X...X...X..."), ('S', "....X.......X..."), ('H', "x...x...x...x..."), ('O', "..x...x...x...x."), ('C', "....x.......x...")]), LoopGenre.Disco, 50),
        new("pads.house-deep", new("Deep House", "Deep House"), LoopCategory.Drums, InstrumentKind.Pads, "pads.house-deep", 1, (root, minor) => Grid(1, [('K', "X...X...X...X..."), ('C', "....X.......X..."), ('H', "..x...x...x...x."), ('A', "o.ooo.ooo.ooo.oo")]), LoopGenre.House, 50),
        new("pads.house-garage", new("2-Step Garage", "2-Step Garage"), LoopCategory.Drums, InstrumentKind.Pads, "pads.house-garage", 2, (root, minor) => Grid(2, [('K', "X.........x.....|X......x..x....."), ('S', "....X.......X...|....X.......X..."), ('H', "..x.x.x...x.x.x.|..x.x.x...x.x.xx"), ('R', ".......x........|...............x")]), LoopGenre.House, 58),
        new("pads.house-tech", new("Tech House", "Tech House"), LoopCategory.Drums, InstrumentKind.Pads, "pads.house-tech", 1, (root, minor) => Grid(1, [('K', "X...X...X...X..."), ('C', "....X.......X..."), ('H', "..x...x...x...x."), ('R', "...x......x....x"), ('P', "......x.......x.")]), LoopGenre.House, 50),
        new("pads.house-chicago", new("Chicago Jack", "Chicago Jack"), LoopCategory.Drums, InstrumentKind.Pads, "pads.house-chicago", 1, (root, minor) => Grid(1, [('K', "X...X...X...X..."), ('C', "....X.......X..x"), ('H', "x.x.x.x.x.x.x.x."), ('O', "..x...x...x...x."), ('L', ".............x..")]), LoopGenre.House, 50),
        new("pads.techno-berlin", new("Berlin Techno", "Berliner Techno"), LoopCategory.Drums, InstrumentKind.Pads, "pads.techno-berlin", 1, (root, minor) => Grid(1, [('K', "X...X...X...X..."), ('H', "..x...x...x...x."), ('A', "oooooooooooooooo"), ('C', "....x.......x..."), ('R', ".......x.......x")]), LoopGenre.Techno, 50),
        new("pads.techno-industrial", new("Industrial Stomp", "Industrial-Stampfer"), LoopCategory.Drums, InstrumentKind.Pads, "pads.techno-industrial", 1, (root, minor) => Grid(1, [('K', "X..xX...X..xX.x."), ('S', "....X.......X..."), ('H', "x.x.x.x.x.x.x.x."), ('L', "..............xx")]), LoopGenre.Techno, 50),
        new("pads.techno-minimal", new("Minimal Tick", "Minimal-Ticken"), LoopCategory.Drums, InstrumentKind.Pads, "pads.techno-minimal", 1, (root, minor) => Grid(1, [('K', "X...X...X...X..."), ('R', "..x..x....x..x.."), ('H', "....x.......x..."), ('P', "x.....x.x.......")]), LoopGenre.Techno, 50),
        new("pads.techno-acid", new("Acid Club", "Acid-Club"), LoopCategory.Drums, InstrumentKind.Pads, "pads.techno-acid-club", 1, (root, minor) => Grid(1, [('K', "X...X...X...X..."), ('C', "....X.......X..."), ('O', "..x...x...x...x."), ('H', "x.xxx.xxx.xxx.xx"), ('T', "...........x..x.")]), LoopGenre.Techno, 50),
        new("pads.hiphop-boombap", new("Classic Boom Bap", "Klassischer Boom Bap"), LoopCategory.Drums, InstrumentKind.Pads, "pads.hiphop-boom-bap", 2, (root, minor) => Grid(2, [('K', "X......x..x.....|X.....x...x..x.."), ('S', "....X.......X...|....X.......X..."), ('H', "x.x.x.x.x.x.x.x.|x.x.x.x.x.x.x.xo")]), LoopGenre.HipHop, 60),
        new("pads.hiphop-lofi", new("Lo-Fi Study", "Lo-Fi zum Lernen"), LoopCategory.Drums, InstrumentKind.Pads, "pads.hiphop-lofi-study", 2, (root, minor) => Grid(2, [('K', "X.....x...x.....|X..x......x....."), ('R', "....x.......x...|....x.......x..x"), ('H', "x.o.x.o.x.o.x.o.|x.o.x.o.x.o.x.oo")]), LoopGenre.LoFi, 62),
        new("pads.hiphop-west", new("West Coast Bounce", "Westküsten-Bounce"), LoopCategory.Drums, InstrumentKind.Pads, "pads.hiphop-west-coast", 2, (root, minor) => Grid(2, [('K', "X..x....x.x.....|X..x....x.x..x.."), ('C', "....X.......X...|....X.......X..."), ('H', "x.x.x.x.x.x.x.x.|x.x.x.x.x.x.x.x."), ('O', ".......x........|.......x.......x")]), LoopGenre.HipHop, 50),
        new("pads.hiphop-jazz", new("Jazz Hop", "Jazz-Hop"), LoopCategory.Drums, InstrumentKind.Pads, "pads.hiphop-jazz-hop", 2, (root, minor) => Grid(2, [('K', "X.....x..x......|X......x..x....."), ('S', "....X.......X..o|....X..o....X..."), ('D', "x..xx..xx..xx..x|x..xx..xx..xx..x")]), LoopGenre.HipHop, 62),
        new("pads.trap-atlanta", new("Atlanta Trap", "Atlanta Trap"), LoopCategory.Drums, InstrumentKind.Pads, "pads.trap-atlanta", 2, (root, minor) => Grid(2, [('K', "X.....x.....x...|X......x..x....."), ('C', "........X.......|........X......."), ('H', "x.x.x.x.xxx.x.x.|x.x.xxxxx.x.x.xx"), ('O', ".............x..|................")]), LoopGenre.Trap, 50),
        new("pads.trap-drill", new("Drill Slide", "Drill"), LoopCategory.Drums, InstrumentKind.Pads, "pads.trap-drill", 2, (root, minor) => Grid(2, [('K', "X.....x..x......|X.....x....x.x.."), ('S', "......X.......X.|......X.......X."), ('H', "x..x..x.x..x..x.|x..x..x.x..xxxx.")]), LoopGenre.Trap, 50),
        new("pads.trap-cloud", new("Cloud Trap", "Cloud Trap"), LoopCategory.Drums, InstrumentKind.Pads, "pads.trap-cloud", 2, (root, minor) => Grid(2, [('K', "X.........x.....|X.......x.....x."), ('C', "........X.......|........X......."), ('H', "x...x.x.x...x.x.|x...x.x.x.xxx.x."), ('R', "...x............|...x.......x....")]), LoopGenre.Trap, 50),
        new("pads.dnb-roller", new("Drum & Bass Roller", "Drum-&-Bass-Roller"), LoopCategory.Drums, InstrumentKind.Pads, "pads.breaks-dnb", 2, (root, minor) => Grid(2, [('K', "X.........x.....|X.........x..x.."), ('S', "....X.......X...|....X..o....X..."), ('H', "x.x.x.x.x.x.x.x.|x.x.x.x.x.x.x.x.")]), LoopGenre.DrumAndBass, 50),
        new("pads.jungle", new("Jungle Break", "Jungle-Break"), LoopCategory.Drums, InstrumentKind.Pads, "pads.breaks-jungle", 2, (root, minor) => Grid(2, [('K', "X.....x...x.....|X..x......x....."), ('S', "....X..x.x..X...|....X..x.x..X.xx"), ('H', "x.x.x.x.x.x.x.x.|x.x.x.x.x.x.x.x.")]), LoopGenre.DrumAndBass, 50),
        new("pads.breakbeat", new("Funky Breakbeat", "Funkiger Breakbeat"), LoopCategory.Drums, InstrumentKind.Pads, "pads.breaks-breakbeat", 2, (root, minor) => Grid(2, [('K', "X.....x...X.....|X.....x..xX....."), ('S', "....X..o....X..o|....X..o....X.x."), ('H', "x.x.x.x.x.x.x.x.|x.x.x.x.x.x.x.x.")]), LoopGenre.Electro, 50),
        new("pads.electro-funk", new("Electro Funk", "Electro-Funk"), LoopCategory.Drums, InstrumentKind.Pads, "pads.breaks-electro-funk", 1, (root, minor) => Grid(1, [('K', "X.....x...x.x..."), ('S', "....X.......X..."), ('H', "oooooooooooooooo"), ('B', "..x...x....x....")]), LoopGenre.Electro, 50),
        new("pads.big-beat", new("Big Beat", "Big Beat"), LoopCategory.Drums, InstrumentKind.Pads, "pads.breaks-big-beat", 2, (root, minor) => Grid(2, [('K', "X..x....X.x.....|X..x....X.x...x."), ('S', "....X.......X...|....X.......X.X."), ('H', "x.x.x.x.x.x.x.x.|x.x.x.x.x.x.x.x."), ('Y', "X...............|................")]), LoopGenre.Electro, 50),
        new("pads.jazz-swing", new("Swing Ride", "Swing auf dem Ride"), LoopCategory.Drums, InstrumentKind.Pads, "pads.acoustic-jazz", 2, (root, minor) => Swing8(Grid(2, [('D', "x...x.x.x...x.x.|x...x.x.x...x.x."), ('A', "....x.......x...|....x.......x..."), ('K', "X.........o.....|x.......o......."), ('S', "......o.....o...|...o......o...o.")]), 0.16), LoopGenre.Jazz, 50),
        new("pads.bossa", new("Bossa Nova", "Bossa Nova"), LoopCategory.Drums, InstrumentKind.Pads, "pads.acoustic-latin", 2, (root, minor) => Grid(2, [('K', "X.....x.X.....x.|X.....x.X.....x."), ('R', "x..x..x...x.x...|..x..x..x...x..."), ('H', "oooooooooooooooo|oooooooooooooooo")]), LoopGenre.Latin, 50),
        new("pads.reggae-onedrop", new("One Drop", "One Drop"), LoopCategory.Drums, InstrumentKind.Pads, "pads.acoustic-songwriter", 2, (root, minor) => Grid(2, [('K', "........X.......|........X......."), ('R', "........X.......|........X.....x."), ('H', "x.xxx.xxx.xxx.xx|x.xxx.xxx.xxx.xx"), ('O', "..............x.|................")]), LoopGenre.Reggae, 50),
        new("pads.soul-motown", new("Motown Backbeat", "Motown-Backbeat"), LoopCategory.Drums, InstrumentKind.Pads, "pads.acoustic-vintage-funk", 1, (root, minor) => Grid(1, [('K', "X.....x.x......."), ('S', "....X...X...X..."), ('H', "x.x.x.x.x.x.x.x."), ('P', "....x.......x...")]), LoopGenre.Soul, 50),
        new("pads.folk-brush", new("Songwriter Shuffle", "Songwriter-Shuffle"), LoopCategory.Drums, InstrumentKind.Pads, "pads.acoustic-songwriter", 2, (root, minor) => Swing8(Grid(2, [('K', "X.......x.......|X.......x.x....."), ('R', "....x.......x...|....x.......x..."), ('A', "x.x.x.x.x.x.x.x.|x.x.x.x.x.x.x.x.")]), 0.12), LoopGenre.Folk, 50),
        new("pads.cinematic-pulse", new("Cinematic Pulse", "Film-Puls"), LoopCategory.Drums, InstrumentKind.Pads, "pads.fx-cinematic", 2, (root, minor) => Grid(2, [('K', "X.....x.X.......|X.....x.X...x.x."), ('L', "..x.....x.x.....|..x.....x.x..x.."), ('Y', "X...............|................")]), LoopGenre.Cinematic, 50),
        new("perc.son-clave", new("Son Clave & Congas", "Son-Clave & Congas"), LoopCategory.Percussion, InstrumentKind.Pads, "pads.acoustic-latin", 1, (root, minor) => Grid(1, [('R', "x..x..x...x.x..."), ('B', "o.o.o.o.o.o.o.o."), ('M', "..x...xx..x...xx"), ('L', "......x.......x.")]), LoopGenre.Latin, 50),
        new("perc.rumba-clave", new("Rumba Clave", "Rumba-Clave"), LoopCategory.Percussion, InstrumentKind.Pads, "pads.acoustic-latin", 1, (root, minor) => Grid(1, [('R', "x..x...x..x.x..."), ('A', "xoxoxoxoxoxoxoxo"), ('M', "....x.x.....x.xx")]), LoopGenre.Latin, 50),
        new("perc.samba", new("Samba Batucada", "Samba-Batucada"), LoopCategory.Percussion, InstrumentKind.Pads, "pads.acoustic-latin", 1, (root, minor) => Grid(1, [('A', "XooxXooxXooxXoox"), ('R', "x.x..x.x.x..x.x."), ('L', "....x.......X..."), ('B', "x.x.xx.x.x.xx.x.")]), LoopGenre.Latin, 50),
        new("perc.afrobeat", new("Afrobeat Bells", "Afrobeat-Glocken"), LoopCategory.Percussion, InstrumentKind.Pads, "pads.acoustic-vintage-funk", 1, (root, minor) => Grid(1, [('B', "x.xx.x.xx.x.x.xx"), ('A', "oooooooooooooooo"), ('M', "..x..x....x..x.."), ('R', "....x.......x...")]), LoopGenre.Funk, 50),
        new("perc.tribal-toms", new("Tribal Toms", "Tribal-Toms"), LoopCategory.Percussion, InstrumentKind.Pads, "pads.techno-hypnotic", 1, (root, minor) => Grid(1, [('L', "x..x..x.x..x..x."), ('M', "..x.....x.x....."), ('T', "......x.......x.")]), LoopGenre.Techno, 50),
        new("perc.shaker-16", new("Shaker Sixteenths", "Shaker in Sechzehnteln"), LoopCategory.Percussion, InstrumentKind.Pads, "pads.pop-funk", 1, (root, minor) => Grid(1, [('A', "XoxoXoxoXoxoXoxo")]), LoopGenre.Pop, 50),
        new("perc.tambourine", new("Offbeat Tambourine", "Tamburin auf dem Offbeat"), LoopCategory.Percussion, InstrumentKind.Pads, "pads.acoustic-vintage-funk", 1, (root, minor) => Grid(1, [('P', "..x...x...x...x."), ('A', "o...o...o...o...")]), LoopGenre.Soul, 50),
        new("perc.double-claps", new("Double Claps", "Doppelte Claps"), LoopCategory.Percussion, InstrumentKind.Pads, "pads.house-chicago", 2, (root, minor) => Grid(2, [('C', "....x.......x...|....x..x....x.x.")]), LoopGenre.House, 50),
        new("perc.rim-shuffle", new("Rim Shuffle", "Rim-Shuffle"), LoopCategory.Percussion, InstrumentKind.Pads, "pads.hiphop-jazz-hop", 1, (root, minor) => Grid(1, [('R', "..x..x....x..x.x"), ('A', "o.o.o.o.o.o.o.o.")]), LoopGenre.HipHop, 62),
        new("perc.disco-cowbell", new("Disco Cowbell", "Disco-Kuhglocke"), LoopCategory.Percussion, InstrumentKind.Pads, "pads.house-disco", 1, (root, minor) => Grid(1, [('B', "x.x.x.x.x.x.x.x."), ('O', "..x...x...x...x.")]), LoopGenre.Disco, 50),
        new("perc.rock-toms", new("Tom Groove", "Tom-Groove"), LoopCategory.Percussion, InstrumentKind.Pads, "pads.acoustic-rock-room", 2, (root, minor) => Grid(2, [('L', "X..x..x.....x...|X..x..x........."), ('M', "......x.x.......|......x.x...x.x."), ('T', ".............xx.|..............xx")]), LoopGenre.Rock, 50),
        new("perc.dnb-ride", new("Rolling Ride", "Rollendes Ride"), LoopCategory.Percussion, InstrumentKind.Pads, "pads.breaks-dnb", 1, (root, minor) => Grid(1, [('D', "x.xxx.xxx.xxx.xx"), ('R', "...x......x....x")]), LoopGenre.DrumAndBass, 50),
        new("perc.trap-perc", new("Trap Percussion", "Trap-Percussion"), LoopCategory.Percussion, InstrumentKind.Pads, "pads.trap-cloud", 2, (root, minor) => Grid(2, [('R', ".......x..x.....|.......x..x..x.."), ('P', "x..x..x..x..x..x|x..x..x..x..x..x"), ('O', "..............x.|................")]), LoopGenre.Trap, 50),
        new("perc.glitch", new("Glitch Clicks", "Glitch-Klicks"), LoopCategory.Percussion, InstrumentKind.Pads, "pads.fx-glitch-box", 2, (root, minor) => Grid(2, [('R', "x..x.x....x..x..|x.x..x...xx..x.x"), ('P', "..x...x.x......x|...x..x.....x..."), ('T', ".....x......x...|......x.......x.")]), LoopGenre.Electro, 50),
        new("perc.reggae", new("Reggae Percussion", "Reggae-Percussion"), LoopCategory.Percussion, InstrumentKind.Pads, "pads.acoustic-songwriter", 1, (root, minor) => Grid(1, [('R', "..x...x...x...x."), ('B', "........x......."), ('A', "o.o.o.o.o.o.o.o.")]), LoopGenre.Reggae, 50),
        new("perc.cinematic-toms", new("Epic Toms", "Epische Toms"), LoopCategory.Percussion, InstrumentKind.Pads, "pads.fx-cinematic", 2, (root, minor) => Grid(2, [('L', "X.....x.X.......|X.....x.X...x.x."), ('M', "...........xx...|...........x.x.."), ('T', "................|..............xx")]), LoopGenre.Cinematic, 50),
        new("perc.hats-open", new("Hi-Hat Drive", "Hi-Hat-Antrieb"), LoopCategory.Percussion, InstrumentKind.Pads, "pads.pop-dance", 1, (root, minor) => Grid(1, [('H', "xxxxxxxxxxxxxxxx"), ('O', ".......x.......x")]), LoopGenre.Pop, 50),
        new("perc.jazz-ride", new("Ride & Foot Hat", "Ride & Fuß-Hi-Hat"), LoopCategory.Percussion, InstrumentKind.Pads, "pads.acoustic-jazz", 1, (root, minor) => Swing8(Grid(1, [('D', "x...x.x.x...x.x."), ('A', "....x.......x...")]), 0.16), LoopGenre.Jazz, 50),
        new("perc.techno-hats", new("Peak-Time Hats", "Peak-Time-Hats"), LoopCategory.Percussion, InstrumentKind.Pads, "pads.techno-peak-time", 1, (root, minor) => Grid(1, [('H', "..x...x...x...x."), ('A', "o.ooo.ooo.ooo.oo"), ('Q', "............x...")]), LoopGenre.Techno, 50),
        new("perc.palmas", new("Hand Claps 3-3-2", "Klatschen 3-3-2"), LoopCategory.Percussion, InstrumentKind.Pads, "pads.acoustic-latin", 1, (root, minor) => Grid(1, [('C', "x..x..x.x..x..x.")]), LoopGenre.Latin, 50),
        new("perc.lofi-dust", new("Lo-Fi Shaker", "Lo-Fi-Shaker"), LoopCategory.Percussion, InstrumentKind.Pads, "pads.hiphop-dusty-vinyl", 1, (root, minor) => Grid(1, [('A', "o.x.o.x.o.x.o.x."), ('R', "......x......x..")]), LoopGenre.LoFi, 62),
        new("perc.afro-house", new("Afro House Toms", "Afro-House-Toms"), LoopCategory.Percussion, InstrumentKind.Pads, "pads.house-deep", 1, (root, minor) => Grid(1, [('M', "..x..x....x..x.."), ('L', ".......x.......x"), ('A', "xoxoxoxoxoxoxoxo"), ('R', "...x......x.....")]), LoopGenre.House, 50),
        new("mono.bass-pop", new("Pop Root Notes", "Pop-Grundtöne"), LoopCategory.Bass, InstrumentKind.MonoSynth, "mono.warm-bass", 4, (root, minor) => Bass(root, minor, 4, "R---r-..r---r-f-", "pop", 36), LoopGenre.Pop, 50),
        new("mono.bass-acid", new("Acid Line", "Acid-Linie"), LoopCategory.Bass, InstrumentKind.MonoSynth, "mono.acid-bass", 2, (root, minor) => Bass(root, minor, 2, "r.rrorr.rror.rfo|r.rrorr.ofrr.rdo", "vamp", 36), LoopGenre.Techno, 50),
        new("mono.bass-808", new("808 Slides", "808-Slides"), LoopCategory.Bass, InstrumentKind.MonoSynth, "mono.sine-sub", 4, (root, minor) => Bass(root, minor, 4, "R-----..r-...r--|R-----....f--r--", "sad", 36), LoopGenre.Trap, 50),
        new("mono.bass-funk", new("Sixteenth Funk", "Sechzehntel-Funk"), LoopCategory.Bass, InstrumentKind.MonoSynth, "mono.funk-pulse", 4, (root, minor) => Bass(root, minor, 4, "R..r.o..r..rt.f.|R..r.o.sr..r.fto", "two", 36), LoopGenre.Funk, 55),
        new("mono.bass-disco", new("Disco Octaves", "Disco-Oktaven"), LoopCategory.Bass, InstrumentKind.MonoSynth, "mono.rubber-bass", 4, (root, minor) => Bass(root, minor, 4, "r.o.r.o.r.o.rof.", "fifties", 36), LoopGenre.Disco, 50),
        new("mono.bass-reggae", new("Reggae Roots", "Reggae-Roots"), LoopCategory.Bass, InstrumentKind.MonoSynth, "mono.round-bass", 4, (root, minor) => Bass(root, minor, 4, "..r-r...r...f-r.|..r-r...t-f-....", "reggae", 36), LoopGenre.Reggae, 50),
        new("mono.bass-reese", new("Rolling Reese", "Rollender Reese"), LoopCategory.Bass, InstrumentKind.MonoSynth, "mono.deep-reese", 4, (root, minor) => Bass(root, minor, 4, "R-----------r-f-|R---------s---r-", "sad", 36), LoopGenre.DrumAndBass, 50),
        new("mono.bass-synthpop", new("Sequenced Sixteenths", "Sechzehntel-Sequenz"), LoopCategory.Bass, InstrumentKind.MonoSynth, "mono.pluck-bass", 4, (root, minor) => Bass(root, minor, 4, "RrrrRrrrRrrrRrro", "pop", 36), LoopGenre.SynthPop, 50),
        new("mono.bass-rock", new("Driving Eighths", "Treibende Achtel"), LoopCategory.Bass, InstrumentKind.MonoSynth, "mono.ladder-bass", 4, (root, minor) => Bass(root, minor, 4, "r.r.r.r.r.r.rfr.|r.r.r.r.r.r.t.f.", "rock", 36), LoopGenre.Rock, 50),
        new("mono.bass-hiphop", new("Laid-Back Hip-Hop", "Entspannter Hip-Hop"), LoopCategory.Bass, InstrumentKind.MonoSynth, "mono.smooth-bass", 4, (root, minor) => Bass(root, minor, 4, "R-....r...r-.d..|R-....r..t..f-..", "sad", 36), LoopGenre.HipHop, 58),
        new("mono.bass-house", new("Offbeat House", "Offbeat-House"), LoopCategory.Bass, InstrumentKind.MonoSynth, "mono.octave-duo-bass", 4, (root, minor) => Bass(root, minor, 4, "..r...r...r...r.|..r...r...r..of.", "house", 36), LoopGenre.House, 50),
        new("mono.bass-wobble", new("Half-Time Wobble", "Half-Time-Wobble"), LoopCategory.Bass, InstrumentKind.MonoSynth, "mono.wobble-bass", 4, (root, minor) => Bass(root, minor, 4, "R-------r---f---|R-------s---r-d-", "vamp", 36), LoopGenre.Electro, 50),
        new("wave.bass-reese", new("Neuro Roller", "Neuro-Roller"), LoopCategory.Bass, InstrumentKind.Wavetable, "wave.reese-classic", 4, (root, minor) => Bass(root, minor, 4, "R-------..r-r...|R-----..s-..f-r.", "sad", 36), LoopGenre.DrumAndBass, 50),
        new("wave.bass-808", new("Sub 808", "Sub-808"), LoopCategory.Bass, InstrumentKind.Wavetable, "wave.808-wave", 4, (root, minor) => Bass(root, minor, 4, "R---------..r-..|R------.....d-r-", "pop", 36), LoopGenre.Trap, 50),
        new("wave.bass-acid", new("Acid Wave", "Acid-Welle"), LoopCategory.Bass, InstrumentKind.Wavetable, "wave.acid-wave", 4, (root, minor) => Bass(root, minor, 4, "r..ro.r.r..rf.ro", "house", 36), LoopGenre.House, 50),
        new("wave.bass-electro", new("Electro 3-3-2", "Electro 3-3-2"), LoopCategory.Bass, InstrumentKind.Wavetable, "wave.fm-bass", 4, (root, minor) => Bass(root, minor, 4, "R..r..r.R..r..o.", "two", 36), LoopGenre.Electro, 50),
        new("wave.bass-ambient", new("Deep Foundation", "Tiefes Fundament"), LoopCategory.Bass, InstrumentKind.Wavetable, "wave.sub-foundation", 4, (root, minor) => Bass(root, minor, 4, "R---------------", "epic", 36), LoopGenre.Ambient, 50),
        new("wave.bass-chip", new("Chiptune Octaves", "Chiptune-Oktaven"), LoopCategory.Bass, InstrumentKind.Wavetable, "wave.chip-bass", 4, (root, minor) => Bass(root, minor, 4, "r.o.r.o.f.o.r.o.", "pop", 36), LoopGenre.Electro, 50),
        new("wave.bass-growl", new("Dubstep Growl", "Dubstep-Growl"), LoopCategory.Bass, InstrumentKind.Wavetable, "wave.growl", 4, (root, minor) => Bass(root, minor, 4, "R-----r-..R---f-|R-----r-..s-d-r-", "vamp", 36), LoopGenre.Electro, 50),
        new("poly.bass-italo", new("Italo Octaves", "Italo-Oktaven"), LoopCategory.Bass, InstrumentKind.Poly, "poly.ju60-bass", 4, (root, minor) => Bass(root, minor, 4, "r.o.r.o.r.o.r.o.", "trance", 36), LoopGenre.SynthPop, 50),
        new("poly.bass-ballad", new("Warm Ballad Bass", "Warmer Balladen-Bass"), LoopCategory.Bass, InstrumentKind.Poly, "poly.jp8-deep-bass", 4, (root, minor) => Bass(root, minor, 4, "R-------f---r-..", "sad", 36), LoopGenre.Pop, 50),
        new("poly.bass-unison", new("Unison Rock", "Unisono-Rock"), LoopCategory.Bass, InstrumentKind.Poly, "poly.p5-unison-bass", 4, (root, minor) => Bass(root, minor, 4, "R-..r.r.R-..r.f.", "rock", 36), LoopGenre.Rock, 50),
        new("poly.bass-pluck", new("Pluck Funk", "Pluck-Funk"), LoopCategory.Bass, InstrumentKind.Poly, "poly.p5-pluck-bass", 4, (root, minor) => Bass(root, minor, 4, "r..r..o.r.t.f..o", "two", 36), LoopGenre.Funk, 54),
        new("fm.bass-motown", new("Motown Line", "Motown-Linie"), LoopCategory.Bass, InstrumentKind.FmSynth, "fm.punch-bass", 4, (root, minor) => Bass(root, minor, 4, "R..r.r..t.f.s.f.", "fifties", 36), LoopGenre.Soul, 50),
        new("fm.bass-techno", new("FM Techno", "FM-Techno"), LoopCategory.Bass, InstrumentKind.FmSynth, "fm8.acid-fm-bass", 4, (root, minor) => Bass(root, minor, 4, "..r...r...r.r.r.", "vamp", 36), LoopGenre.Techno, 50),
        new("fm.bass-eighties", new("Eighties Slap", "Achtziger-Slap"), LoopCategory.Bass, InstrumentKind.FmSynth, "dx7rom.bass-1", 4, (root, minor) => Bass(root, minor, 4, "R.rrR.r.o.rrR.fo", "pop", 36), LoopGenre.SynthPop, 50),
        new("fm.bass-lofi", new("Lo-Fi Sub", "Lo-Fi-Sub"), LoopCategory.Bass, InstrumentKind.FmSynth, "fm8.deep-sub", 4, (root, minor) => Bass(root, minor, 4, "R-----..r--...d-", "jazz", 36), LoopGenre.LoFi, 60),
        new("fm.bass-latin", new("Tumbao", "Tumbao"), LoopCategory.Bass, InstrumentKind.FmSynth, "dx7rom.bass-2", 4, (root, minor) => Bass(root, minor, 4, "R--..f-.o--..f-.", "latin", 36), LoopGenre.Latin, 50),
        new("mono.bass-blues", new("Blues Shuffle", "Blues-Shuffle"), LoopCategory.Bass, InstrumentKind.MonoSynth, "mono.round-bass", 4, (root, minor) => Swing8(Bass(root, minor, 4, "r...t...f...s...|r...t...f...t...", "blues", 36), 0.16), LoopGenre.Blues, 50),
        new("mono.bass-jazz", new("Walking Bass", "Walking Bass"), LoopCategory.Bass, InstrumentKind.MonoSynth, "mono.smooth-bass", 4, (root, minor) => Swing8(Bass(root, minor, 4, "r...t...f...a...|r...u...t...a...", "jazz", 36), 0.14), LoopGenre.Jazz, 50),
        new("keys.pop-ballad", new("Pop Ballad", "Pop-Ballade"), LoopCategory.Keys, InstrumentKind.Keys, "piano.concert-grand", 4, (root, minor) => Comp(root, minor, 4, "b...x...b.x.x...|b...x...b...x-..", "sad", 60, false), LoopGenre.Pop, 50),
        new("keys.cinematic", new("Cinematic Arpeggio", "Film-Arpeggio"), LoopCategory.Keys, InstrumentKind.Keys, "keys.ballad-grand", 4, (root, minor) => Arp(root, minor, 4, "x.x.x.x.x.x.x.x.", "0124", "epic", 55, false, 1.6), LoopGenre.Cinematic, 50),
        new("keys.house-piano", new("House Piano", "House-Piano"), LoopCategory.Keys, InstrumentKind.Keys, "piano.bright-pop", 4, (root, minor) => Comp(root, minor, 4, "X..x..x...x..x..|X..x..x..x..x.x.", "house", 60, false), LoopGenre.House, 50),
        new("keys.rock-eighths", new("Rock Eighths", "Rock-Achtel"), LoopCategory.Keys, InstrumentKind.Keys, "keys.rock-grand", 4, (root, minor) => Comp(root, minor, 4, "x.x.x.x.x.x.x.x.", "rock", 60, false), LoopGenre.Rock, 50),
        new("keys.classical", new("Alberti Figures", "Alberti-Figuren"), LoopCategory.Keys, InstrumentKind.Keys, "keys.chamber-grand", 4, (root, minor) => Arp(root, minor, 4, "xxxxxxxxxxxxxxxx", "0212", "fifties", 55, false, 0.9), LoopGenre.Classical, 50),
        new("keys.jazz-comp", new("Jazz Comping", "Jazz-Begleitung"), LoopCategory.Keys, InstrumentKind.Keys, "keys.hall-grand", 4, (root, minor) => Swing8(Comp(root, minor, 4, "..x-....x-...x-.|x-...x-.....x-..", "jazz", 60, true), 0.15), LoopGenre.Jazz, 50),
        new("keys.songwriter", new("Songwriter Quarters", "Songwriter-Viertel"), LoopCategory.Keys, InstrumentKind.Keys, "keys.studio-upright", 4, (root, minor) => Comp(root, minor, 4, "x...x...x...x...|x...x...x.x.x...", "fifties", 60, false), LoopGenre.Folk, 50),
        new("keys.boogie", new("Boogie Stride", "Boogie-Stride"), LoopCategory.Keys, InstrumentKind.Keys, "piano.upright-saloon", 4, (root, minor) => Swing8(Comp(root, minor, 4, "b...x...b...x...|b...x...b.x.x...", "blues", 60, true), 0.16), LoopGenre.Blues, 50),
        new("keys.lofi", new("Lo-Fi Chords", "Lo-Fi-Akkorde"), LoopCategory.Keys, InstrumentKind.Keys, "keys.felt-upright", 4, (root, minor) => Comp(root, minor, 4, "X------.....x---|X------...x-....", "jazz", 60, true), LoopGenre.LoFi, 60),
        new("keys.ragtime", new("Honky-Tonk Rag", "Honky-Tonk-Rag"), LoopCategory.Keys, InstrumentKind.Keys, "keys.honky-tonk", 4, (root, minor) => Swing8(Comp(root, minor, 4, "b.x.b.x.b.x.b.xx", "fifties", 60, false), 0.1), LoopGenre.Folk, 50),
        new("keys.neo-soul", new("Neo-Soul Tines", "Neo-Soul-Tines"), LoopCategory.Keys, InstrumentKind.Keys, "epiano.classic-tine", 4, (root, minor) => Comp(root, minor, 4, "X--.....x-.x-...|X--...x-....x-..", "gospel", 60, true), LoopGenre.Soul, 56),
        new("keys.hiphop-tines", new("Mellow Hip-Hop", "Sanfter Hip-Hop"), LoopCategory.Keys, InstrumentKind.Keys, "epiano.mellow-tine", 4, (root, minor) => Comp(root, minor, 4, "X-----..x---....|X-----....x-x-..", "sad", 60, true), LoopGenre.HipHop, 58),
        new("keys.funk-tines", new("Funk Stabs", "Funk-Stabs"), LoopCategory.Keys, InstrumentKind.Keys, "epiano.barking-tine", 4, (root, minor) => Comp(root, minor, 4, "..x..x.x..x.x...|..x..x.x.x..x.x.", "two", 60, true), LoopGenre.Funk, 55),
        new("keys.seventies", new("Seventies Ballad", "Siebziger-Ballade"), LoopCategory.Keys, InstrumentKind.Keys, "keys.suitcase-tine", 4, (root, minor) => Comp(root, minor, 4, "X-------x-------", "sad", 60, true), LoopGenre.Soul, 50),
        new("keys.yacht", new("Smooth Syncopation", "Weiche Synkopen"), LoopCategory.Keys, InstrumentKind.Keys, "keys.phaser-tine", 4, (root, minor) => Comp(root, minor, 4, "X--.x-..x--.x-..", "pop", 60, true), LoopGenre.Rock, 50),
        new("keys.eighties-ballad", new("Eighties Ballad", "Achtziger-Ballade"), LoopCategory.Keys, InstrumentKind.Keys, "keys.chorus-tine", 4, (root, minor) => Arp(root, minor, 4, "x.x.x.x.x.x.x.x.", "0213", "pop", 60, false, 1.4), LoopGenre.SynthPop, 50),
        new("keys.wah-funk", new("Wah Funk", "Wah-Funk"), LoopCategory.Keys, InstrumentKind.Keys, "keys.wah-tine", 4, (root, minor) => Comp(root, minor, 4, "x.xx.x.xx.x.xx.x", "vamp", 60, true), LoopGenre.Funk, 54),
        new("keys.reed-pop", new("British Pop", "Britischer Pop"), LoopCategory.Keys, InstrumentKind.Keys, "epiano.reed", 4, (root, minor) => Comp(root, minor, 4, "x...x...x...x...", "fifties", 60, false), LoopGenre.Rock, 50),
        new("keys.dirty-blues", new("Dirty Blues", "Rauer Blues"), LoopCategory.Keys, InstrumentKind.Keys, "keys.dirty-reed", 4, (root, minor) => Swing8(Comp(root, minor, 4, "x..xx..xx..xx..x", "blues", 60, true), 0.14), LoopGenre.Blues, 50),
        new("keys.clav-funk", new("Clav Funk", "Clav-Funk"), LoopCategory.Keys, InstrumentKind.Keys, "keys.funk-clav", 4, (root, minor) => Arp(root, minor, 4, "x.xx.x.xx.xx.x.x", "0102", "two", 48, false, 0.5), LoopGenre.Funk, 55),
        new("keys.clav-disco", new("Disco Clav", "Disco-Clav"), LoopCategory.Keys, InstrumentKind.Keys, "keys.wah-clav", 4, (root, minor) => Comp(root, minor, 4, ".x.x.x.x.x.x.x.x", "fifties", 55, false), LoopGenre.Disco, 50),
        new("keys.clav-reggae", new("Reggae Skank", "Reggae-Skank"), LoopCategory.Keys, InstrumentKind.Keys, "keys.muted-clav", 4, (root, minor) => Comp(root, minor, 4, "..x...x...x...x.", "reggae", 60, false), LoopGenre.Reggae, 50),
        new("keys.baroque", new("Baroque Runs", "Barocke Läufe"), LoopCategory.Keys, InstrumentKind.Keys, "keys.baroque-harpsichord", 4, (root, minor) => Arp(root, minor, 4, "xxxxxxxxxxxxxxxx", "01232123", "fifties", 60, false, 0.8), LoopGenre.Classical, 50),
        new("keys.gospel-piano", new("Gospel Piano", "Gospel-Piano"), LoopCategory.Keys, InstrumentKind.Keys, "keys.grand-tine-layer", 4, (root, minor) => Comp(root, minor, 4, "X-----x.X---x-x.", "gospel", 60, true), LoopGenre.Gospel, 50),
        new("keys.montuno", new("Piano Montuno", "Piano-Montuno"), LoopCategory.Keys, InstrumentKind.Keys, "keys.historic-grand", 4, (root, minor) => Arp(root, minor, 4, "x.xx.x.x.xx.x.x.", "0213", "latin", 60, false, 0.6), LoopGenre.Latin, 50),
        new("fm.keys-eighties", new("DX Ballad", "DX-Ballade"), LoopCategory.Keys, InstrumentKind.FmSynth, "dx7rom.e-piano-1", 4, (root, minor) => Comp(root, minor, 4, "X-------x---x-..", "pop", 60, true), LoopGenre.SynthPop, 50),
        new("fm.keys-glass", new("Glass E-Piano", "Glas-E-Piano"), LoopCategory.Keys, InstrumentKind.FmSynth, "fm8.glass-epiano", 4, (root, minor) => Comp(root, minor, 4, "X--.x-..x--.x-..", "sad", 60, true), LoopGenre.Pop, 50),
        new("fm.keys-clav", new("FM Clav Funk", "FM-Clav-Funk"), LoopCategory.Keys, InstrumentKind.FmSynth, "fm8.funk-clav-wah", 4, (root, minor) => Comp(root, minor, 4, "x.xx.x.xx.x.xx.x", "two", 55, false), LoopGenre.Funk, 55),
        new("fm.keys-tines", new("Vintage Tines", "Vintage-Tines"), LoopCategory.Keys, InstrumentKind.FmSynth, "fm8.vintage-tines", 4, (root, minor) => Comp(root, minor, 4, "X-----..x---x-..", "gospel", 60, true), LoopGenre.Soul, 50),
        new("organ.jazz-comp", new("Jazz Trio Comp", "Jazz-Trio-Begleitung"), LoopCategory.Organ, InstrumentKind.Organ, "organ.jazz-trio", 4, (root, minor) => Swing8(Comp(root, minor, 4, "..x-....x-...x-.|x-...x-.....x-..", "jazz", 60, true), 0.15), LoopGenre.Jazz, 50),
        new("organ.jazz-walk", new("Walking Organ", "Walking-Orgel"), LoopCategory.Organ, InstrumentKind.Organ, "organ.jazz-walking", 4, (root, minor) => Swing8(Comp(root, minor, 4, "b...x-..b...x-..|b..x-...b.x-....", "jazz", 60, true), 0.15), LoopGenre.Jazz, 50),
        new("organ.jazz-funk", new("Organ Funk", "Orgel-Funk"), LoopCategory.Organ, InstrumentKind.Organ, "organ.jazz-funk", 4, (root, minor) => Comp(root, minor, 4, "..x..x.x..x.x...|..x..x.x.x..x.x.", "two", 60, true), LoopGenre.Funk, 55),
        new("organ.soul", new("Soul Chords", "Soul-Akkorde"), LoopCategory.Organ, InstrumentKind.Organ, "organ.jazz-soul", 4, (root, minor) => Comp(root, minor, 4, "X--.....x-.x-...|X--...x-....x-..", "gospel", 60, true), LoopGenre.Soul, 50),
        new("organ.gospel-full", new("Sunday Morning", "Sonntagmorgen"), LoopCategory.Organ, InstrumentKind.Organ, "organ.full-gospel", 4, (root, minor) => Comp(root, minor, 4, "X-----x.X---x-x.", "gospel", 60, true), LoopGenre.Gospel, 50),
        new("organ.gospel-shout", new("Gospel Shout", "Gospel-Shout"), LoopCategory.Organ, InstrumentKind.Organ, "organ.gospel-shout", 4, (root, minor) => Comp(root, minor, 4, "x.x.X-..x.x.X-..", "blues", 60, true), LoopGenre.Gospel, 50),
        new("organ.motown", new("Motown Pads", "Motown-Flächen"), LoopCategory.Organ, InstrumentKind.Organ, "organ.gospel-motown", 4, (root, minor) => Comp(root, minor, 4, "X--.x-..x--.x-..", "fifties", 60, false), LoopGenre.Soul, 50),
        new("organ.rock-power", new("Rock Sustain", "Rock-Liegetöne"), LoopCategory.Organ, InstrumentKind.Organ, "organ.rock", 4, (root, minor) => Comp(root, minor, 4, "X---------------", "rock", 55, false), LoopGenre.Rock, 50),
        new("organ.rock-riff", new("Hard Rock Riff", "Hard-Rock-Riff"), LoopCategory.Organ, InstrumentKind.Organ, "organ.rock-hard", 4, (root, minor) => Comp(root, minor, 4, "x.x.x.x.x.x.x.x.|x.x.x.x.X-..X-..", "rock", 55, false), LoopGenre.Rock, 50),
        new("organ.blues-shuffle", new("Blues Shuffle", "Blues-Shuffle"), LoopCategory.Organ, InstrumentKind.Organ, "organ.rock-blues", 4, (root, minor) => Swing8(Comp(root, minor, 4, "x..xx..xx..xx..x", "blues", 60, true), 0.14), LoopGenre.Blues, 50),
        new("organ.prog", new("Prog Arpeggio", "Prog-Arpeggio"), LoopCategory.Organ, InstrumentKind.Organ, "organ.rock-prog", 4, (root, minor) => Arp(root, minor, 4, "xxxxxxxxxxxxxxxx", "01232123", "epic", 60, false, 0.9), LoopGenre.Rock, 50),
        new("organ.sixties", new("Sixties Beat", "Sechziger-Beat"), LoopCategory.Organ, InstrumentKind.Organ, "organ.rock-sixties", 4, (root, minor) => Comp(root, minor, 4, "x...x...x...x...", "fifties", 60, false), LoopGenre.Rock, 50),
        new("organ.ballad", new("Soft Ballad Pad", "Weiche Balladen-Fläche"), LoopCategory.Organ, InstrumentKind.Organ, "organ.soft-ballad", 4, (root, minor) => Comp(root, minor, 4, "X---------------", "sad", 60, false), LoopGenre.Pop, 50),
        new("organ.reggae-bubble", new("Reggae Bubble", "Reggae-Bubble"), LoopCategory.Organ, InstrumentKind.Organ, "organ.ballad-reggae", 4, (root, minor) => Comp(root, minor, 4, "..xx..xx..xx..xx", "reggae", 60, false), LoopGenre.Reggae, 50),
        new("organ.garage", new("Garage Stabs", "Garage-Stabs"), LoopCategory.Organ, InstrumentKind.Organ, "organ.combo-vox-garage", 4, (root, minor) => Comp(root, minor, 4, "..x...x...x...x.|..x...x..x..x.x.", "rock", 60, false), LoopGenre.Rock, 50),
        new("organ.surf", new("Surf Melody", "Surf-Melodie"), LoopCategory.Organ, InstrumentKind.Organ, "organ.combo-vox-surf", 2, (root, minor) => Melody(root, minor, "4/.75 5/.75 7/.5 5/.5 4/.5 2/1 | 0/.75 2/.75 4/.5 2/1 0/1", 72), LoopGenre.Rock, 50),
        new("organ.ska", new("Ska Upstrokes", "Ska-Offbeats"), LoopCategory.Organ, InstrumentKind.Organ, "organ.combo-farfisa-ska", 4, (root, minor) => Comp(root, minor, 4, "..x...x...x...x.", "fifties", 60, false), LoopGenre.Reggae, 50),
        new("organ.sixties-lead", new("Farfisa Hook", "Farfisa-Hook"), LoopCategory.Organ, InstrumentKind.Organ, "organ.combo-farfisa-sixties", 2, (root, minor) => Melody(root, minor, "4/1 2/.5 4/.5 5/1 4/1 | 2/1 1/.5 2/.5 0/2", 72), LoopGenre.Pop, 50),
        new("organ.cathedral", new("Cathedral Chorale", "Kathedralen-Choral"), LoopCategory.Organ, InstrumentKind.Organ, "organ.cathedral", 4, (root, minor) => Pad(root, minor, 4, "fifties", 55, false, false, true), LoopGenre.Classical, 50),
        new("organ.church-pad", new("Warm Church Pad", "Warme Kirchen-Fläche"), LoopCategory.Organ, InstrumentKind.Organ, "organ.church-warm-pad", 4, (root, minor) => Pad(root, minor, 4, "epic", 55, false, false, false), LoopGenre.Ambient, 50),
        new("organ.house", new("House Organ", "House-Orgel"), LoopCategory.Organ, InstrumentKind.Organ, "organ.fx-chord-pad", 4, (root, minor) => Comp(root, minor, 4, "X..x..x...x..x..|X..x..x..x..x.x.", "house", 60, false), LoopGenre.House, 50),
        new("organ.late-night", new("Late Night", "Spät in der Nacht"), LoopCategory.Organ, InstrumentKind.Organ, "organ.jazz-late-night", 4, (root, minor) => Comp(root, minor, 4, "X------.....x---|X------...x-....", "jazz", 60, true), LoopGenre.LoFi, 60),
        new("poly.pad-soft", new("Soft Analog Pad", "Weiche Analog-Fläche"), LoopCategory.Pads, InstrumentKind.Poly, "poly.p5-soft-pad", 4, (root, minor) => Pad(root, minor, 4, "epic", 60, false, false, false), LoopGenre.Ambient, 50),
        new("poly.pad-juno-strings", new("Juno Strings", "Juno-Streicher"), LoopCategory.Pads, InstrumentKind.Poly, "poly.ju60-strings", 4, (root, minor) => Pad(root, minor, 4, "pop", 60, false, false, true), LoopGenre.SynthPop, 50),
        new("poly.pad-silk", new("Silk Strings", "Seidene Streicher"), LoopCategory.Pads, InstrumentKind.Poly, "poly.jp8-silk-strings", 4, (root, minor) => Pad(root, minor, 4, "sad", 60, false, false, true), LoopGenre.Cinematic, 50),
        new("poly.pad-warm-strings", new("Warm Strings", "Warme Streicher"), LoopCategory.Pads, InstrumentKind.Poly, "poly.obx-warm-strings", 4, (root, minor) => Pad(root, minor, 4, "fifties", 60, false, false, false), LoopGenre.Pop, 50),
        new("poly.pad-eighties", new("Eighties Pad", "Achtziger-Fläche"), LoopCategory.Pads, InstrumentKind.Poly, "poly.ju60-eighties-pad", 4, (root, minor) => Pad(root, minor, 4, "trance", 60, false, true, false), LoopGenre.SynthPop, 50),
        new("poly.pad-glass", new("Glass Pad", "Glas-Fläche"), LoopCategory.Pads, InstrumentKind.Poly, "poly.jp8-glass-pad", 4, (root, minor) => Pad(root, minor, 4, "sad", 60, true, false, false), LoopGenre.Ambient, 50),
        new("poly.pad-choir", new("Analog Choir", "Analog-Chor"), LoopCategory.Pads, InstrumentKind.Poly, "poly.obx-binaural-choir", 4, (root, minor) => Pad(root, minor, 4, "epic", 60, false, false, true), LoopGenre.Cinematic, 50),
        new("poly.pad-dark", new("Dark Pad", "Dunkle Fläche"), LoopCategory.Pads, InstrumentKind.Poly, "poly.ju60-dark-pad", 4, (root, minor) => Pad(root, minor, 4, "vamp", 55, false, false, false), LoopGenre.Techno, 50),
        new("poly.pad-sweep", new("Filter Sweep", "Filterfahrt"), LoopCategory.Pads, InstrumentKind.Poly, "poly.p5-filter-sweep-pad", 4, (root, minor) => Pad(root, minor, 4, "trance", 60, false, false, false), LoopGenre.Trance, 50),
        new("wave.pad-pwm", new("PWM Strings", "PWM-Streicher"), LoopCategory.Pads, InstrumentKind.Wavetable, "wave.pwm-strings", 4, (root, minor) => Pad(root, minor, 4, "pop", 60, false, false, false), LoopGenre.SynthPop, 50),
        new("wave.pad-shimmer", new("Spectral Shimmer", "Spektral-Schimmer"), LoopCategory.Pads, InstrumentKind.Wavetable, "wave.spectral-shimmer", 4, (root, minor) => Pad(root, minor, 4, "epic", 60, true, false, false), LoopGenre.Ambient, 50),
        new("wave.pad-choir", new("Digital Choir", "Digital-Chor"), LoopCategory.Pads, InstrumentKind.Wavetable, "wave.ppg-choir", 4, (root, minor) => Pad(root, minor, 4, "sad", 60, false, false, true), LoopGenre.Cinematic, 50),
        new("wave.pad-drift", new("Drifting Pad", "Treibende Fläche"), LoopCategory.Pads, InstrumentKind.Wavetable, "wave.drift-pad", 4, (root, minor) => Pad(root, minor, 4, "two", 60, false, false, false), LoopGenre.Ambient, 50),
        new("wave.pad-warm", new("Warm Pad", "Warme Fläche"), LoopCategory.Pads, InstrumentKind.Wavetable, "wave.warm-pad", 4, (root, minor) => Pad(root, minor, 4, "fifties", 60, false, true, false), LoopGenre.Pop, 50),
        new("wave.pad-glass", new("Glass Pad", "Glas-Fläche"), LoopCategory.Pads, InstrumentKind.Wavetable, "wave.glass-pad", 4, (root, minor) => Pad(root, minor, 4, "house", 60, true, false, false), LoopGenre.House, 50),
        new("fm.pad-spectral", new("Spectral Pad", "Spektral-Fläche"), LoopCategory.Pads, InstrumentKind.FmSynth, "fm8.spectral-pad", 4, (root, minor) => Pad(root, minor, 4, "epic", 60, false, false, false), LoopGenre.Ambient, 50),
        new("fm.pad-ensemble", new("Saw Ensemble", "Sägezahn-Ensemble"), LoopCategory.Pads, InstrumentKind.FmSynth, "fm8.saw-ensemble-pad", 4, (root, minor) => Pad(root, minor, 4, "trance", 60, false, true, false), LoopGenre.Trance, 50),
        new("fm.pad-air", new("Air Choir", "Luft-Chor"), LoopCategory.Pads, InstrumentKind.FmSynth, "fm8.air-choir", 4, (root, minor) => Pad(root, minor, 4, "sad", 60, false, false, true), LoopGenre.Cinematic, 50),
        new("fm.pad-strings", new("Wide Strings", "Breite Streicher"), LoopCategory.Pads, InstrumentKind.FmSynth, "fm8.wide-strings", 4, (root, minor) => Pad(root, minor, 4, "pop", 60, false, false, true), LoopGenre.Pop, 50),
        new("mono.pad-swell", new("Warm Swell", "Warmes Anschwellen"), LoopCategory.Pads, InstrumentKind.MonoSynth, "mono.warm-swell", 4, (root, minor) => Melody(root, minor, "0/4 4/4 2/4 -1/4", 60), LoopGenre.Ambient, 50),
        new("mono.pad-strings", new("Solo Strings", "Solo-Streicher"), LoopCategory.Pads, InstrumentKind.MonoSynth, "mono.wide-strings", 4, (root, minor) => Melody(root, minor, "0/2 4/2 7/3 6/1 5/2 4/2 2/4", 60), LoopGenre.Cinematic, 50),
        new("mono.lead-pop", new("Pop Hook", "Pop-Hook"), LoopCategory.Leads, InstrumentKind.MonoSynth, "mono.classic-lead", 2, (root, minor) => Melody(root, minor, "4/1 2/.5 4/.5 5/1 4/1 | 2/1 1/.5 2/.5 0/2", 72), LoopGenre.Pop, 50),
        new("mono.lead-rock", new("Rock Solo", "Rock-Solo"), LoopCategory.Leads, InstrumentKind.MonoSynth, "mono.sync-lead", 2, (root, minor) => Melody(root, minor, "4/.5 5/.5 7/1 9/.5 7/.5 5/1 | 4/.5 2/.5 4/1 0/2", 72), LoopGenre.Rock, 50),
        new("mono.lead-ambient", new("Singing Line", "Singende Linie"), LoopCategory.Leads, InstrumentKind.MonoSynth, "mono.singing-lead", 4, (root, minor) => Melody(root, minor, "4/4 2/2 7/2 5/4 4/4", 72), LoopGenre.Ambient, 50),
        new("mono.lead-reggae", new("Melodica Line", "Melodica-Linie"), LoopCategory.Leads, InstrumentKind.MonoSynth, "mono.square-lead", 2, (root, minor) => Melody(root, minor, "r/.5 4/.5 4/.5 2/.5 4/1 r/1 | r/.5 2/.5 2/.5 0/.5 2/1 0/1", 72), LoopGenre.Reggae, 50),
        new("mono.lead-gfunk", new("West Coast Whistle", "Westküsten-Pfeifen"), LoopCategory.Leads, InstrumentKind.MonoSynth, "mono.glide-lead", 2, (root, minor) => Melody(root, minor, "0/.5 r/.5 4/.5 2/1 r/.5 0/.5 -1/.5 | 0/1.5 2/.5 r/2", 84), LoopGenre.HipHop, 50),
        new("mono.lead-funk", new("Funk Squiggle", "Funk-Schnörkel"), LoopCategory.Leads, InstrumentKind.MonoSynth, "mono.brass-lead", 2, (root, minor) => Melody(root, minor, "0/.25 2/.25 4/.25 r/.25 4/.5 6/.25 7/.75 r/.5 6/.25 4/.25 2/.5 | 0/.5 r/.5 4/.25 2/.25 0/.5 -1/.5 0/1.5", 72), LoopGenre.Funk, 54),
        new("mono.lead-latin", new("Flute Dance", "Flöten-Tanz"), LoopCategory.Leads, InstrumentKind.MonoSynth, "mono.soft-flute", 2, (root, minor) => Melody(root, minor, "4/.75 5/.75 7/.5 5/.5 4/.5 2/1 | 0/.75 2/.75 4/.5 2/1 0/1", 72), LoopGenre.Latin, 50),
        new("mono.lead-blues", new("Blues Lick", "Blues-Lick"), LoopCategory.Leads, InstrumentKind.MonoSynth, "mono.tape-lead", 2, (root, minor) => Swing8(Melody(root, minor, "r/.5 4/.5 6/.5 7/1 6/.5 4/1 | 2/.5 4/.5 2/.5 0/1.5 r/1", 72), 0.15), LoopGenre.Blues, 50),
        new("wave.lead-trance", new("Trance Anthem", "Trance-Hymne"), LoopCategory.Leads, InstrumentKind.Wavetable, "wave.wide-saw", 4, (root, minor) => Melody(root, minor, "7/.5 7/.5 4/.5 7/.5 6/.5 6/.5 4/.5 6/.5 | 5/.5 5/.5 2/.5 5/.5 4/1 2/1 | 7/.5 7/.5 4/.5 7/.5 9/.5 9/.5 7/.5 9/.5 | 8/.5 7/.5 5/.5 4/.5 7/2", 72), LoopGenre.Trance, 50),
        new("wave.lead-house", new("Vowel Riff", "Vokal-Riff"), LoopCategory.Leads, InstrumentKind.Wavetable, "wave.vowel-lead", 2, (root, minor) => Melody(root, minor, "0/.75 0/.75 2/.5 r/.5 4/.75 2/.75 | 0/.75 0/.75 2/.5 r/.5 -1/.75 0/.75", 60), LoopGenre.House, 50),
        new("wave.lead-synthpop", new("Glass Melody", "Glas-Melodie"), LoopCategory.Leads, InstrumentKind.Wavetable, "wave.glass-lead", 4, (root, minor) => Melody(root, minor, "0/1 4/1 2/1 4/1 | 0/1 5/1 4/2 | 0/1 4/1 2/1 4/1 | 6/1 5/1 4/2", 72), LoopGenre.SynthPop, 50),
        new("wave.lead-anthem", new("Festival Lead", "Festival-Lead"), LoopCategory.Leads, InstrumentKind.Wavetable, "wave.supersaw-anthem", 4, (root, minor) => Melody(root, minor, "7/1.5 6/.5 4/1 2/1 | 4/1.5 2/.5 0/2 | 7/1.5 6/.5 4/1 6/1 | 7/3 r/1", 72), LoopGenre.Trance, 50),
        new("wave.lead-chip", new("Chip Hook", "Chip-Hook"), LoopCategory.Leads, InstrumentKind.Wavetable, "wave.chip-lead", 2, (root, minor) => Melody(root, minor, "7/.5 4/.25 7/.25 9/.5 7/.5 4/.5 2/.5 4/1 | 7/.5 4/.25 7/.25 11/.5 9/.5 7/1 4/1", 72), LoopGenre.Electro, 50),
        new("wave.lead-jazz", new("Soft Jazz Line", "Sanfte Jazz-Linie"), LoopCategory.Leads, InstrumentKind.Wavetable, "wave.soft-lead", 2, (root, minor) => Swing8(Melody(root, minor, "0/.5 2/.5 4/.5 6/.5 7/.5 6/.5 4/.5 5/.5 | 3/.5 4/.5 2/.5 1/.5 0/1 r/1", 72), 0.15), LoopGenre.Jazz, 50),
        new("wave.lead-dnb", new("Screamer", "Schreier"), LoopCategory.Leads, InstrumentKind.Wavetable, "wave.screamer", 2, (root, minor) => Melody(root, minor, "0/.5 4/.5 7/.5 4/.5 9/.5 7/.5 4/.5 2/.5 | 0/.5 4/.5 7/.5 11/.5 9/1 7/1", 72), LoopGenre.DrumAndBass, 50),
        new("poly.lead-sync", new("Sync Blues", "Sync-Blues"), LoopCategory.Leads, InstrumentKind.Poly, "poly.jp8-sync-lead", 2, (root, minor) => Swing8(Melody(root, minor, "r/.5 4/.5 6/.5 7/1 6/.5 4/1 | 2/.5 4/.5 2/.5 0/1.5 r/1", 72), 0.14), LoopGenre.Blues, 50),
        new("poly.lead-unison", new("Unison Hook", "Unisono-Hook"), LoopCategory.Leads, InstrumentKind.Poly, "poly.obx-unison-lead", 2, (root, minor) => Melody(root, minor, "0/.5 4/.5 7/.5 4/.5 9/.5 7/.5 4/.5 2/.5 | 0/.5 4/.5 7/.5 11/.5 9/1 7/1", 72), LoopGenre.Rock, 50),
        new("poly.lead-whistle", new("Whistle Lead", "Pfeif-Lead"), LoopCategory.Leads, InstrumentKind.Poly, "poly.p5-whistle-lead", 2, (root, minor) => Melody(root, minor, "r/.5 4/.5 4/.5 2/.5 4/1 r/1 | r/.5 2/.5 2/.5 0/.5 2/1 0/1", 84), LoopGenre.HipHop, 50),
        new("poly.lead-square", new("Square Theme", "Rechteck-Thema"), LoopCategory.Leads, InstrumentKind.Poly, "poly.ju60-square-lead", 4, (root, minor) => Melody(root, minor, "7/1.5 6/.5 4/1 2/1 | 4/1.5 2/.5 0/2 | 7/1.5 6/.5 4/1 6/1 | 7/3 r/1", 72), LoopGenre.SynthPop, 50),
        new("fm.lead-filter", new("Filter FM Line", "Filter-FM-Linie"), LoopCategory.Leads, InstrumentKind.FmSynth, "fm8.filter-lead", 2, (root, minor) => Melody(root, minor, "0/.25 2/.25 4/.25 r/.25 4/.5 6/.25 7/.75 r/.5 6/.25 4/.25 2/.5 | 0/.5 r/.5 4/.25 2/.25 0/.5 -1/.5 0/1.5", 72), LoopGenre.Funk, 54),
        new("fm.lead-saw", new("Wide Saw Theme", "Breites Sägezahn-Thema"), LoopCategory.Leads, InstrumentKind.FmSynth, "fm8.saw-lead", 4, (root, minor) => Melody(root, minor, "7/.5 7/.5 4/.5 7/.5 6/.5 6/.5 4/.5 6/.5 | 5/.5 5/.5 2/.5 5/.5 4/1 2/1 | 7/.5 7/.5 4/.5 7/.5 9/.5 9/.5 7/.5 9/.5 | 8/.5 7/.5 5/.5 4/.5 7/2", 72), LoopGenre.Trance, 50),
        new("fm.lead-breath", new("Breath Lead", "Hauch-Lead"), LoopCategory.Leads, InstrumentKind.FmSynth, "fm8.breath-lead", 4, (root, minor) => Melody(root, minor, "0/2 4/2 7/3 6/1 5/2 4/2 2/4", 72), LoopGenre.Ambient, 50),
        new("fm.lead-dx", new("DX Lead", "DX-Lead"), LoopCategory.Leads, InstrumentKind.FmSynth, "dx7rom.syn-lead-1", 4, (root, minor) => Melody(root, minor, "0/1 4/1 2/1 4/1 | 0/1 5/1 4/2 | 0/1 4/1 2/1 4/1 | 6/1 5/1 4/2", 72), LoopGenre.SynthPop, 50),
        new("fm.lead-flute", new("FM Flute", "FM-Flöte"), LoopCategory.Leads, InstrumentKind.FmSynth, "dx7rom.flute-1", 2, (root, minor) => Melody(root, minor, "4/.75 5/.75 7/.5 5/.5 4/.5 2/1 | 0/.75 2/.75 4/.5 2/1 0/1", 72), LoopGenre.Classical, 50),
        new("mono.seq-berlin", new("Berlin School", "Berliner Schule"), LoopCategory.Sequences, InstrumentKind.MonoSynth, "mono.curtis-sequence", 4, (root, minor) => Arp(root, minor, 4, "x.x.x.x.x.x.x.x.", "04142434", "vamp", 48, false, 0.7), LoopGenre.Ambient, 50),
        new("mono.seq-bandpass", new("Bandpass Plucks", "Bandpass-Plucks"), LoopCategory.Sequences, InstrumentKind.MonoSynth, "mono.bandpass-pluck", 4, (root, minor) => Arp(root, minor, 4, "x..x..x.x..x..x.", "0213", "house", 60, false, 0.6), LoopGenre.House, 50),
        new("mono.seq-bounce", new("Bouncing Sequence", "Hüpfende Sequenz"), LoopCategory.Sequences, InstrumentKind.MonoSynth, "mono.bouncing-sequence", 4, (root, minor) => Arp(root, minor, 4, "xxxxxxxxxxxxxxxx", "0303", "pop", 48, false, 0.5), LoopGenre.SynthPop, 50),
        new("mono.seq-arp", new("Sixteenth Arp", "Sechzehntel-Arp"), LoopCategory.Sequences, InstrumentKind.MonoSynth, "mono.arp-pluck", 4, (root, minor) => Arp(root, minor, 4, "xxxxxxxxxxxxxxxx", "012321", "trance", 60, false, 0.6), LoopGenre.Trance, 50),
        new("mono.seq-dark", new("Dark Sequence", "Dunkle Sequenz"), LoopCategory.Sequences, InstrumentKind.MonoSynth, "mono.dark-sequence", 4, (root, minor) => Arp(root, minor, 4, "x.xx.xx.x.xx.xx.", "0102", "vamp", 36, false, 0.5), LoopGenre.Techno, 50),
        new("mono.seq-resonant", new("Resonant Steps", "Resonante Schritte"), LoopCategory.Sequences, InstrumentKind.MonoSynth, "mono.resonant-steps", 4, (root, minor) => Arp(root, minor, 4, "xxxxxxxxxxxxxxxx", "0012", "vamp", 36, false, 0.4), LoopGenre.Techno, 50),
        new("mono.seq-glass", new("Glass Sequence", "Glas-Sequenz"), LoopCategory.Sequences, InstrumentKind.MonoSynth, "mono.glass-sequence", 4, (root, minor) => Arp(root, minor, 4, "x.x.x.x.x.x.x.x.", "0241", "epic", 60, false, 0.9), LoopGenre.Cinematic, 50),
        new("poly.seq-juno", new("Juno Arp Pulse", "Juno-Arp-Puls"), LoopCategory.Sequences, InstrumentKind.Poly, "poly.ju60-arp-pulse", 4, (root, minor) => Arp(root, minor, 4, "xxxxxxxxxxxxxxxx", "0123", "pop", 60, false, 0.6), LoopGenre.SynthPop, 50),
        new("poly.seq-gated", new("Gated Chords", "Gate-Akkorde"), LoopCategory.Sequences, InstrumentKind.Poly, "poly.p5-gated-chords", 4, (root, minor) => Comp(root, minor, 4, "x.xx.xx.x.xx.xx.", "trance", 60, false), LoopGenre.Trance, 50),
        new("poly.seq-eighths", new("Eighth Sequence", "Achtel-Sequenz"), LoopCategory.Sequences, InstrumentKind.Poly, "poly.jp8-eighth-sequence", 4, (root, minor) => Arp(root, minor, 4, "x.x.x.x.x.x.x.x.", "0213", "two", 48, false, 0.7), LoopGenre.Electro, 50),
        new("poly.seq-stab", new("Sequence Stabs", "Sequenz-Stabs"), LoopCategory.Sequences, InstrumentKind.Poly, "poly.obx-sequence-stab", 4, (root, minor) => Comp(root, minor, 4, "X..x..x...x..x..", "house", 60, false), LoopGenre.House, 50),
        new("poly.seq-bubble", new("Bubble Sequence", "Blubber-Sequenz"), LoopCategory.Sequences, InstrumentKind.Poly, "poly.ju60-bubble-seq", 4, (root, minor) => Arp(root, minor, 4, "xxxxxxxxxxxxxxxx", "0213", "fifties", 60, false, 0.4), LoopGenre.Disco, 50),
        new("poly.seq-bells", new("Arp Bells", "Arp-Glocken"), LoopCategory.Sequences, InstrumentKind.Poly, "poly.p5-arp-bells", 4, (root, minor) => Arp(root, minor, 4, "x.x.x.x.x.x.x.x.", "012345", "epic", 60, false, 1.2), LoopGenre.Cinematic, 50),
        new("poly.seq-trance-gate", new("Trance Gate", "Trance-Gate"), LoopCategory.Sequences, InstrumentKind.Poly, "poly.jp8-trance-gate", 4, (root, minor) => Comp(root, minor, 4, "xxx.xxx.xxx.xx.x", "trance", 60, false), LoopGenre.Trance, 50),
        new("poly.seq-pulse", new("Pulse Arp", "Puls-Arp"), LoopCategory.Sequences, InstrumentKind.Poly, "poly.obx-pulse-arp", 4, (root, minor) => Arp(root, minor, 4, "x.xx.x.xx.x.xx.x", "0120", "vamp", 60, false, 0.5), LoopGenre.Techno, 50),
        new("wave.seq-pluck", new("Wave Pluck", "Wave-Pluck"), LoopCategory.Sequences, InstrumentKind.Wavetable, "wave.wave-pluck", 4, (root, minor) => Arp(root, minor, 4, "x..x..x.x..x..x.", "0241", "house", 60, false, 0.7), LoopGenre.House, 50),
        new("wave.seq-mallet", new("Mallet Pattern", "Mallet-Muster"), LoopCategory.Sequences, InstrumentKind.Wavetable, "wave.mallet", 4, (root, minor) => Arp(root, minor, 4, "x.x.x.x.x.x.x.x.", "024135", "epic", 60, false, 1.0), LoopGenre.Ambient, 50),
        new("wave.seq-8bit", new("8-Bit Arpeggio", "8-Bit-Arpeggio"), LoopCategory.Sequences, InstrumentKind.Wavetable, "wave.8bit-keys", 4, (root, minor) => Arp(root, minor, 4, "xxxxxxxxxxxxxxxx", "0123", "pop", 60, false, 0.5), LoopGenre.Electro, 50),
        new("wave.seq-harp", new("Harp Glissando", "Harfen-Glissando"), LoopCategory.Sequences, InstrumentKind.Wavetable, "wave.harp", 4, (root, minor) => Arp(root, minor, 4, "xxxxxxxxxxxxxxxx", "01234565", "fifties", 55, false, 1.5), LoopGenre.Classical, 50),
        new("wave.seq-marimba", new("Marimba Pattern", "Marimba-Muster"), LoopCategory.Sequences, InstrumentKind.Wavetable, "wave.marimba", 4, (root, minor) => Arp(root, minor, 4, "x.xx.x.x.xx.x.x.", "0213", "latin", 60, false, 0.6), LoopGenre.Latin, 50),
        new("wave.seq-steps", new("Wave Sequence", "Wave-Sequenz"), LoopCategory.Sequences, InstrumentKind.Wavetable, "wave.wave-sequence", 4, (root, minor) => Arp(root, minor, 4, "x.x.x.x.x.x.x.x.", "0303", "vamp", 48, false, 0.8), LoopGenre.Techno, 50),
        new("fm.seq-pluck", new("FM Arp Pluck", "FM-Arp-Pluck"), LoopCategory.Sequences, InstrumentKind.FmSynth, "fm8.arp-pluck", 4, (root, minor) => Arp(root, minor, 4, "xxxxxxxxxxxxxxxx", "012321", "trance", 60, false, 0.5), LoopGenre.Trance, 50),
        new("fm.seq-marimba", new("FM Marimba", "FM-Marimba"), LoopCategory.Sequences, InstrumentKind.FmSynth, "fm.marimba", 4, (root, minor) => Arp(root, minor, 4, "x.xx.x.x.xx.x.x.", "0213", "latin", 60, false, 0.6), LoopGenre.Latin, 50),
        new("fm.seq-musicbox", new("Music Box", "Spieluhr"), LoopCategory.Sequences, InstrumentKind.FmSynth, "fm8.music-box", 4, (root, minor) => Arp(root, minor, 4, "x.x.x.x.x.x.x.x.", "024135", "sad", 72, false, 1.2), LoopGenre.Cinematic, 50),
        new("fm.seq-bells", new("Ring Bells", "Ringglocken"), LoopCategory.Sequences, InstrumentKind.FmSynth, "fm8.ring-bells", 4, (root, minor) => Arp(root, minor, 4, "x...x...x...x...", "0241", "epic", 72, false, 3.0), LoopGenre.Ambient, 50),
        new("fm.seq-vibes", new("Vibraphone", "Vibrafon"), LoopCategory.Sequences, InstrumentKind.FmSynth, "dx7rom.vibe-1", 4, (root, minor) => Arp(root, minor, 4, "x.x.x.x.x.x.x.x.", "0213", "jazz", 60, true, 1.5), LoopGenre.Jazz, 50),
        new("fm.seq-koto", new("Koto Pattern", "Koto-Muster"), LoopCategory.Sequences, InstrumentKind.FmSynth, "dx7rom.koto", 4, (root, minor) => Arp(root, minor, 4, "x.xx.x.xx.x.x.x.", "0214", "two", 60, false, 0.9), LoopGenre.Cinematic, 50),
    ];

    // Akkordfolge je Takt (Stufen der Tonleiter, 0 = Grundton) für Dur und Moll.
    private static int[] Degrees(string progression, bool isMinor) => progression switch
    {
        "sad" => isMinor ? [0, 3, 5, 4] : [5, 3, 0, 4],
        "jazz" => isMinor ? [1, 4, 0, 0] : [1, 4, 0, 5],
        "vamp" => [0, 0, 0, 0],
        "two" => [0, 0, 3, 3],
        "rock" => isMinor ? [0, 6, 5, 6] : [0, 3, 4, 3],
        "fifties" => isMinor ? [0, 5, 3, 4] : [0, 5, 3, 4],
        "house" => isMinor ? [0, 2, 6, 5] : [0, 5, 1, 4],
        "reggae" => [0, 3, 0, 4],
        "gospel" => isMinor ? [0, 3, 6, 4] : [0, 3, 1, 4],
        "trance" => isMinor ? [0, 5, 2, 4] : [0, 4, 1, 3],
        "epic" => isMinor ? [0, 2, 6, 5] : [0, 4, 1, 3],
        "latin" => isMinor ? [0, 3, 4, 0] : [0, 1, 4, 0],
        "blues" => [0, 3, 0, 4],
        _ => isMinor ? [0, 5, 2, 6] : [0, 4, 5, 3],
    };

    private static string[] Cells(string cells) => cells.Split('|');

    // Das C unter der gewünschten Lage: Nur von dort aus gezählt stimmt die Tonart, die Lage selbst regelt FoldInto.
    private static int octaveStart(int baseNote) => baseNote - (baseNote % 12);

    private static int FoldInto(int note, int low, int high)
    {
        while (note < low)
        {
            note += 12;
        }

        while (note > high)
        {
            note -= 12;
        }

        return note;
    }

    // Länge einer Note im Raster: sie reicht über die folgenden Haltezeichen „-“.
    private static double HeldSteps(string cell, int step)
    {
        int held = 1;
        while (step + held < cell.Length && cell[step + held] == '-')
        {
            held++;
        }

        return held;
    }

    private static int DrumNote(char voice) => voice switch
    {
        'K' => 36,
        'R' => 37,
        'S' => 38,
        'C' => 39,
        'L' => 41,
        'H' => 42,
        'A' => 44,
        'M' => 45,
        'O' => 46,
        'T' => 48,
        'Y' => 49,
        'D' => 51,
        'Q' => 52,
        'P' => 54,
        'B' => 56,
        _ => 36,
    };

    // Schlagzeug als Raster: je Stimme eine Zeile mit 16 Schritten je Takt (X = betont, x = normal, o = leise).
    private static List<NoteDefinition> Grid(int bars, (char Voice, string Pattern)[] lines)
    {
        List<NoteDefinition> notes = [];
        foreach ((char voice, string pattern) in lines)
        {
            string[] cells = Cells(pattern);
            for (int bar = 0; bar < bars; bar++)
            {
                string cell = cells[bar % cells.Length];
                for (int step = 0; step < Math.Min(16, cell.Length); step++)
                {
                    double velocity = cell[step] switch { 'X' => 1.0, 'x' => 0.78, 'o' => 0.42, _ => 0.0 };
                    if (velocity > 0)
                    {
                        notes.Add(Note((bar * 4.0) + (step * 0.25), 0.2, DrumNote(voice), velocity));
                    }
                }
            }
        }

        return notes;
    }

    // Basslinie: r Grundton, o Oktave, f Quinte, t Terz, s Septime, u/d Nachbartöne, a Leitton zum nächsten Takt; Großbuchstabe = betont.
    private static List<NoteDefinition> Bass(int keyRoot, bool isMinor, int bars, string cells, string progression, int baseNote)
    {
        int[] degrees = Degrees(progression, isMinor);
        string[] patterns = Cells(cells);
        List<NoteDefinition> notes = [];
        for (int bar = 0; bar < bars; bar++)
        {
            int degree = degrees[bar % degrees.Length];
            int root = FoldInto(ScaleNote(keyRoot, isMinor, baseNote, degree), baseNote - 3, baseNote + 8);
            int nextRoot = FoldInto(ScaleNote(keyRoot, isMinor, baseNote, degrees[(bar + 1) % degrees.Length]), baseNote - 3, baseNote + 8);
            string cell = patterns[bar % patterns.Length];
            for (int step = 0; step < Math.Min(16, cell.Length); step++)
            {
                char mark = cell[step];
                int? note = char.ToLowerInvariant(mark) switch
                {
                    'r' => root,
                    'o' => root + 12,
                    'f' => root + (ScaleNote(keyRoot, isMinor, 0, degree + 4) - ScaleNote(keyRoot, isMinor, 0, degree)),
                    't' => root + (ScaleNote(keyRoot, isMinor, 0, degree + 2) - ScaleNote(keyRoot, isMinor, 0, degree)),
                    's' => root + (ScaleNote(keyRoot, isMinor, 0, degree + 6) - ScaleNote(keyRoot, isMinor, 0, degree)),
                    'u' => root + (ScaleNote(keyRoot, isMinor, 0, degree + 1) - ScaleNote(keyRoot, isMinor, 0, degree)),
                    'd' => root + (ScaleNote(keyRoot, isMinor, 0, degree - 1) - ScaleNote(keyRoot, isMinor, 0, degree)),
                    'a' => nextRoot - 1,
                    _ => null,
                };
                if (note is int number)
                {
                    double held = HeldSteps(cell, step);
                    notes.Add(Note((bar * 4.0) + (step * 0.25), held > 1 ? (held * 0.25) - 0.03 : 0.2, number, char.IsUpper(mark) ? 0.95 : 0.76));
                }
            }
        }

        return notes;
    }

    // Akkordtöne einer Stufe, eng um die Grundlage gelegt (weiche Stimmführung von Akkord zu Akkord).
    private static int[] Voicing(int keyRoot, bool isMinor, int degree, int baseNote, bool withSeventh)
    {
        int count = withSeventh ? 4 : 3;
        int[] tones = new int[count];
        for (int index = 0; index < count; index++)
        {
            tones[index] = FoldInto(ScaleNote(keyRoot, isMinor, octaveStart(baseNote), degree + (index * 2)), baseNote - 5, baseNote + 6);
        }

        Array.Sort(tones);
        return tones;
    }

    // Begleitung: x Akkord, X betont, b Basston, „-“ hält den Klang.
    private static List<NoteDefinition> Comp(int keyRoot, bool isMinor, int bars, string cells, string progression, int baseNote, bool withSeventh)
    {
        int[] degrees = Degrees(progression, isMinor);
        string[] patterns = Cells(cells);
        List<NoteDefinition> notes = [];
        for (int bar = 0; bar < bars; bar++)
        {
            int degree = degrees[bar % degrees.Length];
            int[] chord = Voicing(keyRoot, isMinor, degree, baseNote, withSeventh);
            int bassNote = FoldInto(ScaleNote(keyRoot, isMinor, octaveStart(baseNote) - 24, degree), baseNote - 27, baseNote - 16);
            string cell = patterns[bar % patterns.Length];
            for (int step = 0; step < Math.Min(16, cell.Length); step++)
            {
                char mark = cell[step];
                if (mark is not ('x' or 'X' or 'b'))
                {
                    continue;
                }

                double held = HeldSteps(cell, step);
                double length = held > 1 ? (held * 0.25) - 0.04 : 0.22;
                double start = (bar * 4.0) + (step * 0.25);
                if (mark == 'b')
                {
                    notes.Add(Note(start, Math.Max(length, 0.45), bassNote, 0.8));
                    continue;
                }

                double velocity = mark == 'X' ? 0.86 : 0.68;
                for (int tone = 0; tone < chord.Length; tone++)
                {
                    notes.Add(Note(start, length, chord[tone], velocity - (tone == chord.Length - 1 ? 0.0 : 0.05)));
                }
            }
        }

        return notes;
    }

    // Arpeggio: an jedem „x“ der nächste Ton aus der Reihenfolge (Ziffer = Akkordton, ab der Akkordgröße eine Oktave höher).
    private static List<NoteDefinition> Arp(int keyRoot, bool isMinor, int bars, string cells, string order, string progression, int baseNote, bool withSeventh, double gate)
    {
        int[] degrees = Degrees(progression, isMinor);
        string[] patterns = Cells(cells);
        List<NoteDefinition> notes = [];
        for (int bar = 0; bar < bars; bar++)
        {
            int[] chord = Voicing(keyRoot, isMinor, degrees[bar % degrees.Length], baseNote, withSeventh);
            string cell = patterns[bar % patterns.Length];
            int position = 0;
            for (int step = 0; step < Math.Min(16, cell.Length); step++)
            {
                if (cell[step] is not ('x' or 'X'))
                {
                    continue;
                }

                int index = order[position % order.Length] - '0';
                int note = chord[index % chord.Length] + (12 * (index / chord.Length));
                bool isAccent = position % 4 == 0;
                notes.Add(Note((bar * 4.0) + (step * 0.25), Math.Min(0.25 * gate, (bars * 4.0) - ((bar * 4.0) + (step * 0.25))), note, isAccent ? 0.84 : 0.62));
                position++;
            }
        }

        return notes;
    }

    // Fläche: ein weiter Akkord je Takt (oder halbem Takt), auf Wunsch mit einer ruhigen Oberstimme.
    private static List<NoteDefinition> Pad(int keyRoot, bool isMinor, int bars, string progression, int baseNote, bool withSeventh, bool isHalfBar, bool withTopLine)
    {
        int[] degrees = Degrees(progression, isMinor);
        List<NoteDefinition> notes = [];
        double chordBeats = isHalfBar ? 2.0 : 4.0;
        int chordCount = (int)(bars * 4.0 / chordBeats);
        for (int index = 0; index < chordCount; index++)
        {
            // Halbe Takte: der zweite Akkord eines Takts liegt eine Terz höher (Bewegung ohne neue Harmonie).
            int degree = degrees[(isHalfBar ? index / 2 : index) % degrees.Length] + (isHalfBar && index % 2 == 1 ? 2 : 0);
            int[] chord = Voicing(keyRoot, isMinor, degree, baseNote, withSeventh);
            double start = index * chordBeats;
            notes.Add(Note(start, chordBeats - 0.05, FoldInto(ScaleNote(keyRoot, isMinor, octaveStart(baseNote) - 24, degree), baseNote - 27, baseNote - 16), 0.62));
            foreach (int tone in chord)
            {
                notes.Add(Note(start, chordBeats - 0.05, tone, 0.6));
            }

            if (withTopLine)
            {
                notes.Add(Note(start + (chordBeats / 2.0), (chordBeats / 2.0) - 0.05, chord[index % chord.Length] + 12, 0.5));
            }
        }

        return notes;
    }

    // Melodie aus „Stufe/Länge“ (r = Pause, | nur zur Gliederung), Stufen der Tonleiter ab dem Grundton.
    private static List<NoteDefinition> Melody(int keyRoot, bool isMinor, string tokens, int baseNote)
    {
        List<NoteDefinition> notes = [];
        double position = 0.0;
        int tonic = FoldInto(octaveStart(baseNote) + keyRoot, baseNote - 5, baseNote + 6) - keyRoot;
        foreach (string token in tokens.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (token == "|")
            {
                continue;
            }

            int slash = token.IndexOf('/', StringComparison.Ordinal);
            double length = double.Parse(token[(slash + 1)..], CultureInfo.InvariantCulture);
            string degreeText = token[..slash];
            if (degreeText != "r")
            {
                int degree = int.Parse(degreeText, CultureInfo.InvariantCulture);
                notes.Add(Note(position, Math.Max(0.1, length - 0.04), ScaleNote(keyRoot, isMinor, tonic, degree), degree % 7 == 0 ? 0.82 : 0.72));
            }

            position += length;
        }

        return notes;
    }

    // Swing auf Achteln: Töne auf der „Und“ rücken nach hinten (0,167 = Triole).
    private static List<NoteDefinition> Swing8(List<NoteDefinition> notes, double amountBeats)
    {
        foreach (NoteDefinition note in notes)
        {
            double inBeat = note.StartBeat - Math.Floor(note.StartBeat);
            if (Math.Abs(inBeat - 0.5) < 1e-6)
            {
                note.StartBeat += amountBeats;
                note.LengthBeats = Math.Max(0.1, note.LengthBeats - amountBeats);
            }
        }

        return notes;
    }
}
