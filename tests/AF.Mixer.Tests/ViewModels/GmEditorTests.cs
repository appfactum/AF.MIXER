using AF.Mixer.Dsp.Instruments.General;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.Tests.Dsp;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Editor des AF GMSynth: Klangwahl, Klangbank des Projekts, Betriebsart, Favoriten, Formung.</summary>
[Collection(GmBankGroup.Name)]
public sealed class GmEditorTests
{
    private static (MainViewModel Main, TrackViewModel Track, GmEditorViewModel Editor, AudioRecoveryTests.FakeFileDialogService Files, InMemorySettingsStore Store) Open()
    {
        AudioRecoveryTests.FakeFileDialogService files = new();
        InMemorySettingsStore store = new();
        MainViewModel main = new(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            new AudioRecoveryTests.FakeAudioOutputService(),
            files,
            new AudioRecoveryTests.ImmediateDialogService(),
            new AudioRecoveryTests.FakeMidiInputService(),
            store);
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        track.ApplySoundAsync(new TrackSoundState(InstrumentKind.GmSynth, "gm.0.0", string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
        main.OpenInstrumentEditor(track);
        InstrumentEditorViewModel host = main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track));
        Assert.True(host.ShowsGmEditor);
        Assert.False(host.ShowsParameterList);
        return (main, track, host.GmEditor!, files, store);
    }

    private static string WriteTestBank()
    {
        string path = Path.Combine(Path.GetTempPath(), "afmixer-gm-" + Guid.NewGuid().ToString("N") + ".dls");
        File.WriteAllBytes(path, GmSynthTests.BuildDls((0, 0, false, "Test Piano", 440.0, 0), (5, 0, false, "Test Variation", 660.0, 0), (0, 0, true, "Test Kit", 220.0, 0)));
        return path;
    }

    [Fact]
    public void Editor_ShowsGroupsAndTheSoundOfTheTrack()
    {
        (MainViewModel main, TrackViewModel _, GmEditorViewModel editor, _, _) = Open();
        using (main)
        {
            Assert.Equal(18, editor.Groups.Count);
            Assert.True(editor.Groups[0].IsSelected);
            Assert.True(editor.Sounds.Count >= 8);
            Assert.Equal("gm.0.0", editor.Sounds.Single(sound => sound.IsSelected).Identifier);
            Assert.StartsWith("001", editor.SelectedTitle, StringComparison.Ordinal);
            Assert.False(editor.IsDrums);
            Assert.NotNull(editor.Reverb);
            Assert.NotNull(editor.Brightness);
        }
    }

    [Fact]
    public void SelectingASound_ChangesTheTrack_KeepsTheShaping_AndCanBeUndone()
    {
        (MainViewModel main, TrackViewModel track, GmEditorViewModel editor, _, _) = Open();
        using (main)
        {
            editor.IsAuditionOnSelect = false;
            editor.Reverb!.KnobPosition = 0.75;
            editor.Transpose = -12;
            editor.Groups[5].SelectCommand.Execute(null);
            Assert.Equal(["gm.0.40", "gm.0.41"], editor.Sounds.Where(sound => !sound.IsVariation).Take(2).Select(sound => sound.Identifier));

            editor.Sounds.First(sound => sound.Identifier == "gm.0.40").SelectCommand.Execute(null);
            Assert.Equal("gm.0.40", track.Runtime.Definition.PresetIdentifier);
            Assert.Equal(75.0, track.Runtime.Definition.InstrumentMacros["reverb"], 6);
            Assert.Equal(-12, InstrumentCatalog.GmSettings(track.Runtime.Definition).TransposeSemitones);
            Assert.True(editor.Sounds.Single(sound => sound.IsSelected).Identifier == "gm.0.40");
            Assert.StartsWith("041", editor.SelectedTitle, StringComparison.Ordinal);

            main.UndoCommand.Execute(null);
            Assert.Equal("gm.0.0", track.Runtime.Definition.PresetIdentifier);
            Assert.True(editor.Groups[0].IsSelected);
        }
    }

    /// <summary>Nach einem Klangwechsel zeigen und stellen die Schieberegler den neuen Klang, nicht mehr den alten.</summary>
    [Fact]
    public void ChangingTheSound_ConnectsTheQuickControlsToTheNewSound()
    {
        (MainViewModel main, TrackViewModel track, GmEditorViewModel editor, _, _) = Open();
        using (main)
        {
            editor.IsAuditionOnSelect = false;
            HashSet<string?> changed = [];
            editor.PropertyChanged += (_, eventArguments) => changed.Add(eventArguments.PropertyName);
            editor.NextSoundCommand.Execute(null);
            Assert.Superset(new HashSet<string?> { nameof(editor.Reverb), nameof(editor.Chorus), nameof(editor.Brightness), nameof(editor.Attack), nameof(editor.Release), nameof(editor.Volume) }, changed);
            editor.Brightness!.KnobPosition = 0.25;
            Assert.True(track.Runtime.Definition.InstrumentMacros.ContainsKey("brightness"));
        }
    }

    [Fact]
    public void PreviousAndNext_StepThroughThePrograms()
    {
        (MainViewModel main, TrackViewModel track, GmEditorViewModel editor, _, _) = Open();
        using (main)
        {
            editor.IsAuditionOnSelect = false;
            editor.NextSoundCommand.Execute(null);
            Assert.Equal("gm.0.1", track.Runtime.Definition.PresetIdentifier);
            editor.PreviousSoundCommand.Execute(null);
            editor.PreviousSoundCommand.Execute(null);
            Assert.Equal("gm.0.127", track.Runtime.Definition.PresetIdentifier);
            Assert.True(editor.Groups[15].IsSelected);
        }
    }

    [Fact]
    public void ProgramKnobOfTheCard_MovesTheSelection()
    {
        (MainViewModel main, TrackViewModel track, GmEditorViewModel editor, _, _) = Open();
        using (main)
        {
            Devices(main, track).ChangeMacro("program", 3.0);
            Assert.StartsWith("003", editor.SelectedTitle, StringComparison.Ordinal);

            // Ein Klang aus der Liste gilt wieder: der Regler „Klang“ fällt weg.
            editor.IsAuditionOnSelect = false;
            editor.Sounds.First(sound => sound.Identifier == "gm.0.5").SelectCommand.Execute(null);
            Assert.False(track.Runtime.Definition.InstrumentMacros.ContainsKey("program"));
            Assert.StartsWith("006", editor.SelectedTitle, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void LoadingABank_AppliesToTheWholeProject_AndIsRemembered()
    {
        string bankPath = WriteTestBank();
        try
        {
            (MainViewModel main, TrackViewModel track, GmEditorViewModel editor, AudioRecoveryTests.FakeFileDialogService files, InMemorySettingsStore _) = Open();
            using (main)
            {
                files.SoundFileToOpen = bankPath;
                editor.LoadBankCommand.Execute(null);
                Assert.Equal([bankPath], main.GeneralMidi.BankPaths);
                Assert.Equal(bankPath, editor.SelectedBankChoice?.Entry);
                Assert.Contains(editor.BankChoices, choice => choice.Entry == bankPath);
                Assert.False(editor.HasBankProblem);
                Assert.False(track.HasLoadProblem);
                Assert.Contains(editor.Sounds, sound => sound.IsVariation && sound.Name == "Test Variation");
                Assert.Equal(1, editor.Groups[16].Count);

                // Variation wählen: Bank 5 steht in der Kennung der Spur.
                editor.IsAuditionOnSelect = false;
                editor.Sounds.First(sound => sound.IsVariation).SelectCommand.Execute(null);
                Assert.Equal("gm.5.0", track.Runtime.Definition.PresetIdentifier);
                Assert.Equal(5, editor.BankMsb);

                // Ein Klang, den die Bank nicht hat: Ersatzklang mit Hinweis.
                editor.Groups[3].SelectCommand.Execute(null);
                editor.Sounds[0].SelectCommand.Execute(null);
                Assert.True(track.HasLoadProblem);

                // Datei verschwindet: Problem-Hinweis, die Vorgabe springt ein, wenn es eine gibt.
                TestFiles.DeleteFile(bankPath);
                main.ApplyGeneralMidi(main.GeneralMidi);
                Assert.True(editor.HasBankProblem);
                Assert.NotEqual(string.Empty, editor.BankProblemText);
            }
        }
        finally
        {
            TestFiles.DeleteFile(bankPath);
        }
    }

    [Fact]
    public void StackingABank_PutsItOnTop_AndItCanBeRemoved()
    {
        string bankPath = WriteTestBank();
        try
        {
            (MainViewModel main, TrackViewModel _, GmEditorViewModel editor, AudioRecoveryTests.FakeFileDialogService files, _) = Open();
            using (main)
            {
                int before = editor.BankStack.Count;
                files.SoundFileToOpen = bankPath;
                editor.AddBankCommand.Execute(null);
                Assert.Equal(before + 1, editor.BankStack.Count);
                Assert.Equal(bankPath, editor.BankStack[0].Entry);
                Assert.Equal(bankPath, main.GeneralMidi.BankPaths[0]);
                if (before > 0)
                {
                    Assert.True(editor.HasBankStack);
                    editor.BankStack[0].RemoveCommand!.Execute(null);
                    Assert.DoesNotContain(bankPath, main.GeneralMidi.BankPaths);
                }
            }
        }
        finally
        {
            TestFiles.DeleteFile(bankPath);
        }
    }

    [Fact]
    public void ModeVoicesAndBankSelect_AreProjectSettings()
    {
        (MainViewModel main, TrackViewModel _, GmEditorViewModel editor, _, _) = Open();
        using (main)
        {
            Assert.True(editor.IsModernMode);
            editor.IsCompatibleMode = true;
            Assert.Equal("Compatible", main.GeneralMidi.Mode);
            Assert.False(editor.IsModernMode);
            Assert.Equal(GmSynthMode.Compatible, GmBankHost.Mode);
            editor.IsModernMode = true;
            editor.VoiceLimit = 128;
            editor.BankSelectIndex = (int)GmBankSelectMode.Xg;
            GeneralMidiSettings settings = main.GeneralMidi;
            Assert.Equal(("Modern", 128, "Xg"), (settings.Mode, settings.VoiceLimit, settings.BankSelect));

            // Die Einstellungen stehen im Projekt.
            ProjectDocument reloaded = ProjectSerializer.FromJson(ProjectSerializer.ToJson(main.Project));
            Assert.Equal(("Modern", 128, "Xg"), (reloaded.GeneralMidi.Mode, reloaded.GeneralMidi.VoiceLimit, reloaded.GeneralMidi.BankSelect));
        }
    }

    [Fact]
    public void Favorites_AreStoredInTheSettings_AndListedInTheirGroup()
    {
        (MainViewModel main, TrackViewModel _, GmEditorViewModel editor, _, InMemorySettingsStore store) = Open();
        using (main)
        {
            editor.Sounds.First(sound => sound.Identifier == "gm.0.4").ToggleFavoriteCommand.Execute(null);
            Assert.Equal(1, editor.Groups[17].Count);
            Assert.Contains("gm.0.4", store.Load().GmFavorites);
            editor.Groups[17].SelectCommand.Execute(null);
            Assert.Equal(["gm.0.4"], editor.Sounds.Select(sound => sound.Identifier));
            editor.Sounds[0].ToggleFavoriteCommand.Execute(null);
            Assert.True(editor.HasNoSounds);
        }
    }

    [Fact]
    public void Search_FindsSoundsAcrossAllGroups()
    {
        (MainViewModel main, TrackViewModel _, GmEditorViewModel editor, _, _) = Open();
        using (main)
        {
            editor.SearchText = "viol";
            Assert.True(editor.IsSearching);
            Assert.Contains(editor.Sounds, sound => sound.Identifier == "gm.0.40");
            Assert.DoesNotContain(editor.Sounds, sound => sound.Identifier == "gm.0.0");
            editor.Groups[2].SelectCommand.Execute(null);
            Assert.Equal(string.Empty, editor.SearchText);
        }
    }

    [Fact]
    public void Shaping_IsStoredInTheTrack_AndCanBeUndone()
    {
        (MainViewModel main, TrackViewModel track, GmEditorViewModel editor, _, _) = Open();
        using (main)
        {
            editor.BendRange = 12;
            editor.Portamento = 200;
            editor.UsesMixerEffects = true;
            GmSynthParameters stored = InstrumentCatalog.GmSettings(track.Runtime.Definition);
            Assert.Equal((12.0, 200.0, false), (stored.BendRangeSemitones, stored.PortamentoMilliseconds, stored.UseInternalEffects));
            Assert.StartsWith(GmSynthSerializer.Prefix, track.Runtime.Definition.InstrumentData, StringComparison.Ordinal);
            main.UndoCommand.Execute(null);
            Assert.False(editor.UsesMixerEffects);
            Assert.Equal(200.0, editor.Portamento);
        }
    }

    [Fact]
    public void DrumKit_ShowsItsDrumInstruments()
    {
        if (GmBundledBankTests.BankPath() is null)
        {
            return;
        }

        (MainViewModel main, TrackViewModel track, GmEditorViewModel editor, _, _) = Open();
        using (main)
        {
            main.ApplyGeneralMidi(new GeneralMidiSettings { BankPaths = [GeneralMidiSettings.BuiltInBank] });
            editor.IsAuditionOnSelect = false;
            editor.Groups[16].SelectCommand.Execute(null);
            Assert.NotEmpty(editor.Sounds);
            editor.Sounds[0].SelectCommand.Execute(null);
            Assert.True(editor.IsDrums);
            Assert.True(track.IsDrumTrack);
            Assert.True(editor.DrumNotes.Count > 20);
            Assert.Contains(editor.DrumNotes, note => note.NoteNumber == 36);
            Assert.Equal("Kick", track.DrumNoteName(36));
        }
    }

    [Fact]
    public void DroppingABankFile_MakesItTheProjectBank_AndTheTrackAGmSynth()
    {
        string bankPath = WriteTestBank();
        try
        {
            (MainViewModel main, TrackViewModel gmTrack, GmEditorViewModel editor, _, _) = Open();
            using (main)
            {
                Assert.Equal(InstrumentKind.GmSynth, MainViewModel.InstrumentKindForSoundFile("x.dls"));
                Assert.Equal(InstrumentKind.Sampler, MainViewModel.InstrumentKindForSoundFile("x.sf3"));
                Assert.Equal(InstrumentKind.FmSynth, MainViewModel.InstrumentKindForSoundFile("x.syx"));

                // Eine DLS-Datei auf eine andere Spur: sie wird ein AF GMSynth, die Bank gilt für das Projekt.
                TrackViewModel other = main.Tracks.First(track => track.InstrumentKind is not (InstrumentKind.GmSynth or InstrumentKind.Audio));
                main.LoadSoundFileFromPathAsync(other, bankPath).GetAwaiter().GetResult();
                Assert.Equal(InstrumentKind.GmSynth, other.InstrumentKind);
                Assert.Equal([bankPath], main.GeneralMidi.BankPaths);
                Assert.Equal(bankPath, editor.SelectedBankChoice?.Entry);
                Assert.Equal("Gm_BankLoaded", main.StatusText);
                Assert.False(gmTrack.HasLoadProblem);

                // Keine Bank: nichts ändert sich.
                string broken = Path.ChangeExtension(bankPath, ".broken.dls");
                File.WriteAllText(broken, "kein RIFF");
                try
                {
                    main.LoadSoundFileFromPathAsync(other, broken).GetAwaiter().GetResult();
                    Assert.Equal([bankPath], main.GeneralMidi.BankPaths);
                    Assert.Equal("Gm_BankUnreadable", main.StatusText);
                }
                finally
                {
                    TestFiles.DeleteFile(broken);
                }
            }
        }
        finally
        {
            TestFiles.DeleteFile(bankPath);
        }
    }

    private static AF.Mixer.ViewModels.Devices.InstrumentCardViewModel Devices(MainViewModel main, TrackViewModel track)
        => main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track)).Card;
}
