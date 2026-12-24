using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Model;
using AF.Mixer.Tests.Dsp;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>AF Pads, Seite Zerlegen und Laden: Loops in allen Formaten, SF2/SFZ als Samples der Bibliothek, Meldungen.</summary>
[Collection(PadSampleCacheGroup.Name)]
public sealed class PadsSliceSourcesTests
{
    [Fact]
    public void Slicer_LoadsAnSfzLibrary_OnePiecePerSample_AndPutsThemOnFreePads()
    {
        string folder = TemporaryFolder();
        List<string> written = [];
        try
        {
            string sfz = WriteSfzKit(folder);
            using MainViewModel main = CreateMainViewModel();
            main.Complexity.SetAll(ComplexityLevel.Expert);
            PadsEditorViewModel editor = OpenWindow(main, PadsTrack(main)).PadsEditor!;
            editor.NewKitCommand.Execute(null);
            editor.IsSlicePage = true;

            Assert.True(editor.LoadSliceSource(sfz));
            Assert.True(editor.IsLibrarySource);
            Assert.False(editor.ShowsSliceSettings);
            Assert.False(editor.HasSliceLibraryPresets);
            Assert.Equal(3, editor.SlicePieces.Count);
            Assert.Equal("Pads_SliceLibrarySummary", editor.SliceSummary);
            Assert.False(editor.SuggestRegionsCommand.CanExecute(null));
            Assert.True(editor.ApplySlicesCommand.CanExecute(null));
            editor.SliceModeIndex = (int)PadsSliceMode.Grid;
            Assert.Equal(3, editor.SlicePieces.Count);
            editor.ToggleManualMarker(0.5);
            Assert.Equal(3, editor.SliceMarkers.Count);

            editor.ApplySlicesCommand.Execute(null);
            List<PadSettings> filled = [.. editor.Kit.Pads.Where(pad => pad.HasSound)];
            Assert.Equal(3, filled.Count);
            Assert.Equal(["kick", "snare", "hat"], filled.Select(pad => pad.Name));
            written.AddRange(filled.Select(pad => pad.Layers[0].FilePath));
            Assert.All(filled, pad => Assert.True(File.Exists(pad.Layers[0].FilePath) && pad.Layers[0].Source == PadLayerSource.File));
            Assert.InRange(PadSamples.LoadFile(filled[1].Layers[0].FilePath)!.Length, 8_819, 8_821);

            // Ein Loop danach: wieder mit Art und Tempo.
            string loop = Path.Combine(folder, "Loop.wav");
            AfPadsCoreTests.WriteWave(loop, Tone(1.0, 110.0), stereo: true);
            Assert.True(editor.LoadSliceSource(loop));
            Assert.False(editor.IsLibrarySource);
            Assert.True(editor.ShowsSliceSettings);
            Assert.True(editor.SuggestRegionsCommand.CanExecute(null));
        }
        finally
        {
            Cleanup(folder, written);
        }
    }

    [Fact]
    public void Slicer_LoadsAnSf2_AndReportsUnreadableFiles()
    {
        string folder = TemporaryFolder();
        try
        {
            string sf2 = Path.Combine(folder, "Lead.sf2");
            File.WriteAllBytes(sf2, MinimalSoundFontBuilder.Build(rootKey: 64, lowKey: 40, highKey: 80));
            string broken = Path.Combine(folder, "Broken.wav");
            File.WriteAllText(broken, "kein WAV");
            using MainViewModel main = CreateMainViewModel();
            main.Complexity.SetAll(ComplexityLevel.Expert);
            PadsEditorViewModel editor = OpenWindow(main, PadsTrack(main)).PadsEditor!;
            editor.IsSlicePage = true;

            Assert.True(editor.LoadSliceSource(sf2));
            Assert.True(editor.IsLibrarySource);
            Assert.Single(editor.SlicePieces);
            Assert.Single(editor.SliceLibraryPresets);
            Assert.True(editor.HasSliceSource);
            Assert.True(editor.SliceWaveform.Count > 0);

            Assert.False(editor.LoadSliceSource(broken));
            Assert.Equal("Pads_SliceUnreadableFile", main.StatusText);
            Assert.True(editor.IsLibrarySource);

            Assert.False(editor.LoadSliceSource(Path.Combine(folder, "fehlt.sfz")));
            Assert.Equal("Pads_SliceUnreadableFile", main.StatusText);
        }
        finally
        {
            Cleanup(folder, []);
        }
    }

    [Fact]
    public void DroppingAnSf2OnAPad_PlacesItsSamples_AndUnsupportedFilesAreReported()
    {
        string folder = TemporaryFolder();
        List<string> written = [];
        try
        {
            string sf2 = Path.Combine(folder, "Lead.sf2");
            File.WriteAllBytes(sf2, MinimalSoundFontBuilder.Build(rootKey: 64, lowKey: 40, highKey: 80));
            string text = Path.Combine(folder, "Notiz.txt");
            File.WriteAllText(text, "Hallo");
            using MainViewModel main = CreateMainViewModel();
            PadsEditorViewModel editor = OpenWindow(main, PadsTrack(main)).PadsEditor!;
            editor.NewKitCommand.Execute(null);

            editor.DropFiles([sf2], 5);
            PadSettings pad = editor.Kit.Pads[5];
            Assert.True(pad.HasSound);
            written.Add(pad.Layers[0].FilePath);
            Assert.True(File.Exists(pad.Layers[0].FilePath));
            Assert.Equal(5, editor.SelectedPadIndex);
            Assert.Equal("Pads_SoundFontPlaced", main.StatusText);
            Assert.Equal(1, editor.Kit.Pads.Count(candidate => candidate.HasSound));

            editor.DropFiles([text], 6);
            Assert.False(editor.Kit.Pads[6].HasSound);
            Assert.Equal("Pads_FileUnsupported", main.StatusText);
        }
        finally
        {
            Cleanup(folder, written);
        }
    }

    [Fact]
    public void SlicesDroppedOnAPad_LandThere_ShowTheirPad_AndUndo()
    {
        string folder = TemporaryFolder();
        List<string> written = [];
        try
        {
            (float[] left, _, _) = AfPadsSliceTests.RenderLoop(PadsKits.DefaultIdentifier, 100.0, AfPadsSliceTests.TwoBarGroove());
            string loop = Path.Combine(folder, "Groove 100.wav");
            AfPadsCoreTests.WriteWave(loop, left, stereo: false);
            using MainViewModel main = CreateMainViewModel();
            main.Complexity.SetAll(ComplexityLevel.Expert);
            PadsEditorViewModel editor = OpenWindow(main, PadsTrack(main)).PadsEditor!;
            editor.IsSlicePage = true;
            Assert.True(editor.LoadSliceSource(loop));
            editor.SliceModeIndex = (int)PadsSliceMode.Grid;
            editor.GridDivisionIndex = PadsEditorViewModel.GridDivisions.ToList().IndexOf(8);
            Assert.Equal(16, editor.SlicePieces.Count);
            Assert.All(editor.SlicePieces, piece => Assert.False(piece.IsOnPad));

            // Stück 3 auf Pad A6 (ersetzt den Klang des Kits), Stück 1 auf B1.
            string before = editor.Kit.Pads[5].Name;
            editor.DropSlice(2, 5);
            Assert.Equal("Groove 100 03", editor.Kit.Pads[5].Name);
            Assert.Equal(loop, editor.Kit.Pads[5].Layers[0].FilePath);
            Assert.Equal(5, editor.SelectedPadIndex);
            Assert.InRange(editor.Kit.Pads[5].Layers[0].StartFraction, editor.SlicePieces[2].StartFraction - 0.001, editor.SlicePieces[2].StartFraction + 0.001);
            Assert.True(editor.SlicePieces[2].IsOnPad);
            Assert.Equal("→ A6", editor.SlicePieces[2].PadText);
            Assert.Equal("Pads_SliceDropped", main.StatusText);
            editor.DropSlice(0, 16);
            Assert.Equal("→ B1", editor.SlicePieces[0].PadText);
            Assert.Equal("A1", editor.PadLabel(0));
            Assert.Equal("D16", editor.PadLabel(63));

            // Tauschen nimmt die Anzeige mit, Rückgängig auch.
            editor.SwapPads(5, 6);
            Assert.Equal("→ A7", editor.SlicePieces[2].PadText);
            main.UndoCommand.Execute(null);
            Assert.Equal("→ A6", editor.SlicePieces[2].PadText);
            main.UndoCommand.Execute(null);
            Assert.False(editor.SlicePieces[0].IsOnPad);
            main.UndoCommand.Execute(null);
            Assert.Equal(before, editor.Kit.Pads[5].Name);
            Assert.False(editor.SlicePieces[2].IsOnPad);

            // Tastatur: aufs gewählte Pad.
            editor.SelectedPadIndex = 9;
            editor.SlicePieces[4].PlaceOnSelectedPadCommand.Execute(null);
            Assert.Equal("Groove 100 05", editor.Kit.Pads[9].Name);
            Assert.Equal("5, A10", editor.SlicePieces[4].AccessibleName);

            // Bibliothek: Sample aufs Pad, ein zweites Mal ohne neue Datei.
            Assert.True(editor.LoadSliceSource(WriteSfzKit(folder)));
            editor.DropSlice(1, 20);
            string saved = editor.Kit.Pads[20].Layers[0].FilePath;
            written.Add(saved);
            Assert.Equal("snare", editor.Kit.Pads[20].Name);
            Assert.Equal("→ B5", editor.SlicePieces[1].PadText);
            Assert.Equal("2, snare, B5", editor.SlicePieces[1].AccessibleName);
            editor.DropSlice(1, 21);
            Assert.Equal(saved, editor.Kit.Pads[21].Layers[0].FilePath);

            // Ungültiges bleibt ohne Wirkung.
            editor.DropSlice(99, 3);
            editor.DropSlice(0, 64);
        }
        finally
        {
            Cleanup(folder, written);
        }
    }

    [Fact]
    public void SynthKnobs_DeferTheEngineWhileDragging_ButFollowImmediately()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        PadsEditorViewModel editor = OpenWindow(main, PadsTrack(main)).PadsEditor!;
        editor.SelectedPadIndex = 0;
        MonoKnobViewModel decay = editor.SourceSections.Concat(editor.ModuleSections).SelectMany(section => section.AllControls).OfType<MonoKnobViewModel>().First(knob => knob.LabelKey == "Pads_SynthDecay");
        SynchronizationContext? before = SynchronizationContext.Current;
        CountingContext context = new();
        SynchronizationContext.SetSynchronizationContext(context);
        try
        {
            double start = decay.Position;
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            for (int step = 1; step <= 10; step++)
            {
                decay.Position = start + (step * 0.02);
                Assert.InRange(decay.Position, start + (step * 0.02) - 0.01, start + (step * 0.02) + 0.01);
            }

            // Zehn Schritte ohne Neurechnen des Klangs; das Instrument folgt nach kurzer Ruhe über den Oberflächen-Thread.
            Assert.True(watch.ElapsedMilliseconds < 250, $"{watch.ElapsedMilliseconds} ms");
            // Großzügig warten: Unter Last (paralleler Testlauf auf dem Build-Server) kommen die Task.Delay-Fortsetzungen spät.
            Assert.True(SpinWait.SpinUntil(() => context.Posted >= 10, 15_000), $"{context.Posted} von 10");
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(before);
        }
    }

    [Fact]
    public void GroupedModule_KeepsTheSameControlList_WhileAKnobIsDragged()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        PadsEditorViewModel editor = OpenWindow(main, PadsTrack(main)).PadsEditor!;
        editor.SelectedPadIndex = 0;
        SoundModuleViewModel layers = editor.SignalPath.Modules.First(module => module.Groups.Count > 0);
        ModuleGroupViewModel synth = layers.Groups.First(group => group.Controls.Any(control => control.LabelKey == "Pads_SynthDecay"));
        layers.SelectGroup(synth);
        IReadOnlyList<MonoControlViewModel> before = layers.DetailControls;
        IReadOnlyList<PadsMatrixSlotViewModel> slotsBefore = editor.VisibleSlots;
        MonoKnobViewModel decay = before.OfType<MonoKnobViewModel>().First(knob => knob.LabelKey == "Pads_SynthDecay");
        for (int step = 1; step <= 5; step++)
        {
            decay.Position = 0.3 + (step * 0.05);

            // Dieselbe Listen-Instanz: Die Oberfläche baut die Regler nicht neu auf, der gezogene Regler behält die Maus.
            Assert.Same(before, layers.DetailControls);
            Assert.Same(before, synth.Controls);
            Assert.Same(slotsBefore, editor.VisibleSlots);
            Assert.Same(editor.VisibleLayerChips, editor.VisibleLayerChips);
        }

        Assert.InRange(decay.Position, 0.54, 0.56);
    }

    private sealed class CountingContext : SynchronizationContext
    {
        private int _posted;

        public int Posted => Volatile.Read(ref _posted);

        public override void Post(SendOrPostCallback d, object? state)
        {
            Interlocked.Increment(ref _posted);
            d(state);
        }
    }

    [Fact]
    public void DraggingACut_MovesIt_SwitchesToManual_AndStopsBeforeTheNeighbours()
    {
        string folder = TemporaryFolder();
        try
        {
            string loop = Path.Combine(folder, "Tone.wav");
            AfPadsCoreTests.WriteWave(loop, AfPadsCoreTests.Sine(220.0, 0.8, 96_000), stereo: false);
            using MainViewModel main = CreateMainViewModel();
            main.Complexity.SetAll(ComplexityLevel.Expert);
            PadsEditorViewModel editor = OpenWindow(main, PadsTrack(main)).PadsEditor!;
            editor.IsSlicePage = true;
            Assert.True(editor.LoadSliceSource(loop));
            editor.SliceModeIndex = (int)PadsSliceMode.Equal;
            int count = editor.SliceMarkers.Count;
            double second = editor.SliceMarkers[2];
            editor.MoveSliceMarker(1, editor.SliceMarkers[1] + 0.01);
            Assert.True(editor.IsManualMode);
            Assert.Equal((int)PadsSliceMode.Manual, editor.SliceModeIndex);
            Assert.Equal(count, editor.SliceMarkers.Count);
            Assert.True(editor.SliceMarkers[1] < second && editor.SliceMarkers[1] > 0.0);

            // Über die Nachbargrenze hinaus: bleibt kurz davor, nichts verschwindet.
            editor.MoveSliceMarker(1, 0.99);
            Assert.Equal(count, editor.SliceMarkers.Count);
            Assert.True(editor.SliceMarkers[1] < editor.SliceMarkers[2]);

            // Die Grenze am Anfang bleibt fest.
            editor.MoveSliceMarker(0, 0.5);
            Assert.Equal(0.0, editor.SliceMarkers[0]);
        }
        finally
        {
            TestFiles.DeleteDirectory(folder);
        }
    }

    [Fact]
    public void DroppedSlice_PlaysAsLoudAsInTheLoop_EvenOnAQuietCymbalPad()
    {
        string folder = TemporaryFolder();
        try
        {
            string loop = Path.Combine(folder, "Tone.wav");
            AfPadsCoreTests.WriteWave(loop, AfPadsCoreTests.Sine(220.0, 0.8, 96_000), stereo: false);
            using MainViewModel main = CreateMainViewModel();
            main.Complexity.SetAll(ComplexityLevel.Expert);
            PadsEditorViewModel editor = OpenWindow(main, PadsTrack(main)).PadsEditor!;
            editor.IsSlicePage = true;
            Assert.True(editor.LoadSliceSource(loop));
            editor.SliceModeIndex = (int)PadsSliceMode.Grid;
            int quietPad = Array.FindIndex(editor.Kit.Pads, pad => pad.HasSound && pad.LevelDecibels <= -6.0);
            Assert.True(quietPad >= 0);
            editor.DropSlice(0, quietPad);
            editor.DropSlice(0, 40);
            foreach (int padIndex in new[] { quietPad, 40 })
            {
                PadsInstrument instrument = AfPadsCoreTests.Create(editor.Kit);
                AfPadsCoreTests.Hit(instrument, editor.Kit.Pads[padIndex].NoteNumber, 1.0f);
                (float[] left, float[] right) = AfPadsCoreTests.Render(instrument, 24_000);
                float peak = left.Concat(right).Max(MathF.Abs);
                Assert.InRange(peak, 0.72f, 0.88f);
                Assert.Equal(0.0, editor.Kit.Pads[padIndex].LevelDecibels);
            }
        }
        finally
        {
            TestFiles.DeleteDirectory(folder);
        }
    }

    [Fact]
    public void LibrarySlices_PairStereoSamples_SkipReleaseZones_AndConcatenate()
    {
        SampleData left = new("Pad L", Tone(0.5, 220.0), 44_100);
        SampleData right = new("Pad R", Tone(0.5, 220.0), 44_100);
        SampleData release = new("Noise", Tone(0.1, 3_000.0), 44_100);
        SampleData slow = new("Low", Tone(0.5, 110.0), 22_050);
        SampleLibrary library = SampleLibrary.FromZones("Test",
        [
            new SampleZone { Sample = left, LowKey = 60, HighKey = 72, RootKey = 60, Pan = -1 },
            new SampleZone { Sample = right, LowKey = 60, HighKey = 72, RootKey = 60, Pan = 1 },
            new SampleZone { Sample = release, LowKey = 60, HighKey = 72, RootKey = 60, Trigger = SampleTrigger.Release, LowVelocity = 1 },
            new SampleZone { Sample = slow, LowKey = 0, HighKey = 59, RootKey = 48 },
        ]);

        IReadOnlyList<PadsLibraryPiece> pieces = PadsLibrarySlices.FromLibrary(library);
        Assert.Equal(["Low", "Pad"], pieces.Select(piece => piece.Name));
        Assert.True(pieces[1].Sample.IsStereo);
        Assert.False(pieces[0].Sample.IsStereo);

        (PadSample combined, IReadOnlyList<int> starts) = PadsLibrarySlices.Concatenate(pieces, "Test");
        Assert.Equal(22_050, combined.SampleRate);
        Assert.True(combined.IsStereo);
        Assert.Equal([0, 22_050], starts);
        Assert.InRange(combined.Length, 33_073, 33_077);
        Assert.True(PadsLibrarySlices.IsLibraryFile("C:/x/Bank.SF2"));
        Assert.False(PadsLibrarySlices.IsLibraryFile("C:/x/Loop.wav"));
    }

    private static float[] Tone(double seconds, double frequency)
    {
        float[] samples = new float[(int)(seconds * 44_100)];
        for (int index = 0; index < samples.Length; index++)
        {
            samples[index] = (float)(0.5 * Math.Sin(2.0 * Math.PI * frequency * index / 44_100.0) * Math.Exp(-index / 20_000.0));
        }

        return samples;
    }

    private static string WriteSfzKit(string folder)
    {
        AfPadsCoreTests.WriteWave(Path.Combine(folder, "kick.wav"), Tone(0.3, 60.0), stereo: false);
        AfPadsCoreTests.WriteWave(Path.Combine(folder, "snare.wav"), Tone(0.2, 200.0), stereo: false);
        AfPadsCoreTests.WriteWave(Path.Combine(folder, "hat.wav"), Tone(0.1, 6_000.0), stereo: false);
        string sfz = Path.Combine(folder, "Kit.sfz");
        File.WriteAllText(sfz, """
            <region> sample=kick.wav key=36
            <region> sample=snare.wav key=38
            <region> sample=hat.wav key=42
            """);
        return sfz;
    }

    private static void Cleanup(string folder, IEnumerable<string> files)
    {
        foreach (string file in files.Where(File.Exists))
        {
            TestFiles.DeleteFile(file);
        }

        SampleLibraryCache.Clear();
        PadSamples.ClearCache();
        if (Directory.Exists(folder))
        {
            TestFiles.DeleteDirectory(folder);
        }
    }

    private static string TemporaryFolder()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-pads-sources-" + Guid.NewGuid().ToString("N"));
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
        main.SamplerPresetLibrary.FolderPath = empty;
        return main;
    }
}
