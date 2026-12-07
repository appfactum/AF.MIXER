using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Assist;
using AF.Mixer.ViewModels.Settings;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

public sealed class AssistTests
{
    private const double SampleRate = 48_000;

    [Fact]
    public void MixCheck_FindsKickAndBassOverlapAndDuckingIsUndoable()
    {
        FakeAudioOutputService audioOutputService = new();
        using MainViewModel mainViewModel = CreateMainViewModel(audioOutputService);
        TrackViewModel drums = mainViewModel.Tracks.First(track => track.Name == "Drums");
        TrackViewModel bass = mainViewModel.Tracks.First(track => track.Name == "FM Bass");
        for (int pass = 0; pass < 10; pass++)
        {
            mainViewModel.MixAnalyzer.MeasureTap(drums.Runtime.Definition.Identifier, Sine(70, 0.5), SampleRate);
            mainViewModel.MixAnalyzer.MeasureTap(bass.Runtime.Definition.Identifier, Sine(80, 0.5), SampleRate);
        }

        mainViewModel.MixAnalyzer.Measure(audioOutputService.Engine!, 5.0);
        mainViewModel.RefreshMixSuggestions();

        MixSuggestionViewModel overlap = Assert.Single(mainViewModel.MixSuggestions.Where(suggestion => suggestion.Kind == MixSuggestionKind.LowEndOverlap));
        Assert.True(overlap.HasSpectra);
        Assert.True(overlap.HasSecondaryAction);
        Guid bassIdentifier = bass.Runtime.Definition.Identifier;

        overlap.PrimaryCommand!.Execute(null);
        TrackDefinition bassDefinition = mainViewModel.Project.Tracks.First(track => track.Identifier == bassIdentifier);
        Assert.Contains(bassDefinition.Effects, effect => effect.SidechainSourceIdentifier == drums.Runtime.Definition.Identifier);

        // Strukturänderungen setzen beim Rückgängigmachen den ganzen Projektstand zurück: die Spur neu nachschlagen.
        mainViewModel.UndoCommand.Execute(null);
        bassDefinition = mainViewModel.Project.Tracks.First(track => track.Identifier == bassIdentifier);
        Assert.DoesNotContain(bassDefinition.Effects, effect => effect.SidechainSourceIdentifier != Guid.Empty);
        mainViewModel.RedoCommand.Execute(null);
        bassDefinition = mainViewModel.Project.Tracks.First(track => track.Identifier == bassIdentifier);
        Assert.Contains(bassDefinition.Effects, effect => effect.SidechainSourceIdentifier == drums.Runtime.Definition.Identifier);
    }

    [Fact]
    public void MixWords_RateTracksAgainstTheOthers()
    {
        FakeAudioOutputService audioOutputService = new();
        using MainViewModel mainViewModel = CreateMainViewModel(audioOutputService);
        TrackViewModel[] tracks = [.. mainViewModel.Tracks.Take(4)];
        double[] amplitudes = [0.1, 0.1, 0.1, 0.8];
        for (int index = 0; index < tracks.Length; index++)
        {
            mainViewModel.MixAnalyzer.MeasureTap(tracks[index].Runtime.Definition.Identifier, Sine(1_000, amplitudes[index]), SampleRate);
        }

        mainViewModel.MixAnalyzer.Measure(audioOutputService.Engine!, 5.0);
        mainViewModel.RefreshMixSuggestions();

        Assert.True(tracks[3].IsMixWordWarning);
        Assert.Equal("MixWord_TooLoud", tracks[3].MixWordText);
        MixSuggestionViewModel loud = Assert.Single(mainViewModel.MixSuggestions.Where(suggestion => suggestion.Kind == MixSuggestionKind.TooLoud));
        double before = tracks[3].VolumeDecibels;
        loud.PrimaryCommand!.Execute(null);
        Assert.Equal(before - 3.0, mainViewModel.Tracks[3].VolumeDecibels, 3);
        mainViewModel.UndoCommand.Execute(null);
        Assert.Equal(before, mainViewModel.Tracks[3].VolumeDecibels, 3);
    }

    [Fact]
    public void SmartDoctor_AsksToDisableAfterThreeIgnores()
    {
        int asked = 0;
        HashSet<string> disabled = [];
        SmartDoctorViewModel doctor = new(_ => { asked++; return true; }, kind => disabled.Add(kind));
        for (int occurrence = 0; occurrence < 3; occurrence++)
        {
            doctor.Report([new DoctorIssue("clip", "clip:" + occurrence, "„Gesang“ übersteuert bei 0:48.", "Clip-Gain −3 dB", () => { }, 30)], disabled);
            Assert.True(doctor.IsVisible);
            doctor.IgnoreCommand.Execute(null);
            Assert.False(doctor.IsVisible);
        }

        Assert.Equal(1, asked);
        Assert.Contains("clip", disabled);
        doctor.Report([new DoctorIssue("clip", "clip:9", "x", string.Empty, null, 30)], disabled);
        Assert.False(doctor.IsVisible);
    }

    [Fact]
    public void SmartDoctor_FixRunsTheSolutionOnce()
    {
        int fixes = 0;
        SmartDoctorViewModel doctor = new(_ => false, _ => { });
        DoctorIssue issue = new("clip", "clip:1", "x", "fix", () => fixes++, 30);
        doctor.Report([issue], new HashSet<string>());
        doctor.FixCommand.Execute(null);
        doctor.Report([issue], new HashSet<string>());

        Assert.Equal(1, fixes);
        Assert.False(doctor.IsVisible);
    }

    [Fact]
    public void Coach_LoopPathChecksItselfOff()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        mainViewModel.Project.Learning = new AF.Mixer.Model.LearningState();
        CoachViewModel coach = mainViewModel.Coach;
        Assert.True(coach.IsChoosingPath);
        Assert.Equal(4, coach.PathChoices.Count);

        coach.StartPathCommand.Execute(coach.PathChoices.First(choice => choice.Identifier == "loops"));
        Assert.True(coach.HasActivePath);
        Assert.Equal("Step_DrumLoop", coach.CurrentStepTitle);
        Assert.InRange(coach.VisibleSteps.Count, 1, 4);

        mainViewModel.InsertAudioLoop("Pop", "loop.wav", 120, 4, "drums.pop", newTrack: true);
        coach.Refresh();
        Assert.Equal("Step_BassLoop", coach.CurrentStepTitle);
        Assert.True(coach.VisibleSteps[0].IsDone);
        Assert.True(coach.VisibleSteps[1].IsCurrent);
    }

    [Fact]
    public void Settings_DoctorModeIsStored()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        mainViewModel.SettingsPage.SetSmartDoctorModeCommand.Execute(SmartDoctorMode.Always);
        Assert.Equal(SmartDoctorMode.Always, mainViewModel.AppSettings.SmartDoctor);
    }

    [Fact]
    public async Task Precompute_FreezesIdleTracksAndSelectionMakesThemLive()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        // Voreinstellung ist aus (Hintergrundarbeit nur auf Wunsch): hier ausdrücklich einschalten.
        mainViewModel.IsPrecomputeEnabled = true;
        mainViewModel.RefreshPrecompute(force: true);
        mainViewModel.RefreshPrecompute(force: true);
        await mainViewModel.WaitForPrecomputeAsync();

        int frozen = mainViewModel.PrecomputedTrackCount;
        Assert.True(frozen > 0, $"frozen {frozen}");
        TrackViewModel frozenTrack = mainViewModel.Tracks.First(track => track.Runtime.ChannelStrip.FrozenAudio is not null);
        Assert.True(frozenTrack.Runtime.InstrumentNode.IsSuspended);

        Assert.True(frozenTrack.IsPrecomputed);
        mainViewModel.SelectTrack(frozenTrack);
        Assert.Null(frozenTrack.Runtime.ChannelStrip.FrozenAudio);
        Assert.False(frozenTrack.Runtime.InstrumentNode.IsSuspended);
        Assert.False(frozenTrack.IsPrecomputed);
        Assert.Equal(frozen - 1, mainViewModel.PrecomputedTrackCount);
    }

    /// <summary>
    /// Ohne Änderungen bildet die Vorausberechnung keine Prüfsummen; nach einer Änderung prüft sie die
    /// vorausberechneten Spuren gleich beim nächsten Bild und schaltet eine geänderte Spur sofort live.
    /// </summary>
    [Fact]
    public async Task Precompute_ChecksOnlyAfterEdits_AndEditedTracksGoLiveAtOnce()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        mainViewModel.IsPrecomputeEnabled = true;
        Assert.Equal(10, mainViewModel.PrecomputeCheckIntervalSeconds);
        mainViewModel.RefreshPrecompute(force: true);
        mainViewModel.RefreshPrecompute(force: true);
        await mainViewModel.WaitForPrecomputeAsync();
        TrackViewModel frozenTrack = mainViewModel.Tracks.First(track => track.IsPrecomputed);

        // Ruhe: Weder die schnelle Prüfung noch die (noch nicht fällige) Runde rechnet eine Prüfsumme. Änderungen aus dem
        // Hochfahren (Hintergrund-Laden, Geräte) werden erst abgewartet – dann muss es zwei Prüfungen lang still bleiben.
        int keysBefore = -1;
        for (int attempt = 0; attempt < 10 && keysBefore != mainViewModel.PrecomputeKeyCount; attempt++)
        {
            keysBefore = mainViewModel.PrecomputeKeyCount;
            Thread.Sleep(300);
            mainViewModel.RefreshPrecompute();
            Thread.Sleep(300);
            mainViewModel.RefreshPrecompute();
        }

        Assert.Equal(keysBefore, mainViewModel.PrecomputeKeyCount);

        // Änderung am Inhalt (ohne die Spur zu wählen): beim nächsten Bild wieder live, Symbol weg.
        frozenTrack.Runtime.Definition.Clips[0].Notes.Add(new NoteDefinition { NoteNumber = 72, StartBeat = 0.5, LengthBeats = 0.25, Velocity = 0.7 });
        mainViewModel.MarkProjectChanged();
        Thread.Sleep(300);
        mainViewModel.RefreshPrecompute();
        Assert.False(frozenTrack.IsPrecomputed);
        Assert.Null(frozenTrack.Runtime.ChannelStrip.FrozenAudio);
        Assert.True(mainViewModel.PrecomputeKeyCount > keysBefore);
    }

    private static SampleTap Sine(double frequency, double amplitude)
    {
        SampleTap tap = new(4_096);
        float[] samples = new float[4_096];
        for (int index = 0; index < samples.Length; index++)
        {
            samples[index] = (float)(amplitude * Math.Sin(2 * Math.PI * frequency * index / SampleRate));
        }

        tap.Write(samples, samples);
        return tap;
    }
}
