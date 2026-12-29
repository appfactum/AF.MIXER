using AF.Mixer.Dsp.Effects;
using AF.Mixer.Engine.Effects;
using AF.Mixer.Model;
using AF.Mixer.Tests.Plugins;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Assist;
using AF.Mixer.ViewModels.Settings;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Master-Assistent mit Plugins auf der Summe (eigene Gruppe: die Plugin-Anbindung gilt für die ganze Anwendung).</summary>
[Collection(nameof(PluginSandboxCollection))]
public sealed class MasterAssistantPluginTests
{
    /// <summary>Auch ein lautes Plugin auf der Summe zählt beim Vergleich mit, ob es im Vorschlag aktiv bleibt oder nicht.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Compare_IsEquallyLoudWithAPluginOnTheMaster(bool bypassesExisting)
    {
        const string PluginKind = EffectChainRuntime.PluginKindPrefix + "test:loud";
        using MainViewModel main = new(new KeyEchoLocalization(), new FakeThemeService(), new FakeAudioOutputService(), new FakeFileDialogService(), new ImmediateDialogService(), new FakeMidiInputService(), new InMemorySettingsStore());
        Func<EffectDefinition, AudioEffect?>? previousFactory = EffectChainRuntime.PluginEffectFactory;
        EffectChainRuntime.PluginEffectFactory = definition => definition.Kind == PluginKind
            ? EffectCatalog.Create(LimiterEffect.Kind, new Dictionary<string, double> { ["inputGain"] = 18.0 })
            : previousFactory?.Invoke(definition);
        try
        {
            ProjectDocument project = MasterAssistantTests.SteadyProject();
            project.MasterEffects[0] = new EffectDefinition { Kind = PluginKind };
            main.LoadProject(project, projectFilePath: null);
            MasterAssistantViewModel assistant = main.CreateMasterAssistant();
            assistant.BypassesExisting = bypassesExisting;
            await assistant.AnalyzeAsync();
            Assert.False(assistant.HasError, assistant.ErrorText);

            double masteredLufs = MasterAssistantTests.ExportedLufs(main.Project) + main.PlaybackEngineForPreview!.MonitorTrimDecibels;
            assistant.CompareMode = MasterCompareMode.Original;
            double originalLufs = MasterAssistantTests.ExportedLufs(main.Project) + main.PlaybackEngineForPreview.MonitorTrimDecibels;
            Assert.InRange(masteredLufs - originalLufs, -0.7, 0.7);
            assistant.Close(applied: false);
        }
        finally
        {
            EffectChainRuntime.PluginEffectFactory = previousFactory;
        }
    }
}
