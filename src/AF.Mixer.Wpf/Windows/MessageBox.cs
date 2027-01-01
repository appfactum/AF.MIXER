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
/// Meldungsfenster. Unter Windows ist es das des Systems: Es braucht nichts von der Oberfläche und funktioniert deshalb
/// auch, wenn gerade sie den Fehler ausgelöst hat. Unter Linux ist es ein schlichtes Fenster ohne das Design des Programms.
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
            showPlainWindow(message, title);
        }
    }

    private static void showPlainWindow(string message, string title)
    {
        Avalonia.Controls.Button confirm = new()
        {
            Content = "OK",
            IsDefault = true,
            IsCancel = true,
            MinWidth = 90.0,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Center,
        };
        Window window = new()
        {
            Title = title,
            SizeToContent = Avalonia.Controls.SizeToContent.WidthAndHeight,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = Avalonia.Controls.WindowStartupLocation.CenterScreen,
            Background = Avalonia.Media.Brushes.White,
            Content = new Avalonia.Controls.StackPanel
            {
                Margin = new Avalonia.Thickness(24.0),
                Spacing = 18.0,
                Children =
                {
                    new Avalonia.Controls.SelectableTextBlock
                    {
                        Text = message,
                        MaxWidth = 520.0,
                        TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                        Foreground = Avalonia.Media.Brushes.Black,
                    },
                    confirm,
                },
            },
        };
        confirm.Click += (_, _) => window.Close();
        window.ShowDialog();
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBoxW(nint owner, string text, string caption, uint type);
}
