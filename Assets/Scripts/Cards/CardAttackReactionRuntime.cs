using System;
using Game.Core.Runtime;

namespace Game.Cards
{
    internal readonly struct CardAttackReactionSnapshot
    {
        public CardAttackReactionSnapshot(
            int burnStacks,
            bool triggered,
            int triggeredHitIndex,
            int appliedBurnStacks)
        {
            BurnStacks = burnStacks;
            Triggered = triggered;
            TriggeredHitIndex = triggeredHitIndex;
            AppliedBurnStacks = appliedBurnStacks;
        }

        public int BurnStacks { get; }
        public bool Triggered { get; }
        public int TriggeredHitIndex { get; }
        public int AppliedBurnStacks { get; }
    }

    /// <summary>카드 세션이 소유하는 다음 적 행동 1회 공격 반응 상태다.</summary>
    public sealed class CardAttackReactionRuntime : IDisposable
    {
        private readonly DamageResolver damageResolver;
        private PlayerState player;
        private EnemyState attacker;
        private int burnStacks;
        private bool actionOpen;
        private bool isDisposed;

        public CardAttackReactionRuntime(DamageResolver damageResolver)
        {
            this.damageResolver = damageResolver
                ?? throw new ArgumentNullException(nameof(damageResolver));
        }

        public bool IsArmed => burnStacks > 0;
        public bool TriggeredInCurrentAction { get; private set; }
        public int TriggeredHitIndex { get; private set; } = -1;
        public int AppliedBurnStacks { get; private set; }

        internal CardAttackReactionSnapshot CaptureSnapshot()
        {
            ThrowIfDisposed();
            if (actionOpen)
            {
                throw new InvalidOperationException(
                    "Cannot snapshot an open enemy action reaction.");
            }

            return new CardAttackReactionSnapshot(
                burnStacks,
                TriggeredInCurrentAction,
                TriggeredHitIndex,
                AppliedBurnStacks);
        }

        internal void ApplySnapshot(CardAttackReactionSnapshot snapshot)
        {
            ThrowIfDisposed();
            if (actionOpen)
            {
                throw new InvalidOperationException(
                    "Cannot restore an open enemy action reaction.");
            }

            burnStacks = snapshot.BurnStacks;
            TriggeredInCurrentAction = snapshot.Triggered;
            TriggeredHitIndex = snapshot.TriggeredHitIndex;
            AppliedBurnStacks = snapshot.AppliedBurnStacks;
        }

        public void ArmBurn(int stacks)
        {
            ThrowIfDisposed();
            if (stacks <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(stacks));
            }

            burnStacks = stacks;
        }

        public void BeginEnemyAction(PlayerState targetPlayer, EnemyState sourceEnemy)
        {
            ThrowIfDisposed();
            if (actionOpen)
            {
                throw new InvalidOperationException("Enemy action is already open.");
            }

            player = targetPlayer ?? throw new ArgumentNullException(nameof(targetPlayer));
            attacker = sourceEnemy ?? throw new ArgumentNullException(nameof(sourceEnemy));
            TriggeredInCurrentAction = false;
            TriggeredHitIndex = -1;
            AppliedBurnStacks = 0;
            actionOpen = true;
            damageResolver.AttackResolved += HandleAttackResolved;
        }

        public void EndEnemyAction()
        {
            ThrowIfDisposed();
            if (!actionOpen)
            {
                return;
            }

            damageResolver.AttackResolved -= HandleAttackResolved;
            actionOpen = false;
            player = null;
            attacker = null;
            burnStacks = 0;
        }

        public void Dispose()
        {
            if (isDisposed)
            {
                return;
            }

            damageResolver.AttackResolved -= HandleAttackResolved;
            actionOpen = false;
            player = null;
            attacker = null;
            burnStacks = 0;
            isDisposed = true;
        }

        private void HandleAttackResolved(AttackResolvedEventArgs args)
        {
            if (!actionOpen
                || burnStacks <= 0
                || !ReferenceEquals(args.Target, player)
                || !ReferenceEquals(args.Source, attacker))
            {
                return;
            }

            int stacks = burnStacks;
            burnStacks = 0;
            TriggeredInCurrentAction = true;
            TriggeredHitIndex = args.HitIndex;
            AppliedBurnStacks = stacks;
            StatusEffects.ApplyBurn(attacker, stacks, "card.flame_shield");
        }

        private void ThrowIfDisposed()
        {
            if (isDisposed)
            {
                throw new ObjectDisposedException(nameof(CardAttackReactionRuntime));
            }
        }
    }
}
