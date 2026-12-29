using System.ComponentModel;
using System.Xml.Linq;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Help;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Etappe 17, A3: F1-Hilfe und Hilfe-Center.</summary>
public sealed class HelpCenterTests
{
    [Fact]
    public void Articles_HaveTextsInBothLanguagesAndMostControlsBelongToOne()
    {
        ResxLocalization english = ResxLocalization.Load("en");
        ResxLocalization german = ResxLocalization.Load("de");
        foreach (HelpArticle article in HelpArticles.All)
        {
            foreach (string key in new[] { article.TitleKey, article.SummaryKey, article.BodyKey })
            {
                Assert.True(english.Has(key), "en " + key);
                Assert.True(german.Has(key), "de " + key);
            }
        }

        Assert.Equal("export", HelpArticles.ForHelpKey("Help_MasterAssistant")!.Id);
        Assert.Equal("mixer", HelpArticles.ForHelpKey("Help_MasterEffects")!.Id);
        Assert.Equal("history", HelpArticles.ForHelpKey("Help_HistoryStep")!.Id);
        Assert.Equal("instruments", HelpArticles.ForHelpKey("Help_Pads_Pages")!.Id);
        Assert.Equal("instruments", HelpArticles.ForHelpKey("Help_Vector_Sharpness")!.Id);
        Assert.Equal("instruments", HelpArticles.ForHelpKey("Help_Nebula_Spray")!.Id);
        Assert.Equal("instruments", HelpArticles.ForHelpKey("Help_Prisma_Magnet")!.Id);
        Assert.Equal("instruments", HelpArticles.ForHelpKey("Help_Materia_Material")!.Id);
        Assert.Null(HelpArticles.ForHelpKey("Print_Something"));
        Assert.Equal("arrangement", HelpArticles.ForHelpKey("Help_TrackColor")!.Id);
        Assert.Null(HelpArticles.ForHelpKey("Help_Trackless"));
        Assert.Equal("recording", HelpArticles.ForHelpKey("Help_Rec_Source")!.Id);
        Assert.Equal("recording", HelpArticles.ForHelpKey("Help_Rec_CdImport")!.Id);

        string[] helpKeys = [.. english.ResourceKeys.Where(key => key.StartsWith("Help_", StringComparison.Ordinal))];
        double mapped = helpKeys.Count(key => HelpArticles.ForHelpKey(key) is not null) / (double)helpKeys.Length;
        Assert.True(mapped > 0.8, $"only {mapped:P0} of {helpKeys.Length} help texts belong to an article");
    }

    [Fact]
    public void F1_ExplainsTheControlWithItsArticleAndRelatedControls()
    {
        using MainViewModel main = CreateMain(ResxLocalization.Load("en"));
        main.OpenHelpForElement("Help_MasterAssistant", "Master assistant", string.Empty);
        HelpCenterViewModel help = main.HelpCenter;

        Assert.True(help.IsElementPage);
        Assert.Equal("Master assistant", help.PageTitle);
        Assert.NotEmpty(help.Paragraphs);
        Assert.Equal("Export and mastering", help.RelatedArticleTitle);
        Assert.True(help.HasRelatedElements);
        Assert.All(help.RelatedElements, element => Assert.True(element.Key.StartsWith("Help_Master", StringComparison.Ordinal)));

        help.OpenRelatedArticleCommand.Execute(null);
        Assert.False(help.IsElementPage);
        Assert.Equal("export", help.SelectedTopicId);
        Assert.Contains(help.Paragraphs, paragraph => paragraph.IsBullet);
        Assert.True(help.HasShowMe);

        help.BackCommand.Execute(null);
        Assert.True(help.IsElementPage);
        Assert.Equal("Master assistant", help.PageTitle);

        // Ohne Element: Startseite bzw. zuletzt gezeigte Seite, nichts geht verloren.
        main.OpenHelpCommand.Execute(null);
        Assert.True(help.IsElementPage);
    }

    [Fact]
    public void Search_FindsArticlesControlsAndRunsCommands()
    {
        using MainViewModel main = CreateMain(ResxLocalization.Load("en"));
        HelpCenterViewModel help = main.HelpCenter;
        help.SearchText = "loudness";
        Assert.True(help.IsSearching);
        Assert.Contains(help.Results, result => result.Kind == HelpResultKind.Article && result.Key == "export");
        Assert.Contains(help.Results, result => result.Kind == HelpResultKind.HelpText && result.Key.StartsWith("Help_Loudness", StringComparison.Ordinal));

        help.SearchText = "history";
        HelpResult command = help.Results.First(result => result.Kind == HelpResultKind.Command);
        help.OpenResultCommand.Execute(command);
        Assert.True(main.IsHistoryOpen);

        help.SearchText = "qqqzzzxx";
        Assert.True(help.HasNoResults);
        help.ClearSearchCommand.Execute(null);
        Assert.False(help.IsSearching);
    }

    [Fact]
    public void Articles_ShowTheViewStartTheCoachAndListShortcuts()
    {
        using MainViewModel main = CreateMain(ResxLocalization.Load("en"));
        HelpCenterViewModel help = main.HelpCenter;
        help.OpenTopicCommand.Execute("mixer");
        Assert.Equal("Mixer and loudness", help.PageTitle);
        help.ShowMeCommand.Execute(null);
        Assert.Equal(WorkspaceView.Mixer, main.ActiveView);
        Assert.True(help.HasCoachPath);
        help.StartCoachCommand.Execute(null);
        Assert.Equal("mix", main.Coach.ActivePath?.Identifier);

        help.OpenTopicCommand.Execute(HelpArticles.ShortcutsId);
        Assert.True(help.IsShortcutsPage);
        Assert.False(help.HasShowMe);
        Assert.NotEmpty(help.Shortcuts);
        Assert.Equal("F1", main.ShortcutTextFor(main.OpenHelpCommand));
        Assert.Contains("F1", main.ShortcutTextFor(main.ShowKeyboardShortcutsCommand), StringComparison.Ordinal);
        Assert.NotEqual("F1", main.ShortcutTextFor(main.ShowKeyboardShortcutsCommand));
    }

    [Fact]
    public void LanguageSwitch_RefreshesTheOpenPage()
    {
        ResxLocalization localization = ResxLocalization.Load("en");
        using MainViewModel main = CreateMain(localization);
        HelpCenterViewModel help = main.HelpCenter;
        help.OpenTopicCommand.Execute("history");
        Assert.Equal("History and time travel", help.PageTitle);
        localization.SetCulture(CultureInfo.GetCultureInfo("de"));
        Assert.Equal("Verlauf und Zeitreise", help.PageTitle);
        Assert.Equal("Erste Schritte", help.Topics[0].Title);
    }

    private static MainViewModel CreateMain(ILocalizationService localization)
        => new(localization, new FakeThemeService(), new FakeAudioOutputService(), new FakeFileDialogService(), new ImmediateDialogService(), new FakeMidiInputService(), new InMemorySettingsStore());

    /// <summary>Die echten Texte aus Strings.resx bzw. Strings.de.resx.</summary>
    internal sealed class ResxLocalization : ILocalizationService
    {
        private readonly Dictionary<string, string> _english;
        private readonly Dictionary<string, string> _german;

        private ResxLocalization(Dictionary<string, string> english, Dictionary<string, string> german, CultureInfo culture)
        {
            _english = english;
            _german = german;
            CurrentCulture = culture;
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        public event EventHandler? CultureChanged;

        public CultureInfo CurrentCulture { get; private set; }

        public IReadOnlyList<string> ResourceKeys => [.. _english.Keys.Order(StringComparer.Ordinal)];

        public string this[string resourceKey]
            => (CurrentCulture.TwoLetterISOLanguageName == "de" && _german.TryGetValue(resourceKey, out string? german) ? german : null)
               ?? (_english.TryGetValue(resourceKey, out string? english) ? english : $"[{resourceKey}]");

        public static ResxLocalization Load(string language)
        {
            string folder = RepositoryFolder();
            return new ResxLocalization(Read(Path.Combine(folder, "Strings.resx")), Read(Path.Combine(folder, "Strings.de.resx")), CultureInfo.GetCultureInfo(language));
        }

        public bool Has(string key) => (CurrentCulture.TwoLetterISOLanguageName == "de" ? _german : _english).ContainsKey(key);

        public void SetCulture(CultureInfo culture)
        {
            CurrentCulture = culture;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
            CultureChanged?.Invoke(this, EventArgs.Empty);
        }

        private static Dictionary<string, string> Read(string path)
            => XDocument.Load(path).Root!.Elements("data").ToDictionary(element => (string)element.Attribute("name")!, element => (string?)element.Element("value") ?? string.Empty);

        private static string RepositoryFolder()
        {
            string? folder = AppContext.BaseDirectory;
            while (folder is not null && !File.Exists(Path.Combine(folder, "src", "AF.Mixer.App", "Resources", "Strings.resx")))
            {
                folder = Path.GetDirectoryName(folder);
            }

            if (folder is null)
            {
                string sibling = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "afmixer"));
                folder = File.Exists(Path.Combine(sibling, "src", "AF.Mixer.App", "Resources", "Strings.resx")) ? sibling : null;
            }

            return Path.Combine(folder ?? throw new InvalidOperationException("Repository nicht gefunden."), "src", "AF.Mixer.App", "Resources");
        }
    }
}
