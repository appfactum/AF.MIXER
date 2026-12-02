using System.Globalization;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Engine.Export;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Devices;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Karten Humanizer und Groove, Strumming in der Akkord-Karte und die Bilder der MIDI-Effekte.</summary>
public sealed class MidiTimingCardsTests
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    [Fact]
    public void Humanizer_CardIsUndoableAndReachesTheEngine()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = main.Tracks.First(candidate => candidate.IsInstrumentTrack);
        HumanizerViewModel card = main.Devices!.TargetFor(track)!.Humanizer!;
        Assert.False(card.IsEnabled);
        Assert.False(track.Runtime.InstrumentNode.MidiTimingSettings.IsActive);

        card.TimingMilliseconds = 25;
        Assert.True(card.IsEnabled); // erster Eingriff schaltet ein
        Assert.Equal(25.0, track.Runtime.InstrumentNode.MidiTimingSettings.HumanizeTimingMilliseconds);
        Assert.True(track.Runtime.InstrumentNode.MidiTimingSettings.IsHumanizerEnabled);
        card.VelocityPercent = 60;
        Assert.Equal(0.6, track.Runtime.InstrumentNode.MidiTimingSettings.HumanizeVelocity, 6);

        main.UndoCommand.Execute(null);
        main.UndoCommand.Execute(null);
        Assert.False(card.IsEnabled);
        Assert.False(track.Runtime.InstrumentNode.MidiTimingSettings.IsActive);
    }

    [Fact]
    public void Groove_CardIsUndoableAndReachesTheEngine()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = main.Tracks.First(candidate => candidate.IsInstrumentTrack);
        GrooveViewModel card = main.Devices!.TargetFor(track)!.Groove!;
        card.TemplateMenu[(int)GrooveTemplate.Shuffle].Command!.Execute(null);
        Assert.True(card.IsEnabled);
        Assert.Equal(GrooveTemplate.Shuffle, track.Runtime.InstrumentNode.MidiTimingSettings.Groove);
        Assert.Equal("Groove_TemplateShuffle", card.TemplateText);
        card.AmountPercent = 80;
        Assert.Equal(0.8, track.Runtime.InstrumentNode.MidiTimingSettings.GrooveAmount, 6);

        main.UndoCommand.Execute(null);
        main.UndoCommand.Execute(null);
        Assert.False(track.Runtime.InstrumentNode.MidiTimingSettings.IsGrooveEnabled);
    }

    [Fact]
    public void Strum_BelongsToTheChordCard_AndNeedsItSwitchedOn()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = main.Tracks.First(candidate => candidate.IsInstrumentTrack);
        MidiEffectsViewModel card = main.Devices!.TargetFor(track)!.MidiEffects!;
        Assert.Equal("MidiFx_StrumOff", card.StrumText);

        card.StrumMilliseconds = 30;
        Assert.True(card.IsEnabled);
        Assert.Equal(30.0, track.Runtime.InstrumentNode.MidiTimingSettings.StrumMilliseconds);
        card.StrumDirectionMenu[(int)StrumDirection.Down].Command!.Execute(null);
        Assert.Equal(StrumDirection.Down, track.Runtime.InstrumentNode.MidiTimingSettings.Strum);

        card.IsEnabled = false;
        Assert.Equal(0.0, track.Runtime.InstrumentNode.MidiTimingSettings.StrumMilliseconds);
        card.IsEnabled = true;
        card.ResetCommand.Execute(null);
        Assert.Equal(0.0, track.Runtime.Definition.MidiEffects.StrumMilliseconds);
    }

    [Fact]
    public void Settings_AreSavedWithTheProject_AndOldProjectsLoadNeutral()
    {
        ProjectDocument project = new();
        project.Tracks.Add(new TrackDefinition
        {
            Name = "Keys",
            Humanizer = new HumanizerDefinition { IsEnabled = true, TimingMilliseconds = 18, Velocity = 0.4, Length = 0.1 },
            Groove = new GrooveDefinition { IsEnabled = true, Template = 4, Amount = 0.7, Accent = 0.3 },
            MidiEffects = new MidiEffectsDefinition { IsEnabled = true, StrumMilliseconds = 22, StrumDirection = 2 },
        });
        ProjectDocument loaded = ProjectSerializer.FromJson(ProjectSerializer.ToJson(project));
        MidiTimingSettings settings = PlaybackEngine.ToMidiTimingSettings(loaded.Tracks[0]);
        Assert.Equal((true, 18.0, 0.4, 0.1), (settings.IsHumanizerEnabled, settings.HumanizeTimingMilliseconds, settings.HumanizeVelocity, settings.HumanizeLength));
        Assert.Equal((true, GrooveTemplate.Funk, 0.7, 0.3), (settings.IsGrooveEnabled, settings.Groove, settings.GrooveAmount, settings.GrooveAccent));
        Assert.Equal((22.0, StrumDirection.Alternate), (settings.StrumMilliseconds, settings.Strum));

        // Eine Spur ohne diese Angaben (ältere Projekte) bleibt unverändert.
        Assert.False(PlaybackEngine.ToMidiTimingSettings(new TrackDefinition()).IsActive);
        Assert.False(PlaybackEngine.ToMidiTimingSettings(new TrackDefinition { Humanizer = null!, Groove = null!, MidiEffects = null! }).IsActive);
    }

    [Fact]
    public void Displays_ShowAnExampleWhenIdle_AndWhatIsPlayedWhenLive()
    {
        MidiEffectSettings chord = MidiEffectSettings.Disabled with { IsEnabled = true, Chord = MidiChordMode.Major, VelocityMaximum = 1.0, VelocityRandom = 0.4 };
        DisplayScene idle = MidiDisplays.Chord(chord, 30.0, StrumDirection.Up, -1, [], 0.0, 0.0, German);
        Assert.Contains(idle.Labels, label => label.Text == "C4 E4 G4");
        Assert.Contains(idle.Labels, label => label.Text.StartsWith("30 ms", StringComparison.Ordinal));
        DisplayScene live = MidiDisplays.Chord(chord, 0.0, StrumDirection.Up, 62, [62, 66, 69], 0.5, 0.7, German);
        Assert.Contains(live.Labels, label => label.Text == "D4 F♯4 A4");
        Assert.Contains(live.Labels, label => label.Text == "gleichzeitig");
        Assert.Contains(live.Shapes, shape => shape.Ink == DisplayInk.Accent);
        Assert.DoesNotContain(idle.Shapes, shape => shape.Ink == DisplayInk.Accent);

        DisplayScene arpeggiator = MidiDisplays.Arpeggiator([60, 64, 67, 72], 2, 0.5, "1/16", false, German);
        Assert.Contains(arpeggiator.Labels, label => label.Text == "G4");
        Assert.Contains(arpeggiator.Labels, label => label.Text == "1/16");
        Assert.Contains(MidiDisplays.Arpeggiator([], -1, 0.5, "1/16", false, German).Labels, label => label.Text == "Akkord halten");

        TimedNote[] notes = [new(2, -1, 12f, 0f, 0f, 0.8f, 0.9f), new(1, -1, 4f, 0f, 0f, 0.8f, 0.7f)];
        DisplayScene humanizer = MidiDisplays.Humanizer(20.0, 0.5, 0.2, notes, true, German);
        Assert.Equal(1, humanizer.Shapes.Count(shape => shape.Ink == DisplayInk.Primary));
        Assert.True(MidiDisplays.Humanizer(20.0, 0.5, 0.2, [], true, German).Shapes.Count > humanizer.Shapes.Count);

        DisplayScene groove = MidiDisplays.Groove(GrooveTemplate.Swing8, 1.0, 1.0, 6, true, German);
        Assert.Equal(["1", "2", "3", "4"], groove.Labels.Select(label => label.Text));
        Assert.Contains(groove.Shapes, shape => shape.Ink == DisplayInk.Accent);
        Assert.DoesNotContain(MidiDisplays.Groove(GrooveTemplate.Swing8, 1.0, 1.0, -1, true, German).Shapes, shape => shape.Ink == DisplayInk.Accent);
        Assert.All(new[] { idle, live, arpeggiator, humanizer, groove }, scene => Assert.False(string.IsNullOrWhiteSpace(scene.Description)));
    }

    [Fact]
    public void Cards_BuildTheirDisplays_AndFollowWhatIsPlayed()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = main.Tracks.First(candidate => candidate.IsInstrumentTrack);
        DeviceTargetViewModel target = main.Devices!.TargetFor(track)!;
        target.RefreshMidiDisplays();
        Assert.NotEmpty(target.MidiEffects!.DisplayScene.Shapes);
        Assert.NotEmpty(target.Humanizer!.DisplayScene.Shapes);
        Assert.NotEmpty(target.Groove!.DisplayScene.Shapes);
        Assert.NotEmpty(target.Arpeggiator!.DisplayScene.Shapes);

        // Ohne Änderung bleibt dasselbe Bild stehen (kein Neuzeichnen pro Bild).
        DisplayScene before = target.Humanizer.DisplayScene;
        target.RefreshMidiDisplays();
        Assert.Same(before, target.Humanizer.DisplayScene);

        // Eine Einstellung ändert das Bild sofort.
        DisplayScene chordBefore = target.MidiEffects.DisplayScene;
        target.MidiEffects.ChordMenu[(int)MidiChordMode.Minor].Command!.Execute(null);
        Assert.NotSame(chordBefore, target.MidiEffects.DisplayScene);
        Assert.Contains(target.MidiEffects.DisplayScene.Labels, label => label.Text == "C4 D♯4 G4");

        // Gespielte Töne erscheinen im Humanizer-Bild.
        target.Humanizer.IsEnabled = true;
        MidiTimingProcessor state = track.Runtime.InstrumentNode.MidiTimingState;
        state.Process([new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f)], 256, track.Runtime.InstrumentNode.MidiTimingSettings, 48_000.0, 24_000.0, 0.0, true, new MidiEvent[8]);
        DisplayScene humanizerBefore = target.Humanizer.DisplayScene;
        target.RefreshMidiDisplays();
        Assert.NotSame(humanizerBefore, target.Humanizer.DisplayScene);
        Assert.Contains(target.Humanizer.DisplayScene.Shapes, shape => shape.Ink == DisplayInk.Primary);
    }

    [Fact]
    public void Strum_IsAudibleInARender()
    {
        // Derselbe Akkord, einmal gleichzeitig und einmal angeschlagen: der Anfang des Klangs unterscheidet sich.
        static float[] Render(double strumMilliseconds)
        {
            ProjectDocument project = new() { TempoBeatsPerMinute = 120 };
            TrackDefinition track = new()
            {
                Name = "Keys",
                InstrumentKind = InstrumentKind.Keys,
                MidiEffects = new MidiEffectsDefinition { IsEnabled = true, ChordMode = 1, StrumMilliseconds = strumMilliseconds },
            };
            track.Clips.Add(new MidiClipDefinition { StartBeat = 0, LengthBeats = 4, Notes = [new NoteDefinition { StartBeat = 0, LengthBeats = 2, NoteNumber = 60, Velocity = 0.8 }] });
            project.Tracks.Add(track);
            return [.. OfflineRenderer.RenderLoop(project, 2.0, 24_000).Left];
        }

        float[] together = Render(0.0);
        float[] strummed = Render(60.0);
        double difference = 0.0;
        for (int frame = 0; frame < Math.Min(together.Length, strummed.Length); frame++)
        {
            difference += Math.Abs(together[frame] - strummed[frame]);
        }

        Assert.True(difference > 1.0, $"Unterschied {difference:0.000}");
        Assert.Contains(strummed, sample => Math.Abs(sample) > 0.01f);
    }
}
