using AF.Mixer.Dsp.Instruments.Poly;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Ein Modell oben im Editor von AF Poly (P-5, JP-8, OB-X, JU-60).</summary>
public sealed class PolyModelChipViewModel : ObservableObject
{
    private readonly PolyEditorViewModel _editor;

    internal PolyModelChipViewModel(PolyEditorViewModel editor, PolyModel model)
    {
        _editor = editor;
        Model = model;
        SelectCommand = new RelayCommand(() => editor.Change("model", layer => PolyModels.Apply(layer, model)));
    }

    /// <summary>Modell.</summary>
    public PolyModel Model { get; }

    /// <summary>Kurzname („P-5“).</summary>
    public string Name => PolyModels.ShortName(Model);

    /// <summary>Vorbild und Schule (Tooltip).</summary>
    public string ToolTip => PolyModels.Inspiration(Model).ForCulture(_editor.Culture);

    /// <summary>Die gezeigte Ebene geht von diesem Modell aus; setzen wählt das Modell.</summary>
    public bool IsSelected
    {
        get => _editor.Layer.Model == Model;
        set
        {
            if (value && !IsSelected)
            {
                SelectCommand.Execute(null);
            }

            OnPropertyChanged();
        }
    }

    /// <summary>Stellt Oszillatoren, Filter und Hüllkurvenform auf das Modell ein (die übrigen Regler bleiben).</summary>
    public IRelayCommand SelectCommand { get; }

    internal void Refresh()
    {
        OnPropertyChanged(nameof(IsSelected));
        OnPropertyChanged(nameof(ToolTip));
    }
}

/// <summary>Ein Feld der Stimmenanzeige: klingt die Stimme, zu welcher Ebene gehört sie, wie weit streut sie.</summary>
public sealed class PolyVoiceFieldViewModel : ObservableObject
{
    private bool _isSounding;
    private bool _isSecondLayer;
    private double _offsetX;
    private double _offsetY;

    internal PolyVoiceFieldViewModel(int index) => Index = index;

    /// <summary>Nummer der Stimme.</summary>
    public int Index { get; }

    /// <summary>Die Stimme klingt (gefülltes Feld).</summary>
    public bool IsSounding => _isSounding;

    /// <summary>Die Stimme spielt Ebene B.</summary>
    public bool IsSecondLayer => _isSecondLayer;

    /// <summary>Versatz des Felds waagerecht in Pixeln (Vintage-Streuung der Stimmung).</summary>
    public double OffsetX => _offsetX;

    /// <summary>Versatz des Felds senkrecht in Pixeln (Vintage-Streuung des Filters).</summary>
    public double OffsetY => _offsetY;

    internal void Update(bool isSounding, bool isSecondLayer, double offsetX, double offsetY)
    {
        if (isSounding != _isSounding)
        {
            _isSounding = isSounding;
            OnPropertyChanged(nameof(IsSounding));
        }

        if (isSecondLayer != _isSecondLayer)
        {
            _isSecondLayer = isSecondLayer;
            OnPropertyChanged(nameof(IsSecondLayer));
        }

        if (Math.Abs(offsetX - _offsetX) > 0.05)
        {
            _offsetX = offsetX;
            OnPropertyChanged(nameof(OffsetX));
        }

        if (Math.Abs(offsetY - _offsetY) > 0.05)
        {
            _offsetY = offsetY;
            OnPropertyChanged(nameof(OffsetY));
        }
    }
}

/// <summary>Ein Platz der Modulationsmatrix von AF Poly: Quelle × Via → Ziel mit Menge (gezeigte Ebene).</summary>
public sealed class PolySlotViewModel : ObservableObject
{
    private readonly PolyEditorViewModel _editor;

    internal PolySlotViewModel(PolyEditorViewModel editor, int slotIndex)
    {
        _editor = editor;
        SlotIndex = slotIndex;
        string prefix = "slot" + slotIndex.ToString(CultureInfo.InvariantCulture) + ".";
        PolyModulationSlot Slot(PolyParameters sound) => sound.Matrix[slotIndex];
        Source = editor.Choice("Mono_Source", sound => (int)Slot(sound).Source, (sound, value) =>
            {
                Slot(sound).Source = (PolyModSource)value;
                if (Slot(sound).Amount == 0.0 && Slot(sound).Source != PolyModSource.None)
                {
                    Slot(sound).Amount = 0.5;
                }
            },
            PolyEditorViewModel.EnumCount<PolyModSource>(), editor.EnumNames<PolyModSource>(), helpKey: "Help_Poly_Matrix", mergeKey: prefix + "source");
        Via = editor.Choice("Mono_Via", sound => (int)Slot(sound).Via, (sound, value) => Slot(sound).Via = (PolyModSource)value,
            PolyEditorViewModel.EnumCount<PolyModSource>(), editor.EnumNames<PolyModSource>(), helpKey: "Help_Poly_Matrix", mergeKey: prefix + "via");
        Destination = editor.Choice("Mono_Destination", sound => (int)Slot(sound).Destination, (sound, value) => Slot(sound).Destination = (PolyModDestination)value,
            PolyEditorViewModel.EnumCount<PolyModDestination>(), editor.EnumNames<PolyModDestination>(), helpKey: "Help_Poly_Matrix", mergeKey: prefix + "destination");
        Amount = editor.Knob("Mono_Amount", sound => Slot(sound).Amount, (sound, value) => Slot(sound).Amount = value,
            new MonoKnobScale(-1.0, 1.0, Step: 0.01), editor.SignedPercent, helpKey: "Help_Poly_Matrix", mergeKey: prefix + "amount");
        ClearCommand = new RelayCommand(() => editor.Change(prefix + "clear", layer => layer.Matrix[slotIndex] = new PolyModulationSlot()), () => !IsEmpty);
    }

    /// <summary>Platz 0–15.</summary>
    public int SlotIndex { get; }

    /// <summary>„Platz 3“.</summary>
    public string Title => string.Format(_editor.Culture, _editor.Text("Mono_Slot"), SlotIndex + 1);

    /// <summary>Der Platz wirkt.</summary>
    public bool IsActive => _editor.Layer.Matrix[SlotIndex].IsActive;

    /// <summary>Weder Quelle noch Ziel (gedimmt, „frei“).</summary>
    public bool IsEmpty => _editor.Layer.Matrix[SlotIndex] is { Source: PolyModSource.None, Destination: PolyModDestination.None };

    /// <summary>Nummer („3“).</summary>
    public string Number => (SlotIndex + 1).ToString(_editor.Culture);

    /// <summary>„× Anschlag“ oder leer.</summary>
    public string ViaText => _editor.Layer.Matrix[SlotIndex].Via == PolyModSource.None ? string.Empty : "× " + Via.ValueText;

    /// <summary>Eine Steuerung (Mod-Rad, Anschlag …) skaliert die Stärke.</summary>
    public bool HasVia => _editor.Layer.Matrix[SlotIndex].Via != PolyModSource.None;

    /// <summary>Quelle ist eine Achse des Pads (violett umrandet).</summary>
    public bool IsPadSource => _editor.Layer.Matrix[SlotIndex].Source is PolyModSource.PadX or PolyModSource.PadY or PolyModSource.PadZ;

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

/// <summary>Eine Ecke des Morph-Modus im Pad von AF Poly.</summary>
public sealed class PolyMorphCornerViewModel : ObservableObject
{
    private readonly PolyEditorViewModel _editor;

    internal PolyMorphCornerViewModel(PolyEditorViewModel editor, int cornerIndex)
    {
        _editor = editor;
        CornerIndex = cornerIndex;
        StoreCommand = new RelayCommand(() => editor.ChangeWhole("corner.store", sound =>
        {
            PolyParameters corner = sound.Clone();
            corner.MorphCorners = new PolyParameters?[4];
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
