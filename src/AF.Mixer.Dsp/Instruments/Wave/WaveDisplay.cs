namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>
/// Wellen für die Anzeige im Editor (außerhalb des Echtzeit-Threads): einzelne Wellen einer Tabelle, der Stapel für die
/// 3D-Ansicht und die gespielte Welle mit angewendeten Phasen- und Form-Warps.
/// </summary>
public static class WaveDisplay
{
    /// <summary>Welle an einer Position 0 … 1 (zwischen zwei Wellen überblendet, mit „Stufen“ die nächste).</summary>
    public static float[] Frame(Wavetable table, double position, int points, bool isStepped = false)
    {
        ArgumentNullException.ThrowIfNull(table);
        points = Math.Clamp(points, 8, Wavetable.FrameSize);
        float[] result = new float[points];
        for (int index = 0; index < points; index++)
        {
            result[index] = Read(table, position, isStepped, (double)index / points);
        }

        return result;
    }

    /// <summary>Bis zu <paramref name="maximumFrames"/> gleichmäßig verteilte Wellen der Tabelle (für den 3D-Stapel).</summary>
    public static IReadOnlyList<float[]> Stack(Wavetable table, int maximumFrames, int points)
    {
        ArgumentNullException.ThrowIfNull(table);
        int count = Math.Clamp(Math.Min(maximumFrames, table.FrameCount), 1, Wavetable.MaximumFrameCount);
        float[][] frames = new float[count][];
        for (int index = 0; index < count; index++)
        {
            double position = count == 1 ? 0.0 : (double)index / (count - 1);
            frames[index] = Frame(table, position, points, isStepped: true);
        }

        return frames;
    }

    /// <summary>
    /// Die gespielte Welle eines Oszillators: Position, dann beide Warp-Plätze (Phase und Form; FM, Ring und Spektral-Warps
    /// hängen vom Klang ab und werden in der Anzeige nicht nachgerechnet).
    /// </summary>
    public static float[] Cycle(Wavetable table, WaveOscillatorSettings oscillator, double position, int points)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(oscillator);
        points = Math.Clamp(points, 8, Wavetable.FrameSize);
        float[] result = new float[points];
        WaveWarpSettings[] warps = oscillator.Warps;
        for (int index = 0; index < points; index++)
        {
            double phase = (double)index / points;
            bool isSilent = false;
            foreach (WaveWarpSettings warp in warps)
            {
                if (WaveWarpSettings.GroupOf(warp.Type) == WaveWarpGroup.Phase)
                {
                    isSilent |= WaveWarpMath.IsGated(warp.Type, warp.Amount, phase);
                    phase = WaveWarpMath.WarpPhase(warp.Type, warp.Amount, phase);
                }
            }

            float value = isSilent ? 0f : Read(table, position, oscillator.IsStepped, phase);
            foreach (WaveWarpSettings warp in warps)
            {
                if (WaveWarpSettings.GroupOf(warp.Type) == WaveWarpGroup.Form)
                {
                    value = WaveWarpMath.WarpValue(warp.Type, warp.Amount, value, 1f);
                }
            }

            result[index] = oscillator.Character switch
            {
                WaveCharacter.Bits8 => MathF.Round(value * 127f) / 127f,
                WaveCharacter.Bits12 => MathF.Round(value * 2_047f) / 2_047f,
                _ => value,
            };
        }

        return result;
    }

    private static float Read(Wavetable table, double position, bool isStepped, double phase)
    {
        double framePosition = Math.Clamp(position, 0.0, 1.0) * (table.FrameCount - 1);
        if (isStepped)
        {
            framePosition = Math.Round(framePosition);
        }

        int first = (int)Math.Floor(framePosition);
        int second = Math.Min(table.FrameCount - 1, first + 1);
        double blend = framePosition - first;
        double sampleIndex = (phase - Math.Floor(phase)) * Wavetable.FrameSize;
        int left = (int)sampleIndex;
        int right = (left + 1) % Wavetable.FrameSize;
        double fraction = sampleIndex - left;
        ReadOnlySpan<float> a = table.Frame(first);
        ReadOnlySpan<float> b = table.Frame(second);
        double valueA = a[left] + ((a[right] - a[left]) * fraction);
        double valueB = b[left] + ((b[right] - b[left]) * fraction);
        return (float)(valueA + ((valueB - valueA) * blend));
    }
}
