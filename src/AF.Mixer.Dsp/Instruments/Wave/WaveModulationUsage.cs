namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>
/// Was ein Klang von der Modulation wirklich braucht (beim Vorbereiten außerhalb des Echtzeit-Threads berechnet): benutzte
/// Quellen, aktive Matrix-Plätze und ob die Stimme überhaupt stereo ist. Die Stimmen sparen sich damit unbenutzte
/// Hüllkurven, LFOs und Matrix-Plätze und rechnen die Filter einer Mono-Stimme nur einmal.
/// </summary>
internal sealed class WaveModulationUsage
{
    private WaveModulationUsage(bool[] sources, int[] slots, bool isStereo)
    {
        Sources = sources;
        Slots = slots;
        IsStereo = isStereo;
    }

    /// <summary>Je Quelle: wird gebraucht.</summary>
    public bool[] Sources { get; }

    /// <summary>Indizes der aktiven Matrix-Plätze.</summary>
    public int[] Slots { get; }

    /// <summary>Links und rechts können sich unterscheiden (sonst rechnen die Filter nur einen Kanal).</summary>
    public bool IsStereo { get; }

    /// <summary>Berechnet den Bedarf eines Klangs.</summary>
    public static WaveModulationUsage From(WaveParameters parameters)
    {
        bool[] sources = new bool[(int)WaveModSource.PadAngle + 1];
        sources[(int)WaveModSource.Envelope1] = true;
        List<int> slots = [];
        bool isPanModulated = false;
        for (int index = 0; index < parameters.Matrix.Length; index++)
        {
            WaveModulationSlot slot = parameters.Matrix[index];
            if (!slot.IsActive)
            {
                continue;
            }

            slots.Add(index);
            sources[(int)slot.Source] = true;
            if (slot.Via != WaveModSource.None)
            {
                sources[(int)slot.Via] = true;
            }

            isPanModulated |= slot.Destination is WaveModDestination.PanA or WaveModDestination.PanB or WaveModDestination.PanC;
        }

        foreach (WaveFilterSettings filter in parameters.Filters)
        {
            if (filter.IsEnabled && filter.EnvelopeOctaves != 0.0)
            {
                sources[(int)WaveModSource.Envelope1 + Math.Clamp(filter.EnvelopeIndex, 0, WaveParameters.EnvelopeCount - 1)] = true;
            }
        }

        bool isStereo = isPanModulated
            || (parameters.FilterRouting == WaveFilterRouting.Stereo && (parameters.Filters[0].IsEnabled || parameters.Filters[1].IsEnabled))
            || (parameters.Sub.IsEnabled && parameters.Sub.Pan != 0.0)
            || (parameters.Noise.IsEnabled && parameters.Noise.Pan != 0.0)
            || parameters.Oscillators.Any(oscillator => oscillator.IsEnabled
                && (oscillator.Pan != 0.0 || (oscillator.UnisonVoices > 1 && oscillator.UnisonWidth > 0.0 && parameters.WidthScale > 0.0)));
        return new WaveModulationUsage(sources, [.. slots], isStereo);
    }
}

/// <summary>Bedarf der Modulation (Etappe W6).</summary>
public sealed partial class WaveParameters
{
    /// <summary>Vorbereiteter Bedarf (nur im Speicher; null = alles rechnen).</summary>
    internal WaveModulationUsage? Usage { get; set; }
}

/// <summary>Berechnet beim Vorbereiten den Bedarf der Modulation.</summary>
public sealed partial class WavetableSynthesizer
{
    static partial void PrepareMore(WaveParameters parameters) => parameters.Usage = WaveModulationUsage.From(parameters);
}
