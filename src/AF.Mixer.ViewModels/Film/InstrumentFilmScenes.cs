using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.ViewModels.Film;

/// <summary>Vierter Film: alle zwölf Instrumente im Einzelnen, ein Kapitel je Instrument.</summary>
public sealed partial class InstrumentFilmScenes(MainViewModel main, IFilmAudio audio)
{
    /// <summary>Die Kapitel in der Reihenfolge des Films.</summary>
    public static IReadOnlyList<string> Scenes { get; } =
        ["i_intro", "i_pads", "i_organ", "i_mono", "i_keys", "i_poly", "i_fm", "i_wave", "i_saw", "i_sampler", "i_gm", "i_rack", "i_swarm", "i_outro"];

    /// <summary>Bereitet eine Szene vor.</summary>
    public FilmScript Create(string name)
    {
        main.Complexity.SetAll(ComplexityLevel.Expert);
        main.IsBrowserVisible = false;
        main.VirtualKeyboard.IsShown = false;
        main.ActiveView = WorkspaceView.Arrangement;
        FilmPointer.Grab = null;
        FilmPointer.Focus = null;
        FilmPointer.Drag = null;
        FilmPointer.IsPressed = false;
        FilmPointer.Zoom = 1.0;
        return name switch
        {
            "i_intro" => intro(),
            "i_pads" => pads(),
            "i_organ" => organ(),
            "i_mono" => mono(),
            "i_keys" => keys(),
            "i_poly" => poly(),
            "i_fm" => fm(),
            "i_wave" => wave(),
            "i_saw" => saw(),
            "i_sampler" => sampler(),
            "i_gm" => generalMidi(),
            "i_rack" => rack(),
            "i_swarm" => swarm(),
            _ => outro(),
        };
    }

    // ===== AF Mono =====

    private FilmScript mono()
    {
        TourChord[] chords = [new(33, [57, 60, 64]), new(29, [57, 60, 65]), new(36, [55, 60, 64]), new(31, [55, 59, 62])];
        InstrumentTour tour = new(main, audio, "AF Mono", InstrumentKind.MonoSynth, "mono.round-bass", 100.0, chords)
        {
            KeyRoot = 9, IsMinor = true, Style = TourStyle.Bass, Velocity = 0.8, Gain = 6.0,
            Line = [(0, 1.5, 57), (1.5, 0.5, 60), (2, 2, 64), (4, 1.5, 65), (5.5, 0.5, 64), (6, 2, 60), (8, 1.5, 64), (9.5, 0.5, 62), (10, 2, 60), (12, 1.5, 62), (13.5, 0.5, 60), (14, 1.75, 59)],
        };
        tour.Say(16, "One voice, full attention", "A monophonic synthesizer in the tradition of the great analog machines");
        tour.Say(8, "The signal path", "Nine modules from left to right, click one to open it");
        foreach ((double beat, string module) in new[] { (1.0, "osc1"), (2.5, "mixer"), (4.0, "filter"), (5.5, "amp") })
        {
            tour.Module(beat, module);
        }

        tour.Say(12, "Three oscillators", "The shape glides from triangle through sawtooth to pulse");
        tour.Module(0.8, "osc1");
        tour.Swing(3.0, 10.5, "osc1", "Mono_Shape", 1.0);
        tour.Say(12, "Detune the second one", "A few cents apart, and the two waves start to beat against each other");
        tour.Module(0.8, "osc2");
        tour.Swing(3.0, 10.5, "osc2", "Mono_Fine", 0.66);
        tour.Say(12, "Mixer", "Sub oscillator, noise, ring modulation and feedback for extra weight");
        tour.Module(0.8, "mixer");
        tour.TurnTo(2.6, 5.5, "mixer", "Mono_SubLevel", 0.7);
        tour.Swing(7.0, 11.0, "mixer", "Mono_MixerDrive", 0.6);
        tour.Say(16, "The filter", "Cutoff decides how bright the sound is, resonance adds the voice");
        tour.Module(0.8, "filter");
        tour.TurnTo(2.6, 6.0, "filter", "Mono_Cutoff", 0.34);
        tour.TurnTo(6.6, 10.5, "filter", "Mono_Cutoff", 0.62);
        tour.Swing(12.0, 15.4, "filter", "Mono_Resonance", 0.62);
        tour.Say(16, "Four filter characters", "Ladder, MS, Curtis and Multimode: same notes, different attitude");
        tour.Choose(4.0, "filter", "Mono_FilterCharacter", 1);
        tour.Choose(8.0, "filter", "Mono_FilterCharacter", 2);
        tour.Choose(12.0, "filter", "Mono_FilterCharacter", 3);
        tour.Say(12, "Filter envelope", "A short decay makes the bass pluck, a long one lets it breathe");
        tour.Choose(0.5, "filter", "Mono_FilterCharacter", 0);
        tour.Module(1.6, "filterEnv");
        tour.TurnTo(3.6, 6.2, "filterEnv", "Mono_Decay", 0.36);
        tour.TurnTo(7.6, 11.0, "filterEnv", "Mono_Decay", 0.72);

        tour.Say(12, "Glide", "Notes slide into each other, always or only when played legato");
        tour.Module(0.8, "play");
        tour.Choose(2.0, "play", "Mono_GlideMode", 1);
        tour.TurnTo(3.6, 6.0, "play", "Mono_GlideTime", 0.42);
        tour.TurnTo(9.0, 11.4, "play", "Mono_GlideTime", 0.02);
        tour.Style = TourStyle.Hold;
        tour.Chords = [new(33, [45]), new(29, [41]), new(36, [48]), new(31, [43])];
        tour.Velocity = 0.85;
        tour.Sound("mono.smooth-bass", -6.0);
        tour.Say(8, "Modulation by drag and drop", "Every LFO, envelope or macro is a source you can pick up with the mouse");
        tour.Tab(1.5, "lfo1");
        tour.Say(12, "Drag LFO 1 onto Cutoff", "Dashed fields mark every possible target, the tag shows what you will get");
        tour.Drag(0.4, "lfo1", "filter", "Mono_Cutoff", 0, 5.6);
        tour.Say(12, "That is all it takes", "The LFO now moves the filter, and the ring around the knob shows how far");
        tour.Point(0.5, () => new FilmFocus(tour.Control("filter", "Mono_Cutoff")), 1.55);
        tour.Say(12, "Change the speed", "From a slow sweep to a fast wobble while the note is held");
        tour.TurnSource(2.0, 6.0, "lfo1", "Mono_LfoRate", 0.72);
        tour.TurnSource(7.2, 11.0, "lfo1", "Mono_LfoRate", 0.42);

        tour.Chords = chords;
        tour.Style = TourStyle.Melody;
        tour.Velocity = 0.75;
        tour.Sound("mono.morph-pad", -8.0);
        tour.Style = TourStyle.Drone;
        tour.Say(24, "Four sounds, one pad", "Put a preset into each corner and blend between them with the mouse");
        tour.Tab(1.0, "morph");
        morph(tour, 4.0, 23.0, () => tour.Editor.MonoEditor!.Pad);
        tour.Style = TourStyle.Melody;
        gallery(tour, 16, ("mono.soft-flute", TourStyle.Melody, 0, -7.0, "Soft Flute", "66 factory sounds, played with the same melody"),
            ("mono.singing-lead", TourStyle.Melody, 0, -9.0, "Singing Lead", "Round and vocal, with a gentle glide"));
        gallery(tour, 8, ("mono.funk-pulse", TourStyle.Bass, 0, -6.0, "Funk Pulse", "Short, dry and percussive"),
            ("mono.arp-pluck", TourStyle.Arpeggio, 0, -8.0, "Arp Pluck", "Made for patterns"),
            ("mono.wide-strings", TourStyle.Drone, 0, -8.0, "Wide Strings", "A mono synth can be a wide pad, too"));
        tour.Sound("mono.rubber-bass", -5.0);
        tour.Style = TourStyle.Bass;
        tour.Shift = 0;
        tour.Say(32, "In a track", "AF Mono plays the bass line below electric piano and drums");
        tour.Support("Keys", InstrumentKind.Keys, "keys.suitcase-tine", -13.0, tour.Start, tour.End, TourStyle.Comp);
        softDrums(tour, "pads.hiphop-jazz-hop", -13.0);
        return tour.Build();
    }

    // ===== AF Poly =====

    private FilmScript poly()
    {
        TourChord[] chords = [new(38, [57, 62, 66, 69]), new(35, [59, 62, 66, 69]), new(31, [55, 59, 62, 66]), new(33, [57, 61, 64, 69])];
        InstrumentTour tour = new(main, audio, "AF Poly", InstrumentKind.Poly, "poly.obx-warm-strings", 96.0, chords)
        {
            KeyRoot = 2, Style = TourStyle.Hold, Velocity = 0.75, Gain = 6.0,
            Line = [(0, 1.5, 66), (1.5, 0.5, 69), (2, 2, 74), (4, 1.5, 73), (5.5, 0.5, 71), (6, 2, 69), (8, 1.5, 71), (9.5, 0.5, 69), (10, 2, 66), (12, 3, 64)],
        };
        tour.Say(16, "Chords with character", "A polyphonic synthesizer with the sound of four classic models");
        tour.Say(16, "Four models in one", "P-5, JP-8, OB-X and JU-60 differ in oscillators, filter and envelopes");
        foreach ((double beat, int model) in new[] { (1.5, 0), (5.0, 1), (9.0, 2), (12.6, 3) })
        {
            tour.Point(Math.Max(0.0, beat - 1.0), () => new FilmFocus(tour.Editor.PolyEditor!.Models[model]), 1.5);
            tour.Do(beat, "Modell " + model, () => tour.Editor.PolyEditor!.Models[model].SelectCommand.Execute(null));
        }

        tour.Sound("poly.p5-soft-pad", -6.0);
        tour.Say(12, "Two oscillators", "Blend sawtooth, pulse and triangle freely");
        tour.Module(0.8, "osc1");
        tour.Swing(2.6, 6.0, "osc1", "Poly_Pulse", 1.0);
        tour.Swing(7.6, 11.2, "osc1", "Poly_Triangle", 1.0);
        tour.Say(12, "Between the oscillators", "Cross modulation and sync, from subtle motion to metal");
        tour.Module(0.8, "between");
        tour.Swing(2.8, 10.0, "between", "Poly_CrossMod", 0.28);
        tour.Say(16, "Filter", "Five filter types; this sweep shows the range of the cutoff");
        tour.Module(0.8, "filter");
        tour.TurnTo(2.6, 7.0, "filter", "Mono_Cutoff", 0.26);
        tour.TurnTo(8.0, 14.6, "filter", "Mono_Cutoff", 0.72);
        tour.Say(16, "Voices", "Unison stacks up to 16 voices per note; Vintage lets them drift apart");
        tour.Module(0.8, "voices");
        tour.TurnTo(2.6, 6.5, "voices", "Wave_Unison", 0.34);
        tour.TurnTo(8.0, 13.0, "voices", "Poly_Vintage", 0.8);

        tour.Say(16, "Amplitude envelope", "From a soft swell to a short, plucked chord");
        tour.Module(0.6, "ampEnvelope");
        tour.TurnTo(2.0, 5.0, "ampEnvelope", "Mono_Attack", 0.72);
        tour.TurnTo(8.2, 10.0, "ampEnvelope", "Mono_Attack", 0.05);
        tour.TurnTo(11.2, 14.5, "ampEnvelope", "Mono_Sustain", 0.1);
        tour.Sound("poly.ju60-strings", -6.0);
        tour.Say(12, "Drag LFO 2 onto Pulse width", "Pick up the source, drop it on the knob, done");
        tour.Do(0.0, "Puls", () =>
        {
            ((MonoKnobViewModel)tour.Control("osc1", "Poly_Pulse")).Position = 1.0;
            ((MonoKnobViewModel)tour.Control("osc1", "Poly_Saw")).Position = 0.0;
        });
        tour.Drag(0.4, "lfo2", "osc1", "Mono_PulseWidth", 0, 5.0);
        tour.Say(12, "Movement in every chord", "The width of the pulse wave now breathes with the LFO");
        tour.Point(0.5, () => new FilmFocus(tour.Control("osc1", "Mono_PulseWidth")), 1.55);
        tour.TurnSource(3.0, 6.0, "lfo2", "Wave_LfoRate", 0.6);
        tour.TurnSource(7.4, 11.0, "lfo2", "Wave_LfoRate", 0.35);
        tour.Say(12, "The matrix keeps track", "Every connection is listed here, with source, target, amount and curve");
        tour.Tab(1.0, "matrix");
        tour.Say(12, "Effects on board", "Chorus, delay and reverb belong to the sound and are saved with it");
        tour.Wide();
        tour.Do(0.4, "Effekte", () => tour.Editor.PolyEditor!.Page = PolyEditorPage.Effects);
        tour.Do(11.6, "Klang", () => tour.Editor.PolyEditor!.Page = PolyEditorPage.Sound);
        gallery(tour, 8, ("poly.p5-soft-horn-brass", TourStyle.Half, 0, -7.0, "Soft Horn Brass", "132 factory sounds to start from"),
            ("poly.jp8-glass-keys", TourStyle.Arpeggio, 0, -8.0, "Glass Keys", "Clear and percussive"),
            ("poly.obx-binaural-choir", TourStyle.Hold, 0, -7.0, "Binaural Choir", "Best with headphones"),
            ("poly.ju60-house-chord", TourStyle.Comp, 0, -8.0, "House Chord", "One preset, one groove"),
            ("poly.juno60-piano-1", TourStyle.Ballad, 0, -8.0, "Juno 60 Piano", "The original factory bank is included"),
            ("poly.dual-brass-strings", TourStyle.Hold, 0, -8.0, "Brass and Strings", "Two complete layers, stacked or split"));
        tour.Sound("poly.split-bass-pad", -8.0);
        tour.Style = TourStyle.Ballad;
        tour.Say(16, "Two layers", "Layer B is a second, complete synthesizer: stacked, or split across the keyboard");
        tour.Tab(1.0, "layers");
        tour.Say(12, "Find sounds quickly", "The browser sorts by category, remembers favorites and stores your own");
        tour.Wide();
        tour.Do(0.4, "Presets", () => tour.Editor.PolyEditor!.Page = PolyEditorPage.Presets);
        tour.Do(11.6, "Klang", () => tour.Editor.PolyEditor!.Page = PolyEditorPage.Sound);
        tour.Sound("poly.p5-vintage-pad", -7.0);
        tour.Style = TourStyle.Hold;
        tour.Shift = 0;
        tour.Say(32, "In a track", "Pad, arpeggio and brass melody, all from AF Poly");
        tour.Support("Arp", InstrumentKind.Poly, "poly.jp8-glass-keys", -16.0, tour.Start, tour.End, TourStyle.Arpeggio);
        tour.Support("Brass", InstrumentKind.Poly, "poly.p5-soft-horn-brass", -12.0, tour.Start + 16.0, tour.End, TourStyle.Melody, -12);
        tour.Support("Bass", InstrumentKind.MonoSynth, "mono.round-bass", -12.0, tour.Start, tour.End, TourStyle.LongBass);
        softDrums(tour, "pads.pop-ballad", -14.0);
        return tour.Build();
    }

    // ===== AF Saw =====

    private FilmScript saw()
    {
        TourChord[] chords = [new(33, [57, 60, 64, 69]), new(29, [57, 60, 65, 69]), new(36, [55, 60, 64, 67]), new(31, [55, 59, 62, 67])];
        InstrumentTour tour = new(main, audio, "AF Saw", InstrumentKind.Supersaw, "saw.pad.warm", 122.0, chords)
        {
            KeyRoot = 9, IsMinor = true, Style = TourStyle.Hold, Velocity = 0.75, Gain = 6.0,
            Line = [(0, 1.5, 64), (1.5, 1, 69), (2.5, 1.5, 72), (4, 1.5, 72), (5.5, 1, 69), (6.5, 1.5, 65), (8, 1.5, 67), (9.5, 1, 72), (10.5, 1.5, 76), (12, 1.5, 74), (13.5, 1, 71), (14.5, 1.4, 67)],
        };
        tour.Say(20, "Wide by design", "One wave, multiplied and detuned: the sound of trance and modern pop");
        tour.Say(16, "Stack A", "From a single wave up to nine per note");
        tour.Module(0.8, "stackA");
        tour.TurnTo(2.6, 5.0, "stackA", "Saw_StackVoices", 0.0);
        tour.TurnTo(8.0, 14.0, "stackA", "Saw_StackVoices", 1.0);
        tour.Say(16, "Detune", "A little sounds rich, a lot sounds huge");
        tour.Swing(2.0, 14.0, "stackA", "Saw_Detune", 0.85);
        tour.Say(12, "Width", "Spreads the waves from the center to the edges");
        tour.TurnTo(1.6, 5.0, "stackA", "Saw_Width", 0.0);
        tour.TurnTo(6.4, 10.4, "stackA", "Saw_Width", 1.0);
        tour.Say(16, "Stack B", "A second stack an octave above adds the shine");
        tour.Module(0.8, "stackB");
        tour.TurnTo(3.0, 9.0, "stackB", "Saw_Level", 0.5);
        tour.Say(16, "Filter", "The classic build-up is one long turn of this knob");
        tour.Module(0.8, "filter");
        tour.TurnTo(2.2, 4.4, "filter", "Mono_Cutoff", 0.24);
        tour.TurnTo(5.0, 15.2, "filter", "Mono_Cutoff", 0.8);
        tour.Say(12, "Sub and noise", "A clean fundamental below the stack, and some air above it");
        tour.Module(0.8, "sub");
        tour.TurnTo(2.4, 5.4, "sub", "Mono_SubLevel", 0.55);
        tour.Swing(7.0, 11.4, "sub", "Mono_NoiseLevel", 0.12);
        tour.Sound("saw.gate.trance-1", -8.0);
        tour.Say(20, "Trance gate", "Chops held chords into a rhythm, step by step");
        tour.Module(0.8, "gate");
        tour.Choose(8.0, "gate", "Saw_GatePattern", 3);
        tour.Swing(12.0, 19.0, "gate", "Saw_GateLength", 0.2);
        tour.Sound("saw.pump.pad", -7.0);
        tour.Say(16, "Pump", "Sidechain movement without a compressor or a kick");
        tour.Module(0.8, "pump");
        tour.Swing(3.0, 14.5, "pump", "Saw_PumpDepth", 0.0);

        tour.Sound("saw.pad.slow-rise", -7.0);
        tour.Say(16, "Drag LFO 1 onto Detune", "All matching knobs light up as soon as you start dragging");
        tour.Drag(0.4, "lfo1", "stackA", "Saw_Detune", 0, 8.0);
        tour.Say(16, "The stack begins to breathe", "You can stack several sources on one knob, up to 16 connections in total");
        tour.Point(0.5, () => new FilmFocus(tour.Control("stackA", "Saw_Detune")), 1.55);
        tour.Tab(8.0, "matrix");
        tour.Sound("saw.pad.shimmer", -9.0);
        tour.Say(16, "Effects on board", "Drive, chorus, delay and reverb are saved with the sound");
        tour.Do(0.4, "Effekte", () => tour.Editor.SawEditor!.Page = SawEditorPage.Effects);
        tour.Do(15.6, "Klang", () => tour.Editor.SawEditor!.Page = SawEditorPage.Sound);
        gallery(tour, 16, ("saw.chords.soft", TourStyle.Comp, 0, -9.0, "Soft Chords", "68 factory sounds"),
            ("saw.pluck.crystal", TourStyle.Arpeggio, 0, -9.0, "Crystal Pluck", "Short notes with a bright start"),
            ("saw.pad.strings", TourStyle.Hold, 0, -8.0, "Saw Strings", "Slow attack, wide stage"),
            ("saw.bass.rolling", TourStyle.Bass, 0, -8.0, "Rolling Bass", "Works in the low end as well"));
        tour.Sound("saw.lead.soft", -10.0);
        tour.Style = TourStyle.Song;
        tour.Shift = 0;
        tour.Say(48, "In a track", "Lead, chords and bass from AF Saw");
        tour.Support("Pump", InstrumentKind.Supersaw, "saw.pump.chords", -16.0, tour.Start, tour.End, TourStyle.Hold);
        tour.Support("Pluck", InstrumentKind.Supersaw, "saw.pluck.soft", -18.0, tour.Start + 16.0, tour.End, TourStyle.FastArpeggio);
        tour.Support("Bass", InstrumentKind.Supersaw, "saw.bass.sub", -13.0, tour.Start, tour.End, TourStyle.Bass);
        tour.Drums("pads.pop-dance", -16.0, tour.Start + 16.0, tour.End, (36, "x...x...x...x..."), (38, "....x.......x..."), (42, "..o...o...o...oo"));
        return tour.Build();
    }

    // ===== AF Wave =====

    private FilmScript wave()
    {
        TourChord[] chords = [new(36, [55, 60, 63, 67]), new(32, [56, 60, 63, 68]), new(39, [55, 58, 63, 67]), new(34, [53, 58, 62, 65])];
        InstrumentTour tour = new(main, audio, "AF Wave", InstrumentKind.Wavetable, "wave.warm-pad", 104.0, chords)
        {
            KeyRoot = 0, IsMinor = true, Style = TourStyle.Hold, Velocity = 0.75, Gain = 6.0,
            Line = [(0, 2, 67), (2, 1, 70), (3, 1, 72), (4, 3, 68), (7, 1, 67), (8, 2, 67), (10, 1, 63), (11, 1, 65), (12, 3, 62)],
        };
        tour.Say(16, "Waves in motion", "A wavetable synthesizer with three oscillators and 120 tables");
        tour.Say(20, "Wave position", "A table is a stack of waves, and this knob travels through it");
        tour.Module(0.8, "oscA");
        tour.TurnTo(2.6, 9.0, "oscA", "Wave_Position", 1.0);
        tour.TurnTo(10.5, 18.5, "oscA", "Wave_Position", 0.1);
        tour.Say(16, "120 tables", "Step through the library while the chord keeps playing");
        foreach (double beat in new[] { 3.0, 7.0, 11.0 })
        {
            tour.Do(beat, "Tabelle", () =>
            {
                FilmPointer.Zoom = 1.55;
                tour.Editor.WaveEditor!.OscillatorA.NextTableCommand.Execute(null);
            });
        }

        tour.Say(16, "Warp", "Bends the wave before it is played: 21 ways to do it");
        tour.Choose(1.4, "oscA", "Wave_Warp1", 6);
        tour.Swing(3.4, 14.5, "oscA", "Wave_Warp1Amount", 0.7);
        tour.Say(16, "Unison inside every oscillator", "Up to 16 copies, detuned and spread, each at its own table position");
        tour.TurnTo(2.0, 6.0, "oscA", "Wave_Unison", 0.45);
        tour.Swing(8.0, 14.6, "oscA", "Wave_Detune", 0.7);
        tour.Say(16, "Draw your own", "Set the overtones by hand, or turn an audio file into a table");
        tour.Wide();
        tour.Do(0.4, "Tabellen", () => tour.Editor.WaveEditor!.Page = WaveEditorPage.Tables);
        tour.Glide(3.0, 14.0, part =>
        {
            // Obertöne von links nach rechts: ungerade kräftig, gerade leise, nach oben abnehmend.
            WaveTableEditorViewModel tables = tour.Editor.WaveEditor!.Tables;
            int last = (int)(part * (WaveTableEditorViewModel.HarmonicCount - 1));
            for (int harmonic = Math.Max(0, last - 2); harmonic <= last; harmonic++)
            {
                tables.SetValue(harmonic, Math.Exp(-harmonic / 9.0) * (harmonic % 2 == 0 ? 1.0 : 0.35));
            }
        });
        tour.Do(14.2, "Ende", () => tour.Editor.WaveEditor!.Tables.EndEdit());
        tour.Do(15.7, "Klang", () => tour.Editor.WaveEditor!.Page = WaveEditorPage.Sound);
        tour.Sound("wave.pwm-strings", -7.0);
        tour.Say(12, "Two filters", "In series, in parallel or one per side, with formant, comb and phaser types");
        tour.Module(0.8, "filter1");
        tour.Do(1.8, "Filter an", () => switchOn(tour, "filter1"));
        tour.TurnTo(3.0, 6.0, "filter1", "Wave_Cutoff", 0.35);
        tour.TurnTo(7.0, 11.0, "filter1", "Wave_Cutoff", 0.75);

        tour.Sound("wave.basic", -9.0);
        tour.Style = TourStyle.Arpeggio;
        tour.Say(12, "Draw a pattern", "The step sequencer is a modulation source, too");
        tour.Tab(0.8, "steps");
        tour.Glide(2.0, 10.0, part =>
        {
            double[] pattern = [0.9, -0.6, 0.3, -0.9, 0.7, 0.1, -0.4, 0.8, -0.8, 0.5, -0.2, 0.9, -0.7, 0.2, 0.6, -0.5];
            ((ModulatorViewModel)tour.Source("steps", 0)).BarEditor!.SetValue((int)(part * 15.0), pattern[(int)(part * 15.0)]);
        });
        tour.Say(16, "Drag the steps onto Position", "Four LFOs, four envelopes, steps and macros are all ready to grab");
        tour.Drag(0.4, "steps", "oscA", "Wave_Position", 0, 7.6);
        tour.Say(16, "A rhythm inside the sound", "Each step now jumps to another place in the table");
        tour.Point(0.5, () => new FilmFocus(tour.Control("oscA", "Wave_Position")), 1.55);
        tour.Wide(9.0);
        tour.Sound("wave.morph-keys", -7.0);
        tour.Style = TourStyle.Comp;
        tour.Say(24, "Morph pad", "Four complete sounds in the corners, one movement between them");
        tour.Tab(1.0, "morph");
        morph(tour, 4.0, 23.0, () => tour.Editor.WaveEditor!.Pad);
        tour.Say(12, "Effects on board", "A complete rack behind the synthesizer, and its knobs are drop targets, too");
        tour.Wide();
        tour.Do(0.4, "Effekte", () => tour.Editor.WaveEditor!.Page = WaveEditorPage.Effects);
        tour.Do(11.6, "Klang", () => tour.Editor.WaveEditor!.Page = WaveEditorPage.Sound);
        gallery(tour, 8, ("wave.glass-pad", TourStyle.Hold, 0, -7.0, "Glass Pad", "64 factory sounds"),
            ("wave.e-piano", TourStyle.Comp, 0, -7.0, "E-Piano", "Bells and keys"),
            ("wave.aah-choir", TourStyle.Hold, 0, -7.0, "Aah Choir", "Voices made of spectra"),
            ("wave.harp", TourStyle.Arpeggio, 0, -7.0, "Harp", "Plucked and natural"),
            ("wave.pulse-motion", TourStyle.Hold, 0, -8.0, "Pulse Motion", "Rhythm built in"),
            ("wave.ooh-pad", TourStyle.Hold, 0, -7.0, "Ooh Pad", "Soft and human"));
        tour.Sound("wave.strings-pad", -8.0);
        tour.Style = TourStyle.Hold;
        tour.Shift = 0;
        tour.Say(32, "In a track", "Strings, harp, soft lead and sub bass, all AF Wave");
        tour.Support("Harp", InstrumentKind.Wavetable, "wave.harp", -14.0, tour.Start, tour.End, TourStyle.Arpeggio);
        tour.Support("Lead", InstrumentKind.Wavetable, "wave.soft-lead", -15.0, tour.Start + 16.0, tour.End, TourStyle.Melody, 0);
        tour.Support("Sub", InstrumentKind.Wavetable, "wave.sub-foundation", -15.0, tour.Start, tour.End, TourStyle.LongBass);
        softDrums(tour, "pads.trap-cloud", -15.0);
        return tour.Build();
    }

    // ===== FM Synth =====

    private FilmScript fm()
    {
        TourChord[] chords = [new(41, [57, 60, 64, 65]), new(38, [57, 60, 62, 65]), new(34, [58, 62, 65, 69]), new(36, [55, 58, 62, 64])];
        InstrumentTour tour = new(main, audio, "FM Synth", InstrumentKind.FmSynth, "fm.tine-epiano", 92.0, chords)
        {
            KeyRoot = 5, Style = TourStyle.Comp, Velocity = 0.75, Gain = 6.0,
            Line = [(0, 1.5, 69), (1.5, 0.5, 72), (2, 2, 69), (4, 1.5, 65), (5.5, 0.5, 67), (6, 2, 69), (8, 1.5, 70), (9.5, 0.5, 69), (10, 2, 65), (12, 1.5, 67), (13.5, 0.5, 65), (14, 1.75, 64)],
        };
        tour.Say(16, "The sound of the eighties, and beyond", "Frequency modulation with eight operators and full DX7 compatibility");
        tour.Say(12, "The algorithm", "Operators at the bottom are heard, those above them shape the tone");
        tour.Module(0.8, "algorithm");
        tour.Module(5.0, "op1");
        tour.Module(7.0, "op2");
        tour.Say(12, "A modulator means brightness", "Operator 2 modulates operator 1: more level, more overtones");
        tour.Module(0.6, "op2");
        tour.TurnTo(2.6, 5.4, "op2", "Fm_OpLevel", 0.25);
        tour.TurnTo(6.6, 11.0, "op2", "Fm_OpLevel", 0.86);
        tour.Say(12, "Ratio", "Whole numbers sound harmonic, odd ones turn into bells");
        tour.Swing(2.0, 11.0, "op2", "Fm_OpFine", 0.45);
        tour.Say(12, "Envelopes for every operator", "Rates and levels work exactly as on the original");
        tour.Swing(2.0, 11.0, "op2", "Fm_OpRate2", 0.95);
        tour.Say(12, "Feedback", "One operator modulates itself, from sine to a buzzing edge");
        tour.Module(0.6, "algorithm");
        tour.Swing(2.0, 11.0, "algorithm", "Fm_FeedbackAmount", 0.95);
        tour.Say(12, "More than a DX7", "Operators can also be filters, ring modulators or wave folders");
        tour.Module(0.8, "filter");
        tour.Do(1.6, "Filter an", () => switchOn(tour, "filter"));
        tour.TurnTo(3.0, 6.0, "filter", "Fm_FilterCutoff", 0.4);
        tour.TurnTo(7.0, 11.0, "filter", "Fm_FilterCutoff", 0.85);

        tour.Sound("fm.glass-pad", -7.0);
        tour.Style = TourStyle.Hold;
        tour.Say(16, "Drag LFO 2 onto an operator", "Modulating a modulator changes the tone, not the volume");
        tour.Drag(0.4, "lfo2", "op2", "Fm_OpLevel", 0, 7.0);
        tour.Say(12, "Living glass", "The overtones now swell and fade on their own");
        tour.Point(0.5, () => new FilmFocus(tour.Control("op2", "Fm_OpLevel")), 1.55);
        tour.Say(12, "Three LFOs, two envelopes", "Set the speed, and connect it to as many operators as you like");
        tour.Tab(0.8, "envelopes");
        tour.Tab(4.6, "lfo1");
        tour.Tab(8.2, "matrix");
        tour.Say(12, "The original voices", "193 ROM voices are included, and SysEx files can be imported");
        tour.Wide();
        tour.Do(0.4, "Presets", () => tour.Editor.FmEditor!.Page = FmEditorPage.Presets);
        tour.Do(11.6, "Klang", () => tour.Editor.FmEditor!.Page = FmEditorPage.Sound);
        gallery(tour, 8, ("dx7rom.e-piano-1", TourStyle.Ballad, 0, -7.0, "E.PIANO 1", "You have heard this one before"),
            ("dx7rom.tub-bells", TourStyle.Half, 0, -8.0, "TUB BELLS", "Inharmonic by design"),
            ("fm.marimba", TourStyle.Arpeggio, 0, -6.0, "Marimba", "Wood instead of glass"),
            ("fm.punch-bass", TourStyle.Bass, 0, -7.0, "Punch Bass", "Short and dry"),
            ("dx7rom.strings-1", TourStyle.Hold, 0, -7.0, "STRINGS 1", "Soft ensemble"),
            ("dx7rom.harp-1", TourStyle.Arpeggio, 0, -6.0, "HARP 1", "Clear plucked strings"));
        gallery(tour, 8, ("fm.crystal-bells", TourStyle.Half, 0, -9.0, "Crystal Bells", "Made with all eight operators in mind"),
            ("fm8.air-choir", TourStyle.Hold, 0, -7.0, "Air Choir", "FM can be soft"));
        tour.Sound("fm8.vintage-tines", -7.0);
        tour.Style = TourStyle.Ballad;
        tour.Shift = 0;
        tour.Say(32, "In a track", "Electric piano, bass, flute and bells, all FM");
        tour.Support("Bass", InstrumentKind.FmSynth, "dx7rom.bass-1", -14.0, tour.Start, tour.End, TourStyle.LongBass);
        tour.Support("Flute", InstrumentKind.FmSynth, "dx7rom.flute-1", -14.0, tour.Start + 16.0, tour.End, TourStyle.Melody);
        tour.Support("Pad", InstrumentKind.FmSynth, "fm.glass-pad", -18.0, tour.Start, tour.End, TourStyle.Hold);
        softDrums(tour, "pads.pop-ballad", -14.0);
        return tour.Build();
    }

    // ===== Bausteine =====

    // Klänge nacheinander, jeder mit eigener Spielweise.
    private static void gallery(InstrumentTour tour, double beats, params (string Preset, TourStyle Style, int Shift, double Decibels, string Title, string Line)[] sounds)
    {
        int turn = 0;
        foreach ((string preset, TourStyle style, int shift, double decibels, string title, string line) in sounds)
        {
            tour.Sound(preset, decibels);
            tour.Style = style;
            tour.Shift = shift;
            tour.Say(beats, title, line);
            tour.Vary(0.1, turn++);
        }
    }

    // Leises Schlagzeug über den laufenden Abschnitt, ab dem fünften Takt mit Becken.
    private static void softDrums(InstrumentTour tour, string kit, double decibels)
        => tour.Drums(kit, decibels, tour.Start, tour.End, (36, "x.....x.x......."), (38, "....x.......x..."), (42, "x.o.x.o.x.o.x.oo"));

    // Fährt mit dem Zeiger über das X/Y-Pad: einmal an allen vier Ecken vorbei.
    private static void morph(InstrumentTour tour, double from, double to, Func<SoundPadViewModel> pad)
    {
        double across = 0.0;
        double up = 0.0;
        tour.Point(from - 1.2, () => new FilmFocus(pad(), "SoundPad", pad().X, 1.0 - pad().Y), 1.0);
        tour.Do(from, "Greifen", () =>
        {
            across = pad().X;
            up = pad().Y;
            FilmPointer.IsPressed = true;
        });
        tour.Glide(from + 0.01, to, part =>
        {
            double angle = (part * Math.Tau) - (0.75 * Math.PI);
            double blend = Math.Min(1.0, part * 8.0);
            double wantedAcross = Math.Clamp(0.5 + (0.68 * Math.Cos(angle)), 0.0, 1.0);
            double wantedUp = Math.Clamp(0.5 + (0.68 * Math.Sin(angle)), 0.0, 1.0);
            pad().MoveTo(InstrumentTour.Mix(across, wantedAcross, blend), InstrumentTour.Mix(up, wantedUp, blend));
            FilmPointer.Focus = new FilmFocus(pad(), "SoundPad", pad().X, 1.0 - pad().Y);
        });
        tour.Do(to + 0.05, "Loslassen", () => FilmPointer.IsPressed = false);
    }

    // Schaltet ein ausgeschaltetes Modul ein (der Knopf „Einschalten“ des Moduls).
    private static void switchOn(InstrumentTour tour, string module)
    {
        MonoControlViewModel locked = tour.Control(module, module == "filter" ? "Fm_FilterCutoff" : "Wave_Cutoff");
        if (locked.HasFix)
        {
            locked.FixCommand.Execute(null);
        }
    }
}
