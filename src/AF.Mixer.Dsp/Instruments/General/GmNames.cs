namespace AF.Mixer.Dsp.Instruments.General;

/// <summary>
/// Namen nach General MIDI: die 128 Klänge in 16 Gruppen zu je acht und die üblichen Schlagzeug-Sets (GS/GM2).
/// Die Namen der Bank selbst können abweichen; diese Liste gilt, wenn ein Klang nach seiner Nummer benannt wird.
/// </summary>
public static class GmNames
{
    /// <summary>Anzahl der Klanggruppen.</summary>
    public const int GroupCount = 16;

    private static readonly LocalizedName[] Programs =
    [
        new("Acoustic Grand Piano", "Flügel"),
        new("Bright Acoustic Piano", "Heller Flügel"),
        new("Electric Grand Piano", "E-Flügel"),
        new("Honky-tonk Piano", "Honky-Tonk"),
        new("Electric Piano 1", "E-Piano 1"),
        new("Electric Piano 2", "E-Piano 2"),
        new("Harpsichord", "Cembalo"),
        new("Clavinet", "Clavinet"),
        new("Celesta", "Celesta"),
        new("Glockenspiel", "Glockenspiel"),
        new("Music Box", "Spieluhr"),
        new("Vibraphone", "Vibraphon"),
        new("Marimba", "Marimba"),
        new("Xylophone", "Xylophon"),
        new("Tubular Bells", "Röhrenglocken"),
        new("Dulcimer", "Hackbrett"),
        new("Drawbar Organ", "Zugriegel-Orgel"),
        new("Percussive Organ", "Perkussive Orgel"),
        new("Rock Organ", "Rock-Orgel"),
        new("Church Organ", "Kirchenorgel"),
        new("Reed Organ", "Harmonium"),
        new("Accordion", "Akkordeon"),
        new("Harmonica", "Mundharmonika"),
        new("Tango Accordion", "Bandoneon"),
        new("Nylon Guitar", "Nylon-Gitarre"),
        new("Steel Guitar", "Stahlsaiten-Gitarre"),
        new("Jazz Guitar", "Jazz-Gitarre"),
        new("Clean Guitar", "Clean-Gitarre"),
        new("Muted Guitar", "Gedämpfte Gitarre"),
        new("Overdriven Guitar", "Overdrive-Gitarre"),
        new("Distortion Guitar", "Verzerrte Gitarre"),
        new("Guitar Harmonics", "Gitarren-Flageolett"),
        new("Acoustic Bass", "Kontrabass (gezupft)"),
        new("Finger Bass", "Finger-Bass"),
        new("Pick Bass", "Plektrum-Bass"),
        new("Fretless Bass", "Fretless-Bass"),
        new("Slap Bass 1", "Slap-Bass 1"),
        new("Slap Bass 2", "Slap-Bass 2"),
        new("Synth Bass 1", "Synth-Bass 1"),
        new("Synth Bass 2", "Synth-Bass 2"),
        new("Violin", "Violine"),
        new("Viola", "Viola"),
        new("Cello", "Cello"),
        new("Contrabass", "Kontrabass (gestrichen)"),
        new("Tremolo Strings", "Tremolo-Streicher"),
        new("Pizzicato Strings", "Pizzicato-Streicher"),
        new("Orchestral Harp", "Harfe"),
        new("Timpani", "Pauken"),
        new("String Ensemble 1", "Streicher-Ensemble 1"),
        new("String Ensemble 2", "Streicher-Ensemble 2"),
        new("Synth Strings 1", "Synth-Streicher 1"),
        new("Synth Strings 2", "Synth-Streicher 2"),
        new("Choir Aahs", "Chor Aah"),
        new("Voice Oohs", "Stimme Ooh"),
        new("Synth Voice", "Synth-Stimme"),
        new("Orchestra Hit", "Orchester-Hit"),
        new("Trumpet", "Trompete"),
        new("Trombone", "Posaune"),
        new("Tuba", "Tuba"),
        new("Muted Trumpet", "Gedämpfte Trompete"),
        new("French Horn", "Waldhorn"),
        new("Brass Section", "Bläsersatz"),
        new("Synth Brass 1", "Synth-Bläser 1"),
        new("Synth Brass 2", "Synth-Bläser 2"),
        new("Soprano Sax", "Sopransaxophon"),
        new("Alto Sax", "Altsaxophon"),
        new("Tenor Sax", "Tenorsaxophon"),
        new("Baritone Sax", "Baritonsaxophon"),
        new("Oboe", "Oboe"),
        new("English Horn", "Englischhorn"),
        new("Bassoon", "Fagott"),
        new("Clarinet", "Klarinette"),
        new("Piccolo", "Piccolo"),
        new("Flute", "Querflöte"),
        new("Recorder", "Blockflöte"),
        new("Pan Flute", "Panflöte"),
        new("Blown Bottle", "Flaschenton"),
        new("Shakuhachi", "Shakuhachi"),
        new("Whistle", "Pfeifen"),
        new("Ocarina", "Okarina"),
        new("Lead 1 (Square)", "Lead 1 (Rechteck)"),
        new("Lead 2 (Sawtooth)", "Lead 2 (Sägezahn)"),
        new("Lead 3 (Calliope)", "Lead 3 (Calliope)"),
        new("Lead 4 (Chiff)", "Lead 4 (Chiff)"),
        new("Lead 5 (Charang)", "Lead 5 (Charang)"),
        new("Lead 6 (Voice)", "Lead 6 (Stimme)"),
        new("Lead 7 (Fifths)", "Lead 7 (Quinten)"),
        new("Lead 8 (Bass + Lead)", "Lead 8 (Bass + Lead)"),
        new("Pad 1 (New Age)", "Pad 1 (New Age)"),
        new("Pad 2 (Warm)", "Pad 2 (Warm)"),
        new("Pad 3 (Polysynth)", "Pad 3 (Polysynth)"),
        new("Pad 4 (Choir)", "Pad 4 (Chor)"),
        new("Pad 5 (Bowed)", "Pad 5 (Gestrichen)"),
        new("Pad 6 (Metallic)", "Pad 6 (Metallisch)"),
        new("Pad 7 (Halo)", "Pad 7 (Halo)"),
        new("Pad 8 (Sweep)", "Pad 8 (Sweep)"),
        new("FX 1 (Rain)", "FX 1 (Regen)"),
        new("FX 2 (Soundtrack)", "FX 2 (Soundtrack)"),
        new("FX 3 (Crystal)", "FX 3 (Kristall)"),
        new("FX 4 (Atmosphere)", "FX 4 (Atmosphäre)"),
        new("FX 5 (Brightness)", "FX 5 (Helligkeit)"),
        new("FX 6 (Goblins)", "FX 6 (Kobolde)"),
        new("FX 7 (Echoes)", "FX 7 (Echos)"),
        new("FX 8 (Sci-Fi)", "FX 8 (Sci-Fi)"),
        new("Sitar", "Sitar"),
        new("Banjo", "Banjo"),
        new("Shamisen", "Shamisen"),
        new("Koto", "Koto"),
        new("Kalimba", "Kalimba"),
        new("Bagpipe", "Dudelsack"),
        new("Fiddle", "Fiedel"),
        new("Shanai", "Shanai"),
        new("Tinkle Bell", "Glöckchen"),
        new("Agogo", "Agogo"),
        new("Steel Drums", "Steel Drums"),
        new("Woodblock", "Holzblock"),
        new("Taiko Drum", "Taiko"),
        new("Melodic Tom", "Melodische Tom"),
        new("Synth Drum", "Synth-Drum"),
        new("Reverse Cymbal", "Rückwärts-Becken"),
        new("Guitar Fret Noise", "Saitenrutschen"),
        new("Breath Noise", "Atemgeräusch"),
        new("Seashore", "Meeresrauschen"),
        new("Bird Tweet", "Vogelgezwitscher"),
        new("Telephone Ring", "Telefon"),
        new("Helicopter", "Hubschrauber"),
        new("Applause", "Applaus"),
        new("Gunshot", "Schuss"),
    ];

    private static readonly LocalizedName[] Groups =
    [
        new("Piano", "Klaviere"),
        new("Chromatic Percussion", "Chromatische Percussion"),
        new("Organ", "Orgeln"),
        new("Guitar", "Gitarren"),
        new("Bass", "Bässe"),
        new("Strings", "Streicher"),
        new("Ensemble", "Ensemble"),
        new("Brass", "Blechbläser"),
        new("Reed", "Rohrblatt"),
        new("Pipe", "Flöten"),
        new("Synth Lead", "Synth Lead"),
        new("Synth Pad", "Synth Pad"),
        new("Synth Effects", "Synth-Effekte"),
        new("Ethnic", "Ethno"),
        new("Percussive", "Percussion"),
        new("Sound Effects", "Geräusche"),
    ];

    private static readonly (int Program, LocalizedName Name)[] Kits =
    [
        (0, new("Standard", "Standard")),
        (8, new("Room", "Room")),
        (16, new("Power", "Power")),
        (24, new("Electronic", "Electronic")),
        (25, new("Analog", "Analog")),
        (32, new("Jazz", "Jazz")),
        (40, new("Brush", "Brush")),
        (48, new("Orchestra", "Orchester")),
        (56, new("Sound Effects", "Effekte")),
    ];

    /// <summary>Name des Klangs mit der Programmnummer 0 … 127.</summary>
    public static LocalizedName Program(int program) => Programs[Math.Clamp(program, 0, 127)];

    /// <summary>Name der Klanggruppe 0 … 15.</summary>
    public static LocalizedName Group(int groupIndex) => Groups[Math.Clamp(groupIndex, 0, GroupCount - 1)];

    /// <summary>Gruppe eines Programms (je acht Programme bilden eine Gruppe).</summary>
    public static int GroupOf(int program) => Math.Clamp(program, 0, 127) / 8;

    /// <summary>Die üblichen Schlagzeug-Sets mit ihrer Programmnummer.</summary>
    public static IReadOnlyList<(int Program, LocalizedName Name)> DrumKits => Kits;

    /// <summary>Name eines Schlagzeug-Sets nach seiner Programmnummer; unbekannte Nummern heißen „Set n“.</summary>
    public static LocalizedName DrumKit(int program)
    {
        foreach ((int kitProgram, LocalizedName name) in Kits)
        {
            if (kitProgram == program)
            {
                return name;
            }
        }

        string number = (program + 1).ToString(CultureInfo.InvariantCulture);
        return new LocalizedName("Kit " + number, "Set " + number);
    }
}
