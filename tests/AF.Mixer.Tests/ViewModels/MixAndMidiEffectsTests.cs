using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Devices;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Etappe 14: MIDI-Effekte, VCA-Gruppen und „Build-up einfügen“.</summary>
public sealed class MixAndMidiEffectsTests
{
    private static readonly MidiEffectSettings Neutral = MidiEffectSettings.Disabled with { IsEnabled = true };

    [Fact]
    public void MidiEffects_TransposeAndChordAndReleaseExactlyThoseNotes()
    {
        MidiEffectProcessor processor = new();
        MidiEffectSettings settings = Neutral with { TransposeSemitones = 2, Chord = MidiChordMode.Major };
        MidiEvent[] output = new MidiEvent[16];

        int count = processor.Process([new MidiEvent(5, MidiEventType.NoteOn, 60, 0.8f)], settings, output);
        Assert.Equal([62, 66, 69], output[..count].Select(midiEvent => midiEvent.NoteNumber));
        Assert.All(output[..count], midiEvent => Assert.Equal(5, midiEvent.SampleOffset));

        // Einstellungen ändern sich, während die Taste gehalten wird: Loslassen beendet trotzdem die alten Noten.
        count = processor.Process([new MidiEvent(0, MidiEventType.NoteOff, 60, 0f)], settings with { TransposeSemitones = -5 }, output);
        Assert.Equal([62, 66, 69], output[..count].Select(midiEvent => midiEvent.NoteNumber));
        Assert.All(output[..count], midiEvent => Assert.Equal(MidiEventType.NoteOff, midiEvent.EventType));
        Assert.False(processor.HasHeldKeys);
    }

    [Fact]
    public void MidiEffects_SharedChordNotesEndWithTheLastKey()
    {
        MidiEffectProcessor processor = new();
        MidiEffectSettings octave = Neutral with { Chord = MidiChordMode.Octave };
        MidiEvent[] output = new MidiEvent[16];
        processor.Process([new MidiEvent(0, MidiEventType.NoteOn, 48, 0.8f), new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f)], octave, output);

        int count = processor.Process([new MidiEvent(0, MidiEventType.NoteOff, 48, 0f)], octave, output);
        Assert.Equal([48], output[..count].Select(midiEvent => midiEvent.NoteNumber)); // 60 klingt noch (Taste 60)
        count = processor.Process([new MidiEvent(0, MidiEventType.NoteOff, 60, 0f)], octave, output);
        Assert.Equal([60, 72], output[..count].Select(midiEvent => midiEvent.NoteNumber).Order().ToArray());
    }

    [Theory]
    [InlineData(61, 0, false, 60)] // Cis → C in C-Dur (gleicher Abstand: der tiefere Ton)
    [InlineData(66, 0, false, 65)] // Fis → F
    [InlineData(63, 0, true, 63)]  // Es gehört zu c-Moll
    [InlineData(64, 9, true, 64)]  // E gehört zu a-Moll
    [InlineData(68, 9, true, 67)]  // Gis → G in a-Moll
    public void MidiEffects_ScaleLockSnapsToTheProjectKey(int input, int keyRoot, bool isMinor, int expected)
    {
        Span<int> notes = stackalloc int[4];
        int count = MidiEffectProcessor.MapNote(input, Neutral with { IsScaleLocked = true, KeyRootPitchClass = keyRoot, KeyIsMinor = isMinor }, notes);
        Assert.Equal(1, count);
        Assert.Equal(expected, notes[0]);
    }

    [Fact]
    public void MidiEffects_DiatonicChordsFollowTheKey()
    {
        Span<int> notes = stackalloc int[4];
        MidiEffectSettings cMajor = Neutral with { Chord = MidiChordMode.DiatonicTriad };
        Assert.Equal([62, 65, 69], Take(notes, MidiEffectProcessor.MapNote(62, cMajor, notes))); // d-Moll auf der II. Stufe
        Assert.Equal([67, 71, 74, 77], Take(notes, MidiEffectProcessor.MapNote(67, cMajor with { Chord = MidiChordMode.DiatonicSeventh }, notes))); // G7
        Assert.Equal([69, 72, 76], Take(notes, MidiEffectProcessor.MapNote(69, cMajor, notes))); // a-Moll
        Assert.Equal([60, 64, 67], Take(notes, MidiEffectProcessor.MapNote(61, cMajor, notes))); // Cis rastet auf C ein
        Assert.Equal([64, 67, 71], Take(notes, MidiEffectProcessor.MapNote(64, cMajor with { KeyRootPitchClass = 9, KeyIsMinor = true }, notes))); // e-Moll in a-Moll
    }

    [Fact]
    public void MidiEffects_VelocityCurveRangeAndRandomStayInsideTheLimits()
    {
        MidiEffectProcessor processor = new();
        MidiEvent[] output = new MidiEvent[4];
        processor.Process([new MidiEvent(0, MidiEventType.NoteOn, 60, 0.5f)], Neutral with { VelocityCurve = 1.0 }, output);
        Assert.InRange(output[0].Velocity, 0.12f, 0.13f); // 0,5³

        processor.Process([new MidiEvent(0, MidiEventType.NoteOn, 61, 1.0f)], Neutral with { VelocityMinimum = 0.2, VelocityMaximum = 0.6 }, output);
        Assert.InRange(output[0].Velocity, 0.599f, 0.601f);

        MidiEffectSettings random = Neutral with { VelocityRandom = 1.0, VelocityMinimum = 0.3, VelocityMaximum = 0.7 };
        HashSet<float> seen = [];
        for (int note = 0; note < 40; note++)
        {
            processor.Process([new MidiEvent(0, MidiEventType.NoteOn, note, 0.5f)], random, output);
            Assert.InRange(output[0].Velocity, 0.3f, 0.7f);
            seen.Add(output[0].Velocity);
        }

        Assert.True(seen.Count > 20);
    }

    [Fact]
    public void MidiEffects_DisabledPassesEverythingUnchanged()
    {
        MidiEffectProcessor processor = new();
        MidiEvent[] input = [new(0, MidiEventType.NoteOn, 60, 0.7f), new(10, MidiEventType.PitchBend, 0, 0.3f), new(20, MidiEventType.NoteOff, 60, 0f)];
        MidiEvent[] output = new MidiEvent[12];
        int count = processor.Process(input, MidiEffectSettings.Disabled, output);
        Assert.Equal(input, output[..count]);
    }

    [Fact]
    public void MidiEffects_DeviceCardIsUndoableAndReachesTheEngine()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = main.Tracks.First(candidate => candidate.IsInstrumentTrack);
        MidiEffectsViewModel card = main.Devices!.TargetFor(track)!.MidiEffects!;
        Assert.False(card.IsEnabled);

        card.TransposeSemitones = 7;
        Assert.True(card.IsEnabled); // erster Eingriff schaltet ein
        Assert.Equal(7, track.Runtime.Definition.MidiEffects.TransposeSemitones);
        Assert.Equal(7, track.Runtime.InstrumentNode.MidiEffectSettings.TransposeSemitones);
        Assert.Equal("+7 Unit_Semitones", card.TransposeText);

        card.ChordMenu[(int)MidiChordMode.DiatonicTriad].Command!.Execute(null);
        Assert.Equal(MidiChordMode.DiatonicTriad, track.Runtime.InstrumentNode.MidiEffectSettings.Chord);
        Assert.True(card.Summary.Contains("MidiFx_ChordDiatonic", StringComparison.Ordinal));

        main.UndoCommand.Execute(null);
        Assert.Equal(MidiChordMode.Off, track.Runtime.InstrumentNode.MidiEffectSettings.Chord);
        main.UndoCommand.Execute(null);
        Assert.False(track.Runtime.InstrumentNode.MidiEffectSettings.IsEnabled);
        Assert.False(card.IsEnabled);
    }

    [Fact]
    public void MidiEffects_FollowAKeyChangeOfTheProject()
    {
        ProjectDocument project = new() { KeyRootPitchClass = 0 };
        project.Tracks.Add(new TrackDefinition { Name = "Keys", MidiEffects = new MidiEffectsDefinition { IsEnabled = true, IsScaleLocked = true } });
        using PlaybackEngine engine = PlaybackEngine.CreateOffline(project, workerThreadCount: 0);
        Assert.Equal(0, engine.Tracks[0].InstrumentNode.MidiEffectSettings.KeyRootPitchClass);
        project.KeyRootPitchClass = 7;
        project.KeyIsMinor = true;
        engine.RefreshMidiEffects();
        Assert.Equal((7, true), (engine.Tracks[0].InstrumentNode.MidiEffectSettings.KeyRootPitchClass, engine.Tracks[0].InstrumentNode.MidiEffectSettings.KeyIsMinor));
    }

    [Fact]
    public void Vca_OffsetsAndMutesItsTracksWithoutTouchingTheirFaders()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel first = main.Tracks[0];
        TrackViewModel second = main.Tracks[1];
        double firstVolume = first.Runtime.Definition.VolumeDecibels;

        VcaGroupDefinition group = main.CreateVcaGroup([first]);
        main.SetTrackVca(second, group.Identifier);
        VcaGroupViewModel fader = Assert.Single(main.VcaGroups);
        Assert.True(main.HasVcaGroups);
        Assert.Equal(2, fader.MemberCount);
        Assert.Equal(group.Name, second.VcaName);

        fader.VolumeDecibels = -6.0;
        Assert.Equal(-6.0, first.Runtime.ChannelStrip.VcaOffsetDecibels);
        Assert.Equal(-6.0, second.Runtime.ChannelStrip.VcaOffsetDecibels);
        Assert.Equal(firstVolume, first.Runtime.Definition.VolumeDecibels);
        Assert.All(main.Tracks.Skip(2), other => Assert.Equal(0.0, other.Runtime.ChannelStrip.VcaOffsetDecibels));

        fader.IsMuted = true;
        Assert.True(second.Runtime.ChannelStrip.IsVcaMuted);
        main.UndoCommand.Execute(null);
        Assert.False(second.Runtime.ChannelStrip.IsVcaMuted);
        main.UndoCommand.Execute(null);
        Assert.Equal(0.0, second.Runtime.ChannelStrip.VcaOffsetDecibels);

        // Zuordnung über das Menü der Spur und Rückgängig.
        fader.VolumeDecibels = -3.0;
        second.VcaMenu[0].Command!.Execute(null);
        Assert.Equal(0.0, second.Runtime.ChannelStrip.VcaOffsetDecibels);
        Assert.Equal("–", second.VcaName);
        main.UndoCommand.Execute(null);
        Assert.Equal(-3.0, second.Runtime.ChannelStrip.VcaOffsetDecibels);

        main.DeleteVcaGroup(group);
        Assert.Empty(main.VcaGroups);
        Assert.Equal(0.0, first.Runtime.ChannelStrip.VcaOffsetDecibels);
        Assert.Equal(Guid.Empty, first.Runtime.Definition.VcaGroupIdentifier);
    }

    [Fact]
    public void Vca_LowersTheRenderedLevelBySameAmount()
    {
        static double Peak(ProjectDocument project)
        {
            AF.Mixer.Engine.Audio.AudioSource rendered = AF.Mixer.Engine.Export.OfflineRenderer.RenderLoop(project, 4.0);
            return rendered.Left.Max(sample => Math.Abs(sample));
        }

        ProjectDocument Build(double vcaDecibels, bool isMuted)
        {
            ProjectDocument project = new() { TempoBeatsPerMinute = 120 };
            project.MasterEffects.Clear();
            VcaGroupDefinition vca = new() { VolumeDecibels = vcaDecibels, IsMuted = isMuted };
            project.VcaGroups.Add(vca);
            TrackDefinition track = new() { Name = "Lead", InstrumentKind = InstrumentKind.MonoSynth, VcaGroupIdentifier = vca.Identifier };
            track.Clips.Add(new MidiClipDefinition { StartBeat = 0, LengthBeats = 8, Notes = [new NoteDefinition { NoteNumber = 60, StartBeat = 0, LengthBeats = 8, Velocity = 0.8 }] });
            project.Tracks.Add(track);
            return project;
        }

        double reference = Peak(Build(0.0, false));
        double lowered = Peak(Build(-12.0, false));
        Assert.InRange(20.0 * Math.Log10(lowered / reference), -12.3, -11.7);
        Assert.True(Peak(Build(0.0, true)) < 1e-6);
    }

    [Fact]
    public void MidiEffects_TransposeIsHeardInTheRenderedAudio()
    {
        static double DetectedFrequency(int transpose)
        {
            ProjectDocument project = new() { TempoBeatsPerMinute = 120 };
            project.MasterEffects.Clear();
            TrackDefinition track = new() { Name = "Lead", InstrumentKind = InstrumentKind.MonoSynth, MidiEffects = new MidiEffectsDefinition { IsEnabled = transpose != 0, TransposeSemitones = transpose } };
            track.Clips.Add(new MidiClipDefinition { StartBeat = 0, LengthBeats = 8, Notes = [new NoteDefinition { NoteNumber = 57, StartBeat = 0, LengthBeats = 8, Velocity = 0.8 }] });
            project.Tracks.Add(track);
            AF.Mixer.Engine.Audio.AudioSource rendered = AF.Mixer.Engine.Export.OfflineRenderer.RenderLoop(project, 4.0);
            return AF.Mixer.Dsp.Analysis.PitchDetector.Detect(rendered.Left.AsSpan(48_000, 4_096), 48_000.0)!.Value.FrequencyHz;
        }

        // Das Standard-Preset des Mono-Synths klingt eine Oktave tiefer; entscheidend ist das Verhältnis.
        double untouched = DetectedFrequency(0);
        Assert.InRange(DetectedFrequency(12) / untouched, 1.98, 2.02);
    }

    [Fact]
    public void Vca_IsSavedWithTheProject()
    {
        ProjectDocument project = new();
        VcaGroupDefinition vca = new() { Name = "Drums", VolumeDecibels = -4.5, IsMuted = true };
        project.VcaGroups.Add(vca);
        project.Tracks.Add(new TrackDefinition { Name = "Kick", VcaGroupIdentifier = vca.Identifier, MidiEffects = new MidiEffectsDefinition { IsEnabled = true, ChordMode = 3, TransposeSemitones = -12 } });
        ProjectDocument loaded = ProjectSerializer.FromJson(ProjectSerializer.ToJson(project));
        Assert.Equal(("Drums", -4.5, true), (loaded.VcaGroups[0].Name, loaded.VcaGroups[0].VolumeDecibels, loaded.VcaGroups[0].IsMuted));
        Assert.Equal(vca.Identifier, loaded.Tracks[0].VcaGroupIdentifier);
        Assert.Equal((true, 3, -12), (loaded.Tracks[0].MidiEffects.IsEnabled, loaded.Tracks[0].MidiEffects.ChordMode, loaded.Tracks[0].MidiEffects.TransposeSemitones));
    }

    [Fact]
    public void BuildUp_InsertsEffectAndAutomationAsOneUndoStep()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        ProjectDocument project = main.PlaybackEngineForPreview!.Project;
        int effectsBefore = project.MasterEffects.Count;
        int lanesBefore = project.MasterAutomation.Count;

        EffectDefinition buildUp = main.InsertBuildUp(32.0, 4)!;
        Assert.Equal(BuildUpEffect.Kind, buildUp.Kind);
        Assert.Equal(effectsBefore + 1, project.MasterEffects.Count);
        if (effectsBefore > 0 && project.MasterEffects[^1].Kind == LimiterEffect.Kind)
        {
            Assert.Equal(project.MasterEffects.Count - 2, project.MasterEffects.IndexOf(buildUp)); // vor dem Limiter
        }

        AutomationLaneDefinition lane = project.MasterAutomation.Single(candidate => candidate.TargetKey == RoutingKeys.EffectParameter(buildUp.Identifier, "amount"));
        Assert.Equal([(16.0, 0.0), (32.0 - (1.0 / 64.0), 100.0), (32.0, 0.0)], lane.Points.Select(point => (point.Beat, point.Value)));
        Assert.Equal(AutomationCurveShape.Curve, lane.Points[0].Shape);

        AF.Mixer.Engine.Automation.ParameterAutomation automation = main.PlaybackEngineForPreview.FindAutomation(RoutingKeys.Master, lane.TargetKey)!;
        Assert.True(automation.IsActive);
        Assert.InRange(automation.Resolve(0.0, 24.0, 0.0), 20.0, 30.0); // Mitte: v = 0,5² · 100
        Assert.Equal(0.0, automation.Resolve(0.0, 33.0, 0.0));
        Assert.Contains(main.Devices!.MasterTarget.Effects, effect => effect.Definition == buildUp);

        // Ein zweiter Build-up nutzt denselben Effekt und dieselbe Spur.
        main.InsertBuildUp(64.0, 8);
        Assert.Equal(effectsBefore + 1, project.MasterEffects.Count);
        Assert.Equal(5, lane.Points.Count); // der Drop-Punkt bei 32 wird zum Anfang des zweiten Build-ups

        main.UndoCommand.Execute(null);
        Assert.Equal(3, lane.Points.Count);
        main.UndoCommand.Execute(null);
        Assert.Equal(effectsBefore, project.MasterEffects.Count);
        Assert.Equal(lanesBefore, project.MasterAutomation.Count);
        Assert.Null(main.PlaybackEngineForPreview.FindAutomation(RoutingKeys.Master, lane.TargetKey));
        main.RedoCommand.Execute(null);
        Assert.Contains(buildUp, project.MasterEffects);
        Assert.Contains(lane, project.MasterAutomation);
    }

    [Fact]
    public void BuildUp_RulerMenuOffersLengthsThatFit()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        Assert.DoesNotContain(main.BuildSectionMenu(0.0), entry => entry.Title == "BuildUp_ToBar");
        MenuEntry submenu = new(main.BuildSectionMenu(16.0).Single(entry => entry.Title == "BuildUp_ToBar"));
        Assert.Equal(["BuildUp_Bars", "BuildUp_Bars"], submenu.ChildTitles); // 2 und 4 Takte passen vor Takt 5
    }

    private static int[] Take(Span<int> notes, int count) => notes[..count].ToArray();

    private sealed record MenuEntry(AF.Mixer.ViewModels.Menus.MenuEntryViewModel Entry)
    {
        public IReadOnlyList<string> ChildTitles => [.. Entry.Children.Select(child => child.Title)];
    }
}
