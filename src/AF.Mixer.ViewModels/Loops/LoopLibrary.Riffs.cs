using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Loops;

/// <summary>
/// Die mitgelieferten Synth-Riffs: eigene Melodien und Akkordfiguren im Stil der Achtziger und Neunziger, jede mit einem
/// passenden Klang. Sie werden wie alle Loops in Tempo und Tonart des Projekts gerechnet.
/// </summary>
public static partial class LoopLibrary
{
    private static List<GeneratedLoopDefinition> createRiffs() =>
    [
        new("riff.neon-fanfare", new("Neon Fanfare", "Neon-Fanfare"), LoopCategory.Riffs, InstrumentKind.Poly, "poly.obx-jump-brass", 4, (root, minor) => createRiffNotes(root, minor, 60, "0+2+5!/.75 r/.25 0+2+5'/.5 r/.5 1+3+5!/1.5 r/.5 | 0+3+5!/.75 r/.25 0+3+5'/.5 r/.5 1+4+6/1 2+4+7/1 | 0+2+5!/.75 r/.25 0+2+5'/.5 r/.5 3+5+8!/1.5 r/.5 | 2+4+7!/1 1+4+6/1 0+3+5/1 1+4+6'/.5 r/.5", "-9/2 -6/2 | -4/2 -3/1 -7/1 | -9/2 -6/2 | -7/1 -3/1 -4/1 -3/1"), LoopGenre.SynthPop),
        new("riff.chrome-skyline", new("Chrome Skyline", "Chrom-Skyline"), LoopCategory.Riffs, InstrumentKind.Supersaw, "saw.chords.brass", 4, (root, minor) => createRiffNotes(root, minor, 60, "0+2+4+7!/.75 0+2+4+7/.75 -1+1+3+8/.5 0+2+4+9/1.5 r/.5 | -2+0+2+9!/.75 -2+0+2+8/.75 -2+0+2+7/.5 -1+1+3+6/1.5 r/.5 | 0+2+4+7!/.75 0+2+4+7/.75 -1+1+3+8/.5 0+2+4+11/1.5 r/.5 | 3+5+7+10!/.75 3+5+7+9/.75 3+5+7+8/.5 1+4+6+8/1.5 r/.5"), LoopGenre.Rock),
        new("riff.plastic-hearts", new("Plastic Hearts", "Plastikherzen"), LoopCategory.Riffs, InstrumentKind.Poly, "poly.ju60-arp-lead", 4, (root, minor) => createRiffNotes(root, minor, 60, "4'/.5 7'/.5 r/.5 6'/.5 4'/.5 r/.5 2/1 | 3'/.5 5'/.5 r/.5 4'/.5 3'/.5 r/.5 1/1 | 2'/.5 4'/.5 r/.5 7'/.5 9'/.5 r/.5 8/1 | 6/.5 7'/.5 r/.5 4'/.5 5/.5 6/.5 r/1", "-7'/.5 -7'/.5 -7'/.5 -7'/.5 -7'/.5 -7'/.5 -7'/.5 -7'/.5 | -4'/.5 -4'/.5 -4'/.5 -4'/.5 -4'/.5 -4'/.5 -4'/.5 -4'/.5 | -9'/.5 -9'/.5 -9'/.5 -9'/.5 -9'/.5 -9'/.5 -9'/.5 -9'/.5 | -10'/.5 -10'/.5 -10'/.5 -10'/.5 -10'/.5 -10'/.5 -10'/.5 -10'/.5"), LoopGenre.SynthPop),
        new("riff.cold-circuit", new("Cold Circuit", "Kalter Schaltkreis"), LoopCategory.Riffs, InstrumentKind.MonoSynth, "mono.hollow-sequence", 2, (root, minor) => createRiffNotes(root, minor, 60, "0!'/.25 r/.25 0'/.25 0'/.25 2/.5 r/.25 -1'/.25 0'/.25 r/.25 4'/.25 r/.25 3/.5 2/.5 | 0!'/.25 r/.25 0'/.25 0'/.25 2/.5 r/.25 -1'/.25 -3/.75 -1/.75 r/.5"), LoopGenre.Electro),
        new("riff.window-seat", new("Window Seat", "Fensterplatz"), LoopCategory.Riffs, InstrumentKind.Wavetable, "wave.clav", 4, (root, minor) => createRiffNotes(root, minor, 60, "7!'/.5 4'/.5 5'/.5 4'/.5 2'/.5 4'/.5 1'/.5 2'/.5 | 7!'/.5 4'/.5 5'/.5 4'/.5 2'/.5 4'/.5 3'/.5 1'/.5 | 9!'/.5 7'/.5 8'/.5 7'/.5 5'/.5 7'/.5 4'/.5 5'/.5 | 3!'/.5 5'/.5 4'/.5 2'/.5 1'/.5 2'/.5 -1/.5 r/.5", "-7/3.5 r/.5 | -7/3.5 r/.5 | -9/3.5 r/.5 | -11/2 -10/1.5 r/.5"), LoopGenre.Electro),
        new("riff.coastal-italo", new("Coastal Italo", "Küsten-Italo"), LoopCategory.Riffs, InstrumentKind.Supersaw, "saw.bass.pulse", 4, (root, minor) => createRiffNotes(root, minor, 60, "0!'/.5 7'/.25 7'/.25 0'/.5 7'/.5 0'/.5 9'/.5 8'/.5 7'/.5 | -2!'/.5 5'/.25 5'/.25 -2'/.5 5'/.5 -2'/.5 7'/.5 5'/.5 4'/.5 | 2!'/.5 9'/.25 9'/.25 2'/.5 9'/.5 2'/.5 9'/.5 11'/.5 9'/.5 | -1!'/.5 6'/.25 6'/.25 -1'/.5 6'/.5 -1'/.5 8'/.5 6'/.5 3'/.5"), LoopGenre.Disco),
        new("riff.midnight-roadster", new("Midnight Roadster", "Mitternachts-Roadster"), LoopCategory.Riffs, InstrumentKind.Supersaw, "saw.pluck.short", 4, (root, minor) => createRiffNotes(root, minor, 60, "0!/.25 4'/.25 7'/.25 0!/.25 4'/.25 8'/.25 0!/.25 4'/.25 9'/.25 0!/.25 4'/.25 8'/.25 0!/.25 4'/.25 7'/.25 4'/.25 | -2!/.25 2'/.25 5'/.25 -2!/.25 2'/.25 7'/.25 -2!/.25 2'/.25 9'/.25 -2!/.25 2'/.25 7'/.25 -2!/.25 2'/.25 5'/.25 2'/.25 | 2!/.25 6'/.25 9'/.25 2!/.25 6'/.25 8'/.25 2!/.25 6'/.25 11'/.25 2!/.25 6'/.25 9'/.25 2!/.25 6'/.25 8'/.25 6'/.25 | -1!/.25 3'/.25 6'/.25 -1!/.25 3'/.25 8'/.25 -1!/.25 3'/.25 10'/.25 -1!/.25 3'/.25 8'/.25 -1!/.25 3'/.25 6'/.25 3'/.25"), LoopGenre.Disco),
        new("riff.warehouse-piano", new("Warehouse Piano", "Lagerhallen-Klavier"), LoopCategory.Riffs, InstrumentKind.Keys, "keys.rock-grand", 4, (root, minor) => createRiffNotes(root, minor, 60, "0+2+4+6!'/.75 0+2+4+6'/.75 0+2+4+6'/1 0+2+4+6'/.5 0+2+4+7/.75 r/.25 | r/.5 -2+0+2+4!'/.75 -2+0+2+4'/.75 -2+0+2+5/1 -2+0+2+4'/.5 -2+0+2+3'/.5 | -2+0+3+5!'/.75 -2+0+3+5'/.75 -2+0+3+5'/1 -2+0+3+5'/.5 -2+0+3+7/.75 r/.25 | r/.5 -1+1+3+4!'/.75 -1+1+3+4'/.75 -1+1+4+6/1 -1+1+3+4'/.5 -1+1+3+5'/.5", "-7/1.5 r/2.5 | -9/1.5 r/2.5 | -11/1.5 r/2.5 | -10/1.5 r/2.5"), LoopGenre.House),
        new("riff.basement-steps", new("Basement Steps", "Kellertreppe"), LoopCategory.Riffs, InstrumentKind.Poly, "poly.ju60-organ-keys", 2, (root, minor) => createRiffNotes(root, minor, 60, "0!'/.5 r/.25 0'/.25 4'/.5 r/.25 2'/.25 3'/.5 r/.25 -1'/.5 r/.25 0'/.25 r/.25 | 0!'/.5 r/.25 0'/.25 6'/.5 r/.25 4'/.25 3'/.25 4'/.25 2'/.5 r/.5 -1'/.25 -3'/.25"), LoopGenre.House),
        new("riff.daybreak-anthem", new("Daybreak Anthem", "Tagesanbruch"), LoopCategory.Riffs, InstrumentKind.Supersaw, "saw.lead.anthem", 4, (root, minor) => createRiffNotes(root, minor, 60, "4!/.75 4/.75 7/.5 6/.75 4/.75 2/.5 | 5!/.75 5/.75 7/.5 5/.75 4/.75 2/.5 | 6!/.75 6/.75 9/.5 8/.75 7/.75 6/.5 | 8!/.75 6/.75 5/.5 6/.5 5/.5 3/.5 1/.5", "0/4 | -2/4 | 2/4 | -1/4"), LoopGenre.Trance),
        new("riff.rubber-strut", new("Rubber Strut", "Gummigang"), LoopCategory.Riffs, InstrumentKind.Keys, "keys.funk-clav", 2, (root, minor) => createRiffNotes(root, minor, 55, "-7!/.25 r/.25 0'/.25 -1'/.25 r/.25 0'/.25 r/.25 2'/.25 3!/.25 2'/.25 0'/.25 r/.25 -1'/.25 r/.25 -3'/.25 -1'/.25 | -7!/.25 r/.25 0'/.25 r/.25 2'/.25 3'/.25 r/.25 4!/.25 r/.25 3'/.25 2'/.25 0'/.25 r/.25 -1'/.25 0'/.25 r/.25"), LoopGenre.Funk),
        new("riff.velvet-glide", new("Velvet Glide", "Samtgleiter"), LoopCategory.Riffs, InstrumentKind.MonoSynth, "mono.glide-lead", 4, (root, minor) => createRiffNotes(root, minor, 72, "4!/1.5 3/.25 4/.25 6/1 4/.5 3/.5 | 2/1.5 1/.25 2/.25 0/1.5 r/.5 | 4!/1.5 3/.25 4/.25 7/1 6/.5 4/.5 | 5/.75 4/.75 3/.5 4/1.5 r/.5"), LoopGenre.HipHop),
        new("riff.glass-arcade", new("Glass Arcade", "Glasarkade"), LoopCategory.Riffs, InstrumentKind.Poly, "poly.jp8-bell-keys", 4, (root, minor) => createRiffNotes(root, minor, 60, "4!/.5 7/.5 8/.5 4/1 5/.5 4/.5 2/.5 | 1/.5 4/.5 5/.5 2/1.5 r/1 | 4!/.5 7/.5 8/.5 9/1 8/.5 7/.5 5/.5 | 4/.5 5/.5 2/.5 1/1.5 r/1", "-7/4 | -4/4 | -9/4 | -10/4"), LoopGenre.Pop),
        new("riff.arena-stab", new("Arena Stab", "Arena-Stab"), LoopCategory.Riffs, InstrumentKind.Poly, "poly.obx-poly-stab", 2, (root, minor) => createRiffNotes(root, minor, 60, "0+4+7!'/.5 r/.5 0+4+7'/.5 -1+3+6'/.5 r/.5 -2+2+5!/1 r/.5 | -2+2+5'/.5 r/.5 -1+3+6'/.5 r/.5 2+6+9!/.75 -1+3+6/1.25"), LoopGenre.Rock),
        new("riff.satellite-steps", new("Satellite Steps", "Satellitenschritte"), LoopCategory.Riffs, InstrumentKind.Wavetable, "wave.mallet", 4, (root, minor) => createRiffNotes(root, minor, 60, "0!/.75 4/.75 7/.75 5/.75 2!/.75 4/.75 8/.75 7/.75 4!/.75 -1/.75 3/.75 6/.75 5!/.75 3/.75 2/.75 4/.75 1!/.75 2/.75 0/.75 -1/.75 r/1"), LoopGenre.Cinematic),
        new("riff.broken-cassette", new("Broken Cassette", "Kaputte Kassette"), LoopCategory.Riffs, InstrumentKind.Poly, "poly.juno60-mellow-piano", 4, (root, minor) => createRiffNotes(root, minor, 60, "0+2+4+6!/1.5 r/.5 4/.5 6/.5 8/1 | -2+0+2+4/1.5 r/.5 2/.5 4/.5 5/1 | -4+-2+0+2!/1.5 r/.5 7/.5 5/.5 4/1 | -3+-1+1+3/1.5 r/.5 4/.25 3/.25 1/.5 -1/1"), LoopGenre.LoFi),
        new("riff.acid-postman", new("Acid Postman", "Acid-Postbote"), LoopCategory.Riffs, InstrumentKind.MonoSynth, "mono.acid-bass", 2, (root, minor) => createRiffNotes(root, minor, 48, "0!'/.25 0'/.25 7'/.25 r/.25 2'/.25 0!'/.25 r/.25 6'/.25 7!/.25 r/.25 0'/.25 1'/.25 0!'/.25 r/.25 3'/.25 2'/.25 | 0!'/.25 0'/.25 7'/.25 r/.25 2'/.25 0!'/.25 r/.25 4'/.25 3!/.25 r/.25 -1'/.25 0'/.25 0!'/.25 7'/.25 6'/.25 -1'/.25"), LoopGenre.Techno),
        new("riff.harbour-lights", new("Harbour Lights", "Hafenlichter"), LoopCategory.Riffs, InstrumentKind.Poly, "poly.jp8-stab-brass", 4, (root, minor) => createRiffNotes(root, minor, 55, "r/.5 1+3+5+7!'/.5 r/.25 1+3+5+7/.75 1+3+5+8'/.5 r/.5 1+3+5+7'/.5 r/.5 | r/.5 1+3+4+6!'/.5 r/.25 1+3+4+6/.75 4'/.25 5'/.25 6'/.25 8'/.25 9/1 | r/.5 2+4+6+8!'/.5 r/.25 2+4+6+8/.75 2+4+6+9'/.5 r/.5 2+4+6+8'/.5 r/.5 | r/.5 0+2+5+7!'/.5 r/.25 0+2+5+7/.75 7'/.25 6'/.25 4'/.25 2'/.25 4/1"), LoopGenre.Disco),
        new("riff.sawtooth-parade", new("Sawtooth Parade", "Sägezahn-Parade"), LoopCategory.Riffs, InstrumentKind.Supersaw, "saw.lead.festival", 4, (root, minor) => createRiffNotes(root, minor, 60, "0!'/.5 r/.25 0'/.25 2'/.5 0'/.5 4!/.5 r/.25 3'/.25 2'/.5 0'/.5 | -2!'/.5 r/.25 -2'/.25 2'/.5 -2'/.5 5!/.5 r/.25 4'/.25 2'/.5 1'/.5 | 0!'/.5 r/.25 0'/.25 2'/.5 0'/.5 4!/.5 r/.25 3'/.25 7'/.5 6'/.5 | 3!/.75 2/.75 -1/.5 1/.75 -1/.75 r/.5"), LoopGenre.House),
        new("riff.analog-cathedral", new("Analog Cathedral", "Analoge Kathedrale"), LoopCategory.Riffs, InstrumentKind.Poly, "poly.juno60-fanfare-brass", 4, (root, minor) => createRiffNotes(root, minor, 60, "0+2+4+7!/1.5 0+3+4+7/.5 0+2+4+7/2 | -1+1+3+6!/1.5 -1+2+3+6/.5 -1+1+3+6/2 | -2+0+2+5!/1.5 -2+0+3+5/.5 -2+0+2+5/2 | -3+-1+1+4!/1.5 -3+0+1+4/.5 -3+-1+1+4/1.5 r/.5", "-7/4 | -8/4 | -9/4 | -10/4"), LoopGenre.Cinematic),
    ];

    // Riff aus einer oder mehreren Stimmen, die gleichzeitig laufen. Jede Stimme besteht aus „Töne/Länge“: Stufen der
    // Tonleiter ab dem Grundton, mit „+“ zum Akkord verbunden, „r“ ist eine Pause, „|“ gliedert nur. „!“ betont, „'“ spielt kurz.
    private static List<NoteDefinition> createRiffNotes(int keyRoot, bool isMinor, int baseNote, params ReadOnlySpan<string> voices)
    {
        int tonic = FoldInto(octaveStart(baseNote) + keyRoot, baseNote - 5, baseNote + 6) - keyRoot;
        List<NoteDefinition> notes = [];
        foreach (string voice in voices)
        {
            double position = 0.0;
            foreach (string token in voice.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (token == "|")
                {
                    continue;
                }

                int slash = token.IndexOf('/', StringComparison.Ordinal);
                double length = double.Parse(token[(slash + 1)..], CultureInfo.InvariantCulture);
                string tones = token[..slash];
                if (tones != "r")
                {
                    double held = tones.Contains('\'', StringComparison.Ordinal) ? length * 0.55 : length - 0.03;
                    double velocity = tones.Contains('!', StringComparison.Ordinal) ? 0.92 : 0.72;
                    foreach (string tone in tones.TrimEnd('!', '\'').Split('+'))
                    {
                        int degree = int.Parse(tone, CultureInfo.InvariantCulture);
                        notes.Add(Note(position, held, ScaleNote(keyRoot, isMinor, tonic, degree), velocity));
                    }
                }

                position += length;
            }
        }

        return notes;
    }
}
