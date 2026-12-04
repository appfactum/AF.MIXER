using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Projekt öffnen: sichtbare Rückmeldung, solange geladen wird.</summary>
public sealed class OpenProjectFeedbackTests
{
    private static (MainViewModel Main, AudioRecoveryTests.ImmediateDialogService Dialogs) Create()
    {
        AudioRecoveryTests.ImmediateDialogService dialogs = new();
        MainViewModel main = new(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            new AudioRecoveryTests.FakeAudioOutputService(),
            new AudioRecoveryTests.FakeFileDialogService(),
            dialogs,
            new AudioRecoveryTests.FakeMidiInputService());
        return (main, dialogs);
    }

    [Fact]
    public async Task Opening_ShowsTheBusyIndicatorWithTheProjectName_AndClosesIt()
    {
        (MainViewModel main, AudioRecoveryTests.ImmediateDialogService dialogs) = Create();
        using MainViewModel disposable = main;
        string path = Path.Combine(Path.GetTempPath(), "Mein Stück " + Guid.NewGuid().ToString("N")[..6] + ProjectSerializer.FileExtension);
        try
        {
            main.Project.Name = "Mein Stück";
            await ProjectSerializer.SaveAsync(main.Project, path);
            List<bool> states = [];
            main.PropertyChanged += (_, arguments) =>
            {
                if (arguments.PropertyName == nameof(MainViewModel.IsOpeningProject))
                {
                    states.Add(main.IsOpeningProject);
                }
            };

            Assert.True(await main.OpenProjectFileAsync(path));
            (string title, string detail) = Assert.Single(dialogs.BusyShown);
            Assert.Equal("Busy_OpeningProject", title);
            Assert.Equal(Path.GetFileNameWithoutExtension(path), detail);
            Assert.Equal(1, dialogs.BusyClosed);
            Assert.Equal(2, states.Count);
            Assert.True(states[0]);
            Assert.False(states[1]);
            Assert.False(main.IsOpeningProject);
            Assert.Contains("Status_OpenedProject", main.StatusText, StringComparison.Ordinal);
        }
        finally
        {
            TestFiles.DeleteFile(path);
        }
    }

    [Fact]
    public async Task AFailedOpen_AlsoClosesTheIndicator_AndNamesTheReason()
    {
        (MainViewModel main, AudioRecoveryTests.ImmediateDialogService dialogs) = Create();
        using MainViewModel disposable = main;
        string path = Path.Combine(Path.GetTempPath(), "kaputt-" + Guid.NewGuid().ToString("N") + ProjectSerializer.FileExtension);
        try
        {
            await File.WriteAllTextAsync(path, "das ist kein Projekt");
            Assert.False(await main.OpenProjectFileAsync(path));
            Assert.Single(dialogs.BusyShown);
            Assert.Equal(1, dialogs.BusyClosed);
            Assert.False(main.IsOpeningProject);
            Assert.StartsWith("Status_OpenFailed", main.StatusText, StringComparison.Ordinal);
        }
        finally
        {
            TestFiles.DeleteFile(path);
        }
    }
}
