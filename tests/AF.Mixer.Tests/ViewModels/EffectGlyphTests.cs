using System.Text.RegularExpressions;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Menus;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Symbole vor den Effektnamen im Menü „Effekt hinzufügen“.</summary>
public sealed class EffectGlyphTests
{
    /// <summary>Jeder eingebaute Effekt steht mit dem Symbol seiner Art im Menü.</summary>
    [Fact]
    public void AddEffectMenu_ShowsTheGlyphOfEveryBuiltInEffect()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        DeviceTargetViewModel target = main.Devices!.Targets[0];

        IEnumerable<string?> glyphKinds = target.AddEffectMenu.Take(EffectCatalog.Kinds.Count).Select(entry => entry.GlyphKind);

        Assert.Equal(EffectCatalog.Kinds.Select(kindInfo => kindInfo.Identifier), glyphKinds);
        Assert.Null(MenuEntryViewModel.Separator().GlyphKind);
    }

    /// <summary>Für jeden Effekt ist ein eigenes Symbol gezeichnet, kein Symbol kommt zweimal vor.</summary>
    [Fact]
    public void EveryBuiltInEffect_HasItsOwnDrawing()
    {
        string source = File.ReadAllText(Path.Combine(SwarmEditorTests.RepositoryFolder(), "src", "AF.Mixer.App", "Controls", "EffectGlyph.cs"));
        Dictionary<string, string> drawings = Regex.Matches(source, @"\[""(?<kind>\w+)""\] = (?<drawing>[^\r\n]+)")
            .ToDictionary(match => match.Groups["kind"].Value, match => match.Groups["drawing"].Value);

        Assert.All(EffectCatalog.Kinds, kindInfo => Assert.Contains(kindInfo.Identifier, drawings.Keys));
        Assert.Contains("plugin", drawings.Keys);
        Assert.Equal(drawings.Count, drawings.Values.Distinct().Count());
    }
}
