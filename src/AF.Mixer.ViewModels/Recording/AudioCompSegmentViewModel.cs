using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Recording;

/// <summary>Ein Bereich eines Comps im Inspektor: von – bis (Schläge im Clip) und der Take, der dort spielt.</summary>
public sealed class AudioCompSegmentViewModel : ObservableObject
{
    private readonly AudioClipEditorViewModel _owner;

    /// <summary>Erzeugt den Bereich.</summary>
    public AudioCompSegmentViewModel(AudioClipEditorViewModel owner, double startBeat, double endBeat, int takeIndex, IReadOnlyList<string> takes, ILocalizationService localizationService)
    {
        ArgumentNullException.ThrowIfNull(localizationService);
        _owner = owner;
        StartBeat = startBeat;
        EndBeat = endBeat;
        TakeIndex = takeIndex;
        Takes = takes;
        CultureInfo culture = localizationService.CurrentCulture;
        RangeText = string.Format(culture, localizationService["AudioClip_CompRange"], (startBeat + 1).ToString("0.##", culture), (endBeat + 1).ToString("0.##", culture));
        RemoveCommand = new RelayCommand(() => _owner.RemoveSegment(this), () => StartBeat > 1e-9);
    }

    /// <summary>Beginn im Clip in Schlägen.</summary>
    public double StartBeat { get; }

    /// <summary>Ende im Clip in Schlägen.</summary>
    public double EndBeat { get; }

    /// <summary>Bereich als Text („Schlag 1 – 5,5“).</summary>
    public string RangeText { get; }

    /// <summary>Namen der Takes.</summary>
    public IReadOnlyList<string> Takes { get; }

    /// <summary>Take in diesem Bereich (Auswahl schreibt ins Projekt, rückgängig zu machen).</summary>
    public int TakeIndex
    {
        get;
        set
        {
            if (field != value && value >= 0)
            {
                int previous = field;
                field = value;
                if (previous >= 0 && _owner is not null)
                {
                    _owner.SetSegmentTake(this, value);
                }
            }
        }
    } = -1;

    /// <summary>Grenze vor diesem Bereich entfernen.</summary>
    public IRelayCommand RemoveCommand { get; }
}
