namespace AF.Mixer.PluginHost.Editor;

/// <summary>Fenster für die Oberfläche eines Plugins, je System eine Umsetzung (Win32, X11, Cocoa).</summary>
internal interface IEditorWindow : IDisposable
{
    /// <summary>Kennung des Fensters, in das das Plugin seine Oberfläche einhängt.</summary>
    IntPtr Handle { get; }

    /// <summary>Nutzer hat das Fenster geschlossen.</summary>
    event Action? CloseRequested;

    /// <summary>Nutzer hat die Größe geändert (Innenmaß).</summary>
    event Action<int, int>? Resized;

    /// <summary>Größe durch den Nutzer erlauben oder sperren.</summary>
    void SetResizable(bool isResizable);

    /// <summary>Setzt das Innenmaß und zeigt das Fenster.</summary>
    void ShowWithClientSize(int width, int height);

    /// <summary>Setzt das Innenmaß (auf Wunsch des Plugins).</summary>
    void SetClientSize(int width, int height);

    /// <summary>Hängt das Fenster als Kind in ein Fenster von AF.MIXER ein.</summary>
    void Embed(IntPtr parent, int width, int height);

    /// <summary>Holt das Fenster nach vorn.</summary>
    void BringToFront();

    /// <summary>Erzeugt das Fenster für dieses System; null, wenn es hier keine Fenster gibt.</summary>
    static IEditorWindow? Create(string title)
        => OperatingSystem.IsWindows() ? new EditorWindow(title, isResizable: false) : OperatingSystem.IsLinux() ? X11EditorWindow.TryCreate(title)
            : OperatingSystem.IsMacOS() ? CocoaEditorWindow.Create(title) : null;
}
