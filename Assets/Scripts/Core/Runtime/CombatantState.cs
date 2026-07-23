using System;
using System.Collections.Generic;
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
        protected CombatantState(int maxHealth)
        {
            if (maxHealth <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxHealth), maxHealth, "최대 체력은 1 이상이어야 합니다.");
            }

            MaxHealth = maxHealth;
            CurrentHealth = maxHealth;
            StatusEffects = new List<StatusEffectRuntime>();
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
        public List<StatusEffectRuntime> StatusEffects { get; }

        /// <summary>체력이 실제로 변경된 경우에만 발행된다.</summary>
        public event Action<HealthChangedEventArgs> OnHealthChanged;

        /// <summary>방어도가 실제로 변경된 경우에만 발행된다.</summary>
        public event Action<BlockChangedEventArgs> OnBlockChanged;

        /// <summary>사망 전이 시 정확히 1회만 발행된다.</summary>
        public event Action OnDied;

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

            if (amount == 0 || IsDead)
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

            int previous = Block;
            Block += amount;
            OnBlockChanged?.Invoke(new BlockChangedEventArgs(previous, Block));
        }

        /// <summary>
        /// Removes all remaining block when its shared lifetime expires.
        /// Runtime timing policies call this method; UI must never clear block directly.
        /// </summary>
        internal void ClearBlock()
        {
            if (Block == 0)
            {
                return;
            }

            int previous = Block;
            Block = 0;
            OnBlockChanged?.Invoke(new BlockChangedEventArgs(previous, Block));
        }

        /// <summary>
        /// 피해를 원시 적용한다: 방어도 차감 → 남은 피해를 체력에 적용 → 사망 판정.
        /// 최소 피해 보정이나 피해 증감 훅은 적용하지 않는다 —
        /// 일반 공격 피해는 반드시 <see cref="DamageResolver"/>를 경유해야 하며,
        /// 이 메서드는 Resolver와 (M8에서) 최소 피해 규칙이 다른 지속 피해가 사용하는 프리미티브다.
        /// 사망 전이는 이 메서드가 유일한 경로다 (TECH_ARCHITECTURE 14.2).
        /// </summary>
        /// <returns>방어도가 흡수한 양과 체력에 적용된 양.</returns>
        public (int BlockedDamage, int HealthDamage) ApplyDamage(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "피해량은 음수일 수 없습니다.");
            }

            if (amount == 0 || IsDead)
            {
                return (0, 0);
            }

            int blocked = Math.Min(Block, amount);
            if (blocked > 0)
            {
                int previousBlock = Block;
                Block -= blocked;
                OnBlockChanged?.Invoke(new BlockChangedEventArgs(previousBlock, Block));
            }

            int healthDamage = amount - blocked;
            if (healthDamage > 0)
            {
                int previousHealth = CurrentHealth;
                CurrentHealth = Math.Max(0, CurrentHealth - healthDamage);
                OnHealthChanged?.Invoke(new HealthChangedEventArgs(previousHealth, CurrentHealth, MaxHealth));

                if (CurrentHealth == 0)
                {
                    IsDead = true;
                    OnDied?.Invoke();
                }
            }

            return (blocked, healthDamage);
        }
    }
}
