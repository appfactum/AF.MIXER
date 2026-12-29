using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Dsp.Instruments.Prisma;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.Visuals.Instruments;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Bühne des Editors von AF Prisma: Quellen wählen, am Prisma den Morph ziehen, einzelne Teiltöne anhören, das Relief
/// zeichnen, den Live-Eingang einfrieren und übernehmen, dazu die Variation des Klangs.
/// </summary>
public sealed partial class PrismaEditorViewModel
{
    private const double StageVelocity = 0.85;
    private const int StageNote = 57;
    private const double StageOctaves = 7.781_36;
    private const double CapturedSeconds = 8.0;
    private const int SearchedPartials = 48;

    private int _selectedSource;
    private StageGrip _grip;
    private bool _isStageNotePlaying;
    private PrismaStageView? _stageView;
    private EditorSide _side;
    private readonly PrismaSourceSettings?[] _shownSources = new PrismaSourceSettings?[PrismaParameters.SourceCount];
    private readonly PrismaSpectrum?[] _shownSpectra = new PrismaSpectrum?[PrismaParameters.SourceCount];

    private enum StageGrip
    {
        None,
        Morph,
        Relief,
        Partial,
    }

    private enum EditorSide
    {
        Shares,
        Pad,
        Live,
    }

    /// <summary>Das spielende Instrument (die Bühne liest daraus die Teiltöne).</summary>
    public PrismaSynthesizer? Live => Synthesizer;

    /// <summary>Der Klang, wie ihn die Bühne zeigt: mit Automation und Schnellreglern, sobald das Instrument ihn spielt.</summary>
    public PrismaParameters StageSound => _grip != StageGrip.None ? _sound : Synthesizer?.Parameters ?? _sound;

    /// <summary>Namen für die Bühne.</summary>
    public PrismaStageView StageView => _stageView ??= new PrismaStageView(SourceName(0), SourceName(1), Text("Prisma_SpectrumTitle"));

    /// <summary>Knöpfe der beiden Quellen.</summary>
    public IReadOnlyList<PrismaSourceChipViewModel> SourceChips { get; }

    /// <summary>Die vier Balken im Kasten „Verwandlung“.</summary>
    public IReadOnlyList<PrismaShareViewModel> Shares { get; }

    /// <summary>Gezeichnete Teiltöne der gewählten Quelle.</summary>
    public PrismaDrawnEditorViewModel DrawnEditor { get; }

    /// <summary>Was am Ende des Verlaufs geschieht.</summary>
    public IReadOnlyList<PrismaOptionViewModel> Travels { get; }

    /// <summary>Gemeinsam oder getrennt verwandeln.</summary>
    public IReadOnlyList<PrismaOptionViewModel> MorphModes { get; }

    /// <summary>Ziele des Magneten.</summary>
    public IReadOnlyList<PrismaOptionViewModel> MagnetTargets { get; }

    /// <summary>Formen des Reliefs.</summary>
    public IReadOnlyList<PrismaOptionViewModel> ReliefTypes { get; }

    /// <summary>Muster des Fächers.</summary>
    public IReadOnlyList<PrismaOptionViewModel> FanPatterns { get; }

    /// <summary>Übernimmt die letzten Sekunden des Live-Eingangs als Aufnahme der Quelle.</summary>
    public IRelayCommand CaptureLiveCommand { get; }

    /// <summary>Auswahl des Live-Eingangs (Spur, Mikrofon, Datei, Satz).</summary>
    public Voices.VoiceSourceViewModel? VoiceSource => _services?.Voice;

    /// <summary>Morph im Kopf des Editors.</summary>
    public double Morph
    {
        get => _sound.Morph;
        set
        {
            double rounded = Math.Round(Math.Clamp(value, 0.0, 1.0), 3);
            if (rounded != _sound.Morph)
            {
                ChangeWhole("morph", sound => writeMorph(sound, rounded));
            }
        }
    }

    /// <summary>„45 %“.</summary>
    public string MorphText => Percent(_sound.Morph);

    /// <summary>Neben dem Detailfeld steht die Verwandlung.</summary>
    public bool ShowsShares
    {
        get => _side == EditorSide.Shares;
        set => selectSide(value, EditorSide.Shares);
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

    /// <summary>„212 Teiltöne“.</summary>
    public string PartialText { get; private set; } = string.Empty;

    /// <summary>Bild des Detailfelds; null = Kurve der Karte.</summary>
    public PrismaDetailPicture? DetailPicture => SignalPath?.SelectedModule?.Id switch
    {
        "sources" => PrismaDetailPicture.Source,
        "morph" => PrismaDetailPicture.Morph,
        "refraction" => PrismaDetailPicture.Refraction,
        "fade" => PrismaDetailPicture.Fade,
        "fan" => PrismaDetailPicture.Fan,
        _ => null,
    };

    /// <summary>Spektren von A und B für die Bilder.</summary>
    public IReadOnlyList<PrismaSpectrum?> Spectra => spectra();

    /// <summary>Gewählte Quelle: 0 = A, 1 = B.</summary>
    public int SelectedSource
    {
        get => _selectedSource;
        set
        {
            int chosen = Math.Clamp(value, 0, PrismaParameters.SourceCount - 1);
            bool isNew = chosen != _selectedSource;
            _selectedSource = chosen;
            bindSourceKnobs();
            SignalPath?.Select("sources");
            if (isNew)
            {
                RefreshAll();
            }
        }
    }

    /// <summary>Die gewählte Quelle hört den Live-Eingang.</summary>
    public bool IsLiveSource => _sound.Sources[_selectedSource].Kind == PrismaSourceKind.Live;

    /// <summary>Mindestens eine Quelle hört den Live-Eingang.</summary>
    public bool UsesLiveInput => _sound.UsesLiveInput;

    /// <summary>Die Teiltöne der gewählten Quelle sind gezeichnet.</summary>
    public bool IsDrawnSource => _sound.Sources[_selectedSource].Kind == PrismaSourceKind.Drawn;

    /// <summary>Der Live-Eingang steht still.</summary>
    public bool IsLiveFrozen
    {
        get => _sound.IsLiveFrozen;
        set => ChangeWhole("live.freeze", sound => sound.IsLiveFrozen = value);
    }

    /// <summary>Herkunft der gewählten Quelle („Stimmen · Frauenstimme“).</summary>
    public string SourceKindText
    {
        get
        {
            PrismaSourceSettings source = _sound.Sources[_selectedSource];
            return source.Kind switch
            {
                PrismaSourceKind.Factory when PrismaFactorySpectra.Find(source.FactoryIdentifier) is { } recipe => EnumName(recipe.Family) + " · " + recipe.Name.ForCulture(Culture),
                PrismaSourceKind.Recording => (LibrarySamplePaths.IsLibraryPath(source.FilePath) ? Text("Prisma_FromLibrary") : Text("Prisma_InSound")) + " · " + SourceName(_selectedSource),
                _ => EnumName(source.Kind),
            };
        }
    }

    /// <summary>Auswahl des Spektrums: Werk nach Gruppen, gezeichnet, eigene Datei, Klänge und Clips des Songs, Live-Eingang.</summary>
    public IReadOnlyList<MenuEntryViewModel> SourceMenu
    {
        get
        {
            PrismaSourceSettings source = _sound.Sources[_selectedSource];
            List<MenuEntryViewModel> entries = [];
            foreach (IGrouping<PrismaSpectrumFamily, PrismaFactorySpectrum> family in PrismaFactorySpectra.All.GroupBy(recipe => recipe.Family))
            {
                entries.Add(MenuEntryViewModel.Submenu(EnumName(family.Key),
                    [.. family.Select(recipe => MenuEntryViewModel.Item(recipe.Name.ForCulture(Culture), new RelayCommand(() => chooseFactory(recipe)),
                        source.Kind == PrismaSourceKind.Factory && source.FactoryIdentifier == recipe.Identifier))]));
            }

            entries.Add(MenuEntryViewModel.Separator());
            entries.Add(MenuEntryViewModel.Item(Text("Prisma_UseDrawn"), new RelayCommand(chooseDrawn), source.Kind == PrismaSourceKind.Drawn));
            entries.Add(MenuEntryViewModel.Item(Text("Prisma_LoadRecording"), new RelayCommand(loadRecording), source.Kind == PrismaSourceKind.Recording));
            IReadOnlyList<NebulaSourceOffer> offers = _services?.Sources?.Invoke() ?? [];
            foreach (bool isInstrument in (bool[])[true, false])
            {
                List<MenuEntryViewModel> group = [.. offers.Where(offer => offer.IsInstrument == isInstrument).Select(offer => MenuEntryViewModel.Item(offer.Name, new RelayCommand(() => take(offer))))];
                if (group.Count > 0)
                {
                    entries.Add(MenuEntryViewModel.Submenu(Text(isInstrument ? "Prisma_FromTrack" : "Prisma_FromClip"), group));
                }
            }

            entries.Add(MenuEntryViewModel.Item(Text("Prisma_UseLive"), new RelayCommand(chooseLive), source.Kind == PrismaSourceKind.Live));
            return entries;
        }
    }

    /// <summary>
    /// Maustaste auf der Bühne gedrückt (Entwurfseinheiten von <see cref="PrismaStagePainter"/>): am Prisma den Morph greifen,
    /// rechts das Relief zeichnen, sonst den nächsten Teilton allein hören.
    /// </summary>
    public void PressStage(float x, float y)
    {
        ReleaseStage();
        if (x < 0f || y < 0f || y > PrismaStagePainter.DesignHeight || x > PrismaStagePainter.DesignWidth)
        {
            return;
        }

        if (x < PrismaStagePainter.TrailLeft)
        {
            _grip = StageGrip.Morph;
            selectModule("morph");
            MoveStage(x, y);
        }
        else if (PrismaStagePainter.ReliefAt(x, y) is not null)
        {
            _grip = StageGrip.Relief;
            selectModule("relief");
            MoveStage(x, y);
        }
        else if (x < PrismaStagePainter.SceneWidth)
        {
            _grip = StageGrip.Partial;
            auditionPartial(y);
        }
    }

    /// <summary>Maus mit gedrückter Taste bewegt.</summary>
    public void MoveStage(float x, float y)
    {
        switch (_grip)
        {
            case StageGrip.Morph:
                Morph = PrismaStagePainter.MorphAt(y);
                break;
            case StageGrip.Relief when PrismaStagePainter.ReliefAt(Math.Max(x, PrismaStagePainter.SceneWidth + 11f), y) is { } point:
                int index = (int)Math.Round(point.Place * (PrismaParameters.ReliefPoints - 1));
                double level = Math.Round(point.Level, 3);
                ChangeWhole("relief.draw", sound =>
                {
                    chooseRelief(sound, PrismaReliefType.Drawn);
                    sound.DrawnRelief[index] = level;
                });
                break;
            default:
                break;
        }
    }

    /// <summary>Maustaste losgelassen: Alle Teiltöne klingen wieder.</summary>
    public void ReleaseStage()
    {
        if (_grip == StageGrip.Partial && Synthesizer is { } synthesizer)
        {
            synthesizer.SoloPartial = -1;
        }

        _grip = StageGrip.None;
        if (_isStageNotePlaying)
        {
            _isStageNotePlaying = false;
            _track.SendLiveNote(false, StageNote, 0.0);
        }
    }

    /// <summary>Anteil von B an einem Bestandteil.</summary>
    internal static double ReadShare(PrismaParameters sound, PrismaMorphShare share) => !sound.IsMorphSplit ? sound.Morph : share switch
    {
        PrismaMorphShare.Pitch => sound.MorphPitch,
        PrismaMorphShare.Color => sound.MorphColor,
        PrismaMorphShare.Motion => sound.MorphMotion,
        _ => sound.MorphNoise,
    };

    /// <summary>Setzt den Anteil eines Bestandteils; die Bestandteile verwandeln sich danach getrennt.</summary>
    internal static void WriteShare(PrismaParameters sound, PrismaMorphShare share, double value)
    {
        splitMorph(sound, isSplit: true);
        _ = share switch
        {
            PrismaMorphShare.Pitch => sound.MorphPitch = value,
            PrismaMorphShare.Color => sound.MorphColor = value,
            PrismaMorphShare.Motion => sound.MorphMotion = value,
            _ => sound.MorphNoise = value,
        };
    }

    /// <summary>Name einer Quelle: Werksspektrum, eigene Aufnahme, „Gezeichnet“ oder „Live-Eingang“.</summary>
    internal string SourceName(int index)
    {
        PrismaSourceSettings source = _sound.Sources[index];
        return source.Kind switch
        {
            PrismaSourceKind.Factory => PrismaFactorySpectra.Find(source.FactoryIdentifier)?.Name.ForCulture(Culture) ?? source.FactoryIdentifier,
            PrismaSourceKind.Recording => source.Name.Length > 0 ? source.Name : Path.GetFileNameWithoutExtension(source.FilePath) is { Length: > 0 } file ? file : EnumName(source.Kind),
            _ => EnumName(source.Kind),
        };
    }

    internal static string ColorTextOf(int index) => "#" + PrismaPreview.SourceColors[index].ToString("X6", CultureInfo.InvariantCulture);

    /// <summary>
    /// Zerlegt eine Datei für die gewählte Quelle. Aufnahmen aus einer Sample-Bibliothek bleiben dort und werden nur
    /// verknüpft; alles andere wird im Klang gespeichert (höchstens 60 Sekunden).
    /// </summary>
    internal bool UseRecording(string path)
    {
        string root = Path.GetFullPath(LibrarySamplePaths.Root) + Path.DirectorySeparatorChar;
        bool isLibrary = LibrarySamplePaths.IsLibraryPath(path) || Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase);
        string stored = isLibrary && !LibrarySamplePaths.IsLibraryPath(path) ? LibrarySamplePaths.Create(Path.GetFullPath(path)[root.Length..]) : path;
        if (PadSamples.LoadFile(stored) is not { Length: > 1_000 } sample)
        {
            _services?.ReportStatus(string.Format(Culture, Text("Prisma_RecordingFailed"), Path.GetFileName(path)));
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

    // Trennen beginnt dort, wo der gemeinsame Morph steht: Der Klang springt nicht.
    private static void splitMorph(PrismaParameters sound, bool isSplit)
    {
        if (isSplit && !sound.IsMorphSplit)
        {
            (sound.MorphPitch, sound.MorphColor, sound.MorphMotion, sound.MorphNoise) = (sound.Morph, sound.Morph, sound.Morph, sound.Morph);
        }

        sound.IsMorphSplit = isSplit;
    }

    // Getrennt verschiebt der gemeinsame Regler alle vier Anteile.
    private static void writeMorph(PrismaParameters sound, double value)
    {
        double step = value - sound.Morph;
        sound.Morph = value;
        if (sound.IsMorphSplit)
        {
            sound.MorphPitch = Math.Clamp(sound.MorphPitch + step, 0.0, 1.0);
            sound.MorphColor = Math.Clamp(sound.MorphColor + step, 0.0, 1.0);
            sound.MorphMotion = Math.Clamp(sound.MorphMotion + step, 0.0, 1.0);
            sound.MorphNoise = Math.Clamp(sound.MorphNoise + step, 0.0, 1.0);
        }
    }

    // „Gezeichnet“ übernimmt die Kurve, die gerade zu sehen ist.
    private static void chooseRelief(PrismaParameters sound, PrismaReliefType type)
    {
        if (type == PrismaReliefType.Drawn && sound.Relief != PrismaReliefType.Drawn)
        {
            double range = Math.Log2(PrismaPreview.HighestHertz / PrismaPreview.LowestHertz);
            sound.DrawnRelief = [.. Enumerable.Range(0, PrismaParameters.ReliefPoints).Select(point => Math.Round(Math.Clamp(
                1.0 + (PrismaPreview.ReliefDecibels(sound, PrismaPreview.LowestHertz * Math.Pow(2.0, range * point / (PrismaParameters.ReliefPoints - 1))) / PrismaPreview.ReliefRange), 0.0, 1.0), 3))];
        }

        sound.Relief = type;
    }

    private void selectModule(string identifier)
    {
        if (SignalPath.SelectedModule?.Id != identifier)
        {
            SignalPath.Select(identifier);
        }
    }

    // Sucht den Strahl unter der Maus: klingende Teiltöne zuerst, sonst die des Klangs bei einer Probenote.
    private void auditionPartial(float vertical)
    {
        PrismaVoiceView[] voices = new PrismaVoiceView[PrismaStagePainter.VoiceLimit];
        float[] pitches = new float[voices.Length * PrismaStagePainter.PartialsPerVoice];
        float[] levels = new float[pitches.Length];
        int count = Synthesizer?.CopyPartials(voices, pitches, levels, PrismaStagePainter.PartialsPerVoice) ?? 0;
        int nearest = 0;
        float distance = float.MaxValue;
        void consider(int partial, double octaves)
        {
            float away = Math.Abs(PrismaStagePainter.HeightOf(octaves) - vertical);
            if (away < distance)
            {
                (nearest, distance) = (partial, away);
            }
        }

        for (int voice = 0; voice < count; voice++)
        {
            for (int partial = 0; partial < voices[voice].PartialCount; partial++)
            {
                int place = (voice * PrismaStagePainter.PartialsPerVoice) + partial;
                if (levels[place] * voices[voice].Level > 0.001f)
                {
                    consider(partial, pitches[place]);
                }
            }
        }

        if (count == 0)
        {
            (double Before, double After)[] partials = PrismaPreview.Refracted(_sound, spectra(), SearchedPartials);
            for (int partial = 0; partial < partials.Length; partial++)
            {
                consider(partial, StageOctaves + partials[partial].After);
            }
        }

        Synthesizer?.SoloPartial = nearest;
        if (count == 0)
        {
            _isStageNotePlaying = true;
            _track.SendLiveNote(true, StageNote, StageVelocity);
        }
    }

    private void storeAudio(string name, string path, float[] left, float[]? right, int sampleRate)
    {
        useAudio(name, path, EmbeddedAudio.Store(left, right, sampleRate));
        if (left.Length > EmbeddedAudio.MaximumSeconds * sampleRate)
        {
            _services?.ReportStatus(string.Format(Culture, Text("Prisma_RecordingCut"), name));
        }
    }

    private void useAudio(string name, string path, string identifier) => changeSource("recording", source =>
    {
        (source.Kind, source.Name, source.FilePath, source.AudioIdentifier) = (PrismaSourceKind.Recording, name, path, identifier);
        resetPath(source, PrismaTravel.Loop, 1.0);
    });

    // Neues Spektrum: ganzer Bereich von vorn, Grundton selbst erkannt.
    private static void resetPath(PrismaSourceSettings source, PrismaTravel travel, double scan)
        => (source.Begin, source.End, source.Position, source.RootNote, source.Travel, source.Scan) = (0.0, 1.0, 0.0, -1.0, travel, scan);

    private void take(NebulaSourceOffer offer)
    {
        if (offer.Capture() is not { Left.Length: > 1_000 } captured)
        {
            _services?.ReportStatus(string.Format(Culture, Text("Prisma_RecordingFailed"), offer.Name));
            return;
        }

        storeAudio(offer.Name, string.Empty, captured.Left, captured.Right, captured.SampleRate);
    }

    private void chooseFactory(PrismaFactorySpectrum recipe) => changeSource("factory", source =>
    {
        (source.Kind, source.FactoryIdentifier) = (PrismaSourceKind.Factory, recipe.Identifier);
        resetPath(source, recipe.IsDecaying ? PrismaTravel.Once : PrismaTravel.PingPong, 1.0);
    });

    private void chooseDrawn() => changeSource("draw", source => source.Kind = PrismaSourceKind.Drawn);

    private void chooseLive()
    {
        changeSource("live", source =>
        {
            source.Kind = PrismaSourceKind.Live;
            resetPath(source, PrismaTravel.PingPong, 0.0);
        });
        ShowsLive = true;
    }

    private void captureLive()
    {
        if (Synthesizer?.CaptureLive(CapturedSeconds) is not { Left.Length: > 4_800 } captured || captured.Left.All(sample => Math.Abs(sample) < 1e-4f))
        {
            _services?.ReportStatus(Text("Prisma_LiveSilent"));
            return;
        }

        storeAudio(EnumName(PrismaSourceKind.Live) + " " + DateTime.Now.ToString("HH:mm", Culture), string.Empty, captured.Left, captured.Right, captured.SampleRate);
    }

    private void loadRecording()
    {
        if (_services?.Files.ShowOpenAudioFileDialog(Text("Prisma_LoadRecording")) is string path)
        {
            UseRecording(path);
        }
    }

    private void changeSource(string mergeKey, Action<PrismaSourceSettings> apply)
        => ChangeWhole("source." + mergeKey, sound => apply(sound.Sources[_selectedSource]));

    private PrismaOptionViewModel[] options<TEnum>(string mergeKey, Func<PrismaParameters, TEnum> read, Action<PrismaParameters, TEnum> write)
        where TEnum : struct, Enum
        => [.. Enum.GetValues<TEnum>().Select(value => new PrismaOptionViewModel(EnumName(value), "Prisma" + mergeKey,
            () => EqualityComparer<TEnum>.Default.Equals(read(_sound), value), () => ChangeWhole(mergeKey, sound => write(sound, value))))];

    private void selectSide(bool isSelected, EditorSide side)
    {
        if (isSelected && _side != side)
        {
            _side = side;
            OnPropertyChanged(nameof(ShowsShares));
            OnPropertyChanged(nameof(ShowsPad));
            OnPropertyChanged(nameof(ShowsLive));
        }
    }

    // Spektren beider Quellen; gemerkt, damit Bilder und Regler sie nicht bei jeder Bewegung suchen.
    private PrismaSpectrum?[] spectra()
    {
        for (int index = 0; index < PrismaParameters.SourceCount; index++)
        {
            PrismaSourceSettings source = _sound.Sources[index];
            if (_shownSources[index] is not { } shown || source.Kind != shown.Kind || source.FactoryIdentifier != shown.FactoryIdentifier || source.AudioIdentifier != shown.AudioIdentifier
                || source.FilePath != shown.FilePath || (source.Kind == PrismaSourceKind.Drawn && !source.Drawn.AsSpan().SequenceEqual(shown.Drawn)))
            {
                _shownSources[index] = source.Clone();
                _shownSpectra[index] = PrismaPreview.SpectrumOf(source);
            }
        }

        return _shownSpectra;
    }

    private PrismaSpectrum? selectedSpectrum() => spectra()[_selectedSource];

    private void startNewSound()
    {
        PrismaParameters fresh = PrismaPresets.CreateNew();
        fresh.Name = Text("Prisma_NewSound");
        string previousData = Definition.InstrumentData;
        string newData = PrismaSerializer.Encode(fresh);
        StoreData(newData);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "prisma.new", previousData, newData, StoreData, "Edit_PrismaSound"));
    }

    // Position und Pegel haben je Quelle ein eigenes Ziel der Modulation.
    private void bindSourceKnobs()
    {
        _positionKnob.ModulatedAs((int)PrismaModDestination.PositionA + _selectedSource);
        _toneKnob.ModulatedAs((int)PrismaModDestination.ToneA + _selectedSource);
    }

    private void refreshSources()
    {
        foreach (PrismaSourceChipViewModel chip in SourceChips ?? [])
        {
            chip.Refresh();
        }

        foreach (PrismaShareViewModel share in Shares ?? [])
        {
            share.Refresh();
        }

        foreach (PrismaOptionViewModel option in (IEnumerable<PrismaOptionViewModel>)[.. Travels ?? [], .. MorphModes ?? [], .. MagnetTargets ?? [], .. ReliefTypes ?? [], .. FanPatterns ?? []])
        {
            option.Refresh();
        }

        DrawnEditor?.Refresh();
        _stageView = null;
        OnPropertyChanged(nameof(SelectedSource));
        OnPropertyChanged(nameof(SourceMenu));
        OnPropertyChanged(nameof(SourceKindText));
        OnPropertyChanged(nameof(IsDrawnSource));
        OnPropertyChanged(nameof(UsesLiveInput));
        OnPropertyChanged(nameof(Morph));
        OnPropertyChanged(nameof(MorphText));
        OnPropertyChanged(nameof(StageView));
    }

    private void refreshPartialCount(PrismaSynthesizer? synthesizer)
    {
        string text = string.Format(Culture, Text("Prisma_PartialsSounding"), synthesizer?.PartialCount ?? 0);
        if (text != PartialText)
        {
            PartialText = text;
            OnPropertyChanged(nameof(PartialText));
        }
    }

    private string describeSource()
    {
        PrismaSourceSettings source = _sound.Sources[_selectedSource];
        return source.Kind switch
        {
            PrismaSourceKind.Live => Text("Prisma_DescLive"),
            PrismaSourceKind.Drawn => Text("Prisma_DescDrawn"),
            _ => selectedSpectrum() switch
            {
                null => Text("Prisma_DescMissing"),
                { IsHarmonic: true } spectrum => string.Format(Culture, Text("Prisma_DescHarmonic"), noteName(Math.Round(spectrum.RootNote)), spectrum.Seconds),
                { } spectrum => string.Format(Culture, Text("Prisma_DescInharmonic"), spectrum.PartialCount, spectrum.Seconds),
            },
        };
    }

    // Variation: verschiebt Morph, Verlauf, Relief, Ausklang und Fächer ein Stück; Quellen, Magnet, Stimmen und Pegel bleiben,
    // damit der Klang seinen Charakter behält.
    private void vary()
    {
        Random random = Random.Shared;
        double near(double value, double range, double minimum = 0.0, double maximum = 1.0)
            => Math.Round(Math.Clamp(value + (((random.NextDouble() * 2.0) - 1.0) * range), minimum, maximum), 3);
        ChangeWhole("variation" + Environment.TickCount64.ToString(CultureInfo.InvariantCulture), sound =>
        {
            writeMorph(sound, near(sound.Morph, 0.25));
            sound.CutoffHz = Math.Clamp(sound.CutoffHz * Math.Pow(2.0, ((random.NextDouble() * 2.0) - 1.0) * 0.7), 20.0, 20_000.0);
            sound.Resonance = near(sound.Resonance, 0.12);
            sound.OddEven = near(sound.OddEven, 0.15, -1.0);
            sound.Rise = near(sound.Rise, 0.15);
            sound.Damping = near(sound.Damping, 0.1);
            sound.Tilt = near(sound.Tilt, 0.12, -1.0);
            sound.Spread = near(sound.Spread, 0.2);
            sound.Wander = near(sound.Wander, 0.2);
            sound.Beating = near(sound.Beating, 0.15);
            foreach (PrismaSourceSettings source in sound.Sources.Where(source => source.Travel != PrismaTravel.Once))
            {
                source.Position = near(source.Position, 0.25);
            }
        });
    }
}
