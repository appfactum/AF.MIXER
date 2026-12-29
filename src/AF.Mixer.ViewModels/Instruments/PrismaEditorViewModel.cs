using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Instruments.Prisma;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Seiten des Editors von AF Prisma.</summary>
public enum PrismaEditorPage
{
    /// <summary>Klang: Signalweg mit neun Modulen, Detailfeld, Pad und Modulationsleiste.</summary>
    Sound,

    /// <summary>Chorus, Delay, Hall.</summary>
    Effects,

    /// <summary>Klänge, Ebenen, Split und Stimmenzahl.</summary>
    Presets,
}

/// <summary>Preset-Bibliothek und Dialoge für den Editor von AF Prisma.</summary>
/// <param name="Library">Eigene Klänge (Presets\Prisma).</param>
/// <param name="Dialogs">Dialoge (Namen eingeben, Fragen).</param>
/// <param name="Files">Datei-Dialoge (Aufnahmen laden).</param>
/// <param name="ReportStatus">Meldung in der Statuszeile.</param>
/// <param name="Voice">Auswahl des Live-Eingangs.</param>
/// <param name="Sources">Klänge anderer Spuren und Audio-Clips, die sich als Aufnahme übernehmen lassen.</param>
public sealed record PrismaEditorServices(PrismaPresetLibrary Library, IDialogService Dialogs, IFileDialogService Files, Action<string> ReportStatus, Voices.VoiceSourceViewModel? Voice = null, Func<IReadOnlyList<NebulaSourceOffer>>? Sources = null);

/// <summary>
/// Editor von AF Prisma im Instrumentfenster: Seiten Klang, Effekte und Klänge. Auf „Klang“ oben der Signalweg aus neun
/// Karten, darunter das Prisma mit den austretenden Teiltönen, Spektrum und Relief, dann das Detailfeld der gewählten Karte
/// mit Verwandlung, Pad oder Live-Eingang und unten die Modulationsleiste. Alle Stufen sehen dieselbe Oberfläche.
/// </summary>
public sealed partial class PrismaEditorViewModel : ObservableObject, ISoundPresetHost, ISoundEditor
{
    private readonly TrackViewModel _track;
    private readonly InstrumentCardViewModel _card;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private readonly PrismaEditorServices? _services;
    private readonly WholeSoundEditor _whole;
    private PrismaParameters _sound;
    private string _soundData;
    private PrismaParameters _referenceSound;
    private PrismaEditorPage _page;
    private string _voicesText = string.Empty;

    /// <summary>Erzeugt den Editor für eine Spur mit AF Prisma.</summary>
    public PrismaEditorViewModel(TrackViewModel track, InstrumentCardViewModel card, ILocalizationService localizationService, UndoHistory undoHistory, AreaLevel level, PrismaEditorServices? services = null)
    {
        _track = track;
        _card = card;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
        _services = services;
        _whole = new WholeSoundEditor(this);
        Level = level;
        _sound = LoadStoredSound();
        _soundData = PrismaSerializer.Encode(_sound);
        _referenceSound = LoadReferenceSound();
        RevertToPresetCommand = new RelayCommand(RevertToPreset, () => IsEdited);
        StepEditor = new PrismaStepEditorViewModel(this);
        SourceChips = [.. Enumerable.Range(0, PrismaParameters.SourceCount).Select(index => new PrismaSourceChipViewModel(this, index))];
        Shares = [.. Enum.GetValues<PrismaMorphShare>().Select(share => new PrismaShareViewModel(this, share))];
        DrawnEditor = new PrismaDrawnEditorViewModel(this);
        Travels = options("source.travel", sound => selected(sound).Travel, (sound, value) => selected(sound).Travel = value);
        MorphModes = [.. new[] { false, true }.Select(isSplit => new PrismaOptionViewModel(Text(isSplit ? "Prisma_MorphSplit" : "Prisma_MorphTogether"), "PrismaMorphMode",
            () => _sound.IsMorphSplit == isSplit, () => ChangeWhole("morph.mode", sound => splitMorph(sound, isSplit))))];
        MagnetTargets = options("magnet.target", sound => sound.MagnetTarget, (sound, value) => sound.MagnetTarget = value);
        ReliefTypes = options("relief.type", sound => sound.Relief, chooseRelief);
        FanPatterns = options("fan", sound => sound.Fan, (sound, value) => sound.Fan = value);
        CaptureLiveCommand = new RelayCommand(captureLive, () => IsLiveSource);
        VariationCommand = new RelayCommand(vary);
        NewSoundCommand = new RelayCommand(startNewSound);
        Voices = [.. Enumerable.Range(0, PrismaSynthesizer.MaximumVoices).Select(index => new PolyVoiceFieldViewModel(index))];
        SynthSections = BuildSynthSections();
        ModulationSections = BuildModulationSections();
        Slots = [.. Enumerable.Range(0, PrismaParameters.MatrixSlotCount).Select(index => new PrismaSlotViewModel(this, index))];
        PadAssignments = [.. Enumerable.Range(0, 9).Select(CreatePadAssignment)];
        EffectSections = BuildEffectSections();
        SoundSections = BuildSoundSections();
        Corners = [.. Enumerable.Range(0, 4).Select(index => new PrismaMorphCornerViewModel(this, index))];
        Pad = new SoundPadViewModel(_whole, track, card, PadAssignments[0], PadAssignments[3]);
        Presets = new SoundPresetBrowserViewModel(this, services?.Library, services?.Dialogs, services?.ReportStatus);
        BuildModules();
        card.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(InstrumentCardViewModel.IsEditedPreset) or nameof(InstrumentCardViewModel.CanCompareWithPreset))
            {
                Pad.Refresh();
                RevertToPresetCommand.NotifyCanExecuteChanged();
            }
        };
        track.SoundChanged += (_, _) => Reload();
    }

    /// <summary>Komplexitätsstufe des Bereichs „Editor“.</summary>
    public AreaLevel Level { get; }

    /// <summary>AF Prisma zeigt auf allen Stufen dieselbe Oberfläche mit allen Reglern.</summary>
    public bool IsExpert => true;

    /// <summary>Seite „Klang“ zu sehen.</summary>
    public bool ShowsSoundPage => _page == PrismaEditorPage.Sound;

    /// <summary>Effekte zu sehen.</summary>
    public bool ShowsEffectsPage => _page == PrismaEditorPage.Effects;

    /// <summary>Klänge zu sehen.</summary>
    public bool ShowsPresetsPage => _page == PrismaEditorPage.Presets;

    /// <summary>Aktuelle Sprache.</summary>
    public CultureInfo Culture => _localizationService.CurrentCulture;

    /// <summary>Bearbeiteter Klang (ohne Schnellregler). Nur lesen; ändern über die Bedienelemente.</summary>
    public PrismaParameters Sound => _sound;

    /// <summary>Gezeigte Ebene (A oder, wenn vorhanden, B).</summary>
    public PrismaParameters Layer => _sound;

    /// <summary>Grundklang für „Doppelklick setzt zurück“.</summary>
    public PrismaParameters ReferenceSound => _referenceSound;

    /// <summary>Die Schritte zum Zeichnen.</summary>
    public PrismaStepEditorViewModel StepEditor { get; }

    /// <summary>Verändert den Klang in sinnvollen Grenzen (ein Rückgängig-Schritt).</summary>
    public IRelayCommand VariationCommand { get; }

    /// <summary>Beginnt einen neuen Klang aus Stimme und Glocke (ein Rückgängig-Schritt).</summary>
    public IRelayCommand NewSoundCommand { get; }

    /// <summary>Kästen des Signalwegs in Signalfluss-Reihenfolge (Inhalt der Module).</summary>
    public IReadOnlyList<MonoSectionViewModel> SynthSections { get; }

    /// <summary>Kästen der Modulation (LFOs, Vibrato, Makros, MPE; Inhalt der Reiter der Modulationsleiste).</summary>
    public IReadOnlyList<MonoSectionViewModel> ModulationSections { get; }

    /// <summary>Die 16 Plätze der Matrix.</summary>
    public IReadOnlyList<PrismaSlotViewModel> Slots { get; }

    /// <summary>Ziele der Pad-Achsen (je drei für X, Y, Z; als Matrix-Plätze von Ebene A gespeichert).</summary>
    public IReadOnlyList<MonoPadAssignmentViewModel> PadAssignments { get; }

    /// <summary>Pad-Ziele nach Achsen gruppiert.</summary>
    public IReadOnlyList<OrganPadAxisGroup> PadAxisGroups =>
        [.. Enumerable.Range(0, 3).Select(axis => new OrganPadAxisGroup(((PadAxis)axis).ToString(), [.. PadAssignments.Skip(axis * 3).Take(3)]))];

    /// <summary>Die vier Ecken des Morph-Modus.</summary>
    public IReadOnlyList<PrismaMorphCornerViewModel> Corners { get; }

    /// <summary>Morph-Modus gewählt.</summary>
    public bool IsMorphMode => _sound.PadMode == PadMode.Morph;

    /// <summary>Kästen der Effektseite.</summary>
    public IReadOnlyList<MonoSectionViewModel> EffectSections { get; }

    /// <summary>Kästen der Klänge-Seite (Ebenen, Stimmen).</summary>
    public IReadOnlyList<MonoSectionViewModel> SoundSections { get; }

    /// <summary>Das X/Y-Pad.</summary>
    public SoundPadViewModel Pad { get; }

    /// <summary>Seite „Klänge“.</summary>
    public SoundPresetBrowserViewModel Presets { get; }

    /// <summary>Stimmenanzeige: ein Feld je Stimme (sichtbar: die Stimmenzahl des Klangs).</summary>
    public IReadOnlyList<PolyVoiceFieldViewModel> Voices { get; }

    /// <summary>Felder der Stimmenzahl des Klangs.</summary>
    public IReadOnlyList<PolyVoiceFieldViewModel> VisibleVoices => [.. Voices.Take(_sound.VoiceCount)];

    /// <summary>„5 von 16 Stimmen klingen“.</summary>
    public string VoicesText => _voicesText;

    /// <summary>Gezeigte Seite.</summary>
    public PrismaEditorPage Page
    {
        get => _page;
        set
        {
            if (SetProperty(ref _page, value))
            {
                RaisePageChanged();
            }
        }
    }

    /// <summary>Seite „Klang“ ist gewählt.</summary>
    public bool IsSoundPage
    {
        get => _page == PrismaEditorPage.Sound;
        set => SelectPage(value, PrismaEditorPage.Sound);
    }

    /// <summary>Seite „Effekte“ ist gewählt.</summary>
    public bool IsEffectsPage
    {
        get => _page == PrismaEditorPage.Effects;
        set => SelectPage(value, PrismaEditorPage.Effects);
    }

    /// <summary>Seite „Klänge“ ist gewählt.</summary>
    public bool IsPresetsPage
    {
        get => _page == PrismaEditorPage.Presets;
        set => SelectPage(value, PrismaEditorPage.Presets);
    }

    /// <summary>Name des Klangs.</summary>
    public string SoundName
    {
        get => _sound.Name;
        set => ChangeWhole("name", sound => sound.Name = (value ?? string.Empty).Trim());
    }

    /// <summary>Im Morph-Modus klingen die vier Ecken; die Regler bearbeiten den Grundklang.</summary>
    public bool IsMorphActive => _sound.PadMode == PadMode.Morph && _sound.MorphCorners.All(corner => corner is not null);

    /// <summary>Der Klang weicht vom Werks-Preset bzw. vom eigenen Preset ab.</summary>
    public bool IsEdited => _card.IsEditedPreset
        || (_services?.Library.Find(Definition.PresetIdentifier) is UserPreset own && !string.Equals(own.Data, Definition.InstrumentData, StringComparison.Ordinal));

    /// <summary>Zurück zum unveränderten Preset (rückgängig zu machen).</summary>
    public IRelayCommand RevertToPresetCommand { get; }

    /// <summary>Kennung des gespielten Presets.</summary>
    public string CurrentPresetIdentifier => Definition.PresetIdentifier;

    InstrumentKind ISoundPresetHost.Kind => InstrumentKind.Prisma;

    ILocalizationService ISoundPresetHost.Localization => _localizationService;

    object ISoundEditor.EditedSound => Layer;

    object ISoundEditor.ReferenceEditedSound => _referenceSound;

    void ISoundEditor.ChangeSound(string mergeKey, Action<object> apply) => Change(mergeKey, layer => apply(layer));

    bool ISoundEditor.KeepsInactiveControls => true;

    /// <summary>Das Instrument in der Engine (für die Stimmenanzeige; nur lesen).</summary>
    internal PrismaSynthesizer? Synthesizer => _track.Runtime.InstrumentNode.Instrument as PrismaSynthesizer;

    /// <summary>Bearbeiter des ganzen Klangs (Stimmen, Ebenen, Effekte, Pad).</summary>
    internal ISoundEditor Whole => _whole;

    private TrackDefinition Definition => _track.Runtime.Definition;

    /// <summary>Text zu einem Schlüssel.</summary>
    public string Text(string key) => _localizationService[key];

    void ISoundPresetHost.LoadSound(TrackSoundState sound, string descriptionKey) => _ = _track.ApplySoundAsync(sound, descriptionKey);

    string ISoundPresetHost.EncodeSoundForSaving(string name) => PrismaSerializer.Encode(SoundWithCardMacros(name.Trim()));

    void ISoundPresetHost.UseUserPreset(UserPreset preset)
    {
        Definition.InstrumentData = preset.Data;
        Definition.PresetIdentifier = preset.Identifier;
        Definition.InstrumentMacros.Clear();
        _card.RefreshEngine();
        Reload();
    }

    /// <summary>
    /// Liest die Stimmen der Engine neu (Anzeige, etwa 30-mal je Sekunde aus der Ansicht): welche klingen, zu welcher
    /// Ebene sie gehören und wie weit ihre Vintage-Streuung reicht.
    /// </summary>
    public void RefreshLive()
    {
        PrismaSynthesizer? synthesizer = Synthesizer;
        int count = _sound.VoiceCount;
        int sounding = 0;
        for (int index = 0; index < Voices.Count; index++)
        {
            PrismaVoice? voice = synthesizer is not null && index < synthesizer.VoiceList.Count ? synthesizer.VoiceList[index] : null;
            bool isSounding = voice?.IsActive == true && index < count;
            sounding += isSounding ? 1 : 0;
            Voices[index].Update(isSounding, false, 0.0, 0.0);
        }

        string text = string.Format(Culture, Text("Poly_VoicesSounding"), sounding, count);
        if (text != _voicesText)
        {
            _voicesText = text;
            OnPropertyChanged(nameof(VoicesText));
        }

        // Laufender Schritt der Schritte: in der Leiste und im Bild des Reiters.
        if (StepEditor.UpdateLive(sounding > 0 ? synthesizer?.LiveStep ?? -1 : -1))
        {
            _modulators.FirstOrDefault(modulator => modulator.BarEditor is not null)?.Visual.Refresh();
        }

        VoiceSource?.RefreshLive();
        refreshPartialCount(synthesizer);
        RefreshLiveControls(Environment.TickCount64);
    }

    /// <summary>
    /// Der Klang so, wie er gerade klingt: mit den Reglern der Karte. Im Morph-Modus nur mit der Pad-Lage (die Ecken
    /// bleiben erhalten).
    /// </summary>
    internal PrismaParameters SoundWithCardMacros(string name)
    {
        PrismaParameters named = _sound.Clone();
        named.Name = name;
        Dictionary<string, double> macros = Definition.InstrumentMacros;
        if (named.PadMode == PadMode.Morph)
        {
            named.PadX = macros.TryGetValue("padX", out double x) ? x / 100.0 : named.PadX;
            named.PadY = macros.TryGetValue("padY", out double y) ? y / 100.0 : named.PadY;
            named.PadZ = macros.TryGetValue("padZ", out double z) ? z / 100.0 : named.PadZ;
            return named.Normalize();
        }

        PrismaMacros.Apply(named, (identifier, fallback) => macros.TryGetValue(identifier, out double value) ? value : fallback);
        return named.Normalize();
    }

    /// <summary>Ändert die gezeigte Ebene (ein Rückgängig-Schritt; schnelle Folgeänderungen desselben Werts verschmelzen).</summary>
    internal void Change(string mergeKey, Action<PrismaParameters> apply)
        => ChangeWhole(mergeKey, apply);

    /// <summary>Ändert den ganzen Klang (Ebenen, Stimmen, Effekte, Pad).</summary>
    internal void ChangeWhole(string mergeKey, Action<PrismaParameters> apply)
    {
        PrismaParameters changed = _sound.Clone();
        apply(changed);
        changed.Normalize();
        string newData = PrismaSerializer.Encode(changed);
        string previousData = Definition.InstrumentData;
        if (newData == _soundData)
        {
            return;
        }

        StoreData(newData);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "prisma." + mergeKey, previousData, newData, StoreData, "Edit_PrismaSound"));
    }

    /// <summary>Liest den Klang neu aus der Spur (anderes Preset, Rückgängig).</summary>
    public void Reload()
    {
        _sound = LoadStoredSound();
        _soundData = PrismaSerializer.Encode(_sound);
        _referenceSound = LoadReferenceSound();
        RefreshAll();
    }

    /// <summary>Fenster geschlossen: eine vom Pad gehaltene Note beenden.</summary>
    public void EndAudition() => Pad.ReleaseHeldNote();

    // ---- Formatierung ----

    internal string Hertz(double value) => value >= 1_000.0
        ? (value / 1_000.0).ToString(value >= 10_000.0 ? "0.0" : "0.00", Culture) + " kHz"
        : value.ToString(value >= 100.0 ? "0" : "0.0", Culture) + " Hz";

    internal string Milliseconds(double value) => value >= 1_000.0
        ? (value / 1_000.0).ToString("0.00", Culture) + " s"
        : value.ToString(value >= 10.0 ? "0" : "0.0", Culture) + " ms";

    internal string Seconds(double value) => value.ToString("0.0", Culture) + " s";

    internal string Percent(double fraction) => (fraction * 100.0).ToString("0", Culture) + " %";

    internal string SignedPercent(double fraction) => (fraction * 100.0).ToString("+0;−0;0", Culture) + " %";

    internal string Octaves(double value) => value.ToString("+0.0;−0.0;0.0", Culture) + " " + Text("Mono_UnitOctaves");

    internal string Semitones(double value) => value.ToString("+0;−0;0", Culture) + " " + Text("Mono_UnitSemitones");

    internal string Cents(double value) => value.ToString("+0;−0;0", Culture) + " ct";

    internal string Decibels(double value) => value.ToString("+0.0;−0.0;0.0", Culture) + " dB";

    internal string Count(double value) => value.ToString("0", Culture);

    internal string EnumName<TEnum>(TEnum value)
        where TEnum : struct, Enum
        => Text("Prisma_" + typeof(TEnum).Name + "_" + value.ToString());

    internal Func<int, string> EnumNames<TEnum>()
        where TEnum : struct, Enum
        => index => EnumName((TEnum)Enum.ToObject(typeof(TEnum), index));

    internal static int EnumCount<TEnum>()
        where TEnum : struct, Enum
        => Enum.GetValues<TEnum>().Length;

    internal void RefreshAll()
    {
        foreach (MonoSectionViewModel section in SynthSections.Concat(ModulationSections).Concat(EffectSections).Concat(SoundSections))
        {
            section.Refresh();
        }

        StepEditor?.Refresh();
        refreshSources();
        foreach (PrismaSlotViewModel slot in Slots)
        {
            slot.Refresh();
        }

        foreach (MonoPadAssignmentViewModel assignment in PadAssignments)
        {
            assignment.Destination.Refresh();
            assignment.Amount.Refresh();
        }

        foreach (PrismaMorphCornerViewModel corner in Corners)
        {
            corner.Refresh();
        }

        Pad?.Refresh();
        Presets?.Refresh();
        RefreshModuleSummaries();
        OnPropertyChanged(nameof(SoundName));
        OnPropertyChanged(nameof(IsMorphActive));
        OnPropertyChanged(nameof(IsMorphMode));
        OnPropertyChanged(nameof(IsEdited));
        OnPropertyChanged(nameof(Layer));
        OnPropertyChanged(nameof(IsLiveFrozen));
        OnPropertyChanged(nameof(IsLiveSource));
        CaptureLiveCommand?.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(VisibleVoices));
        RevertToPresetCommand.NotifyCanExecuteChanged();
    }

    private void SelectPage(bool isSelected, PrismaEditorPage page)
    {
        if (isSelected)
        {
            Page = page;
        }
    }

    private void RaisePageChanged()
    {
        OnPropertyChanged(nameof(IsSoundPage));
        OnPropertyChanged(nameof(IsEffectsPage));
        OnPropertyChanged(nameof(IsPresetsPage));
        OnPropertyChanged(nameof(ShowsSoundPage));
        OnPropertyChanged(nameof(ShowsEffectsPage));
        OnPropertyChanged(nameof(ShowsPresetsPage));
    }

    private PrismaParameters LoadStoredSound()
    {
        TrackDefinition definition = Definition;
        if (PrismaSerializer.TryDecode(definition.InstrumentData) is { } stored)
        {
            return stored;
        }

        PrismaParameters preset = (PrismaPresets.FindByIdentifier(definition.PresetIdentifier) ?? PrismaPresets.Default).CreateParameters();
        if (string.IsNullOrEmpty(preset.Name))
        {
            preset.Name = InstrumentCatalog.DescribeSound(definition, Culture);
        }

        return preset.Normalize();
    }

    private PrismaParameters LoadReferenceSound()
    {
        if (_services?.Library.Find(Definition.PresetIdentifier) is UserPreset own && PrismaSerializer.TryDecode(own.Data) is { } ownSound)
        {
            return ownSound;
        }

        return (PrismaPresets.FindByIdentifier(Definition.PresetIdentifier) ?? PrismaPresets.Default).CreateParameters().Normalize();
    }

    private void StoreData(string instrumentData)
    {
        Definition.InstrumentData = instrumentData;
        _sound = LoadStoredSound();
        _soundData = PrismaSerializer.Encode(_sound);
        _card.RefreshEngine();
        RefreshAll();
    }

    private void RevertToPreset()
    {
        if (!IsEdited)
        {
            return;
        }

        string previousData = Definition.InstrumentData;
        string presetData = _services?.Library.Find(Definition.PresetIdentifier)?.Data ?? string.Empty;
        StoreData(presetData);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "prisma.revert", previousData, presetData, StoreData, "Edit_PrismaSound"));
    }

    // Bearbeiter des ganzen Klangs: Stimmen, Ebenen, Effekte und Pad gehören nicht zu einer Ebene.
    private sealed class WholeSoundEditor(PrismaEditorViewModel owner) : ISoundPadHost
    {
        public object EditedSound => owner._sound;

        public object ReferenceEditedSound => owner._referenceSound;

        public object? LiveSound => owner._liveWhole;

        public object? StaticSound => owner._liveWhole is null ? null : owner._staticWhole;

        public bool IsExpert => owner.IsExpert;

        public CultureInfo Culture => owner.Culture;

        public IReadOnlyList<string> PadCornerNames => [.. owner._sound.MorphCorners.Select(corner => corner is null
            ? owner.Text("Mono_CornerEmpty")
            : string.IsNullOrWhiteSpace(corner.Name) ? owner.Text("Mono_CornerSet") : corner.Name)];

        public string Text(string key) => owner.Text(key);

        public void ChangeSound(string mergeKey, Action<object> apply) => owner.ChangeWhole(mergeKey, sound => apply(sound));

        public bool KeepsInactiveControls => true;

        public IReadOnlyList<string> PadTargetNames(PadAxis axis)
        {
            PrismaModSource source = PadSource(axis);
            return [.. owner._sound.Matrix
                .Where(slot => slot.IsActive && slot.Source == source)
                .Select(slot => owner.EnumName(slot.Destination))];
        }
    }
}
