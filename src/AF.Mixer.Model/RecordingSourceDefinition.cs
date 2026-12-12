namespace AF.Mixer.Model;

/// <summary>Art der Aufnahmequelle einer Audiospur (Fenster „Aufnahme“).</summary>
public enum RecordingSourceKind
{
    /// <summary>
    /// Eingang des Audio-Interfaces aus den Audio-Einstellungen (ASIO oder WASAPI). Kanal und Stereo stehen in
    /// <see cref="TrackDefinition.AudioInputChannel"/> und <see cref="TrackDefinition.IsAudioInputStereo"/>.
    /// </summary>
    Interface,

    /// <summary>Weiteres Aufnahmegerät über WASAPI: Line-Eingang, Mikrofon, Webcam, Headset.</summary>
    Device,

    /// <summary>Ton eines Programms samt seiner Unterprozesse (Prozess-Loopback von Windows).</summary>
    Application,

    /// <summary>Gesamte Wiedergabe von Windows auf dem Standardgerät.</summary>
    SystemPlayback,

    /// <summary>Gesamte Wiedergabe außer AF.MIXER (verhindert eine Rückkopplung).</summary>
    SystemExceptSelf,

    /// <summary>Titel einer Audio-CD, in Echtzeit zur Aufnahme abgespielt.</summary>
    AudioCd,

    /// <summary>
    /// Ausgabe des Spielplatzes: die Summe aller Klangkörper (Kennung leer) oder ein einzelner Klangkörper (Kennung =
    /// <see cref="PlaygroundBodyDefinition.Identifier"/>). Taktgenau, ohne Latenz des Ausgangs.
    /// </summary>
    Playground,
}

/// <summary>
/// Aufnahmequelle einer Audiospur mit ihren Einstellungen. Kanal, Stereo und Mithören beim Scharfschalten stehen wie
/// bisher in der Spur (<see cref="TrackDefinition.AudioInputChannel"/>, <see cref="TrackDefinition.IsAudioInputStereo"/>,
/// <see cref="TrackDefinition.IsInputMonitoringEnabled"/>); bei anderen Quellen als dem Interface zählt der Kanal
/// innerhalb dieser Quelle. Ältere Projekte ohne diesen Eintrag nutzen das Interface.
/// </summary>
public sealed class RecordingSourceDefinition
{
    /// <summary>Art der Quelle.</summary>
    public RecordingSourceKind Kind { get; set; }

    /// <summary>
    /// Kennung: Geräte-ID (WASAPI) bei <see cref="RecordingSourceKind.Device"/>, Programmpfad bei
    /// <see cref="RecordingSourceKind.Application"/>, Laufwerk („E:“) bei <see cref="RecordingSourceKind.AudioCd"/>;
    /// sonst leer.
    /// </summary>
    public string Identifier { get; set; } = string.Empty;

    /// <summary>Anzeigename zum Zeitpunkt der Wahl (für „Quelle fehlt: …“ auf einem anderen PC).</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Zwei Kanäle ab dem gewählten Kanal zu einem Mono-Signal zusammenfassen.</summary>
    public bool SumsToMono { get; set; }

    /// <summary>Verstärkung in dB (digital in AF.MIXER).</summary>
    public double GainDecibels { get; set; }

    /// <summary>Phase umkehren (Stufe Experte).</summary>
    public bool InvertsPhase { get; set; }

    /// <summary>Rohsignal ohne Klangverbesserung von Windows anfordern, wenn der Treiber es anbietet (Stufe Experte).</summary>
    public bool UsesRawSignal { get; set; }

    /// <summary>Zusätzlicher Latenzausgleich in Millisekunden (Stufe Experte).</summary>
    public double LatencyOffsetMilliseconds { get; set; }

    /// <summary>Immer mithören, auch wenn die Spur nicht scharf geschaltet ist.</summary>
    public bool MonitorsAlways { get; set; }

    /// <summary>Lautstärke des Programms im Windows-Mixer ausgleichen (Programme): Die Aufnahme bleibt davon unabhängig.</summary>
    public bool CompensatesApplicationVolume { get; set; } = true;

    /// <summary>Titelnummer der Audio-CD (ab 1).</summary>
    public int CdTrackNumber { get; set; } = 1;

    /// <summary>Beginn im Titel in Sekunden (Teilstück).</summary>
    public double CdStartSeconds { get; set; }

    /// <summary>Ende im Titel in Sekunden; 0 = bis zum Ende des Titels.</summary>
    public double CdEndSeconds { get; set; }

    /// <summary>Schlüssel der laufenden Quelle (gleiche Quelle = ein Strom); leer für das Interface.</summary>
    public string SourceKey() => Kind switch
    {
        RecordingSourceKind.Interface => string.Empty,
        RecordingSourceKind.SystemPlayback or RecordingSourceKind.SystemExceptSelf => Kind.ToString(),
        RecordingSourceKind.AudioCd => $"{Kind}:{Identifier}:{CdTrackNumber}",
        RecordingSourceKind.Device when UsesRawSignal => $"{Kind}:{Identifier}:raw",
        _ => $"{Kind}:{Identifier}",
    };

    /// <summary>Kopie (für Rückgängig).</summary>
    public RecordingSourceDefinition Clone() => (RecordingSourceDefinition)MemberwiseClone();

    /// <summary>True, wenn alle Felder gleich sind.</summary>
    public bool IsSameAs(RecordingSourceDefinition other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Kind == other.Kind && Identifier == other.Identifier && DisplayName == other.DisplayName && SumsToMono == other.SumsToMono
            && GainDecibels.Equals(other.GainDecibels) && InvertsPhase == other.InvertsPhase && UsesRawSignal == other.UsesRawSignal
            && LatencyOffsetMilliseconds.Equals(other.LatencyOffsetMilliseconds) && MonitorsAlways == other.MonitorsAlways
            && CompensatesApplicationVolume == other.CompensatesApplicationVolume && CdTrackNumber == other.CdTrackNumber
            && CdStartSeconds.Equals(other.CdStartSeconds) && CdEndSeconds.Equals(other.CdEndSeconds);
    }
}
