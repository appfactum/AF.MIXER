using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>
/// Prüft die Verweise der Oberfläche ohne Windows: Ein StaticResource, das es an seiner Stelle nicht gibt, fällt beim Bauen
/// nicht auf, sondern erst beim Öffnen der Ansicht (bei der Titelzeile schon beim Programmstart).
/// </summary>
public sealed partial class XamlResourceTests
{
    [Fact]
    public void EveryStaticResource_ExistsWhereItIsUsed()
    {
        string appFolder = Path.GetFullPath(Path.Combine(sourceFolder(), "..", "..", "..", "src", "AF.Mixer.App"));
        string[] files = [.. Directory.EnumerateFiles(appFolder, "*.axaml", SearchOption.AllDirectories)
            .Where(path => !path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal) && !path.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal))];
        Assert.NotEmpty(files);

        // Überall gilt, was in den Themen und in App.axaml steht; Ansichten binden außerdem eigene Wörterbücher ein.
        HashSet<string> sharedKeys = [.. files
            .Where(path => path.Contains(Path.DirectorySeparatorChar + "Themes" + Path.DirectorySeparatorChar, StringComparison.Ordinal) || Path.GetFileName(path) == "App.axaml")
            .SelectMany(keysOf)];
        List<string> missing = [];
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            HashSet<string> localKeys = [.. sharedKeys, .. keysWithMerged(appFolder, file)];
            missing.AddRange(StaticReference().Matches(text).Select(match => match.Groups[1].Value).Distinct().Where(key => !key.StartsWith("x:", StringComparison.Ordinal) && !localKeys.Contains(key)).Select(key => Path.GetFileName(file) + ": " + key));
        }

        Assert.True(missing.Count == 0, string.Join(Environment.NewLine, missing));
    }

    private static IEnumerable<string> keysOf(string path) => DefinedKey().Matches(File.ReadAllText(path)).Select(match => match.Groups[1].Value);

    // Schlüssel einer Datei samt der Wörterbücher, die sie einbindet (auch verschachtelt).
    private static IEnumerable<string> keysWithMerged(string appFolder, string path)
        => keysOf(path).Concat(MergedDictionary().Matches(File.ReadAllText(path))
            .Select(source => Path.Combine(appFolder, "Views", Path.GetFileName(source.Groups[1].Value)))
            .Where(merged => merged != path && File.Exists(merged))
            .SelectMany(merged => keysWithMerged(appFolder, merged)));

    private static string sourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

    [GeneratedRegex("x:Key=\"([^\"{]+)\"")]
    private static partial Regex DefinedKey();

    [GeneratedRegex(@"\{StaticResource\s+(?:ResourceKey=)?([A-Za-z0-9_.]+)\s*\}")]
    private static partial Regex StaticReference();

    [GeneratedRegex("Source=\"([^\"]+\\.axaml)\"")]
    private static partial Regex MergedDictionary();
}
