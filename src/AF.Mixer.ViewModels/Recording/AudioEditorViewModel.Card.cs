using System.ComponentModel;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Cards;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Recording;

/// <summary>
/// Bedienkarte und Zwischenablage des Audio-Editors. Mit Markierung wirkt die Karte auf den Bereich, sonst auf den ganzen
/// Clip. Kopiert wird in dieselbe Zwischenablage wie im Arrangement.
/// </summary>
public sealed partial class AudioEditorViewModel
{
    private const double FadeStepBeats = 1.0 / 16.0;

    /// <summary>Clip abspielen und wiederholen.</summary>
    public ClipAuditionViewModel Audition => _main.ClipAudition;

    /// <summary>Kopiert den markierten Bereich, ohne Markierung den ganzen Clip.</summary>
    public IRelayCommand CopyRangeCommand => field ??= new RelayCommand(copyRange, () => IsActive);

    /// <summary>Kopiert den markierten Bereich und entfernt ihn.</summary>
    public IRelayCommand CutRangeCommand => field ??= new RelayCommand(
        () =>
        {
            copyRange();
            removeRange();
        },
        () => IsActive);

    /// <summary>Fügt das Kopierte an der Abspielposition ein; was dort liegt, weicht.</summary>
    public IRelayCommand PasteRangeCommand => field ??= new RelayCommand(pasteRange, () => _clip is not null && _main.Arrangement.CanPasteClip(_clip.Clip.Track));

    /// <summary>True, wenn die Stelle (Schläge ab Clip-Anfang) in der Markierung liegt.</summary>
    /// <param name="relativeBeat">Stelle.</param>
    public bool IsInSelection(double relativeBeat) => HasSelection && relativeBeat >= _selectionStartBeat && relativeBeat <= _selectionEndBeat;

    /// <summary>Bedienkarte für den markierten Bereich oder, ohne Markierung, für den ganzen Clip.</summary>
    /// <returns>Die Karte oder null, wenn kein Audio-Clip offen ist.</returns>
    public EditorCardViewModel? CreateRangeCard()
    {
        if (_clip is null)
        {
            return null;
        }

        ClipViewModel editedClip = _clip.Clip;
        AudioRangeEdit? rangeEdit = HasSelection ? new AudioRangeEdit(_selectionStartBeat, _selectionEndBeat) : null;
        EditorCardViewModel? card = null;
        void onEditorChanged(object? sender, PropertyChangedEventArgs arguments)
        {
            // Rückgängig, Teilen oder eine andere Auswahl: Die Karte gehört nicht mehr zu dem, was man sieht.
            if (_clip is null || !ReferenceEquals(_clip.Clip, editedClip)
                || (rangeEdit is not null && (Math.Abs(_selectionStartBeat - rangeEdit.StartBeat) > 1e-9 || Math.Abs(_selectionEndBeat - rangeEdit.EndBeat) > 1e-9)))
            {
                card?.Close();
            }
            else if (arguments.PropertyName is nameof(LevelText) or nameof(Clip) or nameof(PitchNotes))
            {
                card?.Refresh();
            }
        }

        Func<string, string> shortcut = _main.PianoRoll.ShortcutTextProvider;
        string removeTitle = _localizationService[rangeEdit is null ? "Card_DeleteClip" : "Card_RemoveRange"];
        card = new EditorCardViewModel(() => rangeCardTitle(rangeEdit), () => PropertyChanged -= onEditorChanged)
        {
            Buttons =
            [
                new CardButtonViewModel(_localizationService["Card_PlayFromHere"], "\uE768", new RelayCommand(() => playFrom(rangeEdit?.StartBeat ?? 0.0)), keepsCardOpen: true),
                new CardButtonViewModel(_localizationService["Card_LoopRange"], "\uE8EE", LoopSelectionCommand, keepsCardOpen: true),
                new CardButtonViewModel(_localizationService["Card_Cut"], "\uE8C6", CutRangeCommand, shortcut("edit.cut")),
                new CardButtonViewModel(_localizationService["Card_Copy"], "\uE8C8", CopyRangeCommand, shortcut("edit.copy")),
                new CardButtonViewModel(_localizationService["Card_PasteAtPlayhead"], "\uE77F", PasteRangeCommand, shortcut("edit.paste")),
                new CardButtonViewModel(removeTitle, "\uE74D", new RelayCommand(removeRange), shortcut("edit.delete")),
            ],
            Sliders = rangeEdit is null ? createClipSliders() : createRangeSliders(rangeEdit),
            Entries = rangeEdit is null ? createClipEntries(editedClip) : createRangeEntries(rangeEdit),
        };
        PropertyChanged += onEditorChanged;
        return card;
    }

    /// <summary>Übernimmt die Stelle der Clip-Wiedergabe (einmal je Bild) und blättert mit, wenn sie aus dem Bild läuft.</summary>
    internal void RefreshAuditionPlayhead()
    {
        double beat = _main.ClipAudition.BeatOf(_clip?.Clip);
        if (beat == _auditionBeat)
        {
            return;
        }

        _auditionBeat = beat;
        OnPropertyChanged(nameof(PlayheadBeat));
        if (beat >= 0.0 && (beat < _horizontalOffsetBeats || beat > _horizontalOffsetBeats + VisibleBeats))
        {
            HorizontalOffsetBeats = beat;
        }
    }

    private string rangeCardTitle(AudioRangeEdit? rangeEdit)
    {
        double beats = rangeEdit is null ? LengthBeats : rangeEdit.EndBeat - rangeEdit.StartBeat;
        return string.Format(Culture, _localizationService[rangeEdit is null ? "Card_WholeClip" : "Card_Range"], formatCardBeats(beats));
    }

    private string formatCardBeats(double beats) => beats.ToString("0.##", Culture) + " " + _localizationService["Unit_Beats"];

    private string formatDecibels(double decibels) => (decibels > 0.0 ? "+" : string.Empty) + decibels.ToString("0.0", Culture) + " dB";

    private string formatSemitones(double semitones) => (semitones > 0.0 ? "+" : string.Empty) + semitones.ToString("0", Culture) + " " + _localizationService["Unit_Semitones"];

    private string formatFade(double beats) => beats <= 0.0 ? _localizationService["Card_Off"] : formatCardBeats(beats);

    // ===== Bereich =====

    private IReadOnlyList<CardSliderViewModel> createRangeSliders(AudioRangeEdit rangeEdit)
    {
        void begin()
        {
            if (_clip?.Clip.Definition.Audio is { } audio)
            {
                rangeEdit.Begin(audio);
                _clip.BeginChangeCommand.Execute(null);
            }
        }

        void end() => _clip?.EndChangeCommand.Execute(null);
        CardSliderViewModel slider(string titleKey, string helpKey, (double Minimum, double Maximum, double Step) range, Func<double> read, Action<AudioClipEditorViewModel, double> apply, Func<double, string> format)
            => new(_localizationService[titleKey], helpKey, range.Minimum, range.Maximum, range.Step, new CardSliderBinding(
                read,
                value =>
                {
                    if (_clip is not null)
                    {
                        apply(_clip, value);
                    }
                },
                begin,
                end,
                format));

        double maximumFade = Math.Max(FadeStepBeats, Math.Floor((rangeEdit.EndBeat - rangeEdit.StartBeat) / 2.0 / FadeStepBeats) * FadeStepBeats);
        List<CardSliderViewModel> sliders =
        [
            slider("Card_Level", "Help_CardRangeLevel", (-24.0, 12.0, 0.5), () => rangeEdit.Decibels, (clip, value) => rangeEdit.ApplyLevel(clip, decibels: value), formatDecibels),
        ];

        // Tonhöhe: nur, wo die Stelle in der Datei eindeutig ist (nicht rückwärts, nicht aus mehreren Takes).
        if (_clip?.Clip.Definition.Audio is { IsReversed: false, IsComped: false, ActiveTake: not null } audioContent)
        {
            int takeIndex = audioContent.ActiveTakeIndex;
            sliders.Add(slider("Card_Pitch", "Help_CardRangePitch", (-12.0, 12.0, 1.0), () => rangeEdit.Semitones,
                (clip, value) => rangeEdit.ApplyPitch(clip, value, FileSecondsAt(rangeEdit.StartBeat), FileSecondsAt(rangeEdit.EndBeat), takeIndex), formatSemitones));
        }

        sliders.Add(slider("Card_FadeIn", "Help_CardFade", (0.0, maximumFade, FadeStepBeats), () => rangeEdit.FadeInBeats, (clip, value) => rangeEdit.ApplyLevel(clip, fadeInBeats: value), formatFade));
        sliders.Add(slider("Card_FadeOut", "Help_CardFade", (0.0, maximumFade, FadeStepBeats), () => rangeEdit.FadeOutBeats, (clip, value) => rangeEdit.ApplyLevel(clip, fadeOutBeats: value), formatFade));
        return sliders;
    }

    private IReadOnlyList<MenuEntryViewModel> createRangeEntries(AudioRangeEdit rangeEdit)
        =>
        [
            MenuEntryViewModel.Item(_localizationService["Card_Reverse"], new RelayCommand(() => replaceRange(rangeEdit, audio => audio.IsReversed = !audio.IsReversed, "Edit_ClipReverse"))),
            MenuEntryViewModel.Item(_localizationService["Card_Normalize"], new RelayCommand(() => normalizeRange(rangeEdit))),
            MenuEntryViewModel.Item(_localizationService["Card_SplitAtEdges"], new RelayCommand(() => replaceRange(rangeEdit, null, "Edit_SplitClip"))),
            MenuEntryViewModel.Item(_localizationService["AudioEditor_Crop"], CropToSelectionCommand),
            MenuEntryViewModel.Item(_localizationService["Card_CopyToNewTrack"], new RelayCommand(() => copyToNewTrack(rangeEdit))),
            MenuEntryViewModel.Item(_localizationService["Card_RemoveAndClose"], new RelayCommand(() => removeAndCloseGap(rangeEdit))),
        ];

    // Tauscht den Bereich gegen denselben Ausschnitt als eigenen Clip, auf Wunsch verändert (ein Rückgängig-Schritt).
    private void replaceRange(AudioRangeEdit rangeEdit, Action<AudioClipContent>? change, string descriptionKey)
    {
        if (_clip is null)
        {
            return;
        }

        ClipViewModel clip = _clip.Clip;
        MidiClipDefinition extract = extractRange(clip, rangeEdit.StartBeat, rangeEdit.EndBeat);
        if (extract.Audio is not { } audio)
        {
            return;
        }

        change?.Invoke(audio);
        (ClipViewModel? inserted, _) = clip.Track.ReplaceRange(clip.StartBeat + rangeEdit.StartBeat, clip.StartBeat + rangeEdit.EndBeat, extract, descriptionKey, clip);
        ClearSelection();
        _main.Arrangement.SelectClip(inserted);
    }

    private void normalizeRange(AudioRangeEdit rangeEdit)
    {
        if (_clip?.Clip.Definition.Audio is not { } audio)
        {
            return;
        }

        if (_clip.MeasurePeakDecibels(extractRange(_clip.Clip, rangeEdit.StartBeat, rangeEdit.EndBeat)) is not double peak || peak < -120.0)
        {
            _main.ShowStatus(_localizationService["Card_NothingToNormalize"]);
            return;
        }

        rangeEdit.Begin(audio);
        // Die Stelle der Kurve, die am höchsten liegt, darf das Ziel nicht überschreiten.
        double highestPoint = Math.Max(GainEnvelope.DecibelsAt(audio.GainPoints, rangeEdit.StartBeat), GainEnvelope.DecibelsAt(audio.GainPoints, rangeEdit.EndBeat));
        foreach (GainPoint point in audio.GainPoints.Where(point => point.Beat > rangeEdit.StartBeat && point.Beat < rangeEdit.EndBeat))
        {
            highestPoint = Math.Max(highestPoint, point.Decibels);
        }

        double current = highestPoint - rangeEdit.Decibels;
        double wanted = AudioClipEditorViewModel.NormalizeTargetDecibels - peak - audio.GainDecibels - current;
        _clip.BeginChangeCommand.Execute(null);
        rangeEdit.ApplyLevel(_clip, decibels: Math.Clamp(wanted, -24.0, 12.0));
        _clip.EndChangeCommand.Execute(null);
    }

    private void copyToNewTrack(AudioRangeEdit rangeEdit)
    {
        if (_clip is null)
        {
            return;
        }

        ClipViewModel clip = _clip.Clip;
        if (_main.AddAudioTrackWithClip(extractRange(clip, rangeEdit.StartBeat, rangeEdit.EndBeat), clip.Name))
        {
            _main.ShowStatus(_localizationService["Card_CopiedToNewTrack"]);
        }
    }

    private void removeAndCloseGap(AudioRangeEdit rangeEdit)
    {
        if (_clip is null)
        {
            return;
        }

        ClipViewModel clip = _clip.Clip;
        (_, ClipViewModel? remainder) = clip.Track.ReplaceRange(
            clip.StartBeat + rangeEdit.StartBeat, clip.StartBeat + rangeEdit.EndBeat, null, "Edit_CutRangeAndClose", closesGap: true);
        ClearSelection();
        _main.Arrangement.SelectClip(clip.Track.Clips.Contains(clip) ? clip : remainder);
    }

    // ===== Ganzer Clip =====

    private IReadOnlyList<CardSliderViewModel> createClipSliders()
    {
        CardSliderViewModel slider(string titleKey, string helpKey, (double Minimum, double Maximum, double Step) range, Func<AudioClipEditorViewModel, double> read, Action<AudioClipEditorViewModel, double> apply, Func<double, string> format)
            => new(_localizationService[titleKey], helpKey, range.Minimum, range.Maximum, range.Step, new CardSliderBinding(
                () => _clip is null ? range.Minimum : read(_clip),
                value =>
                {
                    if (_clip is not null)
                    {
                        apply(_clip, value);
                    }
                },
                () => _clip?.BeginChangeCommand.Execute(null),
                () => _clip?.EndChangeCommand.Execute(null),
                format));

        double maximumFade = Math.Max(FadeStepBeats, Math.Floor(LengthBeats / 2.0 / FadeStepBeats) * FadeStepBeats);
        return
        [
            slider("Card_Level", "Help_CardClipLevel", (-24.0, 12.0, 0.5), clip => clip.GainDecibels, (clip, value) => clip.GainDecibels = value, formatDecibels),
            slider("Card_Pitch", "Help_CardClipPitch", (-12.0, 12.0, 1.0), clip => clip.TransposeSemitones, (clip, value) => clip.TransposeSemitones = value, formatSemitones),
            slider("Card_FadeIn", "Help_CardFade", (0.0, maximumFade, FadeStepBeats), clip => clip.FadeInBeats, (clip, value) => clip.FadeInBeats = value, formatFade),
            slider("Card_FadeOut", "Help_CardFade", (0.0, maximumFade, FadeStepBeats), clip => clip.FadeOutBeats, (clip, value) => clip.FadeOutBeats = value, formatFade),
        ];
    }

    private IReadOnlyList<MenuEntryViewModel> createClipEntries(ClipViewModel clip)
        =>
        [
            MenuEntryViewModel.Item(_localizationService["Card_SelectWholeClip"], new RelayCommand(() => SetSelection(0.0, LengthBeats))),
            MenuEntryViewModel.Item(
                _localizationService["Card_Reverse"],
                new RelayCommand(() => clip.Track.EditClip(clip, definition => definition.Audio!.IsReversed = !definition.Audio.IsReversed, "Edit_ClipReverse")),
                clip.Definition.Audio?.IsReversed == true),
            MenuEntryViewModel.Item(_localizationService["Card_Normalize"], new RelayCommand(() => _clip?.NormalizeCommand.Execute(null))),
            MenuEntryViewModel.Action(_localizationService["ClipMenu_SplitAtPlayhead"], SplitAtPlayheadCommand, _main.PianoRoll.ShortcutTextProvider("edit.split"), "Help_AudioEditorSplit"),
            MenuEntryViewModel.Item(_localizationService["Card_CopyToNewTrack"], new RelayCommand(() =>
            {
                if (_main.AddAudioTrackWithClip(clip.Definition.Clone(), clip.Name))
                {
                    _main.ShowStatus(_localizationService["Card_CopiedToNewTrack"]);
                }
            })),
        ];

    // ===== Zwischenablage und Wiedergabe =====

    private MidiClipDefinition extractRange(ClipViewModel clip, double fromBeat, double toBeat)
        => ClipSplitting.Extract(clip.Definition, fromBeat, toBeat, _main.Project.TempoBeatsPerMinute);

    private void copyRange()
    {
        if (_clip is null)
        {
            return;
        }

        ClipViewModel clip = _clip.Clip;
        _main.Arrangement.SetClipboard(HasSelection ? extractRange(clip, _selectionStartBeat, _selectionEndBeat) : clip.Definition);
        PasteRangeCommand.NotifyCanExecuteChanged();
    }

    // Entfernt die Markierung; umfasst sie den ganzen Clip oder fehlt sie, den Clip.
    private void removeRange()
    {
        if (_clip is null)
        {
            return;
        }

        if (HasSelection && (_selectionStartBeat > 1e-6 || _selectionEndBeat < LengthBeats - 1e-6))
        {
            CutSelection();
            return;
        }

        ClipViewModel clip = _clip.Clip;
        _main.Arrangement.SelectClip(null);
        clip.Track.DeleteClip(clip);
    }

    private void pasteRange()
    {
        if (_clip is null || _main.Arrangement.ClipboardClip is not { IsAudio: true } pasted)
        {
            return;
        }

        TrackViewModel track = _clip.Clip.Track;
        double startBeat = Math.Max(0.0, _main.Arrangement.PlayheadBeat);
        pasted.StartBeat = startBeat;
        (ClipViewModel? inserted, _) = track.ReplaceRange(startBeat, startBeat + pasted.LengthBeats, pasted, "Edit_PasteClip");
        ClearSelection();
        _main.Arrangement.SelectClip(inserted);
    }

    private void playFrom(double relativeBeat)
    {
        Seek(relativeBeat);
        if (!_main.IsPlaying)
        {
            _main.PlayCommand.Execute(null);
        }
    }
}
