using System.Text.Json.Serialization;
using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>Quelle einer Modulation je Pad.</summary>
public enum PadModulationSource
{
    /// <summary>Kein (leerer Platz).</summary>
    None,

    /// <summary>Anschlagsstärke 0 … 1, je Schlag fest.</summary>
    Velocity,

    /// <summary>Zufall −1 … +1, je Schlag neu.</summary>
    Random,

    /// <summary>Mod-Hüllkurve 0 … 1 (Anstieg, Abklingen), läuft je Stimme.</summary>
    Envelope,

    /// <summary>LFO −1 … +1, je Schlag neu gestartet oder frei laufend.</summary>
    Lfo,
}

/// <summary>Ziel einer Modulation je Pad.</summary>
public enum PadModulationTarget
{
    /// <summary>Tonhöhe (±24 Halbtöne bei voller Stärke).</summary>
    Pitch,

    /// <summary>Start im Ausschnitt (bis zum ganzen Ausschnitt; nur beim Anschlag).</summary>
    Start,

    /// <summary>Länge (Faktor 1 + Stärke für die Hüllkurvenzeiten; nur beim Anschlag).</summary>
    Length,

    /// <summary>Filterfrequenz (±6 Oktaven).</summary>
    Cutoff,

    /// <summary>Resonanz (±100 %).</summary>
    Resonance,

    /// <summary>Drive (±100 %).</summary>
    Drive,

    /// <summary>Pegel (±24 dB).</summary>
    Level,

    /// <summary>Panorama (±100 %).</summary>
    Pan,
}

/// <summary>Form des LFO eines Pads.</summary>
public enum PadLfoShape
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

/// <summary>Ein Platz der Modulation eines Pads: Quelle → Ziel mit Stärke.</summary>
public sealed class PadModulationSlot
{
    /// <summary>Quelle (None = leer).</summary>
    public PadModulationSource Source { get; set; }

    /// <summary>Ziel.</summary>
    public PadModulationTarget Target { get; set; }

    /// <summary>Stärke −1 … +1 (Anteil des Bereichs des Ziels).</summary>
    public double Amount { get; set; }

    /// <summary>Der Platz wirkt.</summary>
    [JsonIgnore]
    public bool IsActive => Source != PadModulationSource.None && Math.Abs(Amount) > 1e-6;

    /// <summary>Belegt (Quelle gesetzt oder schon eine Stärke vorbereitet, etwa nach „+ Modulation“).</summary>
    [JsonIgnore]
    public bool IsUsed => Source != PadModulationSource.None || Math.Abs(Amount) > 1e-6;

    /// <summary>Kopie.</summary>
    public PadModulationSlot Clone() => (PadModulationSlot)MemberwiseClone();
}

/// <summary>
/// Modulation eines Pads (neu mit der kompakten Oberfläche): Anschlag, Zufall, Mod-Hüllkurve und LFO auf bis zu acht
/// Plätzen. Anschlag und Zufall gelten je Schlag; Hüllkurve und LFO bewegen Tonhöhe, Filter, Drive, Pegel und Panorama
/// laufend (Start und Länge lesen sie beim Anschlag). Die festen Regler „Anschlag → Pegel/Filter“ bleiben daneben.
/// </summary>
public sealed class PadModulationSettings
{
    /// <summary>Plätze je Pad.</summary>
    public const int SlotCount = 8;

    /// <summary>Halbtöne bei voller Stärke auf die Tonhöhe.</summary>
    public const double PitchRange = 24.0;

    /// <summary>Oktaven bei voller Stärke auf die Filterfrequenz.</summary>
    public const double CutoffRange = 6.0;

    /// <summary>dB bei voller Stärke auf den Pegel.</summary>
    public const double LevelRange = 24.0;

    /// <summary>Plätze (0 … 8; leere Plätze haben die Quelle None).</summary>
    public List<PadModulationSlot> Slots { get; set; } = [];

    /// <summary>Anstieg der Mod-Hüllkurve in ms (0 … 2000).</summary>
    public double EnvelopeAttackMilliseconds { get; set; }

    /// <summary>Abklingen der Mod-Hüllkurve in ms (5 … 5000).</summary>
    public double EnvelopeDecayMilliseconds { get; set; } = 150.0;

    /// <summary>Krümmung des Abklingens 0 (gerade) … 1 (schnell, dann lang).</summary>
    public double EnvelopeCurve { get; set; } = 0.6;

    /// <summary>Form des LFO.</summary>
    public PadLfoShape LfoShape { get; set; } = PadLfoShape.Triangle;

    /// <summary>Tempo des LFO in Hz (0,05 … 40) ohne Sync.</summary>
    public double LfoRateHertz { get; set; } = 4.0;

    /// <summary>Der LFO läuft im Takt des Projekts.</summary>
    public bool LfoIsSynced { get; set; } = true;

    /// <summary>Dauer eines Durchlaufs in Schlägen bei Sync (Notenwert, siehe <see cref="NoteDivisions"/>).</summary>
    public double LfoDivisionBeats { get; set; } = 0.5;

    /// <summary>Der LFO beginnt bei jedem Schlag neu (sonst läuft er frei durch).</summary>
    public bool LfoRetrigger { get; set; } = true;

    /// <summary>Startphase 0 … 1.</summary>
    public double LfoPhase { get; set; }

    /// <summary>Einblenden des LFO nach dem Schlag in ms (0 … 2000).</summary>
    public double LfoDelayMilliseconds { get; set; }

    /// <summary>Wenigstens ein Platz wirkt.</summary>
    [JsonIgnore]
    public bool HasActiveSlots
    {
        get
        {
            foreach (PadModulationSlot slot in Slots)
            {
                if (slot.IsActive)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Ein wirksamer Platz nutzt diese Quelle.</summary>
    public bool Uses(PadModulationSource source)
    {
        foreach (PadModulationSlot slot in Slots)
        {
            if (slot.IsActive && slot.Source == source)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Tempo des LFO in Hz (bei Sync aus dem Projekttempo).</summary>
    public double LfoRate(double beatsPerMinute)
        => LfoIsSynced ? beatsPerMinute / 60.0 / Math.Max(1.0 / 32.0, LfoDivisionBeats) : LfoRateHertz;

    /// <summary>Platz an einer Stelle (leer, wenn es ihn noch nicht gibt).</summary>
    public PadModulationSlot SlotAt(int index) => index >= 0 && index < Slots.Count ? Slots[index] : new PadModulationSlot();

    /// <summary>Platz zum Ändern (legt leere Plätze bis zur Stelle an).</summary>
    public PadModulationSlot EnsureSlot(int index)
    {
        int clamped = Math.Clamp(index, 0, SlotCount - 1);
        while (Slots.Count <= clamped)
        {
            Slots.Add(new PadModulationSlot());
        }

        return Slots[clamped];
    }

    /// <summary>Erster freier Platz (−1, wenn alle belegt sind).</summary>
    public int FirstFreeSlot()
    {
        for (int index = 0; index < SlotCount; index++)
        {
            if (!SlotAt(index).IsUsed)
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>Kopie.</summary>
    public PadModulationSettings Clone()
    {
        PadModulationSettings copy = (PadModulationSettings)MemberwiseClone();
        copy.Slots = [.. Slots.Select(slot => slot.Clone())];
        return copy;
    }

    /// <summary>Begrenzt die Werte; unbelegte Plätze am Ende fallen weg.</summary>
    public void Normalize()
    {
        Slots = [.. (Slots ?? []).Where(slot => slot is not null).Take(SlotCount)];
        foreach (PadModulationSlot slot in Slots)
        {
            slot.Source = Enum.IsDefined(slot.Source) ? slot.Source : PadModulationSource.None;
            slot.Target = Enum.IsDefined(slot.Target) ? slot.Target : PadModulationTarget.Pitch;
            slot.Amount = PadsParameters.Clamp(slot.Amount, -1.0, 1.0, 0.0);
        }

        while (Slots.Count > 0 && !Slots[^1].IsUsed)
        {
            Slots.RemoveAt(Slots.Count - 1);
        }

        EnvelopeAttackMilliseconds = PadsParameters.Clamp(EnvelopeAttackMilliseconds, 0.0, 2_000.0, 0.0);
        EnvelopeDecayMilliseconds = PadsParameters.Clamp(EnvelopeDecayMilliseconds, 5.0, 5_000.0, 150.0);
        EnvelopeCurve = PadsParameters.Clamp(EnvelopeCurve, 0.0, 1.0, 0.6);
        LfoShape = Enum.IsDefined(LfoShape) ? LfoShape : PadLfoShape.Triangle;
        LfoRateHertz = PadsParameters.Clamp(LfoRateHertz, 0.05, 40.0, 4.0);
        LfoDivisionBeats = NoteDivisions.BeatsAt(NoteDivisions.IndexOf(double.IsFinite(LfoDivisionBeats) ? LfoDivisionBeats : 0.5));
        LfoPhase = PadsParameters.Clamp(LfoPhase, 0.0, 1.0, 0.0);
        LfoDelayMilliseconds = PadsParameters.Clamp(LfoDelayMilliseconds, 0.0, 2_000.0, 0.0);
    }
}

/// <summary>Modulation eines Pads (null = keine; so bleiben Kits ohne Modulation so knapp wie bisher).</summary>
public sealed partial class PadSettings
{
    /// <summary>Modulation des Pads (null = keine).</summary>
    public PadModulationSettings? Modulation { get; set; }

    /// <summary>Die Modulation zum Ändern (legt sie an).</summary>
    public PadModulationSettings EnsureModulation() => Modulation ??= new PadModulationSettings();

    partial void CloneModulation(PadSettings copy) => copy.Modulation = Modulation?.Clone();

    partial void NormalizeModulation() => Modulation?.Normalize();
}
