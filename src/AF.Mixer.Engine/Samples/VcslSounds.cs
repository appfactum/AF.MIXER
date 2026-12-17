using System.Text.RegularExpressions;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Dsp.Sampling;

namespace AF.Mixer.Engine.Samples;

/// <summary>
/// Ein Klang des AF Sampler aus der VCSL: Ordner mit den Samples (ohne Unterordner), Versatz der Oktavzählung im
/// Dateinamen (die meisten VCSL-Instrumente zählen C3 = MIDI 60), Ausklang und Pegel.
/// </summary>
/// <param name="Identifier">Kennung („vcsl.upright“).</param>
/// <param name="Name">Name.</param>
/// <param name="Category">Kategorie im Klangmenü.</param>
/// <param name="Package">Paket der Bibliothek, das die Samples enthält.</param>
/// <param name="Folders">Ordner (relativ zur VCSL), deren WAV-Dateien die Zonen werden.</param>
/// <param name="OctaveShift">Halbtöne, die zur Note im Dateinamen (gezählt mit C4 = 60) addiert werden.</param>
/// <param name="ReleaseMilliseconds">Ausklang nach dem Loslassen.</param>
/// <param name="GainDecibels">Pegel (gleicht die Instrumente auf etwa −20 LUFS an).</param>
public sealed record VcslSamplerSound(
    string Identifier,
    LocalizedName Name,
    string Category,
    string Package,
    IReadOnlyList<string> Folders,
    int OctaveShift,
    double ReleaseMilliseconds,
    double GainDecibels);

/// <summary>Ein Pad eines VCSL-Kits: Note, Name, Pegel, Panorama, Choke-Gruppe und die Dateien je Anschlagsstufe (leise zuerst).</summary>
/// <param name="Note">MIDI-Note des Pads (36 … 99).</param>
/// <param name="Name">Name des Pads.</param>
/// <param name="LevelDecibels">Pegel.</param>
/// <param name="Pan">Panorama −1 … +1.</param>
/// <param name="ChokeGroup">Choke-Gruppe (0 = keine).</param>
/// <param name="Files">Dateien relativ zur VCSL, nach Anschlag aufsteigend.</param>
public sealed record VcslPad(int Note, string Name, double LevelDecibels, double Pan, int ChokeGroup, IReadOnlyList<string> Files);

/// <summary>Ein Kit für AF Pads aus der VCSL.</summary>
/// <param name="Identifier">Kennung („vcsl.pads.acoustic“).</param>
/// <param name="Name">Name.</param>
/// <param name="Package">Paket der Bibliothek.</param>
/// <param name="GainDecibels">Summenpegel des Kits (gleicht auf etwa −20 LUFS an).</param>
/// <param name="Pads">Belegte Pads.</param>
public sealed record VcslPadsKit(string Identifier, LocalizedName Name, string Package, double GainDecibels, IReadOnlyList<VcslPad> Pads);

/// <summary>
/// Klänge aus der Versilian Community Sample Library (VCSL, CC0): Klaviere, Mallets, Orchester- und Weltinstrumente für
/// den AF Sampler sowie zwei Kits für AF Pads. Sie erscheinen im Klangmenü, sobald ihr Paket geladen ist
/// (<see cref="VcslLibrary"/>). Projekte speichern die Samples als Bibliothekspfade („afmixer-library:vcsl/…“).
/// </summary>
public static partial class VcslSounds
{
    /// <summary>Kategorie der Tasteninstrumente.</summary>
    public const string KeysCategory = "VCSL Keys";

    /// <summary>Kategorie der Mallets und Glocken.</summary>
    public const string MalletsCategory = "VCSL Mallets";

    /// <summary>Kategorie der Orchester- und Weltinstrumente.</summary>
    public const string OrchestraCategory = "VCSL Orchestral & World";

    /// <summary>Kategorie der Kits von AF Pads.</summary>
    public const string PadsCategory = "VCSL Acoustic";

    /// <summary>Unterordner der VCSL im Bibliotheksordner.</summary>
    public const string LibraryFolder = "vcsl";

    private const string Upright = "Chordophones/Zithers/Upright Piano, Yamaha/";
    private const string Kawai = "Chordophones/Zithers/Grand Piano, Kawai/";
    private const string Steinway = "Chordophones/Zithers/Grand Piano, Steinway B/";
    private const string Struck = "Idiophones/Struck Idiophones/";
    private const string Membranes = "Membranophones/Struck Membranophones/";

    private static readonly Lazy<IReadOnlyList<VcslSamplerSound>> s_samplerSounds = new(createSamplerSounds);
    private static readonly Lazy<IReadOnlyList<VcslPadsKit>> s_padsKits = new(createPadsKits);

    /// <summary>Alle Sampler-Klänge (geladen oder nicht).</summary>
    public static IReadOnlyList<VcslSamplerSound> SamplerSounds => s_samplerSounds.Value;

    /// <summary>Alle Kits (geladen oder nicht).</summary>
    public static IReadOnlyList<VcslPadsKit> PadsKits => s_padsKits.Value;

    /// <summary>Ordner der VCSL (im Bibliotheksordner).</summary>
    public static string LibraryRoot => Path.Combine(LibrarySamplePaths.Root, LibraryFolder);

    /// <summary>True, wenn ein Paket vollständig geladen ist (Vermerk von <see cref="VcslLibrary"/>).</summary>
    public static bool IsPackageInstalled(string package) => File.Exists(VcslLibrary.MarkerPath(LibraryRoot, package));

    /// <summary>Meldet die Kits bei AF Pads an (einmal, von der Engine).</summary>
    public static void Register()
        => AF.Mixer.Dsp.Instruments.Pads.PadsKits.ExternalKit = identifier => FindPadsKit(identifier) is { } kit ? (AsPreset(kit), PadsCategory) : null;

    /// <summary>Sampler-Klang zu einer Kennung; null, wenn es keiner ist.</summary>
    public static VcslSamplerSound? FindSamplerSound(string? identifier)
        => string.IsNullOrEmpty(identifier) ? null : SamplerSounds.FirstOrDefault(sound => sound.Identifier == identifier);

    /// <summary>Kit zu einer Kennung; null, wenn es keins ist.</summary>
    public static VcslPadsKit? FindPadsKit(string? identifier)
        => string.IsNullOrEmpty(identifier) ? null : PadsKits.FirstOrDefault(kit => kit.Identifier == identifier);

    /// <summary>Sampler-Klänge, deren Paket geladen ist (für das Klangmenü).</summary>
    public static IEnumerable<VcslSamplerSound> InstalledSamplerSounds => SamplerSounds.Where(sound => IsPackageInstalled(sound.Package));

    /// <summary>Kits, deren Paket geladen ist (für das Klangmenü).</summary>
    public static IEnumerable<VcslPadsKit> InstalledPadsKits => PadsKits.Where(kit => IsPackageInstalled(kit.Package));

    /// <summary>Pfade (relativ zur VCSL), die ein Paket braucht: Ordner der Sampler-Klänge (mit „/“ am Ende) und Dateien der Kits.</summary>
    public static IReadOnlyList<string> PathsOf(string package)
        => [.. SamplerSounds.Where(sound => sound.Package == package).SelectMany(sound => sound.Folders).Select(folder => folder.TrimEnd('/') + "/")
            .Concat(PadsKits.Where(kit => kit.Package == package).SelectMany(kit => kit.Pads).SelectMany(pad => pad.Files))
            .Distinct(StringComparer.Ordinal)];

    /// <summary>
    /// Zonen eines Klangs aus den geladenen Dateien: Note aus dem Dateinamen, Anschlagsstufe aus „vl2“, „v3“, „mf“ oder
    /// „loud“, weitere Dateien derselben Note und Stufe werden Wechsel (Round-Robin). Zonen reichen bis zur Mitte zum
    /// Nachbarton. Ohne geladene Dateien bleibt der Klang leer.
    /// </summary>
    public static SamplerParameters CreateParameters(VcslSamplerSound sound)
    {
        ArgumentNullException.ThrowIfNull(sound);
        List<string> files = [];
        foreach (string folder in sound.Folders)
        {
            string directory = LibrarySamplePaths.Resolve(LibrarySamplePaths.Create(LibraryFolder + "/" + folder.TrimEnd('/')));
            if (Directory.Exists(directory))
            {
                files.AddRange(Directory.EnumerateFiles(directory, "*.wav").Select(path => folder.TrimEnd('/') + "/" + Path.GetFileName(path)));
            }
        }

        SamplerParameters parameters = BuildZones(files, sound.OctaveShift);
        parameters.Name = sound.Name.English;
        parameters.ReleaseMilliseconds = sound.ReleaseMilliseconds;
        foreach (SamplerZoneSettings zone in parameters.Zones)
        {
            zone.VolumeDecibels = sound.GainDecibels;
        }

        return parameters.Normalize();
    }

    /// <summary>Zonen aus Dateien (relativ zur VCSL); siehe <see cref="CreateParameters(VcslSamplerSound)"/>.</summary>
    public static SamplerParameters BuildZones(IReadOnlyList<string> relativeFiles, int octaveShift)
    {
        ArgumentNullException.ThrowIfNull(relativeFiles);
        List<(string File, int Note, int Velocity)> parsed = [];
        foreach (string file in relativeFiles.OrderBy(file => file, StringComparer.Ordinal))
        {
            if (ParseName(Path.GetFileNameWithoutExtension(file)) is ({ } note, int velocity))
            {
                parsed.Add((file, Math.Clamp(note + octaveShift, 0, 127), velocity));
            }
        }

        SamplerParameters parameters = new() { Mode = SamplerMode.Zones };
        List<int> velocitySteps = [.. parsed.Select(entry => entry.Velocity).Distinct().Order()];
        List<int> roots = [.. parsed.Select(entry => entry.Note).Distinct().Order()];
        for (int rootIndex = 0; rootIndex < roots.Count; rootIndex++)
        {
            int root = roots[rootIndex];
            int lowKey = rootIndex == 0 ? 0 : roots[rootIndex - 1] + ((root - roots[rootIndex - 1]) / 2) + 1;
            int highKey = rootIndex == roots.Count - 1 ? 127 : root + ((roots[rootIndex + 1] - root) / 2);
            List<IGrouping<int, (string File, int Note, int Velocity)>> layers = [.. parsed.Where(entry => entry.Note == root).GroupBy(entry => entry.Velocity).OrderBy(group => group.Key)];
            int lowVelocity = 1;
            for (int layerIndex = 0; layerIndex < layers.Count; layerIndex++)
            {
                // Obere Grenze aus der Stufe im ganzen Instrument, damit fehlende Stufen einzelner Töne keine Lücken lassen.
                int step = velocitySteps.IndexOf(layers[layerIndex].Key);
                int highVelocity = layerIndex == layers.Count - 1 ? 127 : (int)Math.Round(127.0 * (step + 1) / velocitySteps.Count);
                List<(string File, int Note, int Velocity)> takes = [.. layers[layerIndex]];
                for (int take = 0; take < takes.Count; take++)
                {
                    parameters.Zones.Add(new SamplerZoneSettings
                    {
                        Name = Path.GetFileNameWithoutExtension(takes[take].File),
                        FilePath = LibrarySamplePaths.Create(LibraryFolder + "/" + takes[take].File),
                        LowKey = lowKey,
                        HighKey = highKey,
                        RootKey = root,
                        LowVelocity = lowVelocity,
                        HighVelocity = Math.Max(lowVelocity, highVelocity),
                        SequenceLength = takes.Count,
                        SequencePosition = take + 1,
                    });
                }

                lowVelocity = Math.Min(127, Math.Max(lowVelocity, highVelocity) + 1);
            }
        }

        parameters.VelocitySensitivity = velocitySteps.Count > 1 ? 0.35 : 0.6;
        return parameters;
    }

    /// <summary>
    /// Note (gezählt mit C4 = 60) und Anschlagsstufe (0 = keine Angabe) aus einem VCSL-Dateinamen; null ohne Note.
    /// </summary>
    public static (int? Note, int Velocity) ParseName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        int? note = null;
        int velocity = 0;
        foreach (string token in name.Split(['_', ' '], StringSplitOptions.RemoveEmptyEntries))
        {
            if (note is null && NoteToken().Match(token) is { Success: true } noteMatch)
            {
                int pitchClass = "C D EF G A B".IndexOf(char.ToUpperInvariant(noteMatch.Groups[1].Value[0]));
                pitchClass += noteMatch.Groups[2].Value switch { "#" => 1, "b" => -1, _ => 0 };
                note = (12 * (int.Parse(noteMatch.Groups[3].Value, CultureInfo.InvariantCulture) + 1)) + pitchClass;
            }
            else if (VelocityToken().Match(token) is { Success: true } velocityMatch)
            {
                velocity = int.Parse(velocityMatch.Groups[1].Value, CultureInfo.InvariantCulture);
            }
            else if (DynamicToken().Match(token) is { Success: true } dynamicMatch)
            {
                velocity = dynamicMatch.Groups[1].Value switch
                {
                    "ppp" => 1,
                    "pp" => 2,
                    "p" or "soft" => 3,
                    "mp" => 4,
                    "mf" or "med" or "medium" => 5,
                    "f" => 6,
                    "ff" or "loud" => 7,
                    _ => 8,
                };
            }
        }

        return (note, velocity);
    }

    /// <summary>Kit für AF Pads: je Pad die Dateien als Anschlagsebenen (Bibliothekspfade).</summary>
    public static PadsParameters CreateParameters(VcslPadsKit kit)
    {
        ArgumentNullException.ThrowIfNull(kit);
        PadsParameters parameters = new() { Name = kit.Name.English, Category = PadsCategory, OutputGainDecibels = kit.GainDecibels };
        foreach (VcslPad pad in kit.Pads)
        {
            PadSettings settings = parameters.Pads[pad.Note - PadsParameters.FirstNote];
            settings.Name = pad.Name;
            settings.LevelDecibels = pad.LevelDecibels;
            settings.Pan = pad.Pan;
            settings.ChokeGroup = pad.ChokeGroup;
            settings.LayerMode = PadLayerMode.Velocity;
            int count = Math.Min(pad.Files.Count, PadsParameters.MaximumLayers);
            settings.Layers = [.. Enumerable.Range(0, count).Select(index => new PadLayerSettings
            {
                Source = PadLayerSource.File,
                FilePath = LibrarySamplePaths.Create(LibraryFolder + "/" + pad.Files[index]),
                VelocityLow = index == 0 ? 1 : (int)Math.Round(127.0 * index / count) + 1,
                VelocityHigh = index == count - 1 ? 127 : (int)Math.Round(127.0 * (index + 1) / count),
            })];
        }

        return parameters.Normalize();
    }

    /// <summary>Kit als Werks-Preset für das Klangmenü und die Instrumentfabrik.</summary>
    public static InstrumentPreset<PadsParameters> AsPreset(VcslPadsKit kit)
    {
        ArgumentNullException.ThrowIfNull(kit);
        return new InstrumentPreset<PadsParameters>(kit.Identifier, kit.Name, () => CreateParameters(kit));
    }

    [GeneratedRegex(@"^([A-Ga-g])([#b]?)(-?\d)$")]
    private static partial Regex NoteToken();

    [GeneratedRegex(@"^vl?(\d+)$")]
    private static partial Regex VelocityToken();

    [GeneratedRegex(@"^(ppp|pp|p|mp|mf|f|ff|fff|soft|med|medium|loud)\d*$")]
    private static partial Regex DynamicToken();

    // Die Sampler-Klänge. Versatz: gemessen mit einer Tonhöhenerkennung über alle Töne jedes Ordners.
    private static List<VcslSamplerSound> createSamplerSounds() =>
    [
        // ---- Klaviere & Tasten ----
        new("vcsl.upright-piano", new("Upright Piano", "Klavier (Upright)"), KeysCategory, VcslPackages.Keys, [Upright + "Sustains"], 12, 380.0, -8.3),
        new("vcsl.grand-kawai", new("Grand Piano", "Flügel"), KeysCategory, VcslPackages.Keys, [Kawai + "Sustains"], 12, 420.0, -2.2),
        new("vcsl.harpsichord", new("Harpsichord", "Cembalo"), KeysCategory, VcslPackages.Keys, ["Chordophones/Zithers/Harpsichord, Flemish/Sustains/Low"], 12, 260.0, 2.6),
        new("vcsl.fm-piano", new("TX81Z FM Piano", "TX81Z FM-Piano"), KeysCategory, VcslPackages.Keys, ["Electrophones/TX81Z/FM Piano"], 0, 300.0, 0.0),
        new("vcsl.clavisynth", new("TX81Z Clavisynth", "TX81Z Clavisynth"), KeysCategory, VcslPackages.Keys, ["Electrophones/TX81Z/Clavisynth"], 24, 200.0, -0.4),
        new("vcsl.concert-grand", new("Concert Grand (Steinway B)", "Konzertflügel (Steinway B)"), KeysCategory, VcslPackages.ConcertGrand, [Steinway + "NoSus"], 0, 420.0, -6.8),

        // ---- Mallets & Glocken ----
        new("vcsl.vibraphone", new("Vibraphone", "Vibraphon"), MalletsCategory, VcslPackages.Mallets, [Struck + "Vibraphone/Soft Mallets"], 12, 900.0, 0.8),
        new("vcsl.vibraphone-hard", new("Vibraphone (hard mallets)", "Vibraphon (harte Schlägel)"), MalletsCategory, VcslPackages.Mallets, [Struck + "Vibraphone/Hard Mallets"], 12, 900.0, -3.8),
        new("vcsl.marimba", new("Marimba", "Marimba"), MalletsCategory, VcslPackages.Mallets, [Struck + "Marimba"], 12, 500.0, 8.9),
        new("vcsl.xylophone", new("Xylophone", "Xylophon"), MalletsCategory, VcslPackages.Mallets, [Struck + "Xylophone/Medium Mallets"], 12, 300.0, -3.6),
        new("vcsl.glockenspiel", new("Glockenspiel", "Glockenspiel"), MalletsCategory, VcslPackages.Mallets, [Struck + "Glockenspiel"], 12, 900.0, 11.1),
        new("vcsl.tubular-bells", new("Tubular Bells", "Röhrenglocken"), MalletsCategory, VcslPackages.Mallets, [Struck + "Tubular Bells 1"], 12, 1_500.0, -10.4),
        new("vcsl.hand-chimes", new("Hand Chimes", "Handglocken"), MalletsCategory, VcslPackages.Mallets, [Struck + "Hand Chimes"], 12, 1_200.0, 2.5),
        new("vcsl.kalimba", new("Kalimba", "Kalimba"), MalletsCategory, VcslPackages.Mallets, ["Idiophones/Plucked Idiophones/Kalimba, Tanzania"], 12, 600.0, -10.8),
        new("vcsl.wine-glasses", new("Wine Glasses", "Weingläser"), MalletsCategory, VcslPackages.Mallets, ["Idiophones/Friction Idiophones/Wine Glasses/Sustains/Slow"], 12, 800.0, 14.0),

        // ---- Orchester & Welt ----
        new("vcsl.concert-harp", new("Concert Harp", "Konzertharfe"), OrchestraCategory, VcslPackages.Orchestra, ["Chordophones/Composite Chordophones/Concert Harp"], 0, 900.0, 3.2),
        new("vcsl.folk-harp", new("Folk Harp", "Volksharfe"), OrchestraCategory, VcslPackages.Orchestra, ["Chordophones/Composite Chordophones/Folk Harp"], 12, 800.0, -5.3),
        new("vcsl.tenor-sax", new("Tenor Saxophone", "Tenorsaxophon"), OrchestraCategory, VcslPackages.Orchestra, ["Aerophones/Reed Aerophones/Tenor Saxophone/Non-Vibrato"], 12, 180.0, -0.8),
        new("vcsl.alto-recorder", new("Alto Recorder", "Altblockflöte"), OrchestraCategory, VcslPackages.Orchestra, ["Aerophones/Edge-blown Aerophones/Baroque Alto Recorder/Sustain"], 12, 150.0, 14.0),
        new("vcsl.pipe-organ", new("Pipe Organ", "Pfeifenorgel"), OrchestraCategory, VcslPackages.Orchestra, ["Aerophones/Edge-blown Aerophones/Pipe Organ/Loud"], 12, 600.0, 7.7),
        new("vcsl.harmonica", new("Harmonica", "Mundharmonika"), OrchestraCategory, VcslPackages.Orchestra, ["Aerophones/Free Aerophones/Harmonica-Hohner-Super64/Sustains/Normal"], 12, 150.0, -7.0),
        new("vcsl.ocarina", new("Ocarina", "Okarina"), OrchestraCategory, VcslPackages.Orchestra, ["Aerophones/Edge-blown Aerophones/Ocarina, Typical/Sustains/Sus"], 12, 150.0, -2.7),
        new("vcsl.dan-tranh", new("Dan Tranh", "Đàn tranh"), OrchestraCategory, VcslPackages.Orchestra, ["Chordophones/Zithers/Dan Tranh/Normal"], 12, 700.0, 0.4),
        new("vcsl.strumstick", new("Strumstick", "Strumstick"), OrchestraCategory, VcslPackages.Orchestra, ["Chordophones/Composite Chordophones/Strumstick/Finger"], 12, 500.0, -1.8),
    ];

    // Die Kits: Bank A nach General MIDI (Kick 36, Snare 38, Hi-Hats 42/44/46 in Choke-Gruppe 1 …).
    private static List<VcslPadsKit> createPadsKits()
    {
        static VcslPad pad(int note, string name, double level, double pan, string folder, params string[] files)
            => new(note, name, level, pan, 0, [.. files.Select(file => folder + file)]);
        static VcslPad hat(int note, string name, double level, params string[] files)
            => new(note, name, level, 0.25, 1, [.. files.Select(file => Struck + "Hi-Hat Cymbal/" + file)]);
        const string Snare = Membranes + "Snare Drum, Modern 1/";
        const string Cymbal = Struck + "Suspended Cymbal 1/";
        return
        [
            new VcslPadsKit("vcsl.pads.acoustic", new("Acoustic Kit (VCSL)", "Akustik-Kit (VCSL)"), VcslPackages.Percussion, 10.5,
            [
                pad(36, "Kick", 0.0, 0.0, Membranes + "Bass Drum 1/", "BDrumNew_hit_v2_rr1_Sum.wav", "BDrumNew_hit_v3_rr1_Sum.wav", "BDrumNew_hit_v5_rr1_Sum.wav", "BDrumNew_hit_v7_rr1_Sum.wav"),
                pad(37, "Rim", -4.0, 0.1, Snare, "Snare2_stick_v1_rr1_Mid.wav"),
                pad(38, "Snare", -1.0, 0.05, Snare, "Snare2_HitSN_v3_rr1_Mid.wav", "Snare2_HitSN_v5_rr1_Mid.wav", "Snare2_HitSN_v6_rr1_Mid.wav", "Snare2_HitSN_v7_rr1_Mid.wav", "Snare2_HitSN_v9_rr1_Mid.wav"),
                pad(39, "Clap", -3.0, -0.05, Struck + "Claps/", "SoloClap_vl1.wav", "SoloClap_vl2.wav", "SoloClap_vl3.wav", "SoloClap_vl4.wav"),
                pad(40, "Snare 2", -2.0, 0.05, Membranes + "Snare Drum, Modern 2/", "Snare3M_HitSN_v2_rr1_Mid.wav", "Snare3M_HitSN_v3_rr1_Mid.wav", "Snare3M_HitSN_v4_rr1_Mid.wav", "Snare3M_HitSN_v5_rr1_Mid.wav"),
                pad(41, "Tom L", 0.0, -0.35, Membranes + "Tom 2/Stick/", "TomL_HitS_v2_rr1_Mid.wav", "TomL_HitS_v3_rr1_Mid.wav", "TomL_HitS_v4_rr1_Mid.wav"),
                hat(42, "HH C", -4.0, "HiHat_HitC_v1_rr1_Mid.wav", "HiHat_HitC_v2_rr1_Mid.wav", "HiHat_HitC_v3_rr1_Mid.wav", "HiHat_HitC_v4_rr1_Mid.wav"),
                pad(43, "Tom L2", 0.0, -0.25, Membranes + "Tom 2/Mallet/", "TomL_HitM_v2_rr1_Mid.wav", "TomL_HitM_v3_rr1_Mid.wav", "TomL_HitM_v4_rr1_Mid.wav"),
                hat(44, "HH P", -6.0, "HiHat_Close_rr1_Mid.wav"),
                pad(45, "Tom M", 0.0, 0.1, Membranes + "Tom 1/Mallet/", "TomH_HitM_v2_rr1_Mid.wav", "TomH_HitM_v3_rr1_Mid.wav", "TomH_HitM_v4_rr1_Mid.wav"),
                hat(46, "HH O", -5.0, "HiHat_HitO_rr1_Mid.wav"),
                pad(48, "Tom H", 0.0, 0.3, Membranes + "Tom 1/Stick/", "TomH_HitS_v2_rr1_Mid.wav", "TomH_HitS_v3_rr1_Mid.wav", "TomH_HitS_v4_rr1_Mid.wav"),
                pad(49, "Crash", -6.0, -0.3, Cymbal, "susCymb1_hit_pp1.wav", "susCymb1_hit_mp1.wav", "susCymb1_hit_f1.wav", "susCymb1_hit_fff1.wav"),
                pad(51, "Ride", -8.0, 0.3, Cymbal, "susCymb1_hit_stick_pp1.wav", "susCymb1_hit_stick_mp1.wav", "susCymb1_hit_stick_f1.wav"),
                pad(53, "Bell", -8.0, 0.3, Cymbal, "susCymb1_hit_bell_pp1.wav", "susCymb1_hit_bell_mf1.wav", "susCymb1_hit_bell_fff1.wav"),
                pad(54, "Tamb", -8.0, 0.2, Struck + "Tambourine 1/", "Tamb1_Hit_v1_rr1_Mid.wav", "Tamb1_Hit_v2_rr1_Mid.wav"),
                pad(56, "Cowbell", -9.0, -0.2, Struck + "Cowbells/", "Cowbell1_Hit_v2_rr1_Mid.wav", "Cowbell1_Hit_v3_rr1_Mid.wav", "Cowbell1_Hit_v4_rr1_Mid.wav"),
                pad(57, "Crash 2", -6.0, 0.3, Struck + "Clash Cymbals 1/", "cymbal_crash1_pp1.wav", "cymbal_crash1_mp1.wav", "cymbal_crash1_mf1.wav", "cymbal_crash1_ff2.wav"),
            ]),
            new VcslPadsKit("vcsl.pads.percussion", new("World Percussion (VCSL)", "Weltpercussion (VCSL)"), VcslPackages.Percussion, 7.1,
            [
                pad(36, "Cajon", 0.0, 0.0, Struck + "Cajon/", "Cajon_hit1_mp_rr1.wav", "Cajon_hit1_f_rr1.wav", "Cajon_hit1_fff_rr1.wav"),
                pad(37, "Cajon 2", -1.0, 0.1, Struck + "Cajon/", "Cajon_hit2_pp_rr1.wav", "Cajon_hit2_mp_rr1.wav", "Cajon_hit2_f_rr1.wav"),
                pad(38, "Cajon Slap", -1.0, 0.0, Struck + "Cajon/", "Cajon_hit3_p_rr1.wav", "Cajon_hit3_mp_rr1.wav", "Cajon_hit3_f_rr1.wav"),
                pad(39, "Clap", -3.0, -0.05, Struck + "Claps/", "Clap_rr1.wav"),
                pad(40, "Frame Drum", -1.0, -0.2, Membranes + "Frame Drum/", "HDrumL_Hit_v2_rr1_Sum.wav", "HDrumL_Hit_v3_rr1_Sum.wav"),
                pad(41, "Darbuka 1", -2.0, -0.3, Membranes + "Darbuka/", "Darbuka_1_hit_vl1_rr1.wav", "Darbuka_1_hit_vl2_rr1.wav"),
                pad(42, "Shaker", -8.0, 0.25, Struck + "Shaker, Small/", "Mid_ShakerHighFaster_Down_rr1.wav"),
                pad(43, "Darbuka 2", -2.0, -0.15, Membranes + "Darbuka/", "Darbuka_2_hit_vl1_rr1.wav", "Darbuka_2_hit_vl2_rr1.wav"),
                pad(44, "Shaker Up", -9.0, 0.25, Struck + "Shaker, Small/", "Mid_ShakerHighFaster_Up_rr1.wav"),
                pad(45, "Darbuka 3", -2.0, 0.0, Membranes + "Darbuka/", "Darbuka_3_hit_vl1_rr1.wav", "Darbuka_3_hit_vl2_rr1.wav"),
                pad(46, "Shaker Roll", -9.0, 0.25, Struck + "Shaker, Small/", "Mid_Shaker_Roll_Fast_rr1.wav"),
                pad(47, "Darbuka 4", -2.0, 0.15, Membranes + "Darbuka/", "Darbuka_4_hit_vl1_rr1.wav", "Darbuka_4_hit_vl2_rr1.wav"),
                pad(48, "Darbuka 5", -2.0, 0.3, Membranes + "Darbuka/", "Darbuka_5_hit_vl1_rr1.wav", "Darbuka_5_hit_vl2_rr1.wav"),
                pad(50, "Frame Hi", -1.0, 0.2, Membranes + "Frame Drum/", "HDrumS_Hit_v2_rr1_Sum.wav", "HDrumS_Hit_v3_rr1_Sum.wav"),
                pad(54, "Tamb", -8.0, 0.2, Struck + "Tambourine 1/", "Tamb1_Hit_v1_rr1_Mid.wav", "Tamb1_Hit_v2_rr1_Mid.wav"),
                pad(56, "Cowbell", -9.0, -0.2, Struck + "Cowbells/", "Cowbell1_Hit_v2_rr1_Mid.wav", "Cowbell1_Hit_v3_rr1_Mid.wav", "Cowbell1_Hit_v4_rr1_Mid.wav"),
                pad(58, "Vibraslap", -8.0, 0.0, Struck + "Vibraslap/Legacy/", "vibraslap_rr1.wav"),
                pad(60, "Bongo H", -2.0, 0.25, Membranes + "Bongos/", "BongoH_Hit1_v1_rr1_Mid.wav", "BongoH_Hit1_v2_rr1_Mid.wav", "BongoH_Hit1_v3_rr1_Mid.wav"),
                pad(61, "Bongo L", -2.0, 0.15, Membranes + "Bongos/", "BongoL_Hit1_v1_rr1_Mid.wav", "BongoL_Hit1_v2_rr1_Mid.wav", "BongoL_Hit1_v3_rr1_Mid.wav"),
                pad(62, "Conga Mute", -2.0, -0.1, Membranes + "Conga/", "Conga_HitFM_v1_rr1_Sum.wav", "Conga_HitFM_v2_rr1_Sum.wav"),
                pad(63, "Conga", -2.0, -0.15, Membranes + "Conga/", "Conga_HitN_v1_rr1_Sum.wav", "Conga_HitN_v2_rr1_Sum.wav", "Conga_HitN_v3_rr1_Sum.wav"),
                pad(64, "Tumba", -2.0, -0.25, Membranes + "Conga/", "Tumba_HitN_v1_rr1_Sum.wav", "Tumba_HitN_v2_rr1_Sum.wav", "Tumba_HitN_v3_rr1_Sum.wav", "Tumba_HitN_v4_rr1_Sum.wav"),
                pad(67, "Agogo H", -6.0, 0.3, Struck + "Agogo Bells/", "Agogo_High_v1_rr1_Mid.wav", "Agogo_High_v2_rr1_Mid.wav", "Agogo_High_v3_rr1_Mid.wav"),
                pad(68, "Agogo L", -6.0, 0.2, Struck + "Agogo Bells/", "Agogo_Low_v1_rr1_Mid.wav", "Agogo_Low_v2_rr1_Mid.wav"),
                pad(69, "Cabasa", -8.0, 0.3, Struck + "Cabasa/", "Cabasa1_Hit_rr1_Mid.wav"),
                pad(70, "Maracas", -8.0, -0.3, Struck + "Shaker, Small/", "Mid_Shaker_Slap_rr1.wav"),
                pad(73, "Guiro S", -6.0, -0.2, Struck + "Guiro/", "Guiro_Hit_rr1_Mid.wav"),
                pad(74, "Guiro L", -6.0, -0.2, Struck + "Guiro/", "Guiro_Med_rr1_Mid.wav"),
                pad(75, "Claves", -6.0, 0.2, Struck + "Claves/", "Claves1_Hit_v1_rr1_Mid.wav", "Claves1_Hit_v2_rr1_Mid.wav", "Claves1_Hit_v3_rr1_Mid.wav"),
                pad(76, "Wood H", -6.0, 0.25, Struck + "Woodblock/", "wood_click_pp_rr1.wav", "wood_click_mp.wav", "wood_click_f_rr1.wav", "wood_click_ff.wav"),
                pad(77, "Wood L", -6.0, 0.15, Struck + "Woodblock/", "wood_click3_vl1.wav", "wood_click3_vl2.wav"),
                pad(80, "Triangle M", -9.0, 0.35, Struck + "Triangles/", "Triangle1_HitM_v1_rr2_Mid.wav"),
                pad(81, "Triangle", -9.0, 0.35, Struck + "Triangles/", "Triangle1_Hit_v1_rr1_Mid.wav", "Triangle1_Hit_v2_rr1_Mid.wav"),
            ]),
        ];
    }
}
