using AF.Mixer.Model;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.ViewModels.Film;

/// <summary>Kapitel der Instrumente mit Aufnahmen, der Orgel, der Tasten, des Racks und des Schwarms; Anfang und Schluss.</summary>
public sealed partial class InstrumentFilmScenes
{
    private static readonly (int Note, string Pattern)[] s_boomBap = [(36, "X.....xo..X....."), (38, "....X.......X..o"), (42, "x.x.x.xox.x.x.x."), (46, "..............x.")];

    // ===== AF Pads =====

    private FilmScript pads()
    {
        TourChord[] chords = [new(38, [57, 60, 64, 65]), new(31, [58, 62, 65, 69]), new(36, [55, 58, 62, 64]), new(29, [57, 60, 64, 67])];
        InstrumentTour tour = new(main, audio, "AF Pads", InstrumentKind.Pads, "pads.hiphop-boom-bap", 90.0, chords) { KeyRoot = 5, Style = TourStyle.Rest, Gain = 6.0 };
        tour.Definition.VolumeDecibels = -9.0;
        beat(16, "Sixty-four pads", "A drum sampler with its own sounds, layers, effects and slicer", s_boomBap);
        beat(12, "Hit a pad, shape the pad", "Four banks of 16; the selected pad shows its details on the right", s_boomBap);
        pad(3.0, 38);
        pad(7.0, 42);
        pad(10.0, 36);
        beat(12, "Layers", "Up to four sounds per pad, switched by velocity, in turn or at random", s_boomBap);
        pad(0.8, 38, "layers");
        tour.Swing(3.6, 11.0, "layers", "Pads_LayerTune", 0.72);
        beat(12, "Pitch", "Tune the snare to the song, from deep and heavy to small and tight", s_boomBap);
        tour.Module(0.8, "pitch");
        tour.TurnTo(2.4, 5.4, "pitch", "Pads_Pitch", 0.36);
        tour.TurnTo(6.4, 10.6, "pitch", "Pads_Pitch", 0.54);
        beat(12, "Envelope and character", "Shorten the decay, add drive, or reduce the bit depth", s_boomBap);
        tour.Module(0.6, "character");
        tour.Swing(2.2, 6.0, "character", "Pads_BitDepth", 0.18);
        tour.Swing(7.2, 11.4, "character", "Pads_Drive", 0.7);
        beat(12, "Filter", "Low-pass, band-pass or high-pass, separately for every pad", s_boomBap);
        pad(0.4, 42, "filter");
        tour.Choose(2.4, "filter", "Pads_FilterType", 1);
        tour.Swing(4.0, 11.4, "filter", "Pads_Cutoff", 0.35);
        beat(12, "Rolls and flams", "The pad plays them for you, in time with the song", (36, "X.....x...X....."), (38, "....x.......x..."), (42, "x.x.x.x.x.x.x.x."));
        tour.Module(0.6, "play");
        tour.Choose(2.4, "play", "Pads_Articulation", 1);
        tour.Choose(7.4, "play", "Pads_Articulation", 3);
        tour.Do(11.7, "Ohne", () => ((MonoChoiceViewModel)tour.Control("play", "Pads_Articulation")).Select(0));

        beat(16, "Drag Random onto Pitch", "Modulation works here, too: grab the source, drop it on the knob", s_boomBap);
        pad(0.0, 42);
        tour.Drag(0.8, "random", "pitch", "Pads_Pitch", 0, 7.0);
        beat(12, "No two hits alike", "Every hi-hat now lands on a slightly different pitch, like a real player", s_boomBap);
        tour.Point(0.5, () => new FilmFocus(tour.Control("pitch", "Pads_Pitch")), 1.55);

        beat(16, "Slice", "Load a loop, and AF Pads finds the hits and spreads them over the pads");
        tour.Do(0.0, "Slice", () =>
        {
            FilmPointer.Focus = null;
            FilmPointer.Zoom = 1.0;
            pads().Page = PadsEditorPage.Slice;
            pads().FactoryLoopIndex = 0;
        });
        for (int step = 0; step < 26; step++)
        {
            int piece = (step * 5) % 8;
            tour.Do(2.0 + (step * 0.5), "Note", () => pads().PreviewSlice(Math.Min(piece, pads().SlicePieces.Count - 1)));
        }

        beat(16, "Sound map", "400 one-shots, arranged by how they sound: neighbors are relatives");
        tour.Load(0.0, "Karte", async () =>
        {
            pads().Page = PadsEditorPage.SoundMap;
            await pads().WhenMapReady();
        });
        for (int step = 0; step < 28; step++)
        {
            int current = step;
            tour.Do(1.5 + (step * 0.5), "Note", () =>
            {
                double angle = current * 0.45;
                double wantedAcross = 0.5 + (0.34 * Math.Cos(angle));
                double wantedUp = 0.5 + (0.34 * Math.Sin(angle));
                PadsMapPointViewModel point = pads().MapPoints.MinBy(candidate => Math.Pow(candidate.X - wantedAcross, 2.0) + Math.Pow(candidate.Y - wantedUp, 2.0))!;
                pads().HoveredPoint = point;
                point.AuditionCommand.Execute(null);
            });
        }

        beat(12, "A mixer per kit", "Every pad has a channel, four buses go to effects or separate tracks", s_boomBap);
        tour.Do(0.0, "Mischer", () => pads().Page = PadsEditorPage.Mix);
        tour.Do(11.7, "Pads", () => pads().Page = PadsEditorPage.Pads);
        beat(12, "Record and resample", "Sample a microphone, the last seconds you heard, or the kit itself", s_boomBap);
        tour.Tab(0.8, "recording");
        kit("pads.house-deep", "Deep House", "48 kits in eight styles", (36, "X...X...X...X..."), (39, "....x.......x..."), (42, "..x...x...x...xo"), (46, "......x.......x."));
        kit("pads.trap-atlanta", "Atlanta Trap", "Long low kicks, rolling hats", (36, "X......x..X....."), (38, "........X......."), (42, "x.x.x.xxx.x.xoxo"));
        kit("pads.acoustic-jazz", "Acoustic Jazz", "Sampled drums with brushes and ride", (36, "x.........x....."), (38, "......o.....o..o"), (51, "x...x..xx...x..x"), (44, "....x.......x..."));
        kit("pads.breaks-electro-funk", "Electro Funk", "Crisp and syncopated", (36, "X..x..X...x....."), (38, "....X.......X..."), (42, "xoxoxoxoxoxoxoxo"), (56, "..x..x....x..x.."));
        tour.Sound("pads.hiphop-jazz-hop", -9.0);
        beat(24, "In a track", "Drums by AF Pads, with electric piano and bass", s_boomBap);
        tour.Support("Keys", InstrumentKind.Keys, "epiano.mellow-tine", -15.0, 0.0, 88.0, TourStyle.Comp, 0, 0.6);
        tour.Support("Bass", InstrumentKind.MonoSynth, "mono.round-bass", -15.0, 0.0, 88.0, TourStyle.LongBass, 0, 0.7, "track-green");
        addTo("Keys", TourStyle.Comp, 0.65);
        addTo("Bass", TourStyle.Bass, 0.75);
        return tour.Build();

        PadsEditorViewModel pads() => tour.Editor.PadsEditor!;

        void beat(double beats, string title, string line, params (int Note, string Pattern)[] rows)
        {
            tour.Say(beats, title, line);
            tour.OwnBeat(rows);
        }

        void pad(double offset, int note, string module = "")
        {
            tour.Point(Math.Max(0.0, offset - 0.8), () => new FilmFocus(pads().Pads.First(cell => pads().Kit.Pads[cell.PadIndex].NoteNumber == note)), 1.0);
            tour.Do(offset, "Pad " + note, () =>
            {
                pads().SelectedPadIndex = pads().Pads.First(cell => pads().Kit.Pads[cell.PadIndex].NoteNumber == note).PadIndex;
                if (module.Length > 0)
                {
                    pads().SignalPath.Select(module);
                }
            });
        }

        void kit(string preset, string title, string line, params (int Note, string Pattern)[] rows)
        {
            tour.Sound(preset, -9.0);
            beat(8, title, line, rows);
        }

        void addTo(string name, TourStyle style, double velocity)
        {
            TrackDefinition existing = tour.Empty(name, InstrumentKind.Keys, string.Empty, 0.0, string.Empty);
            tour.Support(name, existing.InstrumentKind, existing.PresetIdentifier, existing.VolumeDecibels, tour.Start, tour.End, style, 0, velocity);
        }
    }

    // ===== AF Organ =====

    private FilmScript organ()
    {
        TourChord[] chords = [new(41, [57, 60, 65]), new(38, [57, 60, 65]), new(43, [58, 62, 65]), new(36, [58, 60, 64])];
        InstrumentTour tour = new(main, audio, "AF Organ", InstrumentKind.Organ, "organ.jazz-trio", 108.0, chords)
        {
            KeyRoot = 5, Style = TourStyle.Song, Velocity = 0.75, Gain = 6.0,
            Line = [(0, 1.5, 69), (1.5, 0.5, 72), (2, 1.75, 69), (4, 1.5, 65), (5.5, 0.5, 67), (6, 1.75, 69), (8, 1.5, 70), (9.5, 0.5, 69), (10, 1.75, 67), (12, 1.5, 67), (13.5, 0.5, 65), (14, 1.75, 64)],
        };
        tour.Say(20, "Tonewheels, drawbars, Leslie", "A complete electromechanical organ, calculated wheel by wheel");
        tour.Style = TourStyle.Hold;
        tour.Say(20, "Drawbars", "Nine pipe lengths, pulled out as far as you like, make up the sound");
        tour.Module(0.8, "upper");
        for (int index = 3; index < 9; index++)
        {
            int bar = index;
            double target = new[] { 8.0, 8, 8, 6, 4, 5, 3, 4, 7 }[index];
            tour.Point(1.5 + ((index - 3) * 2.8), () => new FilmFocus(null, "DrawbarPanel", (bar + 0.5) / 9.0, 0.5), 1.5);
            tour.Glide(2.3 + ((index - 3) * 2.8), 4.0 + ((index - 3) * 2.8), part => tour.Editor.OrganEditor!.UpperManual.SetDrawbar(bar, Math.Round(target * part)));
        }

        tour.Say(12, "Two manuals and a pedal", "Each has its own drawbars, split across one keyboard if you like");
        tour.Module(1.0, "lower");
        tour.Module(5.0, "pedal");
        tour.Tab(8.0, "keyboard");
        tour.Say(12, "Percussion", "A short extra tone at the start of a phrase, second or third harmonic");
        tour.Style = TourStyle.Comp;
        tour.Module(0.8, "percussion");
        tour.Switch(2.4, "percussion", "Organ_PercussionOn", true);
        tour.Switch(6.4, "percussion", "Organ_PercussionThird", false);
        tour.Say(16, "Vibrato and chorus", "The scanner from V1 to C3, for the upper and the lower manual");
        tour.Module(0.8, "vibrato");
        tour.Point(1.6, () => new FilmFocus(tour.Editor.OrganEditor!.VibratoSwitch), 1.4);
        foreach ((double beat, int option) in new[] { (2.4, 1), (6.0, 3), (10.0, 6) })
        {
            tour.Do(beat, "Vibrato " + option, () => tour.Editor.OrganEditor!.VibratoSwitch.Select(option));
        }

        tour.Style = TourStyle.Hold;
        tour.Say(16, "Leslie, slow", "Horn and drum turn separately, each with its own speed");
        tour.Module(0.6, "leslie");
        tour.Point(1.4, () => new FilmFocus(tour.Editor.OrganEditor!.Leslie), 1.4);
        tour.Do(2.4, "Langsam", () => tour.Editor.OrganEditor!.Leslie.SlowCommand.Execute(null));
        tour.Say(20, "Leslie, fast", "Watch the rotors speed up: they need time, like the heavy original");
        tour.Do(1.0, "Schnell", () => tour.Editor.OrganEditor!.Leslie.FastCommand.Execute(null));
        tour.Do(13.0, "Langsam", () => tour.Editor.OrganEditor!.Leslie.SlowCommand.Execute(null));
        tour.Say(12, "Tube preamp", "From clean to a warm growl");
        tour.Module(0.6, "preamp");
        tour.Swing(2.4, 11.4, "preamp", "Organ_Drive", 0.75);
        tour.Say(12, "The small imperfections", "Key click, leakage and crosstalk make it sound like wood and wire");
        tour.Swing(1.6, 5.8, "preamp", "Organ_KeyClick", 1.0);
        tour.Swing(7.2, 11.4, "preamp", "Organ_Leakage", 1.0);
        tour.Say(16, "Drag Pad X onto Drive", "On the organ, the X/Y pad is the source you connect by drag and drop");
        tour.Drag(0.4, "pad", "preamp", "Organ_Drive", 0, 7.0);
        tour.Say(12, "Play with two hands", "Now one movement on the pad changes the drive while you play");
        tour.Point(0.4, () => new FilmFocus(tour.Editor.OrganEditor!.Pad, "SoundPad", tour.Editor.OrganEditor!.Pad.X, 1.0 - tour.Editor.OrganEditor!.Pad.Y), 1.0);
        tour.Glide(1.5, 11.0, part => tour.Editor.OrganEditor!.Pad.MoveTo(0.5 - (0.5 * Math.Cos(part * Math.Tau)), 0.5 + (0.3 * Math.Sin(part * Math.Tau))));
        tour.Sound("organ.fx-morph", -9.0);
        tour.Style = TourStyle.Hold;
        tour.Say(24, "Morphing registrations", "Four drawbar settings in the corners, and everything in between");
        tour.Tab(1.0, "morph");
        morph(tour, 4.0, 23.0, () => tour.Editor.OrganEditor!.Pad);
        gallery(tour, 12, ("organ.full-gospel", TourStyle.Song, 0, -9.0, "Full Gospel", "48 factory registrations"),
            ("organ.combo-vox-garage", TourStyle.Comp, 0, -9.0, "Garage Combo", "The second model: a transistor organ in the style of the Vox"),
            ("organ.combo-farfisa-sixties", TourStyle.Comp, 0, -9.0, "Sixties Combo", "The third model: Farfisa style"),
            ("organ.cathedral", TourStyle.Hold, 0, -9.0, "Cathedral", "Wide and solemn"));
        tour.Sound("organ.soft-ballad", -8.0);
        tour.Style = TourStyle.Song;
        tour.Say(32, "In a track", "AF Organ in a small band with piano, bass and drums");
        tour.Support("Piano", InstrumentKind.Keys, "keys.ballad-grand", -15.0, tour.Start, tour.End, TourStyle.Comp, 0, 0.6);
        tour.Support("Bass", InstrumentKind.MonoSynth, "mono.round-bass", -13.0, tour.Start, tour.End, TourStyle.Bass, 0, 0.75, "track-green");
        softDrums(tour, "pads.acoustic-studio", -13.0);
        return tour.Build();
    }

    // ===== AF Keys =====

    private FilmScript keys()
    {
        TourChord[] chords = [new(36, [59, 64, 67, 71]), new(33, [60, 64, 67, 71]), new(41, [57, 60, 64, 69]), new(43, [57, 60, 62, 67])];
        InstrumentTour tour = new(main, audio, "AF Keys", InstrumentKind.Keys, "piano.concert-grand", 76.0, chords)
        {
            KeyRoot = 0, Style = TourStyle.Ballad, Velocity = 0.7, Gain = 6.0,
            Line = [(0, 1.5, 76), (1.5, 0.5, 74), (2, 2, 71), (4, 1.5, 72), (5.5, 0.5, 71), (6, 2, 67), (8, 1.5, 69), (9.5, 0.5, 72), (10, 2, 76), (12, 3, 74)],
        };
        tour.Say(16, "Pianos you can take apart", "Nine keyboard instruments, calculated from strings, hammers and tines");
        tour.Say(12, "Mechanics", "Harder hammers sound brighter, a duller one stays in the background");
        tour.Module(0.6, "instrument");
        tour.TurnTo(2.0, 5.0, "instrument", "Keys_Brightness", 0.15);
        tour.TurnTo(6.4, 10.4, "instrument", "Keys_Brightness", 0.75);
        tour.Say(12, "Resonance", "Undamped strings answer when others are struck, the duplex adds shimmer");
        tour.Module(0.6, "resonance");
        tour.TurnTo(2.0, 6.0, "resonance", "Keys_StringResonance", 1.0);
        tour.TurnTo(7.0, 11.0, "resonance", "Keys_DamperResonance", 1.0);
        tour.Say(12, "Room", "Studio, hall, church or plate, and how far away you sit");
        tour.Module(0.6, "room");
        tour.Choose(1.8, "room", "Keys_RoomType", 2);
        tour.TurnTo(3.6, 8.0, "room", "Keys_RoomAmount", 0.6);
        tour.Say(8, "Temperament", "Eight historical tunings, and every single key can be adjusted");
        tour.Tab(1.0, "tuning");

        tour.Sound("epiano.classic-tine", -7.0);
        tour.Style = TourStyle.Comp;
        tour.Say(12, "Electric piano", "Bell and bark decide between glassy and growling");
        tour.Module(0.6, "mechanics");
        tour.TurnTo(2.0, 5.4, "mechanics", "Keys_Bell", 0.95);
        tour.Module(6.6, "preamp");
        tour.TurnTo(8.0, 11.4, "preamp", "Keys_Bark", 0.9);
        tour.Say(12, "Vari-pan", "The stereo tremolo of the suitcase model");
        tour.Module(0.6, "varipan");
        tour.TurnTo(2.0, 6.0, "varipan", "Keys_VariPanDepth", 0.9);
        tour.Say(12, "Drag Pad X onto Brightness", "Keys share the X/Y pad with all other instruments");
        tour.Drag(0.4, "pad", "instrument", "Keys_Brightness", 0, 5.0);
        tour.Say(12, "One finger, a new touch", "Move across the pad, and the tone opens up");
        tour.Point(0.4, () => new FilmFocus(tour.Editor.KeysEditor!.Pad, "SoundPad", tour.Editor.KeysEditor!.Pad.X, 1.0 - tour.Editor.KeysEditor!.Pad.Y), 1.0);
        tour.Glide(1.2, 11.0, part => tour.Editor.KeysEditor!.Pad.MoveTo(0.5 - (0.5 * Math.Cos(part * Math.Tau)), 0.5));

        gallery(tour, 8, ("keys.felt-upright", TourStyle.Ballad, 0, -5.0, "Felt Upright", "Quiet and close"),
            ("keys.honky-tonk", TourStyle.Comp, 0, -7.0, "Honky-Tonk", "Slightly out of tune, on purpose"),
            ("epiano.reed", TourStyle.Comp, 0, -7.0, "Reed Piano", "Woody and warm"),
            ("keys.funk-clav", TourStyle.FastArpeggio, 0, -8.0, "Funk Clavinet", "Dry, percussive, made to groove"),
            ("keys.baroque-harpsichord", TourStyle.Arpeggio, 0, -8.0, "Baroque Harpsichord", "With stops and its own tuning"),
            ("keys.grand-tine-layer", TourStyle.Ballad, 0, -7.0, "Grand and Tine", "Two instruments, layered or split"));
        tour.Sound("keys.tine-grand-split", -7.0);
        tour.Say(12, "Split the keyboard", "Left hand electric, right hand grand, with a free split point");
        tour.Tab(1.0, "keyboard");
        tour.Sound("keys.ballad-grand", -6.0);
        tour.Style = TourStyle.Ballad;
        tour.Say(32, "In a track", "A slow ballad with AF Keys and soft strings");
        tour.Support("Melody", InstrumentKind.Keys, "keys.ballad-grand", -8.0, tour.Start, tour.End, TourStyle.Melody, 0, 0.72);
        tour.Support("Strings", InstrumentKind.Poly, "poly.obx-warm-strings", -18.0, tour.Start + 16.0, tour.End, TourStyle.Hold, 0, 0.6);
        return tour.Build();
    }

    // ===== AF Sampler =====

    private FilmScript sampler()
    {
        TourChord[] chords = [new(45, [57, 60, 64, 67]), new(38, [57, 60, 62, 65]), new(43, [55, 59, 62, 65]), new(36, [55, 59, 60, 64])];
        InstrumentTour tour = new(main, audio, "AF Sampler", InstrumentKind.Sampler, "sampler.grand", 86.0, chords)
        {
            KeyRoot = 9, IsMinor = true, Style = TourStyle.Ballad, Velocity = 0.75, Gain = 6.0,
            Line = [(0, 1.5, 64), (1.5, 0.5, 67), (2, 2, 69), (4, 1.5, 65), (5.5, 0.5, 64), (6, 2, 62), (8, 1.5, 62), (9.5, 0.5, 65), (10, 2, 67), (12, 3, 64)],
        };
        tour.Say(16, "Play any recording", "Load your own files or whole libraries: WAV, AIFF, FLAC, MP3, SF2 and SFZ");
        tour.Say(16, "Zones", "Each colored field is one recording, spread over keys and velocities");
        foreach ((double beat, double part) in new[] { (1.0, 0.2), (4.5, 0.4), (8.0, 0.6), (11.5, 0.8) })
        {
            tour.Do(beat, "Zone", () =>
            {
                int index = (int)(part * editor().Zones.Count);
                FilmPointer.Zoom = 1.0;
                SamplerZoneCellViewModel zone = editor().Zones[index];
                FilmPointer.Focus = new FilmFocus(zone, "SamplerZoneMapView", (Math.Max(12, zone.LowKey) + Math.Min(110, zone.HighKey)) / 254.0, 0.75);
                editor().Zones[index].SelectCommand.Execute(null);
            });
        }

        tour.Say(12, "Loop, tune, fade", "Root key and loop points are detected for you and can be moved by hand");
        tour.Wide();
        tour.Sound("sampler.juno-strings", -7.0);
        tour.Style = TourStyle.Hold;
        tour.Say(16, "Sound shaping", "Filter, envelopes, LFO, eight modulation slots, all behind the samples");
        tour.Do(0.0, "Klang", () => editor().Page = SamplerEditorPage.Tone);
        tour.Do(1.0, "Filter", () => editor().ToneModules.First(module => module.Id == "filter").SelectCommand.Execute(null));
        tour.Do(1.4, "Tiefpass", () => editor().ToneModules.First(module => module.Id == "filter").Choices[1].SelectCommand.Execute(null));
        turn(2.8, 7.0, "filter", 0, 0.35);
        turn(8.4, 14.6, "filter", 0, 0.8);
        tour.Say(12, "Envelope", "Let the strings fade in, however short the recording is");
        tour.Do(0.6, "Hüllkurve", () => editor().ToneModules.First(module => module.Id == "amp").SelectCommand.Execute(null));
        turn(2.0, 5.0, "amp", 0, 0.65);
        turn(7.6, 10.6, "amp", 0, 0.1);
        tour.Say(12, "Effects", "Three slots with everything from drive to reverb");
        tour.Do(0.0, "Effekte", () =>
        {
            FilmPointer.Focus = null;
            FilmPointer.Zoom = 1.0;
            editor().Page = SamplerEditorPage.Effects;
        });
        tour.Do(1.6, "Chorus", () => editor().EffectSlots[0].SelectedKindIndex = effect("chorus"));
        tour.Do(5.6, "Hall", () => editor().EffectSlots[1].SelectedKindIndex = effect("reverb"));
        tour.Do(11.6, "Sample", () => editor().Page = SamplerEditorPage.Sample);

        tour.Style = TourStyle.Rest;
        tour.Sound("sampler.soul-chops", -6.0);
        tour.Say(16, "Chops", "Load a song, and the 16 best spots land on the pads");
        chop(1.0, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15);
        tour.Say(16, "Play the song your way", "Tempo and key are detected, so the pieces fit your project");
        chop(1.0, 0, 0, 2, 3, 8, 9, 8, 11, 4, 5, 4, 7, 12, 13, 14, 14);
        tour.Say(12, "Every chop on its own", "Move the edges, change the pitch, reverse it");
        chop(1.0, 4, 5, 4, 7);
        tour.Do(0.5, "Auswahl", () =>
        {
            editor().ChopPads[4].SelectCommand.Execute(null);
            FilmPointer.Focus = new FilmFocus(editor().ChopKnobs[0]);
            FilmPointer.Zoom = 1.5;
        });
        tour.Glide(2.0, 8.0, part => editor().ChopKnobs[0].Position = 0.5 + (0.2 * Math.Sin(part * Math.PI)));
        tour.Say(8, "Four stems", "Vocals, melody, bass and drums can be separated on your own computer");
        chop(1.0, 0, 1, 2, 3, 12, 13, 14, 15);
        tour.Wide();

        tour.Sound("sampler.break-chops", -8.0);
        tour.Say(16, "Works with beats, too", "A drum loop, cut at its hits and played in a new order");
        chop(0.5, 0, 1, 2, 3, 0, 1, 6, 7, 4, 5, 2, 3, 0, 6, 6, 7);
        gallery(tour, 8, ("sampler.choir", TourStyle.Hold, 0, -7.0, "Aah Choir", "18 sampled presets are included"),
            ("sampler.harp", TourStyle.Arpeggio, 0, -6.0, "Harp", "Plucked, with natural release"),
            ("sampler.vibes", TourStyle.Comp, 0, -7.0, "Vibraphone", "Soft mallets"),
            ("sampler.koto", TourStyle.Arpeggio, 0, -7.0, "Koto", "Clear attack"),
            ("sampler.marimba", TourStyle.FastArpeggio, 0, -7.0, "Marimba", "Wooden and round"));
        tour.Sound("sampler.tine", -7.0);
        tour.Style = TourStyle.Comp;
        tour.Say(24, "In a track", "Piano, choir, vibraphone and bass: all sampled");
        tour.Support("Choir", InstrumentKind.Sampler, "sampler.choir", -18.0, tour.Start, tour.End, TourStyle.Hold);
        tour.Support("Vibes", InstrumentKind.Sampler, "sampler.vibes", -13.0, tour.Start + 8.0, tour.End, TourStyle.Melody);
        tour.Support("Bass", InstrumentKind.Sampler, "sampler.round-bass", -13.0, tour.Start, tour.End, TourStyle.Bass, 0, 0.75, "track-green");
        softDrums(tour, "pads.hiphop-lofi-study", -13.0);
        return tour.Build();

        SamplerEditorViewModel editor() => tour.Editor.SamplerEditor!;

        static int effect(string kind) => Dsp.Instruments.Sampler.SamplerToneSettings.EffectKinds.ToList().IndexOf(kind) + 1;

        void turn(double from, double to, string module, int knob, double target)
        {
            double initial = 0.0;
            tour.Do(from - 1.0, "Regler", () =>
            {
                FilmPointer.Focus = new FilmFocus(knobOf());
                FilmPointer.Zoom = 1.5;
            });
            tour.Do(from, "Drehen", () =>
            {
                initial = knobOf().Position;
                FilmPointer.IsPressed = true;
            });
            tour.Glide(from + 0.01, to, part => knobOf().Position = InstrumentTour.Mix(initial, target, InstrumentTour.Ease(part)));
            tour.Do(to + 0.05, "Loslassen", () => FilmPointer.IsPressed = false);

            SamplerValueKnobViewModel knobOf() => editor().ToneModules.First(candidate => candidate.Id == module).VisibleKnobs[knob];
        }

        void chop(double step, params int[] order)
        {
            for (int index = 0; index * step < tour.End - tour.Start - 0.1; index++)
            {
                tour.Notes((index * step, step - 0.02, 24 + order[index % order.Length]));
            }
        }
    }

    // ===== AF GMSynth =====

    private FilmScript generalMidi()
    {
        TourChord[] chords = [new(43, [59, 62, 67]), new(40, [59, 64, 67]), new(36, [60, 64, 67]), new(38, [57, 62, 66])];
        InstrumentTour tour = new(main, audio, "AF GMSynth", InstrumentKind.GmSynth, "gm.0.0", 100.0, chords)
        {
            KeyRoot = 7, Style = TourStyle.Ballad, Velocity = 0.75, Gain = 6.0,
            Line = [(0, 1, 67), (1, 1, 71), (2, 2, 74), (4, 1.5, 76), (5.5, 0.5, 74), (6, 2, 71), (8, 1, 72), (9, 1, 76), (10, 2, 79), (12, 1.5, 78), (13.5, 0.5, 76), (14, 1.75, 74)],
        };
        tour.Say(16, "A whole orchestra in one window", "128 General MIDI instruments and nine drum kits, ready for any MIDI file");
        (int Program, TourStyle Style, int Shift, string Title, string Line)[] tourOfGroups =
        [
            (11, TourStyle.Arpeggio, 0, "Vibraphone", "Sixteen groups, from pianos to sound effects"),
            (21, TourStyle.Comp, 0, "Accordion", "Organs, accordions and harmonicas"),
            (24, TourStyle.Arpeggio, 0, "Nylon guitar", "Seven guitars and a set of harmonics"),
            (32, TourStyle.Bass, 0, "Acoustic bass", "Eight basses, from upright to synth"),
            (48, TourStyle.Hold, 0, "Strings", "Solo instruments and ensembles"),
            (46, TourStyle.FastArpeggio, 0, "Harp", "Orchestral strings and percussion"),
            (52, TourStyle.Hold, 0, "Choir", "Voices for the background"),
            (60, TourStyle.Half, -5, "French horn", "Brass, alone or as a section"),
            (73, TourStyle.Melody, 0, "Flute", "Woodwinds of every size"),
            (68, TourStyle.Melody, 0, "Oboe", "Every instrument has its own natural range"),
            (89, TourStyle.Hold, 0, "Warm pad", "Synth leads, pads and effects"),
            (56, TourStyle.Half, -5, "Trumpet", "Plays the Windows sound set or any bank you load"),
            (71, TourStyle.Melody, 0, "Clarinet", "Compatible with GM, GS and XG files"),
            (104, TourStyle.Arpeggio, 0, "Sitar", "The world group"),
            (108, TourStyle.Arpeggio, 0, "Kalimba", "And instruments from around the world"),
        ];
        foreach ((int program, TourStyle style, int shift, string title, string line) in tourOfGroups)
        {
            tour.Sound("gm.0." + program, -6.0);
            tour.Style = style;
            tour.Shift = shift;
            tour.Say(8, title, line);
            tour.Do(0.3, "Zeile", () =>
            {
                FilmPointer.Focus = synth().Sounds.FirstOrDefault(sound => sound.IsSelected) is { } selected ? new FilmFocus(selected) : null;
                FilmPointer.Zoom = 1.0;
            });
        }

        tour.Shift = 0;
        tour.Sound("gm.0.48", -6.0);
        tour.Style = TourStyle.Hold;
        tour.Say(12, "Six quick controls", "Attack, release, brightness, reverb, chorus and volume");
        turn(1.6, 5.4, () => synth().Brightness!, 0.2);
        turn(6.6, 11.0, () => synth().Brightness!, 0.7);
        tour.Say(12, "Space", "Reverb and chorus are part of the synthesizer");
        turn(1.6, 6.0, () => synth().Reverb!, 0.9);
        turn(7.2, 11.0, () => synth().Chorus!, 0.8);
        tour.Say(12, "Your own SoundFonts", "Load SF2 banks, stack them, and the first one that knows a sound plays it");
        tour.Do(0.6, "Bank", () =>
        {
            FilmPointer.Zoom = 1.0;
            FilmPointer.Focus = synth().BankChoices.Count > 0 ? new FilmFocus(synth().BankChoices[0]) : null;
        });
        tour.Style = TourStyle.Rest;
        tour.Sound("gm.drums.0", -7.0);
        tour.Say(12, "Drum kits", "Nine kits, and every key shows what it plays");
        tour.OwnBeat((36, "X.....x.X......."), (38, "....X.......X..o"), (42, "x.x.x.x.x.x.x.x."), (46, "..............x."));
        tour.Sound("gm.drums.40", -6.0);
        tour.Say(8, "Brush kit", "For ballads and jazz");
        tour.OwnBeat((36, "x.........x....."), (38, "o.o.x.o.o.o.x.oo"), (51, "x...x..xx...x..x"));

        tour.Sound("gm.0.0", -7.0);
        tour.Style = TourStyle.Ballad;
        tour.Say(48, "In a track", "Seven instances of AF GMSynth play this little orchestra");
        tour.Support("Strings", InstrumentKind.GmSynth, "gm.0.48", -13.0, tour.Start, tour.End, TourStyle.Hold);
        tour.Support("Flute", InstrumentKind.GmSynth, "gm.0.73", -10.0, tour.Start, tour.Start + 32.0, TourStyle.Melody);
        tour.Support("Horn", InstrumentKind.GmSynth, "gm.0.60", -12.0, tour.Start + 16.0, tour.End, TourStyle.Melody, -12);
        tour.Support("Harp", InstrumentKind.GmSynth, "gm.0.46", -14.0, tour.Start + 16.0, tour.End, TourStyle.Arpeggio);
        tour.Support("Bass", InstrumentKind.GmSynth, "gm.0.32", -9.0, tour.Start, tour.End, TourStyle.LongBass, 0, 0.8, "track-green");
        tour.Support("Violins", InstrumentKind.GmSynth, "gm.0.49", -13.0, tour.Start + 32.0, tour.End, TourStyle.Melody);
        TrackDefinition timpani = tour.Empty("Timpani", InstrumentKind.GmSynth, "gm.0.47", -9.0, "track-red");
        MidiClipDefinition roll = new() { Name = "Timpani", StartBeat = tour.Start, LengthBeats = tour.End - tour.Start };
        foreach (double beat in new[] { 0.0, 16.0, 30.0, 31.0, 32.0, 40.0 })
        {
            roll.Notes.Add(new NoteDefinition { StartBeat = beat, LengthBeats = 1.5, NoteNumber = beat is 30.0 or 31.0 ? 38 : 43, Velocity = 0.7 });
        }

        timpani.Clips.Add(roll);
        return tour.Build();

        GmEditorViewModel synth() => tour.Editor.GmEditor!;

        void turn(double from, double to, Func<InstrumentMacroViewModel> knob, double target)
        {
            double initial = 0.0;
            tour.Point(from - 1.0, () => new FilmFocus(knob()), 1.5);
            tour.Do(from, "Drehen", () =>
            {
                initial = knob().KnobPosition;
                FilmPointer.IsPressed = true;
            });
            tour.Glide(from + 0.01, to, part => knob().KnobPosition = InstrumentTour.Mix(initial, target, InstrumentTour.Ease(part)));
            tour.Do(to + 0.05, "Loslassen", () => FilmPointer.IsPressed = false);
        }
    }

    // ===== AF.Rack =====

    private FilmScript rack()
    {
        TourChord[] chords = [new(33, [57, 60, 64]), new(29, [57, 60, 65]), new(36, [55, 60, 64]), new(31, [55, 59, 62])];
        InstrumentTour tour = new(main, audio, "AF.Rack", InstrumentKind.Rack, "rack.basic", 112.0, chords)
        {
            KeyRoot = 9, IsMinor = true, Style = TourStyle.Melody, Velocity = 0.8, Gain = 6.0, Shift = 0,
            Line = [(0, 0.5, 45), (0.5, 0.5, 57), (1, 0.5, 52), (1.5, 0.5, 57), (2, 0.5, 60), (2.5, 0.5, 57), (3, 0.5, 52), (3.5, 0.5, 57),
                (4, 0.5, 41), (4.5, 0.5, 57), (5, 0.5, 53), (5.5, 0.5, 57), (6, 0.5, 60), (6.5, 0.5, 57), (7, 0.5, 53), (7.5, 0.5, 57),
                (8, 0.5, 48), (8.5, 0.5, 60), (9, 0.5, 55), (9.5, 0.5, 60), (10, 0.5, 64), (10.5, 0.5, 60), (11, 0.5, 55), (11.5, 0.5, 60),
                (12, 0.5, 43), (12.5, 0.5, 59), (13, 0.5, 55), (13.5, 0.5, 59), (14, 0.5, 62), (14.5, 0.5, 59), (15, 0.5, 55), (15.5, 0.4, 59)],
        };
        int oscillator = 0;
        int filter = 0;
        int envelope = 0;
        int amplifier = 0;
        int output = 0;
        int modulator = 0;
        int second = 0;
        int mixer = 0;
        tour.Say(16, "Build your own synthesizer", "22 modules, and nothing makes a sound until you connect them");
        tour.Do(0.0, "Leer", () =>
        {
            RackEditorViewModel editor = racks();
            editor.Zoom = 1.0;
            oscillator = moduleOf("vco");
            filter = moduleOf("ladder");
            envelope = moduleOf("adsr");
            amplifier = moduleOf("vca");
            output = moduleOf("output");
            editor.Disconnect(filter, "audio");
            editor.Disconnect(filter, "cv2");
            editor.Disconnect(amplifier, "audio");
            editor.Disconnect(amplifier, "cv");
            editor.Disconnect(output, "left");
        });
        tour.Say(12, "Oscillator into filter", "Take a cable from the saw output and drop it on the audio input");
        cable(1.0, () => oscillator, "saw", () => filter, "audio");
        tour.Say(12, "Filter into amplifier", "From left to right, just like the signal flows");
        cable(1.0, () => filter, "lowpass", () => amplifier, "audio");
        tour.Say(12, "Amplifier into output", "Still silent: the amplifier is closed");
        cable(1.0, () => amplifier, "out", () => output, "left");
        tour.Say(16, "The envelope opens the amplifier", "Now every note is heard");
        cable(1.0, () => envelope, "envelope", () => amplifier, "cv");
        tour.Say(16, "One output, many targets", "The same envelope also opens the filter, and the sound gets its pluck");
        cable(1.0, () => envelope, "envelope", () => filter, "cv2");
        tour.Say(16, "Turn the knobs", "Cutoff and resonance, as on the real thing");
        knob(1.6, 7.0, () => filter, "cutoff", part => 700.0 * Math.Pow(4.0, Math.Sin(part * Math.PI)));
        knob(8.4, 15.0, () => filter, "resonance", part => 0.25 + (0.45 * Math.Sin(part * Math.PI)));
        tour.Say(20, "Second oscillator", "Tuned a little apart, it meets the first one in a mixer");
        tour.Do(0.6, "Module", () =>
        {
            RackEditorViewModel editor = racks();
            FilmPointer.Zoom = 1.0;
            FilmPointer.Focus = null;
            editor.Zoom = 0.85;
            second = editor.AddModuleAtFreeSpot("vco")!.Value;
            mixer = editor.AddModuleAtFreeSpot("mixer")!.Value;
            editor.SetParameter(second, "fine", 0.08);
        });
        cable(3.0, () => second, "saw", () => mixer, "in2", 1.0);
        cable(7.8, () => oscillator, "saw", () => mixer, "in1", 1.0);
        cable(12.6, () => mixer, "sum", () => filter, "audio", 1.0);
        tour.Say(20, "Add a module", "An LFO from the browser, one more cable, and the filter starts to move");
        tour.Do(1.0, "Modul", () =>
        {
            FilmPointer.Zoom = 1.0;
            modulator = racks().AddModuleAtFreeSpot("lfo")!.Value;
            racks().SetParameter(modulator, "rate", 0.35);
        });
        cable(3.0, () => modulator, "sine", () => filter, "cv1", 1.0);
        knob(10.0, 18.0, () => modulator, "rate", part => 0.35 * Math.Pow(14.0, InstrumentTour.Ease(part)));

        tour.Style = TourStyle.Drone;
        patch("rack.berlin-sequence", 0, 20, "Berlin Sequence", "37 finished patches show what is possible");
        patch("rack.acid-matrix", 0, 20, "Acid Matrix", "The matrix sequencer runs four rows of 16 steps");
        patch("rack.dub-chords", 0, 20, "Dub Chords", "With delay and a compressor inside the rack");
        patch("rack.phaedra-drift", 0, 20, "Phaedra Drift", "Slow, long, slightly unstable");
        patch("rack.trance-progression", 3, 36, "In a track", "One held key, the rack does the rest");
        tour.Drums("pads.techno-minimal", -15.0, tour.Start + 4.0, tour.End, (36, "x...x...x...x..."), (38, "....o.......o..."), (42, "..o...o...o...oo"));
        tour.Support("Pad", InstrumentKind.Poly, "poly.obx-warm-strings", -17.0, 0.0, 140.0, TourStyle.Hold, 0, 0.6);
        return tour.Build();

        RackEditorViewModel racks() => tour.Editor.RackEditor!;

        int moduleOf(string type) => racks().Patch.Modules.First(module => module.Type == type).Id;

        FilmFocus focus(int module, string name) => new(racks(), "RackCanvas", RackModule: module, RackName: name);

        void patch(string preset, int shift, double beats, string title, string line)
        {
            tour.Sound(preset, -9.0);
            tour.Shift = shift;
            tour.Say(beats, title, line);
            tour.Do(0.05, "Zoom", () => racks().Zoom = 0.75);
        }

        void cable(double offset, Func<int> from, string fromPort, Func<int> to, string toPort, double zoom = 1.35)
        {
            tour.Do(offset, "Buchse", () =>
            {
                FilmPointer.Zoom = zoom;
                FilmPointer.Focus = focus(from(), fromPort);
            });
            tour.Do(offset + 1.8, "Greifen", () => FilmPointer.IsPressed = true);
            tour.Do(offset + 2.2, "Ziehen", () => FilmPointer.Focus = focus(to(), toPort));
            tour.Do(offset + 4.6, "Stecken", () =>
            {
                racks().Connect(from(), fromPort, to(), toPort);
                FilmPointer.IsPressed = false;
            });
        }

        void knob(double from, double to, Func<int> module, string name, Func<double, double> course)
        {
            tour.Do(from - 1.2, "Regler", () =>
            {
                FilmPointer.Zoom = 1.35;
                FilmPointer.Focus = focus(module(), name);
            });
            tour.Do(from, "Greifen", () => FilmPointer.IsPressed = true);
            tour.Glide(from + 0.01, to, part => racks().SetParameter(module(), name, course(part)));
            tour.Do(to + 0.05, "Loslassen", () => FilmPointer.IsPressed = false);
        }
    }

    // ===== AF Swarm =====

    private FilmScript swarm()
    {
        TourChord[] chords = [new(38, [57, 62, 65]), new(34, [58, 62, 65]), new(41, [57, 60, 65]), new(36, [55, 60, 64])];
        InstrumentTour tour = new(main, audio, "AF Swarm", InstrumentKind.Swarm, "swarm.sunrise", 96.0, chords)
        {
            KeyRoot = 2, IsMinor = true, Style = TourStyle.Hold, Velocity = 0.85, Gain = 8.0,
            Line = [(0, 2, 69), (2, 2, 74), (4, 3, 77), (7, 1, 76), (8, 2, 72), (10, 2, 77), (12, 4, 76)],
        };
        tour.Definition.VolumeDecibels = -5.0;
        tour.Say(24, "Sixty-four voices in flight", "A chord is not a sound here, it is a destination");
        tour.Full(9.0, 23.0);
        tour.Say(16, "Tension", "Scatters the voices into a restless cloud, and back to the chord");
        macro(1.6, 12.0, "tension", part => Math.Sin(part * Math.PI));
        tour.Full(5.0, 15.6);
        tour.Say(16, "Size and light", "How wide the swarm flies, and how bright it shines");
        macro(1.6, 7.0, "size", part => 0.85 - (0.75 * Math.Sin(part * Math.PI)));
        macro(8.6, 15.0, "light", part => 0.62 - (0.45 * Math.Sin(part * Math.PI)));
        tour.Say(16, "Voices", "From three single voices up to a cloud of 64");
        macro(1.4, 5.0, "voices", part => 1.0 - InstrumentTour.Ease(part));
        macro(6.6, 14.4, "voices", part => part * part);
        tour.Say(16, "Flight on the beat", "How long the voices take to reach the next chord, in beats");
        flight(1.6, 0);
        flight(8.0, 5);
        tour.Say(12, "Pulse", "Makes the cloud beat in time with the song");
        macro(1.4, 5.0, "pulse", part => InstrumentTour.Ease(part));
        macro(7.0, 11.0, "pulse", part => 1.0 - InstrumentTour.Ease(part));
        tour.Say(12, "Drive", "From silk to brass");
        macro(1.4, 11.0, "drive", part => 0.2 + (0.7 * Math.Sin(part * Math.PI)));
        tour.Say(24, "Grab the swarm", "Hold the stage with the mouse, and all voices follow you");
        tour.Wide();
        tour.Full(1.0, 23.4);
        tour.Glide(3.0, 18.0, part =>
        {
            if (part < 1.0)
            {
                double pitch = 66.0 + (13.0 * Math.Sin(part * 4.0 * Math.PI));
                double pan = 0.75 * Math.Sin(part * 2.0 * Math.PI);
                FilmPointer.Grab = (pitch, pan);
                tour.Editor.SwarmEditor!.GrabStage(pitch, pan);
            }
        });
        tour.Do(18.0, "Loslassen", () =>
        {
            FilmPointer.Grab = null;
            tour.Editor.SwarmEditor!.ReleaseStage();
        });
        gallery(tour, 12, ("swarm.cathedral", TourStyle.Hold, 0, -5.0, "Cathedral", "37 factory sounds with three layers each"),
            ("swarm.northern-lights", TourStyle.Hold, 0, -5.0, "Northern Lights", "Ten sources, from strings to glass"),
            ("swarm.crystal-arp", TourStyle.Hold, 0, -6.0, "Crystal Arp", "The pulse turns the cloud into a pattern"),
            ("swarm.triumph", TourStyle.Hold, 0, -6.0, "Triumph", "Brass with weight"));
        tour.Sound("swarm.golden-hour", -5.0);
        tour.Style = TourStyle.Hold;
        tour.Say(48, "In a track", "Swarm chords, glass piano and deep drums");
        tour.Full(16.0, 40.0);
        tour.Support("Glass", InstrumentKind.Swarm, "swarm.glass-piano", -11.0, tour.Start, tour.End, TourStyle.Melody);
        tour.Support("Sub", InstrumentKind.Wavetable, "wave.sub-foundation", -20.0, tour.Start, tour.End, TourStyle.LongBass, 0, 0.8, "track-green");
        tour.Drums("pads.fx-cinematic", -15.0, tour.Start + 16.0, tour.End, (36, "x..............."), (85, "x.....x.x......."), (77, "......o.....o..."));
        FilmScript script = tour.Build();
        script.StageTrack = "AF Swarm";
        return script;

        void flight(double beat, int option)
        {
            tour.Point(beat - 1.0, () => new FilmFocus(tour.Editor.SwarmEditor!.FlightOptions[option]), 1.0);
            tour.Do(beat, "Flug " + option, () => tour.Editor.SwarmEditor!.FlightOptions[option].SelectCommand.Execute(null));
        }

        void macro(double from, double to, string identifier, Func<double, double> course)
        {
            tour.Point(from - 1.0, () => new FilmFocus(knob()), 1.0);
            tour.Do(from, "Greifen", () => FilmPointer.IsPressed = true);
            tour.Glide(from + 0.01, to, part => knob().KnobPosition = Math.Clamp(course(part), 0.0, 1.0));
            tour.Do(to + 0.05, "Loslassen", () => FilmPointer.IsPressed = false);

            InstrumentMacroViewModel knob() => tour.Editor.Card.Macros.First(candidate => candidate.Identifier == identifier);
        }
    }

    // ===== Anfang: alle zwölf nacheinander, jedes kommt zur Musik dazu =====

    private FilmScript intro()
    {
        TourChord[] chords = [new(38, [57, 62, 65]), new(34, [58, 62, 65]), new(41, [57, 60, 65]), new(36, [55, 60, 64])];
        InstrumentTour tour = ensemble(chords, 104.0);
        tour.Style = TourStyle.Ballad;
        tour.Say(12, string.Empty, string.Empty);
        (string Name, string Line)[] order =
        [
            ("AF Keys", "Pianos, electric pianos, clavinet, harpsichord"), ("AF Pads", "Drum sampler with 64 pads"), ("AF Mono", "Analog-style mono synthesizer"),
            ("AF Poly", "Four classic polysynths in one"), ("AF Organ", "Tonewheels and Leslie"), ("FM Synth", "Eight operators, DX7 compatible"),
            ("AF Wave", "Wavetables in motion"), ("AF Saw", "Supersaws"), ("AF Sampler", "Your own recordings"), ("AF GMSynth", "128 General MIDI instruments"),
            ("AF.Rack", "A modular system"), ("AF Swarm", "64 voices in flight"),
        ];
        for (int index = 0; index < order.Length; index++)
        {
            string name = order[index].Name;
            tour.Say(5, name, order[index].Line);
            tour.Target(0.0, "editor:" + name);
        }

        tour.Say(16, "Twelve instruments, all included", "This video takes a close look at each of them");
        tour.Target(0.0, "main");
        band(tour, 12.0);
        return tour.Build();
    }

    // ===== Schluss =====

    private FilmScript outro()
    {
        TourChord[] chords = [new(38, [57, 62, 65]), new(34, [58, 62, 65]), new(41, [57, 60, 65]), new(36, [55, 60, 64])];
        InstrumentTour tour = ensemble(chords, 104.0);
        tour.Style = TourStyle.Ballad;
        tour.Say(48, string.Empty, string.Empty);
        tour.Target(0.0, "main");
        band(tour, 0.0);
        return tour.Build();
    }

    private InstrumentTour ensemble(TourChord[] chords, double tempo) => new(main, audio, "AF Keys", InstrumentKind.Keys, "keys.ballad-grand", tempo, chords)
    {
        KeyRoot = 2, IsMinor = true, Velocity = 0.7, Gain = 6.0,
        Line = [(0, 1.5, 69), (1.5, 0.5, 72), (2, 2, 74), (4, 1.5, 74), (5.5, 0.5, 72), (6, 2, 70), (8, 1.5, 72), (9.5, 0.5, 69), (10, 2, 65), (12, 1.5, 67), (13.5, 0.5, 65), (14, 1.75, 64)],
    };

    // Die elf übrigen Instrumente; ab dem ersten Schlag kommt alle fünf Schläge (auf den Takt gerundet) eines dazu.
    private static void band(InstrumentTour tour, double first)
    {
        bool isGradual = first > 0.0;
        double end = tour.End;
        tour.Drums("pads.pop-ballad", -14.0, at(1), end, (36, "x.....x.x......."), (38, "....x.......x..."), (42, "x.o.x.o.x.o.x.oo"));
        rename("Drums", "AF Pads");
        tour.Support("AF Mono", InstrumentKind.MonoSynth, "mono.round-bass", -12.0, at(2), end, TourStyle.Bass, 0, 0.75, "track-green");
        tour.Support("AF Poly", InstrumentKind.Poly, "poly.obx-warm-strings", -16.0, at(3), end, TourStyle.Hold);
        tour.Support("AF Organ", InstrumentKind.Organ, "organ.soft-ballad", -19.0, at(4), end, TourStyle.Hold);
        tour.Support("FM Synth", InstrumentKind.FmSynth, "fm.tine-epiano", -16.0, at(5), end, TourStyle.Comp);
        tour.Support("AF Wave", InstrumentKind.Wavetable, "wave.harp", -16.0, at(6), end, TourStyle.Arpeggio);
        tour.Support("AF Saw", InstrumentKind.Supersaw, "saw.pump.pad", -20.0, at(7), end, TourStyle.Hold);
        tour.Support("AF Sampler", InstrumentKind.Sampler, "sampler.vibes", -14.0, at(8), end, TourStyle.Melody);
        tour.Support("AF GMSynth", InstrumentKind.GmSynth, "gm.0.60", -14.0, at(9), end, TourStyle.Melody, -12);
        tour.Support("AF.Rack", InstrumentKind.Rack, "rack.basic", -20.0, at(10), end, TourStyle.Bass, 12);
        tour.Support("AF Swarm", InstrumentKind.Swarm, "swarm.golden-hour", -10.0, at(11), end, TourStyle.Hold);
        return;

        double at(int position) => isGradual ? first + (position * 5.0) : position is 8 or 9 ? 16.0 : 0.0;

        void rename(string from, string to) => tour.Empty(from, InstrumentKind.Pads, string.Empty, 0.0, string.Empty).Name = to;
    }
}
