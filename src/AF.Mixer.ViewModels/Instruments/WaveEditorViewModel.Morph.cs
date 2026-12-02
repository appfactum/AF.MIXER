using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Morph-Ecken des Editors: Preset je Ecke, Anteile und „Ecken behalten“ (siehe <see cref="MorphCornerAccess"/>).</summary>
public sealed partial class WaveEditorViewModel
{
    private MorphCornerAccess? _morphAccess;

    /// <summary>Zugriff auf die vier Ecken (einmal je Editor).</summary>
    internal MorphCornerAccess MorphAccess => _morphAccess ??= new MorphCornerAccess(InstrumentKind.Wavetable, Presets, Text,
        () => _track.KeepsMorphCorners, value => _track.KeepsMorphCorners = value,
        new MorphCornerAccessors(
            NameOf: index => _sound.MorphCorners[index]?.Name,
            Snapshot: index => _sound.MorphCorners[index]?.Clone(),
            Set: (index, corner, mergeKey) => Change(mergeKey, sound => sound.MorphCorners[index] = (WaveParameters?)corner),
            FromPreset: (preset, presetName) =>
            {
                WaveParameters corner = (WaveParameters)preset;
                corner.PadMode = PadMode.Assign;
                corner.MorphCorners = new WaveParameters?[4];
                corner.Name = presetName;
                return corner;
            },
            StoreCurrent: index => Modulation.Corners[index].StoreCommand.Execute(null),
            PadPosition: () => (_sound.PadX, _sound.PadY)));
}
