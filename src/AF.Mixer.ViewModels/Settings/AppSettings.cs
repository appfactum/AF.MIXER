using System.Text.Json;
using System.Text.Json.Serialization;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.ViewModels.Settings;

/// <summary>Bereiche der Oberfläche mit eigener Bedienstufe (Einstellungen → Komplexität je Bereich).</summary>
public enum UiArea
{
    /// <summary>Spuren, Kopfzeile, linke Seite.</summary>
    Arrangement,

    /// <summary>Mixer im Dock und im Vollbild.</summary>
    Mixer,

    /// <summary>Piano-Roll und Geräte-Kette.</summary>
    Editor,

    /// <summary>Automation (ab Etappe 6).</summary>
    Automation,

    /// <summary>Browser (rechte Seite).</summary>
    Browser,

    /// <summary>Hinweise: Tooltips, Tipps, Coach.</summary>
    Hints,
}

/// <summary>Wann sich der Smart Doctor meldet.</summary>
public enum SmartDoctorMode
{
    /// <summary>Immer: Probleme und Mix-Vorschläge.</summary>
    Always,

    /// <summary>Nur bei Problemen (Übersteuerung, Aussetzer, fehlende Dateien).</summary>
    OnProblems,

    /// <summary>Aus.</summary>
    Off,
}

/// <summary>Akzentfarben laut Design-System (Einstellungen → Darstellung).</summary>
public enum AccentColor
{
    /// <summary>Blau #2F6FEB (Standard).</summary>
    Blue,

    /// <summary>Violett #7C5CFF.</summary>
    Violet,

    /// <summary>Petrol #0E9F8E.</summary>
    Teal,

    /// <summary>Orange #E8833A.</summary>
    Orange,

    /// <summary>Rot #E5484D.</summary>
    Red,

    /// <summary>Grafit #5A6170.</summary>
    Graphite,

    /// <summary>Bernstein #F0A53A (Standard seit dem Design „Atelier“; am Ende, damit gespeicherte Werte gültig bleiben).</summary>
    Amber,
}

/// <summary>Bereitstellung für Dauerhaftes (Einstellungen-Datei). Tests verwenden <see cref="InMemorySettingsStore"/>.</summary>
public interface ISettingsStore
{
    /// <summary>Liest die Einstellungen; bei fehlender oder defekter Datei die Standardwerte.</summary>
    AppSettings Load();

    /// <summary>Speichert die Einstellungen.</summary>
    void Save(AppSettings settings);
}

/// <summary>
/// Alle Einstellungen der Anwendung (nicht des Projekts). Wird als JSON gespeichert, unbekannte oder fehlende
/// Werte fallen auf den Standard zurück, damit ältere Dateien weiter funktionieren.
/// </summary>
public sealed class AppSettings
{
    /// <summary>Kleinster Wert der Oberflächengröße in Prozent.</summary>
    public const int MinimumUiScalePercent = 90;

    /// <summary>Größter Wert der Oberflächengröße in Prozent.</summary>
    public const int MaximumUiScalePercent = 200;

    /// <summary>Breite der Spurköpfe je Stufe (0 = Standardbreite der Stufe; am rechten Rand der Spurköpfe ziehbar).</summary>
    public double TrackHeaderWidthBeginner { get; set; }

    /// <summary>Breite der Spurköpfe im Standard (0 = Standardbreite).</summary>
    public double TrackHeaderWidthStandard { get; set; }

    /// <summary>Breite der Spurköpfe im Experten-Modus (0 = Standardbreite).</summary>
    public double TrackHeaderWidthExpert { get; set; }

    /// <summary>Breite der Clip-Launcher-Spalte im Arrangement (Pixel; per Ziehen am rechten Rand änderbar).</summary>
    public double LauncherColumnWidth { get; set; } = 320;

    /// <summary>Audiotreiber (WASAPI oder ASIO).</summary>
    public AudioDriverKind AudioDriver { get; set; } = AudioDriverKind.Wasapi;

    /// <summary>Ausgabegerät: WASAPI-Geräte-ID oder ASIO-Treibername (leer = Windows-Standardgerät bzw. erster ASIO-Treiber).</summary>
    public string AudioDevice { get; set; } = string.Empty;

    /// <summary>Aufnahmegerät für WASAPI (leer = Standard, „none“ = kein Eingang).</summary>
    public string AudioInputDevice { get; set; } = string.Empty;

    /// <summary>Puffergröße in Samples (0 = automatisch).</summary>
    public int AudioBufferSize { get; set; }

    /// <summary>Abtastrate in Hz (0 = wie das Gerät).</summary>
    public int AudioSampleRate { get; set; }

    /// <summary>WASAPI im exklusiven Modus.</summary>
    public bool IsAudioExclusive { get; set; }

    /// <summary>Ordner, in dem neue Projekte ihr Arbeitsverzeichnis bekommen (leer = Dokumente\AF.MIXER).</summary>
    public string ProjectsFolder { get; set; } = string.Empty;

    /// <summary>True, sobald die Ersteinrichtung abgeschlossen oder übersprungen wurde.</summary>
    public bool IsFirstRunCompleted { get; set; }

    /// <summary>Bedienstufe je Bereich.</summary>
    public Dictionary<UiArea, ComplexityLevel> AreaLevels { get; set; } = [];

    /// <summary>Farbschema.</summary>
    public ThemePreference Theme { get; set; } = ThemePreference.System;

    /// <summary>Sprache („de“ oder „en“); leer = Systemsprache.</summary>
    public string Language { get; set; } = string.Empty;

    /// <summary>Akzentfarbe.</summary>
    public AccentColor Accent { get; set; } = AccentColor.Amber;

    /// <summary>
    /// Stand des Designs, mit dem diese Einstellungen zuletzt gespeichert wurden (0 = vor „Atelier“). Beim ersten Laden
    /// mit einem neueren Design wird die Akzentfarbe einmal auf dessen Vorgabe gesetzt; danach gilt wieder die eigene Wahl.
    /// </summary>
    public int DesignGeneration { get; set; }

    /// <summary>Aktueller Stand des Designs (1 = „Atelier“, November 2026).</summary>
    public const int CurrentDesignGeneration = 1;

    /// <summary>
    /// Stand der Leistungs-Voreinstellungen, mit dem die Einstellungen zuletzt gespeichert wurden. Ältere Einstellungen
    /// bekommen beim Lesen einmal die Hintergrundarbeit ausgeschaltet; danach gilt wieder die eigene Wahl. Neue
    /// Installationen starten mit eingeschalteter Vorausberechnung.
    /// </summary>
    public int PerformanceGeneration { get; set; }

    /// <summary>Aktueller Stand der Leistungs-Voreinstellungen (1 = Hintergrundarbeit nur auf Wunsch, Dezember 2026).</summary>
    public const int CurrentPerformanceGeneration = 1;

    /// <summary>Oberflächengröße in Prozent (90 … 200).</summary>
    public int UiScalePercent { get; set; } = 100;

    /// <summary>Schriftgröße in Prozent der Grundgröße (90 … 150).</summary>
    public int FontScalePercent { get; set; } = 100;

    /// <summary>Tooltips anzeigen.</summary>
    public bool ShowToolTips { get; set; } = true;

    /// <summary>Super-Tooltips mit Erklärung (sonst nur Titel und Tastenkürzel).</summary>
    public bool ShowExtendedToolTips { get; set; } = true;

    /// <summary>Tipps im Inspektor und Coach anzeigen.</summary>
    public bool ShowTips { get; set; } = true;

    /// <summary>Hoher Kontrast.</summary>
    public bool IsHighContrast { get; set; }

    /// <summary>Bewegung reduzieren (keine Animationen).</summary>
    public bool ReduceMotion { get; set; }

    /// <summary>Übersteuerung im Master ansagen (Screenreader-Meldung).</summary>
    public bool AnnounceClipping { get; set; } = true;

    /// <summary>Piano-Roll und Drum-Editor: Ein Rechtsklick löscht sofort, statt die Bedienkarte zu öffnen.</summary>
    public bool DeletesOnRightClick { get; set; }

    /// <summary>Editoren: Der abgespielte Clip wiederholt sich.</summary>
    public bool IsClipAuditionLooping { get; set; } = true;

    /// <summary>Piano-Roll: Streifen mit der Anschlagstärke zeigen.</summary>
    public bool IsVelocityLaneVisible { get; set; } = true;

    /// <summary>Piano-Roll: Song-Übersicht und Akkordspur zeigen (bei genug Platz).</summary>
    public bool AreOverviewLanesVisible { get; set; } = true;

    /// <summary>Automatisch speichern.</summary>
    public bool IsAutosaveEnabled { get; set; } = true;

    /// <summary>Abstand des automatischen Speicherns in Minuten (Etappe 17: alle 2 Minuten).</summary>
    public int AutosaveIntervalMinutes { get; set; } = 2;

    /// <summary>
    /// Gespeicherte Stände je Projekt, die immer bleiben (die neuesten); ältere werden ausgedünnt, 0 = keine Stände.
    /// </summary>
    public int BackupCount { get; set; } = 20;

    /// <summary>Lautheitsziel des Mix-Checks in LUFS.</summary>
    public double LoudnessTargetLufs { get; set; } = -14.0;

    /// <summary>Höhe des Docks in Pixeln (Arbeitsplatz).</summary>
    public double DockHeight { get; set; }

    /// <summary>Gewählte Ansicht der Ausgangs-Analyse im Mixer (Index von OutputAnalyzerMode).</summary>
    public int OutputAnalyzerMode { get; set; }

    /// <summary>
    /// Abhörschutz am Ausgang zur Soundkarte: regelt Spitzen über 0 dBFS zurück und dämpft bei extremem Pegel
    /// (Rückkopplung, fehlerhaftes Plugin). Wirkt nicht auf Export und Pegelanzeigen.
    /// </summary>
    public bool IsMonitorProtectionEnabled { get; set; } = true;

    /// <summary>Die Ausgangs-Analyse im Mixer ist eingeklappt.</summary>
    public bool IsOutputAnalyzerCollapsed { get; set; }

    /// <summary>Höhe des einfachen Mix im Einstieg in Pixeln; 0 = Vorgabe.</summary>
    public double SimpleMixHeight { get; set; }

    /// <summary>Höhe der Geräte-Kette unter dem Mixer im Vollbild (0 = Standard).</summary>
    public double MixerDeviceChainHeight { get; set; }

    /// <summary>Der Mixer steht in einem eigenen Fenster (z. B. auf einem zweiten Bildschirm).</summary>
    public bool IsMixerDetached { get; set; }

    /// <summary>Lage des eigenen Mixer-Fensters; null, wenn es noch nie offen war.</summary>
    public MixerWindowPlacement? MixerWindowPlacement { get; set; }

    /// <summary>Der Visualizer steht in einem eigenen Fenster.</summary>
    public bool IsVisualizerDetached { get; set; }

    /// <summary>Lage des eigenen Visualizer-Fensters; null, wenn es noch nie offen war.</summary>
    public MixerWindowPlacement? VisualizerWindowPlacement { get; set; }

    /// <summary>Breite des Einstellbereichs im Visualizer.</summary>
    public double VisualizerPanelWidth { get; set; } = Visualizer.VisualizerViewModel.DefaultPanelWidth;

    /// <summary>Lage des Fensters von AF Rondo; null, wenn es noch nie offen war.</summary>
    public MixerWindowPlacement? RondoWindowPlacement { get; set; }

    /// <summary>Breite der rechten Seite (Browser) in Pixeln; 0 = Standard der Stufe. Mit der Maus ziehbar.</summary>
    public double BrowserWidth { get; set; }

    /// <summary>Breite der linken Seite (Inspektor) in Pixeln; 0 = Standard der Stufe. Mit der Maus ziehbar.</summary>
    public double InspectorWidth { get; set; }

    /// <summary>Linke Seite (Inspektor) sichtbar.</summary>
    public bool IsInspectorVisible { get; set; } = true;

    /// <summary>Rechte Seite (Browser bzw. Coach) sichtbar.</summary>
    public bool IsBrowserVisible { get; set; } = true;

    /// <summary>Favorisierte Klänge (Preset-Kennungen „Instrument/Preset“).</summary>
    public HashSet<string> FavoriteSounds { get; set; } = [];

    /// <summary>Favorisierte Loops („gen:Kennung“ für mitgelieferte, „file:Pfad“ für eigene).</summary>
    public HashSet<string> FavoriteLoops { get; set; } = [];

    /// <summary>Favorisierte Plugins (Schlüssel des Plugins).</summary>
    public HashSet<string> FavoritePlugins { get; set; } = [];

    /// <summary>Ordner, die im Browser unter „Dateien“ angezeigt werden.</summary>
    public List<string> SoundFolders { get; set; } = [];

    /// <summary>Eigene Loop-Ordner (Browser „Loops“).</summary>
    public List<string> LoopFolders { get; set; } = [];

    /// <summary>
    /// Art und Stil, die eigenen Loops zugewiesen wurden: Dateipfad → „Art;Stil“ (Namen der Aufzählungen, ein Teil darf
    /// leer sein). Mitgelieferte Loops bringen beides mit.
    /// </summary>
    public Dictionary<string, string> LoopTags { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Zuletzt geladene Klangbänke des AF GMSynth (Dateipfade, neueste zuerst).</summary>
    public List<string> RecentGmBanks { get; set; } = [];

    /// <summary>
    /// MIDI-Import: True = die Klänge der Datei beibehalten (AF GMSynth je Kanal), False = eigene AF-Instrumente
    /// zuordnen. Gemerkt wird die letzte Wahl.
    /// </summary>
    public bool MidiImportKeepsSounds { get; set; } = true;

    /// <summary>Lieblingsklänge des AF GMSynth (Kennungen wie „gm.0.48“).</summary>
    public List<string> GmFavorites { get; set; } = [];

    /// <summary>Zusätzlicher Aufnahme-Ausgleich in Millisekunden (Feinabgleich, wenn Aufnahmen versetzt liegen).</summary>
    public double RecordingOffsetMilliseconds { get; set; }

    /// <summary>Eigene Plugin-Ordner (zusätzlich zu den Standardordnern).</summary>
    public List<string> PluginFolders { get; set; } = [];

    /// <summary>Standardordner des Systems für VST3 und CLAP durchsuchen.</summary>
    public bool UseStandardPluginFolders { get; set; } = true;

    /// <summary>Plugins beim Start prüfen (nur neue oder geänderte Dateien).</summary>
    public bool ScanPluginsOnStart { get; set; } = true;

    /// <summary>Vorausberechnung: ruhende Spuren im Hintergrund vorrechnen und aus dem Speicher spielen (Voreinstellung: an).</summary>
    public bool IsPrecomputeEnabled { get; set; } = true;

    /// <summary>Abstand der Prüfrunden der Vorausberechnung in Sekunden (2 … 120; Voreinstellung 10).</summary>
    public int PrecomputeCheckIntervalSeconds { get; set; } = 10;

    /// <summary>Ausführliches Diagnoseprotokoll für die Fehlersuche (Voreinstellung: aus; Fehler werden immer festgehalten).</summary>
    public bool IsDiagnosticsLogEnabled { get; set; }

    /// <summary>Wann sich der Smart Doctor meldet.</summary>
    public SmartDoctorMode SmartDoctor { get; set; } = SmartDoctorMode.OnProblems;

    /// <summary>Abgeschaltete Smart-Doctor-Hinweise (Art, z. B. „clip“).</summary>
    public HashSet<string> DisabledDoctorHints { get; set; } = [];

    /// <summary>Lernpfade im Coach anbieten.</summary>
    public bool OfferLearningPaths { get; set; } = true;

    /// <summary>Übersicht über das ganze Stück über dem Taktlineal des Arrangements zeigen.</summary>
    public bool ShowArrangementOverview { get; set; } = true;

    /// <summary>Editor eines ARA-Plugins im Dock (Audio-Editor) zeigen statt in einem eigenen Fenster.</summary>
    public bool ShowAraEditorInDock { get; set; } = true;

    /// <summary>ARA-Plugin läuft in Echtzeit mit (Abspielposition im Plugin, Anspielen von Noten).</summary>
    public bool AraRealtime { get; set; } = true;

    /// <summary>Alt gedrückt halten blendet die Tastenkürzel an den Bedienelementen ein.</summary>
    public bool ShowShortcutHints { get; set; } = true;

    /// <summary>Früherer Fortschritt der Lernpfade (nur noch gelesen, nicht mehr verwendet: der Fortschritt gehört jetzt zum Projekt).</summary>
    public Dictionary<string, List<string>> LearningProgress { get; set; } = [];

    /// <summary>Früher gewählter Lernpfad (nicht mehr verwendet: gehört jetzt zum Projekt).</summary>
    public string ActiveLearningPath { get; set; } = string.Empty;

    /// <summary>Eigene Tastenkürzel: Befehls-ID → Text („Ctrl+Shift+K“).</summary>
    public Dictionary<string, string> ShortcutOverrides { get; set; } = [];

    /// <summary>
    /// Frei angeordnete Reiter der Instrument-Fenster: Bereich („Organ|Organ|Tonewheel|Standard“) → Kästen mit Lage und Größe.
    /// </summary>
    public Dictionary<string, List<EditorLayoutItem>> EditorLayouts { get; set; } = [];

    /// <summary>Zuletzt gewählte Einstellungen des Export-Dialogs.</summary>
    public ExportSettings Export { get; set; } = new();

    /// <summary>Stem-Trennung des AF Sampler: Modell, Rechengerät, Ablage der Stems.</summary>
    public StemSettings Stems { get; set; } = new();

    /// <summary>AF.MIXER erscheint anderen Programmen als MIDI-Gerät (nur mit den Windows MIDI Services).</summary>
    public bool UsesVirtualMidiPort { get; set; }

    /// <summary>Vorzähler vor der Aufnahme in Takten (0 = aus). Standard: 1 Takt.</summary>
    public int CountInBars { get; set; } = 1;

    /// <summary>Vorlauf vor der Aufnahme in Takten (0 = aus): Wiedergabe beginnt früher, aufgenommen wird ab der Position.</summary>
    public int PreRollBars { get; set; } = 1;

    /// <summary>MIDI-Eingang einer Mackie Control (leer = keine).</summary>
    public string MackieInputDeviceName { get; set; } = string.Empty;

    /// <summary>MIDI-Ausgang der Mackie Control für Motorfader, Leuchten und Display (leer = keiner).</summary>
    public string MackieOutputDeviceName { get; set; } = string.Empty;

    /// <summary>Zuletzt gewählte Vorlage der Tastenkürzel („afmixer“, „ableton“, „protools“, „logic“).</summary>
    public string KeymapTemplate { get; set; } = string.Empty;

    /// <summary>Startseite „Was möchtest du machen?“ beim Programmstart zeigen (Etappe 17).</summary>
    public bool ShowStartPage { get; set; } = true;

    /// <summary>Beim Start auf GitHub nachsehen, ob es eine neue Fassung gibt.</summary>
    public bool ChecksForUpdatesOnStart { get; set; } = true;

    /// <summary>Fassung, auf die schon mit der geöffneten Karte hingewiesen wurde.</summary>
    public string LastAnnouncedUpdate { get; set; } = string.Empty;

    /// <summary>Beim Start direkt das zuletzt geöffnete Projekt laden (Experte; ersetzt die Startseite).</summary>
    public bool OpenLastProjectOnStart { get; set; }

    /// <summary>Zuletzt geöffnete oder gespeicherte Projekte, neuestes zuerst (höchstens zehn).</summary>
    public List<RecentProjectEntry> RecentProjects { get; set; } = [];

    /// <summary>Bedienstufe eines Bereichs (Standard, wenn nicht gesetzt).</summary>
    public ComplexityLevel LevelFor(UiArea area) => AreaLevels.TryGetValue(area, out ComplexityLevel level) ? level : ComplexityLevel.Standard;

    /// <summary>Tiefe Kopie (für „Abbrechen“ im Einstellungsdialog und für Tests).</summary>
    public AppSettings Clone() => JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(this, SerializerOptions), SerializerOptions)!;

    /// <summary>JSON-Darstellung.</summary>
    public string ToJson()
    {
        DesignGeneration = CurrentDesignGeneration;
        PerformanceGeneration = CurrentPerformanceGeneration;
        return JsonSerializer.Serialize(this, SerializerOptions);
    }

    /// <summary>Liest JSON; defekte Inhalte ergeben die Standardwerte.</summary>
    public static AppSettings FromJson(string json)
    {
        try
        {
            AppSettings settings = JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions) ?? new AppSettings();
            settings.Normalize();
            if (settings.DesignGeneration < CurrentDesignGeneration)
            {
                // Neues Design: einmal dessen Akzentfarbe übernehmen (die alte Vorgabe Blau passt nicht zu den warmen Flächen).
                settings.Accent = AccentColor.Amber;
                settings.DesignGeneration = CurrentDesignGeneration;
            }

            if (settings.PerformanceGeneration < CurrentPerformanceGeneration)
            {
                // Früher liefen Vorausberechnung und Diagnoseprotokoll ungefragt mit: einmal ausschalten. Nur neue
                // Installationen starten mit eingeschalteter Vorausberechnung.
                settings.IsPrecomputeEnabled = false;
                settings.IsDiagnosticsLogEnabled = false;
                settings.PerformanceGeneration = CurrentPerformanceGeneration;
            }

            return settings;
        }
        catch (JsonException)
        {
            return new AppSettings();
        }
    }

    /// <summary>Bringt Werte in ihre gültigen Bereiche.</summary>
    public void Normalize()
    {
        UiScalePercent = Math.Clamp(UiScalePercent, MinimumUiScalePercent, MaximumUiScalePercent);
        FontScalePercent = Math.Clamp(FontScalePercent, 90, 150);
        AutosaveIntervalMinutes = Math.Clamp(AutosaveIntervalMinutes, 1, 60);
        PrecomputeCheckIntervalSeconds = Math.Clamp(PrecomputeCheckIntervalSeconds, 2, 120);
        BackupCount = Math.Clamp(BackupCount, 0, 100);
        LoudnessTargetLufs = Math.Clamp(LoudnessTargetLufs, -30.0, -5.0);
        AreaLevels ??= [];
        FavoriteSounds ??= [];
        FavoriteLoops ??= [];
        FavoritePlugins ??= [];
        SoundFolders ??= [];
        LoopFolders ??= [];
        LoopTags = LoopTags is null ? new(StringComparer.OrdinalIgnoreCase) : new(LoopTags, StringComparer.OrdinalIgnoreCase);
        RecentGmBanks ??= [];
        GmFavorites ??= [];
        PluginFolders ??= [];
        DisabledDoctorHints ??= [];
        LearningProgress ??= [];
        ActiveLearningPath ??= string.Empty;
        RecordingOffsetMilliseconds = Math.Clamp(RecordingOffsetMilliseconds, -200.0, 200.0);
        ShortcutOverrides ??= [];
        Language ??= string.Empty;
        AudioDevice ??= string.Empty;
        AudioInputDevice ??= string.Empty;
        AudioBufferSize = Math.Clamp(AudioBufferSize, 0, 8192);
        AudioSampleRate = Math.Clamp(AudioSampleRate, 0, 384_000);
        CountInBars = Math.Clamp(CountInBars, 0, 4);
        PreRollBars = Math.Clamp(PreRollBars, 0, 4);
        MackieInputDeviceName ??= string.Empty;
        MackieOutputDeviceName ??= string.Empty;
        KeymapTemplate ??= string.Empty;
        RecentProjects = RecentProjectList.Normalize(RecentProjects);
        Export ??= new ExportSettings();
        Export.Artist ??= string.Empty;
        Export.FfmpegPath ??= string.Empty;
        Export.RangeKey ??= "song";
        Export.NormalizationKey ??= string.Empty;
        Export.SampleRate = Math.Clamp(Export.SampleRate, 8_000, 192_000);
        Export.BitrateKilobitsPerSecond = Math.Clamp(Export.BitrateKilobitsPerSecond, 32, 510);
        Stems ??= new StemSettings();
        Stems.ModelIdentifier = string.IsNullOrWhiteSpace(Stems.ModelIdentifier) ? StemSettings.DefaultModel : Stems.ModelIdentifier;
        Stems.CustomModelPath ??= string.Empty;
    }

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };
}

/// <summary>Einstellungen nur im Speicher (Tests, schreibgeschützte Umgebung).</summary>
public sealed class InMemorySettingsStore : ISettingsStore
{
    private AppSettings _settings;

    /// <summary>Erzeugt den Speicher mit Startwerten.</summary>
    public InMemorySettingsStore(AppSettings? initialSettings = null) => _settings = initialSettings ?? new AppSettings { IsFirstRunCompleted = true };

    /// <summary>Anzahl der Speichervorgänge (für Tests).</summary>
    public int SaveCount { get; private set; }

    /// <inheritdoc />
    public AppSettings Load() => _settings.Clone();

    /// <inheritdoc />
    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings.Clone();
        SaveCount++;
    }
}

/// <summary>Einstellungen als JSON-Datei (unter Windows in %APPDATA%\AF.MIXER\settings.json).</summary>
public sealed class JsonFileSettingsStore : ISettingsStore
{
    private readonly string _filePath;

    /// <summary>Erzeugt den Speicher für eine Datei.</summary>
    public JsonFileSettingsStore(string filePath) => _filePath = filePath;

    /// <summary>Standardpfad im Benutzerprofil.</summary>
    public static string DefaultFilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AF.MIXER", "settings.json");

    /// <inheritdoc />
    public AppSettings Load()
    {
        try
        {
            return File.Exists(_filePath) ? AppSettings.FromJson(File.ReadAllText(_filePath)) : new AppSettings();
        }
        catch (IOException)
        {
            return new AppSettings();
        }
        catch (UnauthorizedAccessException)
        {
            return new AppSettings();
        }
    }

    /// <inheritdoc />
    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            string temporaryPath = _filePath + ".tmp";
            File.WriteAllText(temporaryPath, settings.ToJson());
            File.Move(temporaryPath, _filePath, overwrite: true);
        }
        catch (IOException)
        {
            // Einstellungen sind nicht kritisch: beim nächsten Speichern erneut versuchen.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

/// <summary>Zuletzt gewählte Einstellungen des Export-Dialogs (Format, Auflösung, Ziel der Lautheit, Stems, ffmpeg).</summary>
public sealed class ExportSettings
{
    /// <summary>Format.</summary>
    public AF.Mixer.Engine.Export.AudioExportFormat Format { get; set; } = AF.Mixer.Engine.Export.AudioExportFormat.Wav;

    /// <summary>Auflösung (WAV, AIFF, FLAC).</summary>
    public AF.Mixer.Engine.Export.WaveSampleFormat SampleFormat { get; set; } = AF.Mixer.Engine.Export.WaveSampleFormat.Pcm24;

    /// <summary>Abtastrate.</summary>
    public int SampleRate { get; set; } = 48_000;

    /// <summary>Bitrate in kbit/s (MP3, Ogg, Opus).</summary>
    public int BitrateKilobitsPerSecond { get; set; } = 256;

    /// <summary>Bereich („song“, „loop“, „section:n“).</summary>
    public string RangeKey { get; set; } = "song";

    /// <summary>Lautheitsziel (leer = keins).</summary>
    public string NormalizationKey { get; set; } = string.Empty;

    /// <summary>Gesamtmix exportieren.</summary>
    public bool ExportMix { get; set; } = true;

    /// <summary>Stems exportieren.</summary>
    public bool ExportStems { get; set; }

    /// <summary>Stems mit Master-Effekten.</summary>
    public bool StemsIncludeMasterEffects { get; set; }

    /// <summary>Interpret.</summary>
    public string Artist { get; set; } = string.Empty;

    /// <summary>True: Das Video blendet am Ende nach Schwarz.</summary>
    public bool VideoFadesOut { get; set; } = true;

    /// <summary>Bilder je Sekunde im Video des Visualizers (30 oder 60).</summary>
    public int VideoFramesPerSecond { get; set; } = 30;

    /// <summary>Pfad zu ffmpeg (leer = in PATH suchen).</summary>
    public string FfmpegPath { get; set; } = string.Empty;
}

/// <summary>Worauf die Stem-Trennung rechnet.</summary>
public enum StemDevice
{
    /// <summary>Grafikkarte (DirectML), sonst Prozessor.</summary>
    Automatic,

    /// <summary>Nur Grafikkarte.</summary>
    Gpu,

    /// <summary>Nur Prozessor.</summary>
    Cpu,
}

/// <summary>Einstellungen der Stem-Trennung (Einstellungen › KI-Modelle).</summary>
public sealed class StemSettings
{
    /// <summary>Kennung des Standardmodells (HTDemucs v4).</summary>
    public const string DefaultModel = "htdemucs";

    /// <summary>Kennung für eine eigene ONNX-Datei.</summary>
    public const string CustomModel = "custom";

    /// <summary>Gewähltes Modell (Kennung aus dem Katalog oder <see cref="CustomModel"/>).</summary>
    public string ModelIdentifier { get; set; } = DefaultModel;

    /// <summary>Eigene ONNX-Datei (gleiche Schnittstelle wie HTDemucs).</summary>
    public string CustomModelPath { get; set; } = string.Empty;

    /// <summary>Rechengerät.</summary>
    public StemDevice Device { get; set; }

    /// <summary>Wo die Stems liegen.</summary>
    public AF.Mixer.Engine.Stems.StemStorageLocation Location { get; set; } = AF.Mixer.Engine.Stems.StemStorageLocation.ProjectFolder;
}
