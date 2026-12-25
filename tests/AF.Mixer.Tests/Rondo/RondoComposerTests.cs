using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Rondo;

/// <summary>Rechner von AF Rondo: Noten, Regeln, Akkorde, Variationen, Speichern, Spiel mit Tasten.</summary>
public sealed class RondoComposerTests
{
    private static readonly RondoContext s_minorContext = new()
    {
        KeyRootPitchClass = 9,
        ScaleSteps = [0, 2, 3, 5, 7, 8, 10],
        Chords = [new RondoChord(0, 9, [0, 3, 7], "Am"), new RondoChord(4, 5, [0, 4, 7], "F")],
    };

    [Fact]
    public void SameInputs_GiveTheSameNotes_AndAnyPrefixMatches()
    {
        RondoPattern pattern = RondoPresets.Find("rain")!.Create();
        pattern.Surprise = 0.7;
        List<RondoNote> whole = RondoComposer.Compose(pattern, s_minorContext, 64);
        Assert.Equal(whole, RondoComposer.Compose(pattern.Clone(), s_minorContext, 64));

        // Kürzerer Clip: dieselben Töne, nur weniger – die Länge ändert nichts am Zufall.
        List<RondoNote> shorter = RondoComposer.Compose(pattern, s_minorContext, 16);
        Assert.Equal(shorter, whole.Take(shorter.Count));
        Assert.Contains(whole, note => note.Omission == RondoOmission.Chance);
    }

    [Fact]
    public void AllPresets_ComposeValidNotes()
    {
        foreach (RondoPreset preset in RondoPresets.All)
        {
            List<NoteDefinition> notes = RondoComposer.ToNotes(RondoComposer.Compose(preset.Create(), s_minorContext, 32), 32);
            Assert.True(notes.Count >= 4, preset.Identifier);
            Assert.All(notes, note =>
            {
                Assert.InRange(note.NoteNumber, 0, 127);
                Assert.InRange(note.StartBeat, 0.0, 32.0);
                Assert.True(note.LengthBeats > 0.0 && note.EndBeat <= 32.0 + 1e-9, preset.Identifier);
                Assert.InRange(note.Velocity, 0.01, 1.0);
            });

            // Gleiche Tonhöhe überlappt sich nie (sonst beendet der alte Ton den neuen).
            foreach (IGrouping<int, NoteDefinition> pitch in notes.GroupBy(note => note.NoteNumber))
            {
                NoteDefinition[] sorted = [.. pitch.OrderBy(note => note.StartBeat)];
                for (int index = 1; index < sorted.Length; index++)
                {
                    Assert.True(sorted[index - 1].EndBeat <= sorted[index].StartBeat + 1e-9, preset.Identifier);
                }
            }
        }
    }

    [Fact]
    public void ChordTones_FollowTheChordOfTheMoment()
    {
        RondoPattern pattern = RondoPresets.Find("clockwork")!.Create();
        foreach (RondoNote note in RondoComposer.Compose(pattern, s_minorContext, 8))
        {
            int[] allowed = note.StepNumber * 0.25 < 4 ? [9, 0, 4] : [5, 9, 0];
            Assert.Contains(note.NoteNumber % 12, allowed);
        }
    }

    [Fact]
    public void ScaleTones_StayInTheKey_AndKeepTheShapeAfterAKeyChange()
    {
        RondoPattern pattern = RondoPresets.Find("canon")!.Create();
        RondoContext major = new() { KeyRootPitchClass = 0, Chords = [new RondoChord(0, 0, [0, 4, 7])] };
        RondoContext minor = new() { KeyRootPitchClass = 9, ScaleSteps = [0, 2, 3, 5, 7, 8, 10], Chords = [new RondoChord(0, 9, [0, 3, 7])] };
        List<RondoNote> inMajor = RondoComposer.Compose(pattern, major, 8);
        List<RondoNote> inMinor = RondoComposer.Compose(pattern, minor, 8);
        Assert.All(inMajor, note => Assert.Contains(note.NoteNumber % 12, (int[])[0, 2, 4, 5, 7, 9, 11]));
        Assert.All(inMinor, note => Assert.Contains(note.NoteNumber % 12, (int[])[9, 11, 0, 2, 4, 5, 7]));

        // Dieselbe Kontur: jeder Schritt geht in beiden Tonarten in dieselbe Richtung.
        Assert.Equal(inMajor.Zip(inMajor.Skip(1), (first, second) => Math.Sign(second.NoteNumber - first.NoteNumber)), inMinor.Zip(inMinor.Skip(1), (first, second) => Math.Sign(second.NoteNumber - first.NoteNumber)));
    }

    [Fact]
    public void Density_RemovesAndAddsNotes()
    {
        RondoPattern pattern = RondoPresets.Find("firefly")!.Create();
        int drawn = RondoComposer.Compose(pattern, s_minorContext, 16).Count;
        Assert.Equal(6 * 4, drawn);
        pattern.Density = 0.1;
        int thin = RondoComposer.Compose(pattern, s_minorContext, 16).Count;
        pattern.Density = 1.0;
        int full = RondoComposer.Compose(pattern, s_minorContext, 16).Count;
        Assert.True(thin < drawn && full > drawn, $"{thin} {drawn} {full}");
    }

    [Fact]
    public void Range_Zero_PlaysOnlyRootNotes()
    {
        RondoPattern pattern = RondoPresets.Find("firefly")!.Create();
        pattern.Range = 0.0;
        Assert.All(RondoComposer.Compose(pattern, s_minorContext, 4), note => Assert.Equal(9, note.NoteNumber % 12));
    }

    [Fact]
    public void Swing_DelaysOnlyEverySecondStep()
    {
        RondoPattern pattern = RondoPresets.Find("clockwork")!.Create();
        pattern.Swing = 1.0;
        foreach (RondoNote note in RondoComposer.Compose(pattern, s_minorContext, 4))
        {
            Assert.Equal((note.StepNumber * 0.25) + (note.StepNumber % 2 == 1 ? 0.125 : 0.0), note.StartBeat, 9);
        }
    }

    [Fact]
    public void AutomatedMacro_ChangesOnlyItsPartOfTheSong()
    {
        RondoPattern pattern = RondoPresets.Find("clockwork")!.Create();
        RondoContext context = new() { AutomatedMacro = (macro, beat) => macro == RondoMacro.Density ? (beat < 8 ? 0.0 : 0.5) : double.NaN };
        List<RondoNote> notes = RondoComposer.Compose(pattern, context, 16);
        Assert.Equal(32, notes.Count(note => note.StartBeat >= 8));
        Assert.True(notes.Count(note => note.StartBeat < 8) < 16);
    }

    [Fact]
    public void Rule_KickPlays_MakesRoom()
    {
        RondoPattern pattern = RondoPresets.Find("clockwork")!.Create();
        pattern.Rules.Add(new RondoRule { Condition = RondoCondition.SourcePlays, Action = RondoAction.Rest, SourceTrackIdentifier = Guid.NewGuid() });
        RondoContext context = new() { RuleSources = [new RondoListenSource([(0.0, 0.05), (2.0, 2.05)])] };
        List<RondoNote> notes = RondoComposer.Compose(pattern, context, 4);
        Assert.Equal([0.0, 2.0], notes.Where(note => note.Omission == RondoOmission.Rule).Select(note => note.StartBeat));
        Assert.Equal(16, notes.Count);
        Assert.Equal(14, RondoComposer.ToNotes(notes, 4).Count);
    }

    [Fact]
    public void Rule_EveryFourthPass_RollsAtTheEnd()
    {
        RondoPattern pattern = RondoPresets.Find("clockwork")!.Create();
        pattern.Rules.Add(new RondoRule { Condition = RondoCondition.EveryNthPass, PassInterval = 4, Action = RondoAction.Roll });
        List<RondoNote> notes = RondoComposer.Compose(pattern, new RondoContext(), 32);
        Assert.All(notes, note => Assert.Equal(note.StartBeat % 16 >= 15 ? 2 : 1, note.Repeats));
    }

    [Fact]
    public void Rules_AfterRestNewChordAndFill()
    {
        RondoPattern pattern = RondoPresets.Find("firefly")!.Create();
        pattern.Rules.Add(new RondoRule { Condition = RondoCondition.AfterRest, Action = RondoAction.OctaveUp });
        Assert.All(RondoComposer.Compose(pattern, s_minorContext, 4), note => Assert.Equal(note.OctaveShift == 1, note.StepNumber is 3 or 6 or 9 or 14));

        pattern.Rules[0] = new RondoRule { Condition = RondoCondition.NewChord, Action = RondoAction.RootNote };
        Assert.Equal([0L, 16L], RondoComposer.Compose(pattern, s_minorContext, 8).Where(note => note.RuleMask != 0).Select(note => note.StepNumber));

        pattern.Rules[0] = new RondoRule { Condition = RondoCondition.EveryNthPass, PassInterval = 2, Action = RondoAction.Fill };
        Assert.Equal(4, RondoComposer.Compose(pattern, s_minorContext, 8).Count(note => note.StartBeat >= 7));
    }

    [Fact]
    public void ListenSource_FindsLongNotesThatStartedEarlier()
    {
        RondoListenSource source = new([(4.0, 4.5), (0.0, 8.0), (10.0, 11.0)]);
        Assert.True(source.Sounds(6.0, 6.25));
        Assert.False(source.Sounds(8.0, 10.0));
        Assert.True(source.Sounds(9.9, 10.1));
        Assert.False(source.Sounds(11.0, 12.0));
        Assert.False(new RondoListenSource([]).Sounds(0, 100));
    }

    [Fact]
    public void Ring_DirectionsRotationAndHiddenSteps()
    {
        RondoRing ring = new() { StepCount = 4, Steps = [new(0.1), new(0.2), new(0.3), new(0.4)] };
        Assert.Equal([0, 1, 2, 3, 0], Enumerable.Range(0, 5).Select(step => ring.IndexAt(step)));
        ring.Direction = RondoDirection.Backward;
        Assert.Equal([3, 2, 1, 0, 3], Enumerable.Range(0, 5).Select(step => ring.IndexAt(step)));
        ring.Direction = RondoDirection.PingPong;
        Assert.Equal([0, 1, 2, 3, 2, 1, 0], Enumerable.Range(0, 7).Select(step => ring.IndexAt(step)));
        ring.Rotate(1);
        Assert.Equal([0.4, 0.1, 0.2, 0.3], ring.Steps.Select(step => step.Value));

        // Kürzer und wieder länger: der vierte Schritt ist noch da.
        ring.StepCount = 3;
        ring.Rotate(1);
        ring.StepCount = 4;
        Assert.Equal([0.2, 0.4, 0.1, 0.3], ring.Steps.Select(step => step.Value));
    }

    [Fact]
    public void Phase_ContinuesThePatternInTheSecondHalf()
    {
        RondoPattern pattern = RondoPresets.Find("eleven")!.Create();
        pattern.Surprise = 0.5;
        RondoContext context = new();
        List<RondoNote> whole = RondoComposer.Compose(pattern, context, 16);
        RondoPattern second = pattern.Clone();
        second.PhaseBeats = 6.0;
        List<RondoNote> tail = RondoComposer.Compose(second, context, 10);
        Assert.Equal(whole.Where(note => note.StepNumber >= 24).Select(note => (note.StepNumber, note.NoteNumber, note.Omission)), tail.Select(note => (note.StepNumber, note.NoteNumber, note.Omission)));
    }

    [Fact]
    public void Motion_GlidesBetweenSteps_AndIsSilentWithoutTarget()
    {
        RondoPattern pattern = RondoPresets.Find("firefly")!.Create();
        Assert.True(double.IsNaN(RondoComposer.MotionAt(pattern, 0)));
        pattern.MotionTarget = "cutoff";
        RondoRing ring = pattern.Ring(RondoRingKind.Motion)!;
        Assert.Equal(ring.StepAt(1).Value, RondoComposer.MotionAt(pattern, 0.45), 9);
        double start = RondoComposer.MotionAt(pattern, 0.25 + 1e-7);
        Assert.Equal(ring.StepAt(0).Value, start, 3);
    }

    [Fact]
    public void Variations_KeepHeldRings_AndDependOnDistance()
    {
        RondoPattern pattern = RondoPresets.Find("firefly")!.Create();
        pattern.Rings[0].IsHeld = true;
        for (int seed = 1; seed < 60; seed++)
        {
            RondoPattern variation = RondoVariations.Create(pattern, 0.9, seed);
            Assert.Equal(pattern.Rings[0].Steps, variation.Rings[0].Steps);
            Assert.NotEqual(pattern.Rings[1].Steps, variation.Rings[1].Steps);
            Assert.True(variation.IsSameAs(RondoVariations.Create(pattern, 0.9, seed)));
        }

        double near = Enumerable.Range(1, 40).Average(seed => changedSteps(pattern, RondoVariations.Create(pattern, 0.1, seed)));
        double far = Enumerable.Range(1, 40).Average(seed => changedSteps(pattern, RondoVariations.Create(pattern, 0.9, seed)));
        Assert.True(near * 2 < far, $"{near} {far}");

        // Schlagzeug: Die Eins der Kick bleibt immer stehen, und kein Ring läuft leer.
        RondoPattern drums = RondoPresets.Find("house")!.Create();
        for (int seed = 1; seed < 60; seed++)
        {
            RondoPattern variation = RondoVariations.Create(drums, 1.0, seed);
            Assert.True(variation.Rings[0].StepAt(0).IsOn);
            Assert.All(variation.Rings, ring => Assert.Contains(ring.Steps, step => step.IsOn));
        }
    }

    private static int changedSteps(RondoPattern first, RondoPattern second)
        => first.Rings.Zip(second.Rings).Sum(pair => pair.First.Steps.Zip(pair.Second.Steps).Count(steps => steps.First != steps.Second));

    [Fact]
    public void Tree_BranchesReturnsAndStaysSmall()
    {
        RondoContent content = new() { Pattern = RondoPresets.Find("firefly")!.Create() };
        RondoPattern first = content.Pattern.Clone();
        content.Branch(RondoPresets.Find("eleven")!.Create());
        content.Pattern.Density = 0.9;
        Assert.True(content.ReturnTo(1));
        Assert.True(content.Pattern.IsSameAs(first));
        Assert.True(content.ReturnTo(2));
        Assert.Equal(0.9, content.Pattern.Density); // Änderungen am Stand bleiben erhalten
        Assert.False(content.ReturnTo(99));

        RondoContent copy = content.Clone();
        copy.Pattern.Density = 0.1;
        copy.KeepCurrent();
        Assert.Equal(0.9, content.Tree[1].Pattern.Density); // „Rückgängig“-Kopien beeinflussen sich nicht

        for (int index = 0; index < 60; index++)
        {
            content.Branch(RondoVariations.Create(content.Pattern, 0.5, index));
        }

        Assert.Equal(RondoContent.MaximumNodeCount, content.Tree.Count);
        Assert.Contains(content.Tree, node => node.Number == content.CurrentNodeNumber);
        HashSet<int> numbers = [.. content.Tree.Select(node => node.Number)];
        Assert.All(content.Tree, node => Assert.True(node.ParentNumber == RondoTreeNode.NoParent || numbers.Contains(node.ParentNumber)));
    }

    [Fact]
    public void Project_KeepsTheWholePattern()
    {
        RondoContent content = new() { Pattern = RondoPresets.Find("rain")!.Create() };
        content.Pattern.Rules.Add(new RondoRule { Condition = RondoCondition.SourcePlays, SourceTrackIdentifier = Guid.NewGuid(), SourceNoteNumber = 36, Action = RondoAction.Rest });
        content.Pattern.Rings[0].SetStep(2, new RondoStep(1.0, 0.25, 3));
        content.Pattern.Progression = [1, 6, 3, 7];
        content.Branch(RondoPresets.Find("house")!.Create());
        ProjectDocument project = new() { Tracks = [new TrackDefinition { LiveRondo = content.Pattern.Clone(), Clips = [new MidiClipDefinition { LengthBeats = 16, Rondo = content }, new MidiClipDefinition { LengthBeats = 4 }] }] };
        string json = ProjectSerializer.ToJson(project);
        ProjectDocument loaded = ProjectSerializer.FromJson(json);
        Assert.True(content.IsSameAs(loaded.Tracks[0].Clips[0].Rondo!));
        Assert.True(content.Tree[0].Pattern.IsSameAs(loaded.Tracks[0].Clips[0].Rondo!.Tree[0].Pattern));
        Assert.True(loaded.Tracks[0].LiveRondo!.IsSameAs(content.Pattern));
        Assert.Null(loaded.Tracks[0].Clips[1].Rondo);
        Assert.DoesNotContain("\"Rondo\":null", json.Replace(" ", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
    }

    [Fact]
    public void LivePlayer_PlaysHeldKeysAndStopsThem()
    {
        ProjectDocument project = new() { KeyRootPitchClass = 0 };
        LiveSequence sequence = PlaybackEngine.CreateLiveSequence(RondoPresets.Find("clockwork")!.Create(), project);
        LiveSequencePlayer player = new();
        MidiEvent[] output = new MidiEvent[256];
        Assert.False(player.IsActive);
        player.Press(62);

        // D allein in C-Dur: d-Moll.
        HashSet<int> pitchClasses = [];
        Dictionary<int, int> sounding = [];
        void run(int blockCount)
        {
            for (int block = 0; block < blockCount; block++)
            {
                int count = player.Process(sequence, 256, 24_000, 0, isPlaying: false, output);
                int lastOffset = 0;
                foreach (MidiEvent midiEvent in output.AsSpan(0, count))
                {
                    Assert.InRange(midiEvent.SampleOffset, lastOffset, 255);
                    lastOffset = midiEvent.SampleOffset;
                    if (midiEvent.EventType == MidiEventType.NoteOn)
                    {
                        pitchClasses.Add(midiEvent.NoteNumber % 12);
                        sounding[midiEvent.NoteNumber] = sounding.GetValueOrDefault(midiEvent.NoteNumber) + 1;
                    }
                    else
                    {
                        sounding[midiEvent.NoteNumber] = sounding.GetValueOrDefault(midiEvent.NoteNumber) - 1;
                    }

                    Assert.InRange(sounding[midiEvent.NoteNumber], 0, 1);
                }
            }
        }

        run(800);
        Assert.Equal([2, 5, 9], (int[])[.. pitchClasses.Order()]);
        player.Press(65);
        player.Press(69);
        player.Release(62);
        pitchClasses.Clear();
        run(800);
        Assert.Equal([5, 9], (int[])[.. pitchClasses.Order()]);
        player.Release(65);
        player.Release(69);
        run(2);
        Assert.False(player.IsActive);
        Assert.All(sounding.Values, count => Assert.Equal(0, count));
    }
}
