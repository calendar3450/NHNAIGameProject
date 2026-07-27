using System;
using System.Collections.Generic;

namespace Game.Core.Runtime
{
    /// <summary>
    /// 현재 전투의 공유 상태 (TECH_ARCHITECTURE 8.2).
    /// 카드 모드와 액션 모드가 이 컨텍스트 하나를 통해 동일한 플레이어·적 상태를 참조한다.
    /// BattleController가 생성해 참조를 전달하며, 전역 Singleton으로 노출하지 않는다.
    /// M1에서는 상태 보관과 기본 질의만 제공하고, 모드 전환 검증은 M4~M5에서 구현한다.
    /// </summary>
    public sealed class BattleContext
    {
        private readonly List<EnemyState> _enemyStates;

        public BattleContext(PlayerState player, IReadOnlyList<EnemyState> enemies)
            : this(player, enemies, new StatusTimingConfig())
        {
        }

        public BattleContext(
            PlayerState player,
            IReadOnlyList<EnemyState> enemies,
            StatusTimingConfig statusTimingConfig)
        {
            if (player == null)
            {
                throw new ArgumentNullException(nameof(player));
            }

            if (enemies == null || enemies.Count == 0)
            {
                throw new ArgumentException("전투에는 최소 한 명의 적이 필요합니다.", nameof(enemies));
            }

            StatusTimingConfig = statusTimingConfig
                ?? throw new ArgumentNullException(nameof(statusTimingConfig));
            PlayerState = player;
            _enemyStates = new List<EnemyState>(enemies);
            FrozenNonSelectedEnemies = new List<EnemyState>();
            ActiveStatusEffects = new List<StatusEffectRuntime>();
            BattleStatistics = new BattleStatistics();
            CurrentBattleMode = BattleMode.BattleInitializing;
            BattleResult = BattleResult.None;
        }

        public PlayerState PlayerState { get; }

        public IReadOnlyList<EnemyState> EnemyStates => _enemyStates;

        /// <summary>카드 턴과 액션 시간의 공통 상태 진행 규칙.</summary>
        public StatusTimingConfig StatusTimingConfig { get; }

        /// <summary>카드 모드 1:1 대상. 선택 로직은 M4에서 구현한다.</summary>
        public EnemyState SelectedCardTarget { get; set; }

        public bool IsCardDuelActive { get; set; }

        /// <summary>카드 모드 중 정지된 비선택 적 목록. 정지 처리 자체는 M3~M4에서 구현한다.</summary>
        public List<EnemyState> FrozenNonSelectedEnemies { get; }

        public BattleMode CurrentBattleMode { get; set; }

        /// <summary>현재 카드 구간에서 완료한 턴 수. 3턴 조건 검증은 M5에서 구현한다.</summary>
        public int CardModeCompletedTurns { get; set; }

        /// <summary>
        /// True while the selected enemy's card-turn action is being resolved.
        /// External systems may observe the lock; only the card runtime may change it.
        /// </summary>
        public bool IsCardTurnResolving { get; internal set; }

        /// <summary>현재 액션 구간 경과 시간(초). Controller가 계산해 값을 주입한다 (Time 직접 접근 금지).</summary>
        public float ActionModeElapsedTime { get; set; }

        /// <summary>
        /// True when the next successful card-mode entry may ignore the action
        /// cooldown. Cancellation and failed setup do not consume this grant.
        /// </summary>
        public bool HasCardModeCooldownBypass { get; private set; }

        public BattleResult BattleResult { get; private set; }

        /// <summary>보상 중복 지급 방지 플래그. 지급 로직은 M7에서 구현한다.</summary>
        public bool RewardGranted { get; set; }

        /// <summary>전투 전역 상태 이상. M1에서는 보관만 한다.</summary>
        public List<StatusEffectRuntime> ActiveStatusEffects { get; }

        public BattleStatistics BattleStatistics { get; }

        /// <summary>Grants the one-shot cooldown bypass idempotently.</summary>
        public void GrantCardModeCooldownBypass()
        {
            HasCardModeCooldownBypass = true;
        }

        /// <summary>Consumes the one-shot cooldown bypass idempotently.</summary>
        public void ConsumeCardModeCooldownBypass()
        {
            HasCardModeCooldownBypass = false;
        }

        public bool AreAllEnemiesDead()
        {
            for (int i = 0; i < _enemyStates.Count; i++)
            {
                if (!_enemyStates[i].IsDead)
                {
                    return false;
                }
            }

            return true;
        }

        /// <returns>해당 ID의 적. 없으면 null.</returns>
        public EnemyState FindEnemy(string enemyId)
        {
            for (int i = 0; i < _enemyStates.Count; i++)
            {
                if (_enemyStates[i].EnemyId == enemyId)
                {
                    return _enemyStates[i];
                }
            }

            return null;
        }

        /// <summary>
        /// 승패를 판정해 기록한다. 이미 결정된 결과는 재평가로 뒤집히지 않는다 (중복 판정 방지).
        /// 플레이어 사망을 먼저 검사하므로 동시 사망은 패배다 (COMBAT_RULES 14.3).
        /// </summary>
        public BattleResult EvaluateBattleResult()
        {
            if (BattleResult != BattleResult.None)
            {
                return BattleResult;
            }

            if (PlayerState.IsDead)
            {
                BattleResult = BattleResult.Defeat;
            }
            else if (AreAllEnemiesDead())
            {
                BattleResult = BattleResult.Victory;
            }

            return BattleResult;
        }
    }
}
