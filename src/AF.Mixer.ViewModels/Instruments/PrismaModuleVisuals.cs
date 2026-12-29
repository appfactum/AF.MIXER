using AF.Mixer.Dsp.Instruments.Prisma;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Bilder der Karten von AF Prisma.</summary>
internal static class PrismaModuleVisuals
{
    private const int LinePoints = 120;
    private const int ShownPartials = 24;

    /// <summary>Stärke der ersten Teiltöne.</summary>
    internal static ModuleVisualData Source(PrismaSpectrum? spectrum)
    {
        int frame = spectrum is null ? 0 : Math.Min(spectrum.FrameCount - 1, (int)(spectrum.FramesPerSecond * 0.3));
        double[] levels = [.. Enumerable.Range(0, ShownPartials).Select(partial => spectrum?.LevelAt(partial, frame) ?? (0.2 + (0.6 / (partial + 1.0))))];
        double loudest = Math.Max(1e-6, levels.Max());
        return ModuleVisualData.BarsOf([.. levels.Select(level => Math.Max(0.03, Math.Pow(level / loudest, 0.45)))]);
    }

    /// <summary>Die vier Anteile von B.</summary>
    internal static ModuleVisualData Morph(PrismaParameters sound)
        => ModuleVisualData.BarsOf([.. Enum.GetValues<PrismaMorphShare>().Select(share => Math.Max(0.05, PrismaEditorViewModel.ReadShare(sound, share)))]);

    /// <summary>Lage der Teiltöne nach der Brechung: gerade Linie = unverändert.</summary>
    internal static ModuleVisualData Refraction(PrismaParameters sound, IReadOnlyList<PrismaSpectrum?> spectra)
    {
        (double Before, double After)[] partials = PrismaPreview.Refracted(sound, spectra, ShownPartials);
        return ModuleVisualData.Line([.. partials.Select((partial, index) => new VisualPoint(index / (ShownPartials - 1.0), Math.Clamp(0.1 + (partial.After / 6.0), 0.02, 0.98)))]);
    }

    /// <summary>Kurve des Reliefs.</summary>
    internal static ModuleVisualData Relief(PrismaParameters sound)
    {
        double range = Math.Log2(PrismaPreview.HighestHertz / PrismaPreview.LowestHertz);
        return ModuleVisualData.Line([.. Enumerable.Range(0, LinePoints).Select(index =>
        {
            double place = index / (LinePoints - 1.0);
            double decibels = PrismaPreview.ReliefDecibels(sound, PrismaPreview.LowestHertz * Math.Pow(2.0, range * place), sound.BrightnessOffset * 4.0);
            return new VisualPoint(place, Math.Clamp(0.78 * (1.0 + (decibels / PrismaPreview.ReliefRange)), 0.03, 0.97));
        })]);
    }

    /// <summary>Wie lange die Teiltöne klingen, vom tiefsten zum höchsten.</summary>
    internal static ModuleVisualData Fade(PrismaParameters sound)
    {
        double damping = Math.Clamp(sound.Damping + sound.DampingOffset, 0.0, 1.0);
        return ModuleVisualData.BarsOf([.. Enumerable.Range(1, ShownPartials).Select(partial => Math.Clamp(1.0 / (1.0 + (damping * damping * partial * 1.6)), 0.05, 1.0))]);
    }

    /// <summary>Verteilung im Raum.</summary>
    internal static ModuleVisualData Fan(PrismaParameters sound)
    {
        double spread = Math.Clamp(sound.Spread + sound.SpreadOffset, 0.0, 1.0) * sound.Width;
        List<VisualPoint> points = [];
        for (int ray = 0; ray < 7; ray++)
        {
            points.Add(new VisualPoint(0.5, 0.06));
            points.Add(new VisualPoint(0.5 + ((ray - 3) / 6.5 * spread), 0.92 - (0.02 * Math.Pow(ray - 3, 2.0))));
        }

        points.Add(new VisualPoint(0.5, 0.06));
        return ModuleVisualData.Line(points);
    }

    /// <summary>Stimmen: ein Balken je Unisono-Stimme.</summary>
    internal static ModuleVisualData Voices(PrismaParameters sound)
        => ModuleVisualData.BarsOf([.. Enumerable.Range(0, Math.Min(sound.VoiceCount, 16)).Select(index => index % Math.Max(1, sound.Unison) == 0 ? 0.8 : 0.45)]);

    /// <summary>Ausgang: Lautstärke und Breite.</summary>
    internal static ModuleVisualData Output(PrismaParameters sound) => ModuleVisualData.BarsOf([sound.Volume, sound.Width]);
}
