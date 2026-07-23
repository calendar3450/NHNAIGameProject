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

        internal EnemyActionResult(
            EnemyActionData action,
            IReadOnlyList<DamageResult> damageResults = null,
            int blockGained = 0)
        {
            Action = action;
            DamageResults = damageResults ?? EmptyDamageResults;
            BlockGained = blockGained;
        }

        public EnemyActionData Action { get; }
        public IReadOnlyList<DamageResult> DamageResults { get; }
        public int BlockGained { get; }
    }
}
