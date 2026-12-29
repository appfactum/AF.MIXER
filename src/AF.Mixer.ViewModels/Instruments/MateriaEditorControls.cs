using AF.Mixer.Dsp.Instruments.Materia;
using AF.Mixer.Dsp.Instruments.Wave;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Ein Platz der Modulationsmatrix von AF Materia: Quelle × Via → Ziel mit Menge (gezeigte Ebene).</summary>
public sealed class MateriaSlotViewModel : ObservableObject
{
    private readonly MateriaEditorViewModel _editor;

    internal MateriaSlotViewModel(MateriaEditorViewModel editor, int slotIndex)
    {
        _editor = editor;
        SlotIndex = slotIndex;
        string prefix = "slot" + slotIndex.ToString(CultureInfo.InvariantCulture) + ".";
        MateriaModulationSlot Slot(MateriaParameters sound) => sound.Matrix[slotIndex];
        Source = editor.Choice("Mono_Source", sound => (int)Slot(sound).Source, (sound, value) =>
            {
                Slot(sound).Source = (MateriaModSource)value;
                if (Slot(sound).Amount == 0.0 && Slot(sound).Source != MateriaModSource.None)
                {
                    Slot(sound).Amount = 0.5;
                }
            },
            MateriaEditorViewModel.EnumCount<MateriaModSource>(), editor.EnumNames<MateriaModSource>(), helpKey: "Help_Poly_Matrix", mergeKey: prefix + "source");
        Via = editor.Choice("Mono_Via", sound => (int)Slot(sound).Via, (sound, value) => Slot(sound).Via = (MateriaModSource)value,
            MateriaEditorViewModel.EnumCount<MateriaModSource>(), editor.EnumNames<MateriaModSource>(), helpKey: "Help_Poly_Matrix", mergeKey: prefix + "via");
        Destination = editor.Choice("Mono_Destination", sound => (int)Slot(sound).Destination, (sound, value) => Slot(sound).Destination = (MateriaModDestination)value,
            MateriaEditorViewModel.EnumCount<MateriaModDestination>(), editor.EnumNames<MateriaModDestination>(), helpKey: "Help_Poly_Matrix", mergeKey: prefix + "destination");
        Amount = editor.Knob("Mono_Amount", sound => Slot(sound).Amount, (sound, value) => Slot(sound).Amount = value,
            new MonoKnobScale(-1.0, 1.0, Step: 0.01), editor.SignedPercent, helpKey: "Help_Poly_Matrix", mergeKey: prefix + "amount");
        ClearCommand = new RelayCommand(() => editor.Change(prefix + "clear", layer => layer.Matrix[slotIndex] = new MateriaModulationSlot()), () => !IsEmpty);
    }

    /// <summary>Platz 0–23.</summary>
    public int SlotIndex { get; }

    /// <summary>„Platz 3“.</summary>
    public string Title => string.Format(_editor.Culture, _editor.Text("Mono_Slot"), SlotIndex + 1);

    /// <summary>Der Platz wirkt.</summary>
    public bool IsActive => _editor.Layer.Matrix[SlotIndex].IsActive;

    /// <summary>Weder Quelle noch Ziel (gedimmt, „frei“).</summary>
    public bool IsEmpty => _editor.Layer.Matrix[SlotIndex] is { Source: MateriaModSource.None, Destination: MateriaModDestination.None };

    /// <summary>Nummer („3“).</summary>
    public string Number => (SlotIndex + 1).ToString(_editor.Culture);

    /// <summary>„× Anschlag“ oder leer.</summary>
    public string ViaText => _editor.Layer.Matrix[SlotIndex].Via == MateriaModSource.None ? string.Empty : "× " + Via.ValueText;

    /// <summary>Eine Steuerung (Mod-Rad, Anschlag …) skaliert die Stärke.</summary>
    public bool HasVia => _editor.Layer.Matrix[SlotIndex].Via != MateriaModSource.None;

    /// <summary>Quelle ist eine Achse des Pads (violett umrandet).</summary>
    public bool IsPadSource => _editor.Layer.Matrix[SlotIndex].Source is MateriaModSource.PadX or MateriaModSource.PadY or MateriaModSource.PadZ;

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

/// <summary>Eine Ecke des Morph-Modus im Pad von AF Materia.</summary>
public sealed class MateriaMorphCornerViewModel : ObservableObject
{
    private readonly MateriaEditorViewModel _editor;

    internal MateriaMorphCornerViewModel(MateriaEditorViewModel editor, int cornerIndex)
    {
        _editor = editor;
        CornerIndex = cornerIndex;
        StoreCommand = new RelayCommand(() => editor.ChangeWhole("corner.store", sound =>
        {
            MateriaParameters corner = sound.Clone();
            corner.MorphCorners = new MateriaParameters?[4];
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

/// <summary>Die Schritte von AF Materia: Balken zeichnen, Länge, Notenwert, Gleiten; beim Spielen ist der laufende Schritt hervorgehoben.</summary>
public sealed class MateriaStepEditorViewModel : ObservableObject, IBarEditor
{
    private readonly MateriaEditorViewModel _editor;
    private int _highlightedIndex = -1;

    internal MateriaStepEditorViewModel(MateriaEditorViewModel editor) => _editor = editor;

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

/// <summary>Eine Form im Detailfeld eines Körpers.</summary>
public sealed class MateriaShapeChoiceViewModel : ObservableObject
{
    private readonly MateriaEditorViewModel _editor;
    private readonly int _bodyIndex;

    internal MateriaShapeChoiceViewModel(MateriaEditorViewModel editor, int bodyIndex, MateriaShape shape)
    {
        _editor = editor;
        _bodyIndex = bodyIndex;
        Shape = shape;
    }

    /// <summary>Form.</summary>
    public MateriaShape Shape { get; }

    /// <summary>Name der Form.</summary>
    public string Name => _editor.EnumName(Shape);

    /// <summary>Diese Form ist gewählt.</summary>
    public bool IsSelected
    {
        get => _editor.Sound.Bodies[_bodyIndex].Shape == Shape;
        set
        {
            if (value && !IsSelected)
            {
                _editor.ChangeWhole("body" + _bodyIndex.ToString(CultureInfo.InvariantCulture) + ".shape", sound => sound.Bodies[_bodyIndex].Shape = Shape);
            }
        }
    }

    internal void Refresh() => OnPropertyChanged(nameof(IsSelected));
}

/// <summary>Form und Material eines Körpers: Auswahl der acht Formen und der stufenlose Weg von Gummi bis Stahl.</summary>
public sealed class MateriaMaterialViewModel : ObservableObject
{
    private readonly MateriaEditorViewModel _editor;
    private readonly int _bodyIndex;

    internal MateriaMaterialViewModel(MateriaEditorViewModel editor, int bodyIndex)
    {
        _editor = editor;
        _bodyIndex = bodyIndex;
        Shapes = [.. Enum.GetValues<MateriaShape>().Select(shape => new MateriaShapeChoiceViewModel(editor, bodyIndex, shape))];
    }

    /// <summary>Die Formen.</summary>
    public IReadOnlyList<MateriaShapeChoiceViewModel> Shapes { get; }

    /// <summary>Name der Auswahlgruppe (je Körper eine eigene).</summary>
    public string GroupName => "MateriaShape" + _bodyIndex.ToString(CultureInfo.InvariantCulture);

    /// <summary>Material 0 … 1.</summary>
    public double Material
    {
        get => _editor.Sound.Bodies[_bodyIndex].Material;
        set
        {
            double clamped = Math.Clamp(double.IsFinite(value) ? value : 0.0, 0.0, 1.0);
            if (Math.Abs(clamped - Material) > 1e-4)
            {
                _editor.ChangeWhole("body" + _bodyIndex.ToString(CultureInfo.InvariantCulture) + ".material", sound => sound.Bodies[_bodyIndex].Material = clamped);
            }
        }
    }

    /// <summary>„Holz · 62 %“.</summary>
    public string MaterialText => _editor.MaterialName(Material) + " · " + _editor.Percent(Material);

    /// <summary>Körper klingt mit (bei A immer).</summary>
    public bool IsEnabled
    {
        get => _editor.Sound.Bodies[_bodyIndex].IsEnabled;
        set
        {
            if (value != IsEnabled)
            {
                _editor.ChangeWhole("body" + _bodyIndex.ToString(CultureInfo.InvariantCulture) + ".on", sound => sound.Bodies[_bodyIndex].IsEnabled = value);
            }
        }
    }

    /// <summary>Nur Körper B lässt sich ausschalten.</summary>
    public bool CanDisable => _bodyIndex > 0;

    internal void Refresh()
    {
        OnPropertyChanged(nameof(Material));
        OnPropertyChanged(nameof(MaterialText));
        OnPropertyChanged(nameof(IsEnabled));
        foreach (MateriaShapeChoiceViewModel shape in Shapes)
        {
            shape.Refresh();
        }
    }
}
