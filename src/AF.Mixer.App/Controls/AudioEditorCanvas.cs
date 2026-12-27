using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AF.Mixer.Engine.Audio;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Recording;

using AF.Mixer.App.Views;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Arbeitsfläche des Audio-Editors: oben das Lineal mit den Takten des Stücks, darunter die große Wellenform des Clips.
/// Auf ihr liegen die Blenden (Griffe oben in den Ecken), die Pegel-Linie (senkrecht ziehen), die Markierung und die
/// Abspielposition. Zeiger: Griffe ziehen, Klick setzt die Abspielposition, Ziehen markiert. Bereich: Ziehen markiert.
/// Schere: Klick teilt. Mausrad blättert, Strg+Mausrad zoomt um die Maus. Alt hebt das Einrasten auf.
/// Ebene „Pegel“: Statt Blenden und Pegel-Linie liegt die Pegelkurve über der Wellenform – Klick auf die Linie setzt
/// einen Punkt, Punkte lassen sich ziehen, Doppelklick entfernt einen.
/// Ebene „Timing“: erkannte Anschläge als kleine Dreiecke, Warp-Marker als Griffe mit Linie. Doppelklick setzt einen
/// Marker (auf dem nächsten Anschlag) oder entfernt den unter der Maus; Ziehen dehnt und staucht. Gedehnte Abschnitte
/// sind warm getönt, gestauchte kühl.
/// Ebene „Tonhöhe“: Die Wellenform tritt zurück; die erkannten Töne liegen als Balken auf einer Klaviatur (Zeilen =
/// Halbtöne). Ziehen nach oben/unten korrigiert einen Ton (Halbtöne; Alt = fein), Doppelklick rastet ihn auf die
/// Tonart ein. Unsaubere Töne sind rot, ein dünner Umriss zeigt die ursprüngliche Lage.
/// Ebene „Takes“: alle Takes untereinander, jeder in seiner Zeile; hervorgehoben ist, was gerade spielt. Ziehen in
/// einer Zeile lässt dort diesen Take spielen (Comping), Klick nimmt ihn für den Abschnitt unter der Maus,
/// Doppelklick für den ganzen Clip.
/// Ebene „Spektrum“: Statt der Wellenform das Spektrum als Bild (unten tief, oben hoch, kräftig = laut). Ziehen
/// markiert einen Rahmen aus Zeit und Tonhöhe für „Abschwächen“.
/// </summary>
public sealed class AudioEditorCanvas : FrameworkElement
{
    /// <summary>Der Audio-Editor.</summary>
    public static readonly DependencyProperty EditorProperty = DependencyProperty.Register(
        nameof(Editor), typeof(AudioEditorViewModel), typeof(AudioEditorCanvas), new FrameworkPropertyMetadata(null, OnEditorChanged));

    private const double RulerHeight = 22.0;
    // Dreieck-Griff einer Blende: Kantenlänge und der Rand, um den die Fläche zum Greifen größer ist als das Bild.
    private const double FadeHandleSize = 16.0;
    private const double FadeHandleSlack = 5.0;

    // Ebene „Pegel“: Stelle auf der Linie unter der Maus, an der ein Klick einen Punkt setzt (null: keine).
    private Point? _hoverPoint;
    private const double MinimumGainDecibels = -24.0;
    private const double MaximumGainDecibels = 12.0;
    private static readonly Typeface LabelTypeface = new(new FontFamily("JetBrains Mono, Cascadia Mono, Consolas"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private AudioClipEditorViewModel? _watchedClip;
    private DragMode _dragMode;
    private double _dragAnchorBeat;
    private int _dragPointIndex = -1;
    private double _dragStartY;
    private double _dragAnchorHertz;
    private int _dragLane = -1;
    private double _dragCurrentBeat;
    private readonly List<(double Beat, double Hertz)> _brushStroke = [];
    private double _dragStartShift;
    private double _pitchLow = 48.0;
    private double _pitchHigh = 72.0;

    /// <summary>Erzeugt die Arbeitsfläche.</summary>
    public AudioEditorCanvas()
    {
        DisplayScope.Apply(this);
        Focusable = true;
        ClipToBounds = true;
        SnapsToDevicePixels = true;
        SizeChanged += (_, _) => UpdateViewport();
    }

    private const double DragThresholdPixels = 3.0;
    private bool _isCardClick;
    private Point _pressPosition;

    private enum DragMode
    {
        None,
        Seek,
        Select,
        FadeIn,
        FadeOut,
        Gain,
        Point,
        Marker,
        Note,
        Brush,
        Comp,
    }

    /// <summary>Der Audio-Editor.</summary>
    public AudioEditorViewModel? Editor { get => (AudioEditorViewModel?)GetValue(EditorProperty); set => SetValue(EditorProperty, value); }

    private static double GainFraction(double decibels) => (Math.Clamp(decibels, MinimumGainDecibels, MaximumGainDecibels) - MinimumGainDecibels) / (MaximumGainDecibels - MinimumGainDecibels);

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double width = ActualWidth;
        double height = ActualHeight;
        if (width < 20.0 || height < RulerHeight + 20.0)
        {
            return;
        }

        Brush ground = Find("Brush.Display.Background");
        Brush line = Find("Brush.Display.Line");
        Brush label = Find("Brush.Display.Label");
        Brush text = Find("Brush.Display.Text");
        Brush accent = Find("Brush.Accent");
        drawingContext.DrawRectangle(ground, null, new Rect(0, 0, width, height));
        if (Editor is not { IsActive: true, Clip: { } clip } editor)
        {
            return;
        }

        double pixelsPerBeat = editor.PixelsPerBeat;
        double offset = editor.HorizontalOffsetBeats;
        double length = editor.LengthBeats;
        double bodyTop = RulerHeight;
        double bodyHeight = height - bodyTop;
        double clipRight = Math.Min(width, (length - offset) * pixelsPerBeat);
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        DrawGrid(drawingContext, editor, width, height, line, label, pixelsPerDip);

        // Markierung unter der Wellenform.
        if (editor.HasSelection)
        {
            double from = Math.Max(0.0, (editor.SelectionStartBeat - offset) * pixelsPerBeat);
            double to = Math.Min(width, (editor.SelectionEndBeat - offset) * pixelsPerBeat);
            if (to > from)
            {
                drawingContext.PushOpacity(0.18);
                drawingContext.DrawRectangle(accent, null, new Rect(from, bodyTop, to - from, bodyHeight));
                drawingContext.Pop();
                Pen edge = new(accent, 1.0);
                drawingContext.DrawLine(edge, new Point(Math.Round(from) + 0.5, bodyTop), new Point(Math.Round(from) + 0.5, height));
                drawingContext.DrawLine(edge, new Point(Math.Round(to) - 0.5, bodyTop), new Point(Math.Round(to) - 0.5, height));
            }
        }

        // Wellenform: je Pixelspalte die Spitze (blass) und der Effektivwert (kräftig); Blenden und Pegel wirken im Bild.
        double middle = bodyTop + (bodyHeight / 2.0);
        double half = (bodyHeight / 2.0) - 6.0;
        ClipViewModel clipView = clip.Clip;
        StreamGeometry peaks = new();
        StreamGeometry core = new();
        using (StreamGeometryContext peakContext = peaks.Open())
        using (StreamGeometryContext coreContext = core.Open())
        {
            for (double x = 0.0; x < (editor.Layer is AudioEditorLayer.Spectrum or AudioEditorLayer.Takes ? 0.0 : clipRight); x += 1.0)
            {
                double fromBeat = offset + (x / pixelsPerBeat);
                double toBeat = offset + ((x + 1.0) / pixelsPerBeat);
                (float peak, float rms) = clipView.LevelsBetween(fromBeat, toBeat);
                double fade = editor.FadeGainAt((fromBeat + toBeat) / 2.0);
                double peakHeight = Math.Max(0.5, Math.Min(1.0, peak * fade) * half);
                peakContext.BeginFigure(new Point(x + 0.5, middle - peakHeight), false, false);
                peakContext.LineTo(new Point(x + 0.5, middle + peakHeight), true, false);
                double coreHeight = Math.Min(1.0, rms * fade) * half;
                if (coreHeight >= 0.5)
                {
                    coreContext.BeginFigure(new Point(x + 0.5, middle - coreHeight), false, false);
                    coreContext.LineTo(new Point(x + 0.5, middle + coreHeight), true, false);
                }
            }
        }

        peaks.Freeze();
        core.Freeze();
        // In der Ebene „Tonhöhe“ tritt die Wellenform zurück.
        bool isPitch = editor.Layer == AudioEditorLayer.Pitch;
        if (isPitch)
        {
            DrawPitchRows(drawingContext, editor, bodyTop, bodyHeight, width, line, label, pixelsPerDip);
        }

        if (editor.Layer == AudioEditorLayer.Spectrum)
        {
            DrawSpectrum(drawingContext, editor, bodyTop, bodyHeight, clipRight, accent, label, pixelsPerDip);
        }

        bool isTakes = editor.Layer == AudioEditorLayer.Takes;
        if (isTakes)
        {
            DrawTakes(drawingContext, editor, bodyTop, bodyHeight, clipRight, accent, text, line, label, pixelsPerDip);
        }

        drawingContext.PushOpacity(isPitch ? 0.22 : 1.0);
        drawingContext.PushOpacity(0.55);
        drawingContext.DrawGeometry(null, new Pen(text, 1.0), peaks);
        drawingContext.Pop();
        drawingContext.DrawGeometry(null, new Pen(text, 1.0), core);
        drawingContext.Pop();

        // Ende des Clips, wenn weiter hinausgezoomt ist.
        if (clipRight < width)
        {
            drawingContext.PushOpacity(0.5);
            drawingContext.DrawRectangle(Find("Brush.Display.Deep"), null, new Rect(clipRight, bodyTop, width - clipRight, bodyHeight));
            drawingContext.Pop();
        }

        if (editor.Layer == AudioEditorLayer.Level)
        {
            DrawEnvelope(drawingContext, editor, clip, bodyTop, bodyHeight, clipRight, accent, label, isActive: true, pixelsPerDip);
        }
        else if (editor.Layer == AudioEditorLayer.Timing)
        {
            DrawTiming(drawingContext, editor, clip, bodyTop, bodyHeight, accent, label);
        }
        else if (isPitch)
        {
            DrawPitchNotes(drawingContext, editor, bodyTop, bodyHeight, accent, text, pixelsPerDip);
        }
        else if (!isTakes)
        {
            if (clip.HasGainEnvelope)
            {
                // Die Pegelkurve bleibt blass sichtbar, solange eine andere Ebene bearbeitet wird.
                drawingContext.PushOpacity(0.4);
                DrawEnvelope(drawingContext, editor, clip, bodyTop, bodyHeight, clipRight, accent, label, isActive: false, pixelsPerDip);
                drawingContext.Pop();
            }

            DrawFades(drawingContext, editor, clip, bodyTop, bodyHeight, accent);

            // Pegel-Linie: senkrecht ziehen ändert die Lautstärke des Clips.
            double gainY = GainLineY(clip.GainDecibels, bodyTop, bodyHeight);
            Pen gainPen = new(accent, 1.0) { DashStyle = new DashStyle([4.0, 3.0], 0.0) };
            drawingContext.DrawLine(gainPen, new Point(0, gainY), new Point(clipRight, gainY));
            FormattedText gainText = new(clip.GainText, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, LabelTypeface, 10.0, accent, pixelsPerDip);
            drawingContext.DrawText(gainText, new Point(Math.Max(4.0, Math.Min(clipRight, width) - gainText.Width - 6.0), gainY - gainText.Height - 1.0));
        }

        // Abspielposition.
        double playX = (editor.PlayheadBeat - offset) * pixelsPerBeat;
        if (playX >= 0.0 && playX <= width)
        {
            drawingContext.DrawRectangle(text, null, new Rect(Math.Round(playX), 0, 1.0, height));
        }
    }

    /// <inheritdoc />
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (Editor is not { IsActive: true } editor)
        {
            return;
        }

        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
        {
            editor.ZoomAround(e.GetPosition(this).X, e.Delta > 0 ? 1.25 : 0.8);
        }
        else
        {
            editor.HorizontalOffsetBeats -= Math.Sign(e.Delta) * editor.VisibleBeats * 0.12;
        }

        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (Editor is not { IsActive: true, Clip: { } clip } editor)
        {
            return;
        }

        if (EditorCardView.DismissesWithThisClick())
        {
            e.Handled = true;
            return;
        }

        Focus();
        Point position = e.GetPosition(this);
        bool isFree = (Keyboard.Modifiers & ModifierKeys.Alt) != 0;
        double beat = BeatAt(position.X);
        if (e.ClickCount == 2)
        {
            if (editor.Layer == AudioEditorLayer.Timing && position.Y >= RulerHeight)
            {
                // Doppelklick auf einen Marker entfernt ihn; sonst entsteht einer – auf dem nächsten Anschlag, falls einer nah ist.
                int markerIndex = MarkerAt(position, editor, clip);
                if (markerIndex >= 0)
                {
                    clip.RemoveWarpMarker(markerIndex);
                }
                else
                {
                    double tolerance = 10.0 / editor.PixelsPerBeat;
                    clip.AddWarpMarker(editor.NearestTransient(beat, tolerance) ?? editor.Snap(beat, isFree));
                }

                e.Handled = true;
                return;
            }

            // Doppelklick in die Zeile eines Takes: Der ganze Clip spielt diesen Take.
            if (editor.Layer == AudioEditorLayer.Takes && position.Y >= RulerHeight && LaneAt(position.Y, editor) is int lane and >= 0)
            {
                editor.UseTakeEverywhere(lane);
                e.Handled = true;
                return;
            }

            // Doppelklick auf einen Ton rastet ihn auf die Tonart ein.
            if (editor.Layer == AudioEditorLayer.Pitch && NoteAt(position, editor) is int noteIndex and >= 0)
            {
                editor.SnapNoteToKey(noteIndex);
                e.Handled = true;
                return;
            }

            // Doppelklick auf einen Punkt der Pegelkurve entfernt ihn; sonst: ganzen Clip zeigen.
            if (editor.Layer == AudioEditorLayer.Level && PointAt(position, editor, clip) is int pointIndex and >= 0)
            {
                clip.RemoveGainPoint(pointIndex);
                e.Handled = true;
                return;
            }

            editor.ZoomToFit();
            e.Handled = true;
            return;
        }

        _dragMode = HitTest(position, editor, clip);
        switch (_dragMode)
        {
            case DragMode.FadeIn or DragMode.FadeOut or DragMode.Gain:
                clip.BeginChangeCommand.Execute(null);
                break;
            case DragMode.Marker:
                _dragPointIndex = MarkerAt(position, editor, clip);
                clip.BeginChangeCommand.Execute(null);
                break;
            case DragMode.Note:
                _dragPointIndex = NoteAt(position, editor);
                _dragStartY = position.Y;
                _dragStartShift = _dragPointIndex >= 0 ? editor.PitchNotes[_dragPointIndex].ShiftSemitones : 0.0;
                clip.BeginChangeCommand.Execute(null);
                break;
            case DragMode.Point:
                // Setzen und Ziehen eines Punkts sind zusammen ein Rückgängig-Schritt.
                clip.BeginChangeCommand.Execute(null);
                _dragPointIndex = PointAt(position, editor, clip);
                if (_dragPointIndex < 0)
                {
                    double pointBeat = Math.Clamp(isFree ? beat : editor.Snap(beat), 0.0, editor.LengthBeats);
                    _dragPointIndex = clip.AddGainPoint(pointBeat, Math.Round(clip.EnvelopeDecibelsAt(pointBeat) * 2.0) / 2.0);
                }

                break;
            case DragMode.Seek:
                editor.Seek(editor.Snap(beat, isFree));
                _dragAnchorBeat = editor.Snap(beat, isFree);
                break;
            case DragMode.Comp:
                _dragLane = LaneAt(position.Y, editor);
                _dragAnchorBeat = Math.Clamp(editor.Snap(beat, isFree), 0.0, editor.LengthBeats);
                _dragCurrentBeat = _dragAnchorBeat;
                InvalidateVisual();
                break;
            case DragMode.Brush:
                _brushStroke.Clear();
                _brushStroke.Add((Math.Clamp(beat, 0.0, editor.LengthBeats), HertzAt(position.Y, editor)));
                InvalidateVisual();
                break;
            case DragMode.Select:
                if (editor.Tool == AudioEditorTool.Scissors)
                {
                    editor.SplitAt(editor.Snap(beat, isFree));
                    _dragMode = DragMode.None;
                    e.Handled = true;
                    return;
                }

                _dragAnchorBeat = editor.Snap(beat, isFree);
                _dragAnchorHertz = HertzAt(position.Y, editor);
                if (editor.IsInSelection(beat))
                {
                    // In der Markierung: Ein Klick öffnet die Karte, erst Ziehen markiert neu.
                    _isCardClick = true;
                    _pressPosition = position;
                    break;
                }

                editor.ClearSelection();
                if (editor.Tool == AudioEditorTool.Arrow)
                {
                    editor.Seek(_dragAnchorBeat);
                }

                break;
        }

        CaptureMouse();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (Editor is not { IsActive: true, Clip: { } clip } editor)
        {
            return;
        }

        Point position = e.GetPosition(this);
        if (_dragMode == DragMode.None)
        {
            Cursor = HitTest(position, editor, clip) switch
            {
                DragMode.FadeIn or DragMode.FadeOut => Cursors.SizeWE,
                DragMode.Gain => Cursors.SizeNS,
                DragMode.Marker => Cursors.SizeWE,
                DragMode.Note => Cursors.SizeNS,
                DragMode.Brush => Cursors.Pen,
                DragMode.Comp => Cursors.Hand,
                DragMode.Point => PointAt(position, editor, clip) >= 0 ? Cursors.SizeAll : Cursors.Cross,
                DragMode.Seek => Cursors.Hand,
                _ => editor.Tool == AudioEditorTool.Scissors ? Cursors.UpArrow : Cursors.IBeam,
            };
            SetHoverPoint(NewPointAt(position, editor, clip));
            return;
        }

        if (_isCardClick)
        {
            if ((position - _pressPosition).Length < DragThresholdPixels)
            {
                return;
            }

            _isCardClick = false;
            editor.ClearSelection();
        }

        bool isFree = (Keyboard.Modifiers & ModifierKeys.Alt) != 0;
        double beat = editor.Snap(BeatAt(position.X), isFree);
        switch (_dragMode)
        {
            case DragMode.Seek:
                editor.Seek(beat);
                break;
            case DragMode.Select:
                editor.SetSelection(_dragAnchorBeat, beat);
                if (editor.Layer == AudioEditorLayer.Spectrum)
                {
                    // Im Spektrum gehört zur Markierung auch der Bereich der Tonhöhe.
                    editor.SetFrequencySelection(_dragAnchorHertz, HertzAt(position.Y, editor));
                }

                break;
            case DragMode.FadeIn:
                clip.FadeInBeats = Math.Clamp(beat, 0.0, clip.MaximumFadeBeats);
                break;
            case DragMode.FadeOut:
                clip.FadeOutBeats = Math.Clamp(editor.LengthBeats - beat, 0.0, clip.MaximumFadeBeats);
                break;
            case DragMode.Marker:
                clip.MoveWarpMarker(_dragPointIndex, beat);
                break;
            case DragMode.Brush:
                _brushStroke.Add((Math.Clamp(beat, 0.0, editor.LengthBeats), HertzAt(position.Y, editor)));
                InvalidateVisual();
                break;
            case DragMode.Comp:
                _dragCurrentBeat = Math.Clamp(isFree ? beat : editor.Snap(beat), 0.0, editor.LengthBeats);
                InvalidateVisual();
                break;
            case DragMode.Note:
                IReadOnlyList<AudioPitchNote> dragged = editor.PitchNotes;
                if (_dragPointIndex >= 0 && _dragPointIndex < dragged.Count)
                {
                    // Ziehen in Halbtönen: Der Ton landet auf einem ganzen Halbton. Alt: frei (in Cent).
                    double original = dragged[_dragPointIndex].OriginalPitch;
                    double wanted = original + _dragStartShift + ((_dragStartY - position.Y) / PitchRowHeight());
                    double target = isFree ? Math.Round(wanted * 100.0) / 100.0 : Math.Round(wanted);
                    editor.ShiftNote(_dragPointIndex, target - original);
                }

                break;
            case DragMode.Point:
                clip.MoveGainPoint(_dragPointIndex, beat, Math.Round(EnvelopeDecibelsAtY(position.Y) * 2.0) / 2.0);
                break;
            case DragMode.Gain:
                double fraction = 1.0 - Math.Clamp((position.Y - RulerHeight - 8.0) / Math.Max(1.0, ActualHeight - RulerHeight - 16.0), 0.0, 1.0);
                clip.GainDecibels = Math.Round((MinimumGainDecibels + (fraction * (MaximumGainDecibels - MinimumGainDecibels))) * 2.0) / 2.0;
                break;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        bool opensCard = _isCardClick;
        _isCardClick = false;
        EndDrag();
        if (opensCard)
        {
            EditorCardView.ShowAtMouse(this, Editor?.CreateRangeCard());
        }

        base.OnMouseLeftButtonUp(e);
    }

    /// <inheritdoc />
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseRightButtonUp(e);
        Point position = e.GetPosition(this);
        if (_dragMode != DragMode.None || position.Y < RulerHeight || Editor is not { IsActive: true } editor)
        {
            return;
        }

        // Neben der Markierung gilt der Rechtsklick dem ganzen Clip.
        if (!editor.IsInSelection(BeatAt(position.X)))
        {
            editor.ClearSelection();
        }

        EditorCardView.ShowAtMouse(this, editor.CreateRangeCard());
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseLeave(MouseEventArgs e)
    {
        SetHoverPoint(null);
        base.OnMouseLeave(e);
    }

    // Ebene „Pegel“: Wo würde ein Klick an dieser Stelle einen neuen Punkt setzen? (null: nirgends – daneben oder auf
    // einem vorhandenen Punkt.) Dieselbe Rechnung wie beim Klick: Zeit auf dem Raster, Höhe auf halbe dB.
    private Point? NewPointAt(Point position, AudioEditorViewModel editor, AudioClipEditorViewModel clip)
    {
        if (editor.Layer != AudioEditorLayer.Level || HitTest(position, editor, clip) != DragMode.Point || PointAt(position, editor, clip) >= 0)
        {
            return null;
        }

        bool isFree = (Keyboard.Modifiers & ModifierKeys.Alt) != 0;
        double beat = BeatAt(position.X);
        double pointBeat = Math.Clamp(isFree ? beat : editor.Snap(beat), 0.0, editor.LengthBeats);
        double decibels = Math.Round(clip.EnvelopeDecibelsAt(pointBeat) * 2.0) / 2.0;
        return new Point((pointBeat - editor.HorizontalOffsetBeats) * editor.PixelsPerBeat, EnvelopeY(decibels));
    }

    private void SetHoverPoint(Point? point)
    {
        if (_hoverPoint != point)
        {
            _hoverPoint = point;
            InvalidateVisual();
        }
    }

    // Fläche zum Greifen des Dreieck-Griffs einer Blende (etwas größer als das Dreieck selbst).
    private static Rect FadeHandleBounds(double innerX, bool isFadeIn)
    {
        double left = isFadeIn ? innerX - FadeHandleSlack : innerX - FadeHandleSize - FadeHandleSlack;
        return new Rect(left, RulerHeight, FadeHandleSize + (FadeHandleSlack * 2.0), FadeHandleSize + FadeHandleSlack + 2.0);
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        _isCardClick = false;
        EndDrag();
        base.OnLostMouseCapture(e);
    }

    private static void OnEditorChanged(DependencyObject target, DependencyPropertyChangedEventArgs arguments)
    {
        AudioEditorCanvas canvas = (AudioEditorCanvas)target;
        if (arguments.OldValue is AudioEditorViewModel previous)
        {
            previous.PropertyChanged -= canvas.OnEditorPropertyChanged;
        }

        if (arguments.NewValue is AudioEditorViewModel next)
        {
            next.PropertyChanged += canvas.OnEditorPropertyChanged;
        }

        canvas.WatchClip();
        canvas.UpdateViewport();
        canvas.InvalidateVisual();
    }

    private static double GainLineY(double decibels, double bodyTop, double bodyHeight) => bodyTop + 8.0 + ((1.0 - GainFraction(decibels)) * Math.Max(1.0, bodyHeight - 16.0));

    private Brush Find(string key) => TryFindResource(key) as Brush ?? Brushes.Gray;

    private double BeatAt(double x) => Editor is { } editor ? editor.HorizontalOffsetBeats + (x / editor.PixelsPerBeat) : 0.0;

    private void UpdateViewport()
    {
        if (Editor is { } editor && ActualWidth > 0.0)
        {
            editor.ViewportWidthPixels = ActualWidth;
        }
    }

    private void EndDrag()
    {
        if (_dragMode is DragMode.FadeIn or DragMode.FadeOut or DragMode.Gain or DragMode.Point or DragMode.Marker or DragMode.Note && Editor?.Clip is { } clip)
        {
            clip.EndChangeCommand.Execute(null);
        }

        if (_dragMode == DragMode.Comp && _dragLane >= 0 && Editor is { } compEditor)
        {
            // Gezogen: dazwischen spielt der Take dieser Zeile. Nur geklickt: der Abschnitt unter der Maus.
            if (Math.Abs(_dragCurrentBeat - _dragAnchorBeat) * compEditor.PixelsPerBeat >= 3.0)
            {
                compEditor.CompToTake(_dragAnchorBeat, _dragCurrentBeat, _dragLane);
            }
            else
            {
                compEditor.CompSectionToTake(_dragAnchorBeat, _dragLane);
            }

            _dragLane = -1;
            InvalidateVisual();
        }

        if (_dragMode == DragMode.Brush && _brushStroke.Count > 0)
        {
            // Die gemalte Spur wird beim Loslassen zu einer Reparatur.
            (double Beat, double Hertz)[] stroke = [.. _brushStroke];
            _brushStroke.Clear();
            Editor?.AddBrushStroke(stroke);
            InvalidateVisual();
        }

        _dragMode = DragMode.None;
        _dragPointIndex = -1;
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }
    }

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs arguments)
    {
        if (arguments.PropertyName == nameof(AudioEditorViewModel.Clip))
        {
            WatchClip();
        }

        InvalidateVisual();
    }

    // Die Werte des Clips (Pegel, Blenden …) und seine Wellenform ändern sich außerhalb des Editors: mitzeichnen.
    private void WatchClip()
    {
        if (_watchedClip is not null)
        {
            _watchedClip.PropertyChanged -= OnClipPropertyChanged;
            _watchedClip.Clip.PropertyChanged -= OnClipPropertyChanged;
        }

        _watchedClip = Editor?.Clip;
        if (_watchedClip is not null)
        {
            _watchedClip.PropertyChanged += OnClipPropertyChanged;
            _watchedClip.Clip.PropertyChanged += OnClipPropertyChanged;
        }
    }

    private void OnClipPropertyChanged(object? sender, PropertyChangedEventArgs arguments) => InvalidateVisual();

    private DragMode HitTest(Point position, AudioEditorViewModel editor, AudioClipEditorViewModel clip)
    {
        if (position.Y < RulerHeight)
        {
            return DragMode.Seek;
        }

        if (editor.Tool == AudioEditorTool.Brush && editor.Layer == AudioEditorLayer.Spectrum)
        {
            return DragMode.Brush;
        }

        if (editor.Layer == AudioEditorLayer.Takes)
        {
            return editor.Tool == AudioEditorTool.Scissors ? DragMode.Select : DragMode.Comp;
        }

        if (editor.Tool != AudioEditorTool.Arrow)
        {
            return DragMode.Select;
        }

        if (editor.Layer == AudioEditorLayer.Pitch)
        {
            return NoteAt(position, editor) >= 0 ? DragMode.Note : DragMode.Select;
        }

        if (editor.Layer == AudioEditorLayer.Spectrum)
        {
            return DragMode.Select;
        }

        if (editor.Layer == AudioEditorLayer.Timing)
        {
            return MarkerAt(position, editor, clip) >= 0 ? DragMode.Marker : DragMode.Select;
        }

        if (editor.Layer == AudioEditorLayer.Level)
        {
            // Auf einem Punkt oder auf der Linie: Punkt ziehen bzw. setzen. Daneben: markieren.
            if (PointAt(position, editor, clip) >= 0)
            {
                return DragMode.Point;
            }

            double beatAtMouse = editor.HorizontalOffsetBeats + (position.X / editor.PixelsPerBeat);
            bool isInsideClip = beatAtMouse >= 0.0 && beatAtMouse <= editor.LengthBeats;
            return isInsideClip && Math.Abs(position.Y - EnvelopeY(clip.EnvelopeDecibelsAt(beatAtMouse))) <= 5.0 ? DragMode.Point : DragMode.Select;
        }

        double pixelsPerBeat = editor.PixelsPerBeat;
        double offset = editor.HorizontalOffsetBeats;
        double fadeInX = (clip.FadeInBeats - offset) * pixelsPerBeat;
        double fadeOutX = (editor.LengthBeats - clip.FadeOutBeats - offset) * pixelsPerBeat;
        bool isOnFadeIn = FadeHandleBounds(fadeInX, true).Contains(position);
        bool isOnFadeOut = FadeHandleBounds(fadeOutX, false).Contains(position);
        if (isOnFadeIn && isOnFadeOut)
        {
            // Sehr kurzer Clip: Die Griffe liegen übereinander – der nähere gewinnt.
            return Math.Abs(position.X - fadeInX) <= Math.Abs(position.X - fadeOutX) ? DragMode.FadeIn : DragMode.FadeOut;
        }

        if (isOnFadeIn)
        {
            return DragMode.FadeIn;
        }

        if (isOnFadeOut)
        {
            return DragMode.FadeOut;
        }

        double gainY = GainLineY(clip.GainDecibels, RulerHeight, ActualHeight - RulerHeight);
        return Math.Abs(position.Y - gainY) <= 4.0 ? DragMode.Gain : DragMode.Select;
    }

    // Warp-Marker unter der Maus (−1: keiner).
    private static int MarkerAt(Point position, AudioEditorViewModel editor, AudioClipEditorViewModel clip)
    {
        for (int index = 0; index < clip.WarpMarkers.Count; index++)
        {
            double x = (clip.WarpMarkers[index].Beat - editor.HorizontalOffsetBeats) * editor.PixelsPerBeat;
            if (Math.Abs(position.X - x) <= 6.0)
            {
                return index;
            }
        }

        return -1;
    }

    // Zeile (Take) unter einer Höhe im Bild; −1 außerhalb.
    private int LaneAt(double y, AudioEditorViewModel editor)
    {
        int count = editor.TakeNames.Count;
        double bodyHeight = ActualHeight - RulerHeight;
        if (count == 0 || bodyHeight <= 0.0 || y < RulerHeight)
        {
            return -1;
        }

        return Math.Clamp((int)((y - RulerHeight) / (bodyHeight / count)), 0, count - 1);
    }

    // Alle Takes untereinander: Wellenform je Zeile; was spielt, ist getönt und kräftig, der Rest blass.
    private void DrawTakes(DrawingContext drawingContext, AudioEditorViewModel editor, double bodyTop, double bodyHeight, double clipRight, Brush accent, Brush text, Brush line, Brush label, double pixelsPerDip)
    {
        IReadOnlyList<string> names = editor.TakeNames;
        int count = names.Count;
        if (count == 0)
        {
            return;
        }

        double laneHeight = bodyHeight / count;
        double offset = editor.HorizontalOffsetBeats;
        double pixelsPerBeat = editor.PixelsPerBeat;

        // Abschnitte des Comps: je Abschnitt die Zeile des spielenden Takes tönen.
        List<double> edges = [0.0, .. editor.CompBoundaries, editor.LengthBeats];
        for (int index = 0; index + 1 < edges.Count; index++)
        {
            int playing = editor.PlayingTakeAt((edges[index] + edges[index + 1]) / 2.0);
            double from = Math.Max(0.0, (edges[index] - offset) * pixelsPerBeat);
            double to = Math.Min(clipRight, (edges[index + 1] - offset) * pixelsPerBeat);
            if (to <= from || playing < 0 || playing >= count)
            {
                continue;
            }

            Rect area = new(from, bodyTop + (playing * laneHeight) + 1.0, to - from, laneHeight - 2.0);
            drawingContext.PushOpacity(0.18);
            drawingContext.DrawRectangle(accent, null, area);
            drawingContext.Pop();
            drawingContext.DrawRectangle(null, new Pen(accent, 1.0), new Rect(area.X + 0.5, area.Y + 0.5, Math.Max(0.0, area.Width - 1.0), Math.Max(0.0, area.Height - 1.0)));
        }

        Pen separator = new(line, 1.0);
        for (int lane = 0; lane < count; lane++)
        {
            double top = bodyTop + (lane * laneHeight);
            double middle = top + (laneHeight / 2.0);
            double half = Math.Max(2.0, (laneHeight / 2.0) - 4.0);
            StreamGeometry playingShape = new();
            StreamGeometry idleShape = new();
            using (StreamGeometryContext playingContext = playingShape.Open())
            using (StreamGeometryContext idleContext = idleShape.Open())
            {
                for (double x = 0.0; x < clipRight; x += 1.0)
                {
                    double fromBeat = offset + (x / pixelsPerBeat);
                    double toBeat = offset + ((x + 1.0) / pixelsPerBeat);
                    double height = Math.Max(0.5, Math.Min(1f, editor.TakeLevel(lane, fromBeat, toBeat)) * half);
                    StreamGeometryContext target = editor.PlayingTakeAt((fromBeat + toBeat) / 2.0) == lane ? playingContext : idleContext;
                    target.BeginFigure(new Point(x + 0.5, middle - height), false, false);
                    target.LineTo(new Point(x + 0.5, middle + height), true, false);
                }
            }

            playingShape.Freeze();
            idleShape.Freeze();
            drawingContext.DrawGeometry(null, new Pen(text, 1.0), playingShape);
            drawingContext.PushOpacity(0.3);
            drawingContext.DrawGeometry(null, new Pen(text, 1.0), idleShape);
            drawingContext.Pop();
            if (lane > 0)
            {
                double y = Math.Round(top) + 0.5;
                drawingContext.DrawLine(separator, new Point(0, y), new Point(ActualWidth, y));
            }

            FormattedText name = new(names[lane], CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, LabelTypeface, 10.0, label, pixelsPerDip);
            drawingContext.DrawText(name, new Point(6.0, top + 3.0));
        }

        // Vorschau beim Ziehen.
        if (_dragMode == DragMode.Comp && _dragLane >= 0 && _dragLane < count)
        {
            double from = (Math.Min(_dragAnchorBeat, _dragCurrentBeat) - offset) * pixelsPerBeat;
            double to = (Math.Max(_dragAnchorBeat, _dragCurrentBeat) - offset) * pixelsPerBeat;
            if (to - from >= 1.0)
            {
                drawingContext.PushOpacity(0.35);
                drawingContext.DrawRectangle(accent, null, new Rect(from, bodyTop + (_dragLane * laneHeight) + 1.0, to - from, laneHeight - 2.0));
                drawingContext.Pop();
            }
        }
    }

    private static readonly double[] SpectrumLabels = [100.0, 200.0, 500.0, 1000.0, 2000.0, 5000.0, 10000.0];

    // Zeile des Spektrums (0 = unten) zu einer Höhe im Bild und zurück; ohne berechnetes Spektrum 40 Hz … 18 kHz.
    private double SpectrumY(double hertz, AudioEditorViewModel editor)
    {
        double maximum = editor.Spectrum?.MaximumHertz ?? 18_000.0;
        double fraction = Math.Log(Math.Clamp(hertz, Spectrogram.MinimumHertz, maximum) / Spectrogram.MinimumHertz) / Math.Log(maximum / Spectrogram.MinimumHertz);
        return RulerHeight + ((1.0 - fraction) * (ActualHeight - RulerHeight));
    }

    private double HertzAt(double y, AudioEditorViewModel editor)
    {
        double maximum = editor.Spectrum?.MaximumHertz ?? 18_000.0;
        double fraction = 1.0 - Math.Clamp((y - RulerHeight) / Math.Max(1.0, ActualHeight - RulerHeight), 0.0, 1.0);
        return Spectrogram.MinimumHertz * Math.Pow(maximum / Spectrogram.MinimumHertz, fraction);
    }

    private static Color ColorOf(Brush brush, Color fallback) => brush is SolidColorBrush solid ? solid.Color : fallback;

    // Das Spektrum als Bild: je Pixelspalte die passende Spalte der Analyse, in den Farben des Displays
    // (Grund → Akzentfarbe → Schriftfarbe). Darüber die Markierung als Rahmen und eine Frequenz-Skala.
    private void DrawSpectrum(DrawingContext drawingContext, AudioEditorViewModel editor, double bodyTop, double bodyHeight, double clipRight, Brush accent, Brush label, double pixelsPerDip)
    {
        Spectrogram? spectrum = editor.Spectrum;
        int pixelWidth = (int)Math.Floor(clipRight);
        if (spectrum is { Columns: > 0 } && pixelWidth > 0)
        {
            Color low = ColorOf(Find("Brush.Display.Background"), Colors.Black);
            Color middle = ColorOf(accent, Colors.Orange);
            Color high = ColorOf(Find("Brush.Display.Text"), Colors.White);
            int[] palette = new int[256];
            for (int value = 0; value < 256; value++)
            {
                // Unter −60 dB bleibt der Grund; dann bis zur Akzentfarbe, die lautesten Stellen in der Schriftfarbe.
                double level = Math.Clamp((value - 85.0) / 170.0, 0.0, 1.0);
                Color from = level < 0.6 ? low : middle;
                Color to = level < 0.6 ? middle : high;
                double mix = level < 0.6 ? level / 0.6 : (level - 0.6) / 0.4;
                byte red = (byte)(from.R + ((to.R - from.R) * mix));
                byte green = (byte)(from.G + ((to.G - from.G) * mix));
                byte blue = (byte)(from.B + ((to.B - from.B) * mix));
                palette[value] = (255 << 24) | (red << 16) | (green << 8) | blue;
            }

            const int Rows = Spectrogram.Rows;
            int[] pixels = new int[pixelWidth * Rows];
            for (int x = 0; x < pixelWidth; x++)
            {
                double beat = editor.HorizontalOffsetBeats + ((x + 0.5) / editor.PixelsPerBeat);
                int column = (int)(editor.FileSecondsAt(beat) / spectrum.SecondsPerColumn);
                for (int row = 0; row < Rows; row++)
                {
                    pixels[((Rows - 1 - row) * pixelWidth) + x] = palette[spectrum.ValueAt(column, row)];
                }
            }

            BitmapSource image = BitmapSource.Create(pixelWidth, Rows, 96.0, 96.0, PixelFormats.Bgra32, null, pixels, pixelWidth * 4);
            image.Freeze();
            drawingContext.DrawImage(image, new Rect(0, bodyTop, pixelWidth, bodyHeight));
        }

        // Frequenz-Skala am linken Rand.
        Pen tick = new(label, 1.0);
        foreach (double hertz in SpectrumLabels)
        {
            double y = Math.Round(SpectrumY(hertz, editor)) + 0.5;
            if (y < bodyTop + 8.0 || y > bodyTop + bodyHeight - 4.0)
            {
                continue;
            }

            drawingContext.DrawLine(tick, new Point(0, y), new Point(5.0, y));
            string name = hertz >= 1000.0 ? (hertz / 1000.0).ToString("0", CultureInfo.InvariantCulture) + "k" : hertz.ToString("0", CultureInfo.InvariantCulture);
            FormattedText nameText = new(name, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, LabelTypeface, 9.5, label, pixelsPerDip);
            drawingContext.DrawText(nameText, new Point(8.0, y - (nameText.Height / 2.0)));
        }

        // Die Spur, die gerade mit dem Pinsel gemalt wird: so dick wie der Pinsel hoch ist.
        if (_brushStroke.Count > 0)
        {
            double octaveHeight = bodyHeight / Math.Log2((editor.Spectrum?.MaximumHertz ?? 18_000.0) / Spectrogram.MinimumHertz);
            double thickness = Math.Max(3.0, 2.0 * editor.BrushOctaves * octaveHeight);
            Pen brushPen = new(accent, thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            StreamGeometry trail = new();
            using (StreamGeometryContext context = trail.Open())
            {
                for (int index = 0; index < _brushStroke.Count; index++)
                {
                    Point point = new((_brushStroke[index].Beat - editor.HorizontalOffsetBeats) * editor.PixelsPerBeat, SpectrumY(_brushStroke[index].Hertz, editor));
                    if (index == 0)
                    {
                        context.BeginFigure(point, false, false);
                    }
                    else
                    {
                        context.LineTo(point, true, true);
                    }
                }

                if (_brushStroke.Count == 1)
                {
                    Point only = new((_brushStroke[0].Beat - editor.HorizontalOffsetBeats) * editor.PixelsPerBeat, SpectrumY(_brushStroke[0].Hertz, editor));
                    context.LineTo(new Point(only.X + 0.1, only.Y), true, true);
                }
            }

            trail.Freeze();
            drawingContext.PushOpacity(0.45);
            drawingContext.DrawGeometry(null, brushPen, trail);
            drawingContext.Pop();
        }

        // Markierung: über die ganze Höhe oder als Rahmen aus Zeit und Tonhöhe.
        if (editor.HasSelection)
        {
            double from = (editor.SelectionStartBeat - editor.HorizontalOffsetBeats) * editor.PixelsPerBeat;
            double to = (editor.SelectionEndBeat - editor.HorizontalOffsetBeats) * editor.PixelsPerBeat;
            double top = editor.HasFrequencySelection ? SpectrumY(editor.SelectionHighHertz, editor) : bodyTop;
            double bottom = editor.HasFrequencySelection ? SpectrumY(editor.SelectionLowHertz, editor) : bodyTop + bodyHeight;
            if (to > from && bottom > top)
            {
                Rect box = new(from, top, to - from, bottom - top);
                drawingContext.PushOpacity(0.2);
                drawingContext.DrawRectangle(accent, null, box);
                drawingContext.Pop();
                drawingContext.DrawRectangle(null, new Pen(accent, 1.5), box);
            }
        }
    }

    private static readonly string[] NoteNames = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];

    private double PitchRowHeight() => Math.Max(1.0, (ActualHeight - RulerHeight) / Math.Max(1.0, _pitchHigh - _pitchLow));

    private double PitchY(double pitch) => RulerHeight + ((_pitchHigh - pitch) * PitchRowHeight());

    // Sichtbarer Tonumfang: alle Töne (Original und Korrektur) mit etwas Luft, mindestens 14 Halbtöne. Beim Ziehen fest.
    private void UpdatePitchRange(AudioEditorViewModel editor)
    {
        if (_dragMode == DragMode.Note)
        {
            return;
        }

        IReadOnlyList<AudioPitchNote> notes = editor.PitchNotes;
        if (notes.Count == 0)
        {
            _pitchLow = 53.5;
            _pitchHigh = 67.5;
            return;
        }

        double low = Math.Floor(notes.Min(note => Math.Min(note.OriginalPitch, note.Pitch))) - 3.5;
        double high = Math.Ceiling(notes.Max(note => Math.Max(note.OriginalPitch, note.Pitch))) + 3.5;
        if (high - low < 14.0)
        {
            double middle = (high + low) / 2.0;
            low = Math.Round(middle) - 7.5;
            high = low + 15.0;
        }

        _pitchLow = low;
        _pitchHigh = high;
    }

    private int NoteAt(Point position, AudioEditorViewModel editor)
    {
        double rowHeight = PitchRowHeight();
        double barHalf = Math.Max(4.0, Math.Min(9.0, rowHeight * 0.45));
        foreach (AudioPitchNote note in editor.PitchNotes)
        {
            double left = (note.StartBeat - editor.HorizontalOffsetBeats) * editor.PixelsPerBeat;
            double right = (note.EndBeat - editor.HorizontalOffsetBeats) * editor.PixelsPerBeat;
            if (position.X >= left - 1.0 && position.X <= right + 1.0 && Math.Abs(position.Y - PitchY(note.Pitch)) <= barHalf + 2.0)
            {
                return note.Index;
            }
        }

        return -1;
    }

    // Klaviatur-Zeilen: Zeilen der schwarzen Tasten etwas dunkler, eine Linie und der Name an jedem C.
    private void DrawPitchRows(DrawingContext drawingContext, AudioEditorViewModel editor, double bodyTop, double bodyHeight, double width, Brush line, Brush label, double pixelsPerDip)
    {
        UpdatePitchRange(editor);
        double rowHeight = PitchRowHeight();
        Brush deep = Find("Brush.Display.Deep");
        Pen linePen = new(line, 1.0);
        for (int pitch = (int)Math.Ceiling(_pitchLow); pitch <= (int)Math.Floor(_pitchHigh); pitch++)
        {
            int pitchClass = ((pitch % 12) + 12) % 12;
            double top = Math.Max(bodyTop, PitchY(pitch + 0.5));
            double bottom = Math.Min(bodyTop + bodyHeight, PitchY(pitch - 0.5));
            if (bottom <= top)
            {
                continue;
            }

            if (pitchClass is 1 or 3 or 6 or 8 or 10)
            {
                drawingContext.PushOpacity(0.45);
                drawingContext.DrawRectangle(deep, null, new Rect(0, top, width, bottom - top));
                drawingContext.Pop();
            }

            if (pitchClass == 0)
            {
                double y = Math.Round(bottom) + 0.5;
                drawingContext.DrawLine(linePen, new Point(0, y), new Point(width, y));
            }

            if (pitchClass == 0 || rowHeight >= 13.0)
            {
                // C4 = MIDI 60.
                string name = NoteNames[pitchClass] + ((pitch / 12) - 1).ToString(CultureInfo.InvariantCulture);
                FormattedText nameText = new(name, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, LabelTypeface, 9.5, label, pixelsPerDip);
                if (nameText.Height <= bottom - top + 2.0)
                {
                    drawingContext.DrawText(nameText, new Point(4.0, ((top + bottom) / 2.0) - (nameText.Height / 2.0)));
                }
            }
        }
    }

    // Die Töne als Balken; unsaubere rot, korrigierte mit Umriss an der alten Stelle und der Korrektur als Zahl.
    private void DrawPitchNotes(DrawingContext drawingContext, AudioEditorViewModel editor, double bodyTop, double bodyHeight, Brush accent, Brush text, double pixelsPerDip)
    {
        double rowHeight = PitchRowHeight();
        double barHeight = Math.Max(6.0, Math.Min(16.0, rowHeight * 0.8));
        Brush warning = Find("Brush.Meter.Clip");
        IReadOnlyList<AudioPitchNote> notes = editor.PitchNotes;
        drawingContext.PushClip(new RectangleGeometry(new Rect(0, bodyTop, ActualWidth, bodyHeight)));
        foreach (AudioPitchNote note in notes)
        {
            double left = (note.StartBeat - editor.HorizontalOffsetBeats) * editor.PixelsPerBeat;
            double right = (note.EndBeat - editor.HorizontalOffsetBeats) * editor.PixelsPerBeat;
            if (right < 0.0 || left > ActualWidth)
            {
                continue;
            }

            double barWidth = Math.Max(3.0, right - left - 1.0);
            bool isShifted = Math.Abs(note.ShiftSemitones) >= 1e-4;
            if (isShifted)
            {
                // Wo der Ton vorher lag, und eine feine Verbindung zur neuen Lage.
                double originalY = PitchY(note.OriginalPitch);
                Pen ghost = new(text, 1.0) { DashStyle = new DashStyle([2.0, 2.0], 0.0) };
                drawingContext.PushOpacity(0.55);
                drawingContext.DrawRoundedRectangle(null, ghost, new Rect(left + 0.5, originalY - (barHeight / 2.0) + 0.5, barWidth, barHeight - 1.0), 3.0, 3.0);
                drawingContext.DrawLine(ghost, new Point(left + (barWidth / 2.0), originalY), new Point(left + (barWidth / 2.0), PitchY(note.Pitch)));
                drawingContext.Pop();
            }

            Brush fill = note.IsOffPitch ? warning : accent;
            double y = PitchY(note.Pitch);
            drawingContext.PushOpacity(note.Index == _dragPointIndex && _dragMode == DragMode.Note ? 1.0 : 0.85);
            drawingContext.DrawRoundedRectangle(fill, null, new Rect(left, y - (barHeight / 2.0), barWidth, barHeight), 3.0, 3.0);
            drawingContext.Pop();

            // Der feine Verlauf der Tonhöhe im Ton (Vibrato, Anschleifen) als Linie über dem Balken.
            IReadOnlyList<(double Beat, double Pitch)> curve = barWidth >= 12.0 ? editor.PitchCurveOf(note) : [];
            if (curve.Count >= 2)
            {
                StreamGeometry line = new();
                using (StreamGeometryContext context = line.Open())
                {
                    for (int index = 0; index < curve.Count; index++)
                    {
                        Point point = new((curve[index].Beat - editor.HorizontalOffsetBeats) * editor.PixelsPerBeat, PitchY(curve[index].Pitch));
                        if (index == 0)
                        {
                            context.BeginFigure(point, false, false);
                        }
                        else
                        {
                            context.LineTo(point, true, true);
                        }
                    }
                }

                line.Freeze();
                drawingContext.DrawGeometry(null, new Pen(text, 1.2), line);
            }

            // Abweichung vom Halbton in Cent (bzw. die Korrektur), wenn Platz ist.
            double cents = (note.Pitch - Math.Round(note.Pitch)) * 100.0;
            string value = isShifted
                ? (note.ShiftSemitones > 0 ? "+" : string.Empty) + note.ShiftSemitones.ToString("0.##", CultureInfo.CurrentUICulture)
                : Math.Abs(cents) >= 5.0 ? (cents > 0 ? "+" : string.Empty) + cents.ToString("0", CultureInfo.CurrentUICulture) + " ct" : string.Empty;
            if (value.Length > 0)
            {
                FormattedText valueText = new(value, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, LabelTypeface, 9.5, fill, pixelsPerDip);
                if (valueText.Width <= barWidth + 24.0)
                {
                    drawingContext.DrawText(valueText, new Point(left, Math.Max(bodyTop, y - (barHeight / 2.0) - valueText.Height - 1.0)));
                }
            }
        }

        drawingContext.Pop();
    }

    private void DrawTiming(DrawingContext drawingContext, AudioEditorViewModel editor, AudioClipEditorViewModel clip, double bodyTop, double bodyHeight, Brush accent, Brush label)
    {
        double pixelsPerBeat = editor.PixelsPerBeat;
        double offset = editor.HorizontalOffsetBeats;
        double width = ActualWidth;

        // Gedehnte Abschnitte warm, gestauchte kühl getönt.
        Brush cool = TryFindResource("Brush.Track.Blue") as Brush ?? label;
        double previousBeat = 0.0;
        for (int index = 0; index <= clip.WarpMarkers.Count; index++)
        {
            double nextBeat = index < clip.WarpMarkers.Count ? clip.WarpMarkers[index].Beat : editor.LengthBeats;
            double stretch = index < clip.WarpMarkers.Count ? clip.StretchAt((previousBeat + nextBeat) / 2.0) : 1.0;
            if (Math.Abs(stretch - 1.0) > 0.03)
            {
                double from = Math.Max(0.0, (previousBeat - offset) * pixelsPerBeat);
                double to = Math.Min(width, (nextBeat - offset) * pixelsPerBeat);
                if (to > from)
                {
                    drawingContext.PushOpacity(0.16);
                    drawingContext.DrawRectangle(stretch > 1.0 ? accent : cool, null, new Rect(from, bodyTop, to - from, bodyHeight));
                    drawingContext.Pop();
                }
            }

            previousBeat = nextBeat;
        }

        // Anschläge: kleine Dreiecke oben.
        foreach (double beat in editor.TransientBeats)
        {
            double x = (beat - offset) * pixelsPerBeat;
            if (x < -6.0 || x > width + 6.0)
            {
                continue;
            }

            StreamGeometry triangle = new();
            using (StreamGeometryContext context = triangle.Open())
            {
                context.BeginFigure(new Point(x - 4.0, bodyTop + 1.0), true, true);
                context.LineTo(new Point(x + 4.0, bodyTop + 1.0), false, false);
                context.LineTo(new Point(x, bodyTop + 8.0), false, false);
            }

            triangle.Freeze();
            drawingContext.DrawGeometry(label, null, triangle);
        }

        // Warp-Marker: Linie über die ganze Höhe und ein Griff oben.
        Pen markerPen = new(accent, 1.5);
        for (int index = 0; index < clip.WarpMarkers.Count; index++)
        {
            double x = Math.Round((clip.WarpMarkers[index].Beat - offset) * pixelsPerBeat);
            if (x < -8.0 || x > width + 8.0)
            {
                continue;
            }

            drawingContext.DrawLine(markerPen, new Point(x, bodyTop), new Point(x, bodyTop + bodyHeight));
            drawingContext.DrawRoundedRectangle(accent, null, new Rect(x - 6.0, bodyTop, 12.0, 11.0), 2.0, 2.0);
        }
    }

    // Höhe eines dB-Werts der Pegelkurve im Bild (oben = lauteste Anhebung).
    private double EnvelopeY(double decibels)
    {
        double bodyHeight = Math.Max(1.0, ActualHeight - RulerHeight - 16.0);
        double fraction = (Math.Clamp(decibels, AF.Mixer.Model.GainEnvelope.MinimumDecibels, AF.Mixer.Model.GainEnvelope.MaximumDecibels) - AF.Mixer.Model.GainEnvelope.MinimumDecibels)
            / (AF.Mixer.Model.GainEnvelope.MaximumDecibels - AF.Mixer.Model.GainEnvelope.MinimumDecibels);
        return RulerHeight + 8.0 + ((1.0 - fraction) * bodyHeight);
    }

    private double EnvelopeDecibelsAtY(double y)
    {
        double bodyHeight = Math.Max(1.0, ActualHeight - RulerHeight - 16.0);
        double fraction = 1.0 - Math.Clamp((y - RulerHeight - 8.0) / bodyHeight, 0.0, 1.0);
        return AF.Mixer.Model.GainEnvelope.MinimumDecibels + (fraction * (AF.Mixer.Model.GainEnvelope.MaximumDecibels - AF.Mixer.Model.GainEnvelope.MinimumDecibels));
    }

    // Punkt der Pegelkurve unter der Maus (−1: keiner).
    private int PointAt(Point position, AudioEditorViewModel editor, AudioClipEditorViewModel clip)
    {
        for (int index = 0; index < clip.GainPoints.Count; index++)
        {
            double x = (clip.GainPoints[index].Beat - editor.HorizontalOffsetBeats) * editor.PixelsPerBeat;
            if (Math.Abs(position.X - x) <= 7.0 && Math.Abs(position.Y - EnvelopeY(clip.GainPoints[index].Decibels)) <= 7.0)
            {
                return index;
            }
        }

        return -1;
    }

    private void DrawEnvelope(DrawingContext drawingContext, AudioEditorViewModel editor, AudioClipEditorViewModel clip, double bodyTop, double bodyHeight, double clipRight,
        Brush accent, Brush label, bool isActive, double pixelsPerDip)
    {
        double pixelsPerBeat = editor.PixelsPerBeat;
        double offset = editor.HorizontalOffsetBeats;
        if (isActive)
        {
            // 0 dB als feine Bezugslinie mit Beschriftung.
            double zeroY = Math.Round(EnvelopeY(0.0)) + 0.5;
            drawingContext.PushOpacity(0.6);
            drawingContext.DrawLine(new Pen(label, 1.0) { DashStyle = new DashStyle([2.0, 4.0], 0.0) }, new Point(0, zeroY), new Point(clipRight, zeroY));
            drawingContext.Pop();
            FormattedText zeroText = new("0 dB", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, LabelTypeface, 9.5, label, pixelsPerDip);
            drawingContext.DrawText(zeroText, new Point(4.0, zeroY - zeroText.Height - 1.0));
        }

        StreamGeometry curve = new();
        using (StreamGeometryContext context = curve.Open())
        {
            context.BeginFigure(new Point(0, EnvelopeY(clip.EnvelopeDecibelsAt(offset))), false, false);
            foreach (AF.Mixer.Model.GainPoint point in clip.GainPoints)
            {
                double x = (point.Beat - offset) * pixelsPerBeat;
                if (x > 0.0 && x < clipRight)
                {
                    context.LineTo(new Point(x, EnvelopeY(point.Decibels)), true, true);
                }
            }

            context.LineTo(new Point(clipRight, EnvelopeY(clip.EnvelopeDecibelsAt(offset + (clipRight / pixelsPerBeat)))), true, true);
        }

        curve.Freeze();
        Pen curvePen = new(accent, isActive ? 2.0 : 1.0);
        drawingContext.DrawGeometry(null, curvePen, curve);
        if (!isActive)
        {
            return;
        }

        // Unter der Maus: ein gefüllter Punkt dort, wo ein Klick einen neuen Punkt setzt.
        if (_hoverPoint is Point hover && _dragMode == DragMode.None && hover.X >= -6.0 && hover.X <= clipRight + 6.0)
        {
            drawingContext.DrawEllipse(accent, null, hover, 4.5, 4.5);
        }

        Brush pointFill = Find("Brush.Display.Background");
        for (int index = 0; index < clip.GainPoints.Count; index++)
        {
            AF.Mixer.Model.GainPoint point = clip.GainPoints[index];
            double x = (point.Beat - offset) * pixelsPerBeat;
            if (x < -6.0 || x > clipRight + 6.0)
            {
                continue;
            }

            double y = EnvelopeY(point.Decibels);
            drawingContext.DrawEllipse(index == _dragPointIndex ? accent : pointFill, curvePen, new Point(x, y), 4.5, 4.5);
            if (index == _dragPointIndex)
            {
                string value = (point.Decibels >= 0 ? "+" : string.Empty) + point.Decibels.ToString("0.0", CultureInfo.CurrentUICulture) + " dB";
                FormattedText valueText = new(value, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, LabelTypeface, 10.0, accent, pixelsPerDip);
                drawingContext.DrawText(valueText, new Point(Math.Min(x + 8.0, clipRight - valueText.Width - 2.0), Math.Max(bodyTop + 2.0, y - valueText.Height - 4.0)));
            }
        }
    }

    private void DrawGrid(DrawingContext drawingContext, AudioEditorViewModel editor, double width, double height, Brush line, Brush label, double pixelsPerDip)
    {
        double pixelsPerBeat = editor.PixelsPerBeat;
        double offset = editor.HorizontalOffsetBeats;
        int beatsPerBar = Math.Max(1, editor.BeatsPerBar);
        double clipStart = editor.ClipStartBeat;
        // Linien liegen auf den Schlägen des Stücks; bei kleinem Maßstab nur noch auf den Takten (oder jedem n-ten).
        double step = pixelsPerBeat >= 14.0 ? 1.0 : beatsPerBar;
        while (step * pixelsPerBeat < 14.0)
        {
            step *= 2.0;
        }

        double labelEvery = beatsPerBar;
        while (labelEvery * pixelsPerBeat < 44.0)
        {
            labelEvery *= 2.0;
        }

        Pen strong = new(line, 1.0);
        double firstAbsolute = Math.Ceiling((clipStart + offset) / step) * step;
        for (double absolute = firstAbsolute; (absolute - clipStart - offset) * pixelsPerBeat <= width; absolute += step)
        {
            double x = Math.Round((absolute - clipStart - offset) * pixelsPerBeat) + 0.5;
            bool isBar = Math.Abs(absolute / beatsPerBar - Math.Round(absolute / beatsPerBar)) < 1e-6;
            drawingContext.PushOpacity(isBar ? 1.0 : 0.5);
            drawingContext.DrawLine(strong, new Point(x, isBar ? 0.0 : RulerHeight - 6.0), new Point(x, height));
            drawingContext.Pop();
            if (isBar && Math.Abs(absolute / labelEvery - Math.Round(absolute / labelEvery)) < 1e-6)
            {
                int bar = (int)Math.Round(absolute / beatsPerBar) + 1;
                FormattedText text = new(bar.ToString(CultureInfo.CurrentUICulture), CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, LabelTypeface, 10.0, label, pixelsPerDip);
                drawingContext.DrawText(text, new Point(x + 4.0, 4.0));
            }
        }

        drawingContext.DrawLine(strong, new Point(0, RulerHeight - 0.5), new Point(width, RulerHeight - 0.5));
    }

    private void DrawFades(DrawingContext drawingContext, AudioEditorViewModel editor, AudioClipEditorViewModel clip, double bodyTop, double bodyHeight, Brush accent)
    {
        double pixelsPerBeat = editor.PixelsPerBeat;
        double offset = editor.HorizontalOffsetBeats;
        Pen curvePen = new(accent, 1.5);
        Brush handleFill = Find("Brush.Display.Background");
        foreach (bool isFadeIn in new[] { true, false })
        {
            double fadeBeats = isFadeIn ? clip.FadeInBeats : clip.FadeOutBeats;
            double edgeBeat = isFadeIn ? 0.0 : editor.LengthBeats;
            double innerBeat = isFadeIn ? fadeBeats : editor.LengthBeats - fadeBeats;
            double innerX = (innerBeat - offset) * pixelsPerBeat;
            if (fadeBeats > 0.0)
            {
                // Kurve der Blende: unten = still, oben = voll.
                StreamGeometry curve = new();
                using (StreamGeometryContext context = curve.Open())
                {
                    const int Steps = 24;
                    for (int step = 0; step <= Steps; step++)
                    {
                        double beat = edgeBeat + ((innerBeat - edgeBeat) * step / Steps);
                        double gain = editor.FadeGainAt(beat);
                        Point point = new((beat - offset) * pixelsPerBeat, bodyTop + 4.0 + ((1.0 - gain) * (bodyHeight - 8.0)));
                        if (step == 0)
                        {
                            context.BeginFigure(point, false, false);
                        }
                        else
                        {
                            context.LineTo(point, true, true);
                        }
                    }
                }

                curve.Freeze();
                drawingContext.DrawGeometry(null, curvePen, curve);
            }

            // Griff oben: ein Dreieck in der Ecke der Blende, das in den Clip zeigt; nach innen ziehen macht die Blende
            // länger. Gefüllt in der Akzentfarbe, solange es gezogen wird.
            double direction = isFadeIn ? 1.0 : -1.0;
            double top = bodyTop + 1.0;
            StreamGeometry triangle = new();
            using (StreamGeometryContext context = triangle.Open())
            {
                context.BeginFigure(new Point(innerX, top), true, true);
                context.LineTo(new Point(innerX + (direction * FadeHandleSize), top), true, true);
                context.LineTo(new Point(innerX, top + FadeHandleSize), true, true);
            }

            triangle.Freeze();
            bool isDragged = _dragMode == (isFadeIn ? DragMode.FadeIn : DragMode.FadeOut);
            drawingContext.DrawGeometry(isDragged ? accent : handleFill, curvePen, triangle);
        }
    }
}
