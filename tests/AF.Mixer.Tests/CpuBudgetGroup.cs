namespace AF.Mixer.Tests;

/// <summary>
/// Sammlung für Tests, die Rechenzeit (Anteil eines Prozessorkerns, schneller als Echtzeit) oder Speicheranforderungen
/// im Audio-Pfad messen. Sie laufen nicht
/// parallel zu anderen Tests: Sonst teilen sie sich die Kerne mit ihnen, und die gemessene Zeit hängt davon ab, was
/// gerade nebenher läuft – auf einem Build-Rechner mit wenigen Kernen schlugen sie deshalb fehl.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class CpuBudgetGroup
{
    /// <summary>Name der Sammlung für <see cref="CollectionAttribute"/>.</summary>
    public const string Name = "CpuBudget";

    /// <summary>
    /// Faktor für alle Rechenzeit-Grenzen dieser Tests, aus der Umgebungsvariablen <c>AFMIXER_CPU_BUDGET_FACTOR</c>
    /// (Standard 1). Der Windows-Build auf GitHub läuft auf geteilten virtuellen Rechnern, die spürbar langsamer sind als
    /// ein Arbeitsrechner; dort gilt ein großzügigerer Faktor. Echte Verlangsamungen fallen trotzdem auf.
    /// </summary>
    public static double Factor { get; } =
        double.TryParse(Environment.GetEnvironmentVariable("AFMIXER_CPU_BUDGET_FACTOR"), NumberStyles.Float, CultureInfo.InvariantCulture, out double factor) && factor >= 1.0
            ? factor
            : 1.0;
}
