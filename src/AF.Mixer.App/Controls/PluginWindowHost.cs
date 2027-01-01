using System.Runtime.InteropServices;
using System.Windows;
using AF.Mixer.ViewModels.Recording;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Zeigt den Editor eines ARA-Plugins im Dock: ein eigenes kleines Fenster in der Oberfläche, in das der Plugin-Prozess
/// sein Editor-Fenster als Kind einhängt. Das Editor-Fenster gehört weiter dem Plugin-Prozess (stürzt er ab, bleibt
/// AF.MIXER stehen); hier wird nur sein Platz und seine Größe nachgeführt.
/// </summary>
public sealed partial class PluginWindowHost : Avalonia.Controls.NativeControlHost
{
    /// <summary>Der Audio-Editor (liefert das Fenster des Plugins und bettet es ein).</summary>
    public static readonly StyledProperty<AudioEditorViewModel?> EditorProperty = DependencyProperty.Register<PluginWindowHost, AudioEditorViewModel?>(
        nameof(Editor), new PropertyMetadata(null, (dependencyObject, _) => ((PluginWindowHost)dependencyObject).TryEmbed()));

    /// <summary>Fenster-Handle des Plugin-Editors (0 = zu).</summary>
    public static readonly StyledProperty<IntPtr> PluginWindowProperty = DependencyProperty.Register<PluginWindowHost, IntPtr>(
        nameof(PluginWindow), new PropertyMetadata(IntPtr.Zero, (dependencyObject, _) => ((PluginWindowHost)dependencyObject).OnPluginWindowChanged()));

    private const int WsChild = 0x40000000;
    private const int WsVisible = 0x10000000;
    private const int WsClipChildren = 0x02000000;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;

    // SWP_ASYNCWINDOWPOS: Die Anforderung wird dem Thread des Fensters nur zugestellt; AF.MIXER wartet nicht darauf.
    private const uint SwpAsyncWindowPos = 0x4000;

    private IntPtr _container;
    private IntPtr _embedded;
    private int _lastWidth;
    private int _lastHeight;

    /// <summary>Erzeugt den Platzhalter.</summary>
    public PluginWindowHost()
    {
        this.AddIsVisibleChangedHandler((_, _) =>
        {
            if (this.IsVisibleInTree)
            {
                // Es gibt die Ansicht zweimal (Dock und Vollbild): Die sichtbare holt sich das Fenster.
                _embedded = IntPtr.Zero;
                TryEmbed();
            }
        });
    }

    /// <summary>Der Audio-Editor.</summary>
    public AudioEditorViewModel? Editor
    {
        get => (AudioEditorViewModel?)GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    /// <summary>Fenster-Handle des Plugin-Editors.</summary>
    public IntPtr PluginWindow
    {
        get => (IntPtr)GetValue(PluginWindowProperty);
        set => SetValue(PluginWindowProperty, value);
    }

    /// <inheritdoc />
    protected override Avalonia.Platform.IPlatformHandle CreateNativeControlCore(Avalonia.Platform.IPlatformHandle parent)
    {
        if (!OperatingSystem.IsWindows())
        {
            return base.CreateNativeControlCore(parent);
        }

        _container = CreateWindowExW(0, "STATIC", string.Empty, WsChild | WsVisible | WsClipChildren, 0, 0, 16, 16, parent.Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        Dispatcher.BeginInvoke(new Action(TryEmbed));
        return new Avalonia.Platform.PlatformHandle(_container, "HWND");
    }

    /// <inheritdoc />
    protected override void DestroyNativeControlCore(Avalonia.Platform.IPlatformHandle control)
    {
        if (!OperatingSystem.IsWindows())
        {
            base.DestroyNativeControlCore(control);
            return;
        }

        // Das Fenster des Plugins darf nicht mit dem Platzhalter zerstört werden: vorher aushängen und verstecken.
        if (_embedded != IntPtr.Zero && IsWindow(_embedded) && GetParent(_embedded) == _container)
        {
            ShowWindowAsync(_embedded, 0);
            SetParent(_embedded, IntPtr.Zero);
            AudioEditorViewModel? editor = Editor;
            Dispatcher.BeginInvoke(new Action(() => editor?.CloseAraEditorCommand.Execute(null)));
        }

        _embedded = IntPtr.Zero;
        DestroyWindow(control.Handle);
        _container = IntPtr.Zero;
    }

    /// <inheritdoc />
    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);

        // In Gerätepixeln, wie Windows die Fenster misst.
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        int width = Math.Max(16, (int)(e.NewSize.Width * pixelsPerDip));
        int height = Math.Max(16, (int)(e.NewSize.Height * pixelsPerDip));
        if (_embedded != IntPtr.Zero && IsWindow(_embedded))
        {
            // Größe des Plugin-Editors nachführen (Gerätepixel) – nur wenn sie sich geändert hat (diese Methode läuft bei
            // jedem Layout, beim Abspielen also laufend) und ohne auf den Plugin-Prozess zu warten: Ist der gerade
            // beschäftigt, darf AF.MIXER nicht mit ihm stehen bleiben.
            if ((width != _lastWidth || height != _lastHeight) && GetParent(_embedded) == _container)
            {
                _lastWidth = width;
                _lastHeight = height;
                SetWindowPos(_embedded, IntPtr.Zero, 0, 0, width, height, SwpNoZOrder | SwpNoActivate | SwpAsyncWindowPos);
            }
        }
        else
        {
            TryEmbed();
        }
    }

    private void OnPluginWindowChanged()
    {
        _embedded = IntPtr.Zero;
        TryEmbed();
    }

    // Hängt das Fenster des Plugins in den Platzhalter ein, sobald beides da und sichtbar ist.
    private void TryEmbed()
    {
        IntPtr pluginWindow = PluginWindow;
        if (_container == IntPtr.Zero || pluginWindow == IntPtr.Zero || _embedded == pluginWindow || !this.IsVisibleInTree || Editor is not { } editor)
        {
            return;
        }

        if (!GetClientRect(_container, out NativeRect bounds) || bounds.Right < 16 || bounds.Bottom < 16)
        {
            return;
        }

        _lastWidth = bounds.Right;
        _lastHeight = bounds.Bottom;
        if (GetParent(pluginWindow) == _container)
        {
            // Hängt schon hier: nur die Größe nachführen.
            _embedded = pluginWindow;
            SetWindowPos(pluginWindow, IntPtr.Zero, 0, 0, bounds.Right, bounds.Bottom, SwpNoZOrder | SwpNoActivate | SwpAsyncWindowPos);
            return;
        }

        // Der Auftrag geht an den Plugin-Prozess, ohne dass die Oberfläche auf die Antwort wartet.
        _embedded = pluginWindow;
        editor.EmbedAraEditor(_container, bounds.Right, bounds.Bottom);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr CreateWindowExW(int extendedStyle, string className, string windowName, int style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr parameter);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(IntPtr window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindow(IntPtr window);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetParent(IntPtr window);

    [LibraryImport("user32.dll")]
    private static partial IntPtr SetParent(IntPtr child, IntPtr newParent);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindowAsync(IntPtr window, int command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetClientRect(IntPtr window, out NativeRect rectangle);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
}
