using AF.Mixer.Dsp.Instruments.Keys;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Projects;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Dienste, die der Editor der AF Keys für Presets braucht.</summary>
/// <param name="Library">Eigene Klänge.</param>
/// <param name="Dialogs">Rückfragen (Überschreiben, Löschen).</param>
/// <param name="ReportStatus">Text für die Statuszeile des Hauptfensters.</param>
public sealed record KeysEditorServices(KeysPresetLibrary Library, IDialogService Dialogs, Action<string> ReportStatus);

/// <summary>Eigene Klänge der AF Keys (Standard: &lt;Arbeitsordner&gt;\Presets\Keys).</summary>
public sealed class KeysPresetLibrary : UserPresetLibrary
{
    /// <summary>Erzeugt die Bibliothek im Standardordner.</summary>
    public KeysPresetLibrary()
        : base(InstrumentKind.Keys, DefaultFolder, "AF Keys", data => KeysSerializer.TryDecode(data) is not null)
    {
    }

    /// <summary>Standardordner.</summary>
    public static string DefaultFolder => Path.Combine(ProjectFolders.DefaultProjectsRoot, "Presets", "Keys");
}

/// <summary>
/// Eine Schicht im Segment des Kopfs („A Konzertflügel“). Bei „Einzeln“ zeigt B ein „+“: Ein Klick legt die zweite
/// Schicht an (Spielweise Layer, rückgängig zu machen) und wählt sie.
/// </summary>
public sealed class KeysLayerTabViewModel : ObservableObject
{
    private readonly KeysEditorViewModel _editor;

    internal KeysLayerTabViewModel(KeysEditorViewModel editor, int index)
    {
        _editor = editor;
        Index = index;
        SelectCommand = new RelayCommand(() => IsSelected = true);
    }

    /// <summary>Wählt die Schicht („B +“: legt sie an).</summary>
    public IRelayCommand SelectCommand { get; }

    /// <summary>0 = A, 1 = B.</summary>
    public int Index { get; }

    /// <summary>„A“ bzw. „B“.</summary>
    public string Letter => Index == 0 ? "A" : "B";

    /// <summary>Modell der Schicht („Konzertflügel“); „+“, solange es keine Schicht B gibt.</summary>
    public string ModelText => IsAddButton ? "+" : _editor.ModelName(_editor.Sound.Layer(Index).Model);

    /// <summary>„A · Konzertflügel“.</summary>
    public string Title => Letter + " · " + ModelText;

    /// <summary>B bei „Einzeln“: legt die zweite Schicht an.</summary>
    public bool IsAddButton => Index == 1 && !_editor.HasSecondLayer;

    /// <summary>Super-Tipp.</summary>
    public string HelpKey => IsAddButton ? "Help_Keys_AddLayer" : "Help_Keys_LayerTab";

    /// <summary>Gewählt; „B +“ wählen legt Schicht B an.</summary>
    public bool IsSelected
    {
        get => !IsAddButton && _editor.SelectedLayer == Index;
        set
        {
            if (value && IsAddButton)
            {
                _editor.AddLayerCommand.Execute(null);
            }
            else if (value)
            {
                _editor.SelectedLayer = Index;
            }

            // Erneuter Klick auf die gewählte Schicht: gewählt bleiben.
            OnPropertyChanged(nameof(IsSelected));
        }
    }

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Eine Familie (Segment über den Modellkacheln).</summary>
public sealed class KeysFamilyOptionViewModel : ObservableObject
{
    private readonly KeysEditorViewModel _editor;

    internal KeysFamilyOptionViewModel(KeysEditorViewModel editor, KeysFamily family)
    {
        _editor = editor;
        Family = family;
    }

    /// <summary>Familie.</summary>
    public KeysFamily Family { get; }

    /// <summary>Name („Flügel“).</summary>
    public string Name => _editor.Text("Keys_KeysFamily_" + Family);

    /// <summary>Gewählt (Familie der gewählten Schicht).</summary>
    public bool IsSelected
    {
        get => _editor.CurrentFamily == Family;
        set
        {
            if (value)
            {
                _editor.SelectFamily(Family);
            }
            else
            {
                OnPropertyChanged(nameof(IsSelected));
            }
        }
    }

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Kachel eines Modells mit Namen und kurzer Beschreibung.</summary>
public sealed class KeysModelTileViewModel : ObservableObject
{
    private readonly KeysEditorViewModel _editor;
    private readonly bool _beginner;

    internal KeysModelTileViewModel(KeysEditorViewModel editor, KeysModel model, bool beginner)
    {
        _editor = editor;
        _beginner = beginner;
        Model = model;
        SelectCommand = new RelayCommand(() => editor.SelectModel(model, beginner));
    }

    /// <summary>Modell.</summary>
    public KeysModel Model { get; }

    /// <summary>Familie des Modells.</summary>
    public KeysFamily Family => KeysLayerParameters.FamilyOf(Model);

    /// <summary>Name.</summary>
    public string Name => _editor.ModelName(Model);

    /// <summary>Eine Zeile Charakter („voll, lang“).</summary>
    public string Description => _editor.Text("Keys_ModelHint_" + Model);

    /// <summary>Gewählt (Setzen wählt das Modell).</summary>
    public bool IsSelected
    {
        get => _editor.Sound.Layer(_beginner ? 0 : _editor.SelectedLayer).Model == Model;
        set
        {
            if (value)
            {
                _editor.SelectModel(Model, _beginner);
            }

            OnPropertyChanged(nameof(IsSelected));
        }
    }

    /// <summary>Modell wählen.</summary>
    public IRelayCommand SelectCommand { get; }

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Eine Charakter-Voreinstellung: setzt mehrere Technik-Regler zugleich (danach frei änderbar).</summary>
/// <param name="Key">Kennung („Warm“).</param>
/// <param name="Family">Familie, für die sie gilt.</param>
/// <param name="Apply">Setzt die Werte in Schicht und Klang.</param>
public sealed record KeysCharacter(string Key, KeysFamily Family, Action<KeysLayerParameters, KeysParameters> Apply);

/// <summary>Die Charakter-Voreinstellungen je Familie.</summary>
public static class KeysCharacters
{
    private static readonly KeysCharacter[] All =
    [
        // Flügel und Klavier: wie der Smart-Modus eines Klaviertechnikers.
        new("Neutral", KeysFamily.Grand, (layer, _) => ResetTechnique(layer)),
        new("Warm", KeysFamily.Grand, (layer, _) => Hammered(layer, brightness: 0.35, lid: 0.65, stringResonance: 0.5, damperResonance: 0.5, duplex: 0.2, cabinet: 0.5, hammer: 0.3)),
        new("Brilliant", KeysFamily.Grand, (layer, _) => Hammered(layer, brightness: 0.8, lid: 1.0, stringResonance: 0.4, damperResonance: 0.45, duplex: 0.55, cabinet: 0.25, hammer: 0.5)),
        new("Intimate", KeysFamily.Grand, (layer, _) =>
        {
            Hammered(layer, brightness: 0.45, lid: 0.45, stringResonance: 0.35, damperResonance: 0.35, duplex: 0.2, cabinet: 0.45, hammer: 0.65);
            layer.KeyOffNoise = 0.6;
            layer.PedalNoise = 0.6;
        }),
        new("ConcertHall", KeysFamily.Grand, (layer, sound) =>
        {
            Hammered(layer, brightness: 0.55, lid: 1.0, stringResonance: 0.5, damperResonance: 0.7, duplex: 0.45, cabinet: 0.35, hammer: 0.35);
            sound.RoomType = KeysRoomType.Hall;
            sound.RoomAmount = Math.Max(sound.RoomAmount, 0.35);
        }),
        new("Vintage", KeysFamily.Grand, (layer, _) =>
        {
            Hammered(layer, brightness: 0.42, lid: 0.75, stringResonance: 0.45, damperResonance: 0.5, duplex: 0.25, cabinet: 0.5, hammer: 0.55);
            layer.UnisonDetuneCents = 2.4;
            layer.KeyOffNoise = 0.55;
        }),

        new("Neutral", KeysFamily.Upright, (layer, _) => ResetTechnique(layer)),
        new("Warm", KeysFamily.Upright, (layer, _) => Hammered(layer, brightness: 0.35, lid: 0.4, stringResonance: 0.45, damperResonance: 0.5, duplex: 0.0, cabinet: 0.75, hammer: 0.35)),
        new("Bright", KeysFamily.Upright, (layer, _) => Hammered(layer, brightness: 0.75, lid: 0.8, stringResonance: 0.4, damperResonance: 0.4, duplex: 0.0, cabinet: 0.55, hammer: 0.55)),
        new("Felt", KeysFamily.Upright, (layer, _) =>
        {
            // Moderator (Filzstreifen zwischen Hammer und Saite): sehr weich, intim.
            Hammered(layer, brightness: 0.12, lid: 0.3, stringResonance: 0.5, damperResonance: 0.55, duplex: 0.0, cabinet: 0.6, hammer: 0.7);
            layer.KeyOffNoise = 0.7;
            layer.PedalNoise = 0.7;
            layer.DecayFactor = 0.8;
        }),
        new("HonkyTonk", KeysFamily.Upright, (layer, _) =>
        {
            Hammered(layer, brightness: 0.65, lid: 0.5, stringResonance: 0.4, damperResonance: 0.4, duplex: 0.0, cabinet: 0.8, hammer: 0.6);
            layer.UnisonDetuneCents = 9.0;
        }),

        // E-Pianos: Voicing des Instruments und Einstellung des Preamps.
        new("Neutral", KeysFamily.ElectricPiano, (layer, _) => ResetTechnique(layer)),
        new("Mellow", KeysFamily.ElectricPiano, (layer, _) => Electric(layer, bark: 0.15, bell: 0.2, voicing: 0.15, brightness: 0.35)),
        new("Classic", KeysFamily.ElectricPiano, (layer, _) => Electric(layer, bark: 0.45, bell: 0.4, voicing: 0.4, brightness: 0.55)),
        new("Barking", KeysFamily.ElectricPiano, (layer, _) => Electric(layer, bark: 0.9, bell: 0.55, voicing: 0.65, brightness: 0.8)),
        new("Glassy", KeysFamily.ElectricPiano, (layer, _) => Electric(layer, bark: 0.25, bell: 0.85, voicing: 0.3, brightness: 0.75)),
        new("Suitcase", KeysFamily.ElectricPiano, (layer, _) =>
        {
            Electric(layer, bark: 0.5, bell: 0.4, voicing: 0.45, brightness: 0.6);
            layer.VariPanMode = KeysVariPanMode.Pan;
            layer.VariPanDepth = 0.6;
            layer.VariPanRateHz = 4.5;
            layer.EqBassDecibels = 3.0;
        }),

        // Clavinet und Cembalo.
        new("Neutral", KeysFamily.PluckedKeys, (layer, _) => ResetTechnique(layer)),
        new("Funk", KeysFamily.PluckedKeys, (layer, _) =>
        {
            if (layer.Model == KeysModel.Clavinet)
            {
                Clavinet(layer, KeysClavPickup.BothOutOfPhase, brilliant: true, treble: true, medium: false, soft: false, wah: 0.0);
            }
            else
            {
                Harpsichord(layer, eightOne: true, eightTwo: true, four: false, lute: false);
            }
        }),
        new("Mellow", KeysFamily.PluckedKeys, (layer, _) =>
        {
            if (layer.Model == KeysModel.Clavinet)
            {
                Clavinet(layer, KeysClavPickup.Upper, brilliant: false, treble: false, medium: true, soft: true, wah: 0.0);
            }
            else
            {
                Harpsichord(layer, eightOne: true, eightTwo: false, four: false, lute: true);
            }
        }),
        new("Wah", KeysFamily.PluckedKeys, (layer, _) =>
        {
            if (layer.Model == KeysModel.Clavinet)
            {
                Clavinet(layer, KeysClavPickup.Both, brilliant: false, treble: true, medium: false, soft: false, wah: 0.75);
            }
            else
            {
                Harpsichord(layer, eightOne: true, eightTwo: true, four: true, lute: false);
            }
        }),
    ];

    /// <summary>Voreinstellungen einer Familie.</summary>
    public static IReadOnlyList<KeysCharacter> For(KeysFamily family) => [.. All.Where(character => character.Family == family)];

    private static void ResetTechnique(KeysLayerParameters layer)
    {
        KeysLayerParameters factory = KeysLayerParameters.ForModel(layer.Model);
        layer.Brightness = factory.Brightness;
        layer.DecayFactor = factory.DecayFactor;
        layer.Lid = factory.Lid;
        layer.Stiffness = factory.Stiffness;
        layer.UnisonDetuneCents = factory.UnisonDetuneCents;
        layer.HammerNoise = factory.HammerNoise;
        layer.KeyOffNoise = factory.KeyOffNoise;
        layer.PedalNoise = factory.PedalNoise;
        layer.StringResonance = factory.StringResonance;
        layer.DamperResonance = factory.DamperResonance;
        layer.Duplex = factory.Duplex;
        layer.Cabinet = factory.Cabinet;
        layer.Bark = factory.Bark;
        layer.Bell = factory.Bell;
        layer.Voicing = factory.Voicing;
        layer.Wah = factory.Wah;
        layer.EqBassDecibels = factory.EqBassDecibels;
        layer.EqMidDecibels = factory.EqMidDecibels;
        layer.EqMidHz = factory.EqMidHz;
        layer.EqTrebleDecibels = factory.EqTrebleDecibels;
        layer.ClavPickup = factory.ClavPickup;
        layer.ClavBrilliant = factory.ClavBrilliant;
        layer.ClavTreble = factory.ClavTreble;
        layer.ClavMedium = factory.ClavMedium;
        layer.ClavSoft = factory.ClavSoft;
        layer.ClavMute = factory.ClavMute;
        layer.Harpsichord8I = factory.Harpsichord8I;
        layer.Harpsichord8II = factory.Harpsichord8II;
        layer.Harpsichord4 = factory.Harpsichord4;
        layer.HarpsichordLute = factory.HarpsichordLute;
    }

    private static void Hammered(KeysLayerParameters layer, double brightness, double lid, double stringResonance, double damperResonance, double duplex, double cabinet, double hammer)
    {
        layer.Brightness = brightness;
        layer.Lid = lid;
        layer.StringResonance = stringResonance;
        layer.DamperResonance = damperResonance;
        layer.Duplex = layer.Family == KeysFamily.Upright ? 0.0 : duplex;
        layer.Cabinet = cabinet;
        layer.HammerNoise = hammer;
    }

    private static void Electric(KeysLayerParameters layer, double bark, double bell, double voicing, double brightness)
    {
        layer.Bark = bark;
        layer.Bell = bell;
        layer.Voicing = voicing;
        layer.Brightness = brightness;
    }

    private static void Clavinet(KeysLayerParameters layer, KeysClavPickup pickup, bool brilliant, bool treble, bool medium, bool soft, double wah)
    {
        layer.ClavPickup = pickup;
        layer.ClavBrilliant = brilliant;
        layer.ClavTreble = treble;
        layer.ClavMedium = medium;
        layer.ClavSoft = soft;
        layer.Wah = wah;
    }

    private static void Harpsichord(KeysLayerParameters layer, bool eightOne, bool eightTwo, bool four, bool lute)
    {
        layer.Harpsichord8I = eightOne;
        layer.Harpsichord8II = eightTwo;
        layer.Harpsichord4 = four;
        layer.HarpsichordLute = lute;
    }
}

/// <summary>Schaltfläche einer Charakter-Voreinstellung.</summary>
public sealed class KeysCharacterViewModel : ObservableObject
{
    private readonly KeysEditorViewModel _editor;
    private readonly KeysCharacter _character;

    internal KeysCharacterViewModel(KeysEditorViewModel editor, KeysCharacter character)
    {
        _editor = editor;
        _character = character;
        ApplyCommand = new RelayCommand(() => editor.ApplyCharacter(character));
    }

    /// <summary>Familie.</summary>
    public KeysFamily Family => _character.Family;

    /// <summary>Name („Warm“); beim Cembalo andere Namen als beim Clavinet.</summary>
    public string Name => _editor.Text(_editor.IsHarpsichord ? "Keys_CharacterHarpsichord_" + _character.Key : "Keys_Character_" + _character.Key);

    /// <summary>Anwenden.</summary>
    public IRelayCommand ApplyCommand { get; }
}

/// <summary>Stimmung und Lautstärke je Taste (wie die Einzeltasten-Einstellung eines Klaviertechnikers).</summary>
public sealed class KeysKeyTuningViewModel : ObservableObject
{
    private readonly KeysEditorViewModel _editor;
    private readonly double _volumeDefaultPosition = 12.0 / 18.0;
    private int _keyIndex = 39;

    internal KeysKeyTuningViewModel(KeysEditorViewModel editor)
    {
        _editor = editor;
        PreviousCommand = new RelayCommand(() => KeyIndex--, () => _keyIndex > 0);
        NextCommand = new RelayCommand(() => KeyIndex++, () => _keyIndex < KeysParameters.KeyCount - 1);
        ResetKeyCommand = new RelayCommand(
            () => _editor.Change("keytuning.reset", sound =>
            {
                sound.KeyTuningCents[_keyIndex] = 0.0;
                sound.KeyVolumeDecibels[_keyIndex] = 0.0;
            }),
            () => IsKeyChanged);
        ResetAllCommand = new RelayCommand(
            () => _editor.Change("keytuning.resetall", sound =>
            {
                sound.KeyTuningCents = new double[KeysParameters.KeyCount];
                sound.KeyVolumeDecibels = new double[KeysParameters.KeyCount];
            }),
            () => ChangedKeyCount > 0);
    }

    /// <summary>Gewählte Taste 0 (A0) … 87 (C8).</summary>
    public int KeyIndex
    {
        get => _keyIndex;
        set
        {
            if (SetProperty(ref _keyIndex, Math.Clamp(value, 0, KeysParameters.KeyCount - 1)))
            {
                Refresh();
            }
        }
    }

    /// <summary>Name der Taste („A4“).</summary>
    public string KeyName => _editor.NoteName(KeysParameters.FirstKey + _keyIndex);

    /// <summary>Stimmung als Reglerstellung (−50 … +50 Cent).</summary>
    public double CentsPosition
    {
        get => (Cents + 50.0) / 100.0;
        set
        {
            double cents = Math.Round((Math.Clamp(value, 0.0, 1.0) * 100.0) - 50.0, 1);
            if (Math.Abs(cents - Cents) > 1e-9)
            {
                _editor.Change("keytuning.cents", sound => sound.KeyTuningCents[_keyIndex] = cents);
            }
        }
    }

    /// <summary>Lautstärke als Reglerstellung (−12 … +6 dB).</summary>
    public double VolumePosition
    {
        get => (Volume + 12.0) / 18.0;
        set
        {
            double decibels = Math.Round((Math.Clamp(value, 0.0, 1.0) * 18.0) - 12.0, 1);
            if (Math.Abs(decibels - Volume) > 1e-9)
            {
                _editor.Change("keytuning.volume", sound => sound.KeyVolumeDecibels[_keyIndex] = decibels);
            }
        }
    }

    /// <summary>Neutralstellung der Lautstärke (0 dB).</summary>
    public double VolumeDefaultPosition => _volumeDefaultPosition;

    /// <summary>Stimmung der Taste in Cent.</summary>
    public double Cents => _editor.Sound.KeyTuningCents[_keyIndex];

    /// <summary>Lautstärke der Taste in dB.</summary>
    public double Volume => _editor.Sound.KeyVolumeDecibels[_keyIndex];

    /// <summary>„+3,0 ct“.</summary>
    public string CentsText => _editor.Cents(Cents);

    /// <summary>„−1,5 dB“.</summary>
    public string VolumeText => _editor.Decibels(Volume);

    /// <summary>Die Taste weicht ab.</summary>
    public bool IsKeyChanged => Cents != 0.0 || Volume != 0.0;

    /// <summary>Anzahl abweichender Tasten.</summary>
    public int ChangedKeyCount => Enumerable.Range(0, KeysParameters.KeyCount)
        .Count(index => _editor.Sound.KeyTuningCents[index] != 0.0 || _editor.Sound.KeyVolumeDecibels[index] != 0.0);

    /// <summary>„3 Tasten angepasst“.</summary>
    public string SummaryText => string.Format(_editor.Culture, _editor.Text("Keys_KeyTuningSummary"), ChangedKeyCount);

    /// <summary>Taste links.</summary>
    public IRelayCommand PreviousCommand { get; }

    /// <summary>Taste rechts.</summary>
    public IRelayCommand NextCommand { get; }

    /// <summary>Diese Taste zurücksetzen.</summary>
    public IRelayCommand ResetKeyCommand { get; }

    /// <summary>Alle Tasten zurücksetzen.</summary>
    public IRelayCommand ResetAllCommand { get; }

    /// <summary>Wählt eine Taste über ihre MIDI-Note (gespielt oder angeklickt).</summary>
    public void SelectNote(int noteNumber) => KeyIndex = noteNumber - KeysParameters.FirstKey;

    internal void Refresh()
    {
        PreviousCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();
        ResetKeyCommand.NotifyCanExecuteChanged();
        ResetAllCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(string.Empty);
    }
}

/// <summary>Eine Morph-Ecke der AF Keys.</summary>
public sealed class KeysMorphCornerViewModel : ObservableObject
{
    private readonly KeysEditorViewModel _editor;

    internal KeysMorphCornerViewModel(KeysEditorViewModel editor, int index)
    {
        _editor = editor;
        Index = index;
        StoreCommand = new RelayCommand(() => editor.StoreMorphCorner(index));
        ClearCommand = new RelayCommand(() => editor.ClearMorphCorner(index), () => IsSet);
    }

    /// <summary>0 links unten, 1 rechts unten, 2 links oben, 3 rechts oben.</summary>
    public int Index { get; }

    /// <summary>Lage („Links unten“).</summary>
    public string Title => _editor.Text("Mono_Corner" + Index.ToString(CultureInfo.InvariantCulture));

    /// <summary>Belegt.</summary>
    public bool IsSet => _editor.Sound.MorphCorners[Index] is not null;

    /// <summary>Klang der Ecke („Konzertflügel + Tine“) oder „leer“.</summary>
    public string Description => _editor.Sound.MorphCorners[Index] is { } corner ? _editor.Describe(corner) : _editor.Text("Mono_CornerEmpty");

    /// <summary>Aktuellen Klang übernehmen.</summary>
    public IRelayCommand StoreCommand { get; }

    /// <summary>Leeren.</summary>
    public IRelayCommand ClearCommand { get; }

    internal void Refresh()
    {
        ClearCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(string.Empty);
    }
}
