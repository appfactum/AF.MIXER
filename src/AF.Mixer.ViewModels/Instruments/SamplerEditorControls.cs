using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Dsp.Sampling;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Eine Möglichkeit einer Auswahl im AF Sampler (Spielweise, Schleife, Anschlag, Füllen) als Knopf.</summary>
public sealed class SamplerChoiceViewModel : ObservableObject
{
    private readonly SamplerEditorViewModel _owner;
    private readonly string _labelKey;
    private readonly Func<bool> _isSelected;
    private readonly Action _select;

    internal SamplerChoiceViewModel(SamplerEditorViewModel owner, string labelKey, Func<bool> isSelected, Action select, string helpKey = "")
    {
        _owner = owner;
        _labelKey = labelKey;
        _isSelected = isSelected;
        _select = select;
        HelpKey = helpKey;
        SelectCommand = new RelayCommand(() => IsSelected = true);
    }

    /// <summary>Name.</summary>
    public string Name => _owner.Text(_labelKey);

    /// <summary>Hilfe-Schlüssel.</summary>
    public string HelpKey { get; }

    /// <summary>Gewählt (zum Binden an Optionsfelder).</summary>
    public bool IsSelected
    {
        get => _isSelected();
        set
        {
            if (value && !_isSelected())
            {
                _select();
            }

            OnPropertyChanged();
        }
    }

    /// <summary>Wählt diese Möglichkeit.</summary>
    public IRelayCommand SelectCommand { get; }

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Eine der vier Ablageflächen beim Hineinziehen von Samples.</summary>
public sealed class SamplerDropAreaViewModel : ObservableObject
{
    private readonly SamplerEditorViewModel _owner;
    private readonly string _titleKey;

    internal SamplerDropAreaViewModel(SamplerEditorViewModel owner, SamplerDropKind kind, string titleKey)
    {
        _owner = owner;
        Kind = kind;
        _titleKey = titleKey;
    }

    /// <summary>Art der Ablage.</summary>
    public SamplerDropKind Kind { get; }

    /// <summary>„Über Tasten verteilen“.</summary>
    public string Title => _owner.Text(_titleKey);

    /// <summary>„Grundton je Datei erkennen, Zonen bis zum Nachbarn füllen: mittig“.</summary>
    public string Description => _owner.DropAreaText(Kind);

    /// <summary>Hat die Auswahl „mittig, nach oben, nach unten“.</summary>
    public bool HasFillChoice => Kind is SamplerDropKind.Spread or SamplerDropKind.FromFileNames;

    /// <summary>Hilfe-Schlüssel.</summary>
    public string HelpKey => Kind switch
    {
        SamplerDropKind.OnKey => "Help_Sampler_DropOnKey",
        SamplerDropKind.Spread => "Help_Sampler_DropSpread",
        SamplerDropKind.Chromatic => "Help_Sampler_DropChromatic",
        _ => "Help_Sampler_DropFromFileNames",
    };

    /// <summary>Dateien hier ablegen.</summary>
    public Task DropAsync(IReadOnlyList<string> paths) => _owner.DropFilesAsync(paths, Kind);

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Eine Zone im Raster Taste × Anschlag.</summary>
public sealed class SamplerZoneCellViewModel : ObservableObject
{
    private readonly SamplerEditorViewModel _owner;
    private bool _isSelected;

    internal SamplerZoneCellViewModel(SamplerEditorViewModel owner, int index, int lowKey, int highKey, int lowVelocity, int highVelocity, int rootKey, string name, string colorKey, SampleTrigger trigger, bool isReadOnly)
    {
        _owner = owner;
        Index = index;
        LowKey = lowKey;
        HighKey = highKey;
        LowVelocity = lowVelocity;
        HighVelocity = highVelocity;
        RootKey = rootKey;
        Name = name;
        ColorKey = colorKey;
        Trigger = trigger;
        IsReadOnly = isReadOnly;
        SelectCommand = new RelayCommand(() => owner.SelectedZoneIndex = index);
    }

    /// <summary>Platz in der Liste der Zonen.</summary>
    public int Index { get; }

    /// <summary>Tiefste Taste.</summary>
    public int LowKey { get; }

    /// <summary>Höchste Taste.</summary>
    public int HighKey { get; }

    /// <summary>Kleinster Anschlag.</summary>
    public int LowVelocity { get; }

    /// <summary>Größter Anschlag.</summary>
    public int HighVelocity { get; }

    /// <summary>Grundton.</summary>
    public int RootKey { get; }

    /// <summary>Name (Datei bzw. Sample der Bibliothek).</summary>
    public string Name { get; }

    /// <summary>Farbe (Spurfarbe je Grundton).</summary>
    public string ColorKey { get; }

    /// <summary>Beim Anschlag oder beim Loslassen.</summary>
    public SampleTrigger Trigger { get; }

    /// <summary>Zone einer Bibliothek (nur ansehen).</summary>
    public bool IsReadOnly { get; }

    /// <summary>Beschriftung im Raster („C3 mf“, „C3 ↑“ beim Loslassen).</summary>
    public string Label => SamplerEditorViewModel.NoteName(RootKey) + (Trigger == SampleTrigger.Release ? " ↑" : string.Empty);

    /// <summary>Kurzinfo („Klavier_C3_mf · A2–D3 · 61–100“).</summary>
    public string ToolTip => string.Format(_owner.Culture, "{0} · {1}–{2} · {3}–{4}", Name, SamplerEditorViewModel.NoteName(LowKey), SamplerEditorViewModel.NoteName(HighKey), LowVelocity, HighVelocity);

    /// <summary>Gewählt.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        internal set => SetProperty(ref _isSelected, value);
    }

    /// <summary>Wählt die Zone.</summary>
    public IRelayCommand SelectCommand { get; }
}

/// <summary>Ein Stem des Songs bzw. des gewählten Chops zum Ein- und Ausschalten (Umschalt+Klick: allein hören).</summary>
public sealed class SamplerStemToggleViewModel : ObservableObject
{
    private readonly SamplerEditorViewModel _owner;
    private readonly string _labelKey;
    private readonly bool _isChop;

    internal SamplerStemToggleViewModel(SamplerEditorViewModel owner, SamplerStem stem, string labelKey, string colorKey, bool isChop = false)
    {
        _owner = owner;
        Stem = stem;
        _labelKey = labelKey;
        ColorKey = colorKey;
        _isChop = isChop;
        SoloCommand = new RelayCommand(() =>
        {
            if (isChop)
            {
                owner.SoloChopStem(stem);
            }
            else
            {
                owner.SoloSongStem(stem);
            }
        });
    }

    /// <summary>Stem.</summary>
    public SamplerStem Stem { get; }

    /// <summary>„Gesang“.</summary>
    public string Name => _owner.Text(_labelKey);

    /// <summary>Farbe des Stems.</summary>
    public string ColorKey { get; }

    /// <summary>Eingeschaltet.</summary>
    public bool IsOn
    {
        get => _isChop ? _owner.SelectedChop is { } chop && SamplerStems.IsOn(chop.StemMask, Stem) : SamplerStems.IsOn(_owner.Sound.Song.StemMask, Stem);
        set
        {
            if (_isChop)
            {
                _owner.SetChopStem(Stem, value);
            }
            else
            {
                _owner.SetSongStem(Stem, value);
            }
        }
    }

    /// <summary>Für den ganzen Song ausgeschaltet (beim Chop: wirkt nicht, solange der Song ihn ausschaltet).</summary>
    public bool IsOffForSong => _isChop && !SamplerStems.IsOn(_owner.Sound.Song.StemMask, Stem);

    /// <summary>Nur dieser Stem (bzw. wieder alle).</summary>
    public IRelayCommand SoloCommand { get; }

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>
/// Ein Regler des gewählten Chops (Tonart, Tempo, Pegel, Filter, Resonanz, Attack, Release): Stellung 0 … 1, die Umrechnung
/// in den Wert liegt beim Editor. Gesperrt bei leerem Pad.
/// </summary>
public sealed class SamplerKnobViewModel : ObservableObject
{
    private readonly SamplerEditorViewModel _owner;
    private readonly Func<SamplerChopSettings, double> _read;
    private readonly Action<SamplerChopSettings, double> _write;
    private readonly Func<SamplerChopSettings, string> _format;

    internal SamplerKnobViewModel(SamplerEditorViewModel owner, string labelKey, string helpKey, bool isBipolar, Func<SamplerChopSettings, double> read, Action<SamplerChopSettings, double> write, Func<SamplerChopSettings, string> format, double defaultPosition)
    {
        _owner = owner;
        LabelKey = labelKey;
        HelpKey = helpKey;
        IsBipolar = isBipolar;
        _read = read;
        _write = write;
        _format = format;
        DefaultPosition = defaultPosition;
    }

    /// <summary>Schlüssel der Beschriftung.</summary>
    public string LabelKey { get; }

    /// <summary>Beschriftung.</summary>
    public string Label => _owner.Text(LabelKey);

    /// <summary>Hilfe-Schlüssel.</summary>
    public string HelpKey { get; }

    /// <summary>Bogen ab der Mitte.</summary>
    public bool IsBipolar { get; }

    /// <summary>Stellung bei Doppelklick.</summary>
    public double DefaultPosition { get; }

    /// <summary>Stellung 0 … 1.</summary>
    public double Position
    {
        get => _owner.SelectedChop is { } chop ? Math.Clamp(_read(chop), 0.0, 1.0) : DefaultPosition;
        set => _owner.ChangeChopKnob(this, chop => _write(chop, Math.Clamp(value, 0.0, 1.0)));
    }

    /// <summary>Wert als Text („+3 HT“, „8,4 kHz“).</summary>
    public string ValueText => _owner.SelectedChop is { } chop ? _format(chop) : "—";

    /// <summary>Ohne Chop gesperrt.</summary>
    public bool IsEnabled => _owner.HasSelectedChop;

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Ein Pad der Art Chops (1 … 32): Nummer, Taste, Lage und Länge im Song, Farbe, Stems, Aufleuchten.</summary>
public sealed class SamplerChopPadViewModel : ObservableObject
{
    private readonly SamplerEditorViewModel _owner;
    private bool _isFlashing;

    internal SamplerChopPadViewModel(SamplerEditorViewModel owner, int index)
    {
        _owner = owner;
        Index = index;
        PlayCommand = new RelayCommand<double>(velocity => owner.PlayChop(index, velocity));
        ReleaseCommand = new RelayCommand(owner.ReleaseNote);
        ClearCommand = new RelayCommand(() => owner.ClearChop(index), () => HasChop);
        SelectCommand = new RelayCommand(() => owner.SelectedChopIndex = index);
    }

    /// <summary>Platz 0 … 31.</summary>
    public int Index { get; }

    /// <summary>Nummer 1 … 32.</summary>
    public int Number => Index + 1;

    /// <summary>Das Pad hat einen Chop.</summary>
    public bool HasChop => _owner.ChopAt(Index) is not null;

    /// <summary>Taste („E1“).</summary>
    public string NoteText => SamplerEditorViewModel.NoteName(_owner.ChopKey(Index));

    /// <summary>„Takt 17.1“.</summary>
    public string PositionText => _owner.ChopAt(Index) is { } chop ? _owner.PositionText(chop.Start) : string.Empty;

    /// <summary>„1 Schlag“.</summary>
    public string LengthText => _owner.ChopAt(Index) is { } chop ? _owner.LengthText(chop.End - chop.Start) : string.Empty;

    /// <summary>Cue-Farbe.</summary>
    public string ColorKey => SamplerEditorViewModel.ChopColorKey(Index);

    /// <summary>Anfang im Song 0 … 1.</summary>
    public double StartFraction => _owner.ChopStartFraction(Index);

    /// <summary>Ende im Song 0 … 1.</summary>
    public double EndFraction => _owner.ChopEndFraction(Index);

    /// <summary>Gesang an.</summary>
    public bool HasVocals => HasStem(SamplerStem.Vocals);

    /// <summary>Melodie an.</summary>
    public bool HasMelody => HasStem(SamplerStem.Melody);

    /// <summary>Bass an.</summary>
    public bool HasBass => HasStem(SamplerStem.Bass);

    /// <summary>Drums an.</summary>
    public bool HasDrums => HasStem(SamplerStem.Drums);

    /// <summary>Gewählt.</summary>
    public bool IsSelected => _owner.SelectedChopIndex == Index;

    /// <summary>Liegt zusätzlich chromatisch auf den Tasten.</summary>
    public bool IsKeyboardMode => HasChop && _owner.Sound.KeyboardModeChop == Index;

    /// <summary>Wurde gerade angeschlagen.</summary>
    public bool IsFlashing
    {
        get => _isFlashing;
        private set => SetProperty(ref _isFlashing, value);
    }

    /// <summary>„Pad 5, Takt 17.1“.</summary>
    public string AccessibleName => HasChop
        ? string.Format(_owner.Culture, _owner.Text("Sampler_PadName"), Number, PositionText)
        : string.Format(_owner.Culture, _owner.Text("Sampler_PadEmptyName"), Number);

    /// <summary>Spielt den Chop (Parameter: Anschlag 0 … 1).</summary>
    public IRelayCommand<double> PlayCommand { get; }

    /// <summary>Lässt los.</summary>
    public IRelayCommand ReleaseCommand { get; }

    /// <summary>Leert das Pad.</summary>
    public IRelayCommand ClearCommand { get; }

    /// <summary>Wählt das Pad.</summary>
    public IRelayCommand SelectCommand { get; }

    internal void UpdateFlash(bool isHit)
    {
        if (isHit || _isFlashing)
        {
            IsFlashing = isHit;
        }
    }

    internal void Refresh()
    {
        OnPropertyChanged(string.Empty);
        ClearCommand.NotifyCanExecuteChanged();
    }

    private bool HasStem(SamplerStem stem) => _owner.ChopAt(Index) is { } chop && SamplerStems.IsOn(chop.StemMask & _owner.Sound.Song.StemMask, stem);
}
