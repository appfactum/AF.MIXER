using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Examples;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.Tests.Examples;

public sealed class ExampleProjectTests
{
    [Fact]
    public void AllExamples_AreCompleteSongs()
    {
        Assert.Equal(25, ExampleProjects.All.Count);
        foreach (ExampleProjectInfo info in ExampleProjects.All)
        {
            ProjectDocument project = ExampleProjects.Create(info.Kind, key => key);
            Assert.Equal(info.TitleKey, project.Name);
            Assert.True(project.Tracks.Count >= 5, $"{info.Kind}: {project.Tracks.Count} tracks");
            Assert.True(project.Sections.Count >= 5, $"{info.Kind}: sections");
            Assert.True(project.ReturnBuses.Count == 2 && project.MasterEffects.Any(effect => effect.Kind == "limiter"), $"{info.Kind}: mixer");
            double seconds = project.CalculateLengthInBeats() * 60.0 / project.TempoBeatsPerMinute;
            Assert.True(seconds is > 60 and < 150, $"{info.Kind}: {seconds:F0} s");
            foreach (TrackDefinition track in project.Tracks)
            {
                // Ein Bus von AF Pads als eigener Mixer-Kanal hat keine Noten: Er spielt den Bus des Kits.
                Assert.True(track.Clips.Sum(clip => clip.Notes.Count) > 0 || track.InstrumentBusSource.Length > 0, $"{info.Kind}/{track.Name} has no notes");
                Assert.Equal(project.ReturnBuses.Count, track.SendLevels.Count);
                Assert.True(track.AccompanistPart.Length == 0, $"{info.Kind}/{track.Name} is an accompanist track");
                Assert.All(track.Clips.SelectMany(clip => clip.Notes.Select(note => (clip, note))), pair => Assert.True(pair.note.StartBeat >= 0 && pair.note.StartBeat < pair.clip.LengthBeats));
            }

            // AF GMSynth klingt überall gleich: mitgelieferte Klangbank statt Windows-Klangsatz.
            Assert.Equal([GeneralMidiSettings.BuiltInBank], project.GeneralMidi.BankPaths);

            string json = ProjectSerializer.ToJson(project);
            Assert.Equal(project.Tracks.Count, ProjectSerializer.FromJson(json).Tracks.Count);
        }
    }

    [Fact]
    public void Examples_ShowDifferentFeatures()
    {
        ProjectDocument pop = ExampleProjects.Create(ExampleProjectKind.Pop, key => key);
        Assert.Contains(pop.MasterAutomation, lane => lane.TargetKey == RoutingKeys.Volume && lane.Points.Count >= 2);

        ProjectDocument electronic = ExampleProjects.Create(ExampleProjectKind.Electronic, key => key);
        Assert.Contains(electronic.Tracks, track => track.Arpeggiator.IsEnabled);
        Assert.Contains(electronic.Tracks, track => track.Modulators.Any(modulator => modulator.Targets.Any(target => target.TargetKey == RoutingKeys.InstrumentMacro("cutoff"))));
        Assert.Contains(electronic.Tracks, track => track.Effects.Any(effect => effect.SidechainSourceIdentifier != Guid.Empty));
        Assert.Contains(electronic.Tracks, track => track.AutomationLanes.Any(lane => lane.TargetKey.StartsWith("fx:", StringComparison.Ordinal)));

        ProjectDocument loFi = ExampleProjects.Create(ExampleProjectKind.LoFi, key => key);
        Assert.Contains(loFi.Tracks, track => track.Effects.Count >= 3);

        ProjectDocument jazz = ExampleProjects.Create(ExampleProjectKind.Jazz, key => key);
        Assert.Contains(jazz.Tracks, track => track.InstrumentKind == InstrumentKind.Organ);

        // Kein durchlaufendes Ride: Das Hi-Hat-Pedal trägt den Swing auf 2 und 4.
        TrackDefinition jazzDrums = jazz.Tracks.Single(track => track.InstrumentKind == InstrumentKind.Pads);
        Assert.DoesNotContain(AllNotes(jazzDrums), note => note.NoteNumber == 51);
        Assert.True(AllNotes(jazzDrums).Count(note => note.NoteNumber == 44 && note.Velocity > 0.7) >= 2 * 40);
    }

    /// <summary>
    /// Produktion: Jede Spur jedes Beispiels hat eine Effektkette, die Summe eine Mastering-Kette mit dem Limiter am Ende,
    /// alle Reglerwerte liegen in ihrem Bereich, und jede Automation zeigt auf ein Ziel, das es gibt.
    /// </summary>
    [Fact]
    public void AllExamples_AreProducedWithEffects()
    {
        foreach (ExampleProjectInfo info in ExampleProjects.All)
        {
            ProjectDocument project = ExampleProjects.Create(info.Kind, key => key);
            Assert.All(project.Tracks, track => Assert.True(track.Effects.Count >= 1, $"{info.Kind}/{track.Name}"));
            Assert.True(project.Tracks.SelectMany(track => track.Effects).Select(effect => effect.Kind).Distinct().Count() >= 5, $"{info.Kind}: variety");
            Assert.Equal("limiter", project.MasterEffects[^1].Kind);
            Assert.Contains(project.MasterEffects, effect => effect.Kind == "multiband");

            List<EffectDefinition> effects = [.. project.MasterEffects, .. project.ReturnBuses.SelectMany(bus => bus.Effects), .. project.Tracks.SelectMany(track => track.Effects)];
            foreach (EffectDefinition effect in effects)
            {
                IReadOnlyList<EffectParameterInfo> known = EffectCatalog.Kinds.Single(kind => kind.Identifier == effect.Kind).ResolveParameters();
                foreach ((string name, double value) in effect.Parameters)
                {
                    EffectParameterInfo parameter = known.Single(candidate => candidate.Identifier == name);
                    Assert.True(value >= parameter.Minimum && value <= parameter.Maximum, $"{info.Kind}/{effect.Kind}.{name} = {value}");
                }
            }

            HashSet<string> targets = [.. effects.SelectMany(effect => EffectCatalog.Kinds.Single(kind => kind.Identifier == effect.Kind).ResolveParameters().Select(parameter => RoutingKeys.EffectParameter(effect.Identifier, parameter.Identifier)))];
            foreach (AutomationLaneDefinition lane in project.MasterAutomation.Concat(project.Tracks.SelectMany(track => track.AutomationLanes)))
            {
                Assert.Equal(lane.Points.Select(point => point.Beat).Order(), lane.Points.Select(point => point.Beat));
                Assert.True(!lane.TargetKey.StartsWith("fx:", StringComparison.Ordinal) || targets.Contains(lane.TargetKey), $"{info.Kind}: {lane.TargetKey}");
            }
        }
    }

    [Fact]
    public void EightiesExamples_ShowTheNewInstrumentsAndFeatures()
    {
        // Synthpop: eigenes Kit mit Gated Reverb auf eigenem Mixer-Kanal, Tom-Fahrten mit Tonhöhen-Locks,
        // Akkord-MIDI-Effekt, ein Riff in Intro, Zwischenspiel und Schluss, VCA-Gruppe, höchstens sechs Instrumente.
        ProjectDocument synthPop = ExampleProjects.Create(ExampleProjectKind.SynthPop, key => key);
        TrackDefinition drumMachine = synthPop.Tracks.Single(track => track.InstrumentKind == InstrumentKind.Pads);
        PadsParameters kit = PadsSerializer.TryDecode(drumMachine.InstrumentData)!;
        Assert.Equal([ReverbEffect.Kind, GateEffect.Kind], kit.Buses[0].Effects.Select(effect => effect.Kind));
        Assert.True(kit.Buses[0].IsSeparateOutput);
        Assert.Equal(0, PadSamples.Prepare(kit).MissingFileCount);
        TrackDefinition? channel = PadsBusChannels.FindChannel(synthPop, drumMachine, 0);
        Assert.NotNull(channel);
        Assert.Equal(synthPop.Tracks.IndexOf(drumMachine) + 1, synthPop.Tracks.IndexOf(channel!));
        Assert.Contains(AllNotes(drumMachine), note => note.Locks?.Pitch is not null);
        Assert.Contains(AllNotes(drumMachine), note => note.Locks?.Articulation == NoteArticulation.Flam);
        Assert.Contains(synthPop.Tracks, track => track.InstrumentKind == InstrumentKind.Poly && track.MidiEffects is { IsEnabled: true, ChordMode: 6 });
        TrackDefinition riff = synthPop.Tracks.Single(track => track.Name == "Example_Track_Riff");
        Assert.Equal(["intro", "breakdown", "outro"], riff.Clips.Select(clip => synthPop.Sections.First(section => Math.Abs(section.StartBeat - clip.StartBeat) < 1e-6).KindKey));
        Assert.True(synthPop.Tracks.Count(track => track.InstrumentKind != InstrumentKind.Audio) <= 6);
        VcaGroupDefinition vca = Assert.Single(synthPop.VcaGroups);
        Assert.Equal(3, synthPop.Tracks.Count(track => track.VcaGroupIdentifier == vca.Identifier));

        // New Wave: Werks-Kit, Flams und Drags, 2/4-Takt vor jedem Refrain, Phaser.
        ProjectDocument newWave = ExampleProjects.Create(ExampleProjectKind.NewWave, key => key);
        TrackDefinition drums = newWave.Tracks.Single(track => track.InstrumentKind == InstrumentKind.Pads);
        Assert.Equal("pads.acoustic-rock-room", drums.PresetIdentifier);
        Assert.Contains(AllNotes(drums), note => note.Locks?.Articulation == NoteArticulation.Drag);
        Assert.Equal(2, newWave.TimeSignatureChanges.Count(change => change.Numerator == 2));
        Assert.Equal(2, newWave.TimeSignatureChanges.Count(change => change.Numerator == 4));
        MeterMap meter = MeterMap.FromProject(newWave);
        int shortBar = newWave.TimeSignatureChanges.First(change => change.Numerator == 2).Bar;
        Assert.Equal(meter.BarStartBeat(shortBar) + 2.0, meter.BarStartBeat(shortBar + 1), 6);
        Assert.Contains(newWave.Tracks, track => track.Effects.Any(effect => effect.Kind == "phaser"));

        // Ballade: E-Piano des DX7, Faltungshall, Ritardando, Rückung des letzten Refrains um einen Halbton.
        ProjectDocument ballad = ExampleProjects.Create(ExampleProjectKind.Ballad, key => key);
        Assert.Contains(ballad.Tracks, track => track.PresetIdentifier == "dx7rom.e-piano-1");
        Assert.Equal(ConvolutionReverbEffect.Kind, ballad.ReturnBuses[0].Effects[0].Kind);
        Assert.Contains(ballad.TempoChanges, change => change.IsRamp && change.BeatsPerMinute < 80);
        TrackDefinition melody = ballad.Tracks.Single(track => track.Name == "Example_Track_Melody");
        int[] firstChorus = [.. NotesIn(melody, ballad.Sections[2])];
        int[] lastChorus = [.. NotesIn(melody, ballad.Sections[6])];
        Assert.Equal(firstChorus.Select(note => note + 1), lastChorus);

        // TV-Thema: pausenloser Sechzehntel-Sequenzbass, Gated-Reverb-Kit, Sync-Lead mit Echo, Stabs mit Akkord-MIDI-Effekt.
        ProjectDocument tvTheme = ExampleProjects.Create(ExampleProjectKind.TvTheme, key => key);
        Assert.Equal(122.0, tvTheme.TempoBeatsPerMinute);
        Assert.True(tvTheme.KeyIsMinor && tvTheme.KeyRootPitchClass == 5);
        TrackDefinition sequenceBass = tvTheme.Tracks.Single(track => track.Name == "Example_Track_Bass");
        SongSection themeA = tvTheme.Sections[1];
        Assert.Equal(16 * 8, sequenceBass.Clips.SelectMany(clip => clip.Notes.Select(note => clip.StartBeat + note.StartBeat)).Count(beat => beat >= themeA.StartBeat && beat < themeA.StartBeat + themeA.LengthBeats));
        PadsParameters tvKit = PadsSerializer.TryDecode(tvTheme.Tracks.Single(track => track.InstrumentKind == InstrumentKind.Pads).InstrumentData)!;
        Assert.Equal([ReverbEffect.Kind, GateEffect.Kind], tvKit.Buses[0].Effects.Select(effect => effect.Kind));
        Assert.Contains(tvTheme.Tracks, track => track.Name == "Example_Track_Lead" && track.Effects.Any(effect => effect.Kind == "delay"));
        Assert.Contains(tvTheme.Tracks, track => track.MidiEffects is { IsEnabled: true, ChordMode: 6 });

        // Hi-NRG: Kick auf jedem Viertel, Orchester-Hits als Dreiklänge, Rückung des letzten Refrains um einen Ganzton.
        ProjectDocument hiNrg = ExampleProjects.Create(ExampleProjectKind.HiNrg, key => key);
        Assert.Equal(130.0, hiNrg.TempoBeatsPerMinute);
        TrackDefinition hiNrgLead = hiNrg.Tracks.Single(track => track.Name == "Example_Track_Lead");
        int[] secondChorus = [.. TopNotesIn(hiNrgLead, hiNrg.Sections[6])];
        int[] finalChorus = [.. TopNotesIn(hiNrgLead, hiNrg.Sections[8])];
        Assert.Equal(secondChorus.Select(note => note + 2), finalChorus);
        TrackDefinition hiNrgDrums = hiNrg.Tracks.Single(track => track.InstrumentKind == InstrumentKind.Pads);
        SongSection verseSection = hiNrg.Sections[1];
        Assert.Equal(4 * 8, hiNrgDrums.Clips.SelectMany(clip => clip.Notes.Where(note => note.NoteNumber == 36).Select(note => clip.StartBeat + note.StartBeat))
            .Count(beat => beat >= verseSection.StartBeat && beat < verseSection.StartBeat + verseSection.LengthBeats));
        Assert.Contains(hiNrg.Tracks, track => track.PresetIdentifier == "dx7rom.orchestra");

        // Synth-Instrumental: sparsam (höchstens sechs Spuren), Staccato-Lead mit kurzen Tönen, Marimba allein in der Bridge.
        ProjectDocument instrumental = ExampleProjects.Create(ExampleProjectKind.SynthInstrumental, key => key);
        Assert.InRange(instrumental.Tracks.Count, 5, 6);
        TrackDefinition staccato = instrumental.Tracks.Single(track => track.Name == "Example_Track_Lead");
        Assert.True(AllNotes(staccato).Count(note => note.LengthBeats <= 0.3) > AllNotes(staccato).Count() / 2);
        SongSection bridge = instrumental.Sections.Single(section => section.KindKey == "bridge");
        Assert.Empty(NotesIn(staccato, bridge));
        Assert.NotEmpty(NotesIn(instrumental.Tracks.Single(track => track.Name == "Example_Track_Marimba"), bridge));

        // Nacht-Pop: Chor ruft nur in Refrain und Schluss, Stimme mit Vierteltriolen, Clavinet-Riff.
        ProjectDocument nightPop = ExampleProjects.Create(ExampleProjectKind.NightPop, key => key);
        TrackDefinition chant = nightPop.Tracks.Single(track => track.Name == "Example_Track_Choir");
        Assert.Empty(NotesIn(chant, nightPop.Sections[1]));
        Assert.NotEmpty(NotesIn(chant, nightPop.Sections[3]));
        Assert.Contains(AllNotes(nightPop.Tracks.Single(track => track.Name == "Example_Track_Lead")), note => Math.Abs(note.LengthBeats - (0.667 * 0.96)) < 1e-6);
        Assert.Contains(nightPop.Tracks, track => track.PresetIdentifier == "keys.muted-clav");

        // Industrial: Shuffle über den Swing der Clips, Werks-Kit mit Klang auf allen benutzten Pads, einstimmige Linien.
        ProjectDocument industrial = ExampleProjects.Create(ExampleProjectKind.Industrial, key => key);
        Assert.All(industrial.Tracks.SelectMany(track => track.Clips), clip => Assert.Equal(67.0, clip.SwingPercent));
        TrackDefinition industrialDrums = industrial.Tracks.Single(track => track.InstrumentKind == InstrumentKind.Pads);
        PadsParameters industrialKit = PadsKits.FindByIdentifier(industrialDrums.PresetIdentifier)!.CreateParameters();
        Assert.All(AllNotes(industrialDrums).Select(note => note.NoteNumber).Distinct(), note => Assert.True(industrialKit.Pads[note - PadsParameters.FirstNote].HasSound, $"pad {note}"));
        Assert.True(industrial.Tracks.Count(track => track.InstrumentKind == InstrumentKind.MonoSynth) >= 3);

        // Zugvögel: fünf Schwärme, einer wächst von 3 auf 64 Stimmen, Spannung vor jedem Refrain, Schluss in E-Dur.
        ProjectDocument migration = ExampleProjects.Create(ExampleProjectKind.Migration, key => key);
        Assert.Equal(5, migration.Tracks.Count(track => track.InstrumentKind == InstrumentKind.Swarm));
        TrackDefinition flock = migration.Tracks.Single(track => track.Name == "Example_Track_Swarm");
        AutomationLaneDefinition voices = flock.AutomationLanes.Single(lane => lane.TargetKey == RoutingKeys.InstrumentMacro("voices"));
        Assert.Equal((3.0, 64.0), (voices.Points.Min(point => point.Value), voices.Points.Max(point => point.Value)));
        AutomationLaneDefinition tension = migration.Tracks.Single(track => track.Name == "Example_Track_Choir").AutomationLanes.Single();
        foreach (SongSection section in migration.Sections.Where(section => section.KindKey == "chorus"))
        {
            Assert.Contains(tension.Points, point => point.Value >= 75.0 && point.Beat < section.StartBeat && point.Beat > section.StartBeat - 4.0);
            Assert.Equal(0.0, tension.Points.Last(point => point.Beat < section.StartBeat).Value);
        }

        Assert.Contains(NotesIn(flock, migration.Sections[^1]), note => note % 12 == 8);
    }

    private static IEnumerable<NoteDefinition> AllNotes(TrackDefinition track) => track.Clips.SelectMany(clip => clip.Notes);

    // Melodie eines Abschnitts: der oberste Ton jedes Akkords.
    private static IEnumerable<int> TopNotesIn(TrackDefinition track, SongSection section)
        => track.Clips.Where(clip => Math.Abs(clip.StartBeat - section.StartBeat) < 1e-6).SelectMany(clip => clip.Notes)
            .GroupBy(note => note.StartBeat).OrderBy(chord => chord.Key).Select(chord => chord.Max(note => note.NoteNumber));

    private static IEnumerable<int> NotesIn(TrackDefinition track, SongSection section)
        => track.Clips.Where(clip => Math.Abs(clip.StartBeat - section.StartBeat) < 1e-6).SelectMany(clip => clip.Notes).OrderBy(note => note.StartBeat).Select(note => note.NoteNumber);

    [Fact]
    public void AllExamplesAndTheDemo_UseExistingSoundsAndAfPadsKits()
    {
        List<(string Name, ProjectDocument Project)> projects = [("Showcase", DemoProjectFactory.CreateInstrumentShowcase())];
        projects.AddRange(ExampleProjects.All.Select(info => (info.Kind.ToString(), ExampleProjects.Create(info.Kind, key => key))));
        foreach ((string name, ProjectDocument project) in projects)
        {
            // Abwechslung: jedes Beispiel nutzt mindestens drei verschiedene Instrumente.
            Assert.True(project.Tracks.Where(track => track.InstrumentKind != InstrumentKind.Audio).Select(track => track.InstrumentKind).Distinct().Count() >= 3, name);
            foreach (TrackDefinition track in project.Tracks.Where(track => track.InstrumentKind != InstrumentKind.Audio))
            {
                Assert.Contains(InstrumentCatalog.PresetsFor(track.InstrumentKind), preset => preset.Identifier == track.PresetIdentifier);
                Assert.NotEqual(InstrumentKind.DrumMachine, track.InstrumentKind);
                if (track.InstrumentKind == InstrumentKind.Pads)
                {
                    // Jede gespielte Note trifft ein Pad mit Klang.
                    PadsParameters kit = PadsSerializer.TryDecode(track.InstrumentData) ?? PadsKits.FindByIdentifier(track.PresetIdentifier)!.CreateParameters();
                    Assert.All(AllNotes(track).Select(note => note.NoteNumber).Distinct(), note => Assert.True(kit.Pads[note - PadsParameters.FirstNote].HasSound, $"{name}: pad {note}"));
                }
            }
        }
    }

    /// <summary>Melodien von AF Poly spielen Akkorde in mittlerer Lage: höchstens bis C5 im Mittel, ohne Gleiten.</summary>
    [Theory]
    [InlineData(ExampleProjectKind.Pop, "Example_Track_Melody")]
    [InlineData(ExampleProjectKind.HiNrg, "Example_Track_Lead")]
    [InlineData(ExampleProjectKind.TvTheme, "Example_Track_Lead")]
    [InlineData(ExampleProjectKind.SynthInstrumental, "Example_Track_Lead")]
    [InlineData(ExampleProjectKind.SynthPop, "Example_Track_Riff")]
    [InlineData(ExampleProjectKind.Funk, "Example_Track_Brass")]
    public void PolyLeads_PlayWarmChordsInTheMiddleRegister(ExampleProjectKind kind, string trackName)
    {
        TrackDefinition lead = ExampleProjects.Create(kind, key => key).Tracks.Single(track => track.Name == trackName);
        Assert.Equal(InstrumentKind.Poly, lead.InstrumentKind);
        Assert.True((PolySerializer.TryDecode(lead.InstrumentData) ?? PolyPresets.FindByIdentifier(lead.PresetIdentifier)!.CreateParameters()).GlideMilliseconds < 1.0);
        foreach (MidiClipDefinition clip in lead.Clips)
        {
            IGrouping<double, NoteDefinition>[] chords = [.. clip.Notes.GroupBy(note => note.StartBeat)];
            Assert.True(chords.Average(chord => chord.Max(note => note.NoteNumber)) < 72.0);
            Assert.True(chords.Count(chord => chord.Count() >= 2) > chords.Length * 0.75, $"{clip.StartBeat}");
        }
    }

    [Fact]
    public void ExampleNotes_ParseCorrectly()
    {
        Assert.Equal(60, ExampleBuilderAccess.Note("C4"));
        Assert.Equal(70, ExampleBuilderAccess.Note("Bb4"));
        Assert.Equal(68, ExampleBuilderAccess.Note("G#4"));
        Assert.Equal(88, ExampleBuilderAccess.Note("E6"));
    }

    [Fact]
    public void Examples_RenderCleanAndAtAGoodLevel()
    {
        foreach (ExampleProjectInfo info in ExampleProjects.All)
        {
            ProjectDocument project = ExampleProjects.Create(info.Kind, key => key);
            using PlaybackEngine engine = new(project, workerThreadCount: 0);
            engine.AppliesMacrosSynchronously = true;
            engine.Prepare(48_000, 1_024);
            engine.Play();
            LoudnessMeter meter = new();
            meter.Prepare(48_000);
            float[] interleaved = new float[2_048];
            float[] left = new float[1_024];
            float[] right = new float[1_024];
            float peak = 0;
            int blocks = (int)(project.CalculateLengthInBeats() * 60.0 / project.TempoBeatsPerMinute * 48_000 / 1_024);
            for (int block = 0; block < blocks; block++)
            {
                engine.RenderInterleaved(interleaved);
                for (int frame = 0; frame < 1_024; frame++)
                {
                    left[frame] = interleaved[frame * 2];
                    right[frame] = interleaved[(frame * 2) + 1];
                    peak = Math.Max(peak, Math.Max(Math.Abs(left[frame]), Math.Abs(right[frame])));
                }

                meter.Process(left, right);
            }

            Console.WriteLine($"  {info.Kind,-11} {meter.IntegratedLufs,6:F1} LUFS, peak {20 * Math.Log10(peak),5:F1} dBFS");
            Assert.True(peak < 1.0f, $"{info.Kind}: clipping");
            // Techno darf lauter sein als der Rest.
            double loudest = info.Kind is ExampleProjectKind.Gravity or ExampleProjectKind.Undertow or ExampleProjectKind.RedAlert ? -11.0 : -12.0;
            Assert.True(meter.IntegratedLufs > -19 && meter.IntegratedLufs < loudest, $"{info.Kind}: {meter.IntegratedLufs:F1} LUFS");
        }
    }
}
