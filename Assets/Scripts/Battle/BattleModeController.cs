using System;
using System.Collections.Generic;
using Game.ActionMode;
using Game.Cards;
using Game.Cards.Presentation;
using Game.Core.Runtime;
using Game.Enemies;
using Game.GameFlow;
using Game.Infrastructure;
using Game.Infrastructure.Randomness;
using Game.UI;
using Game.UI.Cards;
using Game.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Battle
{
    /// <summary>
    /// Owns action/card input, time, camera, card-session, and enemy-suppression
    /// transitions for one active room battle.
    /// </summary>
    public sealed class BattleModeController : MonoBehaviour
    {
        private enum ModePhase
        {
            Action,
            TargetSelection,
            Card,
            Terminal
        }

        [SerializeField] private ActionBattleController _battle;
        [SerializeField] private PlayerActionController _player;
        [SerializeField] private ActionCameraController _cameraController;
        [SerializeField] private InputActionAsset _inputActions;
        [SerializeField] private TimeScaleController _timeScale;
        [SerializeField] private CardDuelRunner _cardDuel;
        [SerializeField] private BasicAttackCardCatalog _basicAttackCardCatalog;
        [SerializeField] private ActionHudPresenter _actionHud;

        [Tooltip("대상 선택 중 마우스가 가리키는 적 위에 뜨는 화살표")]
        [SerializeField] private CardTargetArrowIndicator _targetArrow;

        [Tooltip("대상 선택 안내 배너 (상단 TARGET SELECT 라벨 + 하단 리본)")]
        [SerializeField] private TargetSelectPromptView _targetPrompt;

        [Tooltip("액션 모드 하단 힌트 리본 (TAB 키캡 + 상태 문구) — 없으면 텍스트 폴백")]
        [SerializeField] private ActionModeHintView _actionHint;

        [Tooltip("카드 모드 UI 컨테이너 (배경 + 카드 HUD)")]
        [SerializeField] private GameObject _cardModePanel;
        [SerializeField] private CardBattleHudPresenter _cardBattleHud;
        [SerializeField] private CardData[] _starterDeck;
        [SerializeField] private TMP_Text _hintText;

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

        [Min(0.1f)]
        [SerializeField] private float _targetPickRadius = 1.5f;

        private readonly List<EnemyController> _candidates =
            new List<EnemyController>();
        private readonly List<Vector2> _candidatePositions =
            new List<Vector2>();
        private readonly List<IDisposable> _suppressionLeases =
            new List<IDisposable>();
        private readonly BasicAttackDeckResolver _basicAttackDeckResolver =
            new BasicAttackDeckResolver();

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
        private CardModeSession _cardSession;
        private CardModeTransitionCommit _exitCommit;
        private CombatantBlockRuntimeRegistry _blockRuntimeRegistry;
        private BattleContext _blockRuntimeContext;
        private EnemyState _subscribedTarget;
        private Action _targetDiedHandler;
        private int _nextSessionGeneration;
        private int _activeSessionGeneration;
        private int _pendingDeathGeneration;
        private bool _hasPendingTargetDeath;
        private bool _isTransitioning;
        private bool _isShuttingDown;
        private bool _sessionOwnedByCardDuel;
        private bool _isSubscribedToActionTime;

        private int _escapeConsumedFrame = -1;

        public bool HasActiveCardSession => _cardSession != null;

        /// <summary>대상 선택 페이즈 여부 — 이때 ESC는 선택 취소로 소비된다.</summary>
        public bool IsSelectingTarget => _phase == ModePhase.TargetSelection;

        /// <summary>
        /// 이번 프레임의 ESC가 대상 선택 취소로 이미 소비됐는지 —
        /// 일시정지 컨트롤러가 같은 프레임에 정지를 여는 것을 막는다 (Update 순서 무관).
        /// </summary>
        public bool ConsumedEscapeThisFrame =>
            _escapeConsumedFrame == Time.frameCount;

        /// <summary>
        /// 진행 중인 카드 세션 (없으면 null). 튜토리얼 등 외부 관찰자가 카드 이벤트를
        /// 구독할 때 쓴다 — 세션 수명은 이 컨트롤러가 소유하므로 보관하지 말 것.
        /// </summary>
        public CardModeSession ActiveCardSession => _cardSession;
        public bool IsTransitioning => _isTransitioning;
        public int SuppressionLeaseCount => _suppressionLeases.Count;

        private void OnEnable()
        {
            SubscribeToActionTime();
            if (_cardBattleHud != null)
            {
                _cardBattleHud.OnEnemyTurnPresentationFailed +=
                    HandleEnemyTurnPresentationFailed;
            }
        }

        private void Awake()
        {
            _policy = new BattleModePolicy(_actionSecondsBeforeCardMode, _cardTurnsBeforeActionMode, _actionModeEnergyCost);
            _cardBattleHud?.ConfigureActionModeReturn(
                _policy,
                TryReturnToActionMode);
            _camera = Camera.main;

            if (_inputActions == null)
            {
                Debug.LogError(
                    "[BattleModeController] InputActionAsset is not assigned.",
                    this);
                enabled = false;
                return;
            }

            _actionMap = _inputActions.FindActionMap(
                "GameplayAction", throwIfNotFound: true);
            _cardMap = _inputActions.FindActionMap(
                "GameplayCard", throwIfNotFound: true);
            _requestCardMode = _actionMap.FindAction(
                "RequestCardMode", throwIfNotFound: true);
            _confirmTarget = _cardMap.FindAction(
                "ConfirmTarget", throwIfNotFound: true);
            _cancel = _cardMap.FindAction(
                "Cancel", throwIfNotFound: true);
            _requestActionMode = _cardMap.FindAction(
                "RequestActionMode", throwIfNotFound: true);
            _point = _cardMap.FindAction(
                "Point", throwIfNotFound: true);

            _cardModePanel?.SetActive(false);
            _actionHud?.SetActionStatsVisible(true);
            ClearHint();
        }

        private void OnDisable()
        {
            UnsubscribeFromActionTime();
            if (_cardBattleHud != null)
            {
                _cardBattleHud.OnEnemyTurnPresentationFailed -=
                    HandleEnemyTurnPresentationFailed;
            }
            if (!_isShuttingDown && (_cardSession != null || _phase != ModePhase.Action))
            {
                CleanupForComponentShutdown();
            }

            ReleaseSharedPlayerBlockRuntime();
        }

        private void OnDestroy()
        {
            _isShuttingDown = true;
            UnsubscribeFromActionTime();
            CleanupForComponentShutdown();
            ReleaseSharedPlayerBlockRuntime();
            _cardMap?.Disable();
        }

        private void HandleEnemyTurnPresentationFailed(
            CardEnemyTurnPresentationState state,
            CardTurnResult result)
        {
            string failure = result == null
                ? "exception before result"
                : result.FailureReason.ToString();
            Debug.LogError(
                $"[BattleModeController] Enemy turn presentation failed "
                + $"({state}): {failure}",
                this);
            if (_phase == ModePhase.Card && _cardSession != null)
            {
                CleanupCardMode(returnToAction: true, terminal: false);
            }
        }

        private void Update()
        {
            if (_phase == ModePhase.Terminal && IsInActiveBattle)
            {
                ResetForNewBattle();
            }

            if (_phase != ModePhase.Terminal
                && _battle != null
                && _battle.IsTerminalSimulationLatched)
            {
                CleanupCardMode(returnToAction: false, terminal: true);
                return;
            }

            if (_phase == ModePhase.Card && ProcessCardTerminalOrTargetDeath())
            {
                return;
            }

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
            _battle != null
            && _battle.ActiveRoom != null
            && _battle.Context != null
            && _battle.Context.BattleResult == BattleResult.None
            && !_battle.IsTerminalSimulationLatched;

        private void UpdateActionPhase()
        {
            if (!IsInActiveBattle)
            {
                ClearHint();
                return;
            }

            float elapsedSeconds = _battle.Context.ActionModeElapsedTime;
            int candidateCount = CollectCandidates();
            bool hasCooldownBypass =
                _battle.Context.HasCardModeCooldownBypass;
            // 보스 봉인기(패턴): 봉인 중에는 카드 모드 진입이 막힌다.
            bool isModeSwitchSealed = _battle.Context.IsModeSwitchSealed;
            bool canEnter = _policy.CanEnterCardMode(
                elapsedSeconds,
                candidateCount,
                _isTransitioning,
                hasCooldownBypass,
                isModeSwitchSealed);

            PresentActionPhaseHint(
                elapsedSeconds,
                candidateCount,
                hasCooldownBypass,
                isModeSwitchSealed);
            if (canEnter && _requestCardMode.WasPressedThisFrame())
            {
                BeginTargetSelection();
            }
        }

        /// <summary>
        /// 액션 페이즈 힌트 표시 — 리본 뷰가 배선된 씬(Game·Tutorial)은 키캡 리본으로,
        /// 아니면(개발 씬) 기존 텍스트 한 줄로 보여준다.
        /// </summary>
        private void PresentActionPhaseHint(
            float elapsedSeconds,
            int candidateCount,
            bool hasCooldownBypass,
            bool isModeSwitchSealed)
        {
            if (_actionHint == null)
            {
                SetHint(isModeSwitchSealed
                    ? "Mode switch SEALED!"
                    : BuildActionPhaseHint(
                        elapsedSeconds,
                        _policy.ActionSecondsBeforeCardMode,
                        candidateCount,
                        _isTransitioning,
                        _targetSearchRadius,
                        hasCooldownBypass));
                return;
            }

            SetHint(null);
            if (isModeSwitchSealed)
            {
                _actionHint.ShowWarning("모드 전환 봉인!");
                return;
            }

            if (_isTransitioning)
            {
                _actionHint.ShowStatus("카드 모드 전환 중…");
                return;
            }

            bool timerReady = elapsedSeconds >= _policy.ActionSecondsBeforeCardMode
                || hasCooldownBypass;
            bool enemyReady = candidateCount > 0;
            if (timerReady && enemyReady)
            {
                _actionHint.ShowReady("카드 모드 진입");
                return;
            }

            if (!timerReady)
            {
                int remainingSeconds = Mathf.CeilToInt(Mathf.Max(
                    0f, _policy.ActionSecondsBeforeCardMode - elapsedSeconds));
                _actionHint.ShowStatus(enemyReady
                    ? $"카드 모드까지 {remainingSeconds}초"
                    : $"카드 모드까지 {remainingSeconds}초 · 주변에 적 필요");
                return;
            }

            _actionHint.ShowStatus("주변에 적이 없습니다");
        }

        private static string BuildActionPhaseHint(
            float elapsedSeconds,
            float requiredSeconds,
            int candidateCount,
            bool isTransitioning,
            float targetSearchRadius,
            bool hasCooldownBypass)
        {
            if (isTransitioning)
            {
                return "Card mode: switching...";
            }

            bool timerReady =
                elapsedSeconds >= requiredSeconds || hasCooldownBypass;
            bool enemyReady = candidateCount > 0;
            if (timerReady && enemyReady)
            {
                return "TAB: enter card mode";
            }

            int remainingSeconds = Mathf.CeilToInt(
                Mathf.Max(0f, requiredSeconds - elapsedSeconds));
            string timerStatus = timerReady
                ? "ready"
                : $"{remainingSeconds}s remaining";
            string enemyStatus = enemyReady
                ? "detected"
                : FormattableString.Invariant(
                    $"required (within {targetSearchRadius:0.#}m)");
            return $"Card mode: {timerStatus} | Nearby enemy: {enemyStatus}";
        }

        private void UpdateTargetSelectionPhase()
        {
            if (!IsInActiveBattle || CollectCandidates() == 0)
            {
                CancelTargetSelection();
                return;
            }

            // 대상 선택 도중 봉인이 걸리면 진입을 중단한다 — 봉인 중 카드 모드 진입 금지.
            if (_battle.Context.IsModeSwitchSealed)
            {
                CancelTargetSelection();
                return;
            }

            if (_cancel.WasPressedThisFrame())
            {
                // 이 ESC는 선택 취소로 소비 — 일시정지 컨트롤러가 중복 반응하지 않게 기록
                _escapeConsumedFrame = Time.frameCount;
                CancelTargetSelection();
                return;
            }

            // 확정 전에도 매 프레임 호버 대상을 계산해 화살표로 보여준다 —
            // 클릭 시 실제로 선택될 적과 같은 판정(FindNearestIndex)을 공유한다.
            Vector2 mouseWorld =
                _camera.ScreenToWorldPoint(_point.ReadValue<Vector2>());
            int index = TargetSelectionMath.FindNearestIndex(
                mouseWorld, _candidatePositions, _targetPickRadius);
            UpdateTargetArrow(index);

            if (!_confirmTarget.WasPressedThisFrame())
            {
                return;
            }

            if (index >= 0)
            {
                EnterCardMode(_candidates[index]);
            }
        }

        private void UpdateCardPhase()
        {
            if (_cardSession == null || !_requestActionMode.WasPressedThisFrame())
            {
                return;
            }

            TryReturnToActionMode();
        }

        public bool TryReturnToActionMode()
        {
            if (_phase != ModePhase.Card || _cardSession == null)
            {
                return false;
            }

            if (_cardBattleHud != null && _cardBattleHud.IsPileModalOpen)
            {
                return false;
            }

            if (!_exitCommit.TryCommitManual(_isTransitioning))
            {
                return false;
            }

            _cardSession.CardTurnController
                .ResetPatternForSuccessfulManualExit();

            _isTransitioning = true;
            _battle.Context.CurrentBattleMode =
                BattleMode.ModeTransitionToAction;
            CleanupCardMode(returnToAction: true, terminal: false);
            return true;
        }

        private void BeginTargetSelection()
        {
            _phase = ModePhase.TargetSelection;
            _battle.Context.CurrentBattleMode = BattleMode.CardTargetSelection;
            _actionHud?.SetActionStatsVisible(false);
            _player.SuppressCombatInput = true;
            _cardMap.Enable();
            _timeScale.RequestBulletTime();
            ClearHint();
            _targetPrompt?.Show();
        }

        private void UpdateTargetArrow(int candidateIndex)
        {
            if (_targetArrow == null)
            {
                return;
            }

            if (candidateIndex < 0)
            {
                _targetArrow.Hide();
                return;
            }

            _targetArrow.ShowOver(_candidatePositions[candidateIndex]);
        }

        private void CancelTargetSelection()
        {
            _phase = ModePhase.Action;
            if (_battle != null && _battle.Context != null)
            {
                _battle.Context.CurrentBattleMode = BattleMode.ActionMode;
            }

            _targetArrow?.Hide();
            _targetPrompt?.Hide();
            _actionHud?.SetActionStatsVisible(true);
            _player.SuppressCombatInput = false;
            _cardMap.Disable();
            _actionMap.Enable();
            _timeScale.RequestNormalTime();
            ClearHint();
        }

        private void EnterCardMode(EnemyController target)
        {
            if (_isTransitioning || !CanCreateSession(target))
            {
                return;
            }

            _targetArrow?.Hide();
            _targetPrompt?.Hide();

            EnemyCardPatternData enemyCardPattern = target.Data.CardPattern;
            if (enemyCardPattern == null)
            {
                Debug.LogError(
                    "[BattleModeController] Card pattern preflight failed for '"
                    + target.Data.Id + "': no card pattern is assigned.",
                    target);
                CancelTargetSelection();
                return;
            }

            EnemyCardPatternValidationResult validation =
                EnemyCardPatternValidator.Validate(enemyCardPattern);
            if (!validation.IsValid)
            {
                Debug.LogError(
                    "[BattleModeController] Card pattern preflight failed for '"
                    + target.Data.Id + "': " + validation.Error,
                    target);
                CancelTargetSelection();
                return;
            }

            _isTransitioning = true;
            BattleContext context = _battle.Context;
            int previousCompletedTurns = context.CardModeCompletedTurns;
            bool previousResolving = context.IsCardTurnResolving;
            float previousActionElapsedTime = context.ActionModeElapsedTime;
            context.CurrentBattleMode = BattleMode.ModeTransitionToCard;
            context.SelectedCardTarget = target.State;
            context.IsCardDuelActive = true;

            try
            {
                // 현재 순환 중인 액션을 카드 세션 의도로 사용한다 — 액션 모드 탄막과 카드 모드
                // 의도가 같은 행동을 가리키게 정합 (미초기화 시 첫 행동으로 폴백).
                EnemyActionData enemyAction = target.CurrentAction != null
                    ? target.CurrentAction
                    : target.Data.ActionList[0];
                BlockRuntime playerBlockRuntime =
                    EnsureSharedPlayerBlockRuntime(context);
                BlockRuntime enemyBlockRuntime =
                    EnsureSharedEnemyBlockRuntime(context, target.State);
                CardModeSession session;
                if (_cardDuel != null)
                {
                    if (!_cardDuel.StartDuel(
                            context,
                            target.State,
                            enemyAction,
                            enemyCardPattern,
                            _battle.WeaponInventory,
                            _battle.DamageResolver,
                            _basicAttackCardCatalog,
                            _basicAttackDeckResolver,
                            playerBlockRuntime,
                            enemyBlockRuntime))
                    {
                        throw new InvalidOperationException(
                            "Card duel runner could not start the new session.");
                    }

                    session = _cardDuel.Session;
                    _sessionOwnedByCardDuel = true;
                }
                else
                {
                    var initializer = new CardModeSessionInitializer(
                        _battle.DamageResolver,
                        _basicAttackCardCatalog,
                        _basicAttackDeckResolver);
                    session = initializer.Create(
                        context,
                        _starterDeck,
                        _battle.WeaponInventory,
                        target.State,
                        enemyAction,
                        enemyCardPattern,
                        new SessionRandomProvider(),
                        playerBlockRuntime,
                        enemyBlockRuntime);

                    if (!_cardBattleHud.Bind(
                            context,
                            session.DeckRuntime,
                            session.CardBattleController,
                            session.CardTurnController))
                    {
                        session.Dispose();
                        throw new InvalidOperationException(
                            "Card battle HUD could not bind to the new session.");
                    }

                    _sessionOwnedByCardDuel = false;
                }

                _cardSession = session;
                _exitCommit = new CardModeTransitionCommit(
                    context,
                    session.DeckRuntime,
                    session.CardTurnController,
                    _policy);
                _cardBattleHud?.ConfigureActionModeReturn(
                    _policy,
                    TryReturnToActionMode);
                _activeSessionGeneration = ++_nextSessionGeneration;
                SubscribeToTargetDeath(target.State, _activeSessionGeneration);
                AcquireNonSelectedSuppression(target);

                _phase = ModePhase.Card;
                _actionHud?.SetActionStatsVisible(false);
                _player.SuppressCombatInput = false;
                _actionMap.Disable();
                // Card mode owns its input map after the transition commits.
                // Do not rely on target selection having enabled it earlier.
                _cardMap.Enable();
                _timeScale.RequestWorldFreeze();
                Vector2 focus =
                    ((Vector2)_player.transform.position
                    + (Vector2)target.transform.position) / 2f;
                _cameraController.SetFocusOverride(focus);
                // Commit CardMode immediately before the prepared HUD becomes active so
                // its OnEnable refresh evaluates card interaction against the final mode.
                context.CurrentBattleMode = BattleMode.CardMode;
                _cardModePanel?.SetActive(true);
                ClearHint();
                if (!session.TryCommitWeaponRecovery(out string recoveryError))
                {
                    throw new InvalidOperationException(recoveryError);
                }

                // Consume only after the session, camera, HUD, and final mode
                // state have all committed successfully.
                context.ConsumeCardModeCooldownBypass();
                _isTransitioning = false;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                CleanupCardMode(returnToAction: true, terminal: false);
                context.CardModeCompletedTurns = previousCompletedTurns;
                context.IsCardTurnResolving = previousResolving;
                context.ActionModeElapsedTime = previousActionElapsedTime;
            }
        }

        private bool CanCreateSession(EnemyController target)
        {
            return target != null
                && target.State != null
                && !target.State.IsDead
                && target.Data != null
                && target.Data.ActionList != null
                && target.Data.ActionList.Length > 0
                && target.Data.ActionList[0] != null
                && _battle != null
                && _battle.WeaponInventory != null
                && _battle.DamageResolver != null
                && _basicAttackCardCatalog != null
                && ((_cardDuel != null && _cardDuel.CanStartDuel)
                    || (_starterDeck != null
                        && _starterDeck.Length >= CardTurnController.CardsPerTurn
                        && _cardBattleHud != null));
        }

        private void SubscribeToTargetDeath(EnemyState target, int generation)
        {
            _subscribedTarget = target;
            _targetDiedHandler = () =>
            {
                _hasPendingTargetDeath = true;
                _pendingDeathGeneration = generation;
            };
            target.OnDied += _targetDiedHandler;
        }

        private bool ProcessCardTerminalOrTargetDeath()
        {
            BattleContext context = _battle.Context;
            if (context == null)
            {
                CleanupCardMode(returnToAction: false, terminal: true);
                return true;
            }

            if (context.BattleResult != BattleResult.None
                || context.PlayerState.IsDead)
            {
                context.EvaluateBattleResult();
                CleanupCardMode(returnToAction: false, terminal: true);
                return true;
            }

            if (!_hasPendingTargetDeath)
            {
                return false;
            }

            int pendingGeneration = _pendingDeathGeneration;
            _hasPendingTargetDeath = false;
            _pendingDeathGeneration = 0;
            if (pendingGeneration != _activeSessionGeneration
                || _subscribedTarget == null
                || !_subscribedTarget.IsDead)
            {
                return false;
            }

            BattleResult result = context.EvaluateBattleResult();
            if (result != BattleResult.None)
            {
                CleanupCardMode(returnToAction: false, terminal: true);
            }
            else
            {
                _exitCommit.TryCommitAutomatic();
                _isTransitioning = true;
                context.CurrentBattleMode =
                    BattleMode.ModeTransitionToAction;
                CleanupCardMode(returnToAction: true, terminal: false);
                // A nonterminal target death guarantees at least one survivor.
                context.GrantCardModeCooldownBypass();
            }

            return true;
        }

        private void AcquireNonSelectedSuppression(EnemyController selected)
        {
            Room room = _battle.ActiveRoom;
            IReadOnlyList<EnemyController> enemies = room.Enemies;
            BattleContext context = _battle.Context;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyController enemy = enemies[i];
                if (enemy == null
                    || ReferenceEquals(enemy, selected)
                    || enemy.State == null
                    || enemy.State.IsDead)
                {
                    continue;
                }

                _suppressionLeases.Add(enemy.AcquireSimulationSuppression());
                context.FrozenNonSelectedEnemies.Add(enemy.State);
            }
        }

        private void CleanupCardMode(bool returnToAction, bool terminal)
        {
            if (terminal)
            {
                _battle?.LatchTerminalSimulation();
            }

            UnsubscribeFromTargetDeath();
            if (_sessionOwnedByCardDuel)
            {
                _cardDuel?.EndDuel();
                // The runner normally owns disposal, but it may already have been
                // disabled or destroyed before this controller is cleaned up.
                _cardSession?.Dispose();
            }
            else
            {
                if (_cardBattleHud != null)
                {
                    _cardBattleHud.Unbind();
                }

                _cardSession?.Dispose();
            }

            _cardSession = null;
            _exitCommit = null;
            _sessionOwnedByCardDuel = false;
            ReleaseSuppression();

            BattleContext context = _battle != null ? _battle.Context : null;
            if (context != null)
            {
                context.SelectedCardTarget = null;
                context.IsCardDuelActive = false;
                context.IsCardTurnResolving = false;
                if (terminal)
                {
                    context.CurrentBattleMode = BattleMode.BattleResolving;
                }
                else if (returnToAction)
                {
                    context.CurrentBattleMode = BattleMode.ActionMode;
                    context.ActionModeElapsedTime = 0f;
                }
            }

            if (_cardModePanel != null)
            {
                _cardModePanel.SetActive(false);
            }
            _targetArrow?.Hide();
            _targetPrompt?.Hide();
            if (_cameraController != null)
            {
                _cameraController.ClearFocusOverride();
            }
            _cardMap?.Disable();
            ClearHint();
            ResetPendingSessionState();
            if (_timeScale != null)
            {
                _timeScale.RequestNormalTime();
            }

            if (terminal)
            {
                _phase = ModePhase.Terminal;
                // 승리(방 클리어) 후에는 다음 방으로 이동하는 동안에도 체력·탄약을 보여야 한다.
                // 패배 시에만 숨긴다 — 게임 오버 연출이 HUD를 이어받는다.
                bool defeated = context != null && context.BattleResult == BattleResult.Defeat;
                _actionHud?.SetActionStatsVisible(!defeated);
                if (_player != null)
                {
                    _player.SuppressCombatInput = true;
                }
                _actionMap?.Disable();
                return;
            }

            _phase = ModePhase.Action;
            _actionHud?.SetActionStatsVisible(true);
            if (_player != null)
            {
                _player.SuppressCombatInput = false;
            }
            _actionMap?.Enable();
            _isTransitioning = false;
            if (returnToAction && isActiveAndEnabled)
            {
                _battle?.NotifyActionModeResumed();
            }
        }

        private void ResetForNewBattle()
        {
            _phase = ModePhase.Action;
            _actionHud?.SetActionStatsVisible(true);
            _isTransitioning = false;
            _player.SuppressCombatInput = false;
            _cardMap.Disable();
            _actionMap.Enable();
            _timeScale.RequestNormalTime();
            ClearHint();
            Debug.Log("[BattleModeController] 액션 모드 복귀 — 탄환·패턴 재개");
        }

        private void CleanupForComponentShutdown()
        {
            bool terminal = _battle != null
                && _battle.Context != null
                && _battle.Context.BattleResult != BattleResult.None;
            CleanupCardMode(returnToAction: !terminal, terminal: terminal);
        }

        private void HandleActionTimeAdvanced(
            float deltaSeconds,
            StatusTimingConfig timingConfig)
        {
            BattleContext context = _battle != null ? _battle.Context : null;
            if (context == null)
            {
                ReleaseSharedPlayerBlockRuntime();
                return;
            }

            EnsureBlockRuntimeRegistry(context).AdvanceActionTime(
                deltaSeconds,
                timingConfig);
        }

        private void SubscribeToActionTime()
        {
            if (_isSubscribedToActionTime || _battle == null)
            {
                return;
            }

            _battle.OnActionTimeAdvanced += HandleActionTimeAdvanced;
            _isSubscribedToActionTime = true;
        }

        private void UnsubscribeFromActionTime()
        {
            if (!_isSubscribedToActionTime)
            {
                return;
            }

            if (_battle != null)
            {
                _battle.OnActionTimeAdvanced -= HandleActionTimeAdvanced;
            }

            _isSubscribedToActionTime = false;
        }

        private BlockRuntime EnsureSharedPlayerBlockRuntime(
            BattleContext context)
        {
            return EnsureBlockRuntimeRegistry(context).GetOrCreate(
                context.PlayerState);
        }

        private BlockRuntime EnsureSharedEnemyBlockRuntime(
            BattleContext context,
            EnemyState enemy)
        {
            return EnsureBlockRuntimeRegistry(context).GetOrCreate(enemy);
        }

        private CombatantBlockRuntimeRegistry EnsureBlockRuntimeRegistry(
            BattleContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (_blockRuntimeRegistry != null
                && ReferenceEquals(_blockRuntimeContext, context))
            {
                return _blockRuntimeRegistry;
            }

            ReleaseSharedPlayerBlockRuntime();
            _blockRuntimeContext = context;
            _blockRuntimeRegistry =
                new CombatantBlockRuntimeRegistry(context);
            return _blockRuntimeRegistry;
        }

        private void ReleaseSharedPlayerBlockRuntime()
        {
            _blockRuntimeRegistry?.Dispose();
            _blockRuntimeRegistry = null;
            _blockRuntimeContext = null;
        }

        private void UnsubscribeFromTargetDeath()
        {
            if (_subscribedTarget != null && _targetDiedHandler != null)
            {
                _subscribedTarget.OnDied -= _targetDiedHandler;
            }

            _subscribedTarget = null;
            _targetDiedHandler = null;
        }

        private void ReleaseSuppression()
        {
            for (int i = _suppressionLeases.Count - 1; i >= 0; i--)
            {
                _suppressionLeases[i]?.Dispose();
            }
            _suppressionLeases.Clear();

            if (_battle != null && _battle.Context != null)
            {
                _battle.Context.FrozenNonSelectedEnemies.Clear();
            }
        }

        private void ResetPendingSessionState()
        {
            _hasPendingTargetDeath = false;
            _pendingDeathGeneration = 0;
            _activeSessionGeneration = 0;
        }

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
                if (TargetSelectionMath.IsWithinRadius(
                        playerPosition, enemyPosition, _targetSearchRadius))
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

        /// <summary>텍스트 폴백 힌트와 리본 힌트 뷰를 함께 숨긴다.</summary>
        private void ClearHint()
        {
            SetHint(null);
            _actionHint?.Hide();
        }
    }
}
