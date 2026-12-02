using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Services;

/// <summary>Bauform eines Aufnahmegeräts (aus Windows: PKEY_AudioEndpoint_FormFactor, Gerätegruppe der Kamera).</summary>
public enum CaptureDeviceForm
{
    /// <summary>Line-Eingang, S/PDIF, digital oder unbekannt (Gruppe „Eingänge“).</summary>
    Line,

    /// <summary>Mikrofon (Gruppe „Mikrofone“).</summary>
    Microphone,

    /// <summary>Headset oder Hörer (Gruppe „Mikrofone“).</summary>
    Headset,

    /// <summary>Mikrofon einer Webcam: gehört zur selben Gerätegruppe wie eine Kamera (Gruppe „Mikrofone“).</summary>
    Webcam,
}

/// <summary>Zustand eines Aufnahmegeräts laut Windows.</summary>
public enum CaptureDeviceState
{
    /// <summary>Angeschlossen und aktiv.</summary>
    Active,

    /// <summary>In Windows deaktiviert.</summary>
    Disabled,

    /// <summary>Nicht angeschlossen.</summary>
    Unplugged,
}

/// <summary>Ein Aufnahmegerät für WASAPI (ohne das Gerät, das in den Audio-Einstellungen als Interface gewählt ist).</summary>
/// <param name="Identifier">Geräte-ID von Windows.</param>
/// <param name="Name">Name in Windows.</param>
/// <param name="Form">Bauform.</param>
/// <param name="State">Zustand.</param>
/// <param name="ChannelCount">Kanäle des Mix-Formats.</param>
/// <param name="SampleRate">Abtastrate des Mix-Formats in Hz.</param>
/// <param name="BitsPerSample">Bittiefe des Geräteformats (0 = unbekannt).</param>
/// <param name="IsBluetooth">Über Bluetooth verbunden (Freisprech-Profil senkt die Wiedergabe-Qualität).</param>
/// <param name="SupportsRawSignal">Der Treiber bietet ein Rohsignal ohne Klangverbesserung an.</param>
public sealed record CaptureDeviceInfo(
    string Identifier,
    string Name,
    CaptureDeviceForm Form,
    CaptureDeviceState State,
    int ChannelCount,
    int SampleRate,
    int BitsPerSample,
    bool IsBluetooth,
    bool SupportsRawSignal);

/// <summary>Ein Programm mit Fenstern und gegebenenfalls Ton (für Aufnahmen aus Programmen).</summary>
/// <param name="ProcessId">Prozess (Wurzel des Prozessbaums, der aufgenommen wird).</param>
/// <param name="ExecutablePath">Programmdatei (Kennung im Projekt).</param>
/// <param name="ProgramName">Name des Programms (Dateibeschreibung oder Dateiname).</param>
/// <param name="WindowTitle">Titel des wichtigsten Fensters.</param>
/// <param name="WindowCount">Sichtbare Fenster des Programms.</param>
/// <param name="Peak">Aktueller Pegel der Tonausgabe (0 … 1, aus den Sitzungen des Programms).</param>
/// <param name="HasAudioSession">Das Programm hat eine Tonsitzung (spielt oder hat gespielt).</param>
/// <param name="Volume">Lautstärke im Windows-Mixer (0 … 1).</param>
/// <param name="IsMuted">Im Windows-Mixer stumm geschaltet.</param>
public sealed record AudioApplicationInfo(
    int ProcessId,
    string ExecutablePath,
    string ProgramName,
    string WindowTitle,
    int WindowCount,
    float Peak,
    bool HasAudioSession,
    float Volume,
    bool IsMuted);

/// <summary>Was im Laufwerk liegt.</summary>
public enum OpticalDiscKind
{
    /// <summary>Kein Medium.</summary>
    None,

    /// <summary>Fach offen oder nicht bereit.</summary>
    NotReady,

    /// <summary>Audio-CD (mindestens ein Audiotitel).</summary>
    AudioCd,

    /// <summary>Daten-Disc.</summary>
    Data,

    /// <summary>Film-DVD oder Blu-ray (verschlüsselt, nicht unterstützt).</summary>
    Video,
}

/// <summary>Ein optisches Laufwerk.</summary>
/// <param name="Drive">Laufwerk mit Doppelpunkt („E:“).</param>
/// <param name="Name">Name des Laufwerks (Hersteller und Modell, sonst Art).</param>
/// <param name="DiscKind">Was eingelegt ist.</param>
/// <param name="TrackCount">Audiotitel (bei Audio-CD).</param>
/// <param name="TotalSeconds">Gesamtlänge der Audiotitel in Sekunden.</param>
public sealed record OpticalDriveInfo(string Drive, string Name, OpticalDiscKind DiscKind, int TrackCount, double TotalSeconds);

/// <summary>Ein Titel einer Audio-CD.</summary>
/// <param name="Number">Titelnummer (ab 1).</param>
/// <param name="StartSector">Erster Sektor (LBA).</param>
/// <param name="SectorCount">Länge in Sektoren (588 Stereo-Frames je Sektor).</param>
/// <param name="Title">Name aus dem CD-Text (leer, wenn keiner vorhanden ist).</param>
/// <param name="Performer">Interpret aus dem CD-Text (leer, wenn keiner vorhanden ist).</param>
public sealed record AudioCdTrack(int Number, int StartSector, int SectorCount, string Title, string Performer)
{
    /// <summary>Stereo-Frames je Sektor (44,1 kHz, 16 Bit).</summary>
    public const int FramesPerSector = 588;

    /// <summary>Länge in Sekunden.</summary>
    public double Seconds => SectorCount * (double)FramesPerSector / 44_100.0;
}

/// <summary>Inhaltsverzeichnis einer Audio-CD mit CD-Text.</summary>
/// <param name="Drive">Laufwerk.</param>
/// <param name="AlbumTitle">Albumtitel aus dem CD-Text (leer, wenn keiner vorhanden ist).</param>
/// <param name="AlbumPerformer">Interpret aus dem CD-Text (leer, wenn keiner vorhanden ist).</param>
/// <param name="Tracks">Audiotitel.</param>
public sealed record AudioCdInfo(string Drive, string AlbumTitle, string AlbumPerformer, IReadOnlyList<AudioCdTrack> Tracks)
{
    /// <summary>True, wenn die Disc CD-Text mit Titelnamen hat.</summary>
    public bool HasCdText => Tracks.Any(track => track.Title.Length > 0);
}

/// <summary>Auftrag: einen Titel (oder ein Teilstück) einer Audio-CD einlesen.</summary>
/// <param name="Drive">Laufwerk.</param>
/// <param name="Track">Titel.</param>
/// <param name="StartSeconds">Beginn im Titel.</param>
/// <param name="EndSeconds">Ende im Titel (0 = Titelende).</param>
/// <param name="TargetFilePath">Ziel (WAV, 44,1 kHz, 16 Bit, Stereo).</param>
/// <param name="ReadOffsetSamples">Leseversatz des Laufwerks in Samples (Stufe Experte).</param>
/// <param name="MaximumRetries">Wiederholungen je Block bei Abweichung.</param>
/// <param name="ReadSpeedFactor">Lesegeschwindigkeit als Vielfaches der Echtzeit (0 = so schnell das Laufwerk kann).</param>
public sealed record AudioCdReadRequest(string Drive, AudioCdTrack Track, double StartSeconds, double EndSeconds, string TargetFilePath, int ReadOffsetSamples = 0,
    int MaximumRetries = 8, int ReadSpeedFactor = 0);

/// <summary>Fortschritt beim Einlesen.</summary>
/// <param name="Fraction">Anteil 0 … 1 des Titels.</param>
/// <param name="SpeedFactor">Lesegeschwindigkeit als Vielfaches der Echtzeit.</param>
/// <param name="UncertainBlocks">Blöcke, die auch nach Wiederholung abwichen.</param>
public sealed record AudioCdReadProgress(double Fraction, double SpeedFactor, int UncertainBlocks);

/// <summary>Ergebnis des Einlesens.</summary>
/// <param name="FilePath">Geschriebene Datei.</param>
/// <param name="Frames">Stereo-Frames.</param>
/// <param name="UncertainBlocks">Blöcke, die auch nach Wiederholung abwichen.</param>
public sealed record AudioCdReadResult(string FilePath, long Frames, int UncertainBlocks);

/// <summary>Warum eine Quelle nichts liefert (oder gerade nicht wie gewünscht).</summary>
public enum RecordingSourceProblem
{
    /// <summary>Alles in Ordnung.</summary>
    None,

    /// <summary>Gerät nicht angeschlossen oder Programm nicht gestartet.</summary>
    Missing,

    /// <summary>Gerät in Windows deaktiviert.</summary>
    Disabled,

    /// <summary>Windows-Datenschutz sperrt den Mikrofonzugriff für Desktop-Programme.</summary>
    AccessBlocked,

    /// <summary>Gerät von einem anderen Programm exklusiv belegt.</summary>
    InUse,

    /// <summary>Das Programm spielt gerade nichts.</summary>
    Silent,

    /// <summary>Das Programm ist im Windows-Mixer stumm geschaltet.</summary>
    MutedInMixer,

    /// <summary>Geschützter Inhalt: Windows lässt ihn nicht mitschneiden (Stille trotz Wiedergabe).</summary>
    Protected,

    /// <summary>Diese Windows-Version kann Programme nicht einzeln aufnehmen.</summary>
    Unsupported,

    /// <summary>Keine Audio-CD im Laufwerk.</summary>
    NoDisc,

    /// <summary>Sonstiger Fehler (Text in <see cref="IRecordingSourceFeed.ProblemDetail"/>).</summary>
    Failed,
}

/// <summary>Eine laufende Aufnahmequelle: schreibt in ihren Puffer, solange sie offen ist.</summary>
public interface IRecordingSourceFeed : IDisposable
{
    /// <summary>Puffer, den die Engine liest (fortlaufend umgerechnet).</summary>
    LiveInputBuffer Buffer { get; }

    /// <summary>Kanäle.</summary>
    int ChannelCount { get; }

    /// <summary>Abtastrate der Quelle in Hz.</summary>
    double SampleRate { get; }

    /// <summary>Kurze Formatbeschreibung („WASAPI · 48 kHz · 16 Bit · Mono“).</summary>
    string FormatText { get; }

    /// <summary>Aktuelles Problem.</summary>
    RecordingSourceProblem Problem { get; }

    /// <summary>Fehlertext bei <see cref="RecordingSourceProblem.Failed"/>.</summary>
    string ProblemDetail { get; }

    /// <summary>
    /// Wiedergabe der Quelle beginnen (Audio-CD in Echtzeit: ab dem gewählten Beginn); andere Quellen laufen
    /// ohnehin.
    /// </summary>
    void BeginPlayback()
    {
    }

    /// <summary>Wiedergabe der Quelle beenden (Audio-CD in Echtzeit).</summary>
    void EndPlayback()
    {
    }
}

/// <summary>
/// Weitere Aufnahmequellen neben dem Interface: Aufnahmegeräte über WASAPI, Programme (Prozess-Loopback) und
/// Audio-CDs. Umsetzung in der Audio-Schicht (Windows); ohne sie gibt es nur das Interface.
/// </summary>
public interface IRecordingSourceService : IDisposable
{
    /// <summary>Geräte, Programme oder Laufwerke haben sich geändert (aus beliebigem Thread).</summary>
    event EventHandler? SourcesChanged;

    /// <summary>Kann Windows einzelne Programme aufnehmen (Prozess-Loopback)?</summary>
    bool IsApplicationCaptureSupported { get; }

    /// <summary>Sperrt der Datenschutz von Windows das Mikrofon für Desktop-Programme?</summary>
    bool IsMicrophoneAccessBlocked => false;

    /// <summary>Name des Standard-Wiedergabegeräts (für „Gesamte Windows-Wiedergabe“).</summary>
    string SystemPlaybackDeviceName { get; }

    /// <summary>Aufnahmegeräte (ohne das als Interface gewählte).</summary>
    IReadOnlyList<CaptureDeviceInfo> GetCaptureDevices();

    /// <summary>Programme mit sichtbaren Fenstern oder Tonsitzungen.</summary>
    IReadOnlyList<AudioApplicationInfo> GetApplications();

    /// <summary>Aktueller Spitzenpegel (0 … 1) der Tonsitzungen je Prozess-ID, für die kleinen Pegel der Programmliste.</summary>
    IReadOnlyDictionary<int, float> GetSessionPeaks();

    /// <summary>Optische Laufwerke.</summary>
    IReadOnlyList<OpticalDriveInfo> GetOpticalDrives();

    /// <summary>Inhaltsverzeichnis und CD-Text einer Audio-CD; null ohne Audio-CD.</summary>
    AudioCdInfo? ReadAudioCd(string drive);

    /// <summary>Liest einen Titel (oder ein Teilstück) bitgenau mit Vergleich und Wiederholung in eine WAV-Datei.</summary>
    Task<AudioCdReadResult> ReadAudioCdTrackAsync(AudioCdReadRequest request, IProgress<AudioCdReadProgress>? progress, CancellationToken cancellationToken);

    /// <summary>
    /// Öffnet eine Quelle für die Engine (Abtastrate <paramref name="engineSampleRate"/>); null, wenn sie nicht geöffnet
    /// werden kann – <paramref name="problem"/> sagt warum.
    /// </summary>
    IRecordingSourceFeed? Open(RecordingSourceDefinition source, double engineSampleRate, out RecordingSourceProblem problem);
}

/// <summary>Ohne Audio-Schicht (Tests, andere Systeme): keine weiteren Quellen.</summary>
public sealed class NullRecordingSourceService : IRecordingSourceService
{
    /// <inheritdoc />
    public event EventHandler? SourcesChanged
    {
        add { }
        remove { }
    }

    /// <inheritdoc />
    public bool IsApplicationCaptureSupported => false;

    /// <inheritdoc />
    public string SystemPlaybackDeviceName => string.Empty;

    /// <inheritdoc />
    public IReadOnlyList<CaptureDeviceInfo> GetCaptureDevices() => [];

    /// <inheritdoc />
    public IReadOnlyList<AudioApplicationInfo> GetApplications() => [];

    /// <inheritdoc />
    public IReadOnlyDictionary<int, float> GetSessionPeaks() => new Dictionary<int, float>();

    /// <inheritdoc />
    public IReadOnlyList<OpticalDriveInfo> GetOpticalDrives() => [];

    /// <inheritdoc />
    public AudioCdInfo? ReadAudioCd(string drive) => null;

    /// <inheritdoc />
    public Task<AudioCdReadResult> ReadAudioCdTrackAsync(AudioCdReadRequest request, IProgress<AudioCdReadProgress>? progress, CancellationToken cancellationToken)
        => Task.FromException<AudioCdReadResult>(new NotSupportedException("No audio CD support."));

    /// <inheritdoc />
    public IRecordingSourceFeed? Open(RecordingSourceDefinition source, double engineSampleRate, out RecordingSourceProblem problem)
    {
        problem = RecordingSourceProblem.Missing;
        return null;
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
