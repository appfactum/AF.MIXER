using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Start;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Startseite: Die Stufe (Einsteiger, Standard, Experte) lässt sich schon dort umschalten.</summary>
public sealed class StartPageLevelTests
{
    [Fact]
    public void TheLevelCanBeChosenOnTheStartPage_AndTheWholeInterfaceFollows()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        StartPageViewModel start = main.StartPage;
        List<string> changed = [];
        start.PropertyChanged += (_, arguments) => changed.Add(arguments.PropertyName ?? string.Empty);

        start.LevelIndex = 0;
        Assert.Equal(0, start.LevelIndex);
        Assert.Equal(0, main.HeaderLevelIndex);
        Assert.True(start.Level.IsBeginner);
        Assert.True(main.Complexity.Arrangement.IsBeginner);
        Assert.True(main.Complexity.Mixer.IsBeginner);
        Assert.Contains(nameof(StartPageViewModel.LevelIndex), changed);

        start.LevelIndex = 2;
        Assert.True(start.Level.IsExpert);
        Assert.True(main.Complexity.Editor.IsExpert);
        Assert.False(start.IsContinueVisible); // „Weiterarbeiten“ gibt es nur für Einsteiger

        // Ungültige Werte ändern nichts.
        start.LevelIndex = 7;
        start.LevelIndex = -1;
        Assert.Equal(2, start.LevelIndex);
    }

    [Fact]
    public void TheSwitchFollowsTheMainWindow_AndShowsNothingWhenAreasDiffer()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        StartPageViewModel start = main.StartPage;
        List<string> changed = [];
        start.PropertyChanged += (_, arguments) => changed.Add(arguments.PropertyName ?? string.Empty);

        main.HeaderLevelIndex = 2;
        Assert.Equal(2, start.LevelIndex);
        Assert.Contains(nameof(StartPageViewModel.LevelIndex), changed);
        Assert.False(start.IsIndividualLevel);

        // Ein Bereich anders: keine der drei Stufen ist gewählt.
        main.Complexity.Mixer.Level = ComplexityLevel.Beginner;
        Assert.Equal(-1, start.LevelIndex);
        Assert.True(start.IsIndividualLevel);

        // Ein Klick auf der Startseite stellt wieder alle Bereiche gleich.
        start.LevelIndex = 1;
        Assert.False(start.IsIndividualLevel);
        Assert.True(main.Complexity.Mixer.IsStandard);
        Assert.True(main.Complexity.Arrangement.IsStandard);
    }
}
