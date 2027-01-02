using System.Text.RegularExpressions;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Drums;
using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Dsp.Instruments.Keys;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Organ;
using AF.Mixer.Dsp.Instruments.Saw;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Export;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.Model.Interchange;

namespace AF.Mixer.ViewModels.Loops;

/// <summary>Art eines Loops (Kategorie im Browser).</summary>
public enum LoopCategory
{
    /// <summary>Schlagzeug.</summary>
    Drums,

    /// <summary>Percussion.</summary>
    Percussion,

    /// <summary>Bass.</summary>
    Bass,

    /// <summary>Tasten (Klavier, E-Piano, Clavinet).</summary>
    Keys,

    /// <summary>Orgel.</summary>
    Organ,

    /// <summary>Flächen.</summary>
    Pads,

    /// <summary>Melodien.</summary>
    Leads,

    /// <summary>Sequenzen und Arpeggios.</summary>
    Sequences,

    /// <summary>Synth-Riffs.</summary>
    Riffs,

    /// <summary>Eigene Dateien aus den Loop-Ordnern.</summary>
    User,
}

/// <summary>
/// Ein selbst erzeugter Loop: ein Muster, das AF.MIXER mit einem eingebauten Instrument im Tempo und in der Tonart des
/// Projekts rechnet – keine fremden Samples, keine Lizenzfragen.
/// </summary>
/// <param name="Identifier">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Category">Kategorie.</param>
/// <param name="InstrumentKind">Instrument.</param>
/// <param name="PresetIdentifier">Preset.</param>
/// <param name="Bars">Länge in Takten (4/4).</param>
/// <param name="CreateNotes">Noten für einen Durchlauf (Tonart: Grundton 0–11, Moll).</param>
/// <param name="Genre">Musikrichtung.</param>
/// <param name="SwingPercent">Swing der Sechzehntel (50 = gerade).</param>
public sealed record GeneratedLoopDefinition(
    string Identifier,
    LocalizedName Name,
    LoopCategory Category,
    InstrumentKind InstrumentKind,
    string PresetIdentifier,
    int Bars,
    Func<int, bool, List<NoteDefinition>> CreateNotes,
    LoopGenre Genre,
    double SwingPercent = 50.0)
{
    /// <summary>
    /// Eigene MIDI-Datei, aus der dieser Loop gelesen wurde (null: mitgeliefert). Ihre Noten bleiben, wie sie sind – sie
    /// werden nicht in die Tonart des Projekts gerückt.
    /// </summary>
    public string? SourceFilePath { get; init; }

    /// <summary>True für Loops ohne Tonart (Schlagzeug) und für eigene MIDI-Dateien (Tonart unbekannt, Noten unverändert).</summary>
    public bool IsKeyless => InstrumentKind.IsDrumKit() || SourceFilePath is not null;

    /// <summary>Länge in Schlägen.</summary>
    public double LengthBeats => Bars * 4.0;
}

/// <summary>Eine Loop-Datei aus einem eigenen Ordner, mit erkanntem Tempo und erkannter Tonart.</summary>
/// <param name="FilePath">Datei.</param>
/// <param name="TempoBeatsPerMinute">Tempo (aus dem Namen oder geschätzt).</param>
/// <param name="KeyRootPitchClass">Grundton aus dem Namen; null = unbekannt.</param>
/// <param name="IsMinor">Moll laut Namen.</param>
/// <param name="IsTempoEstimated">True, wenn das Tempo aus der Länge geschätzt wurde.</param>
public sealed record UserLoopFile(string FilePath, double TempoBeatsPerMinute, int? KeyRootPitchClass, bool IsMinor, bool IsTempoEstimated);

/// <summary>Die mitgelieferten Loop-Muster und das Rechnen in Tempo und Tonart.</summary>
public static partial class LoopLibrary
{
    private static readonly int[] MajorScale = [0, 2, 4, 5, 7, 9, 11];
    private static readonly int[] MinorScale = [0, 2, 3, 5, 7, 8, 10];
    private static readonly string[] AudioExtensions = [".wav", ".mp3", ".flac", ".aif", ".aiff", ".ogg", ".m4a"];

    // Hochzählen, wenn sich die Noten mitgelieferter Loops ändern: Sonst spielte der Zwischenspeicher die alten weiter.
    private const string CacheRevision = "r2";

    /// <summary>Ordner für gerechnete Loops (wird beim Speichern ins Projekt kopiert).</summary>
    public static string CacheFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AF.MIXER", "Loops");

    /// <summary>Alle mitgelieferten Muster.</summary>
    public static IReadOnlyList<GeneratedLoopDefinition> All { get; } =
    [
        new("drums.four-floor", new("Four on the Floor", "Four on the Floor"), LoopCategory.Drums, InstrumentKind.DrumMachine, DrumKitPresets.PunchyClub.Identifier, 1, (_, _) => FourOnTheFloor(), LoopGenre.House),
        new("drums.pop", new("Pop Beat", "Pop-Beat"), LoopCategory.Drums, InstrumentKind.DrumMachine, DrumKitPresets.ClassicAnalog.Identifier, 1, (_, _) => PopBeat(), LoopGenre.Pop),
        new("drums.boom-bap", new("Boom Bap", "Boom Bap"), LoopCategory.Drums, InstrumentKind.DrumMachine, DrumKitPresets.ClassicAnalog.Identifier, 2, (_, _) => BoomBap(), LoopGenre.HipHop),
        new("drums.half-time", new("Half-Time", "Half-Time"), LoopCategory.Drums, InstrumentKind.DrumMachine, DrumKitPresets.PunchyClub.Identifier, 1, (_, _) => HalfTime(), LoopGenre.Rock),
        new("drums.breakbeat", new("Breakbeat", "Breakbeat"), LoopCategory.Drums, InstrumentKind.DrumMachine, DrumKitPresets.ClassicAnalog.Identifier, 2, (_, _) => Breakbeat(), LoopGenre.Electro),
        new("drums.trap", new("Trap Hi-Hats", "Trap-Hi-Hats"), LoopCategory.Drums, InstrumentKind.DrumMachine, DrumKitPresets.DeepTrap.Identifier, 2, (_, _) => Trap(), LoopGenre.Trap),
        new("perc.toms", new("Toms & Cowbell", "Toms & Kuhglocke"), LoopCategory.Percussion, InstrumentKind.DrumMachine, DrumKitPresets.ClassicAnalog.Identifier, 1, (_, _) => TomsAndCowbell(), LoopGenre.Electro),
        new("perc.claps", new("Claps & Rim", "Claps & Rim"), LoopCategory.Percussion, InstrumentKind.DrumMachine, DrumKitPresets.PunchyClub.Identifier, 1, (_, _) => ClapsAndRim(), LoopGenre.House),
        new("bass.octave", new("Octave Pulse", "Oktav-Puls"), LoopCategory.Bass, InstrumentKind.MonoSynth, MonoSynthPresets.WarmBass.Identifier, 4, (root, minor) => OctaveBass(root, minor), LoopGenre.Pop),
        new("bass.sub", new("Sub Root", "Sub-Grundton"), LoopCategory.Bass, InstrumentKind.MonoSynth, MonoSynthPresets.SineSub.Identifier, 4, (root, minor) => SubBass(root, minor), LoopGenre.HipHop),
        new("bass.funk", new("Funk Groove", "Funk-Groove"), LoopCategory.Bass, InstrumentKind.MonoSynth, MonoSynthPresets.AcidBass.Identifier, 4, (root, minor) => FunkBass(root, minor), LoopGenre.Funk),
        new("bass.fm", new("FM Punch", "FM-Punch"), LoopCategory.Bass, InstrumentKind.FmSynth, FmPresets.PunchBass.Identifier, 4, (root, minor) => OctaveBass(root, minor), LoopGenre.SynthPop),
        new("keys.pop-chords", new("Pop Chords", "Pop-Akkorde"), LoopCategory.Keys, InstrumentKind.Keys, AfKeysPresets.BrightPop.Identifier, 4, (root, minor) => BlockChords(root, minor, 2.0), LoopGenre.Pop),
        new("keys.ballad-arp", new("Ballad Arpeggio", "Balladen-Arpeggio"), LoopCategory.Keys, InstrumentKind.Keys, AfKeysPresets.ConcertGrand.Identifier, 4, (root, minor) => Arpeggio(root, minor, 0.5, 60), LoopGenre.Pop),
        new("keys.ep-stabs", new("Offbeat Stabs", "Offbeat-Stabs"), LoopCategory.Keys, InstrumentKind.Keys, AfKeysPresets.ClassicTine.Identifier, 4, (root, minor) => OffbeatStabs(root, minor), LoopGenre.Reggae),
        new("keys.gospel", new("Gospel Comp", "Gospel-Begleitung"), LoopCategory.Organ, InstrumentKind.Organ, OrganPresets.FullGospel.Identifier, 4, (root, minor) => BlockChords(root, minor, 4.0), LoopGenre.Gospel),
        new("pad.huge", new("Huge Pad", "Riesen-Fläche"), LoopCategory.Pads, InstrumentKind.Supersaw, SawPresets.HugePadIdentifier, 4, (root, minor) => BlockChords(root, minor, 4.0), LoopGenre.Trance),
        new("pad.glass", new("Glass Pad", "Glas-Fläche"), LoopCategory.Pads, InstrumentKind.FmSynth, FmPresets.GlassPad.Identifier, 4, (root, minor) => BlockChords(root, minor, 4.0), LoopGenre.Ambient),
        new("lead.trance", new("Trance Pluck", "Trance-Pluck"), LoopCategory.Sequences, InstrumentKind.Supersaw, SawPresets.PluckIdentifier, 4, (root, minor) => Arpeggio(root, minor, 0.25, 72), LoopGenre.Trance),
        new("lead.bells", new("Crystal Bells", "Kristallglocken"), LoopCategory.Sequences, InstrumentKind.FmSynth, FmPresets.CrystalBells.Identifier, 4, (root, minor) => Arpeggio(root, minor, 0.5, 72), LoopGenre.Cinematic),
        new("lead.hook", new("Lead Hook", "Lead-Hook"), LoopCategory.Leads, InstrumentKind.MonoSynth, MonoSynthPresets.ClassicLead.Identifier, 2, (root, minor) => LeadHook(root, minor), LoopGenre.Pop),
        .. CreateFactoryLoops(),
        .. createRiffs(),
    ];

    /// <summary>Sucht ein Muster.</summary>
    public static GeneratedLoopDefinition? Find(string identifier) => All.FirstOrDefault(loop => loop.Identifier == identifier);

    /// <summary>Datei, in der ein Loop für Tempo und Tonart liegt (oder liegen wird).</summary>
    public static string CachePathFor(GeneratedLoopDefinition loop, double tempo, int keyRoot, bool isMinor)
    {
        ArgumentNullException.ThrowIfNull(loop);
        string keyPart = loop.IsKeyless ? "nokey" : keyRoot.ToString(CultureInfo.InvariantCulture) + (isMinor ? "m" : "M");
        return Path.Combine(CacheFolder, $"{loop.Identifier}_{tempo.ToString("0.##", CultureInfo.InvariantCulture)}_{keyPart}_{CacheRevision}.wav");
    }

    /// <summary>
    /// Rechnet einen Loop (nahtlos: Ausklänge des Endes am Anfang) und legt ihn im Zwischenspeicher ab. Liefert den
    /// Pfad. Läuft im aufrufenden (Hintergrund-)Thread; ist die Datei schon da, wird nichts gerechnet.
    /// </summary>
    public static string RenderToCache(GeneratedLoopDefinition loop, double tempo, int keyRoot, bool isMinor)
    {
        ArgumentNullException.ThrowIfNull(loop);
        string path = CachePathFor(loop, tempo, keyRoot, isMinor);
        if (File.Exists(path))
        {
            return path;
        }

        AudioSource rendered = Render(loop, tempo, keyRoot, isMinor);
        Directory.CreateDirectory(CacheFolder);
        WriteWave(rendered, path);
        return path;
    }

    /// <summary>Schreibt eine Quelle als Stereo-WAV (erst „.part“, dann umbenannt – nie eine halbe Datei am Ziel).</summary>
    public static void WriteWave(AudioSource source, string path)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(path);
        string temporaryPath = path + ".part";
        using (WaveFileWriter writer = new(temporaryPath, (int)source.SampleRate, 2))
        {
            float[] interleaved = new float[source.FrameCount * 2];
            for (int frameIndex = 0; frameIndex < source.FrameCount; frameIndex++)
            {
                interleaved[frameIndex * 2] = source.Left[frameIndex];
                interleaved[(frameIndex * 2) + 1] = source.Right[frameIndex];
            }

            writer.WriteInterleavedSamples(interleaved);
        }

        File.Move(temporaryPath, path, overwrite: true);
    }

    /// <summary>Rechnet einen Loop in den Speicher.</summary>
    public static AudioSource Render(GeneratedLoopDefinition loop, double tempo, int keyRoot, bool isMinor, int sampleRate = 48_000)
    {
        ArgumentNullException.ThrowIfNull(loop);
        List<NoteDefinition> notes = loop.CreateNotes(((keyRoot % 12) + 12) % 12, isMinor);
        TrackDefinition track = new()
        {
            Name = loop.Name.English,
            InstrumentKind = loop.InstrumentKind,
            PresetIdentifier = loop.PresetIdentifier,
            VolumeDecibels = -3.0,
        };
        for (int repeat = 0; repeat < 2; repeat++)
        {
            track.Clips.Add(new MidiClipDefinition
            {
                StartBeat = repeat * loop.LengthBeats,
                LengthBeats = loop.LengthBeats,
                SwingPercent = loop.SwingPercent,
                Notes = [.. notes.Select(note => note.Clone())],
            });
        }

        ProjectDocument project = new() { TempoBeatsPerMinute = tempo, KeyRootPitchClass = keyRoot, KeyIsMinor = isMinor };
        project.Tracks.Add(track);
        return OfflineRenderer.RenderLoop(project, loop.LengthBeats, sampleRate);
    }

    private static readonly string[] MidiExtensions = [".mid", ".midi", ".midi2"];

    /// <summary>True für Audiodateien, die als Clip auf eine Audiospur passen (WAV, MP3, FLAC, AIFF, OGG, M4A).</summary>
    public static bool IsAudioFile(string filePath)
    {
        ArgumentNullException.ThrowIfNull(filePath);
        return AudioExtensions.Contains(Path.GetExtension(filePath), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>True für MIDI-Dateien (.mid, .midi).</summary>
    public static bool IsMidiLoopFile(string filePath)
    {
        ArgumentNullException.ThrowIfNull(filePath);
        return MidiExtensions.Contains(Path.GetExtension(filePath), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Liest die MIDI-Dateien eines Ordners (mit Unterordnern) als MIDI-Loops; unlesbare werden übersprungen.</summary>
    public static IReadOnlyList<GeneratedLoopDefinition> ScanMidiFolder(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }

        List<GeneratedLoopDefinition> loops = [];
        try
        {
            foreach (string filePath in Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories))
            {
                if (MidiExtensions.Contains(Path.GetExtension(filePath), StringComparer.OrdinalIgnoreCase) && DescribeMidi(filePath) is { } loop)
                {
                    loops.Add(loop);
                    if (loops.Count >= 2_000)
                    {
                        break;
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Ordner nicht lesbar: was bis dahin gefunden wurde, bleibt.
        }

        return loops;
    }

    /// <summary>
    /// Beschreibt eine MIDI-Datei als Loop: alle Noten der Datei in einem Clip, Länge auf ganze Takte, gespielt mit dem
    /// Schlagzeug (reine Schlagzeug-Datei) bzw. dem Klavier. Null, wenn die Datei nicht lesbar ist oder keine Noten hat.
    /// </summary>
    /// <param name="filePath">Datei.</param>
    /// <param name="singleTrackOnly">True: nur Dateien mit genau einer Notenspur (mehrspurige sind ganze Stücke, kein Clip).</param>
    public static GeneratedLoopDefinition? DescribeMidi(string filePath, bool singleTrackOnly = false)
    {
        ArgumentNullException.ThrowIfNull(filePath);
        try
        {
            MidiImportResult file = MidiFileImport.Load(filePath);
            List<ImportedMidiTrack> tracks = [.. file.Tracks.Where(track => track.Notes.Count > 0)];
            if (tracks.Count == 0 || (singleTrackOnly && tracks.Count > 1))
            {
                return null;
            }

            List<NoteDefinition> notes = [.. tracks.SelectMany(track => track.Notes)
                .OrderBy(note => note.StartBeat).ThenBy(note => note.NoteNumber)
                .Select(note => new NoteDefinition { StartBeat = note.StartBeat, LengthBeats = note.LengthBeats, NoteNumber = note.NoteNumber, Velocity = note.Velocity })];
            double lastEnd = notes.Max(note => note.StartBeat + note.LengthBeats);
            int bars = Math.Max(1, (int)Math.Ceiling((lastEnd - 1e-6) / 4.0));
            InstrumentKind kind = tracks.All(track => track.IsDrums) ? InstrumentKind.DrumMachine : InstrumentKind.Keys;
            string name = Path.GetFileNameWithoutExtension(filePath);
            string stamp = (filePath.ToUpperInvariant() + "|" + File.GetLastWriteTimeUtc(filePath).Ticks.ToString(CultureInfo.InvariantCulture));
            string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(stamp)))[..16];
            return new GeneratedLoopDefinition(
                "usermidi-" + hash,
                new LocalizedName(name, name),
                LoopCategory.User,
                kind,
                InstrumentCatalog.Info(kind).DefaultPresetIdentifier,
                bars,
                (_, _) => [.. notes.Select(note => note.Clone())],
                LoopGenre.Pop)
            {
                SourceFilePath = filePath,
            };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or FormatException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Liest die Audiodateien eines Ordners (mit Unterordnern) als Loops.</summary>
    public static IReadOnlyList<UserLoopFile> ScanFolder(string folder, double projectTempo)
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }

        List<UserLoopFile> loops = [];
        try
        {
            foreach (string filePath in Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories))
            {
                if (!AudioExtensions.Contains(Path.GetExtension(filePath), StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                loops.Add(Describe(filePath, projectTempo));
                if (loops.Count >= 2_000)
                {
                    break;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Nicht lesbare Unterordner überspringen.
        }

        return loops;
    }

    /// <summary>Erkennt Tempo („92 BPM“, „92bpm“) und Tonart („Am“, „C#min“, „F_maj“) aus dem Dateinamen; ohne Tempo wird geschätzt.</summary>
    public static UserLoopFile Describe(string filePath, double projectTempo)
    {
        ArgumentNullException.ThrowIfNull(filePath);
        string name = Path.GetFileNameWithoutExtension(filePath);
        double tempo = 0;
        Match tempoMatch = TempoPattern().Match(name);
        if (tempoMatch.Success)
        {
            tempo = double.Parse(tempoMatch.Groups["bpm"].Value, CultureInfo.InvariantCulture);
        }

        int? keyRoot = null;
        bool isMinor = false;
        // Steht die Tonart hinter dem Tempo („Groove E-Piano - 92 BPM - Am“, so speichert AF.MIXER Clips als Loop), gilt sie –
        // sonst ein Buchstabe im Namen wie das „E“ in „E-Piano“. Ohne Tonart hinter dem Tempo: erste Fundstelle wie bisher.
        Match keyMatch = tempoMatch.Success ? KeyPattern().Match(name, tempoMatch.Index + tempoMatch.Length) : Match.Empty;
        if (!keyMatch.Success)
        {
            keyMatch = KeyPattern().Match(name);
        }

        if (keyMatch.Success)
        {
            keyRoot = PitchClassOf(keyMatch.Groups["root"].Value);
            string quality = keyMatch.Groups["quality"].Value;
            isMinor = quality == "m" || quality.StartsWith("min", StringComparison.OrdinalIgnoreCase);
        }

        bool isEstimated = tempo <= 0;
        if (isEstimated)
        {
            tempo = projectTempo;
        }

        return new UserLoopFile(filePath, tempo, keyRoot, isMinor, isEstimated);
    }

    /// <summary>
    /// Schätzt das Tempo aus der Länge: eine ganze Zahl von Takten (1, 2, 4, 8, 16) im Bereich 70–180 BPM, möglichst nah
    /// am Projekttempo.
    /// </summary>
    public static double EstimateTempo(double durationSeconds, double projectTempo)
    {
        double best = projectTempo;
        double bestDistance = double.MaxValue;
        foreach (int bars in new[] { 1, 2, 4, 8, 16 })
        {
            double tempo = bars * 4 * 60.0 / Math.Max(0.1, durationSeconds);
            while (tempo > 180)
            {
                tempo /= 2;
            }

            while (tempo < 70)
            {
                tempo *= 2;
            }

            double distance = Math.Abs(tempo - projectTempo);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = tempo;
            }
        }

        return Math.Round(best, 2);
    }

    private static int PitchClassOf(string noteName)
    {
        int pitchClass = char.ToUpperInvariant(noteName[0]) switch
        {
            'C' => 0,
            'D' => 2,
            'E' => 4,
            'F' => 5,
            'G' => 7,
            'A' => 9,
            _ => 11,
        };
        if (noteName.Length > 1)
        {
            pitchClass += noteName[1] == '#' ? 1 : noteName[1] == 'b' ? -1 : 0;
        }

        return ((pitchClass % 12) + 12) % 12;
    }

    [GeneratedRegex(@"(?<bpm>\d{2,3}(?:[.,]\d+)?)\s*-?\s*bpm", RegexOptions.IgnoreCase)]
    private static partial Regex TempoPattern();

    [GeneratedRegex(@"(?:^|[\s_\-\(\[])(?<root>[A-G][#b]?)(?<quality>m(?:in(?:or)?)?|maj(?:or)?|M)?(?=$|[\s_\-\)\]])")]
    private static partial Regex KeyPattern();

    // ===== Muster =====

    private static NoteDefinition Note(double start, double length, int number, double velocity) => new() { StartBeat = start, LengthBeats = length, NoteNumber = number, Velocity = velocity };

    private static int[] ScaleOf(bool isMinor) => isMinor ? MinorScale : MajorScale;

    // Pop-Folge: Dur I–V–vi–IV, Moll i–VI–III–VII (Stufen 0-basiert).
    private static int[] Progression(bool isMinor) => isMinor ? [0, 5, 2, 6] : [0, 4, 5, 3];

    private static int ScaleNote(int keyRoot, bool isMinor, int baseNote, int degree)
    {
        int[] scale = ScaleOf(isMinor);
        int octave = (int)Math.Floor(degree / 7.0);
        int step = ((degree % 7) + 7) % 7;
        return baseNote + keyRoot + scale[step] + (12 * octave);
    }

    private static int[] Chord(int keyRoot, bool isMinor, int baseNote, int degree)
        => [ScaleNote(keyRoot, isMinor, baseNote, degree), ScaleNote(keyRoot, isMinor, baseNote, degree + 2), ScaleNote(keyRoot, isMinor, baseNote, degree + 4)];

    private static List<NoteDefinition> FourOnTheFloor()
    {
        List<NoteDefinition> notes = [];
        for (int beat = 0; beat < 4; beat++)
        {
            notes.Add(Note(beat, 0.25, 36, 0.95));
            notes.Add(Note(beat + 0.5, 0.25, beat == 3 ? 46 : 42, 0.6));
            if (beat % 2 == 1)
            {
                notes.Add(Note(beat, 0.25, 39, 0.85));
            }
        }

        return notes;
    }

    private static List<NoteDefinition> PopBeat()
    {
        List<NoteDefinition> notes = [Note(0, 0.25, 36, 0.95), Note(2.5, 0.25, 36, 0.8), Note(1, 0.25, 38, 0.9), Note(3, 0.25, 38, 0.9)];
        for (int eighth = 0; eighth < 8; eighth++)
        {
            notes.Add(Note(eighth * 0.5, 0.25, 42, eighth % 2 == 0 ? 0.65 : 0.45));
        }

        return notes;
    }

    private static List<NoteDefinition> BoomBap()
    {
        List<NoteDefinition> notes = [];
        double swing = 0.08;
        for (int bar = 0; bar < 2; bar++)
        {
            double offset = bar * 4.0;
            notes.Add(Note(offset, 0.25, 36, 0.95));
            notes.Add(Note(offset + 1.75 + swing, 0.25, 36, 0.7));
            notes.Add(Note(offset + 2.5, 0.25, 36, bar == 0 ? 0.85 : 0.0));
            notes.Add(Note(offset + 1, 0.25, 38, 0.9));
            notes.Add(Note(offset + 3, 0.25, 38, 0.9));
            for (int eighth = 0; eighth < 8; eighth++)
            {
                notes.Add(Note(offset + (eighth * 0.5) + (eighth % 2 == 1 ? swing : 0), 0.2, 42, eighth % 2 == 0 ? 0.6 : 0.4));
            }
        }

        notes.RemoveAll(note => note.Velocity <= 0);
        return notes;
    }

    private static List<NoteDefinition> HalfTime()
    {
        List<NoteDefinition> notes = [Note(0, 0.25, 36, 0.95), Note(1.75, 0.25, 36, 0.7), Note(2, 0.25, 38, 0.95)];
        for (int sixteenth = 0; sixteenth < 16; sixteenth += 2)
        {
            notes.Add(Note(sixteenth * 0.25, 0.2, 42, sixteenth % 4 == 0 ? 0.6 : 0.45));
        }

        return notes;
    }

    private static List<NoteDefinition> Breakbeat()
    {
        List<NoteDefinition> notes = [];
        double[] kicks = [0, 1.75, 2.5, 4, 6.25, 6.75];
        double[] snares = [1, 3, 5, 7, 7.75];
        notes.AddRange(kicks.Select(beat => Note(beat, 0.25, 36, 0.9)));
        notes.AddRange(snares.Select(beat => Note(beat, 0.25, 38, beat % 1 == 0 ? 0.9 : 0.55)));
        for (int eighth = 0; eighth < 16; eighth++)
        {
            notes.Add(Note(eighth * 0.5, 0.2, eighth == 15 ? 46 : 42, 0.5));
        }

        return notes;
    }

    private static List<NoteDefinition> Trap()
    {
        List<NoteDefinition> notes = [Note(0, 0.5, 36, 0.95), Note(2.75, 0.5, 36, 0.8), Note(4.5, 0.5, 36, 0.85), Note(2, 0.25, 39, 0.9), Note(6, 0.25, 39, 0.9)];
        for (int step = 0; step < 32; step++)
        {
            double beat = step * 0.25;
            bool isRoll = step is 14 or 15 or 30 or 31;
            if (isRoll)
            {
                notes.Add(Note(beat, 0.08, 42, 0.5));
                notes.Add(Note(beat + 0.125, 0.08, 42, 0.45));
            }
            else
            {
                notes.Add(Note(beat, 0.1, 42, step % 2 == 0 ? 0.6 : 0.4));
            }
        }

        return notes;
    }

    private static List<NoteDefinition> TomsAndCowbell()
    {
        List<NoteDefinition> notes = [Note(0, 0.25, 41, 0.8), Note(0.75, 0.25, 45, 0.7), Note(1.5, 0.25, 48, 0.75), Note(2.5, 0.25, 45, 0.7), Note(3.25, 0.25, 41, 0.75)];
        for (int beat = 0; beat < 4; beat++)
        {
            notes.Add(Note(beat + 0.5, 0.2, 56, 0.55));
        }

        return notes;
    }

    private static List<NoteDefinition> ClapsAndRim()
    {
        List<NoteDefinition> notes = [Note(1, 0.25, 39, 0.85), Note(3, 0.25, 39, 0.85), Note(3.75, 0.25, 39, 0.5)];
        double[] rims = [0.75, 1.5, 2.25, 2.75];
        notes.AddRange(rims.Select(beat => Note(beat, 0.2, 37, 0.6)));
        return notes;
    }

    private static List<NoteDefinition> OctaveBass(int keyRoot, bool isMinor)
    {
        List<NoteDefinition> notes = [];
        int[] progression = Progression(isMinor);
        for (int bar = 0; bar < 4; bar++)
        {
            int root = ScaleNote(keyRoot, isMinor, 36, progression[bar]);
            for (int eighth = 0; eighth < 8; eighth++)
            {
                notes.Add(Note((bar * 4) + (eighth * 0.5), 0.4, eighth % 2 == 0 ? root : root + 12, eighth % 2 == 0 ? 0.85 : 0.7));
            }
        }

        return notes;
    }

    private static List<NoteDefinition> SubBass(int keyRoot, bool isMinor)
    {
        int[] progression = Progression(isMinor);
        return [.. Enumerable.Range(0, 4).Select(bar => Note(bar * 4, 3.9, ScaleNote(keyRoot, isMinor, 24, progression[bar]), 0.9))];
    }

    private static List<NoteDefinition> FunkBass(int keyRoot, bool isMinor)
    {
        List<NoteDefinition> notes = [];
        int[] progression = Progression(isMinor);
        double[] rhythm = [0, 0.75, 1.5, 2, 2.75, 3.5];
        int[] steps = [0, 0, 7, 0, 4, 2];
        for (int bar = 0; bar < 4; bar++)
        {
            for (int index = 0; index < rhythm.Length; index++)
            {
                notes.Add(Note((bar * 4) + rhythm[index], 0.3, ScaleNote(keyRoot, isMinor, 36, progression[bar] + steps[index]), index == 0 ? 0.9 : 0.7));
            }
        }

        return notes;
    }

    private static List<NoteDefinition> BlockChords(int keyRoot, bool isMinor, double chordBeats)
    {
        List<NoteDefinition> notes = [];
        int[] progression = Progression(isMinor);
        for (int bar = 0; bar < 4; bar++)
        {
            for (double beat = 0; beat < 4; beat += chordBeats)
            {
                foreach (int pitch in Chord(keyRoot, isMinor, 48, progression[bar]))
                {
                    notes.Add(Note((bar * 4) + beat, chordBeats - 0.1, pitch, 0.7));
                }
            }

            notes.Add(Note(bar * 4, chordBeats - 0.1, ScaleNote(keyRoot, isMinor, 36, progression[bar]), 0.6));
        }

        return notes;
    }

    private static List<NoteDefinition> Arpeggio(int keyRoot, bool isMinor, double stepBeats, int baseNote)
    {
        List<NoteDefinition> notes = [];
        int[] progression = Progression(isMinor);
        int[] pattern = [0, 1, 2, 3, 2, 1];
        for (int bar = 0; bar < 4; bar++)
        {
            int[] chord = Chord(keyRoot, isMinor, baseNote - 12, progression[bar]);
            int[] tones = [chord[0], chord[1], chord[2], chord[0] + 12];
            int stepCount = (int)Math.Round(4 / stepBeats);
            for (int step = 0; step < stepCount; step++)
            {
                notes.Add(Note((bar * 4) + (step * stepBeats), stepBeats * 0.9, tones[pattern[step % pattern.Length]], step % 4 == 0 ? 0.8 : 0.65));
            }
        }

        return notes;
    }

    private static List<NoteDefinition> OffbeatStabs(int keyRoot, bool isMinor)
    {
        List<NoteDefinition> notes = [];
        int[] progression = Progression(isMinor);
        for (int bar = 0; bar < 4; bar++)
        {
            for (int beat = 0; beat < 4; beat++)
            {
                foreach (int pitch in Chord(keyRoot, isMinor, 60, progression[bar]))
                {
                    notes.Add(Note((bar * 4) + beat + 0.5, 0.3, pitch, 0.65));
                }
            }
        }

        return notes;
    }

    private static List<NoteDefinition> LeadHook(int keyRoot, bool isMinor)
    {
        int[] degrees = [4, 2, 4, 5, 4, 2, 0, 1, 2, 4, 2, 1, 0];
        double[] starts = [0, 0.75, 1.5, 2, 3, 3.5, 4, 4.75, 5.5, 6, 6.75, 7.25, 7.5];
        double[] lengths = [0.5, 0.5, 0.5, 0.75, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.25, 0.5];
        return [.. degrees.Select((degree, index) => Note(starts[index], lengths[index], ScaleNote(keyRoot, isMinor, 72, degree), 0.8))];
    }
}
