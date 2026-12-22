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
/// Ausgelagerter Mixer mit Geräte-Kette. Das Fenster hat bewusst kein Besitzerfenster: So bleibt es auf einem zweiten
/// Bildschirm stehen, wenn das Hauptfenster minimiert wird, und verdeckt es auf einem gemeinsamen Bildschirm nicht dauernd.
/// Code-Behind nur für Fensterlage, Tastatur und Oberflächengröße.
/// </summary>
public partial class MixerWindow : ChromeWindow
{
    private readonly MainViewModel _mainViewModel;
    private readonly WindowShortcuts _shortcuts;
    private bool _isClosingSilently;

    /// <summary>Erzeugt das Fenster.</summary>
    /// <param name="mainViewModel">Ansichtsmodell des Hauptfensters.</param>
    /// <param name="mainWindow">Hauptfenster; über ihm erscheint der Mixer beim ersten Mal.</param>
    public MixerWindow(MainViewModel mainViewModel, Window mainWindow)
    {
        _mainViewModel = mainViewModel ?? throw new ArgumentNullException(nameof(mainViewModel));
        ArgumentNullException.ThrowIfNull(mainWindow);
        InitializeComponent();
        _shortcuts = new WindowShortcuts(this);
        DataContext = mainViewModel;
        applyPlacement(mainWindow);
        applyUiScale();
        _shortcuts.Bind(mainViewModel.MixerWindowShortcuts);
        mainViewModel.PropertyChanged += onMainViewModelPropertyChanged;
        mainViewModel.AppearanceSettingsChanged += onAppearanceSettingsChanged;
        Activated += (_, _) => _mainViewModel.IsMixerWindowActive = true;
        Deactivated += (_, _) =>
        {
            _mainViewModel.IsMixerWindowActive = false;
            _mainViewModel.ReleaseComputerKeyboard();
        };
        PreviewKeyDown += onPreviewKeyDown;
        PreviewKeyUp += (_, keyEventArguments) => keyEventArguments.Handled = _mainViewModel.HandleComputerKeyUp(keyEventArguments.Key.ToString());
    }

    /// <summary>Schließt das Fenster, ohne den Mixer anzudocken (Programmende oder schon angedockt).</summary>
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

    /// <inheritdoc />
    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        Rect bounds = RestoreBounds;
        if (!bounds.IsEmpty)
        {
            _mainViewModel.RememberMixerWindowPlacement(
                new MixerWindowPlacement(bounds.Left, bounds.Top, bounds.Width, bounds.Height, WindowState == WindowState.Maximized));
        }
    }

    /// <inheritdoc />
    protected override void OnClosed(EventArgs e)
    {
        _mainViewModel.PropertyChanged -= onMainViewModelPropertyChanged;
        _mainViewModel.AppearanceSettingsChanged -= onAppearanceSettingsChanged;
        _mainViewModel.IsMixerWindowActive = false;
        _mainViewModel.ReleaseComputerKeyboard();

        // Die Ansicht hängt sich an das langlebige Ansichtsmodell: ohne Datenkontext löst sie sich wieder davon.
        DataContext = null;

        // Zuerst „Closed“ melden: das Hauptfenster vergisst das Fenster, bevor sich der Zustand ändert.
        base.OnClosed(e);
        if (!_isClosingSilently)
        {
            _mainViewModel.DockMixer(showsMixer: false);
        }
    }

    // Gespeicherte Lage; beim ersten Mal (oder ohne den damaligen Bildschirm) mittig über dem Hauptfenster.
    private void applyPlacement(Window mainWindow)
    {
        MixerWindowPlacement? placement = _mainViewModel.MixerWindowPlacement;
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
            _shortcuts.Bind(_mainViewModel.MixerWindowShortcuts);
        }
    }

    private void onAppearanceSettingsChanged(object? sender, EventArgs eventArguments) => applyUiScale();

    private void applyUiScale()
    {
        double scale = _mainViewModel.AppSettings.UiScalePercent / 100.0;
        ScaledRootGrid.LayoutTransform = Math.Abs(scale - 1.0) < 0.001 ? Transform.Identity : new ScaleTransform(scale, scale);
    }

    private void onPreviewKeyDown(object sender, KeyEventArgs keyEventArguments)
    {
        if ((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) != 0 || WindowShortcuts.IsTextInputFocused)
        {
            return;
        }

        // Computer-Tastatur als Klavier: die gewählte Spur lässt sich auch beim Mischen anspielen.
        if (_mainViewModel.HandleComputerKeyDown(keyEventArguments.Key.ToString()))
        {
            keyEventArguments.Handled = true;
            return;
        }

        // Leertaste startet/stoppt immer – auch wenn gerade ein Knopf den Fokus hat (der würde sonst erneut klicken).
        if (keyEventArguments.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (_mainViewModel.TogglePlaybackCommand.CanExecute(null))
            {
                _mainViewModel.TogglePlaybackCommand.Execute(null);
            }

            keyEventArguments.Handled = true;
        }
    }
}
