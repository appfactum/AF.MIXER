namespace AF.Mixer.Dsp.Instruments.Nebula;

/// <summary>Was die Oberfläche von AF Nebula zum Zeichnen braucht: Farben und Aufnahmen der Wolken.</summary>
public static class NebulaPreview
{
    /// <summary>Kennfarben der vier Wolken (RGB).</summary>
    public static IReadOnlyList<uint> CloudColors { get; } = [0x5FD0C5, 0xEC8CBE, 0x5C96F5, 0xF4D66E];

    /// <summary>Aufnahme einer Wolke; null bei Live-Eingang oder fehlender Datei. Rechnet beim ersten Mal, also nicht im Echtzeit-Thread aufrufen.</summary>
    public static NebulaRecording? RecordingOf(NebulaCloudSettings cloud)
    {
        ArgumentNullException.ThrowIfNull(cloud);
        return NebulaRuntime.Load(cloud);
    }

    /// <summary>Hüllkurve eines Korns 0 … 1 an einer Stelle 0 … 1.</summary>
    public static double WindowAt(NebulaCloudSettings cloud, double share)
    {
        ArgumentNullException.ThrowIfNull(cloud);
        double peak = 0.5 + (0.48 * cloud.Tilt);
        double attack = Math.Max(0.01, peak * cloud.Softness);
        double fall = Math.Min(0.99, 1.0 - ((1.0 - peak) * cloud.Softness));
        return share <= 0.0 || share >= 1.0 ? 0.0 : share < attack ? NebulaKernel.Rise((float)(share / attack)) : share <= fall ? 1.0 : NebulaKernel.Rise((float)((1.0 - share) / (1.0 - fall)));
    }
}
