using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.Keys;

namespace AF.Mixer.Tests.Dsp;

/// <summary>AF Keys: Klangkerne, Dämpfer und Pedale, Schichten, Stimmung, Resonanzen, Effekte.</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class AfKeysTests
{
    private const int SampleRate = 48_000;
    private const int Block = 256;

    [Fact]
    public void EveryModel_Sounds_StaysBounded_AndStopsAfterRelease()
    {
        foreach (KeysModel model in Enum.GetValues<KeysModel>())
        {
            KeysInstrument keys = Create(Sound(model));
            float[] audio = Render(keys, 1.6, (instrument, time) =>
            {
                if (time == 0)
                {
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f));
                }

                if (time == SampleRate / 2)
                {
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 60, 0f));
                }
            });
            double held = Rms(audio, SampleRate / 10, SampleRate / 2);
            double tail = Rms(audio, SampleRate * 13 / 10, SampleRate * 16 / 10);
            Assert.True(held > 1e-3, $"{model} klingt: {held}");
            Assert.True(audio.All(float.IsFinite), model.ToString());
            Assert.True(audio.Max(Math.Abs) < 0.95f, $"{model} Spitze {audio.Max(Math.Abs)}");
            Assert.True(tail < held * 0.01, $"{model} Ausklang nach Loslassen {tail} / {held}");
            Assert.Equal(0, keys.ActiveVoiceCount);
        }
    }

    [Fact]
    public void HardPlaying_IsBrighter_OnHammeredAndElectricModels()
    {
        foreach (KeysModel model in (KeysModel[])[KeysModel.ConcertGrand, KeysModel.Upright, KeysModel.Tine, KeysModel.Reed, KeysModel.Clavinet])
        {
            double soft = Centroid(RenderNote(Sound(model), 57, 0.25f, 0.4), 2_400, 4_096);
            double hard = Centroid(RenderNote(Sound(model), 57, 0.95f, 0.4), 2_400, 4_096);
            Assert.True(hard > soft * 1.08, $"{model}: weich {soft:0} Hz, hart {hard:0} Hz");
        }
    }

    [Fact]
    public void Dampers_StopHeldStrings_ButTheSustainPedalKeepsThemRinging()
    {
        double Tail(bool pedal)
        {
            KeysInstrument keys = Create(Sound(KeysModel.ConcertGrand));
            float[] audio = Render(keys, 1.2, (instrument, time) =>
            {
                if (time == 0)
                {
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.SustainPedal, 0, pedal ? 1f : 0f));
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 48, 0.8f));
                }

                if (time == SampleRate / 4)
                {
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 48, 0f));
                }
            });
            return Rms(audio, SampleRate * 9 / 10, SampleRate * 12 / 10);
        }

        double damped = Tail(pedal: false);
        double sustained = Tail(pedal: true);
        Assert.True(sustained > damped * 30.0, $"Pedal {sustained}, gedämpft {damped}");
    }

    [Fact]
    public void HalfPedal_DampsLessThanNoPedal_AndMoreThanFullPedal()
    {
        double Tail(float pedal)
        {
            KeysInstrument keys = Create(Sound(KeysModel.ConcertGrand));
            float[] audio = Render(keys, 1.0, (instrument, time) =>
            {
                if (time == 0)
                {
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.SustainPedal, 0, pedal));
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 55, 0.8f));
                }

                if (time == SampleRate / 4)
                {
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 55, 0f));
                }
            });
            return Rms(audio, SampleRate * 6 / 10, SampleRate);
        }

        double none = Tail(0f);
        double half = Tail(0.5f);
        double full = Tail(1f);
        Assert.True(half > none * 3.0 && full > half * 1.5, $"ohne {none}, halb {half}, voll {full}");
    }

    [Fact]
    public void Sostenuto_HoldsOnlyTheKeysDownWhenPressed()
    {
        KeysInstrument keys = Create(Sound(KeysModel.ConcertGrand));
        float[] audio = Render(keys, 1.4, (instrument, time) =>
        {
            if (time == 0)
            {
                instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 48, 0.8f));
            }

            if (time == SampleRate / 8)
            {
                instrument.HandleEvent(new MidiEvent(0, MidiEventType.SostenutoPedal, 0, 1f));
            }

            if (time == SampleRate / 4)
            {
                instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 48, 0f));
                instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 73, 0.8f));
            }

            if (time == SampleRate * 3 / 8)
            {
                instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 73, 0f));
            }
        });

        // C3 (gehalten) klingt weiter; Cis5 (nach dem Pedal gespielt) wird gedämpft.
        double held = Goertzel(audio, SampleRate, SampleRate / 3, 130.8);
        double damped = Goertzel(audio, SampleRate, SampleRate / 3, 554.4);
        Assert.True(held > damped * 20.0, $"gehalten {held}, gedämpft {damped}");
    }

    [Fact]
    public void SoftPedal_IsQuieterAndDarker()
    {
        float[] normal = RenderNote(Sound(KeysModel.ConcertGrand), 60, 0.8f, 0.5);
        KeysInstrument keys = Create(Sound(KeysModel.ConcertGrand));
        float[] soft = Render(keys, 0.5, (instrument, time) =>
        {
            if (time == 0)
            {
                instrument.HandleEvent(new MidiEvent(0, MidiEventType.SoftPedal, 0, 1f));
                instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f));
            }
        });
        Assert.True(Rms(soft, 0, SampleRate / 2) < Rms(normal, 0, SampleRate / 2) * 0.85);
        Assert.True(Centroid(soft, 2_400, 4_096) < Centroid(normal, 2_400, 4_096));
    }

    [Fact]
    public void HammerResponse_LetsSoftNotesSpeakLater()
    {
        KeysParameters sound = Sound(KeysModel.ConcertGrand);
        sound.HammerResponse = 1.0;
        int Onset(float velocity)
        {
            float[] audio = RenderNote(sound, 60, velocity, 0.1);
            float peak = audio.Max(Math.Abs);
            return Array.FindIndex(audio, sample => Math.Abs(sample) > peak * 0.05f);
        }

        Assert.True(Onset(0.15f) > Onset(1.0f) + (SampleRate / 200), $"leise {Onset(0.15f)}, laut {Onset(1.0f)}");
    }

    [Fact]
    public void DamperResonance_AddsSympatheticRinging_WithThePedal()
    {
        double Energy(double damperResonance)
        {
            KeysParameters sound = Sound(KeysModel.ConcertGrand);
            sound.LayerA.DamperResonance = damperResonance;
            sound.LayerA.StringResonance = 0.0;
            KeysInstrument keys = Create(sound);
            float[] audio = Render(keys, 1.2, (instrument, time) =>
            {
                if (time == 0)
                {
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.SustainPedal, 0, 1f));
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.9f));
                }
            });

            // Die Oktave darunter (C3) wurde nicht gespielt – sie klingt nur über die freien Saiten mit.
            return Goertzel(audio, SampleRate / 2, SampleRate / 2, 130.8 * 3.0);
        }

        Assert.True(Energy(1.0) > Energy(0.0) * 1.5, $"mit {Energy(1.0)}, ohne {Energy(0.0)}");
    }

    [Fact]
    public void Split_SendsLowKeysToLayerB_AndLayerPlaysBoth()
    {
        KeysParameters split = Sound(KeysModel.ConcertGrand);
        split.Mode = KeysLayerMode.Split;
        split.SplitNote = 60;
        split.LayerB = KeysLayerParameters.ForModel(KeysModel.Tine);
        split.LayerB.Level = 0.0;
        Assert.True(Rms(RenderNote(split, 48, 0.8f, 0.3), 0, SampleRate * 3 / 10) < 1e-5);
        Assert.True(Rms(RenderNote(split, 72, 0.8f, 0.3), 0, SampleRate * 3 / 10) > 1e-3);

        KeysParameters layered = Sound(KeysModel.ConcertGrand);
        layered.Mode = KeysLayerMode.Layer;
        layered.LayerB = KeysLayerParameters.ForModel(KeysModel.Tine);
        KeysParameters single = Sound(KeysModel.ConcertGrand);
        Assert.True(Rms(RenderNote(layered, 60, 0.8f, 0.3), 0, SampleRate * 3 / 10) > Rms(RenderNote(single, 60, 0.8f, 0.3), 0, SampleRate * 3 / 10) * 1.2);
    }

    [Fact]
    public void Octave_ShiftsTheLayer()
    {
        KeysParameters sound = Sound(KeysModel.Tine);
        sound.StretchTuning = 0.0;
        sound.LayerA.Octave = 1;
        sound.LayerA.VariPanDepth = 0.0;
        float[] audio = RenderNote(sound, 57, 0.4f, 0.5);
        Assert.True(Goertzel(audio, 4_800, 16_384, 440.0) > Goertzel(audio, 4_800, 16_384, 220.0) * 5.0);
    }

    [Fact]
    public void Tuning_FollowsConcertPitchTemperamentStretchAndSingleKeys()
    {
        Assert.Equal(0.0, KeysTuning.TemperamentOffsetCents(KeysTemperament.Werckmeister, 0, 69), 6);
        Assert.Equal(11.73, KeysTuning.TemperamentOffsetCents(KeysTemperament.Werckmeister, 0, 60), 2);
        Assert.Equal(0.0, KeysTuning.TemperamentOffsetCents(KeysTemperament.Equal, 3, 64), 6);
        Assert.InRange(KeysTuning.StretchCents(108, 1.0), 30.0, 34.0);
        Assert.InRange(KeysTuning.StretchCents(21, 1.0), -32.0, -28.0);
        Assert.Equal(0.0, KeysTuning.StretchCents(69, 1.0), 6);

        KeysParameters sound = new() { ConcertPitchHz = 430.0, StretchTuning = 0.0 };
        sound.KeyTuningCents[69 - KeysParameters.FirstKey + 12] = 10.0;
        sound.KeyVolumeDecibels[69 - KeysParameters.FirstKey + 12] = -6.0;
        double[] frequencies = new double[128];
        double[] gains = new double[128];
        KeysTuning.Compute(sound.Normalize(), 0, frequencies, gains);
        Assert.Equal(430.0, frequencies[69], 6);
        Assert.Equal(860.0 * Math.Pow(2.0, 10.0 / 1_200.0), frequencies[81], 6);
        Assert.Equal(0.501, gains[81], 2);

        // Hörbar: ein reines Tine-Piano spielt das A4 auf dem Kammerton.
        KeysParameters tine = Sound(KeysModel.Tine);
        tine.ConcertPitchHz = 430.0;
        tine.StretchTuning = 0.0;
        tine.LayerA.VariPanDepth = 0.0;
        float[] audio = RenderNote(tine, 69, 0.3f, 0.5);
        Assert.True(Goertzel(audio, 4_800, 16_384, 430.0) > Goertzel(audio, 4_800, 16_384, 440.0) * 3.0);
    }

    [Fact]
    public void Serializer_RoundTripsAndLimitsValues()
    {
        KeysParameters sound = Sound(KeysModel.Clavinet);
        sound.Mode = KeysLayerMode.Split;
        sound.LayerB = KeysLayerParameters.ForModel(KeysModel.Harpsichord);
        sound.LayerB.Harpsichord4 = true;
        sound.KeyTuningCents[10] = 12.5;
        sound.Temperament = KeysTemperament.Kirnberger;
        string text = KeysSerializer.Encode(sound);
        KeysParameters decoded = KeysSerializer.TryDecode(text)!;
        Assert.Equal(text, KeysSerializer.Encode(decoded));
        Assert.Null(KeysSerializer.TryDecode("aforgan1:{}"));
        Assert.Null(KeysSerializer.TryDecode(KeysSerializer.Prefix + "{kaputt"));

        KeysParameters wild = KeysSerializer.TryDecode(KeysSerializer.Prefix + "{\"SplitNote\":500,\"Balance\":7,\"KeyTuningCents\":[999]}")!;
        Assert.Equal(100, wild.SplitNote);
        Assert.Equal(1.0, wild.Balance);
        Assert.Equal(50.0, wild.KeyTuningCents[0]);
        Assert.Equal(KeysParameters.KeyCount, wild.KeyTuningCents.Length);
    }

    [Fact]
    public void LayerEffects_DelayEchoes_PhaserAndChorusChangeTheSound_CompressorEvensOut()
    {
        KeysParameters dry = Sound(KeysModel.Tine);
        dry.LayerA.VariPanDepth = 0.0;
        KeysParameters echo = Sound(KeysModel.Tine);
        echo.LayerA.VariPanDepth = 0.0;
        echo.LayerA.IsDelayOn = true;
        echo.LayerA.IsDelaySynced = false;
        echo.LayerA.DelayMilliseconds = 300.0;
        echo.LayerA.DelayMix = 0.6;

        double Late(KeysParameters sound)
        {
            KeysInstrument keys = Create(sound);
            float[] audio = Render(keys, 0.8, (instrument, time) =>
            {
                if (time == 0)
                {
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 72, 0.9f));
                }

                if (time == SampleRate / 20)
                {
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 72, 0f));
                }
            });
            return Rms(audio, (int)(0.3 * SampleRate), (int)(0.4 * SampleRate));
        }

        Assert.True(Late(echo) > Late(dry) * 10.0);

        foreach (KeysModulationEffect effect in (KeysModulationEffect[])[KeysModulationEffect.Phaser, KeysModulationEffect.Chorus])
        {
            KeysParameters modulated = Sound(KeysModel.Tine);
            modulated.LayerA.VariPanDepth = 0.0;
            modulated.LayerA.ModulationEffect = effect;
            modulated.LayerA.ModulationDepth = 1.0;
            modulated.LayerA.ModulationMix = 1.0;
            float[] a = RenderNote(dry, 60, 0.7f, 0.5);
            float[] b = RenderNote(modulated, 60, 0.7f, 0.5);
            double difference = Math.Sqrt(a.Zip(b, (x, y) => (double)(x - y) * (x - y)).Average());
            Assert.True(difference > Rms(a, 0, a.Length) * 0.1, effect.ToString());
            Assert.True(b.All(float.IsFinite));
        }

        KeysParameters compressed = Sound(KeysModel.Tine);
        compressed.LayerA.VariPanDepth = 0.0;
        compressed.LayerA.IsCompressorOn = true;
        compressed.LayerA.CompressorAmount = 1.0;
        double Ratio(KeysParameters sound) => Rms(RenderNote(sound, 60, 1.0f, 0.3), 0, SampleRate / 4) / Rms(RenderNote(sound, 60, 0.3f, 0.3), 0, SampleRate / 4);
        Assert.True(Ratio(compressed) < Ratio(dry));
    }

    [Fact]
    public void VariPan_PansTheElectricPiano_AndTremoloModulatesTheLevel()
    {
        KeysParameters pan = Sound(KeysModel.Tine);
        pan.LayerA.VariPanDepth = 1.0;
        pan.LayerA.VariPanRateHz = 4.0;
        pan.LayerA.StereoWidth = 0.0;
        KeysInstrument keys = Create(pan);
        float[] left = new float[SampleRate / Block * Block];
        float[] right = new float[left.Length];
        keys.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 48, 0.8f));
        for (int offset = 0; offset < left.Length; offset += Block)
        {
            keys.Render(left.AsSpan(offset, Block), right.AsSpan(offset, Block));
        }

        // Ein Viertel einer Periode (62,5 ms) links lauter, eine halbe Periode später rechts.
        double balanceA = Rms(left, 2_400, 6_000) - Rms(right, 2_400, 6_000);
        double balanceB = Rms(left, 8_400, 12_000) - Rms(right, 8_400, 12_000);
        Assert.True(Math.Sign(balanceA) != Math.Sign(balanceB), $"{balanceA} / {balanceB}");
    }

    [Fact]
    public void GrandSpectra_FollowTheMeasuredConcertGrand_RichBassAndNearlyPureTreble()
    {
        KeysParameters sound = Sound(KeysModel.ConcertGrand);
        sound.StretchTuning = 0.0;
        sound.Distance = 0.0;
        sound.LayerA.Cabinet = 0.0;
        sound.LayerA.StringResonance = 0.0;
        double Partial(int note, int partial)
        {
            float[] audio = RenderNote(sound, note, 0.55f, 0.3);
            double f0 = 440.0 * Math.Pow(2.0, (note - 69) / 12.0);
            return 20.0 * Math.Log10(Goertzel(audio, 960, 8_192, f0 * partial * Math.Sqrt(1.0 + (3e-4 * partial * partial)) ) / Goertzel(audio, 960, 8_192, f0));
        }

        // Gemessen (Steinway B, mf): C3 2. Teilton +5 dB, C6 2. Teilton −29 dB.
        Assert.InRange(Partial(48, 2), -2.0, 12.0);
        Assert.True(Partial(84, 2) < -18.0, Partial(84, 2).ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void GrandDecay_IsTwoStage_FastPromptSoundThenLongAftersound()
    {
        KeysParameters sound = Sound(KeysModel.ConcertGrand);
        sound.StretchTuning = 0.0;
        sound.Distance = 0.0;
        sound.LayerA.StringResonance = 0.0;
        float[] audio = RenderNote(sound, 60, 0.55f, 5.0);
        double Level(double seconds) => 20.0 * Math.Log10(Goertzel(audio, (int)(seconds * SampleRate), 4_800, 261.63));
        double start = Level(0.05);

        // Gemessen: C4 mf nach 1 s rund −24 dB, danach nur noch wenige dB je Sekunde.
        double afterOne = Level(1.0) - start;
        double afterFour = Level(4.0) - start;
        Assert.InRange(afterOne, -32.0, -15.0);
        Assert.True(afterFour - afterOne > -20.0 && afterFour < afterOne, $"{afterOne:0.0} / {afterFour:0.0}");
    }

    [Fact]
    public void GrandAttack_BloomsOverTheFirstMilliseconds()
    {
        float[] audio = RenderNote(Sound(KeysModel.ConcertGrand), 60, 0.5f, 0.1);
        double early = Rms(audio, 96, 240);
        double later = Rms(audio, 960, 1_200);
        Assert.True(later > early * 1.4, $"früh {early}, später {later}");
    }

    [Fact]
    public void ListeningPosition_HallTakesOutNasalMidsAndRumble()
    {
        double Ratio(double distance, int note, double low, double high)
        {
            KeysParameters sound = Sound(KeysModel.ConcertGrand);
            sound.Distance = distance;
            float[] audio = RenderNote(sound, note, 0.7f, 0.6);
            double band = 0.0;
            double reference = 0.0;
            for (double frequency = low; frequency < high; frequency += 4.0)
            {
                band += Math.Pow(Goertzel(audio, 2_400, 16_384, frequency), 2.0);
            }

            for (double frequency = 300.0; frequency < 500.0; frequency += 4.0)
            {
                reference += Math.Pow(Goertzel(audio, 2_400, 16_384, frequency), 2.0);
            }

            return band / reference;
        }

        // Nasale Mitten um 1,3 kHz und Rumpeln unter 50 Hz (Grundton C1) werden im Saal leiser.
        double nasalHall = Ratio(1.0, 36, 1_100.0, 1_500.0);
        double nasalClose = Ratio(0.0, 36, 1_100.0, 1_500.0);
        double rumbleHall = Ratio(1.0, 24, 28.0, 38.0);
        double rumbleClose = Ratio(0.0, 24, 28.0, 38.0);
        Assert.True(nasalHall < nasalClose * 0.7, $"Mitten Saal {nasalHall}, nah {nasalClose}");
        Assert.True(rumbleHall < rumbleClose * 0.6, $"Rumpeln Saal {rumbleHall}, nah {rumbleClose}");
    }

    [Fact]
    public void Rendering_IsFastEnough_ForDensePedalledPlaying()
    {
        KeysInstrument keys = Create(Sound(KeysModel.ConcertGrand));
        Random random = new(3);
        System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
        float[] audio = Render(keys, 3.0, (instrument, time) =>
        {
            if (time == 0)
            {
                instrument.HandleEvent(new MidiEvent(0, MidiEventType.SustainPedal, 0, 1f));
            }

            if (time % 4_800 == 0)
            {
                for (int note = 0; note < 4; note++)
                {
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 36 + random.Next(60), 0.4f + (0.5f * (float)random.NextDouble())));
                }
            }
        });
        watch.Stop();
        Assert.True(audio.All(float.IsFinite));
        Assert.True(watch.Elapsed.TotalSeconds < 3.0 / 2.0 * CpuBudgetGroup.Factor, $"{watch.Elapsed.TotalSeconds:0.00} s für 3 s Audio");
    }

    internal static KeysParameters Sound(KeysModel model) => new KeysParameters
    {
        LayerA = KeysLayerParameters.ForModel(model),
        RoomAmount = 0.0,
        HammerResponse = 0.0,
    }.Normalize();

    internal static KeysInstrument Create(KeysParameters sound)
    {
        KeysInstrument keys = new(sound);
        keys.Prepare(SampleRate, Block);
        return keys;
    }

    internal static float[] RenderNote(KeysParameters sound, int note, float velocity, double seconds)
        => Render(Create(sound), seconds, (instrument, time) =>
        {
            if (time == 0)
            {
                instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, velocity));
            }
        });

    internal static float[] Render(KeysInstrument keys, double seconds, Action<KeysInstrument, int> events)
    {
        int length = (int)(seconds * SampleRate) / Block * Block;
        float[] left = new float[length];
        float[] right = new float[length];
        for (int offset = 0; offset < length; offset += Block)
        {
            // Ereignisse fallen auf den Anfang des Blocks, in dem ihr Zeitpunkt liegt.
            for (int sample = offset; sample < offset + Block; sample++)
            {
                events(keys, sample);
            }

            keys.Render(left.AsSpan(offset, Block), right.AsSpan(offset, Block));
        }

        return [.. left.Zip(right, (l, r) => 0.5f * (l + r))];
    }

    internal static double Rms(float[] audio, int start, int end)
    {
        double sum = 0.0;
        int count = 0;
        for (int index = Math.Max(0, start); index < Math.Min(audio.Length, end); index++)
        {
            sum += audio[index] * audio[index];
            count++;
        }

        return count == 0 ? 0.0 : Math.Sqrt(sum / count);
    }

    internal static double Goertzel(float[] audio, int start, int length, double frequency)
    {
        double real = 0.0;
        double imaginary = 0.0;
        int end = Math.Min(audio.Length, start + length);
        for (int index = start; index < end; index++)
        {
            double window = 0.5 - (0.5 * Math.Cos(2.0 * Math.PI * (index - start) / (end - start)));
            double angle = 2.0 * Math.PI * frequency * index / SampleRate;
            real += audio[index] * window * Math.Cos(angle);
            imaginary -= audio[index] * window * Math.Sin(angle);
        }

        return Math.Sqrt((real * real) + (imaginary * imaginary));
    }

    internal static double Centroid(float[] audio, int start, int length)
    {
        double weighted = 0.0;
        double total = 0.0;
        for (int bin = 1; bin < length / 2; bin += 2)
        {
            double frequency = bin * (double)SampleRate / length;
            double magnitude = Goertzel(audio, start, length, frequency);
            weighted += frequency * magnitude;
            total += magnitude;
        }

        return weighted / Math.Max(1e-12, total);
    }
}
