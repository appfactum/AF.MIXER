namespace AF.Mixer.Dsp.Instruments.Rack;

/// <summary>
/// Vocoder-Patches von AF.Rack. Welche Stimme spricht, steht in der Kopfleiste und gehört zur Spur; ohne Wahl spricht
/// ein mitgelieferter Satz.
/// </summary>
public static partial class RackFactoryPatches
{
    private static IEnumerable<RackFactoryPatch> vocoderPatches()
    {
        yield return RackPresets.Patch(
            "rack.vocoder-talking-circuit", "Talking Circuit", "Sprechender Schaltkreis", RackPresetCategories.Vocoder,
            "The basic vocoder patch: two saws are the carrier, the Voice module speaks. Choose the voice in the header.",
            "Der Grundpatch: Zwei Sägezähne sind der Träger, das Modul „Stimme“ spricht. Wer spricht, wählst du in der Kopfleiste.",
            builder =>
            {
                builder.Next(RackModuleCatalog.MidiType);
                (int first, int second) = (builder.Next("vco"), builder.Next("vco", ("fine", 0.08)));
                int mixer = builder.Next("mixer", ("level1", 0.7), ("level2", 0.7));
                int voice = builder.Next(RackInstrument.VoiceModuleType);
                int vocoder = builder.Next("vocoder");
                builder.Cable(first, "saw", mixer, "in1").Cable(second, "saw", mixer, "in2").Cable(mixer, "sum", vocoder, "left").Cable(voice, "audio", vocoder, "voice");
                return stereoOutput(builder, vocoder, 3.0, 150.0);
            });
        yield return RackPresets.Patch(
            "rack.vocoder-whispering-wind", "Whispering Wind", "Flüsternder Wind", RackPresetCategories.Vocoder,
            "Pink noise instead of an oscillator: the voice whispers. A slow LFO moves the formant.",
            "Rosa Rauschen statt Oszillator: Die Stimme flüstert. Ein langsamer LFO bewegt den Formant.",
            builder =>
            {
                builder.Next(RackModuleCatalog.MidiType);
                int noise = builder.Next("noise");
                int lfo = builder.Next("lfo", ("rate", 0.15));
                int depth = builder.Next("attenuator", ("a", 0.08));
                int voice = builder.Next(RackInstrument.VoiceModuleType);
                int vocoder = builder.Next("vocoder", ("character", 2.0), ("bands", 4.0), ("release", 90.0), ("width", 0.8));
                builder.Cable(noise, "white", vocoder, "left").Cable(voice, "audio", vocoder, "voice").Cable(lfo, "sine", depth, "a").Cable(depth, "a", vocoder, "formant");
                return stereoOutput(builder, vocoder, 60.0, 600.0);
            });
        yield return RackPresets.Patch(
            "rack.vocoder-sing-along", "Sing Along", "Singt mit", RackPresetCategories.Vocoder,
            "The oscillator follows the pitch of the voice through the quantizer. Sing into the microphone and hold any key.",
            "Der Oszillator folgt der Tonhöhe der Stimme über den Quantisierer. Ins Mikrofon singen und eine beliebige Taste halten.",
            builder =>
            {
                builder.Next(RackModuleCatalog.MidiType);
                int voice = builder.Next(RackInstrument.VoiceModuleType);
                int quantizer = builder.Next("quantizer", ("scale", 0.0));
                int vco = builder.Next("vco", ("pulseWidth", 0.25));
                int vocoder = builder.Next("vocoder", ("clarity", 0.8));
                builder.Cable(voice, "pitch", quantizer, "cv").Cable(quantizer, "pitch", vco, "pitch").Cable(vco, "saw", vocoder, "left").Cable(voice, "audio", vocoder, "voice");
                return stereoOutput(builder, vocoder, 4.0, 200.0);
            });
        yield return RackPresets.Patch(
            "rack.vocoder-syllable-steps", "Syllable Steps", "Silbenschritte", RackPresetCategories.Vocoder,
            "Every syllable moves the sequencer one step: speech plays the melody.",
            "Jede Silbe schiebt den Sequenzer einen Schritt weiter: Sprache spielt die Melodie.",
            builder =>
            {
                builder.Next(RackModuleCatalog.MidiType);
                int voice = builder.Next(RackInstrument.VoiceModuleType);
                int sequencer = builder.Next("sequencer", sequencerValues([0, 3, 7, 10, 12, 7, 5, 3], rate: 1));
                int vco = builder.Next("vco");
                int vocoder = builder.Next("vocoder", ("bands", 2.0));
                builder.Cable(voice, "gate", sequencer, "clock").Cable(sequencer, "pitch", vco, "pitch").Cable(vco, "saw", vocoder, "left").Cable(voice, "audio", vocoder, "voice");
                return stereoOutput(builder, vocoder, 3.0, 180.0);
            });
        yield return RackPresets.Patch(
            "rack.vocoder-chord-choir", "Chord Choir", "Akkordchor", RackPresetCategories.Vocoder,
            "Three oscillators as a minor chord on one key, soft bands, long release and echo.",
            "Drei Oszillatoren als Mollakkord auf einer Taste, weiche Bänder, langes Ausklingen und Echo.",
            builder =>
            {
                builder.Next(RackModuleCatalog.MidiType);
                (int root, int third, int fifth) = (builder.Next("vco"), builder.Next("vco", ("fine", 3.0)), builder.Next("vco", ("fine", 7.0)));
                int mixer = builder.Next("mixer", ("level1", 0.6), ("level2", 0.5), ("level3", 0.5));
                int voice = builder.Next(RackInstrument.VoiceModuleType);
                int vocoder = builder.Next("vocoder", ("character", 2.0), ("bands", 4.0), ("release", 120.0), ("width", 0.7));
                builder.Cable(root, "saw", mixer, "in1").Cable(third, "saw", mixer, "in2").Cable(fifth, "saw", mixer, "in3").Cable(mixer, "sum", vocoder, "left").Cable(voice, "audio", vocoder, "voice");
                return stereoOutput(builder, vocoder, 60.0, 700.0);
            });
        yield return RackPresets.Patch(
            "rack.vocoder-stutter", "Stutter Machine", "Stottermaschine", RackPresetCategories.Vocoder,
            "The clock freezes the vocoder on every second eighth: syllables get stuck in time with the song.",
            "Der Taktgeber friert den Vocoder auf jeder zweiten Achtel ein: Silben bleiben im Takt hängen.",
            builder =>
            {
                builder.Next(RackModuleCatalog.MidiType);
                int vco = builder.Next("vco", ("pulseWidth", 0.2));
                int clock = builder.Next("clock");
                int voice = builder.Next(RackInstrument.VoiceModuleType);
                int vocoder = builder.Next("vocoder", ("character", 1.0), ("bands", 2.0), ("release", 15.0));
                builder.Cable(vco, "pulse", vocoder, "left").Cable(voice, "audio", vocoder, "voice").Cable(clock, "quarter", vocoder, "hold");
                return stereoOutput(builder, vocoder, 2.0, 90.0);
            });
        yield return RackPresets.Patch(
            "rack.vocoder-talking-filter", "Talking Filter", "Sprechendes Filter", RackPresetCategories.Vocoder,
            "No vocoder at all: the level of the voice opens a resonant ladder filter.",
            "Ganz ohne Vocoder: Der Pegel der Stimme öffnet ein resonantes Ladder-Filter.",
            builder =>
            {
                builder.Next(RackModuleCatalog.MidiType);
                int vco = builder.Next("vco", ("octave", -1.0));
                int voice = builder.Next(RackInstrument.VoiceModuleType);
                int filter = builder.Next("ladder", ("cutoff", 180.0), ("resonance", 0.65), ("drive", 0.4), ("cv2", 0.6));
                int envelope = builder.Next("adsr", ("attack", 2.0), ("decay", 300.0), ("sustain", 1.0), ("release", 200.0));
                int amplifier = builder.Next("vca");
                int output = builder.Next(RackModuleCatalog.OutputType);
                return builder.Cable(vco, "saw", filter, "audio").Cable(voice, "level", filter, "cv2").Cable(filter, "lowpass", amplifier, "audio")
                    .Cable(envelope, "envelope", amplifier, "cv").Cable(amplifier, "out", output, "left");
            });
        yield return RackPresets.Patch(
            "rack.vocoder-metal-mouth", "Metal Mouth", "Metallmund", RackPresetCategories.Vocoder,
            "Two oscillators in a ring modulator as carrier: a metallic, inharmonic voice from ten classic bands.",
            "Zwei Oszillatoren im Ringmodulator als Träger: eine metallische, schräge Stimme aus wenigen klassischen Bändern.",
            builder =>
            {
                builder.Next(RackModuleCatalog.MidiType);
                (int first, int second) = (builder.Next("vco"), builder.Next("vco", ("fine", 6.3)));
                int ring = builder.Next("ringmod");
                int voice = builder.Next(RackInstrument.VoiceModuleType);
                int vocoder = builder.Next("vocoder", ("character", 1.0), ("bands", 1.0), ("formant", -2.0));
                builder.Cable(first, "pulse", ring, "x").Cable(second, "saw", ring, "y").Cable(ring, "out", vocoder, "left").Cable(voice, "audio", vocoder, "voice");
                return stereoOutput(builder, vocoder, 3.0, 160.0);
            });
    }

    // Beide Seiten des Vocoders über je einen VCA mit gemeinsamer Hüllkurve an den Ausgang.
    private static RackPatchBuilder stereoOutput(RackPatchBuilder builder, int vocoder, double attackMilliseconds, double releaseMilliseconds)
    {
        int envelope = builder.Next("adsr", ("attack", attackMilliseconds), ("decay", 300.0), ("sustain", 1.0), ("release", releaseMilliseconds));
        (int left, int right) = (builder.Next("vca"), builder.Next("vca"));
        int output = builder.Next(RackModuleCatalog.OutputType);
        return builder.Cable(vocoder, "left", left, "audio").Cable(vocoder, "right", right, "audio").Cable(envelope, "envelope", left, "cv").Cable(envelope, "envelope", right, "cv")
            .Cable(left, "out", output, "left").Cable(right, "out", output, "right");
    }
}
