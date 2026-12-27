using AF.Mixer.Dsp.Vocoder;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Voices;

/// <summary>Spur, die als Stimme in Frage kommt.</summary>
/// <param name="Identifier">Kennung.</param>
/// <param name="Name">Name.</param>
public sealed record VoiceTrackChoice(Guid Identifier, string Name);

/// <summary>Live-Eingang, der als Stimme in Frage kommt.</summary>
/// <param name="Name">Name zum Anzeigen.</param>
/// <param name="Source">Quelle.</param>
/// <param name="Channel">Kanal.</param>
public sealed record VoiceInputChoice(string Name, RecordingSourceDefinition Source, int Channel);

/// <summary>
/// Wo eine Stimme eingestellt ist: an der Spur (AF Mono, AF Poly, AF Rack) oder an einem Vocoder-Effekt.
/// </summary>
/// <param name="OwnerTrackIdentifier">Spur, zu der der Vocoder gehört (kann nicht ihre eigene Stimme sein); leer bei Bussen.</param>
/// <param name="Target">Objekt im Projekt (Spur oder Effekt), für Rückgängig.</param>
/// <param name="Read">Liest die Einstellung.</param>
/// <param name="Write">Schreibt die Einstellung.</param>
/// <param name="Meter">Messwerte der Engine; null, solange nichts läuft.</param>
public sealed record VoiceSlot(Guid OwnerTrackIdentifier, object Target, Func<VoiceSourceDefinition?> Read, Action<VoiceSourceDefinition?> Write, Func<VoiceMeter?> Meter);

/// <summary>Was die Auswahl der Stimme vom Hauptfenster braucht.</summary>
public interface IVoiceSourceHost
{
    /// <summary>Texte.</summary>
    ILocalizationService VoiceTexts { get; }

    /// <summary>Spuren des Projekts.</summary>
    IReadOnlyList<VoiceTrackChoice> VoiceTracks { get; }

    /// <summary>Live-Eingänge: Kanäle des Interfaces und weitere Aufnahmegeräte.</summary>
    IReadOnlyList<VoiceInputChoice> VoiceInputs { get; }

    /// <summary>Übernimmt eine Einstellung als Rückgängig-Schritt; baut das Projekt neu auf, wenn sich die Stimmspur ändert.</summary>
    void ChangeVoice(VoiceSlot slot, VoiceSourceDefinition? voice);

    /// <summary>Lässt eine Audiodatei als Stimme wählen.</summary>
    void PickVoiceFile(VoiceSlot slot);

    /// <summary>Fragt nach einem Satz und lässt ihn sprechen.</summary>
    Task SpeakPhraseAsync(VoiceSlot slot);

    /// <summary>Legt eine Audiospur an, die das Mikrofon aufnimmt, und benutzt sie als Stimme.</summary>
    void RecordVoiceOnTrack(VoiceSlot slot);

    /// <summary>Öffnet die Audio-Einstellungen.</summary>
    void ShowVoiceAudioSettings();

    /// <summary>Hinweis zu einer Stimme (Spur oder Datei fehlt, kein Eingang …) oder leer.</summary>
    string VoiceHint(VoiceSourceDefinition voice);

    /// <summary>Die Spur ist stummgeschaltet.</summary>
    bool IsVoiceTrackMuted(Guid trackIdentifier);

    /// <summary>Schaltet die Stimmspur stumm oder laut.</summary>
    void SetVoiceTrackMuted(Guid trackIdentifier, bool isMuted);
}

/// <summary>
/// Auswahl der Stimme eines Vocoders: andere Spur, Mikrofon, Datei oder Satz (mitgeliefert oder getippt), dazu Pegel,
/// Zischlaut und das Bild der Bänder. Dieselbe Auswahl steht in AF Mono, AF Poly, AF Rack und am Vocoder-Effekt.
/// </summary>
public sealed class VoiceSourceViewModel : ObservableObject
{
    private readonly IVoiceSourceHost _host;
    private readonly VoiceSlot _slot;
    private readonly double[] _bars = new double[VocoderCore.MaximumBands];

    /// <summary>Erzeugt die Auswahl.</summary>
    public VoiceSourceViewModel(IVoiceSourceHost host, VoiceSlot slot)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(slot);
        _host = host;
        _slot = slot;
        Bands = new ModuleVisualViewModel(bandsVisual);
        SpeakCommand = new AsyncRelayCommand(() => _host.SpeakPhraseAsync(_slot));
        RecordOnTrackCommand = new RelayCommand(() => _host.RecordVoiceOnTrack(_slot));
    }

    /// <summary>Aktuelle Einstellung (ohne Wahl: der mitgelieferte Satz).</summary>
    public VoiceSourceDefinition Voice => _slot.Read() ?? new VoiceSourceDefinition();

    /// <summary>Stimme aus einer Spur.</summary>
    public bool IsTrack
    {
        get => Voice.Kind == VoiceSourceKind.Track;
        set => chooseKind(value, IsTrack, VoiceSourceKind.Track);
    }

    /// <summary>Stimme vom Mikrofon.</summary>
    public bool IsMicrophone
    {
        get => Voice.Kind == VoiceSourceKind.Microphone;
        set => chooseKind(value, IsMicrophone, VoiceSourceKind.Microphone);
    }

    /// <summary>Stimme aus einer Audiodatei.</summary>
    public bool IsFile
    {
        get => Voice is { Kind: VoiceSourceKind.Sample, Phrase.Length: 0 };
        set => chooseKind(value, IsFile, VoiceSourceKind.Sample);
    }

    /// <summary>Gesprochener Satz: mitgeliefert oder getippt.</summary>
    public bool IsPhrase
    {
        get => Voice.Kind == VoiceSourceKind.BuiltIn || Voice is { Kind: VoiceSourceKind.Sample, Phrase.Length: > 0 };
        set => chooseKind(value, IsPhrase, VoiceSourceKind.BuiltIn);
    }

    /// <summary>Es spielt eine Aufnahme (Datei oder Satz): Start und Tempo lassen sich einstellen.</summary>
    public bool IsRecording => IsFile || IsPhrase;

    /// <summary>Name der gewählten Stimme.</summary>
    public string SourceText
    {
        get
        {
            VoiceSourceDefinition voice = Voice;
            switch (voice.Kind)
            {
                case VoiceSourceKind.Track:
                    return _host.VoiceTracks.FirstOrDefault(track => track.Identifier == voice.TrackIdentifier)?.Name ?? text("Voice_ChooseTrack");
                case VoiceSourceKind.Microphone:
                    return _host.VoiceInputs.FirstOrDefault(input => isSame(input, voice))?.Name
                        ?? (voice.Input.DisplayName.Length > 0 ? voice.Input.DisplayName : text("Voice_ChooseInput"));
                case VoiceSourceKind.Sample when voice.Phrase.Length > 0:
                    return "„" + voice.Phrase + "“";
                case VoiceSourceKind.Sample:
                    return voice.FilePath.Length > 0 ? Path.GetFileNameWithoutExtension(voice.FilePath) : text("Voice_ChooseFile");
                default:
                    return (BuiltInVoices.All.FirstOrDefault(phrase => phrase.Identifier == voice.BuiltInIdentifier) ?? BuiltInVoices.All[0]).Name.ForCulture(culture);
            }
        }
    }

    /// <summary>Art und Name in einem („Spur: Gesang“), für schmale Karten.</summary>
    public string SummaryText => text(IsTrack ? "Voice_Track" : IsMicrophone ? "Voice_Microphone" : IsFile ? "Voice_File" : "Voice_Phrase") + ": " + SourceText;

    /// <summary>Auswahl innerhalb der gewählten Art.</summary>
    public IReadOnlyList<MenuEntryViewModel> SourceMenu
        => IsTrack ? trackMenu() : IsMicrophone ? inputMenu() : IsFile ? fileMenu() : phraseMenu();

    /// <summary>Die ganze Auswahl in einem Menü (AF Rack, Effekt-Karte).</summary>
    public IReadOnlyList<MenuEntryViewModel> FullMenu
    {
        get
        {
            List<MenuEntryViewModel> entries =
            [
                MenuEntryViewModel.Submenu(text("Voice_Track"), trackMenu()),
                MenuEntryViewModel.Submenu(text("Voice_Microphone"), inputMenu()),
                MenuEntryViewModel.Submenu(text("Voice_File"), fileMenu()),
                MenuEntryViewModel.Submenu(text("Voice_Phrase"), phraseMenu()),
                MenuEntryViewModel.Separator(),
            ];
            if (IsTrack)
            {
                entries.Add(MenuEntryViewModel.Item(text("Voice_PreFader"), new RelayCommand(() => IsPreFader = !IsPreFader), IsPreFader));
                entries.Add(MenuEntryViewModel.Item(text("Voice_TrackMuted"), new RelayCommand(() => IsTrackMuted = !IsTrackMuted), IsTrackMuted));
            }
            else if (IsMicrophone)
            {
                entries.Add(MenuEntryViewModel.Item(text("Voice_RecordOnTrack"), RecordOnTrackCommand));
            }
            else
            {
                entries.Add(MenuEntryViewModel.Item(text("Voice_Retrigger"), new RelayCommand(() => IsRetriggered = !IsRetriggered), IsRetriggered));
                entries.Add(MenuEntryViewModel.Item(text("Voice_Loop"), new RelayCommand(() => IsLooped = !IsLooped), IsLooped));
                entries.Add(MenuEntryViewModel.Item(text("Voice_Fit"), new RelayCommand(() => IsTempoFitted = !IsTempoFitted), IsTempoFitted));
            }

            return entries;
        }
    }

    /// <summary>Stimmspur vor dem Fader abgreifen.</summary>
    public bool IsPreFader
    {
        get => Voice.IsPreFader;
        set => change(voice => voice.IsPreFader = value);
    }

    /// <summary>Die Stimmspur selbst ist stumm (nur der Vocoder ist zu hören).</summary>
    public bool IsTrackMuted
    {
        get => IsTrack && _host.IsVoiceTrackMuted(Voice.TrackIdentifier);
        set
        {
            _host.SetVoiceTrackMuted(Voice.TrackIdentifier, value);
            Refresh();
        }
    }

    /// <summary>Aufnahme beginnt mit jeder Taste neu.</summary>
    public bool IsRetriggered
    {
        get => Voice.IsRetriggered;
        set => change(voice => voice.IsRetriggered = value);
    }

    /// <summary>Aufnahme wird wiederholt.</summary>
    public bool IsLooped
    {
        get => Voice.IsLooped;
        set => change(voice => voice.IsLooped = value);
    }

    /// <summary>Aufnahme passt sich dem Songtempo an.</summary>
    public bool IsTempoFitted
    {
        get => Voice.IsTempoFitted;
        set => change(voice => voice.IsTempoFitted = value);
    }

    /// <summary>Satz tippen und sprechen lassen.</summary>
    public IAsyncRelayCommand SpeakCommand { get; }

    /// <summary>Mikrofon auf eine eigene Spur aufnehmen.</summary>
    public IRelayCommand RecordOnTrackCommand { get; }

    /// <summary>Hinweis unter der Auswahl.</summary>
    public string Hint => _host.VoiceHint(Voice);

    /// <summary>Es gibt einen Hinweis.</summary>
    public bool HasHint => Hint.Length > 0;

    /// <summary>Pegel der Stimme 0 … 1.</summary>
    public double Level
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gerade ist ein Zischlaut zu hören.</summary>
    public bool IsUnvoiced
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gesungener Ton („A3“) oder leer.</summary>
    public string NoteText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Pegel der Stimme je Band.</summary>
    public ModuleVisualViewModel Bands { get; }

    /// <summary>Liest die Messwerte der Engine (etwa 30-mal je Sekunde aus der Ansicht).</summary>
    public void RefreshLive()
    {
        VoiceMeter? meter = _slot.Meter();
        meter?.Watch();
        Level = meter?.Level ?? 0.0;
        IsUnvoiced = meter?.Unvoiced > 0.5f;
        float note = meter?.Note ?? float.NaN;
        NoteText = float.IsNaN(note) ? string.Empty : noteName(note);
        Bands.Refresh();
    }

    /// <summary>Liest die Einstellung neu (Rückgängig, andere Spur, Sprachwechsel).</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);

    private CultureInfo culture => _host.VoiceTexts.CurrentCulture;

    private string text(string key) => _host.VoiceTexts[key];

    private ModuleVisualData bandsVisual()
    {
        VoiceMeter? meter = _slot.Meter();
        int count = meter?.BandCount ?? 0;
        if (count == 0)
        {
            return ModuleVisualData.BarsOf([.. Enumerable.Repeat(0.02, 20)]);
        }

        for (int band = 0; band < count; band++)
        {
            _bars[band] = Math.Max(0.02, meter!.Band(band));
        }

        return ModuleVisualData.BarsOf(_bars.AsSpan(0, count).ToArray());
    }

    private void change(Action<VoiceSourceDefinition> apply)
    {
        VoiceSourceDefinition changed = Voice.Clone();
        apply(changed);
        if (!changed.IsSameAs(Voice))
        {
            _host.ChangeVoice(_slot, changed);
            Refresh();
        }
    }

    // Umschalten der Art: gleich etwas Sinnvolles wählen, damit sofort etwas zu hören ist.
    private void chooseKind(bool isChosen, bool isCurrent, VoiceSourceKind kind)
    {
        if (!isChosen || isCurrent)
        {
            return;
        }

        switch (kind)
        {
            case VoiceSourceKind.Track:
                VoiceTrackChoice? first = tracks().FirstOrDefault();
                change(voice =>
                {
                    voice.Kind = VoiceSourceKind.Track;
                    voice.TrackIdentifier = tracks().Any(track => track.Identifier == voice.TrackIdentifier) ? voice.TrackIdentifier : first?.Identifier ?? Guid.Empty;
                });
                break;
            case VoiceSourceKind.Microphone:
                change(voice =>
                {
                    voice.Kind = VoiceSourceKind.Microphone;
                    if (!_host.VoiceInputs.Any(input => isSame(input, voice)) && _host.VoiceInputs.Count > 0)
                    {
                        use(voice, _host.VoiceInputs[0]);
                    }
                });
                break;
            case VoiceSourceKind.Sample when Voice is { FilePath.Length: > 0, Phrase.Length: 0 }:
                change(voice => voice.Kind = VoiceSourceKind.Sample);
                break;
            case VoiceSourceKind.Sample:
                _host.PickVoiceFile(_slot);
                Refresh();
                break;
            default:
                change(voice => voice.Kind = voice.Phrase.Length > 0 && voice.FilePath.Length > 0 ? VoiceSourceKind.Sample : VoiceSourceKind.BuiltIn);
                break;
        }

        // Der Umschalter zeigt sonst weiter die angeklickte Art, auch wenn die Auswahl abgebrochen wurde.
        Refresh();
    }

    private IEnumerable<VoiceTrackChoice> tracks() => _host.VoiceTracks.Where(track => track.Identifier != _slot.OwnerTrackIdentifier);

    private IReadOnlyList<MenuEntryViewModel> trackMenu()
    {
        List<MenuEntryViewModel> entries = [.. tracks().Select(track => MenuEntryViewModel.Item(track.Name, new RelayCommand(() => change(voice =>
        {
            voice.Kind = VoiceSourceKind.Track;
            voice.TrackIdentifier = track.Identifier;
        })), IsTrack && Voice.TrackIdentifier == track.Identifier))];
        return entries.Count > 0 ? entries : [MenuEntryViewModel.Item(text("Voice_NoTrack"), new RelayCommand(() => { }, () => false))];
    }

    private IReadOnlyList<MenuEntryViewModel> inputMenu()
    {
        List<MenuEntryViewModel> entries = [.. _host.VoiceInputs.Select(input => MenuEntryViewModel.Item(input.Name, new RelayCommand(() => change(voice =>
        {
            voice.Kind = VoiceSourceKind.Microphone;
            use(voice, input);
        })), IsMicrophone && isSame(input, Voice)))];
        if (entries.Count > 0)
        {
            entries.Add(MenuEntryViewModel.Separator());
        }

        entries.Add(MenuEntryViewModel.Item(text("Voice_AudioSettings"), new RelayCommand(_host.ShowVoiceAudioSettings)));
        return entries;
    }

    private IReadOnlyList<MenuEntryViewModel> fileMenu()
    {
        List<MenuEntryViewModel> entries = [];
        if (Voice is { FilePath.Length: > 0, Phrase.Length: 0 } voice)
        {
            entries.Add(MenuEntryViewModel.Item(Path.GetFileNameWithoutExtension(voice.FilePath), new RelayCommand(() => change(changed => changed.Kind = VoiceSourceKind.Sample)), IsFile));
        }

        entries.Add(MenuEntryViewModel.Item(text("Voice_OpenFile"), new RelayCommand(() =>
        {
            _host.PickVoiceFile(_slot);
            Refresh();
        })));
        return entries;
    }

    private IReadOnlyList<MenuEntryViewModel> phraseMenu()
    {
        List<MenuEntryViewModel> entries = [];
        if (Voice is { Phrase.Length: > 0 } spoken)
        {
            entries.Add(MenuEntryViewModel.Item("„" + spoken.Phrase + "“", new RelayCommand(() => change(voice => voice.Kind = VoiceSourceKind.Sample)), spoken.Kind == VoiceSourceKind.Sample));
        }

        entries.Add(MenuEntryViewModel.Item(text("Voice_TypePhrase"), SpeakCommand));
        entries.Add(MenuEntryViewModel.Separator());
        entries.AddRange(BuiltInVoices.All.Select(phrase => MenuEntryViewModel.Item(phrase.Name.ForCulture(culture), new RelayCommand(() => change(voice =>
        {
            voice.Kind = VoiceSourceKind.BuiltIn;
            voice.BuiltInIdentifier = phrase.Identifier;
        })), Voice.Kind == VoiceSourceKind.BuiltIn && Voice.BuiltInIdentifier == phrase.Identifier)));
        return entries;
    }

    private static void use(VoiceSourceDefinition voice, VoiceInputChoice input)
    {
        voice.Input = input.Source.Clone();
        voice.InputChannel = input.Channel;
    }

    private static bool isSame(VoiceInputChoice input, VoiceSourceDefinition voice) => input.Channel == voice.InputChannel && input.Source.SourceKey() == voice.Input.SourceKey();

    private static string noteName(double note)
    {
        string[] names = ["C", "C♯", "D", "D♯", "E", "F", "F♯", "G", "G♯", "A", "A♯", "B"];
        int nearest = (int)Math.Round(note);
        return names[((nearest % 12) + 12) % 12] + ((nearest / 12) - 1).ToString(CultureInfo.InvariantCulture);
    }
}
