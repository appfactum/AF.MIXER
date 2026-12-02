using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>
/// MIDI-Effekte einer Spur (Karte vor dem Arpeggiator): Transponieren, Akkord, Einrasten auf die Tonart und Anschlag.
/// Alle Änderungen sind rückgängig zu machen und wirken sofort, auch auf live gespielte Noten.
/// </summary>
public sealed class MidiEffectsViewModel : ObservableObject
{
    /// <summary>Ressourcenschlüssel der Akkorde in der Reihenfolge von <c>MidiChordMode</c>.</summary>
    public static readonly IReadOnlyList<string> ChordResourceKeys =
    [
        "MidiFx_ChordOff", "MidiFx_ChordMajor", "MidiFx_ChordMinor", "MidiFx_ChordPower", "MidiFx_ChordOctave", "MidiFx_ChordSus4", "MidiFx_ChordDiatonic", "MidiFx_ChordDiatonicSeventh",
    ];

    private readonly TrackRuntime _trackRuntime;
    private readonly PlaybackEngine _playbackEngine;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private readonly int[] _soundingNotes = new int[16];
    private IReadOnlyList<MenuEntryViewModel> _chordMenu = [];
    private IReadOnlyList<MenuEntryViewModel> _strumDirectionMenu = [];
    private DisplayScene _displayScene = DisplayScene.Empty;
    private long _shownSignature = -1;
    private bool _isDisplayStale = true;

    /// <summary>Erzeugt das Modell.</summary>
    public MidiEffectsViewModel(TrackRuntime trackRuntime, PlaybackEngine playbackEngine, ILocalizationService localizationService, UndoHistory undoHistory)
    {
        _trackRuntime = trackRuntime;
        _playbackEngine = playbackEngine;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
        RebuildMenus();
    }

    /// <summary>Wird nach jeder Änderung ausgelöst.</summary>
    public event EventHandler? Changed;

    private MidiEffectsDefinition Definition => _trackRuntime.Definition.MidiEffects ??= new MidiEffectsDefinition();

    /// <summary>Ein/Aus.</summary>
    public bool IsEnabled
    {
        get => Definition.IsEnabled;
        set => Change(nameof(IsEnabled), effects => effects.IsEnabled = value);
    }

    /// <summary>Transponieren −24 … +24 Halbtöne.</summary>
    public double TransposeSemitones
    {
        get => Definition.TransposeSemitones;
        set
        {
            int semitones = (int)Math.Round(Math.Clamp(value, -24, 24));
            if (semitones != Definition.TransposeSemitones)
            {
                Change(nameof(TransposeSemitones), effects => effects.TransposeSemitones = semitones);
            }
        }
    }

    /// <summary>Transponieren als Text („+12 HT“).</summary>
    public string TransposeText => (Definition.TransposeSemitones > 0 ? "+" : Definition.TransposeSemitones < 0 ? "−" : string.Empty)
        + Math.Abs(Definition.TransposeSemitones).ToString(_localizationService.CurrentCulture) + " " + _localizationService["Unit_Semitones"];

    /// <summary>Akkord als Text.</summary>
    public string ChordText => _localizationService[ChordResourceKeys[Math.Clamp(Definition.ChordMode, 0, ChordResourceKeys.Count - 1)]];

    /// <summary>Menü der Akkorde.</summary>
    public IReadOnlyList<MenuEntryViewModel> ChordMenu
    {
        get => _chordMenu;
        private set => SetProperty(ref _chordMenu, value);
    }

    /// <summary>Auf die Tonart einrasten.</summary>
    public bool IsScaleLocked
    {
        get => Definition.IsScaleLocked;
        set => Change(nameof(IsScaleLocked), effects => effects.IsScaleLocked = value);
    }

    /// <summary>Tonart des Projekts als Hinweis („in C-Dur“).</summary>
    public string KeyText => string.Format(
        _localizationService.CurrentCulture,
        _localizationService["MidiFx_KeyHint"],
        KeyNameFormatter.Format(_playbackEngine.Project.KeyRootPitchClass, _playbackEngine.Project.KeyIsMinor, _localizationService.CurrentCulture));

    /// <summary>Anschlagkurve −100 … +100 %.</summary>
    public double VelocityCurvePercent
    {
        get => Definition.VelocityCurve * 100.0;
        set => ChangeDouble(nameof(VelocityCurvePercent), Math.Clamp(value / 100.0, -1.0, 1.0), Definition.VelocityCurve, (effects, curve) => effects.VelocityCurve = curve);
    }

    /// <summary>Anschlagkurve als Text.</summary>
    public string VelocityCurveText => VelocityCurvePercent.ToString("+0;−0;0", _localizationService.CurrentCulture) + " %";

    /// <summary>Zufall 0 … 100 %.</summary>
    public double VelocityRandomPercent
    {
        get => Definition.VelocityRandom * 100.0;
        set => ChangeDouble(nameof(VelocityRandomPercent), Math.Clamp(value / 100.0, 0.0, 1.0), Definition.VelocityRandom, (effects, random) => effects.VelocityRandom = random);
    }

    /// <summary>Zufall als Text.</summary>
    public string VelocityRandomText => VelocityRandomPercent.ToString("0", _localizationService.CurrentCulture) + " %";

    /// <summary>Kleinster Anschlag 1 … 127.</summary>
    public double VelocityMinimum
    {
        get => Math.Round(Definition.VelocityMinimum * 127.0);
        set => ChangeDouble(nameof(VelocityMinimum), Math.Clamp(Math.Round(value) / 127.0, 0.0, Definition.VelocityMaximum), Definition.VelocityMinimum, (effects, minimum) => effects.VelocityMinimum = minimum);
    }

    /// <summary>Größter Anschlag 1 … 127.</summary>
    public double VelocityMaximum
    {
        get => Math.Round(Definition.VelocityMaximum * 127.0);
        set => ChangeDouble(nameof(VelocityMaximum), Math.Clamp(Math.Round(value) / 127.0, Math.Max(1.0 / 127.0, Definition.VelocityMinimum), 1.0), Definition.VelocityMaximum, (effects, maximum) => effects.VelocityMaximum = maximum);
    }

    /// <summary>Anschlagbereich als Text („20–110“).</summary>
    public string VelocityRangeText => VelocityMinimum.ToString("0", _localizationService.CurrentCulture) + "–" + VelocityMaximum.ToString("0", _localizationService.CurrentCulture);

    /// <summary>Texte der Anschlag-Richtungen in der Reihenfolge von <see cref="StrumDirection"/>.</summary>
    public static readonly IReadOnlyList<string> StrumDirectionResourceKeys = ["MidiFx_StrumUp", "MidiFx_StrumDown", "MidiFx_StrumAlternate"];

    /// <summary>Akkord anschlagen (Strumming): Abstand zwischen den Tönen in Millisekunden (0 = gleichzeitig, bis 120).</summary>
    public double StrumMilliseconds
    {
        get => Definition.StrumMilliseconds;
        set => ChangeDouble(nameof(StrumMilliseconds), Math.Clamp(Math.Round(value), 0.0, 120.0), Definition.StrumMilliseconds, (effects, strum) => effects.StrumMilliseconds = strum);
    }

    /// <summary>Strumming als Text („aus“ oder Millisekunden).</summary>
    public string StrumText => Definition.StrumMilliseconds < 0.5
        ? _localizationService["MidiFx_StrumOff"]
        : Definition.StrumMilliseconds.ToString("0", _localizationService.CurrentCulture) + " ms";

    /// <summary>Richtung des Anschlags als Text.</summary>
    public string StrumDirectionText => _localizationService[StrumDirectionResourceKeys[Math.Clamp(Definition.StrumDirection, 0, StrumDirectionResourceKeys.Count - 1)]];

    /// <summary>Menü der Anschlag-Richtungen.</summary>
    public IReadOnlyList<MenuEntryViewModel> StrumDirectionMenu
    {
        get => _strumDirectionMenu;
        private set => SetProperty(ref _strumDirectionMenu, value);
    }

    /// <summary>Bild der Karte: Klaviatur, Anschlagkurve, Strumming.</summary>
    public DisplayScene DisplayScene
    {
        get => _displayScene;
        private set => SetProperty(ref _displayScene, value);
    }

    /// <summary>Zeichnet das Bild neu, wenn gespielt wird oder sich etwas geändert hat (UI-Thread, pro Bild).</summary>
    public void RefreshDisplay()
    {
        MidiEffectProcessor state = _trackRuntime.InstrumentNode.MidiEffectsState;
        int count = Definition.IsEnabled ? state.CopySoundingNotes(_soundingNotes) : 0;
        long signature = Definition.IsEnabled ? state.NoteOnSerial : 0;
        for (int index = 0; index < count; index++)
        {
            signature = (signature * 131) + _soundingNotes[index] + 1;
        }

        if (!_isDisplayStale && signature == _shownSignature)
        {
            return;
        }

        _isDisplayStale = false;
        _shownSignature = signature;
        bool hasPlayed = Definition.IsEnabled && state.LastInputNote >= 0;

        // Das Bild zeigt die Einstellungen auch bei ausgeschalteter Karte (dann als Vorschau).
        MidiEffectSettings shown = new(
            true,
            Math.Clamp(Definition.TransposeSemitones, -24, 24),
            (MidiChordMode)Math.Clamp(Definition.ChordMode, 0, (int)MidiChordMode.DiatonicSeventh),
            Definition.IsScaleLocked,
            _playbackEngine.Project.KeyRootPitchClass,
            _playbackEngine.Project.KeyIsMinor,
            Math.Clamp(Definition.VelocityCurve, -1.0, 1.0),
            Math.Clamp(Definition.VelocityRandom, 0.0, 1.0),
            Math.Clamp(Definition.VelocityMinimum, 0.0, 1.0),
            Math.Clamp(Definition.VelocityMaximum, 0.0, 1.0));
        DisplayScene = MidiDisplays.Chord(
            shown,
            Definition.StrumMilliseconds,
            (StrumDirection)Math.Clamp(Definition.StrumDirection, 0, 2),
            hasPlayed ? state.LastInputNote : -1,
            new ArraySegment<int>(_soundingNotes, 0, count),
            hasPlayed ? state.LastInputVelocity : 0.0,
            hasPlayed ? state.LastOutputVelocity : 0.0,
            _localizationService.CurrentCulture);
    }

    /// <summary>Zusammenfassung für die Kopfzeile („+12 · Dur · Tonart“; leer = neutral).</summary>
    public string Summary
    {
        get
        {
            List<string> parts = [];
            if (Definition.TransposeSemitones != 0)
            {
                parts.Add(TransposeText);
            }

            if (Definition.ChordMode != 0)
            {
                parts.Add(ChordText);
            }

            if (Definition.IsScaleLocked)
            {
                parts.Add(_localizationService["MidiFx_ScaleLock"]);
            }

            return string.Join(" · ", parts);
        }
    }

    /// <summary>Setzt alle Werte zurück (rückgängig zu machen).</summary>
    public IRelayCommand ResetCommand => _resetCommand ??= new RelayCommand(() => Change(nameof(Summary), effects =>
    {
        bool wasEnabled = effects.IsEnabled;
        MidiEffectsDefinition neutral = new() { IsEnabled = wasEnabled };
        effects.TransposeSemitones = neutral.TransposeSemitones;
        effects.ChordMode = neutral.ChordMode;
        effects.IsScaleLocked = neutral.IsScaleLocked;
        effects.VelocityCurve = neutral.VelocityCurve;
        effects.VelocityRandom = neutral.VelocityRandom;
        effects.VelocityMinimum = neutral.VelocityMinimum;
        effects.VelocityMaximum = neutral.VelocityMaximum;
        effects.StrumMilliseconds = neutral.StrumMilliseconds;
        effects.StrumDirection = neutral.StrumDirection;
    }));

    private IRelayCommand? _resetCommand;

    /// <summary>Liest alles neu (Sprachwechsel, Rückgängig, Tonartwechsel).</summary>
    public void Refresh()
    {
        RebuildMenus();
        _isDisplayStale = true;
        OnPropertyChanged(string.Empty);
        RefreshDisplay();
    }

    private void ChangeDouble(string propertyName, double newValue, double currentValue, Action<MidiEffectsDefinition, double> assign)
    {
        if (Math.Abs(newValue - currentValue) > 1e-6)
        {
            Change(propertyName, effects => assign(effects, newValue));
        }
    }

    private void Change(string propertyName, Action<MidiEffectsDefinition> modify)
    {
        MidiEffectsDefinition valueBefore = Definition.Clone();
        MidiEffectsDefinition valueAfter = Definition.Clone();
        modify(valueAfter);

        // Wer etwas einstellt, will es hören: der erste Eingriff schaltet die Karte ein.
        if (propertyName != nameof(IsEnabled) && !valueBefore.IsEnabled)
        {
            valueAfter.IsEnabled = true;
        }

        Apply(valueAfter);
        _undoHistory.Record(new ValueEdit<MidiEffectsDefinition>(this, propertyName, valueBefore, valueAfter, Apply, "Edit_MidiEffects"));
    }

    private void Apply(MidiEffectsDefinition values)
    {
        _trackRuntime.Definition.MidiEffects = values.Clone();
        _playbackEngine.RefreshMidiEffects();
        Refresh();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void RebuildMenus()
    {
        ChordMenu = [.. ChordResourceKeys.Select((resourceKey, chordIndex) => MenuEntryViewModel.Item(
            _localizationService[resourceKey],
            new RelayCommand(() => Change(nameof(ChordText), effects => effects.ChordMode = chordIndex)),
            chordIndex == Definition.ChordMode))];
        StrumDirectionMenu = [.. StrumDirectionResourceKeys.Select((resourceKey, directionIndex) => MenuEntryViewModel.Item(
            _localizationService[resourceKey],
            new RelayCommand(() => Change(nameof(StrumDirectionText), effects => effects.StrumDirection = directionIndex)),
            directionIndex == Definition.StrumDirection))];
    }
}
