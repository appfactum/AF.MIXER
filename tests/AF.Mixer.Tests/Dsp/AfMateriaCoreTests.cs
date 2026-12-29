using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Materia;

namespace AF.Mixer.Tests.Dsp;

/// <summary>AF Materia, Klangkern: Stabilität, Tonhöhe, Kopplung, Reibung, Wiederholbarkeit und Speicherverbrauch.</summary>
public sealed class AfMateriaCoreTests
{
    private const int SampleRate = 48_000;
    private const int BlockSize = 256;

    [Fact]
    public void ExtremeSettings_StayFinite_AndAudible()
    {
        List<string> failures = [];
        foreach (MateriaShape shapeA in Enum.GetValues<MateriaShape>())
        {
            foreach (MateriaCoupling coupling in Enum.GetValues<MateriaCoupling>())
            {
                foreach (int note in (int[])[21, 69, 108])
                {
                    MateriaParameters sound = new() { Coupling = coupling, CouplingAmount = 1.0, ContactA = 0.5, ContactB = 0.5 };
                    sound.Bodies[0].Shape = shapeA;
                    sound.Bodies[1].Shape = (MateriaShape)(((int)shapeA + note) % 8);
                    foreach (MateriaBodySettings body in sound.Bodies)
                    {
                        body.IsEnabled = true;
                        body.Material = 1.0;
                        body.DecaySeconds = 30.0;
                        body.Rattle = 1.0;
                        body.Tension = 1.0;
                        body.Partials = MateriaBodySettings.MaximumPartials;
                        body.Damping = 0.0;
                        body.Position = 0.5;
                    }

                    sound.Friction.Level = note == 69 ? 1.0 : 0.0;
                    sound.Friction.Pressure = 1.0;
                    float[] output = render(sound, 1.0, (0.0, note, 1f, 0.9)).Left;
                    float peak = peakOf(output);
                    if (!float.IsFinite(peak) || peak is > 4f or < 1e-3f)
                    {
                        failures.Add($"{shapeA}/{coupling}/{note}: {peak}");
                    }
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join("; ", failures));
    }

    [Theory]
    [InlineData(MateriaShape.StretchedString, 45)]
    [InlineData(MateriaShape.StretchedString, 69)]
    [InlineData(MateriaShape.Bar, 69)]
    [InlineData(MateriaShape.Glass, 72)]
    [InlineData(MateriaShape.Tube, 57)]
    public void Fundamental_MatchesTheKey(MateriaShape shape, int note)
    {
        MateriaParameters sound = new() { Humanize = 0.0 };
        sound.Bodies[0].Shape = shape;
        float[] output = render(sound, 2.0, (0.0, note, 0.8f, 1.9)).Left;
        double frequency = 440.0 * Math.Pow(2.0, (note - 69) / 12.0);
        double onPitch = magnitude(output, frequency, 0.5, 1.5);
        Assert.True(onPitch > 4.0 * magnitude(output, frequency * 1.03, 0.5, 1.5), "3 % zu hoch");
        Assert.True(onPitch > 4.0 * magnitude(output, frequency * 0.97, 0.5, 1.5), "3 % zu tief");
    }

    [Fact]
    public void Material_DecidesHowLongHighPartialsRing()
    {
        float[] rubber = strikeWithMaterial(0.05);
        float[] steel = strikeWithMaterial(0.98);
        double fifthPartial = 440.0 * 5.0;
        double rubberRatio = magnitude(rubber, fifthPartial, 0.3, 0.8) / Math.Max(1e-12, magnitude(rubber, fifthPartial, 0.0, 0.1));
        double steelRatio = magnitude(steel, fifthPartial, 0.3, 0.8) / Math.Max(1e-12, magnitude(steel, fifthPartial, 0.0, 0.1));
        Assert.True(steelRatio > 5.0 * rubberRatio, $"Gummi {rubberRatio:0.0000}, Stahl {steelRatio:0.0000}");
    }

    [Fact]
    public void Friction_KeepsTheBodySounding_UntilTheKeyIsReleased()
    {
        MateriaParameters sound = new() { Humanize = 0.0 };
        sound.Strike.Level = 0.0;
        sound.Friction.Level = 0.8;
        sound.Bodies[0].DecaySeconds = 0.6;
        float[] output = render(sound, 6.0, (0.0, 57, 0.8f, 4.0)).Left;
        double early = level(output, 1.0, 1.5);
        Assert.True(early > 0.01, $"zu leise: {early}");
        Assert.InRange(level(output, 3.3, 3.8) / early, 0.5, 2.0);
        Assert.True(level(output, 5.6, 5.9) < early * 0.05);
    }

    [Theory]
    [InlineData(MateriaCoupling.Series)]
    [InlineData(MateriaCoupling.Interaction)]
    public void Coupling_BringsTheSecondBodyToLife(MateriaCoupling coupling)
    {
        // Balance ganz auf B: Ohne Kopplung ruht B, mit Kopplung klingt er.
        Assert.True(secondBodyLevel(coupling, 0.0) < 1e-4);
        Assert.True(secondBodyLevel(coupling, 0.6) > 5e-3);
    }

    [Theory]
    [InlineData("materia.solo-cello", 38)]
    [InlineData("materia.solo-cello", 45)]
    [InlineData("materia.solo-cello", 57)]
    [InlineData("materia.legato-gum", 38)]
    [InlineData("materia.wood-flute", 74)]
    [InlineData("materia.glass-harp", 57)]
    [InlineData("materia.tube-bass", 43)]
    [InlineData("materia.glass-tide", 60)]
    [InlineData("materia.cathedral", 62)]
    public void BowedAndCoupledSounds_StayOnTheirPitch(string presetIdentifier, int note)
    {
        // Der Bogen darf nicht auf einen Oberton springen, die Kopplung den Ton nicht verstimmen.
        MateriaParameters sound = MateriaPresets.FindByIdentifier(presetIdentifier)!.CreateParameters();
        sound.Humanize = 0.0;
        float[] output = render(sound, 1.6, (0.0, note, 0.8f, 1.5)).Left;
        double frequency = 440.0 * Math.Pow(2.0, (note - 69) / 12.0);
        (double strongest, double strongestCents) = (0.0, 0.0);
        for (double cents = -150.0; cents <= 150.0; cents += 5.0)
        {
            double found = magnitude(output, frequency * Math.Pow(2.0, cents / 1_200.0), 0.2, 1.4);
            (strongest, strongestCents) = found > strongest ? (found, cents) : (strongest, strongestCents);
        }

        Assert.InRange(strongestCents, -20.0, 20.0);
        Assert.True(strongest / Math.Sqrt(2.0) > 0.12 * level(output, 0.2, 1.4), "Grundton fehlt");
    }

    [Fact]
    public void SameSongPosition_SoundsTheSame_AndOtherPositionsVary()
    {
        MateriaParameters sound = new() { Humanize = 1.0 };
        sound.Strike.Noise = 0.8;
        float[] first = renderAt(sound, 4.0);
        Assert.Equal(first, renderAt(sound, 4.0));
        Assert.NotEqual(first, renderAt(sound, 5.0));
    }

    [Fact]
    public void Playing_AllocatesNothing()
    {
        MateriaParameters sound = MateriaPresets.Default.CreateParameters();
        sound.Bodies[1].IsEnabled = true;
        sound.Friction.Level = 0.5;
        sound.Sympathetic = 0.5;
        MateriaSynthesizer synthesizer = new(sound);
        synthesizer.Prepare(SampleRate, BlockSize);
        float[] left = new float[BlockSize];
        float[] right = new float[BlockSize];
        playBlocks(synthesizer, left, right);
        long before = GC.GetAllocatedBytesForCurrentThread();
        playBlocks(synthesizer, left, right);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void AllNotesReleased_BecomeSilent_AndFreeTheirVoices()
    {
        MateriaSynthesizer synthesizer = new(new MateriaParameters());
        synthesizer.Prepare(SampleRate, BlockSize);
        float[] left = new float[BlockSize];
        float[] right = new float[BlockSize];
        playBlocks(synthesizer, left, right);
        for (int block = 0; block < SampleRate * 8 / BlockSize; block++)
        {
            Array.Clear(left);
            Array.Clear(right);
            synthesizer.Render(left, right);
        }

        Assert.Equal(0, synthesizer.ActiveVoiceCount);
        Assert.True(peakOf(left) < 1e-4f);
    }

    [Fact]
    public void Stage_ShowsTheEnergyOfBothBodies()
    {
        MateriaParameters sound = new() { Coupling = MateriaCoupling.Parallel };
        sound.Bodies[1].IsEnabled = true;
        MateriaSynthesizer synthesizer = new(sound);
        synthesizer.Prepare(SampleRate, BlockSize);
        float[] bodyA = new float[MateriaSynthesizer.StagePartials];
        float[] bodyB = new float[MateriaSynthesizer.StagePartials];
        int hitsBefore = synthesizer.CopyStage(bodyA, bodyB).HitCount;
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.9f));
        for (int block = 0; block < 12; block++)
        {
            synthesizer.Render(new float[BlockSize], new float[BlockSize]);
        }

        Assert.True(synthesizer.CopyStage(bodyA, bodyB).HitCount > hitsBefore);
        Assert.Contains(bodyA, amplitude => amplitude > 0f);
        Assert.Contains(bodyB, amplitude => amplitude > 0f);
    }

    [Fact]
    public void Serializer_KeepsEverySetting_AndRejectsForeignText()
    {
        MateriaParameters sound = MateriaPresets.Default.CreateParameters();
        sound.Name = "Eigen";
        sound.Bodies[0].Material = 0.123;
        sound.Coupling = MateriaCoupling.Interaction;
        sound.MorphCorners[2] = MateriaPresets.All[5].CreateParameters();
        string text = MateriaSerializer.Encode(sound);
        MateriaParameters loaded = MateriaSerializer.TryDecode(text)!;
        Assert.Equal(text, MateriaSerializer.Encode(loaded));
        Assert.Equal(0.123, loaded.Bodies[0].Material);
        Assert.NotNull(loaded.MorphCorners[2]);
        Assert.Null(MateriaSerializer.TryDecode("afsaw1:abc"));
        Assert.Null(MateriaSerializer.TryDecode(MateriaSerializer.Prefix + "kein gültiger Inhalt"));
        Assert.Null(MateriaSerializer.TryDecode(null));
    }

    private static float[] strikeWithMaterial(double material)
    {
        MateriaParameters sound = new() { Humanize = 0.0 };
        sound.Strike.Hardness = 0.9;
        sound.Bodies[0].Material = material;
        return render(sound, 1.0, (0.0, 69, 0.9f, 0.95)).Left;
    }

    private static double secondBodyLevel(MateriaCoupling coupling, double amount)
    {
        MateriaParameters sound = new() { Coupling = coupling, CouplingAmount = amount, Balance = 1.0, Humanize = 0.0 };
        sound.Bodies[1].IsEnabled = true;
        return level(render(sound, 1.0, (0.0, 48, 0.8f, 0.9)).Left, 0.1, 0.8);
    }

    private static float[] renderAt(MateriaParameters sound, double startBeat)
    {
        MateriaSynthesizer synthesizer = new(sound);
        synthesizer.Prepare(SampleRate, BlockSize);
        synthesizer.SetTransport(startBeat, true);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f));
        float[] left = new float[SampleRate / 4 / BlockSize * BlockSize];
        float[] right = new float[left.Length];
        for (int start = 0; start < left.Length; start += BlockSize)
        {
            synthesizer.Render(left.AsSpan(start, BlockSize), right.AsSpan(start, BlockSize));
        }

        return left;
    }

    private static void playBlocks(MateriaSynthesizer synthesizer, float[] left, float[] right)
    {
        for (int note = 48; note < 72; note += 3)
        {
            synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.8f));
            for (int block = 0; block < 8; block++)
            {
                synthesizer.Render(left, right);
            }

            synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, note, 0f));
        }
    }

    // Spielt Noten (Beginn, Taste, Anschlag, Länge in Sekunden) blockweise.
    private static (float[] Left, float[] Right) render(MateriaParameters sound, double seconds, params (double Start, int Note, float Velocity, double Length)[] notes)
    {
        MateriaSynthesizer synthesizer = new(sound);
        synthesizer.Prepare(SampleRate, BlockSize);
        float[] left = new float[(int)(seconds * SampleRate)];
        float[] right = new float[left.Length];
        for (int start = 0; start < left.Length; start += BlockSize)
        {
            int count = Math.Min(BlockSize, left.Length - start);
            foreach ((double noteStart, int note, float velocity, double length) in notes)
            {
                int onset = (int)(noteStart * SampleRate);
                int release = (int)((noteStart + length) * SampleRate);
                if (onset >= start && onset < start + count)
                {
                    synthesizer.HandleEvent(new MidiEvent(onset - start, MidiEventType.NoteOn, note, velocity));
                }

                if (release >= start && release < start + count)
                {
                    synthesizer.HandleEvent(new MidiEvent(release - start, MidiEventType.NoteOff, note, 0f));
                }
            }

            synthesizer.Render(left.AsSpan(start, count), right.AsSpan(start, count));
        }

        return (left, right);
    }

    private static float peakOf(float[] samples)
    {
        float peak = 0f;
        foreach (float sample in samples)
        {
            if (!float.IsFinite(sample))
            {
                return float.NaN;
            }

            peak = Math.Max(peak, Math.Abs(sample));
        }

        return peak;
    }

    private static double level(float[] samples, double fromSeconds, double toSeconds)
    {
        ReadOnlySpan<float> window = samples.AsSpan((int)(fromSeconds * SampleRate), (int)((toSeconds - fromSeconds) * SampleRate));
        double sum = 0.0;
        foreach (float sample in window)
        {
            sum += sample * sample;
        }

        return Math.Sqrt(sum / window.Length);
    }

    // Stärke einer Frequenz im Ausschnitt (Hann-Fenster).
    private static double magnitude(float[] samples, double frequency, double fromSeconds, double toSeconds)
    {
        int first = (int)(fromSeconds * SampleRate);
        int count = (int)((toSeconds - fromSeconds) * SampleRate);
        double real = 0.0;
        double imaginary = 0.0;
        for (int index = 0; index < count; index++)
        {
            double weighted = samples[first + index] * (0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / count)));
            (double sine, double cosine) = Math.SinCos(2.0 * Math.PI * frequency * index / SampleRate);
            real += weighted * cosine;
            imaginary += weighted * sine;
        }

        return Math.Sqrt((real * real) + (imaginary * imaginary)) * 4.0 / count;
    }
}
