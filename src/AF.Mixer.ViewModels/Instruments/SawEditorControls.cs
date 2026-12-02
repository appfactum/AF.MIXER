using AF.Mixer.Dsp.Instruments.Saw;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Ein Platz der Modulationsmatrix von AF Saw: Quelle × Via → Ziel mit Menge (gezeigte Ebene).</summary>
public sealed class SawSlotViewModel : ObservableObject
{
    private readonly SawEditorViewModel _editor;

    internal SawSlotViewModel(SawEditorViewModel editor, int slotIndex)
    {
        _editor = editor;
        SlotIndex = slotIndex;
        string prefix = "slot" + slotIndex.ToString(CultureInfo.InvariantCulture) + ".";
        SawModulationSlot Slot(SawParameters sound) => sound.Matrix[slotIndex];
        Source = editor.Choice("Mono_Source", sound => (int)Slot(sound).Source, (sound, value) =>
            {
                Slot(sound).Source = (SawModSource)value;
                if (Slot(sound).Amount == 0.0 && Slot(sound).Source != SawModSource.None)
                {
                    Slot(sound).Amount = 0.5;
                }
            },
            SawEditorViewModel.EnumCount<SawModSource>(), editor.EnumNames<SawModSource>(), helpKey: "Help_Poly_Matrix", mergeKey: prefix + "source");
        Via = editor.Choice("Mono_Via", sound => (int)Slot(sound).Via, (sound, value) => Slot(sound).Via = (SawModSource)value,
            SawEditorViewModel.EnumCount<SawModSource>(), editor.EnumNames<SawModSource>(), helpKey: "Help_Poly_Matrix", mergeKey: prefix + "via");
        Destination = editor.Choice("Mono_Destination", sound => (int)Slot(sound).Destination, (sound, value) => Slot(sound).Destination = (SawModDestination)value,
            SawEditorViewModel.EnumCount<SawModDestination>(), editor.EnumNames<SawModDestination>(), helpKey: "Help_Poly_Matrix", mergeKey: prefix + "destination");
        Amount = editor.Knob("Mono_Amount", sound => Slot(sound).Amount, (sound, value) => Slot(sound).Amount = value,
            new MonoKnobScale(-1.0, 1.0, Step: 0.01), editor.SignedPercent, helpKey: "Help_Poly_Matrix", mergeKey: prefix + "amount");
        ClearCommand = new RelayCommand(() => editor.Change(prefix + "clear", layer => layer.Matrix[slotIndex] = new SawModulationSlot()), () => !IsEmpty);
    }

    /// <summary>Platz 0–15.</summary>
    public int SlotIndex { get; }

    /// <summary>„Platz 3“.</summary>
    public string Title => string.Format(_editor.Culture, _editor.Text("Mono_Slot"), SlotIndex + 1);

    /// <summary>Der Platz wirkt.</summary>
    public bool IsActive => _editor.Layer.Matrix[SlotIndex].IsActive;

    /// <summary>Weder Quelle noch Ziel (gedimmt, „frei“).</summary>
    public bool IsEmpty => _editor.Layer.Matrix[SlotIndex] is { Source: SawModSource.None, Destination: SawModDestination.None };

    /// <summary>Nummer („3“).</summary>
    public string Number => (SlotIndex + 1).ToString(_editor.Culture);

    /// <summary>„× Anschlag“ oder leer.</summary>
    public string ViaText => _editor.Layer.Matrix[SlotIndex].Via == SawModSource.None ? string.Empty : "× " + Via.ValueText;

    /// <summary>Eine Steuerung (Mod-Rad, Anschlag …) skaliert die Stärke.</summary>
    public bool HasVia => _editor.Layer.Matrix[SlotIndex].Via != SawModSource.None;

    /// <summary>Quelle ist eine Achse des Pads (violett umrandet).</summary>
    public bool IsPadSource => _editor.Layer.Matrix[SlotIndex].Source is SawModSource.PadX or SawModSource.PadY or SawModSource.PadZ;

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

/// <summary>Eine Ecke des Morph-Modus im Pad von AF Saw.</summary>
public sealed class SawMorphCornerViewModel : ObservableObject
{
    private readonly SawEditorViewModel _editor;

    internal SawMorphCornerViewModel(SawEditorViewModel editor, int cornerIndex)
    {
        _editor = editor;
        CornerIndex = cornerIndex;
        StoreCommand = new RelayCommand(() => editor.ChangeWhole("corner.store", sound =>
        {
            SawParameters corner = sound.Clone();
            corner.MorphCorners = new SawParameters?[4];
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

/// <summary>
/// Die Schritte des Gates von AF Saw zum Anklicken und Ziehen: Pegel je Schritt, Zahl der genutzten Schritte und der
/// Schritt, der gerade läuft.
/// </summary>
public sealed class SawGateStepsViewModel : ObservableObject
{
    private readonly SawEditorViewModel _editor;
    private int _currentStep = -1;

    internal SawGateStepsViewModel(SawEditorViewModel editor) => _editor = editor;

    /// <summary>Pegel aller 16 Schritte 0 … 1.</summary>
    public IReadOnlyList<double> Steps => _editor.Sound.Gate.Steps;

    /// <summary>Zahl der genutzten Schritte.</summary>
    public int StepCount => _editor.Sound.Gate.StepCount;

    /// <summary>Gate eingeschaltet.</summary>
    public bool IsEnabled => _editor.Sound.Gate.IsEnabled;

    /// <summary>Schritt, der gerade läuft; −1, wenn das Gate aus ist oder nichts klingt.</summary>
    public int CurrentStep => _currentStep;

    /// <summary>Zählt jede Änderung (die Ansicht zeichnet daraufhin neu).</summary>
    public int Version { get; private set; }

    /// <summary>Setzt den Pegel eines Schritts (Klick: an/aus; Ziehen: Höhe). Schaltet das Gate dabei ein.</summary>
    public void SetStep(int index, double level)
    {
        if (index < 0 || index >= SawGateSettings.MaximumSteps)
        {
            return;
        }

        double clamped = Math.Clamp(double.IsFinite(level) ? level : 0.0, 0.0, 1.0);
        clamped = clamped < 0.04 ? 0.0 : clamped > 0.96 ? 1.0 : Math.Round(clamped, 2);
        if (Math.Abs(Steps[index] - clamped) < 1e-9 && IsEnabled)
        {
            return;
        }

        _editor.ChangeWhole("gate.step" + index.ToString(CultureInfo.InvariantCulture), sound =>
        {
            sound.Gate.Steps[index] = clamped;
            sound.Gate.IsEnabled = true;
            if (index >= sound.Gate.StepCount)
            {
                sound.Gate.StepCount = index + 1;
            }
        });
    }

    internal void Refresh()
    {
        Version++;
        OnPropertyChanged(string.Empty);
    }

    internal void UpdateLive(int currentStep)
    {
        if (currentStep != _currentStep)
        {
            _currentStep = currentStep;
            OnPropertyChanged(nameof(CurrentStep));
        }
    }
}
