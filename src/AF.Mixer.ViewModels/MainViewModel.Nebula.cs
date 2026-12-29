using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.ViewModels;

/// <summary>Aufnahmen aus dem Song für AF Nebula: der Ton anderer Instrumente und die Audio-Clips.</summary>
public sealed partial class MainViewModel
{
    private const int CapturedNote = 60;
    private const double CapturedHoldSeconds = 6.0;
    private const double CapturedSeconds = 9.0;
    private const int CaptureBlockSize = 512;
    private const int MaximumClipOffers = 60;
    private static readonly int[] s_capturedDrumNotes = [36, 42, 38, 42, 45, 46, 48, 39, 36, 49];

    // Alle anderen Spuren mit Instrument (außer Plugins, die in einer eigenen Umgebung laufen) und alle Audio-Clips.
    private List<NebulaSourceOffer> nebulaSourcesOf(TrackViewModel track)
    {
        List<NebulaSourceOffer> offers = [];
        List<NebulaSourceOffer> clips = [];
        foreach (TrackViewModel other in Tracks)
        {
            TrackDefinition definition = other.SoundDefinition;
            if (other != track && other.IsInstrumentTrack && definition.InstrumentKind != InstrumentKind.Plugin)
            {
                offers.Add(new NebulaSourceOffer(other.Name, IsInstrument: true, () => captureInstrument(definition, other.IsDrumTrack)));
            }

            foreach (ClipViewModel clip in other.Clips.Where(clip => clip.Definition.Audio?.ActiveTake is { FilePath.Length: > 0 }))
            {
                if (clips.Count < MaximumClipOffers)
                {
                    clips.Add(new NebulaSourceOffer(clip.Name.Length > 0 ? clip.Name : other.Name, IsInstrument: false, () => captureClip(clip)));
                }
            }
        }

        offers.AddRange(clips);
        return offers;
    }

    // Spielt einen langen Ton (bei Schlagzeug eine Folge von Schlägen) mit einer eigenen Fassung des Instruments.
    private static (float[] Left, float[] Right, int SampleRate)? captureInstrument(TrackDefinition definition, bool isDrumKit)
    {
        const int SampleRate = 48_000;
        try
        {
            IInstrument instrument = InstrumentFactory.Create(definition).Instrument;
            using IDisposable? owned = instrument as IDisposable;
            instrument.Prepare(SampleRate, CaptureBlockSize);
            float[] left = new float[(int)(CapturedSeconds * SampleRate)];
            float[] right = new float[left.Length];
            int stepBlocks = (int)(0.6 * SampleRate / CaptureBlockSize);
            int releaseBlock = (int)(CapturedHoldSeconds * SampleRate / CaptureBlockSize);
            for (int block = 0; block * CaptureBlockSize < left.Length; block++)
            {
                if (isDrumKit && block % stepBlocks == 0 && block / stepBlocks < s_capturedDrumNotes.Length)
                {
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, s_capturedDrumNotes[block / stepBlocks], 0.85f));
                }
                else if (!isDrumKit && (block == 0 || block == releaseBlock))
                {
                    instrument.HandleEvent(new MidiEvent(0, block == 0 ? MidiEventType.NoteOn : MidiEventType.NoteOff, CapturedNote, 0.8f));
                }

                int start = block * CaptureBlockSize;
                int count = Math.Min(CaptureBlockSize, left.Length - start);
                instrument.Render(left.AsSpan(start, count), right.AsSpan(start, count));
            }

            return trimSilence(left, right, SampleRate);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or IOException or NotSupportedException)
        {
            return null;
        }
    }

    // Der Clip, wie er im Song klingt (Tempo, Tonhöhe, Rückwärts), höchstens so lang, wie ein Klang speichern kann.
    private (float[] Left, float[] Right, int SampleRate)? captureClip(ClipViewModel clip)
    {
        if (clip.Definition.Audio is not { ActiveTake: { } take } audio)
        {
            return null;
        }

        try
        {
            AudioSource file = AudioSourceCache.Shared.Load(take.PlaybackPath(ResolveAudioPath));
            AudioSource rendered = ClipAudioRenderer.RenderAligned(file, take.FileOffsetSeconds + audio.SourceOffsetSeconds, audio, clip.StartBeat, clip.LengthBeats, TempoTrack.TempoMap, file.SampleRate);
            return trimSilence(rendered.Left, rendered.Right, (int)Math.Round(rendered.SampleRate));
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or IOException or NotSupportedException or UnauthorizedAccessException or InvalidDataException)
        {
            return null;
        }
    }

    // Schneidet Stille am Anfang und Ende ab und begrenzt auf die speicherbare Länge; null, wenn nichts klingt.
    private static (float[] Left, float[] Right, int SampleRate)? trimSilence(float[] left, float[] right, int sampleRate)
    {
        const float Threshold = 0.001f;
        int first = 0;
        while (first < left.Length && Math.Max(Math.Abs(left[first]), Math.Abs(right[first])) < Threshold)
        {
            first++;
        }

        int last = left.Length - 1;
        while (last > first && Math.Max(Math.Abs(left[last]), Math.Abs(right[last])) < Threshold)
        {
            last--;
        }

        int end = Math.Min(last + 1, first + (int)(EmbeddedAudio.MaximumSeconds * sampleRate));
        return end - first < sampleRate / 20 ? null : (left[first..end], right[first..end], sampleRate);
    }
}
