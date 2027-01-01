using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.App.Controls;
using AF.Mixer.App.Services;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.App.Views;

/// <summary>
/// Ansicht des Hauptfensters in einem eigenen Fenster (Mixer, Visualizer). Es hat bewusst kein Besitzerfenster: So bleibt
/// es auf einem zweiten Bildschirm stehen, wenn das Hauptfenster minimiert wird, und verdeckt es auf einem gemeinsamen
/// Bildschirm nicht dauernd. Kümmert sich um Fensterlage, Tastatur und Oberflächengröße.
/// </summary>
public abstract class DetachedWindow : ChromeWindow
{
    private readonly WindowShortcuts _shortcuts;
    private FrameworkElement? _scaledRoot;
    private bool _isClosingSilently;

    /// <summary>Erzeugt das Fenster; die Ableitung ruft nach InitializeComponent <see cref="Attach"/> auf.</summary>
    /// <param name="mainViewModel">Ansichtsmodell des Hauptfensters.</param>
    protected DetachedWindow(MainViewModel mainViewModel)
    {
        Main = mainViewModel ?? throw new ArgumentNullException(nameof(mainViewModel));
        _shortcuts = new WindowShortcuts(this);
    }

    /// <summary>Ansichtsmodell des Hauptfensters.</summary>
    protected MainViewModel Main { get; }

    /// <summary>Gespeicherte Lage; null, wenn das Fenster noch nie offen war.</summary>
    protected abstract MixerWindowPlacement? SavedPlacement { get; }

    /// <summary>Schließt das Fenster, ohne die Ansicht anzudocken (Programmende oder schon angedockt).</summary>
    public void CloseSilently()
    {
        _isClosingSilently = true;
        Close();
    }

    /// <summary>Holt das Fenster nach vorn (auch aus der Minimierung).</summary>
    public void BringToFront()
    {
        if (WindowState == WindowState.Minimized)
        {
            SystemCommands.RestoreWindow(this);
        }

        Activate();
    }

    /// <summary>Verbindet das fertig geladene Fenster mit dem Programm.</summary>
    /// <param name="mainWindow">Hauptfenster; über ihm erscheint das Fenster beim ersten Mal.</param>
    /// <param name="scaledRoot">Inhalt, der der eingestellten Oberflächengröße folgt.</param>
    protected void Attach(Window mainWindow, FrameworkElement scaledRoot)
    {
        ArgumentNullException.ThrowIfNull(mainWindow);
        _scaledRoot = scaledRoot ?? throw new ArgumentNullException(nameof(scaledRoot));
        DataContext = Main;
        applyPlacement(mainWindow);
        applyUiScale();
        _shortcuts.Bind(Main.MixerWindowShortcuts);
        Main.PropertyChanged += onMainViewModelPropertyChanged;
        Main.AppearanceSettingsChanged += onAppearanceSettingsChanged;
        Activated += (_, _) => OnActiveChanged(isActive: true);
        Deactivated += (_, _) =>
        {
            OnActiveChanged(isActive: false);
            Main.ReleaseComputerKeyboard();
        };
        this.AddPreviewKeyDownHandler(onPreviewKeyDown);
        this.AddPreviewKeyUpHandler((_, keyEventArguments) => keyEventArguments.Handled = Main.HandleComputerKeyUp(keyEventArguments.Key.ToString()));
    }

    /// <summary>Merkt sich die Lage des Fensters.</summary>
    protected abstract void SavePlacement(MixerWindowPlacement placement);

    /// <summary>Dockt die Ansicht wieder an, weil der Anwender das Fenster geschlossen hat.</summary>
    protected abstract void DockView();

    /// <summary>Das Fenster wurde aktiv oder inaktiv.</summary>
    protected virtual void OnActiveChanged(bool isActive)
    {
    }

    /// <inheritdoc />
    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        Rect bounds = RestoreBounds;
        if (!bounds.IsEmpty)
        {
            SavePlacement(new MixerWindowPlacement(bounds.Left, bounds.Top, bounds.Width, bounds.Height, WindowState == WindowState.Maximized));
        }
    }

    /// <inheritdoc />
    protected override void OnClosed(EventArgs e)
    {
        Main.PropertyChanged -= onMainViewModelPropertyChanged;
        Main.AppearanceSettingsChanged -= onAppearanceSettingsChanged;
        OnActiveChanged(isActive: false);
        Main.ReleaseComputerKeyboard();

        // Die Ansicht hängt sich an das langlebige Ansichtsmodell: ohne Datenkontext löst sie sich wieder davon.
        DataContext = null;

        // Zuerst „Closed“ melden: das Hauptfenster vergisst das Fenster, bevor sich der Zustand ändert.
        base.OnClosed(e);
        if (!_isClosingSilently)
        {
            DockView();
        }
    }

    // Gespeicherte Lage; beim ersten Mal (oder ohne den damaligen Bildschirm) mittig über dem Hauptfenster.
    private void applyPlacement(Window mainWindow)
    {
        MixerWindowPlacement? placement = SavedPlacement;
        if (placement is not null)
        {
            Width = Math.Max(MinWidth, placement.Width);
            Height = Math.Max(MinHeight, placement.Height);
        }

        if (placement is not null && InstrumentEditorWindow.IsOnAnyScreen(placement.Left, placement.Top))
        {
            Left = placement.Left;
            Top = placement.Top;
            if (placement.IsMaximized)
            {
                // Erst nach dem Anzeigen maximieren: dann auf dem Bildschirm, auf dem das Fenster liegt.
                Loaded += (_, _) => WindowState = WindowState.Maximized;
            }

            return;
        }

        Rect mainBounds = mainWindow.RestoreBounds;
        if (mainBounds.IsEmpty)
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            return;
        }

        Left = mainBounds.Left + ((mainBounds.Width - Width) / 2.0);
        Top = Math.Max(SystemParameters.VirtualScreenTop, mainBounds.Top + ((mainBounds.Height - Height) / 2.0));
    }

    private void onMainViewModelPropertyChanged(object? sender, PropertyChangedEventArgs changeArguments)
    {
        if (changeArguments.PropertyName is null or "" or nameof(MainViewModel.KeyboardShortcuts))
        {
            _shortcuts.Bind(Main.MixerWindowShortcuts);
        }
    }

    private void onAppearanceSettingsChanged(object? sender, EventArgs eventArguments) => applyUiScale();

    private void applyUiScale()
    {
        double scale = Main.AppSettings.UiScalePercent / 100.0;
        _scaledRoot!.LayoutTransform = Math.Abs(scale - 1.0) < 0.001 ? Transform.Identity : new ScaleTransform(scale, scale);
    }

    private void onPreviewKeyDown(object sender, KeyEventArgs keyEventArguments)
    {
        if ((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) != 0 || WindowShortcuts.IsTextInputFocused)
        {
            return;
        }

        // Computer-Tastatur als Klavier: die gewählte Spur lässt sich auch hier anspielen.
        if (Main.HandleComputerKeyDown(keyEventArguments.Key.ToString()))
        {
            keyEventArguments.Handled = true;
            return;
        }

        // Leertaste startet/stoppt immer – auch wenn gerade ein Knopf den Fokus hat (der würde sonst erneut klicken).
        if (keyEventArguments.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (Main.TogglePlaybackCommand.CanExecute(null))
            {
                Main.TogglePlaybackCommand.Execute(null);
            }

            keyEventArguments.Handled = true;
        }
    }
}
