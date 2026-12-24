using System.Diagnostics;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Swarm;

namespace AF.Mixer.Tests.Dsp;

/// <summary>AF Schwarm: Ankunft, Melodien, Hauptregler, Puls, Magnet, Ausklang, Rechenzeit und Speicher.</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class AfSwarmCoreTests
{
    private const int SampleRate = 48_000;
    private const int BlockSize = 480;

    /// <summary>Klingt nur der Schwarm (ohne Raum, Einschlag und Luft), lassen sich Tonhöhen sauber messen.</summary>
    private static SwarmParameters dry(Action<SwarmParameters>? configure = null)
    {
        SwarmParameters parameters = new() { Reverb = 0.0, Echo = 0.0, Air = 0.0, Impact = 0.0, Drive = 0.0, AttackMilliseconds = 10.0, FlightBeats = 1.0 };
        configure?.Invoke(parameters);
        return parameters;
    }

    private static SwarmSynthesizer create(SwarmParameters parameters, double tempo = 120.0)
    {
        SwarmSynthesizer swarm = new(parameters);
        swarm.Prepare(SampleRate, BlockSize);
        swarm.SetTempo(tempo);
        return swarm;
    }

    private static void press(SwarmSynthesizer swarm, params int[] notes)
    {
        foreach (int note in notes)
        {
            swarm.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.8f));
        }
    }

    private static void release(SwarmSynthesizer swarm, params int[] notes)
    {
        foreach (int note in notes)
        {
            swarm.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, note, 0f));
        }
    }

    private static (float[] Left, float[] Right) render(SwarmSynthesizer swarm, double seconds)
    {
        int frames = (int)(seconds * SampleRate);
        float[] left = new float[frames];
        float[] right = new float[frames];
        for (int offset = 0; offset < frames; offset += BlockSize)
        {
            int count = Math.Min(BlockSize, frames - offset);
            swarm.Render(left.AsSpan(offset, count), right.AsSpan(offset, count));
        }

        return (left, right);
    }

    private static SwarmVoiceState[] stage(SwarmSynthesizer swarm)
    {
        SwarmVoiceState[] voices = new SwarmVoiceState[SwarmSynthesizer.VoiceCount];
        swarm.CopyStage(voices);
        return voices;
    }

    private static double rms(ReadOnlySpan<float> samples)
    {
        double sum = 0.0;
        foreach (float sample in samples)
        {
            sum += sample * (double)sample;
        }

        return Math.Sqrt(sum / Math.Max(1, samples.Length));
    }

    // Leistungsspektrum der ersten 65536 Samples (Hann-Fenster).
    private static double[] spectrum(ReadOnlySpan<float> samples)
    {
        const int Size = 65_536;
        float[] real = new float[Size];
        float[] imaginary = new float[Size];
        for (int index = 0; index < Size; index++)
        {
            real[index] = samples[index] * (float)(0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / Size)));
        }

        new ComplexFft(Size).Transform(real, imaginary, inverse: false);
        double[] power = new double[Size / 2];
        for (int bin = 0; bin < power.Length; bin++)
        {
            power[bin] = (real[bin] * (double)real[bin]) + (imaginary[bin] * (double)imaginary[bin]);
        }

        return power;
    }

    private static double band(double[] power, double fromHertz, double toHertz)
    {
        double sum = 0.0;
        for (int bin = (int)(fromHertz * 65_536 / SampleRate); bin < toHertz * 65_536 / SampleRate && bin < power.Length; bin++)
        {
            sum += power[bin];
        }

        return sum + 1e-12;
    }

    // Anteil der Energie (60 – 1000 Hz), der auf die Tonklassen fällt (±0,45 Halbtöne um jeden Ton).
    private static double pitchClassShare(double[] power, params int[] pitchClasses)
    {
        double inside = 0.0;
        double total = 0.0;
        for (int bin = 60 * 65_536 / SampleRate; bin < 1_000L * 65_536 / SampleRate; bin++)
        {
            double note = 69.0 + (12.0 * Math.Log2(bin * (double)SampleRate / 65_536 / 440.0));
            double nearest = Math.Round(note);
            total += power[bin];
            if (Math.Abs(note - nearest) < 0.45 && pitchClasses.Contains((((int)nearest % 12) + 12) % 12))
            {
                inside += power[bin];
            }
        }

        return inside / total;
    }

    /// <summary>Es klingen genau so viele Stimmen wie eingestellt, und jede Schicht behält mindestens eine.</summary>
    [Fact]
    public void Voices_SoundExactlyAsManyAsChosen()
    {
        int[] before = [1, 1, 1];
        for (int wanted = 3; wanted <= SwarmSynthesizer.VoiceCount; wanted++)
        {
            SwarmSynthesizer swarm = create(dry(sound => sound.Voices = wanted));
            press(swarm, 57, 60, 64);
            render(swarm, 1.0);
            int[] counts = new int[3];
            foreach (SwarmVoiceState voice in stage(swarm))
            {
                counts[voice.Layer] += voice.Level > 1e-5f ? 1 : 0;
            }

            Assert.Equal(wanted, counts.Sum());
            Assert.All(counts.Zip(before), pair => Assert.True(pair.First >= pair.Second));
            before = counts;
        }

        Assert.Equal([12, 30, 22], before);
    }

    /// <summary>Drei Stimmen ergeben einen vollständigen Dreiklang: in jeder Umkehrung und nach jedem Akkordwechsel.</summary>
    [Theory]
    [InlineData(57, 60, 64)]
    [InlineData(60, 64, 69)]
    [InlineData(64, 69, 72)]
    public void ThreeVoices_PlayTheWholeTriad(int first, int second, int third)
    {
        SwarmSynthesizer swarm = create(dry(sound => sound.Voices = 3));
        press(swarm, 53, 57, 60, 65);
        render(swarm, 1.0);
        release(swarm, 53, 57, 60, 65);
        press(swarm, first, second, third);
        render(swarm, 1.5);
        int[] pitchClasses = [.. stage(swarm).Where(voice => voice.Level > 1e-5f).Select(voice => (int)Math.Round(voice.TargetPitch) % 12).Order()];
        Assert.Equal([0, 4, 9], pitchClasses);
    }

    /// <summary>Wenige Stimmen sind etwa so laut wie alle; das gilt auch in beiden Kanälen.</summary>
    [Theory]
    [InlineData(3)]
    [InlineData(6)]
    [InlineData(12)]
    [InlineData(30)]
    public void FewVoices_KeepTheLoudness(int voices)
    {
        (double Left, double Right) all = loudness(SwarmSynthesizer.VoiceCount);
        (double Left, double Right) few = loudness(voices);
        double change = 10.0 * Math.Log10(((few.Left * few.Left) + (few.Right * few.Right)) / ((all.Left * all.Left) + (all.Right * all.Right)));
        double balance = 20.0 * Math.Log10(few.Left / few.Right);
        Assert.True(Math.Abs(change) < 3.0, $"{change:0.0} dB");
        Assert.True(Math.Abs(balance) < 5.0, $"Links/Rechts {balance:0.0} dB");

        static (double Left, double Right) loudness(int voices)
        {
            SwarmSynthesizer swarm = create(dry(sound => sound.Voices = voices));
            press(swarm, 57, 60, 64);
            render(swarm, 1.0);
            (float[] left, float[] right) = render(swarm, 6.0);
            return (rms(left), rms(right));
        }
    }

    /// <summary>Drehen am Regler Stimmen blendet weich über, ohne Knacken und ohne neuen Flug.</summary>
    [Fact]
    public void TurningVoices_DoesNotClick_AndStartsNoFlight()
    {
        SwarmParameters sound = dry(parameters => parameters.Light = 0.3);
        SwarmSynthesizer swarm = create(sound);
        press(swarm, 57, 60, 64);
        render(swarm, 2.0);
        double calm = roughness(render(swarm, 1.0).Left);
        double turning = 0.0;
        foreach (int voices in (int[])[3, 64, 10, 3, 40, 64])
        {
            SwarmParameters changed = sound.Clone();
            changed.Voices = voices;
            swarm.LoadParameters(SwarmSynthesizer.PrepareForPlaying(changed));
            turning = Math.Max(turning, roughness(render(swarm, 0.3).Left));
            Assert.All(stage(swarm), voice => Assert.InRange(voice.Pitch, voice.TargetPitch - 0.5f, voice.TargetPitch + 0.5f));
        }

        Assert.True(turning < calm * 2.5, $"{turning} gegen {calm}");
    }

    /// <summary>Das Arpeggio der hohen Schicht springt nur auf klingende Töne: kein Schritt bleibt stumm.</summary>
    [Theory]
    [InlineData(3)]
    [InlineData(9)]
    [InlineData(64)]
    public void Arpeggio_LosesNoStep(int voices)
    {
        SwarmParameters sound = dry(parameters =>
        {
            parameters.Voices = voices;
            parameters.Pulse = 1.0;
            parameters.Layers[0].Level = 0.0;
            parameters.Layers[1].Level = 0.0;
        });
        SwarmSynthesizer swarm = create(sound);
        press(swarm, 57, 60, 64);
        render(swarm, 1.0);
        double[] steps = [.. Enumerable.Range(0, 24).Select(_ => rms(render(swarm, 0.125).Left))];
        Assert.True(steps.Min() > steps.Max() * 0.15, string.Join(' ', steps.Select(step => step.ToString("0.0000"))));
    }

    /// <summary>Nach der Flugzeit steht jede Stimme auf einem Ton des neuen Akkords, vorher ist sie unterwegs.</summary>
    [Theory]
    [InlineData(SwarmFlightWay.Glide)]
    [InlineData(SwarmFlightWay.Wave)]
    [InlineData(SwarmFlightWay.Scatter)]
    public void Chord_IsTheTarget_AndEveryVoiceArrivesOnTheBeat(SwarmFlightWay way)
    {
        SwarmSynthesizer swarm = create(dry(sound =>
        {
            sound.Way = way;
            sound.FlightBeats = 2.0;
        }));
        press(swarm, 57, 60, 64);
        render(swarm, 1.0);
        release(swarm, 57, 60, 64);
        press(swarm, 53, 57, 60);
        render(swarm, 0.5);
        Assert.Contains(stage(swarm), voice => Math.Abs(voice.Pitch - voice.TargetPitch) > 0.5);

        render(swarm, 0.52);
        Assert.All(stage(swarm), voice =>
        {
            Assert.InRange(Math.Abs(voice.Pitch - voice.TargetPitch), 0.0, 0.4);
            Assert.Contains(((int)Math.Round(voice.TargetPitch)) % 12, new[] { 5, 9, 0 });
        });
    }

    /// <summary>Beim Abspielen landet der Schwarm auf dem Schlag, auch wenn die Taste neben dem Takt lag.</summary>
    [Fact]
    public void Arrival_SnapsToTheBeatOfTheSong()
    {
        SwarmSynthesizer swarm = create(dry(sound => sound.FlightBeats = 2.0));
        swarm.SetTransport(0.0, true);
        press(swarm, 60);
        render(swarm, 0.01);
        release(swarm, 60);

        // Neuer Ton bei Schlag 4,1: Ankunft auf Schlag 6 (nach 1,9 Schlägen).
        swarm.SetTransport(4.1, true);
        press(swarm, 67);
        swarm.Render(new float[1], new float[1]);
        Assert.Equal(-1.9, swarm.BeatsSinceArrival, 2);
    }

    /// <summary>Eine Taste bündelt den ganzen Schwarm auf einen Ton: Melodien sind spielbar.</summary>
    [Fact]
    public void SingleKeys_PlayAMelody()
    {
        SwarmSynthesizer swarm = create(dry(sound => sound.FlightBeats = SwarmParameters.MinimumFlightBeats));
        int previous = -1;
        foreach (int note in new[] { 60, 62, 64, 67, 65 })
        {
            if (previous >= 0)
            {
                release(swarm, previous);
            }

            press(swarm, note);
            render(swarm, 0.3);
            (float[] left, _) = render(swarm, 1.5);
            Assert.True(pitchClassShare(spectrum(left), note % 12, (note + 7) % 12) > 0.9, "Note " + note);
            Assert.All(stage(swarm), voice => Assert.Equal(note % 12, (int)Math.Round(voice.TargetPitch) % 12));
            previous = note;
        }
    }

    /// <summary>Gebunden gespielt (die alte Taste löst sich kurz nach der neuen) bleibt am Ende nur der neue Ton.</summary>
    [Fact]
    public void LegatoOverlap_LeavesOnlyTheNewNote()
    {
        SwarmSynthesizer swarm = create(dry(sound => sound.FlightBeats = 0.25));
        press(swarm, 65);
        render(swarm, 0.5);
        press(swarm, 67);
        render(swarm, 0.02);
        release(swarm, 65);
        render(swarm, 0.3);
        Assert.All(stage(swarm), voice => Assert.Equal(7, (int)Math.Round(voice.TargetPitch) % 12));
    }

    /// <summary>Umkehrungen stehen auf dem Grundton, ein tief gespielter Bass gilt immer.</summary>
    [Theory]
    [InlineData(new[] { 55, 60, 64 }, 0)]
    [InlineData(new[] { 57, 60, 64, 67 }, 9)]
    [InlineData(new[] { 43, 60, 64, 72 }, 7)]
    [InlineData(new[] { 60, 61, 62 }, 0)]
    public void Bass_FollowsTheRootOfTheChord(int[] notes, int expectedPitchClass) => Assert.Equal(expectedPitchClass, SwarmSynthesizer.findBass(notes));

    /// <summary>Volle Spannung löst den Akkord auf; ohne Spannung steht er wieder genau.</summary>
    [Fact]
    public void Tension_DissolvesTheChord_AndComesBack()
    {
        SwarmParameters sound = dry();
        SwarmSynthesizer swarm = create(sound);
        press(swarm, 57, 60, 64);
        render(swarm, 1.0);
        double calm = pitchClassShare(spectrum(render(swarm, 1.5).Left), 9, 0, 4, 7, 11);
        SwarmParameters tense = sound.Clone();
        tense.Tension = 1.0;
        swarm.LoadParameters(SwarmSynthesizer.PrepareForPlaying(tense));
        render(swarm, 1.0);
        double chaos = pitchClassShare(spectrum(render(swarm, 1.5).Left), 9, 0, 4, 7, 11);
        Assert.True(stage(swarm).Average(voice => Math.Abs(voice.Pitch - voice.TargetPitch)) > 2.0);
        swarm.LoadParameters(SwarmSynthesizer.PrepareForPlaying(sound.Clone()));
        render(swarm, 1.5);
        Assert.All(stage(swarm), voice => Assert.InRange(Math.Abs(voice.Pitch - voice.TargetPitch), 0.0, 0.4));
        Console.WriteLine($"AF Schwarm: Akkordtöne ruhig {calm:P0}, bei voller Spannung {chaos:P0}");
        Assert.True(calm > 0.93, $"{calm:P0}");
        Assert.True(chaos < calm - 0.2, $"{chaos:P0}");
    }

    /// <summary>Jeder der fünf Hauptregler ändert den Klang deutlich (mindestens 4 dB in einem Frequenzband oder im Verlauf).</summary>
    [Fact]
    public void MainControls_ChangeTheSoundClearly()
    {
        (double Low, double Middle, double High, double Width, double Motion) measure(Action<SwarmParameters> configure)
        {
            SwarmSynthesizer swarm = create(dry(configure));
            press(swarm, 57, 60, 64);
            render(swarm, 1.0);
            (float[] left, float[] right) = render(swarm, 2.0);
            double[] power = spectrum(left);
            float[] side = [.. left.Zip(right, (first, second) => first - second)];
            float[] middle = [.. left.Zip(right, (first, second) => first + second)];
            List<double> steps = [.. left.Chunk(1_500).Select(chunk => rms(chunk))];
            double mean = steps.Average();
            return (10.0 * Math.Log10(band(power, 40, 200)), 10.0 * Math.Log10(band(power, 200, 2_000)), 10.0 * Math.Log10(band(power, 3_000, 12_000)),
                rms(side) / rms(middle), Math.Sqrt(steps.Average(value => (value - mean) * (value - mean))) / mean);
        }

        var dark = measure(sound => sound.Light = 0.1);
        var bright = measure(sound => sound.Light = 0.95);
        var narrow = measure(sound => sound.Size = 0.0);
        var wide = measure(sound => sound.Size = 1.0);
        var pad = measure(sound => sound.Pulse = 0.0);
        var rhythm = measure(sound => sound.Pulse = 1.0);
        var clean = measure(sound => { sound.Drive = 0.0; sound.Light = 0.35; });
        var brutal = measure(sound => { sound.Drive = 1.0; sound.Light = 0.35; });
        Console.WriteLine($"AF Schwarm: Licht {bright.High - dark.High:F1} dB Höhen, Größe {narrow.Width:F2} → {wide.Width:F2}, Puls {pad.Motion:F2} → {rhythm.Motion:F2}, Druck {brutal.High - brutal.Low - clean.High + clean.Low:F1} dB");
        Assert.True(bright.High - dark.High > 20.0);
        Assert.True(wide.Width > narrow.Width * 1.8);
        Assert.True(rhythm.Motion > pad.Motion * 1.8);
        Assert.True(brutal.High - brutal.Low > clean.High - clean.Low + 6.0);
    }

    /// <summary>Eine andere Klangquelle im laufenden Klang blendet weich über, ohne Knacken.</summary>
    [Fact]
    public void ChangingTheSource_DoesNotClick()
    {
        SwarmParameters sound = dry(parameters => parameters.Light = 0.3);
        SwarmSynthesizer swarm = create(sound);
        press(swarm, 57, 60, 64);
        render(swarm, 1.0);
        double calm = roughness(render(swarm, 0.5).Left);
        foreach (SwarmSource source in new[] { SwarmSource.Choir, SwarmSource.Bells, SwarmSource.Organ })
        {
            SwarmParameters changed = swarm.Parameters.Clone();
            changed.Layers[1].Source = source;
            changed.Layers[0].Source = source;
            swarm.LoadParameters(SwarmSynthesizer.PrepareForPlaying(changed));
            double rough = roughness(render(swarm, 0.3).Left);
            Assert.True(rough < calm * 4.0, $"{source}: {rough:F4} statt {calm:F4}");
        }
    }

    // Größte dritte Differenz: ein Knacken sticht heraus, ein dunkler Klang nicht.
    private static double roughness(float[] samples)
    {
        double largest = 0.0;
        for (int index = 3; index < samples.Length; index++)
        {
            largest = Math.Max(largest, Math.Abs(samples[index] - (3.0 * samples[index - 1]) + (3.0 * samples[index - 2]) - samples[index - 3]));
        }

        return largest;
    }

    /// <summary>Der Magnet zieht alle Stimmen an eine Stelle; losgelassen kehren sie zum Akkord zurück.</summary>
    [Fact]
    public void Magnet_PullsTheSwarm_AndLetsGo()
    {
        SwarmSynthesizer swarm = create(dry());
        press(swarm, 57, 60, 64);
        render(swarm, 1.0);
        swarm.HoldMagnet(80.0, 0.9);
        render(swarm, 2.5);
        SwarmVoiceState[] pulled = stage(swarm);
        Assert.InRange(pulled.Where(voice => voice.Layer == 1).Average(voice => voice.Pitch), 77.0, 82.0);
        Assert.True(pulled.Average(voice => voice.Pan) > 0.5);
        swarm.ReleaseMagnet();
        render(swarm, 3.5);
        Assert.All(stage(swarm), voice => Assert.InRange(Math.Abs(voice.Pitch - voice.TargetPitch), 0.0, 0.4));
    }

    /// <summary>Losgelassen klingt der Schwarm aus, danach ist es ganz still und es wird nichts mehr gerechnet.</summary>
    [Fact]
    public void Release_EndsInSilence_AndStopRightAway()
    {
        SwarmSynthesizer swarm = create(new SwarmParameters { ReleaseMilliseconds = 300.0, ReverbSeconds = 1.0 });
        press(swarm, 57, 60, 64);
        Assert.True(rms(render(swarm, 1.0).Left.AsSpan(24_000)) > 0.02);
        release(swarm, 57, 60, 64);
        render(swarm, 8.0);
        Assert.All(render(swarm, 0.1).Left, sample => Assert.Equal(0f, sample));

        press(swarm, 57, 60, 64);
        render(swarm, 1.0);
        swarm.HandleEvent(new MidiEvent(0, MidiEventType.AllNotesOff, 0, 0f));
        Assert.All(render(swarm, 0.1).Left, sample => Assert.Equal(0f, sample));
    }

    /// <summary>Das Pedal hält den Akkord, das Modulationsrad erhöht die Spannung.</summary>
    [Fact]
    public void Pedal_And_ModulationWheel_Work()
    {
        SwarmSynthesizer swarm = create(dry());
        swarm.HandleEvent(new MidiEvent(0, MidiEventType.SustainPedal, 0, 1f));
        press(swarm, 57, 60, 64);
        release(swarm, 57, 60, 64);
        render(swarm, 1.0);
        Assert.True(swarm.IsGateOpen);
        swarm.HandleEvent(new MidiEvent(0, MidiEventType.ModulationWheel, 0, 1f));
        render(swarm, 1.0);
        Assert.True(stage(swarm).Average(voice => Math.Abs(voice.Pitch - voice.TargetPitch)) > 1.0);
        swarm.HandleEvent(new MidiEvent(0, MidiEventType.SustainPedal, 0, 0f));
        Assert.False(swarm.IsGateOpen);
    }

    /// <summary>Die Akkordhilfe macht aus einer Taste einen Akkord auf diesem Grundton.</summary>
    [Fact]
    public void ChordHelper_BuildsTheChord()
    {
        SwarmSynthesizer swarm = create(dry(sound => sound.ChordHelper = SwarmChordHelper.Minor));
        press(swarm, 62);
        render(swarm, 1.0);
        Assert.Equal([2, 5, 9], stage(swarm).Select(voice => (int)Math.Round(voice.TargetPitch) % 12).Distinct().Order().ToArray());
    }

    /// <summary>Der Render-Pfad legt keinen Speicher an und braucht nur einen kleinen Teil eines Kerns.</summary>
    [Fact]
    public void Render_AllocatesNothing_AndIsFast()
    {
        SwarmSynthesizer swarm = create(new SwarmParameters { Tension = 0.3, Pulse = 0.5, Layers = [new() { Source = SwarmSource.Choir }, new() { Source = SwarmSource.Choir }, new() { Source = SwarmSource.Strings }] });
        float[] left = new float[BlockSize];
        float[] right = new float[BlockSize];
        press(swarm, 57, 60, 64);
        for (int block = 0; block < 200; block++)
        {
            swarm.Render(left, right);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        long started = Stopwatch.GetTimestamp();
        for (int block = 0; block < 1_000; block++)
        {
            if (block % 100 == 0)
            {
                release(swarm, 57);
                press(swarm, 57);
            }

            swarm.Render(left, right);
        }

        double load = Stopwatch.GetElapsedTime(started).TotalSeconds / 10.0;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.WriteLine($"AF Schwarm: {load:P1} eines Kerns");
        Assert.True(allocated < 2_000, allocated + " Byte");
        Assert.True(load < 0.35, $"{load:P1}");
    }

    /// <summary>Speichern und Laden ändert nichts; kaputte Daten ergeben gültige Werte.</summary>
    [Fact]
    public void Serializer_RoundTrips_AndRepairsBadValues()
    {
        SwarmParameters sound = new() { Name = "Test", Tension = 0.3, Way = SwarmFlightWay.Wave, Pattern = 0x1234 };
        sound.Layers[1].Source = SwarmSource.Bells;
        string text = SwarmSerializer.Encode(sound);
        Assert.Equal(text, SwarmSerializer.Encode(SwarmSerializer.TryDecode(text)!));
        Assert.Null(SwarmSerializer.TryDecode("afsaw1:{}"));
        Assert.Null(SwarmSerializer.TryDecode(SwarmSerializer.Prefix + "{kaputt"));
        SwarmParameters repaired = SwarmSerializer.TryDecode(SwarmSerializer.Prefix + "{\"Layers\":[],\"FlightBeats\":-5,\"Light\":99}")!;
        Assert.Equal(3, repaired.Layers.Length);
        Assert.Equal(SwarmParameters.MinimumFlightBeats, repaired.FlightBeats);
        Assert.Equal(1.0, repaired.Light);
    }
}
