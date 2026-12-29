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
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Playback;

/// <summary>Ergebnis der Instrumenterzeugung.</summary>
/// <param name="Instrument">Das Instrument (bei Ladefehlern ein stummer Sampler).</param>
/// <param name="LoadProblem">Beschreibung eines Ladeproblems (Datei fehlt …) oder null.</param>
public sealed record InstrumentCreationResult(IInstrument Instrument, string? LoadProblem);

/// <summary>Regler eines Instrument-Plugins (Parameter-Kennung als Text → Wert).</summary>
/// <param name="Values">Werte.</param>
public sealed record PluginParameterSet(Dictionary<string, double> Values);

/// <summary>Erzeugt den passenden Klangerzeuger für eine Spur.</summary>
public static class InstrumentFactory
{
    static InstrumentFactory()
    {
        // AIFF, FLAC, MP3 … für den AF Sampler und SFZ-Bibliotheken über den Leser der Audio-Schicht.
        SamplerZoneBuilder.ExternalLoader = LoadWithAudioDecoder;
        SfzReader.ExternalSampleLoader = LoadWithAudioDecoder;
        PadSamples.ExternalLoader = LoadWithAudioDecoder;
        EmbeddedAudioFiles.Collector = text => EmbeddedAudio.FindIdentifiers(text)
            .Select(identifier => (identifier, Data: EmbeddedAudio.ToText(identifier)))
            .Where(entry => entry.Data is not null)
            .ToDictionary(entry => entry.identifier, entry => entry.Data!, StringComparer.Ordinal);
        EmbeddedAudioFiles.Receiver = EmbeddedAudio.Register;

        // Werksaufnahmen echter Instrumente für AF Nebula: AF GMSynth spielt sie aus der mitgelieferten Bank.
        BankRecorder.BankProvider = GmBankLocator.OpenBuiltInBank;

        // Werksklänge des AF Sampler: aus den eigenen Instrumenten gerechnet.
        SamplerFactorySounds.Register();

        // Kits aus der heruntergeladenen VCSL für AF Pads.
        Samples.VcslSounds.Register();

        // AF GMSynth: solange kein Projekt seine Klangbank nennt, gilt die Vorgabe (geladen erst beim ersten Gebrauch).
        if (GmBankHost.Version == 0)
        {
            GmBankLocator.Configure(new GeneralMidiSettings());
        }
    }

    /// <summary>Erzeugt Instrument-Plugins (von der Plugin-Anbindung gesetzt).</summary>
    public static Func<TrackDefinition, InstrumentCreationResult>? PluginInstrumentFactory { get; set; }

    /// <summary>Erzeugt das Instrument einer Spur (unbekannte Presets: das erste des Instruments).</summary>
    public static IInstrument CreateForTrack(TrackDefinition trackDefinition) => Create(trackDefinition).Instrument;

    /// <summary>
    /// Erzeugt das Instrument einer Spur und meldet Ladeprobleme. Kann Dateien lesen (Sampler) –
    /// bei großen Bibliotheken in einem Hintergrund-Thread aufrufen.
    /// </summary>
    public static InstrumentCreationResult Create(TrackDefinition trackDefinition)
    {
        ArgumentNullException.ThrowIfNull(trackDefinition);
        object parameters = CreateParameters(trackDefinition);
        return trackDefinition.InstrumentKind switch
        {
            InstrumentKind.FmSynth => new InstrumentCreationResult(new FmSynthesizer((FmPatch)parameters), null),
            InstrumentKind.DrumMachine => new InstrumentCreationResult(new DrumMachine((DrumKitParameters)parameters), null),
            InstrumentKind.Organ => new InstrumentCreationResult(new TonewheelOrgan((TonewheelOrganParameters)parameters), null),
            InstrumentKind.Keys => new InstrumentCreationResult(new KeysInstrument((KeysParameters)parameters), null),
            InstrumentKind.Supersaw => new InstrumentCreationResult(new SawSynthesizer((SawParameters)parameters), null),
            InstrumentKind.Wavetable => new InstrumentCreationResult(new WavetableSynthesizer((WaveParameters)parameters), null),
            InstrumentKind.Poly => new InstrumentCreationResult(new PolySynthesizer((PolyParameters)parameters, isHighQuality: RenderScope.IsOffline), null),
            InstrumentKind.Pads => CreatePads((PadsParameters)parameters),
            InstrumentKind.Rack => new InstrumentCreationResult(new RackInstrument((RackPatch)parameters), null),
            InstrumentKind.Swarm => new InstrumentCreationResult(new SwarmSynthesizer((SwarmParameters)parameters), null),
            InstrumentKind.Materia => new InstrumentCreationResult(new MateriaSynthesizer((MateriaParameters)parameters), null),
            InstrumentKind.Vector => CreateVector((VectorParameters)parameters),
            InstrumentKind.Nebula => CreateNebula((NebulaParameters)parameters),
            InstrumentKind.Prisma => CreatePrisma((PrismaParameters)parameters),
            InstrumentKind.Sampler => CreateSampler((SamplerParameters)parameters),
            InstrumentKind.GmSynth => CreateGmSynth((GmSynthParameters)parameters),
            InstrumentKind.Audio => new InstrumentCreationResult(new Audio.SilentInstrument(), null),
            InstrumentKind.Plugin => PluginInstrumentFactory?.Invoke(trackDefinition) ?? new InstrumentCreationResult(new Audio.SilentInstrument(), "plugin-missing"),
            _ => new InstrumentCreationResult(new MonoSynthesizer((MonoSynthParameters)parameters), null),
        };
    }

    /// <summary>Parameter des Presets mit angewendeten Schnellreglern (für neue Instrumente und Live-Änderungen).</summary>
    public static object CreateParameters(TrackDefinition trackDefinition)
    {
        ArgumentNullException.ThrowIfNull(trackDefinition);
        return InstrumentMacros.Apply(trackDefinition.InstrumentKind, CreatePresetParameters(trackDefinition), trackDefinition.InstrumentMacros);
    }

    /// <summary>Parameter des Presets ohne Schnellregler.</summary>
    public static object CreatePresetParameters(TrackDefinition trackDefinition)
    {
        ArgumentNullException.ThrowIfNull(trackDefinition);
        string presetIdentifier = trackDefinition.PresetIdentifier;
        return trackDefinition.InstrumentKind switch
        {
            InstrumentKind.FmSynth => InstrumentCatalog.TryDecodeFmPatch(trackDefinition.InstrumentData)
                ?? (FmPresets.FindPatch(presetIdentifier) ?? FmPresets.Catalog[0]).CreateParameters(),
            InstrumentKind.DrumMachine => (DrumKitPresets.FindByIdentifier(presetIdentifier) ?? DrumKitPresets.PunchyClub).CreateParameters(),
            InstrumentKind.Organ => OrganSerializer.TryDecode(trackDefinition.InstrumentData)
                ?? (OrganPresets.FindByIdentifier(presetIdentifier) ?? OrganPresets.JazzPercussion).CreateParameters(),
            InstrumentKind.Keys => KeysSerializer.TryDecode(trackDefinition.InstrumentData)
                ?? (AfKeysPresets.FindByIdentifier(presetIdentifier) ?? AfKeysPresets.ConcertGrand).CreateParameters(),
            InstrumentKind.Supersaw => SawSerializer.TryDecode(trackDefinition.InstrumentData)
                ?? (SawPresets.FindByIdentifier(presetIdentifier) ?? SawPresets.Default).CreateParameters(),
            InstrumentKind.Poly => PolySerializer.TryDecode(trackDefinition.InstrumentData)
                ?? (PolyPresets.FindByIdentifier(presetIdentifier) ?? PolyPresets.Default).CreateParameters(),
            InstrumentKind.Rack => RackSerializer.TryDecode(trackDefinition.InstrumentData)
                ?? (RackPresets.FindByIdentifier(presetIdentifier) ?? RackPresets.Default).CreateParameters(),
            InstrumentKind.Swarm => SwarmSerializer.TryDecode(trackDefinition.InstrumentData)
                ?? (SwarmPresets.FindByIdentifier(presetIdentifier) ?? SwarmPresets.Default).CreateParameters(),
            InstrumentKind.Materia => MateriaSerializer.TryDecode(trackDefinition.InstrumentData)
                ?? (MateriaPresets.FindByIdentifier(presetIdentifier) ?? MateriaPresets.Default).CreateParameters(),
            InstrumentKind.Vector => VectorSerializer.TryDecode(trackDefinition.InstrumentData)
                ?? (VectorPresets.FindByIdentifier(presetIdentifier) ?? VectorPresets.Default).CreateParameters(),
            InstrumentKind.Nebula => NebulaSerializer.TryDecode(trackDefinition.InstrumentData)
                ?? (NebulaPresets.FindByIdentifier(presetIdentifier) ?? NebulaPresets.Default).CreateParameters(),
            InstrumentKind.Prisma => PrismaSerializer.TryDecode(trackDefinition.InstrumentData)
                ?? (PrismaPresets.FindByIdentifier(presetIdentifier) ?? PrismaPresets.Default).CreateParameters(),
            InstrumentKind.Pads => PadsSerializer.TryDecode(trackDefinition.InstrumentData)
                ?? (PadsKits.FindByIdentifier(presetIdentifier) ?? PadsKits.Default).CreateParameters(),
            InstrumentKind.Wavetable => WaveSerializer.TryDecode(trackDefinition.InstrumentData)
                ?? (WavePresets.FindByIdentifier(presetIdentifier) ?? WavePresets.Default).CreateParameters(),
            InstrumentKind.Sampler => SamplerSerializer.TryDecode(trackDefinition.InstrumentData)
                ?? (SamplerFactorySounds.FindByIdentifier(presetIdentifier) is { } factorySound && string.IsNullOrEmpty(trackDefinition.SoundFilePath)
                    ? SamplerFactorySounds.CreateParameters(factorySound)
                    : Samples.VcslSounds.FindSamplerSound(presetIdentifier) is { } vcslSound && string.IsNullOrEmpty(trackDefinition.SoundFilePath)
                    ? Samples.VcslSounds.CreateParameters(vcslSound)
                    : SamplerParameters.FromLibrary(trackDefinition.SoundFilePath, trackDefinition.SoundFilePresetIndex)),
            InstrumentKind.GmSynth => InstrumentCatalog.GmSettings(trackDefinition),
            InstrumentKind.Audio => new SamplerVolume(0.8),
            InstrumentKind.Plugin => new PluginParameterSet([]),
            _ => MonoSynthSerializer.TryDecode(trackDefinition.InstrumentData)
                ?? (MonoSynthPresets.FindByIdentifier(presetIdentifier) ?? MonoSynthPresets.WarmBass).CreateParameters(),
        };
    }

    // Fehlende Sample-Dateien eines Kits werden gemeldet; die übrigen Pads spielen.
    private static InstrumentCreationResult CreatePads(PadsParameters parameters)
    {
        PadsInstrument pads = new(parameters);
        return new InstrumentCreationResult(pads, pads.MissingFileCount > 0 ? "missing:" + pads.MissingFileCount.ToString(CultureInfo.InvariantCulture) : null);
    }

    // Fehlende Aufnahmen einer Quelle meldet die Karte wie bei AF Pads; die übrigen Quellen klingen weiter.
    private static InstrumentCreationResult CreateVector(VectorParameters parameters)
    {
        VectorSynthesizer synthesizer = new(parameters);
        return new InstrumentCreationResult(synthesizer, synthesizer.MissingFileCount > 0 ? "missing:" + synthesizer.MissingFileCount.ToString(CultureInfo.InvariantCulture) : null);
    }

    // Fehlende Aufnahmen einer Quelle meldet die Karte wie bei AF Pads; die übrigen Quellen klingen weiter.
    private static InstrumentCreationResult CreateNebula(NebulaParameters parameters)
    {
        NebulaSynthesizer synthesizer = new(parameters);
        return new InstrumentCreationResult(synthesizer, synthesizer.MissingFileCount > 0 ? "missing:" + synthesizer.MissingFileCount.ToString(CultureInfo.InvariantCulture) : null);
    }

    // Fehlende Aufnahmen einer Quelle meldet die Karte wie bei AF Pads; die übrigen Quellen klingen weiter.
    private static InstrumentCreationResult CreatePrisma(PrismaParameters parameters)
    {
        PrismaSynthesizer synthesizer = new(parameters);
        return new InstrumentCreationResult(synthesizer, synthesizer.MissingFileCount > 0 ? "missing:" + synthesizer.MissingFileCount.ToString(CultureInfo.InvariantCulture) : null);
    }

    // Die Einstellungen kommen vorbereitet (Klang in der Projekt-Bank gesucht) aus InstrumentMacros.Apply.
    private static InstrumentCreationResult CreateGmSynth(GmSynthParameters parameters)
    {
        GmSynth synth = new(parameters);
        return new InstrumentCreationResult(synth, synth.LoadProblem);
    }

    // Die Parameter kommen vorbereitet (Zonen gebaut, Dateien geladen) aus InstrumentMacros.Apply.
    private static InstrumentCreationResult CreateSampler(SamplerParameters parameters)
    {
        Sampler sampler = new(parameters);
        return new InstrumentCreationResult(sampler, sampler.LoadProblem);
    }

    private static SampleData? LoadWithAudioDecoder(string path)
    {
        if (Audio.AudioSourceCache.ExternalDecoder is null)
        {
            return null;
        }

        Audio.AudioSource source = Audio.AudioSourceCache.Shared.Load(path);
        bool isStereo = !ReferenceEquals(source.Left, source.Right);
        return new SampleData(Path.GetFileNameWithoutExtension(path), source.Left, (int)Math.Round(source.SampleRate), isStereo ? source.Right : null);
    }
}
