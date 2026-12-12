using System.Windows.Input;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AF.Mixer.ViewModels.Recording;

/// <summary>Seite des Aufnahme-Fensters (Quellenart links).</summary>
public enum RecordingPage
{
    /// <summary>Eingänge des Interfaces und weitere Line-Eingänge.</summary>
    Inputs,

    /// <summary>Mikrofone, Headsets, Webcams.</summary>
    Microphones,

    /// <summary>Audio-CD.</summary>
    AudioCd,

    /// <summary>Programme und die gesamte Wiedergabe.</summary>
    Applications,

    /// <summary>Spielplatz: Gesamtsumme und einzelne Klangkörper.</summary>
    Playground,
}

/// <summary>Symbol einer Quelle (Linien-Icons wie im Entwurf).</summary>
public enum RecordingIcon
{
    /// <summary>Eingangsbuchse.</summary>
    Input,

    /// <summary>Mikrofon.</summary>
    Microphone,

    /// <summary>Webcam.</summary>
    Webcam,

    /// <summary>Headset.</summary>
    Headset,

    /// <summary>Disc.</summary>
    Disc,

    /// <summary>Programmfenster.</summary>
    Application,

    /// <summary>Lautsprecher (Wiedergabe ohne AF.MIXER).</summary>
    Speaker,

    /// <summary>Bildschirm (gesamte Wiedergabe).</summary>
    Monitor,

    /// <summary>Webbrowser.</summary>
    Globe,

    /// <summary>Musik-Player.</summary>
    Note,

    /// <summary>Videokonferenz.</summary>
    People,

    /// <summary>Video, Film.</summary>
    Film,
}

/// <summary>Ton eines Hinweis-Chips (Farbe aus dem Design System).</summary>
public enum RecordingTone
{
    /// <summary>Neutral (grau).</summary>
    Neutral,

    /// <summary>Gut (grün).</summary>
    Ok,

    /// <summary>Hinweis (gelb).</summary>
    Warn,

    /// <summary>Akzent (blau).</summary>
    Accent,

    /// <summary>Fehler (rot).</summary>
    Error,
}

/// <summary>Eintrag links: eine Quellenart mit Anzahl.</summary>
public sealed class RecordingPageItem : ObservableObject
{
    /// <summary>Erzeugt den Eintrag.</summary>
    public RecordingPageItem(RecordingPage page, string name, RecordingIcon icon, ICommand selectCommand)
    {
        Page = page;
        Name = name;
        Icon = icon;
        SelectCommand = selectCommand;
    }

    /// <summary>Seite.</summary>
    public RecordingPage Page { get; }

    /// <summary>Name.</summary>
    public string Name { get; }

    /// <summary>Symbol.</summary>
    public RecordingIcon Icon { get; }

    /// <summary>Wählt die Seite.</summary>
    public ICommand SelectCommand { get; }

    /// <summary>Verfügbare Quellen.</summary>
    public int Count
    {
        get => _count;
        set => SetProperty(ref _count, value);
    }

    /// <summary>Gewählt.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    private int _count;
    private bool _isSelected;
}

/// <summary>Eine Quelle in der Liste (Mitte), mit kleinem Pegel.</summary>
public sealed class RecordingSourceItem : ObservableObject
{
    /// <summary>Erzeugt den Eintrag.</summary>
    public RecordingSourceItem(string name, string detail, RecordingIcon icon, RecordingSourceDefinition source, int channel, bool isStereo, bool isAvailable)
    {
        Name = name;
        Detail = detail;
        Icon = icon;
        Source = source;
        Channel = channel;
        IsStereo = isStereo;
        IsAvailable = isAvailable;
    }

    /// <summary>Name.</summary>
    public string Name { get; }

    /// <summary>Zweite Zeile (Format, Zustand).</summary>
    public string Detail { get; }

    /// <summary>Symbol.</summary>
    public RecordingIcon Icon { get; }

    /// <summary>Quelle, die beim Wählen auf die Spur kommt.</summary>
    public RecordingSourceDefinition Source { get; }

    /// <summary>Erster Kanal innerhalb der Quelle.</summary>
    public int Channel { get; }

    /// <summary>Kanalpaar (Stereo).</summary>
    public bool IsStereo { get; }

    /// <summary>Verfügbar (sonst gedimmt mit Grund im Chip).</summary>
    public bool IsAvailable { get; }

    /// <summary>Wählt die Quelle für die Spur (null bei nicht wählbaren Zeilen).</summary>
    public ICommand? ChooseCommand { get; set; }

    /// <summary>Fenstertitel (Programme).</summary>
    public string WindowTitle { get; init; } = string.Empty;

    /// <summary>Anzahl der Fenster (Programme).</summary>
    public int WindowCount { get; init; }

    /// <summary>Kanalzahl der Quelle (für die Kanalwahl in den Einstellungen).</summary>
    public int SourceChannelCount { get; init; } = 1;

    /// <summary>Abtastrate der Quelle in Hz (0 = unbekannt).</summary>
    public int SourceSampleRate { get; init; }

    /// <summary>Formatzeile für die Einstellungen.</summary>
    public string FormatText { get; init; } = string.Empty;

    /// <summary>Ein Pegel wird gezeigt (bei Laufwerken nicht).</summary>
    public bool HasMeter { get; init; } = true;

    /// <summary>Hinweis-Chip (leer = keiner).</summary>
    public string ChipText
    {
        get => _chipText;
        set
        {
            if (SetProperty(ref _chipText, value))
            {
                OnPropertyChanged(nameof(HasChip));
            }
        }
    }

    /// <summary>Ton des Chips.</summary>
    public RecordingTone ChipTone
    {
        get => _chipTone;
        set => SetProperty(ref _chipTone, value);
    }

    /// <summary>True, wenn ein Chip gezeigt wird.</summary>
    public bool HasChip => _chipText.Length > 0;

    /// <summary>Pegel 0 … 1 (Anzeige).</summary>
    public double MeterPosition
    {
        get => _meterPosition;
        set => SetProperty(ref _meterPosition, value);
    }

    /// <summary>Ist die Quelle der Spur.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    private string _chipText = string.Empty;
    private RecordingTone _chipTone;
    private double _meterPosition;
    private bool _isSelected;

    /// <summary>Liefert den aktuellen Rohpegel (0 … 1); null = keiner.</summary>
    internal Func<float>? PeakSource { get; set; }

    /// <summary>Kennung für das Wiederfinden nach dem Neuaufbau der Liste.</summary>
    internal string MatchKey { get; init; } = string.Empty;
}

/// <summary>Eine Wahl in einem Segment-Schalter (Kanal, Mithören, Modus).</summary>
public sealed class RecordingChoice : ObservableObject
{
    /// <summary>Erzeugt die Wahl.</summary>
    public RecordingChoice(string name, ICommand selectCommand, bool isEnabled = true)
    {
        Name = name;
        SelectCommand = selectCommand;
        IsEnabled = isEnabled;
    }

    /// <summary>Beschriftung.</summary>
    public string Name { get; }

    /// <summary>Wählt.</summary>
    public ICommand SelectCommand { get; }

    /// <summary>Wählbar (sonst gedimmt).</summary>
    public bool IsEnabled { get; }

    /// <summary>Gewählt.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    private bool _isSelected;
}

/// <summary>Aufnahme-Einstellung einer Spur für Rückgängig: Quelle, erster Kanal, Stereo, Mithören beim Scharfschalten.</summary>
/// <param name="Source">Quelle (Kopie).</param>
/// <param name="Channel">Erster Kanal (−1 = keiner).</param>
/// <param name="IsStereo">Kanalpaar.</param>
/// <param name="IsMonitoringEnabled">Mithören beim Scharfschalten.</param>
public sealed record RecordingSetting(RecordingSourceDefinition Source, int Channel, bool IsStereo, bool IsMonitoringEnabled)
{
    /// <summary>True, wenn alles gleich ist.</summary>
    public bool IsSameAs(RecordingSetting other)
        => other is not null && Source.IsSameAs(other.Source) && Channel == other.Channel && IsStereo == other.IsStereo && IsMonitoringEnabled == other.IsMonitoringEnabled;
}

/// <summary>Ziel beim Einlesen einer Audio-CD.</summary>
public enum CdImportTarget
{
    /// <summary>Hintereinander auf diese Spur ab der Abspielposition (Standard).</summary>
    AppendToTrack,

    /// <summary>Je Titel eine neue Audiospur.</summary>
    TrackPerTitle,

    /// <summary>Nur als Datei in den Ordner „Audio“ des Projekts.</summary>
    FolderOnly,
}

/// <summary>Ein eingelesener Titel.</summary>
/// <param name="FilePath">WAV-Datei.</param>
/// <param name="Title">Name.</param>
/// <param name="Frames">Länge in Frames (44,1 kHz).</param>
public sealed record CdImportedTrack(string FilePath, string Title, long Frames);

/// <summary>Ein Titel der Audio-CD in der Titeltabelle.</summary>
public sealed class CdTrackItem : ObservableObject
{
    private bool _isChecked = true;
    private bool _isFocused;
    private bool _isReading;
    private string _stateText = string.Empty;
    private RecordingTone _stateTone;
    private double _startSeconds;
    private double _endSeconds;

    /// <summary>Erzeugt die Zeile.</summary>
    public CdTrackItem(AudioCdTrack track, string title, ICommand focusCommand)
    {
        Track = track;
        Title = title;
        FocusCommand = focusCommand;
    }

    /// <summary>Titel der Disc.</summary>
    public AudioCdTrack Track { get; }

    /// <summary>Nummer („03“).</summary>
    public string NumberText => Track.Number.ToString("00", CultureInfo.InvariantCulture);

    /// <summary>Name (CD-Text oder „Titel 03“).</summary>
    public string Title { get; }

    /// <summary>Länge des gewählten Bereichs („4:12“).</summary>
    public string LengthText => RecordingWindowViewModel.FormatDuration(RangeSeconds);

    /// <summary>Länge des Bereichs in Sekunden.</summary>
    public double RangeSeconds => (EndSeconds > 0 ? Math.Min(EndSeconds, Track.Seconds) : Track.Seconds) - Math.Min(StartSeconds, Track.Seconds);

    /// <summary>Wählt die Zeile (Bereich bearbeiten, in Echtzeit: dieser Titel).</summary>
    public ICommand FocusCommand { get; }

    /// <summary>Wird eingelesen.</summary>
    public bool IsChecked
    {
        get => _isChecked;
        set => SetProperty(ref _isChecked, value);
    }

    /// <summary>Gewählte Zeile.</summary>
    public bool IsFocused
    {
        get => _isFocused;
        set => SetProperty(ref _isFocused, value);
    }

    /// <summary>Wird gerade gelesen.</summary>
    public bool IsReading
    {
        get => _isReading;
        set => SetProperty(ref _isReading, value);
    }

    /// <summary>Zustand („fertig“, „liest … 62 %“).</summary>
    public string StateText
    {
        get => _stateText;
        set
        {
            if (SetProperty(ref _stateText, value))
            {
                OnPropertyChanged(nameof(HasState));
            }
        }
    }

    /// <summary>Ton des Zustands.</summary>
    public RecordingTone StateTone
    {
        get => _stateTone;
        set => SetProperty(ref _stateTone, value);
    }

    /// <summary>True mit Zustand.</summary>
    public bool HasState => _stateText.Length > 0;

    /// <summary>Beginn des Bereichs in Sekunden.</summary>
    public double StartSeconds
    {
        get => _startSeconds;
        set
        {
            if (SetProperty(ref _startSeconds, value))
            {
                OnPropertyChanged(nameof(LengthText));
                OnPropertyChanged(nameof(RangeSeconds));
            }
        }
    }

    /// <summary>Ende des Bereichs in Sekunden (0 = Titelende).</summary>
    public double EndSeconds
    {
        get => _endSeconds;
        set
        {
            if (SetProperty(ref _endSeconds, value))
            {
                OnPropertyChanged(nameof(LengthText));
                OnPropertyChanged(nameof(RangeSeconds));
            }
        }
    }
}
