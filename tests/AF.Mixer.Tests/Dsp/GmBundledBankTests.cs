using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.General;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Engine.Playback;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Die mitgelieferte Klangbank des AF GMSynth (komprimierter SoundFont, .sf3): vollständig und spielbar.</summary>
public sealed class GmBundledBankTests
{
    private const double SampleRate = 48_000.0;

    /// <summary>Pfad der mitgelieferten Bank im Quellbaum; null, wenn die Tests ohne ihn laufen.</summary>
    internal static string? BankPath()
    {
        string? folder = AppContext.BaseDirectory;
        while (folder is not null)
        {
            foreach (string candidate in (string[])[folder, Path.Combine(folder, "afmixer")])
            {
                string path = Path.Combine(candidate, "src", "AF.Mixer.App", "Sounds", "GM", GmBankLocator.BuiltInFileName);
                if (File.Exists(path))
                {
                    return path;
                }
            }

            folder = Path.GetDirectoryName(folder);
        }

        return null;
    }

    private static float[] Play(GmSoundBank bank, GmSynthParameters parameters, int note, double seconds)
    {
        GmSynth synth = new(GmSynth.PrepareForPlaying(parameters, new GmBankSet([bank]), GmSynthMode.Modern, 64, GmBankSelectMode.FollowSender));
        Assert.Null(synth.LoadProblem);
        synth.Prepare(SampleRate, 256);
        synth.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.8f));
        int blocks = (int)(seconds * SampleRate / 256);
        float[] left = new float[blocks * 256];
        float[] right = new float[blocks * 256];
        for (int block = 0; block < blocks; block++)
        {
            synth.Render(left.AsSpan(block * 256, 256), right.AsSpan(block * 256, 256));
        }

        return left;
    }

    private static double Rms(ReadOnlySpan<float> samples)
    {
        double sum = 0.0;
        foreach (float sample in samples)
        {
            sum += sample * sample;
        }

        return Math.Sqrt(sum / Math.Max(1, samples.Length));
    }

    [Fact]
    public void BundledBank_HasAllGeneralMidiSoundsAndDrumKits()
    {
        if (BankPath() is not { } path)
        {
            return;
        }

        GmBankLocator.EnsureDecoder();
        GmSoundBank bank = GmBankHost.Load(path);
        Assert.Equal("SF3", bank.Format);
        for (int program = 0; program < 128; program++)
        {
            Assert.NotNull(bank.Find(0, program, false));
        }

        Assert.NotNull(bank.Find(0, 0, true));
        Assert.True(bank.Presets.Count(preset => preset.IsDrums) >= 5);
    }

    /// <summary>
    /// Jeder Klang der Bank lässt sich auspacken, ohne dass der Dekoder hängen bleibt (vorher Endlosschleife bei zwei
    /// Cello-Samples: Projekte mit Streichern froren beim Öffnen ein).
    /// </summary>
    [Fact]
    public async Task BundledBank_DecodesEverySoundWithoutHanging()
    {
        if (BankPath() is not { } path)
        {
            return;
        }

        GmBankLocator.EnsureDecoder();
        GmSoundBank bank = GmBankHost.Load(path);

        // Großzügige Grenze: Ausgelastete Build-Rechner brauchen über drei Minuten, ein Hänger endet nie.
        Task<int> decoding = Task.Run(() => bank.Presets.Count(preset => bank.Zones(preset).Count == 0));
        Assert.Same(decoding, await Task.WhenAny(decoding, Task.Delay(TimeSpan.FromMinutes(10))));
        Assert.Equal(0, await decoding);
    }

    [Fact]
    public void BundledBank_PlaysPianoStringsAndDrums()
    {
        if (BankPath() is not { } path)
        {
            return;
        }

        GmBankLocator.EnsureDecoder();
        GmSoundBank bank = GmBankHost.Load(path);

        // Flügel, eingestrichenes A: hörbar, und die stärkste Teilschwingung liegt bei 440 Hz oder einem Vielfachen.
        float[] piano = Play(bank, new GmSynthParameters { Program = 0, Reverb = 0.0 }, 69, 1.0);
        Assert.InRange(Rms(piano.AsSpan(2_400, 24_000)), 0.003, 0.7);
        double best = 0.0;
        double bestFrequency = 0.0;
        foreach (double frequency in (double[])[220.0, 311.1, 440.0, 466.2, 622.3, 880.0, 1_320.0])
        {
            double real = 0.0;
            double imaginary = 0.0;
            for (int index = 2_400; index < 26_400; index++)
            {
                double phase = 2.0 * Math.PI * frequency * index / SampleRate;
                real += piano[index] * Math.Cos(phase);
                imaginary += piano[index] * Math.Sin(phase);
            }

            double magnitude = Math.Sqrt((real * real) + (imaginary * imaginary));
            if (magnitude > best)
            {
                best = magnitude;
                bestFrequency = frequency;
            }
        }

        Assert.Contains(bestFrequency, (double[])[440.0, 880.0, 1_320.0]);

        // Streicher halten den Ton (Schleife), Schlagzeug klingt und verklingt.
        float[] strings = Play(bank, new GmSynthParameters { Program = 48, Reverb = 0.0 }, 60, 2.0);
        Assert.True(Rms(strings.AsSpan(72_000)) > 0.005);
        float[] kick = Play(bank, new GmSynthParameters { IsDrums = true, Reverb = 0.0 }, 36, 2.0);
        Assert.True(Rms(kick.AsSpan(0, 9_600)) > 0.01);
        Assert.True(Rms(kick.AsSpan(86_400)) < Rms(kick.AsSpan(0, 9_600)) * 0.05);
    }

    [Fact]
    public void BundledBank_ZonesCarryLoopsInsideTheirOwnSample()
    {
        if (BankPath() is not { } path)
        {
            return;
        }

        GmBankLocator.EnsureDecoder();
        GmSoundBank bank = GmBankHost.Load(path);
        IReadOnlyList<SampleZone> zones = bank.Zones(bank.Find(0, 48, false)!);
        Assert.NotEmpty(zones);
        Assert.Contains(zones, zone => zone.LoopMode != SampleLoopMode.NoLoop);
        Assert.All(zones, zone =>
        {
            Assert.InRange(zone.EndIndex, 1, zone.Sample.Samples.Length);
            Assert.InRange(zone.LoopEndIndex, zone.LoopStartIndex + 1, zone.EndIndex);
        });
    }
}
