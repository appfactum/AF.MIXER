using AF.Mixer.Dsp.Instruments.Fm;

namespace AF.Mixer.ViewModels.Instruments;

// Bilder und Skalen des FM-Editors: Wellenformen, DX7-Hüllkurven, Tastatur-Skalierung, Algorithmus-Diagramm, Reglerkurven,
// LFO-Formen, Modulations-Hüllkurven und Frequenzgang des Filters.

/// <summary>Ein Knoten im Algorithmus-Diagramm (Lage 0 … 1 in beiden Richtungen).</summary>
/// <param name="Number">Operator 1–8.</param>
/// <param name="X">Waagerechte Lage.</param>
/// <param name="Y">Senkrechte Lage (0 oben, 1 unten bei den Trägern).</param>
/// <param name="IsCarrier">Hörbar.</param>
/// <param name="IsEnabled">Eingeschaltet.</param>
/// <param name="IsSelected">Gewählt (unten bearbeitet).</param>
public sealed record FmDiagramNode(int Number, double X, double Y, bool IsCarrier, bool IsEnabled, bool IsSelected);

/// <summary>Eine Verbindung im Algorithmus-Diagramm.</summary>
/// <param name="Modulator">Modulierender Operator.</param>
/// <param name="Target">Modulierter Operator.</param>
/// <param name="Depth">Tiefe (1 = DX7).</param>
/// <param name="IsFeedback">Die Rückkopplungsschleife (Tiefe = Rückkopplung 0–7).</param>
public sealed record FmDiagramEdge(int Modulator, int Target, double Depth, bool IsFeedback);

/// <summary>Kleine Bilder der Wellenformen (Pfade in 28 × 16).</summary>
public static class FmWaveformIcons
{
    /// <summary>Pfad für eine Wellenform.</summary>
    public static string PathFor(FmWaveform waveform) => waveform switch
    {
        FmWaveform.Sine12Bit => "M0,8 L2,5 L4,3 L6,2 L8,2 L10,3 L12,5 L14,8 L16,11 L18,13 L20,14 L22,14 L24,13 L26,11 L28,8",
        FmWaveform.Sine8Bit => "M0,8 L0,4 L4,4 L4,2 L10,2 L10,4 L14,4 L14,12 L18,12 L18,14 L24,14 L24,12 L28,12 L28,8",
        FmWaveform.Triangle => "M0,8 L7,2 L21,14 L28,8",
        FmWaveform.Saw => "M0,14 L14,2 L14,14 L28,2",
        FmWaveform.Square => "M0,14 L0,2 L14,2 L14,14 L28,14 L28,2",
        FmWaveform.SpectralAll => "M0,14 C6,14 8,2 10,2 L10,14 C16,14 18,2 20,2 L20,14 C24,14 26,6 28,4",
        FmWaveform.SpectralOdd => "M0,13 C1,3 3,3 6,3 L8,3 C10,3 11,13 14,13 L20,13 C22,13 23,3 28,3",
        FmWaveform.SpectralResonant => "M0,8 C3,2 5,2 7,8 S11,14 14,8 C15,4 16,0 17,8 S20,14 21,8 S25,2 28,8",
        FmWaveform.Additive12 => "M0,8 C2,0 6,0 8,6 C10,12 12,10 14,8 C16,6 18,4 20,10 C22,16 26,16 28,8",
        FmWaveform.Additive13 => "M0,8 C2,1 4,4 6,4 C8,4 9,1 11,6 C13,11 15,11 17,10 C19,12 22,15 24,12 C26,9 27,10 28,8",
        FmWaveform.Additive15 => "M0,8 L2,3 L4,6 L6,2 L8,5 L10,3 L12,7 L14,8 L16,13 L18,9 L20,14 L22,11 L24,13 L26,10 L28,8",
        FmWaveform.Additive12345 => "M0,8 L1,1 L3,7 L5,3 L7,6 L9,4 L12,8 L14,8 L16,12 L19,10 L21,13 L23,9 L25,15 L27,9 L28,8",
        FmWaveform.Noise => "M0,8 L2,3 L4,12 L6,5 L8,10 L10,2 L12,13 L14,6 L16,11 L18,4 L20,12 L22,7 L24,10 L26,3 L28,9",
        FmWaveform.NoiseSampleAndHold => "M0,5 L5,5 L5,11 L10,11 L10,3 L15,3 L15,9 L20,9 L20,13 L25,13 L25,6 L28,6",
        _ => "M0,8 C4,0 10,0 14,8 S24,16 28,8",
    };
}

/// <summary>Form einer DX7-Hüllkurve zum Zeichnen: Zeiten aus den Raten (angenähert), Pegel 0–99.</summary>
public static class FmEnvelopeShape
{
    /// <summary>Ungefähre Dauer einer Stufe in Sekunden (Rate 99 ≈ sofort, Rate 0 ≈ sehr lang).</summary>
    public static double StageSeconds(int rate, int fromLevel, int toLevel)
    {
        double distance = Math.Max(1, Math.Abs(toLevel - fromLevel)) / 99.0;
        return distance * 40.0 * Math.Pow(2.0, -Math.Clamp(rate, 0, 99) / 8.0);
    }

    /// <summary>
    /// Eckpunkte (Zeit in s, Pegel 0–99): Start bei L4, Stufen 1–3, Halten, Stufe 4 nach dem Loslassen.
    /// </summary>
    public static IReadOnlyList<(double Seconds, int Level)> Points(IReadOnlyList<int> rates, IReadOnlyList<int> levels, double holdSeconds)
    {
        ArgumentNullException.ThrowIfNull(rates);
        ArgumentNullException.ThrowIfNull(levels);
        List<(double Seconds, int Level)> points = [(0.0, levels[3])];
        double time = 0.0;
        int previousLevel = levels[3];
        for (int stageIndex = 0; stageIndex < 3; stageIndex++)
        {
            time += StageSeconds(rates[stageIndex], previousLevel, levels[stageIndex]);
            previousLevel = levels[stageIndex];
            points.Add((time, previousLevel));
        }

        time += holdSeconds;
        points.Add((time, previousLevel));
        time += StageSeconds(rates[3], previousLevel, levels[3]);
        points.Add((time, levels[3]));
        return points;
    }

    /// <summary>Gefüllter Pfad der Hüllkurve in einem Rechteck (Breite × Höhe), Zeitachse gestaucht (Wurzel).</summary>
    public static string PreviewPath(IReadOnlyList<int> rates, IReadOnlyList<int> levels, double width, double height)
    {
        IReadOnlyList<(double Seconds, int Level)> points = Points(rates, levels, 0.3);
        double totalScale = Math.Sqrt(Math.Max(0.01, points[^1].Seconds));
        System.Text.StringBuilder path = new("M0," + height.ToString(CultureInfo.InvariantCulture));
        foreach ((double seconds, int level) in points)
        {
            double x = Math.Sqrt(seconds) / totalScale * width;
            double y = height - (level / 99.0 * height);
            path.Append(" L").Append(x.ToString("0.0", CultureInfo.InvariantCulture)).Append(',').Append(y.ToString("0.0", CultureInfo.InvariantCulture));
        }

        path.Append(" L").Append(width.ToString(CultureInfo.InvariantCulture)).Append(',').Append(height.ToString(CultureInfo.InvariantCulture)).Append(" Z");
        return path.ToString();
    }
}

/// <summary>Pegeländerung durch die Tastatur-Skalierung (wie im Synthesizer), für die Vorschau.</summary>
public static class FmScalingPreview
{
    private static readonly int[] ExponentialScaleTable = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 11, 14, 16, 19, 23, 27, 33, 39, 47, 56, 66, 80, 94, 110, 126, 142, 158, 174, 190, 206, 222, 238, 250];

    /// <summary>Änderung des Pegels (interne Einheiten, positiv = lauter) an einer Note.</summary>
    public static int LevelChange(int noteNumber, FmOperatorSettings op)
    {
        ArgumentNullException.ThrowIfNull(op);
        int semitonesFromBreakPoint = noteNumber - (op.BreakPoint + 21);
        return semitonesFromBreakPoint >= 0
            ? Curve((semitonesFromBreakPoint + 1) / 3, op.RightDepth, op.RightCurve)
            : Curve((-semitonesFromBreakPoint + 1) / 3, op.LeftDepth, op.LeftCurve);
    }

    private static int Curve(int keyGroup, int depth, int curve)
    {
        int scale = curve is 0 or 3
            ? (keyGroup * depth * 329) >> 12
            : (ExponentialScaleTable[Math.Min(keyGroup, ExponentialScaleTable.Length - 1)] * depth * 329) >> 15;
        return curve < 2 ? -scale : scale;
    }
}

/// <summary>Anordnung des Algorithmus-Diagramms: Träger unten, Modulatoren darüber über ihren Zielen.</summary>
public static class FmDiagramLayout
{
    /// <summary>Knoten aller acht Operatoren.</summary>
    public static IReadOnlyList<FmDiagramNode> Nodes(FmPatch patch, int selectedOperator)
    {
        ArgumentNullException.ThrowIfNull(patch);
        const int count = FmPatch.OperatorCount;
        int[] rows = new int[count + 1];
        for (int number = 1; number <= count; number++)
        {
            rows[number] = Row(patch, number, new bool[count + 1]);
        }

        int maximumRow = Math.Max(1, rows.Skip(1).Max());
        double[] columns = new double[count + 1];
        double nextFreeColumn = 0.0;

        // Träger von links nach rechts, dann je Reihe die Modulatoren über der Mitte ihrer Ziele.
        for (int row = 0; row <= maximumRow; row++)
        {
            List<(int Number, double Desired)> inRow = [];
            for (int number = 1; number <= count; number++)
            {
                if (rows[number] != row)
                {
                    continue;
                }

                List<double> targetColumns = [.. Enumerable.Range(1, count)
                    .Where(target => target != number && patch.ModulationDepth(number, target) > 0.0 && rows[target] < row)
                    .Select(target => columns[target])];
                inRow.Add((number, targetColumns.Count > 0 ? targetColumns.Average() : double.MaxValue));
            }

            double lastColumn = double.MinValue;
            foreach ((int number, double desired) in inRow.OrderBy(entry => entry.Desired).ThenBy(entry => entry.Number))
            {
                double column = desired == double.MaxValue ? Math.Max(nextFreeColumn, lastColumn + 1.0) : Math.Max(desired, lastColumn + 1.0);
                columns[number] = column;
                lastColumn = column;
                nextFreeColumn = Math.Max(nextFreeColumn, column + 1.0);
            }
        }

        double minimumColumn = Enumerable.Range(1, count).Min(number => columns[number]);
        double maximumColumn = Enumerable.Range(1, count).Max(number => columns[number]);
        double span = Math.Max(1.0, maximumColumn - minimumColumn);
        return [.. Enumerable.Range(1, count).Select(number =>
        {
            FmOperatorSettings op = patch.Operator(number);
            return new FmDiagramNode(number, (columns[number] - minimumColumn) / span, 1.0 - ((double)rows[number] / maximumRow), op.IsCarrier, op.IsEnabled, number == selectedOperator);
        })];
    }

    /// <summary>Verbindungen (Tiefe &gt; 0) und die Rückkopplung.</summary>
    public static IReadOnlyList<FmDiagramEdge> Edges(FmPatch patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        List<FmDiagramEdge> edges = [];
        for (int modulator = 1; modulator <= FmPatch.OperatorCount; modulator++)
        {
            for (int target = 1; target <= FmPatch.OperatorCount; target++)
            {
                double depth = patch.ModulationDepth(modulator, target);
                if (depth > 0.0)
                {
                    edges.Add(new FmDiagramEdge(modulator, target, depth, false));
                }
            }
        }

        if (patch.FeedbackAmount > 0.0)
        {
            edges.Add(new FmDiagramEdge(patch.FeedbackSource, patch.FeedbackTarget, patch.FeedbackAmount, true));
        }

        return edges;
    }

    // Reihe = längster Weg über Modulationen bis zu einem Träger (Träger 0); Kreise werden abgeschnitten.
    private static int Row(FmPatch patch, int number, bool[] visiting)
    {
        if (patch.Operator(number).IsCarrier || visiting[number])
        {
            return 0;
        }

        visiting[number] = true;
        int row = 1;
        for (int target = 1; target <= FmPatch.OperatorCount; target++)
        {
            if (target != number && patch.ModulationDepth(number, target) > 0.0)
            {
                row = Math.Max(row, Row(patch, target, visiting) + 1);
            }
        }

        visiting[number] = false;
        return row;
    }
}

/// <summary>Reglerkurven und Anzeigen der Modulationsseite.</summary>
public static class FmKnobScales
{
    /// <summary>Reglerstellung 0 … 1 → Wert zwischen Minimum und Maximum (logarithmisch).</summary>
    public static double LogarithmicFromKnob(double knob, double minimum, double maximum)
        => minimum * Math.Pow(maximum / minimum, Math.Clamp(double.IsFinite(knob) ? knob : 0.0, 0.0, 1.0));

    /// <summary>Wert → Reglerstellung (logarithmisch).</summary>
    public static double KnobFromLogarithmic(double value, double minimum, double maximum)
        => Math.Clamp(Math.Log(Math.Max(minimum, value) / minimum) / Math.Log(maximum / minimum), 0.0, 1.0);

    /// <summary>Reglerstellung → Sekunden (Kurve x⁴: feine Auflösung bei kurzen Zeiten).</summary>
    public static double SecondsFromKnob(double knob, double maximumSeconds)
    {
        double clamped = Math.Clamp(double.IsFinite(knob) ? knob : 0.0, 0.0, 1.0);
        double seconds = maximumSeconds * clamped * clamped * clamped * clamped;
        return seconds < 0.01 ? Math.Round(seconds, 4) : seconds < 1.0 ? Math.Round(seconds, 3) : Math.Round(seconds, 2);
    }

    /// <summary>Sekunden → Reglerstellung.</summary>
    public static double KnobFromSeconds(double seconds, double maximumSeconds)
        => Math.Clamp(Math.Pow(Math.Max(0.0, seconds) / maximumSeconds, 0.25), 0.0, 1.0);

    /// <summary>„12 ms“, „1,25 s“.</summary>
    public static string FormatSeconds(double seconds, CultureInfo culture)
        => seconds < 1.0 ? Math.Round(seconds * 1000.0).ToString(CultureInfo.InvariantCulture) + " ms" : seconds.ToString(seconds < 10.0 ? "0.00" : "0.0", culture) + " s";

    /// <summary>„440 Hz“, „1,2 kHz“, „0,25 Hz“.</summary>
    public static string FormatHertz(double hertz, CultureInfo culture) => hertz switch
    {
        >= 1_000.0 => (hertz / 1_000.0).ToString(hertz >= 10_000.0 ? "0.0" : "0.00", culture) + " kHz",
        >= 100.0 => hertz.ToString("0", culture) + " Hz",
        >= 1.0 => hertz.ToString("0.00", culture) + " Hz",
        _ => hertz.ToString("0.000", culture) + " Hz",
    };

    /// <summary>Zahl mit Vorzeichen und typografischem Minus („+1,2“, „−0,5“, „0“).</summary>
    public static string FormatSigned(double value, string format, CultureInfo culture)
    {
        string number = Math.Abs(value).ToString(format, culture);
        bool isZero = number.All(character => character == '0' || !char.IsDigit(character));
        return isZero ? number : (value < 0.0 ? "−" : "+") + number;
    }
}

/// <summary>Kurvenformen der LFOs als Pfade (40 × 16).</summary>
public static class FmLfoShapes
{
    /// <summary>Pfad einer Wellenform.</summary>
    public static string PathFor(FmLfoWaveform waveform) => waveform switch
    {
        FmLfoWaveform.Sine => "M0,8 C5,-2 10,-2 15,8 S25,18 30,8 S38,0 40,4",
        FmLfoWaveform.Triangle => "M0,8 L5,1 L15,15 L25,1 L35,15 L40,8",
        FmLfoWaveform.SawUp => "M0,15 L13,1 L13,15 L26,1 L26,15 L40,1",
        FmLfoWaveform.SawDown => "M0,1 L13,15 L13,1 L26,15 L26,1 L40,15",
        FmLfoWaveform.Square => "M0,15 L0,1 L10,1 L10,15 L20,15 L20,1 L30,1 L30,15 L40,15",
        FmLfoWaveform.SampleAndHold => "M0,10 L6,10 L6,3 L13,3 L13,13 L20,13 L20,6 L27,6 L27,14 L34,14 L34,2 L40,2",
        _ => "M0,10 C4,10 4,3 8,3 S12,13 17,13 S22,6 27,6 S31,14 35,14 S38,4 40,4",
    };
}

/// <summary>Form einer Modulations-Hüllkurve als Pfad.</summary>
public static class FmModEnvelopeShape
{
    /// <summary>
    /// Gefüllter Pfad: Verzögerung, Anstieg, Halten, Abfall, ein Stück Halten, Ausklang. Die Zeitachse ist mit der Wurzel
    /// gestaucht, damit kurze und lange Zeiten gemeinsam lesbar sind.
    /// </summary>
    public static string Path(FmEnvelopeSettings settings, double width, double height)
    {
        ArgumentNullException.ThrowIfNull(settings);
        const double sustainSeconds = 0.5;
        double[] times = [settings.DelaySeconds, settings.AttackSeconds, settings.HoldSeconds, settings.DecaySeconds, sustainSeconds, settings.ReleaseSeconds];
        double[] scaled = [.. times.Select(seconds => Math.Sqrt(Math.Max(0.0, seconds)))];
        double total = Math.Max(1e-6, scaled.Sum());
        double x = 0.0;
        double Next(int index)
        {
            x += scaled[index] / total * width;
            return x;
        }

        double top = 1.0;
        double sustainY = height - (settings.Sustain * (height - top));
        string Point(double px, double py) => px.ToString("0.##", CultureInfo.InvariantCulture) + "," + py.ToString("0.##", CultureInfo.InvariantCulture);
        List<string> points = [Point(0, height)];
        points.Add(Point(Next(0), height));
        points.Add(Point(Next(1), top));
        points.Add(Point(Next(2), top));
        points.Add(Point(Next(3), sustainY));
        points.Add(Point(Next(4), sustainY));
        points.Add(Point(Next(5), height));
        return "M" + string.Join(" L", points) + " Z";
    }
}

/// <summary>Frequenzgang des Stimmenfilters (für die Anzeige).</summary>
public static class FmFilterResponse
{
    /// <summary>Pfad über 20 Hz … 20 kHz (logarithmisch), Pegel −36 … +18 dB; ohne Filter eine gerade Linie bei 0 dB.</summary>
    public static string Path(FmFilterSettings filter, double width, double height)
    {
        ArgumentNullException.ThrowIfNull(filter);
        const int pointCount = 60;
        const double topDecibels = 18.0;
        const double bottomDecibels = -36.0;
        double damping = 2.0 - (1.96 * filter.Resonance);
        List<string> points = [];
        for (int index = 0; index <= pointCount; index++)
        {
            double frequency = 20.0 * Math.Pow(1_000.0, index / (double)pointCount);
            double decibels = filter.Type == FmFilterType.Off ? 0.0 : 20.0 * Math.Log10(Math.Max(1e-6, Magnitude(filter.Type, frequency / filter.CutoffHz, damping)));
            double y = (topDecibels - Math.Clamp(decibels, bottomDecibels, topDecibels)) / (topDecibels - bottomDecibels) * height;
            double x = index / (double)pointCount * width;
            points.Add(x.ToString("0.##", CultureInfo.InvariantCulture) + "," + y.ToString("0.##", CultureInfo.InvariantCulture));
        }

        return "M" + string.Join(" L", points);
    }

    /// <summary>Betrag des Frequenzgangs (analoges Vorbild des Zustandsvariablen-Filters) bei w = f / fc.</summary>
    public static double Magnitude(FmFilterType type, double w, double damping)
    {
        double denominator = Math.Sqrt(Math.Pow(1.0 - (w * w), 2.0) + Math.Pow(damping * w, 2.0));
        return type switch
        {
            FmFilterType.LowPass12 => 1.0 / denominator,
            FmFilterType.LowPass24 => 1.0 / denominator / Math.Sqrt(Math.Pow(1.0 - (w * w), 2.0) + Math.Pow(1.848 * w, 2.0)),
            FmFilterType.HighPass => w * w / denominator,
            FmFilterType.BandPass => damping * w / denominator,
            FmFilterType.Notch => Math.Abs(1.0 - (w * w)) / denominator,
            _ => 1.0,
        };
    }
}
