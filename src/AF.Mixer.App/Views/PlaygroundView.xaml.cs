using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AF.Mixer.ViewModels.Playground;

namespace AF.Mixer.App.Views;

/// <summary>
/// Spielplatz: Bühne mit Klangkörpern, Energie, Szenen und die Reiter Spielen · Schleifen · Sequenz. Mausgesten der
/// Spielfläche (Gleiten mit gedrückter Taste, Höhe im Feld = Anschlag) und der Aufbau-Taste liegen hier; die Tastatur
/// gibt das Hauptfenster über <see cref="TranslateKey"/> an das ViewModel.
/// </summary>
public partial class PlaygroundView : UserControl
{
    private PlaygroundKeyViewModel? _mouseKey;

    /// <summary>Erzeugt die Ansicht.</summary>
    public PlaygroundView()
    {
        InitializeComponent();
    }

    private PlaygroundViewModel? ViewModel => DataContext as PlaygroundViewModel;

    /// <summary>
    /// Übersetzt eine WPF-Taste in den neutralen Namen des Spielplatzes („Y“, „F3“, „D4“, „PageUp“, „Enter“ …);
    /// null für Tasten, die der Spielplatz nicht kennt.
    /// </summary>
    public static string? TranslateKey(Key key) => key switch
    {
        >= Key.A and <= Key.Z => key.ToString(),
        >= Key.F1 and <= Key.F8 => key.ToString(),
        >= Key.D1 and <= Key.D9 => key.ToString(),
        >= Key.NumPad1 and <= Key.NumPad9 => "D" + (key - Key.NumPad1 + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
        Key.Space => "Space",
        Key.Tab => "Tab",
        Key.PageUp => "PageUp",
        Key.PageDown => "PageDown",
        Key.Enter => "Enter",
        Key.Left => "Left",
        Key.Right => "Right",
        Key.Up => "Up",
        Key.Down => "Down",
        Key.Delete => "Delete",
        Key.Back => "Back",
        _ => null,
    };

    // ===== Szenen =====

    private void Scene_MouseLeftButtonUp(object sender, MouseButtonEventArgs mouseEventArguments)
    {
        if (sender is FrameworkElement { DataContext: PlaygroundSceneViewModel scene })
        {
            ViewModel?.StartScene(scene.Index);
            mouseEventArguments.Handled = true;
        }
    }

    // ===== Aufbau: halten baut auf, loslassen ist der Drop =====

    private void BuildUp_MouseDown(object sender, MouseButtonEventArgs mouseEventArguments)
    {
        ViewModel?.SetBuildingUp(true);
        BuildUpButton.CaptureMouse();
        mouseEventArguments.Handled = true;
    }

    private void BuildUp_MouseUp(object sender, MouseButtonEventArgs mouseEventArguments)
    {
        BuildUpButton.ReleaseMouseCapture();
        ViewModel?.SetBuildingUp(false);
        mouseEventArguments.Handled = true;
    }

    private void BuildUp_MouseLeave(object sender, MouseEventArgs mouseEventArguments)
    {
        if (!BuildUpButton.IsMouseCaptured && ViewModel is { IsBuildingUp: true } viewModel)
        {
            viewModel.SetBuildingUp(false);
        }
    }

    // ===== Spielfläche: Klick spielt, Ziehen gleitet, Höhe im Feld = Anschlag =====

    private void SurfaceKey_MouseDown(object sender, MouseButtonEventArgs mouseEventArguments)
    {
        if (sender is FrameworkElement { DataContext: PlaygroundKeyViewModel key } element)
        {
            pressKey(key, element, mouseEventArguments);
            mouseEventArguments.Handled = true;
        }
    }

    private void SurfaceKey_MouseUp(object sender, MouseButtonEventArgs mouseEventArguments) => releaseMouseKey();

    private void SurfaceKey_MouseEnter(object sender, MouseEventArgs mouseEventArguments)
    {
        if (mouseEventArguments.LeftButton == MouseButtonState.Pressed && _mouseKey is not null
            && sender is FrameworkElement { DataContext: PlaygroundKeyViewModel key } element)
        {
            pressKey(key, element, mouseEventArguments);
        }
    }

    private void SurfaceKey_MouseLeave(object sender, MouseEventArgs mouseEventArguments)
    {
        if (sender is FrameworkElement { DataContext: PlaygroundKeyViewModel key } && ReferenceEquals(key, _mouseKey))
        {
            ViewModel?.PlayKey(key.Index, false);
            if (mouseEventArguments.LeftButton != MouseButtonState.Pressed)
            {
                _mouseKey = null;
            }
        }
    }

    private void pressKey(PlaygroundKeyViewModel key, FrameworkElement element, MouseEventArgs mouseEventArguments)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        if (_mouseKey is { } previous && !ReferenceEquals(previous, key))
        {
            viewModel.PlayKey(previous.Index, false);
        }

        // Oben im Feld kräftig, unten leise.
        double height = Math.Max(1.0, element.ActualHeight);
        double velocity = 0.3 + (0.7 * Math.Clamp(1.0 - (mouseEventArguments.GetPosition(element).Y / height), 0.0, 1.0));
        _mouseKey = key;
        viewModel.PlayKey(key.Index, true, velocity);
    }

    private void releaseMouseKey()
    {
        if (_mouseKey is { } key)
        {
            ViewModel?.PlayKey(key.Index, false);
            _mouseKey = null;
        }
    }

    // ===== Schleifen =====

    private void SlotCard_MouseLeftButtonUp(object sender, MouseButtonEventArgs mouseEventArguments)
    {
        if (sender is FrameworkElement { DataContext: PlaygroundSlotViewModel slot } && ViewModel is { } viewModel)
        {
            // Umschalt+Klick: nur dieser Platz läuft (die anderen des Körpers gehen aus).
            viewModel.ToggleSlot(slot, exclusive: Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            mouseEventArguments.Handled = true;
        }
    }

    private void Library_MouseDoubleClick(object sender, MouseButtonEventArgs mouseEventArguments)
    {
        if (sender is ListBox { SelectedItem: PlaygroundLibraryItemViewModel item })
        {
            ViewModel?.AssignLibraryItem(item, null);
        }
    }

    private void FactoryLoops_Checked(object sender, RoutedEventArgs routedEventArguments)
    {
        if (ViewModel is { IsLibraryShowingMyLoops: true } viewModel)
        {
            viewModel.IsLibraryShowingMyLoops = false;
        }
    }
}
