using System;
using System.Collections.Generic;
using Game.Infrastructure.Randomness;

namespace Game.GameFlow.ProceduralLevel
{
    /// <summary>
    /// Selects one prevalidated structural variant directly. It does not search or
    /// retry: a variant that drifts invalid fails with its source seed for diagnosis.
    /// </summary>
    public sealed class DungeonSafeLayoutProvider
    {
        private static readonly int[] VariantSeeds =
        {
            65, 104, 132, 141, 152, 209, 212, 272,
            305, 382, 391, 411, 431, 449, 481, 482
        };

        public static int PrevalidatedVariantCount => VariantSeeds.Length;

        public DungeonFloorPlan Create(int requestedSeed) =>
            Create(requestedSeed, NormalEnemyEncounterTuning.CreateDefault(), null);

        public DungeonFloorPlan Create(
            int requestedSeed,
            NormalEnemyEncounterTuning encounterTuning,
            IReadOnlyList<EnemyCompositionProfile> enemyProfiles)
        {
            if (encounterTuning == null) throw new ArgumentNullException(nameof(encounterTuning));

            int variantIndex = (int)((uint)requestedSeed % (uint)VariantSeeds.Length);
            int variantSeed = VariantSeeds[variantIndex];
            var generator = new DungeonPlanGenerator(
                new SessionRandomProvider(variantSeed),
                variantSeed,
                new DungeonGenerationSettings(primaryAttemptBudget: 0),
                safeLayoutProvider: null,
                encounterTuning,
                enemyProfiles,
                requestedSeed);

            DungeonFloorPlan plan;
            try
            {
                plan = generator.GenerateValidatedSingleCandidate();
            }
            catch (InvalidOperationException exception)
            {
                throw new InvalidOperationException(
                    $"safe-layout-invalid: requestedSeed={requestedSeed}; variantSeed={variantSeed}; "
                    + $"invariant={exception.Message}",
                    exception);
            }

            plan.MarkAsSafeFallback();
            return plan;
        }
    }
}
