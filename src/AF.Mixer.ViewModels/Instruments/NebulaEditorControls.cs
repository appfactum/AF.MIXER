using AF.Mixer.Dsp.Instruments.Nebula;
using AF.Mixer.Dsp.Instruments.Wave;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Ein Platz der Modulationsmatrix von AF Nebula: Quelle × Via → Ziel mit Menge (gezeigte Ebene).</summary>
public sealed class NebulaSlotViewModel : ObservableObject
{
    private readonly NebulaEditorViewModel _editor;

    internal NebulaSlotViewModel(NebulaEditorViewModel editor, int slotIndex)
    {
        _editor = editor;
        SlotIndex = slotIndex;
        string prefix = "slot" + slotIndex.ToString(CultureInfo.InvariantCulture) + ".";
        NebulaModulationSlot Slot(NebulaParameters sound) => sound.Matrix[slotIndex];
        Source = editor.Choice("Mono_Source", sound => (int)Slot(sound).Source, (sound, value) =>
            {
                Slot(sound).Source = (NebulaModSource)value;
                if (Slot(sound).Amount == 0.0 && Slot(sound).Source != NebulaModSource.None)
                {
                    Slot(sound).Amount = 0.5;
                }
            },
            NebulaEditorViewModel.EnumCount<NebulaModSource>(), editor.EnumNames<NebulaModSource>(), helpKey: "Help_Poly_Matrix", mergeKey: prefix + "source");
        Via = editor.Choice("Mono_Via", sound => (int)Slot(sound).Via, (sound, value) => Slot(sound).Via = (NebulaModSource)value,
            NebulaEditorViewModel.EnumCount<NebulaModSource>(), editor.EnumNames<NebulaModSource>(), helpKey: "Help_Poly_Matrix", mergeKey: prefix + "via");
        Destination = editor.Choice("Mono_Destination", sound => (int)Slot(sound).Destination, (sound, value) => Slot(sound).Destination = (NebulaModDestination)value,
            NebulaEditorViewModel.EnumCount<NebulaModDestination>(), editor.EnumNames<NebulaModDestination>(), helpKey: "Help_Poly_Matrix", mergeKey: prefix + "destination");
        Amount = editor.Knob("Mono_Amount", sound => Slot(sound).Amount, (sound, value) => Slot(sound).Amount = value,
            new MonoKnobScale(-1.0, 1.0, Step: 0.01), editor.SignedPercent, helpKey: "Help_Poly_Matrix", mergeKey: prefix + "amount");
        ClearCommand = new RelayCommand(() => editor.Change(prefix + "clear", layer => layer.Matrix[slotIndex] = new NebulaModulationSlot()), () => !IsEmpty);
    }

    /// <summary>Platz 0–23.</summary>
    public int SlotIndex { get; }

    /// <summary>„Platz 3“.</summary>
    public string Title => string.Format(_editor.Culture, _editor.Text("Mono_Slot"), SlotIndex + 1);

    /// <summary>Der Platz wirkt.</summary>
    public bool IsActive => _editor.Layer.Matrix[SlotIndex].IsActive;

    /// <summary>Weder Quelle noch Ziel (gedimmt, „frei“).</summary>
    public bool IsEmpty => _editor.Layer.Matrix[SlotIndex] is { Source: NebulaModSource.None, Destination: NebulaModDestination.None };

    /// <summary>Nummer („3“).</summary>
    public string Number => (SlotIndex + 1).ToString(_editor.Culture);

    /// <summary>„× Anschlag“ oder leer.</summary>
    public string ViaText => _editor.Layer.Matrix[SlotIndex].Via == NebulaModSource.None ? string.Empty : "× " + Via.ValueText;

    /// <summary>Eine Steuerung (Mod-Rad, Anschlag …) skaliert die Stärke.</summary>
    public bool HasVia => _editor.Layer.Matrix[SlotIndex].Via != NebulaModSource.None;

    /// <summary>Quelle ist eine Achse des Pads (violett umrandet).</summary>
    public bool IsPadSource => _editor.Layer.Matrix[SlotIndex].Source is NebulaModSource.PadX or NebulaModSource.PadY or NebulaModSource.PadZ;

    /// <summary>Nach „+ Modulation“ oder einem Klick auf eine Verbindung hervorgehoben.</summary>
    public bool IsHighlighted => _editor.HighlightedSlot == SlotIndex;

    /// <summary>Leert den Platz (ein Rückgängig-Schritt).</summary>
    public IRelayCommand ClearCommand { get; }

    /// <summary>Quelle.</summary>
    public MonoChoiceViewModel Source { get; }

    /// <summary>Zweite Quelle (Menge mal Via).</summary>
    public MonoChoiceViewModel Via { get; }

    /// <summary>Ziel.</summary>
    public MonoChoiceViewModel Destination { get; }

    /// <summary>Menge.</summary>
    public MonoKnobViewModel Amount { get; }

    internal void Refresh()
    {
        Source.Refresh();
        Via.Refresh();
        Destination.Refresh();
        Amount.Refresh();
        OnPropertyChanged(string.Empty);
        ClearCommand.NotifyCanExecuteChanged();
    }
}

/// <summary>Eine Ecke des Morph-Modus im Pad von AF Nebula.</summary>
public sealed class NebulaMorphCornerViewModel : ObservableObject
{
    private readonly NebulaEditorViewModel _editor;

    internal NebulaMorphCornerViewModel(NebulaEditorViewModel editor, int cornerIndex)
    {
        _editor = editor;
        CornerIndex = cornerIndex;
        StoreCommand = new RelayCommand(() => editor.ChangeWhole("corner.store", sound =>
        {
            NebulaParameters corner = sound.Clone();
            corner.MorphCorners = new NebulaParameters?[4];
            corner.PadMode = Dsp.Instruments.MonoSynth.PadMode.Assign;
            sound.MorphCorners[cornerIndex] = corner;
        }));
        ClearCommand = new RelayCommand(() => editor.ChangeWhole("corner.clear", sound => sound.MorphCorners[cornerIndex] = null), () => IsSet);
    }

    /// <summary>0 = links unten, 1 = rechts unten, 2 = links oben, 3 = rechts oben.</summary>
    public int CornerIndex { get; }

    /// <summary>„Links unten“.</summary>
    public string Title => _editor.Text("Mono_Corner" + CornerIndex.ToString(CultureInfo.InvariantCulture));

    /// <summary>Die Ecke hat einen Klang.</summary>
    public bool IsSet => _editor.Sound.MorphCorners[CornerIndex] is not null;

    /// <summary>Name des Klangs in der Ecke oder „leer“.</summary>
    public string SoundText => _editor.Sound.MorphCorners[CornerIndex] is { } corner
        ? (string.IsNullOrWhiteSpace(corner.Name) ? _editor.Text("Mono_CornerSet") : corner.Name)
        : _editor.Text("Mono_CornerEmpty");

    /// <summary>Den Grundklang in diese Ecke legen.</summary>
    public IRelayCommand StoreCommand { get; }

    /// <summary>Ecke leeren.</summary>
    public IRelayCommand ClearCommand { get; }

    internal void Refresh()
    {
        OnPropertyChanged(string.Empty);
        ClearCommand.NotifyCanExecuteChanged();
    }
}

/// <summary>Die Schritte von AF Nebula: Balken zeichnen, Länge, Notenwert, Gleiten; beim Spielen ist der laufende Schritt hervorgehoben.</summary>
public sealed class NebulaStepEditorViewModel : ObservableObject, IBarEditor
{
    private readonly NebulaEditorViewModel _editor;
    private int _highlightedIndex = -1;

    internal NebulaStepEditorViewModel(NebulaEditorViewModel editor) => _editor = editor;

    /// <inheritdoc />
    public IReadOnlyList<double> Values => [.. _editor.Sound.Steps.Values.Take(_editor.Sound.Steps.Length)];

    /// <inheritdoc />
    public bool IsBipolar => true;

    /// <inheritdoc />
    public int HighlightedIndex => _highlightedIndex;

    /// <inheritdoc />
    public void SetValue(int index, double value)
    {
        if ((uint)index < (uint)_editor.Sound.Steps.Length)
        {
            double rounded = Math.Round(Math.Clamp(value, -1.0, 1.0), 2);
            _editor.ChangeWhole("steps.values", sound => sound.Steps.Values[index] = rounded);
        }
    }

    /// <inheritdoc />
    public void EndEdit()
    {
    }

    internal bool UpdateLive(int step)
    {
        if (step == _highlightedIndex)
        {
            return false;
        }

        _highlightedIndex = step;
        OnPropertyChanged(nameof(HighlightedIndex));
        return true;
    }

    internal void Refresh() => OnPropertyChanged(nameof(Values));
}

/// <summary>Knopf einer Wolke: Farbe und Name ihrer Aufnahme; ein freier Platz zeigt „+“ und schaltet die Wolke ein.</summary>
public sealed class NebulaCloudChipViewModel : ObservableObject
{
    private readonly NebulaEditorViewModel _editor;

    internal NebulaCloudChipViewModel(NebulaEditorViewModel editor, int index)
    {
        _editor = editor;
        Index = index;
        ColorText = NebulaEditorViewModel.ColorTextOf(index);
        SelectCommand = new RelayCommand(() =>
        {
            if (!IsEnabled)
            {
                editor.ChangeWhole("cloud.add" + index.ToString(CultureInfo.InvariantCulture), sound => sound.Clouds[index].IsEnabled = true);
            }

            editor.SelectedCloud = index;
        });
    }

    /// <summary>Platz 0 … 3.</summary>
    public int Index { get; }

    /// <summary>Kennfarbe („#5FD0C5“).</summary>
    public string ColorText { get; }

    /// <summary>Die Wolke klingt.</summary>
    public bool IsEnabled => _editor.Sound.Clouds[Index].IsEnabled;

    /// <summary>Gezeigte Wolke.</summary>
    public bool IsSelected => IsEnabled && _editor.SelectedCloud == Index;

    /// <summary>Name oder „+“.</summary>
    public string Name => IsEnabled ? _editor.CloudName(Index) : "+";

    /// <summary>Voller Name oder „Wolke hinzufügen“ (Tooltip).</summary>
    public string Hint => IsEnabled ? _editor.CloudName(Index) : _editor.Text("Nebula_AddCloud");

    /// <summary>Zeigt die Wolke; auf einem freien Platz schaltet der Knopf sie ein.</summary>
    public IRelayCommand SelectCommand { get; }

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Pegel einer Wolke im Kasten „Wolken“.</summary>
public sealed class NebulaCloudLevelViewModel : ObservableObject
{
    private readonly NebulaEditorViewModel _editor;
    private readonly int _index;

    internal NebulaCloudLevelViewModel(NebulaEditorViewModel editor, int index)
    {
        _editor = editor;
        _index = index;
        ColorText = NebulaEditorViewModel.ColorTextOf(index);
    }

    /// <summary>Kennfarbe.</summary>
    public string ColorText { get; }

    /// <summary>Name der Wolke oder „frei“.</summary>
    public string Name => IsEnabled ? _editor.CloudName(_index) : _editor.Text("Nebula_FreeCloud");

    /// <summary>Die Wolke klingt.</summary>
    public bool IsEnabled => _editor.Sound.Clouds[_index].IsEnabled;

    /// <summary>Pegel 0 … 1.</summary>
    public double Level
    {
        get => IsEnabled ? _editor.Sound.Clouds[_index].Level : 0.0;
        set
        {
            double rounded = Math.Round(Math.Clamp(value, 0.0, 1.0), 2);
            if (IsEnabled && rounded != _editor.Sound.Clouds[_index].Level)
            {
                _editor.ChangeWhole("cloud.level" + _index.ToString(CultureInfo.InvariantCulture), sound => sound.Clouds[_index].Level = rounded);
            }
        }
    }

    /// <summary>„80 %“ oder „aus“.</summary>
    public string LevelText => IsEnabled ? _editor.Percent(Level) : _editor.Text("Nebula_CloudOff");

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Eine Möglichkeit einer Umschaltreihe (Lauf, Bezug, Körner, Stimmung, Intervalle).</summary>
public sealed class NebulaOptionViewModel : ObservableObject
{
    private readonly Func<bool> _isSelected;
    private readonly Action _select;

    internal NebulaOptionViewModel(string name, string groupName, Func<bool> isSelected, Action select)
    {
        Name = name;
        GroupName = groupName;
        _isSelected = isSelected;
        _select = select;
    }

    /// <summary>Beschriftung.</summary>
    public string Name { get; }

    /// <summary>Name der Auswahlgruppe.</summary>
    public string GroupName { get; }

    /// <summary>Gewählt.</summary>
    public bool IsSelected
    {
        get => _isSelected();
        set
        {
            if (value && !_isSelected())
            {
                _select();
            }
        }
    }

    internal void Refresh() => OnPropertyChanged(nameof(IsSelected));
}
