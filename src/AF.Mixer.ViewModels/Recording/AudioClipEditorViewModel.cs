using System.Collections.ObjectModel;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Recording;

/// <summary>
/// Inspektor-Abschnitt „Audio-Clip“: Clip-Lautstärke, Ein-/Ausblenden, Tempo folgen (Warp), Tonhöhe und Take-Auswahl.
/// Schieberegler-Bewegungen werden zwischen <see cref="BeginChangeCommand"/> und <see cref="EndChangeCommand"/> zu einem
/// Rückgängig-Schritt zusammengefasst.
/// </summary>
public sealed partial class AudioClipEditorViewModel : ObservableObject
{
    /// <summary>Ziel der Normalisierung in dBFS.</summary>
    public const double NormalizeTargetDecibels = -1.0;

    private readonly ILocalizationService _localizationService;
    private readonly Action<TrackViewModel> _refreshPlayback;
    private readonly Func<double> _playheadBeatProvider;
    private readonly Func<MidiClipDefinition, double?> _peakProvider;
    private bool _isChanging;

    /// <summary>Erzeugt den Abschnitt für einen Audio-Clip.</summary>
    /// <param name="clip">Clip.</param>
    /// <param name="localizationService">Texte.</param>
    /// <param name="refreshPlayback">Audio der Spur neu laden.</param>
    /// <param name="playheadBeatProvider">Abspielposition (Comp teilen, Warp-Marker).</param>
    /// <param name="peakProvider">Höchster Pegel des Clips in dBFS (Normalisieren).</param>
    public AudioClipEditorViewModel(ClipViewModel clip, ILocalizationService localizationService, Action<TrackViewModel> refreshPlayback, Func<double>? playheadBeatProvider = null, Func<MidiClipDefinition, double?>? peakProvider = null)
    {
        ArgumentNullException.ThrowIfNull(clip);
        Clip = clip;
        _localizationService = localizationService;
        _refreshPlayback = refreshPlayback;
        _playheadBeatProvider = playheadBeatProvider ?? (() => clip.StartBeat);
        _peakProvider = peakProvider ?? (_ => null);
        SplitCompAtPlayheadCommand = new RelayCommand(SplitCompAtPlayhead);
        ResetCompCommand = new RelayCommand(() => EditAudio(audio => audio.CompSegments.Clear(), "Edit_Comp"), () => Audio.IsComped);
        NormalizeCommand = new RelayCommand(Normalize);
        AddWarpMarkerCommand = new RelayCommand(AddWarpMarkerAtPlayhead);
        ClearWarpMarkersCommand = new RelayCommand(() => EditAudio(audio => audio.WarpMarkers.Clear(), "Edit_WarpMarker"), () => Audio.WarpMarkers.Count > 0);
        ClearGainEnvelopeCommand = new RelayCommand(() => EditEnvelope(audio => audio.GainPoints.Clear()), () => Audio.GainPoints.Count > 0);
        ClearPitchEditsCommand = new RelayCommand(() => EditPitch(audio => audio.PitchEdits.Clear()), () => Audio.PitchEdits.Count > 0);
        RemoveLastRepairCommand = new RelayCommand(() => EditRepairs(audio => audio.Repairs.RemoveAt(audio.Repairs.Count - 1)), () => Audio.Repairs.Count > 0);
        ClearRepairsCommand = new RelayCommand(() => EditRepairs(audio => audio.Repairs.Clear()), () => Audio.Repairs.Count > 0);
        RebuildCompSegments();
        BeginChangeCommand = new RelayCommand(() =>
        {
            _isChanging = true;
            Clip.Track.BeginClipEdit();
        });
        EndChangeCommand = new RelayCommand(() =>
        {
            if (_isChanging)
            {
                _isChanging = false;
                Clip.Track.CommitClipEdit(_pendingDescriptionKey);
            }
        });
        NextTakeCommand = new RelayCommand(() => SelectedTakeIndex = (SelectedTakeIndex + 1) % Math.Max(1, Takes.Count));
    }

    /// <summary>Bearbeiteter Clip.</summary>
    public ClipViewModel Clip { get; }

    /// <summary>Beginn einer Schieberegler-Bewegung.</summary>
    public IRelayCommand BeginChangeCommand { get; }

    /// <summary>Ende einer Schieberegler-Bewegung (ein Rückgängig-Schritt).</summary>
    public IRelayCommand EndChangeCommand { get; }

    /// <summary>Nächster Take.</summary>
    public IRelayCommand NextTakeCommand { get; }

    /// <summary>Clip-Lautstärke in dB (−24 … +12).</summary>
    public double GainDecibels
    {
        get => Audio.GainDecibels;
        set => Change(Math.Clamp(value, -24.0, 12.0), Audio.GainDecibels, (audio, newValue) => audio.GainDecibels = newValue, "Edit_ClipGain", nameof(GainDecibels), nameof(GainText));
    }

    /// <summary>Clip-Lautstärke als Text.</summary>
    public string GainText => (GainDecibels >= 0 ? "+" : string.Empty) + GainDecibels.ToString("0.0", _localizationService.CurrentCulture) + " dB";

    /// <summary>Einblenden in Schlägen.</summary>
    public double FadeInBeats
    {
        get => Audio.FadeInBeats;
        set => Change(Math.Clamp(value, 0.0, Clip.LengthBeats / 2), Audio.FadeInBeats, (audio, newValue) => audio.FadeInBeats = newValue, "Edit_ClipFade", nameof(FadeInBeats), nameof(FadeInText));
    }

    /// <summary>Ausblenden in Schlägen.</summary>
    public double FadeOutBeats
    {
        get => Audio.FadeOutBeats;
        set => Change(Math.Clamp(value, 0.0, Clip.LengthBeats / 2), Audio.FadeOutBeats, (audio, newValue) => audio.FadeOutBeats = newValue, "Edit_ClipFade", nameof(FadeOutBeats), nameof(FadeOutText));
    }

    /// <summary>Höchstwert der Blenden-Regler.</summary>
    public double MaximumFadeBeats => Clip.LengthBeats / 2;

    /// <summary>Einblenden als Text.</summary>
    public string FadeInText => FormatBeats(FadeInBeats);

    /// <summary>Ausblenden als Text.</summary>
    public string FadeOutText => FormatBeats(FadeOutBeats);

    /// <summary>Folgt dem Projekttempo (Time-Stretch).</summary>
    public bool IsWarped
    {
        get => Audio.IsWarped;
        set => ChangeDiscrete(value, Audio.IsWarped, (audio, newValue) => audio.IsWarped = newValue, "Edit_ClipWarp", nameof(IsWarped));
    }

    /// <summary>Art der Dehnung (0 Automatisch, 1 Rhythmisch, 2 Tonal, 3 Wie Tonband); wirkt, wenn der Clip gedehnt wird.</summary>
    public int StretchModeIndex
    {
        get => (int)Audio.StretchMode;
        set
        {
            AudioStretchMode mode = (AudioStretchMode)Math.Clamp(value, 0, 3);
            ChangeDiscrete(mode, Audio.StretchMode, (audio, newValue) => audio.StretchMode = newValue, "Edit_StretchMode", nameof(StretchModeIndex));
        }
    }

    /// <summary>Namen der Dehn-Arten in der Reihenfolge von <see cref="StretchModeIndex"/>.</summary>
    public IReadOnlyList<string> StretchModeNames =>
    [
        _localizationService["AudioEditor_StretchAutomatic"],
        _localizationService["AudioEditor_StretchRhythmic"],
        _localizationService["AudioEditor_StretchTonal"],
        _localizationService["AudioEditor_StretchRepitch"],
    ];

    /// <summary>Tonhöhe in Halbtönen (−12 … +12).</summary>
    public double TransposeSemitones
    {
        get => Audio.TransposeSemitones;
        set => ChangeDiscrete((int)Math.Round(Math.Clamp(value, -12, 12)), Audio.TransposeSemitones, (audio, newValue) => audio.TransposeSemitones = newValue, "Edit_ClipTranspose", nameof(TransposeSemitones), nameof(TransposeText));
    }

    /// <summary>Tonhöhe als Text.</summary>
    public string TransposeText => (Audio.TransposeSemitones > 0 ? "+" : string.Empty) + Audio.TransposeSemitones.ToString(_localizationService.CurrentCulture) + " " + _localizationService["Unit_Semitones"];

    /// <summary>Originaltempo der Datei.</summary>
    public string SourceTempoText => string.Format(_localizationService.CurrentCulture, _localizationService["AudioClip_SourceTempo"], Audio.SourceTempoBeatsPerMinute.ToString("0.#", _localizationService.CurrentCulture));

    /// <summary>Namen der Takes.</summary>
    public IReadOnlyList<string> Takes => [.. Audio.Takes.Select(take => take.Name)];

    /// <summary>True, wenn es mehrere Takes gibt.</summary>
    public bool HasSeveralTakes => Audio.Takes.Count > 1;

    /// <summary>Aktiver Take.</summary>
    public int SelectedTakeIndex
    {
        get => Audio.ActiveTakeIndex;
        set
        {
            if (value >= 0 && value < Audio.Takes.Count)
            {
                ChangeDiscrete(value, Audio.ActiveTakeIndex, (audio, newValue) => audio.ActiveTakeIndex = newValue, "Edit_ClipTake", nameof(SelectedTakeIndex));
            }
        }
    }

    /// <summary>Datei des aktiven Takes (nur der Name).</summary>
    public string FileName => Path.GetFileName(Audio.ActiveTake?.FilePath ?? string.Empty);

    /// <summary>Rückwärts abspielen.</summary>
    public bool IsReversed
    {
        get => Audio.IsReversed;
        set => ChangeDiscrete(value, Audio.IsReversed, (audio, newValue) => audio.IsReversed = newValue, "Edit_ClipReverse", nameof(IsReversed));
    }

    /// <summary>Weiche Blenden (gleiche Leistung) statt gerader.</summary>
    public bool HasSoftFades
    {
        get => Audio.FadeInCurve == FadeCurve.EqualPower && Audio.FadeOutCurve == FadeCurve.EqualPower;
        set => ChangeDiscrete(value, HasSoftFades, (audio, newValue) =>
        {
            audio.FadeInCurve = newValue ? FadeCurve.EqualPower : FadeCurve.Linear;
            audio.FadeOutCurve = audio.FadeInCurve;
        }, "Edit_ClipFade", nameof(HasSoftFades));
    }

    /// <summary>Bereiche des Comps (je Bereich ein Take).</summary>
    public ObservableCollection<AudioCompSegmentViewModel> CompSegments { get; } = [];

    /// <summary>True, wenn der Clip aus mehreren Takes zusammengesetzt ist.</summary>
    public bool IsComped => Audio.IsComped;

    /// <summary>Comp an der Abspielposition teilen (neuer Bereich ab dort).</summary>
    public IRelayCommand SplitCompAtPlayheadCommand { get; }

    /// <summary>Comp aufheben (wieder ein Take durchgehend).</summary>
    public IRelayCommand ResetCompCommand { get; }

    /// <summary>Clip-Lautstärke so setzen, dass die lauteste Stelle bei −1 dBFS liegt.</summary>
    public IRelayCommand NormalizeCommand { get; }

    /// <summary>Warp-Marker an der Abspielposition: die Stelle im Audio rastet auf die nächste Sechzehntel ein.</summary>
    public IRelayCommand AddWarpMarkerCommand { get; }

    /// <summary>Alle Warp-Marker entfernen.</summary>
    public IRelayCommand ClearWarpMarkersCommand { get; }

    /// <summary>Anzahl der Warp-Marker als Text.</summary>
    public string WarpMarkerText => string.Format(_localizationService.CurrentCulture, _localizationService["AudioClip_WarpMarkerCount"], Audio.WarpMarkers.Count);

    /// <summary>Setzt den Take eines Comp-Bereichs (rückgängig zu machen).</summary>
    public void SetSegmentTake(AudioCompSegmentViewModel segment, int takeIndex)
    {
        ArgumentNullException.ThrowIfNull(segment);
        double start = segment.StartBeat;
        if (takeIndex < 0 || takeIndex >= Audio.Takes.Count || (Audio.IsComped && Audio.TakeIndexAt(start) == takeIndex))
        {
            return;
        }

        EditAudio(audio =>
        {
            EnsureCompStart(audio);
            AudioCompSegment? existing = audio.CompSegments.FirstOrDefault(candidate => Math.Abs(candidate.StartBeat - start) < 1e-9);
            if (existing is null)
            {
                audio.CompSegments.Add(new AudioCompSegment { StartBeat = start, TakeIndex = takeIndex });
            }
            else
            {
                existing.TakeIndex = takeIndex;
            }
        }, "Edit_Comp");
    }

    /// <summary>Entfernt die Grenze vor einem Bereich (er gehört dann zum vorigen).</summary>
    public void RemoveSegment(AudioCompSegmentViewModel segment)
    {
        ArgumentNullException.ThrowIfNull(segment);
        if (segment.StartBeat <= 1e-9)
        {
            return;
        }

        double start = segment.StartBeat;
        EditAudio(audio =>
        {
            audio.CompSegments.RemoveAll(candidate => Math.Abs(candidate.StartBeat - start) < 1e-9);
            if (audio.CompSegments.Count == 1 && audio.CompSegments[0].StartBeat <= 1e-9)
            {
                audio.ActiveTakeIndex = audio.CompSegments[0].TakeIndex;
                audio.CompSegments.Clear();
            }
        }, "Edit_Comp");
    }

    /// <summary>
    /// Comping: Zwischen zwei Stellen spielt künftig der genannte Take (ein Rückgängig-Schritt). Davor und danach
    /// bleibt alles, wie es war; gleiche Nachbarn werden zusammengefasst.
    /// </summary>
    /// <param name="firstBeat">Eine Grenze in Schlägen ab Clip-Anfang.</param>
    /// <param name="secondBeat">Die andere Grenze.</param>
    /// <param name="takeIndex">Take, der dazwischen spielen soll.</param>
    public void SetCompRange(double firstBeat, double secondBeat, int takeIndex)
    {
        double length = Clip.LengthBeats;
        double start = Math.Clamp(Math.Min(firstBeat, secondBeat), 0.0, length);
        double end = Math.Clamp(Math.Max(firstBeat, secondBeat), 0.0, length);
        if (takeIndex < 0 || takeIndex >= Audio.Takes.Count || !double.IsFinite(start) || !double.IsFinite(end) || end - start < 1e-6)
        {
            return;
        }

        EditAudio(audio =>
        {
            EnsureCompStart(audio);
            // Welcher Take hinter dem Bereich weiterspielt, steht vor der Änderung fest.
            int takeAfter = audio.TakeIndexAt(end);
            audio.CompSegments.RemoveAll(segment => segment.StartBeat >= start - 1e-9 && segment.StartBeat < end + 1e-9);
            audio.CompSegments.Add(new AudioCompSegment { StartBeat = start, TakeIndex = takeIndex });
            if (end < length - 1e-6)
            {
                audio.CompSegments.Add(new AudioCompSegment { StartBeat = end, TakeIndex = takeAfter });
            }

            audio.CompSegments.Sort((first, second) => first.StartBeat.CompareTo(second.StartBeat));
            for (int index = audio.CompSegments.Count - 1; index > 0; index--)
            {
                if (audio.CompSegments[index].TakeIndex == audio.CompSegments[index - 1].TakeIndex)
                {
                    audio.CompSegments.RemoveAt(index);
                }
            }

            if (audio.CompSegments.Count == 1)
            {
                // Ein Take spielt durchgehend: kein Comp mehr.
                audio.ActiveTakeIndex = audio.CompSegments[0].TakeIndex;
                audio.CompSegments.Clear();
            }
        }, "Edit_Comp");
    }

    /// <summary>Der ganze Clip spielt diesen Take (hebt einen Comp auf; ein Rückgängig-Schritt).</summary>
    /// <param name="takeIndex">Take.</param>
    public void UseTakeEverywhere(int takeIndex)
    {
        if (takeIndex < 0 || takeIndex >= Audio.Takes.Count || (!Audio.IsComped && Audio.ActiveTakeIndex == takeIndex))
        {
            return;
        }

        EditAudio(audio =>
        {
            audio.CompSegments.Clear();
            audio.ActiveTakeIndex = takeIndex;
        }, "Edit_Comp");
        Clip.RefreshAudio();
    }

    private void SplitCompAtPlayhead()
    {
        double beat = Math.Round((_playheadBeatProvider() - Clip.StartBeat) * 16.0) / 16.0;
        if (beat <= 1e-6 || beat >= Clip.LengthBeats - 1e-6 || Audio.Takes.Count < 2)
        {
            return;
        }

        EditAudio(audio =>
        {
            EnsureCompStart(audio);
            if (audio.CompSegments.All(segment => Math.Abs(segment.StartBeat - beat) > 1e-9))
            {
                audio.CompSegments.Add(new AudioCompSegment { StartBeat = beat, TakeIndex = audio.TakeIndexAt(beat) });
                audio.CompSegments.Sort((first, second) => first.StartBeat.CompareTo(second.StartBeat));
            }
        }, "Edit_Comp");
    }

    // Der erste Bereich (ab 0) hält den bisher aktiven Take fest.
    private static void EnsureCompStart(AudioClipContent audio)
    {
        if (!audio.CompSegments.Any(segment => segment.StartBeat <= 1e-9))
        {
            audio.CompSegments.Insert(0, new AudioCompSegment { StartBeat = 0.0, TakeIndex = audio.ActiveTakeIndex });
        }
    }

    private void Normalize()
    {
        if (_peakProvider(Clip.Definition) is not double peak || peak < -120.0)
        {
            return;
        }

        double gain = Math.Clamp(NormalizeTargetDecibels - peak, -24.0, 12.0);
        Change(gain, Audio.GainDecibels, (audio, newValue) => audio.GainDecibels = newValue, "Edit_ClipNormalize", nameof(GainDecibels), nameof(GainText));
    }

    private void AddWarpMarkerAtPlayhead()
    {
        if (!Audio.IsWarped)
        {
            return;
        }

        double beat = _playheadBeatProvider() - Clip.StartBeat;
        if (beat <= 1e-6 || beat >= Clip.LengthBeats)
        {
            return;
        }

        double sourceSeconds = ClipAudioRenderer.BeatToSourceSeconds(Audio, beat);
        double snapped = Math.Max(0.0625, Math.Round(beat * 4.0) / 4.0);
        EditAudio(audio =>
        {
            audio.WarpMarkers.RemoveAll(marker => Math.Abs(marker.Beat - snapped) < 1e-9 || Math.Abs(marker.SourceSeconds - sourceSeconds) < 1e-4);
            audio.WarpMarkers.Add(new WarpMarker { Beat = snapped, SourceSeconds = sourceSeconds });
            audio.WarpMarkers.Sort((first, second) => first.Beat.CompareTo(second.Beat));
        }, "Edit_WarpMarker");
    }

    /// <summary>Anzahl der Reparaturen am Clip.</summary>
    public int RepairCount => Audio.Repairs.Count;

    /// <summary>Die Reparaturen des aktiven Takes, in der Reihenfolge ihrer Anwendung.</summary>
    public IReadOnlyList<AudioRepair> ActiveRepairs => [.. Audio.Repairs.Where(repair => repair.TakeIndex == Audio.ActiveTakeIndex)];

    /// <summary>Die zuletzt hinzugefügte Reparatur zurücknehmen.</summary>
    public IRelayCommand RemoveLastRepairCommand { get; }

    /// <summary>Alle Reparaturen entfernen.</summary>
    public IRelayCommand ClearRepairsCommand { get; }

    /// <summary>Fügt eine Reparatur am aktiven Take hinzu (ein Rückgängig-Schritt).</summary>
    /// <param name="kind">Art.</param>
    /// <param name="startSeconds">Beginn in Sekunden ab Anfang der Datei.</param>
    /// <param name="endSeconds">Ende.</param>
    /// <param name="lowHertz">Untere Frequenz (nur Abschwächen; 0 = von ganz unten).</param>
    /// <param name="highHertz">Obere Frequenz (nur Abschwächen; 0 = bis ganz oben).</param>
    /// <param name="amount">Abschwächen: dB (negativ); sonst Stärke 0 … 1.</param>
    public void AddRepair(AudioRepairKind kind, double startSeconds, double endSeconds, double lowHertz, double highHertz, double amount)
        => AddRepair(kind, [(Audio.ActiveTakeIndex, startSeconds, endSeconds)], lowHertz, highHertz, amount);

    /// <summary>Fügt eine Reparatur hinzu, die über mehrere Takes eines Comps reichen darf (ein Rückgängig-Schritt).</summary>
    /// <param name="kind">Art.</param>
    /// <param name="ranges">Je Take der Bereich in Sekunden ab Anfang seiner Datei.</param>
    /// <param name="lowHertz">Untere Frequenz (nur Abschwächen; 0 = von ganz unten).</param>
    /// <param name="highHertz">Obere Frequenz (nur Abschwächen; 0 = bis ganz oben).</param>
    /// <param name="amount">Abschwächen: dB (negativ); sonst Stärke 0 … 1.</param>
    public void AddRepair(AudioRepairKind kind, IReadOnlyList<(int TakeIndex, double StartSeconds, double EndSeconds)> ranges, double lowHertz, double highHertz, double amount)
    {
        ArgumentNullException.ThrowIfNull(ranges);
        List<(int TakeIndex, double StartSeconds, double EndSeconds)> valid =
            [.. ranges.Where(range => double.IsFinite(range.StartSeconds) && double.IsFinite(range.EndSeconds) && range.EndSeconds - range.StartSeconds >= 0.001)];
        if (valid.Count == 0 || !double.IsFinite(amount))
        {
            return;
        }

        EditRepairs(audio => audio.Repairs.AddRange(valid.Select(range => new AudioRepair
        {
            TakeIndex = range.TakeIndex,
            Kind = kind,
            StartSeconds = Math.Max(0.0, range.StartSeconds),
            EndSeconds = range.EndSeconds,
            LowHertz = Math.Max(0.0, lowHertz),
            HighHertz = Math.Max(0.0, highHertz),
            Amount = kind == AudioRepairKind.Attenuate ? Math.Clamp(amount, -60.0, 0.0) : Math.Clamp(amount, 0.0, 1.0),
        })));
    }

    /// <summary>Fügt eine mit dem Pinsel gemalte Abschwächung am aktiven Take hinzu (ein Rückgängig-Schritt).</summary>
    /// <param name="stroke">Spur: Zeit in Sekunden ab Anfang der Datei und Frequenz.</param>
    /// <param name="brushSeconds">Halbe Breite des Pinsels in der Zeit.</param>
    /// <param name="brushOctaves">Halbe Höhe des Pinsels in Oktaven.</param>
    /// <param name="decibels">Abschwächung in dB (negativ).</param>
    /// <param name="takeIndex">Take; null = der aktive.</param>
    public void AddBrushRepair(IReadOnlyList<(double Seconds, double Hertz)> stroke, double brushSeconds, double brushOctaves, double decibels, int? takeIndex = null)
    {
        ArgumentNullException.ThrowIfNull(stroke);
        List<AudioBrushPoint> points = [.. stroke.Where(point => double.IsFinite(point.Seconds) && double.IsFinite(point.Hertz) && point.Hertz > 0.0)
            .Select(point => new AudioBrushPoint { Seconds = Math.Max(0.0, point.Seconds), Hertz = point.Hertz })];
        if (points.Count == 0 || !double.IsFinite(decibels))
        {
            return;
        }

        EditRepairs(audio => audio.Repairs.Add(new AudioRepair
        {
            TakeIndex = takeIndex ?? audio.ActiveTakeIndex,
            Kind = AudioRepairKind.Attenuate,
            StartSeconds = points.Min(point => point.Seconds),
            EndSeconds = points.Max(point => point.Seconds),
            Amount = Math.Clamp(decibels, -60.0, 0.0),
            Stroke = points,
            BrushSeconds = Math.Clamp(brushSeconds, 0.005, 2.0),
            BrushOctaves = Math.Clamp(brushOctaves, 0.02, 4.0),
        }));
    }

    private void EditRepairs(Action<AudioClipContent> change)
    {
        if (Clip.Definition.Audio is null)
        {
            return;
        }

        Clip.Track.EditClip(Clip, definition => change(definition.Audio!), "Edit_AudioRepair");
        OnPropertyChanged(nameof(RepairCount));
        OnPropertyChanged(nameof(ActiveRepairs));
        RemoveLastRepairCommand.NotifyCanExecuteChanged();
        ClearRepairsCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Größte Verschiebung eines Tons in Halbtönen.</summary>
    public const double MaximumPitchShift = 12.0;

    /// <summary>True, wenn Töne des Clips in der Tonhöhe verschoben sind.</summary>
    public bool HasPitchEdits => Audio.PitchEdits.Count > 0;

    /// <summary>Alle Tonhöhenkorrekturen entfernen.</summary>
    public IRelayCommand ClearPitchEditsCommand { get; }

    /// <summary>Verschiebung des Tons, der an dieser Stelle der Datei des aktiven Takes beginnt (0 ohne Korrektur).</summary>
    /// <param name="startSeconds">Beginn des Tons in Sekunden ab Anfang der Datei.</param>
    /// <param name="takeIndex">Take; null = der aktive.</param>
    public double PitchShiftOf(double startSeconds, int? takeIndex = null)
        => FindPitchEdit(Audio, startSeconds, takeIndex)?.ShiftSemitones ?? 0.0;

    /// <summary>Verschiebt einen Ton des aktiven Takes in der Tonhöhe (0 nimmt die Korrektur zurück).</summary>
    /// <param name="startSeconds">Beginn des Tons in Sekunden ab Anfang der Datei.</param>
    /// <param name="endSeconds">Ende des Tons.</param>
    /// <param name="semitones">Verschiebung in Halbtönen.</param>
    /// <param name="takeIndex">Take; null = der aktive.</param>
    public void SetPitchShift(double startSeconds, double endSeconds, double semitones, int? takeIndex = null)
    {
        if (Clip.Definition.Audio is null || !double.IsFinite(startSeconds) || !double.IsFinite(endSeconds) || !double.IsFinite(semitones) || endSeconds <= startSeconds)
        {
            return;
        }

        double shift = Math.Clamp(semitones, -MaximumPitchShift, MaximumPitchShift);
        if (Math.Abs(PitchShiftOf(startSeconds, takeIndex) - shift) < 1e-6)
        {
            return;
        }

        EditPitch(audio =>
        {
            PitchEdit? existing = FindPitchEdit(audio, startSeconds, takeIndex);
            if (Math.Abs(shift) < 1e-4)
            {
                if (existing is not null)
                {
                    audio.PitchEdits.Remove(existing);
                }

                return;
            }

            if (existing is null)
            {
                existing = new PitchEdit { TakeIndex = takeIndex ?? audio.ActiveTakeIndex, StartSeconds = startSeconds, EndSeconds = endSeconds };
                audio.PitchEdits.Add(existing);
            }

            existing.ShiftSemitones = shift;
        });
    }

    private static PitchEdit? FindPitchEdit(AudioClipContent audio, double startSeconds, int? takeIndex)
        => audio.PitchEdits.FirstOrDefault(edit => edit.TakeIndex == (takeIndex ?? audio.ActiveTakeIndex) && Math.Abs(edit.StartSeconds - startSeconds) < 0.005);

    // Ändert die Tonhöhenkorrektur: beim Ziehen ohne eigenen Rückgängig-Schritt, sonst mit.
    private void EditPitch(Action<AudioClipContent> change)
    {
        if (Clip.Definition.Audio is not AudioClipContent audio)
        {
            return;
        }

        if (_isChanging)
        {
            _pendingDescriptionKey = "Edit_Pitch";
            change(audio);
            Clip.RefreshAudio();
            _refreshPlayback(Clip.Track);
        }
        else
        {
            Clip.Track.EditClip(Clip, definition => change(definition.Audio!), "Edit_Pitch");
        }

        OnPropertyChanged(nameof(HasPitchEdits));
        ClearPitchEditsCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Kleinster Abstand zweier Warp-Marker in Schlägen.</summary>
    public const double MinimumMarkerGapBeats = 1.0 / 64.0;

    /// <summary>Warp-Marker, aufsteigend nach Schlag. Nur lesen – ändern über die Methoden.</summary>
    public IReadOnlyList<WarpMarker> WarpMarkers => Audio.WarpMarkers;

    /// <summary>Stelle in der Quelle (Sekunden ab Clip-Beginn in der Quelle), die an einem Schlag des Clips erklingt.</summary>
    /// <param name="beat">Schläge ab Clip-Anfang.</param>
    public double SourceSecondsAt(double beat)
        => Audio.IsWarped ? ClipAudioRenderer.BeatToSourceSeconds(Audio, beat) : beat * 60.0 / Math.Max(1.0, Clip.Track.ProjectTempoBeatsPerMinute);

    /// <summary>Schlag des Clips, an dem eine Stelle der Quelle erklingt (Umkehrung von <see cref="SourceSecondsAt"/>).</summary>
    /// <param name="sourceSeconds">Sekunden ab Clip-Beginn in der Quelle.</param>
    public double BeatOfSourceSeconds(double sourceSeconds)
        => Audio.IsWarped ? ClipAudioRenderer.SourceSecondsToBeat(Audio, sourceSeconds) : sourceSeconds * Math.Max(1.0, Clip.Track.ProjectTempoBeatsPerMinute) / 60.0;

    /// <summary>
    /// Wie stark das Audio an einer Stelle gedehnt ist: 1 = unverändert, größer = gedehnt (langsamer), kleiner = gestaucht.
    /// </summary>
    /// <param name="beat">Schläge ab Clip-Anfang.</param>
    public double StretchAt(double beat)
    {
        if (!Audio.IsWarped || Audio.WarpMarkers.Count == 0)
        {
            return 1.0;
        }

        IReadOnlyList<WarpMarker> markers = ClipAudioRenderer.EffectiveMarkers(Audio);
        for (int index = 1; index < markers.Count; index++)
        {
            if (beat <= markers[index].Beat)
            {
                double slope = (markers[index].SourceSeconds - markers[index - 1].SourceSeconds) / (markers[index].Beat - markers[index - 1].Beat);
                return slope <= 1e-9 ? 1.0 : ClipAudioRenderer.SourceSecondsPerBeat(Audio) / slope;
            }
        }

        return 1.0;
    }

    /// <summary>
    /// Setzt einen Warp-Marker: Das Audio, das jetzt an dieser Stelle erklingt, bleibt dort angeheftet. Schaltet
    /// „Tempo folgen“ ein, falls nötig – der Clip klingt danach unverändert.
    /// </summary>
    /// <param name="beat">Schläge ab Clip-Anfang.</param>
    /// <returns>Platz des Markers in <see cref="WarpMarkers"/> (−1, wenn nichts gesetzt wurde).</returns>
    public int AddWarpMarker(double beat)
    {
        if (Clip.Definition.Audio is null || !double.IsFinite(beat) || beat <= MinimumMarkerGapBeats || beat >= Clip.LengthBeats - MinimumMarkerGapBeats)
        {
            return -1;
        }

        if (Audio.WarpMarkers.Any(marker => Math.Abs(marker.Beat - beat) < MinimumMarkerGapBeats))
        {
            return Audio.WarpMarkers.FindIndex(marker => Math.Abs(marker.Beat - beat) < MinimumMarkerGapBeats);
        }

        EditTiming(audio =>
        {
            EnsureWarped(audio);
            double sourceSeconds = ClipAudioRenderer.BeatToSourceSeconds(audio, beat);
            audio.WarpMarkers.Add(new WarpMarker { Beat = beat, SourceSeconds = sourceSeconds });
            audio.WarpMarkers.Sort((first, second) => first.Beat.CompareTo(second.Beat));
        });
        return Audio.WarpMarkers.FindIndex(marker => Math.Abs(marker.Beat - beat) < 1e-9);
    }

    /// <summary>Verschiebt einen Warp-Marker auf einen anderen Schlag: Das Audio davor und dahinter wird gedehnt bzw. gestaucht.</summary>
    /// <param name="index">Platz in <see cref="WarpMarkers"/>.</param>
    /// <param name="beat">Neuer Schlag (bleibt zwischen den Nachbarn).</param>
    public void MoveWarpMarker(int index, double beat)
    {
        List<WarpMarker> markers = Audio.WarpMarkers;
        if (index < 0 || index >= markers.Count || !double.IsFinite(beat))
        {
            return;
        }

        double minimum = (index > 0 ? markers[index - 1].Beat : 0.0) + MinimumMarkerGapBeats;
        double maximum = (index < markers.Count - 1 ? markers[index + 1].Beat : Clip.LengthBeats) - MinimumMarkerGapBeats;
        double newBeat = Math.Clamp(beat, minimum, Math.Max(minimum, maximum));
        if (Math.Abs(markers[index].Beat - newBeat) < 1e-9)
        {
            return;
        }

        EditTiming(audio => audio.WarpMarkers[index].Beat = newBeat);
    }

    /// <summary>Entfernt einen Warp-Marker.</summary>
    /// <param name="index">Platz in <see cref="WarpMarkers"/>.</param>
    public void RemoveWarpMarker(int index)
    {
        if (index >= 0 && index < Audio.WarpMarkers.Count)
        {
            EditTiming(audio => audio.WarpMarkers.RemoveAt(index));
        }
    }

    /// <summary>Ersetzt alle Warp-Marker (Quantisieren). Ungültige Reihenfolgen werden ausgelassen.</summary>
    /// <param name="markers">Marker: Stelle der Quelle und Schlag, aufsteigend.</param>
    public void SetWarpMarkers(IEnumerable<(double SourceSeconds, double Beat)> markers)
    {
        ArgumentNullException.ThrowIfNull(markers);
        if (Clip.Definition.Audio is null)
        {
            return;
        }

        List<WarpMarker> valid = [];
        double lastBeat = 0.0;
        double lastSeconds = 0.0;
        foreach ((double sourceSeconds, double beat) in markers.OrderBy(marker => marker.SourceSeconds))
        {
            if (sourceSeconds > lastSeconds + 1e-4 && beat > lastBeat + MinimumMarkerGapBeats && beat < Clip.LengthBeats - MinimumMarkerGapBeats)
            {
                valid.Add(new WarpMarker { SourceSeconds = sourceSeconds, Beat = beat });
                lastBeat = beat;
                lastSeconds = sourceSeconds;
            }
        }

        EditTiming(audio =>
        {
            EnsureWarped(audio);
            audio.WarpMarkers.Clear();
            audio.WarpMarkers.AddRange(valid);
        });
    }

    // „Tempo folgen“ einschalten, ohne dass sich der Klang ändert: Die Quelle gilt als im Tempo des Projekts gespielt.
    private void EnsureWarped(AudioClipContent audio)
    {
        if (!audio.IsWarped)
        {
            audio.IsWarped = true;
            audio.SourceTempoBeatsPerMinute = Math.Max(1.0, Clip.Track.ProjectTempoBeatsPerMinute);
            audio.WarpMarkers.Clear();
        }
    }

    // Ändert das Timing: beim Ziehen (zwischen Begin- und EndChange) ohne eigenen Rückgängig-Schritt, sonst mit.
    private void EditTiming(Action<AudioClipContent> change)
    {
        if (Clip.Definition.Audio is not AudioClipContent audio)
        {
            return;
        }

        if (_isChanging)
        {
            _pendingDescriptionKey = "Edit_WarpMarker";
            change(audio);
            Clip.RefreshAudio();
            _refreshPlayback(Clip.Track);
        }
        else
        {
            Clip.Track.EditClip(Clip, definition => change(definition.Audio!), "Edit_WarpMarker");
        }

        OnPropertyChanged(nameof(WarpMarkers));
        OnPropertyChanged(nameof(WarpMarkerText));
        OnPropertyChanged(nameof(IsWarped));
        OnPropertyChanged(nameof(SourceTempoText));
        ClearWarpMarkersCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Punkte der Pegelkurve (Schlag ab Clip-Anfang, dB), aufsteigend sortiert. Nur lesen – ändern über die Methoden.</summary>
    public IReadOnlyList<GainPoint> GainPoints => Audio.GainPoints;

    /// <summary>True, wenn der Clip eine Pegelkurve hat.</summary>
    public bool HasGainEnvelope => Audio.GainPoints.Count > 0;

    /// <summary>Pegelkurve löschen.</summary>
    public IRelayCommand ClearGainEnvelopeCommand { get; }

    /// <summary>Wert der Pegelkurve an einer Stelle in dB (0 ohne Kurve).</summary>
    /// <param name="beat">Schläge ab Clip-Anfang.</param>
    public double EnvelopeDecibelsAt(double beat) => GainEnvelope.DecibelsAt(Audio.GainPoints, beat);

    /// <summary>Setzt einen neuen Punkt in die Pegelkurve.</summary>
    /// <param name="beat">Schläge ab Clip-Anfang.</param>
    /// <param name="decibels">Wert in dB.</param>
    /// <returns>Platz des Punkts in <see cref="GainPoints"/> (−1, wenn nichts gesetzt wurde).</returns>
    public int AddGainPoint(double beat, double decibels)
    {
        if (Clip.Definition.Audio is null || !double.IsFinite(beat) || !double.IsFinite(decibels))
        {
            return -1;
        }

        GainPoint point = new() { Beat = beat, Decibels = decibels };
        EditEnvelope(audio =>
        {
            audio.GainPoints.Add(point);
            GainEnvelope.Normalize(audio.GainPoints, Clip.LengthBeats);
        });
        // Nach „Rückgängig“ ist die Liste eine andere: über die Werte wiederfinden.
        return IndexOfPoint(point.Beat, point.Decibels);
    }

    /// <summary>
    /// Verschiebt einen Punkt. Er bleibt zwischen seinen Nachbarn (die Reihenfolge ändert sich nicht) und im Clip.
    /// </summary>
    /// <param name="index">Platz in <see cref="GainPoints"/>.</param>
    /// <param name="beat">Neue Stelle.</param>
    /// <param name="decibels">Neuer Wert.</param>
    public void MoveGainPoint(int index, double beat, double decibels)
    {
        List<GainPoint> points = Audio.GainPoints;
        if (index < 0 || index >= points.Count || !double.IsFinite(beat) || !double.IsFinite(decibels))
        {
            return;
        }

        double minimum = index > 0 ? points[index - 1].Beat : 0.0;
        double maximum = index < points.Count - 1 ? points[index + 1].Beat : Clip.LengthBeats;
        double newBeat = Math.Clamp(beat, minimum, Math.Max(minimum, maximum));
        double newDecibels = Math.Clamp(decibels, GainEnvelope.MinimumDecibels, GainEnvelope.MaximumDecibels);
        if (Math.Abs(points[index].Beat - newBeat) < 1e-9 && Math.Abs(points[index].Decibels - newDecibels) < 1e-9)
        {
            return;
        }

        EditEnvelope(audio =>
        {
            audio.GainPoints[index].Beat = newBeat;
            audio.GainPoints[index].Decibels = newDecibels;
        });
    }

    /// <summary>Entfernt einen Punkt der Pegelkurve.</summary>
    /// <param name="index">Platz in <see cref="GainPoints"/>.</param>
    public void RemoveGainPoint(int index)
    {
        if (index >= 0 && index < Audio.GainPoints.Count)
        {
            EditEnvelope(audio => audio.GainPoints.RemoveAt(index));
        }
    }

    /// <summary>Hebt (+) oder senkt (−) einen Bereich der Pegelkurve; davor und dahinter bleibt sie, wie sie ist.</summary>
    /// <param name="startBeat">Beginn in Schlägen ab Clip-Anfang.</param>
    /// <param name="endBeat">Ende.</param>
    /// <param name="deltaDecibels">Änderung in dB.</param>
    public void OffsetGainRange(double startBeat, double endBeat, double deltaDecibels)
    {
        if (Clip.Definition.Audio is null || !double.IsFinite(startBeat) || !double.IsFinite(endBeat) || !double.IsFinite(deltaDecibels))
        {
            return;
        }

        double start = Math.Clamp(Math.Min(startBeat, endBeat), 0.0, Clip.LengthBeats);
        double end = Math.Clamp(Math.Max(startBeat, endBeat), 0.0, Clip.LengthBeats);
        EditEnvelope(audio => GainEnvelope.OffsetRange(audio.GainPoints, start, end, deltaDecibels, Clip.LengthBeats));
    }

    /// <summary>Ersetzt die Pegelkurve (Bedienkarte: Pegel und Blenden eines Bereichs).</summary>
    /// <param name="points">Neue Punkte (werden kopiert).</param>
    internal void ReplaceGainPoints(IReadOnlyList<GainPoint> points)
        => EditEnvelope(audio => audio.GainPoints = [.. points.Select(point => point.Clone())]);

    /// <summary>Ersetzt alle Tonhöhenkorrekturen (Bedienkarte: Tonhöhe eines Bereichs).</summary>
    /// <param name="pitchEdits">Neue Korrekturen (werden kopiert).</param>
    internal void ReplacePitchEdits(IReadOnlyList<PitchEdit> pitchEdits)
        => EditPitch(audio => audio.PitchEdits = [.. pitchEdits.Select(edit => edit.Clone())]);

    /// <summary>Höchster Pegel eines Ausschnitts in dBFS, vor Clip-Lautstärke und Pegelkurve; null ohne Audio.</summary>
    /// <param name="definition">Ausschnitt.</param>
    internal double? MeasurePeakDecibels(MidiClipDefinition definition) => _peakProvider(definition);

    private int IndexOfPoint(double beat, double decibels)
    {
        List<GainPoint> points = Audio.GainPoints;
        for (int index = 0; index < points.Count; index++)
        {
            if (Math.Abs(points[index].Beat - Math.Clamp(beat, 0.0, Clip.LengthBeats)) < 1e-9
                && Math.Abs(points[index].Decibels - Math.Clamp(decibels, GainEnvelope.MinimumDecibels, GainEnvelope.MaximumDecibels)) < 1e-9)
            {
                return index;
            }
        }

        return -1;
    }

    // Ändert die Pegelkurve: beim Ziehen (zwischen Begin- und EndChange) ohne eigenen Rückgängig-Schritt, sonst mit.
    private void EditEnvelope(Action<AudioClipContent> change)
    {
        if (Clip.Definition.Audio is not AudioClipContent audio)
        {
            return;
        }

        if (_isChanging)
        {
            _pendingDescriptionKey = "Edit_GainEnvelope";
            change(audio);
            Clip.RefreshAudio();
            _refreshPlayback(Clip.Track);
        }
        else
        {
            Clip.Track.EditClip(Clip, definition => change(definition.Audio!), "Edit_GainEnvelope");
        }

        OnPropertyChanged(nameof(GainPoints));
        OnPropertyChanged(nameof(HasGainEnvelope));
        ClearGainEnvelopeCommand.NotifyCanExecuteChanged();
    }

    private void EditAudio(Action<AudioClipContent> change, string descriptionKey)
    {
        if (Clip.Definition.Audio is null)
        {
            return;
        }

        Clip.Track.EditClip(Clip, definition => change(definition.Audio!), descriptionKey);
        RebuildCompSegments();
        OnPropertyChanged(nameof(IsComped));
        OnPropertyChanged(nameof(SelectedTakeIndex));
        OnPropertyChanged(nameof(WarpMarkerText));
        OnPropertyChanged(nameof(WarpMarkers));
        ResetCompCommand.NotifyCanExecuteChanged();
        ClearWarpMarkersCommand.NotifyCanExecuteChanged();
    }

    private void RebuildCompSegments()
    {
        CompSegments.Clear();
        AudioClipContent audio = Audio;
        if (!audio.IsComped)
        {
            return;
        }

        List<AudioCompSegment> ordered = [.. audio.CompSegments.OrderBy(segment => segment.StartBeat)];
        if (ordered.Count == 0 || ordered[0].StartBeat > 1e-9)
        {
            ordered.Insert(0, new AudioCompSegment { StartBeat = 0.0, TakeIndex = audio.ActiveTakeIndex });
        }

        for (int index = 0; index < ordered.Count; index++)
        {
            double end = index + 1 < ordered.Count ? ordered[index + 1].StartBeat : Clip.LengthBeats;
            CompSegments.Add(new AudioCompSegmentViewModel(this, ordered[index].StartBeat, end, ordered[index].TakeIndex, Takes, _localizationService));
        }
    }

    private AudioClipContent Audio => Clip.Definition.Audio ?? new AudioClipContent();

    private string _pendingDescriptionKey = "Edit_ClipGain";

    private string FormatBeats(double beats) => beats.ToString("0.##", _localizationService.CurrentCulture) + " " + _localizationService["Unit_Beats"];

    private void Change(double newValue, double oldValue, Action<AudioClipContent, double> apply, string descriptionKey, params string[] changedProperties)
    {
        if (Clip.Definition.Audio is not AudioClipContent audio || Math.Abs(newValue - oldValue) < 1e-6)
        {
            return;
        }

        if (_isChanging)
        {
            _pendingDescriptionKey = descriptionKey;
            apply(audio, newValue);
            Clip.RefreshAudio();
            _refreshPlayback(Clip.Track);
        }
        else
        {
            Clip.Track.EditClip(Clip, definition => apply(definition.Audio!, newValue), descriptionKey);
        }

        foreach (string propertyName in changedProperties)
        {
            OnPropertyChanged(propertyName);
        }
    }

    private void ChangeDiscrete<TValue>(TValue newValue, TValue oldValue, Action<AudioClipContent, TValue> apply, string descriptionKey, params string[] changedProperties)
    {
        if (Clip.Definition.Audio is null || EqualityComparer<TValue>.Default.Equals(newValue, oldValue))
        {
            return;
        }

        Clip.Track.EditClip(Clip, definition => apply(definition.Audio!, newValue), descriptionKey);
        foreach (string propertyName in changedProperties)
        {
            OnPropertyChanged(propertyName);
        }

        OnPropertyChanged(nameof(FileName));
    }
}
