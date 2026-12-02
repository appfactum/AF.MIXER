using AF.Mixer.Dsp.Instruments.Organ;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Großes Bild des oberen Manuals je Modell (wie bei Nord bedienen dieselben Felder alle Modelle): Tonrad neun
/// Zugriegel mit Registrierung A/B, Vox sechs Zugriegel mit Klangfarbe ∿/∧, Farfisa acht Register; Vox und Farfisa
/// mit ihrem Vibrato. Daneben die Zugriegel-Gruppen als Ziele des Pads.
/// </summary>
public sealed class OrganUpperVoiceViewModel : ObservableObject, IModulationDropTargetSet
{
    private readonly OrganEditorViewModel _editor;
    private readonly IReadOnlyList<OrganDrawbarGroupViewModel> _tonewheelGroups;
    private readonly IReadOnlyList<OrganDrawbarGroupViewModel> _voxGroups;

    internal OrganUpperVoiceViewModel(OrganEditorViewModel editor, IReadOnlyList<OrganDrawbarGroupViewModel> tonewheelGroups, IReadOnlyList<OrganDrawbarGroupViewModel> voxGroups)
    {
        _editor = editor;
        _tonewheelGroups = tonewheelGroups;
        _voxGroups = voxGroups;
    }

    /// <summary>Tonrad-Orgel.</summary>
    public bool IsTonewheel => _editor.IsTonewheel;

    /// <summary>Vox.</summary>
    public bool IsVox => _editor.IsVox;

    /// <summary>Farfisa.</summary>
    public bool IsFarfisa => _editor.IsFarfisa;

    /// <summary>Zugriegel des Tonrads (Regler der Gerätekarte).</summary>
    public OrganDrawbarSetViewModel Tonewheel => _editor.UpperManual;

    /// <summary>Zugriegel der Vox.</summary>
    public OrganDrawbarSetViewModel Vox => _editor.VoxManual;

    /// <summary>Register der Farfisa.</summary>
    public IReadOnlyList<MonoToggleViewModel> FarfisaTabs => _editor.FarfisaTabs;

    /// <summary>Regler der Combo-Orgel (Farfisa: Helligkeit, Booster, Vibrato, schnell; Vox: Vibrato, schnell).</summary>
    public IReadOnlyList<MonoControlViewModel> ComboControls => _editor.ComboControls;

    /// <summary>Zugriegel-Gruppen als Ziele des Pads (Farfisa: keine).</summary>
    public IReadOnlyList<OrganDrawbarGroupViewModel> Groups => IsFarfisa ? [] : IsVox ? _voxGroups : _tonewheelGroups;

    /// <summary>Es gibt Zugriegel-Gruppen.</summary>
    public bool HasGroups => !IsFarfisa;

    /// <inheritdoc />
    IEnumerable<IModulationDropTarget> IModulationDropTargetSet.DropTargets => [.. Groups, .. ModulationDrop.TargetsIn(ComboControls)];

    /// <summary>Registrierung als Ziffern („88 8000 000“) bzw. Zahl der Register.</summary>
    public string Readout => IsFarfisa
        ? string.Format(CultureInfo.CurrentCulture, _editor.Text("Organ_TileRegisters"), _editor.Sound.FarfisaVoices.Count(voice => voice))
        : IsVox ? Vox.Readout : Tonewheel.Readout;

    internal void Refresh()
    {
        foreach (OrganDrawbarGroupViewModel group in _tonewheelGroups.Concat(_voxGroups))
        {
            group.Refresh();
        }

        OnPropertyChanged(string.Empty);
    }
}

/// <summary>Großes Bild des unteren Manuals bzw. des Pedals: Zugriegel und (beim Manual) die Gruppen als Ziele des Pads.</summary>
public sealed class OrganManualDisplayViewModel : ObservableObject, IModulationDropTargetSet
{
    private readonly Func<bool> _isLocked;

    internal OrganManualDisplayViewModel(OrganDrawbarSetViewModel set, IReadOnlyList<OrganDrawbarGroupViewModel> groups, Func<bool> isLocked)
    {
        Set = set;
        Groups = groups;
        _isLocked = isLocked;
    }

    /// <summary>Die Zugriegel.</summary>
    public OrganDrawbarSetViewModel Set { get; }

    /// <summary>Zugriegel-Gruppen als Ziele des Pads (Pedal: keine).</summary>
    public IReadOnlyList<OrganDrawbarGroupViewModel> Groups { get; }

    /// <summary>Es gibt Zugriegel-Gruppen.</summary>
    public bool HasGroups => Groups.Count > 0;

    /// <inheritdoc />
    IEnumerable<IModulationDropTarget> IModulationDropTargetSet.DropTargets => IsLocked ? [] : Groups;

    /// <summary>Gesperrt (Modell ohne dieses Manual): Zugriegel gedimmt, nicht bedienbar.</summary>
    public bool IsLocked => _isLocked();

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>
/// Eine Gruppe Zugriegel als Ziel des Pads (Fundament 16′ · 8′, Quinten, Oktaven, Glanz; bei der Vox auch die
/// Klangfarbe): eine gezogene Pad-Achse legt hier ein Pad-Ziel an.
/// </summary>
public sealed class OrganDrawbarGroupViewModel : ObservableObject, IModulationDropTarget
{
    private readonly OrganEditorViewModel _editor;
    private readonly string _nameKey;

    internal OrganDrawbarGroupViewModel(OrganEditorViewModel editor, string nameKey, string feet, OrganPadTarget target)
    {
        _editor = editor;
        _nameKey = nameKey;
        Feet = feet;
        Target = target;
    }

    /// <summary>Name („Glanz“).</summary>
    public string Name => _editor.Text(_nameKey);

    /// <summary>Fußlagen der Gruppe („1⅗′ · 1⅓′ · 1′“).</summary>
    public string Feet { get; }

    /// <summary>Ziel des Pads.</summary>
    public OrganPadTarget Target { get; }

    /// <summary>Super-Tipp.</summary>
    public string HelpKey => "Help_" + _nameKey;

    /// <summary>Das Pad bewegt diese Gruppe.</summary>
    public bool IsMoved => _editor.PadLinksTo(Target).Count > 0;

    /// <summary>Achsen und Stärke („Z +60 %“), leer, wenn nichts die Gruppe bewegt.</summary>
    public string AmountText => _editor.PadAmountsTo(Target);

    /// <inheritdoc />
    public bool CanAcceptModulation => true;

    /// <inheritdoc />
    public ModulationDropPreview? PreviewModulation(object source)
        => ModulationDrop.Preview(_editor, source, _editor.TargetName(Target), dragged => _editor.PlanPad(dragged, Target));

    /// <inheritdoc />
    public void AcceptModulation(object source)
    {
        if (source is IModulationDragSource dragged)
        {
            _editor.AssignPad(dragged, Target);
        }
    }

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Großes Bild des Vibrato-Moduls: der Drehschalter V1 … C3.</summary>
/// <param name="Switch">Drehschalter (gesperrt bei Vox und Farfisa).</param>
public sealed record OrganVibratoDisplayViewModel(MonoChoiceViewModel Switch);

/// <summary>Reiter „Tastatur“: Verteilung der Tasten auf Manuale und Pedal, Split-Punkte, MIDI-Kanäle; nur Tonrad.</summary>
public sealed class OrganKeyboardTabViewModel : ObservableObject
{
    private const double KeyboardWidth = 420.0;
    private const int LowestNote = 36;
    private const int HighestNote = 96;
    private readonly OrganEditorViewModel _editor;

    internal OrganKeyboardTabViewModel(OrganEditorViewModel editor, MonoSectionViewModel section)
    {
        _editor = editor;
        Section = section;
    }

    /// <summary>Modus, Split, Pedal-Split, MIDI-Kanäle.</summary>
    public MonoSectionViewModel Section { get; }

    /// <summary>Gesperrt (Vox und Farfisa haben nur ein Manual).</summary>
    public bool IsLocked => Section.IsLocked;

    /// <summary>Bereiche der Tastatur von links nach rechts (C2 … C7).</summary>
    public IReadOnlyList<KeyboardZone> Zones
    {
        get
        {
            TonewheelOrganParameters sound = _editor.Sound;
            int split = Math.Clamp(sound.SplitNote, LowestNote, HighestNote);
            int pedalSplit = Math.Clamp(Math.Min(sound.PedalSplitNote, split), LowestNote, HighestNote);
            List<(string Key, int From, int To, string Color)> zones = sound.KeyboardMode switch
            {
                OrganKeyboardMode.Split => [("Organ_LowerManual", LowestNote, split - 1, "Brush.Track.Teal"), ("Organ_UpperManual", split, HighestNote, "Brush.Accent")],
                OrganKeyboardMode.SplitWithPedal =>
                [
                    ("Organ_Pedal", LowestNote, pedalSplit - 1, "Brush.Track.Grey"),
                    ("Organ_LowerManual", pedalSplit, split - 1, "Brush.Track.Teal"),
                    ("Organ_UpperManual", split, HighestNote, "Brush.Accent"),
                ],
                _ => [("Organ_UpperManual", LowestNote, HighestNote, "Brush.Accent")],
            };
            return [.. zones.Where(zone => zone.To >= zone.From).Select(zone => new KeyboardZone(_editor.Text(zone.Key),
                _editor.NoteText(zone.From) + " – " + _editor.NoteText(zone.To),
                Math.Round(KeyboardWidth * (zone.To - zone.From + 1) / (HighestNote - LowestNote + 1), 1), zone.Color))];
        }
    }

    internal void Refresh() => OnPropertyChanged(string.Empty);
}
