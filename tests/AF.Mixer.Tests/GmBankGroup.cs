namespace AF.Mixer.Tests;

/// <summary>
/// Sammlung für Tests, die die Klangbank des AF GMSynth wechseln. Die Bank gilt für das ganze Programm, und jedes neue
/// Hauptfenster-Modell setzt sie: Liefen andere Tests gleichzeitig, tauschten sie die Bank mitten im Test aus.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class GmBankGroup
{
    /// <summary>Name der Sammlung für <see cref="CollectionAttribute"/>.</summary>
    public const string Name = "GmBank";
}
