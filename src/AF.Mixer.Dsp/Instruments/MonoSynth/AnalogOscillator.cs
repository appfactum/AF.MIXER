namespace AF.Mixer.Dsp.Instruments.MonoSynth;

/// <summary>
/// Oszillator von AF Mono mit stufenloser Wellenform wie beim Voyager: Dreieck (0) → Haifischzahn (1) → Sägezahn (2)
/// → Rechteck (3) → schmaler Puls (4). Sprünge werden mit PolyBLEP, Knicke (Dreieck, Haifisch, Sync) mit PolyBLAMP
/// geglättet, beide vierter Ordnung (integrierter kubischer B-Spline über vier Samples) an der genauen
/// Zwischenposition des Ereignisses. Dafür wird die Ausgabe um zwei Samples verzögert (bei vierfacher Überabtastung
/// bedeutungslos). Unterstützt harten Sync und lineare FM.
/// </summary>
public sealed class AnalogOscillator
{
    /// <summary>Höchster Phasenschritt pro Sample (darüber würde die Glättung überlappen).</summary>
    public const double MaximumPhaseIncrement = 0.45;

    private double _phase;

    // Zwei zurückgehaltene Samples (ältestes zuerst) und die Korrektur für das übernächste.
    private double _olderOutput;
    private double _pendingOutput;
    private double _nextCorrection;
    private double _triangleWeight;
    private double _sawWeight;
    private double _pulseWeight;
    private double _pulseWidth = 0.5;
    private double _pulseOffset;
    private double _shape = 2.0;
    private double _pulseWidthOffset;
    private bool _isPulseInverted;
    private bool _isWaveformDirty = true;
    private bool _isMixed;
    private double _mixTriangle;
    private double _mixSaw = 1.0;
    private double _mixPulse;
    private double _mixPulseWidth = 0.5;

    /// <summary>Wellenform 0 (Dreieck) bis 4 (schmaler Puls).</summary>
    public double Shape
    {
        get => _shape;
        set
        {
            double clamped = Math.Clamp(double.IsFinite(value) ? value : 2.0, 0.0, 4.0);
            if (clamped != _shape)
            {
                _shape = clamped;
                _isWaveformDirty = true;
            }
        }
    }

    /// <summary>Verschiebung der Pulsbreite (−0,46 … +0,46), z. B. für Pulsbreitenmodulation.</summary>
    public double PulseWidthOffset
    {
        get => _pulseWidthOffset;
        set
        {
            if (value != _pulseWidthOffset)
            {
                _pulseWidthOffset = value;
                _isWaveformDirty = true;
            }
        }
    }

    /// <summary>
    /// Mischt Dreieck, Sägezahn und Puls gleichzeitig (wie die Wellenschalter von Prophet und Juno) statt der
    /// stufenlosen Formreihe. Danach gilt <see cref="Shape"/> nicht mehr; <see cref="PulseWidthOffset"/> verschiebt
    /// weiter die Pulsbreite.
    /// </summary>
    /// <param name="triangle">Pegel des Dreiecks 0 … 1.</param>
    /// <param name="saw">Pegel des Sägezahns 0 … 1.</param>
    /// <param name="pulse">Pegel des Pulses 0 … 1.</param>
    /// <param name="pulseWidth">Pulsbreite 0,04 … 0,96 (0,5 = Rechteck).</param>
    public void SetMix(double triangle, double saw, double pulse, double pulseWidth)
    {
        if (!_isMixed || triangle != _mixTriangle || saw != _mixSaw || pulse != _mixPulse || pulseWidth != _mixPulseWidth)
        {
            _isMixed = true;
            _mixTriangle = Math.Max(0.0, triangle);
            _mixSaw = Math.Max(0.0, saw);
            _mixPulse = Math.Max(0.0, pulse);
            _mixPulseWidth = pulseWidth;
            _isWaveformDirty = true;
        }
    }

    /// <summary>
    /// Puls im gemischten Betrieb umgekehrt zum Sägezahn (Juno: Komparator am Sägezahn). Allein klingt er gleich,
    /// zusammen mit dem Sägezahn werden die ungeraden Obertöne stärker.
    /// </summary>
    public bool IsPulseInverted
    {
        get => _isPulseInverted;
        set
        {
            if (value != _isPulseInverted)
            {
                _isPulseInverted = value;
                _isWaveformDirty = true;
            }
        }
    }

    /// <summary>
    /// Puls der Formreihe gleichphasig zum Sägezahn (AF Mono): Der Grundton des Pulses verstärkt den des Sägezahns,
    /// statt ihn auszulöschen – zwischen Sägezahn und Rechteck (Form 2 … 3) und wenn zwei Oszillatoren Sägezahn und
    /// Rechteck spielen. Allein klingt der Puls gleich.
    /// </summary>
    public bool IsPulseAlignedWithSaw
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                _isWaveformDirty = true;
            }
        }
    }

    /// <summary>Reiner Sinus statt der Formreihe (für alte Presets).</summary>
    public bool IsSine { get; set; }

    /// <summary>Aktuelle Phase 0 bis 1.</summary>
    public double Phase => _phase;

    /// <summary>
    /// Zeitpunkt des letzten Phasenüberlaufs innerhalb des letzten Schritts (0 &lt; t ≤ 1 Samples nach dem
    /// vorherigen Sample) oder −1 ohne Überlauf. Dient als Sync-Signal für einen anderen Oszillator.
    /// </summary>
    public double LastWrapTime { get; private set; } = -1.0;

    /// <summary>Setzt Phase und Verzögerung zurück.</summary>
    public void Reset(double startPhase = 0.0)
    {
        _phase = startPhase - Math.Floor(startPhase);
        _olderOutput = 0.0;
        _pendingOutput = 0.0;
        _nextCorrection = 0.0;
        LastWrapTime = -1.0;
    }

    /// <summary>
    /// Rechnet ein Sample weiter und liefert das (um ein Sample verzögerte) bandbegrenzte Signal etwa im Bereich ±1.
    /// </summary>
    /// <param name="phaseIncrement">Frequenz / Abtastrate (wird auf 0 … 0,45 begrenzt).</param>
    /// <param name="syncTime">Zeitpunkt (0 &lt; t ≤ 1) eines Sync-Neustarts in diesem Schritt, sonst negativ.</param>
    public double Next(double phaseIncrement, double syncTime = -1.0)
    {
        if (_isWaveformDirty)
        {
            UpdateWeights();
        }

        double increment = Math.Clamp(double.IsFinite(phaseIncrement) ? phaseIncrement : 0.0, 0.0, MaximumPhaseIncrement);
        double currentCorrection = _nextCorrection;
        _nextCorrection = 0.0;
        double startPhase = _phase;
        LastWrapTime = -1.0;

        if (syncTime > 0.0 && syncTime <= 1.0 && increment > 0.0)
        {
            double phaseAtSync = startPhase + (syncTime * increment);
            AddEvents(startPhase, phaseAtSync, 0.0, increment, ref currentCorrection);
            double wrappedAtSync = phaseAtSync - Math.Floor(phaseAtSync);
            if (!IsSine)
            {
                double jump = ValueAt(0.0) - ValueAt(wrappedAtSync);
                double slopeChange = (SlopeAt(0.0) - SlopeAt(wrappedAtSync)) * increment;
                AddCorrection(syncTime, jump, slopeChange, ref currentCorrection);
            }

            double remaining = (1.0 - syncTime) * increment;
            AddEvents(0.0, remaining, syncTime, increment, ref currentCorrection);
            _phase = remaining;
            LastWrapTime = syncTime;
        }
        else
        {
            double endPhase = startPhase + increment;
            if (increment > 0.0)
            {
                AddEvents(startPhase, endPhase, 0.0, increment, ref currentCorrection);
            }

            if (endPhase >= 1.0)
            {
                LastWrapTime = increment > 0.0 ? (1.0 - startPhase) / increment : 1.0;
                endPhase -= 1.0;
            }

            _phase = endPhase;
        }

        double output = _olderOutput;
        _olderOutput = _pendingOutput;
        _pendingOutput = (IsSine ? Math.Sin(2.0 * Math.PI * _phase) : ValueAt(_phase)) + currentCorrection;
        return output;
    }

    // Alle Sprünge und Knicke zwischen zwei Phasen (Phase darf über 1 hinauslaufen). startTime = Zeit des
    // Segmentanfangs in Samples nach dem vorherigen Sample.
    private void AddEvents(double startPhase, double endPhase, double startTime, double increment, ref double currentCorrection)
    {
        if (IsSine || endPhase <= startPhase)
        {
            return;
        }

        // Ereignisse der Wellenform: Phase 0 (Sprung von Sägezahn und Puls, Knick des Dreiecks), 0,5 (Knick) und
        // die Pulsbreite (fallende Flanke). Jedes kann vor oder nach dem Überlauf liegen.
        for (int cycle = 0; cycle < 2; cycle++)
        {
            double wrapPoint = cycle + 0.0;
            if (wrapPoint > startPhase && wrapPoint <= endPhase)
            {
                double jump = (_sawWeight * -2.0) + (_pulseWeight * 2.0);
                double slopeChange = _triangleWeight * 8.0 * increment;
                AddCorrection(startTime + ((wrapPoint - startPhase) / increment), jump, slopeChange, ref currentCorrection);
            }

            double halfPoint = cycle + 0.5;
            if (_triangleWeight > 0.0 && halfPoint > startPhase && halfPoint <= endPhase)
            {
                AddCorrection(startTime + ((halfPoint - startPhase) / increment), 0.0, _triangleWeight * -8.0 * increment, ref currentCorrection);
            }

            double edgePoint = cycle + _pulseWidth;
            if (_pulseWeight != 0.0 && edgePoint > startPhase && edgePoint <= endPhase)
            {
                AddCorrection(startTime + ((edgePoint - startPhase) / increment), _pulseWeight * -2.0, 0.0, ref currentCorrection);
            }
        }
    }

    // eventTime = Zeitpunkt des Ereignisses nach dem vorherigen Sample (0 … 1). Betroffen sind die vier Samples um das
    // Ereignis: zwei zurückgehaltene, das neue (currentCorrection) und das übernächste. slopeChange = Steigungsänderung
    // pro Sample.
    private void AddCorrection(double eventTime, double jump, double slopeChange, ref double currentCorrection)
    {
        double time = Math.Clamp(eventTime, 0.0, 1.0);
        _olderOutput += (jump * StepResidual(-1.0 - time)) + (slopeChange * RampResidual(-1.0 - time));
        _pendingOutput += (jump * StepResidual(-time)) + (slopeChange * RampResidual(-time));
        currentCorrection += (jump * StepResidual(1.0 - time)) + (slopeChange * RampResidual(1.0 - time));
        _nextCorrection += (jump * StepResidual(2.0 - time)) + (slopeChange * RampResidual(2.0 - time));
    }

    // Restfehler eines Einheitssprungs: integrierter kubischer B-Spline minus idealer Sprung, τ in Samples (−2 … 2).
    private static double StepResidual(double tau)
    {
        if (tau <= -2.0 || tau >= 2.0)
        {
            return 0.0;
        }

        if (tau < -1.0)
        {
            double distance = 2.0 + tau;
            double squared = distance * distance;
            return squared * squared / 24.0;
        }

        double tauSquared = tau * tau;
        double tauCubed = tauSquared * tau;
        double tauFourth = tauSquared * tauSquared;
        if (tau < 0.0)
        {
            return 0.5 + (2.0 * tau / 3.0) - (tauCubed / 3.0) - (tauFourth / 8.0);
        }

        if (tau < 1.0)
        {
            return -0.5 + (2.0 * tau / 3.0) - (tauCubed / 3.0) + (tauFourth / 8.0);
        }

        double remaining = 2.0 - tau;
        double remainingSquared = remaining * remaining;
        return -remainingSquared * remainingSquared / 24.0;
    }

    // Restfehler eines Einheitsknicks (Steigung +1 pro Sample): Integral von StepResidual.
    private static double RampResidual(double tau)
    {
        if (tau <= -2.0 || tau >= 2.0)
        {
            return 0.0;
        }

        if (tau < -1.0)
        {
            double distance = 2.0 + tau;
            double squared = distance * distance;
            return squared * squared * distance / 120.0;
        }

        double tauSquared = tau * tau;
        double tauFourth = tauSquared * tauSquared;
        double tauFifth = tauFourth * tau;
        if (tau < 0.0)
        {
            return (7.0 / 30.0) + (tau / 2.0) + (tauSquared / 3.0) - (tauFourth / 12.0) - (tauFifth / 40.0);
        }

        if (tau < 1.0)
        {
            return (7.0 / 30.0) - (tau / 2.0) + (tauSquared / 3.0) - (tauFourth / 12.0) + (tauFifth / 40.0);
        }

        double remaining = 2.0 - tau;
        double remainingSquared = remaining * remaining;
        return remainingSquared * remainingSquared * remaining / 120.0;
    }

    private double ValueAt(double phase)
    {
        double value = 0.0;
        if (_triangleWeight > 0.0)
        {
            value += _triangleWeight * (phase < 0.5 ? (4.0 * phase) - 1.0 : 3.0 - (4.0 * phase));
        }

        if (_sawWeight > 0.0)
        {
            value += _sawWeight * ((2.0 * phase) - 1.0);
        }

        if (_pulseWeight != 0.0)
        {
            value += _pulseWeight * ((phase < _pulseWidth ? 1.0 : -1.0) - _pulseOffset);
        }

        return value;
    }

    private double SlopeAt(double phase) => (_triangleWeight * (phase < 0.5 ? 4.0 : -4.0)) + (_sawWeight * 2.0);

    private void UpdateWeights()
    {
        double shape = _shape;
        double basePulseWidth = 0.5;
        if (_isMixed)
        {
            _triangleWeight = _mixTriangle;
            _sawWeight = _mixSaw;
            _pulseWeight = IsPulseInverted ? -_mixPulse : _mixPulse;
            basePulseWidth = _mixPulseWidth;
        }
        else if (shape <= 2.0)
        {
            _sawWeight = shape / 2.0;
            _triangleWeight = 1.0 - _sawWeight;
            _pulseWeight = 0.0;
        }
        else if (shape <= 3.0)
        {
            _pulseWeight = shape - 2.0;
            _sawWeight = 1.0 - _pulseWeight;
            _triangleWeight = 0.0;
        }
        else
        {
            _triangleWeight = 0.0;
            _sawWeight = 0.0;
            _pulseWeight = 1.0;
            basePulseWidth = 0.5 - (0.42 * (shape - 3.0));
        }

        if (!_isMixed && IsPulseAlignedWithSaw)
        {
            // Erst tief, dann hoch: Grundton in Phase mit dem steigenden Sägezahn.
            _pulseWeight = -_pulseWeight;
        }

        _pulseWidth = Math.Clamp(basePulseWidth + _pulseWidthOffset, 0.04, 0.96);

        // Ohne Gleichanteil: ein schmaler Puls bleibt um null zentriert und lässt dem Mixer Reserve.
        _pulseOffset = (2.0 * _pulseWidth) - 1.0;
        _isWaveformDirty = false;
    }
}
