namespace AF.Mixer.ViewModels;

/// <summary>
/// Formatiert Tonarten in der Notation der Oberflächensprache:
/// deutsch „a-Moll“, „H-Dur“; englisch „A minor“, „B major“.
/// </summary>
public static class KeyNameFormatter
{
    private static readonly string[] GermanNoteNames = ["C", "Cis", "D", "Es", "E", "F", "Fis", "G", "As", "A", "B", "H"];
    private static readonly string[] EnglishNoteNames = ["C", "C♯", "D", "E♭", "E", "F", "F♯", "G", "A♭", "A", "B♭", "B"];

    /// <summary>Name der Tonart.</summary>
    /// <param name="rootPitchClass">Grundton 0 (C) bis 11.</param>
    /// <param name="isMinor">True für Moll.</param>
    /// <param name="culture">Oberflächensprache.</param>
    public static string Format(int rootPitchClass, bool isMinor, CultureInfo culture)
    {
        int normalizedPitchClass = ((rootPitchClass % 12) + 12) % 12;
        if (culture.TwoLetterISOLanguageName == "de")
        {
            string germanRoot = GermanNoteNames[normalizedPitchClass];
            return isMinor ? germanRoot.ToLowerInvariant() + "-Moll" : germanRoot + "-Dur";
        }

        return EnglishNoteNames[normalizedPitchClass] + (isMinor ? " minor" : " major");
    }
}
