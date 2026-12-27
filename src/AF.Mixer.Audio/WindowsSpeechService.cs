using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.Audio;

/// <summary>Sprachausgabe von Windows (SAPI): spricht einen getippten Satz mit einer installierten Stimme in eine WAV-Datei.</summary>
public sealed class WindowsSpeechService : ISpeechService
{
    private const int SampleRate = 44_100;

    /// <inheritdoc />
    /// <remarks>Erst beim ersten Bedarf ermittelt; ohne funktionierende Sprachausgabe leer.</remarks>
    public IReadOnlyList<SpeechVoiceInfo> Voices => field ??= readVoices();

    /// <inheritdoc />
    public Task SpeakToFileAsync(string text, string voiceIdentifier, string filePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        return Task.Run(() => speak(text, voiceIdentifier, filePath), cancellationToken);
    }

    private static void speak(string text, string voiceIdentifier, string filePath)
    {
        using SpeechSynthesizer synthesizer = new();
        try
        {
            synthesizer.SelectVoice(voiceIdentifier);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidOperationException(exception.Message, exception);
        }

        synthesizer.SetOutputToWaveFile(filePath, new SpeechAudioFormatInfo(SampleRate, AudioBitsPerSample.Sixteen, AudioChannel.Mono));
        synthesizer.Speak(text);

        // Datei schließen, bevor sie geladen wird.
        synthesizer.SetOutputToNull();
    }

    private static IReadOnlyList<SpeechVoiceInfo> readVoices()
    {
        try
        {
            using SpeechSynthesizer synthesizer = new();
            return [.. synthesizer.GetInstalledVoices()
                .Where(voice => voice.Enabled)
                .Select(voice => new SpeechVoiceInfo(voice.VoiceInfo.Name, voice.VoiceInfo.Name + " (" + voice.VoiceInfo.Culture.DisplayName + ")", voice.VoiceInfo.Culture.Name))];
        }
        catch (Exception exception) when (exception is PlatformNotSupportedException or InvalidOperationException or System.Runtime.InteropServices.COMException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
