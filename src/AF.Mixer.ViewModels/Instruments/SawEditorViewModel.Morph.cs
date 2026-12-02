using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Instruments.Saw;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Morph-Ecken des Editors: Preset je Ecke, Anteile und „Ecken behalten“ (siehe <see cref="MorphCornerAccess"/>).</summary>
public sealed partial class SawEditorViewModel
{
    private MorphCornerAccess? _morphAccess;

    /// <summary>Zugriff auf die vier Ecken (einmal je Editor).</summary>
    internal MorphCornerAccess MorphAccess => _morphAccess ??= new MorphCornerAccess(InstrumentKind.Supersaw, Presets, Text,
        () => _track.KeepsMorphCorners, value => _track.KeepsMorphCorners = value,
        new MorphCornerAccessors(
            NameOf: index => _sound.MorphCorners[index]?.Name,
            Snapshot: index => _sound.MorphCorners[index]?.Clone(),
            Set: (index, corner, mergeKey) => ChangeWhole(mergeKey, sound => sound.MorphCorners[index] = (SawParameters?)corner),
            FromPreset: (preset, presetName) =>
            {
                SawParameters corner = (SawParameters)preset;
                corner.PadMode = PadMode.Assign;
                corner.MorphCorners = new SawParameters?[4];
                corner.Name = presetName;
                return corner;
            },
            StoreCurrent: index => Corners[index].StoreCommand.Execute(null),
            PadPosition: () => (_sound.PadX, _sound.PadY)));
}
