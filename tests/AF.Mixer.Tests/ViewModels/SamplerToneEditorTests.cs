using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>
/// Editor des AF Sampler, Schritt 6 Teil 2: Seiten, Signalweg mit Detailfeld, Modulation, X/Y-Pad mit Morph-Ecken,
/// Effekte und eigene Klänge.
/// </summary>
public sealed class SamplerToneEditorTests
{
    [Fact]
    public void Pages_SwitchBetweenSampleToneEffectsAndSounds()
    {
        using MainViewModel main = CreateMainViewModel();
        SamplerEditorViewModel editor = Open(main, SamplerTrack(main));

        Assert.True(editor.IsSamplePage);
        editor.IsTonePage = true;
        Assert.Equal(SamplerEditorPage.Tone, editor.Page);
        Assert.False(editor.IsSamplePage);
        editor.IsEffectsPage = true;
        Assert.True(editor.IsEffectsPage);
        editor.IsSoundsPage = true;
        Assert.True(editor.IsSoundsPage);
        editor.IsSoundsPage = false;
        Assert.True(editor.IsSoundsPage);

        Assert.Equal(["source", "pitch", "filter", "amp", "output"], editor.ToneModules.Select(module => module.Id));
        Assert.Equal("filter", editor.SelectedModule!.Id);
        Assert.True(editor.ToneModules[2].IsSelected);
        editor.ToneModules[1].SelectCommand.Execute(null);
        Assert.Equal("pitch", editor.SelectedModule!.Id);
        Assert.False(editor.ToneModules[2].IsSelected);
        Assert.Equal("Sampler_PitchNeutral", editor.ToneModules[1].Summary);
        Assert.Equal("Sampler_FilterOff", editor.ToneModules[2].Summary);
        Assert.True(editor.ToneModules[0].HasChoices);
        Assert.True(editor.ToneModules[0].HasNote);
    }

    [Fact]
    public void FilterModule_ChoosesTheMode_AndTheKnobsWriteTheTone_WithOneUndoStepPerDrag()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = SamplerTrack(main);
        SamplerEditorViewModel editor = Open(main, track);
        SamplerToneModuleViewModel filter = editor.ToneModules.Single(module => module.Id == "filter");
        SamplerValueKnobViewModel cutoff = filter.Knobs.Single(knob => knob.LabelKey == "Sampler_Cutoff");

        Assert.False(cutoff.IsEnabled);
        filter.Choices.Single(choice => choice.Name == "Sampler_FilterLowPass").IsSelected = true;
        Assert.Equal(SamplerFilterMode.LowPass, editor.Sound.Tone.FilterMode);
        Assert.True(cutoff.IsEnabled);
        Assert.True(filter.Summary.StartsWith("Sampler_FilterLowPass · ", StringComparison.Ordinal));

        cutoff.Position = 0.6;
        cutoff.Position = 0.5;
        Assert.Equal(20.0 * Math.Sqrt(1_000.0), editor.Sound.Tone.CutoffHz, 3);
        Assert.Equal("632 Hz", cutoff.ValueText);
        Assert.Equal(0.5, cutoff.Position, 6);
        Assert.Equal(SamplerFilterMode.LowPass, SamplerSerializer.TryDecode(track.Runtime.Definition.InstrumentData)!.Tone.FilterMode);
        Assert.Equal(SamplerFilterMode.LowPass, ((SamplerParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition)).Tone.FilterMode);

        main.UndoCommand.Execute(null);
        Assert.Equal(8_000.0, editor.Sound.Tone.CutoffHz, 3);
        Assert.Equal(SamplerFilterMode.LowPass, editor.Sound.Tone.FilterMode);
        main.UndoCommand.Execute(null);
        Assert.Equal(SamplerFilterMode.Off, editor.Sound.Tone.FilterMode);

        // Stufen: Einsteiger zeigt weniger Regler, Experte alle.
        editor.Level.Level = ComplexityLevel.Beginner;
        int beginner = filter.VisibleKnobs.Count;
        editor.Level.Level = ComplexityLevel.Expert;
        Assert.Equal(filter.Knobs.Count, filter.VisibleKnobs.Count);
        Assert.True(beginner < filter.VisibleKnobs.Count);
        Assert.Equal(8, editor.VisibleModSlots.Count);
        editor.Level.Level = ComplexityLevel.Beginner;
        Assert.Equal(2, editor.VisibleModSlots.Count);
    }

    [Fact]
    public void PitchAmpAndOutput_WriteTheirValues_AndGlideOnlyWorksInMono()
    {
        using MainViewModel main = CreateMainViewModel();
        SamplerEditorViewModel editor = Open(main, SamplerTrack(main));
        SamplerToneModuleViewModel pitch = editor.ToneModules.Single(module => module.Id == "pitch");
        SamplerValueKnobViewModel transpose = pitch.Knobs.Single(knob => knob.LabelKey == "Sampler_Transpose");
        SamplerValueKnobViewModel glide = pitch.Knobs.Single(knob => knob.LabelKey == "Sampler_Glide");

        transpose.Position = 0.75;
        Assert.Equal(12.0, editor.Sound.Tone.TransposeSemitones);
        Assert.Equal(0.5, transpose.DefaultPosition, 6);
        Assert.True(transpose.IsBipolar);
        Assert.False(glide.IsEnabled);
        editor.IsMonophonic = true;
        Assert.True(glide.IsEnabled);
        glide.Position = 0.5;
        Assert.Equal(500.0, editor.Sound.GlideMilliseconds);
        Assert.Contains("Sampler_GlideValue", pitch.Summary, StringComparison.Ordinal);

        SamplerToneModuleViewModel amp = editor.ToneModules.Single(module => module.Id == "amp");
        amp.Knobs.Single(knob => knob.LabelKey == "Sampler_Release").Position = 0.1;
        Assert.Equal(200.0, editor.Sound.ReleaseMilliseconds, 6);
        Assert.Contains("200 ms", amp.Summary, StringComparison.Ordinal);

        SamplerToneModuleViewModel output = editor.ToneModules.Single(module => module.Id == "output");
        output.Knobs.Single(knob => knob.LabelKey == "Sampler_Pan").Position = 0.0;
        output.Knobs.Single(knob => knob.LabelKey == "Sampler_Level").Position = 30.0 / 42.0;
        Assert.Equal(-1.0, editor.Sound.Tone.Pan);
        Assert.Equal(0.0, editor.Sound.Tone.LevelDecibels, 6);

        editor.ResetToneCommand.Execute(null);
        Assert.Equal(0.0, editor.Sound.Tone.TransposeSemitones);
        Assert.Equal(0.0, editor.Sound.Tone.Pan);
        Assert.Equal(200.0, editor.Sound.ReleaseMilliseconds, 6);
    }

    [Fact]
    public void Modulation_AddChangeAndClear_AndTheLfoFollowsTheTempo()
    {
        using MainViewModel main = CreateMainViewModel();
        SamplerEditorViewModel editor = Open(main, SamplerTrack(main));

        Assert.Equal("Sampler_ModNone", editor.ModulationSummary);
        editor.AddModulationCommand.Execute(null);
        SamplerModSlot slot = editor.Sound.Tone.Slots[0];
        Assert.Equal((SamplerModSource.Envelope, SamplerModTarget.Cutoff, 0.5), (slot.Source, slot.Target, slot.Amount));
        Assert.Equal(SamplerFilterMode.LowPass, editor.Sound.Tone.FilterMode);
        Assert.Equal("Sampler_ModOne", editor.ModulationSummary);
        Assert.True(editor.ModSlots[0].IsUsed);

        editor.ModSlots[1].SourceIndex = 4;
        editor.ModSlots[1].TargetIndex = 0;
        Assert.Equal((SamplerModSource.Lfo, SamplerModTarget.Pitch), (editor.Sound.Tone.Slots[1].Source, editor.Sound.Tone.Slots[1].Target));
        Assert.Equal(0.5, editor.Sound.Tone.Slots[1].Amount);
        editor.ModSlots[1].Amount.Position = 0.0;
        Assert.Equal(-1.0, editor.Sound.Tone.Slots[1].Amount);
        Assert.Equal("Sampler_ModMany", editor.ModulationSummary);
        editor.ModSlots[0].RemoveCommand.Execute(null);
        Assert.Equal(SamplerModSource.None, editor.Sound.Tone.Slots[0].Source);
        Assert.False(editor.ModSlots[0].RemoveCommand.CanExecute(null));
        Assert.Equal(0, editor.Sound.Tone.FreeSlot());

        editor.LfoShapeChoices.Single(choice => choice.Name == "Sampler_LfoShapeSquare").IsSelected = true;
        Assert.Equal(SamplerLfoShape.Square, editor.Sound.Tone.LfoShape);
        SamplerValueKnobViewModel rate = editor.LfoKnobs[0];
        rate.Position = 1.0;
        Assert.Equal(40.0, editor.Sound.Tone.LfoRateHertz, 6);
        editor.IsLfoSynced = true;
        rate.Position = 0.0;
        Assert.Equal(0.25, editor.Sound.Tone.LfoSyncBeats);
        Assert.Equal("1/16", rate.ValueText);
        rate.Position = 4.0 / 6.0;
        Assert.Equal(4.0, editor.Sound.Tone.LfoSyncBeats);
        Assert.Equal("1/1", rate.ValueText);
        Assert.Equal(40.0, editor.Sound.Tone.LfoRateHertz, 6);
        editor.IsLfoRetriggered = false;
        Assert.False(editor.Sound.Tone.LfoRetrigger);
        editor.ModEnvelopeKnobs[1].Position = 0.1;
        Assert.Equal(200.0, editor.Sound.Tone.ModDecayMilliseconds, 6);
    }

    [Fact]
    public void MorphCorners_StoreFourSounds_ThePadBlendsThem_LoadAndClear()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = SamplerTrack(main);
        SamplerEditorViewModel editor = Open(main, track);
        SamplerToneModuleViewModel filter = editor.ToneModules.Single(module => module.Id == "filter");
        filter.Choices.Single(choice => choice.Name == "Sampler_FilterLowPass").IsSelected = true;
        SamplerValueKnobViewModel cutoff = filter.Knobs.Single(knob => knob.LabelKey == "Sampler_Cutoff");
        double[] positions = [0.2, 0.4, 0.6, 0.8];

        Assert.False(editor.CanMorph);
        Assert.Equal("Sampler_MorphFill", editor.MorphNote);
        for (int index = 0; index < 4; index++)
        {
            cutoff.Position = positions[index];
            Assert.False(editor.IsMorphing);
            editor.MorphCorners[index].StoreCommand.Execute(null);
            Assert.True(editor.MorphCorners[index].HasSound);
        }

        Assert.True(editor.CanMorph);
        Assert.True(editor.IsMorphing);
        Assert.Equal("Sampler_MorphActive", editor.MorphNote);
        Assert.All(editor.MorphCornerNames, name => Assert.True(name.StartsWith("Sampler_FilterLowPass · ", StringComparison.Ordinal)));

        editor.PadX = 1.0;
        editor.PadY = 0.0;
        double expected = editor.Sound.Tone.MorphCorners[1]!.CutoffHz;
        Assert.Equal(expected, SamplerToneMorph.Resolve(editor.Sound.Tone).CutoffHz, 3);
        SamplerParameters engine = (SamplerParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition);
        Assert.True(engine.Tone.IsMorphing);
        Assert.Equal(1.0, engine.Tone.PadX);

        // Laden holt die Ecke zurück in die Regler (Morph aus), Übernehmen legt sie wieder ab und schaltet ihn ein.
        editor.MorphCorners[2].LoadCommand.Execute(null);
        Assert.False(editor.IsMorphing);
        Assert.Equal(editor.Sound.Tone.MorphCorners[2]!.CutoffHz, editor.Sound.Tone.CutoffHz, 3);
        Assert.Equal(1.0, editor.Sound.Tone.PadX);
        Assert.True(editor.CanMorph);
        cutoff.Position = 0.1;
        editor.MorphCorners[2].StoreCommand.Execute(null);
        Assert.True(editor.IsMorphing);
        Assert.Equal(editor.Sound.Tone.CutoffHz, editor.Sound.Tone.MorphCorners[2]!.CutoffHz, 3);

        editor.MorphCorners[3].ClearCommand.Execute(null);
        Assert.False(editor.CanMorph);
        Assert.False(editor.IsMorphing);
        editor.IsMorphing = true;
        Assert.False(editor.IsMorphing);
        Assert.Equal("Sampler_CornerEmpty", editor.MorphCorners[3].Name);
        Assert.False(editor.MorphCorners[3].ClearCommand.CanExecute(null));
    }

    [Fact]
    public void EffectSlots_ChooseKindsBypassAndParameters_InARow()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = SamplerTrack(main);
        SamplerEditorViewModel editor = Open(main, track);

        Assert.Equal(3, editor.EffectSlots.Count);
        Assert.Equal("Sampler_EffectsNone", editor.EffectsSummary);
        Assert.True(editor.EffectSlots[0].IsAvailable);
        Assert.False(editor.EffectSlots[1].IsAvailable);
        Assert.Equal(SamplerToneSettings.EffectKinds.Count + 1, editor.EffectSlots[0].KindNames.Count);

        editor.EffectSlots[0].SelectedKindIndex = 1;
        Assert.Single(editor.Sound.Tone.Effects);
        Assert.Equal(SamplerToneSettings.EffectKinds[0], editor.Sound.Tone.Effects[0].Kind);
        Assert.True(editor.EffectSlots[0].HasEffect);
        Assert.True(editor.EffectSlots[1].IsAvailable);
        Assert.False(editor.EffectSlots[2].IsAvailable);
        SamplerValueKnobViewModel knob = editor.EffectSlots[0].Knobs[0];
        knob.Position = 1.0;
        string parameter = knob.LabelKey["fx:".Length..];
        Assert.True(editor.Sound.Tone.Effects[0].Parameters.ContainsKey(parameter));
        Assert.Equal(1.0, knob.Position, 6);
        Assert.False(string.IsNullOrEmpty(knob.Label));

        editor.EffectSlots[1].SelectedKindIndex = 2;
        editor.EffectSlots[1].IsBypassed = true;
        Assert.Equal(2, editor.Sound.Tone.Effects.Count);
        Assert.True(editor.Sound.Tone.Effects[1].IsBypassed);
        Assert.Contains("Sampler_EffectBypassedShort", editor.EffectsSummary, StringComparison.Ordinal);
        Assert.Equal(2, ((SamplerParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition)).Tone.Effects.Count);

        editor.EffectSlots[0].SelectedKindIndex = 0;
        Assert.Single(editor.Sound.Tone.Effects);
        Assert.Equal(SamplerToneSettings.EffectKinds[1], editor.Sound.Tone.Effects[0].Kind);
        Assert.Equal(2, editor.EffectSlots[0].SelectedKindIndex);
    }

    [Fact]
    public void OwnSounds_SaveIntoTheLibrary_AndLoadBack()
    {
        using MainViewModel main = CreateMainViewModel();
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-sampler-presets-" + Guid.NewGuid().ToString("N"));
        main.SamplerPresetLibrary.FolderPath = folder;
        try
        {
            TrackViewModel track = SamplerTrack(main);
            SamplerEditorViewModel editor = Open(main, track);
            SamplerToneModuleViewModel pitch = editor.ToneModules.Single(module => module.Id == "pitch");
            pitch.Knobs.Single(knob => knob.LabelKey == "Sampler_Transpose").Position = 0.75;

            editor.Presets.SaveName = "Mein Sampler";
            editor.Presets.SaveCommand.Execute(null);
            UserPreset saved = Assert.Single(main.SamplerPresetLibrary.Presets);
            Assert.Equal("Mein Sampler", saved.Name);
            Assert.Equal(saved.Identifier, track.Runtime.Definition.PresetIdentifier);
            Assert.Equal(saved.Identifier, editor.CurrentPresetIdentifier);
            SamplerParameters stored = SamplerSerializer.TryDecode(saved.Data)!;
            Assert.Equal("Mein Sampler", stored.Name);
            Assert.Equal(12.0, stored.Tone.TransposeSemitones);
            Assert.Equal("Mein Sampler", editor.SoundName);

            pitch.Knobs.Single(knob => knob.LabelKey == "Sampler_Transpose").Position = 0.5;
            Assert.Equal(0.0, editor.Sound.Tone.TransposeSemitones);
            FmPresetItemViewModel item = editor.Presets.Items.Single(candidate => candidate.IsOwn);
            item.LoadCommand.Execute(null);
            Assert.Equal(12.0, editor.Sound.Tone.TransposeSemitones);
            Assert.Equal(12.0, ((SamplerParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition)).Tone.TransposeSemitones);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    private static TrackViewModel SamplerTrack(MainViewModel main)
    {
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        track.ApplySoundAsync(new TrackSoundState(InstrumentKind.Sampler, string.Empty, string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
        return track;
    }

    private static SamplerEditorViewModel Open(MainViewModel main, TrackViewModel track)
    {
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track)).SamplerEditor!;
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
