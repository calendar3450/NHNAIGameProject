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
        private IBattleCompletionGate _completionGate;

        public BattleContext(PlayerState player, IReadOnlyList<EnemyState> enemies)
            : this(player, enemies, new StatusTimingConfig())
        {
        }

        public BattleContext(
            PlayerState player,
            IReadOnlyList<EnemyState> enemies,
            StatusTimingConfig statusTimingConfig)
            : this(player, enemies, statusTimingConfig, null)
        {
        }

        public BattleContext(
            PlayerState player,
            IReadOnlyList<EnemyState> enemies,
            StatusTimingConfig statusTimingConfig,
            IBattleCompletionGate completionGate)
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
            _completionGate = completionGate;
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

        /// <summary>
        /// 모드 전환 봉인 활성 여부 (보스 '기관 군신상' 봉인기).
        /// 활성 중에는 액션→카드 진입과 카드→액션 수동 복귀가 모두 막힌다.
        /// 대상 사망 등 자동 복귀 경로는 봉인과 무관하게 동작한다.
        /// </summary>
        public bool IsModeSwitchSealed { get; private set; }

        /// <summary>
        /// 카드 턴 기준 남은 봉인 턴 수. 카드 턴 완료마다 1씩 줄어 0이 되면 봉인이 풀린다.
        /// 0이면서 봉인 활성이면 시간 기반 봉인(시전자가 직접 해제)이다.
        /// </summary>
        public int ModeSealRemainingCardTurns { get; private set; }

        /// <summary>보상 중복 지급 방지 플래그. 지급 로직은 M7에서 구현한다.</summary>
        public bool RewardGranted { get; set; }

        /// <summary>전투 전역 상태 이상. M1에서는 보관만 한다.</summary>
        public List<StatusEffectRuntime> ActiveStatusEffects { get; }

        public BattleStatistics BattleStatistics { get; }

        public IBattleCompletionGate CompletionGate => _completionGate;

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

        /// <summary>
        /// 모드 전환 봉인을 건다. cardTurnDuration은 카드 턴 기준 지속 턴 수 —
        /// 0이면 시간 기반 봉인으로 취급해 시전자가 <see cref="ClearModeSeal"/>로 직접 푼다.
        /// 재시전은 지속을 갱신한다 (중첩 없음).
        /// </summary>
        public void ActivateModeSeal(int cardTurnDuration)
        {
            if (cardTurnDuration < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(cardTurnDuration),
                    cardTurnDuration,
                    "봉인 지속 턴 수는 음수일 수 없습니다.");
            }

            IsModeSwitchSealed = true;
            ModeSealRemainingCardTurns = cardTurnDuration;
        }

        /// <summary>모드 전환 봉인을 즉시 해제한다. 비활성 상태에서 호출해도 무해하다.</summary>
        public void ClearModeSeal()
        {
            IsModeSwitchSealed = false;
            ModeSealRemainingCardTurns = 0;
        }

        /// <summary>
        /// 카드 턴 1회 완료 시 호출 — 턴 기반 봉인을 1턴 감소시키고 0이 되면 해제한다.
        /// 봉인이 없거나 시간 기반 봉인(잔여 턴 0)이면 아무것도 하지 않는다.
        /// </summary>
        public void TickModeSealCardTurn()
        {
            if (!IsModeSwitchSealed || ModeSealRemainingCardTurns <= 0)
            {
                return;
            }

            ModeSealRemainingCardTurns--;
            if (ModeSealRemainingCardTurns == 0)
            {
                IsModeSwitchSealed = false;
            }
        }

        /// <summary>
        /// Registers an enemy that joins the already active room battle, such as a
        /// planned reinforcement. The context remains the shared owner used by both
        /// action and card modes.
        /// </summary>
        public void RegisterEnemy(EnemyState enemy)
        {
            if (enemy == null)
            {
                throw new ArgumentNullException(nameof(enemy));
            }

            if (_enemyStates.Contains(enemy))
            {
                throw new InvalidOperationException("The same enemy state cannot be registered twice.");
            }

            _enemyStates.Add(enemy);
        }

        /// <summary>
        /// Attaches the active encounter gate. Passing null restores the legacy
        /// completion rule that considers only registered enemy states.
        /// </summary>
        public void AttachBattleCompletionGate(IBattleCompletionGate completionGate)
        {
            _completionGate = completionGate;
        }

        /// <summary>
        /// Detaches only the expected gate so teardown from an old encounter
        /// cannot clear a newer encounter's gate.
        /// </summary>
        public bool DetachBattleCompletionGate(IBattleCompletionGate completionGate)
        {
            if (!ReferenceEquals(_completionGate, completionGate))
            {
                return false;
            }

            _completionGate = null;
            return true;
        }

        /// <summary>
        /// Registers a materialized batch after validating every element. A
        /// failed preflight leaves the context unchanged.
        /// </summary>
        public bool TryRegisterEnemies(IReadOnlyList<EnemyState> enemies)
        {
            if (!CanRegisterEnemies(enemies))
            {
                return false;
            }

            for (int i = 0; i < enemies.Count; i++)
            {
                _enemyStates.Add(enemies[i]);
            }

            return true;
        }

        /// <summary>
        /// Removes a previously committed batch for cross-owner rollback. The
        /// complete batch must still be registered or no state is changed.
        /// </summary>
        public bool TryUnregisterEnemies(IReadOnlyList<EnemyState> enemies)
        {
            if (!CanUnregisterEnemies(enemies))
            {
                return false;
            }

            for (int i = 0; i < enemies.Count; i++)
            {
                _enemyStates.Remove(enemies[i]);
            }

            return true;
        }

        public bool CanRegisterEnemies(IReadOnlyList<EnemyState> enemies)
        {
            if (enemies == null || enemies.Count == 0)
            {
                return false;
            }

            var batch = new HashSet<EnemyState>();
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyState enemy = enemies[i];
                if (enemy == null || enemy.IsDead || _enemyStates.Contains(enemy) || !batch.Add(enemy))
                {
                    return false;
                }
            }

            return true;
        }

        public bool CanUnregisterEnemies(IReadOnlyList<EnemyState> enemies)
        {
            if (enemies == null || enemies.Count == 0)
            {
                return false;
            }

            var batch = new HashSet<EnemyState>();
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyState enemy = enemies[i];
                if (enemy == null || !_enemyStates.Contains(enemy) || !batch.Add(enemy))
                {
                    return false;
                }
            }

            return true;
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
            else if (AreAllEnemiesDead() && (_completionGate == null || _completionGate.IsComplete))
            {
                BattleResult = BattleResult.Victory;
            }

            return BattleResult;
        }
    }
}
