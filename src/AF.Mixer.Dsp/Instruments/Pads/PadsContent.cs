namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>Ein Werks-One-Shot: Name, Art und die Ebene, die ihn spielt.</summary>
/// <param name="Name">Name.</param>
/// <param name="Category">Art.</param>
/// <param name="Layer">Ebene.</param>
public sealed record PadsOneShot(string Name, PadsSoundCategory Category, PadLayerSettings Layer);

/// <summary>Werks-Inhalt von AF Pads: One-Shots, Kits und Loops – alles in AF.MIXER selbst erzeugt.</summary>
public static partial class PadsContent
{
    private static readonly Lazy<List<PadsOneShot>> s_oneShots = new(CreateOneShots);

    /// <summary>Alle Werks-One-Shots.</summary>
    public static IReadOnlyList<PadsOneShot> OneShots => s_oneShots.Value;

    private static List<PadsOneShot> CreateOneShots()
    {
        List<PadsOneShot> shots = [];
        AddOneShots(shots);
        return shots;
    }

    // Der Werks-Inhalt (Etappe D6).
    static partial void AddOneShots(List<PadsOneShot> shots);
}
