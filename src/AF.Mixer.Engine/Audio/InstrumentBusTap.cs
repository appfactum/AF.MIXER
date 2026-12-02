using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Engine.Nodes;

namespace AF.Mixer.Engine.Audio;

/// <summary>
/// Liest einen Bus eines Instruments (AF Pads), der als eigener Mixer-Kanal hinausgeht, für eine Audiospur. Der
/// Instrument-Knoten rechnet im selben Block vorher (Abhängigkeit im Graphen); wechselt das Instrument, gilt das neue.
/// </summary>
/// <param name="instrumentNode">Knoten des Instruments.</param>
/// <param name="busIndex">Bus 0 … 3.</param>
public sealed class InstrumentBusTap(InstrumentNode instrumentNode, int busIndex)
{
    /// <summary>Bus 0 … 3.</summary>
    public int BusIndex { get; } = busIndex;

    /// <summary>Addiert den Bus des letzten Blocks (Audio-Thread).</summary>
    public void AddTo(Span<float> left, Span<float> right)
    {
        if (instrumentNode.Instrument is PadsInstrument pads && pads.TryGetBusOutput(BusIndex, out ReadOnlySpan<float> busLeft, out ReadOnlySpan<float> busRight))
        {
            int count = Math.Min(left.Length, busLeft.Length);
            for (int frame = 0; frame < count; frame++)
            {
                left[frame] += busLeft[frame];
                right[frame] += busRight[frame];
            }
        }
    }

    /// <summary>Liest „{Spur-Kennung}/{Bus 1–4}“; false bei ungültigem Text.</summary>
    public static bool TryParse(string? text, out Guid trackIdentifier, out int busIndex)
    {
        trackIdentifier = Guid.Empty;
        busIndex = -1;
        if (string.IsNullOrEmpty(text) || text.Split('/') is not [string trackText, string busText]
            || !Guid.TryParse(trackText, out trackIdentifier)
            || !int.TryParse(busText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int busNumber)
            || busNumber < 1 || busNumber > PadsParameters.BusCount)
        {
            return false;
        }

        busIndex = busNumber - 1;
        return true;
    }

    /// <summary>Text für <see cref="Model.TrackDefinition.InstrumentBusSource"/>.</summary>
    public static string Format(Guid trackIdentifier, int busIndex)
        => string.Create(CultureInfo.InvariantCulture, $"{trackIdentifier}/{busIndex + 1}");
}
