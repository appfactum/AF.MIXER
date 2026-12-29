namespace AF.Mixer.Model;

/// <summary>
/// Verbindung zum Speicher der Aufnahmen, die in Klängen stecken. Das Modell kennt nur Kennungen; die Engine setzt beim Start,
/// wie Aufnahmen gefunden und übernommen werden.
/// </summary>
public static class EmbeddedAudioFiles
{
    /// <summary>Liefert zu einem Text alle Aufnahmen, deren Kennung darin vorkommt.</summary>
    public static Func<string, Dictionary<string, string>>? Collector { get; set; }

    /// <summary>Übernimmt eine Aufnahme (Kennung, Daten).</summary>
    public static Action<string, string>? Receiver { get; set; }

    /// <summary>Aufnahmen zu einem Text; leer ohne Engine.</summary>
    public static Dictionary<string, string> Collect(string text) => Collector?.Invoke(text) ?? [];

    /// <summary>Übernimmt beigelegte Aufnahmen aus einer Datei.</summary>
    public static void Register(Dictionary<string, string>? attachments)
    {
        foreach ((string identifier, string data) in attachments ?? [])
        {
            Receiver?.Invoke(identifier, data);
        }
    }
}
