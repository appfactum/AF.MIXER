using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Engine.Export;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Art Chops des AF Sampler (Schritt 6): Pads und Bänke, Werte je Chop, Finden, von Hand, Tastatur-Modus.</summary>
public sealed class SamplerChopsTests
{
    [Fact]
    public void Pads_ShowTheChops_InTwoBanks()
    {
        using MainViewModel main = CreateMainViewModel();
        using TemporaryFolder folder = new();
        (TrackViewModel track, SamplerEditorViewModel editor) = OpenWithSong(main, folder);

        Assert.Equal(16, editor.BankPads.Count);
        Assert.Equal(0, editor.BankPads[0].Index);
        Assert.Equal(32, editor.ChopPads.Count);
        Assert.All(editor.ChopPads.Take(16), pad => Assert.True(pad.HasChop));
        Assert.All(editor.ChopPads.Skip(16), pad => Assert.False(pad.HasChop));
        Assert.Equal("C1", editor.ChopPads[0].NoteText);
        Assert.Equal("E1", editor.ChopPads[4].NoteText);
        Assert.Equal(16, editor.ChopMarkers.Count);
        Assert.Equal("Sampler_ChopKeysValue", editor.ChopKeysText);
        Assert.Equal(6_000 * 2, editor.SongPeaks.Count);
        Assert.True(editor.BeatFraction > 0);
        Assert.True(editor.ChopPads[0].IsSelected);

        editor.SelectedBank = 1;
        Assert.Equal(16, editor.BankPads[0].Index);
        Assert.Equal(16, editor.SelectedChopIndex);
        Assert.False(editor.HasSelectedChop);
        Assert.Equal("Sampler_EmptyPad · Sampler_KeyValue", editor.SelectedChopText);
        Assert.All(editor.ChopKnobs, knob => Assert.False(knob.IsEnabled));
        editor.SelectedChopIndex = 3;
        Assert.Equal(0, editor.SelectedBank);
        Assert.True(editor.BankChoices[0].IsSelected);

        // Pad spielen: Taste des Chops, die Engine zählt den Anschlag.
        editor.ChopPads[3].PlayCommand.Execute(0.9);
        editor.ReleaseNote();
        Assert.Equal(3, editor.SelectedChopIndex);
        Assert.Equal(16, SamplerSerializer.TryDecode(track.Runtime.Definition.InstrumentData)!.Chops.Count);
    }

    [Fact]
    public void Knobs_ChangeTheSelectedChop()
    {
        using MainViewModel main = CreateMainViewModel();
        using TemporaryFolder folder = new();
        (_, SamplerEditorViewModel editor) = OpenWithSong(main, folder);
        editor.SelectedChopIndex = 2;
        SamplerKnobViewModel Knob(string key) => editor.ChopKnobs.Single(knob => knob.LabelKey == key);

        Knob("Sampler_ChopTranspose").Position = 0.75;
        Assert.Equal(12.0, editor.SelectedChop!.TransposeSemitones);
        Knob("Sampler_ChopTempo").Position = 0.75;
        Assert.Equal(2.0, editor.SelectedChop.TempoFactor);
        Knob("Sampler_ChopTempo").Position = 0.501;
        Assert.Equal(1.0, editor.SelectedChop.TempoFactor);
        Assert.Equal("Sampler_TempoProject", Knob("Sampler_ChopTempo").ValueText);
        Knob("Sampler_Filter").Position = 0.5;
        Assert.Equal(632.0, editor.SelectedChop.FilterCutoffHz);
        Assert.Equal("632 Hz", Knob("Sampler_Filter").ValueText);
        Knob("Sampler_Filter").Position = 1.0;
        Assert.Equal(0.0, editor.SelectedChop.FilterCutoffHz);
        Knob("Sampler_Level").Position = 0.0;
        Assert.Equal(-60.0, editor.SelectedChop.VolumeDecibels);
        Assert.Equal("−∞", Knob("Sampler_Level").ValueText);
        Knob("Sampler_Release").Position = 1.0;
        Assert.Equal(5_000.0, editor.SelectedChop.ReleaseMilliseconds);
        Knob("Sampler_Resonance").Position = 0.3;
        Assert.Equal(0.3, editor.SelectedChop.FilterResonance);

        // Halten oder Anstoßen, rückwärts, Stems des Chops.
        editor.ChopPlayChoices[1].IsSelected = true;
        Assert.True(editor.SelectedChop.IsOneShot);
        editor.IsChopReversed = true;
        Assert.True(editor.SelectedChop.IsReverse);
        editor.ChopStems[0].IsOn = false;
        Assert.Equal("Sampler_ChopStemsNoVocals", editor.ChopStemsNote);
        Assert.False(editor.ChopPads[2].HasVocals);
        Assert.True(editor.ChopPads[2].HasDrums);
        editor.ChopStems[3].SoloCommand.Execute(null);
        Assert.Equal("Sampler_ChopStemsDrumsOnly", editor.ChopStemsNote);
        Assert.Equal(SamplerStems.Bit(SamplerStem.Drums), editor.SelectedChop.StemMask);

        // Ein Ziehen am selben Regler ist ein Rückgängig-Schritt.
        Knob("Sampler_ChopTranspose").Position = 0.6;
        Knob("Sampler_ChopTranspose").Position = 0.55;
        main.UndoCommand.Execute(null);
        Assert.Equal(12.0, editor.SelectedChop!.TransposeSemitones);
    }

    [Fact]
    public void PadsSwapCopyAndClear_KeepTheOtherPadsAndTheKeyboardMode()
    {
        using MainViewModel main = CreateMainViewModel();
        using TemporaryFolder folder = new();
        (TrackViewModel track, SamplerEditorViewModel editor) = OpenWithSong(main, folder);
        long thirdStart = editor.Sound.Chops[2].Start;
        editor.SelectedChopIndex = 2;
        editor.IsKeyboardMode = true;
        Assert.True(editor.ChopPads[2].IsKeyboardMode);
        Assert.Equal(17, SamplerZoneBuilder.Build(editor.Sound).Zones.Count);

        editor.SwapChops(2, 20);
        Assert.Equal(thirdStart, editor.Sound.Chops[20].Start);
        Assert.True(editor.Sound.Chops[2].IsEmpty);
        Assert.Equal(20, editor.Sound.KeyboardModeChop);
        Assert.Equal(20, editor.SelectedChopIndex);
        Assert.Equal(1, editor.SelectedBank);
        Assert.False(editor.ChopPads[2].HasChop);

        // Leere Pads spielen nichts, der Chop auf Pad 21 liegt auf G♯2.
        SamplerPrepared prepared = SamplerZoneBuilder.Build(editor.Sound);
        Assert.Equal(17, prepared.Zones.Count);
        Assert.Contains(prepared.Zones, zone => zone.LowKey == SamplerParameters.DefaultChopBaseNote + 20 && zone.HighKey == zone.LowKey);
        Assert.DoesNotContain(prepared.Zones, zone => zone.LowKey == SamplerParameters.DefaultChopBaseNote + 2 && zone.HighKey == zone.LowKey);

        editor.CopyChop(20, 2);
        Assert.Equal(thirdStart, editor.Sound.Chops[2].Start);
        editor.ClearChop(20);
        Assert.Equal(16, editor.Sound.Chops.Count);
        Assert.Equal(-1, editor.Sound.KeyboardModeChop);
        Assert.Equal(16, ((SamplerParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition)).Chops.Count);
    }

    [Fact]
    public void ManualChops_SnapToTheGrid_AndEdgesMove()
    {
        using MainViewModel main = CreateMainViewModel();
        using TemporaryFolder folder = new();
        (_, SamplerEditorViewModel editor) = OpenWithSong(main, folder);
        editor.ClearChopsCommand.Execute(null);
        Assert.Empty(editor.Sound.Chops);
        editor.ChangeSound("test.tempo", sound =>
        {
            sound.Song.TempoBeatsPerMinute = 120.0;
            sound.Song.FirstBeatSeconds = 0.0;
        });
        editor.FindChoices[3].IsSelected = true;
        Assert.True(editor.IsManualFind);
        Assert.False(editor.FindChopsCommand.CanExecute(null));

        // 120 BPM bei 44,1 kHz: 1/16 = 5512,5 Samples.
        long frames = SamplerZoneBuilder.LoadFile(editor.Sound.Song.FilePath)!.Samples.LongLength;
        editor.AddChopAt(30_000.0 / frames);
        Assert.Single(editor.Sound.Chops);
        Assert.Equal(27_563, editor.Sound.Chops[0].Start);
        Assert.Equal(27_563 + 88_200, editor.Sound.Chops[0].End);
        Assert.Equal("Sampler_OneBar", editor.ChopPads[0].LengthText);
        Assert.Equal("Sampler_BarValue", editor.ChopPads[0].PositionText);

        editor.AddChopAt(60_000.0 / frames);
        Assert.Equal(2, editor.Sound.Chops.Count);
        Assert.Equal(1, editor.SelectedChopIndex);
        Assert.Equal(0, editor.ChopAtFraction(40_000.0 / frames));
        Assert.Equal(1, editor.ChopAtFraction(70_000.0 / frames));

        Assert.Equal(60_638, editor.Sound.Chops[0].End);
        editor.MoveChopEdge(0, isStart: false, 49_700.0 / frames);
        Assert.Equal(49_613, editor.Sound.Chops[0].End);
        Assert.Equal("Sampler_OneBeat", editor.ChopPads[0].LengthText);
        editor.MoveChopEdge(0, isStart: false, 71_700.0 / frames);
        Assert.Equal("Sampler_Beats", editor.ChopPads[0].LengthText);
    }

    [Fact]
    public void FindChops_ByGridRandomAndCount_KeepPadValues()
    {
        using MainViewModel main = CreateMainViewModel();
        using TemporaryFolder folder = new();
        (_, SamplerEditorViewModel editor) = OpenWithSong(main, folder);
        editor.SelectedChopIndex = 0;
        editor.ChopKnobs.Single(knob => knob.LabelKey == "Sampler_ChopTranspose").Position = 0.75;

        editor.FindChoices[1].IsSelected = true;
        Assert.True(editor.IsGridFind);
        editor.GridChoices[2].IsSelected = true;
        editor.FindCountChoices[0].IsSelected = true;
        editor.SelectedChopIndex = 0;
        editor.FindChopsAsync().GetAwaiter().GetResult();
        Assert.Equal(8, editor.Sound.Chops.Count);
        Assert.Equal(12.0, editor.Sound.Chops[0].TransposeSemitones);
        long beat = editor.Sound.Chops[1].Start - editor.Sound.Chops[0].Start;
        Assert.InRange(beat, 20_000, 24_000);

        editor.FindChoices[2].IsSelected = true;
        editor.FindChopsAsync().GetAwaiter().GetResult();
        long[] first = [.. editor.Sound.Chops.Select(chop => chop.Start)];
        editor.FindChopsAsync().GetAwaiter().GetResult();
        Assert.NotEqual(first, editor.Sound.Chops.Select(chop => chop.Start).ToArray());
    }

    [Fact]
    public void ReuseMenu_PutsTheSongOnAnAudioTrack()
    {
        using MainViewModel main = CreateMainViewModel();
        using TemporaryFolder folder = new();
        (_, SamplerEditorViewModel editor) = OpenWithSong(main, folder);
        int audioTracks = main.Tracks.Count(track => track.IsAudioTrack);
        MenuEntryViewModel submenu = editor.ReuseMenu[0];

        submenu.RefreshDynamicChildren();
        MenuEntryViewModel wholeSong = submenu.Children.First();
        wholeSong.Command!.Execute(null);

        Assert.Equal(audioTracks + 1, main.Tracks.Count(track => track.IsAudioTrack));
    }

    [Fact]
    public void Engine_CountsHitsPerKey()
    {
        Sampler sampler = new([]);
        sampler.Prepare(48_000, 256);
        sampler.HandleEvent(new AF.Mixer.Dsp.MidiEvent(0, AF.Mixer.Dsp.MidiEventType.NoteOn, 36, 0.8f));
        sampler.HandleEvent(new AF.Mixer.Dsp.MidiEvent(0, AF.Mixer.Dsp.MidiEventType.NoteOn, 36, 0.8f));
        sampler.HandleEvent(new AF.Mixer.Dsp.MidiEvent(0, AF.Mixer.Dsp.MidiEventType.NoteOn, 37, 0.8f));
        Assert.Equal(2, sampler.HitCount(36));
        Assert.Equal(1, sampler.HitCount(37));
        Assert.Equal(0, sampler.HitCount(200));
    }

    private static (TrackViewModel Track, SamplerEditorViewModel Editor) OpenWithSong(MainViewModel main, TemporaryFolder folder)
    {
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        track.ApplySoundAsync(new TrackSoundState(InstrumentKind.Sampler, string.Empty, string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
        main.OpenInstrumentEditor(track);
        SamplerEditorViewModel editor = main.InstrumentEditors.Single(window => ReferenceEquals(window.Track, track)).SamplerEditor!;
        editor.LoadSongAsync(folder.Song("Song.wav", 12.0, 120.0)).GetAwaiter().GetResult();
        return (track, editor);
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

    private sealed class TemporaryFolder : IDisposable
    {
        public TemporaryFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "afmixer-chops-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        // Ton mit kurzen Schlägen (mono, 44,1 kHz).
        public string Song(string name, double seconds, double beatsPerMinute)
        {
            const int Rate = 44_100;
            int length = (int)(seconds * Rate);
            float[] samples = new float[length];
            for (int index = 0; index < length; index++)
            {
                double time = index / (double)Rate;
                double beatTime = time % (60.0 / beatsPerMinute);
                double value = (0.3 * Math.Sin(2.0 * Math.PI * 220.0 * time)) + (0.6 * Math.Exp(-beatTime * 40.0) * Math.Sin(2.0 * Math.PI * 60.0 * beatTime));
                samples[index] = (float)(value * 0.8);
            }

            string path = System.IO.Path.Combine(Path, name);
            using (WaveFileWriter writer = new(path, Rate, 1))
            {
                writer.WriteInterleavedSamples(samples);
            }

            return path;
        }

        public void Dispose()
        {
            SamplerZoneBuilder.ClearCache();
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
