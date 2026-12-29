using System.Collections.ObjectModel;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>Eine Möglichkeit eines Auswahl-Reglers (z. B. Leslie „Langsam“).</summary>
/// <param name="Name">Name in der aktuellen Sprache.</param>
/// <param name="IsSelected">Gerade gewählt.</param>
/// <param name="SelectCommand">Wählt diese Möglichkeit.</param>
public sealed record InstrumentChoiceOptionViewModel(string Name, bool IsSelected, IRelayCommand SelectCommand);

/// <summary>Schnellregler des Instruments (Drehregler der Instrument-Karte).</summary>
public sealed class InstrumentMacroViewModel : ObservableObject
{
    /// <summary>So lange bleibt die Bewegung sichtbar, nachdem der Wert zuletzt abwich (Millisekunden).</summary>
    internal const long LiveHoldMilliseconds = 800;

    private const double LiveTolerance = 0.004;
    private readonly InstrumentCardViewModel _card;
    private double _liveKnobPosition = double.NaN;
    private long _liveHoldUntil;

    internal InstrumentMacroViewModel(InstrumentCardViewModel card, EffectParameterInfo info)
    {
        _card = card;
        Info = info;
    }

    /// <summary>Beschreibung.</summary>
    public EffectParameterInfo Info { get; }

    /// <summary>Kennung.</summary>
    public string Identifier => Info.Identifier;

    /// <summary>Name in der aktuellen Sprache.</summary>
    public string Name => Info.Name.ForCulture(_card.Culture);

    /// <summary>True für Auswahl-Regler (Leslie, Perkussion).</summary>
    public bool IsChoice => Info.Unit == ParameterUnit.Choice;

    /// <summary>Schalter (zwei Zustände, z. B. ein Plugin-Ein/Aus): Schalter statt Drehregler.</summary>
    public bool IsToggle => Info.IsToggle;

    /// <summary>Wertebogen ab der Mitte (Bereich um null, z. B. ±12 dB).</summary>
    public bool IsBipolar => Info.Minimum < 0 && Info.Maximum > 0 && Info.Unit != ParameterUnit.Choice;

    /// <summary>Drehregler zeigen (alles, was kein Schalter ist).</summary>
    public bool IsRotary => !Info.IsToggle;

    /// <summary>Schalterstellung (oberer Wert = an).</summary>
    public bool IsOn
    {
        get => KnobPosition >= 0.5;
        set => KnobPosition = value ? 1.0 : 0.0;
    }

    /// <summary>Wert.</summary>
    public double Value => InstrumentMacros.CurrentValue(_card.TrackDefinition, Info.Identifier);

    /// <summary>Reglerstellung 0 … 1.</summary>
    public double KnobPosition
    {
        get => Info.ToNormalized(Value);
        set
        {
            double newValue = Info.FromNormalized(value);
            if (IsChoice || Info.Identifier.StartsWith("drawbar", StringComparison.Ordinal) || Info.Identifier == "feedback")
            {
                newValue = Math.Round(newValue);
            }

            if (Math.Abs(newValue - Value) > 1e-9)
            {
                _card.ChangeMacro(Info.Identifier, newValue);
            }
        }
    }

    /// <summary>Stellung des Werts aus dem Preset (Doppelklick setzt zurück).</summary>
    public double DefaultKnobPosition => Info.ToNormalized(_card.PresetValue(Info.Identifier));

    /// <summary>Möglichkeiten eines Auswahl-Reglers (leer bei Drehreglern).</summary>
    public IReadOnlyList<InstrumentChoiceOptionViewModel> ChoiceOptions
    {
        get
        {
            if (!IsChoice || Info.Choices is not { Count: > 0 } choices)
            {
                return [];
            }

            double currentValue = Math.Round(Value);
            return [.. choices.Select((choice, index) =>
            {
                double optionValue = Info.Minimum + index;
                return new InstrumentChoiceOptionViewModel(
                    choice.ForCulture(_card.Culture),
                    Math.Abs(currentValue - optionValue) < 0.5,
                    new RelayCommand(() =>
                    {
                        if (Math.Abs(Value - optionValue) > 1e-9)
                        {
                            _card.ChangeMacro(Info.Identifier, optionValue);
                        }
                    }));
            })];
        }
    }

    /// <summary>Wert mit Einheit (Plugins: wie das Plugin ihn anzeigt).</summary>
    public string ValueText => _card.PluginValueText(this) ?? Info.Format(Value, _card.Culture);

    /// <summary>Ziel für Automation und LFO („inst:cutoff“).</summary>
    public string TargetKey => RoutingKeys.InstrumentMacro(Info.Identifier);

    /// <summary>Kontextmenü: Modulator zuweisen, Automation zeigen.</summary>
    public IReadOnlyList<Menus.MenuEntryViewModel> ContextMenu => _card.IsPlugin
        ? [Menus.MenuEntryViewModel.Item(_card.PinMenuTitle(Identifier), new CommunityToolkit.Mvvm.Input.RelayCommand(() => _card.TogglePluginPin(Identifier))), Menus.MenuEntryViewModel.Separator(), .. _card.ParameterMenuProvider?.Invoke(TargetKey) ?? []]
        : IsChoice ? [] : _card.ParameterMenuProvider?.Invoke(TargetKey) ?? [];

    /// <summary>Ein LFO bewegt den Regler.</summary>
    public bool IsModulated => _card.TrackDefinition.Modulators.Any(modulator => modulator.IsEnabled && modulator.Targets.Any(target => target.TargetKey == TargetKey));

    /// <summary>Eine Automationskurve steuert den Regler.</summary>
    public bool IsAutomated => _card.AutomationProvider?.Invoke(TargetKey) ?? false;

    /// <summary>True, wenn der Wert vom Preset abweicht.</summary>
    public bool IsModified => _card.TrackDefinition.InstrumentMacros.ContainsKey(Info.Identifier);

    /// <summary>
    /// Stellung, die Automation oder ein Modulator gerade spielt (0 … 1), solange sie vom eingestellten Wert abweicht;
    /// sonst NaN. Die Ansicht zeigt sie als wandernden Punkt auf dem Ring.
    /// </summary>
    public double LiveKnobPosition => _liveKnobPosition;

    /// <summary>Der Regler bewegt sich gerade (Automation oder Modulator beim Abspielen).</summary>
    public bool HasLiveMotion => !double.IsNaN(_liveKnobPosition);

    /// <summary>Farbe der Bewegung: Akzent für Automation, Modulationsfarbe für einen Modulator.</summary>
    public string LiveColorKey => IsAutomated ? "Brush.Accent" : "Brush.Modulation";

    /// <summary>Übernimmt den gerade gespielten Wert (null: nicht automatisiert). True, wenn sich die Anzeige änderte.</summary>
    internal bool UpdateLive(double? appliedValue, long nowMilliseconds)
    {
        double target = double.NaN;
        if (appliedValue is double value && IsRotary && !IsChoice && double.IsFinite(value))
        {
            double position = Math.Clamp(Info.ToNormalized(value), 0.0, 1.0);
            if (Math.Abs(position - KnobPosition) > LiveTolerance)
            {
                _liveHoldUntil = nowMilliseconds + LiveHoldMilliseconds;
            }

            if (nowMilliseconds < _liveHoldUntil)
            {
                target = position;
            }
        }

        bool wasMoving = HasLiveMotion;
        if (double.IsNaN(target) == double.IsNaN(_liveKnobPosition) && (double.IsNaN(target) || Math.Abs(target - _liveKnobPosition) < 0.002))
        {
            return false;
        }

        _liveKnobPosition = target;
        OnPropertyChanged(nameof(LiveKnobPosition));
        if (wasMoving != HasLiveMotion)
        {
            OnPropertyChanged(nameof(HasLiveMotion));
            OnPropertyChanged(nameof(LiveColorKey));
        }

        return true;
    }

    /// <summary>Nur die Beschriftung neu lesen.</summary>
    public void RefreshValueText() => OnPropertyChanged(nameof(ValueText));

    /// <summary>Liest Wert und Texte neu.</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(KnobPosition));
        OnPropertyChanged(nameof(IsOn));
        OnPropertyChanged(nameof(ValueText));
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(IsModified));
        OnPropertyChanged(nameof(DefaultKnobPosition));
        OnPropertyChanged(nameof(IsModulated));
        OnPropertyChanged(nameof(IsAutomated));
        OnPropertyChanged(nameof(ContextMenu));
        OnPropertyChanged(nameof(ChoiceOptions));
    }
}

/// <summary>Rückgängig machbare Änderung eines Schnellreglers (Reglerbewegungen verschmelzen).</summary>
public sealed class InstrumentMacroEdit : IMergeableEdit
{
    private static readonly TimeSpan MergeWindow = TimeSpan.FromSeconds(1.5);

    private readonly TrackDefinition _trackDefinition;
    private readonly string _macroIdentifier;
    private readonly double? _valueBefore;
    private readonly Action _apply;
    private double? _valueAfter;
    private DateTime _lastChangeTime = DateTime.UtcNow;

    /// <summary>Erzeugt den Schritt (die Änderung ist bereits ausgeführt). null = Wert des Presets.</summary>
    public InstrumentMacroEdit(TrackDefinition trackDefinition, string macroIdentifier, double? valueBefore, double? valueAfter, Action apply)
    {
        _trackDefinition = trackDefinition;
        _macroIdentifier = macroIdentifier;
        _valueBefore = valueBefore;
        _valueAfter = valueAfter;
        _apply = apply;
    }

    /// <inheritdoc />
    public string DescriptionKey => "Edit_InstrumentMacro";

    /// <inheritdoc />
    public void Undo() => SetValue(_valueBefore);

    /// <inheritdoc />
    public void Redo() => SetValue(_valueAfter);

    /// <inheritdoc />
    public bool TryMerge(IUndoableEdit followingEdit)
    {
        if (followingEdit is not InstrumentMacroEdit followingMacroEdit
            || !ReferenceEquals(followingMacroEdit._trackDefinition, _trackDefinition)
            || followingMacroEdit._macroIdentifier != _macroIdentifier
            || followingMacroEdit._lastChangeTime - _lastChangeTime > MergeWindow)
        {
            return false;
        }

        _valueAfter = followingMacroEdit._valueAfter;
        _lastChangeTime = followingMacroEdit._lastChangeTime;
        return true;
    }

    private void SetValue(double? value)
    {
        if (value is double definedValue)
        {
            _trackDefinition.InstrumentMacros[_macroIdentifier] = definedValue;
        }
        else
        {
            _trackDefinition.InstrumentMacros.Remove(_macroIdentifier);
        }

        _apply();
    }
}

/// <summary>
/// Instrument-Karte der Geräte-Kette: Klangname, Wellenform-Vorschau des Ausgangs und Schnellregler.
/// </summary>
public sealed partial class InstrumentCardViewModel : ObservableObject
{
    private const int WaveformPointCount = 96;

    private readonly TrackViewModel _track;
    private readonly PlaybackEngine _playbackEngine;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private readonly float[] _tapBuffer = new float[1_024];
    private double[] _waveform = new double[WaveformPointCount];

    /// <summary>Erzeugt die Karte.</summary>
    public InstrumentCardViewModel(TrackViewModel track, PlaybackEngine playbackEngine, ILocalizationService localizationService, UndoHistory undoHistory)
    {
        _track = track;
        _playbackEngine = playbackEngine;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
        ResetCommand = new RelayCommand(ResetAllMacros, () => TrackDefinition.InstrumentMacros.Count > 0);
        RebuildMacros();
        track.SoundChanged += (_, _) => RebuildMacros();
    }

    /// <summary>Sprache der Anzeige.</summary>
    public CultureInfo Culture => _localizationService.CurrentCulture;

    /// <summary>Kontextmenü eines Reglers (von der Geräte-Kette gesetzt).</summary>
    public Func<string, IReadOnlyList<Menus.MenuEntryViewModel>>? ParameterMenuProvider { get; set; }

    /// <summary>Prüft, ob ein Ziel automatisiert ist (von der Geräte-Kette gesetzt).</summary>
    public Func<string, bool>? AutomationProvider { get; set; }

    /// <summary>LFO-Zuweisungen geändert.</summary>
    public void RefreshModulation()
    {
        foreach (InstrumentMacroViewModel macro in Macros)
        {
            macro.Refresh();
        }
    }

    /// <summary>Spurdefinition.</summary>
    public TrackDefinition TrackDefinition => _track.Runtime.Definition;

    /// <summary>Name des Instruments („FM-Synth“).</summary>
    public string InstrumentName => _track.InstrumentName;

    /// <summary>Name des Klangs.</summary>
    public string PresetName => _track.PresetName;

    /// <summary>Klangmenü (Preset wechseln).</summary>
    public IReadOnlyList<MenuEntryViewModel> SoundMenu => _track.SoundMenu;

    /// <summary>Schnellregler.</summary>
    public ObservableCollection<InstrumentMacroViewModel> Macros { get; } = [];

    /// <summary>Drehregler (ohne Auswahl-Regler).</summary>
    public IEnumerable<InstrumentMacroViewModel> KnobMacros => IsPlugin ? _pluginKnobs.Get(PluginCardMacros) : Macros.Where(macro => !macro.IsChoice);

    /// <summary>Wellenform des Instrumentausgangs, Werte −1 … +1.</summary>
    public IReadOnlyList<double> Waveform => _waveform;

    /// <summary>Setzt alle Regler auf die Werte des Presets zurück.</summary>
    public IRelayCommand ResetCommand { get; }

    /// <summary>Wert eines Reglers im Preset.</summary>
    public double PresetValue(string macroIdentifier)
    {
        TrackDefinition presetOnly = new()
        {
            InstrumentKind = TrackDefinition.InstrumentKind,
            PresetIdentifier = TrackDefinition.PresetIdentifier,
            InstrumentData = TrackDefinition.InstrumentData,
        };
        return InstrumentMacros.CurrentValue(presetOnly, macroIdentifier);
    }

    /// <summary>Öffnet das Instrument-Fenster der Spur (vom Hauptfenster gesetzt).</summary>
    public IRelayCommand? OpenWindowCommand { get; set; }

    /// <summary>Die Bewegung eines Schnellreglers hat sich geändert (das Pad zeigt seine Achsen danach neu).</summary>
    internal event EventHandler? LiveMacrosChanged;

    /// <summary>
    /// Zeigt, wie Automation und Modulatoren die Schnellregler beim Abspielen bewegen (aus der Ansicht, etwa 30-mal je
    /// Sekunde): Jeder automatisierte Regler bekommt den Wert, den das Instrument gerade spielt.
    /// </summary>
    public void RefreshLiveMacros() => RefreshLiveMacros(global::AF.Mixer.ViewModels.Film.FilmClock.Now);

    internal void RefreshLiveMacros(long nowMilliseconds)
    {
        TrackRuntime runtime = _track.Runtime;
        bool hasBindings = runtime.MacroAutomations.Count > 0;
        bool isChanged = false;
        foreach (InstrumentMacroViewModel macro in Macros)
        {
            double? value = hasBindings && runtime.TryGetAppliedMacro(macro.Identifier, out double applied) ? applied : null;
            isChanged |= macro.UpdateLive(value, nowMilliseconds);
        }

        if (isChanged)
        {
            LiveMacrosChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Regler mit Drehknopf oder Schalter (ohne Auswahl-Regler); bei Plugins alle Parameter.</summary>
    public IEnumerable<InstrumentMacroViewModel> AllKnobMacros => Macros.Where(macro => !macro.IsChoice);

    /// <summary>Auswahl-Regler (Leslie, Perkussion …).</summary>
    public IEnumerable<InstrumentMacroViewModel> ChoiceMacros => Macros.Where(macro => macro.IsChoice);

    /// <summary>True, wenn das Instrument Auswahl-Regler hat.</summary>
    public bool HasChoiceMacros => Macros.Any(macro => macro.IsChoice);

    /// <summary>Gerade ist zum Vergleich das unveränderte Preset zu hören.</summary>
    public bool IsComparingWithPreset
    {
        get => _isComparingWithPreset;
        set => SetComparingWithPreset(value);
    }

    /// <summary>Vergleich mit dem Preset ist möglich (eingebautes Instrument mit geänderten Reglern).</summary>
    public bool CanCompareWithPreset => !IsPlugin && (TrackDefinition.InstrumentMacros.Count > 0 || IsEditedPreset || _isComparingWithPreset);

    /// <summary>Werks-Preset, das im Instrument-Editor verändert wurde (eigene Klangdaten auf Basis eines Presets).</summary>
    public bool IsEditedPreset => TrackDefinition.InstrumentKind switch
    {
        InstrumentKind.FmSynth => TrackDefinition.InstrumentData.StartsWith(Dsp.Instruments.Fm.FmPatchSerializer.Prefix, StringComparison.Ordinal)
            && Dsp.Instruments.Fm.FmPresets.FindPatch(TrackDefinition.PresetIdentifier) is not null,
        InstrumentKind.MonoSynth => TrackDefinition.InstrumentData.StartsWith(Dsp.Instruments.MonoSynth.MonoSynthSerializer.Prefix, StringComparison.Ordinal)
            && Dsp.Instruments.MonoSynth.MonoSynthPresets.FindByIdentifier(TrackDefinition.PresetIdentifier) is not null,
        InstrumentKind.Organ => TrackDefinition.InstrumentData.StartsWith(Dsp.Instruments.Organ.OrganSerializer.Prefix, StringComparison.Ordinal)
            && Dsp.Instruments.Organ.OrganPresets.FindByIdentifier(TrackDefinition.PresetIdentifier) is not null,
        InstrumentKind.Keys => TrackDefinition.InstrumentData.StartsWith(Dsp.Instruments.Keys.KeysSerializer.Prefix, StringComparison.Ordinal)
            && Dsp.Instruments.Keys.AfKeysPresets.FindByIdentifier(TrackDefinition.PresetIdentifier) is not null,
        InstrumentKind.Wavetable => TrackDefinition.InstrumentData.StartsWith(Dsp.Instruments.Wave.WaveSerializer.Prefix, StringComparison.Ordinal)
            && Dsp.Instruments.Wave.WavePresets.FindByIdentifier(TrackDefinition.PresetIdentifier) is not null,
        InstrumentKind.Poly => TrackDefinition.InstrumentData.StartsWith(Dsp.Instruments.Poly.PolySerializer.Prefix, StringComparison.Ordinal)
            && Dsp.Instruments.Poly.PolyPresets.FindByIdentifier(TrackDefinition.PresetIdentifier) is not null,
        InstrumentKind.Supersaw => TrackDefinition.InstrumentData.StartsWith(Dsp.Instruments.Saw.SawSerializer.Prefix, StringComparison.Ordinal)
            && Dsp.Instruments.Saw.SawPresets.FindByIdentifier(TrackDefinition.PresetIdentifier) is not null,
        InstrumentKind.Rack => TrackDefinition.InstrumentData.StartsWith(Dsp.Instruments.Rack.RackSerializer.Prefix, StringComparison.Ordinal)
            && Dsp.Instruments.Rack.RackPresets.FindByIdentifier(TrackDefinition.PresetIdentifier) is not null,
        InstrumentKind.Swarm => TrackDefinition.InstrumentData.StartsWith(Dsp.Instruments.Swarm.SwarmSerializer.Prefix, StringComparison.Ordinal)
            && Dsp.Instruments.Swarm.SwarmPresets.FindByIdentifier(TrackDefinition.PresetIdentifier) is not null,
        InstrumentKind.Materia => TrackDefinition.InstrumentData.StartsWith(Dsp.Instruments.Materia.MateriaSerializer.Prefix, StringComparison.Ordinal)
            && Dsp.Instruments.Materia.MateriaPresets.FindByIdentifier(TrackDefinition.PresetIdentifier) is not null,
        InstrumentKind.Vector => TrackDefinition.InstrumentData.StartsWith(Dsp.Instruments.Vectors.VectorSerializer.Prefix, StringComparison.Ordinal)
            && Dsp.Instruments.Vectors.VectorPresets.FindByIdentifier(TrackDefinition.PresetIdentifier) is not null,
        InstrumentKind.Nebula => TrackDefinition.InstrumentData.StartsWith(Dsp.Instruments.Nebula.NebulaSerializer.Prefix, StringComparison.Ordinal)
            && Dsp.Instruments.Nebula.NebulaPresets.FindByIdentifier(TrackDefinition.PresetIdentifier) is not null,
        InstrumentKind.Prisma => TrackDefinition.InstrumentData.StartsWith(Dsp.Instruments.Prisma.PrismaSerializer.Prefix, StringComparison.Ordinal)
            && Dsp.Instruments.Prisma.PrismaPresets.FindByIdentifier(TrackDefinition.PresetIdentifier) is not null,
        InstrumentKind.Pads => TrackDefinition.InstrumentData.StartsWith(Dsp.Instruments.Pads.PadsSerializer.Prefix, StringComparison.Ordinal)
            && Dsp.Instruments.Pads.PadsKits.FindByIdentifier(TrackDefinition.PresetIdentifier) is not null,
        InstrumentKind.Sampler => TrackDefinition.InstrumentData.StartsWith(Dsp.Instruments.Sampler.SamplerSerializer.Prefix, StringComparison.Ordinal)
            && string.IsNullOrEmpty(TrackDefinition.SoundFilePath)
            && (SamplerFactorySounds.FindByIdentifier(TrackDefinition.PresetIdentifier) is not null
                || Engine.Samples.VcslSounds.FindSamplerSound(TrackDefinition.PresetIdentifier) is not null),
        _ => false,
    };

    private bool _isComparingWithPreset;

    /// <summary>
    /// Schaltet den Vergleich: an = das Preset ohne Änderungen ist zu hören, aus = wieder der eigene Klang.
    /// Ändert nichts am Projekt und erzeugt keinen Rückgängig-Schritt.
    /// </summary>
    public void SetComparingWithPreset(bool isComparing)
    {
        isComparing &= CanCompareWithPreset;
        if (isComparing == _isComparingWithPreset)
        {
            return;
        }

        _isComparingWithPreset = isComparing;
        if (isComparing)
        {
            _playbackEngine.AuditionInstrumentParameters(_track.Runtime, new TrackDefinition
            {
                InstrumentKind = TrackDefinition.InstrumentKind,
                PresetIdentifier = TrackDefinition.PresetIdentifier,
                InstrumentData = IsEditedPreset ? string.Empty : TrackDefinition.InstrumentData,
            });
        }
        else
        {
            _playbackEngine.RefreshInstrumentMacros(_track.Runtime);
        }

        OnPropertyChanged(nameof(IsComparingWithPreset));
        OnPropertyChanged(nameof(CanCompareWithPreset));
    }

    /// <summary>Ändert einen Regler (Rückgängig-Schritt, live hörbar).</summary>
    public void ChangeMacro(string macroIdentifier, double newValue)
    {
        SetComparingWithPreset(false);
        double? valueBefore = TrackDefinition.InstrumentMacros.TryGetValue(macroIdentifier, out double storedValue) ? storedValue : null;
        TrackDefinition.InstrumentMacros[macroIdentifier] = newValue;
        ApplyToEngine();
        _undoHistory.Record(new InstrumentMacroEdit(TrackDefinition, macroIdentifier, valueBefore, newValue, ApplyToEngine));
    }

    /// <summary>Klangdaten der Spur wurden geändert (Instrument-Editor): neu in die Engine laden.</summary>
    public void RefreshEngine() => ApplyToEngine();

    /// <summary>Startet ein Klangbeispiel auf dem Instrument dieser Spur (Instrument-Fenster).</summary>
    public void StartDemo(MidiClipDefinition clip, double beatsPerMinute) => _playbackEngine.StartDemo(_track.Runtime, clip, beatsPerMinute);

    /// <summary>Hält das Klangbeispiel dieser Spur an.</summary>
    public void StopDemo() => _playbackEngine.StopDemo(_track.Runtime);

    /// <summary>Das laufende Klangbeispiel dieser Spur (null: keines).</summary>
    public MidiClipDefinition? ActiveDemoClip => _track.Runtime.Demo.ActiveClip;

    /// <summary>Stelle im Durchgang des laufenden Klangbeispiels 0 … 1.</summary>
    public double DemoProgress => _playbackEngine.DemoProgress(_track.Runtime);

    /// <summary>Spielt vorübergehend einen anderen Klang (Solo eines Operators); <see cref="RefreshEngine"/> beendet es.</summary>
    public void AuditionSound(string instrumentData)
    {
        _playbackEngine.AuditionInstrumentParameters(_track.Runtime, new TrackDefinition
        {
            InstrumentKind = TrackDefinition.InstrumentKind,
            PresetIdentifier = TrackDefinition.PresetIdentifier,
            InstrumentData = instrumentData,
            InstrumentMacros = new Dictionary<string, double>(TrackDefinition.InstrumentMacros),
        });
    }

    /// <summary>Holt die Wellenform aus der Engine (einmal pro Bild, wenn sichtbar).</summary>
    public void RefreshWaveform()
    {
        int copiedCount = _track.Runtime.InstrumentNode.OutputTap.CopyLatest(_tapBuffer);
        if (copiedCount <= 0)
        {
            return;
        }

        double[] newWaveform = new double[WaveformPointCount];
        int samplesPerPoint = Math.Max(1, copiedCount / WaveformPointCount);
        for (int pointIndex = 0; pointIndex < WaveformPointCount; pointIndex++)
        {
            int sampleIndex = Math.Min(copiedCount - 1, pointIndex * samplesPerPoint);
            newWaveform[pointIndex] = Math.Clamp(_tapBuffer[sampleIndex] * 1.6, -1.0, 1.0);
        }

        _waveform = newWaveform;
        OnPropertyChanged(nameof(Waveform));
    }

    /// <summary>Aktualisiert Texte nach einem Sprachwechsel.</summary>
    public void RefreshLocalization()
    {
        OnPropertyChanged(nameof(InstrumentName));
        OnPropertyChanged(nameof(PresetName));
        foreach (InstrumentMacroViewModel macro in Macros)
        {
            macro.Refresh();
        }
    }

    private void ResetAllMacros()
    {
        SetComparingWithPreset(false);
        foreach (string macroIdentifier in TrackDefinition.InstrumentMacros.Keys.ToList())
        {
            double valueBefore = TrackDefinition.InstrumentMacros[macroIdentifier];
            TrackDefinition.InstrumentMacros.Remove(macroIdentifier);
            _undoHistory.Record(new InstrumentMacroEdit(TrackDefinition, macroIdentifier, valueBefore, null, ApplyToEngine));
        }

        ApplyToEngine();
    }

    private void ApplyToEngine()
    {
        if (_isComparingWithPreset)
        {
            // Rückgängig/Wiederholen während des Vergleichs: wieder den eigenen Klang zeigen.
            _isComparingWithPreset = false;
            OnPropertyChanged(nameof(IsComparingWithPreset));
        }

        _playbackEngine.RefreshInstrumentMacros(_track.Runtime);
        if (_track.Runtime.MacroAutomations.Count > 0)
        {
            // Automation/LFO rechnen vom neuen Reglerwert aus.
            _playbackEngine.RefreshAutomation();
        }

        foreach (InstrumentMacroViewModel macro in Macros)
        {
            macro.Refresh();
        }

        ResetCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanCompareWithPreset));
        OnPropertyChanged(nameof(IsEditedPreset));
    }

    private void RebuildMacros()
    {
        _isComparingWithPreset = false;
        _macroIndexByIdentifier = null;
        Macros.Clear();
        foreach (EffectParameterInfo macroInfo in InstrumentMacros.ForTrack(TrackDefinition))
        {
            Macros.Add(new InstrumentMacroViewModel(this, macroInfo));
        }

        OnPropertyChanged(nameof(KnobMacros));
        OnPropertyChanged(nameof(AllKnobMacros));
        OnPropertyChanged(nameof(ChoiceMacros));
        OnPropertyChanged(nameof(HasChoiceMacros));
        OnPropertyChanged(nameof(IsComparingWithPreset));
        OnPropertyChanged(nameof(CanCompareWithPreset));
        OnPropertyChanged(nameof(IsPlugin));
        OnPropertyChanged(nameof(HasManyMacros));
        OnPropertyChanged(nameof(HiddenMacroText));
        OnPropertyChanged(nameof(InstrumentName));
        OnPropertyChanged(nameof(PresetName));
        OnPropertyChanged(nameof(SoundMenu));
        ResetCommand.NotifyCanExecuteChanged();
    }
}
