using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Pads;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Ein Pad im Raster: Name, Note, Choke-Gruppe, Stumm/Solo, gewählt, leuchtet beim Anschlag.</summary>
public sealed class PadCellViewModel : ObservableObject
{
    private readonly PadsEditorViewModel _owner;
    private bool _isFlashing;
    private int _seenHits;

    internal PadCellViewModel(PadsEditorViewModel owner, int padIndex)
    {
        _owner = owner;
        PadIndex = padIndex;
        SelectCommand = new RelayCommand(() => owner.SelectedPadIndex = padIndex);
        PlayCommand = new RelayCommand<double>(relativeY => owner.PlayPad(padIndex, relativeY));
        ReleaseCommand = new RelayCommand(() => owner.ReleasePad(padIndex));
        ToggleMuteCommand = new RelayCommand(() => owner.ToggleMute(padIndex));
        ToggleSoloCommand = new RelayCommand(() => owner.ToggleSolo(padIndex));
        RenameCommand = new RelayCommand(() => owner.RenamePad(padIndex));
        ClearCommand = new RelayCommand(() => owner.ClearPad(padIndex), () => HasSound);
        SetChokeGroupCommand = new RelayCommand<int>(group => owner.SetChokeGroup(padIndex, group));
        RouteToBusCommand = new RelayCommand<int>(bus => owner.RouteToBus(padIndex, bus));
        ExportCommand = new RelayCommand(() => owner.ExportPad(padIndex), () => HasSound);
    }

    /// <summary>Nummer des Pads 0 … 63.</summary>
    public int PadIndex { get; }

    /// <summary>Name (bei leeren Pads der Name nach General MIDI oder „—“).</summary>
    public string Name
    {
        get
        {
            PadSettings pad = Pad;
            return pad.Name.Length > 0 ? pad.Name : PadsKits.GeneralMidiName(pad.NoteNumber) is { Length: > 0 } gm ? gm : "—";
        }
    }

    /// <summary>Note des Pads („C1“).</summary>
    public string NoteText => PadsEditorViewModel.NoteName(Pad.NoteNumber);

    /// <summary>Das Pad hat einen Klang.</summary>
    public bool HasSound => Pad.HasSound;

    /// <summary>Gewählt (gefüllt und fett, nicht nur farbig).</summary>
    public bool IsSelected => _owner.SelectedPadIndex == PadIndex;

    /// <summary>Choke-Gruppe als Kürzel („C1“, leer ohne).</summary>
    public string ChokeText => Pad.ChokeGroup > 0 ? "C" + Pad.ChokeGroup.ToString(CultureInfo.InvariantCulture) : string.Empty;

    /// <summary>Stumm.</summary>
    public bool IsMuted => Pad.IsMuted;

    /// <summary>Solo.</summary>
    public bool IsSoloed => Pad.IsSoloed;

    /// <summary>Gehört zur Choke-Gruppe des gewählten Pads (leuchtet im Raster mit).</summary>
    public bool IsChokePartner => !IsSelected && Pad.ChokeGroup > 0 && Pad.ChokeGroup == _owner.SelectedPad.ChokeGroup;

    /// <summary>Farbe der Klangart (Streifen unten): nach dem Namen bzw. dem Synth-Klang der ersten Ebene.</summary>
    public string CategoryColorKey => Pad.HasSound ? PadsEditorViewModel.CategoryColorKey(CategoryOf(Pad)) : "Brush.Border";

    /// <summary>Leuchtet kurz nach einem Anschlag.</summary>
    public bool IsFlashing
    {
        get => _isFlashing;
        private set => SetProperty(ref _isFlashing, value);
    }

    /// <summary>Wählen.</summary>
    public IRelayCommand SelectCommand { get; }

    /// <summary>Spielen; Parameter: Klickhöhe 0 (oben, laut) … 1 (unten, leise).</summary>
    public IRelayCommand<double> PlayCommand { get; }

    /// <summary>Loslassen (Gate und Schleife).</summary>
    public IRelayCommand ReleaseCommand { get; }

    /// <summary>Stumm umschalten.</summary>
    public IRelayCommand ToggleMuteCommand { get; }

    /// <summary>Solo umschalten.</summary>
    public IRelayCommand ToggleSoloCommand { get; }

    /// <summary>Umbenennen.</summary>
    public IRelayCommand RenameCommand { get; }

    /// <summary>Leeren.</summary>
    public IRelayCommand ClearCommand { get; }

    /// <summary>Choke-Gruppe setzen (0 = keine).</summary>
    public IRelayCommand<int> SetChokeGroupCommand { get; }

    /// <summary>Auf einen Bus legen (0 = Summe).</summary>
    public IRelayCommand<int> RouteToBusCommand { get; }

    /// <summary>Als WAV exportieren.</summary>
    public IRelayCommand ExportCommand { get; }

    private PadSettings Pad => _owner.Kit.Pads[PadIndex];

    internal void Refresh()
    {
        OnPropertyChanged(string.Empty);
        ClearCommand.NotifyCanExecuteChanged();
        ExportCommand.NotifyCanExecuteChanged();
    }

    // Klangart: Synth-Ebene nach ihrem Instrument, sonst nach dem Namen (wie die Klangkarte), sonst Percussion.
    internal static PadsSoundCategory CategoryOf(PadSettings pad)
    {
        if (pad.Layers.Count > 0 && pad.Layers[0].Source == PadLayerSource.Synth)
        {
            return pad.Layers[0].SynthKind switch
            {
                Dsp.Instruments.Drums.DrumSoundKind.Kick => PadsSoundCategory.Kick,
                Dsp.Instruments.Drums.DrumSoundKind.Snare or Dsp.Instruments.Drums.DrumSoundKind.Rimshot => PadsSoundCategory.Snare,
                Dsp.Instruments.Drums.DrumSoundKind.Clap => PadsSoundCategory.Clap,
                Dsp.Instruments.Drums.DrumSoundKind.ClosedHiHat or Dsp.Instruments.Drums.DrumSoundKind.OpenHiHat => PadsSoundCategory.HiHat,
                Dsp.Instruments.Drums.DrumSoundKind.Cymbal => PadsSoundCategory.Cymbal,
                Dsp.Instruments.Drums.DrumSoundKind.LowTom or Dsp.Instruments.Drums.DrumSoundKind.MidTom or Dsp.Instruments.Drums.DrumSoundKind.HighTom => PadsSoundCategory.Tom,
                _ => PadsSoundCategory.Percussion,
            };
        }

        return PadsImport.NamedNote(pad.Name) is not null ? PadsSoundMap.Classify(pad.Name, default) : PadsSoundCategory.Percussion;
    }

    // Leuchten: neue Anschläge seit der letzten Anzeige.
    internal void UpdateFlash(int hitCount)
    {
        IsFlashing = hitCount != _seenHits;
        _seenHits = hitCount;
    }
}

/// <summary>Eine der vier Bänke A–D.</summary>
public sealed class PadsBankViewModel : ObservableObject
{
    private readonly PadsEditorViewModel _owner;

    internal PadsBankViewModel(PadsEditorViewModel owner, int bank)
    {
        _owner = owner;
        Bank = bank;
        Name = ((char)('A' + bank)).ToString();
    }

    /// <summary>Nummer 0 … 3.</summary>
    public int Bank { get; }

    /// <summary>„A“ … „D“.</summary>
    public string Name { get; }

    /// <summary>Gewählt.</summary>
    public bool IsSelected
    {
        get => _owner.SelectedBank == Bank;
        set
        {
            if (value)
            {
                _owner.SelectedBank = Bank;
            }
        }
    }

    internal void Refresh() => OnPropertyChanged(nameof(IsSelected));
}

/// <summary>Eine Ebene des gewählten Pads (Ziffern 1 bis 8).</summary>
public sealed class PadLayerChipViewModel : ObservableObject
{
    private readonly PadsEditorViewModel _owner;

    internal PadLayerChipViewModel(PadsEditorViewModel owner, int index)
    {
        _owner = owner;
        Index = index;
        Title = (index + 1).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Nummer 0 … 7.</summary>
    public int Index { get; }

    /// <summary>„1“ … „8“.</summary>
    public string Title { get; }

    /// <summary>Name des Klangs der Ebene.</summary>
    public string Name => _owner.LayerName(Index);

    /// <summary>Gewählt.</summary>
    public bool IsSelected
    {
        get => _owner.SelectedLayerIndex == Index;
        set
        {
            if (value)
            {
                _owner.SelectedLayerIndex = Index;
            }
        }
    }

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Ein Effektplatz (Pad, Bus oder Summe): Art, Umgehen und die Regler des Effekts.</summary>
public sealed class PadsEffectSlotViewModel : ObservableObject
{
    private readonly PadsEditorViewModel _owner;
    private readonly Func<PadsParameters, List<PadEffectSettings>> _list;
    private readonly int _slot;
    private readonly IReadOnlyList<string> _kinds;
    private readonly SlotEditor _editor;
    private IReadOnlyList<MonoKnobViewModel> _knobs = [];
    private string _builtKind = string.Empty;

    internal PadsEffectSlotViewModel(PadsEditorViewModel owner, string mergePrefix, Func<PadsParameters, List<PadEffectSettings>> list, int slot, IReadOnlyList<string> kinds)
    {
        _owner = owner;
        _list = list;
        _slot = slot;
        _kinds = kinds;
        MergePrefix = mergePrefix;
        _editor = new SlotEditor(this);
        KindNames = [owner.Text("Pads_EffectNone"), .. kinds.Select(kind => EffectCatalog.Find(kind)?.Name.ForCulture(owner.Culture) ?? kind)];
    }

    /// <summary>Namen der Effektarten (zuerst „—“ für keinen).</summary>
    public IReadOnlyList<string> KindNames { get; }

    /// <summary>Gewählte Art (0 = keiner).</summary>
    public int SelectedKindIndex
    {
        get => Settings is { } settings ? _kinds.ToList().IndexOf(settings.Kind) + 1 : 0;
        set
        {
            int index = Math.Clamp(value, 0, _kinds.Count);
            if (value < 0 || index == SelectedKindIndex)
            {
                return;
            }

            _owner.ChangeKit(MergePrefix + ".kind", kit =>
            {
                List<PadEffectSettings> effects = _list(kit);
                if (index == 0)
                {
                    if (_slot < effects.Count)
                    {
                        effects.RemoveAt(_slot);
                    }

                    return;
                }

                PadEffectSettings effect = PadsMixing.Effect(_kinds[index - 1]);
                if (_slot < effects.Count)
                {
                    effects[_slot] = effect;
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

    /// <summary>Umgangen.</summary>
    public bool IsBypassed
    {
        get => Settings?.IsBypassed == true;
        set => _owner.ChangeKit(MergePrefix + ".bypass", kit =>
        {
            if (Find(kit) is { } effect)
            {
                effect.IsBypassed = value;
            }
        });
    }

    /// <summary>Regler des Effekts.</summary>
    public IReadOnlyList<MonoKnobViewModel> Knobs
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

    internal string MergePrefix { get; }

    private PadEffectSettings? Settings => Find(_owner.Kit);

    internal void Refresh()
    {
        OnPropertyChanged(string.Empty);
        foreach (MonoKnobViewModel knob in _knobs)
        {
            knob.Refresh();
        }
    }

    private PadEffectSettings? Find(PadsParameters kit) => _list(kit) is { } effects && _slot < effects.Count ? effects[_slot] : null;

    private MonoKnobViewModel CreateKnob(EffectParameterInfo info)
        => new(
            _editor,
            "fx:" + info.Identifier,
            sound => sound is PadEffectSettings effect && effect.Parameters.TryGetValue(info.Identifier, out double value) ? value : info.DefaultValue,
            (sound, value) =>
            {
                if (sound is PadEffectSettings effect)
                {
                    effect.Parameters[info.Identifier] = info.Clamp(value);
                }
            },
            new MonoKnobScale(info.Minimum, info.Maximum, info.IsLogarithmic, info.Unit == ParameterUnit.Choice ? 1.0 : 0.0),
            value => info.Format(value, _owner.Culture),
            MonoControlLevel.Standard,
            "Help_Pads_EffectParameter",
            null,
            "fx." + info.Identifier);

    // Bearbeiter eines Effektplatzes für die Regler (Beschriftungen aus dem Katalog).
    private sealed class SlotEditor(PadsEffectSlotViewModel owner) : ISoundEditor
    {
        public object EditedSound => owner.Settings ?? new PadEffectSettings();

        public object ReferenceEditedSound => owner.Settings is { } settings ? PadsMixing.Effect(settings.Kind) : new PadEffectSettings();

        public bool IsExpert => owner._owner.IsExpert;

        public string Text(string key)
        {
            if (key.StartsWith("fx:", StringComparison.Ordinal) && EffectCatalog.Find(owner._builtKind) is { } info
                && info.ResolveParameters().FirstOrDefault(parameter => parameter.Identifier == key[3..]) is { } parameter)
            {
                return parameter.Name.ForCulture(owner._owner.Culture);
            }

            return owner._owner.Text(key);
        }

        public void ChangeSound(string mergeKey, Action<object> apply) => owner._owner.ChangeKit(owner.MergePrefix + "." + mergeKey, kit =>
        {
            if (owner.Find(kit) is { } effect)
            {
                apply(effect);
            }
        });
    }
}

/// <summary>Kanalzug eines Pads auf der Seite „Mischen“.</summary>
public sealed class PadsChannelViewModel : ObservableObject
{
    private readonly PadsEditorViewModel _owner;

    internal PadsChannelViewModel(PadsEditorViewModel owner, int padIndex, IReadOnlyList<MonoControlViewModel> controls, IReadOnlyList<PadsEffectSlotViewModel> effects)
    {
        _owner = owner;
        PadIndex = padIndex;
        Controls = controls;
        Effects = effects;
        ToggleMuteCommand = new RelayCommand(() => owner.ToggleMute(padIndex));
        ToggleSoloCommand = new RelayCommand(() => owner.ToggleSolo(padIndex));
    }

    /// <summary>Nummer des Pads.</summary>
    public int PadIndex { get; }

    /// <summary>Name des Pads.</summary>
    public string Name => _owner.Pads[PadIndex].Name;

    /// <summary>Pegel, Panorama, Ziel, Sends.</summary>
    public IReadOnlyList<MonoControlViewModel> Controls { get; }

    /// <summary>Die zwei Effektplätze.</summary>
    public IReadOnlyList<PadsEffectSlotViewModel> Effects { get; }

    /// <summary>Stumm.</summary>
    public bool IsMuted => _owner.Kit.Pads[PadIndex].IsMuted;

    /// <summary>Solo.</summary>
    public bool IsSoloed => _owner.Kit.Pads[PadIndex].IsSoloed;

    /// <summary>Hat einen Klang (leere Pads werden blass gezeigt).</summary>
    public bool HasSound => _owner.Kit.Pads[PadIndex].HasSound;

    /// <summary>Stumm umschalten.</summary>
    public IRelayCommand ToggleMuteCommand { get; }

    /// <summary>Solo umschalten.</summary>
    public IRelayCommand ToggleSoloCommand { get; }

    internal void Refresh()
    {
        OnPropertyChanged(string.Empty);
        foreach (MonoControlViewModel control in Controls)
        {
            control.Refresh();
        }

        foreach (PadsEffectSlotViewModel effect in Effects)
        {
            effect.Refresh();
        }
    }
}

/// <summary>Ein Bus auf der Seite „Mischen“: Pegel, Panorama, Stumm, eigener Kanal, drei Effekte.</summary>
public sealed class PadsBusViewModel : ObservableObject
{
    private readonly PadsEditorViewModel _owner;

    internal PadsBusViewModel(PadsEditorViewModel owner, int bus, IReadOnlyList<MonoControlViewModel> controls, IReadOnlyList<PadsEffectSlotViewModel> effects)
    {
        _owner = owner;
        Bus = bus;
        Controls = controls;
        Effects = effects;
    }

    /// <summary>Nummer 0 … 3.</summary>
    public int Bus { get; }

    /// <summary>Name („Bus 1“ oder der eigene).</summary>
    public string Name => _owner.Kit.Buses[Bus].Name is { Length: > 0 } name
        ? name
        : string.Format(_owner.Culture, _owner.Text("Pads_BusName"), Bus + 1);

    /// <summary>Pegel, Panorama, Stumm.</summary>
    public IReadOnlyList<MonoControlViewModel> Controls { get; }

    /// <summary>Die drei Effektplätze.</summary>
    public IReadOnlyList<PadsEffectSlotViewModel> Effects { get; }

    /// <summary>Als eigener Kanal im Mixer (eine Audiospur hinter der Pads-Spur).</summary>
    public bool IsSeparateOutput
    {
        get => _owner.Kit.Buses[Bus].IsSeparateOutput;
        set => _owner.SetBusChannel(Bus, value);
    }

    internal void Refresh()
    {
        OnPropertyChanged(string.Empty);
        foreach (MonoControlViewModel control in Controls)
        {
            control.Refresh();
        }

        foreach (PadsEffectSlotViewModel effect in Effects)
        {
            effect.Refresh();
        }
    }
}

/// <summary>Ein Klang auf der Klangkarte.</summary>
public sealed class PadsMapPointViewModel : ObservableObject
{
    private readonly PadsEditorViewModel _owner;
    private bool _isVisible = true;

    internal PadsMapPointViewModel(PadsEditorViewModel owner, PadsMapEntry entry)
    {
        _owner = owner;
        Entry = entry;
        AuditionCommand = new RelayCommand(() => owner.AuditionMapEntry(entry));
        AssignCommand = new RelayCommand(() => owner.AssignMapEntry(entry, owner.SelectedPadIndex));
    }

    /// <summary>Eintrag der Karte.</summary>
    public PadsMapEntry Entry { get; }

    /// <summary>Lage waagrecht 0 … 1.</summary>
    public double X => Entry.X;

    /// <summary>Lage senkrecht 0 … 1.</summary>
    public double Y => Entry.Y;

    /// <summary>Name.</summary>
    public string Name => Entry.Name;

    /// <summary>Art (Farbe und Form).</summary>
    public PadsSoundCategory Category => Entry.Category;

    /// <summary>Farbschlüssel der Art.</summary>
    public string ColorKey => PadsEditorViewModel.CategoryColorKey(Entry.Category);

    /// <summary>Name der Art.</summary>
    public string CategoryName => _owner.Text("Pads_Category_" + Entry.Category);

    /// <summary>Sichtbar (Filter nach Art).</summary>
    public bool IsVisible
    {
        get => _isVisible;
        internal set => SetProperty(ref _isVisible, value);
    }

    /// <summary>Anspielen (Überstreichen).</summary>
    public IRelayCommand AuditionCommand { get; }

    /// <summary>Auf das gewählte Pad legen.</summary>
    public IRelayCommand AssignCommand { get; }
}

/// <summary>Filter der Klangkarte nach Art.</summary>
public sealed class PadsCategoryFilterViewModel : ObservableObject
{
    private readonly Action _changed;
    private bool _isShown = true;

    internal PadsCategoryFilterViewModel(PadsSoundCategory category, string name, Action changed)
    {
        Category = category;
        Name = name;
        _changed = changed;
    }

    /// <summary>Art.</summary>
    public PadsSoundCategory Category { get; }

    /// <summary>Name.</summary>
    public string Name { get; }

    /// <summary>Farbschlüssel.</summary>
    public string ColorKey => PadsEditorViewModel.CategoryColorKey(Category);

    /// <summary>Gezeigt.</summary>
    public bool IsShown
    {
        get => _isShown;
        set
        {
            if (SetProperty(ref _isShown, value))
            {
                _changed();
            }
        }
    }
}

/// <summary>Ein Stück auf der Seite „Zerlegen“ (zum Vorhören).</summary>
public sealed class PadsSlicePieceViewModel
{
    internal PadsSlicePieceViewModel(PadsEditorViewModel owner, int index, double startFraction, double endFraction, string name = "", int padIndex = -1)
    {
        Index = index;
        StartFraction = startFraction;
        EndFraction = endFraction;
        Title = (index + 1).ToString(CultureInfo.InvariantCulture);
        Name = name;
        PadIndex = padIndex;
        PadText = padIndex >= 0 ? "→ " + owner.PadLabel(padIndex) : string.Empty;
        AccessibleName = string.Join(", ", new[] { Title, name, padIndex >= 0 ? owner.PadLabel(padIndex) : string.Empty }.Where(part => part.Length > 0));
        PreviewCommand = new RelayCommand(() => owner.PreviewSlice(index));
        PlaceOnSelectedPadCommand = new RelayCommand(() => owner.DropSlice(index, owner.SelectedPadIndex));
    }

    /// <summary>Name des Samples (bei einer Bibliothek; sonst leer).</summary>
    public string Name { get; }

    /// <summary>Hat einen Namen.</summary>
    public bool HasName => Name.Length > 0;

    /// <summary>Pad, auf dem das Stück liegt (−1: keins).</summary>
    public int PadIndex { get; }

    /// <summary>Liegt auf einem Pad.</summary>
    public bool IsOnPad => PadIndex >= 0;

    /// <summary>„→ A3“ (leer, solange es auf keinem Pad liegt).</summary>
    public string PadText { get; }

    /// <summary>Name für den Bildschirmleser („3, Snare, A3“).</summary>
    public string AccessibleName { get; }

    /// <summary>Legt das Stück auf das gewählte Pad (Tastatur, Kontextmenü).</summary>
    public IRelayCommand PlaceOnSelectedPadCommand { get; }

    /// <summary>Nummer.</summary>
    public int Index { get; }

    /// <summary>„1“, „2“ …</summary>
    public string Title { get; }

    /// <summary>Beginn als Anteil.</summary>
    public double StartFraction { get; }

    /// <summary>Ende als Anteil.</summary>
    public double EndFraction { get; }

    /// <summary>Vorhören.</summary>
    public IRelayCommand PreviewCommand { get; }
}

/// <summary>Ein Bereich der Anschlagskarte (Ebene, von, bis; Lage und Breite 0 … 1).</summary>
/// <param name="Number">„1“ … „8“.</param>
/// <param name="Low">Anschlag ab.</param>
/// <param name="High">Anschlag bis.</param>
/// <param name="Left">Linke Kante 0 … 1.</param>
/// <param name="Width">Breite 0 … 1.</param>
/// <param name="IsSelected">Die gewählte Ebene.</param>
public sealed record PadsVelocityZone(string Number, int Low, int High, double Left, double Width, bool IsSelected);

/// <summary>
/// Großes Bild des Moduls Ebenen: die Ebenen als Chips (Standard bis drei, Experte bis acht), die Wellenform der gewählten
/// Ebene mit Start und Ende zum Ziehen (Synth-Ebenen ohne Kanten), die Anschlagskarte (wirkt nur bei der Ebenen-Wahl
/// „Nach Anschlag“) und Laden, Ähnlicher Klang, Auf Tonart stimmen.
/// </summary>
public sealed class PadsLayerDisplayViewModel : ObservableObject
{
    private readonly PadsEditorViewModel _owner;

    internal PadsLayerDisplayViewModel(PadsEditorViewModel owner) => _owner = owner;

    /// <summary>Die Ebenen-Chips.</summary>
    public IReadOnlyList<PadLayerChipViewModel> Chips => _owner.VisibleLayerChips;

    /// <summary>Wellenform (Paare aus Minimum und Maximum).</summary>
    public IReadOnlyList<double> Waveform => _owner.Waveform;

    /// <summary>Start des Ausschnitts 0 … 1 (zum Ziehen).</summary>
    public double Start
    {
        get => _owner.LayerStart;
        set => _owner.LayerStart = value;
    }

    /// <summary>Ende des Ausschnitts 0 … 1 (zum Ziehen).</summary>
    public double End
    {
        get => _owner.LayerEnd;
        set => _owner.LayerEnd = value;
    }

    /// <summary>Kanten zu ziehen (Sample-Ebene).</summary>
    public bool HasEdges => _owner.SelectedLayer is { Source: not PadLayerSource.Synth };

    /// <summary>Das Pad hat einen Klang.</summary>
    public bool HasSound => _owner.SelectedPad.HasSound;

    /// <summary>„Werk · Snare fett“, „Datei · snare.wav“, „Synth · Bassdrum · 808“.</summary>
    public string SourceText
    {
        get
        {
            if (_owner.SelectedLayer is not { } layer)
            {
                return _owner.Text("Pads_EmptyPad");
            }

            string name = _owner.LayerName(_owner.SelectedLayerIndex);
            return layer.Source switch
            {
                PadLayerSource.File => _owner.Text("Pads_SourceFile") + " · " + name,
                PadLayerSource.Factory => _owner.Text("Pads_SourceFactory") + " · " + name,
                _ => _owner.Text("Pads_SourceSynth") + " · " + name + " · " + _owner.EnumName(layer.SynthStyle),
            };
        }
    }

    /// <summary>Bereiche der Anschlagskarte.</summary>
    public IReadOnlyList<PadsVelocityZone> Zones
    {
        get
        {
            List<PadLayerSettings> layers = _owner.SelectedPad.Layers;
            return [.. layers.Select((layer, index) => new PadsVelocityZone((index + 1).ToString(CultureInfo.InvariantCulture), layer.VelocityLow, layer.VelocityHigh,
                (layer.VelocityLow - 1) / 127.0, Math.Max(1, layer.VelocityHigh - layer.VelocityLow + 1) / 127.0, index == _owner.SelectedLayerIndex))];
        }
    }

    /// <summary>Die Anschlagskarte wirkt (Ebenen-Wahl „Nach Anschlag“).</summary>
    public bool IsVelocityMapActive => _owner.SelectedPad.LayerMode == PadLayerMode.Velocity;

    /// <summary>Überschrift der Karte (oder warum sie gerade nicht wirkt).</summary>
    public string VelocityMapText => IsVelocityMapActive
        ? _owner.Text("Pads_VelocityMap")
        : string.Format(_owner.Culture, _owner.Text("Pads_VelocityMapInactive"), _owner.EnumName(_owner.SelectedPad.LayerMode));

    /// <summary>Ebene hinzufügen.</summary>
    public IRelayCommand AddLayerCommand => _owner.AddLayerCommand;

    /// <summary>Gewählte Ebene entfernen.</summary>
    public IRelayCommand RemoveLayerCommand => _owner.RemoveLayerCommand;

    /// <summary>Datei laden.</summary>
    public IRelayCommand LoadFileCommand => _owner.LoadFileCommand;

    /// <summary>Ähnlicher Klang.</summary>
    public IRelayCommand SimilarSoundCommand => _owner.SimilarSoundCommand;

    /// <summary>Auf Tonart stimmen.</summary>
    public IRelayCommand TuneToKeyCommand => _owner.TuneToKeyCommand;

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>
/// Großes Bild des Moduls Hüllkurve: AHD oder ADSR zum Ziehen (waagerecht die Zeiten, beim ADSR senkrecht der Haltepegel),
/// dahinter das Sample, wie es ohne Hüllkurve ausklingt. „Aus“ = natürlich (gesperrt mit Lösung im Kopf).
/// </summary>
public sealed class PadsEnvelopeDisplayViewModel : ObservableObject
{
    private readonly PadsEditorViewModel _owner;

    internal PadsEnvelopeDisplayViewModel(PadsEditorViewModel owner) => _owner = owner;

    /// <summary>Hüllkurve aus (das Sample klingt natürlich aus).</summary>
    public bool IsOff => Pad.EnvelopeMode == PadEnvelopeMode.Off;

    /// <summary>ADSR (sonst AHD).</summary>
    public bool IsAdsr => Pad.EnvelopeMode == PadEnvelopeMode.Adsr;

    /// <summary>Loslassen wirkt (Gate oder Schleife).</summary>
    public bool UsesRelease => Pad.PlayMode != PadPlayMode.OneShot;

    /// <summary>Anstieg in ms.</summary>
    public double AttackMilliseconds => Pad.AttackMilliseconds;

    /// <summary>Halten in ms (AHD).</summary>
    public double HoldMilliseconds => Pad.HoldMilliseconds;

    /// <summary>Länge (Abfall) in ms.</summary>
    public double DecayMilliseconds => Pad.DecayMilliseconds;

    /// <summary>Haltepegel 0 … 1 (ADSR).</summary>
    public double SustainLevel => Pad.SustainLevel;

    /// <summary>Ausklingen in ms.</summary>
    public double ReleaseMilliseconds => Pad.ReleaseMilliseconds;

    /// <summary>Wellenform der gewählten Ebene (dahinter).</summary>
    public IReadOnlyList<double> Waveform => _owner.Waveform;

    /// <summary>Kennung des Zustands (die Anzeige zeichnet neu, wenn sie sich ändert).</summary>
    public string Signature => FormattableString.Invariant(
        $"{Pad.EnvelopeMode}|{Pad.PlayMode}|{Pad.AttackMilliseconds:0.###}|{Pad.HoldMilliseconds:0.###}|{Pad.DecayMilliseconds:0.###}|{Pad.SustainLevel:0.###}|{Pad.ReleaseMilliseconds:0.###}|{_owner.Waveform.Count}");

    /// <summary>„A 2 ms · H 40 ms · L 380 ms“ bzw. „natürlich“.</summary>
    public string SummaryText
    {
        get
        {
            PadSettings pad = Pad;
            if (pad.EnvelopeMode == PadEnvelopeMode.Off)
            {
                return _owner.Text("Pads_EnvelopeNatural");
            }

            string middle = pad.EnvelopeMode == PadEnvelopeMode.Adsr ? "S " + _owner.Percent(pad.SustainLevel) : "H " + _owner.Milliseconds(pad.HoldMilliseconds);
            string text = "A " + _owner.Milliseconds(pad.AttackMilliseconds) + " · " + middle + " · L " + _owner.Milliseconds(pad.DecayMilliseconds);
            return pad.PlayMode == PadPlayMode.OneShot ? text : text + " · R " + _owner.Milliseconds(pad.ReleaseMilliseconds);
        }
    }

    /// <summary>
    /// Setzt einen Punkt beim Ziehen (ein Rückgängig-Schritt je Zug): 0 = Anstieg, 1 = Halten bzw. Haltepegel, 2 = Länge
    /// (beim ADSR mit dem Haltepegel), 3 = Ausklingen. Zeiten in ms, Pegel 0 … 1.
    /// </summary>
    public void SetPoint(int index, double milliseconds, double level)
    {
        if (IsOff || !_owner.SelectedPad.HasSound)
        {
            return;
        }

        _owner.ChangePad("env.point" + index.ToString(CultureInfo.InvariantCulture), pad =>
        {
            switch (index)
            {
                case 0:
                    pad.AttackMilliseconds = Math.Clamp(milliseconds, 0.1, 2_000.0);
                    break;
                case 1 when pad.EnvelopeMode == PadEnvelopeMode.Adsr:
                    pad.SustainLevel = Math.Clamp(level, 0.0, 1.0);
                    break;
                case 1:
                    pad.HoldMilliseconds = Math.Clamp(milliseconds, 0.0, 2_000.0);
                    break;
                case 2:
                    pad.DecayMilliseconds = Math.Clamp(milliseconds, 10.0, 10_000.0);
                    if (pad.EnvelopeMode == PadEnvelopeMode.Adsr)
                    {
                        // ADSR: derselbe Punkt setzt senkrecht den Haltepegel (ein Rückgängig-Schritt je Zug).
                        pad.SustainLevel = Math.Clamp(level, 0.0, 1.0);
                    }

                    break;
                case 3 when pad.PlayMode != PadPlayMode.OneShot:
                    pad.ReleaseMilliseconds = Math.Clamp(milliseconds, 1.0, 5_000.0);
                    break;
            }
        });
    }

    private PadSettings Pad => _owner.SelectedPad;

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Ein Schlag im Zeitstrahl der Spielweise (Lage 0 … 1 über einen Takt, Höhe 0 … 1, Vorschlag).</summary>
/// <param name="X">Lage.</param>
/// <param name="Height">Höhe.</param>
/// <param name="IsGrace">Vorschlag (Flam, Drag).</param>
public sealed record PadsHitMark(double X, double Height, bool IsGrace);

/// <summary>Ein Pad der Choke-Karte (in der Ordnung des Rasters, oben links zuerst).</summary>
/// <param name="Name">Name.</param>
/// <param name="IsInGroup">In der Choke-Gruppe des gewählten Pads.</param>
/// <param name="IsSelected">Das gewählte Pad.</param>
public sealed record PadsChokeCell(string Name, bool IsInGroup, bool IsSelected);

/// <summary>Großes Bild des Moduls Spielen: die Spielweise als Zeitstrahl über einen Takt und die Choke-Karte der Bank.</summary>
public sealed class PadsPlayDisplayViewModel : ObservableObject
{
    private readonly PadsEditorViewModel _owner;

    internal PadsPlayDisplayViewModel(PadsEditorViewModel owner) => _owner = owner;

    /// <summary>Schläge im Zeitstrahl (ein Takt bei 120 BPM; Wirbel, solange gehalten: bis 60 %).</summary>
    public IReadOnlyList<PadsHitMark> Hits
    {
        get
        {
            PadSettings pad = _owner.SelectedPad;
            const double start = 0.05;
            const double barMilliseconds = 2_000.0;
            double flam = pad.FlamMilliseconds / barMilliseconds;
            return pad.Articulation switch
            {
                PadArticulation.Flam => [new(start, pad.GraceLevel, true), new(start + flam, 1.0, false)],
                PadArticulation.Drag => [new(start, pad.GraceLevel * 0.9, true), new(start + (flam / 2.0), pad.GraceLevel, true), new(start + flam, 1.0, false)],
                PadArticulation.Roll => [.. Enumerable.Range(0, (int)Math.Floor(0.55 * pad.RollDivision) + 1).Select(step => new PadsHitMark(start + (step / (double)pad.RollDivision), 1.0, false))],
                _ => [new(start, 1.0, false)],
            };
        }
    }

    /// <summary>„Wirbel · 1/32“, „Flam · 25 ms“.</summary>
    public string ArticulationText
    {
        get
        {
            PadSettings pad = _owner.SelectedPad;
            return pad.Articulation switch
            {
                PadArticulation.Roll => _owner.EnumName(pad.Articulation) + " · 1/" + pad.RollDivision.ToString(CultureInfo.InvariantCulture),
                PadArticulation.Flam or PadArticulation.Drag => _owner.EnumName(pad.Articulation) + " · " + _owner.Milliseconds(pad.FlamMilliseconds),
                _ => _owner.EnumName(pad.Articulation),
            };
        }
    }

    /// <summary>Die 16 Pads der Bank für die Choke-Karte.</summary>
    public IReadOnlyList<PadsChokeCell> ChokeCells
    {
        get
        {
            int group = _owner.SelectedPad.ChokeGroup;
            return [.. _owner.BankPads.Select(cell => new PadsChokeCell(cell.Name, group > 0 && _owner.Kit.Pads[cell.PadIndex].ChokeGroup == group, cell.PadIndex == _owner.SelectedPadIndex))];
        }
    }

    /// <summary>Das Pad hat eine Choke-Gruppe.</summary>
    public bool HasChoke => _owner.SelectedPad.ChokeGroup > 0;

    /// <summary>„Choke-Gruppe C1 · drei Pads“ bzw. „Keine Choke-Gruppe“.</summary>
    public string ChokeTitle
    {
        get
        {
            int group = _owner.SelectedPad.ChokeGroup;
            return group == 0 ? _owner.Text("Pads_ChokeNoGroup")
                : string.Format(_owner.Culture, _owner.Text("Pads_ChokeTitle"), group, _owner.Kit.Pads.Count(pad => pad.ChokeGroup == group));
        }
    }

    /// <summary>Wer wen abwürgt und wie schnell.</summary>
    public string ChokeText
    {
        get
        {
            PadSettings pad = _owner.SelectedPad;
            if (pad.ChokeGroup == 0)
            {
                return _owner.Text("Pads_ChokeNoGroupText");
            }

            string names = string.Join(", ", _owner.Pads.Where(cell => _owner.Kit.Pads[cell.PadIndex].ChokeGroup == pad.ChokeGroup).Select(cell => cell.Name));
            string how = pad.ChokeMode == PadChokeMode.Cut ? _owner.Text("Pads_ChokeHowCut") : string.Format(_owner.Culture, _owner.Text("Pads_ChokeHowFade"), _owner.Milliseconds(pad.ChokeFadeMilliseconds));
            return string.Format(_owner.Culture, _owner.Text("Pads_ChokeText"), names, how);
        }
    }

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Großes Bild des Moduls Effekte: die zwei Plätze des Pads mit ihren Reglern (dieselben wie auf der Seite Mischen).</summary>
public sealed class PadsEffectsDisplayViewModel : ObservableObject
{
    private readonly PadsEditorViewModel _owner;

    internal PadsEffectsDisplayViewModel(PadsEditorViewModel owner) => _owner = owner;

    /// <summary>Die Effektplätze des gewählten Pads.</summary>
    public IReadOnlyList<PadsEffectSlotViewModel> Slots => _owner.Channels.Count > _owner.SelectedPadIndex ? _owner.Channels[_owner.SelectedPadIndex].Effects : [];

    internal void Refresh()
    {
        foreach (PadsEffectSlotViewModel slot in Slots)
        {
            slot.Refresh();
        }

        OnPropertyChanged(string.Empty);
    }
}

/// <summary>Reiter „Aufnahme“: Quelle, Schwelle, Aufnehmen, Rückblick und Neu rechnen aufs gewählte Pad.</summary>
public sealed class PadsRecordingTabViewModel : ObservableObject
{
    internal PadsRecordingTabViewModel(PadsEditorViewModel editor) => Editor = editor;

    /// <summary>Der Editor (Aufnahme-Eigenschaften und Befehle).</summary>
    public PadsEditorViewModel Editor { get; }

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Ein Platz der Matrix eines Pads: Quelle → Ziel mit Stärke (in der Einheit des Ziels), Leeren.</summary>
public sealed class PadsMatrixSlotViewModel : ObservableObject
{
    private readonly PadsEditorViewModel _editor;

    internal PadsMatrixSlotViewModel(PadsEditorViewModel editor, int slotIndex, MonoChoiceViewModel source, MonoChoiceViewModel target, MonoKnobViewModel amount)
    {
        _editor = editor;
        SlotIndex = slotIndex;
        Source = source;
        Target = target;
        Amount = amount;
        RemoveCommand = new RelayCommand(() => editor.RemoveSlot(slotIndex), () => IsUsed);
    }

    /// <summary>0 … 7.</summary>
    public int SlotIndex { get; }

    /// <summary>„1“ … „8“.</summary>
    public string Number => (SlotIndex + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>Belegt (Quelle oder vorbereitete Stärke).</summary>
    public bool IsUsed => Settings.IsUsed;

    /// <summary>Frei (gedimmt).</summary>
    public bool IsEmpty => !IsUsed;

    /// <summary>Der Platz wirkt.</summary>
    public bool IsActive => Settings.IsActive;

    /// <summary>Nach „+ Modulation“ oder einem Klick auf eine Verbindung hervorgehoben.</summary>
    public bool IsHighlighted => _editor.HighlightedSlot == SlotIndex;

    /// <summary>Farbe der Quelle.</summary>
    public string ColorKey => PadsEditorViewModel.SourceColorKey(Settings.Source);

    /// <summary>Quelle.</summary>
    public MonoChoiceViewModel Source { get; }

    /// <summary>Ziel.</summary>
    public MonoChoiceViewModel Target { get; }

    /// <summary>Stärke.</summary>
    public MonoKnobViewModel Amount { get; }

    /// <summary>Leeren.</summary>
    public IRelayCommand RemoveCommand { get; }

    private PadModulationSlot Settings => (_editor.SelectedPad.Modulation ?? new PadModulationSettings()).SlotAt(SlotIndex);

    internal void Refresh()
    {
        foreach (MonoControlViewModel control in (MonoControlViewModel[])[Source, Target, Amount])
        {
            control.Refresh();
        }

        OnPropertyChanged(nameof(IsUsed));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(IsHighlighted));
        OnPropertyChanged(nameof(ColorKey));
        RemoveCommand.NotifyCanExecuteChanged();
    }
}

/// <summary>Bilder der Felder von AF Pads (Linien und Balken im Bereich 0 … 1).</summary>
internal static class PadsModuleVisuals
{
    private const int Columns = 48;

    /// <summary>Spielweise: Schläge als Balken (Wirbel als Folge, Flam mit kleinem Vorschlag).</summary>
    public static ModuleVisualData Play(PadSettings pad) => pad.Articulation switch
    {
        PadArticulation.Roll => ModuleVisualData.BarsOf([.. Enumerable.Repeat(1.0, 8)]),
        PadArticulation.Flam => ModuleVisualData.BarsOf([0.0, pad.GraceLevel, 1.0, 0.0]),
        PadArticulation.Drag => ModuleVisualData.BarsOf([0.0, pad.GraceLevel * 0.9, pad.GraceLevel, 1.0, 0.0]),
        _ => ModuleVisualData.BarsOf([0.0, 1.0, 0.0]),
    };

    /// <summary>Wellenform (Hüllkurve der Spitzen, Mittellinie).</summary>
    public static ModuleVisualData Waveform(IReadOnlyList<double> peaks)
    {
        if (peaks.Count < 2)
        {
            return ModuleVisualData.Line([new VisualPoint(0.0, 0.5), new VisualPoint(1.0, 0.5)], hasCenterLine: true);
        }

        int pairs = peaks.Count / 2;
        List<VisualPoint> points = [];
        for (int column = 0; column < Columns; column++)
        {
            int start = column * pairs / Columns;
            int end = Math.Max(start + 1, (column + 1) * pairs / Columns);
            double peak = 0.0;
            for (int index = start; index < end; index++)
            {
                peak = Math.Max(peak, Math.Max(Math.Abs(peaks[2 * index]), Math.Abs(peaks[(2 * index) + 1])));
            }

            double y = column % 2 == 0 ? 0.5 + (0.48 * peak) : 0.5 - (0.48 * peak);
            points.Add(new VisualPoint(column / (Columns - 1.0), y));
        }

        return ModuleVisualData.Line(points, hasCenterLine: true);
    }

    /// <summary>Tonhöhe als waagerechte Linie in ihrer Höhe (±36 HT).</summary>
    public static ModuleVisualData Pitch(PadSettings pad)
    {
        double y = 0.5 + (Math.Clamp(pad.TuneSemitones + (pad.FineCents / 100.0), -36.0, 36.0) / 80.0);
        return ModuleVisualData.Line([new VisualPoint(0.0, y), new VisualPoint(1.0, y)], hasCenterLine: true);
    }

    /// <summary>Frequenzgang des Filters (aus: gerade Linie).</summary>
    public static ModuleVisualData Filter(PadSettings pad)
    {
        if (pad.FilterType == PadFilterType.Off)
        {
            return ModuleVisualData.Line([new VisualPoint(0.0, 0.7), new VisualPoint(1.0, 0.7)]);
        }

        double cutoff = Math.Log(pad.CutoffHz / 20.0) / Math.Log(1_000.0);
        List<VisualPoint> points = [];
        for (int index = 0; index <= Columns; index++)
        {
            double x = index / (double)Columns;
            double distance = (x - cutoff) * 10.0;
            double peak = pad.Resonance * 0.25 * Math.Exp(-distance * distance);
            double level = pad.FilterType switch
            {
                PadFilterType.LowPass => x <= cutoff ? 0.7 : 0.7 - ((x - cutoff) * 2.2),
                PadFilterType.HighPass => x >= cutoff ? 0.7 : 0.7 - ((cutoff - x) * 2.2),
                _ => 0.7 - (Math.Abs(x - cutoff) * 2.2),
            };
            points.Add(new VisualPoint(x, Math.Clamp(level + peak, 0.02, 0.98)));
        }

        return ModuleVisualData.Line(points, new VisualPoint(cutoff, 0.7 + (pad.Resonance * 0.25)));
    }

    /// <summary>Kennlinie der Sättigung (Drive), gestuft bei Bitreduktion.</summary>
    public static ModuleVisualData Character(PadSettings pad)
    {
        double gain = 1.0 + (3.0 * pad.Drive);
        double normal = Math.Tanh(gain);
        double steps = pad.BitDepth > 0 ? Math.Pow(2.0, Math.Max(2, pad.BitDepth) - 1) : 0.0;
        List<VisualPoint> points = [];
        for (int index = 0; index <= Columns; index++)
        {
            double x = (index / (double)Columns * 2.0) - 1.0;
            double y = Math.Tanh(x * gain) / normal;
            if (steps > 0.0 && steps < 64.0)
            {
                y = Math.Round(y * steps) / steps;
            }

            points.Add(new VisualPoint(index / (double)Columns, 0.5 + (0.45 * y)));
        }

        return ModuleVisualData.Line(points, hasCenterLine: true);
    }

    /// <summary>Hüllkurve (aus: gerade Linie, das Sample klingt natürlich).</summary>
    public static ModuleVisualData Envelope(PadSettings pad)
    {
        if (pad.EnvelopeMode == PadEnvelopeMode.Off)
        {
            return ModuleVisualData.Line([new VisualPoint(0.0, 0.85), new VisualPoint(0.02, 0.9), new VisualPoint(1.0, 0.1)]);
        }

        double attack = Math.Sqrt(pad.AttackMilliseconds / 2_000.0) * 0.25;
        double hold = pad.EnvelopeMode == PadEnvelopeMode.Ahd ? Math.Sqrt(pad.HoldMilliseconds / 2_000.0) * 0.2 : 0.0;
        double decay = Math.Sqrt(pad.DecayMilliseconds / 10_000.0) * 0.5;
        double sustain = pad.EnvelopeMode == PadEnvelopeMode.Adsr ? pad.SustainLevel : 0.0;
        double end = attack + hold + decay;
        List<VisualPoint> points = [new(0.0, 0.05), new(attack, 0.95), new(attack + hold, 0.95)];
        for (int index = 1; index <= 12; index++)
        {
            double t = index / 12.0;
            points.Add(new VisualPoint(attack + hold + (t * decay), sustain + ((0.95 - sustain) * Math.Pow(1.0 - t, 2.5))));
        }

        if (pad.EnvelopeMode == PadEnvelopeMode.Adsr)
        {
            points.Add(new VisualPoint(Math.Max(end, 0.8), sustain));
            points.Add(new VisualPoint(1.0, 0.05));
        }
        else
        {
            points.Add(new VisualPoint(1.0, 0.05));
        }

        return ModuleVisualData.Line([.. points.Select(point => point with { Y = Math.Clamp(point.Y, 0.05, 0.95) })], fillsArea: true);
    }

    /// <summary>Effekte: zwei Balken (belegt, umgangen halb).</summary>
    public static ModuleVisualData Effects(PadSettings pad)
        => ModuleVisualData.BarsOf([.. Enumerable.Range(0, PadSettings.MaximumEffects).Select(slot => slot < pad.Effects.Count ? (pad.Effects[slot].IsBypassed ? 0.4 : 0.9) : 0.08)]);

    /// <summary>Ausgang: Pegel links und rechts nach Panorama.</summary>
    public static ModuleVisualData Output(PadSettings pad)
    {
        double level = Math.Clamp((pad.LevelDecibels + 36.0) / 48.0, 0.0, 1.0);
        double angle = (pad.Pan + 1.0) * Math.PI / 4.0;
        return ModuleVisualData.BarsOf([level * Math.Cos(angle) * Math.Sqrt(2.0) * 0.7, level * Math.Sin(angle) * Math.Sqrt(2.0) * 0.7]);
    }

    /// <summary>Anschlag → Pegel: die Kurve des Pegels über der Anschlagsstärke.</summary>
    public static ModuleVisualData VelocityCurve(PadSettings pad)
    {
        List<VisualPoint> points = [];
        for (int index = 0; index <= 24; index++)
        {
            double velocity = index / 24.0;
            double gain = 1.0 - pad.VelocityToLevel + (pad.VelocityToLevel * velocity * velocity);
            points.Add(new VisualPoint(velocity, 0.05 + (0.9 * gain)));
        }

        return ModuleVisualData.Line(points);
    }

    /// <summary>Zufall: feste Folge von Werten je Schlag.</summary>
    public static ModuleVisualData RandomDots() => ModuleVisualData.BarsOf([0.6, 0.25, 0.85, 0.4, 0.7, 0.15, 0.55, 0.95, 0.3, 0.65]);

    /// <summary>Mod-Hüllkurve (Anstieg, gekrümmtes Abklingen).</summary>
    public static ModuleVisualData ModEnvelope(PadModulationSettings modulation)
    {
        double attack = Math.Sqrt(modulation.EnvelopeAttackMilliseconds / 2_000.0) * 0.3;
        double decay = Math.Max(0.05, Math.Sqrt(modulation.EnvelopeDecayMilliseconds / 5_000.0) * 0.7);
        double power = 1.0 + (3.0 * modulation.EnvelopeCurve);
        List<VisualPoint> points = [new(0.0, 0.05), new(attack, 0.95)];
        for (int index = 1; index <= 16; index++)
        {
            double t = index / 16.0;
            points.Add(new VisualPoint(Math.Min(1.0, attack + (t * decay)), 0.05 + (0.9 * Math.Pow(1.0 - t, power))));
        }

        points.Add(new VisualPoint(1.0, 0.05));
        return ModuleVisualData.Line(points, fillsArea: true);
    }

    /// <summary>LFO: zwei Durchläufe der Form.</summary>
    public static ModuleVisualData Lfo(PadModulationSettings modulation)
    {
        List<VisualPoint> points = [];
        for (int index = 0; index <= Columns; index++)
        {
            double x = index / (double)Columns;
            double phase = ((x * 2.0) + modulation.LfoPhase) % 1.0;
            double value = modulation.LfoShape switch
            {
                PadLfoShape.Sine => Math.Sin(2.0 * Math.PI * phase),
                PadLfoShape.SawUp => (2.0 * phase) - 1.0,
                PadLfoShape.SawDown => 1.0 - (2.0 * phase),
                PadLfoShape.Square => phase < 0.5 ? 1.0 : -1.0,
                PadLfoShape.SampleAndHold => Math.Sin(Math.Floor((x * 2.0) + modulation.LfoPhase) * 12.9898) * 0.9,
                _ => phase < 0.25 ? 4.0 * phase : phase < 0.75 ? 2.0 - (4.0 * phase) : (4.0 * phase) - 4.0,
            };
            points.Add(new VisualPoint(x, 0.5 + (0.42 * value)));
        }

        return ModuleVisualData.Line(points, hasCenterLine: true);
    }
}
