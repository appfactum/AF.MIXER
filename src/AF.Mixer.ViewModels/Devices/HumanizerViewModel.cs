using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>
/// Humanizer-Karte einer Spur: kleine zufällige Abweichungen in Zeit, Anschlag und Länge machen starr gesetzte Noten
/// lebendiger. Wirkt sofort, auch während der Wiedergabe; das Bild zeigt jeden gespielten Ton als Punkt.
/// </summary>
public sealed class HumanizerViewModel : ObservableObject
{
    private readonly TrackRuntime _trackRuntime;
    private readonly PlaybackEngine _playbackEngine;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private readonly TimedNote[] _recentNotes = new TimedNote[16];
    private DisplayScene _displayScene = DisplayScene.Empty;
    private long _shownSerial = -1;
    private bool _isDisplayStale = true;

    /// <summary>Erzeugt die Karte für eine Spur.</summary>
    public HumanizerViewModel(TrackRuntime trackRuntime, PlaybackEngine playbackEngine, ILocalizationService localizationService, UndoHistory undoHistory)
    {
        _trackRuntime = trackRuntime;
        _playbackEngine = playbackEngine;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
    }

    /// <summary>Meldet eine Änderung (Projekt geändert, Spurkopf aktualisieren).</summary>
    public event EventHandler? Changed;

    private HumanizerDefinition Definition => _trackRuntime.Definition.Humanizer ??= new HumanizerDefinition();

    /// <summary>Ein/Aus.</summary>
    public bool IsEnabled
    {
        get => Definition.IsEnabled;
        set
        {
            if (value != Definition.IsEnabled)
            {
                Change(nameof(IsEnabled), humanizer => humanizer.IsEnabled = value);
            }
        }
    }

    /// <summary>Größte zufällige Verspätung in Millisekunden (0 … 50).</summary>
    public double TimingMilliseconds
    {
        get => Definition.TimingMilliseconds;
        set => ChangeDouble(nameof(TimingMilliseconds), Math.Clamp(Math.Round(value), 0.0, 50.0), Definition.TimingMilliseconds, (humanizer, timing) => humanizer.TimingMilliseconds = timing);
    }

    /// <summary>Verspätung als Text.</summary>
    public string TimingText => Definition.TimingMilliseconds.ToString("0", _localizationService.CurrentCulture) + " ms";

    /// <summary>Zufällige Anschlag-Abweichung in Prozent (0 … 100).</summary>
    public double VelocityPercent
    {
        get => Definition.Velocity * 100.0;
        set => ChangeDouble(nameof(VelocityPercent), Math.Clamp(Math.Round(value) / 100.0, 0.0, 1.0), Definition.Velocity, (humanizer, velocity) => humanizer.Velocity = velocity);
    }

    /// <summary>Anschlag-Abweichung als Text.</summary>
    public string VelocityText => VelocityPercent.ToString("0", _localizationService.CurrentCulture) + " %";

    /// <summary>Zufällig längere Töne in Prozent (0 … 100).</summary>
    public double LengthPercent
    {
        get => Definition.Length * 100.0;
        set => ChangeDouble(nameof(LengthPercent), Math.Clamp(Math.Round(value) / 100.0, 0.0, 1.0), Definition.Length, (humanizer, length) => humanizer.Length = length);
    }

    /// <summary>Längen-Abweichung als Text.</summary>
    public string LengthText => LengthPercent.ToString("0", _localizationService.CurrentCulture) + " %";

    /// <summary>Bild der Karte.</summary>
    public DisplayScene DisplayScene
    {
        get => _displayScene;
        private set => SetProperty(ref _displayScene, value);
    }

    /// <summary>Aktualisiert die Texte nach einem Sprachwechsel oder nach Rückgängig.</summary>
    public void Refresh()
    {
        _isDisplayStale = true;
        OnPropertyChanged(string.Empty);
        RefreshDisplay();
    }

    /// <summary>Zeichnet das Bild neu, wenn Töne gespielt wurden oder sich etwas geändert hat (UI-Thread, pro Bild).</summary>
    public void RefreshDisplay()
    {
        MidiTimingProcessor state = _trackRuntime.InstrumentNode.MidiTimingState;
        long serial = Definition.IsEnabled ? state.NoteSerial : 0;
        if (!_isDisplayStale && serial == _shownSerial)
        {
            return;
        }

        _isDisplayStale = false;
        _shownSerial = serial;
        int count = Definition.IsEnabled ? state.CopyRecentNotes(_recentNotes) : 0;
        DisplayScene = MidiDisplays.Humanizer(
            Definition.TimingMilliseconds, Definition.Velocity, Definition.Length, new ArraySegment<TimedNote>(_recentNotes, 0, count), Definition.IsEnabled, _localizationService.CurrentCulture);
    }

    private void ChangeDouble(string propertyName, double newValue, double currentValue, Action<HumanizerDefinition, double> assign)
    {
        if (Math.Abs(newValue - currentValue) > 1e-6)
        {
            Change(propertyName, humanizer => assign(humanizer, newValue));
        }
    }

    private void Change(string propertyName, Action<HumanizerDefinition> modify)
    {
        HumanizerDefinition valueBefore = Definition.Clone();
        HumanizerDefinition valueAfter = Definition.Clone();
        modify(valueAfter);

        // Wer etwas einstellt, will es hören: der erste Eingriff schaltet die Karte ein.
        if (propertyName != nameof(IsEnabled) && !valueBefore.IsEnabled)
        {
            valueAfter.IsEnabled = true;
        }

        Apply(valueAfter);
        _undoHistory.Record(new ValueEdit<HumanizerDefinition>(this, propertyName, valueBefore, valueAfter, Apply, "Edit_Humanizer"));
    }

    private void Apply(HumanizerDefinition values)
    {
        _trackRuntime.Definition.Humanizer = values.Clone();
        _playbackEngine.RefreshMidiEffects();
        Refresh();
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
