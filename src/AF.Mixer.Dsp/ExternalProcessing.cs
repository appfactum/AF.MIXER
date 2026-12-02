namespace AF.Mixer.Dsp;

/// <summary>Effekt oder Instrument mit eigenem, nicht in Parametern abbildbarem Zustand (Plugins).</summary>
public interface IStatefulProcessor
{
    /// <summary>Zustand als Text (Base64) für die Projektdatei; null = nichts zu speichern.</summary>
    string? CaptureState();

    /// <summary>Zustand aus der Projektdatei laden.</summary>
    void RestoreState(string state);
}

/// <summary>Liefert die Anzeige eines Werts, wie das Plugin sie formatiert („-3.0 dB“, „Saw“).</summary>
public interface IParameterTextProvider
{
    /// <summary>Text oder null, wenn (noch) keiner vorliegt.</summary>
    string? FormatParameter(int parameterIndex, double value);
}

/// <summary>Klangerzeuger mit eigener Verzögerung (Plugin-Instrumente: ein Block Sandbox plus Plugin-Latenz).</summary>
public interface ILatencyReporting
{
    /// <summary>Verzögerung in Samples.</summary>
    int LatencySamples { get; }
}

/// <summary>
/// Instrument, das einen ganzen Block mit allen Ereignissen auf einmal rechnet (Plugins in der Sandbox),
/// statt zwischen den Ereignissen in Teilstücken.
/// </summary>
public interface IBlockInstrument
{
    /// <summary>Rechnet einen Block; Ereignisse tragen ihren Sample-Versatz.</summary>
    void RenderBlock(ReadOnlySpan<MidiEvent> events, Span<float> leftChannel, Span<float> rightChannel, in Effects.EffectTiming timing);
}

/// <summary>Instrument, dessen Regler als Name/Wert-Paare gesetzt werden (Plugin-Parameter).</summary>
public interface IExternalParameterTarget
{
    /// <summary>Werte übernehmen (Audio-Thread; nur geänderte werden weitergegeben).</summary>
    void ApplyParameterValues(Dictionary<string, double> values);
}
