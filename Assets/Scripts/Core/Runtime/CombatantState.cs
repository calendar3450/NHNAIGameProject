using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Game.Core.Events;

namespace Game.Core.Runtime
{
    /// <summary>
    /// 플레이어와 적이 공유하는 전투 상태의 공통 구현 (TECH_ARCHITECTURE 8.3, 8.4).
    /// 체력·방어도의 불변식(0 미만 금지, 최대 체력 초과 금지)과 사망 판정 단일 경로,
    /// 변경 이벤트 발행 규칙을 이 클래스 한 곳에서만 관리한다.
    /// 카드 모드와 액션 모드는 별도 체력 필드 없이 이 상태를 공유한다.
    /// </summary>
    public abstract class CombatantState : IHealthState
    {
        private bool _isDeathPending;
        private readonly List<StatusEffectRuntime> _statusEffects;

        /// <param name="currentHealth">시작 체력 — null이면 최대 체력. 층 이월(RunProgress)처럼
        /// 최대 체력 미만으로 시작해야 할 때 사용하며 1 ~ 최대 체력으로 잘라낸다.</param>
        protected CombatantState(int maxHealth, int? currentHealth = null)
        {
            if (maxHealth <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxHealth), maxHealth, "최대 체력은 1 이상이어야 합니다.");
            }

            MaxHealth = maxHealth;
            CurrentHealth = currentHealth.HasValue
                ? Math.Clamp(currentHealth.Value, 1, maxHealth)
                : maxHealth;
            _statusEffects = new List<StatusEffectRuntime>();
            StatusEffects = new ReadOnlyCollection<StatusEffectRuntime>(
                _statusEffects);
        }

        public int MaxHealth { get; }

        public int CurrentHealth { get; private set; }

        public int Block { get; private set; }

        public bool IsDead { get; private set; }

        /// <summary>
        /// 무적 여부 (COMBAT_RULES 12.2: 무적 중 피해 0).
        /// 대시(DashPolicy, M2)·전환 연출(M4) 같은 정책이 설정과 해제를 소유하며,
        /// 이 클래스는 시간 관리를 하지 않는다. 무적 소스가 여러 개가 되면 카운터로 승격한다.
        /// </summary>
        public bool IsInvincible { get; set; }

        /// <summary>적용 중인 상태 이상 목록. M1에서는 보관만 하며 처리 로직은 M8에서 구현한다.</summary>
        public IReadOnlyList<StatusEffectRuntime> StatusEffects { get; }

        /// <summary>체력이 실제로 변경된 경우에만 발행된다.</summary>
        public event Action<HealthChangedEventArgs> OnHealthChanged;

        /// <summary>방어도가 실제로 변경된 경우에만 발행된다.</summary>
        public event Action<BlockChangedEventArgs> OnBlockChanged;

        /// <summary>
        /// 상태 효과 적용·재적용·진행·제거의 논리 변경마다 정확히 한 번 발행한다.
        /// </summary>
        public event Action<StatusEffectsChangedEventArgs> OnStatusEffectsChanged;

        /// <summary>사망 전이 시 정확히 1회만 발행된다.</summary>
        public event Action OnDied;

        internal void AddStatusEffect(StatusEffectRuntime effect)
        {
            _statusEffects.Add(
                effect ?? throw new ArgumentNullException(nameof(effect)));
        }

        internal void RemoveStatusEffectAt(int index)
        {
            _statusEffects.RemoveAt(index);
        }

        internal void NotifyStatusEffectsChanged(
            StatusEffectsChangeKind kind,
            string statusEffectId = null)
        {
            OnStatusEffectsChanged?.Invoke(
                new StatusEffectsChangedEventArgs(kind, statusEffectId));
        }

        internal CombatantStateSnapshot CaptureSnapshot()
        {
            var statuses = new StatusEffectRuntime[_statusEffects.Count];
            for (int index = 0; index < _statusEffects.Count; index++)
            {
                StatusEffectRuntime status = _statusEffects[index];
                statuses[index] = new StatusEffectRuntime(
                    status.StatusEffectId,
                    status.Strength,
                    status.RemainingUnits,
                    status.StackCount,
                    status.SourceId)
                {
                    UnitProgressSeconds = status.UnitProgressSeconds
                };
            }

            return new CombatantStateSnapshot(
                CurrentHealth,
                Block,
                IsDead,
                _isDeathPending,
                IsInvincible,
                statuses);
        }

        internal void ApplySnapshotSilently(CombatantStateSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            CurrentHealth = snapshot.CurrentHealth;
            Block = snapshot.Block;
            IsDead = snapshot.IsDead;
            _isDeathPending = snapshot.IsDeathPending;
            IsInvincible = snapshot.IsInvincible;
            _statusEffects.Clear();
            for (int index = 0; index < snapshot.StatusEffects.Length; index++)
            {
                StatusEffectRuntime status = snapshot.StatusEffects[index];
                _statusEffects.Add(new StatusEffectRuntime(
                    status.StatusEffectId,
                    status.Strength,
                    status.RemainingUnits,
                    status.StackCount,
                    status.SourceId)
                {
                    UnitProgressSeconds = status.UnitProgressSeconds
                });
            }
        }

        internal IReadOnlyList<Exception> PublishSnapshotDifference(
            CombatantStateSnapshot previous)
        {
            if (previous == null)
            {
                throw new ArgumentNullException(nameof(previous));
            }

            var errors = new List<Exception>();
            if (previous.CurrentHealth != CurrentHealth)
            {
                InvokeSafely(
                    OnHealthChanged,
                    new HealthChangedEventArgs(
                        previous.CurrentHealth,
                        CurrentHealth,
                        MaxHealth),
                    errors);
            }

            if (previous.Block != Block)
            {
                BlockChangeReason reason = Block > previous.Block
                    ? BlockChangeReason.Gain
                    : BlockChangeReason.DamageAbsorbed;
                InvokeSafely(
                    OnBlockChanged,
                    new BlockChangedEventArgs(previous.Block, Block, reason),
                    errors);
            }

            if (!StatusSnapshotsEqual(previous.StatusEffects, _statusEffects))
            {
                InvokeSafely(
                    OnStatusEffectsChanged,
                    new StatusEffectsChangedEventArgs(
                        StatusEffectsChangeKind.Advanced,
                        statusEffectId: null),
                    errors);
            }

            if (!previous.IsDead && IsDead)
            {
                InvokeSafely(OnDied, errors);
            }

            return errors.AsReadOnly();
        }

        internal void PublishCommittedHealthChange(
            HealthChangedEventArgs args,
            List<Exception> errors)
        {
            InvokeSafely(OnHealthChanged, args, errors);
        }

        internal void PublishCommittedBlockChange(
            BlockChangedEventArgs args,
            List<Exception> errors)
        {
            InvokeSafely(OnBlockChanged, args, errors);
        }

        internal void PublishCommittedStatusChange(
            StatusEffectsChangedEventArgs args,
            List<Exception> errors)
        {
            InvokeSafely(OnStatusEffectsChanged, args, errors);
        }

        internal void PublishCommittedDeath(List<Exception> errors)
        {
            InvokeSafely(OnDied, errors);
        }

        private static bool StatusSnapshotsEqual(
            IReadOnlyList<StatusEffectRuntime> left,
            IReadOnlyList<StatusEffectRuntime> right)
        {
            if (left.Count != right.Count)
            {
                return false;
            }

            for (int index = 0; index < left.Count; index++)
            {
                StatusEffectRuntime a = left[index];
                StatusEffectRuntime b = right[index];
                if (a.StatusEffectId != b.StatusEffectId
                    || a.Strength != b.Strength
                    || a.RemainingUnits != b.RemainingUnits
                    || a.StackCount != b.StackCount
                    || a.UnitProgressSeconds != b.UnitProgressSeconds
                    || a.SourceId != b.SourceId)
                {
                    return false;
                }
            }

            return true;
        }

        private static void InvokeSafely<T>(
            Action<T> handlers,
            T args,
            List<Exception> errors)
        {
            if (handlers == null)
            {
                return;
            }

            foreach (Action<T> handler in handlers.GetInvocationList())
            {
                try
                {
                    handler(args);
                }
                catch (Exception exception)
                {
                    errors.Add(exception);
                }
            }
        }

        private static void InvokeSafely(
            Action handlers,
            List<Exception> errors)
        {
            if (handlers == null)
            {
                return;
            }

            foreach (Action handler in handlers.GetInvocationList())
            {
                try
                {
                    handler();
                }
                catch (Exception exception)
                {
                    errors.Add(exception);
                }
            }
        }

        /// <summary>
        /// 체력을 회복한다. 최대 체력을 초과하지 않으며, 사망한 대상은 회복되지 않는다
        /// (COMBAT_RULES 3: 처치된 대상은 모드 전환으로 부활하지 않음).
        /// </summary>
        public void Heal(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "회복량은 음수일 수 없습니다.");
            }

            if (amount == 0 || IsDead || _isDeathPending)
            {
                return;
            }

            int previous = CurrentHealth;
            CurrentHealth = Math.Min(MaxHealth, CurrentHealth + amount);

            if (CurrentHealth != previous)
            {
                OnHealthChanged?.Invoke(new HealthChangedEventArgs(previous, CurrentHealth, MaxHealth));
            }
        }

        /// <summary>방어도를 획득한다. 기존 방어도에 합산된다.</summary>
        public void GainBlock(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "방어도 획득량은 음수일 수 없습니다.");
            }

            if (amount == 0 || IsDead)
            {
                return;
            }

            if ((long)Block + amount > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(amount),
                    amount,
                    "Block total cannot exceed Int32.MaxValue.");
            }

            int previous = Block;
            Block += amount;
            OnBlockChanged?.Invoke(
                new BlockChangedEventArgs(
                    previous,
                    Block,
                    BlockChangeReason.Gain));
        }

        /// <summary>
        /// Removes all remaining block when its shared lifetime expires.
        /// Runtime timing policies call this method; UI must never clear block directly.
        /// </summary>
        internal void ClearBlock(BlockChangeReason reason = BlockChangeReason.Expired)
        {
            if (Block == 0)
            {
                return;
            }

            int previous = Block;
            Block = 0;
            OnBlockChanged?.Invoke(
                new BlockChangedEventArgs(
                    previous,
                    Block,
                    reason));
        }

        /// <summary>
        /// 피해를 원시 적용한다: 방어도 차감 → 남은 피해를 체력에 적용 → 사망 판정.
        /// 피해 배율이나 피해 원인별 반응은 적용하지 않는다 —
        /// 일반 공격 피해는 반드시 <see cref="DamageResolver"/>를 경유해야 하며,
        /// 이 메서드는 Resolver가 Block 정책을 실행할 때 사용하는 프리미티브다.
        /// 사망 전이는 이 메서드가 유일한 경로다 (TECH_ARCHITECTURE 14.2).
        /// </summary>
        /// <returns>방어도가 흡수한 양과 체력에 적용된 양.</returns>
        public (int BlockedDamage, int HealthDamage) ApplyDamage(int amount)
        {
            (int blockedDamage, int healthDamage, bool isLethal) =
                ApplyDamageCore(amount, respectBlock: true);
            FinalizePendingDeath(isLethal);
            return (blockedDamage, healthDamage);
        }

        /// <summary>
        /// Resolver가 Block·체력 변경을 적용하되 사망 알림은 공격 반응 처리 뒤로 미룬다.
        /// </summary>
        internal (int BlockedDamage, int HealthDamage, bool IsLethal)
            ApplyDamageForResolver(int amount, bool respectBlock)
        {
            return ApplyDamageCore(amount, respectBlock);
        }

        /// <summary>Resolver가 미룬 치명 피해의 사망 전이를 정확히 한 번 완료한다.</summary>
        internal void FinalizePendingDeath(bool isLethal)
        {
            if (!isLethal || !_isDeathPending || IsDead)
            {
                return;
            }

            _isDeathPending = false;
            IsDead = true;
            OnDied?.Invoke();
        }

        private (int BlockedDamage, int HealthDamage, bool IsLethal) ApplyDamageCore(
            int amount,
            bool respectBlock)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "피해량은 음수일 수 없습니다.");
            }

            if (amount == 0 || IsDead || _isDeathPending)
            {
                return (0, 0, false);
            }

            int blocked = respectBlock ? Math.Min(Block, amount) : 0;
            if (blocked > 0)
            {
                int previousBlock = Block;
                Block -= blocked;
                OnBlockChanged?.Invoke(
                    new BlockChangedEventArgs(
                        previousBlock,
                        Block,
                        BlockChangeReason.DamageAbsorbed));
            }

            int healthDamage = Math.Min(CurrentHealth, amount - blocked);
            if (healthDamage > 0)
            {
                int previousHealth = CurrentHealth;
                CurrentHealth -= healthDamage;
                _isDeathPending = CurrentHealth == 0;
                OnHealthChanged?.Invoke(new HealthChangedEventArgs(previousHealth, CurrentHealth, MaxHealth));
            }

            return (blocked, healthDamage, _isDeathPending);
        }
    }

    internal sealed class CombatantStateSnapshot
    {
        public CombatantStateSnapshot(
            int currentHealth,
            int block,
            bool isDead,
            bool isDeathPending,
            bool isInvincible,
            StatusEffectRuntime[] statusEffects)
        {
            CurrentHealth = currentHealth;
            Block = block;
            IsDead = isDead;
            IsDeathPending = isDeathPending;
            IsInvincible = isInvincible;
            StatusEffects = statusEffects
                ?? throw new ArgumentNullException(nameof(statusEffects));
        }

        public int CurrentHealth { get; }
        public int Block { get; }
        public bool IsDead { get; }
        public bool IsDeathPending { get; }
        public bool IsInvincible { get; }
        public StatusEffectRuntime[] StatusEffects { get; }
    }
}
