using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Drums;
using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Dsp.Instruments.General;
using AF.Mixer.Dsp.Instruments.Keys;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Organ;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Dsp.Instruments.Rack;
using AF.Mixer.Dsp.Instruments.Saw;
using AF.Mixer.Dsp.Instruments.Materia;
using AF.Mixer.Dsp.Instruments.Vectors;
using AF.Mixer.Dsp.Instruments.Nebula;
using AF.Mixer.Dsp.Instruments.Prisma;
using AF.Mixer.Dsp.Instruments.Swarm;
using AF.Mixer.Dsp.Instruments.Wave;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Playback;

/// <summary>Ein Instrumenttyp im Katalog.</summary>
/// <param name="Kind">Art.</param>
/// <param name="Name">Name in beiden Sprachen.</param>
/// <param name="DefaultPresetIdentifier">Preset für neue Spuren.</param>
/// <param name="DefaultColorToken">Spurfarbe für neue Spuren.</param>
/// <param name="SoundFileKind">Welche Sound-Dateien das Instrument laden kann.</param>
public sealed record InstrumentKindInfo(InstrumentKind Kind, LocalizedName Name, string DefaultPresetIdentifier, string DefaultColorToken, SoundFileKind SoundFileKind);

/// <summary>Ein Preset im Katalog.</summary>
/// <param name="Kind">Instrument.</param>
/// <param name="Identifier">Bezeichner.</param>
/// <param name="Name">Name in beiden Sprachen.</param>
/// <param name="Category">Gruppe im Klangmenü (z. B. die DX7-Bank); null = keine Gruppen.</param>
public sealed record InstrumentPresetInfo(InstrumentKind Kind, string Identifier, LocalizedName Name, string? Category = null);

/// <summary>Ladbare Sound-Dateien.</summary>
public enum SoundFileKind
{
    /// <summary>Keine.</summary>
    None,

    /// <summary>DX7-SysEx (.syx).</summary>
    Dx7Sysex,

    /// <summary>Sample-Bibliotheken (.sf2, .sfz, .wav).</summary>
    SampleLibrary,

    /// <summary>WAV-Wavetable oder Audio für eine neue Tabelle (AF Wave).</summary>
    Wavetable,

    /// <summary>Klangbank für AF GMSynth (.sf2, .sf3, .dls).</summary>
    SoundBank,
}

/// <summary>Alle mitgelieferten Instrumente und ihre Presets – für Menüs und neue Spuren.</summary>
public static class InstrumentCatalog
{
    /// <summary>Instrumente in der Reihenfolge der Menüs.</summary>
    public static IReadOnlyList<InstrumentKindInfo> Kinds { get; } =
    [
        new(InstrumentKind.Keys, new("AF Keys", "AF Keys"), AfKeysPresets.ConcertGrand.Identifier, "track-blue", SoundFileKind.None),
        new(InstrumentKind.Organ, new("AF Organ", "AF Organ"), OrganPresets.JazzPercussion.Identifier, "track-amber", SoundFileKind.None),
        new(InstrumentKind.MonoSynth, new("AF Mono", "AF Mono"), MonoSynthPresets.WarmBass.Identifier, "track-green", SoundFileKind.None),
        new(InstrumentKind.Wavetable, new("AF Wave", "AF Wave"), WavePresets.DefaultIdentifier, "track-violet", SoundFileKind.None),
        new(InstrumentKind.Poly, new("AF Poly", "AF Poly"), PolyPresets.DefaultIdentifier, "track-teal", SoundFileKind.None),
        new(InstrumentKind.Supersaw, new("AF Saw", "AF Saw"), SawPresets.DefaultIdentifier, "track-violet", SoundFileKind.None),
        new(InstrumentKind.Swarm, new("AF Swarm", "AF Schwarm"), SwarmPresets.DefaultIdentifier, "track-amber", SoundFileKind.None),
        new(InstrumentKind.Materia, new("AF Materia", "AF Materia"), MateriaPresets.DefaultIdentifier, "track-orange", SoundFileKind.None),
        new(InstrumentKind.Vector, new("AF Vector", "AF Vector"), VectorPresets.DefaultIdentifier, "track-blue", SoundFileKind.None),
        new(InstrumentKind.Nebula, new("AF Nebula", "AF Nebula"), NebulaPresets.DefaultIdentifier, "track-blue", SoundFileKind.None),
        new(InstrumentKind.Prisma, new("AF Prisma", "AF Prisma"), PrismaPresets.DefaultIdentifier, "track-blue", SoundFileKind.None),
        new(InstrumentKind.Rack, new("AF.Rack", "AF.Rack"), RackPresets.DefaultIdentifier, "track-green", SoundFileKind.None),
        new(InstrumentKind.FmSynth, new("FM Synth", "FM-Synth"), FmPresets.TineElectricPiano.Identifier, "track-violet", SoundFileKind.Dx7Sysex),
        new(InstrumentKind.Pads, new("AF Pads", "AF Pads"), PadsKits.DefaultIdentifier, "track-red", SoundFileKind.None),
        new(InstrumentKind.DrumMachine, new("Drum Machine", "Drum-Machine"), DrumKitPresets.PunchyClub.Identifier, "track-red", SoundFileKind.None),
        new(InstrumentKind.Sampler, new("AF Sampler", "AF Sampler"), string.Empty, "track-orange", SoundFileKind.SampleLibrary),
        new(InstrumentKind.GmSynth, new("AF GMSynth", "AF GMSynth"), GmSynthSerializer.Identifier(0, 0, false), "track-teal", SoundFileKind.None),
    ];

    /// <summary>Audiospur (keine Klangerzeugung, spielt Aufnahmen und Loops).</summary>
    public static InstrumentKindInfo AudioTrackInfo { get; } = new(InstrumentKind.Audio, new("Audio", "Audio"), string.Empty, "track-blue", SoundFileKind.None);

    /// <summary>Instrument-Plugin (VST3/CLAP).</summary>
    public static InstrumentKindInfo PluginInfo { get; } = new(InstrumentKind.Plugin, new("Plug-in", "Plugin"), string.Empty, "track-violet", SoundFileKind.None);

    /// <summary>Name eines Instrument-Plugins zum Schlüssel (von der Plugin-Anbindung gesetzt).</summary>
    public static Func<string, string?>? PluginNameResolver { get; set; }

    /// <summary>Angaben zu einem Instrument (auch zur Audiospur und zu Plugins).</summary>
    public static InstrumentKindInfo Info(InstrumentKind kind) => kind switch
    {
        InstrumentKind.Audio => AudioTrackInfo,
        InstrumentKind.Plugin => PluginInfo,
        _ => Kinds.First(kindInfo => kindInfo.Kind == kind),
    };

    /// <summary>Werks-Presets eines Instruments.</summary>
    public static IReadOnlyList<InstrumentPresetInfo> PresetsFor(InstrumentKind kind) => kind switch
    {
        InstrumentKind.MonoSynth => [.. MonoSynthPresets.All.Select(preset => new InstrumentPresetInfo(kind, preset.Identifier, preset.Name, preset.Category))],
        InstrumentKind.FmSynth => FmPresetInfos,
        InstrumentKind.DrumMachine => [.. DrumKitPresets.All.Select(preset => new InstrumentPresetInfo(kind, preset.Identifier, preset.Name))],
        InstrumentKind.Organ => [.. OrganPresets.All.Select(preset => new InstrumentPresetInfo(kind, preset.Identifier, preset.Name, OrganPresets.CategoryOf(preset.Identifier)))],
        InstrumentKind.Keys => [.. AfKeysPresets.All.Select(preset => new InstrumentPresetInfo(kind, preset.Identifier, preset.Name, AfKeysPresets.CategoryOf(preset.Identifier)))],
        InstrumentKind.Supersaw => [.. SawPresets.All.Select(preset => new InstrumentPresetInfo(kind, preset.Identifier, preset.Name, SawPresets.CategoryOf(preset.Identifier)))],
        InstrumentKind.Rack => [.. RackPresets.All.Select(preset => new InstrumentPresetInfo(kind, preset.Identifier, preset.Name, RackPresets.CategoryOf(preset.Identifier)))],
        InstrumentKind.Swarm => [.. SwarmPresets.All.Select(preset => new InstrumentPresetInfo(kind, preset.Identifier, preset.Name, SwarmPresets.CategoryOf(preset.Identifier)))],
        InstrumentKind.Materia => [.. MateriaPresets.All.Select(preset => new InstrumentPresetInfo(kind, preset.Identifier, preset.Name, MateriaPresets.CategoryOf(preset.Identifier)))],
        InstrumentKind.Vector => [.. VectorPresets.All.Select(preset => new InstrumentPresetInfo(kind, preset.Identifier, preset.Name, VectorPresets.CategoryOf(preset.Identifier)))],
        InstrumentKind.Nebula => [.. NebulaPresets.All.Select(preset => new InstrumentPresetInfo(kind, preset.Identifier, preset.Name, NebulaPresets.CategoryOf(preset.Identifier)))],
        InstrumentKind.Prisma => [.. PrismaPresets.All.Select(preset => new InstrumentPresetInfo(kind, preset.Identifier, preset.Name, PrismaPresets.CategoryOf(preset.Identifier)))],
        InstrumentKind.Poly => [.. PolyPresets.All.Select(preset => new InstrumentPresetInfo(kind, preset.Identifier, preset.Name, PolyPresets.CategoryOf(preset.Identifier)))],
        InstrumentKind.Pads =>
        [
            .. PadsKits.All.Select(preset => new InstrumentPresetInfo(kind, preset.Identifier, preset.Name, PadsKits.CategoryOf(preset.Identifier))),
            .. Samples.VcslSounds.InstalledPadsKits.Select(kit => new InstrumentPresetInfo(kind, kit.Identifier, kit.Name, Samples.VcslSounds.PadsCategory)),
        ],
        InstrumentKind.Wavetable => [.. WavePresets.All.Select(preset => new InstrumentPresetInfo(kind, preset.Identifier, preset.Name, WavePresets.CategoryOf(preset.Identifier)))],
        InstrumentKind.Sampler =>
        [
            .. SamplerFactorySounds.All.Select(sound => new InstrumentPresetInfo(kind, sound.Identifier, sound.Name, sound.Category)),
            .. Samples.VcslSounds.InstalledSamplerSounds.Select(sound => new InstrumentPresetInfo(kind, sound.Identifier, sound.Name, sound.Category)),
        ],
        InstrumentKind.GmSynth => GmPresetInfos,
        _ => [],
    };

    // AF GMSynth: die 128 Klänge nach General MIDI (Gruppe = Klanggruppe), danach die üblichen Schlagzeug-Sets.
    private static readonly InstrumentPresetInfo[] GmPresetInfos =
    [
        .. Enumerable.Range(0, 128).Select(program => new InstrumentPresetInfo(
            InstrumentKind.GmSynth, GmSynthSerializer.Identifier(0, program, false), GmNames.Program(program), GmNames.Group(GmNames.GroupOf(program)).English)),
        .. GmNames.DrumKits.Select(kit => new InstrumentPresetInfo(
            InstrumentKind.GmSynth, GmSynthSerializer.Identifier(0, kit.Program, true), new LocalizedName(kit.Name.English + " Kit", "Schlagzeug: " + kit.Name.German), GmDrumCategory)),
    ];

    /// <summary>Gruppe der Schlagzeug-Sets des AF GMSynth im Klangmenü.</summary>
    public const string GmDrumCategory = "Drum Kits";

    /// <summary>True, wenn die Spur ein Schlagzeug-Set spielt (Drum-Maschine, AF Pads oder ein Set des AF GMSynth).</summary>
    public static bool IsDrumTrack(TrackDefinition trackDefinition)
    {
        ArgumentNullException.ThrowIfNull(trackDefinition);
        return trackDefinition.IsDrumTrack();
    }

    /// <summary>
    /// Einstellungen einer AF-GMSynth-Spur. Welcher Klang spielt, steht immer in der Klang-Kennung der Spur
    /// („gm.Bank.Programm“ oder „gm.drums.Programm“); die gespeicherten Daten tragen nur die Formung (Hall, Helligkeit …).
    /// </summary>
    public static GmSynthParameters GmSettings(TrackDefinition trackDefinition)
    {
        ArgumentNullException.ThrowIfNull(trackDefinition);
        GmSynthParameters settings = GmSynthSerializer.TryDecode(trackDefinition.InstrumentData) ?? new GmSynthParameters();
        if (GmSynthSerializer.ParseIdentifier(trackDefinition.PresetIdentifier) is { } sound)
        {
            settings.BankMsb = sound.Bank;
            settings.Program = sound.Program;
            settings.IsDrums = sound.IsDrums;
        }

        return settings;
    }

    /// <summary>Name des Klangs einer AF-GMSynth-Spur: eigener Name, Name nach General MIDI, bei Variationen der aus der Bank.</summary>
    public static string GmSoundName(GmSynthParameters settings, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!string.IsNullOrWhiteSpace(settings.Name))
        {
            return settings.Name;
        }

        (int bank, bool isDrums) = GmBankSelect.Resolve(GmBankHost.BankSelect, settings.BankMsb, settings.BankLsb, settings.IsDrums);
        if (isDrums)
        {
            return (culture.TwoLetterISOLanguageName == "de" ? "Schlagzeug: " : "Drums: ") + GmNames.DrumKit(settings.Program).ForCulture(culture);
        }

        return bank != 0 && GmBankHost.Current.Resolve(bank, settings.Program, false) is { IsFallback: false } variation
            ? variation.Preset.Name
            : GmNames.Program(settings.Program).ForCulture(culture);
    }

    // Viele FM-Presets (mitgelieferte DX7-Bänke): einmal aufbauen, mit Gruppe für das Klangmenü.
    private static readonly InstrumentPresetInfo[] FmPresetInfos = [.. FmPresets.Catalog.Select(preset =>
        new InstrumentPresetInfo(InstrumentKind.FmSynth, preset.Identifier, preset.Name, FmPresets.CategoryOf(preset.Identifier)))];

    /// <summary>
    /// Beschreibt den Klang einer Spur für die Anzeige: Preset-Name, Name einer geladenen DX7-Voice
    /// oder Datei/Klang des Samplers.
    /// </summary>
    public static string DescribeSound(TrackDefinition trackDefinition, CultureInfo culture)
    {
        if (trackDefinition.InstrumentKind == InstrumentKind.FmSynth && TryDecodeFmVoice(trackDefinition.InstrumentData) is { } loadedVoice)
        {
            return "SYX · " + loadedVoice.Name;
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.FmSynth && FmPatchSerializer.TryDecode(trackDefinition.InstrumentData) is { } ownPatch)
        {
            return ownPatch.Name;
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.MonoSynth && MonoSynthSerializer.TryDecode(trackDefinition.InstrumentData) is { } ownMonoSound)
        {
            return string.IsNullOrWhiteSpace(ownMonoSound.Name) ? presetName(trackDefinition, culture) : ownMonoSound.Name;
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.Organ && OrganSerializer.TryDecode(trackDefinition.InstrumentData) is { } ownOrganSound)
        {
            return string.IsNullOrWhiteSpace(ownOrganSound.Name) ? presetName(trackDefinition, culture) : ownOrganSound.Name;
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.Keys && KeysSerializer.TryDecode(trackDefinition.InstrumentData) is { } ownKeysSound)
        {
            return string.IsNullOrWhiteSpace(ownKeysSound.Name) ? presetName(trackDefinition, culture) : ownKeysSound.Name;
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.Poly && PolySerializer.TryDecode(trackDefinition.InstrumentData) is { } ownPolySound)
        {
            return string.IsNullOrWhiteSpace(ownPolySound.Name) ? presetName(trackDefinition, culture) : ownPolySound.Name;
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.Rack && RackSerializer.TryDecode(trackDefinition.InstrumentData) is { } ownRackPatch)
        {
            return string.IsNullOrWhiteSpace(ownRackPatch.Name) ? presetName(trackDefinition, culture) : ownRackPatch.Name;
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.Swarm && SwarmSerializer.TryDecode(trackDefinition.InstrumentData) is { } ownSwarmSound)
        {
            return string.IsNullOrWhiteSpace(ownSwarmSound.Name) ? presetName(trackDefinition, culture) : ownSwarmSound.Name;
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.Materia && MateriaSerializer.TryDecode(trackDefinition.InstrumentData) is { } ownMateriaSound)
        {
            return string.IsNullOrWhiteSpace(ownMateriaSound.Name) ? presetName(trackDefinition, culture) : ownMateriaSound.Name;
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.Vector && VectorSerializer.TryDecode(trackDefinition.InstrumentData) is { } ownVectorSound)
        {
            return string.IsNullOrWhiteSpace(ownVectorSound.Name) ? presetName(trackDefinition, culture) : ownVectorSound.Name;
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.Nebula && NebulaSerializer.TryDecode(trackDefinition.InstrumentData) is { } ownNebulaSound)
        {
            return string.IsNullOrWhiteSpace(ownNebulaSound.Name) ? presetName(trackDefinition, culture) : ownNebulaSound.Name;
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.Prisma && PrismaSerializer.TryDecode(trackDefinition.InstrumentData) is { } ownPrismaSound)
        {
            return string.IsNullOrWhiteSpace(ownPrismaSound.Name) ? presetName(trackDefinition, culture) : ownPrismaSound.Name;
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.Supersaw && SawSerializer.TryDecode(trackDefinition.InstrumentData) is { } ownSawSound)
        {
            return string.IsNullOrWhiteSpace(ownSawSound.Name) ? presetName(trackDefinition, culture) : ownSawSound.Name;
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.Pads && PadsSerializer.TryDecode(trackDefinition.InstrumentData) is { } ownKit)
        {
            return string.IsNullOrWhiteSpace(ownKit.Name) ? presetName(trackDefinition, culture) : ownKit.Name;
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.Wavetable && WaveSerializer.TryDecode(trackDefinition.InstrumentData) is { } ownWaveSound)
        {
            return string.IsNullOrWhiteSpace(ownWaveSound.Name) ? presetName(trackDefinition, culture) : ownWaveSound.Name;
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.GmSynth)
        {
            return GmSoundName(GmSettings(trackDefinition), culture);
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.Audio)
        {
            return string.Empty;
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.Plugin)
        {
            return PluginNameResolver?.Invoke(trackDefinition.PresetIdentifier) ?? trackDefinition.PresetIdentifier;
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.Sampler)
        {
            return SamplerSoundName(trackDefinition, culture);
        }

        return presetName(trackDefinition, culture);
    }

    // Name des Werksklangs, auf dem ein Klang beruht; die Kennung nur, wenn es ihn nicht (mehr) gibt.
    private static string presetName(TrackDefinition trackDefinition, CultureInfo culture)
        => PresetsFor(trackDefinition.InstrumentKind).FirstOrDefault(presetInfo => presetInfo.Identifier == trackDefinition.PresetIdentifier)?.Name.ForCulture(culture)
            ?? trackDefinition.PresetIdentifier;

    /// <summary>Name eines Sampler-Klangs: eigener Name, sonst Werksklang, Song bzw. Bibliothek oder erste Zone.</summary>
    public static string SamplerSoundName(TrackDefinition trackDefinition, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(trackDefinition);
        SamplerFactorySound? factorySound = string.IsNullOrEmpty(trackDefinition.SoundFilePath) ? SamplerFactorySounds.FindByIdentifier(trackDefinition.PresetIdentifier) : null;
        if (SamplerSerializer.TryDecode(trackDefinition.InstrumentData) is not { } sampler)
        {
            return factorySound is not null ? factorySound.Name.ForCulture(culture)
                : string.IsNullOrEmpty(trackDefinition.SoundFilePath) && Samples.VcslSounds.FindSamplerSound(trackDefinition.PresetIdentifier) is { } vcslSound ? vcslSound.Name.ForCulture(culture)
                : string.IsNullOrEmpty(trackDefinition.SoundFilePath) ? string.Empty : Path.GetFileNameWithoutExtension(trackDefinition.SoundFilePath);
        }

        string path = sampler.Mode == SamplerMode.Chops ? sampler.Song.FilePath
            : sampler.Zones.Count > 0 ? sampler.Zones[0].FilePath : sampler.LibraryPath;
        return !string.IsNullOrWhiteSpace(sampler.Name) ? sampler.Name
            : SamplerFactorySounds.SoundOf(path) is { } pathSound ? pathSound.Name.ForCulture(culture)
            : string.IsNullOrEmpty(path) ? string.Empty : Path.GetFileNameWithoutExtension(path);
    }

    /// <summary>Kodiert eine DX7-Voice für <see cref="TrackDefinition.InstrumentData"/>.</summary>
    public static string EncodeFmVoice(Dx7VoiceData voiceData) => Convert.ToBase64String(voiceData.ToParameterBytes());

    /// <summary>Kodiert einen eigenen FM-Klang für <see cref="TrackDefinition.InstrumentData"/>.</summary>
    public static string EncodeFmPatch(FmPatch patch) => FmPatchSerializer.Encode(patch);

    /// <summary>
    /// Stellt ältere Projekte um: FM-Spuren mit DX7-Voice (Base64 aus einer .syx-Datei) bekommen den gleichwertigen
    /// FM-Klang im neuen Format, damit der FM-Editor sie bearbeiten kann. Der Klang bleibt Sample für Sample gleich.
    /// Spuren der früheren Instrumente Flügel und E-Piano werden zu AF Keys (<see cref="KeysMigration"/>).
    /// </summary>
    /// <returns>Anzahl umgestellter Spuren.</returns>
    public static int MigrateLegacyInstrumentData(ProjectDocument project)
    {
        ArgumentNullException.ThrowIfNull(project);
        int migratedCount = 0;
        foreach (TrackDefinition track in project.Tracks)
        {
            if (KeysMigration.Migrate(track))
            {
                migratedCount++;
            }
        }

        foreach (TrackDefinition track in project.Tracks.Where(track => track.InstrumentKind == InstrumentKind.FmSynth))
        {
            if (TryDecodeFmVoice(track.InstrumentData) is Dx7VoiceData voice)
            {
                track.InstrumentData = EncodeFmPatch(FmPatch.FromDx7(voice));
                migratedCount++;
            }
        }

        return migratedCount;
    }

    /// <summary>Gespeicherter FM-Klang einer Spur (eigener Klang oder DX7-Voice aus einer .syx-Datei); null = Preset.</summary>
    public static FmPatch? TryDecodeFmPatch(string instrumentData)
        => FmPatchSerializer.TryDecode(instrumentData) ?? (TryDecodeFmVoice(instrumentData) is { } voice ? FmPatch.FromDx7(voice) : null);

    /// <summary>Dekodiert eine DX7-Voice; null, wenn keine (gültige) gespeichert ist.</summary>
    public static Dx7VoiceData? TryDecodeFmVoice(string instrumentData)
    {
        if (string.IsNullOrWhiteSpace(instrumentData) || instrumentData.StartsWith(FmPatchSerializer.Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            byte[] voiceBytes = Convert.FromBase64String(instrumentData);
            return voiceBytes.Length >= Dx7VoiceData.ParameterCount ? new Dx7VoiceData(voiceBytes) : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
