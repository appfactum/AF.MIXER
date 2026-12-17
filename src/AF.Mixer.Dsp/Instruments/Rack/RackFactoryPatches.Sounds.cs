namespace AF.Mixer.Dsp.Instruments.Rack;

/// <summary>
/// Die weiteren Werks-Patches: Grundlagen, 14 Sequenzen nach dem Vorbild der Berliner Schule, von Jean-Michel Jarre,
/// Tangerine Dream, Kraftwerk und Giorgio Moroder, Bässe, Leads sowie Perkussion und Effekte. Die Sequenzen laufen im
/// Betrieb „Taste“: eine gehaltene Taste startet die Folge bei Schritt 1 und transponiert sie (C4 = wie eingestellt).
/// </summary>
public static partial class RackFactoryPatches
{
    static partial void AddFactoryPatches(List<RackFactoryPatch> patches)
    {
        patches.AddRange(
        [
            // ---- Grundlagen ----
            RackPresets.Patch(
                "rack.two-oscillators", "Two Oscillators", "Zwei Oszillatoren", RackPresetCategories.Basics,
                "Saw and pulse of two VCOs, slightly detuned, through the mixer into the ladder filter – the classic analog fatness.",
                "Sägezahn und Puls zweier VCOs, leicht gegeneinander verstimmt, über den Mischer ins Ladder-Filter – die klassische analoge Breite.",
                builder =>
                {
                    int midi = builder.Next(RackModuleCatalog.MidiType);
                    int first = builder.Next("vco");
                    int second = builder.Next("vco", ("fine", 0.08), ("pulseWidth", 0.4));
                    int mixer = builder.Next("mixer", ("level1", 0.7), ("level2", 0.6));
                    int filter = builder.Next("ladder", ("cutoff", 900.0), ("resonance", 0.2), ("cv2", 0.3));
                    int envelope = builder.Next("adsr", ("attack", 6.0), ("decay", 500.0), ("sustain", 0.6), ("release", 300.0));
                    int amplifier = builder.Next("vca");
                    int output = builder.Next(RackModuleCatalog.OutputType);
                    builder.Next("scope");
                    _ = midi;
                    return builder.Cable(first, "saw", mixer, "in1").Cable(second, "pulse", mixer, "in2").Cable(mixer, "sum", filter, "audio")
                        .Cable(filter, "lowpass", amplifier, "audio").Cable(amplifier, "out", output, "left")
                        .Cable(envelope, "envelope", amplifier, "cv").Cable(envelope, "envelope", filter, "cv2");
                }),
            RackPresets.Patch(
                "rack.filter-sweep", "Filter Sweep", "Filterfahrt", RackPresetCategories.Basics,
                "A slow LFO and the envelope are mixed into the filter CV: hold a note and listen to the resonance wander.",
                "Ein langsamer LFO und die Hüllkurve werden in die Filter-CV gemischt: Ton halten und der Resonanz beim Wandern zuhören.",
                builder =>
                {
                    builder.Next(RackModuleCatalog.MidiType);
                    int vco = builder.Next("vco");
                    int filter = builder.Next("ladder", ("cutoff", 400.0), ("resonance", 0.6), ("cv2", 0.25));
                    int envelope = builder.Next("adsr", ("attack", 40.0), ("decay", 900.0), ("sustain", 0.7), ("release", 700.0));
                    int amplifier = builder.Next("vca");
                    int lfo = builder.Next("lfo", ("rate", 0.15));
                    int cvMixer = builder.Next("mixer", ("level1", 0.6), ("level2", 1.0));
                    int output = builder.Next(RackModuleCatalog.OutputType);
                    builder.Next("scope");
                    return builder.Cable(vco, "saw", filter, "audio").Cable(filter, "lowpass", amplifier, "audio").Cable(amplifier, "out", output, "left")
                        .Cable(envelope, "envelope", amplifier, "cv").Cable(lfo, "sine", cvMixer, "in1").Cable(envelope, "envelope", cvMixer, "in2")
                        .Cable(cvMixer, "sum", filter, "cv2");
                }),
            RackPresets.Patch(
                "rack.macro-patch", "Macro Patch", "Makro-Patch", RackPresetCategories.Basics,
                "The Macros module drives the patch: M1 brightness, M2 pulse width, M3 echo time, M4 vibrato speed. The same four knobs are on the instrument card and in the Playground.",
                "Das Makro-Modul steuert den Patch: M1 Helligkeit, M2 Pulsbreite, M3 Echozeit, M4 Vibrato-Tempo. Dieselben vier Regler stehen auf der Instrumentkarte und im Spielplatz.",
                builder =>
                {
                    builder.Next(RackModuleCatalog.MidiType);
                    int macro = builder.Next(RackModuleCatalog.MacroType, ("m1", 0.5), ("m2", 0.3), ("m3", 0.3), ("m4", 0.3));
                    int vco = builder.Next("vco", ("pulseWidth", 0.15), ("fm", 0.012));
                    int filter = builder.Next("ladder", ("cutoff", 250.0), ("resonance", 0.3), ("cv2", 0.4));
                    int envelope = builder.Next("adsr", ("attack", 8.0), ("decay", 600.0), ("sustain", 0.7), ("release", 400.0));
                    int amplifier = builder.Next("vca");
                    int delay = builder.Next("delay", ("time", 250.0), ("feedback", 0.4), ("mix", 0.3));
                    int lfo = builder.Next("lfo", ("rate", 2.0));
                    int output = builder.Next(RackModuleCatalog.OutputType);
                    return builder.Cable(vco, "pulse", filter, "audio").Cable(filter, "lowpass", amplifier, "audio").Cable(amplifier, "out", delay, "audio")
                        .Cable(delay, "out", output, "left").Cable(envelope, "envelope", amplifier, "cv")
                        .Cable(macro, "m1", filter, "cv2").Cable(macro, "m2", vco, "pulseWidth").Cable(macro, "m3", delay, "time")
                        .Cable(macro, "m4", lfo, "rate").Cable(lfo, "sine", vco, "fm");
                }),

            // ---- Sequenzen ----
            sequencePatch(
                "rack.berlin-sequence", "Berlin Sequence", "Berliner Sequenz",
                "Sixteenth notes in the spirit of Tangerine Dream: hold a key and the sequence runs, transposed by the key. A very slow LFO opens and closes the resonant filter.",
                "Sechzehntel im Geist von Tangerine Dream: Taste halten, die Folge läuft und folgt der Taste. Ein sehr langsamer LFO öffnet und schließt das resonante Filter.",
                [0, 12, 3, 0, 7, 12, 10, 7], rate: 1, wave: "saw", vco: [],
                filter: [("cutoff", 450.0), ("resonance", 0.55), ("drive", 0.3), ("cv2", 0.35)],
                envelope: [("attack", 2.0), ("decay", 180.0), ("sustain", 0.15), ("release", 120.0)],
                delay: [("sync", 1.0), ("time", delaySync(5)), ("feedback", 0.45), ("mix", 0.3)],
                lfoRate: 0.07, lfoTarget: "filter"),
            sequencePatch(
                "rack.phaedra-drift", "Phaedra Drift", "Phaedra-Drift",
                "Eighth notes through a band-pass that drifts with a slow LFO, long echoes – early Berlin School.",
                "Achtel durch einen Bandpass, der mit einem langsamen LFO wandert, lange Echos – frühe Berliner Schule.",
                [0, 7, 12, 15, 12, 7, 3, 7], rate: 0, wave: "pulse", vco: [("pulseWidth", 0.3)],
                filter: [("cutoff", 700.0), ("resonance", 0.5), ("mode", 1.0), ("cv2", 0.2)],
                envelope: [("attack", 4.0), ("decay", 300.0), ("sustain", 0.3), ("release", 400.0)],
                delay: [("sync", 1.0), ("time", delaySync(8)), ("feedback", 0.6), ("mix", 0.4)],
                lfoRate: 0.05, lfoTarget: "filter", isMultimode: true),
            sequencePatch(
                "rack.rubycon-pulse", "Rubycon Pulse", "Rubycon-Puls",
                "A pulse wave whose width breathes with the LFO, the sequence running back and forth (pendulum).",
                "Eine Pulswelle, deren Breite mit dem LFO atmet; die Folge läuft hin und her (Pendel).",
                [0, 3, 7, 10, 12, 15, 19, 24], rate: 1, wave: "pulse", vco: [("pulseWidth", 0.35)],
                filter: [("cutoff", 900.0), ("resonance", 0.35), ("cv2", 0.3)],
                envelope: [("attack", 2.0), ("decay", 140.0), ("sustain", 0.0), ("release", 90.0)],
                delay: [("sync", 1.0), ("time", delaySync(7)), ("feedback", 0.35), ("mix", 0.25)],
                lfoRate: 0.3, lfoTarget: "pulseWidth", direction: 2),
            sequencePatch(
                "rack.oxygene-arp", "Oxygene Arpeggio", "Oxygène-Arpeggio",
                "Minor-chord triplets with a soft multimode filter and a dotted echo, after Jean-Michel Jarre.",
                "Moll-Triolen mit weichem Multimode-Filter und punktiertem Echo, nach Jean-Michel Jarre.",
                [0, 3, 7, 12, 15, 12, 7, 3], rate: 3, wave: "saw", vco: [],
                filter: [("cutoff", 1_600.0), ("resonance", 0.2), ("cv2", 0.2)],
                envelope: [("attack", 5.0), ("decay", 260.0), ("sustain", 0.25), ("release", 300.0)],
                delay: [("sync", 1.0), ("time", delaySync(9)), ("feedback", 0.5), ("mix", 0.35)],
                lfoRate: 0.0, lfoTarget: string.Empty, isMultimode: true),
            sequencePatch(
                "rack.equinoxe-sequence", "Equinoxe Sequence", "Equinoxe-Sequenz",
                "Octave-bouncing bass sequence with a driven ladder filter – the pulse of late-70s French electronics.",
                "Oktavspringende Bass-Sequenz mit angezerrtem Ladder-Filter – der Puls der französischen Elektronik der späten 70er.",
                [0, 12, 0, 12, 0, 12, 10, 12], rate: 1, wave: "saw", vco: [("octave", -1.0)],
                filter: [("cutoff", 400.0), ("resonance", 0.5), ("drive", 0.4), ("cv2", 0.4)],
                envelope: [("attack", 1.0), ("decay", 120.0), ("sustain", 0.0), ("release", 80.0)],
                delay: [("sync", 1.0), ("time", delaySync(4)), ("feedback", 0.25), ("mix", 0.2)],
                lfoRate: 0.0, lfoTarget: string.Empty),
            sequencePatch(
                "rack.autobahn-bass", "Autobahn Bass", "Autobahn-Bass",
                "A plain square-wave bass in eighth notes with rests – driving and dry, like a Kraftwerk bass line.",
                "Ein schlichter Rechteck-Bass in Achteln mit Pausen – treibend und trocken wie eine Bassfigur von Kraftwerk.",
                [0, 0, 7, 0, 5, 0, 7, 10], rate: 0, wave: "pulse", vco: [("octave", -1.0), ("pulseWidth", 0.5)],
                filter: [("cutoff", 700.0), ("resonance", 0.15), ("cv2", 0.25)],
                envelope: [("attack", 1.0), ("decay", 160.0), ("sustain", 0.1), ("release", 60.0)],
                delay: null, lfoRate: 0.0, lfoTarget: string.Empty, gates: [1, 0, 1, 1, 1, 0, 1, 1]),
            RackPresets.Patch(
                "rack.computer-world", "Number Cruncher", "Zahlenwerk", RackPresetCategories.Sequences,
                "Random notes: on every step the Sample & Hold picks a voltage from noise, the quantizer rounds it to C minor pentatonic and the key transposes it. Bleeps in the spirit of 1981.",
                "Zufallsnoten: bei jedem Schritt greift Sample & Hold eine Spannung aus dem Rauschen, der Quantisierer rundet sie auf C-Moll-Pentatonik, die Taste transponiert. Piepser im Geist von 1981.",
                builder =>
                {
                    int midi = builder.Next(RackModuleCatalog.MidiType);
                    int sequencer = builder.Next("sequencer", sequencerValues([0, 0, 0, 0, 0, 0, 0, 0], rate: 1));
                    int sampleHold = builder.Next("sampleHold");
                    int scale = builder.Next("attenuator", ("a", 0.2), ("b", 0.0));
                    int quantizer = builder.Next("quantizer", ("scale", 4.0), ("root", 0.0));
                    int pitchMixer = builder.Next("mixer", ("level1", 1.0), ("level2", 1.0), ("level3", 0.0), ("level4", 0.0));
                    int vco = builder.Next("vco", ("pulseWidth", 0.5));
                    int filter = builder.Next("multimode", ("cutoff", 2_200.0), ("resonance", 0.3), ("cv2", 0.2));
                    int envelope = builder.Next("adsr", ("attack", 1.0), ("decay", 90.0), ("sustain", 0.0), ("release", 40.0));
                    int amplifier = builder.Next("vca");
                    int delay = builder.Next("delay", ("sync", 1.0), ("time", delaySync(1)), ("feedback", 0.3), ("mix", 0.25));
                    int output = builder.Next(RackModuleCatalog.OutputType);
                    builder.Next("scope");
                    return builder.Cable(sequencer, "gate", sampleHold, "trigger").Cable(sampleHold, "out", scale, "a").Cable(scale, "a", quantizer, "cv")
                        .Cable(quantizer, "pitch", pitchMixer, "in1").Cable(midi, "pitch", pitchMixer, "in2").Cable(pitchMixer, "sum", vco, "pitch")
                        .Cable(vco, "pulse", filter, "audio").Cable(filter, "out", amplifier, "audio").Cable(amplifier, "out", delay, "audio")
                        .Cable(delay, "out", output, "left").Cable(sequencer, "gate", envelope, "gate").Cable(envelope, "envelope", amplifier, "cv")
                        .Cable(envelope, "envelope", filter, "cv2");
                }),
            RackPresets.Patch(
                "rack.trans-europe", "Trans-Europe", "Trans-Europa", RackPresetCategories.Sequences,
                "Two sawtooth VCOs a fifth apart play the same sequence: the attenuator adds a fixed 7/12 V to the second pitch. Steady eighths like a train on the rails.",
                "Zwei Sägezahn-VCOs im Quintabstand spielen dieselbe Folge: Der Abschwächer legt feste 7/12 V auf die zweite Tonhöhe. Gleichmäßige Achtel wie ein Zug auf den Schienen.",
                builder =>
                {
                    builder.Next(RackModuleCatalog.MidiType);
                    int sequencer = builder.Next("sequencer", sequencerValues([0, 0, 12, 0, 0, 10, 0, 7], rate: 0));
                    int fifth = builder.Next("attenuator", ("a", 7.0 / 120.0), ("b", 0.0));
                    int pitchMixer = builder.Next("mixer", ("level1", 1.0), ("level2", 1.0), ("level3", 0.0), ("level4", 0.0));
                    int first = builder.Next("vco");
                    int second = builder.Next("vco", ("fine", -0.05));
                    int audioMixer = builder.Next("mixer", ("level1", 0.6), ("level2", 0.5));
                    int filter = builder.Next("ladder", ("cutoff", 800.0), ("resonance", 0.3), ("cv2", 0.3));
                    int envelope = builder.Next("adsr", ("attack", 3.0), ("decay", 250.0), ("sustain", 0.3), ("release", 150.0));
                    int amplifier = builder.Next("vca");
                    int delay = builder.Next("delay", ("sync", 1.0), ("time", delaySync(8)), ("feedback", 0.35), ("mix", 0.25));
                    int output = builder.Next(RackModuleCatalog.OutputType);
                    return builder.Cable(sequencer, "pitch", first, "pitch").Cable(sequencer, "pitch", pitchMixer, "in1").Cable(fifth, "a", pitchMixer, "in2")
                        .Cable(pitchMixer, "sum", second, "pitch").Cable(first, "saw", audioMixer, "in1").Cable(second, "saw", audioMixer, "in2")
                        .Cable(audioMixer, "sum", filter, "audio").Cable(filter, "lowpass", amplifier, "audio").Cable(amplifier, "out", delay, "audio")
                        .Cable(delay, "out", output, "left").Cable(sequencer, "gate", envelope, "gate").Cable(envelope, "envelope", amplifier, "cv")
                        .Cable(envelope, "envelope", filter, "cv2");
                }),
            sequencePatch(
                "rack.stratosfear-echo", "Stratosfear Echo", "Stratosfear-Echo",
                "A resonant sixteenth sequence drowned in dotted echoes, the filter breathing slowly.",
                "Eine resonante Sechzehntel-Folge in punktierten Echos, das Filter atmet langsam.",
                [0, 7, 10, 12, 7, 3, 5, 7], rate: 1, wave: "saw", vco: [],
                filter: [("cutoff", 650.0), ("resonance", 0.65), ("cv2", 0.3)],
                envelope: [("attack", 2.0), ("decay", 170.0), ("sustain", 0.1), ("release", 150.0)],
                delay: [("sync", 1.0), ("time", delaySync(7)), ("feedback", 0.7), ("mix", 0.45)],
                lfoRate: 0.12, lfoTarget: "filter"),
            sequencePatch(
                "rack.random-bubbles", "Random Bubbles", "Zufallsblasen",
                "The sequencer picks its steps at random; a sine through a singing filter makes them bubble.",
                "Der Sequenzer wählt seine Schritte zufällig; ein Sinus durch ein singendes Filter lässt sie blubbern.",
                [0, 3, 7, 10, 12, 15, 19, 22], rate: 1, wave: "sine", vco: [],
                filter: [("cutoff", 1_500.0), ("resonance", 0.8), ("cv2", 0.2)],
                envelope: [("attack", 1.0), ("decay", 80.0), ("sustain", 0.0), ("release", 60.0)],
                delay: [("sync", 1.0), ("time", delaySync(2)), ("feedback", 0.5), ("mix", 0.35)],
                lfoRate: 0.0, lfoTarget: string.Empty, direction: 3),
            sequencePatch(
                "rack.synth-pop-arp", "Synth-Pop Arpeggio", "Synthpop-Arpeggio",
                "Octave arpeggio with a hollow pulse wave – early-80s synth pop.",
                "Oktav-Arpeggio mit hohler Pulswelle – Synthpop der frühen 80er.",
                [0, 12, 7, 12, 3, 12, 7, 12], rate: 1, wave: "pulse", vco: [("pulseWidth", 0.35)],
                filter: [("cutoff", 1_400.0), ("resonance", 0.2), ("cv2", 0.25)],
                envelope: [("attack", 2.0), ("decay", 150.0), ("sustain", 0.2), ("release", 100.0)],
                delay: [("sync", 1.0), ("time", delaySync(5)), ("feedback", 0.3), ("mix", 0.25)],
                lfoRate: 0.0, lfoTarget: string.Empty),
            RackPresets.Patch(
                "rack.wavefold-sequence", "Wavefold Sequence", "Wavefolder-Sequenz", RackPresetCategories.Sequences,
                "A sine sequence through the wavefolder; a slow LFO adds and removes folds – glassy West-Coast colours.",
                "Eine Sinus-Folge durch den Wavefolder; ein langsamer LFO fügt Faltungen hinzu und nimmt sie weg – gläserne Westküsten-Farben.",
                builder =>
                {
                    builder.Next(RackModuleCatalog.MidiType);
                    int sequencer = builder.Next("sequencer", sequencerValues([0, 7, 12, 3, 10, 7, 15, 12], rate: 1));
                    int vco = builder.Next("vco");
                    int folder = builder.Next("wavefolder", ("fold", 0.2), ("symmetry", 0.1));
                    int filter = builder.Next("multimode", ("cutoff", 4_000.0), ("resonance", 0.1), ("cv1", 0.0));
                    int envelope = builder.Next("adsr", ("attack", 2.0), ("decay", 200.0), ("sustain", 0.2), ("release", 150.0));
                    int amplifier = builder.Next("vca");
                    int lfo = builder.Next("lfo", ("rate", 0.2));
                    int delay = builder.Next("delay", ("sync", 1.0), ("time", delaySync(5)), ("feedback", 0.4), ("mix", 0.3));
                    int output = builder.Next(RackModuleCatalog.OutputType);
                    builder.Next("scope");
                    return builder.Cable(sequencer, "pitch", vco, "pitch").Cable(vco, "sine", folder, "audio").Cable(lfo, "sine", folder, "fold")
                        .Cable(folder, "out", filter, "audio").Cable(filter, "out", amplifier, "audio").Cable(amplifier, "out", delay, "audio")
                        .Cable(delay, "out", output, "left").Cable(sequencer, "gate", envelope, "gate").Cable(envelope, "envelope", amplifier, "cv");
                }),
            sequencePatch(
                "rack.munich-pulse", "Munich Pulse", "Münchner Puls",
                "Octave sixteenths with an eighth-note echo – the disco pulse of the late 70s Munich sound.",
                "Oktav-Sechzehntel mit Achtel-Echo – der Disco-Puls des Münchner Sounds der späten 70er.",
                [0, 12, 7, 19, 10, 22, 7, 19], rate: 1, wave: "saw", vco: [("octave", -1.0)],
                filter: [("cutoff", 600.0), ("resonance", 0.35), ("cv2", 0.3)],
                envelope: [("attack", 1.0), ("decay", 110.0), ("sustain", 0.05), ("release", 70.0)],
                delay: [("sync", 1.0), ("time", delaySync(5)), ("feedback", 0.3), ("mix", 0.3)],
                lfoRate: 0.0, lfoTarget: string.Empty),
            sequencePatch(
                "rack.night-drive", "Night Drive", "Nachtfahrt",
                "A long, hypnotic 16th line on six steps against the bar – the pattern shifts every beat. Kraftwerk meets Berlin.",
                "Eine lange, hypnotische Sechzehntel-Linie mit sechs Schritten gegen den Takt – das Muster verschiebt sich jeden Schlag. Kraftwerk trifft Berlin.",
                [0, 7, 3, 10, 5, 12, 0, 0], rate: 1, wave: "saw", vco: [("octave", -1.0)],
                filter: [("cutoff", 550.0), ("resonance", 0.45), ("drive", 0.2), ("cv2", 0.35)],
                envelope: [("attack", 1.0), ("decay", 130.0), ("sustain", 0.1), ("release", 90.0)],
                delay: [("sync", 1.0), ("time", delaySync(8)), ("feedback", 0.4), ("mix", 0.25)],
                lfoRate: 0.09, lfoTarget: "filter", length: 6),

            // ---- Bässe ----
            RackPresets.Patch(
                "rack.fat-bass", "Fat Bass", "Fetter Bass", RackPresetCategories.Bass,
                "Saw and pulse of one VCO mixed one octave down into a driven ladder filter – big analog bass.",
                "Sägezahn und Puls eines VCOs eine Oktave tiefer gemischt in ein angezerrtes Ladder-Filter – großer analoger Bass.",
                builder => monoVoice(builder, [("octave", -1.0), ("pulseWidth", 0.4)], ["saw", "pulse"],
                    [("cutoff", 300.0), ("resonance", 0.25), ("drive", 0.5), ("cv2", 0.35)],
                    [("attack", 2.0), ("decay", 350.0), ("sustain", 0.5), ("release", 120.0)], midiValues: [])),
            RackPresets.Patch(
                "rack.acid-squelch", "Acid Squelch", "Acid-Quietschen", RackPresetCategories.Bass,
                "Saw bass with high resonance, short filter envelope and glide on overlapping notes (legato).",
                "Sägezahn-Bass mit hoher Resonanz, kurzer Filterhüllkurve und Glide bei überlappenden Noten (Legato).",
                builder => monoVoice(builder, [("octave", -1.0)], ["saw"],
                    [("cutoff", 250.0), ("resonance", 0.78), ("drive", 0.3), ("cv2", 0.45)],
                    [("attack", 1.0), ("decay", 200.0), ("sustain", 0.0), ("release", 60.0)], midiValues: [("glide", 60.0), ("legato", 1.0)])),
            RackPresets.Patch(
                "rack.sub-pulse", "Sub Pulse", "Sub-Puls", RackPresetCategories.Bass,
                "A sine one octave down plus a narrow pulse: deep and clear, the pulse gives it definition.",
                "Ein Sinus eine Oktave tiefer plus ein schmaler Puls: tief und klar, der Puls gibt Kontur.",
                builder =>
                {
                    builder.Next(RackModuleCatalog.MidiType);
                    int sub = builder.Next("vco", ("octave", -1.0));
                    int pulse = builder.Next("vco", ("pulseWidth", 0.25));
                    int mixer = builder.Next("mixer", ("level1", 0.9), ("level2", 0.35));
                    int filter = builder.Next("ladder", ("cutoff", 900.0), ("resonance", 0.1), ("cv2", 0.2));
                    int envelope = builder.Next("adsr", ("attack", 2.0), ("decay", 500.0), ("sustain", 0.7), ("release", 150.0));
                    int amplifier = builder.Next("vca");
                    int output = builder.Next(RackModuleCatalog.OutputType);
                    return builder.Cable(sub, "sine", mixer, "in1").Cable(pulse, "pulse", mixer, "in2").Cable(mixer, "sum", filter, "audio")
                        .Cable(filter, "lowpass", amplifier, "audio").Cable(amplifier, "out", output, "left").Cable(envelope, "envelope", amplifier, "cv")
                        .Cable(envelope, "envelope", filter, "cv2");
                }),
            RackPresets.Patch(
                "rack.robot-bass", "Robot Bass", "Roboter-Bass", RackPresetCategories.Bass,
                "Square wave, short and dry – staccato bass for machine music.",
                "Rechteck, kurz und trocken – Staccato-Bass für Maschinenmusik.",
                builder => monoVoice(builder, [("octave", -1.0), ("pulseWidth", 0.5)], ["pulse"],
                    [("cutoff", 500.0), ("resonance", 0.3), ("cv2", 0.4)],
                    [("attack", 1.0), ("decay", 90.0), ("sustain", 0.0), ("release", 50.0)], midiValues: [], isMultimode: true)),
            RackPresets.Patch(
                "rack.fm-growl", "FM Growl", "FM-Knurren", RackPresetCategories.Bass,
                "A sine VCO modulates the frequency of a saw bass: growling overtones that change with every key.",
                "Ein Sinus-VCO moduliert die Frequenz eines Sägezahn-Basses: knurrende Obertöne, die sich mit jeder Taste ändern.",
                builder =>
                {
                    builder.Next(RackModuleCatalog.MidiType);
                    int modulator = builder.Next("vco");
                    int carrier = builder.Next("vco", ("octave", -1.0), ("fm", 0.25));
                    int filter = builder.Next("ladder", ("cutoff", 500.0), ("resonance", 0.3), ("drive", 0.6), ("cv2", 0.3));
                    int envelope = builder.Next("adsr", ("attack", 2.0), ("decay", 400.0), ("sustain", 0.6), ("release", 150.0));
                    int amplifier = builder.Next("vca");
                    int output = builder.Next(RackModuleCatalog.OutputType);
                    return builder.Cable(modulator, "sine", carrier, "fm").Cable(carrier, "saw", filter, "audio").Cable(filter, "lowpass", amplifier, "audio")
                        .Cable(amplifier, "out", output, "left").Cable(envelope, "envelope", amplifier, "cv").Cable(envelope, "envelope", filter, "cv2");
                }),

            // ---- Leads ----
            RackPresets.Patch(
                "rack.oxygene-lead", "Oxygene Lead", "Oxygène-Lead", RackPresetCategories.Lead,
                "Soft saw and pulse lead with glide and a long echo. The mod wheel brings in vibrato.",
                "Weicher Lead aus Sägezahn und Puls mit Glide und langem Echo. Das Modulationsrad bringt Vibrato.",
                builder => leadVoice(builder, ["saw", "pulse"], [("pulseWidth", 0.4)],
                    [("cutoff", 2_500.0), ("resonance", 0.1), ("cv2", 0.1)],
                    [("attack", 30.0), ("decay", 600.0), ("sustain", 0.8), ("release", 500.0)],
                    [("glide", 40.0)], [("sync", 1.0), ("time", delaySync(9)), ("feedback", 0.45), ("mix", 0.3)], isMultimode: true)),
            RackPresets.Patch(
                "rack.berlin-solo", "Berlin Solo", "Berliner Solo", RackPresetCategories.Lead,
                "Saw lead with portamento between overlapping notes, resonant filter and echo – for long solos over a sequence.",
                "Sägezahn-Lead mit Portamento zwischen überlappenden Noten, resonantem Filter und Echo – für lange Soli über einer Sequenz.",
                builder => leadVoice(builder, ["saw"], [],
                    [("cutoff", 1_800.0), ("resonance", 0.4), ("cv2", 0.2)],
                    [("attack", 20.0), ("decay", 800.0), ("sustain", 0.7), ("release", 600.0)],
                    [("glide", 120.0), ("legato", 1.0)], [("sync", 1.0), ("time", delaySync(5)), ("feedback", 0.55), ("mix", 0.35)], isMultimode: false)),
            RackPresets.Patch(
                "rack.theremin", "Theremin", "Theremin", RackPresetCategories.Lead,
                "A sine with slow glide and constant vibrato – eerie and singing.",
                "Ein Sinus mit langsamem Glide und ständigem Vibrato – unheimlich und singend.",
                builder =>
                {
                    builder.Next(RackModuleCatalog.MidiType, ("glide", 250.0));
                    int vco = builder.Next("vco", ("fm", 0.015));
                    int lfo = builder.Next("lfo", ("rate", 6.0));
                    int envelope = builder.Next("adsr", ("attack", 120.0), ("decay", 300.0), ("sustain", 1.0), ("release", 400.0));
                    int amplifier = builder.Next("vca");
                    int delay = builder.Next("delay", ("time", 320.0), ("feedback", 0.3), ("mix", 0.2));
                    int output = builder.Next(RackModuleCatalog.OutputType);
                    return builder.Cable(lfo, "sine", vco, "fm").Cable(vco, "sine", amplifier, "audio").Cable(envelope, "envelope", amplifier, "cv")
                        .Cable(amplifier, "out", delay, "audio").Cable(delay, "out", output, "left");
                }),
            RackPresets.Patch(
                "rack.pwm-lead", "PWM Lead", "PWM-Lead", RackPresetCategories.Lead,
                "A pulse lead whose width is moved by an LFO – the chorus-like shimmer of analog strings, as a solo voice.",
                "Ein Puls-Lead, dessen Breite ein LFO bewegt – das chorusartige Schimmern analoger Streicher als Solostimme.",
                builder =>
                {
                    builder.Next(RackModuleCatalog.MidiType);
                    int vco = builder.Next("vco", ("pulseWidth", 0.4));
                    int lfo = builder.Next("lfo", ("rate", 0.8));
                    int filter = builder.Next("ladder", ("cutoff", 2_400.0), ("resonance", 0.2), ("cv2", 0.2));
                    int envelope = builder.Next("adsr", ("attack", 10.0), ("decay", 300.0), ("sustain", 0.7), ("release", 300.0));
                    int amplifier = builder.Next("vca");
                    int delay = builder.Next("delay", ("sync", 1.0), ("time", delaySync(3)), ("feedback", 0.35), ("mix", 0.25));
                    int output = builder.Next(RackModuleCatalog.OutputType);
                    return builder.Cable(lfo, "sine", vco, "pulseWidth").Cable(vco, "pulse", filter, "audio").Cable(filter, "lowpass", amplifier, "audio")
                        .Cable(amplifier, "out", delay, "audio").Cable(delay, "out", output, "left").Cable(envelope, "envelope", amplifier, "cv")
                        .Cable(envelope, "envelope", filter, "cv2");
                }),
            RackPresets.Patch(
                "rack.folded-lead", "Folded Lead", "Gefalteter Lead", RackPresetCategories.Lead,
                "A sine through the wavefolder; a second envelope opens the folds on every note – bright attack, mellow tail.",
                "Ein Sinus durch den Wavefolder; eine zweite Hüllkurve öffnet bei jedem Ton die Faltungen – heller Anschlag, weicher Ausklang.",
                builder =>
                {
                    builder.Next(RackModuleCatalog.MidiType);
                    int vco = builder.Next("vco");
                    int folder = builder.Next("wavefolder", ("fold", 0.05), ("symmetry", 0.0));
                    int foldEnvelope = builder.Next("adsr", ("attack", 2.0), ("decay", 400.0), ("sustain", 0.2), ("release", 300.0));
                    int envelope = builder.Next("adsr", ("attack", 5.0), ("decay", 500.0), ("sustain", 0.7), ("release", 400.0));
                    int amplifier = builder.Next("vca");
                    int delay = builder.Next("delay", ("sync", 1.0), ("time", delaySync(7)), ("feedback", 0.35), ("mix", 0.25));
                    int output = builder.Next(RackModuleCatalog.OutputType);
                    return builder.Cable(vco, "sine", folder, "audio").Cable(foldEnvelope, "envelope", folder, "fold").Cable(folder, "out", amplifier, "audio")
                        .Cable(envelope, "envelope", amplifier, "cv").Cable(amplifier, "out", delay, "audio").Cable(delay, "out", output, "left");
                }),

            // ---- Perkussion und Effekte ----
            RackPresets.Patch(
                "rack.analog-kick", "Analog Kick", "Analoge Bassdrum", RackPresetCategories.Effects,
                "A sine whose pitch falls quickly: the function generator, triggered by MIDI, sweeps the VCO via exponential FM.",
                "Ein Sinus, dessen Tonhöhe schnell fällt: Der Funktionsgenerator, von MIDI ausgelöst, fegt den VCO per exponentieller FM.",
                builder =>
                {
                    int midi = builder.Next(RackModuleCatalog.MidiType);
                    int sweep = builder.Next("function", ("rise", 1.0), ("fall", 90.0), ("curve", -0.6));
                    int vco = builder.Next("vco", ("octave", -2.0), ("fm", 0.4));
                    int envelope = builder.Next("adsr", ("attack", 1.0), ("decay", 320.0), ("sustain", 0.0), ("release", 250.0));
                    int amplifier = builder.Next("vca");
                    int output = builder.Next(RackModuleCatalog.OutputType);
                    builder.Next("scope", ("time", 80.0));
                    return builder.Cable(midi, "trigger", sweep, "trigger").Cable(sweep, "out", vco, "fm").Cable(vco, "sine", amplifier, "audio")
                        .Cable(envelope, "envelope", amplifier, "cv").Cable(amplifier, "out", output, "left");
                }),
            RackPresets.Patch(
                "rack.noise-snare", "Noise Snare", "Rausch-Snare", RackPresetCategories.Effects,
                "Band-passed white noise plus a short sine body – an analog snare. The key tunes the body.",
                "Bandpass-gefiltertes weißes Rauschen plus ein kurzer Sinus-Körper – eine analoge Snare. Die Taste stimmt den Körper.",
                builder =>
                {
                    builder.Next(RackModuleCatalog.MidiType);
                    int noise = builder.Next("noise");
                    int filter = builder.Next("multimode", ("cutoff", 2_500.0), ("resonance", 0.2), ("mode", 1.6), ("cv1", 0.0));
                    int body = builder.Next("vco", ("octave", -1.0));
                    int mixer = builder.Next("mixer", ("level1", 1.0), ("level2", 0.5));
                    int envelope = builder.Next("adsr", ("attack", 1.0), ("decay", 140.0), ("sustain", 0.0), ("release", 120.0));
                    int amplifier = builder.Next("vca");
                    int output = builder.Next(RackModuleCatalog.OutputType);
                    return builder.Cable(noise, "white", filter, "audio").Cable(filter, "out", mixer, "in1").Cable(body, "sine", mixer, "in2")
                        .Cable(mixer, "sum", amplifier, "audio").Cable(envelope, "envelope", amplifier, "cv").Cable(amplifier, "out", output, "left");
                }),
            RackPresets.Patch(
                "rack.space-wind", "Space Wind", "Weltraumwind", RackPresetCategories.Effects,
                "Pink noise through a resonant band-pass that a slow LFO moves – the wind of late-70s space music. The key sets the pitch of the wind.",
                "Rosa Rauschen durch einen resonanten Bandpass, den ein langsamer LFO bewegt – der Wind der Weltraummusik der späten 70er. Die Taste bestimmt die Tonhöhe des Winds.",
                builder =>
                {
                    builder.Next(RackModuleCatalog.MidiType);
                    int noise = builder.Next("noise");
                    int filter = builder.Next("multimode", ("cutoff", 800.0), ("resonance", 0.75), ("mode", 1.0), ("cv1", 0.8), ("cv2", 0.3));
                    int lfo = builder.Next("lfo", ("rate", 0.08));
                    int envelope = builder.Next("adsr", ("attack", 1_500.0), ("decay", 1_000.0), ("sustain", 0.8), ("release", 2_500.0));
                    int amplifier = builder.Next("vca");
                    int delay = builder.Next("delay", ("sync", 1.0), ("time", delaySync(8)), ("feedback", 0.5), ("mix", 0.3));
                    int output = builder.Next(RackModuleCatalog.OutputType);
                    return builder.Cable(noise, "pink", filter, "audio").Cable(lfo, "sine", filter, "cv2").Cable(filter, "out", amplifier, "audio")
                        .Cable(envelope, "envelope", amplifier, "cv").Cable(amplifier, "out", delay, "audio").Cable(delay, "out", output, "left");
                }),
            RackPresets.Patch(
                "rack.ring-bells", "Ring Bells", "Ringglocken", RackPresetCategories.Effects,
                "Two sines – the second about three octaves higher, set by a fixed voltage from the attenuator – multiplied in the ring modulator: metallic bells.",
                "Zwei Sinus – der zweite gut drei Oktaven höher, eingestellt über eine feste Spannung aus dem Abschwächer – im Ringmodulator multipliziert: metallische Glocken.",
                builder =>
                {
                    int midi = builder.Next(RackModuleCatalog.MidiType);
                    int offset = builder.Next("attenuator", ("a", 0.317), ("b", 0.0));
                    int pitchMixer = builder.Next("mixer", ("level1", 1.0), ("level2", 1.0), ("level3", 0.0), ("level4", 0.0));
                    int first = builder.Next("vco");
                    int second = builder.Next("vco");
                    int ring = builder.Next("ringmod");
                    int envelope = builder.Next("adsr", ("attack", 1.0), ("decay", 1_200.0), ("sustain", 0.0), ("release", 1_200.0));
                    int amplifier = builder.Next("vca");
                    int delay = builder.Next("delay", ("sync", 1.0), ("time", delaySync(8)), ("feedback", 0.5), ("mix", 0.35));
                    int output = builder.Next(RackModuleCatalog.OutputType);
                    return builder.Cable(midi, "pitch", pitchMixer, "in1").Cable(offset, "a", pitchMixer, "in2").Cable(pitchMixer, "sum", second, "pitch")
                        .Cable(first, "sine", ring, "x").Cable(second, "sine", ring, "y").Cable(ring, "out", amplifier, "audio")
                        .Cable(envelope, "envelope", amplifier, "cv").Cable(amplifier, "out", delay, "audio").Cable(delay, "out", output, "left");
                }),
        ]);
        patches.AddRange(technoPatches());
    }

    // Wert des Zeit-Reglers des Delays für einen Notenwert (Index in RackDelayProcessor.SyncedBeats).
    private static double delaySync(int index) => Math.Pow(2_000.0, index / (double)(RackDelayProcessor.SyncedBeats.Length - 1));

    // Reglerwerte eines Sequenzers im Betrieb „Taste“.
    private static (string Name, double Value)[] sequencerValues(int[] steps, int rate, int direction = 0, int length = 8, int[]? gates = null)
    {
        List<(string, double)> values = [("mode", 1.0), ("rate", rate), ("direction", direction), ("length", length - 1)];
        for (int step = 0; step < RackSequencerProcessor.StepCount; step++)
        {
            string number = (step + 1).ToString(CultureInfo.InvariantCulture);
            values.Add(("step" + number, steps[step]));
            values.Add(("gate" + number, gates is null ? 1.0 : gates[step]));
        }

        return [.. values];
    }

    // Sequenz-Stimme: Sequenzer (Taste) → VCO → Filter → VCA → Delay → Ausgang, ADSR auf Filter und VCA, wahlweise ein
    // langsamer LFO auf das Filter (CV1) oder die Pulsbreite.
    private static RackFactoryPatch sequencePatch(
        string identifier, string english, string german, string notesEnglish, string notesGerman, int[] steps, int rate, string wave,
        (string, double)[] vco, (string, double)[] filter, (string, double)[] envelope, (string, double)[]? delay, double lfoRate, string lfoTarget,
        int direction = 0, bool isMultimode = false, int[]? gates = null, int length = 8)
        => RackPresets.Patch(identifier, english, german, RackPresetCategories.Sequences, notesEnglish, notesGerman, builder =>
        {
            builder.Next(RackModuleCatalog.MidiType);
            int sequencer = builder.Next("sequencer", sequencerValues(steps, rate, direction, length, gates));
            int oscillator = builder.Next("vco", vco);
            string filterType = isMultimode ? "multimode" : "ladder";
            int filterModule = builder.Next(filterType, filter);
            int envelopeModule = builder.Next("adsr", envelope);
            int amplifier = builder.Next("vca");
            int delayModule = delay is null ? 0 : builder.Next("delay", delay);
            int output = builder.Next(RackModuleCatalog.OutputType);
            builder.Next("scope");
            builder.Cable(sequencer, "pitch", oscillator, "pitch").Cable(sequencer, "gate", envelopeModule, "gate")
                .Cable(oscillator, wave, filterModule, "audio").Cable(filterModule, isMultimode ? "out" : "lowpass", amplifier, "audio")
                .Cable(envelopeModule, "envelope", amplifier, "cv").Cable(envelopeModule, "envelope", filterModule, "cv2");
            if (delayModule != 0)
            {
                builder.Cable(amplifier, "out", delayModule, "audio").Cable(delayModule, "out", output, "left");
            }
            else
            {
                builder.Cable(amplifier, "out", output, "left");
            }

            if (lfoRate > 0.0)
            {
                int lfo = builder.Next("lfo", ("rate", lfoRate));
                if (lfoTarget == "pulseWidth")
                {
                    builder.Cable(lfo, "sine", oscillator, "pulseWidth");
                }
                else
                {
                    int depth = builder.Next("attenuator", ("a", 0.4), ("b", 0.0));
                    builder.Cable(lfo, "sine", depth, "a").Cable(depth, "a", filterModule, "cv1");
                }
            }

            return builder;
        });

    // Einfache Stimme: VCO (eine oder zwei Wellen über den Mischer) → Filter → VCA → Ausgang mit einer ADSR.
    private static RackPatchBuilder monoVoice(
        RackPatchBuilder builder, (string, double)[] vco, string[] waves, (string, double)[] filter, (string, double)[] envelope, (string, double)[] midiValues, bool isMultimode = false)
    {
        builder.Next(RackModuleCatalog.MidiType, midiValues);
        int oscillator = builder.Next("vco", vco);
        int mixer = waves.Length > 1 ? builder.Next("mixer", ("level1", 0.7), ("level2", 0.5)) : 0;
        int filterModule = builder.Next(isMultimode ? "multimode" : "ladder", filter);
        int envelopeModule = builder.Next("adsr", envelope);
        int amplifier = builder.Next("vca");
        int output = builder.Next(RackModuleCatalog.OutputType);
        builder.Next("scope");
        if (mixer != 0)
        {
            builder.Cable(oscillator, waves[0], mixer, "in1").Cable(oscillator, waves[1], mixer, "in2").Cable(mixer, "sum", filterModule, "audio");
        }
        else
        {
            builder.Cable(oscillator, waves[0], filterModule, "audio");
        }

        return builder.Cable(filterModule, isMultimode ? "out" : "lowpass", amplifier, "audio").Cable(amplifier, "out", output, "left")
            .Cable(envelopeModule, "envelope", amplifier, "cv").Cable(envelopeModule, "envelope", filterModule, "cv2");
    }

    // Lead-Stimme: wie die einfache Stimme, dazu Vibrato über das Modulationsrad (LFO → VCA ← Mod → VCO-FM) und ein Delay.
    private static RackPatchBuilder leadVoice(
        RackPatchBuilder builder, string[] waves, (string, double)[] vco, (string, double)[] filter, (string, double)[] envelope, (string, double)[] midiValues, (string, double)[] delay, bool isMultimode)
    {
        int midi = builder.Next(RackModuleCatalog.MidiType, midiValues);
        int oscillator = builder.Next("vco", [.. vco, ("fm", 0.02)]);
        int mixer = waves.Length > 1 ? builder.Next("mixer", ("level1", 0.7), ("level2", 0.5)) : 0;
        int filterModule = builder.Next(isMultimode ? "multimode" : "ladder", filter);
        int envelopeModule = builder.Next("adsr", envelope);
        int amplifier = builder.Next("vca");
        int delayModule = builder.Next("delay", delay);
        int output = builder.Next(RackModuleCatalog.OutputType);
        int lfo = builder.Next("lfo", ("rate", 5.5));
        int vibrato = builder.Next("vca");
        if (mixer != 0)
        {
            builder.Cable(oscillator, waves[0], mixer, "in1").Cable(oscillator, waves[1], mixer, "in2").Cable(mixer, "sum", filterModule, "audio");
        }
        else
        {
            builder.Cable(oscillator, waves[0], filterModule, "audio");
        }

        return builder.Cable(filterModule, isMultimode ? "out" : "lowpass", amplifier, "audio").Cable(amplifier, "out", delayModule, "audio")
            .Cable(delayModule, "out", output, "left").Cable(envelopeModule, "envelope", amplifier, "cv").Cable(envelopeModule, "envelope", filterModule, "cv2")
            .Cable(lfo, "sine", vibrato, "audio").Cable(midi, "mod", vibrato, "cv").Cable(vibrato, "out", oscillator, "fm");
    }
}
