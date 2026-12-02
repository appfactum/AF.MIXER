using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>
/// Angelegte Effekte eines Kits: zwei je Pad, drei je Bus, einer auf der Summe. Sie entstehen außerhalb des
/// Echtzeit-Threads (beim Vorbereiten der Parameter) für die zuletzt benutzte Abtastrate; das Instrument übernimmt sie
/// nur, wo sich die Effektart eines Platzes ändert – sonst stellt es nur die Werte um, Hallfahnen bleiben erhalten.
/// </summary>
internal sealed class PadsEffectSet
{
    private static double s_sampleRate = 48_000.0;
    private static int s_blockSize = 1_024;

    /// <summary>Effekte der Pads (Pad × 2 Plätze).</summary>
    public AudioEffect?[] Pads { get; } = new AudioEffect?[PadsParameters.PadCount * PadSettings.MaximumEffects];

    /// <summary>Effekte der Busse (Bus × 3 Plätze).</summary>
    public AudioEffect?[] Buses { get; } = new AudioEffect?[PadsParameters.BusCount * PadsBusSettings.MaximumEffects];

    /// <summary>Summen-Effekt.</summary>
    public AudioEffect? Master { get; private set; }

    /// <summary>Abtastrate, für die vorbereitet wurde.</summary>
    public double SampleRate { get; private set; }

    /// <summary>Blockgröße, für die vorbereitet wurde.</summary>
    public int BlockSize { get; private set; }

    /// <summary>Merkt sich das Format des zuletzt vorbereiteten Instruments (für neue Effekte).</summary>
    public static void RememberFormat(double sampleRate, int blockSize)
    {
        Volatile.Write(ref s_sampleRate, sampleRate);
        Volatile.Write(ref s_blockSize, Math.Max(blockSize, 64));
    }

    /// <summary>Legt alle Effekte eines Kits an (außerhalb des Echtzeit-Threads).</summary>
    public static PadsEffectSet Create(PadsParameters kit)
    {
        PadsEffectSet set = new() { SampleRate = Volatile.Read(ref s_sampleRate), BlockSize = Volatile.Read(ref s_blockSize) };
        for (int pad = 0; pad < PadsParameters.PadCount; pad++)
        {
            List<PadEffectSettings> effects = kit.Pads[pad].Effects;
            for (int slot = 0; slot < effects.Count; slot++)
            {
                set.Pads[(pad * PadSettings.MaximumEffects) + slot] = set.Build(effects[slot]);
            }
        }

        for (int bus = 0; bus < PadsParameters.BusCount; bus++)
        {
            List<PadEffectSettings> effects = kit.Buses[bus].Effects;
            for (int slot = 0; slot < effects.Count; slot++)
            {
                set.Buses[(bus * PadsBusSettings.MaximumEffects) + slot] = set.Build(effects[slot]);
            }
        }

        set.Master = kit.MasterEffects.Count > 0 ? set.Build(kit.MasterEffects[0]) : null;
        return set;
    }

    /// <summary>Stellt die Werte eines Effekts ein (Standard für nicht genannte; Audio-Thread, ohne Allokation).</summary>
    public static void Apply(AudioEffect effect, PadEffectSettings settings)
    {
        IReadOnlyList<EffectParameterInfo> parameters = effect.Parameters;
        for (int index = 0; index < parameters.Count; index++)
        {
            double value = settings.Parameters.TryGetValue(parameters[index].Identifier, out double stored) ? stored : parameters[index].DefaultValue;
            if (effect.GetParameter(index) != value)
            {
                effect.SetParameter(index, value);
            }
        }

        effect.IsBypassed = settings.IsBypassed;
    }

    private AudioEffect? Build(PadEffectSettings settings)
    {
        AudioEffect? effect = EffectCatalog.Find(settings.Kind)?.Create();
        if (effect is null)
        {
            return null;
        }

        effect.Prepare(SampleRate, BlockSize);
        Apply(effect, settings);
        return effect;
    }
}
