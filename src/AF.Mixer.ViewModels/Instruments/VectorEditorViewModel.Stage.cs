using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Dsp.Instruments.Vectors;
using AF.Mixer.Dsp.Instruments.Wave;
using AF.Mixer.Engine.Playback;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.Visuals.Instruments;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Klangkarte des Editors von AF Vector: Quellen wählen, verschieben, hinzufügen und entfernen, ihre Welle aussuchen, den
/// Weg zeichnen, die Karte mit der Maus abhören, die Mischung der letzten Note und die Variation des Klangs.
/// </summary>
public sealed partial class VectorEditorViewModel
{
    private const double StageVelocity = 0.85;
    private const int StageNote = 57;
    private const double GrabDistance = 0.1;
    private const double DraftDistance = 0.09;
    private const int DrawnPoints = 16;

    // Wellen neuer Quellen: jede Farbe beginnt mit einem anderen Charakter.
    private static readonly string[] s_newTables = ["analog.basic", "vocal.choir", "additive.flutes", "additive.glass", "analog.pwm", "digital.ppg-3", "fm.bell", "vocal.aeiou-female"];

    private readonly float[] _stageWeights = new float[VectorParameters.SourceCount];
    private int _selectedSource;
    private int _grabbedSource = -1;
    private int _grabbedPoint = -1;
    private bool _isAuditioning;
    private List<VectorPoint>? _draft;
    private VectorStageView? _stageView;

    /// <summary>Das spielende Instrument (die Karte liest daraus die klingenden Noten).</summary>
    public VectorSynthesizer? Live => Synthesizer;

    /// <summary>Der Klang, wie ihn die Karte zeigt: mit Automation und Schnellreglern, sobald das Instrument ihn spielt.</summary>
    public VectorParameters StageSound => _grabbedSource >= 0 || _grabbedPoint >= 0 ? _sound : Synthesizer?.Parameters ?? _sound;

    /// <summary>Zusätze der Karte: gewählte Quelle, Punkte des Wegs, gezeichneter Weg, Namen.</summary>
    public VectorStageView StageView
    {
        get
        {
            string? module = SignalPath?.SelectedModule?.Id;
            VectorStageView view = new(module is "source" or "sequence" ? _selectedSource : -1, module == "path", _draft is null ? null : [.. _draft], _stageView?.Names ?? [.. Enumerable.Range(0, VectorParameters.SourceCount).Select(SourceName)]);
            return _stageView = view;
        }
    }

    /// <summary>Knöpfe der acht Quellen.</summary>
    public IReadOnlyList<VectorSourceChipViewModel> SourceChips { get; }

    /// <summary>Anteile der Quellen an der letzten Note.</summary>
    public IReadOnlyList<VectorMixShareViewModel> MixShares { get; }

    /// <summary>Formen des Wegs.</summary>
    public IReadOnlyList<VectorOptionViewModel> PathShapes { get; }

    /// <summary>Bezug des Wegs.</summary>
    public IReadOnlyList<VectorOptionViewModel> PathScopes { get; }

    /// <summary>Formen des Umlaufs.</summary>
    public IReadOnlyList<VectorOptionViewModel> OrbitShapes { get; }

    /// <summary>Laufrichtungen der Wellenfolge.</summary>
    public IReadOnlyList<VectorOptionViewModel> SequenceModes { get; }

    /// <summary>Schaltet „Weg zeichnen“ um.</summary>
    public IRelayCommand DrawCommand { get; }

    /// <summary>Nimmt die gewählte Quelle von der Karte.</summary>
    public IRelayCommand RemoveSourceCommand { get; }

    /// <summary>Der nächste Strich auf der Karte zeichnet einen Weg.</summary>
    public bool IsDrawing
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(StageHint));
            }
        }
    }

    /// <summary>Neben dem Detailfeld steht das X/Y-Pad statt der Mischung.</summary>
    public bool ShowsPad
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(ShowsMix));
            }
        }
    }

    /// <summary>Neben dem Detailfeld steht die Mischung.</summary>
    public bool ShowsMix
    {
        get => !ShowsPad;
        set => ShowsPad = !value;
    }

    /// <summary>Hinweis am Rand der Karte.</summary>
    public string StageHint => Text(IsDrawing ? "Vector_HintDraw" : "Vector_HintMap");

    /// <summary>Gewählte Quelle 0 … 7.</summary>
    public int SelectedSource
    {
        get => _selectedSource;
        set
        {
            int chosen = Math.Clamp(value, 0, VectorParameters.SourceCount - 1);
            if (SignalPath?.SelectedModule?.Id is not ("source" or "sequence"))
            {
                SignalPath?.Select("source");
            }

            if (chosen != _selectedSource)
            {
                _selectedSource = chosen;
                bindSourceKnobs();
                RefreshAll();
            }
        }
    }

    /// <summary>Verbindung „Überblenden“.</summary>
    public bool IsMix
    {
        get => _sound.Blend == VectorBlend.Mix;
        set => selectBlend(value, VectorBlend.Mix);
    }

    /// <summary>Verbindung „Verschmelzen“.</summary>
    public bool IsMerge
    {
        get => _sound.Blend == VectorBlend.Merge;
        set => selectBlend(value, VectorBlend.Merge);
    }

    /// <summary>Verbindung „Modulieren“.</summary>
    public bool IsModulate
    {
        get => _sound.Blend == VectorBlend.Modulate;
        set => selectBlend(value, VectorBlend.Modulate);
    }

    /// <summary>Was die gewählte Verbindung tut.</summary>
    public string BlendDescription => Text("Vector_Desc" + _sound.Blend);

    /// <summary>Art der gewählten Quelle („Welle · Analog“).</summary>
    public string SourceKindText
    {
        get
        {
            VectorSourceSettings source = _sound.Sources[_selectedSource];
            string kind = EnumName(source.Kind);
            return source.Kind is VectorSourceKind.Wave or VectorSourceKind.Fm && source.CustomTable is null && WavetableFactoryTables.Find(source.TableIdentifier) is { } table && source.Kind == VectorSourceKind.Wave
                ? kind + " · " + Text("Wave_Family_" + table.Family)
                : kind;
        }
    }

    /// <summary>Auswahl der Klangquelle: Wavetables nach Familien, Rauschen, Aufnahme, eigene Wavetable.</summary>
    public IReadOnlyList<MenuEntryViewModel> SourceMenu
    {
        get
        {
            VectorSourceSettings source = _sound.Sources[_selectedSource];
            List<MenuEntryViewModel> entries = [];
            foreach (IGrouping<string, WavetableInfo> family in WavetableFactoryTables.All.GroupBy(info => info.Family))
            {
                entries.Add(MenuEntryViewModel.Submenu(Text("Wave_Family_" + family.Key),
                    [.. family.Select(info => MenuEntryViewModel.Item(info.Name.ForCulture(Culture), new RelayCommand(() => chooseTable(info)),
                        source.IsSpectral && source.CustomTable is null && source.TableIdentifier == info.Identifier))]));
            }

            entries.Add(MenuEntryViewModel.Separator());
            entries.Add(MenuEntryViewModel.Item(Text("Vector_VectorSourceKind_Noise"), new RelayCommand(() => changeSource("noise", edited => edited.Kind = VectorSourceKind.Noise)), source.Kind == VectorSourceKind.Noise));
            entries.Add(MenuEntryViewModel.Item(Text("Vector_LoadRecording"), new RelayCommand(loadRecording), source.Kind == VectorSourceKind.Recording));
            if (source.Kind == VectorSourceKind.Recording)
            {
                entries.Add(MenuEntryViewModel.Item(Text("Vector_RecordingTonal"), new RelayCommand(() => changeSource("tonal", edited => edited.IsTonal = !edited.IsTonal)), source.IsTonal));
            }

            entries.Add(MenuEntryViewModel.Separator());
            entries.Add(MenuEntryViewModel.Item(Text("Vector_LoadTable"), new RelayCommand(() => loadTable(isRecording: false))));
            entries.Add(MenuEntryViewModel.Item(Text("Vector_TableFromAudio"), new RelayCommand(() => loadTable(isRecording: true))));
            return entries;
        }
    }

    /// <summary>
    /// Maustaste auf der Karte gedrückt (Anteile 0 … 1): greift eine Quelle oder einen Punkt des eigenen Wegs, beginnt einen
    /// Strich oder spielt einen Ton genau an dieser Stelle. Ein Doppelklick auf eine freie Stelle legt eine Quelle an.
    /// </summary>
    public void PressStage(double x, double y, bool isDouble = false)
    {
        ReleaseStage();
        if (x is < 0.0 or > 1.0 || y is < 0.0 or > 1.0)
        {
            return;
        }

        if (IsDrawing)
        {
            _draft = [new VectorPoint(x, y)];
            OnPropertyChanged(nameof(StageView));
            return;
        }

        if (SignalPath.SelectedModule?.Id == "path" && _sound.Path.Shape == VectorPathShape.Custom)
        {
            _grabbedPoint = nearest([.. VectorMap.PointsOf(_sound.Path).Select(placeOnMap)], x, y, GrabDistance * 0.6);
            if (_grabbedPoint >= 0)
            {
                return;
            }
        }

        int hit = nearest([.. _sound.Sources.Select(source => source.IsEnabled ? new VectorPoint(source.X, source.Y) : new VectorPoint(-9.0, -9.0))], x, y, GrabDistance);
        if (hit >= 0)
        {
            SelectedSource = hit;
            _grabbedSource = hit;
            return;
        }

        int free = Array.FindIndex(_sound.Sources, source => !source.IsEnabled);
        if (isDouble && free >= 0)
        {
            AddSource(free, new VectorPoint(x, y));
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
        if (_draft is { } draft)
        {
            if (distance(draft[^1], x, y) >= DraftDistance && draft.Count < VectorPathSettings.MaximumPoints)
            {
                draft.Add(new VectorPoint(x, y));
                OnPropertyChanged(nameof(StageView));
            }
        }
        else if (_grabbedSource >= 0)
        {
            int index = _grabbedSource;
            ChangeWhole("stage.source" + index.ToString(CultureInfo.InvariantCulture), sound => (sound.Sources[index].X, sound.Sources[index].Y) = (Math.Round(x, 3), Math.Round(y, 3)));
        }
        else if (_grabbedPoint >= 0 && _sound.Depth > 0.05)
        {
            int index = _grabbedPoint;
            VectorPoint point = new(Math.Round(Math.Clamp(0.5 + ((x - _sound.CenterX) / _sound.Depth), 0.0, 1.0), 3), Math.Round(Math.Clamp(0.5 + ((y - _sound.CenterY) / _sound.Depth), 0.0, 1.0), 3));
            ChangeWhole("stage.point" + index.ToString(CultureInfo.InvariantCulture), sound =>
            {
                if (index < sound.Path.Points.Length)
                {
                    sound.Path.Points[index] = point;
                }
            });
        }
        else if (_isAuditioning)
        {
            Synthesizer?.AuditionAt(x, y);
        }
    }

    /// <summary>Maustaste losgelassen: Ton beenden, Quelle ablegen oder den gezeichneten Weg übernehmen.</summary>
    public void ReleaseStage()
    {
        (_grabbedSource, _grabbedPoint) = (-1, -1);
        if (_isAuditioning)
        {
            _isAuditioning = false;
            _track.SendLiveNote(false, StageNote, 0.0);
            Synthesizer?.EndAudition();
        }

        if (_draft is not { } draft)
        {
            return;
        }

        _draft = null;
        IsDrawing = false;
        if (draft.Count > 2)
        {
            VectorPoint[] points = thin(draft);
            ChangeWhole("path.drawn", sound =>
            {
                (sound.Path.Shape, sound.Path.Points, sound.Path.LoopStart) = (VectorPathShape.Custom, points, 0);
                sound.Path.End = sound.Path.End == VectorPathEnd.Loop ? VectorPathEnd.PingPong : sound.Path.End;
                (sound.CenterX, sound.CenterY, sound.Depth) = (0.5, 0.5, 1.0);
            });
            SignalPath.Select("path");
        }

        OnPropertyChanged(nameof(StageView));
    }

    /// <summary>Legt auf einem freien Platz eine Quelle an: am genannten Ort oder dort, wo am meisten Raum ist.</summary>
    public void AddSource(int index, VectorPoint? place = null)
    {
        VectorPoint chosen = place ?? emptiestPlace();
        ChangeWhole("source.add" + index.ToString(CultureInfo.InvariantCulture), sound =>
        {
            string table = s_newTables[index];
            sound.Sources[index] = new VectorSourceSettings
            {
                Kind = table.StartsWith("fm.", StringComparison.Ordinal) ? VectorSourceKind.Fm : VectorSourceKind.Wave,
                TableIdentifier = table,
                Position = 0.4,
                X = Math.Round(chosen.X, 3),
                Y = Math.Round(chosen.Y, 3),
            };
        });
        SelectedSource = index;
    }

    /// <summary>Name einer Quelle: Wavetable, „Rauschen“ oder der Dateiname.</summary>
    internal string SourceName(int index)
    {
        VectorSourceSettings source = _sound.Sources[index];
        return source.Kind switch
        {
            VectorSourceKind.Noise => EnumName(source.Kind),
            VectorSourceKind.Recording => Path.GetFileNameWithoutExtension(source.FilePath) is { Length: > 0 } file ? file : EnumName(source.Kind),
            _ => source.CustomTable is { } custom
                ? (string.IsNullOrWhiteSpace(custom.Name) ? Text("Wave_CustomTable") : custom.Name)
                : WavetableFactoryTables.Find(source.TableIdentifier)?.Name.ForCulture(Culture) ?? source.TableIdentifier,
        };
    }

    internal static string ColorTextOf(int index) => "#" + VectorPreview.SourceColors[index].ToString("X6", CultureInfo.InvariantCulture);

    /// <summary>Lädt eine Aufnahme in die gewählte Quelle und erkennt ihren Grundton (Weg des Datei-Dialogs und des Ablegens).</summary>
    internal bool UseRecording(string path)
    {
        if (PadSamples.LoadFile(path) is not { } sample)
        {
            _services?.ReportStatus(string.Format(Culture, Text("Vector_RecordingFailed"), Path.GetFileName(path)));
            return false;
        }

        // Den Grundton in der Mitte suchen: Der Anschlag am Anfang hat oft keine klare Tonhöhe.
        int length = Math.Min(sample.Left.Length, sample.SampleRate / 4);
        int start = Math.Max(0, (sample.Left.Length / 3) - (length / 2));
        PitchReading? reading = PitchDetector.Detect(sample.Left.AsSpan(start, Math.Min(length, sample.Left.Length - start)), sample.SampleRate);
        changeSource("recording", source =>
        {
            source.Kind = VectorSourceKind.Recording;
            source.FilePath = path;
            source.Position = 0.0;
            source.IsTonal = reading is { Clarity: > 0.6 };
            source.RootNote = reading is { } found ? Math.Clamp(found.NoteNumber, 0, 127) : 60;
        });
        return true;
    }

    private VectorOptionViewModel[] options<TEnum>(string mergeKey, Func<VectorParameters, TEnum> read, Action<VectorParameters, TEnum> write)
        where TEnum : struct, Enum
        => [.. Enum.GetValues<TEnum>().Select(value => new VectorOptionViewModel(EnumName(value), "Vector" + mergeKey,
            () => EqualityComparer<TEnum>.Default.Equals(read(_sound), value), () => chooseOption(mergeKey, value, write)))];

    private void chooseOption<TEnum>(string mergeKey, TEnum value, Action<VectorParameters, TEnum> write)
        where TEnum : struct, Enum
    {
        ChangeWhole(mergeKey, sound => write(sound, value));
        if (value is VectorPathShape.Custom && _sound.Path.Points.Length < 2)
        {
            // Noch nichts gezeichnet: Der nächste Strich auf der Karte wird der Weg.
            IsDrawing = true;
        }
    }

    private void selectBlend(bool isSelected, VectorBlend blend)
    {
        if (isSelected && _sound.Blend != blend)
        {
            ChangeWhole("blend", sound => sound.Blend = blend);
        }
    }

    private VectorPoint placeOnMap(VectorPoint point)
        => new(Math.Clamp(_sound.CenterX + ((point.X - 0.5) * _sound.Depth), 0.0, 1.0), Math.Clamp(_sound.CenterY + ((point.Y - 0.5) * _sound.Depth), 0.0, 1.0));

    // Abstand auf der Karte in Anteilen ihrer Höhe.
    private static double distance(VectorPoint point, double x, double y) => Math.Sqrt(Math.Pow((point.X - x) * VectorMap.Aspect, 2.0) + Math.Pow(point.Y - y, 2.0));

    private static int nearest(VectorPoint[] places, double x, double y, double reach)
    {
        (int found, double closest) = (-1, reach);
        for (int index = 0; index < places.Length; index++)
        {
            double away = distance(places[index], x, y);
            (found, closest) = away < closest ? (index, away) : (found, closest);
        }

        return found;
    }

    // Höchstens 16 Punkte, gleichmäßig aus dem Strich gewählt; Anfang und Ende bleiben.
    private static VectorPoint[] thin(List<VectorPoint> draft)
    {
        int count = Math.Min(DrawnPoints, draft.Count);
        return [.. Enumerable.Range(0, count).Select(index => draft[(int)Math.Round((double)index * (draft.Count - 1) / (count - 1))])
            .Select(point => new VectorPoint(Math.Round(point.X, 3), Math.Round(point.Y, 3)))];
    }

    private VectorPoint emptiestPlace()
    {
        (VectorPoint best, double widest) = (new VectorPoint(0.5, 0.5), -1.0);
        for (int column = 1; column < 20; column++)
        {
            for (int row = 1; row < 5; row++)
            {
                VectorPoint candidate = new(column / 20.0, row / 5.0);
                double room = _sound.Sources.Where(source => source.IsEnabled).Min(source => distance(candidate, source.X, source.Y));
                (best, widest) = room > widest ? (candidate, room) : (best, widest);
            }
        }

        return best;
    }

    private void startNewSound()
    {
        VectorParameters fresh = VectorPresets.CreateNew();
        fresh.Name = Text("Vector_NewSound");
        string previousData = Definition.InstrumentData;
        string newData = VectorSerializer.Encode(fresh);
        _selectedSource = 0;
        bindSourceKnobs();
        StoreData(newData);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "vector.new", previousData, newData, StoreData, "Edit_VectorSound"));
    }

    private void removeSource()
    {
        int removed = _selectedSource;
        ChangeWhole("source.remove", sound => sound.Sources[removed].IsEnabled = false);
        SelectedSource = Array.FindIndex(_sound.Sources, source => source.IsEnabled);
    }

    private void changeSource(string mergeKey, Action<VectorSourceSettings> apply)
        => ChangeWhole("source." + mergeKey, sound =>
        {
            sound.Sources[_selectedSource].IsEnabled = true;
            apply(sound.Sources[_selectedSource]);
        });

    private void chooseTable(WavetableInfo info) => changeSource("table", source =>
    {
        source.Kind = info.Family == WavetableFamilies.Fm ? VectorSourceKind.Fm : VectorSourceKind.Wave;
        source.TableIdentifier = info.Identifier;
        source.CustomTable = null;
    });

    private void loadRecording()
    {
        if (_services?.Files.ShowOpenAudioFileDialog(Text("Vector_LoadRecording")) is string path)
        {
            UseRecording(path);
        }
    }

    private void loadTable(bool isRecording)
    {
        if (_services?.Files.ShowOpenSoundFileDialog(SoundFileKind.Wavetable) is not string path)
        {
            return;
        }

        try
        {
            WaveCustomTable table;
            if (isRecording)
            {
                SampleData sample = WaveFileReader.Read(path);
                table = WavetableLibrary.FromAudio(sample.Name, sample.Samples, sample.SampleRate);
            }
            else
            {
                table = WavetableLibrary.ImportWave(path);
            }

            changeSource("customTable", source =>
            {
                source.Kind = VectorSourceKind.Wave;
                source.CustomTable = table;
            });
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            _services?.ReportStatus(string.Format(Culture, Text("Wave_ImportFailed"), Path.GetFileName(path)));
        }
    }

    // Position und Pegel haben je Quelle ein eigenes Ziel der Modulation.
    private void bindSourceKnobs()
    {
        _positionKnob.ModulatedAs((int)VectorModDestination.Wave1 + _selectedSource);
        _levelKnob.ModulatedAs((int)VectorModDestination.Level1 + _selectedSource);
    }

    private void refreshSources()
    {
        if (!_sound.Sources[_selectedSource].IsEnabled)
        {
            _selectedSource = Math.Max(0, Array.FindIndex(_sound.Sources, source => source.IsEnabled));
            bindSourceKnobs();
        }

        foreach (VectorSourceChipViewModel chip in SourceChips ?? [])
        {
            chip.Refresh();
        }

        foreach (VectorMixShareViewModel share in MixShares ?? [])
        {
            share.Refresh();
        }

        foreach (VectorOptionViewModel option in (IEnumerable<VectorOptionViewModel>)[.. PathShapes ?? [], .. PathScopes ?? [], .. OrbitShapes ?? [], .. SequenceModes ?? []])
        {
            option.Refresh();
        }

        SequenceEditor?.Refresh();
        _stageView = null;
        OnPropertyChanged(nameof(SelectedSource));
        OnPropertyChanged(nameof(SourceMenu));
        OnPropertyChanged(nameof(SourceKindText));
        OnPropertyChanged(nameof(StageView));
        RemoveSourceCommand?.NotifyCanExecuteChanged();
    }

    private void refreshMix(VectorSynthesizer? synthesizer)
    {
        if (synthesizer is not null)
        {
            synthesizer.CopyStage([], _stageWeights, []);
        }

        for (int index = 0; index < MixShares.Count; index++)
        {
            MixShares[index].Update(synthesizer is null ? 0.0 : _stageWeights[index]);
        }
    }

    private string describeSource() => _sound.Sources[_selectedSource].Kind == VectorSourceKind.Noise ? Text("Vector_DescNoise") : string.Empty;

    private string describeSequence() => Text(_sound.Sources[_selectedSource].IsSpectral ? "Vector_DescSequence" : "Vector_DescSequenceUnused");

    // Variation: verschiebt Orte, Wellen, Schärfe, Weg und Umlauf ein Stück; Quellen, Stimmen und Pegel bleiben, damit der
    // Klang seinen Charakter behält.
    private void vary()
    {
        Random random = Random.Shared;
        double near(double value, double range, double minimum = 0.0, double maximum = 1.0)
            => Math.Round(Math.Clamp(value + (((random.NextDouble() * 2.0) - 1.0) * range), minimum, maximum), 3);
        ChangeWhole("variation" + Environment.TickCount64.ToString(CultureInfo.InvariantCulture), sound =>
        {
            foreach (VectorSourceSettings source in sound.Sources)
            {
                source.X = near(source.X, 0.1, 0.04, 0.96);
                source.Y = near(source.Y, 0.18, 0.08, 0.92);
                source.Position = near(source.Position, 0.2);
                source.Reach = near(source.Reach, 0.15);
            }

            sound.Sharpness = near(sound.Sharpness, 0.12);
            sound.Path.DurationSeconds = Math.Clamp(sound.Path.DurationSeconds * Math.Pow(2.0, random.NextDouble() - 0.5), 0.1, 60.0);
            sound.Path.Spread = near(sound.Path.Spread, 0.15);
            sound.Orbit.Size = near(sound.Orbit.Size, 0.12);
            sound.Orbit.RateHz = Math.Clamp(sound.Orbit.RateHz * Math.Pow(2.0, random.NextDouble() - 0.5), 0.02, 20.0);
        });
    }
}
