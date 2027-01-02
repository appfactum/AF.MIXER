using AF.Mixer.Dsp.Instruments.Keys;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Saw;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.Model.Interchange;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>MIDI-Dateien: Import als neue Spuren (mit Tempo, Taktart, Tonart), Export von Projekt und Clip.</summary>
public sealed partial class MainViewModel
{
    private IRelayCommand? _importMidiCommand;
    private IRelayCommand? _exportMidiCommand;

    /// <summary>MIDI-Datei importieren (neue Spuren).</summary>
    public IRelayCommand ImportMidiCommand => _importMidiCommand ??= new RelayCommand(ImportMidiFromDialog);

    /// <summary>Projekt als MIDI-Datei exportieren.</summary>
    public IRelayCommand ExportMidiCommand => _exportMidiCommand ??= new RelayCommand(ExportProjectMidiFromDialog);

    /// <summary>True für .mid, .midi, .smf, .kar und .rmi.</summary>
    public static bool IsMidiFile(string filePath)
        => Path.GetExtension(filePath).ToUpperInvariant() is ".MID" or ".MIDI" or ".MIDI2" or ".SMF" or ".KAR" or ".RMI";

    /// <summary>
    /// Instrument für ein General-MIDI-Programm: Klavier → AF Keys, Orgel → AF Organ, Bass und Lead → AF Mono, Flächen →
    /// Supersaw, Streicher, Bläser, Gitarren und Glocken → passende FM-Klänge, Kanal 10 → Drum-Machine.
    /// </summary>
    public static (InstrumentKind Kind, string? PresetIdentifier) InstrumentForGeneralMidi(int program, bool isDrums)
    {
        if (isDrums)
        {
            return (InstrumentKind.DrumMachine, null);
        }

        return program switch
        {
            3 => (InstrumentKind.Keys, "keys.honky-tonk"),
            >= 0 and <= 2 => (InstrumentKind.Keys, null),
            4 or 5 => (InstrumentKind.Keys, AfKeysPresets.ClassicTine.Identifier),
            6 => (InstrumentKind.Keys, "keys.baroque-harpsichord"),
            7 => (InstrumentKind.Keys, "keys.funk-clav"),
            >= 8 and <= 15 => (InstrumentKind.FmSynth, "dx7rom.bells"),
            >= 16 and <= 23 => (InstrumentKind.Organ, null),
            >= 24 and <= 31 => (InstrumentKind.FmSynth, "dx7rom.guitar-1"),
            >= 32 and <= 39 => (InstrumentKind.MonoSynth, MonoSynthPresets.WarmBass.Identifier),
            >= 40 and <= 55 => (InstrumentKind.FmSynth, "dx7rom.strings-1"),
            >= 56 and <= 71 => (InstrumentKind.FmSynth, "dx7rom.brass-1"),
            >= 80 and <= 87 => (InstrumentKind.MonoSynth, MonoSynthPresets.ClassicLead.Identifier),
            >= 88 and <= 95 => (InstrumentKind.Supersaw, SawPresets.HugePadIdentifier),
            _ => (InstrumentKind.FmSynth, null),
        };
    }

    /// <summary>
    /// Importiert eine MIDI-Datei als neue Spuren ab Takt 1. Tempo, Taktart und Tonart werden übernommen, wenn das
    /// Projekt noch keine Clips hat oder der Nutzer zustimmt.
    /// </summary>
    /// <param name="filePath">Die MIDI-Datei.</param>
    /// <param name="keepSounds">
    /// True: die Klänge der Datei beibehalten – je Kanal eine AF-GMSynth-Spur mit Programm, Bank, Lautstärke, Panorama,
    /// Hall und Chorus aus der Datei. False: eigene AF-Instrumente zuordnen. Ohne Angabe wird gefragt.
    /// </param>
    /// <returns>Zahl der angelegten Spuren (0 bei Fehler, ohne Noten oder nach Abbruch).</returns>
    public int ImportMidiFile(string filePath, bool? keepSounds = null)
    {
        MidiImportResult result;
        try
        {
            result = MidiFileImport.Load(filePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            StatusText = _localizationService["Status_MidiImportFailed"] + " " + exception.Message;
            return 0;
        }

        if (result.NoteCount == 0)
        {
            StatusText = _localizationService["Status_MidiImportEmpty"];
            return 0;
        }

        if (keepSounds is null)
        {
            int? choice = _dialogService.ShowItemPicker(
                _localizationService["Midi_SoundsTitle"],
                [_localizationService["Midi_SoundsKeep"], _localizationService["Midi_SoundsMap"]],
                _settings.MidiImportKeepsSounds ? 0 : 1);
            if (choice is null)
            {
                return 0;
            }

            keepSounds = choice == 0;
            if (_settings.MidiImportKeepsSounds != keepSounds.Value)
            {
                _settings.MidiImportKeepsSounds = keepSounds.Value;
                SaveSettings();
            }
        }

        bool keepsSounds = keepSounds.Value;
        bool projectIsEmpty = _project.Tracks.All(track => track.Clips.Count == 0);
        bool adoptTempo = projectIsEmpty
                          || _dialogService.Confirm(_localizationService["Midi_AdoptTempoTitle"], string.Format(
                              _localizationService.CurrentCulture,
                              _localizationService["Midi_AdoptTempoQuestion"],
                              result.StartTempo.ToString("0.##", _localizationService.CurrentCulture),
                              Tempo.TempoTrackViewModel.FormatSignature(result.Numerator, result.Denominator)));
        string fileTitle = Path.GetFileNameWithoutExtension(filePath);
        int firstNewTrack = _project.Tracks.Count;
        ChangeStructure("Edit_ImportMidi", () => AddImportedMidiTracks(result, adoptTempo, fileTitle, keepsSounds), () => firstNewTrack);
        MarkProjectChanged();
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_MidiImported"], result.Tracks.Count, result.NoteCount);
        return result.Tracks.Count;
    }

    private void AddImportedMidiTracks(MidiImportResult result, bool adoptTempo, string fileTitle, bool keepSounds)
    {
        if (adoptTempo)
        {
            result.ApplyTempoAndMeter(_project);
        }

        MeterMap meter = MeterMap.FromProject(_project);
        foreach (ImportedMidiTrack importedTrack in result.Tracks)
        {
            if (keepSounds)
            {
                _project.Tracks.Add(CreateGeneralMidiTrack(importedTrack, result, meter, fileTitle));
                continue;
            }

            (InstrumentKind kind, string? preset) = InstrumentForGeneralMidi(importedTrack.Program, importedTrack.IsDrums);
            InstrumentKindInfo kindInfo = InstrumentCatalog.Info(kind);
            string name = importedTrack.Name.Length > 0
                ? importedTrack.Name
                : string.Format(_localizationService.CurrentCulture, _localizationService["Midi_ChannelTrackName"], importedTrack.Channel + 1);
            TrackDefinition track = new()
            {
                Name = name,
                InstrumentKind = kind,
                PresetIdentifier = preset ?? kindInfo.DefaultPresetIdentifier,
                ColorToken = kindInfo.DefaultColorToken,
                VolumeDecibels = -6.0,
            };
            track.Clips.Add(MidiImportResult.CreateClip(importedTrack, 0.0, meter, result.Name.Length > 0 ? result.Name : fileTitle));
            _project.Tracks.Add(track);
        }
    }

    // Eine AF-GMSynth-Spur für einen Kanal der Datei: Klang (Programm und Bank), Lautstärke, Panorama, Hall, Chorus und
    // Bend-Bereich wie in der Datei; Programmwechsel im Stück werden zur Automation „Klang“.
    private TrackDefinition CreateGeneralMidiTrack(ImportedMidiTrack importedTrack, MidiImportResult result, MeterMap meter, string fileTitle)
    {
        // Lesart der Bankwahl: die des Projekts; bei „dem Absender folgen“ die, die die Datei ansagt (sonst GS).
        Dsp.Instruments.General.GmBankSelectMode projectMode = GmBankLocator.BankSelectOf(_project.GeneralMidi);
        Dsp.Instruments.General.GmBankSelectMode readMode = projectMode != Dsp.Instruments.General.GmBankSelectMode.FollowSender ? projectMode
            : result.Standard switch
            {
                "XG" => Dsp.Instruments.General.GmBankSelectMode.Xg,
                "GM2" => Dsp.Instruments.General.GmBankSelectMode.Gm2,
                _ => Dsp.Instruments.General.GmBankSelectMode.Gs,
            };
        (int bank, bool isDrums) = Dsp.Instruments.General.GmBankSelect.Resolve(readMode, importedTrack.BankMsb, importedTrack.BankLsb, importedTrack.IsDrums);
        bool storesRawBank = projectMode != Dsp.Instruments.General.GmBankSelectMode.FollowSender && !isDrums;
        Dsp.Instruments.General.GmSynthParameters settings = new()
        {
            BankLsb = storesRawBank ? importedTrack.BankLsb : 0,
            Reverb = importedTrack.Reverb is int reverb ? reverb / 127.0 : 40.0 / 127.0,
            Chorus = importedTrack.Chorus is int chorus ? chorus / 127.0 : 0.0,
            BendRangeSemitones = importedTrack.BendRangeSemitones ?? 2,
        };
        string identifier = Dsp.Instruments.General.GmSynthSerializer.Identifier(storesRawBank ? importedTrack.BankMsb : bank, importedTrack.Program, isDrums);
        TrackDefinition track = new()
        {
            Name = importedTrack.Name.Length > 0
                ? importedTrack.Name
                : InstrumentCatalog.GmSoundName(new Dsp.Instruments.General.GmSynthParameters { BankMsb = bank, Program = importedTrack.Program, IsDrums = isDrums }, _localizationService.CurrentCulture),
            InstrumentKind = InstrumentKind.GmSynth,
            PresetIdentifier = identifier,
            InstrumentData = Dsp.Instruments.General.GmSynthSerializer.Encode(settings),
            ColorToken = isDrums ? "track-red" : InstrumentCatalog.Info(InstrumentKind.GmSynth).DefaultColorToken,

            // Lautstärke nach General MIDI: Pegel ∝ (Wert/127)². Der übliche Wert 100 entspricht hier −6 dB.
            VolumeDecibels = Math.Clamp(-6.0 + (40.0 * Math.Log10(Math.Max(1, importedTrack.Volume ?? 100) / 100.0)), -48.0, 0.0),
            Pan = Math.Clamp(((importedTrack.Pan ?? 64) - 64) / 63.0, -1.0, 1.0),
        };
        if (importedTrack.ProgramChanges.Count > 0)
        {
            AutomationLaneDefinition lane = new() { TargetKey = RoutingKeys.InstrumentMacro("program") };
            lane.Points.Add(new AutomationPoint { Beat = 0.0, Value = importedTrack.Program + 1, Shape = AutomationCurveShape.Hold });
            lane.Points.AddRange(importedTrack.ProgramChanges.Select(change => new AutomationPoint { Beat = change.Beat, Value = change.Program + 1, Shape = AutomationCurveShape.Hold }));
            track.AutomationLanes.Add(lane);
        }

        track.Clips.Add(MidiImportResult.CreateClip(importedTrack, 0.0, meter, result.Name.Length > 0 ? result.Name : fileTitle));
        return track;
    }

    /// <summary>Schreibt das Projekt als MIDI-Datei (Format 1).</summary>
    public bool ExportProjectMidi(string filePath)
    {
        try
        {
            if (IsMidiClipFile(filePath))
            {
                MidiClipInterchange.FromProject(_project).Save(filePath);
            }
            else
            {
                MidiFileExport.FromProject(_project).Save(filePath);
            }

            StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_MidiExported"], Path.GetFileName(filePath));
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            StatusText = _localizationService["Status_MidiExportFailed"] + " " + exception.Message;
            return false;
        }
    }

    /// <summary>Schreibt einen Clip als MIDI-Datei (beginnt bei Takt 1).</summary>
    public bool ExportClipMidi(ClipViewModel clip, string filePath)
    {
        ArgumentNullException.ThrowIfNull(clip);
        try
        {
            if (IsMidiClipFile(filePath))
            {
                MidiClipInterchange.FromClip(_project, clip.Track.Runtime.Definition, clip.Definition).Save(filePath);
            }
            else
            {
                MidiFileExport.FromClip(_project, clip.Track.Runtime.Definition, clip.Definition).Save(filePath);
            }

            StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_MidiExported"], Path.GetFileName(filePath));
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            StatusText = _localizationService["Status_MidiExportFailed"] + " " + exception.Message;
            return false;
        }
    }

    // Die Endung entscheidet: .midi2 = Clip-Datei von MIDI 2.0 mit voller Auflösung.
    private static bool IsMidiClipFile(string filePath) => string.Equals(Path.GetExtension(filePath), AF.Mixer.Midi.MidiClipFile.Extension, StringComparison.OrdinalIgnoreCase);

    private void ImportMidiFromDialog()
    {
        if (_fileDialogService.ShowOpenMidiFileDialog() is string filePath)
        {
            ImportMidiFile(filePath);
        }
    }

    private void ExportProjectMidiFromDialog()
    {
        if (_fileDialogService.ShowSaveMidiFileDialog(_project.Name, Projects.ProjectFolders.ExportFolder(_project, _projectFilePath)) is string filePath)
        {
            ExportProjectMidi(filePath);
        }
    }

    private MenuEntryViewModel ClipMidiExportEntry(ClipViewModel clip) => MenuEntryViewModel.Action(
        _localizationService["ClipMenu_ExportMidi"],
        new RelayCommand(() =>
        {
            string suggestedName = string.IsNullOrWhiteSpace(clip.Definition.Name) ? clip.Track.Name : clip.Definition.Name;
            if (_fileDialogService.ShowSaveMidiFileDialog(suggestedName, Projects.ProjectFolders.ExportFolder(_project, _projectFilePath)) is string filePath)
            {
                ExportClipMidi(clip, filePath);
            }
        }),
        string.Empty,
        "Help_ClipMenuExportMidi");
}
