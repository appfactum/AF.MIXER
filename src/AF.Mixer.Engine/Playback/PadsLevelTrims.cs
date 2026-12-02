namespace AF.Mixer.Engine.Playback;

/// <summary>
/// Pegel-Abgleich der Werks-Kits von AF Pads (<see cref="Dsp.Instruments.Pads.PadsKits"/>), gemessen wie in
/// <see cref="InstrumentLevelCalibration"/> mit Kick, Snare und Hi-Hat (ohne Abgleich). Erzeugt mit dem Messwerkzeug,
/// nicht von Hand ändern.
/// </summary>
internal static class PadsLevelTrims
{
    /// <summary>Abgleich in dB je Kit.</summary>
    internal static readonly Dictionary<string, double> TrimDecibels = new(StringComparer.Ordinal)
    {
        ["pads.analog-classic"] = 0.1, // gemessen -20.1 LUFS
        ["pads.analog-punch"] = -0.3, // gemessen -19.7 LUFS
        ["pads.analog-deep"] = -0.2, // gemessen -19.8 LUFS
        ["pads.hiphop-boom-bap"] = -1.5, // gemessen -18.5 LUFS
        ["pads.hiphop-dusty-vinyl"] = -0.8, // gemessen -19.2 LUFS
        ["pads.hiphop-golden-era"] = -0.7, // gemessen -19.3 LUFS
        ["pads.hiphop-lofi-study"] = 2.4, // gemessen -22.4 LUFS
        ["pads.hiphop-jazz-hop"] = -2.3, // gemessen -17.7 LUFS
        ["pads.hiphop-west-coast"] = -0.8, // gemessen -19.2 LUFS
        ["pads.hiphop-head-nod"] = -0.5, // gemessen -19.5 LUFS
        ["pads.hiphop-basement-tape"] = 1.9, // gemessen -21.9 LUFS
        ["pads.trap-atlanta"] = 2.0, // gemessen -22.0 LUFS
        ["pads.trap-drill"] = 1.3, // gemessen -21.3 LUFS
        ["pads.trap-cloud"] = -2.4, // gemessen -17.6 LUFS
        ["pads.trap-hard-808"] = 1.0, // gemessen -21.0 LUFS
        ["pads.trap-dark"] = 0.1, // gemessen -20.1 LUFS
        ["pads.house-deep"] = 0.6, // gemessen -20.6 LUFS
        ["pads.house-disco"] = 0.1, // gemessen -20.1 LUFS
        ["pads.house-garage"] = -0.3, // gemessen -19.7 LUFS
        ["pads.house-tech"] = 0.1, // gemessen -20.1 LUFS
        ["pads.house-chicago"] = 0.7, // gemessen -20.7 LUFS
        ["pads.techno-berlin"] = -1.2, // gemessen -18.8 LUFS
        ["pads.techno-minimal"] = -1.6, // gemessen -18.4 LUFS
        ["pads.techno-industrial"] = -1.2, // gemessen -18.8 LUFS
        ["pads.techno-acid-club"] = -2.1, // gemessen -17.9 LUFS
        ["pads.techno-hypnotic"] = -0.4, // gemessen -19.6 LUFS
        ["pads.techno-peak-time"] = -1.9, // gemessen -18.1 LUFS
        ["pads.breaks-breakbeat"] = 0.2, // gemessen -20.2 LUFS
        ["pads.breaks-dnb"] = -0.5, // gemessen -19.5 LUFS
        ["pads.breaks-jungle"] = -1.0, // gemessen -19.0 LUFS
        ["pads.breaks-electro-funk"] = -0.9, // gemessen -19.1 LUFS
        ["pads.breaks-big-beat"] = -0.6, // gemessen -19.4 LUFS
        ["pads.pop-radio"] = 0.5, // gemessen -20.5 LUFS
        ["pads.pop-indie"] = 0.2, // gemessen -20.2 LUFS
        ["pads.pop-synth"] = 2.5, // gemessen -22.5 LUFS
        ["pads.pop-dance"] = 0.2, // gemessen -20.2 LUFS
        ["pads.pop-ballad"] = 0.1, // gemessen -20.1 LUFS
        ["pads.pop-funk"] = 2.5, // gemessen -22.5 LUFS
        ["pads.acoustic-studio"] = 4.0, // gemessen -24.0 LUFS
        ["pads.acoustic-jazz"] = 2.9, // gemessen -22.9 LUFS
        ["pads.acoustic-rock-room"] = 2.2, // gemessen -22.2 LUFS
        ["pads.acoustic-vintage-funk"] = 3.4, // gemessen -23.4 LUFS
        ["pads.acoustic-latin"] = 3.1, // gemessen -23.1 LUFS
        ["pads.acoustic-songwriter"] = 2.5, // gemessen -22.5 LUFS
        ["pads.fx-cinematic"] = 1.2, // gemessen -21.2 LUFS
        ["pads.fx-glitch-box"] = 2.3, // gemessen -22.3 LUFS
        ["pads.fx-transitions"] = 2.3, // gemessen -22.3 LUFS
        ["pads.fx-sci-fi"] = 5.9, // gemessen -25.9 LUFS
    };
}
