namespace AF.Mixer.Visuals.Styles;

/// <summary>Klang, der sich von seiner Quelle entfernt: Weiter draußen ist zu sehen, was früher zu hören war.</summary>
internal static class SoundTrail
{
    /// <summary>Stärke eines Frequenzbands vor einer Weile, zwischen zwei Messungen geglättet – so wandert der Klang ruckfrei.</summary>
    public static float Heard(VisualScene scene, double age, int band)
    {
        double steps = (scene.History.Clock - age) / SoundHistory.StepSeconds;
        double earlier = Math.Floor(steps);
        float before = scene.History.At(earlier * SoundHistory.StepSeconds)[band];
        float after = scene.History.At((earlier + 1.0) * SoundHistory.StepSeconds)[band];
        return before + ((after - before) * (float)(steps - earlier));
    }

    /// <summary>Misst drei benachbarte Frequenzbänder entlang des Wegs, weich verlaufend.</summary>
    /// <param name="scene">Inhalt des Bildes.</param>
    /// <param name="band">Erstes Frequenzband.</param>
    /// <param name="travelSeconds">So lange braucht der Klang bis ans Ende des Wegs.</param>
    /// <param name="amplitudes">Ergebnis, von der Quelle nach außen.</param>
    /// <returns>Die größte Stärke auf dem Weg.</returns>
    public static float Measure(VisualScene scene, int band, double travelSeconds, Span<float> amplitudes)
    {
        const int SmoothingPasses = 6;
        for (int point = 0; point < amplitudes.Length; point++)
        {
            double age = point / (amplitudes.Length - 1.0) * travelSeconds;
            float amplitude = (Heard(scene, age, band) + Heard(scene, age, band + 3) + Heard(scene, age, band + 6)) / 3f;
            amplitudes[point] = amplitude * amplitude;
        }

        for (int pass = 0; pass < SmoothingPasses; pass++)
        {
            float before = amplitudes[0];
            for (int point = 1; point < amplitudes.Length - 1; point++)
            {
                float own = amplitudes[point];
                amplitudes[point] = (before + own + own + amplitudes[point + 1]) * 0.25f;
                before = own;
            }
        }

        float loudest = 0f;
        foreach (float amplitude in amplitudes)
        {
            loudest = MathF.Max(loudest, amplitude);
        }

        return loudest;
    }
}
