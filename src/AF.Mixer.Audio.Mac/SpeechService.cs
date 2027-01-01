using System.Text;
using System.Text.RegularExpressions;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.Audio.Mac;

/// <summary>Sprachausgabe mit den Stimmen von macOS (Programm <c>say</c>): spricht einen getippten Satz in eine WAV-Datei.</summary>
public sealed partial class SpeechService : ISpeechService
{
    private const string Program = "/usr/bin/say";

    /// <inheritdoc />
    /// <remarks>Erst beim ersten Bedarf ermittelt; die Stimmen in der Sprache des Programms stehen oben.</remarks>
    public IReadOnlyList<SpeechVoiceInfo> Voices => field ??= readVoices();

    /// <inheritdoc />
    public async Task SpeakToFileAsync(string text, string voiceIdentifier, string filePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ProcessStartInfo start = new(Program, ["-v", voiceIdentifier, "-o", filePath, "--file-format=WAVE", "--data-format=LEI16@22050", "-f", "-"])
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        };
        using Process process = Process.Start(start) ?? throw new InvalidOperationException("say: not started");
        await process.StandardInput.WriteAsync(text.AsMemory(), cancellationToken).ConfigureAwait(false);
        process.StandardInput.Close();
        string errorText = await process.StandardError.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        if (process.ExitCode != 0 || !File.Exists(filePath))
        {
            throw new InvalidOperationException("say: " + errorText.Trim());
        }
    }

    /// <summary>Wertet die Stimmenliste aus: „Name  de_DE  # Beispielsatz“; Namen enthalten Leerzeichen und Klammern.</summary>
    internal static IReadOnlyList<SpeechVoiceInfo> ParseVoices(string list)
    {
        string ownLanguage = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return [.. voiceLine().Matches(list)
            .Select(match => (Name: match.Groups[1].Value.Trim(), Culture: match.Groups[2].Value.Replace('_', '-')))
            .Select(voice => new SpeechVoiceInfo(voice.Name, voice.Name + " (" + voice.Culture + ")", voice.Culture))
            .OrderByDescending(voice => voice.CultureName.StartsWith(ownLanguage, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(voice => voice.CultureName.StartsWith("en", StringComparison.OrdinalIgnoreCase))];
    }

    private static IReadOnlyList<SpeechVoiceInfo> readVoices()
    {
        try
        {
            using Process? process = Process.Start(new ProcessStartInfo(Program, ["-v", "?"]) { UseShellExecute = false, RedirectStandardOutput = true });
            return ParseVoices(process?.StandardOutput.ReadToEnd() ?? string.Empty);
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            return [];
        }
    }

    [GeneratedRegex(@"^(.+?)\s+([a-z]{2,3}[_-][A-Za-z0-9_]+)\s+#", RegexOptions.Multiline)]
    private static partial Regex voiceLine();
}
