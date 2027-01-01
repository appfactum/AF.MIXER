using System.Text;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.Audio.Linux;

/// <summary>Sprachausgabe mit eSpeak NG: spricht einen getippten Satz in eine WAV-Datei. Ohne das Programm gibt es keine Stimmen.</summary>
public sealed class SpeechService : ISpeechService
{
    private static readonly string[] s_programs = ["espeak-ng", "espeak"];

    private static string? ProgramPath => s_programs.Select(SystemTools.Find).FirstOrDefault(path => path is not null);

    /// <inheritdoc />
    /// <remarks>Erst beim ersten Bedarf ermittelt; die Stimmen in den Sprachen des Programms stehen oben.</remarks>
    public IReadOnlyList<SpeechVoiceInfo> Voices => field ??= readVoices();

    /// <inheritdoc />
    public async Task SpeakToFileAsync(string text, string voiceIdentifier, string filePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        string program = ProgramPath ?? throw new InvalidOperationException("espeak-ng: not installed");
        ProcessStartInfo start = new(program)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            ArgumentList = { "-v", voiceIdentifier, "-w", filePath, "--stdin" },
        };
        using Process process = Process.Start(start) ?? throw new InvalidOperationException("espeak-ng: not started");
        await process.StandardInput.WriteAsync(text.AsMemory(), cancellationToken).ConfigureAwait(false);
        process.StandardInput.Close();
        string errorText = await process.StandardError.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        if (process.ExitCode != 0 || !File.Exists(filePath))
        {
            throw new InvalidOperationException("espeak-ng: " + errorText.Trim());
        }
    }

    private static IReadOnlyList<SpeechVoiceInfo> readVoices()
    {
        if (ProgramPath is not { } program)
        {
            return [];
        }

        try
        {
            using Process? process = Process.Start(new ProcessStartInfo(program, "--voices") { UseShellExecute = false, RedirectStandardOutput = true });
            string[] lines = process?.StandardOutput.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries) ?? [];
            List<SpeechVoiceInfo> voices = [];

            // Spalten: Rang, Sprache, Alter/Geschlecht, Name (Leerzeichen als Unterstrich), Datei.
            foreach (string line in lines.Skip(1))
            {
                string[] columns = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (columns.Length >= 4)
                {
                    voices.Add(new SpeechVoiceInfo(columns[1], columns[3].Replace('_', ' ') + " (" + columns[1] + ")", columns[1]));
                }
            }

            string ownLanguage = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            return [.. voices.OrderByDescending(voice => voice.CultureName.StartsWith(ownLanguage, StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(voice => voice.CultureName.StartsWith("en", StringComparison.OrdinalIgnoreCase))];
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            return [];
        }
    }
}
