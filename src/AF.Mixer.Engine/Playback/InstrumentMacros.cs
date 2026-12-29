using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Effects;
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

/// <summary>
/// Schnellregler der Instrumente für die Instrument-Karte: die wichtigsten Klangparameter je Instrument, beschrieben
/// wie Effekt-Parameter (Name, Bereich, Einheit). Die Werte stehen in <see cref="TrackDefinition.InstrumentMacros"/>
/// und werden auf die Parameter des Presets angewendet – beim Laden und live während des Spielens.
/// </summary>
public static class InstrumentMacros
{
    // AF Mono: die sechs großen Regler der Einsteiger-Ansicht (Helligkeit, Resonanz, Biss, Länge, Glide, Charakter),
    // dazu Lautstärke und die drei Pad-Achsen (automatisierbar). Biss, Länge und Charakter wirken relativ zum Klang
    // (0 = wie gespeichert). Ältere Projekte mit „drive“, „filterEnvelope“, „attack“ und „release“ klingen weiter gleich.
    private static readonly EffectParameterInfo[] MonoSynthMacros =
    [
        new("cutoff", new("Brightness", "Helligkeit"), 40, 18_000, 1_200, ParameterUnit.Hertz, IsLogarithmic: true),
        new("resonance", new("Resonance", "Resonanz"), 0, 100, 20, ParameterUnit.Percent),
        new("bite", new("Bite", "Biss"), -100, 100, 0, ParameterUnit.Percent),
        new("length", new("Length", "Länge"), -100, 100, 0, ParameterUnit.Percent),
        new("glide", new("Glide", "Glide"), 0, 1_000, 0, ParameterUnit.Milliseconds),
        new("character", new("Character", "Charakter"), -100, 100, 0, ParameterUnit.Percent),
        new("volume", new("Volume", "Lautstärke"), -36, 6, -6, ParameterUnit.Decibels),
        new("padX", new("Pad X", "Pad X"), 0, 100, 0, ParameterUnit.Percent),
        new("padY", new("Pad Y", "Pad Y"), 0, 100, 0, ParameterUnit.Percent),
        new("padZ", new("Pad Z", "Pad Z"), 0, 100, 0, ParameterUnit.Percent),
    ];

    private static readonly EffectParameterInfo[] OrganMacros =
    [
        new("drawbar1", new("16'", "16'"), 0, 8, 8, ParameterUnit.None),
        new("drawbar2", new("5⅓'", "5⅓'"), 0, 8, 8, ParameterUnit.None),
        new("drawbar3", new("8'", "8'"), 0, 8, 8, ParameterUnit.None),
        new("drawbar4", new("4'", "4'"), 0, 8, 0, ParameterUnit.None),
        new("drawbar5", new("2⅔'", "2⅔'"), 0, 8, 0, ParameterUnit.None),
        new("drawbar6", new("2'", "2'"), 0, 8, 0, ParameterUnit.None),
        new("drawbar7", new("1⅗'", "1⅗'"), 0, 8, 0, ParameterUnit.None),
        new("drawbar8", new("1⅓'", "1⅓'"), 0, 8, 0, ParameterUnit.None),
        new("drawbar9", new("1'", "1'"), 0, 8, 0, ParameterUnit.None),
        new("keyClick", new("Key click", "Tastenklick"), 0, 100, 50, ParameterUnit.Percent),
        new("drive", new("Drive", "Verzerrung"), 0, 100, 20, ParameterUnit.Percent),
        new("rotary", new("Rotary", "Leslie"), 0, 3, 1, ParameterUnit.Choice, Choices: [new("Off", "Aus"), new("Slow", "Langsam"), new("Fast", "Schnell"), new("Brake", "Bremse")]),
        new("percussion", new("Percussion", "Perkussion"), 0, 2, 0, ParameterUnit.Choice, Choices: [new("Off", "Aus"), new("2nd", "2. Oberton"), new("3rd", "3. Oberton")]),
        new("volume", new("Volume", "Lautstärke"), 0, 100, 80, ParameterUnit.Percent),
        new("expression", new("Expression", "Schweller"), 0, 100, 100, ParameterUnit.Percent),
        new("padX", new("Pad X", "Pad X"), 0, 100, 0, ParameterUnit.Percent),
        new("padY", new("Pad Y", "Pad Y"), 0, 100, 0, ParameterUnit.Percent),
        new("padZ", new("Pad Z", "Pad Z"), 0, 100, 0, ParameterUnit.Percent),
    ];

    // AF Keys: die großen Regler (Helligkeit, Ausklang, Raum, Lautstärke), Balance der Schichten, Tremolo/Vari-Pan der
    // E-Pianos und die drei Pad-Achsen. Helligkeit, Ausklang und Tremolo setzen Schicht A; Schicht B folgt um dieselbe
    // Änderung.
    private static readonly EffectParameterInfo[] KeysMacros =
    [
        new("brightness", new("Brightness", "Helligkeit"), 0, 100, 50, ParameterUnit.Percent),
        new("decay", new("Decay", "Ausklang"), 30, 300, 100, ParameterUnit.Percent),
        new("room", new("Room", "Raum"), 0, 100, 20, ParameterUnit.Percent),
        new("volume", new("Volume", "Lautstärke"), 0, 150, 80, ParameterUnit.Percent),
        new("balance", new("Balance A/B", "Balance A/B"), -100, 100, 0, ParameterUnit.Percent),
        new("tremolo", new("Tremolo", "Tremolo"), 0, 100, 0, ParameterUnit.Percent),
        new("padX", new("Pad X", "Pad X"), 0, 100, 0, ParameterUnit.Percent),
        new("padY", new("Pad Y", "Pad Y"), 0, 100, 0, ParameterUnit.Percent),
        new("padZ", new("Pad Z", "Pad Z"), 0, 100, 0, ParameterUnit.Percent),
    ];

    private static readonly EffectParameterInfo[] DrumMacros =
    [
        new("kickTune", new("Kick tune", "Kick-Stimmung"), -12, 12, 0, ParameterUnit.Semitones),
        new("kickDecay", new("Kick decay", "Kick-Länge"), 30, 300, 100, ParameterUnit.Percent),
        new("snareTone", new("Snare tone", "Snare-Klang"), 0, 100, 50, ParameterUnit.Percent),
        new("snareDecay", new("Snare decay", "Snare-Länge"), 30, 300, 100, ParameterUnit.Percent),
        new("hatDecay", new("Hi-hat decay", "Hi-Hat-Länge"), 30, 300, 100, ParameterUnit.Percent),
        new("hatTone", new("Hi-hat tone", "Hi-Hat-Klang"), 0, 100, 50, ParameterUnit.Percent),
        new("volume", new("Volume", "Lautstärke"), 0, 100, 38, ParameterUnit.Percent),
    ];

    private static readonly EffectParameterInfo[] FmMacros =
    [
        new("brightness", new("Brightness", "Helligkeit"), -100, 100, 0, ParameterUnit.Percent),
        new("feedback", new("Feedback", "Feedback"), 0, 7, 0, ParameterUnit.None),
        new("release", new("Release", "Ausklang"), -100, 100, 0, ParameterUnit.Percent),
        new("macro1", new("Macro 1", "Makro 1"), 0, 100, 0, ParameterUnit.Percent),
        new("macro2", new("Macro 2", "Makro 2"), 0, 100, 0, ParameterUnit.Percent),
        new("macro3", new("Macro 3", "Makro 3"), 0, 100, 0, ParameterUnit.Percent),
        new("macro4", new("Macro 4", "Makro 4"), 0, 100, 0, ParameterUnit.Percent),
        new("padX", new("Pad X", "Pad X"), 0, 100, 0, ParameterUnit.Percent),
        new("padY", new("Pad Y", "Pad Y"), 0, 100, 0, ParameterUnit.Percent),
        new("padZ", new("Pad Z", "Pad Z"), 0, 100, 0, ParameterUnit.Percent),
    ];

    /// <summary>Kennung des Schnellreglers für Makro 1–4 des FM-Klangs („macro1“ …).</summary>
    public static string FmMacroIdentifier(int macroIndex) => "macro" + (macroIndex + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static readonly EffectParameterInfo[] SamplerMacros =
    [
        new("volume", new("Volume", "Lautstärke"), 0, 100, 80, ParameterUnit.Percent),
    ];

    /// <summary>Schnellregler eines Instruments.</summary>
    public static IReadOnlyList<EffectParameterInfo> For(InstrumentKind kind) => kind switch
    {
        InstrumentKind.MonoSynth => MonoSynthMacros,
        InstrumentKind.Supersaw => SawMacros.Definitions,
        InstrumentKind.Organ => OrganMacros,
        InstrumentKind.Keys => KeysMacros,
        InstrumentKind.DrumMachine => DrumMacros,
        InstrumentKind.FmSynth => FmMacros,
        InstrumentKind.Sampler => SamplerMacros,
        InstrumentKind.Wavetable => WaveMacros.Definitions,
        InstrumentKind.Poly => PolyMacros.Definitions,
        InstrumentKind.Pads => PadsMacros.Definitions,
        InstrumentKind.GmSynth => GmMacros.Definitions,
        InstrumentKind.Rack => RackMacros.Definitions,
        InstrumentKind.Swarm => SwarmMacros.Definitions,
        InstrumentKind.Materia => MateriaMacros.Definitions,
        InstrumentKind.Vector => VectorMacros.Definitions,
        InstrumentKind.Nebula => NebulaMacros.Definitions,
        InstrumentKind.Prisma => PrismaMacros.Definitions,
        _ => [],
    };

    /// <summary>Regler eines Instrument-Plugins (seine Parameter); von der Plugin-Anbindung gesetzt.</summary>
    public static Func<TrackDefinition, IReadOnlyList<EffectParameterInfo>>? PluginMacroResolver { get; set; }

    /// <summary>Schnellregler einer Spur (bei Plugins: alle automatisierbaren Parameter).</summary>
    public static IReadOnlyList<EffectParameterInfo> ForTrack(TrackDefinition trackDefinition)
    {
        ArgumentNullException.ThrowIfNull(trackDefinition);
        return trackDefinition.InstrumentKind == InstrumentKind.Plugin
            ? PluginMacroResolver?.Invoke(trackDefinition) ?? []
            : For(trackDefinition.InstrumentKind);
    }

    /// <summary>
    /// Wert eines Reglers für die Anzeige: gespeicherter Wert, sonst der Wert des Presets (aus den Parametern
    /// abgelesen), sonst der Standardwert.
    /// </summary>
    public static double CurrentValue(TrackDefinition trackDefinition, string macroIdentifier)
    {
        ArgumentNullException.ThrowIfNull(trackDefinition);
        EffectParameterInfo? info = ForTrack(trackDefinition).FirstOrDefault(macro => macro.Identifier == macroIdentifier);
        if (info is null)
        {
            return 0.0;
        }

        if (trackDefinition.InstrumentMacros.TryGetValue(macroIdentifier, out double storedValue))
        {
            return info.Clamp(storedValue);
        }

        if (trackDefinition.InstrumentKind == InstrumentKind.Plugin)
        {
            return info.DefaultValue;
        }

        object presetParameters = InstrumentFactory.CreatePresetParameters(trackDefinition);
        return info.Clamp(ReadFromParameters(trackDefinition.InstrumentKind, presetParameters, macroIdentifier) ?? info.DefaultValue);
    }

    /// <summary>Wendet alle gespeicherten Regler auf frische Preset-Parameter an; liefert das (evtl. neue) Parameterobjekt.</summary>
    public static object Apply(InstrumentKind kind, object parameters, IReadOnlyDictionary<string, double> macroValues)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(macroValues);
        if (macroValues.Count == 0)
        {
            return parameters switch
            {
                MonoSynthParameters monoWithoutMacros => MonoSynthMorph.Resolve(monoWithoutMacros),
                TonewheelOrganParameters organWithoutMacros => OrganPad.Resolve(organWithoutMacros),
                KeysParameters keysWithoutMacros => KeysPad.Resolve(keysWithoutMacros),
                WaveParameters waveWithoutMacros => WavetableSynthesizer.PrepareForPlaying(WaveMorph.Resolve(waveWithoutMacros)),
                PolyParameters polyWithoutMacros => PolySynthesizer.PrepareForPlaying(polyWithoutMacros),
                SawParameters sawWithoutMacros => SawSynthesizer.PrepareForPlaying(sawWithoutMacros),
                PadsParameters padsWithoutMacros => PadsInstrument.PrepareForPlaying(padsWithoutMacros),
                RackPatch rackWithoutMacros => RackInstrument.PrepareForPlaying(rackWithoutMacros),
                SwarmParameters swarmWithoutMacros => SwarmSynthesizer.PrepareForPlaying(swarmWithoutMacros),
                MateriaParameters materiaWithoutMacros => MateriaSynthesizer.PrepareForPlaying(materiaWithoutMacros),
                VectorParameters vectorWithoutMacros => VectorSynthesizer.PrepareForPlaying(vectorWithoutMacros),
                NebulaParameters nebulaWithoutMacros => NebulaSynthesizer.PrepareForPlaying(nebulaWithoutMacros),
                PrismaParameters prismaWithoutMacros => PrismaSynthesizer.PrepareForPlaying(prismaWithoutMacros),
                GmSynthParameters generalWithoutMacros => GmSynth.PrepareForPlaying(generalWithoutMacros),
                FmPatch fmWithoutMacros when fmWithoutMacros.IsMorphActive => FmSynthesizer.PrepareForPlaying(FmMorph.Resolve(fmWithoutMacros)),
                _ => parameters,
            };
        }

        double Value(string identifier, double fallback) => macroValues.TryGetValue(identifier, out double value) ? value : fallback;
        switch (parameters)
        {
            case PluginParameterSet:
                return new PluginParameterSet(new Dictionary<string, double>(macroValues));
            case MonoSynthParameters mono:
                ApplyMono(mono, Value);
                return MonoSynthMorph.Resolve(mono);
            case SawParameters saw:
                SawMacros.Apply(saw, Value);
                return SawSynthesizer.PrepareForPlaying(saw);
            case TonewheelOrganParameters organ:
                return OrganPad.Resolve(WithOrganMacros(organ, macroValues));
            case KeysParameters keys:
                return KeysPad.Resolve(WithKeysMacros(keys, macroValues));
            case PolyParameters poly:
                PolyMacros.Apply(poly, Value);
                return PolySynthesizer.PrepareForPlaying(poly);
            case RackPatch rack:
                RackMacros.Apply(rack, Value);
                return RackInstrument.PrepareForPlaying(rack);
            case SwarmParameters swarm:
                SwarmMacros.Apply(swarm, Value);
                return SwarmSynthesizer.PrepareForPlaying(swarm);
            case MateriaParameters materia:
                MateriaMacros.Apply(materia, Value);
                return MateriaSynthesizer.PrepareForPlaying(materia);
            case VectorParameters vector:
                VectorMacros.Apply(vector, Value);
                return VectorSynthesizer.PrepareForPlaying(vector);
            case NebulaParameters nebula:
                NebulaMacros.Apply(nebula, Value);
                return NebulaSynthesizer.PrepareForPlaying(nebula);
            case PrismaParameters prisma:
                PrismaMacros.Apply(prisma, Value);
                return PrismaSynthesizer.PrepareForPlaying(prisma);
            case PadsParameters pads:
                PadsMacros.Apply(pads, Value);
                return PadsInstrument.PrepareForPlaying(pads);
            case GmSynthParameters general:
                GmMacros.Apply(general, Value);
                return GmSynth.PrepareForPlaying(general);
            case WaveParameters wave:
                WaveMacros.Apply(wave, Value);
                return WavetableSynthesizer.PrepareForPlaying(WaveMorph.Resolve(wave));
            case DrumKitParameters drums:
                DrumSoundSettings kick = drums.Sounds[DrumSoundKind.Kick];
                kick.TuneSemitones = Value("kickTune", kick.TuneSemitones);
                kick.DecayFactor = Value("kickDecay", kick.DecayFactor * 100.0) / 100.0;
                DrumSoundSettings snare = drums.Sounds[DrumSoundKind.Snare];
                snare.Tone = Value("snareTone", snare.Tone * 100.0) / 100.0;
                snare.DecayFactor = Value("snareDecay", snare.DecayFactor * 100.0) / 100.0;
                foreach (DrumSoundKind hatKind in HatKinds(drums))
                {
                    DrumSoundSettings hat = drums.Sounds[hatKind];
                    hat.DecayFactor = Value("hatDecay", hat.DecayFactor * 100.0) / 100.0;
                    hat.Tone = Value("hatTone", hat.Tone * 100.0) / 100.0;
                }

                drums.OutputGain = Value("volume", drums.OutputGain * 100.0) / 100.0;
                return drums;
            case FmPatch patch:
                // Fertig vorbereitet (Werte begrenzt, Wellenformen angelegt): der Audio-Thread übernimmt ihn ohne Arbeit.
                return FmSynthesizer.PrepareForPlaying(FmMorph.Resolve(WithFmMacros(patch, macroValues)));
            case SamplerVolume samplerVolume:
                return new SamplerVolume(Value("volume", samplerVolume.Volume * 100.0) / 100.0);
            case SamplerParameters sampler:
                sampler.Volume = Math.Clamp(Value("volume", sampler.Volume * 100.0) / 100.0, 0.0, 1.0);
                return Sampler.PrepareForPlaying(sampler);
            default:
                return parameters;
        }
    }

    /// <summary>Überträgt neue Parameter auf ein laufendes Instrument (im Audio-Thread aufrufen).</summary>
    public static void LoadInto(IInstrument instrument, object parameters)
    {
        switch (instrument, parameters)
        {
            case (Dsp.IExternalParameterTarget target, PluginParameterSet values):
                target.ApplyParameterValues(values.Values);
                break;
            case (MonoSynthesizer mono, MonoSynthParameters monoParameters):
                mono.LoadParameters(monoParameters);
                break;
            case (SawSynthesizer saw, SawParameters sawParameters):
                saw.LoadParameters(sawParameters);
                break;
            case (TonewheelOrgan organ, TonewheelOrganParameters organParameters):
                organ.LoadParameters(organParameters);
                break;
            case (KeysInstrument keys, KeysParameters keysParameters):
                keys.LoadParameters(keysParameters);
                break;
            case (DrumMachine drums, DrumKitParameters drumParameters):
                drums.LoadParameters(drumParameters);
                break;
            case (FmSynthesizer fm, FmPatch patch):
                fm.LoadPreparedPatch(patch);
                break;
            case (Sampler sampler, SamplerVolume samplerVolume):
                sampler.Volume = samplerVolume.Volume;
                break;
            case (Sampler sampler, SamplerParameters samplerParameters):
                sampler.LoadParameters(samplerParameters);
                break;
            case (WavetableSynthesizer wave, WaveParameters waveParameters):
                wave.LoadParameters(waveParameters);
                break;
            case (PolySynthesizer poly, PolyParameters polyParameters):
                poly.LoadParameters(polyParameters);
                break;
            case (RackInstrument rack, RackPatch rackPatch):
                rack.LoadPatch(rackPatch);
                break;
            case (SwarmSynthesizer swarm, SwarmParameters swarmParameters):
                swarm.LoadParameters(swarmParameters);
                break;
            case (MateriaSynthesizer materia, MateriaParameters materiaParameters):
                materia.LoadParameters(materiaParameters);
                break;
            case (VectorSynthesizer vector, VectorParameters vectorParameters):
                vector.LoadParameters(vectorParameters);
                break;
            case (NebulaSynthesizer nebula, NebulaParameters nebulaParameters):
                nebula.LoadParameters(nebulaParameters);
                break;
            case (PrismaSynthesizer prisma, PrismaParameters prismaParameters):
                prisma.LoadParameters(prismaParameters);
                break;
            case (PadsInstrument pads, PadsParameters padsParameters):
                pads.LoadParameters(padsParameters);
                break;
            case (GmSynth general, GmSynthParameters generalParameters):
                general.LoadParameters(generalParameters);
                break;
        }
    }

    // Makros des AF Mono; danach wird ein Morph-Klang aufgelöst (außerhalb des Audio-Threads, legt Speicher an).
    private static void ApplyMono(MonoSynthParameters mono, Func<string, double, double> value)
    {
        mono.FilterCutoffHz = value("cutoff", mono.FilterCutoffHz);
        mono.FilterResonance = value("resonance", mono.FilterResonance * 100.0) / 100.0;
        mono.FilterDrive = 1.0 + (value("drive", (mono.FilterDrive - 1.0) * 20.0) / 20.0);
        mono.FilterEnvelopeAmountOctaves = value("filterEnvelope", mono.FilterEnvelopeAmountOctaves);
        mono.AmplitudeEnvelope.AttackMilliseconds = value("attack", mono.AmplitudeEnvelope.AttackMilliseconds);
        mono.AmplitudeEnvelope.ReleaseMilliseconds = value("release", mono.AmplitudeEnvelope.ReleaseMilliseconds);
        mono.GlideMilliseconds = value("glide", mono.GlideMilliseconds);
        mono.OutputGainDecibels = value("volume", mono.OutputGainDecibels);

        // Biss: Hüllkurven-Hub des Filters und Filter-Drive gemeinsam (±1 = halb bzw. doppelt).
        double bite = Math.Clamp(value("bite", 0.0) / 100.0, -1.0, 1.0);
        if (bite != 0.0)
        {
            double factor = Math.Pow(2.0, bite);
            mono.FilterEnvelopeAmountOctaves = Math.Clamp((mono.FilterEnvelopeAmountOctaves * factor) + (bite > 0.0 ? bite * 1.5 : 0.0), -8.0, 8.0);
            mono.FilterDrive = Math.Clamp(mono.FilterDrive * Math.Pow(1.6, bite), 0.5, 8.0);
        }

        // Länge: Abfall und Ausklang beider Hüllkurven (±1 = Viertel bzw. Vierfaches).
        double length = Math.Clamp(value("length", 0.0) / 100.0, -1.0, 1.0);
        if (length != 0.0)
        {
            double factor = Math.Pow(4.0, length);
            foreach (EnvelopeSettings envelope in (EnvelopeSettings[])[mono.AmplitudeEnvelope, mono.FilterEnvelope])
            {
                envelope.DecayMilliseconds = Math.Clamp(envelope.DecayMilliseconds * factor, 1.0, 20_000.0);
                envelope.ReleaseMilliseconds = Math.Clamp(envelope.ReleaseMilliseconds * factor, 1.0, 20_000.0);
            }
        }

        // Charakter: von sauber (−) zu rau und lebendig (+): Mixer-Sättigung, Stimmungsdrift und Übersprechen.
        double character = Math.Clamp(value("character", 0.0) / 100.0, -1.0, 1.0);
        if (character > 0.0)
        {
            mono.MixerDrive += (1.0 - mono.MixerDrive) * character * 0.8;
            mono.AnalogDriftAmount += (1.0 - mono.AnalogDriftAmount) * character * 0.6;
            mono.AnalogBleed += (1.0 - mono.AnalogBleed) * character * 0.4;
        }
        else if (character < 0.0)
        {
            double keep = 1.0 + character;
            mono.MixerDrive *= keep;
            mono.AnalogDriftAmount *= keep;
            mono.AnalogBleed *= keep;
        }

        mono.PadX = value("padX", mono.PadX * 100.0) / 100.0;
        mono.PadY = value("padY", mono.PadY * 100.0) / 100.0;
        mono.PadZ = value("padZ", mono.PadZ * 100.0) / 100.0;
    }

    /// <summary>
    /// Schnellregler auf einen Orgel-Klang anwenden, ohne die Pad-Wirkung aufzulösen (zum Speichern eigener Klänge:
    /// die Pad-Lage bleibt eine Lage und wird beim Laden wieder angewendet).
    /// </summary>
    public static TonewheelOrganParameters WithOrganMacros(TonewheelOrganParameters organ, IReadOnlyDictionary<string, double> macroValues)
    {
        ArgumentNullException.ThrowIfNull(organ);
        ArgumentNullException.ThrowIfNull(macroValues);
        double Value(string identifier, double fallback) => macroValues.TryGetValue(identifier, out double value) ? value : fallback;

        // Die Zugriegel der Karte sind die des oberen Manuals in der gerade gewählten Registrierung (A oder B).
        double[] upper = organ.ActiveUpperDrawbars;
        for (int drawbarIndex = 0; drawbarIndex < upper.Length && drawbarIndex < 9; drawbarIndex++)
        {
            upper[drawbarIndex] = Math.Round(Value("drawbar" + (drawbarIndex + 1).ToString(CultureInfo.InvariantCulture), upper[drawbarIndex]));
        }

        organ.KeyClick = Value("keyClick", organ.KeyClick * 100.0) / 100.0;
        organ.Drive = Value("drive", organ.Drive * 100.0) / 100.0;
        if (macroValues.TryGetValue("rotary", out double rotaryChoice))
        {
            // 0 aus, 1 langsam, 2 schnell, 3 Bremse (Rotoren stehen).
            organ.IsRotarySpeakerEnabled = rotaryChoice >= 0.5;
            organ.RotarySpeed = rotaryChoice >= 2.5 ? RotarySpeed.Stopped : rotaryChoice >= 1.5 ? RotarySpeed.Fast : RotarySpeed.Slow;
        }

        if (macroValues.TryGetValue("percussion", out double percussionChoice))
        {
            organ.IsPercussionEnabled = percussionChoice >= 0.5;
            organ.IsPercussionThirdHarmonic = percussionChoice >= 1.5;
        }

        organ.Volume = Value("volume", organ.Volume * 100.0) / 100.0;
        organ.Expression = Value("expression", organ.Expression * 100.0) / 100.0;
        organ.PadX = Value("padX", organ.PadX * 100.0) / 100.0;
        organ.PadY = Value("padY", organ.PadY * 100.0) / 100.0;
        organ.PadZ = Value("padZ", organ.PadZ * 100.0) / 100.0;
        return organ.Normalize();
    }

    /// <summary>
    /// Schnellregler auf einen FM-Klang anwenden, ohne den Morph aufzulösen (zum Anzeigen im Editor und zum Speichern eigener
    /// Klänge): Pad-Lage (Quellen der Matrix, im Morph-Modus die Überblendung), Helligkeit, Rückkopplung und Ausklang (im
    /// Hauptklang und in den Morph-Ecken, damit die Überblendung sie mitnimmt) und Makros 1–4. Liefert eine Kopie.
    /// </summary>
    public static FmPatch WithFmMacros(FmPatch patch, IReadOnlyDictionary<string, double> macroValues)
    {
        ArgumentNullException.ThrowIfNull(patch);
        ArgumentNullException.ThrowIfNull(macroValues);
        double Value(string identifier, double fallback) => macroValues.TryGetValue(identifier, out double value) ? value : fallback;
        double brightness = Value("brightness", 0.0) / 100.0;
        double? feedback = macroValues.TryGetValue("feedback", out double feedbackValue) ? feedbackValue : null;
        double release = Value("release", 0.0) / 100.0;
        FmPatch Tweak(FmPatch sound) => brightness == 0.0 && feedback is null && release == 0.0 ? sound.Clone() : FmPatchTweaks.Apply(sound, brightness, feedback, release);

        FmPatch result = Tweak(patch);
        for (int cornerIndex = 0; cornerIndex < result.MorphCorners.Length; cornerIndex++)
        {
            if (result.MorphCorners[cornerIndex] is { } corner)
            {
                result.MorphCorners[cornerIndex] = Tweak(corner);
            }
        }

        result.PadX = Value("padX", patch.PadX * 100.0) / 100.0;
        result.PadY = Value("padY", patch.PadY * 100.0) / 100.0;
        result.PadZ = Value("padZ", patch.PadZ * 100.0) / 100.0;

        // Makros 1–4: Schnellregler (automatisierbar) überschreiben die im Klang gespeicherten Werte.
        for (int macroIndex = 0; macroIndex < FmPatch.MacroCount; macroIndex++)
        {
            if (macroValues.TryGetValue(FmMacroIdentifier(macroIndex), out double macroValue))
            {
                result.MacroValues[macroIndex] = Math.Clamp(macroValue / 100.0, 0.0, 1.0);
            }
        }

        return result.Normalize();
    }

    /// <summary>
    /// Schnellregler auf einen Keys-Klang anwenden, ohne die Pad-Wirkung aufzulösen (zum Speichern eigener Klänge).
    /// </summary>
    public static KeysParameters WithKeysMacros(KeysParameters keys, IReadOnlyDictionary<string, double> macroValues)
    {
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(macroValues);
        if (macroValues.TryGetValue("brightness", out double brightness))
        {
            double delta = (brightness / 100.0) - keys.LayerA.Brightness;
            keys.LayerA.Brightness = Math.Clamp(brightness / 100.0, 0.0, 1.0);
            keys.LayerB.Brightness = Math.Clamp(keys.LayerB.Brightness + delta, 0.0, 1.0);
        }

        if (macroValues.TryGetValue("decay", out double decay))
        {
            double ratio = (decay / 100.0) / Math.Max(0.05, keys.LayerA.DecayFactor);
            keys.LayerA.DecayFactor = Math.Clamp(decay / 100.0, 0.3, 3.0);
            keys.LayerB.DecayFactor = Math.Clamp(keys.LayerB.DecayFactor * ratio, 0.3, 3.0);
        }

        if (macroValues.TryGetValue("tremolo", out double tremolo))
        {
            double delta = (tremolo / 100.0) - keys.LayerA.VariPanDepth;
            keys.LayerA.VariPanDepth = Math.Clamp(tremolo / 100.0, 0.0, 1.0);
            keys.LayerB.VariPanDepth = Math.Clamp(keys.LayerB.VariPanDepth + delta, 0.0, 1.0);
        }

        double Value(string identifier, double fallback) => macroValues.TryGetValue(identifier, out double value) ? value : fallback;
        keys.RoomAmount = Value("room", keys.RoomAmount * 100.0) / 100.0;
        keys.Volume = Value("volume", keys.Volume * 100.0) / 100.0;
        keys.Balance = Value("balance", keys.Balance * 100.0) / 100.0;
        keys.PadX = Value("padX", keys.PadX * 100.0) / 100.0;
        keys.PadY = Value("padY", keys.PadY * 100.0) / 100.0;
        keys.PadZ = Value("padZ", keys.PadZ * 100.0) / 100.0;
        return keys.Normalize();
    }

    private static IEnumerable<DrumSoundKind> HatKinds(DrumKitParameters drums)
        => drums.Sounds.Keys.Where(kind => kind.ToString().Contains("Hat", StringComparison.Ordinal));

    private static double? ReadFromParameters(InstrumentKind kind, object parameters, string identifier)
    {
        _ = kind;
        if (parameters is WaveParameters wave)
        {
            return WaveMacros.Read(wave, identifier);
        }

        if (parameters is PolyParameters poly)
        {
            return PolyMacros.Read(poly, identifier);
        }

        if (parameters is RackPatch rack)
        {
            return RackMacros.Read(rack, identifier);
        }

        if (parameters is SwarmParameters swarm)
        {
            return SwarmMacros.Read(swarm, identifier);
        }

        if (parameters is MateriaParameters materia)
        {
            return MateriaMacros.Read(materia, identifier);
        }

        if (parameters is VectorParameters vector)
        {
            return VectorMacros.Read(vector, identifier);
        }

        if (parameters is NebulaParameters nebula)
        {
            return NebulaMacros.Read(nebula, identifier);
        }

        if (parameters is PrismaParameters prisma)
        {
            return PrismaMacros.Read(prisma, identifier);
        }

        if (parameters is PadsParameters pads)
        {
            return PadsMacros.Read(pads, identifier);
        }

        if (parameters is GmSynthParameters general)
        {
            return GmMacros.Read(general, identifier);
        }

        if (parameters is SawParameters saw)
        {
            return SawMacros.Read(saw, identifier);
        }

        return (parameters, identifier) switch
        {
            (MonoSynthParameters mono, "cutoff") => mono.FilterCutoffHz,
            (MonoSynthParameters mono, "resonance") => mono.FilterResonance * 100.0,
            (MonoSynthParameters, "bite" or "length" or "character") => 0.0,
            (MonoSynthParameters mono, "glide") => mono.GlideMilliseconds,
            (MonoSynthParameters mono, "volume") => mono.OutputGainDecibels,
            (MonoSynthParameters mono, "padX") => mono.PadX * 100.0,
            (MonoSynthParameters mono, "padY") => mono.PadY * 100.0,
            (MonoSynthParameters mono, "padZ") => mono.PadZ * 100.0,
            (TonewheelOrganParameters organ, var drawbar) when drawbar.StartsWith("drawbar", StringComparison.Ordinal)
                && int.TryParse(drawbar.AsSpan(7), NumberStyles.Integer, CultureInfo.InvariantCulture, out int drawbarNumber)
                && drawbarNumber >= 1 && drawbarNumber <= organ.ActiveUpperDrawbars.Length => organ.ActiveUpperDrawbars[drawbarNumber - 1],
            (TonewheelOrganParameters organ, "keyClick") => organ.KeyClick * 100.0,
            (TonewheelOrganParameters organ, "drive") => organ.Drive * 100.0,
            (TonewheelOrganParameters organ, "rotary") => !organ.IsRotarySpeakerEnabled ? 0 : organ.RotarySpeed switch
            {
                RotarySpeed.Fast => 2,
                RotarySpeed.Stopped => 3,
                _ => 1,
            },
            (TonewheelOrganParameters organ, "percussion") => organ.IsPercussionEnabled ? (organ.IsPercussionThirdHarmonic ? 2 : 1) : 0,
            (TonewheelOrganParameters organ, "volume") => organ.Volume * 100.0,
            (TonewheelOrganParameters organ, "expression") => organ.Expression * 100.0,
            (TonewheelOrganParameters organ, "padX") => organ.PadX * 100.0,
            (TonewheelOrganParameters organ, "padY") => organ.PadY * 100.0,
            (TonewheelOrganParameters organ, "padZ") => organ.PadZ * 100.0,
            (KeysParameters keys, "brightness") => keys.LayerA.Brightness * 100.0,
            (KeysParameters keys, "decay") => keys.LayerA.DecayFactor * 100.0,
            (KeysParameters keys, "room") => keys.RoomAmount * 100.0,
            (KeysParameters keys, "volume") => keys.Volume * 100.0,
            (KeysParameters keys, "balance") => keys.Balance * 100.0,
            (KeysParameters keys, "tremolo") => keys.LayerA.VariPanDepth * 100.0,
            (KeysParameters keys, "padX") => keys.PadX * 100.0,
            (KeysParameters keys, "padY") => keys.PadY * 100.0,
            (KeysParameters keys, "padZ") => keys.PadZ * 100.0,
            (DrumKitParameters drums, "kickTune") => drums.Sounds[DrumSoundKind.Kick].TuneSemitones,
            (DrumKitParameters drums, "kickDecay") => drums.Sounds[DrumSoundKind.Kick].DecayFactor * 100.0,
            (DrumKitParameters drums, "snareTone") => drums.Sounds[DrumSoundKind.Snare].Tone * 100.0,
            (DrumKitParameters drums, "snareDecay") => drums.Sounds[DrumSoundKind.Snare].DecayFactor * 100.0,
            (DrumKitParameters drums, "hatDecay") => HatKinds(drums).Select(hat => drums.Sounds[hat].DecayFactor * 100.0).DefaultIfEmpty(100.0).First(),
            (DrumKitParameters drums, "hatTone") => HatKinds(drums).Select(hat => drums.Sounds[hat].Tone * 100.0).DefaultIfEmpty(50.0).First(),
            (DrumKitParameters drums, "volume") => drums.OutputGain * 100.0,
            (FmPatch patch, "feedback") => patch.FeedbackAmount,
            (FmPatch patch, "macro1") => patch.MacroValues[0] * 100.0,
            (FmPatch patch, "macro2") => patch.MacroValues[1] * 100.0,
            (FmPatch patch, "macro3") => patch.MacroValues[2] * 100.0,
            (FmPatch patch, "macro4") => patch.MacroValues[3] * 100.0,
            (FmPatch patch, "padX") => patch.PadX * 100.0,
            (FmPatch patch, "padY") => patch.PadY * 100.0,
            (FmPatch patch, "padZ") => patch.PadZ * 100.0,
            (FmPatch, "brightness" or "release") => 0.0,
            (SamplerVolume samplerVolume, "volume") => samplerVolume.Volume * 100.0,
            (SamplerParameters samplerParameters, "volume") => samplerParameters.Volume * 100.0,
            _ => null,
        };
    }
}

/// <summary>Parameter des Samplers für die Schnellregler (die Samples selbst bleiben unverändert).</summary>
/// <param name="Volume">Lautstärke 0 … 1.</param>
public sealed record SamplerVolume(double Volume);
