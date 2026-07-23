using System.Collections.Generic;
using Game.ActionMode;
using Game.Core.Runtime;
using Game.Enemies;
using Game.GameFlow;
using Game.Infrastructure;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Battle
{
    /// <summary>
    /// 모드 전환 관리 (MODE-001~005, TECH 11.4): 액션 → 대상 선택(불릿 타임) → 카드 모드 → 액션 복귀.
    /// 판정은 BattleModePolicy(순수), 거리 계산은 TargetSelectionMath(순수)가 담당한다.
    /// 카드 모드는 M3 전까지 자리 표시 화면이며, 월드는 timeScale 0으로 보존 정지된다 (TECH 16.2).
    /// 복귀 조건(3턴 + 에너지 3)은 M5에서 BattleModePolicy.CanReturnToActionMode에 연결한다.
    /// </summary>
    public sealed class BattleModeController : MonoBehaviour
    {
        private enum ModePhase
        {
            Action,
            TargetSelection,
            Card
        }

        [SerializeField] private ActionBattleController _battle;
        [SerializeField] private PlayerActionController _player;
        [SerializeField] private ActionCameraController _cameraController;
        [SerializeField] private InputActionAsset _inputActions;
        [SerializeField] private TimeScaleController _timeScale;
        [SerializeField] private CardDuelRunner _cardDuel;

        [Tooltip("카드 모드 UI 컨테이너 (배경 + 카드 HUD)")]
        [SerializeField] private GameObject _cardModePanel;

        [SerializeField] private TMP_Text _hintText;

        [Tooltip("액션 모드에서 카드 진입까지 필요한 경과 시간 (COMBAT_RULES 16: 20초)")]
        [Min(0f)]
        [SerializeField] private float _actionSecondsBeforeCardMode = 20f;

        [Tooltip("액션 복귀에 필요한 완료 턴 수 (COMBAT_RULES 16: 3턴)")]
        [Min(0)]
        [SerializeField] private int _cardTurnsBeforeActionMode = 3;

        [Tooltip("액션 복귀 에너지 비용 (COMBAT_RULES 16: 3)")]
        [Min(0)]
        [SerializeField] private int _actionModeEnergyCost = 3;

        [Tooltip("카드 대상 검색 반경 — 임시 확정")]
        [Min(0.5f)]
        [SerializeField] private float _targetSearchRadius = 8f;

        [Tooltip("클릭 판정 반경 — 임시 확정")]
        [Min(0.1f)]
        [SerializeField] private float _targetPickRadius = 1.5f;

        private readonly List<EnemyController> _candidates = new List<EnemyController>();
        private readonly List<Vector2> _candidatePositions = new List<Vector2>();

        private BattleModePolicy _policy;
        private Camera _camera;
        private InputActionMap _actionMap;
        private InputActionMap _cardMap;
        private InputAction _requestCardMode;
        private InputAction _confirmTarget;
        private InputAction _cancel;
        private InputAction _requestActionMode;
        private InputAction _point;
        private ModePhase _phase = ModePhase.Action;
        private string _currentHint;
        private EnemyState _cardTargetState;
        private bool _pendingAutoReturn;

        private void Awake()
        {
            _policy = new BattleModePolicy(_actionSecondsBeforeCardMode, _cardTurnsBeforeActionMode, _actionModeEnergyCost);
            _camera = Camera.main;

            if (_inputActions == null)
            {
                Debug.LogError("[BattleModeController] InputActionAsset 미연결", this);
                enabled = false;
                return;
            }

            _actionMap = _inputActions.FindActionMap("GameplayAction", throwIfNotFound: true);
            _cardMap = _inputActions.FindActionMap("GameplayCard", throwIfNotFound: true);
            _requestCardMode = _actionMap.FindAction("RequestCardMode", throwIfNotFound: true);
            _confirmTarget = _cardMap.FindAction("ConfirmTarget", throwIfNotFound: true);
            _cancel = _cardMap.FindAction("Cancel", throwIfNotFound: true);
            _requestActionMode = _cardMap.FindAction("RequestActionMode", throwIfNotFound: true);
            _point = _cardMap.FindAction("Point", throwIfNotFound: true);

            if (_cardModePanel != null)
            {
                _cardModePanel.SetActive(false);
            }

            SetHint(null);
        }

        private void OnDestroy()
        {
            // 어떤 경로로 파괴되든 시간 배율은 복구된다 (TimeScaleController.OnDestroy가 보강)
            _cardMap?.Disable();

            if (_cardTargetState != null)
            {
                _cardTargetState.OnDied -= HandleCardTargetDied;
                _cardTargetState = null;
            }
        }

        private void Update()
        {
            switch (_phase)
            {
                case ModePhase.Action:
                    UpdateActionPhase();
                    break;
                case ModePhase.TargetSelection:
                    UpdateTargetSelectionPhase();
                    break;
                case ModePhase.Card:
                    UpdateCardPhase();
                    break;
            }
        }

        private bool IsInActiveBattle =>
            _battle.ActiveRoom != null &&
            _battle.Context != null &&
            _battle.Context.BattleResult == BattleResult.None;

        private void UpdateActionPhase()
        {
            bool canEnter = IsInActiveBattle &&
                _policy.CanEnterCardMode(_battle.Context.ActionModeElapsedTime, CollectCandidates(), isTransitioning: false);

            SetHint(canEnter ? "TAB — 카드 모드 진입 가능" : null);

            if (canEnter && _requestCardMode.WasPressedThisFrame())
            {
                BeginTargetSelection();
            }
        }

        private void UpdateTargetSelectionPhase()
        {
            // 선택 중 전투 종료·후보 소멸(적 전멸)·플레이어 사망 시 자동 취소 (M4 예외 조건)
            if (!IsInActiveBattle || CollectCandidates() == 0)
            {
                CancelTargetSelection();
                return;
            }

            if (_cancel.WasPressedThisFrame())
            {
                CancelTargetSelection();
                return;
            }

            if (_confirmTarget.WasPressedThisFrame())
            {
                Vector2 mouseWorld = _camera.ScreenToWorldPoint(_point.ReadValue<Vector2>());
                int index = TargetSelectionMath.FindNearestIndex(mouseWorld, _candidatePositions, _targetPickRadius);
                if (index >= 0)
                {
                    EnterCardMode(_candidates[index]);
                }
            }
        }

        private void UpdateCardPhase()
        {
            // MODE-011: 카드 대상 사망 → 다음 프레임에 자동 복귀 (카드 사용 콜백 안에서 UI를 해제하지 않기 위해 지연)
            if (_pendingAutoReturn)
            {
                _pendingAutoReturn = false;
                Debug.Log("[BattleModeController] 카드 대상 사망 — 액션 모드 자동 복귀");
                ReturnToActionMode();
                return;
            }

            if (!_requestActionMode.WasPressedThisFrame())
            {
                return;
            }

            BattleContext context = _battle.Context;

            // 승패가 이미 결정됐으면 조건·비용 없이 복귀 허용 (게임오버/승리 화면은 M7)
            if (context == null || context.BattleResult != BattleResult.None)
            {
                ReturnToActionMode();
                return;
            }

            int currentEnergy = _cardDuel != null && _cardDuel.Deck != null ? _cardDuel.Deck.CurrentEnergy : 0;
            bool canReturn = _policy.CanReturnToActionMode(
                context.CardModeCompletedTurns, currentEnergy, context.IsCardTurnResolving);

            if (!canReturn)
            {
                SetHint($"복귀 불가 — 완료 턴 {context.CardModeCompletedTurns}/{_policy.CardTurnsBeforeActionMode}, 에너지 {currentEnergy}/{_policy.ActionModeEnergyCost}");
                return;
            }

            if (_cardDuel.TrySpendReturnCost(_policy.ActionModeEnergyCost))
            {
                ReturnToActionMode();
            }
        }

        private void BeginTargetSelection()
        {
            _phase = ModePhase.TargetSelection;
            _battle.Context.CurrentBattleMode = BattleMode.CardTargetSelection;

            // 액션 입력은 유지하되(이동·대시로 회피 가능) 사격만 차단 — 좌클릭이 대상 선택과 겹치기 때문.
            // 플레이어를 포함한 전체가 같은 배율로 느려진다 (균일 슬로우).
            _player.SuppressCombatInput = true;
            _cardMap.Enable();
            _timeScale.RequestBulletTime();
            SetHint("적 클릭 — 대상 선택 / ESC — 취소 (이동·대시로 회피 가능)");
            Debug.Log("[BattleModeController] 대상 선택 시작 (불릿 타임)");
        }

        private void CancelTargetSelection()
        {
            _phase = ModePhase.Action;
            if (_battle.Context != null)
            {
                _battle.Context.CurrentBattleMode = BattleMode.ActionMode;
            }

            _player.SuppressCombatInput = false;
            _cardMap.Disable();
            _actionMap.Enable();
            _timeScale.RequestNormalTime();
            SetHint(null);
            Debug.Log("[BattleModeController] 대상 선택 취소 — 액션 모드 복귀");
        }

        private void EnterCardMode(EnemyController target)
        {
            _phase = ModePhase.Card;
            BattleContext context = _battle.Context;
            context.CurrentBattleMode = BattleMode.CardMode;
            context.SelectedCardTarget = target.State;
            context.IsCardDuelActive = true;

            _player.SuppressCombatInput = false;
            _actionMap.Disable();   // 카드 모드에서는 액션 입력 완전 차단

            // 탄환·적 패턴은 timeScale 0으로 보존 정지 — 복귀 시 중단 지점부터 재개 (TECH 16.2)
            _timeScale.RequestWorldFreeze();

            Vector2 focus = ((Vector2)_player.transform.position + (Vector2)target.transform.position) / 2f;
            _cameraController.SetFocusOverride(focus);

            if (_cardModePanel != null)
            {
                _cardModePanel.SetActive(true);
            }

            // 카드 세션 시작 (CARD-009: 진입마다 덱 재구성). 적 의도는 대상의 EnemyActionData를 그대로 사용 —
            // 카드 의도와 액션 탄막이 같은 에셋을 공유하는 설계 (TECH 16.1).
            EnemyActionData cardIntent = GetCardIntent(target);
            bool duelStarted = _cardDuel != null && cardIntent != null && _cardDuel.StartDuel(context, cardIntent);
            if (!duelStarted)
            {
                Debug.LogError("[BattleModeController] 카드 세션 시작 실패 — 액션 모드로 복구", this);
                ReturnToActionMode();
                return;
            }

            // MODE-011: 대상 사망 감지
            _cardTargetState = target.State;
            _cardTargetState.OnDied += HandleCardTargetDied;

            SetHint(null);
            Debug.Log($"[BattleModeController] 카드 모드 진입 — 대상: {target.State.EnemyId}");
        }

        private static EnemyActionData GetCardIntent(EnemyController target)
        {
            EnemyData data = target.Data;
            if (data == null || data.ActionList == null || data.ActionList.Length == 0)
            {
                return null;
            }

            return data.ActionList[0];
        }

        private void HandleCardTargetDied()
        {
            if (_phase == ModePhase.Card)
            {
                _pendingAutoReturn = true;
            }
        }

        private void ReturnToActionMode()
        {
            _phase = ModePhase.Action;
            BattleContext context = _battle.Context;
            if (context != null)
            {
                context.CurrentBattleMode = BattleMode.ActionMode;
                context.SelectedCardTarget = null;
                context.IsCardDuelActive = false;
                context.ActionModeElapsedTime = 0f;   // 액션 모드 시간 초기화 (M5 요구사항)
            }

            if (_cardModePanel != null)
            {
                _cardModePanel.SetActive(false);
            }

            if (_cardTargetState != null)
            {
                _cardTargetState.OnDied -= HandleCardTargetDied;
                _cardTargetState = null;
            }

            _pendingAutoReturn = false;
            _cardDuel?.EndDuel();

            _player.SuppressCombatInput = false;
            _cameraController.ClearFocusOverride();
            _cardMap.Disable();
            _actionMap.Enable();
            _timeScale.RequestNormalTime();
            SetHint(null);
            Debug.Log("[BattleModeController] 액션 모드 복귀 — 탄환·패턴 재개");
        }

        /// <summary>검색 반경 내 생존 적 후보를 수집하고 수를 반환한다.</summary>
        private int CollectCandidates()
        {
            _candidates.Clear();
            _candidatePositions.Clear();

            Room room = _battle.ActiveRoom;
            if (room == null)
            {
                return 0;
            }

            Vector2 playerPosition = _player.transform.position;
            IReadOnlyList<EnemyController> enemies = room.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyController enemy = enemies[i];
                if (enemy == null || enemy.State == null || enemy.State.IsDead)
                {
                    continue;
                }

                Vector2 enemyPosition = enemy.transform.position;
                if (TargetSelectionMath.IsWithinRadius(playerPosition, enemyPosition, _targetSearchRadius))
                {
                    _candidates.Add(enemy);
                    _candidatePositions.Add(enemyPosition);
                }
            }

            return _candidates.Count;
        }

        private void SetHint(string hint)
        {
            if (_hintText == null || _currentHint == hint)
            {
                return;
            }

            _currentHint = hint;
            _hintText.text = hint ?? string.Empty;
        }
    }
}
