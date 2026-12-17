namespace AF.Mixer.Dsp.Instruments.Rack;

/// <summary>
/// Fünf Werks-Patches mit dem Matrix-Sequenzer im Stil von Techno und Hardtrance der frühen bis Mitte der 90er: Acid-Linie,
/// Trance-Arpeggio über eine Akkordfolge, Rave-Hoover, rollender Bass und Dub-Akkorde. Der Sequenzer läuft im Betrieb
/// „Taste“: eine gehaltene Taste startet die Folge und transponiert sie; je nach Reihen-Modus wählt die Oktave der Taste
/// die Reihe oder die Reihen wechseln als Kette.
/// </summary>
public static partial class RackFactoryPatches
{
    // Reihen-Modi des Matrix-Sequenzers (Index der Auswahl „Reihen“).
    private const int ChainToDRows = 3;
    private const int KeyRows = 5;

    // Die Techno-Patches (am Ende der Liste).
    private static IEnumerable<RackFactoryPatch> technoPatches() =>
    [
        RackPresets.Patch(
            "rack.acid-matrix", "Acid Matrix", "Acid-Matrix", RackPresetCategories.Techno,
            "A squelching acid line over four bars: the rows A–D run as a chain, a slow LFO opens the resonant ladder filter. Hold a key – the line follows it.",
            "Eine quietschende Acid-Linie über vier Takte: die Reihen A–D laufen als Kette, ein langsamer LFO öffnet das resonante Ladder-Filter. Taste halten – die Linie folgt ihr.",
            builder =>
            {
                builder.Next(RackModuleCatalog.MidiType);
                int matrix = builder.Next("matrixSequencer", matrixValues(
                    ChainToDRows,
                    ([0, 0, 12, 0, 3, 0, 15, 0, 0, 12, 0, 10, 7, 0, 3, 0], "x.xx x.xx x.xx xx.x"),
                    ([0, 0, 12, 0, 3, 0, 15, 12, 0, 12, 0, 10, 7, 5, 3, 0], "x.xx x.xx xxx. xxxx"),
                    ([5, 5, 17, 5, 8, 5, 20, 5, 5, 17, 5, 15, 12, 5, 8, 5], "x.xx x.xx x.xx xx.x"),
                    ([7, 7, 19, 7, 10, 19, 22, 7, 12, 24, 12, 10, 7, 3, 0, -2], "x.xx xxx. xxxx xxxx")));
                int vco = builder.Next("vco", ("octave", -1.0));
                int filter = builder.Next("ladder", ("cutoff", 260.0), ("resonance", 0.82), ("drive", 0.45), ("cv1", 0.5), ("cv2", 0.55));
                int envelope = builder.Next("adsr", ("attack", 1.0), ("decay", 170.0), ("sustain", 0.0), ("release", 60.0));
                int amplifier = builder.Next("vca");
                int lfo = builder.Next("lfo", ("rate", 0.06));
                int depth = builder.Next("attenuator", ("a", 0.45), ("b", 0.0));
                int delay = builder.Next("delay", ("sync", 1.0), ("time", delaySync(4)), ("feedback", 0.3), ("mix", 0.18));
                int output = builder.Next(RackModuleCatalog.OutputType);
                return builder.Cable(matrix, "pitch", vco, "pitch").Cable(matrix, "gate", envelope, "gate")
                    .Cable(vco, "saw", filter, "audio").Cable(filter, "lowpass", amplifier, "audio").Cable(amplifier, "out", delay, "audio")
                    .Cable(delay, "out", output, "left").Cable(envelope, "envelope", amplifier, "cv").Cable(envelope, "envelope", filter, "cv2")
                    .Cable(lfo, "sine", depth, "a").Cable(depth, "a", filter, "cv1");
            }),
        RackPresets.Patch(
            "rack.trance-progression", "Trance Progression", "Trance-Akkordfolge", RackPresetCategories.Techno,
            "Sixteenth arpeggios over the chord progression Am – F – C – G (rows A–D as a chain), two detuned saws and a dotted echo – Frankfurt trance of the early 90s.",
            "Sechzehntel-Arpeggios über die Akkordfolge Am – F – C – G (Reihen A–D als Kette), zwei verstimmte Sägezähne und ein punktiertes Echo – Frankfurter Trance der frühen 90er.",
            builder =>
            {
                builder.Next(RackModuleCatalog.MidiType);
                const string AllGates = "xxxx xxxx xxxx xxxx";
                int matrix = builder.Next("matrixSequencer", matrixValues(
                    ChainToDRows,
                    ([-3, 0, 4, 9, 4, 0, -3, 0, -3, 0, 4, 9, 12, 9, 4, 0], AllGates),
                    ([-7, -3, 0, 5, 0, -3, -7, -3, -7, -3, 0, 5, 9, 5, 0, -3], AllGates),
                    ([0, 4, 7, 12, 7, 4, 0, 4, 0, 4, 7, 12, 16, 12, 7, 4], AllGates),
                    ([-5, -1, 2, 7, 2, -1, -5, -1, -5, -1, 2, 7, 11, 7, 2, -1], AllGates)));
                int first = builder.Next("vco");
                int second = builder.Next("vco", ("fine", 0.1));
                int mixer = builder.Next("mixer", ("level1", 0.6), ("level2", 0.6), ("level3", 0.0), ("level4", 0.0));
                int filter = builder.Next("multimode", ("cutoff", 1_500.0), ("resonance", 0.3), ("cv2", 0.3));
                int envelope = builder.Next("adsr", ("attack", 2.0), ("decay", 190.0), ("sustain", 0.2), ("release", 140.0));
                int amplifier = builder.Next("vca");
                int delay = builder.Next("delay", ("sync", 1.0), ("time", delaySync(7)), ("feedback", 0.5), ("mix", 0.32));
                int output = builder.Next(RackModuleCatalog.OutputType);
                builder.Next("scope");
                return builder.Cable(matrix, "pitch", first, "pitch").Cable(matrix, "pitch", second, "pitch").Cable(matrix, "gate", envelope, "gate")
                    .Cable(first, "saw", mixer, "in1").Cable(second, "saw", mixer, "in2").Cable(mixer, "sum", filter, "audio")
                    .Cable(filter, "out", amplifier, "audio").Cable(amplifier, "out", delay, "audio").Cable(delay, "out", output, "left")
                    .Cable(envelope, "envelope", amplifier, "cv").Cable(envelope, "envelope", filter, "cv2");
            }),
        RackPresets.Patch(
            "rack.rave-hoover", "Rave Hoover", "Rave-Hoover", RackPresetCategories.Techno,
            "Two detuned pulse waves with fast pulse-width modulation and a pitch dip on every hit – the hoover stab of early-90s rave. The key's octave picks the rhythm: C4 = A, C5 = B, C6 = C, C7 = D.",
            "Zwei verstimmte Pulswellen mit schneller Pulsbreitenmodulation und einem Tonhöhen-Einbruch bei jedem Schlag – der Hoover-Stab des Rave der frühen 90er. Die Oktave der Taste wählt den Rhythmus: C4 = A, C5 = B, C6 = C, C7 = D.",
            builder =>
            {
                builder.Next(RackModuleCatalog.MidiType);
                int matrix = builder.Next("matrixSequencer", matrixValues(
                    KeyRows,
                    ([0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], "x..x ..x. x..x ..x."),
                    ([0, 0, 0, 3, 0, 0, 3, 0, 0, 0, 0, 0, -2, 0, -2, 0], "x..x ..x. x... x.x."),
                    ([0, 0, 0, 0, 0, 0, 0, 0, -2, 0, 0, 0, 0, 0, 0, 0], "x... .... x... ...."),
                    ([12, 0, 10, 0, 7, 0, 5, 0, 3, 0, 5, 0, 7, 0, 3, 0], "x.x. x.x. x.x. x.x.")));
                int first = builder.Next("vco", ("pulseWidth", 0.3), ("fm", 0.06));
                int second = builder.Next("vco", ("pulseWidth", 0.4), ("fine", 0.16), ("fm", 0.06));
                int mixer = builder.Next("mixer", ("level1", 0.6), ("level2", 0.6), ("level3", 0.0), ("level4", 0.0));
                int filter = builder.Next("ladder", ("cutoff", 2_400.0), ("resonance", 0.1), ("drive", 0.35), ("cv2", 0.2));
                int envelope = builder.Next("adsr", ("attack", 6.0), ("decay", 320.0), ("sustain", 0.5), ("release", 280.0));
                int amplifier = builder.Next("vca");
                int dip = builder.Next("function", ("rise", 1.0), ("fall", 140.0), ("curve", -0.5));
                int lfo = builder.Next("lfo", ("rate", 5.5));
                int output = builder.Next(RackModuleCatalog.OutputType);
                return builder.Cable(matrix, "pitch", first, "pitch").Cable(matrix, "pitch", second, "pitch").Cable(matrix, "gate", envelope, "gate")
                    .Cable(matrix, "gate", dip, "trigger").Cable(dip, "out", first, "fm").Cable(dip, "out", second, "fm")
                    .Cable(lfo, "sine", first, "pulseWidth").Cable(lfo, "sine", second, "pulseWidth")
                    .Cable(first, "pulse", mixer, "in1").Cable(second, "pulse", mixer, "in2").Cable(mixer, "sum", filter, "audio")
                    .Cable(filter, "lowpass", amplifier, "audio").Cable(amplifier, "out", output, "left")
                    .Cable(envelope, "envelope", amplifier, "cv").Cable(envelope, "envelope", filter, "cv2");
            }),
        RackPresets.Patch(
            "rack.rolling-bass", "Rolling Bass", "Rollender Bass", RackPresetCategories.Techno,
            "The rolling sixteenth bass of hard trance: it leaves the beat free for the kick. The key's octave picks the variation: C4 plain, C5 with octave jumps, C6 with the fifth, C7 offbeats only.",
            "Der rollende Sechzehntel-Bass des Hardtrance: er lässt den Schlag für die Bassdrum frei. Die Oktave der Taste wählt die Variante: C4 schlicht, C5 mit Oktavsprüngen, C6 mit der Quinte, C7 nur Offbeats.",
            builder =>
            {
                builder.Next(RackModuleCatalog.MidiType);
                const string Rolling = ".xxx .xxx .xxx .xxx";
                int matrix = builder.Next("matrixSequencer", matrixValues(
                    KeyRows,
                    ([0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], Rolling),
                    ([0, 0, 12, 0, 0, 0, 12, 0, 0, 0, 12, 0, 0, 12, 0, 12], Rolling),
                    ([0, 0, 0, 7, 0, 0, 0, 7, 0, 0, 0, 7, 0, 7, 5, 3], Rolling),
                    ([0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], "..x. ..x. ..x. ..x.")));
                int vco = builder.Next("vco", ("octave", -1.0), ("pulseWidth", 0.4));
                int mixer = builder.Next("mixer", ("level1", 0.7), ("level2", 0.4), ("level3", 0.0), ("level4", 0.0));
                int filter = builder.Next("ladder", ("cutoff", 380.0), ("resonance", 0.35), ("drive", 0.55), ("cv2", 0.45));
                int envelope = builder.Next("adsr", ("attack", 1.0), ("decay", 95.0), ("sustain", 0.0), ("release", 50.0));
                int amplifier = builder.Next("vca");
                int output = builder.Next(RackModuleCatalog.OutputType);
                builder.Next("scope", ("time", 80.0));
                return builder.Cable(matrix, "pitch", vco, "pitch").Cable(matrix, "gate", envelope, "gate")
                    .Cable(vco, "saw", mixer, "in1").Cable(vco, "pulse", mixer, "in2").Cable(mixer, "sum", filter, "audio")
                    .Cable(filter, "lowpass", amplifier, "audio").Cable(amplifier, "out", output, "left")
                    .Cable(envelope, "envelope", amplifier, "cv").Cable(envelope, "envelope", filter, "cv2");
            }),
        RackPresets.Patch(
            "rack.dub-chords", "Dub Chords", "Dub-Akkorde", RackPresetCategories.Techno,
            "Offbeat stabs through a band-pass into a long, dark echo – minimal dub techno of the mid-90s. Rows A–D run as a chain and vary the pattern, a very slow LFO moves the band-pass.",
            "Offbeat-Stabs durch einen Bandpass in ein langes, dunkles Echo – minimaler Dub-Techno der Mitte der 90er. Die Reihen A–D laufen als Kette und variieren das Muster, ein sehr langsamer LFO bewegt den Bandpass.",
            builder =>
            {
                builder.Next(RackModuleCatalog.MidiType);
                int matrix = builder.Next("matrixSequencer", matrixValues(
                    ChainToDRows,
                    ([0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], "..x. ..x. ..x. ..x."),
                    ([0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], "..x. ..x. ..x. .x.x"),
                    ([-2, 0, -2, 0, 0, 0, -2, 0, 0, 0, -2, 0, 0, 0, -2, 0], "..x. ..x. ..x. ..x."),
                    ([3, 0, 3, 0, 0, 0, 3, 0, 0, 0, 3, 3, 0, 0, 0, 0], "..x. ..x. ..xx ....")));
                int first = builder.Next("vco", ("pulseWidth", 0.35));
                int second = builder.Next("vco", ("fine", -0.07));
                int mixer = builder.Next("mixer", ("level1", 1.0), ("level2", 1.0), ("level3", 0.0), ("level4", 0.0));
                int filter = builder.Next("multimode", ("cutoff", 900.0), ("resonance", 0.6), ("mode", 1.0), ("cv1", 0.2), ("cv2", 0.25));
                int envelope = builder.Next("adsr", ("attack", 2.0), ("decay", 300.0), ("sustain", 0.0), ("release", 180.0));
                int amplifier = builder.Next("vca");
                int lfo = builder.Next("lfo", ("rate", 0.04));
                int delay = builder.Next("delay", ("sync", 1.0), ("time", delaySync(9)), ("feedback", 0.68), ("mix", 0.45));
                int output = builder.Next(RackModuleCatalog.OutputType);
                return builder.Cable(matrix, "pitch", first, "pitch").Cable(matrix, "pitch", second, "pitch").Cable(matrix, "gate", envelope, "gate")
                    .Cable(first, "pulse", mixer, "in1").Cable(second, "saw", mixer, "in2").Cable(mixer, "sum", filter, "audio")
                    .Cable(filter, "out", amplifier, "audio").Cable(amplifier, "out", delay, "audio").Cable(delay, "out", output, "left")
                    .Cable(envelope, "envelope", amplifier, "cv").Cable(envelope, "envelope", filter, "cv2").Cable(lfo, "sine", filter, "cv2");
            }),
    ];

    // Reglerwerte eines Matrix-Sequenzers im Betrieb „Taste“ mit Sechzehnteln: je Reihe Tonhöhen und Gates („x“ = an,
    // „.“ = aus, Leerzeichen zur Gliederung).
    private static (string Name, double Value)[] matrixValues(int rowMode, params (int[] Steps, string Gates)[] rows)
    {
        List<(string, double)> values = [("mode", 1.0), ("rate", 1.0), ("rowMode", rowMode), ("length", RackMatrixSequencerProcessor.StepCount - 1)];
        for (int row = 0; row < rows.Length; row++)
        {
            string letter = RackMatrixSequencerProcessor.RowLetter(row);
            string gates = rows[row].Gates.Replace(" ", string.Empty, StringComparison.Ordinal);
            for (int step = 0; step < RackMatrixSequencerProcessor.StepCount; step++)
            {
                string number = (step + 1).ToString(CultureInfo.InvariantCulture);
                values.Add(("step" + letter + number, rows[row].Steps[step]));
                values.Add(("gate" + letter + number, gates[step] == 'x' ? 1.0 : 0.0));
            }
        }

        return [.. values];
    }
}
