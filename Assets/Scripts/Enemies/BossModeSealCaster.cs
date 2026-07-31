using System;
using Game.Battle;
using Game.Core.Runtime;
using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// 보스 '기관 군신상'의 모드 전환 봉인기.
    /// 액션 모드에서 쿨타임(기본 15초)마다 봉인을 시전해 일정 시간(기본 9초 =
    /// 카드 3턴 × StatusTimingConfig 3초/턴) 동안 카드↔액션 전환을 막고,
    /// 봉인 중에는 ActionList의 고밀도 탄막 액션(봉인 액션 인덱스)을 강제한다.
    /// 봉인 해제는 두 경로 중 먼저 도달하는 쪽이 담당한다:
    /// (1) 이 컴포넌트의 액션 시간 경과, (2) BattleContext.TickModeSealCardTurn의 카드 턴 감소.
    /// 카드 모드 내 시전(설계상 쿨타임 5턴)은 세션이 단일 고정 의도를 쓰는 현 구조상
    /// 턴 단위 행동 선택 AI가 없어 미구현 — 턴 카운터만 준비되어 있다 (후속 작업).
    /// </summary>
    [RequireComponent(typeof(EnemyController))]
    public sealed class BossModeSealCaster : MonoBehaviour
    {
        [Tooltip("봉인 시전 쿨타임 초 — 시전 시점부터 계산한다")]
        [Min(1f)]
        [SerializeField] private float _cooldownSeconds = 15f;

        [Tooltip("액션 모드 봉인 지속 초 (9초 ≈ 카드 3턴, StatusTimingConfig 3초/턴 규약)")]
        [Min(0.5f)]
        [SerializeField] private float _sealDurationSeconds = 9f;

        [Tooltip("카드 턴 기준 봉인 지속 턴 수 — 카드 모드로 이어질 경우의 해제 단위")]
        [Min(0)]
        [SerializeField] private int _sealCardTurnDuration = 3;

        [Tooltip("봉인 중 강제할 ActionList 인덱스 (기관 군신상: 2 = 봉인 탄막)")]
        [Min(0)]
        [SerializeField] private int _sealedActionIndex = 2;

        private EnemyController _enemy;
        private ActionBattleController _battle;
        private BattleContext _sealContext;
        private float _cooldownRemaining;
        private float _sealRemaining;
        private bool _isSealOwner;

        /// <summary>봉인 시전 순간 통지 — 표현 레이어(봉인 룬 연출 등)용.</summary>
        public event Action SealCast;

        /// <summary>이 캐스터가 건 봉인이 유지 중인지 (연출·디버그용).</summary>
        public bool IsSealActive => _isSealOwner;

        private void Awake()
        {
            _enemy = GetComponent<EnemyController>();
            _cooldownRemaining = _cooldownSeconds;
        }

        private void OnDisable()
        {
            // 보스 사망(SetActive(false)) 등으로 꺼질 때 봉인을 남기지 않는다
            ReleaseOwnedSeal();
        }

        private void Update()
        {
            if (_enemy.State == null)
            {
                return;   // 미초기화 (전투 시작 전)
            }

            ActionBattleController battle = ResolveBattle();
            BattleContext context = battle != null ? battle.Context : null;
            if (context == null)
            {
                return;
            }

            if (_enemy.State.IsDead)
            {
                ReleaseOwnedSeal();
                return;
            }

            if (_isSealOwner)
            {
                TickOwnedSeal(context);
            }

            if (battle.IsTerminalSimulationLatched
                || context.CurrentBattleMode != BattleMode.ActionMode
                || _enemy.IsSimulationSuppressed)
            {
                return;
            }

            _cooldownRemaining -= Time.deltaTime;
            if (_isSealOwner)
            {
                // 봉인 유지 중: 자연 순환이 다른 액션으로 넘어가면 봉인 액션으로 되돌린다
                if (_enemy.CurrentActionIndex != _sealedActionIndex)
                {
                    _enemy.TryForceActionByIndex(_sealedActionIndex);
                }

                return;
            }

            if (context.IsModeSwitchSealed || _cooldownRemaining > 0f)
            {
                return;
            }

            Cast(context);
        }

        /// <summary>액션 시간 기준으로 봉인 잔여를 줄이고 만료 시 해제한다.</summary>
        private void TickOwnedSeal(BattleContext context)
        {
            if (!context.IsModeSwitchSealed)
            {
                // 카드 턴 감소 등 다른 경로로 이미 해제됨 — 소유만 내려놓는다
                _isSealOwner = false;
                _sealContext = null;
                return;
            }

            _sealRemaining -= Time.deltaTime;
            if (_sealRemaining <= 0f)
            {
                context.ClearModeSeal();
                _isSealOwner = false;
                _sealContext = null;
                Debug.Log("[BossModeSealCaster] 모드 전환 봉인 해제", this);
            }
        }

        private void Cast(BattleContext context)
        {
            _cooldownRemaining = _cooldownSeconds;
            _sealRemaining = _sealDurationSeconds;
            context.ActivateModeSeal(_sealCardTurnDuration);
            _sealContext = context;
            _isSealOwner = true;
            _enemy.TryForceActionByIndex(_sealedActionIndex);
            SealCast?.Invoke();
            Debug.Log(
                $"[BossModeSealCaster] 모드 전환 봉인 시전 — {_sealDurationSeconds:0.#}초 "
                + $"(카드 {_sealCardTurnDuration}턴) / 쿨타임 {_cooldownSeconds:0.#}초",
                this);
        }

        /// <summary>자신이 건 봉인만 즉시 해제한다. 소유하지 않은 봉인은 건드리지 않는다.</summary>
        private void ReleaseOwnedSeal()
        {
            if (!_isSealOwner)
            {
                return;
            }

            _isSealOwner = false;
            if (_sealContext != null && _sealContext.IsModeSwitchSealed)
            {
                _sealContext.ClearModeSeal();
            }

            _sealContext = null;
        }

        private ActionBattleController ResolveBattle()
        {
            if (_battle == null)
            {
                _battle = FindAnyObjectByType<ActionBattleController>();
            }

            return _battle;
        }
    }
}
