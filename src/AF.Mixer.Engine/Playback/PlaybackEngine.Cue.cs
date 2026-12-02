using AF.Mixer.Model;

namespace AF.Mixer.Engine.Playback;

/// <summary>Kopfhörer-Mix (Cue) auf einem zweiten Ausgangspaar.</summary>
public sealed partial class PlaybackEngine
{
    private float[] _cueBuffer = [];
    private float[] _stereoScratch = [];
    private bool _isCueRenderActive;

    /// <summary>
    /// Übernimmt die Kopfhörer-Einstellungen aus dem Projekt (UI-Thread): Pre-Fader-Abgriffe für die eigene Mischung,
    /// Metronom nur im Kopfhörer.
    /// </summary>
    public void RefreshCueMix()
    {
        CueMixDefinition cue = Project.CueMix;
        Metronome.IsMutedInMaster = false;
        foreach (TrackRuntime track in _tracks)
        {
            if (cue.IsEnabled && !cue.FollowsMaster)
            {
                track.ChannelStrip.IsPreFaderTapNeeded = true;
            }
        }
    }

    /// <summary>
    /// Rechnet einen mehrkanaligen Block: Master auf Kanal 1/2, Kopfhörer-Mix auf <paramref name="cueFirstChannel"/>,
    /// übrige Kanäle still. Läuft im Audio-Thread; die Puffer wachsen nur beim ersten großen Block.
    /// </summary>
    public void RenderMultichannel(Span<float> interleavedOutput, int channelCount, int cueFirstChannel)
    {
        if (channelCount <= 2)
        {
            RenderInterleaved(interleavedOutput);
            return;
        }

        int frameCount = interleavedOutput.Length / channelCount;
        if (_stereoScratch.Length < frameCount * 2)
        {
            _stereoScratch = new float[frameCount * 2];
            _cueBuffer = new float[frameCount * 2];
        }

        CueMixDefinition cue = Project.CueMix;
        bool isCueValid = cue.IsEnabled && cueFirstChannel >= 2 && cueFirstChannel + 1 < channelCount;
        Metronome.IsMutedInMaster = isCueValid && cue.IsMetronomeOnlyInCue;
        _isCueRenderActive = isCueValid;
        Span<float> stereo = _stereoScratch.AsSpan(0, frameCount * 2);
        RenderInterleaved(stereo);
        _isCueRenderActive = false;
        interleavedOutput.Clear();
        for (int frame = 0; frame < frameCount; frame++)
        {
            int target = frame * channelCount;
            interleavedOutput[target] = stereo[frame * 2];
            interleavedOutput[target + 1] = stereo[(frame * 2) + 1];
            if (isCueValid)
            {
                interleavedOutput[target + cueFirstChannel] = _cueBuffer[frame * 2];
                interleavedOutput[target + cueFirstChannel + 1] = _cueBuffer[(frame * 2) + 1];
            }
        }
    }

    // Ein Teilblock des Kopfhörer-Mix: Kopie des Masters oder Summe der Spuren vor dem Fader, dazu das Metronom.
    private void MixCueBlock(ReadOnlySpan<float> masterInterleaved, int frameOffset, int frameCount)
    {
        CueMixDefinition cue = Project.CueMix;
        float gain = (float)Dsp.AudioMath.DecibelsToGain(cue.VolumeDecibels);
        Span<float> destination = _cueBuffer.AsSpan(frameOffset * 2, frameCount * 2);
        if (cue.FollowsMaster)
        {
            masterInterleaved.CopyTo(destination);
        }
        else
        {
            destination.Clear();
            bool isAnySoloed = false;
            foreach (TrackRuntime track in _tracks)
            {
                isAnySoloed |= track.Definition.IsSoloed;
            }

            foreach (TrackRuntime track in _tracks)
            {
                TrackDefinition definition = track.Definition;
                float level = (float)definition.CueLevel;
                if (level <= 0f || definition.IsMuted || (isAnySoloed && !definition.IsSoloed) || !track.ChannelStrip.IsPreFaderTapNeeded)
                {
                    continue;
                }

                ReadOnlySpan<float> left = track.ChannelStrip.PreFaderBuffer.GetChannel(0, frameCount);
                ReadOnlySpan<float> right = track.ChannelStrip.PreFaderBuffer.GetChannel(1, frameCount);
                for (int frame = 0; frame < frameCount; frame++)
                {
                    destination[frame * 2] += left[frame] * level;
                    destination[(frame * 2) + 1] += right[frame] * level;
                }
            }
        }

        if (cue.IncludesMetronome)
        {
            ReadOnlySpan<float> clickLeft = Metronome.CueBuffer.GetChannel(0, frameCount);
            ReadOnlySpan<float> clickRight = Metronome.CueBuffer.GetChannel(1, frameCount);
            bool isClickInMaster = !Metronome.IsMutedInMaster;
            for (int frame = 0; frame < frameCount; frame++)
            {
                // Folgt der Kopfhörer dem Master, ist der Klick dort schon enthalten.
                if (!(cue.FollowsMaster && isClickInMaster))
                {
                    destination[frame * 2] += clickLeft[frame];
                    destination[(frame * 2) + 1] += clickRight[frame];
                }
            }
        }

        for (int index = 0; index < destination.Length; index++)
        {
            destination[index] *= gain;
        }
    }
}
