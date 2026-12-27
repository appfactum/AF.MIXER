using AF.Mixer.Dsp.Vocoder;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Examples;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Voices;

namespace AF.Mixer.ViewModels.Film;

/// <summary>Film über den Vocoder: Der Demo-Song „Stromkreis“ läuft ganz durch, die Handgriffe folgen seinen Abschnitten.</summary>
public sealed class VocoderFilmScenes(MainViewModel main, IFilmAudio audio, IFilmStage stage)
{
    private const double SongBeats = 256.0;
    private const string TypedPhrase = "AF Mixer can speak";
    private readonly FilmScript _script = new() { BeatsPerMinute = 112.0, LengthBeats = SongBeats + 8.0 };

    /// <summary>Richtet die Szene ein.</summary>
    public FilmScript Create()
    {
        Environment.SetEnvironmentVariable("AFMIXER_FILM_INPUT", Path.Combine(AppContext.BaseDirectory, "voice.wav"));
        FilmPointer.Card = null;
        FilmPointer.Focus = null;
        FilmPointer.Menu = null;
        FilmPointer.IsPressed = false;
        FilmPointer.Zoom = 1.0;
        main.Complexity.SetAll(ComplexityLevel.Expert);
        main.IsBrowserVisible = false;
        main.VirtualKeyboard.IsShown = false;
        main.OpenExampleProject(ExampleProjectKind.Circuit);
        main.ActiveView = WorkspaceView.Arrangement;
        main.ActiveDockTab = DockTab.Mixer;
        main.Arrangement.SelectClip(null);
        main.Arrangement.ZoomToFitCommand.Execute(null);
        main.IsLoopEnabled = false;

        // AF Mono: der Roboter in der Strophe. Er spricht in den Takten 9, 11, 13 und 15, dazwischen dreht der Formant.
        editor(32.0, "mono.vocoder-talking-robot");
        turn(45.0, 47.6, () => control("vocoder", "Vocoder_Formant"), 0.5, 0.17);
        turn(53.0, 55.6, () => control("vocoder", "Vocoder_Formant"), 0.17, 0.85);
        turn(61.0, 62.6, () => control("vocoder", "Vocoder_Formant"), 0.85, 0.5);

        // AF Poly: zwei Chöre im Wechsel.
        editor(64.0, "poly.vocoder-machine-choir");
        editor(72.0, "poly.vocoder-dance");
        editor(80.0, "poly.vocoder-machine-choir");
        editor(88.0, "poly.vocoder-dance");

        // Effekt auf der Fläche, gespielt vom Schlagzeug.
        at(96.0, "Effekt", () =>
        {
            main.ShowTrackDevicesCommand.Execute(pad());
            main.Arrangement.ZoomToFitCommand.Execute(null);
            main.DockHeight = 470.0;
            _script.Target = "main";
        });
        at(112.0, "Routing", () => main.ActiveView = WorkspaceView.Routing);

        // Wer spricht: Satz, Mikrofon, getippter Satz.
        at(128.0, "Ansicht", () => main.ActiveView = WorkspaceView.Arrangement);
        editor(128.0, "mono.vocoder-talking-robot");
        point(130.0, () => new FilmFocus(voice(), "Named", RackName: "Voice"));
        at(131.4, "Menü auf", () => FilmPointer.Menu = new FilmFocus(voice()));
        pointMenu(132.4, "Dance with the machines");
        pointMenu(134.4, "Silver stars above the city");
        at(137.0, "Satz", () =>
        {
            voice().SourceMenu.First(entry => entry.Title == "Silver stars above the city").Command!.Execute(null);
            FilmPointer.Menu = null;
        });
        point(140.6, () => new FilmFocus(voice(), "Named", RackName: "Microphone"));
        at(142.0, "Mikrofon", () =>
        {
            FilmPointer.IsPressed = true;
            voice().IsMicrophone = true;
            FilmInput.Start(0.0, 24_000);
        });
        at(142.4, "Loslassen", () => FilmPointer.IsPressed = false);
        point(144.0, () => null);
        point(151.0, () => new FilmFocus(voice(), "Named", RackName: "Phrase"));
        at(152.0, "Satz", () =>
        {
            FilmInput.Stop();
            voice().IsPhrase = true;
            stage.ShowPrompt("Voice_TypePhrase", "Voice_PhraseLabel", string.Empty, [new PromptChoice("Voice_PhraseVoice", ["Microsoft Zira (English)", "Microsoft Hedda (Deutsch)"], 0)]);
            FilmPointer.Focus = null;
            _script.Overlay = "prompt";
        });
        for (int length = 1; length <= TypedPhrase.Length; length++)
        {
            string typed = TypedPhrase[..length];
            at(153.4 + (length * 0.25), "Taste", () => stage.SetPromptText(typed));
        }

        at(159.9, "Dialog zu", () =>
        {
            stage.ClosePrompt();
            _script.Overlay = string.Empty;
            track("mono.vocoder-talking-robot").Runtime.Definition.VoiceSource!.BuiltInIdentifier = "engine-room";
            audio.Engine!.RefreshVoices();
        });

        // AF Rack im Build-up, danach die Stimme allein.
        editor(160.0, "rack.vocoder-stutter");
        editor(188.0, "mono.vocoder-giant-bass");

        // Klänge, Mitsingen, Modulation.
        editor(192.0, "poly.vocoder-machine-choir");
        at(192.0, "Klänge", () =>
        {
            PolyEditorViewModel poly = shown().PolyEditor!;
            poly.IsPresetsPage = true;
            poly.Presets.SelectedCategory = poly.Presets.Categories.First(category => category.Key.Contains("Vocoder", StringComparison.Ordinal));
        });
        editor(208.0, "mono.vocoder-expressive");
        at(208.0, "Mitsingen", () =>
        {
            // Nur zu sehen: Die Spur ist leise, damit der Song bleibt, wie er ist.
            track("mono.vocoder-expressive").VolumeDecibels = -100.0;
            voice().IsMicrophone = true;
            FilmInput.Start(0.0, 0);
        });
        at(219.6, "Einspielung", () => FilmInput.Start(0.0, 0));
        at(231.2, "Einspielung", () => FilmInput.Start(0.0, 0));
        at(240.0, "Einspielung aus", () => FilmInput.Stop());
        point(210.0, () => new FilmFocus(stripControl("Vocoder_PitchMode")));
        at(212.0, "Stimme folgen", () =>
        {
            FilmPointer.IsPressed = true;
            ((MonoChoiceViewModel)stripControl("Vocoder_PitchMode")).Select((int)VocoderPitchMode.Voice);
        });
        at(212.4, "Loslassen", () => FilmPointer.IsPressed = false);
        turn(215.0, 218.0, () => stripControl("Vocoder_PitchSnap"), 0.8, 1.0);
        at(224.0, "Modul Filter", () =>
        {
            shown().SelectedModuleId = "filter";
            ((MonoKnobViewModel)filterKnob()).Position = 0.42;
        });
        point(224.6, () => new FilmFocus(source(), "Quelle"));
        at(226.4, "Greifen", () =>
        {
            FilmPointer.IsPressed = true;
            FilmPointer.Drag = new FilmDrag(source(), (IModulationDropTarget)filterKnob(), 0.0);
        });
        _script.Ramp(226.5, 231.0, part =>
        {
            if (FilmPointer.Drag is { } drag)
            {
                FilmPointer.Drag = drag with { Share = InstrumentTour.Ease(part) };
            }
        });
        at(232.0, "Ablegen", () =>
        {
            ((IModulationDropTarget)filterKnob()).AcceptModulation(source());
            FilmPointer.Drag = null;
            FilmPointer.IsPressed = false;
            FilmPointer.Focus = new FilmFocus(filterKnob());
        });
        point(236.0, () => null);
        at(240.0, "Schluss", () =>
        {
            main.IsDockHidden = true;
            main.Arrangement.ZoomToFitCommand.Execute(null);
            _script.Target = "main";
        });
        at(SongBeats, "Ende", () => { });
        audio.Engine!.SeekToBeat(0.0);
        audio.Engine!.Play();
        return _script;
    }

    private void at(double beat, string name, Action act) => _script.At(beat, name, act);

    private void point(double beat, Func<FilmFocus?> focus) => at(beat, "Zeiger", () => FilmPointer.Focus = focus());

    private void pointMenu(double beat, string title) => point(beat, () => new FilmFocus(null, "MenuItem", RackName: title));

    private TrackViewModel track(string preset) => main.Tracks.First(candidate => candidate.Runtime.Definition.PresetIdentifier == preset);

    private TrackViewModel pad() => main.Tracks.First(candidate => candidate.Runtime.Definition.Effects.Any(effect => effect.Kind == "vocoder"));

    private InstrumentEditorViewModel shown() => main.InstrumentEditors.First(window => "editor:" + window.Track.Name == _script.Target);

    private VoiceSourceViewModel voice() => shown().VoiceSource!;

    // Öffnet das Fenster eines Instruments mit dem Vocoder und dem Reiter „Stimme“.
    private void editor(double beat, string preset) => at(beat, "Fenster " + preset, () =>
    {
        TrackViewModel wanted = track(preset);
        FilmPointer.Focus = null;
        main.SelectTrack(wanted);
        main.OpenInstrumentEditor(wanted);
        _script.Target = "editor:" + wanted.Name;
        shown().SelectedModuleId = "vocoder";
        shown().MonoEditor?.ModulationStrip.Select("voice");
        shown().PolyEditor?.ModulationStrip.Select("voice");
    });

    private MonoControlViewModel control(string module, string label)
        => (shown().MonoEditor?.SignalPath ?? shown().PolyEditor!.SignalPath).Modules.First(candidate => candidate.Id == module).Section.AllControls.First(candidate => candidate.LabelKey == label);

    private MonoControlViewModel filterKnob()
    {
        SoundModuleViewModel filter = shown().MonoEditor!.SignalPath.Modules.First(candidate => candidate.Id == "filter");
        return filter.Section.AllControls.Concat(filter.HeadControls).Select(candidate => candidate is MonoSharedSlotViewModel shared ? shared.Current : candidate)
            .OfType<MonoKnobViewModel>().First(candidate => candidate.LabelKey.Contains("Cutoff", StringComparison.Ordinal));
    }

    private ModulationGroupViewModel strip() => (ModulationGroupViewModel)shown().MonoEditor!.ModulationStrip.Tabs.First(tab => tab.Id == "voice").Content;

    private MonoControlViewModel stripControl(string label) => strip().Sections.SelectMany(section => section.AllControls).First(candidate => candidate.LabelKey == label);

    private IModulationDragSource source() => strip().Sources[0];

    // Dreht einen Regler von einer Stellung zur anderen.
    private void turn(double from, double to, Func<MonoControlViewModel> knob, double start, double end)
    {
        point(from - 1.4, () => new FilmFocus(knob()));
        at(from, "Greifen", () => FilmPointer.IsPressed = true);
        _script.Ramp(from + 0.01, to, part => ((MonoKnobViewModel)knob()).Position = InstrumentTour.Mix(start, end, InstrumentTour.Ease(part)));
        at(to + 0.1, "Loslassen", () => FilmPointer.IsPressed = false);
    }
}
