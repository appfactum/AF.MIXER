using System.Text.Json.Serialization;

namespace AF.Mixer.Dsp.Instruments.Poly;

/// <summary>Ebenen von AF Poly.</summary>
public enum PolyLayerMode
{
    /// <summary>Nur Ebene A.</summary>
    Off,

    /// <summary>Beide Ebenen auf jeder Taste.</summary>
    Dual,

    /// <summary>Ebene B unterhalb des Trennpunkts, Ebene A ab dem Trennpunkt.</summary>
    Split,
}

/// <summary>Stimmen, Unison, Glide, Panorama und Ebenen von AF Poly.</summary>
public sealed partial class PolyParameters
{
    /// <summary>Höchste Unison-Stimmenzahl je Note.</summary>
    public const int MaximumUnisonVoices = 16;

    /// <summary>Spielweise: polyfon, mono oder legato (gilt für beide Ebenen).</summary>
    public PolyphonicPlayMode PlayMode { get; set; } = PolyphonicPlayMode.Poly;

    /// <summary>Gestapelte Stimmen je Note 1 … 16.</summary>
    public int UnisonVoices { get; set; } = 1;

    /// <summary>Verstimmung der äußeren Unison-Stimmen in Cent 0 … 50.</summary>
    public double UnisonDetuneCents { get; set; } = 12.0;

    /// <summary>Stereobreite des Unison-Stapels 0 … 1.</summary>
    public double UnisonWidth { get; set; } = 0.6;

    /// <summary>Glide-Zeit in ms (0 = aus). Polyfon gleitet jede Stimme von ihrer vorigen Note (Poly-Glide).</summary>
    public double GlideMilliseconds { get; set; }

    /// <summary>Nur gebunden gespielte Noten gleiten.</summary>
    public bool IsGlideLegatoOnly { get; set; }

    /// <summary>Panorama-Streuung der Stimmen 0 … 1: jede Stimme hat ihren festen Platz im Stereobild (wie beim OB-X).</summary>
    public double PanSpread { get; set; }

    /// <summary>Binaural: jede Note spielt zwei Stimmen, ganz links und ganz rechts, jede mit eigener Streuung.</summary>
    public bool IsBinaural { get; set; }

    /// <summary>Ebenen: nur A, beide (Dual) oder getrennt (Split). Gilt nur für Ebene A.</summary>
    public PolyLayerMode LayerMode { get; set; } = PolyLayerMode.Off;

    /// <summary>Klang der Ebene B (null = leer).</summary>
    public PolyParameters? LayerB { get; set; }

    /// <summary>Trennpunkt bei Split (MIDI-Note): darunter spielt Ebene B.</summary>
    public int SplitNote { get; set; } = 60;

    /// <summary>Balance −1 (nur A) … 0 (beide voll) … +1 (nur B).</summary>
    public double LayerBalance { get; set; }

    /// <summary>Stimmen, die eine Note dieses Klangs braucht (Unison, mal zwei bei Binaural).</summary>
    [JsonIgnore]
    public int VoicesPerNote => UnisonVoices * (IsBinaural ? 2 : 1);

    /// <summary>Ebene B ist aktiv (Dual oder Split mit einem Klang).</summary>
    [JsonIgnore]
    public bool HasSecondLayer => LayerMode != PolyLayerMode.Off && LayerB is not null;

    partial void CloneMore(PolyParameters copy)
    {
        copy.LayerB = LayerB?.Clone();
        CloneModulation(copy);
    }

    partial void NormalizeMore()
    {
        if (!Enum.IsDefined(PlayMode))
        {
            PlayMode = PolyphonicPlayMode.Poly;
        }

        NormalizeModulation();
        UnisonVoices = Math.Clamp(UnisonVoices, 1, MaximumUnisonVoices);
        UnisonDetuneCents = PolyOscillatorSettings.Clamp(UnisonDetuneCents, 0.0, 50.0, 12.0);
        UnisonWidth = PolyOscillatorSettings.Clamp(UnisonWidth, 0.0, 1.0, 0.6);
        GlideMilliseconds = PolyOscillatorSettings.Clamp(GlideMilliseconds, 0.0, 5_000.0, 0.0);
        PanSpread = PolyOscillatorSettings.Clamp(PanSpread, 0.0, 1.0, 0.0);
        SplitNote = Math.Clamp(SplitNote, 0, 127);
        LayerBalance = PolyOscillatorSettings.Clamp(LayerBalance, -1.0, 1.0, 0.0);
        if (!Enum.IsDefined(LayerMode))
        {
            LayerMode = PolyLayerMode.Off;
        }

        if (LayerB is { } second)
        {
            // Ebene B hat keine eigene Ebene und keine eigenen Ebenen-Einstellungen.
            second.LayerB = null;
            second.LayerMode = PolyLayerMode.Off;
            second.Normalize();
        }
        else
        {
            LayerMode = PolyLayerMode.Off;
        }
    }
}
