using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Rondo;

/// <summary>Stelle auf der Bühne: Ring, Schritt und Höhe im Ringband.</summary>
/// <param name="RingIndex">Ring.</param>
/// <param name="StepIndex">Schritt.</param>
/// <param name="Value">Wert 0 … 1 (innen bzw. unten = 0).</param>
public readonly record struct RondoStageHit(int RingIndex, int StepIndex, double Value);

/// <summary>
/// Zeichnet die Bühne von AF Rondo: Ringe mit Schritten, die Leuchtlinie durch die gerade aktiven Werte, den klingenden
/// Ton in der Mitte. „Abgewickelt“ werden aus den Kreisen Zeilen – jeder Punkt wandert dabei auf geradem Weg.
/// </summary>
public sealed class RondoStageRenderer
{
    private const double FullTurn = Math.PI * 2.0;
    private const double QuarterTurn = Math.PI / 2.0;
    private const double RingAreaShare = 0.82;
    private const double BandShare = 0.74;
    private const double OuterShare = 0.985;
    private const double SmallestBar = 0.07;
    private const int MaximumSparkCount = 160;
    private const int OutlinePointsPerRing = 97;

    private readonly double[] _heat = new double[RondoPattern.MaximumRingCount * RondoRing.MaximumStepCount];
    private readonly double[] _ringFlash = new double[RondoPattern.MaximumRingCount];
    private readonly Spark[] _sparks = new Spark[MaximumSparkCount];
    private readonly (double Left, double Top)[] _outline = new (double, double)[OutlinePointsPerRing];
    private readonly (double Left, double Top)[] _linkPoints = new (double, double)[(RondoPattern.MaximumRingCount * 12) + 2];
    private int _sparkCount;
    private uint _sparkDice = 0x9E3779B9;
    private double _flash;
    private double _barFlash;
    private double _patternBeat = double.NaN;
    private RondoPattern _pattern = new();

    /// <summary>Muster auf der Bühne.</summary>
    public RondoPattern Pattern
    {
        get => _pattern;
        set
        {
            if (!ReferenceEquals(_pattern, value))
            {
                if (_pattern.Rings.Count != value.Rings.Count)
                {
                    Array.Clear(_heat);
                }

                _pattern = value;
            }
        }
    }

    /// <summary>Breite.</summary>
    public double Width { get; set; }

    /// <summary>Höhe.</summary>
    public double Height { get; set; }

    /// <summary>Ringe sind zu Zeilen abgewickelt (Ziel der Bewegung).</summary>
    public bool IsUnrolled { get; set; }

    /// <summary>Fortschritt des Abwickelns: 0 Ringe, 1 Zeilen.</summary>
    public double Morph { get; private set; }

    /// <summary>Weniger Bewegung: keine Funken, kein Nachleuchten, Abwickeln springt.</summary>
    public bool IsCalm { get; set; }

    /// <summary>Text in der Mitte (Ton oder Klang).</summary>
    public string CenterText { get; set; } = string.Empty;

    /// <summary>Kleiner Text darunter (Akkord).</summary>
    public string CenterCaption { get; set; } = string.Empty;

    /// <summary>Namen der Ringe (für die Zeilen).</summary>
    public IReadOnlyList<string> RingNames { get; set; } = [];

    /// <summary>Stelle unter der Maus oder in Bearbeitung.</summary>
    public RondoStageHit? Hover { get; set; }

    /// <summary>Text am bearbeiteten Schritt („E4“, „70 %“).</summary>
    public string HoverText { get; set; } = string.Empty;

    /// <summary>Hinweis auf leerer Bühne.</summary>
    public string EmptyHint { get; set; } = string.Empty;

    /// <summary>Es bewegt sich noch etwas – ein weiteres Bild ist nötig.</summary>
    public bool IsMoving { get; private set; }

    private double Radius => Math.Min(Width, Height) * 0.48;

    private int RingCount => Math.Min(_pattern.Rings.Count, RondoPattern.MaximumRingCount);

    /// <summary>Rückt die Bewegung um ein Bild vor.</summary>
    /// <param name="elapsedSeconds">Zeit seit dem letzten Bild.</param>
    /// <param name="patternBeat">Abspielstelle im Muster; NaN = steht.</param>
    public void Advance(double elapsedSeconds, double patternBeat)
    {
        double elapsed = Math.Clamp(elapsedSeconds, 0.0, 0.1);
        double target = IsUnrolled ? 1.0 : 0.0;
        Morph = IsCalm || Math.Abs(target - Morph) < 0.002 ? target : Morph + ((target - Morph) * (1.0 - Math.Exp(-elapsed * 7.5)));
        double heatShare = Math.Exp(-elapsed * 5.5);
        double hottest = 0.0;
        for (int index = 0; index < _heat.Length; index++)
        {
            double heat = _heat[index] * heatShare;
            _heat[index] = heat < 0.01 ? 0.0 : heat;
            hottest = Math.Max(hottest, _heat[index]);
        }

        for (int ringIndex = 0; ringIndex < _ringFlash.Length; ringIndex++)
        {
            _ringFlash[ringIndex] = decay(_ringFlash[ringIndex], elapsed, 7.0);
        }

        _flash = decay(_flash, elapsed, 6.0);
        _barFlash = decay(_barFlash, elapsed, 3.0);
        advanceSparks(elapsed);
        _patternBeat = patternBeat;
        if (!double.IsNaN(patternBeat))
        {
            for (int ringIndex = 0; ringIndex < RingCount; ringIndex++)
            {
                RondoRing ring = _pattern.Rings[ringIndex];
                _heat[heatIndex(ringIndex, ring.IndexAt(ring.StepNumberAt(patternBeat)))] = 1.0;
            }
        }

        IsMoving = !double.IsNaN(patternBeat) || Math.Abs(target - Morph) > 0.0 || hottest > 0.0 || _sparkCount > 0 || _flash > 0.0 || _barFlash > 0.0;
    }

    /// <summary>Ein Ton beginnt: Blitz und Funken am auslösenden Schritt.</summary>
    public void Strike(RondoNote note)
    {
        if ((uint)note.RingIndex >= (uint)RingCount)
        {
            return;
        }

        RondoRing ring = _pattern.Rings[note.RingIndex];
        _ringFlash[note.RingIndex] = 1.0;
        _flash = Math.Max(_flash, 0.45 + (0.55 * note.Velocity));
        if (IsCalm)
        {
            return;
        }

        (double left, double top) = positionOf(note.RingIndex, ring.IndexAt(note.StepNumber), 0.55);
        int count = 3 + (int)Math.Round(note.Velocity * 6.0) + (note.Repeats > 1 ? 5 : 0);
        uint color = RondoColors.ForRing(ring.Kind, note.RingIndex);
        for (int sparkIndex = 0; sparkIndex < count && _sparkCount < MaximumSparkCount; sparkIndex++)
        {
            double direction = nextDice() * FullTurn;
            double speed = 30.0 + (nextDice() * 120.0);
            _sparks[_sparkCount++] = new Spark(left, top, Math.Cos(direction) * speed, Math.Sin(direction) * speed, 1.0, color);
        }
    }

    /// <summary>Ein Takt beginnt: Welle am äußeren Rand.</summary>
    public void StrikeBar() => _barFlash = IsCalm ? 0.0 : 1.0;

    /// <summary>Schritt an einer Stelle der Bühne; null außerhalb der Ringe. Mit <paramref name="onlyRing"/> bleibt man beim Ziehen im Ring.</summary>
    public RondoStageHit? HitTest(double left, double top, int onlyRing = -1)
    {
        double closest = double.MaxValue;
        RondoStageHit? best = null;
        for (int ringIndex = 0; ringIndex < RingCount; ringIndex++)
        {
            if (onlyRing >= 0 && ringIndex != onlyRing)
            {
                continue;
            }

            int stepCount = _pattern.Rings[ringIndex].ActiveStepCount;
            for (int stepIndex = 0; stepIndex < stepCount; stepIndex++)
            {
                (double innerLeft, double innerTop) = positionOf(ringIndex, stepIndex, 0.0);
                (double outerLeft, double outerTop) = positionOf(ringIndex, stepIndex, 1.0);
                double axisLeft = outerLeft - innerLeft;
                double axisTop = outerTop - innerTop;
                double value = Math.Clamp((((left - innerLeft) * axisLeft) + ((top - innerTop) * axisTop)) / Math.Max(1e-9, (axisLeft * axisLeft) + (axisTop * axisTop)), 0.0, 1.0);
                double distanceLeft = innerLeft + (axisLeft * value) - left;
                double distanceTop = innerTop + (axisTop * value) - top;
                double distance = (distanceLeft * distanceLeft) + (distanceTop * distanceTop);
                if (distance < closest)
                {
                    closest = distance;
                    best = new RondoStageHit(ringIndex, stepIndex, value);
                }
            }
        }

        double reach = Math.Max(16.0, Radius * 0.07);
        return onlyRing >= 0 || closest <= reach * reach ? best : null;
    }

    /// <summary>Zeichnet das aktuelle Bild.</summary>
    public void Draw(IRondoCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (Width < 40.0 || Height < 40.0)
        {
            return;
        }

        if (RingCount == 0)
        {
            canvas.Text(EmptyHint, Width / 2.0, Height / 2.0, 14.0, 0xFFAAA59C, RondoTextAlignment.Center, false);
            return;
        }

        drawBackdrop(canvas);
        for (int ringIndex = 0; ringIndex < RingCount; ringIndex++)
        {
            drawRing(canvas, ringIndex);
        }

        drawLink(canvas);
        drawCenter(canvas);
        drawSparks(canvas);
        drawHover(canvas);
    }

    private static double decay(double value, double elapsed, double speed)
    {
        double next = value * Math.Exp(-elapsed * speed);
        return next < 0.01 ? 0.0 : next;
    }

    private static int heatIndex(int ringIndex, int stepIndex) => (ringIndex * RondoRing.MaximumStepCount) + stepIndex;

    // Längster Ring in Schlägen: abgewickelt teilen sich alle Zeilen denselben Zeitmaßstab.
    private double longestRingBeats()
    {
        double longest = 0.25;
        for (int ringIndex = 0; ringIndex < RingCount; ringIndex++)
        {
            RondoRing ring = _pattern.Rings[ringIndex];
            longest = Math.Max(longest, ring.ActiveStepCount * ring.SafeStepBeats);
        }

        return longest;
    }

    private double laneCellWidth(RondoRing ring) => (Width - laneLeft() - 10.0 - laneInset()) * ring.SafeStepBeats / longestRingBeats();

    private double laneLeft() => Math.Min(96.0, Width * 0.17) + laneInset();

    // Platz für die runden Enden der Bahnen.
    private double laneInset() => (Height - 56.0) / Math.Max(1, RingCount) * 0.32;

    // Lage eines (auch gebrochenen) Schritts; „value“ = Höhe im Ringband.
    internal (double Left, double Top) positionOf(int ringIndex, double stepIndex, double value)
    {
        RondoRing ring = _pattern.Rings[ringIndex];
        double ringStep = RingAreaShare / Math.Max(4, RingCount);
        double angle = (stepIndex / ring.ActiveStepCount * FullTurn) - QuarterTurn;
        double distance = Radius * (OuterShare - (ringIndex * ringStep) - (ringStep * BandShare * (1.0 - value)));
        double circleLeft = (Width / 2.0) + (Math.Cos(angle) * distance);
        double circleTop = (Height / 2.0) + (Math.Sin(angle) * distance);
        if (Morph <= 0.0)
        {
            return (circleLeft, circleTop);
        }

        double laneHeight = (Height - 56.0) / RingCount;
        double laneBottom = 44.0 + ((ringIndex + 1) * laneHeight) - (laneHeight * 0.16);
        double lineLeft = laneLeft() + ((stepIndex + 0.5) * laneCellWidth(ring));
        double lineTop = laneBottom - (value * laneHeight * 0.7);
        double eased = Morph * Morph * (3.0 - (2.0 * Morph));
        return (circleLeft + ((lineLeft - circleLeft) * eased), circleTop + ((lineTop - circleTop) * eased));
    }

    private void drawBackdrop(IRondoCanvas canvas)
    {
        double centerLeft = Width / 2.0;
        double centerTop = Height / 2.0;
        double openness = 1.0 - Morph;
        if (openness > 0.02)
        {
            canvas.Glow(centerLeft, centerTop, Radius * 1.25, RondoColors.WithOpacity(0xFF39465F, 0.42 * openness));
            if (_barFlash > 0.0)
            {
                canvas.Circle(centerLeft, centerTop, Radius * (1.0 + ((1.0 - _barFlash) * 0.045)), RondoColors.WithOpacity(RondoColors.White, 0.28 * _barFlash * openness), 2.0);
            }
        }
    }

    private void drawRing(IRondoCanvas canvas, int ringIndex)
    {
        RondoRing ring = _pattern.Rings[ringIndex];
        uint color = RondoColors.ForRing(ring.Kind, ringIndex);
        double ringOpacity = ring.IsMuted ? 0.3 : 1.0;
        int stepCount = ring.ActiveStepCount;
        double flash = _ringFlash[ringIndex];
        bool showsHits = ring.Kind == RondoRingKind.Rhythm;

        // Bahn des Rings: ein breites, zartes Band.
        int pointCount = Math.Clamp((stepCount * 6) + 1, 73, OutlinePointsPerRing);
        double laneSpan = Morph > 0.0 ? stepCount - 1.0 + (1.0 - Morph) : stepCount;
        double bandWidth = Radius * RingAreaShare / Math.Max(4, RingCount) * BandShare;
        double morphedWidth = bandWidth + (((Height - 56.0) / RingCount * 0.8) - bandWidth) * Morph;
        for (int pointIndex = 0; pointIndex < pointCount; pointIndex++)
        {
            _outline[pointIndex] = positionOf(ringIndex, laneSpan * pointIndex / Math.Max(1, pointCount - 1), 0.5);
        }

        canvas.Path(_outline.AsSpan(0, pointCount), Morph <= 0.0, RondoColors.WithOpacity(color, (0.055 + (0.05 * flash)) * ringOpacity), morphedWidth, 0);

        double availableWidth = barSpacing(ringIndex, stepCount);
        double barWidth = Math.Clamp(availableWidth * 0.46, 2.5, 13.0);
        for (int stepIndex = 0; stepIndex < stepCount; stepIndex++)
        {
            RondoStep step = ring.StepAt(stepIndex);
            double heat = _heat[heatIndex(ringIndex, stepIndex)];
            if (IsCalm && heat < 0.99)
            {
                heat = 0.0;
            }

            if (showsHits)
            {
                drawHit(canvas, ringIndex, stepIndex, step, color, heat, ringOpacity, Math.Clamp(availableWidth * 0.3, 3.0, 10.0));
            }
            else
            {
                drawBar(canvas, ringIndex, stepIndex, step, color, heat, ringOpacity, barWidth, ring.Kind == RondoRingKind.Drum);
            }
        }

        if (Morph > 0.55 && ringIndex < RingNames.Count)
        {
            double opacity = (Morph - 0.55) / 0.45;
            (double _, double laneTop) = positionOf(ringIndex, 0.0, 0.5);
            canvas.Text(RingNames[ringIndex], 16.0, laneTop, 12.5, RondoColors.WithOpacity(color, opacity), RondoTextAlignment.Start, true);
        }
    }

    private double barSpacing(int ringIndex, int stepCount)
    {
        double ringStep = RingAreaShare / Math.Max(4, RingCount);
        double innerRadius = Radius * (OuterShare - (ringIndex * ringStep) - (ringStep * BandShare));
        double circleSpacing = FullTurn * innerRadius / stepCount;
        return circleSpacing + ((laneCellWidth(_pattern.Rings[ringIndex]) - circleSpacing) * Morph);
    }

    private void drawHit(IRondoCanvas canvas, int ringIndex, int stepIndex, RondoStep step, uint color, double heat, double opacity, double radius)
    {
        (double left, double top) = positionOf(ringIndex, stepIndex, 0.5);
        if (!step.IsOn)
        {
            canvas.Disc(left, top, Math.Max(2.0, radius * 0.36) + (heat * 1.5), RondoColors.WithOpacity(RondoColors.Mix(0xFF5A6272, RondoColors.White, heat * 0.8), opacity));
            return;
        }

        uint hitColor = RondoColors.Mix(color, RondoColors.White, heat * 0.85);
        if (heat > 0.05)
        {
            canvas.Glow(left, top, radius * (1.6 + (heat * 2.2)), RondoColors.WithOpacity(color, heat * 0.75 * opacity));
        }

        if (step.Chance < 1.0)
        {
            // „Vielleicht“: offener Kreis, je sicherer, desto voller.
            canvas.Circle(left, top, radius, RondoColors.WithOpacity(hitColor, opacity), 1.8);
            canvas.Disc(left, top, radius * step.Chance * 0.75, RondoColors.WithOpacity(hitColor, 0.75 * opacity));
        }
        else
        {
            canvas.Disc(left, top, radius * (1.0 + (heat * 0.28)), RondoColors.WithOpacity(hitColor, opacity));
        }

        drawRollMarks(canvas, ringIndex, stepIndex, step, hitColor, opacity, radius);
    }

    // Wirbel: kleine Punkte neben dem Schlag, einer je zusätzlichem Schlag.
    private void drawRollMarks(IRondoCanvas canvas, int ringIndex, int stepIndex, RondoStep step, uint color, double opacity, double radius)
    {
        for (int repeatIndex = 1; repeatIndex < step.Repeats; repeatIndex++)
        {
            (double left, double top) = positionOf(ringIndex, stepIndex + (repeatIndex * 0.24), 0.95);
            canvas.Disc(left, top, Math.Max(1.6, radius * 0.27), RondoColors.WithOpacity(color, 0.9 * opacity));
        }
    }

    private void drawBar(IRondoCanvas canvas, int ringIndex, int stepIndex, RondoStep step, uint color, double heat, double opacity, double width, bool isDrum)
    {
        (double innerLeft, double innerTop) = positionOf(ringIndex, stepIndex, 0.0);
        if (isDrum && !step.IsOn)
        {
            (double dotLeft, double dotTop) = positionOf(ringIndex, stepIndex, 0.12);
            canvas.Disc(dotLeft, dotTop, Math.Max(1.6, width * 0.24) + heat, RondoColors.WithOpacity(RondoColors.Mix(0xFF5A6272, RondoColors.White, heat * 0.8), opacity));
            return;
        }

        (double outerLeft, double outerTop) = positionOf(ringIndex, stepIndex, 1.0);
        (double valueLeft, double valueTop) = positionOf(ringIndex, stepIndex, Math.Max(SmallestBar, step.Value));
        canvas.Line(innerLeft, innerTop, outerLeft, outerTop, RondoColors.WithOpacity(color, 0.09 * opacity), width);
        if (heat > 0.05)
        {
            canvas.Glow(valueLeft, valueTop, width * (1.4 + (heat * 1.6)), RondoColors.WithOpacity(color, heat * 0.7 * opacity));
        }

        double barOpacity = (step.Chance < 1.0 ? 0.35 + (0.4 * step.Chance) : 0.82) + (heat * 0.18);
        canvas.Line(innerLeft, innerTop, valueLeft, valueTop, RondoColors.WithOpacity(RondoColors.Mix(color, RondoColors.White, heat * 0.85), barOpacity * opacity), width * (1.0 + (heat * 0.12)));
        drawRollMarks(canvas, ringIndex, stepIndex, step, color, opacity, width);
    }

    // Leuchtlinie: verbindet die Werte, die gerade zusammentreffen, von außen bis zum Ton in der Mitte.
    private void drawLink(IRondoCanvas canvas)
    {
        if (double.IsNaN(_patternBeat) || _pattern.IsDrums)
        {
            return;
        }

        int pointCount = 0;
        (double Left, double Top) previous = default;
        for (int ringIndex = 0; ringIndex < RingCount; ringIndex++)
        {
            RondoRing ring = _pattern.Rings[ringIndex];
            if (ring.Kind == RondoRingKind.Motion && _pattern.MotionTarget.Length == 0)
            {
                continue;
            }

            int stepIndex = ring.IndexAt(ring.StepNumberAt(_patternBeat));
            double value = ring.Kind == RondoRingKind.Rhythm ? 0.5 : Math.Max(SmallestBar, ring.StepAt(stepIndex).Value);
            (double Left, double Top) next = positionOf(ringIndex, stepIndex, value);
            pointCount = appendCurve(pointCount, previous, next);
            previous = next;
        }

        if (Morph < 0.5)
        {
            pointCount = appendCurve(pointCount, previous, (Width / 2.0, Height / 2.0));
        }

        if (pointCount > 1)
        {
            ReadOnlySpan<(double, double)> link = _linkPoints.AsSpan(0, pointCount);
            canvas.Path(link, false, RondoColors.WithOpacity(RondoColors.Accent, 0.1 + (0.3 * _flash)), 7.0 + (7.0 * _flash), 0);
            canvas.Path(link, false, RondoColors.WithOpacity(RondoColors.White, 0.22 + (0.7 * _flash)), 1.4 + (1.8 * _flash), 0);
        }
    }

    private int appendCurve(int pointCount, (double Left, double Top) from, (double Left, double Top) to)
    {
        if (pointCount == 0)
        {
            _linkPoints[0] = to;
            return 1;
        }

        // Quadratische Kurve, quer zur Verbindung gebogen.
        double bend = 0.18 * (1.0 - Morph);
        double controlLeft = ((from.Left + to.Left) / 2.0) + ((to.Top - from.Top) * bend);
        double controlTop = ((from.Top + to.Top) / 2.0) - ((to.Left - from.Left) * bend);
        const int SegmentCount = 11;
        for (int segment = 1; segment <= SegmentCount && pointCount < _linkPoints.Length; segment++)
        {
            double share = segment / (double)SegmentCount;
            double rest = 1.0 - share;
            _linkPoints[pointCount++] = (
                (rest * rest * from.Left) + (2.0 * rest * share * controlLeft) + (share * share * to.Left),
                (rest * rest * from.Top) + (2.0 * rest * share * controlTop) + (share * share * to.Top));
        }

        return pointCount;
    }

    private void drawCenter(IRondoCanvas canvas)
    {
        double openness = 1.0 - (Morph * 1.4);
        if (openness <= 0.0)
        {
            return;
        }

        double centerLeft = Width / 2.0;
        double centerTop = Height / 2.0;
        double radius = Radius * 0.135;
        canvas.Glow(centerLeft, centerTop, radius * (1.7 + (_flash * 1.1)), RondoColors.WithOpacity(RondoColors.Accent, (0.28 + (0.6 * _flash)) * openness));
        canvas.Disc(centerLeft, centerTop, radius * (1.0 + (_flash * 0.05)), RondoColors.WithOpacity(0xFF15120A, openness));
        canvas.Circle(centerLeft, centerTop, radius * (1.0 + (_flash * 0.05)), RondoColors.WithOpacity(RondoColors.Accent, (0.55 + (0.45 * _flash)) * openness), 1.6);
        if (CenterText.Length > 0)
        {
            double size = Math.Clamp(radius * (CenterText.Length > 4 ? 0.42 : 0.68), 10.0, 40.0);
            double shift = CenterCaption.Length > 0 ? radius * 0.14 : 0.0;
            canvas.Text(CenterText, centerLeft, centerTop - shift, size, RondoColors.WithOpacity(RondoColors.White, openness), RondoTextAlignment.Center, true);
        }

        if (CenterCaption.Length > 0)
        {
            canvas.Text(CenterCaption, centerLeft, centerTop + (radius * 0.48), Math.Clamp(radius * 0.3, 9.0, 16.0), RondoColors.WithOpacity(0xFFC9BC9E, openness), RondoTextAlignment.Center, false);
        }
    }

    private void drawSparks(IRondoCanvas canvas)
    {
        for (int sparkIndex = 0; sparkIndex < _sparkCount; sparkIndex++)
        {
            ref readonly Spark spark = ref _sparks[sparkIndex];
            canvas.Disc(spark.Left, spark.Top, 0.6 + (2.0 * spark.Life), RondoColors.WithOpacity(RondoColors.Mix(spark.Color, RondoColors.White, 0.35), spark.Life));
        }
    }

    private void drawHover(IRondoCanvas canvas)
    {
        if (Hover is not RondoStageHit hover || hover.RingIndex >= RingCount || hover.StepIndex >= _pattern.Rings[hover.RingIndex].ActiveStepCount)
        {
            return;
        }

        RondoRing ring = _pattern.Rings[hover.RingIndex];
        double value = ring.Kind == RondoRingKind.Rhythm ? 0.5 : Math.Max(SmallestBar, ring.StepAt(hover.StepIndex).Value);
        (double left, double top) = positionOf(hover.RingIndex, hover.StepIndex, value);
        canvas.Circle(left, top, Math.Clamp(barSpacing(hover.RingIndex, ring.ActiveStepCount) * 0.42, 7.0, 13.0), RondoColors.White, 1.8);
        if (HoverText.Length > 0)
        {
            double boxWidth = 16.0 + (HoverText.Length * 7.6);
            double boxLeft = Math.Clamp(left - (boxWidth / 2.0), 4.0, Math.Max(4.0, Width - boxWidth - 4.0));
            double boxTop = top > 44.0 ? top - 40.0 : top + 18.0;
            canvas.Box(boxLeft, boxTop, boxWidth, 24.0, 6.0, 0xF0232833);
            canvas.Text(HoverText, boxLeft + (boxWidth / 2.0), boxTop + 12.0, 12.5, RondoColors.White, RondoTextAlignment.Center, true);
        }
    }

    private void advanceSparks(double elapsed)
    {
        double drag = Math.Exp(-elapsed * 2.6);
        for (int sparkIndex = _sparkCount - 1; sparkIndex >= 0; sparkIndex--)
        {
            Spark spark = _sparks[sparkIndex];
            double life = spark.Life - (elapsed * 1.9);
            if (life <= 0.0)
            {
                _sparks[sparkIndex] = _sparks[--_sparkCount];
                continue;
            }

            _sparks[sparkIndex] = spark with
            {
                Left = spark.Left + (spark.SpeedLeft * elapsed),
                Top = spark.Top + (spark.SpeedTop * elapsed),
                SpeedLeft = spark.SpeedLeft * drag,
                SpeedTop = spark.SpeedTop * drag,
                Life = life,
            };
        }
    }

    // Kleiner Zufallsgenerator (Xorshift) nur für die Funken.
    private double nextDice()
    {
        _sparkDice ^= _sparkDice << 13;
        _sparkDice ^= _sparkDice >> 17;
        _sparkDice ^= _sparkDice << 5;
        return _sparkDice / (double)uint.MaxValue;
    }

    private readonly record struct Spark(double Left, double Top, double SpeedLeft, double SpeedTop, double Life, uint Color);
}
