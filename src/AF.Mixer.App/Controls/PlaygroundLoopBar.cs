using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using AF.Mixer.ViewModels.Playground;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Inhalt einer Takt-Kachel der Loop-Aufnahme: Schlaglinien, die Noten als kleine Balken (Höhe = Lage auf der
/// Spielfläche; frisch gespielte hell, ältere gedeckt) und der Abspielkopf im laufenden Takt.
/// </summary>
public sealed class PlaygroundLoopBar : FrameworkElement
{
    /// <summary>Der Takt.</summary>
    public static readonly DependencyProperty BarProperty = DependencyProperty.Register(
        nameof(Bar), typeof(PlaygroundLoopBarViewModel), typeof(PlaygroundLoopBar),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, onBarChanged));

    /// <summary>Farbe der Noten (Farbe des Klangkörpers).</summary>
    public static readonly DependencyProperty NoteBrushProperty = DependencyProperty.Register(
        nameof(NoteBrush), typeof(Brush), typeof(PlaygroundLoopBar), new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe des Abspielkopfs und des Lichts auf frischen Noten.</summary>
    public static readonly DependencyProperty PlayheadBrushProperty = DependencyProperty.Register(
        nameof(PlayheadBrush), typeof(Brush), typeof(PlaygroundLoopBar), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der Markierung „wird gerade ersetzt“ (Mikrofon-Aufnahme).</summary>
    public static readonly DependencyProperty RecordBrushProperty = DependencyProperty.Register(
        nameof(RecordBrush), typeof(Brush), typeof(PlaygroundLoopBar), new FrameworkPropertyMetadata(Brushes.Red, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der Schlaglinien.</summary>
    public static readonly DependencyProperty GridBrushProperty = DependencyProperty.Register(
        nameof(GridBrush), typeof(Brush), typeof(PlaygroundLoopBar), new FrameworkPropertyMetadata(Brushes.DimGray, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double BeatsPerBar = 4.0;
    private const double NoteHeight = 5.0;
    private const double FreshHighlightOpacity = 0.45;
    private const double OldNoteOpacity = 0.6;

    // Deckkraft der alten Aufnahme unter der laufenden (wird am Taktende ersetzt).
    private const double ReplacedAudioOpacity = 0.22;

    /// <summary>Der Takt.</summary>
    public PlaygroundLoopBarViewModel? Bar
    {
        get => (PlaygroundLoopBarViewModel?)GetValue(BarProperty);
        set => SetValue(BarProperty, value);
    }

    /// <summary>Farbe der Noten.</summary>
    public Brush NoteBrush
    {
        get => (Brush)GetValue(NoteBrushProperty);
        set => SetValue(NoteBrushProperty, value);
    }

    /// <summary>Farbe des Abspielkopfs.</summary>
    public Brush PlayheadBrush
    {
        get => (Brush)GetValue(PlayheadBrushProperty);
        set => SetValue(PlayheadBrushProperty, value);
    }

    /// <summary>Farbe der Markierung „wird gerade ersetzt“.</summary>
    public Brush RecordBrush
    {
        get => (Brush)GetValue(RecordBrushProperty);
        set => SetValue(RecordBrushProperty, value);
    }

    /// <summary>Farbe der Schlaglinien.</summary>
    public Brush GridBrush
    {
        get => (Brush)GetValue(GridBrushProperty);
        set => SetValue(GridBrushProperty, value);
    }

    /// <summary>Zeichnet Schlaglinien, Noten und Abspielkopf.</summary>
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double width = ActualWidth;
        double height = ActualHeight;
        if (width <= 1 || height <= NoteHeight)
        {
            return;
        }

        Pen gridPen = new(GridBrush, 1.0);
        gridPen.Freeze();
        for (int beatIndex = 1; beatIndex < BeatsPerBar; beatIndex++)
        {
            double x = Math.Round(width * beatIndex / BeatsPerBar) + 0.5;
            drawingContext.DrawLine(gridPen, new Point(x, 0), new Point(x, height));
        }

        if (Bar is not { } bar)
        {
            return;
        }

        if (bar.IsRecordingNow)
        {
            // Wird gerade aufgenommen: alte Aufnahme blass darunter, die neue wächst live in Aufnahmefarbe.
            if (bar.Peaks.Count >= 4)
            {
                drawWaveform(drawingContext, bar.Peaks, bar.Peaks.Count / 2, bar.Peaks.Count / 2, NoteBrush, ReplacedAudioOpacity, width, height);
            }

            if (bar.LiveCount >= 2)
            {
                drawWaveform(drawingContext, bar.LivePeaks, bar.LiveCount, bar.LivePeaks.Length / 2, RecordBrush, 1.0, width, height);
            }
        }
        else if (bar.Peaks.Count >= 4)
        {
            drawWaveform(drawingContext, bar.Peaks, bar.Peaks.Count / 2, bar.Peaks.Count / 2, NoteBrush, bar.IsFreshAudio ? 1.0 : OldNoteOpacity, width, height);
        }

        double usableHeight = height - NoteHeight;
        foreach (PlaygroundLoopNoteMark note in bar.Notes)
        {
            double left = note.Start * width;
            double noteWidth = Math.Max(3.0, Math.Min(note.Length * width, width - left) - 1.0);
            double top = (1.0 - note.Height) * usableHeight;
            Rect rectangle = new(left, top, noteWidth, NoteHeight);
            drawingContext.PushOpacity(note.IsFresh ? 1.0 : OldNoteOpacity);
            drawingContext.DrawRoundedRectangle(NoteBrush, null, rectangle, 2.0, 2.0);
            drawingContext.Pop();
            if (note.IsFresh)
            {
                // Frisch gespielt: helles Licht auf der Note.
                drawingContext.PushOpacity(FreshHighlightOpacity);
                drawingContext.DrawRoundedRectangle(PlayheadBrush, null, rectangle, 2.0, 2.0);
                drawingContext.Pop();
            }
        }

        if (bar.IsRecordingPlayed)
        {
            // Dieser Durchlauf ersetzt den Takt: rote Linie unten.
            drawingContext.DrawRectangle(RecordBrush, null, new Rect(0, height - 3.0, width, 3.0));
        }

        if (bar.IsCurrent)
        {
            double x = Math.Clamp(bar.Playhead, 0.0, 1.0) * width;
            drawingContext.DrawRectangle(PlayheadBrush, null, new Rect(x - 1.0, 0, 2.0, height));
        }
    }

    // Wellenform: Min/Max je Spalte um die Mittellinie; die ersten „count“ von „totalColumns“ Spalten (live: bis zum Abspielkopf).
    private static void drawWaveform(DrawingContext drawingContext, IReadOnlyList<float> peaks, int count, int totalColumns, Brush brush, double opacity,
        double width, double height)
    {
        double middle = height / 2.0;
        double half = (height / 2.0) - 1.0;
        double step = width / Math.Max(1.0, totalColumns - 1.0);
        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(new Point(0, middle - (peaks[1] * half)), true, true);
            for (int peakIndex = 1; peakIndex < count; peakIndex++)
            {
                context.LineTo(new Point(step * peakIndex, middle - (peaks[(peakIndex * 2) + 1] * half)), true, false);
            }

            for (int peakIndex = count - 1; peakIndex >= 0; peakIndex--)
            {
                context.LineTo(new Point(step * peakIndex, middle - (peaks[peakIndex * 2] * half)), true, false);
            }
        }

        geometry.Freeze();
        drawingContext.PushOpacity(opacity);
        drawingContext.DrawGeometry(brush, null, geometry);
        drawingContext.Pop();
    }

    private static void onBarChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs eventArguments)
    {
        PlaygroundLoopBar view = (PlaygroundLoopBar)dependencyObject;
        if (eventArguments.OldValue is PlaygroundLoopBarViewModel oldBar)
        {
            oldBar.PropertyChanged -= view.bar_PropertyChanged;
        }

        if (eventArguments.NewValue is PlaygroundLoopBarViewModel newBar)
        {
            newBar.PropertyChanged += view.bar_PropertyChanged;
        }
    }

    // Abspielkopf nur im laufenden Takt neu zeichnen; Noten und Zustand immer.
    private void bar_PropertyChanged(object? sender, PropertyChangedEventArgs eventArguments)
    {
        if (eventArguments.PropertyName == nameof(PlaygroundLoopBarViewModel.Playhead) && Bar?.IsCurrent != true)
        {
            return;
        }

        InvalidateVisual();
    }
}
