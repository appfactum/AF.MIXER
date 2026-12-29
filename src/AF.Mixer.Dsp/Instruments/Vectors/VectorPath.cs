namespace AF.Mixer.Dsp.Instruments.Vectors;

/// <summary>Rechnet auf der Karte: fertige Wege, Lage auf einem Weg, Umlauf und Anteile der Quellen.</summary>
public static class VectorMap
{
    /// <summary>Breite der Karte gegenüber ihrer Höhe.</summary>
    public const double Aspect = 3.0;

    private const double Closest = 0.004;
    private const double Unheard = 0.006;

    /// <summary>Punkte einer fertigen Form; beim eigenen Weg die gezeichneten Punkte.</summary>
    public static VectorPoint[] PointsOf(VectorPathSettings path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return path.Shape switch
        {
            VectorPathShape.Circle => create(8, turn => new VectorPoint(0.5 + (0.36 * Math.Cos(Math.Tau * turn)), 0.5 + (0.36 * Math.Sin(Math.Tau * turn)))),
            VectorPathShape.Eight => create(12, turn => new VectorPoint(0.5 + (0.39 * Math.Sin(Math.Tau * turn)), 0.5 + (0.36 * Math.Sin(2.0 * Math.Tau * turn)))),
            VectorPathShape.Spiral => create(14, turn => spiral(turn * 14.0)),
            VectorPathShape.Star => create(5, turn => new VectorPoint(0.5 + (0.4 * Math.Cos((2.0 * Math.Tau * turn) - 1.0)), 0.5 + (0.4 * Math.Sin((2.0 * Math.Tau * turn) - 1.0)))),
            VectorPathShape.Zigzag => create(8, turn => new VectorPoint(0.08 + (turn * 0.96), (int)Math.Round(turn * 8.0) % 2 == 0 ? 0.2 : 0.8)),
            VectorPathShape.Custom when path.Points.Length >= 2 => (VectorPoint[])path.Points.Clone(),
            _ => [new VectorPoint(0.5, 0.5)],
        };

        static VectorPoint[] create(int count, Func<double, VectorPoint> point) => [.. Enumerable.Range(0, count).Select(index => point((double)index / count))];

        static VectorPoint spiral(double index)
        {
            double angle = index * 0.9;
            double radius = 0.05 + (index / 13.0 * 0.38);
            return new VectorPoint(0.5 + (radius * Math.Cos(angle)), 0.5 + (radius * 0.95 * Math.Sin(angle)));
        }
    }

    /// <summary>Zahl der Abschnitte eines Durchgangs.</summary>
    public static int SegmentCount(int pointCount, VectorPathEnd end) => Math.Max(1, end == VectorPathEnd.Loop ? pointCount : pointCount - 1);

    /// <summary>
    /// Lage auf dem Weg nach <paramref name="progress"/> Abschnitten seit dem Start. Nach dem ersten Durchgang geht es je
    /// nach <paramref name="end"/> ab dem Schleifenpunkt weiter, denselben Weg zurück oder gar nicht mehr.
    /// </summary>
    public static VectorPoint Along(ReadOnlySpan<VectorPoint> points, double progress, VectorPathEnd end, int loopStart, double smoothness)
    {
        int count = points.Length;
        if (count < 2 || !double.IsFinite(progress))
        {
            return count == 0 ? new VectorPoint(0.5, 0.5) : points[0];
        }

        loopStart = Math.Clamp(loopStart, 0, count - 2);
        progress = Math.Max(0.0, progress);
        int last = count - 1;
        if (end != VectorPathEnd.Loop)
        {
            if (progress > last)
            {
                double span = last - loopStart;
                double beyond = end == VectorPathEnd.Stay ? 0.0 : (progress - last) % (2.0 * span);
                progress = end == VectorPathEnd.Stay ? last : beyond <= span ? last - beyond : loopStart + (beyond - span);
            }

            int segment = Math.Min((int)progress, last - 1);
            return curve(points[Math.Max(0, segment - 1)], points[segment], points[segment + 1], points[Math.Min(last, segment + 2)], progress - segment, smoothness);
        }

        long step = (long)progress;
        return curve(points[index(step - 1)], points[index(step)], points[index(step + 1)], points[index(step + 2)], progress - step, smoothness);

        int index(long place) => place < 0 ? last : place < count ? (int)place : loopStart + (int)((place - count) % (count - loopStart));
    }

    /// <summary>Abweichung durch den Umlauf nach <paramref name="turns"/> Umläufen.</summary>
    public static VectorPoint OrbitAt(VectorOrbitShape shape, double size, double turns, double oval, double rotation)
    {
        if (size <= 0.0)
        {
            return default;
        }

        double angle = Math.Tau * turns;
        double radius = size * 0.3;
        (double sine, double cosine) = Math.SinCos(angle);
        double reach = shape switch
        {
            VectorOrbitShape.Flower => Math.Cos(3.0 * angle),
            VectorOrbitShape.Jitter => 1.35 * Math.Sin(angle * 5.3) * Math.Sin((angle * 2.1) + 0.7),
            _ => 1.0,
        };
        double across = radius * reach * cosine;
        double upright = shape == VectorOrbitShape.Pendulum ? 0.0 : radius * reach * sine * (oval * 2.0);
        if (shape == VectorOrbitShape.Jitter)
        {
            upright = radius * Math.Sin((angle * 3.7) + 1.3) * Math.Sin(angle * 1.7) * (oval * 2.0);
        }

        (double turnSine, double turnCosine) = Math.SinCos(Math.Tau * rotation);
        return new VectorPoint(((across * turnCosine) - (upright * turnSine)) / Aspect * 1.4, (across * turnSine) + (upright * turnCosine));
    }

    /// <summary>
    /// Anteile der Quellen an einem Ort (Summe 1). Ausgeschaltete Quellen erhalten 0, sehr ferne ebenfalls – sie werden
    /// dann gar nicht erst berechnet.
    /// </summary>
    public static void Weights(ReadOnlySpan<VectorSourceSettings> sources, double placeX, double placeY, double sharpness, Span<float> weights)
    {
        double power = 0.45 + (Math.Clamp(sharpness, 0.0, 1.0) * 1.9);
        double sum = 0.0;
        for (int index = 0; index < sources.Length; index++)
        {
            VectorSourceSettings source = sources[index];
            weights[index] = 0f;
            if (!source.IsEnabled)
            {
                continue;
            }

            double across = (placeX - source.X) * Aspect;
            double upright = placeY - source.Y;
            double reach = 0.35 + (1.3 * source.Reach);
            double nearness = Math.Pow(((((across * across) + (upright * upright)) / (reach * reach)) + Closest) * (1.0 / Closest), -power);
            weights[index] = (float)nearness;
            sum += nearness;
        }

        if (sum <= 0.0)
        {
            return;
        }

        float scale = (float)(1.0 / sum);
        float kept = 0f;
        for (int index = 0; index < sources.Length; index++)
        {
            weights[index] = MathF.Max(0f, (weights[index] * scale) - (float)Unheard);
            kept += weights[index];
        }

        for (int index = 0; index < sources.Length && kept > 0f; index++)
        {
            weights[index] /= kept;
        }
    }

    // Catmull-Rom durch vier Punkte, gemischt mit der geraden Strecke.
    private static VectorPoint curve(VectorPoint before, VectorPoint from, VectorPoint to, VectorPoint after, double part, double smoothness)
    {
        return new VectorPoint(blend(before.X, from.X, to.X, after.X), blend(before.Y, from.Y, to.Y, after.Y));

        double blend(double a, double b, double c, double d)
        {
            double straight = b + ((c - b) * part);
            double round = 0.5 * ((2.0 * b) + ((c - a) * part) + (((2.0 * a) - (5.0 * b) + (4.0 * c) - d) * part * part) + (((3.0 * b) - a - (3.0 * c) + d) * part * part * part));
            return straight + ((round - straight) * smoothness);
        }
    }
}
