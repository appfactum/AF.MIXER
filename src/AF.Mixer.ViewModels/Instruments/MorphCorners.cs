using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Dsp.Instruments.Keys;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Organ;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Instruments.Materia;
using AF.Mixer.Dsp.Instruments.Vectors;
using AF.Mixer.Dsp.Instruments.Nebula;
using AF.Mixer.Dsp.Instruments.Prisma;
using AF.Mixer.Dsp.Instruments.Saw;
using AF.Mixer.Dsp.Instruments.Wave;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

// Morph-Ecken für alle Instrumente mit X/Y-Pad (AF Poly, AF Wave, AF Mono, FM-Synth, AF Keys, AF Organ): jede Ecke direkt
// aus einem Preset belegen (Liste, Blättern, Durchhören), Anteile nach der Pad-Lage und „Ecken behalten“ beim
// Presetwechsel. Die Instrumente liefern nur, wie sie ihre Ecken lesen und schreiben.

/// <summary>Wie ein Editor seine vier Morph-Ecken liest und schreibt.</summary>
/// <param name="NameOf">Name des Klangs in der Ecke; null = leer.</param>
/// <param name="Snapshot">Kopie der Ecke (zum Zurückstellen); null = leer.</param>
/// <param name="Set">Ecke setzen (Kopie oder null) als Rückgängig-Schritt mit diesem Schlüssel.</param>
/// <param name="FromPreset">Klang eines Presets → Ecke: ohne eigene Ecken, Pad-Modus „Zuweisen“, mit diesem Namen.</param>
/// <param name="StoreCurrent">„Aktuellen übernehmen“: den Grundklang in die Ecke legen.</param>
/// <param name="PadPosition">Lage des Pads (0 … 1).</param>
/// <param name="Describe">Zweite Zeile, wenn das Preset der Ecke unbekannt ist (AF Keys, AF Organ); null = keine.</param>
internal sealed record MorphCornerAccessors(
    Func<int, string?> NameOf,
    Func<int, object?> Snapshot,
    Action<int, object?, string> Set,
    Func<object, string, object> FromPreset,
    Action<int> StoreCurrent,
    Func<(double X, double Y)> PadPosition,
    Func<int, string>? Describe = null);

/// <summary>Die vier Ecken eines Editors mit ihren Preset-Feldern; dazu der Schalter „Ecken behalten“ der Spur.</summary>
internal sealed class MorphCornerAccess
{
    /// <summary>Ecken: links unten, rechts unten, links oben, rechts oben.</summary>
    internal const int CornerCount = 4;

    private readonly Dictionary<int, string> _identifiers = [];
    private readonly Func<bool> _keepsCorners;
    private readonly Action<bool> _setKeepsCorners;

    internal MorphCornerAccess(InstrumentKind kind, SoundPresetBrowserViewModel presets, Func<string, string> text, Func<bool> keepsCorners, Action<bool> setKeepsCorners,
        MorphCornerAccessors accessors)
    {
        Kind = kind;
        Presets = presets;
        Text = text;
        _keepsCorners = keepsCorners;
        _setKeepsCorners = setKeepsCorners;
        Accessors = accessors;
        Pickers = [.. Enumerable.Range(0, CornerCount).Select(index => new MorphCornerPickerViewModel(this, index))];
        presets.ItemsRebuilt += (_, _) => Refresh();
    }

    internal InstrumentKind Kind { get; }

    internal SoundPresetBrowserViewModel Presets { get; }

    internal Func<string, string> Text { get; }

    internal MorphCornerAccessors Accessors { get; }

    /// <summary>Preset-Feld je Ecke.</summary>
    internal IReadOnlyList<MorphCornerPickerViewModel> Pickers { get; }

    /// <summary>Ecken beim Presetwechsel behalten (Einstellung der Spur, nicht des Klangs).</summary>
    internal bool KeepsCorners
    {
        get => _keepsCorners();
        set => _setKeepsCorners(value);
    }

    /// <summary>Alle vier Ecken sind belegt (erst dann klingt Morph).</summary>
    internal bool AreAllSet => Enumerable.Range(0, CornerCount).All(index => Accessors.NameOf(index) is not null);

    /// <summary>Anteil einer Ecke am Klang nach der Pad-Lage (bilinear, wie beim Überblenden); NaN, solange eine Ecke leer ist.</summary>
    internal double Weight(int index)
    {
        if (!AreAllSet)
        {
            return double.NaN;
        }

        (double x, double y) = Accessors.PadPosition();
        x = Math.Clamp(x, 0.0, 1.0);
        y = Math.Clamp(y, 0.0, 1.0);
        return index switch
        {
            0 => (1.0 - x) * (1.0 - y),
            1 => x * (1.0 - y),
            2 => (1.0 - x) * y,
            _ => x * y,
        };
    }

    /// <summary>
    /// Das Preset, aus dem der Klang der Ecke stammt: das zuletzt hier gewählte, solange der Name noch passt, sonst das
    /// erste Preset mit diesem Namen; null, wenn keins passt (eigener Klang, leere Ecke).
    /// </summary>
    internal FmPresetItemViewModel? ItemOf(int index)
    {
        if (Accessors.NameOf(index) is not { } name)
        {
            return null;
        }

        if (_identifiers.TryGetValue(index, out string? identifier)
            && Presets.AllItems.FirstOrDefault(item => item.Identifier == identifier) is { } remembered && remembered.Name == name)
        {
            return remembered;
        }

        return Presets.AllItems.FirstOrDefault(item => string.Equals(item.Name, name, StringComparison.Ordinal));
    }

    /// <summary>Legt den Klang eines Presets in eine Ecke (Rückgängig-Schritt; schnelle Wechsel ergeben einen Schritt).</summary>
    internal void Apply(int index, FmPresetItemViewModel item)
    {
        TrackSoundState state = Presets.StateOf(item);
        TrackDefinition definition = new() { InstrumentKind = state.Kind, PresetIdentifier = state.PresetIdentifier, InstrumentData = state.InstrumentData };
        object corner = Accessors.FromPreset(InstrumentFactory.CreatePresetParameters(definition), item.Name);
        _identifiers[index] = item.Identifier;
        Accessors.Set(index, corner, MergeKey(index));
    }

    /// <summary>Stellt eine Ecke auf eine frühere Kopie zurück (Esc in der Liste).</summary>
    internal void Restore(int index, object? snapshot) => Accessors.Set(index, snapshot, MergeKey(index));

    internal void Refresh()
    {
        foreach (MorphCornerPickerViewModel picker in Pickers)
        {
            picker.Refresh();
        }
    }

    private static string MergeKey(int index) => "morph.corner" + index.ToString(CultureInfo.InvariantCulture) + ".preset";
}

/// <summary>Ein Eintrag der Liste hinter ▾: Preset, gerade in dieser Ecke, auch in einer anderen.</summary>
public sealed class MorphCornerPresetItemViewModel
{
    internal MorphCornerPresetItemViewModel(FmPresetItemViewModel item, bool isCurrent, string note)
    {
        Item = item;
        IsCurrent = isCurrent;
        Note = note;
    }

    /// <summary>Name.</summary>
    public string Name => Item.Name;

    /// <summary>Kategorie.</summary>
    public string Category => Item.Category;

    /// <summary>Liegt gerade in dieser Ecke.</summary>
    public bool IsCurrent { get; }

    /// <summary>Hinweis rechts („jetzt in der Ecke“, „auch links unten“), sonst die Kategorie.</summary>
    public string Note { get; }

    internal FmPresetItemViewModel Item { get; }
}

/// <summary>
/// Preset-Feld einer Morph-Ecke: Name und Kategorie, ‹ › zum Blättern (in der Kategorie des Klangs in der Ecke), ▾ öffnet
/// die Liste aller Klänge des Instruments mit Suche und Kategorien. In der offenen Liste legt jede Wahl den Klang sofort
/// in die Ecke (man hört ihn), Enter schließt, Esc stellt die vorherige Belegung zurück. Der Hauptklang bleibt.
/// </summary>
public sealed class MorphCornerPickerViewModel : ObservableObject
{
    private readonly MorphCornerAccess _access;
    private bool _isOpen;
    private object? _snapshot;
    private bool _changedWhileOpen;
    private string _searchText = string.Empty;
    private string _categoryKey = SoundPresetBrowserViewModel.AllCategoryKey;
    private MorphCornerPresetItemViewModel? _selectedItem;
    private bool _isSyncing;

    internal MorphCornerPickerViewModel(MorphCornerAccess access, int cornerIndex)
    {
        _access = access;
        CornerIndex = cornerIndex;
        PreviousCommand = new RelayCommand(() => Step(-1), CanStep);
        NextCommand = new RelayCommand(() => Step(1), CanStep);
        OpenCommand = new RelayCommand(() => IsOpen = true);
        CloseCommand = new RelayCommand(() => IsOpen = false);
        CancelCommand = new RelayCommand(Cancel);
        ClearCommand = new RelayCommand(() => _access.Accessors.Set(CornerIndex, null, "morph.corner.clear"), () => !IsEmpty);
        SelectNextCommand = new RelayCommand(() => MoveSelection(1));
        SelectPreviousCommand = new RelayCommand(() => MoveSelection(-1));
        StoreCurrentCommand = new RelayCommand(() =>
        {
            _access.Accessors.StoreCurrent(CornerIndex);
            _changedWhileOpen = false;
            IsOpen = false;
        });
    }

    /// <summary>0 = links unten, 1 = rechts unten, 2 = links oben, 3 = rechts oben.</summary>
    public int CornerIndex { get; }

    /// <summary>„Links unten“.</summary>
    public string Title => _access.Text("Mono_Corner" + CornerIndex.ToString(CultureInfo.InvariantCulture));

    /// <summary>Die Ecke ist leer.</summary>
    public bool IsEmpty => _access.Accessors.NameOf(CornerIndex) is null;

    /// <summary>Name des Klangs oder „leer – Preset wählen“.</summary>
    public string NameText => _access.Accessors.NameOf(CornerIndex) is { } name
        ? (string.IsNullOrWhiteSpace(name) ? _access.Text("Mono_CornerSet") : name)
        : _access.Text("Morph_CornerChoose");

    /// <summary>Kategorie des Presets in der Ecke (ohne bekanntes Preset: Beschreibung des Instruments oder leer).</summary>
    public string CategoryText => IsEmpty ? string.Empty
        : _access.ItemOf(CornerIndex)?.Category ?? _access.Accessors.Describe?.Invoke(CornerIndex) ?? string.Empty;

    /// <summary>Anteil am Klang nach der Pad-Lage (0 … 1); NaN, solange eine Ecke leer ist.</summary>
    public double Weight => _access.Weight(CornerIndex);

    /// <summary>„46 %“ oder „—“.</summary>
    public string WeightText => double.IsNaN(Weight) ? "—" : (Weight * 100.0).ToString("0", CultureInfo.CurrentCulture) + " %";

    /// <summary>Vorheriges Preset (in der Kategorie des Klangs in der Ecke).</summary>
    public IRelayCommand PreviousCommand { get; }

    /// <summary>Nächstes Preset.</summary>
    public IRelayCommand NextCommand { get; }

    /// <summary>Liste öffnen.</summary>
    public IRelayCommand OpenCommand { get; }

    /// <summary>Liste schließen und die Wahl behalten (Enter, Klick außerhalb).</summary>
    public IRelayCommand CloseCommand { get; }

    /// <summary>Liste schließen und die vorherige Belegung zurückstellen (Esc).</summary>
    public IRelayCommand CancelCommand { get; }

    /// <summary>„Aktuellen Klang übernehmen“ (erster Eintrag der Liste und Knopf am Feld).</summary>
    public IRelayCommand StoreCurrentCommand { get; }

    /// <summary>Ecke leeren.</summary>
    public IRelayCommand ClearCommand { get; }

    /// <summary>↓ im Suchfeld: nächster Eintrag der Liste (klingt sofort).</summary>
    public IRelayCommand SelectNextCommand { get; }

    /// <summary>↑ im Suchfeld: vorheriger Eintrag der Liste.</summary>
    public IRelayCommand SelectPreviousCommand { get; }

    /// <summary>Die Liste ist offen.</summary>
    public bool IsOpen
    {
        get => _isOpen;
        set
        {
            if (value == _isOpen)
            {
                return;
            }

            if (value)
            {
                _snapshot = _access.Accessors.Snapshot(CornerIndex);
                _changedWhileOpen = false;
                _searchText = string.Empty;
                _categoryKey = _access.ItemOf(CornerIndex) is { } item ? SoundPresetBrowserViewModel.CategoryKeyOf(item) : SoundPresetBrowserViewModel.AllCategoryKey;
            }
            else
            {
                _snapshot = null;
            }

            SetProperty(ref _isOpen, value);
            OnPropertyChanged(nameof(SearchText));
            OnPropertyChanged(nameof(SelectedCategory));
            RaiseItemsChanged();
        }
    }

    /// <summary>Suchtext in der Liste.</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value ?? string.Empty))
            {
                RaiseItemsChanged();
            }
        }
    }

    /// <summary>Kategorien der Liste (dieselben wie auf der Seite „Klänge“).</summary>
    public IReadOnlyList<FmPresetCategoryViewModel> Categories => _access.Presets.Categories;

    /// <summary>Gewählte Kategorie (beim Öffnen die des Klangs in der Ecke).</summary>
    public FmPresetCategoryViewModel? SelectedCategory
    {
        get => Categories.FirstOrDefault(category => category.Key == _categoryKey) ?? (Categories.Count > 0 ? Categories[0] : null);
        set
        {
            string key = value?.Key ?? SoundPresetBrowserViewModel.AllCategoryKey;
            if (key != _categoryKey)
            {
                _categoryKey = key;
                OnPropertyChanged();
                RaiseItemsChanged();
            }
        }
    }

    /// <summary>Presets nach Kategorie und Suche, mit dem Klang der Ecke markiert.</summary>
    public IReadOnlyList<MorphCornerPresetItemViewModel> Items
    {
        get
        {
            FmPresetItemViewModel? current = _access.ItemOf(CornerIndex);
            Dictionary<string, string> elsewhere = [];
            for (int index = 0; index < MorphCornerAccess.CornerCount; index++)
            {
                if (index != CornerIndex && _access.ItemOf(index) is { } other)
                {
                    elsewhere.TryAdd(other.Identifier, string.Format(CultureInfo.CurrentCulture, _access.Text("Morph_CornerAlso"), _access.Pickers[index].Title.ToLower(CultureInfo.CurrentCulture)));
                }
            }

            return [.. _access.Presets.AllItems.Where(item => SoundPresetBrowserViewModel.Matches(item, _categoryKey, _searchText)).Select(item =>
            {
                bool isCurrent = ReferenceEquals(item, current);
                string note = isCurrent ? _access.Text("Morph_CornerNow") : elsewhere.TryGetValue(item.Identifier, out string? also) ? also : item.Category;
                return new MorphCornerPresetItemViewModel(item, isCurrent, note);
            })];
        }
    }

    /// <summary>Keine Treffer.</summary>
    public bool HasNoItems => Items.Count == 0;

    /// <summary>Gewählter Eintrag: Wählen (Klick, ↑ ↓) legt den Klang sofort in die Ecke.</summary>
    public MorphCornerPresetItemViewModel? SelectedItem
    {
        get => _selectedItem;
        set
        {
            if (!SetProperty(ref _selectedItem, value) || _isSyncing || value is null || value.IsCurrent)
            {
                return;
            }

            _access.Apply(CornerIndex, value.Item);
            _changedWhileOpen = true;
        }
    }

    internal void Refresh()
    {
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(NameText));
        OnPropertyChanged(nameof(CategoryText));
        OnPropertyChanged(nameof(Weight));
        OnPropertyChanged(nameof(WeightText));
        OnPropertyChanged(nameof(Categories));
        PreviousCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();
        ClearCommand.NotifyCanExecuteChanged();
        if (_isOpen)
        {
            RaiseItemsChanged();
        }
    }

    private void RaiseItemsChanged()
    {
        IReadOnlyList<MorphCornerPresetItemViewModel> items = Items;
        OnPropertyChanged(nameof(Items));
        OnPropertyChanged(nameof(HasNoItems));
        _isSyncing = true;
        try
        {
            SelectedItem = items.FirstOrDefault(item => item.IsCurrent);
        }
        finally
        {
            _isSyncing = false;
        }
    }

    private void MoveSelection(int direction)
    {
        IReadOnlyList<MorphCornerPresetItemViewModel> items = Items;
        if (items.Count == 0)
        {
            return;
        }

        int position = _selectedItem is null ? -1 : IndexOf(items, _selectedItem.Item);
        int next = position < 0 ? (direction > 0 ? 0 : items.Count - 1) : Math.Clamp(position + direction, 0, items.Count - 1);
        if (next != position)
        {
            SelectedItem = items[next];
        }
    }

    private static int IndexOf(IReadOnlyList<MorphCornerPresetItemViewModel> items, FmPresetItemViewModel item)
    {
        for (int index = 0; index < items.Count; index++)
        {
            if (ReferenceEquals(items[index].Item, item))
            {
                return index;
            }
        }

        return -1;
    }

    private void Cancel()
    {
        if (_isOpen && _changedWhileOpen)
        {
            _access.Restore(CornerIndex, _snapshot);
        }

        _changedWhileOpen = false;
        IsOpen = false;
    }

    private bool CanStep() => _access.Presets.AllItems.Count > 0;

    // Blättern in der Kategorie des Klangs in der Ecke; leer oder unbekannt: in der Kategorie des Hauptklangs.
    private void Step(int direction)
    {
        FmPresetItemViewModel? current = _access.ItemOf(CornerIndex);
        FmPresetItemViewModel? anchor = current ?? _access.Presets.CurrentItem;
        string categoryKey = anchor is null ? SoundPresetBrowserViewModel.AllCategoryKey : SoundPresetBrowserViewModel.CategoryKeyOf(anchor);
        List<FmPresetItemViewModel> list = [.. _access.Presets.AllItems.Where(item => SoundPresetBrowserViewModel.Matches(item, categoryKey, string.Empty))];
        if (list.Count == 0)
        {
            return;
        }

        int position = current is null ? -1 : list.IndexOf(current);
        int next = position < 0
            ? (direction > 0 ? 0 : list.Count - 1)
            : (((position + direction) % list.Count) + list.Count) % list.Count;
        _access.Apply(CornerIndex, list[next]);
    }
}

/// <summary>
/// Presetwechsel einer Spur mit Morph-Ecken: Mit „Ecken behalten“ ersetzt ein neues Preset nur den Grundklang – Pad-Modus,
/// Ecken und Pad-Lage bleiben. Liefert dazu den Hinweis für die Statuszeile.
/// </summary>
internal static class MorphCornerTransfer
{
    /// <summary>Instrumente mit Morph-Ecken.</summary>
    internal static bool Supports(InstrumentKind kind)
        => kind is InstrumentKind.Poly or InstrumentKind.Supersaw or InstrumentKind.Materia or InstrumentKind.Vector or InstrumentKind.Nebula or InstrumentKind.Prisma or InstrumentKind.Wavetable or InstrumentKind.MonoSynth or InstrumentKind.FmSynth or InstrumentKind.Keys or InstrumentKind.Organ;

    /// <summary>Ergebnis: der tatsächlich geladene Klang, Schlüssel des Hinweises (oder null) und der Name des neuen Klangs.</summary>
    internal readonly record struct Outcome(TrackSoundState Sound, string? NoticeKey, string SoundName);

    /// <summary>Bereitet einen Presetwechsel vor (nur gleiches Instrument und nur, wenn die Spur Ecken belegt hat).</summary>
    internal static Outcome Prepare(TrackDefinition current, TrackSoundState next, bool keepsCorners)
    {
        if (current.InstrumentKind != next.Kind || !Supports(next.Kind))
        {
            return new Outcome(next, null, string.Empty);
        }

        object before = InstrumentFactory.CreatePresetParameters(current);
        if (!CornersOf(before).Any(corner => corner is not null))
        {
            return new Outcome(next, null, string.Empty);
        }

        TrackDefinition nextDefinition = new() { InstrumentKind = next.Kind, PresetIdentifier = next.PresetIdentifier, InstrumentData = next.InstrumentData };
        object after = InstrumentFactory.CreatePresetParameters(nextDefinition);
        string name = NameOf(after) is { Length: > 0 } own ? own
            : InstrumentCatalog.PresetsFor(next.Kind).FirstOrDefault(preset => preset.Identifier == next.PresetIdentifier)?.Name.ForCulture(CultureInfo.CurrentCulture) ?? string.Empty;
        if (!keepsCorners)
        {
            return new Outcome(next, "Morph_CornersReplaced", name);
        }

        bool bringsOwnCorners = CornersOf(after).Any(corner => corner is not null);
        bool isMorphing = CornersOf(before).All(corner => corner is not null) && IsMorphMode(before);
        string data = KeepCorners(before, after);
        string? notice = bringsOwnCorners ? "Morph_KeptIgnored" : isMorphing ? "Morph_KeptBaseLoaded" : null;
        return new Outcome(next with { InstrumentData = data }, notice, name);
    }

    private static object?[] CornersOf(object parameters) => parameters switch
    {
        PolyParameters poly => poly.MorphCorners,
        SawParameters saw => saw.MorphCorners,
        MateriaParameters materia => materia.MorphCorners,
        VectorParameters vector => vector.MorphCorners,
        NebulaParameters nebula => nebula.MorphCorners,
        PrismaParameters prisma => prisma.MorphCorners,
        WaveParameters wave => wave.MorphCorners,
        MonoSynthParameters mono => mono.MorphCorners,
        FmPatch fm => fm.MorphCorners,
        KeysParameters keys => keys.MorphCorners,
        TonewheelOrganParameters organ => organ.MorphCorners,
        _ => [],
    };

    private static bool IsMorphMode(object parameters) => parameters switch
    {
        PolyParameters poly => poly.PadMode == PadMode.Morph,
        SawParameters saw => saw.PadMode == PadMode.Morph,
        MateriaParameters materia => materia.PadMode == PadMode.Morph,
        VectorParameters vector => vector.PadMode == PadMode.Morph,
        NebulaParameters nebula => nebula.PadMode == PadMode.Morph,
        PrismaParameters prisma => prisma.PadMode == PadMode.Morph,
        WaveParameters wave => wave.PadMode == PadMode.Morph,
        MonoSynthParameters mono => mono.PadMode == PadMode.Morph,
        FmPatch fm => fm.PadMode == PadMode.Morph,
        KeysParameters keys => keys.PadMode == PadMode.Morph,
        TonewheelOrganParameters organ => organ.PadMode == PadMode.Morph,
        _ => false,
    };

    private static string NameOf(object parameters) => parameters switch
    {
        PolyParameters poly => poly.Name,
        SawParameters saw => saw.Name,
        MateriaParameters materia => materia.Name,
        VectorParameters vector => vector.Name,
        NebulaParameters nebula => nebula.Name,
        PrismaParameters prisma => prisma.Name,
        WaveParameters wave => wave.Name,
        MonoSynthParameters mono => mono.Name,
        FmPatch fm => fm.Name,
        KeysParameters keys => keys.Name,
        TonewheelOrganParameters organ => organ.Name,
        _ => string.Empty,
    };

    // Neuer Grundklang, alte Ecken, alter Pad-Modus, alte Pad-Lage.
    private static string KeepCorners(object before, object after)
    {
        switch ((before, after))
        {
            case (PolyParameters from, PolyParameters to):
                to.PadMode = from.PadMode;
                to.PadX = from.PadX;
                to.PadY = from.PadY;
                to.MorphCorners = [.. from.MorphCorners.Select(corner => corner?.Clone())];
                return PolySerializer.Encode(to);
            case (SawParameters from, SawParameters to):
                to.PadMode = from.PadMode;
                to.PadX = from.PadX;
                to.PadY = from.PadY;
                to.MorphCorners = [.. from.MorphCorners.Select(corner => corner?.Clone())];
                return SawSerializer.Encode(to);
            case (MateriaParameters from, MateriaParameters to):
                to.PadMode = from.PadMode;
                to.PadX = from.PadX;
                to.PadY = from.PadY;
                to.MorphCorners = [.. from.MorphCorners.Select(corner => corner?.Clone())];
                return MateriaSerializer.Encode(to);
            case (VectorParameters from, VectorParameters to):
                to.PadMode = from.PadMode;
                to.PadX = from.PadX;
                to.PadY = from.PadY;
                to.MorphCorners = [.. from.MorphCorners.Select(corner => corner?.Clone())];
                return VectorSerializer.Encode(to);
            case (NebulaParameters from, NebulaParameters to):
                to.PadMode = from.PadMode;
                to.PadX = from.PadX;
                to.PadY = from.PadY;
                to.MorphCorners = [.. from.MorphCorners.Select(corner => corner?.Clone())];
                return NebulaSerializer.Encode(to);
            case (PrismaParameters from, PrismaParameters to):
                to.PadMode = from.PadMode;
                to.PadX = from.PadX;
                to.PadY = from.PadY;
                to.MorphCorners = [.. from.MorphCorners.Select(corner => corner?.Clone())];
                return PrismaSerializer.Encode(to);
            case (WaveParameters from, WaveParameters to):
                to.PadMode = from.PadMode;
                to.PadX = from.PadX;
                to.PadY = from.PadY;
                to.MorphCorners = [.. from.MorphCorners.Select(corner => corner?.Clone())];
                return WaveSerializer.Encode(to);
            case (MonoSynthParameters from, MonoSynthParameters to):
                to.PadMode = from.PadMode;
                to.PadX = from.PadX;
                to.PadY = from.PadY;
                to.MorphCorners = [.. from.MorphCorners.Select(corner => corner?.Clone())];
                return MonoSynthSerializer.Encode(to);
            case (FmPatch from, FmPatch to):
                to.PadMode = from.PadMode;
                to.PadX = from.PadX;
                to.PadY = from.PadY;
                to.MorphCorners = [.. from.MorphCorners.Select(corner => corner?.Clone())];
                return FmPatchSerializer.Encode(to);
            case (KeysParameters from, KeysParameters to):
                to.PadMode = from.PadMode;
                to.PadX = from.PadX;
                to.PadY = from.PadY;
                to.MorphCorners = [.. from.MorphCorners.Select(corner => corner?.Clone())];
                return KeysSerializer.Encode(to);
            case (TonewheelOrganParameters from, TonewheelOrganParameters to):
                to.PadMode = from.PadMode;
                to.PadX = from.PadX;
                to.PadY = from.PadY;
                to.MorphCorners = [.. from.MorphCorners.Select(corner => corner?.Clone())];
                return OrganSerializer.Encode(to);
            default:
                throw new ArgumentException("Instrument ohne Morph-Ecken.", nameof(before));
        }
    }
}
