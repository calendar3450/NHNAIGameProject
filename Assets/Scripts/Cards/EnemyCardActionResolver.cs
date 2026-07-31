using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Game.Core.Runtime;
using Game.Enemies;

namespace Game.Cards
{
    /// <summary>Resolves the selected enemy's supported card-mode action.</summary>
    public sealed class EnemyCardActionResolver
    {
        private readonly DamageResolver _damageResolver;

        public EnemyCardActionResolver(DamageResolver damageResolver)
        {
            _damageResolver = damageResolver
                ?? throw new ArgumentNullException(nameof(damageResolver));
        }

        public void Validate(EnemyActionData action, EnemyState actor)
        {
            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }

            if (actor == null)
            {
                throw new ArgumentNullException(nameof(actor));
            }

            if (string.IsNullOrWhiteSpace(action.Id)
                || !Enum.IsDefined(typeof(IntentType), action.IntentType))
            {
                throw new InvalidOperationException("Enemy action definition is invalid.");
            }

            switch (action.IntentType)
            {
                case IntentType.Attack:
                    if (action.DamagePerHit <= 0 || action.HitCount <= 0)
                    {
                        throw new InvalidOperationException(
                            "Enemy attack requires positive damage and hit count.");
                    }
                    break;
                case IntentType.Defend:
                    if (action.BlockAmount <= 0
                        || (long)actor.Block + action.BlockAmount > int.MaxValue)
                    {
                        throw new InvalidOperationException(
                            "Enemy defense requires applicable positive block.");
                    }
                    break;
                case IntentType.ApplyStatus:
                    throw new NotSupportedException(
                        "ApplyStatus enemy actions are not supported by CARD-007.");
                default:
                    throw new InvalidOperationException("Enemy action intent is invalid.");
            }
        }

        public EnemyActionResult Resolve(
            EnemyActionData action,
            EnemyState actor,
            PlayerState player)
        {
            if (player == null)
            {
                throw new ArgumentNullException(nameof(player));
            }

            Validate(action, actor);
            if (action.IntentType == IntentType.Defend)
            {
                int previous = actor.Block;
                actor.GainBlock(action.BlockAmount);
                return new EnemyActionResult(action, blockGained: actor.Block - previous);
            }

            List<DamageResult> results = new List<DamageResult>(action.HitCount);
            for (int hitIndex = 0;
                 hitIndex < action.HitCount && !player.IsDead;
                 hitIndex++)
            {
                float damageMultiplier = StatusEffects.HasSlow(actor)
                    ? StatusEffects.SlowMultiplier
                    : 1f;
                DamageRequest request = new DamageRequest(
                    action.Id,
                    "player",
                    action.DamagePerHit,
                    hitIndex: hitIndex,
                    attackerDamageMultiplier: damageMultiplier);
                results.Add(_damageResolver.Resolve(in request, player, actor));

                // 액션 모드의 탄환 명중당 둔화 적용과 동일하게, 카드 모드도 타격마다 적용한다.
                if (action.SlowTurnsOnHit > 0 && !player.IsDead)
                {
                    StatusEffects.ApplySlow(
                        player,
                        action.SlowTurnsOnHit,
                        action.Id);
                }
            }

            return new EnemyActionResult(
                action,
                new ReadOnlyCollection<DamageResult>(results));
        }
    }
}
