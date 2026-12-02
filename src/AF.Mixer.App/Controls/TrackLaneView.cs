using System.Collections;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Spur-Lane im Arrangement: Raster, Clips in Spurfarbe und eine Vorschau der Noten im Clip.
/// Bearbeitung: Klick wählt, Ziehen verschiebt, Ziehen am rechten Rand ändert die Länge (Alt = ohne Raster),
/// Doppelklick öffnet den Clip im Piano-Roll bzw. legt auf leerer Fläche einen neuen Clip an (nicht auf Audiospuren),
/// Rechtsklick löscht. Audio-Clips zeigen ihre Wellenform und die Blenden; überlappende Audio-Clips zeigen ihre
/// Überblendung mit Griffen (siehe TrackLaneView.Crossfades.cs).
/// DataContext ist die <see cref="TrackViewModel"/>.
/// </summary>
public sealed partial class TrackLaneView : TimelineElementBase
{
    /// <summary>Arrangement (Auswahl, Raster, Befehle).</summary>
    public static readonly DependencyProperty ArrangementProperty = DependencyProperty.Register(
        nameof(Arrangement), typeof(ArrangementViewModel), typeof(TrackLaneView), new PropertyMetadata(null, OnArrangementChanged));

    /// <summary>Rahmen eines ausgewählten Clips.</summary>
    public static readonly DependencyProperty SelectedClipBorderBrushProperty = DependencyProperty.Register(
        nameof(SelectedClipBorderBrush), typeof(Brush), typeof(TrackLaneView),
        new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Breite der Greifzone am rechten Clip-Rand in Pixeln.</summary>
    public static readonly DependencyProperty ResizeHandleWidthProperty = DependencyProperty.Register(
        nameof(ResizeHandleWidth), typeof(double), typeof(TrackLaneView), new PropertyMetadata(8.0));

    /// <summary>Clips der Spur (<see cref="ClipViewModel"/>).</summary>
    public static readonly DependencyProperty ClipsProperty = DependencyProperty.Register(
        nameof(Clips), typeof(IEnumerable), typeof(TrackLaneView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnClipsChanged));

    /// <summary>Spurfarbe.</summary>
    public static readonly DependencyProperty TrackBrushProperty = DependencyProperty.Register(
        nameof(TrackBrush), typeof(Brush), typeof(TrackLaneView),
        new FrameworkPropertyMetadata(Brushes.SteelBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Hinweis auf leerer Spur (Einstieg); leer = keiner.</summary>
    public static readonly DependencyProperty EmptyHintTextProperty = DependencyProperty.Register(
        nameof(EmptyHintText), typeof(string), typeof(TrackLaneView),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Innenabstand der Clips zur Lane-Kante (oben und unten).</summary>
    public static readonly DependencyProperty ClipVerticalInsetProperty = DependencyProperty.Register(
        nameof(ClipVerticalInset), typeof(double), typeof(TrackLaneView),
        new FrameworkPropertyMetadata(8.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double ClipHeaderHeight = 17.0;
    private const double ClipBodyOpacity = 0.14;
    private const double ClipBorderOpacity = 0.9;
    private const double PeakFillOpacity = 0.42;
    private const double MinimumNoteOpacity = 0.35;
    private const int VelocitySteps = 8;
    private const double GripWidth = 4.0;
    private const double GripInset = 2.0;
    private const double GripMaximumHeight = 22.0;
    private const double SelectedClipBorderThickness = 2.0;
    private const double MinimumDragDistancePixels = 3.0;

    private ClipViewModel? _draggedClip;
    private ClipDragMode _dragMode;
    private double _dragStartBeat;
    private double _dragStartPixelX;
    private double _dragStartPixelY;
    private double _dragOriginStartBeat;
    private double _dragOriginLengthBeats;
    private bool _hasDragMoved;
    private AF.Mixer.Model.MidiClipDefinition? _dragOriginDefinition;
    private ClipViewModel? _hoveredClip;

    /// <summary>Erzeugt die Lane.</summary>
    public TrackLaneView()
    {
        Focusable = true;
        FocusVisualStyle = null;
    }

    private enum ClipDragMode
    {
        None,
        Move,
        Resize,
        TrimStart,
    }

    /// <summary>Arrangement (Auswahl, Raster, Befehle).</summary>
    public ArrangementViewModel? Arrangement
    {
        get => (ArrangementViewModel?)GetValue(ArrangementProperty);
        set => SetValue(ArrangementProperty, value);
    }

    /// <summary>Rahmen eines ausgewählten Clips.</summary>
    public Brush SelectedClipBorderBrush
    {
        get => (Brush)GetValue(SelectedClipBorderBrushProperty);
        set => SetValue(SelectedClipBorderBrushProperty, value);
    }

    /// <summary>Breite der Greifzone am rechten Clip-Rand.</summary>
    public double ResizeHandleWidth
    {
        get => (double)GetValue(ResizeHandleWidthProperty);
        set => SetValue(ResizeHandleWidthProperty, value);
    }

    private TrackViewModel? Track => DataContext as TrackViewModel;

    /// <summary>Clips der Spur.</summary>
    public IEnumerable? Clips
    {
        get => (IEnumerable?)GetValue(ClipsProperty);
        set => SetValue(ClipsProperty, value);
    }

    /// <summary>Spurfarbe.</summary>
    public Brush TrackBrush
    {
        get => (Brush)GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    /// <summary>Hinweis auf leerer Spur.</summary>
    public string EmptyHintText
    {
        get => (string)GetValue(EmptyHintTextProperty);
        set => SetValue(EmptyHintTextProperty, value);
    }

    /// <summary>Innenabstand der Clips.</summary>
    public double ClipVerticalInset
    {
        get => (double)GetValue(ClipVerticalInsetProperty);
        set => SetValue(ClipVerticalInsetProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        double laneWidth = ActualWidth;
        double laneHeight = ActualHeight;
        drawingContext.DrawRectangle(Background, null, new Rect(0, 0, laneWidth, laneHeight));
        drawingContext.PushClip(new RectangleGeometry(new Rect(0, 0, laneWidth, laneHeight)));
        DrawBeatGrid(drawingContext, 0, laneHeight);

        if (Clips is not null)
        {
            Brush clipFillBrush = WithOpacity(TrackBrush, ClipBodyOpacity);
            Brush clipBorderBrush = WithOpacity(TrackBrush, ClipBorderOpacity);
            Pen clipBorderPen = CreateFrozenPen(clipBorderBrush, 1.0);
            Pen selectedClipBorderPen = CreateFrozenPen(SelectedClipBorderBrush, SelectedClipBorderThickness);
            foreach (ClipViewModel clip in Clips.OfType<ClipViewModel>())
            {
                DrawClip(drawingContext, clip, clipFillBrush, clip.IsSelected ? selectedClipBorderPen : clipBorderPen, laneHeight);
            }

            DrawCrossfades(drawingContext, laneWidth, laneHeight);
        }

        if (!string.IsNullOrEmpty(EmptyHintText))
        {
            // Gestrichelte Aufnahmefläche mit Hinweis (Einstieg, leere Audiospur).
            Rect hintArea = new(12, ClipVerticalInset, Math.Max(1, laneWidth - 24), Math.Max(1, laneHeight - (2 * ClipVerticalInset)));
            Pen dashedPen = new(WithOpacity(TrackBrush, 0.6), 1.0) { DashStyle = DashStyles.Dash };
            dashedPen.Freeze();
            drawingContext.DrawRoundedRectangle(WithOpacity(TrackBrush, BlockFillOpacity / 2), dashedPen, hintArea, BlockCornerRadius, BlockCornerRadius);
            FormattedText hintLabel = CreateLabel(EmptyHintText, TextBrush, LabelFontSize * 1.15, FontWeights.SemiBold);
            hintLabel.MaxTextWidth = Math.Max(1, hintArea.Width - 16);
            hintLabel.MaxLineCount = 1;
            hintLabel.Trimming = TextTrimming.CharacterEllipsis;
            drawingContext.DrawText(hintLabel, new Point(hintArea.Left + 12, hintArea.Top + ((hintArea.Height - hintLabel.Height) / 2)));
        }

        DrawClipDropState(drawingContext, laneWidth, laneHeight);
        drawingContext.Pop();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs mouseButtonEventArguments)
    {
        base.OnMouseLeftButtonDown(mouseButtonEventArguments);
        Focus();
        if (Track is not { } track || Arrangement is not { } arrangement)
        {
            return;
        }

        if (TryBeginCrossfadeInteraction(mouseButtonEventArguments, track))
        {
            return;
        }

        Point mousePosition = mouseButtonEventArguments.GetPosition(this);
        ClipViewModel? clipUnderMouse = FindClipAt(mousePosition);
        double mouseBeat = PixelToBeat(mousePosition.X);
        mouseButtonEventArguments.Handled = true;

        if (mouseButtonEventArguments.ClickCount == 2 && clipUnderMouse is null && track.IsAudioTrack)
        {
            // Audiospuren: keine leeren MIDI-Clips – Aufnahme oder Loops aus dem Browser füllen sie.
            arrangement.SelectTrack(track);
            return;
        }

        if (mouseButtonEventArguments.ClickCount == 2)
        {
            ClipViewModel clipToOpen = clipUnderMouse ?? CreateClipAt(track, arrangement, mouseBeat);
            arrangement.OpenClipCommand.Execute(clipToOpen);
            return;
        }

        if (clipUnderMouse is null)
        {
            arrangement.SelectClip(null);
            arrangement.SelectTrack(track);
            return;
        }

        arrangement.SelectClip(clipUnderMouse);
        _draggedClip = clipUnderMouse;
        _dragMode = EdgeHandleAt(clipUnderMouse, mousePosition.X);
        _dragOriginDefinition = clipUnderMouse.Definition.Clone();
        _dragStartBeat = mouseBeat;
        _dragStartPixelX = mousePosition.X;
        _dragStartPixelY = mousePosition.Y;
        _dragOriginStartBeat = clipUnderMouse.StartBeat;
        _dragOriginLengthBeats = clipUnderMouse.LengthBeats;
        _hasDragMoved = false;
        track.BeginClipEdit();
        CaptureMouse();
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs mouseEventArguments)
    {
        base.OnMouseMove(mouseEventArguments);
        Point mousePosition = mouseEventArguments.GetPosition(this);
        if (IsCrossfadeDragActive && Track is { } crossfadeTrack)
        {
            UpdateCrossfadeDrag(mousePosition, crossfadeTrack);
            return;
        }

        if (_draggedClip is null || Track is not { } track || Arrangement is not { } arrangement)
        {
            if (!UpdateCrossfadeHover(mousePosition))
            {
                UpdateHoverCursor(mousePosition);
            }

            return;
        }

        // Auch eine rein senkrechte Bewegung beginnt das Ziehen (Clip auf eine andere Spur) – aber nur beim Verschieben.
        bool hasMovedSideways = Math.Abs(mousePosition.X - _dragStartPixelX) >= MinimumDragDistancePixels;
        bool hasLeftLane = _dragMode == ClipDragMode.Move && (mousePosition.Y < 0 || mousePosition.Y > ActualHeight) && Math.Abs(mousePosition.Y - _dragStartPixelY) >= MinimumDragDistancePixels;
        if (!_hasDragMoved && !hasMovedSideways && !hasLeftLane)
        {
            return;
        }

        _hasDragMoved = true;
        bool isSnapEnabled = (Keyboard.Modifiers & ModifierKeys.Alt) == 0;
        double snapBeats = isSnapEnabled ? arrangement.ClipSnapBeats : 0.0;
        double deltaBeats = PixelToBeat(mousePosition.X) - _dragStartBeat;
        if (_dragMode == ClipDragMode.Move)
        {
            UpdateMoveDrag(mouseEventArguments, track, arrangement, EditGrid.SnapToNearest(_dragOriginStartBeat + deltaBeats, snapBeats));
        }
        else if (_dragMode == ClipDragMode.TrimStart && _dragOriginDefinition is { } origin)
        {
            track.TrimClipStart(_draggedClip, origin, EditGrid.SnapToNearest(_dragOriginStartBeat + deltaBeats, snapBeats));
        }
        else
        {
            double requestedEndBeat = EditGrid.SnapToNearest(_dragOriginStartBeat + _dragOriginLengthBeats + deltaBeats, snapBeats);
            double minimumLength = isSnapEnabled ? Math.Min(snapBeats, _dragOriginLengthBeats) : ClipViewModel.MinimumLengthBeats;
            track.ResizeClip(_draggedClip, Math.Max(minimumLength, requestedEndBeat - _dragOriginStartBeat));
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs mouseButtonEventArguments)
    {
        base.OnMouseLeftButtonUp(mouseButtonEventArguments);
        if (_draggedClip is not null || IsCrossfadeDragActive)
        {
            ReleaseMouseCapture();
            mouseButtonEventArguments.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(MouseEventArgs mouseEventArguments)
    {
        base.OnLostMouseCapture(mouseEventArguments);
        CompleteDrag();
    }

    /// <inheritdoc />
    protected override void OnMouseRightButtonDown(MouseButtonEventArgs mouseButtonEventArguments)
    {
        base.OnMouseRightButtonDown(mouseButtonEventArguments);
        if (_draggedClip is not null || IsCrossfadeDragActive || Track is null)
        {
            return;
        }

        if (TryOpenCrossfadeMenu(mouseButtonEventArguments, Track))
        {
            return;
        }

        // Rechtsklick auf einen Clip: der Clip wird gewählt und sein Kontextmenü (im Stil der Anwendung) öffnet sich.
        ClipViewModel? clipUnderMouse = FindClipAt(mouseButtonEventArguments.GetPosition(this));
        if (clipUnderMouse is not null && Window.GetWindow(this)?.DataContext is MainViewModel main)
        {
            Arrangement?.SelectClip(clipUnderMouse);
            System.Windows.Controls.ContextMenu menu = new()
            {
                ItemsSource = main.BuildClipMenu(clipUnderMouse),
                PlacementTarget = this,
                Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint,
            };
            if (TryFindResource("ContextMenu.Bound") is Style menuStyle)
            {
                menu.Style = menuStyle;
            }

            menu.IsOpen = true;
            mouseButtonEventArguments.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs keyEventArguments)
    {
        base.OnKeyDown(keyEventArguments);
        if (keyEventArguments.Key is Key.LeftCtrl or Key.RightCtrl)
        {
            RefreshMoveDragForModifiers();
        }

        if (keyEventArguments.Key == Key.Escape && IsCrossfadeDragActive)
        {
            EndCrossfadeDrag(isCommitted: false);
            ReleaseMouseCapture();
            keyEventArguments.Handled = true;
        }

        if (keyEventArguments.Key == Key.Escape && _draggedClip is not null)
        {
            ClearBrowserDropHint();
            SetLauncherDropSlot(null);
            Arrangement?.EndClipDrag();
            _draggedClip = null;
            _dragMode = ClipDragMode.None;
            _dragOriginDefinition = null;
            Track?.CancelClipEdit();
            ReleaseMouseCapture();
            keyEventArguments.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnKeyUp(KeyEventArgs keyEventArguments)
    {
        base.OnKeyUp(keyEventArguments);
        if (keyEventArguments.Key is Key.LeftCtrl or Key.RightCtrl)
        {
            RefreshMoveDragForModifiers();
        }
    }

    // Strg während des Ziehens gedrückt oder losgelassen: Kopieren/Verschieben wechselt sofort, auch ohne Mausbewegung.
    private void RefreshMoveDragForModifiers()
    {
        if (_draggedClip is not null && _dragMode == ClipDragMode.Move && _hasDragMoved && Track is { } track && Arrangement is { } arrangement)
        {
            Point position = Mouse.GetPosition(this);
            bool isSnapEnabled = (Keyboard.Modifiers & ModifierKeys.Alt) == 0;
            double start = EditGrid.SnapToNearest(_dragOriginStartBeat + PixelToBeat(position.X) - _dragStartBeat, isSnapEnabled ? arrangement.ClipSnapBeats : 0.0);
            UpdateMoveDrag(null, track, arrangement, start);
        }
    }

    // Verschieben: in der eigenen Spur wie bisher. Sobald die Maus über einer anderen Spur ist oder Strg gedrückt wird,
    // bleibt der Clip an seinem Platz und die Spuren zeigen, wo er abgelegt werden kann (ClipDrag des Arrangements).
    private void UpdateMoveDrag(MouseEventArgs? mouseEventArguments, TrackViewModel track, ArrangementViewModel arrangement, double snappedStartBeat)
    {
        if (_draggedClip is not { } clip)
        {
            return;
        }

        TrackLaneView? laneUnderMouse = LaneUnderMouse(mouseEventArguments);
        bool isCopy = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        bool isOverOtherLane = laneUnderMouse is not null && !ReferenceEquals(laneUnderMouse, this);
        if (!isCopy && !isOverOtherLane && laneUnderMouse is not null)
        {
            ClearBrowserDropHint();
            SetLauncherDropSlot(null);
            arrangement.EndClipDrag();
            track.MoveClip(clip, snappedStartBeat);
            Cursor = Cursors.SizeAll;
            return;
        }

        track.MoveClip(clip, _dragOriginStartBeat);
        TrackViewModel? target = laneUnderMouse?.Track;
        arrangement.UpdateClipDrag(clip, target, snappedStartBeat, isCopy);

        // Über dem Browser: Der Clip lässt sich dort als Loop speichern (Loops-Reiter) oder als Datei exportieren (Datei-Reiter).
        bool isOverBrowser = false;
        if (laneUnderMouse is null && Window.GetWindow(this) is { } window)
        {
            (BrowserViewModel Browser, FileEntryViewModel? Entry)? zone = Services.BrowserDropZone.Find(window, mouseEventArguments?.GetPosition(window) ?? Mouse.GetPosition(window));
            isOverBrowser = zone is { } found && found.Browser.UpdateClipDropHover(clip, found.Entry);
        }

        if (!isOverBrowser)
        {
            ClearBrowserDropHint();
        }

        // Über einem Slot des Clip-Launchers: Der Clip lässt sich dort ablegen (als Kopie), wenn die Spur des Slots
        // dieselbe Art hat.
        AF.Mixer.ViewModels.Launcher.LauncherSlotViewModel? slot = laneUnderMouse is null && !isOverBrowser && Window.GetWindow(this) is { } slotWindow
            ? Services.LauncherDropZone.Find(slotWindow, mouseEventArguments?.GetPosition(slotWindow) ?? Mouse.GetPosition(slotWindow))
            : null;
        bool isOverSlot = slot is not null && AF.Mixer.ViewModels.Launcher.ClipLauncherViewModel.CanReceive(slot, clip.Definition);
        SetLauncherDropSlot(isOverSlot ? slot : null);

        Cursor = isOverBrowser || isOverSlot ? Cursors.Hand
            : target is null || !target.CanReceiveClip(clip) ? Cursors.No
            : Cursors.SizeAll;
    }

    private AF.Mixer.ViewModels.Launcher.LauncherSlotViewModel? _launcherDropSlot;

    private void SetLauncherDropSlot(AF.Mixer.ViewModels.Launcher.LauncherSlotViewModel? slot)
    {
        if (ReferenceEquals(_launcherDropSlot, slot))
        {
            return;
        }

        if (_launcherDropSlot is not null)
        {
            _launcherDropSlot.IsDropTarget = false;
        }

        _launcherDropSlot = slot;
        if (slot is not null)
        {
            slot.IsDropTarget = true;
        }
    }

    private void ClearBrowserDropHint() => (Window.GetWindow(this)?.DataContext as MainViewModel)?.Browser.ClearDropHint();

    // Die Spur-Lane unter dem Mauszeiger (die Maus ist von dieser Lane gefangen, deshalb über das Fenster gesucht).
    private TrackLaneView? LaneUnderMouse(MouseEventArgs? mouseEventArguments)
    {
        if (Window.GetWindow(this) is not { } window)
        {
            return this;
        }

        Point position = mouseEventArguments?.GetPosition(window) ?? Mouse.GetPosition(window);
        for (DependencyObject? current = window.InputHitTest(position) as DependencyObject; current is not null;
             current = current is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(current) : LogicalTreeHelper.GetParent(current))
        {
            if (current is TrackLaneView lane)
            {
                return lane;
            }
        }

        return null;
    }

    private static void OnArrangementChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs changeArguments)
    {
        TrackLaneView lane = (TrackLaneView)dependencyObject;
        if (changeArguments.OldValue is ArrangementViewModel previous)
        {
            previous.ClipDragChanged -= lane.OnClipDragChanged;
        }

        if (changeArguments.NewValue is ArrangementViewModel current)
        {
            current.ClipDragChanged += lane.OnClipDragChanged;
        }
    }

    private void OnClipDragChanged(object? sender, EventArgs eventArguments) => InvalidateVisual();

    /// <summary>Schlag an einer x-Position dieser Fläche (für das Ablegen aus dem Browser).</summary>
    public double BeatAtPixel(double pixelPosition) => PixelToBeat(pixelPosition);

    // Während ein Clip über die Spuren gezogen wird: Spuren, die ihn aufnehmen können, sind leicht in der Akzentfarbe
    // getönt; die Spur unter der Maus ist kräftig umrandet und zeigt den Clip als Vorschau an der Zielstelle (mit „+“
    // beim Kopieren); Spuren der falschen Art sind abgedunkelt und schraffiert.
    private void DrawClipDropState(DrawingContext drawingContext, double laneWidth, double laneHeight)
    {
        if (Track is not { } track || Arrangement is not { } arrangement)
        {
            return;
        }

        // Ein Loop aus dem Browser erscheint genauso wie ein gezogener Clip: als Phantom-Clip auf der Audiospur unter der Maus.
        ClipDragState? drag = arrangement.ClipDrag;
        LoopDragState? loop = arrangement.LoopDrag;
        if (drag is null && loop is null)
        {
            return;
        }

        Rect lane = new(0, 0, laneWidth, laneHeight);
        Brush accent = TryFindResource("Brush.Accent") as Brush ?? Brushes.Orange;
        switch (drag is not null ? arrangement.DropKindFor(track) : arrangement.LoopDropKindFor(track))
        {
            case ClipDropKind.Possible:
                drawingContext.DrawRectangle(WithOpacity(accent, 0.07), null, lane);
                drawingContext.DrawRectangle(null, CreateFrozenPen(WithOpacity(accent, 0.45), 1.0), new Rect(0.5, 0.5, Math.Max(1, laneWidth - 1), Math.Max(1, laneHeight - 1)));
                break;
            case ClipDropKind.Target:
                drawingContext.DrawRectangle(WithOpacity(accent, 0.16), null, lane);
                drawingContext.DrawRectangle(null, CreateFrozenPen(accent, 2.0), new Rect(1, 1, Math.Max(1, laneWidth - 2), Math.Max(1, laneHeight - 2)));
                if (drag is not null)
                {
                    DrawDropPreview(drawingContext, drag.StartBeat, drag.Clip.LengthBeats, (drag.IsCopy ? "+ " : string.Empty) + drag.Clip.Name, accent, laneHeight);
                }
                else if (loop is not null)
                {
                    DrawDropPreview(drawingContext, loop.StartBeat, loop.LengthBeats, "+ " + loop.Name, accent, laneHeight);
                    if (!track.IsAudioTrack)
                    {
                        DrawPhantomNotes(drawingContext, loop, laneHeight);
                    }
                }

                break;
            case ClipDropKind.Forbidden:
                drawingContext.DrawRectangle(TryFindResource("Brush.Scrim") as Brush ?? WithOpacity(Brushes.Black, 0.5), null, lane);
                Pen hatch = CreateFrozenPen(WithOpacity(TextBrush, 0.22), 1.0);
                for (double x = -laneHeight; x < laneWidth; x += 14)
                {
                    drawingContext.DrawLine(hatch, new Point(x, laneHeight), new Point(x + laneHeight, 0));
                }

                break;
        }
    }

    // Vorschau des Clips an der Zielstelle: Umriss in der Farbe dieser Spur, Name in der Kopfleiste, „+“ beim Kopieren.
    private void DrawDropPreview(DrawingContext drawingContext, double startBeat, double lengthBeats, string text, Brush accent, double laneHeight)
    {
        double left = BeatToPixel(startBeat);
        double right = BeatToPixel(startBeat + lengthBeats);
        Rect preview = new(left + 0.5, ClipVerticalInset + 0.5, Math.Max(2, right - left - 1), Math.Max(2, laneHeight - (2 * ClipVerticalInset) - 1));
        Pen outline = new(accent, 1.5) { DashStyle = DashStyles.Dash };
        outline.Freeze();
        drawingContext.DrawRoundedRectangle(WithOpacity(TrackBrush, 0.45), outline, preview, BlockCornerRadius, BlockCornerRadius);
        double headerHeight = Math.Min(ClipHeaderHeight, preview.Height);
        drawingContext.PushClip(new RectangleGeometry(preview, BlockCornerRadius, BlockCornerRadius));
        drawingContext.DrawRectangle(WithOpacity(TrackBrush, 0.85), null, new Rect(preview.Left, preview.Top, preview.Width, headerHeight));
        FormattedText label = CreateLabel(text, HeaderTextBrushFor(TrackBrush), LabelFontSize, FontWeights.SemiBold);
        label.MaxLineCount = 1;
        label.Trimming = TextTrimming.CharacterEllipsis;
        label.MaxTextWidth = Math.Max(1, preview.Width - 12);
        if (preview.Width > 24)
        {
            drawingContext.DrawText(label, new Point(preview.Left + 6, preview.Top + Math.Max(0, (headerHeight - label.Height) / 2)));
        }

        drawingContext.Pop();
    }

    // Instrument-Spur: Das Phantom zeigt die Noten des Loops (wie die Notenvorschau eines Clips).
    private void DrawPhantomNotes(DrawingContext drawingContext, LoopDragState loop, double laneHeight)
    {
        double left = BeatToPixel(loop.StartBeat);
        double right = BeatToPixel(loop.StartBeat + loop.LengthBeats);
        double top = ClipVerticalInset + ClipHeaderHeight + 3;
        double bottom = laneHeight - ClipVerticalInset - 3;
        if (loop.Notes.Count == 0 || right - left < 8 || bottom - top < 6)
        {
            return;
        }

        int lowest = loop.Notes.Min(note => note.NoteNumber);
        int highest = loop.Notes.Max(note => note.NoteNumber);
        int span = Math.Max(1, highest - lowest);
        double noteHeight = Math.Clamp((bottom - top) / (span + 1), 1.5, 4.0);
        Brush fill = HeaderTextBrushFor(TrackBrush);
        drawingContext.PushClip(new RectangleGeometry(new Rect(left, top, right - left, bottom - top)));
        drawingContext.PushOpacity(0.8);
        foreach (AF.Mixer.Model.NoteDefinition note in loop.Notes)
        {
            double x = BeatToPixel(loop.StartBeat + note.StartBeat);
            double width = Math.Max(1.5, (note.LengthBeats * PixelsPerBeat) - 1);
            double y = bottom - noteHeight - ((note.NoteNumber - lowest) / (double)span * (bottom - top - noteHeight));
            drawingContext.DrawRectangle(fill, null, new Rect(x, y, width, noteHeight));
        }

        drawingContext.Pop();
        drawingContext.Pop();
    }

    private void CompleteDrag()
    {
        if (IsCrossfadeDragActive)
        {
            EndCrossfadeDrag(isCommitted: true);
            return;
        }

        if (_draggedClip is null)
        {
            return;
        }

        // Über Spuren hinweg gezogen (oder mit Strg): der Clip steht noch an seinem Platz – die Bearbeitung dieser Spur
        // endet ohne Änderung, das Ablegen ist ein eigener Schritt (verschieben oder kopieren).
        if (_dragMode == ClipDragMode.Move && Arrangement is { ClipDrag: not null } crossTrackArrangement)
        {
            ClipViewModel carried = _draggedClip;
            _draggedClip = null;
            _dragOriginDefinition = null;
            _dragMode = ClipDragMode.None;
            Track?.CommitClipEdit("Edit_MoveClip");

            // Über einem Slot des Clip-Launchers losgelassen: eine Kopie landet im Slot – der Clip bleibt, wo er ist.
            if (_launcherDropSlot is { } dropSlot)
            {
                SetLauncherDropSlot(null);
                ClearBrowserDropHint();
                crossTrackArrangement.EndClipDrag();
                (Window.GetWindow(this)?.DataContext as MainViewModel)?.ClipLauncher.DropClip(dropSlot, carried);
                return;
            }

            // Über dem Browser losgelassen: als Loop speichern bzw. als Datei exportieren – der Clip bleibt, wo er ist.
            Window? window = Window.GetWindow(this);
            if (Services.BrowserDropZone.Find(window, window is null ? default : Mouse.GetPosition(window)) is { } zone && zone.Browser.UpdateClipDropHover(carried, zone.Entry))
            {
                crossTrackArrangement.EndClipDrag();
                _ = zone.Browser.DropClipAsync(carried, zone.Entry);
                return;
            }

            ClearBrowserDropHint();
            crossTrackArrangement.DropClip();
            return;
        }

        SetLauncherDropSlot(null);
        string descriptionKey = _dragMode is ClipDragMode.Resize or ClipDragMode.TrimStart ? "Edit_ResizeClip" : "Edit_MoveClip";
        _draggedClip = null;
        _dragOriginDefinition = null;
        _dragMode = ClipDragMode.None;
        Track?.CommitClipEdit(descriptionKey);
    }

    private ClipViewModel CreateClipAt(TrackViewModel track, ArrangementViewModel arrangement, double mouseBeat)
    {
        AF.Mixer.Model.MeterMap meter = EffectiveMeter;
        double barStartBeat = meter.BarStartBeat(meter.BarAtBeat(Math.Max(0.0, mouseBeat)));
        ClipViewModel createdClip = track.CreateClip(barStartBeat, meter.BarLengthAt(barStartBeat));
        arrangement.SelectClip(createdClip);
        return createdClip;
    }

    // Griffe erscheinen am Clip unter der Maus (und am gewählten Clip) – bei Wechsel neu zeichnen.
    private void SetHoveredClip(ClipViewModel? clip)
    {
        if (!ReferenceEquals(_hoveredClip, clip))
        {
            _hoveredClip = clip;
            InvalidateVisual();
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeave(MouseEventArgs mouseEventArguments)
    {
        base.OnMouseLeave(mouseEventArguments);
        if (_draggedClip is null)
        {
            SetHoveredClip(null);
        }

        if (!IsCrossfadeDragActive && _hoveredCrossfadePart != CrossfadePart.None)
        {
            _hoveredCrossfadePart = CrossfadePart.None;
            _hoveredCrossfadeLater = null;
            InvalidateVisual();
        }
    }

    private ClipViewModel? FindClipAt(Point mousePosition)
    {
        if (Clips is null || mousePosition.Y < ClipVerticalInset || mousePosition.Y > ActualHeight - ClipVerticalInset)
        {
            return null;
        }

        double mouseBeat = PixelToBeat(mousePosition.X);
        return Clips.OfType<ClipViewModel>().LastOrDefault(clip => mouseBeat >= clip.StartBeat && mouseBeat < clip.EndBeat);
    }

    // Greifzonen an beiden Rändern (je höchstens ein Drittel des Clips): links Anfang, rechts Ende, dazwischen Verschieben.
    private ClipDragMode EdgeHandleAt(ClipViewModel clip, double mousePixelX)
    {
        double clipLeftPixel = BeatToPixel(clip.StartBeat);
        double clipRightPixel = BeatToPixel(clip.EndBeat);
        double handleWidth = Math.Min(ResizeHandleWidth, (clipRightPixel - clipLeftPixel) / 3.0);
        if (mousePixelX >= clipRightPixel - handleWidth)
        {
            return ClipDragMode.Resize;
        }

        return mousePixelX < clipLeftPixel + handleWidth ? ClipDragMode.TrimStart : ClipDragMode.Move;
    }

    private void UpdateHoverCursor(Point mousePosition)
    {
        ClipViewModel? clipUnderMouse = FindClipAt(mousePosition);
        SetHoveredClip(clipUnderMouse);
        Cursor = clipUnderMouse is null
            ? Cursors.Arrow
            : EdgeHandleAt(clipUnderMouse, mousePosition.X) != ClipDragMode.Move ? Cursors.SizeWE : Cursors.SizeAll;
    }

    private static void OnClipsChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs changeArguments)
        => ((TrackLaneView)dependencyObject).ObserveItems(changeArguments.NewValue as IEnumerable);

    // Clip: ruhige, helle Fläche mit deckender Kopfleiste in Spurfarbe (Name, Take, Tonumfang); darunter die gefüllte
    // Wellenform mit Pegelkern bzw. die Noten mit Anschlagstärke als Deckkraft. Rahmen zuletzt, damit er über der Leiste liegt.
    private void DrawClip(DrawingContext drawingContext, ClipViewModel clip, Brush clipFillBrush, Pen clipBorderPen, double laneHeight)
    {
        double clipLeft = BeatToPixel(clip.StartBeat);
        double clipRight = BeatToPixel(clip.StartBeat + clip.LengthBeats);
        if (clipRight < 0 || clipLeft > ActualWidth)
        {
            return;
        }

        Rect clipRectangle = new(clipLeft + 0.5, ClipVerticalInset + 0.5, Math.Max(1, clipRight - clipLeft - 1), Math.Max(1, laneHeight - (2 * ClipVerticalInset) - 1));
        drawingContext.DrawRoundedRectangle(clipFillBrush, null, clipRectangle, BlockCornerRadius, BlockCornerRadius);

        drawingContext.PushClip(new RectangleGeometry(clipRectangle, BlockCornerRadius, BlockCornerRadius));
        double headerHeight = Math.Min(ClipHeaderHeight, clipRectangle.Height);
        Rect headerRectangle = new(clipRectangle.Left, clipRectangle.Top, clipRectangle.Width, headerHeight);
        drawingContext.DrawRectangle(TrackBrush, null, headerRectangle);

        // Atelier: Clips sind plastisch wie die Bedienelemente – ein Verlauf über der Kopfleiste und der Fläche, oben eine Lichtkante.
        if (TryFindResource("Brush.Relief.Sheen.Filled") is Brush headerSheen)
        {
            drawingContext.DrawRectangle(headerSheen, null, headerRectangle);
        }

        if (clipRectangle.Height > headerHeight + 4 && TryFindResource("Brush.Relief.Sheen") is Brush bodySheen)
        {
            drawingContext.DrawRectangle(bodySheen, null, new Rect(clipRectangle.Left, clipRectangle.Top + headerHeight, clipRectangle.Width, clipRectangle.Height - headerHeight));
        }

        drawingContext.DrawRectangle(ClipLightEdgeBrush, null, new Rect(clipRectangle.Left, clipRectangle.Top, clipRectangle.Width, 1));
        DrawHeaderLabels(drawingContext, clip, headerRectangle);

        if (clip.IsAudio)
        {
            DrawWaveform(drawingContext, clip, clipRectangle);
        }
        else
        {
            DrawNotePreview(drawingContext, clip, clipRectangle);
        }

        drawingContext.Pop();
        drawingContext.DrawRoundedRectangle(null, clipBorderPen, clipRectangle, BlockCornerRadius, BlockCornerRadius);
        if (clip.IsSelected || ReferenceEquals(clip, _hoveredClip) || ReferenceEquals(clip, _draggedClip))
        {
            DrawEdgeGrips(drawingContext, clipRectangle);
        }
    }

    // Griffe an beiden Rändern (Anfang und Ende ziehen): schmale, abgerundete Balken mittig im Inhaltsbereich,
    // in Kontrastfarbe zur Spurfarbe mit Rand in Spurfarbe – auf Wellenform und Fläche gleich gut sichtbar.
    private void DrawEdgeGrips(DrawingContext drawingContext, Rect clipRectangle)
    {
        double contentTop = clipRectangle.Top + Math.Min(ClipHeaderHeight, clipRectangle.Height);
        double contentHeight = clipRectangle.Bottom - contentTop;
        if (clipRectangle.Width < (3 * GripWidth) + 8 || contentHeight < 8)
        {
            return;
        }

        double gripHeight = Math.Min(GripMaximumHeight, contentHeight * 0.6);
        double gripTop = contentTop + ((contentHeight - gripHeight) / 2);
        Brush gripFill = HeaderTextBrushFor(TrackBrush);
        Pen gripPen = CreateFrozenPen(TrackBrush, 1.0);
        drawingContext.DrawRoundedRectangle(gripFill, gripPen, new Rect(clipRectangle.Left + GripInset, gripTop, GripWidth, gripHeight), GripWidth / 2, GripWidth / 2);
        drawingContext.DrawRoundedRectangle(gripFill, gripPen, new Rect(clipRectangle.Right - GripInset - GripWidth, gripTop, GripWidth, gripHeight), GripWidth / 2, GripWidth / 2);
    }

    // Name (mit Take bei mehreren Takes) links, Tonumfang bei MIDI rechts – nur wenn beides Platz hat.
    private void DrawHeaderLabels(DrawingContext drawingContext, ClipViewModel clip, Rect headerRectangle)
    {
        if (headerRectangle.Width <= 24 || headerRectangle.Height < 10)
        {
            return;
        }

        Brush headerTextBrush = HeaderTextBrushFor(TrackBrush);
        string labelText = clip.TakeCount > 1 ? clip.Name + " · " + clip.TakeName : clip.Name;
        FormattedText clipLabel = CreateLabel(labelText, headerTextBrush, LabelFontSize, FontWeights.SemiBold);
        clipLabel.MaxLineCount = 1;
        clipLabel.Trimming = TextTrimming.CharacterEllipsis;
        double labelTop = headerRectangle.Top + Math.Max(0, (headerRectangle.Height - clipLabel.Height) / 2);
        double availableWidth = headerRectangle.Width - 12;

        string rangeText = clip.IsAudio ? string.Empty : clip.PitchRangeText(System.Globalization.CultureInfo.CurrentUICulture);
        if (rangeText.Length > 0)
        {
            FormattedText rangeLabel = CreateLabel(rangeText, WithOpacity(headerTextBrush, 0.8), LabelFontSize * 0.92, FontWeights.Normal);
            rangeLabel.MaxLineCount = 1;
            if (clipLabel.Width + rangeLabel.Width + 18 <= availableWidth)
            {
                drawingContext.DrawText(rangeLabel, new Point(headerRectangle.Right - 6 - rangeLabel.Width, headerRectangle.Top + Math.Max(0, (headerRectangle.Height - rangeLabel.Height) / 2)));
            }
        }

        clipLabel.MaxTextWidth = Math.Max(1, availableWidth);
        drawingContext.DrawText(clipLabel, new Point(headerRectangle.Left + 6, labelTop));
    }

    // Schrift auf der Kopfleiste: dunkel auf hellen Spurfarben, hell auf dunklen (relative Leuchtdichte nach sRGB).
    private static Brush HeaderTextBrushFor(Brush trackBrush)
    {
        if (trackBrush is not SolidColorBrush solidBrush)
        {
            return HeaderLightTextBrush;
        }

        static double Channel(byte value)
        {
            double normalized = value / 255.0;
            return normalized <= 0.03928 ? normalized / 12.92 : Math.Pow((normalized + 0.055) / 1.055, 2.4);
        }

        Color color = solidBrush.Color;
        double luminance = (0.2126 * Channel(color.R)) + (0.7152 * Channel(color.G)) + (0.0722 * Channel(color.B));
        return luminance > 0.35 ? HeaderDarkTextBrush : HeaderLightTextBrush;
    }

    private static readonly Brush HeaderDarkTextBrush = CreateFrozenBrush(Color.FromRgb(0x1D, 0x14, 0x04));
    private static readonly Brush ClipLightEdgeBrush = CreateFrozenBrush(Color.FromArgb(0x47, 0xFF, 0xFF, 0xFF));
    private static readonly Brush HeaderLightTextBrush = CreateFrozenBrush(Colors.White);

    private static SolidColorBrush CreateFrozenBrush(Color color)
    {
        SolidColorBrush brush = new(color);
        brush.Freeze();
        return brush;
    }

    // Wellenform gefüllt: helle Hüllkurve der Spitzen, darin der dunklere Pegelkern (RMS); Blenden als Linien.
    private void DrawWaveform(DrawingContext drawingContext, ClipViewModel clip, Rect clipRectangle)
    {
        double areaTop = clipRectangle.Top + ClipHeaderHeight + 1;
        double areaHeight = clipRectangle.Bottom - 2 - areaTop;
        if (areaHeight < 6)
        {
            return;
        }

        double center = areaTop + (areaHeight / 2);
        double halfHeight = areaHeight / 2;
        double left = Math.Max(clipRectangle.Left, 0);
        double right = Math.Min(clipRectangle.Right, ActualWidth);
        drawingContext.DrawLine(CreateFrozenPen(WithOpacity(TrackBrush, 0.35), 1.0), new Point(left, center), new Point(right, center));
        if (clip.WaveformPeaks.Count > 0 && right > left)
        {
            const double ColumnWidth = 1.0;
            int columnCount = (int)Math.Ceiling((right - left) / ColumnWidth);
            double[] peakHeights = new double[columnCount];
            double[] rmsHeights = new double[columnCount];
            for (int column = 0; column < columnCount; column++)
            {
                double pixel = left + (column * ColumnWidth);
                (float peak, float rms) = clip.LevelsBetween(PixelToBeat(pixel) - clip.StartBeat, PixelToBeat(pixel + ColumnWidth) - clip.StartBeat);
                peakHeights[column] = Math.Max(0.5, peak * halfHeight);
                rmsHeights[column] = Math.Min(peakHeights[column], rms * halfHeight);
            }

            bool hasRms = clip.WaveformRms.Count > 0;
            drawingContext.DrawGeometry(WithOpacity(TrackBrush, hasRms ? PeakFillOpacity : 0.85), null, MirroredArea(left, ColumnWidth, center, peakHeights));
            if (hasRms)
            {
                drawingContext.DrawGeometry(TrackBrush, null, MirroredArea(left, ColumnWidth, center, rmsHeights));
            }
        }

        if (clip.Definition.Audio is { } audio)
        {
            Pen fadePen = CreateFrozenPen(TextBrush, 1.0);
            if (audio.FadeInBeats > 0)
            {
                drawingContext.DrawLine(fadePen, new Point(clipRectangle.Left, clipRectangle.Bottom), new Point(BeatToPixel(clip.StartBeat + audio.FadeInBeats), areaTop));
            }

            if (audio.FadeOutBeats > 0)
            {
                drawingContext.DrawLine(fadePen, new Point(BeatToPixel(clip.EndBeat - audio.FadeOutBeats), areaTop), new Point(clipRectangle.Right, clipRectangle.Bottom));
            }
        }
    }

    // Um die Mittellinie gespiegelte Fläche aus Spaltenhöhen (oben von links nach rechts, unten zurück).
    private static StreamGeometry MirroredArea(double left, double columnWidth, double center, double[] heights)
    {
        StreamGeometry area = new();
        using (StreamGeometryContext context = area.Open())
        {
            context.BeginFigure(new Point(left, center - heights[0]), true, true);
            for (int column = 0; column < heights.Length; column++)
            {
                double x = left + (column * columnWidth);
                context.LineTo(new Point(x, center - heights[column]), false, false);
                context.LineTo(new Point(x + columnWidth, center - heights[column]), false, false);
            }

            for (int column = heights.Length - 1; column >= 0; column--)
            {
                double x = left + (column * columnWidth);
                context.LineTo(new Point(x + columnWidth, center + heights[column]), false, false);
                context.LineTo(new Point(x, center + heights[column]), false, false);
            }
        }

        area.Freeze();
        return area;
    }

    // Noten als Balken; die Anschlagstärke bestimmt die Deckkraft (leise = blass, laut = satt).
    private void DrawNotePreview(DrawingContext drawingContext, ClipViewModel clip, Rect clipRectangle)
    {
        double noteAreaTop = clipRectangle.Top + ClipHeaderHeight + 2;
        double noteAreaHeight = clipRectangle.Bottom - 3 - noteAreaTop;
        if (noteAreaHeight < 6 || clip.Notes.Count == 0)
        {
            return;
        }

        int lowestNote = clip.LowestNoteNumber - 1;
        int noteRange = Math.Max(4, clip.HighestNoteNumber + 1 - lowestNote);
        double noteRowHeight = noteAreaHeight / noteRange;
        double noteBarHeight = Math.Clamp(noteRowHeight, 2.0, 6.0);
        (double firstVisibleBeat, double lastVisibleBeat) = VisibleBeatRange();
        Brush[] velocityBrushes = new Brush[VelocitySteps];
        for (int step = 0; step < VelocitySteps; step++)
        {
            velocityBrushes[step] = WithOpacity(TrackBrush, MinimumNoteOpacity + ((1.0 - MinimumNoteOpacity) * step / (VelocitySteps - 1)));
        }

        foreach (NotePreview note in clip.Notes)
        {
            double noteStartBeat = clip.StartBeat + note.StartBeat;
            if (noteStartBeat > lastVisibleBeat || noteStartBeat + note.LengthBeats < firstVisibleBeat)
            {
                continue;
            }

            double noteLeft = BeatToPixel(noteStartBeat);
            double noteWidth = Math.Max(2.0, (note.LengthBeats * PixelsPerBeat) - 1.0);
            double noteTop = noteAreaTop + ((clip.HighestNoteNumber + 1 - note.NoteNumber) * noteRowHeight) - (noteBarHeight / 2);
            int velocityStep = (int)Math.Round(Math.Clamp(note.Velocity, 0.0, 1.0) * (VelocitySteps - 1));
            drawingContext.DrawRoundedRectangle(velocityBrushes[velocityStep], null, new Rect(noteLeft, noteTop, noteWidth, noteBarHeight), 1, 1);
        }
    }
}
