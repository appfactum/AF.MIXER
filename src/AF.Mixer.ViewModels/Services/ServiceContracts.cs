using System.ComponentModel;
using AF.Mixer.Engine.Export;
using AF.Mixer.Engine.Playback;
using AF.Mixer.ViewModels.Menus;

namespace AF.Mixer.ViewModels.Services;

/// <summary>Liefert übersetzte Texte und schaltet die Sprache zur Laufzeit um.</summary>
public interface ILocalizationService : INotifyPropertyChanged
{
    /// <summary>Aktuelle Oberflächensprache.</summary>
    CultureInfo CurrentCulture { get; }

    /// <summary>Übersetzter Text zu einem Schlüssel; fehlt er, wird der Schlüssel in Klammern zurückgegeben.</summary>
    string this[string resourceKey] { get; }

    /// <summary>Wird ausgelöst, nachdem die Sprache gewechselt wurde.</summary>
    event EventHandler? CultureChanged;

    /// <summary>Wechselt die Sprache; alle gebundenen Texte aktualisieren sich sofort.</summary>
    void SetCulture(CultureInfo culture);

    /// <summary>Alle Schlüssel der Texte (für die Suche im Hilfe-Center); leer, wenn unbekannt.</summary>
    IReadOnlyList<string> ResourceKeys => [];
}

/// <summary>Wahl des Farbschemas.</summary>
public enum ThemePreference
{
    /// <summary>Immer hell.</summary>
    Light,

    /// <summary>Folgt der Windows-Einstellung „App-Modus“ – auch, wenn sie während der Laufzeit geändert wird.</summary>
    System,

    /// <summary>Immer dunkel.</summary>
    Dark,
}

/// <summary>Schaltet das Farbschema um.</summary>
public interface IThemeService
{
    /// <summary>True, wenn gerade das dunkle Farbschema angezeigt wird.</summary>
    bool IsDarkTheme { get; }

    /// <summary>Gewählter Modus.</summary>
    ThemePreference Mode { get; }

    /// <summary>Wird ausgelöst, wenn sich das angezeigte Farbschema von selbst ändert (Windows-Umschaltung im Modus System).</summary>
    event EventHandler? ThemeChanged;

    /// <summary>Wählt den Modus und färbt die Oberfläche sofort um.</summary>
    void ApplyThemeMode(ThemePreference mode);
}

/// <summary>Art des Audiotreibers.</summary>
public enum AudioDriverKind
{
    /// <summary>Windows-Audio (WASAPI): funktioniert mit jedem Gerät.</summary>
    Wasapi,

    /// <summary>ASIO: geringste Latenz mit Audio-Interfaces.</summary>
    Asio,
}

/// <summary>Ein auswählbares Audiogerät.</summary>
/// <param name="DriverKind">Treiberart.</param>
/// <param name="Identifier">Technische Kennung (WASAPI-Geräte-ID oder ASIO-Treibername).</param>
/// <param name="DisplayName">Angezeigter Name.</param>
public sealed record AudioDeviceInfo(AudioDriverKind DriverKind, string Identifier, string DisplayName)
{
    /// <inheritdoc />
    public override string ToString() => DisplayName;
}

/// <summary>Gewählte Ausgabe-Einstellungen.</summary>
/// <param name="DriverKind">Treiberart.</param>
/// <param name="DeviceIdentifier">Gerätekennung; leer = Standardgerät.</param>
/// <param name="BufferSize">
/// Puffergröße in Samples; <see cref="AutomaticBufferSize"/> = automatisch (WASAPI: rund 20 ms, ASIO: Vorgabe des Treibers).
/// </param>
/// <param name="InputDeviceIdentifier">
/// Aufnahmegerät für WASAPI; leer = Standard-Aufnahmegerät, <see cref="NoInputDevice"/> = kein Eingang.
/// Bei ASIO kommen die Eingänge vom selben Treiber.
/// </param>
/// <param name="SampleRate">
/// Abtastrate in Hz; <see cref="AutomaticSampleRate"/> = wie das Gerät (WASAPI: Format in Windows, ASIO: Einstellung des Treibers).
/// </param>
/// <param name="IsExclusive">WASAPI im exklusiven Modus: geringere Latenz, andere Programme sind solange stumm.</param>
public sealed record AudioOutputSettings(
    AudioDriverKind DriverKind,
    string DeviceIdentifier,
    int BufferSize = AudioOutputSettings.AutomaticBufferSize,
    string InputDeviceIdentifier = "",
    int SampleRate = AudioOutputSettings.AutomaticSampleRate,
    bool IsExclusive = false)
{
    /// <summary>Kennung „kein Eingang“.</summary>
    public const string NoInputDevice = "none";

    /// <summary>Puffergröße „automatisch“.</summary>
    public const int AutomaticBufferSize = 0;

    /// <summary>Abtastrate „wie das Gerät“.</summary>
    public const int AutomaticSampleRate = 0;

    /// <summary>Wählbare Abtastraten in Hz.</summary>
    public static IReadOnlyList<int> StandardSampleRates { get; } = [44_100, 48_000, 88_200, 96_000, 176_400, 192_000];

    /// <summary>Wählbare Puffergrößen in Samples (ASIO: soweit der Treiber sie erlaubt).</summary>
    public static IReadOnlyList<int> StandardBufferSizes { get; } = [32, 64, 128, 256, 512, 1024, 2048, 4096];

    /// <summary>Standard: WASAPI, Standardgerät, automatische Puffergröße und Abtastrate, Standard-Aufnahmegerät.</summary>
    public static AudioOutputSettings Default { get; } = new(AudioDriverKind.Wasapi, string.Empty);

    /// <summary>Puffergröße für WASAPI bei „automatisch“: die Zweierpotenz nahe 20 ms.</summary>
    public static int AutomaticWasapiBufferSize(int sampleRate) => sampleRate > 60_000 ? 2048 : 1024;
}

/// <summary>Was ein Gerät mit einer Treiberart kann (für die Auswahl im Dialog „Audio-Einstellungen“).</summary>
/// <param name="DeviceSampleRate">Abtastrate des Geräts ohne Vorgabe (WASAPI: Format in Windows, ASIO: Treiber); 0 = unbekannt.</param>
/// <param name="SampleRates">Abtastraten, die ohne Fehler laufen (WASAPI geteilt: alle, Windows rechnet um).</param>
/// <param name="BufferSizes">Wählbare Puffergrößen in Samples.</param>
/// <param name="AutomaticBufferSize">Puffergröße bei „automatisch“ (ASIO: Vorgabe des Treibers).</param>
/// <param name="MinimumLatencyMilliseconds">
/// Untergrenze der Latenz, die das Gerät erlaubt (WASAPI geteilt: Takt von Windows, meist 10 ms); 0 = keine bekannt.
/// </param>
/// <param name="SharedLowLatencyBufferSize">
/// WASAPI geteilt: kleinster Puffer in Samples, den Windows für dieses Gerät im Niedriglatenz-Modus anbietet (nur bei
/// der Abtastrate des Geräts); 0 = der Treiber bietet keinen kleineren Puffer als den normalen Takt.
/// </param>
/// <param name="SharedDefaultBufferSize">WASAPI geteilt: normaler Takt von Windows in Samples (meist 10 ms); 0 = unbekannt.</param>
public sealed record AudioDeviceCapabilities(
    int DeviceSampleRate,
    IReadOnlyList<int> SampleRates,
    IReadOnlyList<int> BufferSizes,
    int AutomaticBufferSize,
    double MinimumLatencyMilliseconds = 0,
    int SharedLowLatencyBufferSize = 0,
    int SharedDefaultBufferSize = 0)
{
    /// <summary>Annahmen, wenn das Gerät nicht abgefragt werden kann.</summary>
    public static AudioDeviceCapabilities Unknown { get; } = new(0, AudioOutputSettings.StandardSampleRates, AudioOutputSettings.StandardBufferSizes, 1024);
}

/// <summary>Grund, warum die Audioausgabe neu gestartet werden sollte.</summary>
public enum AudioDeviceChangeKind
{
    /// <summary>In Windows wurde ein anderes Standard-Wiedergabegerät gewählt.</summary>
    DefaultDeviceChanged,

    /// <summary>Das verwendete Gerät wurde abgezogen oder deaktiviert.</summary>
    DeviceUnavailable,

    /// <summary>Das gewählte Gerät ist wieder da (bisher lief ein Ersatzgerät).</summary>
    DeviceAvailableAgain,

    /// <summary>Format oder Abtastrate des Geräts wurde in Windows geändert.</summary>
    DeviceFormatChanged,

    /// <summary>Die Wiedergabe ist mit einem Fehler abgebrochen oder das Gerät liefert keine Daten mehr an.</summary>
    PlaybackFailed,
}

/// <summary>Spielt die Engine über ein Audiogerät ab.</summary>
public interface IAudioOutputService : IDisposable
{
    /// <summary>
    /// Wird ausgelöst, wenn sich in Windows etwas an den Wiedergabegeräten ändert, das einen Neustart der Ausgabe
    /// erfordert. Kommt aus einem beliebigen Thread; der Empfänger muss selbst in den UI-Thread wechseln.
    /// </summary>
    event EventHandler<AudioDeviceChangeKind>? DevicesChanged;

    /// <summary>True, wenn das gewählte Gerät fehlt und ersatzweise das Standardgerät verwendet wird.</summary>
    bool IsUsingFallbackDevice { get; }

    /// <summary>Aktuelle Einstellungen.</summary>
    AudioOutputSettings CurrentSettings { get; }

    /// <summary>Beschreibung des aktiven Geräts für die Statusleiste.</summary>
    string DeviceDescription { get; }

    /// <summary>Ausgabelatenz des laufenden Geräts in Sekunden (für die zeitgenaue Aufnahme).</summary>
    double OutputLatencySeconds { get; }

    /// <summary>Tatsächliche Puffergröße des laufenden Geräts in Samples (0 = keine Ausgabe).</summary>
    int ActiveBufferSize { get; }

    /// <summary>
    /// Verhindert (true) oder erlaubt wieder (false), dass der Rechner von selbst in den Ruhezustand geht – während
    /// Wiedergabe, Aufnahme und Export. Immer aus dem UI-Thread aufrufen.
    /// </summary>
    void SetKeepAwake(bool isKeptAwake)
    {
    }

    /// <summary>
    /// Fragt ab, welche Abtastraten und Puffergrößen ein Gerät erlaubt. Darf jederzeit aufgerufen werden; bei ASIO wird
    /// für den laufenden Treiber dessen Instanz verwendet.
    /// </summary>
    AudioDeviceCapabilities QueryCapabilities(AudioDriverKind driverKind, string deviceIdentifier, bool isExclusive);

    /// <summary>Verfügbare Geräte einer Treiberart.</summary>
    IReadOnlyList<AudioDeviceInfo> GetAvailableDevices(AudioDriverKind driverKind);

    /// <summary>Aufnahmegeräte für WASAPI (bei ASIO liefert der gewählte Treiber die Eingänge).</summary>
    IReadOnlyList<AudioDeviceInfo> GetAvailableInputDevices();

    /// <summary>Namen der Eingangskanäle des laufenden Eingangs (leer = kein Eingang).</summary>
    IReadOnlyList<string> InputChannelNames { get; }

    /// <summary>Eingangslatenz in Sekunden.</summary>
    double InputLatencySeconds { get; }

    /// <summary>Beschreibung des Eingangs (Gerät, Kanäle) oder ein Problem.</summary>
    string InputDescription { get; }

    /// <summary>
    /// Art des Ausgabegeräts laut Windows: true = Kopfhörer oder Headset, false = Lautsprecher u. a., null = unbekannt
    /// (z. B. ASIO).
    /// </summary>
    bool? IsHeadphoneOutput { get; }

    /// <summary>Ausgangskanäle des Geräts (2 = Stereo; ab 4 ist ein Kopfhörer-Mix auf 3/4 möglich).</summary>
    int OutputChannelCount { get; }

    /// <summary>Übernimmt neue Einstellungen; sie gelten ab dem nächsten <see cref="Start"/>.</summary>
    void Configure(AudioOutputSettings settings);

    /// <summary>Abtastrate, mit der die Engine für das gewählte Gerät vorbereitet werden soll.</summary>
    int QueryDeviceSampleRate();

    /// <summary>Startet die Ausgabe; die Engine liefert ab jetzt fortlaufend Audio.</summary>
    void Start(PlaybackEngine playbackEngine);

    /// <summary>Beendet die Ausgabe.</summary>
    void StopOutput();

    /// <summary>
    /// Öffnet das Einstellungsfenster eines ASIO-Treibers (Vorgabe der Puffergröße, Taktquelle, Routing des Interfaces).
    /// Lässt sich der Treiber nicht öffnen: <see cref="InvalidOperationException"/> mit dem Grund.
    /// </summary>
    void ShowDriverControlPanel(string asioDriverName);
}

/// <summary>Datei-Dialoge zum Öffnen und Speichern von Projekten.</summary>
public interface IFileDialogService
{
    /// <summary>Fragt nach einer Projektdatei zum Öffnen; null bei Abbruch.</summary>
    string? ShowOpenProjectDialog();

    /// <summary>Fragt nach einem Speicherort; null bei Abbruch.</summary>
    string? ShowSaveProjectDialog(string suggestedFileName, string? initialDirectory = null);

    /// <summary>Fragt nach einem Ordner (Arbeitsverzeichnis); null bei Abbruch.</summary>
    string? ShowFolderDialog(string title, string? initialDirectory);

    /// <summary>Fragt nach einer Sound-Datei (DX7-.syx oder Sample-Bibliothek); null bei Abbruch.</summary>
    string? ShowOpenSoundFileDialog(SoundFileKind soundFileKind);

    /// <summary>Fragt nach einer MIDI-Datei zum Importieren; null bei Abbruch.</summary>
    string? ShowOpenMidiFileDialog();

    /// <summary>Fragt nach einem Speicherort für eine MIDI-Datei; null bei Abbruch.</summary>
    string? ShowSaveMidiFileDialog(string suggestedFileName, string? initialDirectory = null);

    /// <summary>Fragt nach einer System-Exclusive-Datei (.syx); null bei Abbruch.</summary>
    string? ShowOpenSystemExclusiveDialog() => null;

    /// <summary>Fragt nach einem Speicherort für eine System-Exclusive-Datei; null bei Abbruch.</summary>
    string? ShowSaveSystemExclusiveDialog(string suggestedFileName) => null;

    /// <summary>Fragt nach einem Speicherort für ein Video (.mp4); null bei Abbruch.</summary>
    string? ShowSaveVideoFileDialog(string suggestedFileName, string? initialDirectory) => null;

    /// <summary>Fragt nach einem Programm (z. B. ffmpeg.exe); null bei Abbruch.</summary>
    string? ShowOpenProgramDialog(string title);

    /// <summary>Zeigt eine Datei im Explorer (Ordner geöffnet, Datei markiert).</summary>
    void ShowInFileExplorer(string filePath)
    {
    }

    /// <summary>Fragt nach einer Audiodatei (WAV, MP3, FLAC, AIFF …), z. B. einem Referenztrack; null bei Abbruch.</summary>
    string? ShowOpenAudioFileDialog(string title) => null;

    /// <summary>Fragt nach mehreren Audiodateien (fertige Spuren zum Mischen); leer bei Abbruch.</summary>
    IReadOnlyList<string> ShowOpenAudioFilesDialog(string title) => [];

    /// <summary>Fragt nach Samples für den AF Sampler (Audiodateien, SF2, SFZ, auch mehrere); leer bei Abbruch.</summary>
    IReadOnlyList<string> ShowOpenSampleFilesDialog(string title) => [];

    /// <summary>Fragt nach einer ONNX-Datei (eigenes Modell für die Stem-Trennung); null bei Abbruch.</summary>
    string? ShowOpenModelFileDialog(string title) => null;
}

/// <summary>Zeigt Dialogfenster an.</summary>
public interface IDialogService
{
    /// <summary>Zeigt die Audio-Einstellungen modal; true, wenn übernommen wurde.</summary>
    bool ShowAudioSettings(AudioSettingsViewModel audioSettingsViewModel);

    /// <summary>Zeigt den Dialog „Exportieren“ modal; true, wenn exportiert werden soll.</summary>
    bool ShowExport(Export.ExportViewModel exportViewModel);

    /// <summary>Lässt einen Eintrag aus einer Liste wählen (mit Suchfeld); null bei Abbruch.</summary>
    int? ShowItemPicker(string title, IReadOnlyList<string> items, int initiallySelectedIndex);

    /// <summary>
    /// Mehrfachauswahl mit Kästchen (z. B. welche Chops ein Clip ergeben soll); die Häkchen je Eintrag oder null bei
    /// Abbruch. Ohne Oberfläche: Abbruch.
    /// </summary>
    IReadOnlyList<bool>? ShowMultiChoice(string title, string message, IReadOnlyList<string> items, IReadOnlyList<bool> initiallyChecked) => null;

    /// <summary>Fragt nach einer Bestätigung (Ja/Nein).</summary>
    bool Confirm(string title, string message);

    /// <summary>Zeigt eine Meldung, die nur bestätigt wird (z. B. ein Fehler mit dem, was das Programm stattdessen getan hat).</summary>
    void ShowMessage(string title, string message)
    {
    }

    /// <summary>Öffnet eine Internetadresse im Browser.</summary>
    /// <param name="url">Adresse.</param>
    void OpenLink(string url)
    {
    }

    /// <summary>Fragt nach einem kurzen Text (z. B. einem Namen); null bei Abbruch.</summary>
    string? PromptText(string title, string label, string initialText);

    /// <summary>
    /// Fragt nach einem kurzen Text und lässt darunter in Auswahlfeldern je einen Eintrag wählen (z. B. Name, Art und
    /// Stil eines Loops); null bei Abbruch. Ohne eigene Oberfläche: nur der Text, die Auswahl bleibt, wie sie war.
    /// </summary>
    PromptAnswer? PromptTextWithChoices(string title, string label, string initialText, IReadOnlyList<PromptChoice> choices)
    {
        ArgumentNullException.ThrowIfNull(choices);
        return PromptText(title, label, initialText) is string text ? new PromptAnswer(text, [.. choices.Select(choice => choice.SelectedIndex)]) : null;
    }

    /// <summary>Zeigt die Übersicht aller Tastenkürzel.</summary>
    void ShowKeyboardShortcuts(IReadOnlyList<ShortcutListEntry> shortcuts);

    /// <summary>Zeigt „Über AF.MIXER“ (Version, Lizenz).</summary>
    void ShowAbout();

    /// <summary>Zeigt den Master-Assistenten modal; true, wenn übernommen wurde.</summary>
    bool ShowMasterAssistant(Assist.MasterAssistantViewModel masterAssistant) => false;

    /// <summary>Zeigt das Hilfe-Center (ein Fenster neben dem Arbeitsplatz, bleibt offen; ein zweiter Aufruf holt es nach vorn).</summary>
    void ShowHelpCenter(Help.HelpCenterViewModel helpCenter)
    {
    }

    /// <summary>Beendet die Anwendung (schließt das Hauptfenster).</summary>
    void RequestExit();

    /// <summary>
    /// Führt eine Aktion im UI-Thread aus (für Ereignisse aus Audio- oder MIDI-Threads, die die Oberfläche ändern).
    /// </summary>
    void RunOnUiThread(Action uiAction);

    /// <summary>Zeigt das Fenster „MIDI-Geräte und SysEx“ (nicht modal; ein zweiter Aufruf holt es nach vorn).</summary>
    void ShowSystemExclusive(Midi.SystemExclusiveViewModel systemExclusive)
    {
    }

    /// <summary>
    /// Zeigt eine Anzeige „bitte warten“ für einen Vorgang, der die Oberfläche eine Weile beschäftigt (Projekt öffnen,
    /// Spur löschen, Rückgängig – alles, was das Projekt neu aufbaut).
    /// Sie bewegt sich auch, während die Oberfläche selbst arbeitet. Geschlossen wird sie durch Dispose.
    /// </summary>
    /// <param name="title">Was geschieht.</param>
    /// <param name="detail">Womit (z. B. der Name des Projekts).</param>
    /// <param name="isAnimated">False: ohne Bewegung.</param>
    IDisposable ShowBusy(string title, string detail, bool isAnimated) => NoBusyIndicator.Instance;

    /// <summary>
    /// Zeigt den Dialog „Modell für Stems laden“ (Modell wählen, Lizenzvermerk, Laden mit Fortschritt); true, wenn ein
    /// Modell bereitsteht.
    /// </summary>
    bool ShowStemModelDialog(Stems.StemModelDialogViewModel dialog) => false;
}

/// <summary>Art einer MIDI-Eingangsnachricht.</summary>
public enum MidiInputMessageKind
{
    /// <summary>Taste gedrückt.</summary>
    NoteOn,

    /// <summary>Taste losgelassen.</summary>
    NoteOff,

    /// <summary>Haltepedal (CC 64); Wert ≥ 0,5 = gedrückt.</summary>
    SustainPedal,

    /// <summary>Modulationsrad (CC 1); Wert 0 bis 1.</summary>
    ModulationWheel,

    /// <summary>Tonhöhenrad; Wert −1 bis +1.</summary>
    PitchBend,

    /// <summary>Kanal-Aftertouch; Wert 0 bis 1.</summary>
    ChannelPressure,

    /// <summary>Polyfoner Aftertouch einer Taste; Wert 0 bis 1.</summary>
    PolyPressure,

    /// <summary>Blaswandler (CC 2); Wert 0 bis 1.</summary>
    Breath,

    /// <summary>Slide / Klangfarbe (CC 74, MPE); Wert 0 bis 1.</summary>
    Slide,

    /// <summary>Schwellpedal (CC 11); Wert 0 bis 1.</summary>
    Expression,

    /// <summary>Sostenuto-Pedal (CC 66); Wert ≥ 0,5 = gedrückt.</summary>
    SostenutoPedal,

    /// <summary>Leise-Pedal (CC 67); Wert 0 bis 1.</summary>
    SoftPedal,

    /// <summary>Jeder andere Regler (Control Change): <see cref="MidiInputMessage.NoteNumber"/> = Reglernummer, Wert 0 bis 1.</summary>
    ControlChange,

    /// <summary>Programmwechsel: <see cref="MidiInputMessage.NoteNumber"/> = Programm 0 bis 127.</summary>
    ProgramChange,

    /// <summary>Tonhöhe einer einzelnen Note (MIDI 2.0, MPE); Wert = Verstimmung in Halbtönen.</summary>
    NotePitch,

    /// <summary>Klangfarbe einer einzelnen Note; Wert 0 bis 1, −1 = wieder der Regler des Kanals.</summary>
    NoteTimbre,

    /// <summary>Lautstärke einer einzelnen Note; Wert 0 bis 1.</summary>
    NoteVolume,

    /// <summary>Panorama einer einzelnen Note; Wert −1 bis +1.</summary>
    NotePan,
}

/// <summary>Eine Nachricht von einem MIDI-Eingang.</summary>
/// <param name="Kind">Art der Nachricht.</param>
/// <param name="NoteNumber">MIDI-Notennummer 0 bis 127 (bei Noten).</param>
/// <param name="Value">Anschlagstärke bzw. Reglerstellung 0 bis 1.</param>
/// <param name="DeviceName">Name des MIDI-Geräts (leer, wenn unbekannt).</param>
/// <param name="Channel">MIDI-Kanal 0 bis 15 (für MPE).</param>
public readonly record struct MidiInputMessage(MidiInputMessageKind Kind, int NoteNumber, double Value, string DeviceName = "", int Channel = 0);

/// <summary>Eine empfangene System-Exclusive-Nachricht.</summary>
/// <param name="DeviceName">Name des MIDI-Geräts.</param>
/// <param name="Message">Nachricht.</param>
public sealed record MidiSystemExclusiveInput(string DeviceName, AF.Mixer.Midi.SystemExclusiveMessage Message)
{
    /// <summary>Was sich an diesem Anschluss über MIDI-CI berichten und umstellen lässt; null = nichts.</summary>
    public AF.Mixer.Midi.ICapabilityInquiryHost? InquiryHost { get; init; }
}

/// <summary>Ein MIDI-Anschluss und was er kann.</summary>
/// <param name="Name">Name.</param>
/// <param name="IsMidi2">True, wenn das Gerät MIDI 2.0 spricht.</param>
public sealed record MidiPortInformation(string Name, bool IsMidi2);

/// <summary>
/// Empfängt Noten von allen angeschlossenen MIDI-Eingängen. Einsteigerfreundlich: Jedes Keyboard funktioniert
/// sofort, ohne Einrichtung; die Noten gehen an die ausgewählte Spur.
/// </summary>
public interface IMidiInputService : IDisposable
{
    /// <summary>Namen der geöffneten Eingänge.</summary>
    IReadOnlyList<string> OpenDeviceNames { get; }

    /// <summary>Sucht Geräte neu und öffnet alle; liefert die Namen der geöffneten Eingänge.</summary>
    IReadOnlyList<string> RefreshAndOpenAllDevices();

    /// <summary>Wird bei jeder Note ausgelöst – im Thread des MIDI-Treibers, nicht im UI-Thread.</summary>
    event EventHandler<MidiInputMessage>? MessageReceived;

    /// <summary>Wird bei jeder vollständigen System-Exclusive-Nachricht ausgelöst – im Thread des MIDI-Treibers.</summary>
    event EventHandler<MidiSystemExclusiveInput>? SystemExclusiveReceived
    {
        add { }
        remove { }
    }

    /// <summary>Ein Gerät wurde angeschlossen, abgezogen oder hat seine Angaben geändert (beliebiger Thread).</summary>
    event EventHandler? DevicesChanged
    {
        add { }
        remove { }
    }

    /// <summary>Die geöffneten Eingänge mit ihren Fähigkeiten.</summary>
    IReadOnlyList<MidiPortInformation> Ports => [.. OpenDeviceNames.Select(name => new MidiPortInformation(name, IsMidi2: false))];

    /// <summary>True, wenn Windows die Geräte über seine MIDI-2.0-Dienste anspricht.</summary>
    bool UsesMidi2Services => false;

    /// <summary>
    /// Bietet AF.MIXER anderen Programmen als MIDI-Gerät an (virtueller Anschluss) oder nimmt ihn zurück. Danach
    /// <see cref="RefreshAndOpenAllDevices"/> aufrufen.
    /// </summary>
    /// <returns>True, wenn der gewünschte Zustand erreicht ist; einen Anschluss gibt es nur über die Windows MIDI Services.</returns>
    bool SetVirtualPort(bool isOpen, string softwareVersion) => !isOpen;
}

/// <summary>
/// MIDI-Ausgänge: ein fest geöffnetes Gerät für Controller-Rückmeldungen (Motorfader, Leuchttasten, Display einer Mackie
/// Control) und beliebig viele Anschlüsse, an die Spuren und System Exclusive gehen.
/// </summary>
public interface IMidiOutputService : IDisposable
{
    /// <summary>Namen aller MIDI-Ausgänge (neu gesucht).</summary>
    IReadOnlyList<string> DeviceNames { get; }

    /// <summary>Name des geöffneten Ausgangs (leer = keiner).</summary>
    string OpenDeviceName { get; }

    /// <summary>Öffnet einen Ausgang nach Namen (schließt den bisherigen); false, wenn nicht vorhanden oder belegt.</summary>
    bool Open(string deviceName);

    /// <summary>Schließt den Ausgang.</summary>
    void Close();

    /// <summary>Sendet eine kurze Nachricht (Status mit Kanal, zwei Datenbytes).</summary>
    void SendShortMessage(int status, int data1, int data2);

    /// <summary>Sendet eine SysEx-Nachricht (mit F0 … F7).</summary>
    void SendSystemExclusive(byte[] message);

    /// <summary>Alle Ausgänge mit ihren Fähigkeiten (neu gesucht).</summary>
    IReadOnlyList<MidiPortInformation> Ports => [.. DeviceNames.Select(name => new MidiPortInformation(name, IsMidi2: false))];

    /// <summary>
    /// Sendet Universal MIDI Packets an einen Ausgang (öffnet ihn bei Bedarf). Geräte mit MIDI 1.0 bekommen die
    /// übersetzten Nachrichten. Von jedem Thread aus aufrufbar.
    /// </summary>
    /// <param name="portName">Name des Ausgangs.</param>
    /// <param name="words">Ein oder mehrere vollständige Pakete.</param>
    /// <param name="dueTimestamp">Zeitpunkt (<see cref="Stopwatch.GetTimestamp"/>), 0 = sofort; nur mit <see cref="SchedulesMessages"/>.</param>
    /// <returns>False, wenn der Ausgang fehlt oder belegt ist.</returns>
    bool SendPackets(string portName, ReadOnlySpan<uint> words, long dueTimestamp = 0) => false;

    /// <summary>Sendet eine SysEx-Nachricht (mit F0 … F7) an einen Ausgang (öffnet ihn bei Bedarf).</summary>
    /// <returns>False, wenn der Ausgang fehlt oder belegt ist.</returns>
    bool SendSystemExclusiveTo(string portName, byte[] message, long dueTimestamp = 0) => false;

    /// <summary>True, wenn der Ausgang Nachrichten selbst zum angegebenen Zeitpunkt sendet.</summary>
    bool SchedulesMessages => false;
}

/// <summary>MIDI-Ausgang ohne Gerät (Tests, Systeme ohne MIDI).</summary>
public sealed class NullMidiOutputService : IMidiOutputService
{
    /// <inheritdoc />
    public IReadOnlyList<string> DeviceNames => [];

    /// <inheritdoc />
    public string OpenDeviceName => string.Empty;

    /// <inheritdoc />
    public bool Open(string deviceName) => false;

    /// <inheritdoc />
    public void Close()
    {
    }

    /// <inheritdoc />
    public void SendShortMessage(int status, int data1, int data2)
    {
    }

    /// <inheritdoc />
    public void SendSystemExclusive(byte[] message)
    {
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }
}

/// <summary>Keine Anzeige (Tests, Oberflächen ohne Fenster).</summary>
public sealed class NoBusyIndicator : IDisposable
{
    /// <summary>Die eine Instanz.</summary>
    public static NoBusyIndicator Instance { get; } = new();

    private NoBusyIndicator()
    {
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
