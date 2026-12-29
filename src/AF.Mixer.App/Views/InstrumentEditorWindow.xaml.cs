using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using AF.Mixer.App.Controls;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Recording;

namespace AF.Mixer.App.Views;

/// <summary>
/// Instrument-Fenster einer Spur. Code-Behind nur für Fensterlage, Tastatur (Leertaste, Computer-Tastatur als
/// Klavier, Rückgängig), Bildwiederholung der Anzeige und das Andocken der
/// Plugin-Oberfläche (ein Fenster des Plugin-Host-Prozesses, das mit diesem Fenster mitwandert).
/// </summary>
public partial class InstrumentEditorWindow : ChromeWindow
{
    private const int PluginStatusFrameInterval = 15;

    private readonly MainViewModel _mainViewModel;
    private bool _isClosingSilently;
    private bool _isRestoringBounds;
    private int _frameCounter;
    private bool _shouldFitEditor;

    /// <summary>Erzeugt das Fenster für ein Fenster-Modell.</summary>
    public InstrumentEditorWindow(InstrumentEditorViewModel editor, MainViewModel mainViewModel)
    {
        ArgumentNullException.ThrowIfNull(editor);
        _mainViewModel = mainViewModel ?? throw new ArgumentNullException(nameof(mainViewModel));
        InitializeComponent();
        Editor = editor;
        InstrumentEditorWindowState savedState = editor.WindowState;
        _shouldFitEditor = savedState.Left is null
            || (savedState.Width <= InstrumentEditorWindowState.FmDefaultWidth && savedState.Height <= InstrumentEditorWindowState.FmDefaultHeight)
            || (savedState.Width == InstrumentEditorWindowState.PolyDefaultWidth && savedState.Height == InstrumentEditorWindowState.PolyDefaultHeight)
            || (savedState.Width == InstrumentEditorWindowState.MonoDefaultWidth && savedState.Height == InstrumentEditorWindowState.MonoDefaultHeight)
            || (savedState.Width == InstrumentEditorWindowState.FmCompactDefaultWidth && savedState.Height == InstrumentEditorWindowState.FmCompactDefaultHeight);
        ApplySavedBounds();
        ContentRendered += (_, _) => FitEditorOnce();
        InputBindings.Add(new KeyBinding(mainViewModel.UndoCommand, Key.Z, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(mainViewModel.RedoCommand, Key.Y, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(mainViewModel.RedoCommand, Key.Z, ModifierKeys.Control | ModifierKeys.Shift));
        InputBindings.Add(new KeyBinding(new RelayKeyCommand(Close), Key.W, ModifierKeys.Control));
        LocationChanged += (_, _) => RememberBounds();
        SizeChanged += (_, _) => RememberBounds();
        Activated += (_, _) => _mainViewModel.OnInstrumentEditorActivated(Editor);
        Deactivated += (_, _) => _mainViewModel.ReleaseComputerKeyboard();
        PreviewKeyDown += Window_PreviewKeyDown;
        PreviewKeyUp += Window_PreviewKeyUp;
        CompositionTarget.Rendering += OnRendering;
        _mainViewModel.AppearanceSettingsChanged += OnAppearanceSettingsChanged;
        ApplyUiScale();
    }

    /// <summary>Fenster-Modell (wechselt beim Neuaufbau des Projekts, das Fenster bleibt).</summary>
    public InstrumentEditorViewModel Editor
    {
        get => (InstrumentEditorViewModel)DataContext;
        set => DataContext = value;
    }

    /// <summary>Schließt das Fenster, ohne den gespeicherten Zustand „offen“ zu ändern (Projekt wird neu aufgebaut).</summary>
    public void CloseSilently()
    {
        _isClosingSilently = true;
        Close();
    }

    /// <summary>Holt das Fenster nach vorn (auch aus der Minimierung).</summary>
    public void BringToFront()
    {
        if (WindowState == System.Windows.WindowState.Minimized)
        {
            WindowState = System.Windows.WindowState.Normal;
        }

        Activate();
    }

    /// <inheritdoc />
    protected override void OnClosed(EventArgs e)
    {
        CompositionTarget.Rendering -= OnRendering;
        _mainViewModel.AppearanceSettingsChanged -= OnAppearanceSettingsChanged;
        _mainViewModel.ReleaseComputerKeyboard();

        // Zuerst „Closed“ melden: das Hauptfenster vergisst das Fenster, bevor die Liste sich ändert.
        base.OnClosed(e);
        if (_isClosingSilently)
        {
            Editor.OnWindowClosed();
        }
        else
        {
            _mainViewModel.CloseInstrumentEditor(Editor);
            Owner?.Activate();
        }
    }

    private void ApplySavedBounds()
    {
        _isRestoringBounds = true;
        InstrumentEditorWindowState state = Editor.WindowState;
        Width = Math.Max(InstrumentEditorWindowState.MinimumWidth, state.Width);
        Height = Math.Max(InstrumentEditorWindowState.MinimumHeight, state.Height);
        if (state.Left is double left && state.Top is double top && IsOnAnyScreen(left, top))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = left;
            Top = top;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }

        _isRestoringBounds = false;
    }

    // FM-Synth, AF Poly, AF Wave, AF Mono, AF Organ und AF Keys (Seite Klang): Das Fenster wächst einmal so weit, dass die Seite ohne Scrollen
    // passt (höchstens Bildschirmgröße). Gilt beim ersten Öffnen und solange die Größe nie über den Standard hinaus
    // verändert wurde.
    private void FitEditorOnce()
    {
        ScrollViewer? scroller = Editor.ShowsFmEditor && Editor.FmEditor?.ShowsSoundPage == true ? FmScroller
            : Editor.ShowsPolyEditor && Editor.PolyEditor?.ShowsSoundPage == true ? PolyScroller
            : Editor.ShowsSawEditor && Editor.SawEditor?.ShowsSoundPage == true ? SawScroller
            : Editor.ShowsMateriaEditor && Editor.MateriaEditor?.ShowsSoundPage == true ? MateriaScroller
            : Editor.ShowsVectorEditor && Editor.VectorEditor?.ShowsSoundPage == true ? VectorScroller
            : Editor.ShowsNebulaEditor && Editor.NebulaEditor?.ShowsSoundPage == true ? NebulaScroller
            : Editor.ShowsPrismaEditor && Editor.PrismaEditor?.ShowsSoundPage == true ? PrismaScroller
            : Editor.ShowsWaveEditor && Editor.WaveEditor?.ShowsSoundPage == true ? WaveScroller
            : Editor.ShowsMonoEditor && Editor.MonoEditor?.ShowsSoundPage == true ? MonoScroller
            : Editor.ShowsOrganEditor && Editor.OrganEditor?.ShowsSoundPage == true ? OrganScroller
            : Editor.ShowsKeysEditor && Editor.KeysEditor?.ShowsSoundPage == true ? KeysScroller
            : Editor.ShowsSamplerEditor ? SamplerScroller
            : null;
        if (!_shouldFitEditor || scroller is null)
        {
            return;
        }

        _shouldFitEditor = false;
        scroller.UpdateLayout();
        double missingWidth = Math.Max(0.0, scroller.ExtentWidth - scroller.ViewportWidth);
        double missingHeight = Math.Max(0.0, scroller.ExtentHeight - scroller.ViewportHeight);
        if (missingWidth < 1.0 && missingHeight < 1.0)
        {
            return;
        }

        double scale = _mainViewModel.AppSettings.UiScalePercent / 100.0;
        Rect workArea = SystemParameters.WorkArea;
        double newWidth = Math.Min(workArea.Width, ActualWidth + (missingWidth * scale) + 4);
        double newHeight = Math.Min(workArea.Height, ActualHeight + (missingHeight * scale) + 4);
        Width = newWidth;
        Height = newHeight;
        Left = Math.Clamp(Left - ((newWidth - ActualWidth) / 2), workArea.Left, Math.Max(workArea.Left, workArea.Right - newWidth));
        Top = Math.Clamp(Top - ((newHeight - ActualHeight) / 2), workArea.Top, Math.Max(workArea.Top, workArea.Bottom - newHeight));
    }

    /// <summary>True, wenn die Lage auf einem Bildschirm liegt (sonst öffnet das Fenster wieder mittig: Bildschirm abgezogen).</summary>
    internal static bool IsOnAnyScreen(double left, double top)
        => left + 80 > SystemParameters.VirtualScreenLeft && top + 20 > SystemParameters.VirtualScreenTop
           && left < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 80
           && top < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 40;

    private void RememberBounds()
    {
        if (!_isRestoringBounds && IsLoaded && WindowState == System.Windows.WindowState.Normal)
        {
            Editor.RememberBounds(Left, Top, ActualWidth, ActualHeight);
        }
    }

    private void OnAppearanceSettingsChanged(object? sender, EventArgs e) => ApplyUiScale();

    private void ApplyUiScale()
    {
        double scale = _mainViewModel.AppSettings.UiScalePercent / 100.0;
        ScaledRootGrid.LayoutTransform = Math.Abs(scale - 1.0) < 0.001 ? Transform.Identity : new ScaleTransform(scale, scale);
    }

    private static bool IsTextInputFocused => Keyboard.FocusedElement is TextBoxBase or PasswordBox or ComboBox { IsEditable: true };

    private static bool IsPlainKey() => (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) == 0;

    private void Window_PreviewKeyDown(object sender, KeyEventArgs keyEventArguments)
    {
        if (!IsPlainKey() || IsTextInputFocused)
        {
            return;
        }

        // Computer-Tastatur als Klavier: so lässt sich der Klang beim Bearbeiten direkt anspielen.
        if (_mainViewModel.HandleComputerKeyDown(keyEventArguments.Key.ToString()))
        {
            keyEventArguments.Handled = true;
            return;
        }

        if (keyEventArguments.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (_mainViewModel.TogglePlaybackCommand.CanExecute(null))
            {
                _mainViewModel.TogglePlaybackCommand.Execute(null);
            }

            keyEventArguments.Handled = true;
        }
    }

    private void Window_PreviewKeyUp(object sender, KeyEventArgs keyEventArguments)
        => keyEventArguments.Handled = _mainViewModel.HandleComputerKeyUp(keyEventArguments.Key.ToString());

    private void OnRendering(object? sender, EventArgs e)
    {
        if (!IsVisible || WindowState == System.Windows.WindowState.Minimized)
        {
            return;
        }

        Editor.Card.RefreshWaveform();
        if (++_frameCounter % 2 == 0)
        {
            // Automatisierte Schnellregler zeigen beim Abspielen ihre Bewegung (etwa 30-mal je Sekunde).
            Editor.Card.RefreshLiveMacros();
        }

        if (_frameCounter % PluginStatusFrameInterval == 0 && Editor.IsPlugin)
        {
            Editor.Card.RefreshPluginStatus();
            DockPluginEditor();
        }
    }

    private void OpenPluginEditor_Click(object sender, RoutedEventArgs routedEventArguments) => _ = OpenAndDockPluginEditorAsync();

    private async Task OpenAndDockPluginEditorAsync()
    {
        await Editor.Card.OpenPluginEditorAsync().ConfigureAwait(true);
        DockPluginEditor();
    }

    // Hält die Plugin-Oberfläche rechts neben diesem Fenster (oben bündig), solange „Andocken“ an ist.
    private void DockPluginEditor()
    {
        if (!OperatingSystem.IsWindows() || !Editor.IsPluginEditorDocked || WindowState != System.Windows.WindowState.Normal)
        {
            return;
        }

        IntPtr pluginWindow = Editor.Card.PluginEditorWindowHandle;
        IntPtr ownWindow = new WindowInteropHelper(this).Handle;
        if (pluginWindow == IntPtr.Zero || ownWindow == IntPtr.Zero
            || !NativeWindowMethods.GetWindowRect(ownWindow, out NativeWindowMethods.Rect ownBounds)
            || !NativeWindowMethods.GetWindowRect(pluginWindow, out NativeWindowMethods.Rect pluginBounds))
        {
            return;
        }

        if (pluginBounds.Left != ownBounds.Right || pluginBounds.Top != ownBounds.Top)
        {
            _ = NativeWindowMethods.SetWindowPos(pluginWindow, IntPtr.Zero, ownBounds.Right, ownBounds.Top, 0, 0,
                NativeWindowMethods.SwpNoSize | NativeWindowMethods.SwpNoZOrder | NativeWindowMethods.SwpNoActivate);
        }
    }

    /// <summary>Einfacher Befehl für eine Tastenbelegung des Fensters.</summary>
    private sealed class RelayKeyCommand(Action action) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => action();
    }
}

/// <summary>Fensterlage fremder Fenster (Plugin-Oberfläche im Host-Prozess).</summary>
internal static partial class NativeWindowMethods
{
    /// <summary>SWP_NOSIZE.</summary>
    internal const uint SwpNoSize = 0x0001;

    /// <summary>SWP_NOZORDER.</summary>
    internal const uint SwpNoZOrder = 0x0004;

    /// <summary>SWP_NOACTIVATE.</summary>
    internal const uint SwpNoActivate = 0x0010;

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetWindowRect(IntPtr windowHandle, out Rect rectangle);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetWindowPos(IntPtr windowHandle, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    /// <summary>RECT in Gerätepixeln.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect
    {
        /// <summary>Links.</summary>
        public int Left;

        /// <summary>Oben.</summary>
        public int Top;

        /// <summary>Rechts.</summary>
        public int Right;

        /// <summary>Unten.</summary>
        public int Bottom;
    }
}
