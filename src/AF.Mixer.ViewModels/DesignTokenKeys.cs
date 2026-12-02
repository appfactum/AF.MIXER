namespace AF.Mixer.ViewModels;

/// <summary>Übersetzt Token-Namen des Design-Systems in WPF-Ressourcenschlüssel.</summary>
public static class DesignTokenKeys
{
    /// <summary>„track-green“ → „Brush.Track.Green“.</summary>
    public static string BrushKeyForToken(string tokenName)
    {
        if (string.IsNullOrWhiteSpace(tokenName))
        {
            return "Brush.Track.Grey";
        }

        IEnumerable<string> capitalizedParts = tokenName
            .Split('-', StringSplitOptions.RemoveEmptyEntries)
            .Select(namePart => char.ToUpperInvariant(namePart[0]) + namePart[1..]);
        return "Brush." + string.Join('.', capitalizedParts);
    }
}
