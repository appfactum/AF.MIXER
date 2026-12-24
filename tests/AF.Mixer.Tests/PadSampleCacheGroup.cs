namespace AF.Mixer.Tests;

/// <summary>
/// Sammlung für Tests, die den gemeinsamen Klangspeicher von AF Pads leeren. Sie laufen nicht parallel zu anderen Tests:
/// Sonst verschwinden Klänge, die ein anderer Test gerade dort abgelegt hat.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PadSampleCacheGroup
{
    /// <summary>Name der Sammlung für <see cref="CollectionAttribute"/>.</summary>
    public const string Name = "PadSampleCache";
}
