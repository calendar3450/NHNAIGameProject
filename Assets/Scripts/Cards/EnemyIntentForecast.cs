using System;
using Game.Core.Runtime;
using Game.Enemies;
using Game.GameFlow;

namespace Game.Cards
{
    public readonly struct EnemyIntentForecast
    {
        public EnemyIntentForecast(
            EnemyCardPatternStepData action,
            int damagePerHit,
            int hitCount,
            int totalDamage,
            int blockGained,
            int finalBlock,
            int blockLifetimeUnits,
            int blockCap,
            int playerBurnDamage,
            bool playerBurnIsLethal)
        {
            Action = action;
            DamagePerHit = damagePerHit;
            HitCount = hitCount;
            TotalDamage = totalDamage;
            BlockGained = blockGained;
            FinalBlock = finalBlock;
            BlockLifetimeUnits = blockLifetimeUnits;
            BlockCap = blockCap;
            PlayerBurnDamage = playerBurnDamage;
            PlayerBurnIsLethal = playerBurnIsLethal;
        }

        public EnemyCardPatternStepData Action { get; }
        public int DamagePerHit { get; }
        public int HitCount { get; }
        public int TotalDamage { get; }
        public int BlockGained { get; }
        public int FinalBlock { get; }
        public int BlockLifetimeUnits { get; }
        public int BlockCap { get; }
        public int PlayerBurnDamage { get; }
        public bool PlayerBurnIsLethal { get; }

        public static EnemyIntentForecast Create(
            EnemyCardPatternStepData action,
            EnemyState actor,
            PlayerState player,
            BlockRuntime actorBlockRuntime)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (actor == null) throw new ArgumentNullException(nameof(actor));
            if (player == null) throw new ArgumentNullException(nameof(player));
            if (actorBlockRuntime == null)
            {
                throw new ArgumentNullException(nameof(actorBlockRuntime));
            }
            if (!ReferenceEquals(actorBlockRuntime.Owner, actor))
            {
                throw new ArgumentException(
                    "The forecast Block runtime belongs to another enemy.",
                    nameof(actorBlockRuntime));
            }

            int damagePerHit = action.DamagePerHit > 0
                ? DamageResolver.CalculateDamageAfterAttackerMultiplier(
                    RunProgress.ScaleEnemyDirectDamage(action.DamagePerHit),
                    StatusEffects.HasSlow(actor)
                        ? StatusEffects.SlowMultiplier
                        : 1f)
                : 0;
            int totalDamage = checked(damagePerHit * action.HitCount);
            int blockGained = 0;
            int finalBlock = actor.Block;
            if (action.ActionType == EnemyCardActionType.Block)
            {
                int blockAtActionStart = actorBlockRuntime.RemainingUnits <= 1
                    ? 0
                    : actor.Block;
                long available = action.BlockCap > 0
                    ? Math.Max(0L, (long)action.BlockCap - blockAtActionStart)
                    : int.MaxValue - (long)blockAtActionStart;
                blockGained = (int)Math.Min(action.BlockAmount, available);
                finalBlock = checked(blockAtActionStart + blockGained);
            }

            int burnStacks = StatusEffects.GetBurnStacks(player);
            int playerBurnDamage = burnStacks > int.MaxValue / StatusEffects.BurnDamagePerStack
                ? int.MaxValue
                : burnStacks * StatusEffects.BurnDamagePerStack;
            return new EnemyIntentForecast(
                action,
                damagePerHit,
                action.HitCount,
                totalDamage,
                blockGained,
                finalBlock,
                action.BlockLifetimeUnits,
                action.BlockCap,
                playerBurnDamage,
                playerBurnDamage >= player.CurrentHealth);
        }
    }
}
