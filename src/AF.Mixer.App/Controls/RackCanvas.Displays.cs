using System.Globalization;
using System.Windows;
using System.Windows.Media;
using AF.Mixer.Dsp.Instruments.Rack;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// LCD-Anzeigen der Module (grün auf dunkel) und das Oszilloskop. Oben links steht der zuletzt bewegte Regler (zwei
/// Sekunden lang), sonst der wichtigste Wert; die Bilder folgen der Modulation aus der Engine.
/// </summary>
public sealed partial class RackCanvas
{
    private static readonly Brush LcdBrush = frozen("#0c1714");
    private static readonly Pen LcdPen = frozenPen("#050807", 1.0);
    private static readonly Brush InkBrush = frozen("#6fd39a");
    private static readonly Brush InkDimBrush = frozen("#2a5a44");
    private static readonly Pen InkPen = frozenPen("#6fd39a", 1.6, PenLineCap.Round);
    private static readonly Pen InkThinPen = frozenPen("#6fd39a", 1.2, PenLineCap.Round);
    private static readonly Brush ScopeBrush = frozen("#0c1512");
    private static readonly Pen ScopeGridPen = frozenPen("#1d2b25", 1.0);
    private static readonly Pen ScopeTracePen = frozenPen("#6fd39a", 1.5, PenLineCap.Round);
    private static readonly string[] NoteNames = ["C", "C♯", "D", "D♯", "E", "F", "F♯", "G", "G♯", "A", "A♯", "B"];

    private readonly float[] _scopeBuffer = new float[RackScopeProcessor.BufferLength];

    // Ein LCD mit Beschriftung und Bild.
    private void drawLcd(DrawingContext drawingContext, Rect lcd, RackEditorViewModel editor, RackModuleState module, RackModuleDescriptor descriptor, RackModuleProcessor? processor)
    {
        drawingContext.DrawRoundedRectangle(LcdBrush, LcdPen, lcd, 3, 3);
        CultureInfo culture = editor.Culture;
        double value(string name)
        {
            int index = descriptor.FindParameter(name);
            return index < 0 ? 0.0 : editor.ParameterValue(module, descriptor.Parameters[index]);
        }

        string label = string.Empty;
        Rect graph = new(lcd.X + 5.0, lcd.Y + 18.0, lcd.Width - 10.0, lcd.Height - 23.0);
        drawingContext.PushClip(new RectangleGeometry(lcd));
        switch (descriptor.Display)
        {
            case RackDisplayKind.Midi:
                RackMidiProcessor? midi = processor as RackMidiProcessor;
                int note = midi?.CurrentNote ?? -1;
                drawCentered(drawingContext, note < 0 ? "—" : noteName(note) + " " + ((int)Math.Round((midi?.CurrentVelocity ?? 0.0) * 127.0)).ToString(culture), 18.0, MonoFace, InkBrush, new Point(lcd.X + (lcd.Width / 2.0), lcd.Y + (lcd.Height / 2.0)));
                break;
            case RackDisplayKind.Oscillator:
                double frequency = (processor as RackVcoProcessor)?.CurrentFrequencyHz ?? 0.0;
                label = frequency > 0.0 ? frequencyName(frequency, culture) : value("octave").ToString("+0;−0;0", culture) + " Okt";
                drawOscillatorWaves(drawingContext, graph, editor, module, value("pulseWidth"));
                break;
            case RackDisplayKind.Filter:
                RackFilterProcessor? filter = processor as RackFilterProcessor;
                double cutoff = filter?.CurrentCutoffHz ?? value("cutoff");
                double mode = descriptor.FindParameter("mode") >= 0 ? value("mode") : 0.0;
                label = hertz(cutoff, culture);
                drawFilterCurve(drawingContext, graph, cutoff, value("resonance"), mode, descriptor.Type == "ladder");
                break;
            case RackDisplayKind.Envelope:
                label = "ADSR";
                drawEnvelope(drawingContext, graph, value("attack"), value("decay"), value("sustain"), value("release"), (processor as RackEnvelopeProcessor)?.CurrentLevel ?? 0.0);
                break;
            case RackDisplayKind.Function:
                label = value("cycle") >= 0.5 ? "Cycle" : milliseconds(value("rise"), culture);
                double rise = Math.Log10(Math.Max(1.0, value("rise")));
                double share = rise / Math.Max(0.1, rise + Math.Log10(Math.Max(1.0, value("fall"))));
                double level = (processor as RackFunctionProcessor)?.CurrentLevel ?? 0.0;
                drawPolyline(drawingContext, graph, [(0.0, 1.0), (share, 0.0), (1.0, 1.0)]);
                drawingContext.DrawEllipse(InkBrush, null, new Point(graph.Right - 4.0, graph.Bottom - (level * graph.Height)), 2.5, 2.5);
                break;
            case RackDisplayKind.Lfo:
                bool isSynced = value("sync") >= 0.5;
                RackParameterDescriptor rate = descriptor.Parameters[descriptor.FindParameter("rate")];
                label = isSynced ? RackLfoProcessor.SyncedLabels[RackLfoProcessor.SyncedIndex(rate, value("rate"))] : hertz(value("rate"), culture);
                List<(double, double)> sine = [];
                for (int step = 0; step <= 40; step++)
                {
                    sine.Add((step / 40.0, 0.5 - (Math.Sin(step / 40.0 * 4.0 * Math.PI) * 0.45)));
                }

                drawPolyline(drawingContext, graph, sine);
                double phase = (processor as RackLfoProcessor)?.CurrentPhase ?? 0.0;
                drawingContext.DrawEllipse(InkBrush, null, new Point(graph.X + (phase * graph.Width / 2.0), graph.Y + ((0.5 - (Math.Sin(phase * 2.0 * Math.PI) * 0.45)) * graph.Height)), 2.5, 2.5);
                break;
            case RackDisplayKind.Mixer:
                RackMixerProcessor? mixer = processor as RackMixerProcessor;
                label = string.Empty;
                for (int channel = 0; channel < 4; channel++)
                {
                    double height = Math.Clamp((mixer?.InputPeak(channel) ?? 0.0) / 10.0, 0.0, 1.0) * (lcd.Height - 8.0);
                    double width = (lcd.Width - 20.0) / 4.0;
                    drawingContext.DrawRectangle(InkDimBrush, null, new Rect(lcd.X + 4.0 + (channel * (width + 4.0)), lcd.Y + 4.0, width, lcd.Height - 8.0));
                    drawingContext.DrawRectangle(InkBrush, null, new Rect(lcd.X + 4.0 + (channel * (width + 4.0)), lcd.Bottom - 4.0 - height, width, height));
                }

                break;
            case RackDisplayKind.Quantizer:
                int mask = RackQuantizerProcessor.ScaleMasks[Math.Clamp((int)value("scale"), 0, RackQuantizerProcessor.ScaleMasks.Length - 1)];
                int root = (int)value("root");
                int current = (processor as RackQuantizerProcessor)?.CurrentSemitone ?? -1;
                label = descriptor.Parameters[descriptor.FindParameter("root")].FormatValue(root, culture) + " " + descriptor.Parameters[descriptor.FindParameter("scale")].FormatValue(value("scale"), culture);
                double cell = graph.Width / 12.0;
                for (int semitone = 0; semitone < 12; semitone++)
                {
                    bool isInScale = (mask & (1 << ((semitone - root + 12) % 12))) != 0;
                    Brush brush = semitone == current ? WhiteBrush : isInScale ? InkBrush : InkDimBrush;
                    drawingContext.DrawRectangle(brush, null, new Rect(graph.X + (semitone * cell) + 0.5, graph.Y + 4.0, cell - 1.0, graph.Height - 6.0));
                }

                break;
            case RackDisplayKind.Clock:
                double tempo = (processor as RackClockProcessor)?.Tempo ?? 120.0;
                drawCentered(drawingContext, tempo.ToString("0", culture), 20.0, MonoFace, InkBrush, new Point(lcd.X + (lcd.Width / 2.0), lcd.Y + (lcd.Height / 2.0)));
                break;
            case RackDisplayKind.Sequencer:
                int currentStep = (processor as RackSequencerProcessor)?.CurrentStep ?? -1;
                double barWidth = graph.Width / RackSequencerProcessor.StepCount;
                for (int step = 0; step < RackSequencerProcessor.StepCount; step++)
                {
                    double semitones = value("step" + (step + 1).ToString(CultureInfo.InvariantCulture));
                    double height = Math.Max(2.0, (semitones + 12.0) / 36.0 * graph.Height);
                    drawingContext.DrawRectangle(step == currentStep ? WhiteBrush : InkBrush, null, new Rect(graph.X + (step * barWidth) + 1.0, graph.Bottom - height, barWidth - 2.0, height));
                }

                label = currentStep < 0 ? string.Empty
                    : string.Format(culture, editor.Text("Rack_StepDisplay"), currentStep + 1, value("step" + (currentStep + 1).ToString(CultureInfo.InvariantCulture)).ToString("+0;−0;0", culture));
                break;
            case RackDisplayKind.Delay:
                double time = (processor as RackDelayProcessor)?.CurrentTimeMilliseconds ?? value("time");
                bool isDelaySynced = value("sync") >= 0.5;
                RackParameterDescriptor timeParameter = descriptor.Parameters[descriptor.FindParameter("time")];
                label = isDelaySynced ? RackDelayProcessor.SyncedLabels[RackDelayProcessor.SyncedIndex(timeParameter, value("time"))] : milliseconds(time, culture);
                double feedback = value("feedback");
                double tap = 1.0;
                for (int echo = 0; echo < 6 && tap > 0.05; echo++)
                {
                    double x = graph.X + 4.0 + (echo * (graph.Width - 8.0) / 5.0);
                    drawingContext.DrawLine(InkPen, new Point(x, graph.Bottom), new Point(x, graph.Bottom - (tap * graph.Height)));
                    tap *= Math.Max(0.05, feedback);
                }

                break;
            case RackDisplayKind.Wavefolder:
                double fold = value("fold");
                double symmetry = value("symmetry");
                label = (fold * 100.0).ToString("0", culture) + " %";
                List<(double, double)> transfer = [];
                for (int step = 0; step <= 40; step++)
                {
                    double input = (step / 20.0) - 1.0;
                    transfer.Add((step / 40.0, 0.5 - (RackWavefolderProcessor.Transfer(input, fold, symmetry) * 0.45)));
                }

                drawPolyline(drawingContext, graph, transfer);
                break;
        }

        if (_lastMoved.TryGetValue(module.Id, out (string Text, long Tick) moved) && Environment.TickCount64 - moved.Tick < 2_000)
        {
            label = moved.Text;
        }

        if (label.Length > 0)
        {
            drawingContext.DrawText(formatted(label, 11.5, MonoFace, InkBrush), new Point(lcd.X + 5.0, lcd.Y + 2.0));
        }

        drawingContext.Pop();
    }

    // Die Wellen, die am VCO ausgeleitet werden, übereinander in der Farbe ihres Kabels (ohne Kabel: nichts).
    private static void drawOscillatorWaves(DrawingContext drawingContext, Rect area, RackEditorViewModel editor, RackModuleState module, double pulseWidth)
    {
        HashSet<string> drawn = [];
        foreach (RackCable cable in editor.Patch.Cables)
        {
            if (cable.FromModule != module.Id || !drawn.Add(cable.FromPort))
            {
                continue;
            }

            List<(double, double)> points = [];
            double rise = 1.0 - Math.Clamp(pulseWidth, 0.05, 0.95);
            for (int step = 0; step <= 80; step++)
            {
                double x = step / 80.0;
                double phase = (x * 2.0) - Math.Floor(x * 2.0);
                double level = cable.FromPort switch
                {
                    "sine" => Math.Sin(2.0 * Math.PI * phase),
                    "triangle" => 1.0 - (4.0 * Math.Abs(((phase + 0.25) - Math.Floor(phase + 0.25)) - 0.5)),
                    "saw" => (2.0 * phase) - 1.0,
                    _ => phase < rise ? -1.0 : 1.0,
                };
                points.Add((x, 0.5 - (level * 0.42)));
            }

            Pen pen = new(CableBrushes[Math.Clamp(cable.Color, 0, CableBrushes.Length - 1)], 1.6) { LineJoin = PenLineJoin.Round };
            pen.Freeze();
            drawPolyline(drawingContext, area, points, pen);
        }
    }

    // Linienzug in einem Bereich (x, y jeweils 0 bis 1, y nach unten).
    private static void drawPolyline(DrawingContext drawingContext, Rect area, IReadOnlyList<(double X, double Y)> points, Pen? pen = null)
    {
        if (points.Count < 2)
        {
            return;
        }

        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(new Point(area.X + (points[0].X * area.Width), area.Y + (points[0].Y * area.Height)), isFilled: false, isClosed: false);
            context.PolyLineTo([.. points.Skip(1).Select(point => new Point(area.X + (point.X * area.Width), area.Y + (point.Y * area.Height)))], isStroked: true, isSmoothJoin: true);
        }

        geometry.Freeze();
        drawingContext.DrawGeometry(null, pen ?? InkThinPen, geometry);
    }

    // Frequenzgang eines Filters (Näherung: Tiefpass 4. bzw. Multimode 2. Ordnung mit Resonanzspitze), 20 Hz bis 20 kHz.
    private static void drawFilterCurve(DrawingContext drawingContext, Rect area, double cutoff, double resonance, double mode, bool isLadder)
    {
        List<(double, double)> points = [];
        double quality = 0.6 + (resonance * 6.0);
        int shape = (int)Math.Round(mode);
        for (int step = 0; step <= 48; step++)
        {
            double frequency = 20.0 * Math.Pow(1_000.0, step / 48.0);
            double ratio = frequency / Math.Max(10.0, cutoff);
            double denominator = Math.Sqrt(Math.Pow(1.0 - (ratio * ratio), 2.0) + Math.Pow(ratio / quality, 2.0));
            double magnitude = shape switch
            {
                1 => ratio / quality / denominator,
                2 => ratio * ratio / denominator,
                3 => Math.Abs(1.0 - (ratio * ratio)) / denominator,
                _ => 1.0 / denominator,
            };
            if (isLadder)
            {
                magnitude = Math.Pow(1.0 / denominator, 2.0) * (1.0 + resonance);
            }

            double decibels = Math.Clamp(20.0 * Math.Log10(Math.Max(1e-6, magnitude)), -36.0, 12.0);
            points.Add((step / 48.0, (12.0 - decibels) / 48.0));
        }

        drawPolyline(drawingContext, area, points);
    }

    // Hüllkurve: Zeiten logarithmisch, Halten fest, laufender Punkt rechts am Rand.
    private static void drawEnvelope(DrawingContext drawingContext, Rect area, double attack, double decay, double sustain, double release, double level)
    {
        double attackWidth = Math.Log10(Math.Max(1.0, attack) + 1.0);
        double decayWidth = Math.Log10(Math.Max(1.0, decay) + 1.0);
        double releaseWidth = Math.Log10(Math.Max(1.0, release) + 1.0);
        double total = attackWidth + decayWidth + releaseWidth + 2.0;
        double a = attackWidth / total;
        double d = a + (decayWidth / total);
        double s = d + (2.0 / total);
        drawPolyline(drawingContext, area, [(0.0, 1.0), (a, 0.0), (d, 1.0 - sustain), (s, 1.0 - sustain), (1.0, 1.0)]);
        drawingContext.DrawEllipse(InkBrush, null, new Point(area.Right - 3.0, area.Bottom - (Math.Clamp(level, 0.0, 1.0) * area.Height)), 2.5, 2.5);
    }

    // Oszilloskop: Spur aus dem Ringpuffer, Triggerung, Anzeige von Spitzenspannung und Note.
    private void drawScope(DrawingContext drawingContext, Rect screen, RackModuleState module, RackModuleDescriptor descriptor, RackScopeProcessor? scope, CultureInfo culture, bool isLarge)
    {
        drawingContext.DrawRoundedRectangle(ScopeBrush, KnobPen, screen, 3, 3);
        drawingContext.DrawLine(ScopeGridPen, new Point(screen.X, screen.Y + (screen.Height / 2.0)), new Point(screen.Right, screen.Y + (screen.Height / 2.0)));
        double timeMilliseconds = module.GetParameter("time", 20.0);
        double heightVolts = Math.Max(0.5, module.GetParameter("height", 6.0));
        int trigger = (int)module.GetParameter("trigger", 0.0);
        if (scope is not null && scope.WriteCount > 0)
        {
            int visible = Math.Clamp((int)(timeMilliseconds * 0.001 * scope.BufferSampleRate), 16, RackScopeProcessor.BufferLength / 2);
            int search = trigger == 2 ? 0 : Math.Min(visible, RackScopeProcessor.BufferLength / 2);
            int count = scope.CopyRecent(_scopeBuffer.AsSpan(0, visible + search));
            int start = Math.Max(0, count - visible);
            if (trigger != 2)
            {
                // Steigender Nulldurchgang im älteren Teil, damit das Bild steht (Auto: ohne Flanke frei laufend).
                for (int index = Math.Max(1, count - visible - search); index < count - visible; index++)
                {
                    if (_scopeBuffer[index - 1] <= 0f && _scopeBuffer[index] > 0f)
                    {
                        start = index;
                        break;
                    }
                }
            }

            int points = Math.Min(visible, count - start);
            if (points > 1)
            {
                int stride = Math.Max(1, points / (int)Math.Max(64.0, screen.Width * 2.0));
                StreamGeometry geometry = new();
                using (StreamGeometryContext context = geometry.Open())
                {
                    bool isFirst = true;
                    for (int index = 0; index < points; index += stride)
                    {
                        double sample = _scopeBuffer[start + index];
                        Point point = new(screen.X + (index / (double)visible * screen.Width), screen.Y + (screen.Height / 2.0) - (Math.Clamp(sample / heightVolts, -1.0, 1.0) * (screen.Height / 2.0 - 2.0)));
                        if (isFirst)
                        {
                            context.BeginFigure(point, isFilled: false, isClosed: false);
                            isFirst = false;
                        }
                        else
                        {
                            context.LineTo(point, isStroked: true, isSmoothJoin: false);
                        }
                    }
                }

                geometry.Freeze();
                drawingContext.PushClip(new RectangleGeometry(screen));
                drawingContext.DrawGeometry(null, ScopeTracePen, geometry);
                drawingContext.Pop();
            }
        }

        string readout = "±" + (scope?.PeakVolts ?? 0.0).ToString("0.0", culture) + " V";
        double frequency = scope?.FrequencyHz ?? 0.0;
        if (frequency > 20.0)
        {
            readout += " · " + frequencyName(frequency, culture);
        }

        drawCentered(drawingContext, readout, isLarge ? 13.0 : 11.5, MonoFace, InkBrush, new Point(screen.X + (screen.Width / 2.0), screen.Bottom + 14.0));
        _ = descriptor;
    }

    // Vergrößertes Oszilloskop (Doppelklick) über der Mitte des Racks; ein Klick schließt es.
    private void drawEnlargedScope(DrawingContext drawingContext, RackEditorViewModel editor)
    {
        if (_enlargedScopeId == 0 || editor.Patch.FindModule(_enlargedScopeId) is not { } module || RackModuleCatalog.Find(module.Type) is not { } descriptor)
        {
            return;
        }

        double width = Math.Min(720.0, RackWidth - 80.0);
        Rect frame = new((RackWidth - width) / 2.0, RailHeight + 20.0, width, 340.0);
        drawingContext.DrawRoundedRectangle(HintBackground, HintPen, frame, 8, 8);
        Rect screen = new(frame.X + 16.0, frame.Y + 16.0, frame.Width - 32.0, frame.Height - 56.0);
        drawScope(drawingContext, screen, module, descriptor, editor.Live?.FindProcessor(module.Id) as RackScopeProcessor, editor.Culture, isLarge: true);
    }

    // Notenname einer MIDI-Note („A2“).
    private static string noteName(int noteNumber) => NoteNames[noteNumber % 12] + ((noteNumber / 12) - 1).ToString(CultureInfo.InvariantCulture);

    // Frequenz als Note mit Cent („A2 +4ct“).
    private static string frequencyName(double frequency, CultureInfo culture)
    {
        double note = 69.0 + (12.0 * Math.Log2(frequency / 440.0));
        int nearest = (int)Math.Round(note);
        if (nearest is < 0 or > 127)
        {
            return hertz(frequency, culture);
        }

        int cents = (int)Math.Round((note - nearest) * 100.0);
        return noteName(nearest) + (cents == 0 ? string.Empty : " " + cents.ToString("+0;−0", culture) + "ct");
    }

    // Frequenz als Text.
    private static string hertz(double frequency, CultureInfo culture) => frequency >= 1_000.0
        ? (frequency / 1_000.0).ToString("0.0#", culture) + " kHz"
        : frequency.ToString(frequency < 10.0 ? "0.00" : "0", culture) + " Hz";

    // Zeit als Text.
    private static string milliseconds(double value, CultureInfo culture) => value >= 1_000.0
        ? (value / 1_000.0).ToString("0.0#", culture) + " s"
        : value.ToString(value < 10.0 ? "0.0" : "0", culture) + " ms";
}
