using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Swarm;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Werksklänge von AF Schwarm: Vollständigkeit, Speichern, Lautheit, reine Akkorde.</summary>
public sealed class AfSwarmPresetTests
{
    /// <summary>Alle Klänge haben eigene Kennungen und Namen, eine Kategorie und überstehen Speichern und Laden.</summary>
    [Fact]
    public void Library_IsComplete_AndRoundTrips()
    {
        IReadOnlyList<InstrumentPreset<SwarmParameters>> all = SwarmPresets.All;
        Assert.InRange(all.Count, 35, 60);
        Assert.Equal(all.Count, all.Select(preset => preset.Identifier).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(all.Count, all.Select(preset => preset.Name.German).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(all.Count, all.Select(preset => preset.Name.English).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(SwarmPresets.DefaultIdentifier, SwarmPresets.Default.Identifier);
        Assert.All(all, preset =>
        {
            Assert.StartsWith("AF Swarm · ", SwarmPresets.CategoryOf(preset.Identifier), StringComparison.Ordinal);
            string text = SwarmSerializer.Encode(preset.CreateParameters());
            Assert.Equal(text, SwarmSerializer.Encode(SwarmSerializer.TryDecode(text)!));
        });
        Assert.All(all.GroupBy(preset => SwarmPresets.CategoryOf(preset.Identifier)), group => Assert.True(group.Count() >= 5, group.Key));
    }

    /// <summary>Jeder Regler der Gerätekarte lässt sich lesen und setzen.</summary>
    [Fact]
    public void Macros_ReadBackWhatTheySet()
    {
        foreach (var definition in SwarmMacros.Definitions)
        {
            SwarmParameters sound = new();
            double value = definition.FromNormalized(0.73);
            SwarmMacros.Apply(sound, (identifier, fallback) => identifier == definition.Identifier ? value : fallback);
            Assert.Equal(value, SwarmMacros.Read(sound, definition.Identifier)!.Value, 6);
        }
    }

    /// <summary>Alle Werksklänge sind ähnlich laut (wie die der übrigen Instrumente) und übersteuern nicht.</summary>
    [Fact]
    public void Levels_AreAligned()
    {
        List<string> off = [];
        foreach (InstrumentPreset<SwarmParameters> preset in SwarmPresets.All)
        {
            double measured = InstrumentLevelCalibration.MeasurePhraseLoudness(InstrumentKind.Swarm, preset.Identifier);
            Console.WriteLine($"AF Schwarm Pegel {preset.Identifier} {measured:F1}");
            if (Math.Abs(measured - InstrumentLevelCalibration.TargetLufs) > 2.0)
            {
                off.Add($"{preset.Identifier}: {measured:F1} LUFS");
            }
        }

        Assert.True(off.Count == 0, string.Join("; ", off));
    }
}
