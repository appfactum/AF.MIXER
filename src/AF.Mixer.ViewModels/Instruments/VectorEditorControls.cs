using AF.Mixer.Dsp.Instruments.Vectors;
using AF.Mixer.Dsp.Instruments.Wave;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Ein Platz der Modulationsmatrix von AF Vector: Quelle × Via → Ziel mit Menge (gezeigte Ebene).</summary>
public sealed class VectorSlotViewModel : ObservableObject
{
    private readonly VectorEditorViewModel _editor;

    internal VectorSlotViewModel(VectorEditorViewModel editor, int slotIndex)
    {
        _editor = editor;
        SlotIndex = slotIndex;
        string prefix = "slot" + slotIndex.ToString(CultureInfo.InvariantCulture) + ".";
        VectorModulationSlot Slot(VectorParameters sound) => sound.Matrix[slotIndex];
        Source = editor.Choice("Mono_Source", sound => (int)Slot(sound).Source, (sound, value) =>
            {
                Slot(sound).Source = (VectorModSource)value;
                if (Slot(sound).Amount == 0.0 && Slot(sound).Source != VectorModSource.None)
                {
                    Slot(sound).Amount = 0.5;
                }
            },
            VectorEditorViewModel.EnumCount<VectorModSource>(), editor.EnumNames<VectorModSource>(), helpKey: "Help_Poly_Matrix", mergeKey: prefix + "source");
        Via = editor.Choice("Mono_Via", sound => (int)Slot(sound).Via, (sound, value) => Slot(sound).Via = (VectorModSource)value,
            VectorEditorViewModel.EnumCount<VectorModSource>(), editor.EnumNames<VectorModSource>(), helpKey: "Help_Poly_Matrix", mergeKey: prefix + "via");
        Destination = editor.Choice("Mono_Destination", sound => (int)Slot(sound).Destination, (sound, value) => Slot(sound).Destination = (VectorModDestination)value,
            VectorEditorViewModel.EnumCount<VectorModDestination>(), editor.EnumNames<VectorModDestination>(), helpKey: "Help_Poly_Matrix", mergeKey: prefix + "destination");
        Amount = editor.Knob("Mono_Amount", sound => Slot(sound).Amount, (sound, value) => Slot(sound).Amount = value,
            new MonoKnobScale(-1.0, 1.0, Step: 0.01), editor.SignedPercent, helpKey: "Help_Poly_Matrix", mergeKey: prefix + "amount");
        ClearCommand = new RelayCommand(() => editor.Change(prefix + "clear", layer => layer.Matrix[slotIndex] = new VectorModulationSlot()), () => !IsEmpty);
    }

    /// <summary>Platz 0–23.</summary>
    public int SlotIndex { get; }

    /// <summary>„Platz 3“.</summary>
    public string Title => string.Format(_editor.Culture, _editor.Text("Mono_Slot"), SlotIndex + 1);

    /// <summary>Der Platz wirkt.</summary>
    public bool IsActive => _editor.Layer.Matrix[SlotIndex].IsActive;

    /// <summary>Weder Quelle noch Ziel (gedimmt, „frei“).</summary>
    public bool IsEmpty => _editor.Layer.Matrix[SlotIndex] is { Source: VectorModSource.None, Destination: VectorModDestination.None };

    /// <summary>Nummer („3“).</summary>
    public string Number => (SlotIndex + 1).ToString(_editor.Culture);

    /// <summary>„× Anschlag“ oder leer.</summary>
    public string ViaText => _editor.Layer.Matrix[SlotIndex].Via == VectorModSource.None ? string.Empty : "× " + Via.ValueText;

    /// <summary>Eine Steuerung (Mod-Rad, Anschlag …) skaliert die Stärke.</summary>
    public bool HasVia => _editor.Layer.Matrix[SlotIndex].Via != VectorModSource.None;

    /// <summary>Quelle ist eine Achse des Pads (violett umrandet).</summary>
    public bool IsPadSource => _editor.Layer.Matrix[SlotIndex].Source is VectorModSource.PadX or VectorModSource.PadY or VectorModSource.PadZ;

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

/// <summary>Eine Ecke des Morph-Modus im Pad von AF Vector.</summary>
public sealed class VectorMorphCornerViewModel : ObservableObject
{
    private readonly VectorEditorViewModel _editor;

    internal VectorMorphCornerViewModel(VectorEditorViewModel editor, int cornerIndex)
    {
        _editor = editor;
        CornerIndex = cornerIndex;
        StoreCommand = new RelayCommand(() => editor.ChangeWhole("corner.store", sound =>
        {
            VectorParameters corner = sound.Clone();
            corner.MorphCorners = new VectorParameters?[4];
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

/// <summary>Die Schritte von AF Vector: Balken zeichnen, Länge, Notenwert, Gleiten; beim Spielen ist der laufende Schritt hervorgehoben.</summary>
public sealed class VectorStepEditorViewModel : ObservableObject, IBarEditor
{
    private readonly VectorEditorViewModel _editor;
    private int _highlightedIndex = -1;

    internal VectorStepEditorViewModel(VectorEditorViewModel editor) => _editor = editor;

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

/// <summary>Wellenfolge der gewählten Quelle: Balken zeichnen; beim Spielen ist der laufende Schritt hervorgehoben.</summary>
public sealed class VectorSequenceEditorViewModel : ObservableObject, IBarEditor
{
    private readonly VectorEditorViewModel _editor;

    internal VectorSequenceEditorViewModel(VectorEditorViewModel editor) => _editor = editor;

    /// <inheritdoc />
    public IReadOnlyList<double> Values => [.. Sequence.Values.Take(Sequence.Length)];

    /// <inheritdoc />
    public bool IsBipolar => false;

    /// <inheritdoc />
    public int HighlightedIndex { get; private set; } = -1;

    private VectorSequenceSettings Sequence => _editor.Sound.Sources[_editor.SelectedSource].Sequence;

    /// <inheritdoc />
    public void SetValue(int index, double value)
    {
        if ((uint)index < (uint)Sequence.Length)
        {
            double rounded = Math.Round(Math.Clamp(value, 0.0, 1.0), 2);
            _editor.ChangeWhole("sequence.values", sound => sound.Sources[_editor.SelectedSource].Sequence.Values[index] = rounded);
        }
    }

    /// <inheritdoc />
    public void EndEdit()
    {
    }

    internal void UpdateLive(int step)
    {
        int shown = Sequence.Mode == VectorSequenceMode.Off ? -1 : step;
        if (shown != HighlightedIndex)
        {
            HighlightedIndex = shown;
            OnPropertyChanged(nameof(HighlightedIndex));
        }
    }

    internal void Refresh() => OnPropertyChanged(nameof(Values));
}

/// <summary>Knopf einer Quelle im Detailfeld: Farbe und Name; ein freier Platz zeigt „+“ und legt eine neue Quelle an.</summary>
public sealed class VectorSourceChipViewModel : ObservableObject
{
    private readonly VectorEditorViewModel _editor;

    internal VectorSourceChipViewModel(VectorEditorViewModel editor, int index)
    {
        _editor = editor;
        Index = index;
        ColorText = VectorEditorViewModel.ColorTextOf(index);
        SelectCommand = new RelayCommand(() =>
        {
            if (IsEnabled)
            {
                editor.SelectedSource = index;
            }
            else
            {
                editor.AddSource(index);
            }
        });
    }

    /// <summary>Platz 0 … 7.</summary>
    public int Index { get; }

    /// <summary>Kennfarbe („#F0A53A“).</summary>
    public string ColorText { get; }

    /// <summary>Die Quelle liegt auf der Karte.</summary>
    public bool IsEnabled => _editor.Sound.Sources[Index].IsEnabled;

    /// <summary>Gezeigte Quelle.</summary>
    public bool IsSelected => IsEnabled && _editor.SelectedSource == Index;

    /// <summary>Name oder „+“.</summary>
    public string Name => IsEnabled ? _editor.SourceName(Index) : "+";

    /// <summary>Voller Name oder „Quelle hinzufügen“ (Tooltip).</summary>
    public string Hint => IsEnabled ? _editor.SourceName(Index) : _editor.Text("Vector_AddSource");

    /// <summary>Zeigt die Quelle; auf einem freien Platz legt der Knopf eine neue an.</summary>
    public IRelayCommand SelectCommand { get; }

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Anteil einer Quelle an der zuletzt gespielten Note (Kasten „Mischung“).</summary>
public sealed class VectorMixShareViewModel : ObservableObject
{
    private readonly VectorEditorViewModel _editor;
    private readonly int _index;

    internal VectorMixShareViewModel(VectorEditorViewModel editor, int index)
    {
        _editor = editor;
        _index = index;
        ColorText = VectorEditorViewModel.ColorTextOf(index);
    }

    /// <summary>Kennfarbe.</summary>
    public string ColorText { get; }

    /// <summary>Name der Quelle; leer, wenn der Platz frei ist.</summary>
    public string Name => IsEnabled ? _editor.SourceName(_index) : string.Empty;

    /// <summary>Die Quelle liegt auf der Karte (sonst bleibt die Zeile leer stehen).</summary>
    public bool IsEnabled => _editor.Sound.Sources[_index].IsEnabled;

    /// <summary>Anteil 0 … 1.</summary>
    public double Share { get; private set; }

    /// <summary>„42 %“.</summary>
    public string ShareText => IsEnabled ? _editor.Percent(Share) : string.Empty;

    internal void Update(double target)
    {
        double next = Math.Abs(target - Share) < 0.004 ? target : Share + ((target - Share) * 0.5);
        if (next != Share)
        {
            Share = next;
            OnPropertyChanged(nameof(Share));
            OnPropertyChanged(nameof(ShareText));
        }
    }

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Eine Möglichkeit einer Umschaltreihe (Form des Wegs, Bezug, Umlauf, Wellenfolge).</summary>
public sealed class VectorOptionViewModel : ObservableObject
{
    private readonly Func<bool> _isSelected;
    private readonly Action _select;

    internal VectorOptionViewModel(string name, string groupName, Func<bool> isSelected, Action select)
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
