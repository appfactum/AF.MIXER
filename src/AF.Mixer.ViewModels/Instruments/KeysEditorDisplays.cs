using AF.Mixer.Dsp.Instruments.Keys;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Großes Bild des Moduls Instrument: Familie (Flügel, Klavier, E-Piano, Clavinet &amp; Cembalo), die Modelle der
/// Familie als Kacheln und die Charakter-Voreinstellungen – alles für die Schicht im Kopf.
/// </summary>
public sealed class KeysInstrumentDisplayViewModel : ObservableObject
{
    private readonly KeysEditorViewModel _editor;

    internal KeysInstrumentDisplayViewModel(KeysEditorViewModel editor) => _editor = editor;

    /// <summary>Familien als Segment.</summary>
    public IReadOnlyList<KeysFamilyOptionViewModel> Families => _editor.Families;

    /// <summary>Modelle der Familie.</summary>
    public IReadOnlyList<KeysModelTileViewModel> ModelTiles => _editor.ModelTiles;

    /// <summary>Charakter-Voreinstellungen der Familie.</summary>
    public IReadOnlyList<KeysCharacterViewModel> Characters => _editor.Characters;

    /// <summary>Für welche Schicht („Schicht A“).</summary>
    public string LayerText => string.Format(_editor.Culture, _editor.Text("Keys_LayerName"), _editor.CurrentLayerLetter);

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>
/// Großes Bild des Moduls Mechanik, dem Modell folgend: Flügel und Klavier von der Seite (Deckel im Winkel des Reglers,
/// gestrichelt, wohin das Pad ihn gerade zieht), beim E-Piano Zinke und Tonabnehmer, beim Clavinet die vier
/// Filter-Wippen, beim Cembalo die vier Register.
/// </summary>
public sealed class KeysMechanicsDisplayViewModel : ObservableObject
{
    // Maße des Bilds (300 × 190): Scharnier des Deckels und seine Länge.
    private const double HingeX = 50.0;
    private const double HingeY = 118.0;
    private const double LidLength = 226.0;
    private readonly KeysEditorViewModel _editor;

    internal KeysMechanicsDisplayViewModel(KeysEditorViewModel editor) => _editor = editor;

    /// <summary>Flügel oder Klavier: Deckel von der Seite.</summary>
    public bool ShowsLid => _editor.IsHammered;

    /// <summary>E-Piano: Zinke und Tonabnehmer.</summary>
    public bool ShowsTine => _editor.IsElectric;

    /// <summary>Clavinet: Filter-Wippen.</summary>
    public bool ShowsClavFilters => _editor.IsClavinet;

    /// <summary>Cembalo: Register.</summary>
    public bool ShowsRegisters => _editor.IsHarpsichord;

    /// <summary>Filter-Wippen (Brilliant, Treble, Medium, Soft).</summary>
    public IReadOnlyList<MonoToggleViewModel> ClavFilterTabs => _editor.ClavFilterTabs;

    /// <summary>Register (8′ I, 8′ II, 4′, Laute).</summary>
    public IReadOnlyList<MonoToggleViewModel> RegisterTabs => _editor.RegisterTabs;

    /// <summary>Ende des Deckels (x).</summary>
    public double LidEndX => LidEnd(Lid(_editor.CurrentLayer)).X;

    /// <summary>Ende des Deckels (y).</summary>
    public double LidEndY => LidEnd(Lid(_editor.CurrentLayer)).Y;

    /// <summary>Ende des Deckels, wie er gerade klingt (Pad, Morph) (x).</summary>
    public double SoundingLidEndX => LidEnd(Lid(_editor.SoundingSound.Layer(_editor.SelectedLayer))).X;

    /// <summary>Ende des Deckels, wie er gerade klingt (y).</summary>
    public double SoundingLidEndY => LidEnd(Lid(_editor.SoundingSound.Layer(_editor.SelectedLayer))).Y;

    /// <summary>Das Pad zieht den Deckel gerade woandershin (gestrichelte Linie zeigen).</summary>
    public bool HasSoundingLid => ShowsLid && Math.Abs(Lid(_editor.SoundingSound.Layer(_editor.SelectedLayer)) - Lid(_editor.CurrentLayer)) > 0.005;

    /// <summary>Oberes Ende der Deckelstütze (x).</summary>
    public double StickTopX => HingeX + ((LidEndX - HingeX) * 0.68);

    /// <summary>Oberes Ende der Deckelstütze (y).</summary>
    public double StickTopY => HingeY - ((HingeY - LidEndY) * 0.68);

    /// <summary>„Deckel 100 %“.</summary>
    public string LidText => string.Format(_editor.Culture, _editor.Text("Keys_LidPicture"), _editor.Percent(Lid(_editor.CurrentLayer)));

    /// <summary>Lage des Tonabnehmers im Bild (Voicing: näher an der Zinke = mehr Biss).</summary>
    public double PickupLeft => 210.0 + 26.0 - (18.0 * Math.Clamp(_editor.CurrentLayer.Voicing, 0.0, 1.0));

    /// <summary>Dicke des Klangstabs im Bild (Bell: mehr Glocke).</summary>
    public double TonebarThickness => 3.0 + (7.0 * Math.Clamp(_editor.CurrentLayer.Bell, 0.0, 1.0));

    /// <summary>„Bell 60 % · Voicing 40 %“.</summary>
    public string TineText => _editor.Text("Keys_Bell") + " " + _editor.Percent(_editor.CurrentLayer.Bell) + " · " + _editor.Text("Keys_Voicing") + " "
        + _editor.Percent(_editor.CurrentLayer.Voicing);

    /// <summary>Zeile unter dem Bild.</summary>
    public string Caption => _editor.Text(ShowsLid ? "Keys_LidCaption" : ShowsTine ? "Keys_TineCaption" : ShowsClavFilters ? "Keys_ClavFiltersCaption" : "Keys_RegistersCaption");

    internal void Refresh()
    {
        foreach (MonoToggleViewModel tab in ClavFilterTabs.Concat(RegisterTabs))
        {
            tab.Refresh();
        }

        OnPropertyChanged(string.Empty);
    }

    private static double Lid(KeysLayerParameters layer) => Math.Clamp(layer.Lid, 0.0, 1.0);

    // Der Deckel öffnet von 4° (zu) bis 30° (ganz offen).
    private static (double X, double Y) LidEnd(double lid)
    {
        double angle = (4.0 + (lid * 26.0)) * Math.PI / 180.0;
        return (Math.Round(HingeX + (LidLength * Math.Cos(angle)), 1), Math.Round(HingeY - (LidLength * Math.Sin(angle)), 1));
    }
}

/// <summary>
/// Reiter „Tastatur“: Einzeln · Layer · Split, Split-Punkt und Balance, darüber die Bereiche der Schichten auf der
/// Klaviatur (A0 … C8).
/// </summary>
public sealed class KeysKeyboardTabViewModel : ObservableObject
{
    private const double KeyboardWidth = 420.0;
    private const int LowestNote = 21;
    private const int HighestNote = 108;
    private readonly KeysEditorViewModel _editor;

    internal KeysKeyboardTabViewModel(KeysEditorViewModel editor, MonoSectionViewModel section)
    {
        _editor = editor;
        Section = section;
        Mode = section.AllControls.OfType<MonoChoiceViewModel>().First();
    }

    /// <summary>Spielweise, Split-Punkt, Balance.</summary>
    public MonoSectionViewModel Section { get; }

    /// <summary>Einzeln · Layer · Split (als Segment).</summary>
    public MonoChoiceViewModel Mode { get; }

    /// <summary>Split-Punkt und Balance (gesperrt, solange sie nicht wirken).</summary>
    public IReadOnlyList<MonoControlViewModel> Knobs => _knobs.Get(Section.VisibleControls.Where(control => !ReferenceEquals(control, Mode)));

    private readonly StableList<MonoControlViewModel> _knobs = new();

    /// <summary>Split-Punkt (erste Note von Schicht A) für die Mini-Klaviatur; Ziehen dort ist ein Rückgängig-Schritt je Note.</summary>
    public int SplitNote
    {
        get => _editor.SplitNote;
        set => _editor.SplitNote = value;
    }

    /// <summary>Spielweise Split.</summary>
    public bool IsSplit => _editor.Sound.Mode == KeysLayerMode.Split;

    /// <summary>Spielweise Layer.</summary>
    public bool IsLayered => _editor.Sound.Mode == KeysLayerMode.Layer;

    /// <summary>Bereiche von links nach rechts.</summary>
    public IReadOnlyList<KeyboardZone> Zones
    {
        get
        {
            KeysParameters sound = _editor.Sound;
            string a = "A · " + _editor.ModelName(sound.LayerA.Model);
            string b = "B · " + _editor.ModelName(sound.LayerB.Model);
            int split = Math.Clamp(sound.SplitNote, LowestNote + 1, HighestNote);
            List<(string Name, int From, int To, string Color)> zones = sound.Mode switch
            {
                KeysLayerMode.Split => [(b, LowestNote, split - 1, "Brush.Track.Teal"), (a, split, HighestNote, "Brush.Accent")],
                KeysLayerMode.Layer => [(a + " + " + b, LowestNote, HighestNote, "Brush.Accent")],
                _ => [(a, LowestNote, HighestNote, "Brush.Accent")],
            };
            return [.. zones.Select(zone => new KeyboardZone(zone.Name, _editor.NoteName(zone.From) + " – " + _editor.NoteName(zone.To),
                Math.Round(KeyboardWidth * (zone.To - zone.From + 1) / (HighestNote - LowestNote + 1), 1), zone.Color))];
        }
    }

    /// <summary>Zeile unter der Klaviatur.</summary>
    public string Hint => _editor.Text(_editor.Sound.Mode switch
    {
        KeysLayerMode.Split => "Keys_KeyboardHintSplit",
        KeysLayerMode.Layer => "Keys_KeyboardHintLayer",
        _ => "Keys_KeyboardHintSolo",
    });

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Reiter „Anschlag“: Kurve, feste Dynamik, Hammer- und Taste-aus-Ansprache (beide Schichten).</summary>
public sealed class KeysTouchTabViewModel : ObservableObject
{
    internal KeysTouchTabViewModel(MonoSectionViewModel section) => Section = section;

    /// <summary>Anschlag.</summary>
    public MonoSectionViewModel Section { get; }

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Reiter „Stimmung“: Kammerton, Spreizung, Temperatur und Grundton; im Experten-Modus dazu je Taste.</summary>
public sealed class KeysTuningTabViewModel : ObservableObject
{
    private readonly KeysEditorViewModel _editor;

    internal KeysTuningTabViewModel(KeysEditorViewModel editor, MonoSectionViewModel section, KeysKeyTuningViewModel keyTuning)
    {
        _editor = editor;
        Section = section;
        KeyTuning = keyTuning;
    }

    /// <summary>Stimmung.</summary>
    public MonoSectionViewModel Section { get; }

    /// <summary>Stimmung und Pegel je Taste.</summary>
    public KeysKeyTuningViewModel KeyTuning { get; }

    /// <summary>Je Taste zeigen (nur Experte).</summary>
    public bool ShowsKeyTuning => _editor.IsExpert;

    internal void Refresh()
    {
        KeyTuning.Refresh();
        OnPropertyChanged(string.Empty);
    }
}
