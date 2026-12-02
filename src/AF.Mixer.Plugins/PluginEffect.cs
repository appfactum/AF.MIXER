using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.PluginInterop;

namespace AF.Mixer.Plugins;

/// <summary>Ein Effekt-Plugin in der Effektkette: Parameter als AF.MIXER-Regler, Audio über die Sandbox.</summary>
public sealed class PluginEffect : AudioEffect, IStatefulProcessor, IParameterTextProvider, IDisposable
{
    private readonly uint[] _parameterIds;
    private readonly double[] _sentValues;
    private readonly PluginParameterChange[] _changes;
    private readonly Dictionary<(int Index, long Value), string> _textCache = [];
    private readonly Guid _ownerKey;
    private readonly bool _isOffline;
    private int _changeCount;
    private string? _pendingState;
    private bool _isDisposed;

    /// <summary>Erzeugt den Effekt; die Sandbox startet mit <see cref="AudioEffect.Prepare"/>.</summary>
    public PluginEffect(PluginDescription plugin, Guid ownerKey, bool isOffline)
        : base(PluginParameters.Infos(plugin, out uint[] ids))
    {
        ArgumentNullException.ThrowIfNull(plugin);
        Plugin = plugin;
        _ownerKey = ownerKey;
        _isOffline = isOffline;
        _parameterIds = ids;
        _sentValues = [.. Parameters.Select(_ => double.NaN)];
        _changes = new PluginParameterChange[Math.Max(1, ids.Length)];
        Sandbox = isOffline ? new PluginSandbox(plugin, isOffline: true) : PluginInstancePool.Acquire(ownerKey, plugin, this);
        if (isOffline && PluginInstancePool.Live(ownerKey) is PluginSandbox live && live.GetState() is { Length: > 0 } liveState)
        {
            _pendingState = Convert.ToBase64String(liveState);
        }

        for (int index = 0; index < ids.Length; index++)
        {
            _sentValues[index] = double.NaN;
        }
    }

    /// <summary>Beschreibung des Plugins.</summary>
    public PluginDescription Plugin { get; }

    /// <summary>Sandbox (Prozess) des Plugins.</summary>
    public PluginSandbox Sandbox { get; }

    /// <summary>Kennung des Parameters an einer Stelle.</summary>
    public uint ParameterIdAt(int index) => _parameterIds[index];

    /// <inheritdoc />
    public override string KindIdentifier => PluginParameters.KindFor(Plugin);

    /// <inheritdoc />
    protected override int ProcessingLatencySamples => Sandbox.LatencySamples;

    /// <inheritdoc />
    public string? CaptureState()
        => Sandbox.GetState() is { Length: > 0 } state ? Convert.ToBase64String(state) : _pendingState;

    /// <inheritdoc />
    public void RestoreState(string state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (_isOffline && _pendingState is not null)
        {
            return;
        }

        _pendingState = state;
        if (Sandbox.IsRunning)
        {
            ApplyPendingState();
        }
    }

    /// <inheritdoc />
    public string? FormatParameter(int parameterIndex, double value)
    {
        if ((uint)parameterIndex >= (uint)_parameterIds.Length)
        {
            return null;
        }

        (int, long) key = (parameterIndex, (long)Math.Round(value * 10_000));
        if (_textCache.TryGetValue(key, out string? cached))
        {
            return cached;
        }

        string? text = Sandbox.ValueText(_parameterIds[parameterIndex], value);
        if (text is not null)
        {
            if (_textCache.Count > 4_096)
            {
                _textCache.Clear();
            }

            _textCache[key] = text;
        }

        return text;
    }

    /// <summary>Wert aus der Plugin-Oberfläche übernehmen (ohne ihn zurückzuschicken).</summary>
    public void AdoptEditedValue(uint parameterId, double value)
    {
        int index = Array.IndexOf(_parameterIds, parameterId);
        if (index >= 0)
        {
            Volatile.Write(ref _sentValues[index], Parameters[index].Clamp(value));
            SetParameter(index, value);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        if (_isOffline)
        {
            Sandbox.Dispose();
        }
        else
        {
            PluginInstancePool.Release(_ownerKey, this);
        }
    }

    /// <inheritdoc />
    protected override void OnPrepare(double sampleRate, int maximumBlockSize)
    {
        if (!_isOffline)
        {
            // Live: im Hintergrund laden; bis dahin läuft das Signal stumm weiter (wie bei einem Neustart).
            _ = Sandbox.StartInBackground(sampleRate, maximumBlockSize, ApplyPendingState);
        }
        else
        {
            try
            {
                Sandbox.EnsureStarted(sampleRate, maximumBlockSize);
                ApplyPendingState();
            }
            catch (PluginLoadException)
            {
                // Bleibt stumm; der Fehler steht in Sandbox.LastError.
            }
        }

        Array.Fill(_sentValues, double.NaN);
    }

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
        for (int index = 0; index < _parameterIds.Length; index++)
        {
            double value = GetParameter(index);
            if (value != Volatile.Read(ref _sentValues[index]) && _changeCount < _changes.Length)
            {
                _changes[_changeCount++] = new PluginParameterChange(_parameterIds[index], 0, value);
                _sentValues[index] = value;
            }
        }
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
    }

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        PluginTransport transport = PluginParameters.Transport(timing);
        Sandbox.Process(leftChannel, rightChannel, leftChannel, rightChannel, [], _changes.AsSpan(0, _changeCount), transport);
        _changeCount = 0;
    }

    private void ApplyPendingState()
    {
        if (_pendingState is { Length: > 0 } state)
        {
            try
            {
                Sandbox.SetState(Convert.FromBase64String(state));
            }
            catch (FormatException)
            {
            }
        }
    }
}

/// <summary>Gemeinsame Umrechnungen für Plugin-Effekte und -Instrumente.</summary>
public static class PluginParameters
{
    /// <summary>Effektart eines Plugins („plugin:vst3:…“).</summary>
    public static string KindFor(PluginDescription plugin)
    {
        ArgumentNullException.ThrowIfNull(plugin);
        return Engine.Effects.EffectChainRuntime.PluginKindPrefix + plugin.Key;
    }

    /// <summary>Regler für die sichtbaren, veränderbaren Parameter (Bezeichner = Kennung als Text).</summary>
    public static IReadOnlyList<EffectParameterInfo> Infos(PluginDescription plugin, out uint[] ids)
    {
        ArgumentNullException.ThrowIfNull(plugin);

        // Wird sehr oft gefragt (Regler, Automation, Effektkatalog – teils je Bild): einmal je Beschreibung bauen.
        // Neue Beschreibungen (Plugin meldet geänderte Parameter) sind neue Objekte und werden neu gebaut.
        Tuple<IReadOnlyList<EffectParameterInfo>, uint[]> cached = InfoCache.GetValue(plugin, BuildInfos);
        ids = cached.Item2;
        return cached.Item1;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PluginDescription, Tuple<IReadOnlyList<EffectParameterInfo>, uint[]>> InfoCache = new();

    private static Tuple<IReadOnlyList<EffectParameterInfo>, uint[]> BuildInfos(PluginDescription plugin)
    {
        // Nur echte, automatisierbare Parameter: JUCE meldet z. B. zusätzlich 16 × 128 „MIDI CC“-Platzhalter ohne Automation.
        List<PluginParameterDescription> visible = [.. plugin.Parameters.Where(parameter => !parameter.IsHidden && !parameter.IsReadOnly && parameter.IsAutomatable)];
        uint[] ids = [.. visible.Select(parameter => parameter.Id)];
        IReadOnlyList<EffectParameterInfo> infos = [.. visible.Select(parameter =>
        {
            string name = parameter.Name.Length > 0 ? parameter.Name : "#" + parameter.Id.ToString(CultureInfo.InvariantCulture);
            double minimum = Math.Min(parameter.Minimum, parameter.Maximum);
            double maximum = Math.Max(parameter.Maximum, minimum + 1e-9);
            return new EffectParameterInfo(
                parameter.Id.ToString(CultureInfo.InvariantCulture),
                new LocalizedName(name, name),
                minimum,
                maximum,
                Math.Clamp(parameter.DefaultValue, minimum, maximum),
                ParameterUnit.None,
                StepCount: Math.Max(0, parameter.StepCount));
        })];
        return Tuple.Create(infos, ids);
    }

    /// <summary>Takt für das Plugin aus dem Zeitbezug der Effekte.</summary>
    public static PluginTransport Transport(in EffectTiming timing)
    {
        double samplesPerBeat = Math.Max(1.0, timing.SamplesPerBeat);
        return new PluginTransport(60.0 * timing.SampleRate / samplesPerBeat, timing.BeatPosition, timing.TimelineSample, timing.IsPlaying, timing.TimeSignatureNumerator, timing.TimeSignatureDenominator);
    }
}
