using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Dsp.Instruments.Sampler;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Ab welcher Stufe ein Regler der Seite Klang zu sehen ist.</summary>
public enum SamplerControlLevel
{
    /// <summary>Auf allen Stufen.</summary>
    Beginner,

    /// <summary>Ab Standard.</summary>
    Standard,

    /// <summary>Nur Experte.</summary>
    Expert,
}

/// <summary>
/// Ein Regler der Seite Klang bzw. eines Effekts: Stellung 0 … 1 für den Drehregler, die Umrechnung in den Wert (linear,
/// logarithmisch, gestuft) liegt hier, Lesen und Schreiben beim Editor (ein Rückgängig-Schritt je Ziehen).
/// </summary>
public sealed class SamplerValueKnobViewModel : ObservableObject
{
    private readonly SamplerEditorViewModel _owner;
    private readonly string _mergeKey;
    private readonly Func<SamplerParameters, double> _read;
    private readonly Action<SamplerParameters, double> _write;
    private readonly Func<double, double> _toPosition;
    private readonly Func<double, double> _fromPosition;
    private readonly Func<double, string> _format;
    private readonly Func<SamplerParameters, bool>? _isEnabled;
    private readonly string? _label;

    internal SamplerValueKnobViewModel(
        SamplerEditorViewModel owner,
        string labelKey,
        string helpKey,
        string mergeKey,
        Func<SamplerParameters, double> read,
        Action<SamplerParameters, double> write,
        (Func<double, double> ToPosition, Func<double, double> FromPosition) scale,
        Func<double, string> format,
        double defaultValue,
        bool isBipolar = false,
        SamplerControlLevel level = SamplerControlLevel.Standard,
        Func<SamplerParameters, bool>? isEnabled = null,
        string? label = null)
    {
        _owner = owner;
        LabelKey = labelKey;
        HelpKey = helpKey;
        _mergeKey = mergeKey;
        _read = read;
        _write = write;
        (_toPosition, _fromPosition) = scale;
        _format = format;
        DefaultValue = defaultValue;
        IsBipolar = isBipolar;
        Level = level;
        _isEnabled = isEnabled;
        _label = label;
    }

    /// <summary>Schlüssel der Beschriftung.</summary>
    public string LabelKey { get; }

    /// <summary>Beschriftung.</summary>
    public string Label => _label ?? _owner.Text(LabelKey);

    /// <summary>Hilfe-Schlüssel.</summary>
    public string HelpKey { get; }

    /// <summary>Bogen ab der Mitte.</summary>
    public bool IsBipolar { get; }

    /// <summary>Stufe, ab der der Regler zu sehen ist.</summary>
    public SamplerControlLevel Level { get; }

    /// <summary>Wert bei Doppelklick.</summary>
    public double DefaultValue { get; }

    /// <summary>Stellung bei Doppelklick.</summary>
    public double DefaultPosition => Math.Clamp(_toPosition(DefaultValue), 0.0, 1.0);

    /// <summary>Wert.</summary>
    public double Value => _read(_owner.Sound);

    /// <summary>Stellung 0 … 1.</summary>
    public double Position
    {
        get => Math.Clamp(_toPosition(Value), 0.0, 1.0);
        set => _owner.ChangeSound(_mergeKey, sound => _write(sound, _fromPosition(Math.Clamp(value, 0.0, 1.0))));
    }

    /// <summary>Wert als Text.</summary>
    public string ValueText => _format(Value);

    /// <summary>Wirkt gerade (sonst gedimmt, z. B. Filterregler bei Filter aus).</summary>
    public bool IsEnabled => _isEnabled?.Invoke(_owner.Sound) ?? true;

    /// <summary>In der gewählten Stufe zu sehen.</summary>
    public bool IsVisible => Level switch
    {
        SamplerControlLevel.Beginner => true,
        SamplerControlLevel.Standard => !_owner.IsBeginner,
        _ => _owner.IsExpert,
    };

    /// <summary>Lineare Skala.</summary>
    public static (Func<double, double>, Func<double, double>) Linear(double minimum, double maximum, double step = 0.0) => (
        value => (value - minimum) / (maximum - minimum),
        position => Round(minimum + (position * (maximum - minimum)), step));

    /// <summary>Quadratische Skala ab 0 (Zeiten: fein bei kurzen Werten).</summary>
    public static (Func<double, double>, Func<double, double>) Squared(double maximum, double step = 0.0) => (
        value => Math.Sqrt(Math.Max(0.0, value) / maximum),
        position => Round(position * position * maximum, step));

    /// <summary>Logarithmische Skala (Frequenzen, Zeiten ab einem kleinsten Wert).</summary>
    public static (Func<double, double>, Func<double, double>) Logarithmic(double minimum, double maximum, double step = 0.0) => (
        value => Math.Log(Math.Max(minimum, value) / minimum) / Math.Log(maximum / minimum),
        position => Round(minimum * Math.Pow(maximum / minimum, position), step));

    internal void Refresh() => OnPropertyChanged(string.Empty);

    private static double Round(double value, double step) => step > 0.0 ? Math.Round(value / step) * step : value;
}

/// <summary>Ein Modul im Signalweg der Seite Klang: Name, Kurzinfo, seine Regler und Auswahlen im Detailfeld.</summary>
public sealed class SamplerToneModuleViewModel : ObservableObject
{
    private readonly SamplerEditorViewModel _owner;
    private readonly string _titleKey;
    private readonly Func<string> _summary;

    internal SamplerToneModuleViewModel(SamplerEditorViewModel owner, string id, string titleKey, string helpKey, Func<string> summary, IReadOnlyList<SamplerValueKnobViewModel> knobs, IReadOnlyList<SamplerChoiceViewModel>? choices = null, string noteKey = "")
    {
        _owner = owner;
        Id = id;
        _titleKey = titleKey;
        HelpKey = helpKey;
        _summary = summary;
        Knobs = knobs;
        Choices = choices ?? [];
        NoteKey = noteKey;
        SelectCommand = new RelayCommand(() => owner.SelectedModuleId = id);
    }

    /// <summary>Kennung.</summary>
    public string Id { get; }

    /// <summary>„Filter“.</summary>
    public string Title => _owner.Text(_titleKey);

    /// <summary>Hilfe-Schlüssel.</summary>
    public string HelpKey { get; }

    /// <summary>„Tiefpass · 2,4 kHz“.</summary>
    public string Summary => _summary();

    /// <summary>Regler des Moduls.</summary>
    public IReadOnlyList<SamplerValueKnobViewModel> Knobs { get; }

    /// <summary>Die in dieser Stufe gezeigten Regler.</summary>
    public IReadOnlyList<SamplerValueKnobViewModel> VisibleKnobs => _visibleKnobs.Get(Knobs.Where(knob => knob.IsVisible));

    private readonly StableList<SamplerValueKnobViewModel> _visibleKnobs = new();

    /// <summary>Auswahl (Filterart).</summary>
    public IReadOnlyList<SamplerChoiceViewModel> Choices { get; }

    /// <summary>Es gibt eine Auswahl.</summary>
    public bool HasChoices => Choices.Count > 0;

    /// <summary>Schlüssel eines Hinweises unter den Reglern (leer = keiner).</summary>
    public string NoteKey { get; }

    /// <summary>Hinweis.</summary>
    public string Note => NoteKey.Length > 0 ? _owner.Text(NoteKey) : string.Empty;

    /// <summary>Es gibt einen Hinweis.</summary>
    public bool HasNote => NoteKey.Length > 0;

    /// <summary>Gewählt (zeigt das Detailfeld).</summary>
    public bool IsSelected => _owner.SelectedModuleId == Id;

    /// <summary>Wählt das Modul.</summary>
    public IRelayCommand SelectCommand { get; }

    internal void Refresh()
    {
        foreach (SamplerValueKnobViewModel knob in Knobs)
        {
            knob.Refresh();
        }

        foreach (SamplerChoiceViewModel choice in Choices)
        {
            choice.Refresh();
        }

        OnPropertyChanged(string.Empty);
    }
}

/// <summary>Ein Platz der Modulation: Quelle, Ziel, Stärke.</summary>
public sealed class SamplerModSlotViewModel : ObservableObject
{
    private static readonly SamplerModSource[] Sources = [SamplerModSource.None, SamplerModSource.Velocity, SamplerModSource.Random, SamplerModSource.Envelope, SamplerModSource.Lfo, SamplerModSource.ModWheel];
    private static readonly SamplerModTarget[] Targets = [SamplerModTarget.Pitch, SamplerModTarget.Cutoff, SamplerModTarget.Resonance, SamplerModTarget.Level, SamplerModTarget.Pan, SamplerModTarget.Drive];
    private readonly SamplerEditorViewModel _owner;

    internal SamplerModSlotViewModel(SamplerEditorViewModel owner, int index)
    {
        _owner = owner;
        Index = index;
        SourceNames = [.. Sources.Select(source => owner.Text("Sampler_ModSource" + source))];
        TargetNames = [.. Targets.Select(target => owner.Text("Sampler_ModTarget" + target))];
        Amount = new SamplerValueKnobViewModel(owner, "Sampler_ModAmount", "Help_Sampler_ModAmount", "mod" + index.ToString(CultureInfo.InvariantCulture) + ".amount",
            sound => Slot(sound)?.Amount ?? 0.0,
            (sound, value) => sound.Tone.EnsureSlot(index).Amount = Math.Abs(value) < 0.01 ? 0.0 : value,
            SamplerValueKnobViewModel.Linear(-1.0, 1.0, 0.01),
            value => string.Format(owner.Culture, "{0:+0;−0;0} %", value * 100.0),
            0.0, isBipolar: true, SamplerControlLevel.Beginner, sound => Slot(sound) is { Source: not SamplerModSource.None });
        RemoveCommand = new RelayCommand(Remove, () => IsUsed);
    }

    /// <summary>Platz 0 … 7.</summary>
    public int Index { get; }

    /// <summary>„1“ …</summary>
    public int Number => Index + 1;

    /// <summary>Namen der Quellen (zuerst „—“).</summary>
    public IReadOnlyList<string> SourceNames { get; }

    /// <summary>Namen der Ziele.</summary>
    public IReadOnlyList<string> TargetNames { get; }

    /// <summary>Gewählte Quelle.</summary>
    public int SourceIndex
    {
        get => Slot(_owner.Sound) is { } slot ? Math.Max(0, Array.IndexOf(Sources, slot.Source)) : 0;
        set
        {
            if (value < 0 || value == SourceIndex)
            {
                return;
            }

            SamplerModSource source = Sources[Math.Clamp(value, 0, Sources.Length - 1)];
            _owner.ChangeSound("mod" + Index.ToString(CultureInfo.InvariantCulture) + ".source", sound =>
            {
                SamplerModSlot slot = sound.Tone.EnsureSlot(Index);
                slot.Source = source;
                if (source != SamplerModSource.None && Math.Abs(slot.Amount) < 1e-6)
                {
                    slot.Amount = 0.5;
                }
            });
        }
    }

    /// <summary>Gewähltes Ziel.</summary>
    public int TargetIndex
    {
        get => Slot(_owner.Sound) is { } slot ? Math.Max(0, Array.IndexOf(Targets, slot.Target)) : 1;
        set
        {
            if (value < 0 || value == TargetIndex)
            {
                return;
            }

            SamplerModTarget target = Targets[Math.Clamp(value, 0, Targets.Length - 1)];
            _owner.ChangeSound("mod" + Index.ToString(CultureInfo.InvariantCulture) + ".target", sound => sound.Tone.EnsureSlot(Index).Target = target);
        }
    }

    /// <summary>Stärke.</summary>
    public SamplerValueKnobViewModel Amount { get; }

    /// <summary>Der Platz ist belegt.</summary>
    public bool IsUsed => Slot(_owner.Sound) is { Source: not SamplerModSource.None };

    /// <summary>Leert den Platz.</summary>
    public IRelayCommand RemoveCommand { get; }

    internal void Refresh()
    {
        Amount.Refresh();
        OnPropertyChanged(string.Empty);
        RemoveCommand.NotifyCanExecuteChanged();
    }

    private SamplerModSlot? Slot(SamplerParameters sound) => Index < sound.Tone.Slots.Count ? sound.Tone.Slots[Index] : null;

    private void Remove() => _owner.ChangeSoundStep("mod.remove", sound =>
    {
        if (Index < sound.Tone.Slots.Count)
        {
            sound.Tone.Slots[Index] = new SamplerModSlot();
        }
    });
}

/// <summary>Eine Morph-Ecke des X/Y-Pads: Name, füllen mit dem jetzigen Klang, leeren.</summary>
public sealed class SamplerMorphCornerViewModel : ObservableObject
{
    private readonly SamplerEditorViewModel _owner;

    internal SamplerMorphCornerViewModel(SamplerEditorViewModel owner, int index)
    {
        _owner = owner;
        Index = index;
        StoreCommand = new RelayCommand(() => owner.StoreMorphCorner(index));
        LoadCommand = new RelayCommand(() => owner.LoadMorphCorner(index), () => HasSound);
        ClearCommand = new RelayCommand(() => owner.ClearMorphCorner(index), () => HasSound);
    }

    /// <summary>0 links unten, 1 rechts unten, 2 links oben, 3 rechts oben.</summary>
    public int Index { get; }

    /// <summary>„Links oben“.</summary>
    public string Title => _owner.Text("Sampler_Corner" + Index.ToString(CultureInfo.InvariantCulture));

    /// <summary>Die Ecke hat einen Klang.</summary>
    public bool HasSound => _owner.Sound.Tone.MorphCorners[Index] is not null;

    /// <summary>Name des Klangs der Ecke („leer“).</summary>
    public string Name => _owner.Sound.Tone.MorphCorners[Index] is { } corner
        ? (corner.Name.Length > 0 ? corner.Name : _owner.Text("Sampler_CornerFilled"))
        : _owner.Text("Sampler_CornerEmpty");

    /// <summary>Füllt die Ecke mit dem jetzigen Klang.</summary>
    public IRelayCommand StoreCommand { get; }

    /// <summary>Holt den Klang der Ecke in die Regler (Morph aus), zum Bearbeiten und erneuten Übernehmen.</summary>
    public IRelayCommand LoadCommand { get; }

    /// <summary>Leert die Ecke.</summary>
    public IRelayCommand ClearCommand { get; }

    internal void Refresh()
    {
        OnPropertyChanged(string.Empty);
        LoadCommand.NotifyCanExecuteChanged();
        ClearCommand.NotifyCanExecuteChanged();
    }
}

/// <summary>Ein Effektplatz der Seite Effekte: Art, umgehen, Regler aus dem Effekt-Katalog.</summary>
public sealed class SamplerEffectSlotViewModel : ObservableObject
{
    private readonly SamplerEditorViewModel _owner;
    private IReadOnlyList<SamplerValueKnobViewModel> _knobs = [];
    private string _builtKind = string.Empty;

    internal SamplerEffectSlotViewModel(SamplerEditorViewModel owner, int index)
    {
        _owner = owner;
        Index = index;
        KindNames = [owner.Text("Sampler_EffectNone"), .. SamplerToneSettings.EffectKinds.Select(kind => EffectCatalog.Find(kind)?.Name.ForCulture(owner.Culture) ?? kind)];
    }

    /// <summary>Platz 0 … 2.</summary>
    public int Index { get; }

    /// <summary>„Effekt 1“.</summary>
    public string Title => string.Format(_owner.Culture, _owner.Text("Sampler_EffectTitle"), Index + 1);

    /// <summary>Namen der Arten (zuerst „—“).</summary>
    public IReadOnlyList<string> KindNames { get; }

    /// <summary>Gewählte Art (0 = keiner).</summary>
    public int SelectedKindIndex
    {
        get => Settings is { } settings ? SamplerToneSettings.EffectKinds.ToList().IndexOf(settings.Kind) + 1 : 0;
        set
        {
            int kindIndex = Math.Clamp(value, 0, SamplerToneSettings.EffectKinds.Count);
            if (value < 0 || kindIndex == SelectedKindIndex)
            {
                return;
            }

            _owner.ChangeSoundStep("fx.kind", sound =>
            {
                List<PadEffectSettings> effects = sound.Tone.Effects;
                if (kindIndex == 0)
                {
                    if (Index < effects.Count)
                    {
                        effects.RemoveAt(Index);
                    }

                    return;
                }

                PadEffectSettings effect = PadsMixing.Effect(SamplerToneSettings.EffectKinds[kindIndex - 1]);
                if (Index < effects.Count)
                {
                    effects[Index] = effect;
                }
                else
                {
                    effects.Add(effect);
                }
            });
        }
    }

    /// <summary>Ein Effekt ist eingesetzt.</summary>
    public bool HasEffect => Settings is not null;

    /// <summary>Der Platz kann einen Effekt bekommen (die Plätze davor sind belegt).</summary>
    public bool IsAvailable => Index <= _owner.Sound.Tone.Effects.Count;

    /// <summary>Umgangen.</summary>
    public bool IsBypassed
    {
        get => Settings?.IsBypassed == true;
        set => _owner.ChangeSound("fx" + Index.ToString(CultureInfo.InvariantCulture) + ".bypass", sound =>
        {
            if (Index < sound.Tone.Effects.Count)
            {
                sound.Tone.Effects[Index].IsBypassed = value;
            }
        });
    }

    /// <summary>Regler des Effekts.</summary>
    public IReadOnlyList<SamplerValueKnobViewModel> Knobs
    {
        get
        {
            string kind = Settings?.Kind ?? string.Empty;
            if (kind != _builtKind)
            {
                _builtKind = kind;
                _knobs = EffectCatalog.Find(kind) is { } info
                    ? [.. info.ResolveParameters().Where(parameter => parameter.Unit != ParameterUnit.Choice || parameter.Choices is { Count: > 0 }).Select(CreateKnob)]
                    : [];
            }

            return _knobs;
        }
    }

    private PadEffectSettings? Settings => Index < _owner.Sound.Tone.Effects.Count ? _owner.Sound.Tone.Effects[Index] : null;

    internal void Refresh()
    {
        foreach (SamplerValueKnobViewModel knob in _knobs)
        {
            knob.Refresh();
        }

        OnPropertyChanged(string.Empty);
    }

    private SamplerValueKnobViewModel CreateKnob(EffectParameterInfo info) => new(
        _owner,
        "fx:" + info.Identifier,
        "Help_Sampler_EffectParameter",
        "fx" + Index.ToString(CultureInfo.InvariantCulture) + "." + info.Identifier,
        sound => Index < sound.Tone.Effects.Count && sound.Tone.Effects[Index].Parameters.TryGetValue(info.Identifier, out double value) ? value : info.DefaultValue,
        (sound, value) =>
        {
            if (Index < sound.Tone.Effects.Count)
            {
                sound.Tone.Effects[Index].Parameters[info.Identifier] = info.Clamp(value);
            }
        },
        (info.ToNormalized, info.FromNormalized),
        value => info.Format(value, _owner.Culture),
        info.DefaultValue,
        level: SamplerControlLevel.Beginner,
        label: info.Name.ForCulture(_owner.Culture));
}
