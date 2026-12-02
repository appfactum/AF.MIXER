using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// „Bus als eigener Kanal“ für AF Pads: Ein Bus des Kits geht dann nicht mehr in die Summe des Instruments, sondern
/// auf eine eigene Audiospur direkt hinter der Pads-Spur – mit Fader, Panorama, Effekten, Sends und Automation wie
/// jede andere Spur im Mixer.
/// </summary>
public static class PadsBusChannels
{
    /// <summary>Spur, die einen Bus einer Pads-Spur spielt (null = keine).</summary>
    public static TrackDefinition? FindChannel(ProjectDocument project, TrackDefinition padsTrack, int busIndex)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(padsTrack);
        string source = InstrumentBusTap.Format(padsTrack.Identifier, busIndex);
        return project.Tracks.FirstOrDefault(track => track.InstrumentKind == InstrumentKind.Audio && track.InstrumentBusSource == source);
    }

    /// <summary>True, wenn <see cref="Set"/> etwas ändern würde (Vorbedingung für den Rückgängig-Schritt).</summary>
    public static bool NeedsChange(ProjectDocument project, TrackDefinition padsTrack, int busIndex, bool isSeparate)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(padsTrack);
        if (padsTrack.InstrumentKind != InstrumentKind.Pads || (uint)busIndex >= PadsParameters.BusCount)
        {
            return false;
        }

        PadsParameters kit = PadsSerializer.TryDecode(padsTrack.InstrumentData)
            ?? (PadsParameters)InstrumentFactory.CreatePresetParameters(padsTrack);
        return kit.Buses[busIndex].IsSeparateOutput != isSeparate || (FindChannel(project, padsTrack, busIndex) is not null) != isSeparate;
    }

    /// <summary>
    /// Schaltet einen Bus als eigenen Kanal ein oder aus: setzt den Ausgang im Kit der Spur und legt die Audiospur an
    /// bzw. entfernt sie. Liefert true, wenn sich etwas geändert hat (dann das Projekt neu aufbauen).
    /// </summary>
    public static bool Set(ProjectDocument project, TrackDefinition padsTrack, int busIndex, bool isSeparate, string channelName)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(padsTrack);
        if (padsTrack.InstrumentKind != InstrumentKind.Pads || (uint)busIndex >= PadsParameters.BusCount)
        {
            return false;
        }

        PadsParameters kit = PadsSerializer.TryDecode(padsTrack.InstrumentData)
            ?? (PadsParameters)InstrumentFactory.CreatePresetParameters(padsTrack);
        TrackDefinition? channel = FindChannel(project, padsTrack, busIndex);
        if (kit.Buses[busIndex].IsSeparateOutput == isSeparate && (channel is not null) == isSeparate)
        {
            return false;
        }

        kit.Buses[busIndex].IsSeparateOutput = isSeparate;
        padsTrack.InstrumentData = PadsSerializer.Encode(kit);
        if (isSeparate && channel is null)
        {
            int position = project.Tracks.IndexOf(padsTrack) + 1 + Enumerable.Range(0, busIndex).Count(bus => FindChannel(project, padsTrack, bus) is not null);
            project.Tracks.Insert(Math.Clamp(position, 0, project.Tracks.Count), new TrackDefinition
            {
                Name = channelName,
                InstrumentKind = InstrumentKind.Audio,
                ColorToken = padsTrack.ColorToken,
                AudioInputChannel = -1,
                IsInputMonitoringEnabled = false,
                InstrumentBusSource = InstrumentBusTap.Format(padsTrack.Identifier, busIndex),
                OutputBusIdentifier = padsTrack.OutputBusIdentifier,
            });
        }
        else if (!isSeparate && channel is not null)
        {
            project.Tracks.Remove(channel);
        }

        return true;
    }
}
