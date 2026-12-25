namespace AF.Mixer.Model;

/// <summary>Erzeugt Variationen eines Musters. Gehaltene Ringe bleiben unverändert.</summary>
public static class RondoVariations
{
    private const int ChangeSalt = 100;
    private const int AmountSalt = 200;
    private const int RotateSalt = 300;
    private const int LengthSalt = 400;
    private const int MinimumHits = 3;

    /// <summary>Neue Variation; gleicher Startwert ergibt dieselbe Variation.</summary>
    /// <param name="source">Ausgangsmuster (bleibt unverändert).</param>
    /// <param name="distance">0 (fast gleich) … 1 (wild).</param>
    /// <param name="seed">Startwert.</param>
    public static RondoPattern Create(RondoPattern source, double distance, int seed)
    {
        ArgumentNullException.ThrowIfNull(source);
        double amount = Math.Clamp(distance, 0.0, 1.0);
        RondoPattern variation = source.Clone();
        variation.Seed = seed;
        for (int ringIndex = 0; ringIndex < variation.Rings.Count; ringIndex++)
        {
            RondoRing ring = variation.Rings[ringIndex];
            if (ring.IsHeld)
            {
                continue;
            }

            switch (ring.Kind)
            {
                case RondoRingKind.Rhythm:
                    varyHits(ring, ringIndex, amount, seed, keepsVelocity: true);
                    rotateSometimes(ring, ringIndex, amount * 0.5, seed);
                    break;
                case RondoRingKind.Drum:
                    // Schlagzeug: vorsichtiger, sonst zerfällt der Groove. Der Klang der Eins bleibt stehen.
                    varyHits(ring, ringIndex, amount * 0.45, seed, keepsVelocity: false);
                    break;
                default:
                    varyValues(ring, ringIndex, amount, seed);
                    rotateSometimes(ring, ringIndex, amount * 0.6, seed);
                    varyLength(ring, ringIndex, amount * 0.45, seed);
                    break;
            }
        }

        return variation;
    }

    private static void varyHits(RondoRing ring, int ringIndex, double amount, int seed, bool keepsVelocity)
    {
        int count = ring.ActiveStepCount;
        int originalHits = countHits(ring);
        for (int stepIndex = 0; stepIndex < count; stepIndex++)
        {
            RondoStep step = ring.StepAt(stepIndex);
            if (stepIndex == 0 && step.IsOn)
            {
                continue;
            }

            double dice = RondoComposer.Dice(seed, stepIndex, ChangeSalt + ringIndex);

            // Pausen füllen sich seltener, als Schläge wegfallen – so bleibt die Dichte ungefähr gleich.
            double fillShare = originalHits == 0 ? 0.0 : Math.Min(1.0, originalHits / (double)Math.Max(1, count - originalHits));
            if (step.IsOn && dice < amount * 0.8)
            {
                ring.SetStep(stepIndex, new RondoStep(0.0));
            }
            else if (!step.IsOn && dice < amount * 0.8 * fillShare)
            {
                double velocity = keepsVelocity ? 1.0 : 0.35 + (0.5 * RondoComposer.Dice(seed, stepIndex, AmountSalt + ringIndex));
                ring.SetStep(stepIndex, new RondoStep(velocity));
            }
        }

        int wantedHits = Math.Min(Math.Min(originalHits, MinimumHits), count);
        for (int attempt = 0; attempt < count && countHits(ring) < wantedHits; attempt++)
        {
            int stepIndex = attempt * 3 % count;
            if (!ring.StepAt(stepIndex).IsOn)
            {
                ring.SetStep(stepIndex, new RondoStep(keepsVelocity ? 1.0 : 0.7));
            }
        }
    }

    private static void varyValues(RondoRing ring, int ringIndex, double amount, int seed)
    {
        for (int stepIndex = 0; stepIndex < ring.ActiveStepCount; stepIndex++)
        {
            if (RondoComposer.Dice(seed, stepIndex, ChangeSalt + ringIndex) < amount)
            {
                RondoStep step = ring.StepAt(stepIndex);
                double shift = (RondoComposer.Dice(seed, stepIndex, AmountSalt + ringIndex) - 0.5) * (0.4 + (0.9 * amount));
                ring.SetStep(stepIndex, step with { Value = Math.Clamp(step.Value + shift, 0.0, 1.0) });
            }
        }
    }

    private static void rotateSometimes(RondoRing ring, int ringIndex, double probability, int seed)
    {
        if (ring.ActiveStepCount > 4 && RondoComposer.Dice(seed, ringIndex, RotateSalt) < probability)
        {
            ring.Rotate(-1);
        }
    }

    private static void varyLength(RondoRing ring, int ringIndex, double probability, int seed)
    {
        if (RondoComposer.Dice(seed, ringIndex, LengthSalt) >= probability)
        {
            return;
        }

        bool isShorter = RondoComposer.Dice(seed, ringIndex, LengthSalt + 1) < 0.5;
        ring.StepCount = Math.Clamp(ring.ActiveStepCount + (isShorter ? -1 : 1), 3, 32);
    }

    private static int countHits(RondoRing ring)
    {
        int hits = 0;
        for (int stepIndex = 0; stepIndex < ring.ActiveStepCount; stepIndex++)
        {
            hits += ring.StepAt(stepIndex).IsOn ? 1 : 0;
        }

        return hits;
    }
}
