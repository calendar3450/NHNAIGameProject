using System;
using System.Collections.Generic;
using Game.Core.Runtime;
using Game.Enemies;

namespace Game.Cards
{
    public sealed class EnemyActionResult
    {
        private static readonly IReadOnlyList<DamageResult> EmptyDamageResults =
            Array.Empty<DamageResult>();
        private static readonly IReadOnlyList<CardResolutionStep> EmptyResolutionSteps =
            Array.Empty<CardResolutionStep>();

        internal EnemyActionResult(
            EnemyActionData action,
            IReadOnlyList<DamageResult> damageResults = null,
            int blockGained = 0,
            IReadOnlyList<CardResolutionStep> resolutionSteps = null)
        {
            Action = action;
            DamageResults = damageResults ?? EmptyDamageResults;
            BlockGained = blockGained;
            ResolutionSteps = resolutionSteps ?? EmptyResolutionSteps;
        }

        public EnemyActionData Action { get; }
        public IReadOnlyList<DamageResult> DamageResults { get; }
        public int BlockGained { get; }
        public IReadOnlyList<CardResolutionStep> ResolutionSteps { get; }
    }
}
