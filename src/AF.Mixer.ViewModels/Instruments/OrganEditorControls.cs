using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Organ;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Farbe der Kappe eines Zugriegels.</summary>
public enum DrawbarCapColor
{
    /// <summary>Braun: Sub-Fußlagen 16′ und 5⅓′ (Tonrad) bzw. Pedal.</summary>
    Brown,

    /// <summary>Weiß: Oktaven (8′, 4′, 2′, 1′).</summary>
    White,

    /// <summary>Schwarz: Quinten und Terz (2⅔′, 1⅗′, 1⅓′).</summary>
    Black,

    /// <summary>Grau: Fußlagen der Vox.</summary>
    Grey,

    /// <summary>Schwarz mit weißer Schrift: Klangfarben der Vox (∿, ∧).</summary>
    VoxTone,
}

/// <summary>Ein Zugriegel 0 … 8 (Tonrad, Pedal oder Vox).</summary>
public sealed class OrganDrawbarViewModel : ObservableObject
{
    private readonly Func<double> _read;
    private readonly Func<double> _readEffective;
    private readonly Action<double> _write;
    private readonly Func<IReadOnlyList<MenuEntryViewModel>> _contextMenu;

    internal OrganDrawbarViewModel(string footage, DrawbarCapColor color, string helpKey, Func<double> read, Func<double> readEffective, Action<double> write,
        Func<IReadOnlyList<MenuEntryViewModel>>? contextMenu = null)
    {
        Footage = footage;
        Color = color;
        HelpKey = helpKey;
        _read = read;
        _readEffective = readEffective;
        _write = write;
        _contextMenu = contextMenu ?? (() => []);
    }

    /// <summary>Beschriftung („16′“, „∿“).</summary>
    public string Footage { get; }

    /// <summary>Farbe der Kappe.</summary>
    public DrawbarCapColor Color { get; }

    /// <summary>Super-Tipp.</summary>
    public string HelpKey { get; }

    /// <summary>Stellung 0 (eingeschoben) … 8 (ganz gezogen).</summary>
    public double Value
    {
        get => _read();
        set
        {
            double step = Math.Clamp(Math.Round(value), 0.0, 8.0);
            if (step != Math.Round(_read()))
            {
                _write(step);
            }
        }
    }

    /// <summary>Klingende Stellung (mit Pad und Morph) – die Anzeige zeigt sie als Schatten, wenn sie abweicht.</summary>
    public double EffectiveValue => _readEffective();

    /// <summary>Das Pad bewegt diesen Zugriegel gerade.</summary>
    public bool IsMovedByPad => Math.Abs(EffectiveValue - Value) > 0.05;

    /// <summary>Ziffer (0 … 8).</summary>
    public string ValueText => Math.Round(Value).ToString("0", CultureInfo.InvariantCulture);

    /// <summary>Rechtsklick: Automation und LFO (nur Zugriegel der Gerätekarte).</summary>
    public IReadOnlyList<MenuEntryViewModel> ContextMenu => _contextMenu();

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>
/// Eine Reihe Zugriegel (oberes oder unteres Manual, Pedal, Vox) mit Anzeige der Registrierung wie „88 8600 004“
/// und – bei den Manualen – Umschalter A/B. Ziehen über mehrere Riegel „zeichnet“ eine Registrierung.
/// </summary>
public sealed class OrganDrawbarSetViewModel : ObservableObject
{
    private readonly OrganEditorViewModel _editor;
    private readonly string _titleKey;
    private readonly Func<TonewheelOrganParameters, bool>? _isB;

    internal OrganDrawbarSetViewModel(OrganEditorViewModel editor, string titleKey, IReadOnlyList<OrganDrawbarViewModel> drawbars, Func<TonewheelOrganParameters, bool>? isB = null, Action? toggleB = null)
    {
        _editor = editor;
        _titleKey = titleKey;
        _isB = isB;
        Drawbars = drawbars;
        ToggleRegistrationCommand = new RelayCommand(() => toggleB?.Invoke(), () => toggleB is not null);
    }

    /// <summary>Überschrift.</summary>
    public string Title => _editor.Text(_titleKey);

    /// <summary>Super-Tipp.</summary>
    public string HelpKey => "Help_" + _titleKey;

    /// <summary>Feste Kennung für die freie Anordnung im Instrument-Fenster.</summary>
    public string LayoutKey => _titleKey;

    /// <summary>Die Zugriegel.</summary>
    public IReadOnlyList<OrganDrawbarViewModel> Drawbars { get; }

    /// <summary>Registrierung als Ziffern, gruppiert wie auf der Orgel (2-4-3 bei neun Riegeln).</summary>
    public string Readout
    {
        get
        {
            string digits = string.Concat(Drawbars.Select(drawbar => drawbar.ValueText));
            return digits.Length == 9 ? digits[..2] + " " + digits[2..6] + " " + digits[6..] : digits;
        }
    }

    /// <summary>Hat zwei Registrierungen A/B.</summary>
    public bool HasRegistrations => _isB is not null;

    /// <summary>Registrierung B spielt.</summary>
    public bool IsB => _isB?.Invoke(_editor.Sound) ?? false;

    /// <summary>„A“ bzw. „B“.</summary>
    public string RegistrationText => IsB ? "B" : "A";

    /// <summary>A/B umschalten.</summary>
    public IRelayCommand ToggleRegistrationCommand { get; }

    /// <summary>Setzt einen Riegel (beim Zeichnen über mehrere Riegel).</summary>
    public void SetDrawbar(int index, double value)
    {
        if ((uint)index < (uint)Drawbars.Count)
        {
            Drawbars[index].Value = value;
        }
    }

    internal void Refresh()
    {
        foreach (OrganDrawbarViewModel drawbar in Drawbars)
        {
            drawbar.Refresh();
        }

        OnPropertyChanged(string.Empty);
    }
}

/// <summary>
/// Leslie-Halbmondschalter: aus, Bremse, langsam, schnell (Schnellregler „rotary“ der Karte). Eine gezogene Pad-Achse
/// legt hier das Pad-Ziel „Leslie-Tempo“ an.
/// </summary>
public sealed class OrganLeslieSwitchViewModel : ObservableObject, IModulationDropTarget
{
    private const string RotaryIdentifier = "rotary";
    private readonly OrganEditorViewModel _editor;
    private readonly InstrumentCardViewModel _card;

    internal OrganLeslieSwitchViewModel(OrganEditorViewModel editor, InstrumentCardViewModel card)
    {
        _editor = editor;
        _card = card;
        OffCommand = new RelayCommand(() => Select(0));
        SlowCommand = new RelayCommand(() => Select(1));
        FastCommand = new RelayCommand(() => Select(2));
        BrakeCommand = new RelayCommand(() => Select(3));
        ToggleSpeedCommand = new RelayCommand(() => Select(IsFast ? 1 : 2));
    }

    /// <summary>Stellung 0 aus, 1 langsam, 2 schnell, 3 Bremse.</summary>
    public int Position => (int)Math.Round(_card.Macros.FirstOrDefault(macro => macro.Identifier == RotaryIdentifier)?.Value ?? 1.0);

    /// <summary>Leslie an.</summary>
    public bool IsOn => Position != 0;

    /// <summary>Schnell.</summary>
    public bool IsFast => Position == 2;

    /// <summary>Langsam.</summary>
    public bool IsSlow => Position == 1;

    /// <summary>Bremse.</summary>
    public bool IsBraked => Position == 3;

    /// <summary>Leslie aus (Schalter; aus → wieder langsam).</summary>
    public bool IsOff
    {
        get => Position == 0;
        set => Select(value ? 0 : 1);
    }

    /// <summary>Bremse an (Schalter; aus → wieder langsam).</summary>
    public bool IsBrakeOn
    {
        get => Position == 3;
        set => Select(value ? 3 : 1);
    }

    /// <summary>Anzeige („Langsam“).</summary>
    public string StateText => _editor.Text(Position switch
    {
        0 => "Organ_LeslieOff",
        2 => "Organ_LeslieFast",
        3 => "Organ_LeslieBrake",
        _ => "Organ_LeslieSlow",
    });

    /// <summary>Ziel-Drehzahl des Horns in U/min (für die Animation).</summary>
    public double HornTargetRpm => Position switch
    {
        0 or 3 => 0.0,
        2 => _editor.Sound.HornFastRpm,
        _ => _editor.Sound.HornSlowRpm,
    };

    /// <summary>Ziel-Drehzahl der Trommel in U/min.</summary>
    public double DrumTargetRpm => Position switch
    {
        0 or 3 => 0.0,
        2 => _editor.Sound.DrumFastRpm,
        _ => _editor.Sound.DrumSlowRpm,
    };

    /// <summary>Hochlaufzeiten (Horn, Trommel) in s.</summary>
    public (double Horn, double Drum) RampUpSeconds => (_editor.Sound.HornRampUpSeconds, _editor.Sound.DrumRampUpSeconds);

    /// <summary>Auslaufzeiten (Horn, Trommel) in s.</summary>
    public (double Horn, double Drum) RampDownSeconds => (_editor.Sound.HornRampDownSeconds, _editor.Sound.DrumRampDownSeconds);

    /// <summary>Hochlaufzeit des Horns (Bindung).</summary>
    public double HornRampUpSeconds => _editor.Sound.HornRampUpSeconds;

    /// <summary>Auslaufzeit des Horns (Bindung).</summary>
    public double HornRampDownSeconds => _editor.Sound.HornRampDownSeconds;

    /// <summary>Hochlaufzeit der Trommel (Bindung).</summary>
    public double DrumRampUpSeconds => _editor.Sound.DrumRampUpSeconds;

    /// <summary>Auslaufzeit der Trommel (Bindung).</summary>
    public double DrumRampDownSeconds => _editor.Sound.DrumRampDownSeconds;

    /// <summary>Aus.</summary>
    public IRelayCommand OffCommand { get; }

    /// <summary>Langsam.</summary>
    public IRelayCommand SlowCommand { get; }

    /// <summary>Schnell.</summary>
    public IRelayCommand FastCommand { get; }

    /// <summary>Bremse (nur Experte).</summary>
    public IRelayCommand BrakeCommand { get; }

    /// <summary>Langsam ↔ schnell (Klick auf den Halbmond).</summary>
    public IRelayCommand ToggleSpeedCommand { get; }

    /// <summary>Rechtsklick: Automation und LFO.</summary>
    public IReadOnlyList<MenuEntryViewModel> ContextMenu => _card.Macros.FirstOrDefault(macro => macro.Identifier == RotaryIdentifier)?.ContextMenu ?? [];

    /// <summary>Die Bremse zeigen (Experte).</summary>
    public bool ShowsBrake => _editor.IsExpert;

    /// <summary>Das Pad bewegt das Tempo (Punkt in Blau).</summary>
    public bool IsMovedByPad => _editor.PadLinksTo(OrganPadTarget.LeslieTempo).Count > 0;

    /// <inheritdoc />
    public bool CanAcceptModulation => true;

    /// <inheritdoc />
    public ModulationDropPreview? PreviewModulation(object source)
        => ModulationDrop.Preview(_editor, source, _editor.TargetName(OrganPadTarget.LeslieTempo), dragged => _editor.PlanPad(dragged, OrganPadTarget.LeslieTempo));

    /// <inheritdoc />
    public void AcceptModulation(object source)
    {
        if (source is IModulationDragSource dragged)
        {
            _editor.AssignPad(dragged, OrganPadTarget.LeslieTempo);
        }
    }

    /// <summary>Der gespeicherte Klang bremst (ohne Regler).</summary>
    internal static int PositionOf(TonewheelOrganParameters sound) => !sound.IsRotarySpeakerEnabled ? 0 : sound.RotarySpeed switch
    {
        RotarySpeed.Fast => 2,
        RotarySpeed.Stopped => 3,
        _ => 1,
    };

    internal void Refresh() => OnPropertyChanged(string.Empty);

    private void Select(int position)
    {
        if (position != Position)
        {
            _card.ChangeMacro(RotaryIdentifier, position);
            _editor.RefreshFromCard();
        }
    }
}

/// <summary>Eine Morph-Ecke: Registrierung übernehmen oder leeren.</summary>
public sealed class OrganMorphCornerViewModel : ObservableObject
{
    private readonly OrganEditorViewModel _editor;

    internal OrganMorphCornerViewModel(OrganEditorViewModel editor, int index)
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

    /// <summary>Registrierung der Ecke („88 8000 000“) oder „leer“.</summary>
    public string Description => _editor.Sound.MorphCorners[Index] is { } corner
        ? OrganEditorViewModel.Readout(corner.ActiveUpperDrawbars)
        : _editor.Text("Mono_CornerEmpty");

    /// <summary>Aktuelle Registrierung übernehmen.</summary>
    public IRelayCommand StoreCommand { get; }

    /// <summary>Leeren.</summary>
    public IRelayCommand ClearCommand { get; }

    internal void Refresh()
    {
        ClearCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(string.Empty);
    }
}

/// <summary>Die drei Ziele einer Pad-Achse (X, Y oder Z) – für die Anordnung nebeneinander.</summary>
/// <param name="AxisName">„X“, „Y“ oder „Z“.</param>
/// <param name="Assignments">Die drei Ziele der Achse.</param>
/// <param name="Source">Die Achse als Quelle zum Ziehen auf einen Regler (legt ein Pad-Ziel an); null ohne.</param>
public sealed record OrganPadAxisGroup(string AxisName, IReadOnlyList<MonoPadAssignmentViewModel> Assignments, ModulationSourceChipViewModel? Source = null)
{
    /// <summary>Es gibt einen Ziehgriff.</summary>
    public bool HasSource => Source is not null;
}
