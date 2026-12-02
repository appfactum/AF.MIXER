using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Pads;

namespace AF.Mixer.Dsp.Instruments.Sampler;

/// <summary>Art des Filters auf der Seite Klang (nach dem Filter je Zone bzw. Chop).</summary>
public enum SamplerFilterMode
{
    /// <summary>Kein Filter.</summary>
    Off,

    /// <summary>Tiefpass (12 dB/Oktave).</summary>
    LowPass,

    /// <summary>Hochpass.</summary>
    HighPass,

    /// <summary>Bandpass.</summary>
    BandPass,
}

/// <summary>Form des LFO.</summary>
public enum SamplerLfoShape
{
    /// <summary>Sinus.</summary>
    Sine,

    /// <summary>Dreieck.</summary>
    Triangle,

    /// <summary>Sägezahn steigend.</summary>
    SawUp,

    /// <summary>Sägezahn fallend.</summary>
    SawDown,

    /// <summary>Rechteck.</summary>
    Square,

    /// <summary>Zufallsstufen (ein neuer Wert je Durchlauf).</summary>
    SampleAndHold,
}

/// <summary>Quelle einer Modulation.</summary>
public enum SamplerModSource
{
    /// <summary>Leer.</summary>
    None,

    /// <summary>Anschlag 0 … 1 (je Note fest).</summary>
    Velocity,

    /// <summary>Zufall −1 … +1 (je Note neu).</summary>
    Random,

    /// <summary>Mod-Hüllkurve 0 … 1 (Anstieg, Abklingen; je Note).</summary>
    Envelope,

    /// <summary>LFO −1 … +1.</summary>
    Lfo,

    /// <summary>Modulationsrad 0 … 1.</summary>
    ModWheel,
}

/// <summary>Ziel einer Modulation.</summary>
public enum SamplerModTarget
{
    /// <summary>Tonhöhe (±24 Halbtöne bei voller Stärke; nicht bei gleicher Länge).</summary>
    Pitch,

    /// <summary>Filterfrequenz (±6 Oktaven).</summary>
    Cutoff,

    /// <summary>Resonanz (±100 %).</summary>
    Resonance,

    /// <summary>Pegel (±24 dB).</summary>
    Level,

    /// <summary>Panorama (±100 %).</summary>
    Pan,

    /// <summary>Drive (±100 %).</summary>
    Drive,
}

/// <summary>Ein Platz der Modulation: Quelle → Ziel mit Stärke −1 … +1.</summary>
public sealed class SamplerModSlot
{
    /// <summary>Quelle (None = leer).</summary>
    public SamplerModSource Source { get; set; }

    /// <summary>Ziel.</summary>
    public SamplerModTarget Target { get; set; }

    /// <summary>Stärke −1 … +1.</summary>
    public double Amount { get; set; }

    /// <summary>Wirkt (Quelle gesetzt, Stärke nicht 0).</summary>
    [JsonIgnore]
    public bool IsActive => Source != SamplerModSource.None && Math.Abs(Amount) > 1e-6;

    /// <summary>Kopie.</summary>
    public SamplerModSlot Clone() => (SamplerModSlot)MemberwiseClone();
}

/// <summary>
/// Seite Klang des AF Sampler: Tonhöhe, Filter mit eigener Hüllkurve, Drive, Verstärker, LFO, Mod-Hüllkurve, Modulation,
/// Effekte und das X/Y-Pad mit Morph-Ecken. Gilt für alle Zonen und Chops nach ihren eigenen Werten.
/// </summary>
public sealed class SamplerToneSettings
{
    /// <summary>Plätze der Modulation.</summary>
    public const int MaximumSlots = 8;

    /// <summary>Effektplätze.</summary>
    public const int MaximumEffects = 3;

    /// <summary>Erlaubte Effekte (wie auf den Bussen von AF Pads).</summary>
    public static IReadOnlyList<string> EffectKinds => PadsMixing.BusEffectKinds;

    /// <summary>Transponieren in Halbtönen.</summary>
    public double TransposeSemitones { get; set; }

    /// <summary>Feinstimmung in Cent.</summary>
    public double FineCents { get; set; }

    /// <summary>Bereich des Tonhöhenrads in Halbtönen.</summary>
    public double PitchBendSemitones { get; set; } = 2.0;

    /// <summary>Filterart.</summary>
    public SamplerFilterMode FilterMode { get; set; }

    /// <summary>Filterfrequenz in Hz.</summary>
    public double CutoffHz { get; set; } = 8_000.0;

    /// <summary>Resonanz 0 … 1.</summary>
    public double Resonance { get; set; }

    /// <summary>Drive 0 … 1 (weiche Sättigung vor dem Verstärker).</summary>
    public double Drive { get; set; }

    /// <summary>Stärke der Filter-Hüllkurve in Oktaven (−6 … +6).</summary>
    public double FilterEnvelopeOctaves { get; set; }

    /// <summary>Tastaturverfolgung des Filters 0 … 1 (1 = folgt der Note ganz).</summary>
    public double FilterKeyTracking { get; set; }

    /// <summary>Anstieg der Filter-Hüllkurve in ms.</summary>
    public double FilterAttackMilliseconds { get; set; } = 1.0;

    /// <summary>Abfall der Filter-Hüllkurve in ms.</summary>
    public double FilterDecayMilliseconds { get; set; } = 400.0;

    /// <summary>Haltepegel der Filter-Hüllkurve 0 … 1.</summary>
    public double FilterSustain { get; set; }

    /// <summary>Ausklang der Filter-Hüllkurve in ms.</summary>
    public double FilterReleaseMilliseconds { get; set; } = 300.0;

    /// <summary>Pegel in dB.</summary>
    public double LevelDecibels { get; set; }

    /// <summary>Panorama −1 … +1.</summary>
    public double Pan { get; set; }

    /// <summary>Form des LFO.</summary>
    public SamplerLfoShape LfoShape { get; set; }

    /// <summary>Geschwindigkeit des LFO in Hz (ohne Sync).</summary>
    public double LfoRateHertz { get; set; } = 4.0;

    /// <summary>LFO im Projekttempo.</summary>
    public bool LfoSync { get; set; }

    /// <summary>Länge eines LFO-Durchlaufs in Schlägen (mit Sync).</summary>
    public double LfoSyncBeats { get; set; } = 1.0;

    /// <summary>LFO startet je Note neu (sonst läuft er frei für alle Noten).</summary>
    public bool LfoRetrigger { get; set; } = true;

    /// <summary>Anstieg der Mod-Hüllkurve in ms.</summary>
    public double ModAttackMilliseconds { get; set; } = 5.0;

    /// <summary>Abklingen der Mod-Hüllkurve in ms.</summary>
    public double ModDecayMilliseconds { get; set; } = 400.0;

    /// <summary>Modulation (höchstens <see cref="MaximumSlots"/>).</summary>
    public List<SamplerModSlot> Slots { get; set; } = [];

    /// <summary>Effekte in der Reihenfolge des Signals (höchstens <see cref="MaximumEffects"/>).</summary>
    public List<PadEffectSettings> Effects { get; set; } = [];

    /// <summary>Lage des X/Y-Pads (0 … 1).</summary>
    public double PadX { get; set; } = 0.5;

    /// <summary>Lage des X/Y-Pads (0 … 1).</summary>
    public double PadY { get; set; } = 0.5;

    /// <summary>Morph: das Pad überblendet die Klänge der vier Ecken.</summary>
    public bool IsMorphing { get; set; }

    /// <summary>Ecken links unten, rechts unten, links oben, rechts oben (null = leer).</summary>
    public SamplerToneSettings?[] MorphCorners { get; set; } = new SamplerToneSettings?[4];

    /// <summary>Name einer Ecke (aus dem Klang, der sie gefüllt hat).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Wirkt hörbar nichts (Filter aus, kein Drive, keine Modulation, kein Effekt, 0 dB, Mitte).</summary>
    [JsonIgnore]
    public bool IsNeutral => FilterMode == SamplerFilterMode.Off && Drive <= 0.0 && Math.Abs(LevelDecibels) < 1e-6 && Math.Abs(Pan) < 1e-6
        && Math.Abs(TransposeSemitones) < 1e-6 && Math.Abs(FineCents) < 1e-6 && !Slots.Any(slot => slot.IsActive);

    /// <summary>Tiefe Kopie.</summary>
    public SamplerToneSettings Clone()
    {
        SamplerToneSettings copy = (SamplerToneSettings)MemberwiseClone();
        copy.Slots = [.. Slots.Select(slot => slot.Clone())];
        copy.Effects = [.. Effects.Select(effect => effect.Clone())];
        copy.MorphCorners = [.. MorphCorners.Select(corner => corner?.Clone())];
        return copy;
    }

    /// <summary>Kopie ohne Morph-Ecken (für eine Ecke).</summary>
    public SamplerToneSettings CloneWithoutCorners()
    {
        SamplerToneSettings copy = Clone();
        copy.MorphCorners = new SamplerToneSettings?[4];
        copy.IsMorphing = false;
        return copy;
    }

    /// <summary>Freier Platz der Modulation; −1, wenn alle belegt sind.</summary>
    public int FreeSlot()
    {
        int index = Slots.FindIndex(slot => slot.Source == SamplerModSource.None);
        return index >= 0 ? index : Slots.Count < MaximumSlots ? Slots.Count : -1;
    }

    /// <summary>Platz einer Modulation (legt ihn bei Bedarf an).</summary>
    public SamplerModSlot EnsureSlot(int index)
    {
        while (Slots.Count <= index && Slots.Count < MaximumSlots)
        {
            Slots.Add(new SamplerModSlot());
        }

        return Slots[Math.Min(index, Slots.Count - 1)];
    }

    /// <summary>Begrenzt alle Werte; liefert sich selbst.</summary>
    public SamplerToneSettings Normalize()
    {
        Name ??= string.Empty;
        TransposeSemitones = Math.Clamp(Finite(TransposeSemitones, 0.0), -24.0, 24.0);
        FineCents = Math.Clamp(Finite(FineCents, 0.0), -100.0, 100.0);
        PitchBendSemitones = Math.Clamp(Finite(PitchBendSemitones, 2.0), 0.0, 24.0);
        FilterMode = Enum.IsDefined(FilterMode) ? FilterMode : SamplerFilterMode.Off;
        CutoffHz = Math.Clamp(Finite(CutoffHz, 8_000.0), 20.0, 20_000.0);
        Resonance = Math.Clamp(Finite(Resonance, 0.0), 0.0, 1.0);
        Drive = Math.Clamp(Finite(Drive, 0.0), 0.0, 1.0);
        FilterEnvelopeOctaves = Math.Clamp(Finite(FilterEnvelopeOctaves, 0.0), -6.0, 6.0);
        FilterKeyTracking = Math.Clamp(Finite(FilterKeyTracking, 0.0), 0.0, 1.0);
        FilterAttackMilliseconds = Math.Clamp(Finite(FilterAttackMilliseconds, 1.0), 0.0, 10_000.0);
        FilterDecayMilliseconds = Math.Clamp(Finite(FilterDecayMilliseconds, 400.0), 1.0, 20_000.0);
        FilterSustain = Math.Clamp(Finite(FilterSustain, 0.0), 0.0, 1.0);
        FilterReleaseMilliseconds = Math.Clamp(Finite(FilterReleaseMilliseconds, 300.0), 1.0, 20_000.0);
        LevelDecibels = Math.Clamp(Finite(LevelDecibels, 0.0), -60.0, 12.0);
        Pan = Math.Clamp(Finite(Pan, 0.0), -1.0, 1.0);
        LfoShape = Enum.IsDefined(LfoShape) ? LfoShape : SamplerLfoShape.Sine;
        LfoRateHertz = Math.Clamp(Finite(LfoRateHertz, 4.0), 0.02, 40.0);
        LfoSyncBeats = Math.Clamp(Finite(LfoSyncBeats, 1.0), 1.0 / 16.0, 32.0);
        ModAttackMilliseconds = Math.Clamp(Finite(ModAttackMilliseconds, 5.0), 0.0, 10_000.0);
        ModDecayMilliseconds = Math.Clamp(Finite(ModDecayMilliseconds, 400.0), 1.0, 20_000.0);
        PadX = Math.Clamp(Finite(PadX, 0.5), 0.0, 1.0);
        PadY = Math.Clamp(Finite(PadY, 0.5), 0.0, 1.0);
        Slots ??= [];
        if (Slots.Count > MaximumSlots)
        {
            Slots.RemoveRange(MaximumSlots, Slots.Count - MaximumSlots);
        }

        foreach (SamplerModSlot slot in Slots)
        {
            slot.Source = Enum.IsDefined(slot.Source) ? slot.Source : SamplerModSource.None;
            slot.Target = Enum.IsDefined(slot.Target) ? slot.Target : SamplerModTarget.Cutoff;
            slot.Amount = Math.Clamp(Finite(slot.Amount, 0.0), -1.0, 1.0);
        }

        Effects = PadsMixing.NormalizeEffects(Effects ?? [], MaximumEffects, EffectKinds);
        MorphCorners = MorphCorners is { Length: 4 } corners ? corners : new SamplerToneSettings?[4];
        for (int index = 0; index < 4; index++)
        {
            if (MorphCorners[index] is { } corner)
            {
                corner.MorphCorners = new SamplerToneSettings?[4];
                corner.IsMorphing = false;
                corner.Normalize();
            }
        }

        IsMorphing &= MorphCorners.All(corner => corner is not null);
        return this;
    }

    private static double Finite(double value, double fallback) => double.IsFinite(value) ? value : fallback;
}

/// <summary>
/// Morph des X/Y-Pads: überblendet die vier Ecken nach der Lage (bilinear). Zahlen werden gemischt (Frequenzen und
/// Zeiten logarithmisch), Arten, Schalter, Modulation und Effekte kommen aus der nächstgelegenen Ecke. Außerhalb des
/// Echtzeit-Threads.
/// </summary>
public static class SamplerToneMorph
{
    private static readonly HashSet<string> s_nearestOnly = ["Slots", "Effects", "MorphCorners", "Name"];

    /// <summary>Im Morph der überblendete Klang (ohne Ecken), sonst die Einstellungen selbst.</summary>
    public static SamplerToneSettings Resolve(SamplerToneSettings tone)
    {
        ArgumentNullException.ThrowIfNull(tone);
        if (!tone.IsMorphing || tone.MorphCorners is not { Length: 4 } corners || corners.Any(corner => corner is null))
        {
            return tone;
        }

        double[] weights = JsonMorph.CornerWeights(tone.PadX, tone.PadY);
        int nearest = Array.IndexOf(weights, weights.Max());
        JsonNode?[] nodes = [.. corners.Select(corner => JsonSerializer.SerializeToNode(corner!, SamplerJsonContext.Default.SamplerToneSettings))];
        JsonNode? blended = JsonMorph.Blend(nodes, weights, nearest, typeof(SamplerToneSettings), string.Empty, SamplerJsonContext.Default.Options, s_nearestOnly);
        SamplerToneSettings result = blended?.Deserialize(SamplerJsonContext.Default.SamplerToneSettings) ?? corners[nearest]!.Clone();
        result.PadX = tone.PadX;
        result.PadY = tone.PadY;
        result.IsMorphing = false;
        result.MorphCorners = new SamplerToneSettings?[4];
        return result.Normalize();
    }
}

/// <summary>
/// Effekte des AF Sampler (bis zu drei hintereinander): außerhalb des Echtzeit-Threads angelegt und vorbereitet, im
/// Audio-Thread übernommen; gleiche Arten behalten ihren Zustand (Hallfahnen), nur die Werte ändern sich.
/// </summary>
internal sealed class SamplerEffectChain
{
    private static double s_sampleRate = 48_000.0;
    private static int s_blockSize = 1_024;

    /// <summary>Die vorbereiteten Effekte je Platz.</summary>
    public AudioEffect?[] Effects { get; } = new AudioEffect?[SamplerToneSettings.MaximumEffects];

    /// <summary>Abtastrate, für die vorbereitet wurde.</summary>
    public double SampleRate { get; private set; }

    /// <summary>Blockgröße, für die vorbereitet wurde.</summary>
    public int BlockSize { get; private set; }

    /// <summary>Merkt sich das Format des zuletzt vorbereiteten Samplers.</summary>
    public static void RememberFormat(double sampleRate, int blockSize)
    {
        Volatile.Write(ref s_sampleRate, sampleRate);
        Volatile.Write(ref s_blockSize, Math.Max(blockSize, 64));
    }

    /// <summary>Legt die Effekte an (außerhalb des Echtzeit-Threads).</summary>
    public static SamplerEffectChain Create(IReadOnlyList<PadEffectSettings> effects)
    {
        SamplerEffectChain chain = new() { SampleRate = Volatile.Read(ref s_sampleRate), BlockSize = Volatile.Read(ref s_blockSize) };
        for (int slot = 0; slot < Math.Min(effects.Count, SamplerToneSettings.MaximumEffects); slot++)
        {
            if (EffectCatalog.Find(effects[slot].Kind)?.Create() is { } effect)
            {
                effect.Prepare(chain.SampleRate, chain.BlockSize);
                PadsEffectSet.Apply(effect, effects[slot]);
                chain.Effects[slot] = effect;
            }
        }

        return chain;
    }
}
