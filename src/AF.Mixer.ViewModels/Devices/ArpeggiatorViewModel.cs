using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>Arpeggiator einer Spur: zerlegt gehaltene Akkorde im Takt in einzelne Noten.</summary>
public sealed class ArpeggiatorViewModel : ObservableObject
{
    /// <summary>Ressourcenschlüssel der Modi in der Reihenfolge von <c>ArpeggiatorMode</c>.</summary>
    public static readonly IReadOnlyList<string> ModeResourceKeys = ["Arp_ModeUp", "Arp_ModeDown", "Arp_ModeUpDown", "Arp_ModeRandom", "Arp_ModeAsPlayed"];

    /// <summary>Wählbare Notenwerte (Index in <see cref="NoteDivisions"/>): 1/32 bis 1/4.</summary>
    public static readonly IReadOnlyList<int> SelectableRateIndices = [0, 1, 2, 3, 4, 5, 6, 8];

    private readonly TrackRuntime _trackRuntime;
    private readonly PlaybackEngine _playbackEngine;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private IReadOnlyList<MenuEntryViewModel> _modeMenu = [];
    private IReadOnlyList<MenuEntryViewModel> _rateMenu = [];
    private readonly int[] _pattern = new int[64];
    private DisplayScene _displayScene = DisplayScene.Empty;
    private long _shownSignature = -1;
    private bool _isDisplayStale = true;

    /// <summary>Erzeugt das Modell.</summary>
    public ArpeggiatorViewModel(TrackRuntime trackRuntime, PlaybackEngine playbackEngine, ILocalizationService localizationService, UndoHistory undoHistory)
    {
        _trackRuntime = trackRuntime;
        _playbackEngine = playbackEngine;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
        RebuildMenus();
    }

    /// <summary>Wird nach jeder Änderung ausgelöst.</summary>
    public event EventHandler? Changed;

    private ArpeggiatorDefinition Definition => _trackRuntime.Definition.Arpeggiator;

    /// <summary>Ein/Aus.</summary>
    public bool IsEnabled
    {
        get => Definition.IsEnabled;
        set => Change(nameof(IsEnabled), arpeggiator => arpeggiator.IsEnabled = value);
    }

    /// <summary>Modus als Text.</summary>
    public string ModeText => _localizationService[ModeResourceKeys[Math.Clamp(Definition.Mode, 0, ModeResourceKeys.Count - 1)]];

    /// <summary>Menü der Modi.</summary>
    public IReadOnlyList<MenuEntryViewModel> ModeMenu
    {
        get => _modeMenu;
        private set => SetProperty(ref _modeMenu, value);
    }

    /// <summary>Notenwert als Text („1/16“).</summary>
    public string RateText => NoteDivisions.Names[Math.Clamp(Definition.RateIndex, 0, NoteDivisions.Names.Count - 1)].ForCulture(_localizationService.CurrentCulture);

    /// <summary>Menü der Notenwerte.</summary>
    public IReadOnlyList<MenuEntryViewModel> RateMenu
    {
        get => _rateMenu;
        private set => SetProperty(ref _rateMenu, value);
    }

    /// <summary>Oktavumfang 1 bis 4.</summary>
    public double Octaves
    {
        get => Definition.Octaves;
        set
        {
            int octaveCount = (int)Math.Round(Math.Clamp(value, 1, 4));
            if (octaveCount != Definition.Octaves)
            {
                Change(nameof(Octaves), arpeggiator => arpeggiator.Octaves = octaveCount);
            }
        }
    }

    /// <summary>Oktavumfang als Text.</summary>
    public string OctavesText => Definition.Octaves.ToString(_localizationService.CurrentCulture);

    /// <summary>Notenlänge 5 bis 100 % des Schritts.</summary>
    public double GatePercent
    {
        get => Definition.Gate * 100.0;
        set
        {
            double gate = Math.Clamp(value / 100.0, 0.05, 1.0);
            if (Math.Abs(gate - Definition.Gate) > 1e-6)
            {
                Change(nameof(GatePercent), arpeggiator => arpeggiator.Gate = gate);
            }
        }
    }

    /// <summary>Notenlänge als Text.</summary>
    public string GateText => GatePercent.ToString("0", _localizationService.CurrentCulture) + " %";

    /// <summary>Liest alles neu (Sprachwechsel, Rückgängig).</summary>
    public void Refresh()
    {
        RebuildMenus();
        _isDisplayStale = true;
        OnPropertyChanged(string.Empty);
        RefreshDisplay();
    }

    /// <summary>Bild der Karte: das Muster als Treppe, der laufende Schritt leuchtet.</summary>
    public DisplayScene DisplayScene
    {
        get => _displayScene;
        private set => SetProperty(ref _displayScene, value);
    }

    /// <summary>Zeichnet das Bild neu, wenn der Arpeggiator weiterläuft oder sich etwas geändert hat (UI-Thread, pro Bild).</summary>
    public void RefreshDisplay()
    {
        Arpeggiator state = _trackRuntime.InstrumentNode.ArpeggiatorState;
        bool isRunning = Definition.IsEnabled && state.HeldNoteCount > 0;
        int length = isRunning ? state.CopyPattern(_pattern) : 0;
        int current = isRunning && state.SoundingNote >= 0 ? state.LastPatternIndex : -1;
        long signature = isRunning ? 1 + current : 0;
        for (int index = 0; index < length; index++)
        {
            signature = (signature * 131) + _pattern[index];
        }

        if (!_isDisplayStale && signature == _shownSignature)
        {
            return;
        }

        _isDisplayStale = false;
        _shownSignature = signature;
        if (length == 0)
        {
            // Nichts gehalten: ein C-Dur-Dreiklang als Beispiel, damit man das Muster sieht.
            length = ExamplePattern(_pattern);
            current = -1;
        }

        DisplayScene = MidiDisplays.Arpeggiator(
            new ArraySegment<int>(_pattern, 0, length), current, Definition.Gate, RateText, Definition.Mode == (int)ArpeggiatorMode.Random, _localizationService.CurrentCulture);
    }

    // Lässt einen eigenen Arpeggiator einen C-Dur-Dreiklang mit den aktuellen Einstellungen ordnen.
    private int ExamplePattern(Span<int> destination)
    {
        Arpeggiator example = new();
        MidiEvent[] chord = [new(0, MidiEventType.NoteOn, 60, 0.8f), new(0, MidiEventType.NoteOn, 64, 0.8f), new(0, MidiEventType.NoteOn, 67, 0.8f)];
        MidiEvent[] scratch = new MidiEvent[64];
        example.Process(chord, 64, PlaybackEngine.ToArpeggiatorSettings(Definition) with { IsEnabled = true }, 24_000.0, 0, true, scratch);
        return example.CopyPattern(destination);
    }

    private void Change(string propertyName, Action<ArpeggiatorDefinition> modify)
    {
        ArpeggiatorDefinition valueBefore = Definition.Clone();
        ArpeggiatorDefinition valueAfter = Definition.Clone();
        modify(valueAfter);
        Apply(valueAfter);
        _undoHistory.Record(new ValueEdit<ArpeggiatorDefinition>(this, propertyName, valueBefore, valueAfter, Apply, "Edit_Arpeggiator"));
    }

    private void Apply(ArpeggiatorDefinition values)
    {
        _trackRuntime.Definition.Arpeggiator = values.Clone();
        _playbackEngine.RefreshArpeggiator(_trackRuntime);
        Refresh();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void RebuildMenus()
    {
        ModeMenu = [.. ModeResourceKeys.Select((resourceKey, modeIndex) => MenuEntryViewModel.Item(
            _localizationService[resourceKey],
            new RelayCommand(() => Change(nameof(ModeText), arpeggiator => arpeggiator.Mode = modeIndex)),
            modeIndex == Definition.Mode))];
        RateMenu = [.. SelectableRateIndices.Select(rateIndex => MenuEntryViewModel.Item(
            NoteDivisions.Names[rateIndex].ForCulture(_localizationService.CurrentCulture),
            new RelayCommand(() => Change(nameof(RateText), arpeggiator => arpeggiator.RateIndex = rateIndex)),
            rateIndex == Definition.RateIndex))];
    }
}
