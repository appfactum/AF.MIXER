using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Macht aus dem Muster eines zerlegten Loops einen Clip für den Drum-Editor.</summary>
public static class PadsPatternClip
{
    /// <summary>
    /// Clip, der den Loop im Original nachspielt: eine Note je Stück auf dem Pad des Stücks, Länge des Loops auf
    /// ganze Schläge gerundet. Der Clip beginnt bei <paramref name="startBeat"/>.
    /// </summary>
    public static MidiClipDefinition Create(PadsSliceResult result, string name, double startBeat = 0.0)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new MidiClipDefinition
        {
            Name = name,
            StartBeat = Math.Max(0.0, startBeat),
            LengthBeats = Math.Max(1.0, Math.Round(result.LengthBeats)),
            Notes = [.. result.Pattern.Select(note => new NoteDefinition
            {
                StartBeat = note.StartBeat,
                LengthBeats = Math.Max(1.0 / 64.0, note.LengthBeats),
                NoteNumber = note.NoteNumber,
                Velocity = Math.Clamp(note.Velocity, 0.0, 1.0),
            })],
        };
    }
}
