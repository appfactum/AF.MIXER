using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playground;

namespace AF.Mixer.Tests.Engine;

/// <summary>Mikrofon-Looper des Spielplatzes: gespielte Takte ersetzen, stille Takte bleiben, Schloss, „Dazu“, Leeren.</summary>
public sealed class PlaygroundAudioCaptureTests
{
    private const int SampleRate = 48_000;
    private const int BlockSize = 256;
    private const double Tempo = 120.0;

    // Ein Takt bei 120 BPM: 2 s.
    private const double BarSeconds = 2.0;

    /// <summary>Spielt einen Eingang (Sinus mit der gegebenen Lautstärke) in die Aufnahme, Uhr und Blöcke wie die Engine.</summary>
    private sealed class Rig
    {
        private readonly LiveInputBuffer _input = new();
        private readonly float[] _chunk = new float[BlockSize];
        private double _phase;
        private long _frame;

        public Rig(int bars)
        {
            _input.Configure(1);
            Body = new PlaygroundBodyRuntime(Guid.NewGuid(), new SilentInstrument(), isDrumKit: false, levelTrim: 1f);
            Capture.Configure(Body, bars, Tempo, SampleRate, BlockSize);
            Capture.IsArmed = true;
            Capture.ThresholdDecibels = -40;
        }

        public PlaygroundAudioCapture Capture { get; } = new();

        public PlaygroundBodyRuntime Body { get; }

        public void Run(double seconds, float amplitude)
        {
            double beatsPerFrame = Tempo / 60.0 / SampleRate;
            int blocks = (int)Math.Ceiling(seconds * SampleRate / BlockSize);
            for (int blockIndex = 0; blockIndex < blocks; blockIndex++)
            {
                for (int sampleIndex = 0; sampleIndex < _chunk.Length; sampleIndex++)
                {
                    _chunk[sampleIndex] = amplitude * (float)Math.Sin(_phase);
                    _phase += 2 * Math.PI * 220 / SampleRate;
                }

                _input.Write(_chunk, 1);
                _input.BeginBlock(BlockSize);
                Capture.Process(_input, _frame * beatsPerFrame, beatsPerFrame, BlockSize);
                _frame += BlockSize;
            }
        }

        /// <summary>Lautester Wert eines Takts im Loop (ohne die Ränder).</summary>
        public float BarPeak(int barIndex)
        {
            float[] loop = Capture.LoopLeft;
            int barFrames = Capture.BarFrames;
            float peak = 0f;
            for (int frameIndex = (barIndex * barFrames) + (barFrames / 4); frameIndex < ((barIndex + 1) * barFrames) - (barFrames / 4); frameIndex++)
            {
                peak = Math.Max(peak, Math.Abs(loop[frameIndex]));
            }

            return peak;
        }
    }

    [Fact]
    public void APlayedBar_IsReplaced_AndASilentPassKeepsIt()
    {
        Rig rig = new(bars: 2);
        Assert.NotNull(rig.Body.TakeAudio);

        // Zwei Durchläufe mit Signal: beide Takte werden gefüllt.
        rig.Run(BarSeconds * 4.3, 0.5f);
        Assert.True(rig.Capture.HasAudio);
        Assert.InRange(rig.BarPeak(0), 0.4f, 0.55f);
        Assert.InRange(rig.BarPeak(1), 0.4f, 0.55f);

        // Stille: nichts wird gelöscht (der angespielte Durchlauf am Ende von eben zählt noch, deshalb Takt 2).
        rig.Run(BarSeconds * 2, 0f);
        int version = rig.Capture.BarVersion(1);
        Assert.True(version > 0);
        rig.Run(BarSeconds * 4, 0f);
        Assert.InRange(rig.BarPeak(1), 0.4f, 0.55f);
        Assert.Equal(version, rig.Capture.BarVersion(1));

        // Leiser gespielt (über der Schwelle): die Takte werden ersetzt.
        rig.Run(BarSeconds * 4.3, 0.1f);
        Assert.InRange(rig.BarPeak(0), 0.08f, 0.12f);
        Assert.InRange(rig.BarPeak(1), 0.08f, 0.12f);
        Assert.True(rig.Capture.BarVersion(1) > version);
    }

    [Fact]
    public void LockedBars_StayUntouched_AndClearEmptiesTheLoop()
    {
        Rig rig = new(bars: 2);
        rig.Run(BarSeconds * 4.3, 0.5f);
        rig.Capture.SetLockedBars(0b01);
        rig.Run(BarSeconds * 4, 0.1f);
        Assert.InRange(rig.BarPeak(0), 0.4f, 0.55f);
        Assert.InRange(rig.BarPeak(1), 0.08f, 0.12f);

        rig.Capture.ClearBar(1);
        rig.Run(0.05, 0f);
        Assert.Equal(0f, rig.BarPeak(1));
        Assert.True(rig.Capture.HasAudio);

        rig.Capture.Clear();
        rig.Run(0.05, 0f);
        Assert.False(rig.Capture.HasAudio);
        Assert.Equal(0f, rig.BarPeak(0));
    }

    [Fact]
    public void Overdub_LayersThePassOnTop()
    {
        Rig rig = new(bars: 1);
        rig.Run(BarSeconds * 2.3, 0.2f);
        float first = rig.BarPeak(0);
        Assert.InRange(first, 0.15f, 0.25f);

        rig.Capture.IsOverdub = true;
        rig.Run(BarSeconds * 1.0, 0.2f);
        Assert.True(rig.BarPeak(0) > first * 1.5f, $"Nach „Dazu“ {rig.BarPeak(0)}, vorher {first}");
    }

    [Fact]
    public void UnarmedOrBelowTheThreshold_NothingIsRecorded()
    {
        Rig rig = new(bars: 1);
        rig.Run(BarSeconds * 2.3, 0.001f);
        Assert.False(rig.Capture.HasAudio);

        rig.Capture.IsArmed = false;
        rig.Run(BarSeconds * 2.3, 0.5f);
        Assert.False(rig.Capture.HasAudio);
        Assert.True(rig.Capture.TakeInputPeak() > 0.4f);
    }

    [Fact]
    public void WhileRecording_TheLiveWaveformGrows_AndRecordOffKeepsTheFinishedBar()
    {
        Rig rig = new(bars: 2);
        float[] live = new float[PlaygroundAudioCapture.LivePeakCount * 2];

        // Mitten im ersten Takt: etwa die Hälfte der Spalten ist schon da, mit dem Pegel des Gesangs.
        rig.Run(BarSeconds * 0.5, 0.5f);
        int columns = rig.Capture.CopyLivePeaks(live);
        Assert.InRange(columns, PlaygroundAudioCapture.LivePeakCount / 4, (PlaygroundAudioCapture.LivePeakCount * 3) / 4);
        Assert.InRange(live[((columns / 2) * 2) + 1], 0.3f, 0.55f);

        // Kurz nach dem Taktende Record aus: der fertig gesungene Takt bleibt, der angefangene entfällt.
        rig.Run((BarSeconds * 0.5) + 0.1, 0.5f);
        rig.Capture.IsArmed = false;
        rig.Run(0.05, 0f);
        Assert.Equal(0, rig.Capture.CopyLivePeaks(live));
        Assert.True(rig.Capture.HasAudio);
        Assert.InRange(rig.BarPeak(0), 0.4f, 0.55f);
        Assert.Equal(0f, rig.BarPeak(1));
    }
}
