namespace AF.Mixer.ViewModels.Services;

/// <summary>Eine installierte Sprachausgabe-Stimme.</summary>
/// <param name="Identifier">Kennung (Name in Windows).</param>
/// <param name="DisplayName">Name mit Sprache, zum Anzeigen.</param>
/// <param name="CultureName">Sprache („de-DE“).</param>
public sealed record SpeechVoiceInfo(string Identifier, string DisplayName, string CultureName);

/// <summary>
/// Sprachausgabe des Systems: spricht einen getippten Satz in eine Audiodatei (Stimme für Vocoder). Die Rechte an den
/// Stimmen klärt der Anwender, wie bei allem Material, das er verwendet.
/// </summary>
public interface ISpeechService
{
    /// <summary>Installierte Stimmen; leer, wenn es keine Sprachausgabe gibt.</summary>
    IReadOnlyList<SpeechVoiceInfo> Voices { get; }

    /// <summary>Spricht den Text in eine WAV-Datei (im Hintergrund).</summary>
    /// <exception cref="InvalidOperationException">Die Stimme fehlt oder die Ausgabe schlug fehl.</exception>
    Task SpeakToFileAsync(string text, string voiceIdentifier, string filePath, CancellationToken cancellationToken = default);
}

/// <summary>Ohne Sprachausgabe (Tests, andere Systeme).</summary>
public sealed class NullSpeechService : ISpeechService
{
    /// <inheritdoc />
    public IReadOnlyList<SpeechVoiceInfo> Voices => [];

    /// <inheritdoc />
    public Task SpeakToFileAsync(string text, string voiceIdentifier, string filePath, CancellationToken cancellationToken = default)
        => Task.FromException(new InvalidOperationException("No speech output available."));
}
