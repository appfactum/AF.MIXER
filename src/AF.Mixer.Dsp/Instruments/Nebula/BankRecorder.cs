using AF.Mixer.Dsp.Instruments.General;

namespace AF.Mixer.Dsp.Instruments.Nebula;

/// <summary>Ein Ton einer Werksaufnahme, den AF GMSynth spielt.</summary>
/// <param name="Time">Beginn in Sekunden.</param>
/// <param name="Velocity">Anschlag 0 … 1.</param>
/// <param name="Seconds">Gehaltene Zeit.</param>
/// <param name="Pan">Lage im Panorama −1 … +1.</param>
/// <param name="Cents">Verstimmung in Cent.</param>
internal readonly record struct BankNote(double Time, double Velocity, double Seconds, double Pan = 0.0, double Cents = 0.0);

/// <summary>
/// Nimmt echte Instrumente mit AF GMSynth aus der mitgelieferten Klangbank auf – für die Werksaufnahmen von AF Nebula.
/// Immer dieselbe Bank, unabhängig von der des Projekts: So klingt ein Klang auf jedem Rechner gleich. Fehlt sie, melden
/// die Methoden das, und die Aufnahme wird wie früher berechnet.
/// </summary>
public static class BankRecorder
{
    private const int SampleRate = NebulaFactoryRecordings.SampleRate;
    private const int BlockSize = 256;
    private const double ReleaseSeconds = 1.2;
    private const double SwellSeconds = 0.09;
    private static readonly Lock s_gate = new();
    private static WeakReference<GmSoundBank>? s_bank;

    /// <summary>Lädt die mitgelieferte Klangbank; null, wenn es sie nicht gibt. Trägt die Engine ein.</summary>
    public static Func<GmSoundBank?>? BankProvider { get; set; }

    /// <summary>Die Klangbank ist da.</summary>
    internal static bool HasBank => find() is not null;

    /// <summary>Spielt Töne eines Instruments in ein Studio; false, wenn die Klangbank oder das Instrument fehlt.</summary>
    /// <param name="studio">Empfänger.</param>
    /// <param name="bankNumber">Bank (0 = General MIDI, 8 = Variation).</param>
    /// <param name="program">Programm 0 … 127.</param>
    /// <param name="key">Taste.</param>
    /// <param name="notes">Töne.</param>
    /// <param name="room">Anteil im Raum.</param>
    /// <param name="cents">Ausgleich der Stimmung der Bank.</param>
    /// <param name="brightness">Helligkeit, 0,5 = unverändert.</param>
    /// <param name="blends">Weich ein- und ausblenden, damit gehaltene Töne ohne Loch ineinander übergehen.</param>
    internal static bool Play(NebulaStudio studio, int bankNumber, int program, int key, ReadOnlySpan<BankNote> notes, double room, double cents = 0.0, double brightness = 0.5, bool blends = false)
    {
        if (find() is not { } bank || bank.Find(bankNumber, program, isDrums: false) is null)
        {
            return false;
        }

        GmBankSet stack = new([bank]);
        foreach (BankNote note in notes)
        {
            GmSynth synth = new(GmSynth.PrepareForPlaying(
                new GmSynthParameters { Program = program, BankMsb = bankNumber, UseInternalEffects = false, FineCents = cents + note.Cents, Brightness = brightness },
                stack, GmSynthMode.Modern, 32, GmBankSelectMode.Gs));
            synth.Prepare(SampleRate, BlockSize);
            int held = (int)(note.Seconds * SampleRate) / BlockSize;
            int blocks = held + ((int)(ReleaseSeconds * SampleRate) / BlockSize);
            float[] left = new float[blocks * BlockSize];
            float[] right = new float[left.Length];
            for (int block = 0; block < blocks; block++)
            {
                if (block == 0 || block == held)
                {
                    synth.HandleEvent(new MidiEvent(0, block == 0 ? MidiEventType.NoteOn : MidiEventType.NoteOff, key, block == 0 ? (float)note.Velocity : 0f));
                }

                synth.Render(left.AsSpan(block * BlockSize, BlockSize), right.AsSpan(block * BlockSize, BlockSize));
            }

            if (blends)
            {
                blend(left, note);
                blend(right, note);
            }

            // Mono-Klänge liegen auf beiden Seiten gleich; der Flügel behält seine Breite.
            int start = (int)(note.Time * SampleRate);
            studio.Place(left, start, Math.Max(-1.0, note.Pan - 0.5), room);
            studio.Place(right, start, Math.Min(1.0, note.Pan + 0.5), room);
        }

        return true;
    }

    // Der erste Ton behält seinen Einsatz; alle anderen kommen und gehen weich.
    private static void blend(float[] samples, BankNote note)
    {
        int rise = note.Time > 0.0 ? (int)(SwellSeconds * SampleRate) : 1;
        int end = (int)(note.Seconds * SampleRate);
        for (int frame = 0; frame < samples.Length; frame++)
        {
            float gain = Math.Min(1f, (float)frame / rise) * Math.Clamp((float)(end - frame) / (float)(2.0 * SwellSeconds * SampleRate), 0f, 1f);
            samples[frame] *= MathF.Sqrt(gain);
        }
    }

    // Die Bank wird nur gebraucht, solange eine Aufnahme entsteht: Danach darf ihr Speicher frei werden.
    private static GmSoundBank? find()
    {
        lock (s_gate)
        {
            if (s_bank is not null && s_bank.TryGetTarget(out GmSoundBank? known))
            {
                return known;
            }

            GmSoundBank? loaded = BankProvider?.Invoke();
            s_bank = loaded is null ? null : new WeakReference<GmSoundBank>(loaded);
            return loaded;
        }
    }
}
