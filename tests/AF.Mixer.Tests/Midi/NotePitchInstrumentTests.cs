using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Drums;
using AF.Mixer.Dsp.Instruments.Keys;
using AF.Mixer.Dsp.Instruments.Organ;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Midi;

/// <summary>Tonhöhe, Lautstärke und Panorama je Note bei AF Keys, AF Organ, AF Pads und der Drum-Maschine.</summary>
public sealed class NotePitchInstrumentTests
{
    private const int SampleRate = 48_000;

    /// <summary>Alle Klangerzeugungen der beiden Tasteninstrumente.</summary>
    public static TheoryData<string> Keyboards => ["Grand", "TineElectric", "Reed", "Clavinet", "Harpsichord", "Tonewheel", "Vox", "Farfisa"];

    [Theory]
    [MemberData(nameof(Keyboards))]
    public void HeldNote_GlidesToTheNewPitchWithoutAClick(string sound)
    {
        IInstrument instrument = Create(sound);
        instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 57, 0.8f));
        float[] before = Render(instrument, 24_000);

        // Sieben Halbtöne in 50 ms, danach halten.
        float[] glide = new float[2_400];
        for (int step = 0; step < 75; step++)
        {
            instrument.HandleEvent(new MidiEvent(0, MidiEventType.NotePitch, 57, 7f * (step + 1) / 75f));
            Render(instrument, 32).CopyTo(glide, step * 32);
        }

        Render(instrument, 4_800);
        float[] after = Render(instrument, 16_384);
        double bent = Harmonics(after, 64);
        double original = Harmonics(after, 57);
        Assert.True(bent > original * 4.0, $"{sound}: neu {bent:0.000000}, alt {original:0.000000}");

        // Mit der Tonhöhe wächst die Steilheit um das 1,5-Fache; ein Knacken läge weit darüber.
        double steepest = Math.Max(Steepest(before.AsSpan(16_000)), Steepest(after));
        Assert.True(Steepest(glide) < (steepest * 2.2) + 1e-4, $"{sound}: {Steepest(glide):0.0000} gegen {steepest:0.0000}");
    }

    [Theory]
    [MemberData(nameof(Keyboards))]
    public void PitchBeforeTheNote_SoundsLikeTheOtherKey_AndEndsWithAllNotesOff(string sound)
    {
        IInstrument instrument = Create(sound);
        instrument.HandleEvent(new MidiEvent(0, MidiEventType.NotePitch, 57, -3f));
        instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 57, 0.8f));
        Render(instrument, 9_600);
        float[] bent = Render(instrument, 16_384);
        Assert.True(Harmonics(bent, 54) > Harmonics(bent, 57) * 4.0, sound);

        // Loslassen: nichts bleibt hängen.
        instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 57, 0f));
        instrument.HandleEvent(new MidiEvent(0, MidiEventType.AllNotesOff, 0, 0f));
        Render(instrument, SampleRate * 6);
        Assert.True(Rms(Render(instrument, 4_800)) < Rms(bent) * 0.02, sound);

        instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 57, 0.8f));
        Render(instrument, 9_600);
        float[] plain = Render(instrument, 16_384);
        Assert.True(Harmonics(plain, 57) > Harmonics(plain, 54) * 4.0, sound);
    }

    [Theory]
    [MemberData(nameof(Keyboards))]
    public void OtherKeys_KeepTheirPitch(string sound)
    {
        IInstrument instrument = Create(sound);
        instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 57, 0.8f));
        instrument.HandleEvent(new MidiEvent(0, MidiEventType.NotePitch, 60, 3f));
        Render(instrument, 9_600);
        float[] samples = Render(instrument, 16_384);
        Assert.True(Harmonics(samples, 57) > Harmonics(samples, 60) * 4.0, sound);
    }

    [Theory]
    [InlineData(36, 12f)]
    [InlineData(38, 7f)]
    [InlineData(45, 12f)]
    [InlineData(56, 7f)]
    [InlineData(42, -12f)]
    public void DrumMachine_TunesSingleNotes(int note, float semitones)
    {
        DrumMachine plain = new(DrumKitPresets.ClassicAnalog.CreateParameters());
        DrumMachine tuned = new(DrumKitPresets.ClassicAnalog.CreateParameters());
        plain.Prepare(SampleRate, 512);
        tuned.Prepare(SampleRate, 512);
        tuned.HandleEvent(new MidiEvent(0, MidiEventType.NotePitch, note, semitones));
        plain.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.9f));
        tuned.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.9f));
        double plainCrossings = Crossings(Render(plain, 6_000));
        double tunedCrossings = Crossings(Render(tuned, 6_000));
        Assert.True(semitones > 0f ? tunedCrossings > plainCrossings * 1.02 : tunedCrossings < plainCrossings * 0.95, $"{plainCrossings} → {tunedCrossings}");
    }

    [Theory]
    [InlineData("Grand")]
    [InlineData("Clavinet")]
    [InlineData("Drums")]
    [InlineData("Pads")]
    public void VolumeAndPan_ActOnOneNote(string sound)
    {
        int note = sound is "Drums" or "Pads" ? 38 : 57;
        IInstrument centered = Create(sound);
        IInstrument right = Create(sound);
        IInstrument quiet = Create(sound);
        right.HandleEvent(new MidiEvent(0, MidiEventType.NotePan, note, 1f));
        quiet.HandleEvent(new MidiEvent(0, MidiEventType.NoteVolume, note, 0.25f));
        foreach (IInstrument instrument in (IInstrument[])[centered, right, quiet])
        {
            instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.9f));
        }

        float[] left = new float[6_000];
        float[] rightChannel = new float[6_000];
        right.Render(left, rightChannel);
        Assert.True(Rms(rightChannel) > Rms(left) * 3.0, $"{Rms(left)} {Rms(rightChannel)}");
        double reduction = Rms(Render(quiet, 6_000)) / Rms(Render(centered, 6_000));
        Assert.InRange(reduction, 0.1, 0.45);
    }

    [Fact]
    public void Pads_FollowThePitchWhileSounding()
    {
        PadsInstrument plain = (PadsInstrument)Create("Pads");
        PadsInstrument tuned = (PadsInstrument)Create("Pads");
        plain.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 36, 0.9f));
        tuned.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 36, 0.9f));
        Assert.Equal(Render(plain, 1_000), Render(tuned, 1_000));
        tuned.HandleEvent(new MidiEvent(0, MidiEventType.NotePitch, 36, 12f));
        Assert.True(Crossings(Render(tuned, 4_000)) > Crossings(Render(plain, 4_000)) * 1.2);
    }

    private static IInstrument Create(string sound)
    {
        IInstrument instrument = sound switch
        {
            "Tonewheel" => new TonewheelOrgan(Organ(OrganModel.Tonewheel)),
            "Vox" => new TonewheelOrgan(Organ(OrganModel.Vox)),
            "Farfisa" => new TonewheelOrgan(Organ(OrganModel.Farfisa)),
            "Drums" => new DrumMachine(DrumKitPresets.ClassicAnalog.CreateParameters()),
            "Pads" => InstrumentFactory.Create(new TrackDefinition { InstrumentKind = InstrumentKind.Pads, PresetIdentifier = InstrumentCatalog.Info(InstrumentKind.Pads).DefaultPresetIdentifier }).Instrument,
            _ => new KeysInstrument(Keys(Enum.Parse<KeysModel>(sound == "Grand" ? nameof(KeysModel.ConcertGrand) : sound == "TineElectric" ? nameof(KeysModel.Tine) : sound))),
        };
        instrument.Prepare(SampleRate, 512);
        return instrument;
    }

    private static KeysParameters Keys(KeysModel model)
    {
        KeysParameters parameters = new() { RoomAmount = 0.0 };
        parameters.LayerA.Model = model;
        return parameters;
    }

    // Ohne Vibrato, Leslie, Hall und Übersprechen: gemessen wird die Tonhöhe.
    private static TonewheelOrganParameters Organ(OrganModel model) => new()
    {
        Model = model,
        IsRotarySpeakerEnabled = false,
        VibratoMode = OrganVibratoMode.Off,
        ComboVibrato = ComboVibrato.Off,
        SpringReverb = 0.0,
        Leakage = 0.0,
        Crosstalk = 0.0,
        KeyClick = 0.0,
        IsPercussionEnabled = true,
    };

    private static float[] Render(IInstrument instrument, int frames)
    {
        float[] left = new float[frames];
        float[] right = new float[frames];
        for (int offset = 0; offset < frames; offset += 512)
        {
            int length = Math.Min(512, frames - offset);
            instrument.Render(left.AsSpan(offset, length), right.AsSpan(offset, length));
        }

        return left;
    }

    private static double Rms(float[] samples) => Math.Sqrt(samples.Average(sample => (double)sample * sample));

    private static double Steepest(ReadOnlySpan<float> samples)
    {
        double steepest = 0.0;
        for (int index = 1; index < samples.Length; index++)
        {
            steepest = Math.Max(steepest, Math.Abs(samples[index] - samples[index - 1]));
        }

        return steepest;
    }

    private static double Crossings(float[] samples)
    {
        int crossings = 0;
        for (int index = 1; index < samples.Length; index++)
        {
            crossings += samples[index - 1] < 0f != samples[index] < 0f ? 1 : 0;
        }

        return crossings;
    }

    // Energie auf Grundton und zweitem Teilton einer Note.
    private static double Harmonics(float[] samples, int note)
    {
        double total = 0.0;
        for (int harmonic = 1; harmonic <= 2; harmonic++)
        {
            double step = 2.0 * Math.PI * harmonic * AudioMath.NoteNumberToFrequency(note) / SampleRate;
            double real = 0.0;
            double imaginary = 0.0;
            for (int index = 0; index < samples.Length; index++)
            {
                double window = 0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / samples.Length));
                real += samples[index] * window * Math.Cos(step * index);
                imaginary += samples[index] * window * Math.Sin(step * index);
            }

            total += Math.Sqrt((real * real) + (imaginary * imaginary)) / samples.Length;
        }

        return total;
    }
}
