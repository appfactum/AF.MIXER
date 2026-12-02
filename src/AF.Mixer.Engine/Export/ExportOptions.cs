namespace AF.Mixer.Engine.Export;

/// <summary>Dateiformat eines Audio-Exports.</summary>
public enum AudioExportFormat
{
    /// <summary>WAV (16/24 Bit, 32 Bit Float).</summary>
    Wav,

    /// <summary>AIFF (16/24 Bit).</summary>
    Aiff,

    /// <summary>FLAC, verlustfrei komprimiert (16/24 Bit).</summary>
    Flac,

    /// <summary>MP3 (über Windows Media Foundation oder ffmpeg).</summary>
    Mp3,

    /// <summary>Ogg Vorbis (über ffmpeg).</summary>
    OggVorbis,

    /// <summary>Opus (über ffmpeg; immer 48 kHz).</summary>
    Opus,
}

/// <summary>Lautheitsziel einer Plattform: integrierte Lautheit und Obergrenze für True Peak.</summary>
/// <param name="Key">Kennung (für Texte und Einstellungen).</param>
/// <param name="IntegratedLufs">Ziel in LUFS.</param>
/// <param name="TruePeakDecibels">Höchster True Peak in dBTP.</param>
public sealed record LoudnessTarget(string Key, double IntegratedLufs, double TruePeakDecibels)
{
    /// <summary>
    /// Gängige Ziele (Stand 2026): Spotify, YouTube, Tidal −14 LUFS/−1 dBTP, Amazon Music −14/−2, Deezer −15/−1,
    /// Apple Music −16/−1, Podcast −16/−1, Rundfunk nach EBU R 128 −23/−1.
    /// </summary>
    public static IReadOnlyList<LoudnessTarget> Presets { get; } =
    [
        new("spotify", -14.0, -1.0),
        new("youtube", -14.0, -1.0),
        new("apple-music", -16.0, -1.0),
        new("amazon-music", -14.0, -2.0),
        new("tidal", -14.0, -1.0),
        new("deezer", -15.0, -1.0),
        new("podcast", -16.0, -1.0),
        new("broadcast", -23.0, -1.0),
    ];

    /// <summary>Ziel zu einer Kennung; null, wenn unbekannt.</summary>
    public static LoudnessTarget? Find(string? key) => Presets.FirstOrDefault(target => string.Equals(target.Key, key, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Einstellungen eines Audio-Exports.</summary>
public sealed record AudioExportOptions
{
    /// <summary>Dateiformat.</summary>
    public AudioExportFormat Format { get; init; } = AudioExportFormat.Wav;

    /// <summary>Auflösung für WAV, AIFF und FLAC (AIFF/FLAC: Float wird zu 24 Bit).</summary>
    public WaveSampleFormat SampleFormat { get; init; } = WaveSampleFormat.Pcm24;

    /// <summary>Abtastrate.</summary>
    public int SampleRate { get; init; } = 48_000;

    /// <summary>Bitrate für MP3, Ogg Vorbis und Opus in kbit/s.</summary>
    public int BitrateKilobitsPerSecond { get; init; } = 256;

    /// <summary>Anfang in Schlägen (null = Songanfang).</summary>
    public double? StartBeat { get; init; }

    /// <summary>Ende in Schlägen (null = Songende).</summary>
    public double? EndBeat { get; init; }

    /// <summary>Ausklang nach dem Ende in Sekunden (Hall- und Echofahnen).</summary>
    public double TailSeconds { get; init; } = 3.5;

    /// <summary>Lautheitsziel (null = Pegel unverändert).</summary>
    public LoudnessTarget? Normalization { get; init; }

    /// <summary>Gesamtmix exportieren.</summary>
    public bool ExportMix { get; init; } = true;

    /// <summary>Jede Spur einzeln exportieren (Stems, ohne Normalisierung).</summary>
    public bool ExportStems { get; init; }

    /// <summary>Stems mit den Effekten des Masters (sonst ohne).</summary>
    public bool StemsIncludeMasterEffects { get; init; }

    /// <summary>Titel (Metadaten).</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Interpret (Metadaten).</summary>
    public string Artist { get; init; } = string.Empty;

    /// <summary>Dateiendung des Formats (mit Punkt).</summary>
    public string FileExtension => ExtensionOf(Format);

    /// <summary>True für verlustbehaftete Formate, die ein Encoder schreibt.</summary>
    public bool IsCompressed => Format is AudioExportFormat.Mp3 or AudioExportFormat.OggVorbis or AudioExportFormat.Opus;

    /// <summary>Dateiendung eines Formats (mit Punkt).</summary>
    public static string ExtensionOf(AudioExportFormat format) => format switch
    {
        AudioExportFormat.Aiff => ".aiff",
        AudioExportFormat.Flac => ".flac",
        AudioExportFormat.Mp3 => ".mp3",
        AudioExportFormat.OggVorbis => ".ogg",
        AudioExportFormat.Opus => ".opus",
        _ => ".wav",
    };
}

/// <summary>Eine exportierte Datei.</summary>
/// <param name="FilePath">Pfad.</param>
/// <param name="TrackName">Spur bei Stems, leer beim Gesamtmix.</param>
/// <param name="Duration">Länge.</param>
/// <param name="IntegratedLufs">Gemessene Lautheit der Datei.</param>
/// <param name="TruePeakDecibels">Gemessener True Peak der Datei.</param>
/// <param name="GainDecibels">Angewandte Verstärkung (Normalisierung).</param>
public sealed record ExportedAudioFile(string FilePath, string TrackName, TimeSpan Duration, double IntegratedLufs, double TruePeakDecibels, double GainDecibels);

/// <summary>Ergebnis eines Exports.</summary>
/// <param name="Files">Geschriebene Dateien (Mix zuerst).</param>
/// <param name="RenderDuration">Benötigte Zeit.</param>
public sealed record AudioExportResult(IReadOnlyList<ExportedAudioFile> Files, TimeSpan RenderDuration);

/// <summary>
/// Schreibt verlustbehaftete Formate aus einer fertigen WAV-Datei (16 Bit PCM oder höher). Umsetzungen: Windows Media
/// Foundation (MP3) in der App, ffmpeg (MP3, Ogg Vorbis, Opus) überall, wo es installiert ist.
/// </summary>
public interface IAudioEncoder
{
    /// <summary>Name für Anzeigen („Windows“, „ffmpeg“).</summary>
    string Name { get; }

    /// <summary>True, wenn das Format geschrieben werden kann.</summary>
    bool CanEncode(AudioExportFormat format);

    /// <summary>Wandelt eine WAV-Datei in das gewählte Format.</summary>
    /// <exception cref="IOException">Wenn der Encoder scheitert.</exception>
    void Encode(string sourceWaveFilePath, string outputFilePath, AudioExportOptions options, CancellationToken cancellationToken);
}
