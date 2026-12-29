using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Nebula;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.Visuals.Instruments;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Bühne des Editors von AF Nebula: Wolken wählen, ihre Aufnahme aussuchen, Ort und Umkreis im Bild ziehen, die Aufnahme mit
/// der Maus abhören, den Live-Eingang einfrieren und übernehmen, dazu die Variation des Klangs.
/// </summary>
public sealed partial class NebulaEditorViewModel
{
    private const double StageVelocity = 0.85;
    private const int StageNote = 57;
    private const double MarkerZone = 0.15;
    private const double EdgeReach = 0.012;
    private const double CrossReach = 0.06;
    private const double CapturedSeconds = 8.0;
    private const double SmallestSpan = 0.02;

    private int _selectedCloud;
    private StageGrip _grip;
    private bool _isAuditioning;
    private NebulaStageView? _stageView;
    private NebulaCloudSettings? _shownCloud;
    private NebulaRecording? _shownRecording;

    private enum StageGrip
    {
        None,
        Position,
        Spray,
        Cross,
    }

    /// <summary>Das spielende Instrument (die Bühne liest daraus die Körner).</summary>
    public NebulaSynthesizer? Live => Synthesizer;

    /// <summary>Der Klang, wie ihn die Bühne zeigt: mit Automation und Schnellreglern, sobald das Instrument ihn spielt.</summary>
    public NebulaParameters StageSound => _grip != StageGrip.None ? _sound : Synthesizer?.Parameters ?? _sound;

    /// <summary>Zusätze der Bühne: gewählte Wolke, ihre Aufnahmen und die Klangkarte.</summary>
    public NebulaStageView StageView => _stageView ??= new NebulaStageView(_selectedCloud,
        [.. Enumerable.Range(0, NebulaParameters.CloudCount).Select(index => Synthesizer?.RecordingOf(index))], Synthesizer?.StarMap,
        [Text("Nebula_AxisDark"), Text("Nebula_AxisBright"), Text("Nebula_AxisSmooth"), Text("Nebula_AxisRough"), Text("Nebula_AxisNow"), Text("Nebula_AxisAgo"), Text("Nebula_LiveWaiting")]);

    /// <summary>Knöpfe der vier Wolken.</summary>
    public IReadOnlyList<NebulaCloudChipViewModel> CloudChips { get; }

    /// <summary>Pegel der vier Wolken.</summary>
    public IReadOnlyList<NebulaCloudLevelViewModel> CloudLevels { get; }

    /// <summary>Was am Ende der Aufnahme geschieht.</summary>
    public IReadOnlyList<NebulaOptionViewModel> Travels { get; }

    /// <summary>Bezug des Laufs.</summary>
    public IReadOnlyList<NebulaOptionViewModel> Scopes { get; }

    /// <summary>Wann Körner beginnen.</summary>
    public IReadOnlyList<NebulaOptionViewModel> Flows { get; }

    /// <summary>Arten der Stimmung.</summary>
    public IReadOnlyList<NebulaOptionViewModel> Tunings { get; }

    /// <summary>Erlaubte Intervalle.</summary>
    public IReadOnlyList<NebulaOptionViewModel> IntervalKinds { get; }

    /// <summary>Schaltet die gewählte Wolke aus.</summary>
    public IRelayCommand RemoveCloudCommand { get; }

    /// <summary>Übernimmt die letzten Sekunden des Live-Eingangs als Aufnahme der Wolke.</summary>
    public IRelayCommand CaptureLiveCommand { get; }

    /// <summary>Auswahl des Live-Eingangs (Spur, Mikrofon, Datei, Satz).</summary>
    public Voices.VoiceSourceViewModel? VoiceSource => _services?.Voice;

    /// <summary>Neben dem Detailfeld stehen die Pegel der Wolken.</summary>
    public bool ShowsClouds
    {
        get => _side == EditorSide.Clouds;
        set => selectSide(value, EditorSide.Clouds);
    }

    /// <summary>Neben dem Detailfeld steht das X/Y-Pad.</summary>
    public bool ShowsPad
    {
        get => _side == EditorSide.Pad;
        set => selectSide(value, EditorSide.Pad);
    }

    /// <summary>Neben dem Detailfeld steht der Live-Eingang.</summary>
    public bool ShowsLive
    {
        get => _side == EditorSide.Live;
        set => selectSide(value, EditorSide.Live);
    }

    private EditorSide _side;

    private enum EditorSide
    {
        Clouds,
        Pad,
        Live,
    }

    /// <summary>Hinweis am Rand der Bühne.</summary>
    public string StageHint => Text(_sound.Order == NebulaOrder.Timbre ? "Nebula_HintTimbre" : "Nebula_HintTime");

    /// <summary>„37 Körner“.</summary>
    public string GrainText { get; private set; } = string.Empty;

    /// <summary>Gewählte Wolke 0 … 3.</summary>
    public int SelectedCloud
    {
        get => _selectedCloud;
        set
        {
            int chosen = Math.Clamp(value, 0, NebulaParameters.CloudCount - 1);
            if (SignalPath?.SelectedModule?.Id is not ("recording" or "place" or "grains" or "tuning" or "scatter"))
            {
                SignalPath?.Select("recording");
            }

            if (chosen != _selectedCloud)
            {
                _selectedCloud = chosen;
                bindCloudKnobs();
                RefreshAll();
            }
        }
    }

    /// <summary>Die Stellen der Aufnahme sind nach Zeit geordnet.</summary>
    public bool IsTimeOrder
    {
        get => _sound.Order == NebulaOrder.Time;
        set => selectOrder(value, NebulaOrder.Time);
    }

    /// <summary>Die Stellen aller Aufnahmen sind nach ihrem Klang geordnet.</summary>
    public bool IsTimbreOrder
    {
        get => _sound.Order == NebulaOrder.Timbre;
        set => selectOrder(value, NebulaOrder.Timbre);
    }

    /// <summary>Was die gewählte Ordnung tut.</summary>
    public string OrderDescription => Text("Nebula_DescOrder" + _sound.Order);

    /// <summary>Die gewählte Wolke hört den Live-Eingang.</summary>
    public bool IsLiveCloud => _sound.Clouds[_selectedCloud].Source == NebulaSourceKind.Live;

    /// <summary>Der Live-Eingang steht still.</summary>
    public bool IsLiveFrozen
    {
        get => _sound.IsLiveFrozen;
        set => ChangeWhole("live.freeze", sound => sound.IsLiveFrozen = value);
    }

    /// <summary>Herkunft der gewählten Aufnahme („Werk · Stimmen“).</summary>
    public string RecordingKindText
    {
        get
        {
            NebulaCloudSettings cloud = _sound.Clouds[_selectedCloud];
            return cloud.Source switch
            {
                NebulaSourceKind.Factory when NebulaFactoryRecordings.Find(cloud.FactoryIdentifier) is { } recipe => EnumName(recipe.Family) + " · " + recipe.Name.ForCulture(Culture),
                NebulaSourceKind.Recording => (LibrarySamplePaths.IsLibraryPath(cloud.FilePath) ? Text("Nebula_FromLibrary") : Text("Nebula_InSound")) + " · " + CloudName(_selectedCloud),
                _ => EnumName(cloud.Source),
            };
        }
    }

    /// <summary>Auswahl der Aufnahme: Werk nach Gruppen, eigene Datei, Klänge und Clips des Songs, Live-Eingang.</summary>
    public IReadOnlyList<MenuEntryViewModel> RecordingMenu
    {
        get
        {
            NebulaCloudSettings cloud = _sound.Clouds[_selectedCloud];
            List<MenuEntryViewModel> entries = [];
            foreach (IGrouping<NebulaRecordingFamily, NebulaFactoryRecording> family in NebulaFactoryRecordings.All.GroupBy(recipe => recipe.Family))
            {
                entries.Add(MenuEntryViewModel.Submenu(EnumName(family.Key),
                    [.. family.Select(recipe => MenuEntryViewModel.Item(recipe.Name.ForCulture(Culture), new RelayCommand(() => chooseFactory(recipe)),
                        cloud.Source == NebulaSourceKind.Factory && cloud.FactoryIdentifier == recipe.Identifier))]));
            }

            entries.Add(MenuEntryViewModel.Separator());
            entries.Add(MenuEntryViewModel.Item(Text("Nebula_LoadRecording"), new RelayCommand(loadRecording), cloud.Source == NebulaSourceKind.Recording));
            IReadOnlyList<NebulaSourceOffer> offers = _services?.Sources?.Invoke() ?? [];
            foreach (bool isInstrument in (bool[])[true, false])
            {
                List<MenuEntryViewModel> group = [.. offers.Where(offer => offer.IsInstrument == isInstrument).Select(offer => MenuEntryViewModel.Item(offer.Name, new RelayCommand(() => take(offer))))];
                if (group.Count > 0)
                {
                    entries.Add(MenuEntryViewModel.Submenu(Text(isInstrument ? "Nebula_FromTrack" : "Nebula_FromClip"), group));
                }
            }

            entries.Add(MenuEntryViewModel.Item(Text("Nebula_UseLive"), new RelayCommand(chooseLive), cloud.Source == NebulaSourceKind.Live));
            return entries;
        }
    }

    /// <summary>
    /// Maustaste auf der Bühne gedrückt (Anteile 0 … 1 des linken Bilds): greift den Ort oder den Rand des Umkreises, sonst
    /// spielt ein Ton genau an dieser Stelle.
    /// </summary>
    public void PressStage(double x, double y)
    {
        ReleaseStage();
        if (x is < 0.0 or > 1.0 || y is < 0.0 or > 1.0)
        {
            return;
        }

        NebulaCloudSettings cloud = _sound.Clouds[_selectedCloud];
        double position = placeOnStage(cloud);
        if (_sound.Order == NebulaOrder.Timbre)
        {
            _grip = Math.Sqrt(Math.Pow((x - cloud.Position) * NebulaStagePainter.PictureAspect, 2.0) + Math.Pow(y - cloud.Texture, 2.0)) < CrossReach ? StageGrip.Cross : StageGrip.None;
        }
        else if (y < MarkerZone)
        {
            _grip = StageGrip.Position;
        }
        else if (Math.Abs(Math.Abs(x - position) - (cloud.Spray * 0.5 * (cloud.End - cloud.Begin))) < EdgeReach)
        {
            _grip = StageGrip.Spray;
        }

        if (_grip != StageGrip.None)
        {
            if (SignalPath.SelectedModule?.Id != "place")
            {
                SignalPath.Select("place");
            }

            MoveStage(x, y);
            return;
        }

        _isAuditioning = true;
        Synthesizer?.AuditionAt(x, y);
        _track.SendLiveNote(true, StageNote, StageVelocity);
    }

    /// <summary>Maus mit gedrückter Taste bewegt.</summary>
    public void MoveStage(double x, double y)
    {
        x = Math.Clamp(x, 0.0, 1.0);
        y = Math.Clamp(y, 0.0, 1.0);
        int index = _selectedCloud;
        NebulaCloudSettings cloud = _sound.Clouds[index];
        double span = Math.Max(SmallestSpan, cloud.End - cloud.Begin);
        switch (_grip)
        {
            case StageGrip.Position:
                double position = Math.Round(Math.Clamp((x - cloud.Begin) / span, 0.0, 1.0), 3);
                ChangeWhole("cloud.position", sound => sound.Clouds[index].Position = position);
                break;
            case StageGrip.Spray:
                double spray = Math.Round(Math.Clamp(Math.Abs(x - placeOnStage(cloud)) * 2.0 / span, 0.0, 1.0), 3);
                ChangeWhole("cloud.spray", sound => sound.Clouds[index].Spray = spray);
                break;
            case StageGrip.Cross:
                ChangeWhole("cloud.place", sound => (sound.Clouds[index].Position, sound.Clouds[index].Texture) = (Math.Round(x, 3), Math.Round(y, 3)));
                break;
            default:
                if (_isAuditioning)
                {
                    Synthesizer?.AuditionAt(x, y);
                }

                break;
        }
    }

    /// <summary>Maustaste losgelassen: Ton beenden, Ort übernehmen.</summary>
    public void ReleaseStage()
    {
        _grip = StageGrip.None;
        if (_isAuditioning)
        {
            _isAuditioning = false;
            _track.SendLiveNote(false, StageNote, 0.0);
            Synthesizer?.EndAudition();
        }
    }

    /// <summary>Name einer Wolke: Werksaufnahme, eigene Aufnahme oder „Live-Eingang“.</summary>
    internal string CloudName(int index)
    {
        NebulaCloudSettings cloud = _sound.Clouds[index];
        return cloud.Source switch
        {
            NebulaSourceKind.Factory => NebulaFactoryRecordings.Find(cloud.FactoryIdentifier)?.Name.ForCulture(Culture) ?? cloud.FactoryIdentifier,
            NebulaSourceKind.Recording => cloud.Name.Length > 0 ? cloud.Name : Path.GetFileNameWithoutExtension(cloud.FilePath) is { Length: > 0 } file ? file : EnumName(cloud.Source),
            _ => EnumName(cloud.Source),
        };
    }

    internal static string ColorTextOf(int index) => "#" + NebulaPreview.CloudColors[index].ToString("X6", CultureInfo.InvariantCulture);

    /// <summary>
    /// Lädt eine Datei in die gewählte Wolke. Aufnahmen aus einer Sample-Bibliothek bleiben dort und werden nur verknüpft;
    /// alles andere wird im Klang gespeichert (höchstens 60 Sekunden).
    /// </summary>
    internal bool UseRecording(string path)
    {
        string root = Path.GetFullPath(LibrarySamplePaths.Root) + Path.DirectorySeparatorChar;
        bool isLibrary = LibrarySamplePaths.IsLibraryPath(path) || Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase);
        string stored = isLibrary && !LibrarySamplePaths.IsLibraryPath(path) ? LibrarySamplePaths.Create(Path.GetFullPath(path)[root.Length..]) : path;
        if (PadSamples.LoadFile(stored) is not { Length: > 1_000 } sample)
        {
            _services?.ReportStatus(string.Format(Culture, Text("Nebula_RecordingFailed"), Path.GetFileName(path)));
            return false;
        }

        if (isLibrary)
        {
            useAudio(sample.Name, stored, string.Empty);
        }
        else
        {
            storeAudio(sample.Name, stored, sample.Left, sample.Right, sample.SampleRate);
        }

        return true;
    }

    private void storeAudio(string name, string path, float[] left, float[]? right, int sampleRate)
    {
        string identifier = EmbeddedAudio.Store(left, right, sampleRate);
        useAudio(name, path, identifier);
        if (left.Length > EmbeddedAudio.MaximumSeconds * sampleRate)
        {
            _services?.ReportStatus(string.Format(Culture, Text("Nebula_RecordingCut"), name));
        }
    }

    private void useAudio(string name, string path, string identifier)
    {
        NebulaRecording? recording = identifier.Length > 0 ? NebulaRecording.LoadEmbedded(identifier, name) : NebulaRecording.LoadFile(path);
        changeCloud("recording", cloud =>
        {
            (cloud.Source, cloud.Name, cloud.FilePath, cloud.AudioIdentifier) = (NebulaSourceKind.Recording, name, path, identifier);
            resetPlace(cloud, recording?.IsPitched == true);
        });
    }

    // Neue Aufnahme: ganzer Bereich, Grundton selbst erkannt; Geräusche folgen der Taste nicht.
    private static void resetPlace(NebulaCloudSettings cloud, bool isPitched)
    {
        (cloud.Begin, cloud.End, cloud.RootNote) = (0.0, 1.0, -1.0);
        if (isPitched && cloud.Tuning == NebulaTuning.Free)
        {
            (cloud.Tuning, cloud.KeyTracking) = (NebulaTuning.Tuned, 1.0);
        }
        else if (!isPitched)
        {
            (cloud.Tuning, cloud.KeyTracking) = (NebulaTuning.Free, 0.0);
        }
    }

    private void take(NebulaSourceOffer offer)
    {
        if (offer.Capture() is not { Left.Length: > 1_000 } captured)
        {
            _services?.ReportStatus(string.Format(Culture, Text("Nebula_RecordingFailed"), offer.Name));
            return;
        }

        storeAudio(offer.Name, string.Empty, captured.Left, captured.Right, captured.SampleRate);
    }

    private void chooseFactory(NebulaFactoryRecording recipe) => changeCloud("factory", cloud =>
    {
        (cloud.Source, cloud.FactoryIdentifier) = (NebulaSourceKind.Factory, recipe.Identifier);
        resetPlace(cloud, recipe.IsPitched);
    });

    private void chooseLive()
    {
        changeCloud("live", cloud =>
        {
            cloud.Source = NebulaSourceKind.Live;
            (cloud.Position, cloud.Scan, cloud.NoteOffset) = (0.0, 0.0, 0.0);
            cloud.Spray = Math.Min(cloud.Spray, 0.1);
            resetPlace(cloud, isPitched: true);
        });
        ShowsLive = true;
    }

    private void captureLive()
    {
        if (Synthesizer?.CaptureLive(CapturedSeconds) is not { Left.Length: > 4_800 } captured || captured.Left.All(sample => Math.Abs(sample) < 1e-4f))
        {
            _services?.ReportStatus(Text("Nebula_LiveSilent"));
            return;
        }

        storeAudio(EnumName(NebulaSourceKind.Live) + " " + DateTime.Now.ToString("HH:mm", Culture), string.Empty, captured.Left, captured.Right, captured.SampleRate);
    }

    private void loadRecording()
    {
        if (_services?.Files.ShowOpenAudioFileDialog(Text("Nebula_LoadRecording")) is string path)
        {
            UseRecording(path);
        }
    }

    private void changeCloud(string mergeKey, Action<NebulaCloudSettings> apply)
        => ChangeWhole("cloud." + mergeKey, sound =>
        {
            sound.Clouds[_selectedCloud].IsEnabled = true;
            apply(sound.Clouds[_selectedCloud]);
        });

    private NebulaOptionViewModel[] options<TEnum>(string mergeKey, Func<NebulaParameters, TEnum> read, Action<NebulaParameters, TEnum> write)
        where TEnum : struct, Enum
        => [.. Enum.GetValues<TEnum>().Select(value => new NebulaOptionViewModel(EnumName(value), "Nebula" + mergeKey,
            () => EqualityComparer<TEnum>.Default.Equals(read(_sound), value), () => ChangeWhole(mergeKey, sound => write(sound, value))))];

    private void selectOrder(bool isSelected, NebulaOrder order)
    {
        if (isSelected && _sound.Order != order)
        {
            ChangeWhole("order", sound => sound.Order = order);
            OnPropertyChanged(nameof(StageHint));
        }
    }

    private void selectSide(bool isSelected, EditorSide side)
    {
        if (isSelected && _side != side)
        {
            _side = side;
            OnPropertyChanged(nameof(ShowsClouds));
            OnPropertyChanged(nameof(ShowsPad));
            OnPropertyChanged(nameof(ShowsLive));
        }
    }

    private static double placeOnStage(NebulaCloudSettings cloud) => cloud.Begin + (cloud.Position * (cloud.End - cloud.Begin));

    // Aufnahme der gewählten Wolke; gemerkt, damit Bilder und Regler sie nicht bei jeder Bewegung suchen.
    private NebulaRecording? selectedRecording()
    {
        NebulaCloudSettings cloud = _sound.Clouds[_selectedCloud];
        if (_shownCloud is null || cloud.Source != _shownCloud.Source || cloud.FactoryIdentifier != _shownCloud.FactoryIdentifier || cloud.AudioIdentifier != _shownCloud.AudioIdentifier || cloud.FilePath != _shownCloud.FilePath)
        {
            _shownCloud = cloud.Clone();
            _shownRecording = NebulaPreview.RecordingOf(cloud);
        }

        return _shownRecording;
    }

    private void startNewSound()
    {
        NebulaParameters fresh = NebulaPresets.CreateNew();
        fresh.Name = Text("Nebula_NewSound");
        string previousData = Definition.InstrumentData;
        string newData = NebulaSerializer.Encode(fresh);
        _selectedCloud = 0;
        bindCloudKnobs();
        StoreData(newData);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "nebula.new", previousData, newData, StoreData, "Edit_NebulaSound"));
    }

    private void removeCloud()
    {
        int removed = _selectedCloud;
        ChangeWhole("cloud.remove", sound => sound.Clouds[removed].IsEnabled = false);
    }

    // Ort, Größe, Dichte und Pegel haben je Wolke ein eigenes Ziel der Modulation.
    private void bindCloudKnobs()
    {
        _positionKnob.ModulatedAs((int)NebulaModDestination.Position1 + _selectedCloud);
        _sizeKnob.ModulatedAs((int)NebulaModDestination.Size1 + _selectedCloud);
        _densityKnob.ModulatedAs((int)NebulaModDestination.Density1 + _selectedCloud);
        _levelKnob.ModulatedAs((int)NebulaModDestination.Level1 + _selectedCloud);
    }

    private void refreshClouds()
    {
        if (!_sound.Clouds[_selectedCloud].IsEnabled)
        {
            _selectedCloud = Math.Max(0, Array.FindIndex(_sound.Clouds, cloud => cloud.IsEnabled));
            bindCloudKnobs();
        }

        foreach (NebulaCloudChipViewModel chip in CloudChips ?? [])
        {
            chip.Refresh();
        }

        foreach (NebulaCloudLevelViewModel level in CloudLevels ?? [])
        {
            level.Refresh();
        }

        foreach (NebulaOptionViewModel option in (IEnumerable<NebulaOptionViewModel>)[.. Travels ?? [], .. Scopes ?? [], .. Flows ?? [], .. Tunings ?? [], .. IntervalKinds ?? []])
        {
            option.Refresh();
        }

        _stageView = null;
        OnPropertyChanged(nameof(SelectedCloud));
        OnPropertyChanged(nameof(RecordingMenu));
        OnPropertyChanged(nameof(RecordingKindText));
        OnPropertyChanged(nameof(StageView));
        OnPropertyChanged(nameof(StageHint));
        RemoveCloudCommand?.NotifyCanExecuteChanged();
    }

    private void refreshGrainCount(NebulaSynthesizer? synthesizer, int sounding)
    {
        string text = string.Format(Culture, Text("Nebula_GrainCount"), sounding > 0 ? synthesizer?.GrainCount ?? 0 : 0);
        if (text != GrainText)
        {
            GrainText = text;
            OnPropertyChanged(nameof(GrainText));
        }

        // Die Engine lädt neue Aufnahmen erst mit dem nächsten Block: Die Bühne holt sie dann nach.
        if (_stageView is { } view && synthesizer is not null && !ReferenceEquals(view.Map, synthesizer.StarMap))
        {
            _stageView = null;
            OnPropertyChanged(nameof(StageView));
        }
    }

    private string describeRecording()
    {
        if (IsLiveCloud)
        {
            return Text("Nebula_DescLive");
        }

        return selectedRecording() switch
        {
            null => Text("Nebula_DescMissing"),
            { IsPitched: true } recording => string.Format(Culture, Text("Nebula_DescPitched"), noteName(Math.Round(recording.RootNote)), recording.Seconds),
            { } recording => string.Format(Culture, Text("Nebula_DescUnpitched"), recording.Seconds),
        };
    }

    private string describeTuning()
    {
        NebulaCloudSettings cloud = _sound.Clouds[_selectedCloud];
        return cloud.Tuning != NebulaTuning.Free && selectedRecording() is { IsPitched: false }
            ? Text("Nebula_DescNoPitch")
            : cloud.Tuning == NebulaTuning.InPhase && IsLiveCloud ? Text("Nebula_DescLiveTuning") : Text("Nebula_Desc" + cloud.Tuning);
    }

    // Variation: verschiebt Ort, Größe, Dichte und Streuung ein Stück; Aufnahmen, Stimmung, Stimmen und Pegel bleiben, damit
    // der Klang seinen Charakter behält.
    private void vary()
    {
        Random random = Random.Shared;
        double near(double value, double range, double minimum = 0.0, double maximum = 1.0)
            => Math.Round(Math.Clamp(value + (((random.NextDouble() * 2.0) - 1.0) * range), minimum, maximum), 3);
        double scaled(double value, double octaves) => value * Math.Pow(2.0, ((random.NextDouble() * 2.0) - 1.0) * octaves);
        ChangeWhole("variation" + Environment.TickCount64.ToString(CultureInfo.InvariantCulture), sound =>
        {
            foreach (NebulaCloudSettings cloud in sound.Clouds)
            {
                cloud.Position = near(cloud.Position, 0.25);
                cloud.Texture = near(cloud.Texture, 0.2);
                cloud.Scan = near(cloud.Scan, 0.15, -2.0, 2.0);
                cloud.Spray = near(cloud.Spray, 0.12);
                cloud.SizeMilliseconds = scaled(cloud.SizeMilliseconds, 0.5);
                cloud.Density = scaled(cloud.Density, 0.35);
                cloud.IntervalChance = cloud.IntervalChance > 0.0 ? near(cloud.IntervalChance, 0.15) : 0.0;
                cloud.Spread = near(cloud.Spread, 0.15);
            }
        });
    }
}
