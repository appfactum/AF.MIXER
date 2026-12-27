using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>Bild der Effektkarte: was die Einstellungen bewirken und beim Abspielen, was gerade passiert.</summary>
public sealed partial class EffectViewModel
{
    private readonly EffectLiveState _liveState = new();
    private EffectDisplay? _display;
    private bool _isDisplayResolved;
    private bool _isDisplayDirty = true;
    private DisplayScene _displayScene = DisplayScene.Empty;
    private Dictionary<string, double>? _dragStart;
    private double _lastTempo = double.NaN;

    /// <summary>True, wenn der Effekt ein Bild hat (eingebaut, nicht der EQ mit seiner eigenen Kurve).</summary>
    public bool HasDisplay => Display is not null;

    /// <summary>Das Bild (wird nach Änderungen beim nächsten Lesen neu gezeichnet).</summary>
    public DisplayScene DisplayScene
    {
        get
        {
            if (_isDisplayDirty)
            {
                _isDisplayDirty = false;
                _displayScene = Display?.Build(DisplayContext()) ?? DisplayScene.Empty;
            }

            return _displayScene;
        }
    }

    /// <summary>Schlüssel des Super-Tipps zum Bild („Help_EffectDisplay_compressor“).</summary>
    public string DisplayHelpKey => "Help_EffectDisplay_" + KindInfo.Identifier;

    /// <summary>Messwerte, aus denen das Bild beim Abspielen zeichnet.</summary>
    public EffectLiveState LiveState => _liveState;

    private EffectDisplay? Display
    {
        get
        {
            if (!_isDisplayResolved)
            {
                _isDisplayResolved = true;
                _display = IsPlugin || IsEqualizer ? null : EffectDisplays.For(KindInfo.Identifier);
            }

            return _display;
        }
    }

    /// <summary>Zeichnet das Bild beim nächsten Lesen neu (nach Reglern, Rückgängig, Sprache).</summary>
    public void InvalidateDisplay()
    {
        if (Display is null)
        {
            return;
        }

        _isDisplayDirty = true;
        OnPropertyChanged(nameof(DisplayScene));
    }

    /// <summary>Beginnt einen Zug an einem Griff: Achsen bleiben bis zum Ende so, wie sie jetzt sind.</summary>
    public void BeginDisplayDrag() => _dragStart = Parameters.ToDictionary(parameter => parameter.Info.Identifier, parameter => parameter.Value, StringComparer.Ordinal);

    /// <summary>Zieht einen Griff an eine Stelle (normiert 0…1); ändert die Werte als ein Rückgängig-Schritt je Zug.</summary>
    public void DragDisplayHandle(string handle, double x, double y)
    {
        ArgumentNullException.ThrowIfNull(handle);
        if (Display is not { } display)
        {
            return;
        }

        IReadOnlyDictionary<string, double> changes = display.Drag(handle, x * DisplaySceneBuilder.Width, y * DisplaySceneBuilder.Height, DisplayContext());
        Dictionary<string, double> changed = changes.Where(change => Math.Abs(change.Value - CurrentValue(change.Key)) > 1e-9).ToDictionary(change => change.Key, change => change.Value, StringComparer.Ordinal);
        if (changed.Count == 0)
        {
            return;
        }

        Owner.ChangeParameters(Definition, changed);
        InvalidateDisplay();
    }

    /// <summary>Beendet einen Zug.</summary>
    public void EndDisplayDrag()
    {
        _dragStart = null;
        InvalidateDisplay();
    }

    /// <summary>Setzt die Werte eines Griffs auf den Standard (Doppelklick).</summary>
    public void ResetDisplayHandle(string handle)
    {
        ArgumentNullException.ThrowIfNull(handle);
        if (Display is not { } display)
        {
            return;
        }

        Dictionary<string, double> defaults = [];
        foreach (string identifier in display.ParametersOf(handle))
        {
            if (FindInfo(identifier) is { } info && Math.Abs(info.DefaultValue - CurrentValue(identifier)) > 1e-9)
            {
                defaults[identifier] = info.DefaultValue;
            }
        }

        if (defaults.Count > 0)
        {
            Owner.ChangeParameters(Definition, defaults);
            InvalidateDisplay();
        }
    }

    /// <summary>
    /// Übernimmt die Messwerte des Effekts (UI-Thread, pro Bild) und zeichnet das Bild neu, wenn es zeigt, was gerade
    /// passiert. Ohne Analysator bleibt das Spektrum vom letzten Bild. Umgangen: Live-Werte ruhen.
    /// </summary>
    public void RefreshDisplay(SpectrumAnalyzer? analyzer, double sampleRate, double tempo, bool isPlaying)
    {
        if (Display is not { } display)
        {
            return;
        }

        _liveState.IsPlaying = isPlaying;
        if (Math.Abs(tempo - _lastTempo) > 0.01)
        {
            _lastTempo = tempo;
            _liveState.Tempo = tempo;
            InvalidateDisplay();
        }

        if (!display.IsLive || Definition.IsBypassed || Instance is not { } instance)
        {
            return;
        }

        EffectMeter meter = instance.Meter;
        double input = meter.ReadInputPeakDecibels();
        double output = meter.ReadOutputPeakDecibels();
        double reduction = meter.ReadReductionDecibels();
        _liveState.Push(input, output, reduction, instance is not GateEffect gate || gate.IsOpen);
        switch (instance)
        {
            case MultibandCompressorEffect multiband:
                for (int band = 0; band < 3; band++)
                {
                    _liveState.BandLevels[band] = multiband.BandLevelDecibels(band);
                    _liveState.BandReductions[band] = multiband.BandGainReductionDecibels(band);
                }

                break;
            case FilterEffect filter:
                _liveState.CurrentCutoffHertz = filter.CurrentCutoffHertz;
                break;
            case WahEffect wah:
                _liveState.CurrentCutoffHertz = wah.CurrentFrequencyHertz;
                break;
            case VocoderEffect { VoiceMeter: { } voice }:
                double[] bands = new double[voice.BandCount];
                for (int band = 0; band < bands.Length; band++)
                {
                    bands[band] = voice.Band(band);
                }

                _liveState.VoiceBands = bands;
                _liveState.IsVoiceUnvoiced = voice.Unvoiced > 0.5f;
                VoiceSource?.RefreshLive();
                break;
            case ChorusEffect chorus:
                _liveState.LfoPhase = chorus.LfoPhase;
                break;
            case PhaserEffect phaser:
                _liveState.LfoPhase = phaser.LfoPhase;
                break;
            case TremoloEffect tremolo:
                _liveState.LfoPhase = tremolo.LfoPhase;
                break;
            case PumpEffect pump:
                _liveState.BeatPosition = pump.BeatPosition;
                break;
            case BuildUpEffect buildUp:
                _liveState.CurrentAmount = buildUp.CurrentAmount;
                break;
        }

        if (display.UsesSpectrum && analyzer is not null)
        {
            SampleTap tap = meter.EnsureInputTap();
            double[] frequencies = [.. CurveFrequencies];
            double[] levels = new double[frequencies.Length];
            analyzer.Analyze(tap, sampleRate, frequencies, levels);
            _liveState.Spectrum = levels;
        }

        InvalidateDisplay();
    }

    private EffectDisplayContext DisplayContext() => new(CurrentValue, FindInfo, Culture, _liveState) { DragStart = _dragStart };

    private double CurrentValue(string identifier) => Parameters.FirstOrDefault(parameter => parameter.Info.Identifier == identifier)?.Value ?? FindInfo(identifier)?.DefaultValue ?? 0.0;
}
