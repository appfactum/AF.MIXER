namespace System.Windows;

/// <summary>Knöpfe eines Meldungsfensters.</summary>
public enum MessageBoxButton
{
    /// <summary>Nur „OK“.</summary>
    OK = 0,
}

/// <summary>Zeichen eines Meldungsfensters.</summary>
public enum MessageBoxImage
{
    /// <summary>Warnung.</summary>
    Warning = 0x30,

    /// <summary>Fehler.</summary>
    Error = 0x10,
}

/// <summary>
/// Meldungsfenster von Windows. Es braucht nichts von der Oberfläche und funktioniert deshalb auch, wenn gerade sie den
/// Fehler ausgelöst hat.
/// </summary>
public static partial class MessageBox
{
    /// <summary>Zeigt eine Meldung und wartet auf „OK“.</summary>
    public static void Show(string message, string title, MessageBoxButton button, MessageBoxImage image)
    {
        if (OperatingSystem.IsWindows())
        {
            _ = MessageBoxW(0, message, title, (uint)button | (uint)image);
        }
        else
        {
            Console.Error.WriteLine(title + ": " + message);
        }
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBoxW(nint owner, string text, string caption, uint type);
}
