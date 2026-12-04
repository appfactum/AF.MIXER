using AF.Mixer.Model;

namespace AF.Mixer.Tests.Engine;

/// <summary>Speichern der Projektdatei: nie eine halbe Datei, keine Reste, auch wenn zwei Speichervorgänge zugleich laufen.</summary>
public sealed class ProjectSaveTests
{
    [Fact]
    public async Task TwoSavesAtOnce_BothSucceed_AndLeaveNoTemporaryFiles()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-save-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string filePath = Path.Combine(folder, "Song" + ProjectSerializer.FileExtension);
            ProjectDocument first = new() { Name = "Erster Stand" };
            ProjectDocument second = new() { Name = "Zweiter Stand" };

            await Task.WhenAll(
                Task.Run(() => ProjectSerializer.SaveAsync(first, filePath)),
                Task.Run(() => ProjectSerializer.SaveAsync(second, filePath)));

            ProjectDocument loaded = await ProjectSerializer.LoadAsync(filePath);
            Assert.Contains(loaded.Name, (string[])["Erster Stand", "Zweiter Stand"]);
            Assert.Equal([filePath], Directory.GetFiles(folder));
        }
        finally
        {
            TestFiles.DeleteDirectory(folder);
        }
    }

    [Fact]
    public async Task FailedSave_LeavesNoTemporaryFile()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-save-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            // Ziel ist ein Ordner: Das Umbenennen der temporären Datei scheitert.
            string blocked = Path.Combine(folder, "Song" + ProjectSerializer.FileExtension);
            Directory.CreateDirectory(blocked);

            await Assert.ThrowsAnyAsync<Exception>(() => ProjectSerializer.SaveAsync(new ProjectDocument { Name = "Song" }, blocked));

            Assert.Empty(Directory.GetFiles(folder));
        }
        finally
        {
            TestFiles.DeleteDirectory(folder);
        }
    }
}
