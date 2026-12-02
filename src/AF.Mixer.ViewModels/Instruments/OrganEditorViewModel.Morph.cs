using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Organ;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Morph-Ecken des Editors: Preset je Ecke, Anteile und „Ecken behalten“ (siehe <see cref="MorphCornerAccess"/>).</summary>
public sealed partial class OrganEditorViewModel
{
    private MorphCornerAccess? _morphAccess;

    /// <summary>Zugriff auf die vier Ecken (einmal je Editor).</summary>
    internal MorphCornerAccess MorphAccess => _morphAccess ??= new MorphCornerAccess(InstrumentKind.Organ, Presets, Text,
        () => _track.KeepsMorphCorners, value => _track.KeepsMorphCorners = value,
        new MorphCornerAccessors(
            NameOf: index => _sound.MorphCorners[index]?.Name,
            Snapshot: index => _sound.MorphCorners[index]?.Clone(),
            Set: (index, corner, mergeKey) => Change(mergeKey, sound => sound.MorphCorners[index] = (TonewheelOrganParameters?)corner),
            FromPreset: (preset, presetName) =>
            {
                TonewheelOrganParameters corner = (TonewheelOrganParameters)preset;
                corner.PadX = 0.0;
                corner.PadY = 0.0;
                corner.PadZ = 0.0;
                corner.PadMode = PadMode.Assign;
                corner.MorphCorners = new TonewheelOrganParameters?[4];
                corner.Name = presetName;
                return corner;
            },
            StoreCurrent: index => MorphCorners[index].StoreCommand.Execute(null),
            PadPosition: () => (_sound.PadX, _sound.PadY),
            Describe: index => _sound.MorphCorners[index] is { } corner ? Readout(corner.ActiveUpperDrawbars) : string.Empty));
}
