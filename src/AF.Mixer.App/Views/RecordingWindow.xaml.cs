using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.App.Controls;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Recording;

namespace AF.Mixer.App.Views;

/// <summary>
/// Aufnahme-Fenster einer Audiospur (Entwurf A). Code-Behind nur für Fensterlage, Tastatur (Leertaste, Rückgängig,
/// Strg+W, F1) und die Oberflächen-Größe; alles andere steht im <see cref="RecordingWindowViewModel"/>.
/// </summary>
public partial class RecordingWindow : ChromeWindow
{
    private static Rect? s_lastBounds;
    private readonly MainViewModel _mainViewModel;
    private bool _isClosingSilently;
    private bool _isFocusFromKeyboard;

    /// <summary>Erzeugt das Fenster für ein Fenster-Modell.</summary>
    public RecordingWindow(RecordingWindowViewModel window, MainViewModel mainViewModel)
    {
        ArgumentNullException.ThrowIfNull(window);
        _mainViewModel = mainViewModel ?? throw new ArgumentNullException(nameof(mainViewModel));
        InitializeComponent();
        Model = window;
        ApplyLastBounds();
        InputBindings.Add(new KeyBinding(mainViewModel.UndoCommand, Key.Z, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(mainViewModel.RedoCommand, Key.Y, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(mainViewModel.RedoCommand, Key.Z, ModifierKeys.Control | ModifierKeys.Shift));
        InputBindings.Add(new KeyBinding(new RelayKeyCommand(Close), Key.W, ModifierKeys.Control));
        LocationChanged += (_, _) => RememberBounds();
        SizeChanged += (_, _) => RememberBounds();
        Activated += (_, _) => _mainViewModel.OnRecordingWindowActivated(Model);
        PreviewKeyDown += Window_PreviewKeyDown;
        PreviewGotKeyboardFocus += (_, _) => _isFocusFromKeyboard = InputManager.Current.MostRecentInputDevice is KeyboardDevice;
        _mainViewModel.AppearanceSettingsChanged += OnAppearanceSettingsChanged;
        ApplyUiScale();
    }

    /// <summary>Fenster-Modell (wechselt beim Neuaufbau des Projekts, das Fenster bleibt).</summary>
    public RecordingWindowViewModel Model
    {
        get => (RecordingWindowViewModel)DataContext;
        set => DataContext = value;
    }

    /// <summary>Schließt das Fenster, ohne das Modell aus der Liste zu nehmen (die Liste wird gerade neu aufgebaut).</summary>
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
        _mainViewModel.AppearanceSettingsChanged -= OnAppearanceSettingsChanged;
        base.OnClosed(e);
        if (!_isClosingSilently)
        {
            _mainViewModel.CloseRecordingWindow(Model);
            Owner?.Activate();
        }
    }

    // Die Fenster der Spuren öffnen dort, wo das letzte war (innerhalb dieser Sitzung); sonst über dem Hauptfenster.
    private void ApplyLastBounds()
    {
        if (s_lastBounds is Rect bounds && IsOnAnyScreen(bounds.Left, bounds.Top))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = bounds.Left + 24;
            Top = bounds.Top + 24;
            Width = Math.Max(MinWidth, bounds.Width);
            Height = Math.Max(MinHeight, bounds.Height);
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
    }

    private void RememberBounds()
    {
        if (IsLoaded && WindowState == System.Windows.WindowState.Normal)
        {
            s_lastBounds = new Rect(Left, Top, ActualWidth, ActualHeight);
        }
    }

    private static bool IsOnAnyScreen(double left, double top)
        => left + 80 > SystemParameters.VirtualScreenLeft && top + 20 > SystemParameters.VirtualScreenTop
           && left < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 80
           && top < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 40;

    private void OnAppearanceSettingsChanged(object? sender, EventArgs e) => ApplyUiScale();

    private void ApplyUiScale()
    {
        double scale = _mainViewModel.AppSettings.UiScalePercent / 100.0;
        ScaledRootGrid.LayoutTransform = Math.Abs(scale - 1.0) < 0.001 ? Transform.Identity : new ScaleTransform(scale, scale);
    }

    /// <summary>
    /// F1 erklärt das Element unter der Maus wie überall; auf einer freien Fläche des Fensters öffnet es statt der
    /// Startseite des Hilfe-Centers die Erklärung des Aufnahme-Fensters mit dem Artikel „Aufnehmen“.
    /// </summary>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.Key == Key.F1 && Keyboard.Modifiers == ModifierKeys.None
            && Services.ContextHelp.FindHelpAt(Mouse.DirectlyOver as DependencyObject) is null
            && Services.ContextHelp.FindHelpAt(Keyboard.FocusedElement as DependencyObject) is null)
        {
            _mainViewModel.OpenHelpForElement(
                "Help_Rec_Open", Services.LocalizationService.Instance["Rec_Title"], _mainViewModel.ShortcutTextForIdentifier("track.recordingSource"));
            e.Handled = true;
            return;
        }

        base.OnPreviewKeyDown(e);
    }

    private static bool IsTextInputFocused => Keyboard.FocusedElement is TextBoxBase or PasswordBox or ComboBox { IsEditable: true };

    private void Window_PreviewKeyDown(object sender, KeyEventArgs keyEventArguments)
    {
        if (IsTextInputFocused)
        {
            if (keyEventArguments.Key == Key.Escape && Model.IsApplicationSearchOpen)
            {
                Model.IsApplicationSearchOpen = false;
                keyEventArguments.Handled = true;
            }

            return;
        }

        // Wer mit Tab auf einen Knopf oder ein Kästchen gegangen ist, löst ihn mit der Leertaste aus; nach einem
        // Mausklick bleibt die Leertaste Wiedergabe/Stopp wie im Hauptfenster.
        if (keyEventArguments.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.None
            && !(_isFocusFromKeyboard && Keyboard.FocusedElement is ButtonBase))
        {
            if (_mainViewModel.TogglePlaybackCommand.CanExecute(null))
            {
                _mainViewModel.TogglePlaybackCommand.Execute(null);
            }

            keyEventArguments.Handled = true;
        }
    }

    // Das Suchfeld bekommt beim Öffnen den Fokus.
    private void SearchBox_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs eventArguments)
    {
        if (sender is TextBox { IsVisible: true } searchBox)
        {
            Dispatcher.BeginInvoke(new Action(() => searchBox.Focus()), System.Windows.Threading.DispatcherPriority.Input);
        }
    }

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
