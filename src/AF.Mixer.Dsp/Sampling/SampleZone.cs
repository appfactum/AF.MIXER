namespace AF.Mixer.Dsp.Sampling;

/// <summary>Audiodaten eines Samples als Gleitkommazahlen −1 bis +1, mono oder stereo.</summary>
/// <param name="Name">Name (z. B. Dateiname oder SF2-Sample-Name).</param>
/// <param name="Samples">Sample-Werte (bei Stereo der linke Kanal); können mit anderen Zonen geteilt werden (SF2: ein großer Speicher).</param>
/// <param name="SampleRate">Abtastrate der Aufnahme.</param>
/// <param name="RightSamples">Rechter Kanal bei Stereo-Samples, sonst null.</param>
/// <param name="RootKeyFromFile">Grundton aus der Datei (WAV „smpl“-Block), falls vorhanden.</param>
/// <param name="LoopFromFile">Schleife aus der Datei (Beginn, Ende exklusiv), falls vorhanden.</param>
public sealed record SampleData(string Name, float[] Samples, int SampleRate, float[]? RightSamples = null, int? RootKeyFromFile = null, (long Start, long End)? LoopFromFile = null);

/// <summary>Schleifenverhalten einer Zone.</summary>
public enum SampleLoopMode
{
    /// <summary>Einmal bis zum Ende abspielen (endet früher beim Loslassen).</summary>
    NoLoop,

    /// <summary>Immer bis zum Ende abspielen, auch nach dem Loslassen (Drums).</summary>
    OneShot,

    /// <summary>Schleife dauerhaft, auch in der Ausklingphase.</summary>
    Continuous,

    /// <summary>Schleife, solange die Taste gehalten wird; danach bis zum Ende.</summary>
    Sustain,
}

/// <summary>Filterart einer Zone.</summary>
public enum SampleFilterType
{
    /// <summary>Tiefpass (12 dB/Oktave).</summary>
    LowPass,

    /// <summary>Hochpass (12 dB/Oktave).</summary>
    HighPass,

    /// <summary>Bandpass.</summary>
    BandPass,
}

/// <summary>Wann eine Zone erklingt.</summary>
public enum SampleTrigger
{
    /// <summary>Beim Anschlag.</summary>
    Attack,

    /// <summary>Beim Loslassen der Taste (z. B. Dämpfergeräusch eines Klaviers).</summary>
    Release,
}

/// <summary>
/// Eine Zone: ein Sample mit Tasten- und Anschlagsbereich, Grundton, Schleife, Hüllkurve und Filter.
/// Gemeinsames Modell für SF2, SFZ und eigene Zonen des AF Sampler.
/// </summary>
public sealed class SampleZone
{
    /// <summary>Audiodaten.</summary>
    public required SampleData Sample { get; init; }

    /// <summary>Erstes abgespieltes Sample.</summary>
    public long StartIndex { get; set; }

    /// <summary>Ende (exklusiv).</summary>
    public long EndIndex { get; set; }

    /// <summary>Schleifenbeginn.</summary>
    public long LoopStartIndex { get; set; }

    /// <summary>Schleifenende (exklusiv).</summary>
    public long LoopEndIndex { get; set; }

    /// <summary>Schleifenverhalten.</summary>
    public SampleLoopMode LoopMode { get; set; } = SampleLoopMode.NoLoop;

    /// <summary>Tiefste Taste.</summary>
    public int LowKey { get; set; }

    /// <summary>Höchste Taste.</summary>
    public int HighKey { get; set; } = 127;

    /// <summary>Kleinste Anschlagstärke (MIDI 0–127).</summary>
    public int LowVelocity { get; set; }

    /// <summary>Größte Anschlagstärke.</summary>
    public int HighVelocity { get; set; } = 127;

    /// <summary>Taste, auf der das Sample unverändert klingt.</summary>
    public double RootKey { get; set; } = 60;

    /// <summary>Feinstimmung in Cent (inkl. Grob- und Korrekturstimmung).</summary>
    public double TuneCents { get; set; }

    /// <summary>Cent pro Taste (100 = normal, 0 = feste Tonhöhe).</summary>
    public double KeyTrackingCents { get; set; } = 100;

    /// <summary>Lautstärke in dB.</summary>
    public double VolumeDecibels { get; set; }

    /// <summary>Panorama −1 bis +1.</summary>
    public double Pan { get; set; }

    /// <summary>Anteil der Anschlagstärke an der Lautstärke 0 bis 1.</summary>
    public double VelocityTracking { get; set; } = 1.0;

    /// <summary>Verzögerung der Hüllkurve in Sekunden.</summary>
    public double DelaySeconds { get; set; }

    /// <summary>Einschwingzeit in Sekunden.</summary>
    public double AttackSeconds { get; set; } = 0.001;

    /// <summary>Haltezeit in Sekunden.</summary>
    public double HoldSeconds { get; set; }

    /// <summary>Abfallzeit in Sekunden.</summary>
    public double DecaySeconds { get; set; } = 0.001;

    /// <summary>Haltepegel 0 bis 1.</summary>
    public double SustainLevel { get; set; } = 1.0;

    /// <summary>Ausklingzeit in Sekunden.</summary>
    public double ReleaseSeconds { get; set; } = 0.05;

    /// <summary>Tiefpass-Eckfrequenz in Hz; 0 = kein Filter.</summary>
    public double FilterCutoffHz { get; set; }

    /// <summary>Filtergüte.</summary>
    public double FilterQuality { get; set; } = 0.707;

    /// <summary>Filterart (gilt, wenn <see cref="FilterCutoffHz"/> gesetzt ist).</summary>
    public SampleFilterType FilterType { get; set; }

    /// <summary>Anschlag oder Loslassen.</summary>
    public SampleTrigger Trigger { get; set; }

    /// <summary>Spielweise der Tonhöhe: wie ein Bandgerät oder mit gleicher Länge (Zeitdehnung in Echtzeit).</summary>
    public Instruments.Sampler.SamplerPitchMode PitchMode { get; set; }

    /// <summary>Tempo des Materials (für <see cref="Instruments.Sampler.SamplerPitchMode.ProjectTempo"/>); 0 = unbekannt.</summary>
    public double OriginalTempoBeatsPerMinute { get; set; }

    /// <summary>Zusätzlicher Tempo-Faktor (2 = doppelt so schnell), nur mit gleicher Länge.</summary>
    public double SpeedFactor { get; set; } = 1.0;

    /// <summary>Länge der Überblendung am Schleifenende in Samples (0 = harter Sprung).</summary>
    public long LoopCrossfadeLength { get; set; }

    /// <summary>Einblenden ab dem Anfang in Samples.</summary>
    public long FadeInLength { get; set; }

    /// <summary>Ausblenden vor dem Ende in Samples (nicht in einer Schleife).</summary>
    public long FadeOutLength { get; set; }

    /// <summary>
    /// Pegel je MIDI-Anschlag 0 … 127 (SFZ amp_velcurve_N); null = Kurve aus <see cref="VelocityTracking"/>.
    /// </summary>
    public float[]? VelocityCurve { get; set; }

    /// <summary>Einblenden über den Anschlag: unterhalb dieses Werts leiser (SFZ xfin_lovel), 0 = aus.</summary>
    public int CrossfadeInLowVelocity { get; set; }

    /// <summary>Ab diesem Anschlag volle Lautstärke (SFZ xfin_hivel).</summary>
    public int CrossfadeInHighVelocity { get; set; }

    /// <summary>Ab diesem Anschlag leiser werdend (SFZ xfout_lovel).</summary>
    public int CrossfadeOutLowVelocity { get; set; } = 127;

    /// <summary>Ab diesem Anschlag stumm (SFZ xfout_hivel).</summary>
    public int CrossfadeOutHighVelocity { get; set; } = 127;

    /// <summary>Pegel aus Anschlagskurve und Anschlags-Überblendung (0 … 1) für einen MIDI-Anschlag.</summary>
    public double VelocityGain(int midiVelocity, float velocity)
    {
        double gain = VelocityCurve is { Length: 128 } curve
            ? curve[Math.Clamp(midiVelocity, 0, 127)]
            : 1.0 - VelocityTracking + (VelocityTracking * velocity * velocity);
        if (CrossfadeInHighVelocity > CrossfadeInLowVelocity && midiVelocity < CrossfadeInHighVelocity)
        {
            double position = (double)(midiVelocity - CrossfadeInLowVelocity) / (CrossfadeInHighVelocity - CrossfadeInLowVelocity);
            gain *= Math.Sqrt(Math.Clamp(position, 0.0, 1.0));
        }

        if (CrossfadeOutHighVelocity > CrossfadeOutLowVelocity && midiVelocity > CrossfadeOutLowVelocity)
        {
            double position = (double)(CrossfadeOutHighVelocity - midiVelocity) / (CrossfadeOutHighVelocity - CrossfadeOutLowVelocity);
            gain *= Math.Sqrt(Math.Clamp(position, 0.0, 1.0));
        }

        return gain;
    }

    /// <summary>Hall-Anteil der Zone 0 … 1 (SF2 reverbEffectsSend, DLS); nur AF GMSynth wertet ihn aus.</summary>
    public double ReverbSend { get; set; }

    /// <summary>Chorus-Anteil der Zone 0 … 1 (SF2 chorusEffectsSend, DLS); nur AF GMSynth wertet ihn aus.</summary>
    public double ChorusSend { get; set; }

    /// <summary>Festes Vibrato der Zone in Cent (SF2 vibLfoToPitch, DLS LFO → Tonhöhe); nur AF GMSynth.</summary>
    public double VibratoCents { get; set; }

    /// <summary>Vibrato über das Modulationsrad in Cent bei vollem Rad (SF2-Vorgabe 50).</summary>
    public double ModWheelVibratoCents { get; set; } = 50.0;

    /// <summary>Tempo des Vibratos in Hz.</summary>
    public double VibratoRateHz { get; set; } = 8.176;

    /// <summary>Verzögerung, bis das Vibrato einsetzt, in Sekunden.</summary>
    public double VibratoDelaySeconds { get; set; }

    /// <summary>Hub der Filter-Hüllkurve in Cent (SF2 modEnvToFilterFc); 0 = keine.</summary>
    public double FilterEnvelopeCents { get; set; }

    /// <summary>Hub der zweiten Hüllkurve auf die Tonhöhe in Cent (SF2 modEnvToPitch, DLS EG2 → Tonhöhe).</summary>
    public double PitchEnvelopeCents { get; set; }

    /// <summary>Anstieg der zweiten Hüllkurve (Filter, Tonhöhe) in Sekunden.</summary>
    public double ModEnvelopeAttackSeconds { get; set; }

    /// <summary>Abfall der zweiten Hüllkurve in Sekunden.</summary>
    public double ModEnvelopeDecaySeconds { get; set; }

    /// <summary>Haltepegel der zweiten Hüllkurve 0 … 1.</summary>
    public double ModEnvelopeSustainLevel { get; set; }

    /// <summary>Ausklang der zweiten Hüllkurve in Sekunden.</summary>
    public double ModEnvelopeReleaseSeconds { get; set; }

    /// <summary>Gruppe der Zone (für das gegenseitige Abwürgen, z. B. offene/geschlossene Hi-Hat); 0 = keine.</summary>
    public int GroupNumber { get; set; }

    /// <summary>Diese Zone verstummt, sobald eine Zone der genannten Gruppe startet; 0 = nie.</summary>
    public int OffByGroupNumber { get; set; }

    /// <summary>Länge der Wechselfolge („Round Robin“); 1 = immer.</summary>
    public int SequenceLength { get; set; } = 1;

    /// <summary>Platz in der Wechselfolge (1 bis <see cref="SequenceLength"/>).</summary>
    public int SequencePosition { get; set; } = 1;

    /// <summary>Untergrenze des Zufallsbereichs 0 bis 1 (Zufallswechsel zwischen Samples).</summary>
    public double LowRandom { get; set; }

    /// <summary>Obergrenze des Zufallsbereichs (exklusiv).</summary>
    public double HighRandom { get; set; } = 1.0;

    /// <summary>True, wenn Taste, Anschlag, Wechselfolge und Zufallswert passen.</summary>
    public bool Matches(int noteNumber, int midiVelocity, long sequenceCounter, double randomValue)
        => noteNumber >= LowKey && noteNumber <= HighKey
            && midiVelocity >= LowVelocity && midiVelocity <= HighVelocity
            && (SequenceLength <= 1 || (sequenceCounter % SequenceLength) + 1 == SequencePosition)
            && randomValue >= LowRandom && randomValue < HighRandom;

    /// <summary>Prüft und korrigiert die Positionen gegen die Sample-Länge.</summary>
    public void ClampPositions()
    {
        long sampleLength = Sample.Samples.Length;
        EndIndex = Math.Clamp(EndIndex <= 0 ? sampleLength : EndIndex, 1, sampleLength);
        StartIndex = Math.Clamp(StartIndex, 0, EndIndex - 1);
        LoopEndIndex = Math.Clamp(LoopEndIndex <= 0 ? EndIndex : LoopEndIndex, StartIndex + 1, EndIndex);
        LoopStartIndex = Math.Clamp(LoopStartIndex, StartIndex, LoopEndIndex - 1);
        if (LoopEndIndex - LoopStartIndex < 4 && LoopMode is SampleLoopMode.Continuous or SampleLoopMode.Sustain)
        {
            LoopMode = SampleLoopMode.NoLoop;
        }

        // Die Überblendung nimmt Material vor dem Schleifenanfang; sie kann also nicht länger sein als dieses und die Schleife.
        LoopCrossfadeLength = Math.Clamp(LoopCrossfadeLength, 0, Math.Min(LoopStartIndex - StartIndex, LoopEndIndex - LoopStartIndex));
        long playLength = EndIndex - StartIndex;
        FadeInLength = Math.Clamp(FadeInLength, 0, playLength);
        FadeOutLength = Math.Clamp(FadeOutLength, 0, playLength);
    }
}

/// <summary>Ein Klang (Preset) in einer Sample-Bibliothek.</summary>
/// <param name="Index">Position in der Bibliothek.</param>
/// <param name="Name">Name.</param>
/// <param name="Bank">Bank-Nummer (SF2).</param>
/// <param name="Program">Programm-Nummer (SF2).</param>
public sealed record SamplePresetInfo(int Index, string Name, int Bank, int Program)
{
    /// <inheritdoc />
    public override string ToString() => Bank == 0 && Program == 0 && Index == 0 ? Name : $"{Bank:000}:{Program:000}  {Name}";
}
