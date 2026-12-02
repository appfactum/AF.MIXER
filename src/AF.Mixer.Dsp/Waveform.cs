namespace AF.Mixer.Dsp;

/// <summary>Grundwellenformen der analog modellierten Oszillatoren.</summary>
public enum Waveform
{
    /// <summary>Sinus: grundtönig, ohne Obertöne.</summary>
    Sine,

    /// <summary>Dreieck: weich, nur ungerade Obertöne mit schnellem Abfall.</summary>
    Triangle,

    /// <summary>Sägezahn: hell, alle Obertöne – Grundlage für Bässe, Brass und Leads.</summary>
    Sawtooth,

    /// <summary>Rechteck/Puls: hohl, ungerade Obertöne; Klang hängt von der Pulsbreite ab.</summary>
    Pulse,
}
