using AF.Mixer.Dsp.Effects;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>Sidechain eines Kompressors.</summary>
public sealed partial class EffectViewModel
{
    /// <summary>True für den Kompressor (Sidechain-Einstellungen sichtbar).</summary>
    public bool HasSidechain => KindInfo.Identifier == CompressorEffect.Kind;

    /// <summary>True für den Vocoder (Auswahl der Stimme sichtbar).</summary>
    public bool HasVoiceSource => KindInfo.Identifier == VocoderEffect.Kind;

    /// <summary>Auswahl der Stimme; null bei anderen Effekten.</summary>
    public Voices.VoiceSourceViewModel? VoiceSource
        => HasVoiceSource ? field ??= Owner.VoiceSourceFactory?.Invoke(this) : null;

    /// <summary>Quelle als Text („Kick“ oder „Aus“).</summary>
    public string SidechainSourceText => Owner.SidechainSourceName(Definition.SidechainSourceIdentifier);

    /// <summary>True, wenn eine andere Spur die Pegelreduktion steuert.</summary>
    public bool IsSidechainActive => Definition.SidechainSourceIdentifier != Guid.Empty;

    /// <summary>Auswahl der Quelle.</summary>
    public IReadOnlyList<MenuEntryViewModel> SidechainSourceMenu
    {
        get
        {
            List<MenuEntryViewModel> entries =
            [
                MenuEntryViewModel.Item(Owner.Text("Sidechain_None"), new RelayCommand(() => Owner.SetSidechainSource(Definition, Guid.Empty)), !IsSidechainActive),
            ];
            Guid ownTrackIdentifier = Target.Track?.Runtime.Definition.Identifier ?? Guid.Empty;
            entries.AddRange(Owner.SidechainSources
                .Where(source => source.Definition.Identifier != ownTrackIdentifier)
                .Select(source => MenuEntryViewModel.Item(
                    source.Definition.Name,
                    new RelayCommand(() => Owner.SetSidechainSource(Definition, source.Definition.Identifier)),
                    source.Definition.Identifier == Definition.SidechainSourceIdentifier)));
            return entries;
        }
    }

    /// <summary>Abgriff vor dem Fader.</summary>
    public bool IsSidechainPreFader
    {
        get => Definition.IsSidechainPreFader;
        set => Owner.SetSidechainPreFader(Definition, value);
    }

    /// <summary>Filter als Text.</summary>
    public string SidechainFilterText => Owner.Text("Sidechain_Filter" + Definition.SidechainFilter);

    /// <summary>Auswahl des Filters.</summary>
    public IReadOnlyList<MenuEntryViewModel> SidechainFilterMenu => [.. Enum.GetValues<SidechainFilter>().Select(filter => MenuEntryViewModel.Item(
        Owner.Text("Sidechain_Filter" + filter),
        new RelayCommand(() => Owner.SetSidechainFilter(Definition, filter)),
        filter == Definition.SidechainFilter))];
}
