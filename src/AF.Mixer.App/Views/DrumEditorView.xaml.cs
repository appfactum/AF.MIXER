using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using AF.Mixer.ViewModels.Drums;

namespace AF.Mixer.App.Views;

/// <summary>
/// Drum-Editor. Mausrad: senkrecht durch die Sounds; Umschalt (oder ohne weitere Zeilen) = waagerecht durch den Clip;
/// Strg = waagerecht zoomen.
/// </summary>
public partial class DrumEditorView : UserControl
{
    private const double MouseWheelNotchDelta = 120.0;
    private const double ZoomFactorPerWheelNotch = 1.15;
    private const double ScrollFractionPerWheelNotch = 0.1;

    private DrumEditorViewModel? _observedEditor;

    /// <summary>Erzeugt die Ansicht.</summary>
    public DrumEditorView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        IsVisibleChanged += (_, _) => FocusGridWhenShown();
    }

    private DrumEditorViewModel? Editor => DataContext as DrumEditorViewModel;

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs changeArguments)
    {
        if (_observedEditor is not null)
        {
            _observedEditor.PropertyChanged -= OnEditorPropertyChanged;
        }

        _observedEditor = changeArguments.NewValue as DrumEditorViewModel;
        if (_observedEditor is not null)
        {
            _observedEditor.PropertyChanged += OnEditorPropertyChanged;
        }
    }

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs changeArguments)
    {
        if (changeArguments.PropertyName == nameof(DrumEditorViewModel.IsActive))
        {
            FocusGridWhenShown();
        }
    }

    // Damit Pfeiltasten, Leertaste und 1 – 4 sofort im Raster wirken.
    private void FocusGridWhenShown()
    {
        if (IsVisible && _observedEditor is { IsActive: true })
        {
            Dispatcher.InvokeAsync(() => StepGrid.Focus());
        }
    }

    // Nur die sichtbare Ansicht meldet ihre Breite (der Editor wird mit Piano-Rolle und Vollansicht geteilt).
    private void StepGrid_SizeChanged(object sender, SizeChangedEventArgs sizeChangedEventArguments)
    {
        if (Editor is { } editor && sizeChangedEventArguments.WidthChanged && StepGrid.IsVisible && sizeChangedEventArguments.NewSize.Width > 0)
        {
            editor.Editor.ViewportWidthPixels = sizeChangedEventArguments.NewSize.Width;
        }
    }

    private void StepGrid_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs visibilityEventArguments)
    {
        if (Editor is { } editor && StepGrid.IsVisible && StepGrid.ActualWidth > 0)
        {
            editor.Editor.ViewportWidthPixels = StepGrid.ActualWidth;
        }
    }

    private void SwingSlider_DragStarted(object sender, DragStartedEventArgs dragStartedEventArguments) => Editor?.BeginSwingGesture();

    private void SwingSlider_DragCompleted(object sender, DragCompletedEventArgs dragCompletedEventArguments) => Editor?.CompleteSwingGesture();

    private void Editor_PreviewMouseWheel(object sender, MouseWheelEventArgs mouseWheelEventArguments)
    {
        if (Editor is not { } editor || GrooveHelper.IsMouseOver)
        {
            return;
        }

        double wheelNotches = mouseWheelEventArguments.Delta / MouseWheelNotchDelta;
        ModifierKeys modifierKeys = Keyboard.Modifiers;
        bool canScrollRows = RowsScroller.ScrollableHeight > 0.5;
        if ((modifierKeys & ModifierKeys.Control) != 0)
        {
            editor.Editor.ZoomHorizontallyAround(mouseWheelEventArguments.GetPosition(StepGrid).X, Math.Pow(ZoomFactorPerWheelNotch, wheelNotches));
        }
        else if ((modifierKeys & ModifierKeys.Shift) != 0 || !canScrollRows)
        {
            editor.Editor.ScrollByViewportFraction(-wheelNotches * ScrollFractionPerWheelNotch);
        }
        else
        {
            RowsScroller.ScrollToVerticalOffset(RowsScroller.VerticalOffset - (wheelNotches * DrumEditorViewModel.RowHeight));
        }

        mouseWheelEventArguments.Handled = true;
    }
}
