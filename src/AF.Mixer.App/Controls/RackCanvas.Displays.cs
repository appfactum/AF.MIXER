using System.Globalization;
using System.Windows;
using System.Windows.Media;
using AF.Mixer.Dsp.Instruments.Rack;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// LCD-Anzeigen der Module und das Oszilloskop in den Farben der Displays der Instrumente (Akzentfarbe auf der
/// Display-Fläche, im hellen Design „Papier“). Oben links steht der zuletzt bewegte Regler (zwei
/// Sekunden lang), sonst der wichtigste Wert; die Bilder folgen der Modulation aus der Engine.
/// </summary>
public sealed partial class RackCanvas
{
    private static readonly string[] NoteNames = ["C", "C♯", "D", "D♯", "E", "F", "F♯", "G", "G♯", "A", "A♯", "B"];

    private readonly float[] _scopeBuffer = new float[RackScopeProcessor.BufferLength];

    // Ein LCD mit Beschriftung und Bild.
    private void drawLcd(DrawingContext drawingContext, Rect lcd, RackEditorViewModel editor, RackModuleState module, RackModuleDescriptor descriptor, RackModuleProcessor? processor)
    {
        drawingContext.DrawRoundedRectangle(DisplayBackground, null, lcd, 3, 3);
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
                drawCentered(drawingContext, note < 0 ? "—" : noteName(note) + " " + ((int)Math.Round((midi?.CurrentVelocity ?? 0.0) * 127.0)).ToString(culture), 18.0, MonoFace, DisplayInk, new Point(lcd.X + (lcd.Width / 2.0), lcd.Y + (lcd.Height / 2.0)));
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
                drawingContext.DrawEllipse(DisplayInk, null, new Point(graph.Right - 4.0, graph.Bottom - (level * graph.Height)), 2.5, 2.5);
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
                drawingContext.DrawEllipse(DisplayInk, null, new Point(graph.X + (phase * graph.Width / 2.0), graph.Y + ((0.5 - (Math.Sin(phase * 2.0 * Math.PI) * 0.45)) * graph.Height)), 2.5, 2.5);
                break;
            case RackDisplayKind.Mixer:
                RackMixerProcessor? mixer = processor as RackMixerProcessor;
                label = string.Empty;
                for (int channel = 0; channel < 4; channel++)
                {
                    double height = Math.Clamp((mixer?.InputPeak(channel) ?? 0.0) / 10.0, 0.0, 1.0) * (lcd.Height - 8.0);
                    double width = (lcd.Width - 20.0) / 4.0;
                    drawingContext.DrawRectangle(DisplayGrid, null, new Rect(lcd.X + 4.0 + (channel * (width + 4.0)), lcd.Y + 4.0, width, lcd.Height - 8.0));
                    drawingContext.DrawRectangle(DisplayFill, null, new Rect(lcd.X + 4.0 + (channel * (width + 4.0)), lcd.Bottom - 4.0 - height, width, height));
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
                    Brush brush = semitone == current ? DisplayText : isInScale ? DisplayInk : DisplayGrid;
                    drawingContext.DrawRectangle(brush, null, new Rect(graph.X + (semitone * cell) + 0.5, graph.Y + 4.0, cell - 1.0, graph.Height - 6.0));
                }

                break;
            case RackDisplayKind.Clock:
                double tempo = (processor as RackClockProcessor)?.Tempo ?? 120.0;
                drawCentered(drawingContext, tempo.ToString("0", culture), 20.0, MonoFace, DisplayInk, new Point(lcd.X + (lcd.Width / 2.0), lcd.Y + (lcd.Height / 2.0)));
                break;
            case RackDisplayKind.Sequencer:
                int currentStep = (processor as RackSequencerProcessor)?.CurrentStep ?? -1;
                double barWidth = graph.Width / RackSequencerProcessor.StepCount;
                for (int step = 0; step < RackSequencerProcessor.StepCount; step++)
                {
                    double semitones = value("step" + (step + 1).ToString(CultureInfo.InvariantCulture));
                    double height = Math.Max(2.0, (semitones + 12.0) / 36.0 * graph.Height);
                    drawingContext.DrawRectangle(step == currentStep ? DisplayText : DisplayFill, null, new Rect(graph.X + (step * barWidth) + 1.0, graph.Bottom - height, barWidth - 2.0, height));
                }

                label = currentStep < 0 ? string.Empty
                    : string.Format(culture, editor.Text("Rack_StepDisplay"), currentStep + 1, value("step" + (currentStep + 1).ToString(CultureInfo.InvariantCulture)).ToString("+0;−0;0", culture));
                break;
            case RackDisplayKind.Compressor:
                label = drawCompressor(drawingContext, graph, processor as RackCompressorProcessor, value, culture);
                break;
            case RackDisplayKind.Matrix:
                label = drawMatrix(drawingContext, graph, editor, module, descriptor, processor as RackMatrixSequencerProcessor, value);
                break;
            case RackDisplayKind.Voice:
                label = drawVoice(drawingContext, graph, editor, processor as RackVoiceProcessor);
                break;
            case RackDisplayKind.Vocoder:
                label = drawVocoder(drawingContext, graph, processor as RackVocoderProcessor, value("formant"), culture);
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
                    drawingContext.DrawLine(penOf(DisplayInk, 1.6), new Point(x, graph.Bottom), new Point(x, graph.Bottom - (tap * graph.Height)));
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

        if (_lastMoved.TryGetValue(module.Id, out (string Text, long Tick) moved) && global::AF.Mixer.ViewModels.Film.FilmClock.Now - moved.Tick < 2_000)
        {
            label = moved.Text;
        }

        if (label.Length > 0)
        {
            drawingContext.DrawText(formatted(label, 11.5, MonoFace, DisplayInk), new Point(lcd.X + 5.0, lcd.Y + 2.0));
        }

        drawingContext.Pop();
    }

    // Kompressor: Kennlinie (Eingang −40 bis +20 dBV waagrecht, Ausgang senkrecht) mit dem aktuellen Pegel als Punkt,
    // rechts ein Balken der Pegelreduktion (0 bis 24 dB, von oben). Liefert die Beschriftung.
    private string drawCompressor(DrawingContext drawingContext, Rect graph, RackCompressorProcessor? compressor, Func<string, double> value, CultureInfo culture)
    {
        const double MinimumDecibels = -40.0;
        const double MaximumDecibels = 20.0;
        const double MeterWidth = 8.0;
        Rect curve = new(graph.X, graph.Y, graph.Width - MeterWidth - 6.0, graph.Height);
        double slope = RackCompressorProcessor.ReductionSlope(value("ratio"));
        double threshold = value("threshold");
        Pen gridPen = penOf(DisplayGrid, 1.0);
        drawingContext.DrawLine(gridPen, new Point(curve.X, curve.Bottom), new Point(curve.Right, curve.Y));
        double thresholdX = curve.X + ((threshold - MinimumDecibels) / (MaximumDecibels - MinimumDecibels) * curve.Width);
        drawingContext.DrawLine(gridPen, new Point(thresholdX, curve.Y), new Point(thresholdX, curve.Bottom));

        // Kennlinie: Ausgang = Eingang − Reduktion (ohne Gain), auf die Fläche begrenzt.
        List<(double, double)> points = [];
        for (int index = 0; index <= 48; index++)
        {
            double input = MinimumDecibels + ((MaximumDecibels - MinimumDecibels) * index / 48.0);
            double output = input - RackCompressorProcessor.StaticReduction(input, threshold, slope);
            points.Add((index / 48.0, Math.Clamp(1.0 - ((output - MinimumDecibels) / (MaximumDecibels - MinimumDecibels)), 0.0, 1.0)));
        }

        drawPolyline(drawingContext, curve, points);
        double reduction = compressor?.CurrentReductionDecibels ?? 0.0;
        double level = compressor?.CurrentInputDecibels ?? -120.0;
        if (level > MinimumDecibels)
        {
            double output = level - RackCompressorProcessor.StaticReduction(level, threshold, slope);
            Point dot = new(
                curve.X + (Math.Min(1.0, (level - MinimumDecibels) / (MaximumDecibels - MinimumDecibels)) * curve.Width),
                curve.Y + (Math.Clamp(1.0 - ((output - MinimumDecibels) / (MaximumDecibels - MinimumDecibels)), 0.0, 1.0) * curve.Height));
            drawingContext.DrawEllipse(DisplayText, null, dot, 2.5, 2.5);
        }

        Rect meter = new(graph.Right - MeterWidth, graph.Y, MeterWidth, graph.Height);
        drawingContext.DrawRectangle(null, gridPen, meter);
        drawingContext.DrawRectangle(DisplayFill, null, new Rect(meter.X, meter.Y, meter.Width, Math.Min(1.0, reduction / 24.0) * meter.Height));
        return "GR " + (-reduction).ToString("0.0;−0.0;0.0", culture) + " dB";
    }

    // Stimme: gewählte Quelle als Beschriftung, darunter der Pegel als Balken und der gesungene Ton.
    private string drawVoice(DrawingContext drawingContext, Rect graph, RackEditorViewModel editor, RackVoiceProcessor? voice)
    {
        double level = Math.Clamp(voice?.MeterLevel ?? 0.0, 0.0, 1.0);
        Rect bar = new(graph.X, graph.Bottom - 6.0, graph.Width, 5.0);
        drawingContext.DrawRectangle(DisplayGrid, null, bar);
        drawingContext.DrawRectangle(DisplayFill, null, new Rect(bar.X, bar.Y, bar.Width * level, bar.Height));
        float note = voice?.MeterNote ?? float.NaN;
        if (!float.IsNaN(note) && note > 0f && graph.Height > 20.0)
        {
            drawCentered(drawingContext, noteName((int)Math.Round(note)), 11.5, MonoFace, DisplayText, new Point(graph.X + (graph.Width / 2.0), graph.Y + ((graph.Height - 8.0) / 2.0)));
        }

        return editor.VoiceSource?.SourceText ?? string.Empty;
    }

    // Vocoder: ein Balken je Band mit dem Pegel der Stimme.
    private string drawVocoder(DrawingContext drawingContext, Rect graph, RackVocoderProcessor? vocoder, double formant, CultureInfo culture)
    {
        ReadOnlySpan<float> bands = vocoder is null ? [] : vocoder.Core.MeterBands;
        int count = bands.Length;
        if (count == 0)
        {
            drawingContext.DrawRectangle(DisplayGrid, null, new Rect(graph.X, graph.Bottom - 2.0, graph.Width, 2.0));
            return "Formant " + formant.ToString("+0.0;−0.0;0", culture);
        }

        double width = graph.Width / count;
        for (int band = 0; band < count; band++)
        {
            double height = Math.Max(1.5, Math.Clamp(bands[band], 0f, 1f) * graph.Height);
            drawingContext.DrawRectangle(DisplayFill, null, new Rect(graph.X + (band * width) + 0.5, graph.Bottom - height, Math.Max(1.0, width - 1.0), height));
        }

        return count.ToString(culture) + " · Formant " + formant.ToString("+0.0;−0.0;0", culture);
    }

    // Matrix-Sequenzer: vier Reihen zu 16 Zellen (Gate an = Balken in Höhe der Tonhöhe), spielende Reihe hell, bearbeitete
    // Reihe gestrichelt umrandet, Spielkopf als Spalte; Schritte hinter der Länge nur als Rahmen. Liefert die Beschriftung.
    private string drawMatrix(DrawingContext drawingContext, Rect graph, RackEditorViewModel editor, RackModuleState module, RackModuleDescriptor descriptor, RackMatrixSequencerProcessor? matrix, Func<string, double> value)
    {
        CultureInfo culture = editor.Culture;
        int playingRow = matrix?.CurrentRow ?? -1;
        int playingStep = matrix?.CurrentStep ?? -1;
        int editedRow = viewRow(editor, module, descriptor);
        int length = (int)value("length") + 1;
        const double LetterWidth = 13.0;
        double cellWidth = (graph.Width - LetterWidth) / RackMatrixSequencerProcessor.StepCount;
        double rowHeight = graph.Height / RackMatrixSequencerProcessor.RowCount;
        Pen gridPen = penOf(DisplayGrid, 1.0);
        for (int row = 0; row < RackMatrixSequencerProcessor.RowCount; row++)
        {
            string letter = RackMatrixSequencerProcessor.RowLetter(row);
            double top = graph.Y + (row * rowHeight);
            bool isPlaying = row == playingRow;
            drawCentered(drawingContext, letter, 10.0, MonoFace, isPlaying ? DisplayText : DisplayInk, new Point(graph.X + (LetterWidth / 2.0) - 1.0, top + (rowHeight / 2.0)));
            for (int step = 0; step < RackMatrixSequencerProcessor.StepCount; step++)
            {
                string number = (step + 1).ToString(CultureInfo.InvariantCulture);
                Rect cell = new(graph.X + LetterWidth + (step * cellWidth) + 1.0, top + 1.0, Math.Max(1.0, cellWidth - 2.0), Math.Max(1.0, rowHeight - 2.0));
                if (step >= length)
                {
                    drawingContext.DrawRectangle(null, gridPen, cell);
                    continue;
                }

                if (value("gate" + letter + number) < 0.5)
                {
                    drawingContext.DrawRectangle(DisplayGrid, null, new Rect(cell.X, cell.Bottom - 1.5, cell.Width, 1.5));
                    continue;
                }

                // Balken in Höhe der Tonhöhe (−12 bis +24 Halbtöne, mindestens ein Viertel der Zelle).
                double height = cell.Height * Math.Clamp(0.25 + ((value("step" + letter + number) + 12.0) / 36.0 * 0.75), 0.25, 1.0);
                drawingContext.DrawRectangle(isPlaying ? DisplayText : DisplayFill, null, new Rect(cell.X, cell.Bottom - height, cell.Width, height));
            }

            if (row == editedRow)
            {
                drawingContext.DrawRectangle(null, dashedPen(DisplayInk), new Rect(graph.X + LetterWidth - 1.0, top, graph.Width - LetterWidth + 1.0, rowHeight));
            }
        }

        if (playingStep >= 0)
        {
            drawingContext.DrawRectangle(null, penOf(DisplayText, 1.0), new Rect(graph.X + LetterWidth + (playingStep * cellWidth), graph.Y - 1.0, cellWidth, graph.Height + 2.0));
        }

        string edited = RackMatrixSequencerProcessor.RowLetter(editedRow);
        if (playingStep < 0)
        {
            return string.Format(culture, editor.Text("Rack_MatrixEditDisplay"), edited);
        }

        string playing = RackMatrixSequencerProcessor.RowLetter(playingRow);
        double semitones = value("step" + playing + (playingStep + 1).ToString(CultureInfo.InvariantCulture));
        return string.Format(culture, editor.Text("Rack_MatrixDisplay"), edited, playing, playingStep + 1, semitones.ToString("+0;−0;0", culture));
    }

    // Die Wellen, die am VCO ausgeleitet werden, übereinander in der Farbe ihres Kabels (ohne Kabel: nichts).
    private void drawOscillatorWaves(DrawingContext drawingContext, Rect area, RackEditorViewModel editor, RackModuleState module, double pulseWidth)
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
    private void drawPolyline(DrawingContext drawingContext, Rect area, IReadOnlyList<(double X, double Y)> points, Pen? pen = null)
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
        drawingContext.DrawGeometry(null, pen ?? penOf(DisplayInk, 1.4), geometry);
    }

    // Frequenzgang eines Filters (Näherung: Tiefpass 4. bzw. Multimode 2. Ordnung mit Resonanzspitze), 20 Hz bis 20 kHz.
    private void drawFilterCurve(DrawingContext drawingContext, Rect area, double cutoff, double resonance, double mode, bool isLadder)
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
    private void drawEnvelope(DrawingContext drawingContext, Rect area, double attack, double decay, double sustain, double release, double level)
    {
        double attackWidth = Math.Log10(Math.Max(1.0, attack) + 1.0);
        double decayWidth = Math.Log10(Math.Max(1.0, decay) + 1.0);
        double releaseWidth = Math.Log10(Math.Max(1.0, release) + 1.0);
        double total = attackWidth + decayWidth + releaseWidth + 2.0;
        double a = attackWidth / total;
        double d = a + (decayWidth / total);
        double s = d + (2.0 / total);
        drawPolyline(drawingContext, area, [(0.0, 1.0), (a, 0.0), (d, 1.0 - sustain), (s, 1.0 - sustain), (1.0, 1.0)]);
        drawingContext.DrawEllipse(DisplayInk, null, new Point(area.Right - 3.0, area.Bottom - (Math.Clamp(level, 0.0, 1.0) * area.Height)), 2.5, 2.5);
    }

    // Oszilloskop: Spur aus dem Ringpuffer, Triggerung, Anzeige von Spitzenspannung und Note.
    private void drawScope(DrawingContext drawingContext, Rect screen, RackModuleState module, RackModuleDescriptor descriptor, RackScopeProcessor? scope, CultureInfo culture, bool isLarge)
    {
        drawingContext.DrawRoundedRectangle(DisplayBackground, null, screen, 3, 3);
        drawingContext.DrawLine(penOf(DisplayGrid, 1.0), new Point(screen.X, screen.Y + (screen.Height / 2.0)), new Point(screen.Right, screen.Y + (screen.Height / 2.0)));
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
                drawingContext.DrawGeometry(null, penOf(DisplayInk, 1.5), geometry);
                drawingContext.Pop();
            }
        }

        string readout = "±" + (scope?.PeakVolts ?? 0.0).ToString("0.0", culture) + " V";
        double frequency = scope?.FrequencyHz ?? 0.0;
        if (frequency > 20.0)
        {
            readout += " · " + frequencyName(frequency, culture);
        }

        drawCentered(drawingContext, readout, isLarge ? 13.0 : 11.5, MonoFace, DisplayInk, new Point(screen.X + (screen.Width / 2.0), screen.Bottom + 14.0));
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
        Rect frame = new((RackWidth - width) / 2.0, 20.0, width, 340.0);
        drawingContext.DrawRoundedRectangle(themeBrush("Brush.Surface.Raised"), penOf(themeBrush("Brush.Border"), 1.0), frame, 8, 8);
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
