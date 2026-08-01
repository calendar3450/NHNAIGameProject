using System;
using System.Collections.Generic;
using Game.Core.Runtime;

namespace Game.Cards
{
    internal sealed class CardEffectExecutionPlan
    {
        public CardEffectExecutionPlan(
            CardRuntime card,
            EnemyState target,
            PlayerState player,
            int startingBlock,
            int requestedDraws)
        {
            Card = card ?? throw new ArgumentNullException(nameof(card));
            Target = target;
            Player = player ?? throw new ArgumentNullException(nameof(player));
            StartingBlock = startingBlock;
            RequestedDraws = requestedDraws;
        }

        public CardRuntime Card { get; }

        public EnemyState Target { get; }

        public PlayerState Player { get; }

        public int StartingBlock { get; }

        public int RequestedDraws { get; }
    }

    internal sealed class CardEffectExecutionResult
    {
        public CardEffectExecutionResult(
            IReadOnlyList<DamageResult> damageResults,
            int blockGained)
        {
            DamageResults = damageResults ?? Array.Empty<DamageResult>();
            BlockGained = blockGained;
        }

        public IReadOnlyList<DamageResult> DamageResults { get; }

        public int BlockGained { get; }
    }
}
