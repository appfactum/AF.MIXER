namespace AF.Mixer.Dsp.Instruments.Fm;

/// <summary>
/// Ein Klang („Voice“) im Format des Yamaha DX7: 155 Parameter, wie sie eine Einzel-Voice-SysEx-Nachricht
/// (Format 0) überträgt. Operator 1 bis 6 werden über <see cref="OperatorOffset"/> adressiert – in den Daten
/// steht Operator 6 zuerst, wie beim Original.
/// </summary>
public sealed class Dx7VoiceData
{
    /// <summary>Anzahl der Parameter einer Voice.</summary>
    public const int ParameterCount = 155;

    /// <summary>Größe einer Voice im gepackten Bank-Format (32er-Bank).</summary>
    public const int PackedSize = 128;

    /// <summary>Anzahl Operatoren.</summary>
    public const int OperatorCount = 6;

    /// <summary>Parameter pro Operator im ungepackten Format.</summary>
    public const int ParametersPerOperator = 21;

    /// <summary>Länge des Namens.</summary>
    public const int NameLength = 10;

    // Indizes innerhalb eines Operators (ungepackt).
    internal const int RateOffset = 0;
    internal const int LevelOffset = 4;
    internal const int BreakPointOffset = 8;
    internal const int LeftDepthOffset = 9;
    internal const int RightDepthOffset = 10;
    internal const int LeftCurveOffset = 11;
    internal const int RightCurveOffset = 12;
    internal const int RateScalingOffset = 13;
    internal const int AmplitudeModulationSensitivityOffset = 14;
    internal const int VelocitySensitivityOffset = 15;
    internal const int OutputLevelOffset = 16;
    internal const int OscillatorModeOffset = 17;
    internal const int FrequencyCoarseOffset = 18;
    internal const int FrequencyFineOffset = 19;
    internal const int DetuneOffset = 20;

    // Globale Parameter.
    internal const int PitchRateIndex = 126;
    internal const int PitchLevelIndex = 130;
    internal const int AlgorithmIndex = 134;
    internal const int FeedbackIndex = 135;
    internal const int OscillatorKeySyncIndex = 136;
    internal const int LfoSpeedIndex = 137;
    internal const int LfoDelayIndex = 138;
    internal const int LfoPitchModulationDepthIndex = 139;
    internal const int LfoAmplitudeModulationDepthIndex = 140;
    internal const int LfoKeySyncIndex = 141;
    internal const int LfoWaveformIndex = 142;
    internal const int PitchModulationSensitivityIndex = 143;
    internal const int TransposeIndex = 144;
    internal const int NameIndex = 145;

    private static readonly byte[] MaximumValues = CreateMaximumValues();

    private readonly byte[] _parameters;

    /// <summary>Erzeugt eine Voice aus 155 Parametern (Werte werden auf ihren gültigen Bereich begrenzt).</summary>
    public Dx7VoiceData(ReadOnlySpan<byte> parameters)
    {
        if (parameters.Length < ParameterCount)
        {
            throw new ArgumentException($"A DX7 voice needs {ParameterCount} parameters.", nameof(parameters));
        }

        _parameters = parameters[..ParameterCount].ToArray();
        for (int parameterIndex = 0; parameterIndex < ParameterCount; parameterIndex++)
        {
            _parameters[parameterIndex] = Math.Min(_parameters[parameterIndex], MaximumValues[parameterIndex]);
        }
    }

    /// <summary>Name der Voice (bis zu 10 Zeichen).</summary>
    public string Name
    {
        get
        {
            char[] nameCharacters = new char[NameLength];
            for (int characterIndex = 0; characterIndex < NameLength; characterIndex++)
            {
                byte characterCode = _parameters[NameIndex + characterIndex];
                nameCharacters[characterIndex] = characterCode is >= 32 and < 127 ? (char)characterCode : ' ';
            }

            return new string(nameCharacters).TrimEnd();
        }
    }

    /// <summary>Algorithmus 1 bis 32.</summary>
    public int AlgorithmNumber => _parameters[AlgorithmIndex] + 1;

    /// <summary>Rohe Parameter (Kopie).</summary>
    public byte[] ToParameterBytes() => (byte[])_parameters.Clone();

    /// <summary>Ein Parameter.</summary>
    public byte this[int parameterIndex] => _parameters[parameterIndex];

    /// <summary>Beginn der Parameter von Operator 1 bis 6.</summary>
    public static int OperatorOffset(int operatorNumber) => (OperatorCount - operatorNumber) * ParametersPerOperator;

    /// <summary>Wert eines Operator-Parameters.</summary>
    public int OperatorParameter(int operatorNumber, int parameterOffset) => _parameters[OperatorOffset(operatorNumber) + parameterOffset];

    /// <summary>
    /// Entpackt eine Voice aus dem 128-Byte-Format einer 32er-Bank. Bitfelder werden wie beim Original aufgeteilt.
    /// </summary>
    public static Dx7VoiceData FromPacked(ReadOnlySpan<byte> packedVoice)
    {
        if (packedVoice.Length < PackedSize)
        {
            throw new ArgumentException($"A packed DX7 voice needs {PackedSize} bytes.", nameof(packedVoice));
        }

        byte[] unpacked = new byte[ParameterCount];
        for (int storedOperatorIndex = 0; storedOperatorIndex < OperatorCount; storedOperatorIndex++)
        {
            int packedOffset = storedOperatorIndex * 17;
            int unpackedOffset = storedOperatorIndex * ParametersPerOperator;
            for (int envelopeIndex = 0; envelopeIndex < 11; envelopeIndex++)
            {
                unpacked[unpackedOffset + envelopeIndex] = (byte)(packedVoice[packedOffset + envelopeIndex] & 0x7F);
            }

            byte curves = packedVoice[packedOffset + 11];
            unpacked[unpackedOffset + LeftCurveOffset] = (byte)(curves & 0x03);
            unpacked[unpackedOffset + RightCurveOffset] = (byte)((curves >> 2) & 0x03);
            byte rateScalingAndDetune = packedVoice[packedOffset + 12];
            unpacked[unpackedOffset + RateScalingOffset] = (byte)(rateScalingAndDetune & 0x07);
            unpacked[unpackedOffset + DetuneOffset] = (byte)((rateScalingAndDetune >> 3) & 0x0F);
            byte sensitivities = packedVoice[packedOffset + 13];
            unpacked[unpackedOffset + AmplitudeModulationSensitivityOffset] = (byte)(sensitivities & 0x03);
            unpacked[unpackedOffset + VelocitySensitivityOffset] = (byte)((sensitivities >> 2) & 0x07);
            unpacked[unpackedOffset + OutputLevelOffset] = (byte)(packedVoice[packedOffset + 14] & 0x7F);
            byte modeAndCoarse = packedVoice[packedOffset + 15];
            unpacked[unpackedOffset + OscillatorModeOffset] = (byte)(modeAndCoarse & 0x01);
            unpacked[unpackedOffset + FrequencyCoarseOffset] = (byte)((modeAndCoarse >> 1) & 0x1F);
            unpacked[unpackedOffset + FrequencyFineOffset] = (byte)(packedVoice[packedOffset + 16] & 0x7F);
        }

        for (int pitchEnvelopeIndex = 0; pitchEnvelopeIndex < 8; pitchEnvelopeIndex++)
        {
            unpacked[PitchRateIndex + pitchEnvelopeIndex] = (byte)(packedVoice[102 + pitchEnvelopeIndex] & 0x7F);
        }

        unpacked[AlgorithmIndex] = (byte)(packedVoice[110] & 0x1F);
        unpacked[FeedbackIndex] = (byte)(packedVoice[111] & 0x07);
        unpacked[OscillatorKeySyncIndex] = (byte)((packedVoice[111] >> 3) & 0x01);
        unpacked[LfoSpeedIndex] = (byte)(packedVoice[112] & 0x7F);
        unpacked[LfoDelayIndex] = (byte)(packedVoice[113] & 0x7F);
        unpacked[LfoPitchModulationDepthIndex] = (byte)(packedVoice[114] & 0x7F);
        unpacked[LfoAmplitudeModulationDepthIndex] = (byte)(packedVoice[115] & 0x7F);
        unpacked[LfoKeySyncIndex] = (byte)(packedVoice[116] & 0x01);
        unpacked[LfoWaveformIndex] = (byte)((packedVoice[116] >> 1) & 0x07);
        unpacked[PitchModulationSensitivityIndex] = (byte)((packedVoice[116] >> 4) & 0x07);
        unpacked[TransposeIndex] = (byte)(packedVoice[117] & 0x7F);
        for (int characterIndex = 0; characterIndex < NameLength; characterIndex++)
        {
            unpacked[NameIndex + characterIndex] = (byte)(packedVoice[118 + characterIndex] & 0x7F);
        }

        return new Dx7VoiceData(unpacked);
    }

    /// <summary>Packt die Voice in das 128-Byte-Bankformat (Umkehrung von <see cref="FromPacked"/>).</summary>
    public byte[] ToPacked()
    {
        byte[] packed = new byte[PackedSize];
        for (int storedOperatorIndex = 0; storedOperatorIndex < OperatorCount; storedOperatorIndex++)
        {
            int packedOffset = storedOperatorIndex * 17;
            int unpackedOffset = storedOperatorIndex * ParametersPerOperator;
            for (int envelopeIndex = 0; envelopeIndex < 11; envelopeIndex++)
            {
                packed[packedOffset + envelopeIndex] = _parameters[unpackedOffset + envelopeIndex];
            }

            packed[packedOffset + 11] = (byte)(_parameters[unpackedOffset + LeftCurveOffset] | (_parameters[unpackedOffset + RightCurveOffset] << 2));
            packed[packedOffset + 12] = (byte)(_parameters[unpackedOffset + RateScalingOffset] | (_parameters[unpackedOffset + DetuneOffset] << 3));
            packed[packedOffset + 13] = (byte)(_parameters[unpackedOffset + AmplitudeModulationSensitivityOffset] | (_parameters[unpackedOffset + VelocitySensitivityOffset] << 2));
            packed[packedOffset + 14] = _parameters[unpackedOffset + OutputLevelOffset];
            packed[packedOffset + 15] = (byte)(_parameters[unpackedOffset + OscillatorModeOffset] | (_parameters[unpackedOffset + FrequencyCoarseOffset] << 1));
            packed[packedOffset + 16] = _parameters[unpackedOffset + FrequencyFineOffset];
        }

        for (int pitchEnvelopeIndex = 0; pitchEnvelopeIndex < 8; pitchEnvelopeIndex++)
        {
            packed[102 + pitchEnvelopeIndex] = _parameters[PitchRateIndex + pitchEnvelopeIndex];
        }

        packed[110] = _parameters[AlgorithmIndex];
        packed[111] = (byte)(_parameters[FeedbackIndex] | (_parameters[OscillatorKeySyncIndex] << 3));
        packed[112] = _parameters[LfoSpeedIndex];
        packed[113] = _parameters[LfoDelayIndex];
        packed[114] = _parameters[LfoPitchModulationDepthIndex];
        packed[115] = _parameters[LfoAmplitudeModulationDepthIndex];
        packed[116] = (byte)(_parameters[LfoKeySyncIndex] | (_parameters[LfoWaveformIndex] << 1) | (_parameters[PitchModulationSensitivityIndex] << 4));
        packed[117] = _parameters[TransposeIndex];
        for (int characterIndex = 0; characterIndex < NameLength; characterIndex++)
        {
            packed[118 + characterIndex] = _parameters[NameIndex + characterIndex];
        }

        return packed;
    }

    private static byte[] CreateMaximumValues()
    {
        byte[] maximumValues = new byte[ParameterCount];
        byte[] operatorMaximums = [99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 3, 3, 7, 3, 7, 99, 1, 31, 99, 14];
        for (int operatorIndex = 0; operatorIndex < OperatorCount; operatorIndex++)
        {
            operatorMaximums.CopyTo(maximumValues, operatorIndex * ParametersPerOperator);
        }

        for (int pitchEnvelopeIndex = 0; pitchEnvelopeIndex < 8; pitchEnvelopeIndex++)
        {
            maximumValues[PitchRateIndex + pitchEnvelopeIndex] = 99;
        }

        maximumValues[AlgorithmIndex] = 31;
        maximumValues[FeedbackIndex] = 7;
        maximumValues[OscillatorKeySyncIndex] = 1;
        maximumValues[LfoSpeedIndex] = 99;
        maximumValues[LfoDelayIndex] = 99;
        maximumValues[LfoPitchModulationDepthIndex] = 99;
        maximumValues[LfoAmplitudeModulationDepthIndex] = 99;
        maximumValues[LfoKeySyncIndex] = 1;
        maximumValues[LfoWaveformIndex] = 5;
        maximumValues[PitchModulationSensitivityIndex] = 7;
        maximumValues[TransposeIndex] = 48;
        for (int characterIndex = 0; characterIndex < NameLength; characterIndex++)
        {
            maximumValues[NameIndex + characterIndex] = 127;
        }

        return maximumValues;
    }
}
