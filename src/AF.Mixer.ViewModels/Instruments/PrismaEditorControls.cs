using AF.Mixer.Dsp.Instruments.Prisma;
using AF.Mixer.Dsp.Instruments.Wave;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Ein Platz der Modulationsmatrix von AF Prisma: Quelle × Via → Ziel mit Menge (gezeigte Ebene).</summary>
public sealed class PrismaSlotViewModel : ObservableObject
{
    private readonly PrismaEditorViewModel _editor;

    internal PrismaSlotViewModel(PrismaEditorViewModel editor, int slotIndex)
    {
        _editor = editor;
        SlotIndex = slotIndex;
        string prefix = "slot" + slotIndex.ToString(CultureInfo.InvariantCulture) + ".";
        PrismaModulationSlot Slot(PrismaParameters sound) => sound.Matrix[slotIndex];
        Source = editor.Choice("Mono_Source", sound => (int)Slot(sound).Source, (sound, value) =>
            {
                Slot(sound).Source = (PrismaModSource)value;
                if (Slot(sound).Amount == 0.0 && Slot(sound).Source != PrismaModSource.None)
                {
                    Slot(sound).Amount = 0.5;
                }
            },
            PrismaEditorViewModel.EnumCount<PrismaModSource>(), editor.EnumNames<PrismaModSource>(), helpKey: "Help_Poly_Matrix", mergeKey: prefix + "source");
        Via = editor.Choice("Mono_Via", sound => (int)Slot(sound).Via, (sound, value) => Slot(sound).Via = (PrismaModSource)value,
            PrismaEditorViewModel.EnumCount<PrismaModSource>(), editor.EnumNames<PrismaModSource>(), helpKey: "Help_Poly_Matrix", mergeKey: prefix + "via");
        Destination = editor.Choice("Mono_Destination", sound => (int)Slot(sound).Destination, (sound, value) => Slot(sound).Destination = (PrismaModDestination)value,
            PrismaEditorViewModel.EnumCount<PrismaModDestination>(), editor.EnumNames<PrismaModDestination>(), helpKey: "Help_Poly_Matrix", mergeKey: prefix + "destination");
        Amount = editor.Knob("Mono_Amount", sound => Slot(sound).Amount, (sound, value) => Slot(sound).Amount = value,
            new MonoKnobScale(-1.0, 1.0, Step: 0.01), editor.SignedPercent, helpKey: "Help_Poly_Matrix", mergeKey: prefix + "amount");
        ClearCommand = new RelayCommand(() => editor.Change(prefix + "clear", layer => layer.Matrix[slotIndex] = new PrismaModulationSlot()), () => !IsEmpty);
    }

    /// <summary>Platz 0–23.</summary>
    public int SlotIndex { get; }

    /// <summary>„Platz 3“.</summary>
    public string Title => string.Format(_editor.Culture, _editor.Text("Mono_Slot"), SlotIndex + 1);

    /// <summary>Der Platz wirkt.</summary>
    public bool IsActive => _editor.Layer.Matrix[SlotIndex].IsActive;

    /// <summary>Weder Quelle noch Ziel (gedimmt, „frei“).</summary>
    public bool IsEmpty => _editor.Layer.Matrix[SlotIndex] is { Source: PrismaModSource.None, Destination: PrismaModDestination.None };

    /// <summary>Nummer („3“).</summary>
    public string Number => (SlotIndex + 1).ToString(_editor.Culture);

    /// <summary>„× Anschlag“ oder leer.</summary>
    public string ViaText => _editor.Layer.Matrix[SlotIndex].Via == PrismaModSource.None ? string.Empty : "× " + Via.ValueText;

    /// <summary>Eine Steuerung (Mod-Rad, Anschlag …) skaliert die Stärke.</summary>
    public bool HasVia => _editor.Layer.Matrix[SlotIndex].Via != PrismaModSource.None;

    /// <summary>Quelle ist eine Achse des Pads (violett umrandet).</summary>
    public bool IsPadSource => _editor.Layer.Matrix[SlotIndex].Source is PrismaModSource.PadX or PrismaModSource.PadY or PrismaModSource.PadZ;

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

/// <summary>Eine Ecke des Morph-Modus im Pad von AF Prisma.</summary>
public sealed class PrismaMorphCornerViewModel : ObservableObject
{
    private readonly PrismaEditorViewModel _editor;

    internal PrismaMorphCornerViewModel(PrismaEditorViewModel editor, int cornerIndex)
    {
        _editor = editor;
        CornerIndex = cornerIndex;
        StoreCommand = new RelayCommand(() => editor.ChangeWhole("corner.store", sound =>
        {
            PrismaParameters corner = sound.Clone();
            corner.MorphCorners = new PrismaParameters?[4];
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

/// <summary>Die Schritte von AF Prisma: Balken zeichnen, Länge, Notenwert, Gleiten; beim Spielen ist der laufende Schritt hervorgehoben.</summary>
public sealed class PrismaStepEditorViewModel : ObservableObject, IBarEditor
{
    private readonly PrismaEditorViewModel _editor;
    private int _highlightedIndex = -1;

    internal PrismaStepEditorViewModel(PrismaEditorViewModel editor) => _editor = editor;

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

/// <summary>Knopf einer Quelle: Buchstabe in ihrer Farbe und Name.</summary>
public sealed class PrismaSourceChipViewModel : ObservableObject
{
    private readonly PrismaEditorViewModel _editor;
    private readonly int _index;

    internal PrismaSourceChipViewModel(PrismaEditorViewModel editor, int index)
    {
        _editor = editor;
        _index = index;
        ColorText = PrismaEditorViewModel.ColorTextOf(index);
        SelectCommand = new RelayCommand(() => editor.SelectedSource = index);
    }

    /// <summary>„A“ oder „B“.</summary>
    public string Letter => _index == 0 ? "A" : "B";

    /// <summary>Kennfarbe („#F6D696“).</summary>
    public string ColorText { get; }

    /// <summary>Gezeigte Quelle.</summary>
    public bool IsSelected => _editor.SelectedSource == _index;

    /// <summary>Name des Spektrums.</summary>
    public string Name => _editor.SourceName(_index);

    /// <summary>„Quelle A: Frauenstimme“ (Tooltip).</summary>
    public string Hint => string.Format(_editor.Culture, _editor.Text("Prisma_SourceHint"), Letter, Name);

    /// <summary>Zeigt die Quelle.</summary>
    public IRelayCommand SelectCommand { get; }

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Bestandteile, die sich getrennt verwandeln.</summary>
public enum PrismaMorphShare
{
    /// <summary>Tonhöhen.</summary>
    Pitch,

    /// <summary>Farbe.</summary>
    Color,

    /// <summary>Bewegung.</summary>
    Motion,

    /// <summary>Geräusch.</summary>
    Noise,
}

/// <summary>Ein Balken im Kasten „Verwandlung“: Anteil von B an einem Bestandteil.</summary>
public sealed class PrismaShareViewModel : ObservableObject
{
    private readonly PrismaEditorViewModel _editor;
    private readonly PrismaMorphShare _share;

    internal PrismaShareViewModel(PrismaEditorViewModel editor, PrismaMorphShare share)
    {
        _editor = editor;
        _share = share;
    }

    /// <summary>„Tonhöhen“.</summary>
    public string Name => _editor.Text("Prisma_Morph" + _share.ToString());

    /// <summary>Hilfe.</summary>
    public string HelpKey => "Help_Prisma_Morph" + _share.ToString();

    /// <summary>Anteil von B 0 … 1. Ziehen trennt die Bestandteile.</summary>
    public double Value
    {
        get => PrismaEditorViewModel.ReadShare(_editor.Sound, _share);
        set
        {
            double rounded = Math.Round(Math.Clamp(value, 0.0, 1.0), 2);
            if (Math.Abs(rounded - Value) >= 0.005)
            {
                _editor.ChangeWhole("share" + _share.ToString(), sound => PrismaEditorViewModel.WriteShare(sound, _share, rounded));
            }
        }
    }

    /// <summary>„45 %“.</summary>
    public string ValueText => _editor.Percent(Value);

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Die gezeichneten Teiltöne der gewählten Quelle.</summary>
public sealed class PrismaDrawnEditorViewModel : ObservableObject, IBarEditor
{
    private readonly PrismaEditorViewModel _editor;

    internal PrismaDrawnEditorViewModel(PrismaEditorViewModel editor) => _editor = editor;

    /// <inheritdoc />
    public IReadOnlyList<double> Values => _editor.Sound.Sources[_editor.SelectedSource].Drawn;

    /// <inheritdoc />
    public bool IsBipolar => false;

    /// <inheritdoc />
    public int HighlightedIndex => -1;

    /// <inheritdoc />
    public void SetValue(int index, double value)
    {
        int source = _editor.SelectedSource;
        if ((uint)index < PrismaSourceSettings.DrawnPartials)
        {
            double rounded = Math.Round(Math.Clamp(value, 0.0, 1.0), 2);
            _editor.ChangeWhole("source.drawn", sound => sound.Sources[source].Drawn[index] = rounded);
        }
    }

    /// <inheritdoc />
    public void EndEdit()
    {
    }

    internal void Refresh() => OnPropertyChanged(nameof(Values));
}

/// <summary>Eine Möglichkeit einer Umschaltreihe (Verlauf, Morph, Magnet, Relief, Fächer).</summary>
public sealed class PrismaOptionViewModel : ObservableObject
{
    private readonly Func<bool> _isSelected;
    private readonly Action _select;

    internal PrismaOptionViewModel(string name, string groupName, Func<bool> isSelected, Action select)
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
