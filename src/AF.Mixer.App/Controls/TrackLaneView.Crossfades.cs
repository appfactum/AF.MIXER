using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App.Controls;

// Überblendungen überlappender Audio-Clips: Anzeige (beide Verläufe über der Überlappung) und Bedienung direkt im Clip –
// zwei Griffe für Anfang und Ende der Blende, dazwischen ein Knopf für den Verlauf.
public sealed partial class TrackLaneView
{
    private const double CrossfadeHandleRadius = 4.5;
    private const double CrossfadeBadgeRadius = 7.5;
    private const double CrossfadeHandleInset = 7.0;
    private const double CrossfadeHitPixels = 7.0;
    private const double CrossfadeBadgeMinimumWidth = 46.0;

    private static readonly Brush CrossfadeScrimBrush = CreateFrozenBrush(Color.FromArgb(0x5C, 0x00, 0x00, 0x00));
    private static readonly Brush CrossfadeOutBrush = CreateFrozenBrush(Color.FromArgb(0xF0, 0xFF, 0xFF, 0xFF));
    private static readonly Brush CrossfadeOutFillBrush = CreateFrozenBrush(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF));
    private static readonly Brush CrossfadeHandleEdgeBrush = CreateFrozenBrush(Color.FromArgb(0xE6, 0x0B, 0x0C, 0x0F));
    private static readonly Brush CrossfadeBadgeBrush = CreateFrozenBrush(Color.FromArgb(0xF2, 0x14, 0x15, 0x19));

    private enum CrossfadePart
    {
        None,
        Start,
        End,
        Curve,
    }

    private readonly record struct CrossfadeLayout(double OverlapLeft, double OverlapRight, double FadeLeft, double FadeRight, double Top, double Bottom)
    {
        public double HandleY => Top + CrossfadeHandleInset;

        public double Center => (FadeLeft + FadeRight) / 2;

        public bool HasBadge => FadeRight - FadeLeft >= CrossfadeBadgeMinimumWidth;
    }

    private MidiClipDefinition? _crossfadeDragLater;
    private MidiClipDefinition? _crossfadeDragEarlier;
    private CrossfadePart _crossfadeDragPart;
    private CrossfadePart _hoveredCrossfadePart;
    private MidiClipDefinition? _hoveredCrossfadeLater;

    private bool IsCrossfadeDragActive => _crossfadeDragPart != CrossfadePart.None;

    private CrossfadeLayout? LayoutOf(ClipCrossfade crossfade, double laneHeight)
    {
        double top = ClipVerticalInset + 0.5 + ClipHeaderHeight;
        double bottom = laneHeight - ClipVerticalInset - 1.5;
        if (bottom - top < 14)
        {
            return null;
        }

        return new CrossfadeLayout(
            BeatToPixel(crossfade.OverlapStartBeat), BeatToPixel(crossfade.OverlapEndBeat),
            BeatToPixel(crossfade.FadeStartBeat), BeatToPixel(crossfade.FadeEndBeat), top, bottom);
    }

    private void DrawCrossfades(DrawingContext drawingContext, double laneWidth, double laneHeight)
    {
        if (Track is not { } track)
        {
            return;
        }

        Brush accent = TryFindResource("Brush.Accent") as Brush ?? SelectedClipBorderBrush;
        foreach (ClipCrossfade crossfade in track.FindCrossfades())
        {
            if (LayoutOf(crossfade, laneHeight) is not { } layout || layout.OverlapRight < 0 || layout.OverlapLeft > laneWidth)
            {
                continue;
            }

            DrawCrossfade(drawingContext, crossfade, layout, accent);
        }
    }

    // Abgedunkelte Überlappung, darüber beide Verläufe: weiß der ausblendende (frühere) Clip, in Akzentfarbe der
    // einblendende (spätere). Außerhalb der Blende laufen die Linien oben (spielt) bzw. unten (still) weiter.
    private void DrawCrossfade(DrawingContext drawingContext, ClipCrossfade crossfade, CrossfadeLayout layout, Brush accent)
    {
        Rect overlap = new(layout.OverlapLeft, layout.Top, Math.Max(1, layout.OverlapRight - layout.OverlapLeft), layout.Bottom - layout.Top);
        drawingContext.PushClip(new RectangleGeometry(overlap));
        drawingContext.DrawRectangle(CrossfadeScrimBrush, null, overlap);

        // Die Kurven lassen oben Platz für die Griffe: „voll“ liegt auf der Höhe der Griffe.
        double full = layout.HandleY;
        double height = layout.Bottom - full;
        double width = Math.Max(0.5, layout.FadeRight - layout.FadeLeft);
        int steps = (int)Math.Clamp(width / 3.0, 6, 64);
        StreamGeometry outLine = new();
        StreamGeometry inLine = new();
        StreamGeometry outArea = new();
        StreamGeometry inArea = new();
        using (StreamGeometryContext outContext = outLine.Open())
        using (StreamGeometryContext inContext = inLine.Open())
        using (StreamGeometryContext outAreaContext = outArea.Open())
        using (StreamGeometryContext inAreaContext = inArea.Open())
        {
            outContext.BeginFigure(new Point(layout.OverlapLeft, full), false, false);
            inContext.BeginFigure(new Point(layout.OverlapLeft, layout.Bottom), false, false);
            outAreaContext.BeginFigure(new Point(layout.OverlapLeft, layout.Bottom), true, true);
            outAreaContext.LineTo(new Point(layout.OverlapLeft, full), false, false);
            inAreaContext.BeginFigure(new Point(layout.FadeLeft, layout.Bottom), true, true);
            for (int step = 0; step <= steps; step++)
            {
                double position = (double)step / steps;
                double x = layout.FadeLeft + (position * width);
                Point outPoint = new(x, layout.Bottom - (ClipCrossfades.Gain(1.0 - position, crossfade.Curve) * height));
                Point inPoint = new(x, layout.Bottom - (ClipCrossfades.Gain(position, crossfade.Curve) * height));
                outContext.LineTo(outPoint, true, true);
                inContext.LineTo(inPoint, true, true);
                outAreaContext.LineTo(outPoint, false, false);
                inAreaContext.LineTo(inPoint, false, false);
            }

            outContext.LineTo(new Point(layout.OverlapRight, layout.Bottom), true, true);
            inContext.LineTo(new Point(layout.OverlapRight, full), true, true);
            outAreaContext.LineTo(new Point(layout.FadeRight, layout.Bottom), false, false);
            inAreaContext.LineTo(new Point(layout.OverlapRight, full), false, false);
            inAreaContext.LineTo(new Point(layout.OverlapRight, layout.Bottom), false, false);
        }

        outLine.Freeze();
        inLine.Freeze();
        outArea.Freeze();
        inArea.Freeze();
        drawingContext.DrawGeometry(CrossfadeOutFillBrush, null, outArea);
        drawingContext.DrawGeometry(WithOpacity(accent, 0.28), null, inArea);
        drawingContext.DrawGeometry(null, CreateFrozenPen(CrossfadeOutBrush, 1.5), outLine);
        drawingContext.DrawGeometry(null, CreateFrozenPen(accent, 1.5), inLine);
        drawingContext.Pop();

        // Grenzen der Blende als feine senkrechte Linien, wenn sie nicht die ganze Überlappung nutzt.
        Pen guidePen = CreateFrozenPen(WithOpacity(CrossfadeOutBrush, 0.35), 1.0);
        if (layout.FadeLeft - layout.OverlapLeft > 1.5)
        {
            drawingContext.DrawLine(guidePen, new Point(layout.FadeLeft, layout.Top), new Point(layout.FadeLeft, layout.Bottom));
        }

        if (layout.OverlapRight - layout.FadeRight > 1.5)
        {
            drawingContext.DrawLine(guidePen, new Point(layout.FadeRight, layout.Top), new Point(layout.FadeRight, layout.Bottom));
        }

        bool isActive = ReferenceEquals(crossfade.Later, _hoveredCrossfadeLater) || ReferenceEquals(crossfade.Later, _crossfadeDragLater);
        CrossfadePart activePart = !isActive ? CrossfadePart.None : IsCrossfadeDragActive ? _crossfadeDragPart : _hoveredCrossfadePart;
        Pen handlePen = CreateFrozenPen(CrossfadeHandleEdgeBrush, 1.0);
        DrawCrossfadeHandle(drawingContext, new Point(layout.FadeLeft, layout.HandleY), CrossfadeOutBrush, handlePen, activePart == CrossfadePart.Start);
        DrawCrossfadeHandle(drawingContext, new Point(layout.FadeRight, layout.HandleY), accent, handlePen, activePart == CrossfadePart.End);
        if (layout.HasBadge)
        {
            DrawCrossfadeBadge(drawingContext, new Point(layout.Center, layout.HandleY + 2), crossfade.Curve, accent, activePart == CrossfadePart.Curve);
        }
    }

    private static void DrawCrossfadeHandle(DrawingContext drawingContext, Point center, Brush fill, Pen edge, bool isActive)
    {
        double radius = CrossfadeHandleRadius + (isActive ? 1.5 : 0.0);
        drawingContext.DrawEllipse(fill, edge, center, radius, radius);
    }

    // Runder Knopf zwischen den Griffen: zeigt den Verlauf als kleine Kurve; Klick wechselt ihn.
    private void DrawCrossfadeBadge(DrawingContext drawingContext, Point center, FadeCurve curve, Brush accent, bool isActive)
    {
        double radius = CrossfadeBadgeRadius + (isActive ? 1.0 : 0.0);
        drawingContext.DrawEllipse(CrossfadeBadgeBrush, CreateFrozenPen(isActive ? accent : WithOpacity(CrossfadeOutBrush, 0.55), 1.0), center, radius, radius);
        const double Half = 4.0;
        StreamGeometry glyph = new();
        using (StreamGeometryContext context = glyph.Open())
        {
            context.BeginFigure(new Point(center.X - Half, center.Y + Half), false, false);
            for (int step = 1; step <= 8; step++)
            {
                double position = step / 8.0;
                context.LineTo(new Point(center.X - Half + (position * 2 * Half), center.Y + Half - (ClipCrossfades.Gain(position, curve) * 2 * Half)), true, true);
            }
        }

        glyph.Freeze();
        drawingContext.DrawGeometry(null, CreateFrozenPen(accent, 1.4), glyph);
    }

    // Was liegt unter der Maus? Die Griffe und der Knopf sitzen in einem Streifen direkt unter der Kopfleiste der Clips;
    // der Rest der Clips bleibt zum Verschieben und Kürzen.
    private (ClipCrossfade? Crossfade, CrossfadePart Part) CrossfadeAt(Point mousePosition)
    {
        if (Track is not { } track)
        {
            return (null, CrossfadePart.None);
        }

        ClipCrossfade? best = null;
        CrossfadePart bestPart = CrossfadePart.None;
        double bestDistance = double.MaxValue;
        foreach (ClipCrossfade crossfade in track.FindCrossfades())
        {
            if (LayoutOf(crossfade, ActualHeight) is not { } layout
                || mousePosition.Y < layout.Top
                || mousePosition.Y > layout.HandleY + CrossfadeBadgeRadius + 3)
            {
                continue;
            }

            void Consider(double x, CrossfadePart part, double reach)
            {
                double distance = Math.Abs(mousePosition.X - x);
                if (distance <= reach && distance < bestDistance)
                {
                    best = crossfade;
                    bestPart = part;
                    bestDistance = distance;
                }
            }

            // Liegen beide Griffe fast aufeinander (sehr kurze Blende), entscheidet die Seite der Maus.
            Consider(layout.FadeLeft - (mousePosition.X < layout.Center ? 0.01 : 0.0), CrossfadePart.Start, CrossfadeHitPixels);
            Consider(layout.FadeRight + (mousePosition.X >= layout.Center ? -0.01 : 0.0), CrossfadePart.End, CrossfadeHitPixels);
            if (layout.HasBadge)
            {
                Consider(layout.Center, CrossfadePart.Curve, CrossfadeBadgeRadius + 1);
            }
        }

        return (best, bestPart);
    }

    private ClipCrossfade? CurrentDragCrossfade()
        => Track?.FindCrossfades().FirstOrDefault(crossfade => ReferenceEquals(crossfade.Later, _crossfadeDragLater) && ReferenceEquals(crossfade.Earlier, _crossfadeDragEarlier));

    // Linke Maustaste: Griff ziehen, Doppelklick auf einen Griff = ganze Überlappung, Klick auf den Knopf = nächster Verlauf.
    private bool TryBeginCrossfadeInteraction(MouseButtonEventArgs mouseButtonEventArguments, TrackViewModel track)
    {
        (ClipCrossfade? crossfade, CrossfadePart part) = CrossfadeAt(mouseButtonEventArguments.GetPosition(this));
        if (crossfade is null || part == CrossfadePart.None)
        {
            return false;
        }

        mouseButtonEventArguments.Handled = true;
        if (part == CrossfadePart.Curve)
        {
            FadeCurve next = crossfade.Curve switch
            {
                FadeCurve.EqualPower => FadeCurve.SCurve,
                FadeCurve.SCurve => FadeCurve.Linear,
                _ => FadeCurve.EqualPower,
            };
            track.SetCrossfadeCurve(crossfade, next);
            InvalidateVisual();
            return true;
        }

        if (mouseButtonEventArguments.ClickCount == 2)
        {
            track.ResetCrossfade(crossfade);
            InvalidateVisual();
            return true;
        }

        _crossfadeDragLater = crossfade.Later;
        _crossfadeDragEarlier = crossfade.Earlier;
        _crossfadeDragPart = part;
        track.BeginClipEdit();
        CaptureMouse();
        return true;
    }

    private void UpdateCrossfadeDrag(Point mousePosition, TrackViewModel track)
    {
        if (CurrentDragCrossfade() is not { } crossfade)
        {
            return;
        }

        double beat = PixelToBeat(mousePosition.X);
        if (_crossfadeDragPart == CrossfadePart.Start)
        {
            track.SetCrossfadeWindow(crossfade, beat, crossfade.FadeEndBeat);
        }
        else
        {
            track.SetCrossfadeWindow(crossfade, crossfade.FadeStartBeat, beat);
        }

        InvalidateVisual();
    }

    private void EndCrossfadeDrag(bool isCommitted)
    {
        _crossfadeDragLater = null;
        _crossfadeDragEarlier = null;
        _crossfadeDragPart = CrossfadePart.None;
        if (isCommitted)
        {
            Track?.CommitClipEdit("Edit_Crossfade");
        }
        else
        {
            Track?.CancelClipEdit();
        }

        InvalidateVisual();
    }

    // Zeiger über einem Griff oder dem Knopf: passender Mauszeiger, das Teil wird etwas größer gezeichnet.
    private bool UpdateCrossfadeHover(Point mousePosition)
    {
        (ClipCrossfade? crossfade, CrossfadePart part) = CrossfadeAt(mousePosition);
        if (!ReferenceEquals(crossfade?.Later, _hoveredCrossfadeLater) || part != _hoveredCrossfadePart)
        {
            _hoveredCrossfadeLater = crossfade?.Later;
            _hoveredCrossfadePart = part;
            InvalidateVisual();
        }

        if (part == CrossfadePart.None)
        {
            return false;
        }

        Cursor = part == CrossfadePart.Curve ? Cursors.Hand : Cursors.SizeWE;
        return true;
    }

    // Rechtsklick auf Griff oder Knopf: Menü der Überblendung (Verlauf, ganze Überlappung).
    private bool TryOpenCrossfadeMenu(MouseButtonEventArgs mouseButtonEventArguments, TrackViewModel track)
    {
        (ClipCrossfade? crossfade, CrossfadePart part) = CrossfadeAt(mouseButtonEventArguments.GetPosition(this));
        if (crossfade is null || part == CrossfadePart.None || Window.GetWindow(this)?.DataContext is not MainViewModel main)
        {
            return false;
        }

        System.Windows.Controls.ContextMenu menu = new()
        {
            ItemsSource = main.BuildCrossfadeMenu(track, crossfade),
            PlacementTarget = this,
            Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint,
        };
        if (TryFindResource("ContextMenu.Bound") is Style menuStyle)
        {
            menu.Style = menuStyle;
        }

        menu.IsOpen = true;
        mouseButtonEventArguments.Handled = true;
        return true;
    }
}
