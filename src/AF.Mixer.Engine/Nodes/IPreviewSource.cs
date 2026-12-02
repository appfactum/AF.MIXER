using AF.Mixer.Engine.Graph;

namespace AF.Mixer.Engine.Nodes;

/// <summary>
/// Eine Quelle von außen, die direkt auf den Ausgang gemischt wird (neben dem Vorhören) – z. B. das, was der Editor
/// eines ARA-Plugins hören lässt. Wird im Audio-Thread aufgerufen: nichts anlegen, nicht warten.
/// </summary>
public interface IPreviewSource
{
    /// <summary>Addiert das Signal der Quelle auf die beiden Kanäle.</summary>
    /// <param name="left">Linker Kanal (Länge = Blocklänge).</param>
    /// <param name="right">Rechter Kanal.</param>
    /// <param name="context">Takt, Tempo und Abspielposition dieses Blocks.</param>
    void Render(Span<float> left, Span<float> right, in ProcessContext context);
}
