namespace AF.Mixer.Tests;

/// <summary>
/// Sammlung für Tests, die Rechenzeit messen (Anteil eines Prozessorkerns, schneller als Echtzeit). Sie laufen nicht
/// parallel zu anderen Tests: Sonst teilen sie sich die Kerne mit ihnen, und die gemessene Zeit hängt davon ab, was
/// gerade nebenher läuft – auf einem Build-Rechner mit wenigen Kernen schlugen sie deshalb fehl.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class CpuBudgetGroup
{
    /// <summary>Name der Sammlung für <see cref="CollectionAttribute"/>.</summary>
    public const string Name = "CpuBudget";
}
