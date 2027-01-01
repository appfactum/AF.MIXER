using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App.Views;

/// <summary>
/// Piano-Roll-Editor. Mausrad: senkrecht blättern; Umschalt = waagerecht; Strg = waagerecht zoomen; Alt = Zeilenhöhe.
/// </summary>
public partial class PianoRollView : WpfUserControl
{
    private const double MouseWheelNotchDelta = 120.0;
    private const double RowsPerWheelNotch = 3.0;
    private const double ZoomFactorPerWheelNotch = 1.15;
    private const double ScrollFractionPerWheelNotch = 0.1;

    private const double LowViewHeight = 430.0;
    private const double ChordLaneHeight = 36.0;
    private const double VelocityLaneHeight = 84.0;
    private const double LowVelocityLaneHeight = 46.0;

    private PianoRollViewModel? _observedEditor;

    /// <summary>Erzeugt die Ansicht.</summary>
    public PianoRollView()
    {
        InitializeComponent();
        this.AddDataContextChangedHandler(OnDataContextChanged);
    }

    private PianoRollViewModel? Editor => DataContext as PianoRollViewModel;

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs changeArguments)
    {
        if (_observedEditor is not null)
        {
            _observedEditor.PropertyChanged -= OnEditorPropertyChanged;
        }

        _observedEditor = changeArguments.NewValue as PianoRollViewModel;
        if (_observedEditor is not null)
        {
            _observedEditor.PropertyChanged += OnEditorPropertyChanged;
        }

        arrangeLanes();
    }

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs changeArguments)
    {
        if (changeArguments.PropertyName is nameof(PianoRollViewModel.IsVelocityLaneVisible) or nameof(PianoRollViewModel.AreOverviewLanesVisible))
        {
            arrangeLanes();
        }

        // Ein anderer Clip kann eine andere Tonart haben: Klaviatur und Zeilen neu zeichnen.
        if (changeArguments.PropertyName is nameof(PianoRollViewModel.Clip) or nameof(PianoRollViewModel.HasClip))
        {
            PianoKeys.InvalidateVisual();
            NoteGrid.InvalidateVisual();
            if (_observedEditor is { HasClip: true })
            {
                Dispatcher.InvokeAsync(() => NoteGrid.Focus());
            }
        }
    }

    private void View_SizeChanged(object sender, SizeChangedEventArgs sizeChangedEventArguments)
    {
        if (sizeChangedEventArguments.HeightChanged)
        {
            arrangeLanes();
        }
    }

    // Im niedrigen Dock gehört der Platz den Noten: Song-Übersicht und Akkordspur entfallen, der Anschlag-Streifen wird flacher.
    private void arrangeLanes()
    {
        if (Editor is not { } editor)
        {
            return;
        }

        bool isLow = ActualHeight < LowViewHeight;
        bool areOverviewLanesShown = editor.AreOverviewLanesVisible && !isLow;
        Visibility overviewVisibility = areOverviewLanesShown ? Visibility.Visible : Visibility.Collapsed;
        OverviewHeader.Visibility = overviewVisibility;
        OverviewLane.Visibility = overviewVisibility;
        this.Named<Avalonia.Controls.RowDefinition>("ChordRow").Height = new GridLength(areOverviewLanesShown ? ChordLaneHeight : 0.0);
        this.Named<Avalonia.Controls.RowDefinition>("VelocityRow").Height = new GridLength(!editor.IsVelocityLaneVisible ? 0.0 : isLow ? LowVelocityLaneHeight : VelocityLaneHeight);
    }

    // Piano-Rolle und Drum-Editor gibt es im Dock und in der Vollansicht mit demselben Editor: nur die sichtbare
    // Ansicht meldet ihren Ausschnitt, sonst überschreibt eine versteckte die Breite (und es lässt sich nicht blättern).
    private void NoteGrid_SizeChanged(object sender, SizeChangedEventArgs sizeChangedEventArguments)
    {
        if (sender is FrameworkElement { IsVisibleInTree: true } grid && grid.ActualWidth > 0)
        {
            ReportViewport(grid);
        }
    }

    private void NoteGrid_IsVisibleChanged(object sender, VisibilityChangedEventArgs visibilityEventArguments)
    {
        if (sender is FrameworkElement { IsVisibleInTree: true } grid && grid.ActualWidth > 0)
        {
            ReportViewport(grid);
        }
    }

    private void ReportViewport(FrameworkElement grid)
    {
        if (Editor is { } editor)
        {
            editor.ViewportWidthPixels = grid.ActualWidth;
            editor.ViewportHeightPixels = grid.ActualHeight;
        }
    }

    private void EditorGrid_PreviewMouseWheel(object sender, MouseWheelEventArgs mouseWheelEventArguments)
    {
        if (Editor is not { } editor)
        {
            return;
        }

        double wheelNotches = mouseWheelEventArguments.Delta / MouseWheelNotchDelta;
        Point mousePosition = mouseWheelEventArguments.GetPosition(NoteGrid);
        ModifierKeys modifierKeys = Keyboard.Modifiers;
        if ((modifierKeys & ModifierKeys.Control) != 0)
        {
            editor.ZoomHorizontallyAround(mousePosition.X, Math.Pow(ZoomFactorPerWheelNotch, wheelNotches));
        }
        else if ((modifierKeys & ModifierKeys.Alt) != 0)
        {
            editor.ZoomVerticallyAround(mousePosition.Y, Math.Pow(ZoomFactorPerWheelNotch, wheelNotches));
        }
        else if ((modifierKeys & ModifierKeys.Shift) != 0)
        {
            editor.ScrollByViewportFraction(-wheelNotches * ScrollFractionPerWheelNotch);
        }
        else
        {
            editor.ScrollRows(-wheelNotches * RowsPerWheelNotch);
        }

        mouseWheelEventArguments.Handled = true;
    }
}
