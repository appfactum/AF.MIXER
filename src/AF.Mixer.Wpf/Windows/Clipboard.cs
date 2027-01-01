using Avalonia.Input.Platform;

namespace System.Windows;

/// <summary>Zwischenablage.</summary>
public static class Clipboard
{
    /// <summary>Legt einen Text in die Zwischenablage.</summary>
    public static void SetText(string text)
    {
        if (WindowExtensions.ActiveWindow?.Clipboard is { } clipboard)
        {
            _ = clipboard.SetTextAsync(text);
        }
    }
}
