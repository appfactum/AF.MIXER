using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.Tests.Dsp;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Editor von AF Pads (Etappe D5): Stufen, Seiten, Regler, Ziehen und Ablegen, Zerlegen, Klangkarte, Busse.</summary>
public sealed class PadsEditorTests
{
    [Fact]
    public void Levels_ShowPagesBanksAndExpertControls()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = PadsTrack(main);
        main.Complexity.SetAll(ComplexityLevel.Beginner);
        InstrumentEditorViewModel window = OpenWindow(main, track);
        PadsEditorViewModel editor = window.PadsEditor!;
        Assert.True(window.ShowsPadsEditor);
        Assert.False(window.ShowsParameterList);
        Assert.False(window.ShowsGenericContent);
        Assert.True(editor.IsBeginner);
        Assert.False(editor.ShowsBanks);
        Assert.False(editor.ShowsAllPages);
        Assert.Equal(["Pads_Pitch", "Pads_Length", "Pads_Brightness", "Pads_Level"], editor.BeginnerKnobs.Select(knob => knob.Label));
        Assert.Equal(16, editor.BankPads.Count);
        Assert.Equal(12, editor.BankPads[0].PadIndex); // oben links, wie an Hardware
        Assert.Equal(0, editor.BankPads[12].PadIndex);
        Assert.Equal(36, editor.Kit.Pads[editor.BankPads[12].PadIndex].NoteNumber);

        // Einsteiger: nur Pads und Kits.
        editor.Page = PadsEditorPage.Slice;
        Assert.True(editor.IsPadsPage);
        editor.IsKitsPage = true;
        Assert.True(editor.IsKitsPage);

        main.Complexity.SetAll(ComplexityLevel.Standard);
        Assert.True(editor.ShowsBanks);
        Assert.True(editor.ShowsAllPages);
        editor.IsMixPage = true;
        Assert.True(editor.IsMixPage);
        Assert.Contains("Pads|Mix", window.LayoutScope, StringComparison.Ordinal);
        editor.SelectedBank = 2;
        Assert.Equal(32, editor.BankPads[12].PadIndex);
        Assert.Equal(32, editor.BankChannels[0].PadIndex);
        Assert.Equal(4, editor.Buses.Count);

        MonoSectionViewModel pitch = editor.ModuleSections.First(section => section.LayoutKey == "Pads_SectionPitch");
        Assert.DoesNotContain(pitch.VisibleControls, control => control.Label == "Pads_Fine");
        main.Complexity.SetAll(ComplexityLevel.Expert);
        Assert.Contains(pitch.VisibleControls, control => control.Label == "Pads_Fine");

        // Zurück auf Einsteiger: Bank A und Seite Pads.
        main.Complexity.SetAll(ComplexityLevel.Beginner);
        Assert.Equal(0, editor.SelectedBank);
        Assert.True(editor.IsPadsPage);
    }

    [Fact]
    public void BeginnerKnobs_ChangeTheSelectedPad_AndUndoRestoresIt()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = PadsTrack(main);
        PadsEditorViewModel editor = OpenWindow(main, track).PadsEditor!;
        editor.SelectedPadIndex = 2; // Snare
        Assert.True(editor.Pads[2].IsSelected);
        double before = editor.SelectedPad.TuneSemitones;

        MonoKnobViewModel pitch = editor.BeginnerKnobs[0];
        pitch.Position = 0.9;
        double changed = editor.SelectedPad.TuneSemitones;
        Assert.True(changed > before + 10);
        Assert.Equal(changed, PadsSerializer.TryDecode(track.Runtime.Definition.InstrumentData)!.Pads[2].TuneSemitones, 6);
        Assert.Equal(changed, ((PadsParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition)).Pads[2].TuneSemitones, 6);
        Assert.True(editor.IsEdited);

        // Helligkeit zurückgedreht schaltet den Tiefpass ein, ganz rechts wieder aus.
        MonoKnobViewModel brightness = editor.BeginnerKnobs[2];
        brightness.Position = 0.3;
        Assert.Equal(PadFilterType.LowPass, editor.SelectedPad.FilterType);
        brightness.Position = 1.0;
        Assert.Equal(PadFilterType.Off, editor.SelectedPad.FilterType);

        main.UndoCommand.Execute(null);
        main.UndoCommand.Execute(null);
        main.UndoCommand.Execute(null);
        Assert.Equal(before, editor.SelectedPad.TuneSemitones, 6);

        pitch.Position = 0.1;
        editor.RevertToPresetCommand.Execute(null);
        Assert.False(editor.IsEdited);
    }

    [Fact]
    public void PadMenu_SetsChokeBusMuteAndSolo()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = PadsTrack(main);
        PadsEditorViewModel editor = OpenWindow(main, track).PadsEditor!;
        PadCellViewModel pad = editor.Pads[5];
        pad.SetChokeGroupCommand.Execute(3);
        Assert.Equal(3, editor.Kit.Pads[5].ChokeGroup);
        Assert.Equal("C3", pad.ChokeText);
        pad.RouteToBusCommand.Execute(2);
        Assert.Equal(2, editor.Kit.Pads[5].OutputBus);
        pad.ToggleMuteCommand.Execute(null);
        Assert.True(pad.IsMuted);
        Assert.True(editor.Channels[5].IsMuted);
        pad.ToggleSoloCommand.Execute(null);
        Assert.True(editor.Kit.Pads[5].IsSoloed);

        PadsParameters stored = PadsSerializer.TryDecode(track.Runtime.Definition.InstrumentData)!;
        Assert.Equal(3, stored.Pads[5].ChokeGroup);
        Assert.Equal(2, stored.Pads[5].OutputBus);
        Assert.True(stored.Pads[5].IsMuted);
    }

    [Fact]
    public void ChokeGroupSetInTheEditor_PadsStillSound()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = PadsTrack(main);
        PadsEditorViewModel editor = OpenWindow(main, track).PadsEditor!;
        int kick = Array.FindIndex(editor.Kit.Pads, pad => pad.NoteNumber == 36);
        int snare = Array.FindIndex(editor.Kit.Pads, pad => pad.NoteNumber == 38);
        editor.Pads[kick].SetChokeGroupCommand.Execute(2);
        editor.Pads[snare].SetChokeGroupCommand.Execute(2);
        AF.Mixer.Engine.Playback.PlaybackEngine engine = main.PlaybackEngineForPreview!;
        float Peak(int note)
        {
            engine.SendLiveNote(track.Runtime, isNoteOn: true, note, 0.9);
            float[] block = new float[512];
            float peak = 0f;
            for (int index = 0; index < 40; index++)
            {
                engine.RenderInterleaved(block);
                peak = Math.Max(peak, block.Max(Math.Abs));
            }

            engine.SendLiveNote(track.Runtime, isNoteOn: false, note, 0.0);
            return peak;
        }

        Assert.True(Peak(36) > 0.01f, "kick silent");
        Assert.True(Peak(38) > 0.01f, "snare silent after choke");
        Assert.True(Peak(36) > 0.01f, "kick silent after choke");
    }

    [Fact]
    public void DroppedFilesAndFolders_LandOnPads_AndPadsCanBeSwappedAndCopied()
    {
        string folder = TemporaryFolder();
        try
        {
            string first = Path.Combine(folder, "Shaker.wav");
            string second = Path.Combine(folder, "Rim.wav");
            AfPadsCoreTests.WriteWave(first, Burst(0.5f), stereo: false);
            AfPadsCoreTests.WriteWave(second, Burst(0.7f), stereo: true);
            string kitFolder = Path.Combine(folder, "My Kit");
            Directory.CreateDirectory(kitFolder);
            AfPadsCoreTests.WriteWave(Path.Combine(kitFolder, "Kick_v1.wav"), Burst(0.4f), stereo: false);
            AfPadsCoreTests.WriteWave(Path.Combine(kitFolder, "Kick_v2.wav"), Burst(0.8f), stereo: false);
            AfPadsCoreTests.WriteWave(Path.Combine(kitFolder, "Snare.wav"), Burst(0.6f), stereo: false);

            using MainViewModel main = CreateMainViewModel();
            TrackViewModel track = PadsTrack(main);
            PadsEditorViewModel editor = OpenWindow(main, track).PadsEditor!;
            editor.DropFiles([first, second, Path.Combine(folder, "notes.txt")], 20);
            Assert.Equal(20, editor.SelectedPadIndex);
            Assert.Equal(first, editor.Kit.Pads[20].Layers[0].FilePath);
            Assert.Equal(second, editor.Kit.Pads[21].Layers[0].FilePath);
            Assert.Equal("Shaker", editor.Pads[20].Name);
            Assert.Equal(1, editor.SelectedBank);

            editor.SwapPads(20, 21);
            Assert.Equal(second, editor.Kit.Pads[20].Layers[0].FilePath);
            Assert.Equal(first, editor.Kit.Pads[21].Layers[0].FilePath);
            Assert.Equal(56, editor.Kit.Pads[20].NoteNumber);
            editor.CopyPad(21, 22);
            Assert.Equal(first, editor.Kit.Pads[22].Layers[0].FilePath);
            Assert.Equal(first, editor.Kit.Pads[21].Layers[0].FilePath);

            // Ordner: Kick mit zwei Anschlag-Ebenen, Snare auf ihrem Pad (ab Pad 32).
            editor.DropFiles([kitFolder], 32);
            PadSettings kick = editor.Kit.Pads.First(pad => pad.Name.StartsWith("Kick", StringComparison.Ordinal) && pad.Layers.Any(layer => layer.FilePath.StartsWith(kitFolder, StringComparison.Ordinal)));
            Assert.Equal(2, kick.Layers.Count);
            Assert.Equal(PadLayerMode.Velocity, kick.LayerMode);
            Assert.Contains(editor.Kit.Pads, pad => pad.Layers.Any(layer => layer.FilePath.EndsWith("Snare.wav", StringComparison.Ordinal)));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Slicing_PutsPiecesOnPads_AndAddsThePatternClip()
    {
        string folder = TemporaryFolder();
        try
        {
            (float[] left, _, int[] onsets) = AfPadsSliceTests.RenderLoop(PadsKits.DefaultIdentifier, 100.0, AfPadsSliceTests.TwoBarGroove());
            string loop = Path.Combine(folder, "Groove 100.wav");
            AfPadsCoreTests.WriteWave(loop, left, stereo: false);

            using MainViewModel main = CreateMainViewModel();
            main.Complexity.SetAll(ComplexityLevel.Expert);
            TrackViewModel track = PadsTrack(main);
            PadsEditorViewModel editor = OpenWindow(main, track).PadsEditor!;
            editor.NewKitCommand.Execute(null);
            Assert.DoesNotContain(editor.Kit.Pads, pad => pad.HasSound);
            editor.SelectedBank = 1;
            editor.IsSlicePage = true;
            Assert.False(editor.HasSliceSource);
            Assert.False(editor.ApplySlicesCommand.CanExecute(null));
            Assert.True(editor.LoadSliceSource(loop));
            Assert.Equal("Groove 100", editor.SliceSourceName);
            Assert.InRange(editor.SourceTempo, 99.0, 101.0);
            Assert.InRange(editor.SlicePieces.Count, onsets.Length - 2, onsets.Length + 2);
            Assert.Equal(editor.SlicePieces.Count, editor.SliceMarkers.Count);

            // Raster: 2 Takte in Achteln = 16 Stücke.
            editor.SliceModeIndex = (int)PadsSliceMode.Grid;
            editor.GridDivisionIndex = PadsEditorViewModel.GridDivisions.ToList().IndexOf(8);
            Assert.Equal(16, editor.SlicePieces.Count);
            editor.SliceModeIndex = (int)PadsSliceMode.Transients;

            int clipsBefore = track.Runtime.Definition.Clips.Count;
            int pieces = editor.SlicePieces.Count;
            editor.ApplySlicesCommand.Execute(null);
            Assert.Equal(clipsBefore + 1, track.Runtime.Definition.Clips.Count);
            Assert.Equal(16, editor.SelectedPadIndex);
            for (int pad = 16; pad < 16 + Math.Min(pieces, 16); pad++)
            {
                Assert.True(editor.Kit.Pads[pad].HasSound, $"pad {pad}");
                Assert.Equal(loop, editor.Kit.Pads[pad].Layers[0].FilePath);
            }

            MidiClipDefinition clip = track.Runtime.Definition.Clips[^1];
            Assert.True(clip.Notes.Count >= Math.Min(pieces, 16));

            // Manuell: Klick setzt und entfernt eine Grenze.
            editor.SliceModeIndex = (int)PadsSliceMode.Manual;
            int manual = editor.SliceMarkers.Count;
            editor.ToggleManualMarker(0.37);
            Assert.Equal(manual + 1, editor.SliceMarkers.Count);
            editor.ToggleManualMarker(editor.SliceMarkers.First(marker => Math.Abs(marker - 0.37) < 0.01));
            Assert.Equal(manual, editor.SliceMarkers.Count);

            // Ausschnitte vorschlagen.
            editor.SuggestRegionsCommand.Execute(null);
            Assert.NotEmpty(editor.SuggestedRegions);
            Assert.True(editor.ApplySuggestionsCommand.CanExecute(null));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task SoundMap_ShowsFactorySounds_FiltersAndAssigns()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        TrackViewModel track = PadsTrack(main);
        PadsEditorViewModel editor = OpenWindow(main, track).PadsEditor!;
        editor.IsSoundMapPage = true;
        await editor.WhenMapReady();
        Assert.False(editor.IsMapLoading);
        Assert.True(editor.MapPoints.Count >= 40, $"{editor.MapPoints.Count} points");
        Assert.All(editor.MapPoints, point => Assert.InRange(point.X, 0.0, 1.0));
        Assert.Contains(editor.MapPoints, point => point.Category == PadsSoundCategory.Kick);
        Assert.Contains(editor.MapPoints, point => point.Category == PadsSoundCategory.HiHat);

        PadsCategoryFilterViewModel kicks = editor.CategoryFilters.First(filter => filter.Category == PadsSoundCategory.Kick);
        kicks.IsShown = false;
        Assert.All(editor.MapPoints.Where(point => point.Category == PadsSoundCategory.Kick), point => Assert.False(point.IsVisible));
        kicks.IsShown = true;
        Assert.All(editor.MapPoints, point => Assert.True(point.IsVisible));

        PadsMapPointViewModel hat = editor.MapPoints.First(point => point.Category == PadsSoundCategory.HiHat);
        editor.DropMapPoint(hat, 40);
        Assert.Equal(40, editor.SelectedPadIndex);
        Assert.Equal(hat.Name, editor.Pads[40].Name);
        Assert.Equal(hat.Entry.Layer.SoundKey, editor.Kit.Pads[40].Layers[0].SoundKey);

        // „Ähnlicher Klang“ tauscht gegen einen anderen, nahen Klang.
        string before = editor.Kit.Pads[40].Layers[0].SoundKey;
        editor.SimilarSoundCommand.Execute(null);
        Assert.NotEqual(before, editor.Kit.Pads[40].Layers[0].SoundKey);
    }

    [Fact]
    public void MixPage_EffectSlotsAndSeparateBusChannels()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        TrackViewModel track = PadsTrack(main);
        PadsEditorViewModel editor = OpenWindow(main, track).PadsEditor!;
        editor.IsMixPage = true;

        PadsEffectSlotViewModel slot = editor.BankChannels[0].Effects[0];
        Assert.False(slot.HasEffect);
        int compressor = PadsMixing.PadEffectKinds.ToList().IndexOf("compressor") + 1;
        Assert.True(compressor > 0);
        Assert.Equal(PadsMixing.PadEffectKinds.Count + 1, slot.KindNames.Count);
        slot.SelectedKindIndex = compressor;
        Assert.True(slot.HasEffect);
        Assert.NotEmpty(slot.Knobs);
        Assert.Equal(PadsMixing.PadEffectKinds[compressor - 1], editor.Kit.Pads[0].Effects[0].Kind);
        slot.IsBypassed = true;
        Assert.True(editor.Kit.Pads[0].Effects[0].IsBypassed);
        slot.SelectedKindIndex = 0;
        Assert.Empty(editor.Kit.Pads[0].Effects);

        // Bus 2 als eigener Mixer-Kanal direkt hinter der Pads-Spur; das Fenster öffnet sich auf derselben Seite neu.
        editor.SelectedBank = 3;
        int trackIndex = main.Tracks.IndexOf(track);
        editor.Buses[1].IsSeparateOutput = true;
        TrackViewModel rebuilt = main.Tracks[trackIndex];
        PadsEditorViewModel reopened = main.InstrumentEditors.Single(window => ReferenceEquals(window.Track, rebuilt)).PadsEditor!;
        Assert.True(reopened.IsMixPage);
        Assert.Equal(3, reopened.SelectedBank);
        Assert.True(reopened.Buses[1].IsSeparateOutput);
        TrackDefinition? channel = PadsBusChannels.FindChannel(main.Project, rebuilt.Runtime.Definition, 1);
        Assert.NotNull(channel);
        Assert.Equal(trackIndex + 1, main.Project.Tracks.IndexOf(channel!));
        Assert.Equal(InstrumentKind.Audio, main.Tracks[trackIndex + 1].InstrumentKind);

        reopened.Buses[1].IsSeparateOutput = false;
        rebuilt = main.Tracks[trackIndex];
        reopened = main.InstrumentEditors.Single(window => ReferenceEquals(window.Track, rebuilt)).PadsEditor!;
        Assert.False(reopened.Buses[1].IsSeparateOutput);
        Assert.Null(PadsBusChannels.FindChannel(main.Project, rebuilt.Runtime.Definition, 1));
    }

    [Fact]
    public void FactoryContent_LoopsFeedTheSlicer_AndTheDemoPatternBecomesAClip()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        TrackViewModel track = PadsTrack(main);
        track.ApplySoundAsync(new TrackSoundState(InstrumentKind.Pads, "pads.hiphop-boom-bap", string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
        PadsEditorViewModel editor = OpenWindow(main, track).PadsEditor!;
        editor.SelectedPadIndex = 0;
        Assert.True(editor.LayerName(0).StartsWith("Boom Kick", StringComparison.Ordinal), editor.LayerName(0));
        Assert.Equal(64, editor.Kit.Pads.Count(pad => pad.HasSound));

        // Werks-Loop: Tempo bekannt, Stücke an den Schlägen.
        Assert.Equal(24, PadsEditorViewModel.FactoryLoopNames.Count);
        editor.IsSlicePage = true;
        int drumAndBass = PadsContent.Loops.ToList().FindIndex(loop => loop.BeatsPerMinute == 174.0);
        editor.FactoryLoopIndex = drumAndBass;
        Assert.True(editor.HasSliceSource);
        Assert.Equal(174.0, editor.SourceTempo);
        Assert.Equal(PadsContent.Loops[drumAndBass].Onsets(48_000).Count, editor.SlicePieces.Count);

        editor.NewKitCommand.Execute(null);
        editor.ApplySlicesCommand.Execute(null);
        PadSettings first = editor.Kit.Pads[0];
        Assert.Equal(PadLayerSource.Factory, first.Layers[0].Source);
        Assert.Equal(PadsContent.Loops[drumAndBass].Key, first.Layers[0].FactoryKey);
        Assert.True(editor.Kit.Pads[1].Layers[0].StartFraction > 0.0);

        // Beispiel-Muster: zwei Takte hinter den Clips, rückgängig zu machen.
        int clips = track.Runtime.Definition.Clips.Count;
        double end = track.Runtime.Definition.Clips.Max(clip => clip.StartBeat + clip.LengthBeats);
        editor.InsertDemoPatternCommand.Execute(null);
        Assert.Equal(clips + 1, track.Runtime.Definition.Clips.Count);
        MidiClipDefinition demo = track.Runtime.Definition.Clips[^1];
        Assert.Equal(end, demo.StartBeat, 6);
        Assert.Equal(8.0, demo.LengthBeats, 6);
        Assert.Contains(demo.Notes, note => note.NoteNumber == 36);
        Assert.Contains(demo.Notes, note => note.NoteNumber is 38 or 39);
        main.UndoCommand.Execute(null);
        Assert.Equal(clips, track.Runtime.Definition.Clips.Count);
    }

    [Fact]
    public void Recording_RetroThresholdAndResample_LandOnPads()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        TrackViewModel track = PadsTrack(main);
        PadsEditorViewModel editor = OpenWindow(main, track).PadsEditor!;
        AF.Mixer.Engine.Audio.PadsCapture capture = main.PlaybackEngineForPreview!.EnablePadsCapture();
        int rate = (int)capture.SampleRate;
        List<string> files = [];
        try
        {
            // Rückblick: was eben auf der Summe klang, landet aufs gewählte (leere) Pad.
            float[] silence = new float[rate / 2];
            float[] burst = [.. Enumerable.Range(0, rate / 4).Select(index => 0.3f * MathF.Sin(index * 0.05f) * MathF.Exp(-index / (rate / 20f)))];
            capture.Master.Write(silence, silence);
            capture.Master.Write(burst, burst);
            capture.Master.Write(silence, silence);
            int empty = Array.FindIndex(editor.Kit.Pads, pad => !pad.HasSound);
            editor.SelectedPadIndex = empty;
            editor.RecordingSourceIndex = 1;
            editor.RetroSecondsIndex = 0;
            editor.RetroCommand.Execute(null);
            PadSettings retro = editor.Kit.Pads[empty];
            Assert.True(retro.HasSound);
            files.Add(retro.Layers[0].FilePath);
            Assert.True(File.Exists(retro.Layers[0].FilePath));
            PadSample retroSample = PadSamples.Load(retro.Layers[0])!;
            Assert.InRange(retroSample.Length, rate / 8, rate / 4 + (rate / 50));
            Assert.InRange(retroSample.Left.Max(Math.Abs), 0.88f, 0.9f); // −1 dBFS

            // Mit Pegelschwelle: wartet, nimmt auf, endet nach Stille von selbst; das gewählte Pad ist belegt → nächstes freies.
            editor.RecordingThreshold = -30.0;
            editor.RecordCommand.Execute(null);
            Assert.True(editor.IsRecording);
            editor.RefreshLive();
            Assert.Equal("Pads_RecordArmed", editor.RecordingStatus);
            capture.Recorder.Write(silence, silence);
            capture.Recorder.Write(burst, burst);
            editor.RefreshLive();
            Assert.True(editor.RecordingStatus.StartsWith("Pads_RecordRunning", StringComparison.Ordinal), editor.RecordingStatus);
            for (int block = 0; block < 6; block++)
            {
                capture.Recorder.Write(silence, silence);
            }

            editor.RefreshLive();
            Assert.False(editor.IsRecording);
            int recorded = editor.SelectedPadIndex;
            Assert.NotEqual(empty, recorded);
            files.Add(editor.Kit.Pads[recorded].Layers[0].FilePath);
            Assert.InRange(PadSamples.Load(editor.Kit.Pads[recorded].Layers[0])!.Length, rate / 8, rate / 3);

            // Resampling: das Pad samt Einstellungen als neuer Klang aufs nächste freie Pad; rückgängig zu machen.
            editor.SelectedPadIndex = 0;
            editor.ResampleCommand.Execute(null);
            int resampled = editor.SelectedPadIndex;
            Assert.NotEqual(0, resampled);
            Assert.True(editor.Kit.Pads[resampled].Name.EndsWith("Pads_ResampleSuffix", StringComparison.Ordinal), editor.Kit.Pads[resampled].Name);
            files.Add(editor.Kit.Pads[resampled].Layers[0].FilePath);
            main.UndoCommand.Execute(null);
            Assert.False(editor.Kit.Pads[resampled].HasSound);
        }
        finally
        {
            foreach (string file in files.Where(File.Exists))
            {
                File.Delete(file);
            }
        }
    }

    private static float[] Burst(float level)
    {
        float[] samples = new float[4_800];
        for (int index = 0; index < samples.Length; index++)
        {
            samples[index] = level * MathF.Sin(index * 0.13f) * MathF.Exp(-index / 900f);
        }

        return samples;
    }

    private static string TemporaryFolder()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-pads-editor-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static TrackViewModel PadsTrack(MainViewModel main)
    {
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        track.ApplySoundAsync(new TrackSoundState(InstrumentKind.Pads, PadsKits.DefaultIdentifier, string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
        return track;
    }

    private static InstrumentEditorViewModel OpenWindow(MainViewModel main, TrackViewModel track)
    {
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track));
    }

    private static MainViewModel CreateMainViewModel()
    {
        MainViewModel main = new(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            new AudioRecoveryTests.FakeAudioOutputService(),
            new AudioRecoveryTests.FakeFileDialogService(),
            new AudioRecoveryTests.ImmediateDialogService(),
            new AudioRecoveryTests.FakeMidiInputService(),
            new InMemorySettingsStore());
        string empty = Path.Combine(Path.GetTempPath(), "afmixer-no-presets-" + Guid.NewGuid().ToString("N"));
        main.FmPresetLibrary.FolderPath = empty;
        main.MonoPresetLibrary.FolderPath = empty;
        main.WavePresetLibrary.FolderPath = empty;
        main.PolyPresetLibrary.FolderPath = empty;
        main.PadsPresetLibrary.FolderPath = empty;
        return main;
    }
}
