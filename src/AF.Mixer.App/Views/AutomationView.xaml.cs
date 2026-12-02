using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App.Views;

/// <summary>Automation-Ansicht. Code-Behind nur für das Mausrad: Strg = Zoom, Umschalt = horizontal blättern.</summary>
public partial class AutomationView : UserControl
{
    /// <summary>Nur die gewählte Spur zeigen (Reiter „Automation“ in den Details der Spur).</summary>
    public static readonly DependencyProperty ShowsSelectedTrackOnlyProperty = DependencyProperty.Register(
        nameof(ShowsSelectedTrackOnly), typeof(bool), typeof(AutomationView), new PropertyMetadata(false));

    private const double WheelScrollViewportFraction = 0.15;

    /// <summary>Erzeugt die Ansicht.</summary>
    public AutomationView()
    {
        InitializeComponent();
    }

    /// <summary>Nur die gewählte Spur zeigen.</summary>
    public bool ShowsSelectedTrackOnly
    {
        get => (bool)GetValue(ShowsSelectedTrackOnlyProperty);
        set => SetValue(ShowsSelectedTrackOnlyProperty, value);
    }

    private void Root_PreviewMouseWheel(object sender, MouseWheelEventArgs wheelEventArguments)
    {
        if (DataContext is not MainViewModel main)
        {
            return;
        }

        ArrangementViewModel arrangement = main.Arrangement;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            (wheelEventArguments.Delta > 0 ? arrangement.ZoomInCommand : arrangement.ZoomOutCommand).Execute(null);
            wheelEventArguments.Handled = true;
        }
        else if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            double step = arrangement.VisibleBeats * WheelScrollViewportFraction * (wheelEventArguments.Delta > 0 ? -1 : 1);
            arrangement.HorizontalOffsetBeats = Math.Clamp(arrangement.HorizontalOffsetBeats + step, 0.0, arrangement.ScrollMaximumBeats);
            wheelEventArguments.Handled = true;
        }
    }
}
