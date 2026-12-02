using System.Collections;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Zeitlineal: oben die Song-Abschnitte als farbige Blöcke, unten Taktnummern und Striche.
/// Ein Klick setzt die Abspielposition über <see cref="SeekCommand"/>; Ziehen legt eine Schleife fest, Ziehen an ihren Rändern ändert sie.
/// </summary>
public sealed class TimelineRuler : TimelineElementBase
{
    /// <summary>Song-Abschnitte (<see cref="SectionViewModel"/>).</summary>
    public static readonly DependencyProperty SectionsProperty = DependencyProperty.Register(
        nameof(Sections), typeof(IEnumerable), typeof(TimelineRuler),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnSectionsChanged));

    /// <summary>Befehl zum Springen; Parameter: Position in Schlägen.</summary>
    public static readonly DependencyProperty SeekCommandProperty = DependencyProperty.Register(
        nameof(SeekCommand), typeof(ICommand), typeof(TimelineRuler), new PropertyMetadata(null));

    /// <summary>Doppelklick auf einen Song-Abschnitt; Parameter: Position in Schlägen.</summary>
    public static readonly DependencyProperty SectionDoubleClickCommandProperty = DependencyProperty.Register(
        nameof(SectionDoubleClickCommand), typeof(ICommand), typeof(TimelineRuler), new PropertyMetadata(null));

    /// <summary>Schleife anzeigen.</summary>
    public static readonly DependencyProperty IsLoopEnabledProperty = DependencyProperty.Register(
        nameof(IsLoopEnabled), typeof(bool), typeof(TimelineRuler), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Beginn der Schleife in Schlägen.</summary>
    public static readonly DependencyProperty LoopStartBeatProperty = DependencyProperty.Register(
        nameof(LoopStartBeat), typeof(double), typeof(TimelineRuler), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Ende der Schleife in Schlägen.</summary>
    public static readonly DependencyProperty LoopEndBeatProperty = DependencyProperty.Register(
        nameof(LoopEndBeat), typeof(double), typeof(TimelineRuler), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Befehl für eine neue Schleife (Parameter: <see cref="LoopRange"/>), gezogen mit der Maus.</summary>
    public static readonly DependencyProperty LoopRangeCommandProperty = DependencyProperty.Register(
        nameof(LoopRangeCommand), typeof(ICommand), typeof(TimelineRuler), new PropertyMetadata(null));

    /// <summary>Raster in Schlägen für Schleifengrenzen.</summary>
    public static readonly DependencyProperty LoopSnapBeatsProperty = DependencyProperty.Register(
        nameof(LoopSnapBeats), typeof(double), typeof(TimelineRuler), new PropertyMetadata(1.0));

    /// <summary>Höhe des Abschnittsbands.</summary>
    public static readonly DependencyProperty SectionBandHeightProperty = DependencyProperty.Register(
        nameof(SectionBandHeight), typeof(double), typeof(TimelineRuler),
        new FrameworkPropertyMetadata(22.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Punch-Bereich sichtbar.</summary>
    public static readonly DependencyProperty IsPunchEnabledProperty = DependencyProperty.Register(
        nameof(IsPunchEnabled), typeof(bool), typeof(TimelineRuler), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Punch-In in Schlägen.</summary>
    public static readonly DependencyProperty PunchStartBeatProperty = DependencyProperty.Register(
        nameof(PunchStartBeat), typeof(double), typeof(TimelineRuler), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Punch-Out in Schlägen.</summary>
    public static readonly DependencyProperty PunchEndBeatProperty = DependencyProperty.Register(
        nameof(PunchEndBeat), typeof(double), typeof(TimelineRuler), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der Taktartangaben bei Taktartwechseln.</summary>
    public static readonly DependencyProperty SignatureBrushProperty = DependencyProperty.Register(
        nameof(SignatureBrush), typeof(Brush), typeof(TimelineRuler),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double SectionBandTop = 5.0;
    private const double SectionAccentWidth = 3.0;
    private const double EdgeGrabPixels = 6.0;
    private const double DragThresholdPixels = 4.0;

    private LoopDragMode _loopDragMode;
    private Point _mouseDownPoint;
    private double _mouseDownBeat;
    private double _previewLoopStart;
    private double _previewLoopEnd;
    private bool _isLoopPreviewVisible;

    private enum LoopDragMode
    {
        None,
        Pending,
        Create,
        MoveStart,
        MoveEnd,
    }

    static TimelineRuler()
    {
        CursorProperty.OverrideMetadata(typeof(TimelineRuler), new FrameworkPropertyMetadata(Cursors.Hand));
    }

    /// <summary>Song-Abschnitte.</summary>
    public IEnumerable? Sections
    {
        get => (IEnumerable?)GetValue(SectionsProperty);
        set => SetValue(SectionsProperty, value);
    }

    /// <summary>Befehl zum Springen.</summary>
    public ICommand? SeekCommand
    {
        get => (ICommand?)GetValue(SeekCommandProperty);
        set => SetValue(SeekCommandProperty, value);
    }

    /// <summary>Doppelklick auf einen Abschnitt (umbenennen).</summary>
    public ICommand? SectionDoubleClickCommand
    {
        get => (ICommand?)GetValue(SectionDoubleClickCommandProperty);
        set => SetValue(SectionDoubleClickCommandProperty, value);
    }

    /// <summary>Rechtsklick ins Lineal; Argument: Position in Schlägen (die Ansicht öffnet das Abschnittsmenü).</summary>
    public event EventHandler<double>? ContextMenuRequestedAtBeat;

    /// <inheritdoc />
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs mouseButtonEventArguments)
    {
        base.OnMouseRightButtonUp(mouseButtonEventArguments);
        if (ContextMenuRequestedAtBeat is not null)
        {
            ContextMenuRequestedAtBeat.Invoke(this, Math.Max(0.0, PixelToBeat(mouseButtonEventArguments.GetPosition(this).X)));
            mouseButtonEventArguments.Handled = true;
        }
    }

    /// <summary>Befehl für eine neue Schleife.</summary>
    public ICommand? LoopRangeCommand
    {
        get => (ICommand?)GetValue(LoopRangeCommandProperty);
        set => SetValue(LoopRangeCommandProperty, value);
    }

    /// <summary>Raster der Schleifengrenzen in Schlägen.</summary>
    public double LoopSnapBeats
    {
        get => (double)GetValue(LoopSnapBeatsProperty);
        set => SetValue(LoopSnapBeatsProperty, value);
    }

    /// <summary>Höhe des Abschnittsbands.</summary>
    public double SectionBandHeight
    {
        get => (double)GetValue(SectionBandHeightProperty);
        set => SetValue(SectionBandHeightProperty, value);
    }

    /// <summary>Punch-Bereich sichtbar.</summary>
    public bool IsPunchEnabled
    {
        get => (bool)GetValue(IsPunchEnabledProperty);
        set => SetValue(IsPunchEnabledProperty, value);
    }

    /// <summary>Punch-In in Schlägen.</summary>
    public double PunchStartBeat
    {
        get => (double)GetValue(PunchStartBeatProperty);
        set => SetValue(PunchStartBeatProperty, value);
    }

    /// <summary>Punch-Out in Schlägen.</summary>
    public double PunchEndBeat
    {
        get => (double)GetValue(PunchEndBeatProperty);
        set => SetValue(PunchEndBeatProperty, value);
    }

    /// <summary>Farbe der Taktartangaben.</summary>
    public Brush? SignatureBrush
    {
        get => (Brush?)GetValue(SignatureBrushProperty);
        set => SetValue(SignatureBrushProperty, value);
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs mouseButtonEventArguments)
    {
        base.OnMouseLeftButtonDown(mouseButtonEventArguments);
        Point clickPoint = mouseButtonEventArguments.GetPosition(this);
        bool isInSectionBand = clickPoint.Y >= SectionBandTop && clickPoint.Y <= SectionBandTop + SectionBandHeight;
        if (mouseButtonEventArguments.ClickCount == 2 && isInSectionBand && SectionDoubleClickCommand is ICommand renameCommand)
        {
            double clickBeat = PixelToBeat(clickPoint.X);
            if (renameCommand.CanExecute(clickBeat))
            {
                renameCommand.Execute(clickBeat);
            }

            mouseButtonEventArguments.Handled = true;
            return;
        }

        _mouseDownPoint = clickPoint;
        _mouseDownBeat = PixelToBeat(_mouseDownPoint.X);
        _loopDragMode = LoopDragMode.Pending;
        if (IsLoopEnabled && LoopEndBeat > LoopStartBeat && LoopRangeCommand is not null)
        {
            if (Math.Abs(_mouseDownPoint.X - BeatToPixel(LoopStartBeat)) <= EdgeGrabPixels)
            {
                _loopDragMode = LoopDragMode.MoveStart;
            }
            else if (Math.Abs(_mouseDownPoint.X - BeatToPixel(LoopEndBeat)) <= EdgeGrabPixels)
            {
                _loopDragMode = LoopDragMode.MoveEnd;
            }
        }

        _previewLoopStart = LoopStartBeat;
        _previewLoopEnd = LoopEndBeat;
        CaptureMouse();
        mouseButtonEventArguments.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs mouseEventArguments)
    {
        base.OnMouseMove(mouseEventArguments);
        Point position = mouseEventArguments.GetPosition(this);
        if (!IsMouseCaptured)
        {
            bool isOverEdge = LoopRangeCommand is not null && IsLoopEnabled && LoopEndBeat > LoopStartBeat
                && (Math.Abs(position.X - BeatToPixel(LoopStartBeat)) <= EdgeGrabPixels || Math.Abs(position.X - BeatToPixel(LoopEndBeat)) <= EdgeGrabPixels);
            Cursor = isOverEdge ? Cursors.SizeWE : Cursors.Hand;
            return;
        }

        if (_loopDragMode == LoopDragMode.Pending && LoopRangeCommand is not null && Math.Abs(position.X - _mouseDownPoint.X) >= DragThresholdPixels)
        {
            _loopDragMode = LoopDragMode.Create;
        }

        double beat = SnapLoopBeat(PixelToBeat(position.X));
        switch (_loopDragMode)
        {
            case LoopDragMode.Create:
                double anchor = SnapLoopBeat(_mouseDownBeat);
                _previewLoopStart = Math.Min(anchor, beat);
                _previewLoopEnd = Math.Max(anchor, beat);
                break;
            case LoopDragMode.MoveStart:
                _previewLoopStart = Math.Min(beat, LoopEndBeat - LoopSnapBeats);
                _previewLoopEnd = LoopEndBeat;
                break;
            case LoopDragMode.MoveEnd:
                _previewLoopStart = LoopStartBeat;
                _previewLoopEnd = Math.Max(beat, LoopStartBeat + LoopSnapBeats);
                break;
            default:
                return;
        }

        _isLoopPreviewVisible = true;
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs mouseButtonEventArguments)
    {
        base.OnMouseLeftButtonUp(mouseButtonEventArguments);
        if (!IsMouseCaptured)
        {
            return;
        }

        LoopDragMode finishedMode = _loopDragMode;
        bool wasPreviewVisible = _isLoopPreviewVisible;
        ReleaseMouseCapture();
        if (finishedMode == LoopDragMode.Pending || !wasPreviewVisible)
        {
            // Einfacher Klick: Abspielposition setzen (auf 1/16 gerastert).
            double snappedBeat = Math.Round(_mouseDownBeat / 0.25) * 0.25;
            if (SeekCommand?.CanExecute(snappedBeat) == true)
            {
                SeekCommand.Execute(snappedBeat);
            }
        }
        else if (_previewLoopEnd > _previewLoopStart)
        {
            LoopRange range = new(Math.Max(0.0, _previewLoopStart), _previewLoopEnd);
            if (LoopRangeCommand?.CanExecute(range) == true)
            {
                LoopRangeCommand.Execute(range);
            }
        }

        InvalidateVisual();
        mouseButtonEventArguments.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(MouseEventArgs mouseEventArguments)
    {
        base.OnLostMouseCapture(mouseEventArguments);
        _loopDragMode = LoopDragMode.None;
        if (_isLoopPreviewVisible)
        {
            _isLoopPreviewVisible = false;
            InvalidateVisual();
        }
    }

    private double SnapLoopBeat(double beat)
    {
        double snap = LoopSnapBeats > 0 ? LoopSnapBeats : 1.0;
        return Math.Max(0.0, Math.Round(beat / snap) * snap);
    }

    /// <summary>Schleife sichtbar.</summary>
    public bool IsLoopEnabled
    {
        get => (bool)GetValue(IsLoopEnabledProperty);
        set => SetValue(IsLoopEnabledProperty, value);
    }

    /// <summary>Beginn der Schleife.</summary>
    public double LoopStartBeat
    {
        get => (double)GetValue(LoopStartBeatProperty);
        set => SetValue(LoopStartBeatProperty, value);
    }

    /// <summary>Ende der Schleife.</summary>
    public double LoopEndBeat
    {
        get => (double)GetValue(LoopEndBeatProperty);
        set => SetValue(LoopEndBeatProperty, value);
    }

    // Schleife als farbiges Band; beim Ziehen die Vorschau.
    private void DrawLoopRegion(DrawingContext drawingContext, double rulerHeight)
    {
        bool isVisible = _isLoopPreviewVisible || (IsLoopEnabled && LoopEndBeat > LoopStartBeat);
        if (!isVisible)
        {
            return;
        }

        double startBeat = _isLoopPreviewVisible ? _previewLoopStart : LoopStartBeat;
        double endBeat = _isLoopPreviewVisible ? _previewLoopEnd : LoopEndBeat;
        Brush loopBrush = TryFindResource("Brush.Accent") as Brush ?? Brushes.DodgerBlue;
        double left = BeatToPixel(startBeat);
        double right = BeatToPixel(endBeat);
        drawingContext.DrawRectangle(WithOpacity(loopBrush, 0.18), null, new Rect(left, 0, Math.Max(0, right - left), rulerHeight));
        drawingContext.DrawRectangle(loopBrush, null, new Rect(left, rulerHeight - 4, Math.Max(0, right - left), 4));
        drawingContext.DrawRectangle(loopBrush, null, new Rect(left - 1, 0, 2, rulerHeight));
        drawingContext.DrawRectangle(loopBrush, null, new Rect(right - 1, 0, 2, rulerHeight));
    }

    // Punch-Bereich als rotes Band am unteren Rand, mit Marken an In und Out.
    private void DrawPunchRegion(DrawingContext drawingContext, double rulerHeight)
    {
        if (!IsPunchEnabled || PunchEndBeat <= PunchStartBeat)
        {
            return;
        }

        Brush punchBrush = TryFindResource("Brush.Record") as Brush ?? Brushes.Firebrick;
        double left = BeatToPixel(PunchStartBeat);
        double right = BeatToPixel(PunchEndBeat);
        drawingContext.DrawRectangle(WithOpacity(punchBrush, 0.14), null, new Rect(left, rulerHeight - 14, Math.Max(0, right - left), 14));
        drawingContext.DrawRectangle(punchBrush, null, new Rect(left, rulerHeight - 3, Math.Max(0, right - left), 3));
        drawingContext.DrawRectangle(punchBrush, null, new Rect(left - 1, rulerHeight - 14, 2, 14));
        drawingContext.DrawRectangle(punchBrush, null, new Rect(right - 1, rulerHeight - 14, 2, 14));
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        double rulerWidth = ActualWidth;
        double rulerHeight = ActualHeight;
        drawingContext.DrawRectangle(Background, null, new Rect(0, 0, rulerWidth, rulerHeight));
        drawingContext.PushClip(new RectangleGeometry(new Rect(0, 0, rulerWidth, rulerHeight)));

        DrawSections(drawingContext);
        DrawLoopRegion(drawingContext, rulerHeight);
        DrawPunchRegion(drawingContext, rulerHeight);
        DrawBarNumbers(drawingContext, rulerHeight);

        drawingContext.Pop();
    }

    private static void OnSectionsChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs changeArguments)
        => ((TimelineRuler)dependencyObject).ObserveItems(changeArguments.NewValue as IEnumerable);

    private void DrawSections(DrawingContext drawingContext)
    {
        if (Sections is null)
        {
            return;
        }

        foreach (SectionViewModel section in Sections.OfType<SectionViewModel>())
        {
            double sectionLeft = BeatToPixel(section.StartBeat);
            double sectionRight = BeatToPixel(section.StartBeat + section.LengthBeats);
            if (sectionRight < 0 || sectionLeft > ActualWidth)
            {
                continue;
            }

            Brush sectionBrush = TryFindResource(section.ColorResourceKey) as Brush ?? BarLineBrush;
            Rect sectionRectangle = new(sectionLeft + 1, SectionBandTop, Math.Max(0, sectionRight - sectionLeft - 2), SectionBandHeight);
            drawingContext.DrawRoundedRectangle(WithOpacity(sectionBrush, BlockFillOpacity + 0.07), null, sectionRectangle, BlockCornerRadius, BlockCornerRadius);
            drawingContext.DrawRectangle(sectionBrush, null, new Rect(sectionRectangle.Left, sectionRectangle.Top, SectionAccentWidth, sectionRectangle.Height));

            FormattedText sectionLabel = CreateLabel(section.DisplayName, TextBrush, LabelFontSize, FontWeights.SemiBold);
            sectionLabel.MaxTextWidth = Math.Max(1, sectionRectangle.Width - 12);
            sectionLabel.MaxLineCount = 1;
            sectionLabel.Trimming = TextTrimming.CharacterEllipsis;
            drawingContext.DrawText(sectionLabel, new Point(sectionRectangle.Left + 8, sectionRectangle.Top + ((sectionRectangle.Height - sectionLabel.Height) / 2)));
        }
    }

    private void DrawBarNumbers(DrawingContext drawingContext, double rulerHeight)
    {
        MeterMap meter = EffectiveMeter;
        (double firstVisibleBeat, double lastVisibleBeat) = VisibleBeatRange();
        int typicalBarBeats = Math.Max(1, (int)Math.Round(meter.BarLengthAt(Math.Max(0.0, firstVisibleBeat))));
        int barLabelInterval = TimelineMath.BarLabelInterval(PixelsPerBeat, typicalBarBeats);
        double tickTop = SectionBandTop + SectionBandHeight + 4;
        Pen tickPen = CreateFrozenPen(BarLineBrush, 1.0);
        int firstBarIndex = meter.BarAtBeat(Math.Max(0.0, firstVisibleBeat));
        bool hasSignatureChanges = !meter.IsConstant;
        double lastLabelRight = double.NegativeInfinity;

        for (int barIndex = Math.Max(0, firstBarIndex); ; barIndex++)
        {
            double barStartBeat = meter.BarStartBeat(barIndex);
            if (barStartBeat > lastVisibleBeat)
            {
                break;
            }

            MeterSegment segment = meter.SegmentAtBar(barIndex);
            bool isSignatureStart = hasSignatureChanges && segment.StartBar == barIndex;
            if (barIndex % barLabelInterval != 0 && !isSignatureStart)
            {
                continue;
            }

            double barX = Math.Round(BeatToPixel(barStartBeat)) + 0.5;
            if (barX < lastLabelRight && !isSignatureStart)
            {
                continue;
            }

            drawingContext.DrawLine(tickPen, new Point(barX, tickTop), new Point(barX, rulerHeight));
            FormattedText barLabel = CreateLabel((barIndex + 1).ToString(CultureInfo.InvariantCulture), TextBrush, LabelFontSize, FontWeights.Normal);
            drawingContext.DrawText(barLabel, new Point(barX + 4, tickTop));
            lastLabelRight = barX + 4 + barLabel.Width + 6;
            if (isSignatureStart)
            {
                // Taktartwechsel: Taktart neben der Taktnummer, hervorgehoben.
                string signatureText = string.Create(CultureInfo.InvariantCulture, $"{segment.Numerator}/{segment.Denominator}");
                FormattedText signatureLabel = CreateLabel(signatureText, SignatureBrush ?? TextBrush, LabelFontSize, FontWeights.SemiBold);
                drawingContext.DrawText(signatureLabel, new Point(lastLabelRight - 2, tickTop));
                lastLabelRight += signatureLabel.Width + 6;
            }
        }
    }
}
