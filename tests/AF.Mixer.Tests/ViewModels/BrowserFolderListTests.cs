using AF.Mixer.ViewModels;

namespace AF.Mixer.Tests.ViewModels;

public sealed class BrowserFolderListTests
{
    [Fact]
    public void FilesTab_IsAFlatListWithParentEntryFirst()
    {
        string root = Path.Combine(Path.GetTempPath(), "afmixer-browser-" + Guid.NewGuid().ToString("N"));
        string sub = Path.Combine(root, "Drums");
        Directory.CreateDirectory(Path.Combine(sub, "Kicks"));
        File.WriteAllBytes(Path.Combine(sub, "kit.sf2"), new byte[2048]);
        try
        {
            using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
            main.AppSettings.SoundFolders.Clear();
            main.AppSettings.SoundFolders.Add(root);
            BrowserViewModel browser = main.Browser;
            browser.CurrentFolder = string.Empty;

            FileEntryViewModel rootEntry = Assert.Single(browser.FileEntries);
            browser.OpenEntry(rootEntry);
            Assert.Equal(root, browser.CurrentFolder);
            Assert.True(browser.FileEntries[0].IsParentEntry);
            Assert.Equal(string.Empty, browser.FileEntries[0].FullPath); // zurück zur Übersicht

            browser.OpenEntry(browser.FileEntries.Single(entry => entry.Name == "Drums"));
            IReadOnlyList<FileEntryViewModel> entries = browser.FileEntries;
            Assert.True(entries[0].IsParentEntry);
            Assert.Equal(root, entries[0].FullPath);
            Assert.Equal("Kicks", entries[1].Name);
            Assert.True(entries[1].IsFolder);
            Assert.Equal("kit.sf2", entries[2].Name);
            Assert.True(entries[2].MetaText.StartsWith("SF2", StringComparison.Ordinal), entries[2].MetaText);

            browser.OpenEntry(entries[0]);
            Assert.Equal(root, browser.CurrentFolder);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
