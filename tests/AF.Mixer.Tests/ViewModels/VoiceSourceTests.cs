using System.Text;
using System.Xml.Linq;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Instruments.Rack;
using AF.Mixer.Dsp.Vocoder;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using AF.Mixer.ViewModels.Voices;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Vocoder in der Oberfläche: Auswahl der Stimme in AF Mono, AF Poly, AF Rack und am Effekt.</summary>
public sealed class VoiceSourceTests
{
    [Theory]
    [InlineData(InstrumentKind.Poly)]
    [InlineData(InstrumentKind.MonoSynth)]
    [InlineData(InstrumentKind.Rack)]
    public void Microphone_CanBeChosen_InEveryInstrument_AndUndone(InstrumentKind kind)
    {
        using MainViewModel main = CreateMain(out _);
        TrackViewModel track = TrackWith(main, kind, FirstVocoderPreset(kind));
        InstrumentEditorViewModel window = OpenWindow(main, track);
        VoiceSourceViewModel voice = window.VoiceSource!;
        Assert.True(voice.IsPhrase);

        voice.IsMicrophone = true;
        VoiceSourceDefinition stored = track.Runtime.Definition.VoiceSource!;
        Assert.Equal(VoiceSourceKind.Microphone, stored.Kind);
        Assert.Equal(RecordingSourceKind.Interface, stored.Input.Kind);
        Assert.Contains(voice.FullMenu, entry => entry.Title.Contains("Voice_RecordOnTrack", StringComparison.Ordinal));

        // Der zweite Kanal und ein weiteres Aufnahmegerät stehen auch zur Wahl.
        Assert.True(voice.SourceMenu.Count(entry => !entry.IsSeparator) >= 4);
        voice.SourceMenu[1].Command!.Execute(null);
        Assert.Equal(1, track.Runtime.Definition.VoiceSource!.InputChannel);

        main.UndoCommand.Execute(null);
        main.UndoCommand.Execute(null);
        Assert.Null(track.Runtime.Definition.VoiceSource);
        Assert.True(voice.IsPhrase);
    }

    [Fact]
    public void Track_AsVoice_RebuildsAndKeepsTheOpenModule()
    {
        using MainViewModel main = CreateMain(out _);
        TrackViewModel track = TrackWith(main, InstrumentKind.Poly, FirstVocoderPreset(InstrumentKind.Poly));
        Guid identifier = track.Runtime.Definition.Identifier;
        InstrumentEditorViewModel window = OpenWindow(main, track);
        window.PolyEditor!.SignalPath.Select("vocoder");
        window.VoiceSource!.IsTrack = true;

        InstrumentEditorViewModel reopened = main.InstrumentEditors.Single(editor => editor.TrackIdentifier == identifier);
        Assert.Equal("vocoder", reopened.PolyEditor!.SignalPath.SelectedModule!.Id);
        VoiceSourceViewModel voice = reopened.VoiceSource!;
        Assert.True(voice.IsTrack);
        Assert.NotEqual(identifier, voice.Voice.TrackIdentifier);
        Assert.DoesNotContain(voice.SourceMenu, entry => entry.Title == reopened.Track.Name);

        voice.IsTrackMuted = true;
        Assert.True(main.Tracks.Single(other => other.Runtime.Definition.Identifier == voice.Voice.TrackIdentifier).IsMuted);
        voice.IsPreFader = !voice.IsPreFader;
        main.UndoCommand.Execute(null);
    }

    [Fact]
    public void RecordOnTrack_CreatesAnArmedMutedTrack_AndListensToIt()
    {
        using MainViewModel main = CreateMain(out _);
        TrackViewModel track = TrackWith(main, InstrumentKind.MonoSynth, FirstVocoderPreset(InstrumentKind.MonoSynth));
        Guid identifier = track.Runtime.Definition.Identifier;
        VoiceSourceViewModel voice = OpenWindow(main, track).VoiceSource!;
        voice.IsMicrophone = true;
        int before = main.Tracks.Count;
        voice.RecordOnTrackCommand.Execute(null);

        Assert.Equal(before + 1, main.Tracks.Count);
        TrackDefinition recording = main.Tracks[^1].Runtime.Definition;
        Assert.Equal(InstrumentKind.Audio, recording.InstrumentKind);
        Assert.True(recording.IsRecordArmed);
        Assert.True(recording.IsMuted);
        VoiceSourceDefinition stored = main.Tracks.Single(candidate => candidate.Runtime.Definition.Identifier == identifier).Runtime.Definition.VoiceSource!;
        Assert.Equal(VoiceSourceKind.Track, stored.Kind);
        Assert.Equal(recording.Identifier, stored.TrackIdentifier);
        Assert.True(stored.IsPreFader);
    }

    [Fact]
    public async Task TypedPhrase_IsSpokenIntoAFile_AndUsed()
    {
        FakeSpeechService speech = new();
        using MainViewModel main = CreateMain(out ImmediateDialogService dialogs, speech);
        dialogs.PromptResult = "Hallo Welt";
        TrackViewModel track = TrackWith(main, InstrumentKind.Poly, FirstVocoderPreset(InstrumentKind.Poly));
        VoiceSourceViewModel voice = OpenWindow(main, track).VoiceSource!;
        await voice.SpeakCommand.ExecuteAsync(null);

        VoiceSourceDefinition stored = track.Runtime.Definition.VoiceSource!;
        Assert.Equal(VoiceSourceKind.Sample, stored.Kind);
        Assert.Equal("Hallo Welt", stored.Phrase);
        Assert.Equal("Hallo Welt", speech.SpokenText);
        Assert.True(File.Exists(stored.FilePath));
        Assert.True(voice.IsPhrase);
        Assert.False(voice.IsFile);
        Assert.Contains("Hallo Welt", voice.SourceText, StringComparison.Ordinal);
        Assert.False(voice.HasHint);
        File.Delete(stored.FilePath);
    }

    [Fact]
    public void Effect_HasItsOwnVoice_AndTheMicrophoneIsKeptOpen()
    {
        using MainViewModel main = CreateMain(out _);
        main.SelectTrack(main.Tracks[0]);
        DevicesViewModel devices = main.Devices!;
        devices.AddEffect(devices.SelectedTarget!, "vocoder");
        EffectViewModel effect = devices.SelectedTarget!.Effects.Single(candidate => candidate.KindInfo.Identifier == "vocoder");
        Assert.True(effect.HasVoiceSource);
        Assert.True(effect.HasDisplay);
        Assert.NotEmpty(effect.DisplayScene.Shapes);
        VoiceSourceViewModel voice = effect.VoiceSource!;
        voice.IsMicrophone = true;
        Assert.Equal(VoiceSourceKind.Microphone, effect.Definition.VoiceSource!.Kind);
        Assert.True(voice.HasHint);
        Assert.All(devices.SelectedTarget!.Effects.Where(other => other != effect), other => Assert.Null(other.VoiceSource));
    }

    [Fact]
    public void Rack_ShowsTheVoiceOnlyWithTheModule()
    {
        using MainViewModel main = CreateMain(out _);
        TrackViewModel track = TrackWith(main, InstrumentKind.Rack, RackPresets.DefaultIdentifier);
        Assert.False(OpenWindow(main, track).RackEditor!.ShowsVoiceSource);
        main.CloseInstrumentEditor(main.InstrumentEditors[0]);
        track.ApplySoundAsync(new TrackSoundState(InstrumentKind.Rack, FirstVocoderPreset(InstrumentKind.Rack), string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
        Assert.True(OpenWindow(main, track).RackEditor!.ShowsVoiceSource);
    }

    [Fact]
    public void Knobs_AreLockedUntilTheVocoderIsOn_AndTheFixSwitchesItOn()
    {
        using MainViewModel main = CreateMain(out _);
        TrackViewModel track = TrackWith(main, InstrumentKind.Poly, PolyPresets.DefaultIdentifier);
        main.Complexity.SetAll(ComplexityLevel.Expert);
        PolyEditorViewModel editor = OpenWindow(main, track).PolyEditor!;
        MonoSectionViewModel section = editor.SignalPath.Modules.Single(module => module.Id == "vocoder").Section;
        MonoControlViewModel formant = section.AllControls.Single(control => control.Label == "Vocoder_Formant");
        Assert.Equal(10, section.AllControls.Count);
        Assert.True(formant.IsLocked);
        formant.FixCommand.Execute(null);
        Assert.True(editor.Sound.Vocoder.IsEnabled);
        Assert.False(formant.IsLocked);
        ((MonoKnobViewModel)formant).Position = 1.0;
        Assert.Equal(12.0, editor.Sound.Vocoder.FormantSemitones, 3);
        editor.RefreshLive();
    }

    [Fact]
    public void EveryTextKey_IsTranslated()
    {
        using MainViewModel main = CreateMain(out _);
        main.Complexity.SetAll(ComplexityLevel.Expert);
        List<string> used = ["Voice_Title", "Voice_Level", "Voice_NoSpeech", "Voice_SpeechFailed", "Voice_PhraseLabel", "Voice_PhraseVoice", "Voice_TrackReady", "Voice_TrackName", "Voice_HintNoTrack",
            "Voice_HintNoFile", "Voice_HintNoInput", "Voice_HintHeadphones", "Voice_ChooseTrack", "Voice_ChooseInput", "Voice_ChooseFile", "Edit_VoiceSource", "Vocoder_Off", "Vocoder_TabVoice",
            "Vocoder_Module", "Mono_ModuleVocoder", "Help_EffectDisplay_vocoder", "Poly_DescVocoder", "Mono_DescVocoder"];
        TrackViewModel track = TrackWith(main, InstrumentKind.MonoSynth, FirstVocoderPreset(InstrumentKind.MonoSynth));
        InstrumentEditorViewModel window = OpenWindow(main, track);
        ModulationGroupViewModel tab = (ModulationGroupViewModel)window.MonoEditor!.ModulationStrip.Tabs.Single(candidate => candidate.Id == "voice").Content;
        foreach (MonoSectionViewModel section in tab.Sections.Append(window.MonoEditor.SignalPath.Modules.Single(module => module.Id == "vocoder").Section))
        {
            used.AddRange([section.Title, section.HelpKey]);
            foreach (MonoControlViewModel control in section.AllControls)
            {
                used.AddRange([control.Label, control.HelpKey]);
                if (control is MonoChoiceViewModel choice)
                {
                    used.AddRange(choice.OptionNames.Where(name => name.StartsWith("Vocoder_", StringComparison.Ordinal)));
                }
            }
        }

        used.AddRange(Enum.GetNames<PolyModSource>().Select(name => "Poly_PolyModSource_" + name));
        used.AddRange(Enum.GetNames<PolyModDestination>().Select(name => "Poly_PolyModDestination_" + name));
        used.AddRange(Enum.GetNames<MonoModulationSource>().Select(name => "Mono_MonoModulationSource_" + name));
        used.AddRange(Enum.GetNames<MonoModulationDestination>().Select(name => "Mono_MonoModulationDestination_" + name));
        foreach (Action<VoiceSourceViewModel> choose in (Action<VoiceSourceViewModel>[])[voice => voice.IsMicrophone = true, voice => voice.IsPhrase = true, voice => voice.IsTrack = true])
        {
            VoiceSourceViewModel voice = main.InstrumentEditors.Single().VoiceSource!;
            choose(voice);
            used.AddRange(main.InstrumentEditors.Single().VoiceSource!.FullMenu.Select(entry => entry.Title).Where(text => text.StartsWith("Voice_", StringComparison.Ordinal)));
        }

        string folder = Path.Combine(RepositoryFolder(), "src", "AF.Mixer.App", "Resources");
        HashSet<string> english = Keys(Path.Combine(folder, "Strings.resx"));
        HashSet<string> german = Keys(Path.Combine(folder, "Strings.de.resx"));
        string[] missing = [.. used.Distinct().Where(key => !english.Contains(key) || !german.Contains(key))];
        Assert.True(missing.Length == 0, string.Join(", ", missing));
    }

    private static string FirstVocoderPreset(InstrumentKind kind) => kind switch
    {
        InstrumentKind.Poly => "poly.vocoder-machine-choir",
        InstrumentKind.MonoSynth => "mono.vocoder-talking-robot",
        _ => "rack.vocoder-talking-circuit",
    };

    private static TrackViewModel TrackWith(MainViewModel main, InstrumentKind kind, string preset)
    {
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        track.ApplySoundAsync(new TrackSoundState(kind, preset, string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
        return track;
    }

    private static InstrumentEditorViewModel OpenWindow(MainViewModel main, TrackViewModel track)
    {
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track));
    }

    private static MainViewModel CreateMain(out ImmediateDialogService dialogs, ISpeechService? speech = null)
    {
        dialogs = new ImmediateDialogService();
        MainViewModel main = new(new KeyEchoLocalization(), new FakeThemeService(), new FakeAudioOutputService(), new FakeFileDialogService(), dialogs, new FakeMidiInputService(),
            recordingSourceService: new RecordingWindowTests.FakeRecordingSourceService(), speechService: speech);
        string empty = Path.Combine(Path.GetTempPath(), "afmixer-no-presets-" + Guid.NewGuid().ToString("N"));
        main.MonoPresetLibrary.FolderPath = empty;
        main.PolyPresetLibrary.FolderPath = empty;
        main.RackPresetLibrary.FolderPath = empty;
        return main;
    }

    private static HashSet<string> Keys(string path)
        => [.. XDocument.Load(path).Root!.Elements("data").Select(element => (string)element.Attribute("name")!)];

    private static string RepositoryFolder()
    {
        string? folder = AppContext.BaseDirectory;
        while (folder is not null && !File.Exists(Path.Combine(folder, "src", "AF.Mixer.App", "Resources", "Strings.resx")))
        {
            folder = Path.GetDirectoryName(folder);
        }

        if (folder is null)
        {
            string sibling = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "afmixer"));
            folder = File.Exists(Path.Combine(sibling, "src", "AF.Mixer.App", "Resources", "Strings.resx")) ? sibling : null;
        }

        return folder ?? throw new InvalidOperationException("Repository nicht gefunden.");
    }

    /// <summary>Sprachausgabe für Tests: schreibt eine kurze WAV-Datei und merkt sich den Text.</summary>
    private sealed class FakeSpeechService : ISpeechService
    {
        /// <summary>Zuletzt gesprochener Text.</summary>
        public string SpokenText { get; private set; } = string.Empty;

        /// <inheritdoc />
        public IReadOnlyList<SpeechVoiceInfo> Voices => [new("Hedda", "Hedda (Deutsch)", "de-DE"), new("Zira", "Zira (English)", "en-US")];

        /// <inheritdoc />
        public Task SpeakToFileAsync(string text, string voiceIdentifier, string filePath, CancellationToken cancellationToken = default)
        {
            SpokenText = text;
            const int SampleRate = 22_050;
            using BinaryWriter writer = new(File.Create(filePath), Encoding.ASCII);
            writer.Write("RIFF"u8);
            writer.Write(36 + (SampleRate * 2));
            writer.Write("WAVEfmt "u8);
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(SampleRate);
            writer.Write(SampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(SampleRate * 2);
            for (int sample = 0; sample < SampleRate; sample++)
            {
                writer.Write((short)(8_000.0 * Math.Sin(sample * 0.06)));
            }

            return Task.CompletedTask;
        }
    }
}
