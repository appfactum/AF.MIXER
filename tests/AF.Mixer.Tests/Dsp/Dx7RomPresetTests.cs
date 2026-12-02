using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Mitgelieferte DX7-Bänke als Presets: eindeutig, vollständig, spielbar und im Klangmenü gruppiert.</summary>
public sealed class Dx7RomPresetTests
{
    private static readonly string[] Banks = ["ROM 1A", "ROM 1B", "ROM 2A", "ROM 2B", "ROM 3A", "ROM 3B", "ROM 4A", "ROM 4B"];

    [Fact]
    public void RomPresets_HaveUniqueNamesAndIdentifiersInBankOrder()
    {
        IReadOnlyList<Dx7RomPreset> presets = Dx7RomPresets.All;
        Assert.Equal(193, presets.Count);
        Assert.Equal(presets.Count, presets.Select(preset => preset.Identifier).Distinct().Count());
        Assert.Equal(presets.Count, presets.Select(preset => preset.Name.Trim().ToUpperInvariant()).Distinct().Count());
        Assert.Equal("BRASS   1", presets[0].Name);
        Assert.Equal("ROM 1A", presets[0].Bank);
        Assert.Equal(Banks, presets.Select(preset => preset.Bank).Distinct().ToArray());

        // Gleichnamige Werks-Presets von AF.MIXER haben Vorrang (z. B. „Marimba“).
        Assert.DoesNotContain(presets, preset => preset.Name.Equals("MARIMBA", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void RomPresets_DecodeToTheirOwnNameAndPlay()
    {
        float[] left = new float[256];
        float[] right = new float[256];
        foreach (Dx7RomPreset preset in Dx7RomPresets.All)
        {
            Dx7VoiceData voice = preset.CreateVoice();
            Assert.Equal(preset.Name, voice.Name.TrimEnd());
            FmSynthesizer synthesizer = new(voice);
            synthesizer.Prepare(48_000, 256);
            synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f));
            double peak = 0.0;
            for (int blockIndex = 0; blockIndex < 60; blockIndex++)
            {
                synthesizer.Render(left, right);
                peak = Math.Max(peak, left.Max(Math.Abs));
            }

            Assert.True(double.IsFinite(peak) && peak < 4.0, preset.Identifier);
        }
    }

    [Fact]
    public void Catalog_ListsTheAfMixerLibraryByCategoryThenTheBanks()
    {
        IReadOnlyList<InstrumentPresetInfo> presets = InstrumentCatalog.PresetsFor(InstrumentKind.FmSynth);
        int libraryCount = 12 + FmFactoryPresets.All.Count;
        Assert.Equal(libraryCount + 193, presets.Count);
        Assert.Equal(FmPresetCategories.Keys, presets[0].Category);
        Assert.Equal(FmPresetCategories.Expressive, presets[libraryCount - 1].Category);
        string[] libraryCategories = [.. presets.Take(libraryCount).Select(preset => preset.Category!).Distinct()];
        Assert.Equal(FmPresetCategories.All, libraryCategories);
        Assert.Equal("ROM 1A", presets[libraryCount].Category);
        Assert.Equal("BRASS   1", presets[libraryCount].Name.English);
        Assert.Equal("ROM 4B", presets[^1].Category);

        TrackDefinition track = new() { InstrumentKind = InstrumentKind.FmSynth, PresetIdentifier = "dx7rom.e-piano-1" };
        Assert.Equal("E.PIANO 1", InstrumentCatalog.DescribeSound(track, CultureInfo.InvariantCulture));
        Assert.Equal("E.PIANO 1", ((FmSynthesizer)InstrumentFactory.CreateForTrack(track)).Patch.Name);
    }
}
