namespace AF.Mixer.Dsp.Instruments.Rack;

/// <summary>
/// Die Werks-Patches von AF.Rack. Vorbild sind die Sequenzen und Klänge der elektronischen Musik der späten 70er und
/// frühen 80er (Berliner Schule, Jean-Michel Jarre, Tangerine Dream, Kraftwerk): viele Patches nutzen den Sequenzer im
/// Betrieb „Taste“ – eine gehaltene Taste startet und transponiert die Folge.
/// </summary>
public static partial class RackFactoryPatches
{
    /// <summary>Grundpatch: VCO → Ladder-VCF → VCA → Ausgang, ADSR auf VCA und Filter, Oszilloskop.</summary>
    public static RackPatch CreateBasicPatch() => BasicPatch(new RackPatchBuilder()).Build();

    /// <summary>Alle Werks-Patches in der Reihenfolge des Browsers.</summary>
    internal static IReadOnlyList<RackFactoryPatch> CreateAll()
    {
        List<RackFactoryPatch> patches =
        [
            RackPresets.Patch(
                RackPresets.DefaultIdentifier, "Init Patch", "Grundpatch", RackPresetCategories.Basics,
                "The classic signal path: VCO saw → ladder filter → VCA → output. The ADSR opens VCA and filter; the oscilloscope shows the output.",
                "Der klassische Signalweg: VCO-Sägezahn → Ladder-Filter → VCA → Ausgang. Die ADSR öffnet VCA und Filter; das Oszilloskop zeigt den Ausgang.",
                BasicPatch),
        ];
        AddFactoryPatches(patches);
        patches.AddRange(vocoderPatches());
        return patches;
    }

    /// <summary>Baut den Grundpatch in einen Builder.</summary>
    internal static RackPatchBuilder BasicPatch(RackPatchBuilder builder)
    {
        builder.Add(RackModuleCatalog.MidiType, 0, 0);
        int vco = builder.Add("vco", 0, 8);
        int filter = builder.Add("ladder", 0, 18, ("cutoff", 700.0), ("resonance", 0.25), ("cv1", 0.5), ("cv2", 0.35));
        int envelope = builder.Add("adsr", 0, 28, ("attack", 4.0), ("decay", 420.0), ("sustain", 0.55), ("release", 260.0));
        int amplifier = builder.Add("vca", 0, 36);
        int output = builder.Add(RackModuleCatalog.OutputType, 0, 40);
        builder.Add("scope", 0, 46);
        return builder
            .Cable(vco, "saw", filter, "audio")
            .Cable(filter, "lowpass", amplifier, "audio")
            .Cable(amplifier, "out", output, "left")
            .Cable(envelope, "envelope", amplifier, "cv")
            .Cable(envelope, "envelope", filter, "cv2");
    }

    static partial void AddFactoryPatches(List<RackFactoryPatch> patches);
}
