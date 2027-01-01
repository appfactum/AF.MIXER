using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.App.Controls;
using AF.Mixer.App.Services;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Rondo;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.App.Views;

/// <summary>
/// Fenster von AF Rondo. Code-Behind nur für Fensterlage, Tastatur (Leertaste, Computer-Tastatur als Klavier, Rückgängig),
/// Oberflächengröße und das Ziehen des Rings „Bewegung“ auf einen Klangregler.
/// </summary>
public partial class RondoWindow : ChromeWindow
{
    private const string MotionDragFormat = "AF.MIXER.RondoMotion";

    private readonly MainViewModel _mainViewModel;
    private bool _isClosingSilently;
    private Point _motionDragStart;

    /// <summary>Erzeugt das Fenster.</summary>
    public RondoWindow(MainViewModel mainViewModel)
    {
        _mainViewModel = mainViewModel ?? throw new ArgumentNullException(nameof(mainViewModel));
        InitializeComponent();
        DataContext = mainViewModel.Rondo;
        applyPlacement();
        applyAppearance();
        InputBindings.Add(new KeyBinding(mainViewModel.UndoCommand, Key.Z, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(mainViewModel.RedoCommand, Key.Y, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(mainViewModel.RedoCommand, Key.Z, ModifierKeys.Control | ModifierKeys.Shift));
        InputBindings.Add(new KeyBinding(new CommunityToolkit.Mvvm.Input.RelayCommand(Close), Key.W, ModifierKeys.Control));
        mainViewModel.AppearanceSettingsChanged += onAppearanceSettingsChanged;
        Activated += (_, _) => selectOwnTrack();
        Deactivated += (_, _) => _mainViewModel.ReleaseComputerKeyboard();
        this.AddPreviewKeyDownHandler(onPreviewKeyDown);
        this.AddPreviewKeyUpHandler((_, keyEventArguments) => keyEventArguments.Handled = _mainViewModel.HandleComputerKeyUp(keyEventArguments.Key.ToString()));
    }

    /// <summary>Schließt das Fenster beim Beenden des Programms.</summary>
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
            _mainViewModel.RememberRondoWindowPlacement(new MixerWindowPlacement(bounds.Left, bounds.Top, bounds.Width, bounds.Height, WindowState == WindowState.Maximized));
        }
    }

    /// <inheritdoc />
    protected override void OnClosed(EventArgs e)
    {
        _mainViewModel.AppearanceSettingsChanged -= onAppearanceSettingsChanged;
        _mainViewModel.ReleaseComputerKeyboard();

        // Die Ansicht hängt am langlebigen Modell: ohne Datenkontext löst sie sich wieder davon.
        DataContext = null;
        base.OnClosed(e);
        _mainViewModel.OnRondoWindowClosed();
        if (!_isClosingSilently)
        {
            Owner?.Activate();
        }
    }

    private void applyPlacement()
    {
        if (_mainViewModel.RondoWindowPlacement is not MixerWindowPlacement placement)
        {
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            return;
        }

        Width = Math.Max(MinWidth, placement.Width);
        Height = Math.Max(MinHeight, placement.Height);
        if (!InstrumentEditorWindow.IsOnAnyScreen(placement.Left, placement.Top))
        {
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            return;
        }

        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = placement.Left;
        Top = placement.Top;
        if (placement.IsMaximized)
        {
            Loaded += (_, _) => WindowState = WindowState.Maximized;
        }
    }

    // Tastatur und MIDI spielen die Spur, deren Muster man gerade sieht.
    private void selectOwnTrack()
    {
        if (_mainViewModel.Rondo.Track is TrackViewModel track && _mainViewModel.Tracks.Contains(track) && !ReferenceEquals(_mainViewModel.SelectedTrack, track))
        {
            _mainViewModel.SelectTrack(track);
        }
    }

    private void onAppearanceSettingsChanged(object? sender, EventArgs eventArguments) => applyAppearance();

    private void applyAppearance()
    {
        double scale = _mainViewModel.AppSettings.UiScalePercent / 100.0;
        ScaledRootGrid.LayoutTransform = Math.Abs(scale - 1.0) < 0.001 ? Transform.Identity : new ScaleTransform(scale, scale);
        Stage.ReducesMotion = _mainViewModel.ReducesMotion;
    }

    private void onPreviewKeyDown(object sender, KeyEventArgs keyEventArguments)
    {
        if ((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) != 0 || WindowShortcuts.IsTextInputFocused)
        {
            return;
        }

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

    private void motionHandle_MouseLeftButtonDown(object sender, MouseButtonEventArgs mouseButtonEventArguments) => _motionDragStart = mouseButtonEventArguments.GetPosition(this);

    private void motionHandle_MouseMove(object sender, MouseEventArgs mouseEventArguments)
    {
        Vector distance = mouseEventArguments.GetPosition(this) - _motionDragStart;
        if (mouseEventArguments.LeftButton == MouseButtonState.Pressed
            && (Math.Abs(distance.X) >= SystemParameters.MinimumHorizontalDragDistance || Math.Abs(distance.Y) >= SystemParameters.MinimumVerticalDragDistance))
        {
            DragDrop.DoDragDrop((DependencyObject)sender, new DataObject(MotionDragFormat, true), DragDropEffects.Link);
        }
    }

    private void motionTarget_DragOver(object sender, DragEventArgs dragEventArguments)
    {
        dragEventArguments.Effects = dragEventArguments.Data.GetDataPresent(MotionDragFormat) ? DragDropEffects.Link : DragDropEffects.None;
        dragEventArguments.Handled = true;
    }

    private void motionTarget_Drop(object sender, DragEventArgs dragEventArguments)
    {
        if (dragEventArguments.Data.GetDataPresent(MotionDragFormat) && sender is FrameworkElement { DataContext: RondoMotionTargetViewModel target })
        {
            target.Drop();
            dragEventArguments.Handled = true;
        }
    }
}
