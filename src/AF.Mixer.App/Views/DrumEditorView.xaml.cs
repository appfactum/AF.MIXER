using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using AF.Mixer.ViewModels.Drums;

namespace AF.Mixer.App.Views;

/// <summary>
/// Drum-Editor. Mausrad: senkrecht durch die Sounds; Umschalt (oder ohne weitere Zeilen) = waagerecht durch den Clip;
/// Strg = waagerecht zoomen. Zeilenköpfe: Rechtsklick öffnet die Spur-Befehle, Strg+Klick wählt alle Schläge des Sounds,
/// Ziehen auf eine andere Zeile verschiebt seine Schläge dorthin (mit Strg: kopiert).
/// </summary>
public partial class DrumEditorView : UserControl
{
    private const double MouseWheelNotchDelta = 120.0;
    private const double ZoomFactorPerWheelNotch = 1.15;
    private const double ScrollFractionPerWheelNotch = 0.1;

    private const string RowDragFormat = "AF.Mixer.DrumRow";

    private DrumEditorViewModel? _observedEditor;
    private (DrumRowViewModel Row, Point Start)? _rowDragCandidate;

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
            _observedEditor.CardRequested -= OnCardRequested;
        }

        _observedEditor = changeArguments.NewValue as DrumEditorViewModel;
        if (_observedEditor is not null)
        {
            _observedEditor.PropertyChanged += OnEditorPropertyChanged;
            _observedEditor.CardRequested += OnCardRequested;
        }
    }

    // Unter der Zeile, damit ihre Schläge beim Einstellen sichtbar bleiben; erst öffnen, wenn das Menü zu ist.
    private void OnCardRequested(object? sender, DrumCardRequestedEventArgs cardEventArguments)
    {
        if (IsVisible)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () => EditorCardView.ShowAt(
                StepGrid, cardEventArguments.Card, new Point(8.0, ((cardEventArguments.RowIndex + 1) * DrumEditorViewModel.RowHeight) + 6.0)));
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

    // ===== Zeilenköpfe =====

    private void RowHeader_ContextMenuOpening(object sender, ContextMenuEventArgs contextMenuEventArguments)
    {
        if (Editor is not { } editor || sender is not FrameworkElement { DataContext: DrumRowViewModel row, ContextMenu: { } contextMenu })
        {
            contextMenuEventArguments.Handled = true;
            return;
        }

        // Jedes Mal neu: Zielliste und Zustände (z. B. „Leeren“ nur mit Schlägen) folgen dem aktuellen Clip.
        contextMenu.ItemsSource = editor.BuildRowMenu(row);
        row.SelectCommand.Execute(null);
    }

    private void RowHeader_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs mouseButtonEventArguments)
    {
        _rowDragCandidate = null;
        if (Editor is not { } editor || sender is not FrameworkElement { DataContext: DrumRowViewModel row } header)
        {
            return;
        }

        // Klicks auf Länge, Anhören, Stumm und Solo bleiben, was sie sind.
        if (mouseButtonEventArguments.OriginalSource is DependencyObject source && isInsideToggleOrAudition(source, header))
        {
            return;
        }

        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
        {
            editor.SelectRowHits(row, addToSelection: (Keyboard.Modifiers & ModifierKeys.Shift) != 0);
            StepGrid.Focus();
            mouseButtonEventArguments.Handled = true;
            return;
        }

        _rowDragCandidate = (row, mouseButtonEventArguments.GetPosition(this));
    }

    private void RowHeader_PreviewMouseMove(object sender, MouseEventArgs mouseEventArguments)
    {
        if (_rowDragCandidate is not (DrumRowViewModel row, Point start) || mouseEventArguments.LeftButton != MouseButtonState.Pressed)
        {
            _rowDragCandidate = null;
            return;
        }

        Vector moved = mouseEventArguments.GetPosition(this) - start;
        if (Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance && Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance)
        {
            return;
        }

        _rowDragCandidate = null;
        if (row.HitCount == 0 || sender is not DependencyObject dragSource)
        {
            return;
        }

        DataObject dragData = new(RowDragFormat, row.NoteNumber);
        DragDrop.DoDragDrop(dragSource, dragData, DragDropEffects.Move | DragDropEffects.Copy);
    }

    private void RowHeader_DragOver(object sender, DragEventArgs dragEventArguments)
    {
        bool isOtherRow = dragEventArguments.Data.GetDataPresent(RowDragFormat)
            && sender is FrameworkElement { DataContext: DrumRowViewModel target }
            && dragEventArguments.Data.GetData(RowDragFormat) is int sourceNoteNumber
            && sourceNoteNumber != target.NoteNumber;
        dragEventArguments.Effects = !isOtherRow ? DragDropEffects.None
            : (dragEventArguments.KeyStates & DragDropKeyStates.ControlKey) != 0 ? DragDropEffects.Copy : DragDropEffects.Move;
        dragEventArguments.Handled = true;
    }

    private void RowHeader_Drop(object sender, DragEventArgs dragEventArguments)
    {
        if (Editor is not { } editor
            || sender is not FrameworkElement { DataContext: DrumRowViewModel target }
            || dragEventArguments.Data.GetData(RowDragFormat) is not int sourceNoteNumber
            || editor.Rows.FirstOrDefault(row => row.NoteNumber == sourceNoteNumber) is not { } source)
        {
            return;
        }

        bool copy = (dragEventArguments.KeyStates & DragDropKeyStates.ControlKey) != 0;
        editor.MoveRowHits(source, target.NoteNumber, copy);
        dragEventArguments.Handled = true;
    }

    private static bool isInsideToggleOrAudition(DependencyObject element, DependencyObject header)
    {
        for (DependencyObject? current = element; current is not null && !ReferenceEquals(current, header); current = current is System.Windows.Media.Visual ? System.Windows.Media.VisualTreeHelper.GetParent(current) : LogicalTreeHelper.GetParent(current))
        {
            if (current is ToggleButton || (current is Button { ContextMenu: not null }) || (current is Button button && button.Command is not null && ReferenceEquals(button.Command, (button.DataContext as DrumRowViewModel)?.AuditionCommand)))
            {
                return true;
            }
        }

        return false;
    }
}
