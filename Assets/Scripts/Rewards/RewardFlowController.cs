using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Game.Battle;
using Game.Cards;
using Game.Core.Runtime;
using Game.GameFlow;
using Game.GameFlow.ProceduralLevel;
using Game.Infrastructure;
using Game.Infrastructure.Randomness;
using Game.UI.Rewards;
using Game.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Rewards
{
    /// <summary>
    /// 방 클리어 보상 흐름 조립자 (GAME_DESIGN의 RewardController, M7 / CONTENT_DATA 9.1).
    /// ActionBattleController.OnRoomCleared를 구독하되 패널을 바로 열지 않는다 —
    /// 마지막 적 처치 직후 사격 클릭이 보상 오선택으로 이어지는 것을 막기 위해,
    /// 클리어된 방 중앙에 보상 상자(RewardChest)를 등장시키고 플레이어가 상자에
    /// 접촉했을 때 후보를 굴려 카드 모드와 같은 일시정지 패턴(액션 입력맵 비활성 +
    /// 월드 정지)으로 선택 패널을 연다.
    /// 카드 듀얼 중 클리어되면(카드 데미지로 마지막 적 처치) 듀얼이 액션 모드로
    /// 복귀한 다음 프레임에 상자를 등장시킨다 — 입력맵·타임스케일 소유권 충돌 방지.
    /// </summary>
    public sealed class RewardFlowController : MonoBehaviour
    {
        [SerializeField] private ActionBattleController _battle;
        [SerializeField] private CardDuelRunner _cardDuel;
        [SerializeField] private TimeScaleController _timeScale;
        [SerializeField] private InputActionAsset _inputActions;
        [SerializeField] private RewardTableData _rewardTable;

        [Tooltip("보스 방 클리어 시 사용하는 테이블 (CONTENT_DATA 9.2). 비우면 일반 테이블로 대체")]
        [SerializeField] private RewardTableData _bossRewardTable;

        [SerializeField] private RewardPanelPresenter _panel;
        [SerializeField] private CardRemovalPanelPresenter _cardRemovalPanel;
        [SerializeField] private RewardRemovalPolicyData _removalPolicy;

        [Tooltip("클리어된 방 중앙에 등장하는 보상 상자 — 접촉 시 선택 패널이 열린다")]
        [SerializeField] private RewardChest _chest;

        private InputActionMap _actionMap;
        private BattleContext _pendingContext;
        private BattleContext _armedContext;
        private BattleContext _panelContext;
        private Vector3 _armedChestPosition;
        private bool _pendingIsBossRoom;
        private RewardSourceKind _pendingRewardSource;
        private int _pendingReadyFrames;
        private bool _isPanelOpen;
        private RewardOpportunityCompletionToken _rewardOpportunityToken;
        private string _armedSafeChestRoomId;
        private Vector3 _armedSafeChestPosition;
        private System.Action _safeChestCompleted;
        private ActiveRewardContext _activeReward;
        private static readonly Queue<PendingCompletionDelivery>
            PendingCompletionDeliveries =
                new Queue<PendingCompletionDelivery>();
        private static bool _isDeliveringCompletionNotifications;
        private System.Action _beforeTokenCommitForTests;
        private System.Action _afterTokenCommitForTests;
        private PlayerDeck _playerDeckOverrideForTests;
        private DeckRuntime _deckRuntimeOverrideForTests;

        public event System.Action OnBossRewardCompleted;

        private enum RewardUiState
        {
            Offering,
            SelectingRemoval,
            ConfirmingRemoval,
            Resolving,
            Closed
        }

        private sealed class ActiveRewardContext
        {
            public ActiveRewardContext(
                RewardOpportunityCompletionToken token,
                RewardSourceKind source,
                BattleContext battleContext,
                string safeChestRoomId,
                Action safeChestCompleted)
            {
                Token = token;
                Source = source;
                BattleContext = battleContext;
                SafeChestRoomId = safeChestRoomId;
                SafeChestCompleted = safeChestCompleted;
                UiState = RewardUiState.Offering;
            }

            public RewardOpportunityCompletionToken Token { get; }
            public RewardSourceKind Source { get; }
            public BattleContext BattleContext { get; }
            public string SafeChestRoomId { get; }
            public Action SafeChestCompleted { get; }
            public IReadOnlyList<RewardCandidate> Candidates { get; set; }
            public RewardUiState UiState { get; set; }
            public bool InputLatched { get; set; }
            public bool TokenCommitted { get; set; }
            public bool InternalCommitCompleted { get; set; }
        }

        private readonly struct PendingCompletionDelivery
        {
            public PendingCompletionDelivery(long runGeneration, Action callback)
            {
                RunGeneration = runGeneration;
                Callback = callback;
            }

            public long RunGeneration { get; }
            public Action Callback { get; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPendingCompletionDeliveries()
        {
            PendingCompletionDeliveries.Clear();
            _isDeliveringCompletionNotifications = false;
        }

        private void OnEnable()
        {
            RetryPendingCompletionNotifications();
        }

        private void Start()
        {
            if (_battle == null || _cardDuel == null || _timeScale == null
                || _inputActions == null || _rewardTable == null || _panel == null
                || _cardRemovalPanel == null || _removalPolicy == null)
            {
                Debug.LogError("[RewardFlowController] 필수 참조 미설정 — 씬 셋업 메뉴를 다시 실행하세요", this);
                enabled = false;
                return;
            }

            if (!_rewardTable.TryValidate(out string tableError))
            {
                Debug.LogError($"[RewardFlowController] 보상 테이블 검증 실패: {tableError}", this);
                enabled = false;
                return;
            }

            if (_bossRewardTable != null
                && !_bossRewardTable.TryValidate(out string bossTableError))
            {
                Debug.LogError(
                    $"[RewardFlowController] 보스 보상 테이블 검증 실패: {bossTableError}", this);
                enabled = false;
                return;
            }

            if (!_removalPolicy.TryValidate(out string removalPolicyError))
            {
                Debug.LogError(
                    $"[RewardFlowController] 카드 제거 보상 정책 검증 실패: {removalPolicyError}",
                    this);
                enabled = false;
                return;
            }

            // 씬 셋업 메뉴를 다시 돌리기 전의 씬에도 상자가 동작하도록 런타임 폴백을 둔다.
            // 폴백 없이 비활성화되면 종결 정리가 건 입력 잠금을 풀 주체가 사라져 플레이어가 굳는다.
            if (_chest == null)
            {
                _chest = RewardChest.CreateRuntimeFallback();
                Debug.LogWarning(
                    "[RewardFlowController] 씬에 보상 상자 미배선 — 런타임 상자로 대체합니다"
                    + " (씬 셋업 메뉴 3을 다시 실행하면 에디터 배치 상자를 사용)", this);
            }

            _actionMap = _inputActions.FindActionMap("GameplayAction", throwIfNotFound: true);
            _battle.OnRoomCleared += HandleRoomCleared;
            _chest.OnOpened += HandleChestOpened;
        }

        /// <summary>
        /// Arms the existing high-grade chest for a non-combat procedural room.
        /// The room identifier is only used to keep the completion callback scoped
        /// to the chest that was actually opened or abandoned.
        /// </summary>
        public bool RequestSafeChestReward(
            string roomId,
            Vector3 chestPosition,
            System.Action onCompleted)
        {
            if (string.IsNullOrEmpty(roomId)
                || onCompleted == null
                || _isPanelOpen
                || _pendingContext != null
                || _armedContext != null
                || _activeReward != null
                || !string.IsNullOrEmpty(_armedSafeChestRoomId)
                || _chest == null
                || _bossRewardTable == null)
            {
                return false;
            }

            _armedSafeChestRoomId = roomId;
            _armedSafeChestPosition = chestPosition;
            _safeChestCompleted = onCompleted;
            _pendingIsBossRoom = true;
            _pendingRewardSource = RewardSourceKind.SafeChest;
            _rewardOpportunityToken = RunProgress.BeginRewardOpportunity();
            _activeReward = new ActiveRewardContext(
                _rewardOpportunityToken,
                RewardSourceKind.SafeChest,
                null,
                roomId,
                onCompleted);
            _chest.AppearAt(chestPosition);
            ResumePlay();
            return true;
        }

        /// <summary>
        /// Completes an unopened procedural chest as a normal abandonment when the
        /// player chooses to leave its room. Stale room IDs cannot affect another chest.
        /// </summary>
        public bool AbandonSafeChestReward(string roomId)
        {
            if (!string.Equals(roomId, _armedSafeChestRoomId, System.StringComparison.Ordinal)
                || _isPanelOpen)
            {
                return false;
            }

            bool completed = CompleteOpportunity(
                RewardOpportunityCompletionKind.UnopenedChestAbandoned);
            if (completed)
            {
                CloseCommittedContextAndQueueNotification(notifyBoss: false);
            }

            return completed;
        }

        /// <summary>
        /// Resolves the currently visible reward as an explicit skip. This is the
        /// same boundary used by the panel callback and keeps callers out of the
        /// controller's private UI implementation details.
        /// </summary>
        public bool TrySkipCurrentReward()
        {
            if (!_isPanelOpen || !_rewardOpportunityToken.IsValid
                || _activeReward == null
                || _activeReward.UiState != RewardUiState.Offering
                || _activeReward.InputLatched)
            {
                return false;
            }

            HandleSkipped();
            return true;
        }

        /// <summary>
        /// Lets generated-room navigation abandon an unopened combat reward chest
        /// when the player leaves that room through a non-combat transition.
        /// </summary>
        public void NotifyRoomTransition()
        {
            if (!_isPanelOpen && _armedContext != null
                && _activeReward != null
                && _activeReward.Source == RewardSourceKind.NormalCombat)
            {
                CompleteArmedOpportunityAsAbandoned();
            }
        }

        /// <summary>
        /// Cancels a reward flow that belongs to a floor being discarded. It does
        /// not complete the opportunity because no player resolution occurred.
        /// </summary>
        public void CancelPendingRewardForFloorRegeneration()
        {
            CancelActiveRewardFlow();
        }

        private void OnDisable()
        {
            CancelActiveRewardFlow();
        }

        private void OnDestroy()
        {
            CancelActiveRewardFlow();

            if (_battle != null)
            {
                _battle.OnRoomCleared -= HandleRoomCleared;
            }

            if (_chest != null)
            {
                _chest.OnOpened -= HandleChestOpened;
            }
        }

        private void Update()
        {
            RetryPendingCompletionNotifications();

            if (_armedContext != null
                && _activeReward != null
                && _activeReward.Source == RewardSourceKind.NormalCombat
                && _battle != null
                && _battle.ActiveRoom != null
                && _battle.LastClearedRoom != null
                && !object.ReferenceEquals(_battle.ActiveRoom, _battle.LastClearedRoom))
            {
                CompleteArmedOpportunityAsAbandoned();
            }

            // 클리어 시 ActionBattleController가 종결 래치로 모드를 BattleResolving으로 바꾸고,
            // BattleModeController가 다음 Update에서 카드 모드 잔재(입력맵·타임스케일)를 정리한다.
            // 그 정리가 끝난 뒤에 상자를 내놓도록 조건 충족 후 한 프레임을 더 기다린다 (소유권 충돌 방지).
            if (_pendingContext == null || _isPanelOpen)
            {
                return;
            }

            bool settled = _pendingContext.CurrentBattleMode == BattleMode.BattleResolving
                && !_pendingContext.IsCardDuelActive;
            if (!settled)
            {
                _pendingReadyFrames = 0;
                return;
            }

            _pendingReadyFrames++;
            if (_pendingReadyFrames < 2)
            {
                return;
            }

            BattleContext context = _pendingContext;
            _pendingContext = null;
            _pendingReadyFrames = 0;
            SpawnChest(context);
        }

        private void HandleRoomCleared(BattleContext context)
        {
            if (context == null || context.RewardGranted || _activeReward != null
                || _isPanelOpen)
            {
                return;
            }

            _pendingContext = context;
            // 상자·패널이 클리어보다 늦게 나오므로 방 종류는 클리어 시점에 붙잡아 둔다.
            bool isBossRoom =
                _battle.LastClearedRoom != null && _battle.LastClearedRoom.IsBossRoom;
            _pendingRewardSource = isBossRoom
                ? RewardSourceKind.BossCombat
                : RewardSourceKind.NormalCombat;
            _pendingIsBossRoom = isBossRoom;
            _pendingReadyFrames = 0;
        }

        private void SpawnChest(BattleContext context)
        {
            RewardSourceKind source = _pendingRewardSource;
            CompleteArmedOpportunityAsAbandoned();

            // 상자가 등장한 순간부터 하나의 보상 기회다. 다음 상자가 이를 대체하면
            // 열지 않은 이전 상자는 정상적인 포기로 정확히 한 번 완료된다.
            _armedContext = context;
            _rewardOpportunityToken = RunProgress.BeginRewardOpportunity();
            _pendingIsBossRoom = source == RewardSourceKind.BossCombat;
            _pendingRewardSource = source;
            _activeReward = new ActiveRewardContext(
                _rewardOpportunityToken,
                source,
                context,
                safeChestRoomId: null,
                safeChestCompleted: null);

            Room cleared = _battle.LastClearedRoom;
            Vector3 position = cleared != null
                && cleared.TryGetComponent(out ProceduralRoomRuntime proceduralRoom)
                    ? proceduralRoom.RewardAnchor
                    : cleared != null
                        ? cleared.transform.position
                        : _battle.Player.transform.position;
            _armedChestPosition = position;
            _chest.AppearAt(position);

            // 상자까지 걸어가야 하므로 종결 정리가 걸어 둔 이동·사격 잠금을 즉시 푼다.
            // (기존에는 패널을 닫을 때 풀었다 — 상자 방식에서는 클리어 직후가 전투 사이 구간이다.)
            ResumePlay();
            Debug.Log("[RewardFlowController] 보상 상자 등장 — 방 중앙에서 개봉 대기");
        }

        private void CompleteArmedOpportunityAsAbandoned()
        {
            if (_armedContext == null && string.IsNullOrEmpty(_armedSafeChestRoomId))
            {
                return;
            }

            bool completed = CompleteOpportunity(
                RewardOpportunityCompletionKind.UnopenedChestAbandoned);
            _armedContext = null;
            if (completed)
            {
                CloseCommittedContextAndQueueNotification(notifyBoss: false);
            }
            else
            {
                CancelActiveRewardFlow();
            }
        }

        private void HandleChestOpened()
        {
            if ((_armedContext == null && string.IsNullOrEmpty(_armedSafeChestRoomId))
                || _isPanelOpen)
            {
                return;
            }

            BattleContext context = _armedContext;
            _armedContext = null;
            OpenPanel(context);
        }

        private void OpenPanel(BattleContext context)
        {
            if (_activeReward == null
                || !_activeReward.Token.IsValid
                || _activeReward.UiState != RewardUiState.Offering)
            {
                return;
            }

            // 열리는 순간 플래그를 세워 같은 전투의 재지급을 차단한다 (BattleContext.RewardGranted, M7).
            if (context != null)
            {
                context.RewardGranted = true;
            }
            _panelContext = context;

            // 보스 방은 보스 테이블(5칸, 총기 1 확정 — CONTENT_DATA 9.2)을 사용한다.
            RewardTableData table = _activeReward.Source != RewardSourceKind.NormalCombat
                && _bossRewardTable != null
                ? _bossRewardTable
                : _rewardTable;

            // 이미 획득한 총기는 후보에서 제외한다. 전부 보유 중이면 확정 총기 슬롯도
            // 강제할 수 없으므로 0으로 낮춘다 (총기 굴림 슬롯은 빈칸 강등 — RewardRoller 규칙).
            List<WeaponData> gunPool = BuildUnownedGunPool(table.GunPool);
            int guaranteedGunSlots = gunPool.Count > 0 ? table.GuaranteedGunSlots : 0;

            var random = new UnityRandomProvider();
            bool hasEligibleRemoval = HasEligibleRemoval(GetPlayerDeck());
            bool includeRemoval = new CardRemovalOfferPolicy(random, _removalPolicy)
                .ShouldInclude(_activeReward.Source, hasEligibleRemoval);

            var roller = new RewardRoller(
                random,
                table.CardPool,
                table.CardProbability,
                table.SlotCount,
                gunPool,
                guaranteedGunSlots);
            IReadOnlyList<RewardCandidate> rolled = roller.Roll(includeRemoval);
            _activeReward.Candidates = new ReadOnlyCollection<RewardCandidate>(
                new List<RewardCandidate>(rolled));

            // 카드 모드와 동일한 일시정지: 액션 입력 차단 + 월드 보존 정지 (TECH 16.2). UI는 unscaled로 동작.
            _actionMap.Disable();
            _timeScale.RequestWorldFreeze();

            if (!ShowOriginalCandidates())
            {
                Debug.LogError("[RewardFlowController] 보상 패널 표시 실패 — 흐름을 건너뜁니다", this);
                CancelActiveRewardFlow();
                return;
            }

            _isPanelOpen = true;

            int selectableCount = 0;
            for (int i = 0; i < _activeReward.Candidates.Count; i++)
            {
                if (_activeReward.Candidates[i].IsSelectable)
                {
                    selectableCount++;
                }
            }

            if (selectableCount == 0)
            {
                Debug.Log("[RewardFlowController] 선택 가능한 보상이 없어 기회를 자동 완료합니다.");
                bool completed = CompleteOpportunity(
                    RewardOpportunityCompletionKind.EmptyCandidateAutoComplete);
                if (completed)
                {
                    CloseCommittedContextAndQueueNotification();
                }
                return;
            }

            Debug.Log($"[RewardFlowController] 보상 선택 시작 — 후보 {_activeReward.Candidates.Count}개");
        }

        private bool ShowOriginalCandidates()
        {
            return _activeReward != null
                && _activeReward.Candidates != null
                && _panel.Show(
                    _activeReward.Candidates,
                    HandleSelected,
                    HandleSkipped);
        }

        private static bool HasEligibleRemoval(PlayerDeck deck)
        {
            if (deck == null)
            {
                return false;
            }

            for (int i = 0; i < deck.Cards.Count; i++)
            {
                if (deck.EvaluateRemovalAt(i).IsEligible)
                {
                    return true;
                }
            }

            return false;
        }

        private List<WeaponData> BuildUnownedGunPool(WeaponData[] gunPool)
        {
            var result = new List<WeaponData>(gunPool != null ? gunPool.Length : 0);
            if (gunPool == null)
            {
                return result;
            }

            WeaponInventory inventory = _battle.WeaponInventory;
            for (int i = 0; i < gunPool.Length; i++)
            {
                WeaponData gun = gunPool[i];
                if (gun != null && !inventory.IsRegistered(gun.Id))
                {
                    result.Add(gun);
                }
            }

            return result;
        }

        private void HandleSelected(RewardCandidate candidate)
        {
            if (!_isPanelOpen || _activeReward == null
                || !_activeReward.Token.IsValid
                || _activeReward.UiState != RewardUiState.Offering
                || _activeReward.InputLatched)
            {
                return;
            }

            if (candidate.Kind == RewardSlotKind.CardRemoval)
            {
                if (!ContainsRemovalCandidate(_activeReward.Candidates))
                {
                    return;
                }

                BeginRemovalSelection();
                return;
            }

            if (!RunProgress.CanCompleteRewardOpportunity(
                    _activeReward.Token,
                    RewardOpportunityCompletionKind.RewardSelected))
            {
                CancelActiveRewardFlow();
                return;
            }

            _activeReward.InputLatched = true;

            bool applied = false;
            if (candidate.Kind == RewardSlotKind.Card && candidate.Card != null)
            {
                _cardDuel.PlayerDeck.Add(candidate.Card);
                applied = true;
                Debug.Log($"[RewardFlowController] 카드 보상 획득: {candidate.Card.DisplayName} — 보유 {_cardDuel.PlayerDeck.Cards.Count}장");
            }
            else if (candidate.Kind == RewardSlotKind.Gun && candidate.Item != null)
            {
                var applyContext = new Game.Items.ItemApplyContext(
                    _battle.Player.PlayerState, _battle.TryEquipWeapon);
                if (candidate.Item.TryApply(applyContext, out string error))
                {
                    applied = true;
                    Debug.Log($"[RewardFlowController] 총기 보상 획득·장착: {candidate.Item.DisplayName}");
                }
                else
                {
                    Debug.LogError($"[RewardFlowController] 총기 보상 적용 실패: {error}", this);
                }
            }

            if (applied)
            {
                bool completed = CompleteOpportunity(
                    RewardOpportunityCompletionKind.RewardSelected);
                if (completed)
                {
                    CloseCommittedContextAndQueueNotification();
                }
            }
            else
            {
                CancelActiveRewardFlow();
            }
        }

        private void BeginRemovalSelection()
        {
            PlayerDeck deck = GetPlayerDeck();
            ActiveRewardContext context = _activeReward;
            if (deck == null || context == null)
            {
                ReturnToOriginalCandidates("카드 제거를 준비하지 못했습니다. 다시 시도해 주세요.");
                return;
            }

            var entries = new PermanentDeckRemovalEvaluation[deck.Cards.Count];
            for (int i = 0; i < entries.Length; i++)
            {
                entries[i] = deck.EvaluateRemovalAt(i);
            }

            _panel.Hide();
            _activeReward.UiState = RewardUiState.SelectingRemoval;
            if (!_cardRemovalPanel.Show(
                    entries,
                    ConfirmRemoval,
                    CancelRemovalSelection,
                    () => HandleRemovalConfirmationStartedForContext(context)))
            {
                ReturnToOriginalCandidates("카드 제거 화면을 열지 못했습니다. 다시 시도해 주세요.");
            }
        }

        private void HandleRemovalConfirmationStarted()
        {
            HandleRemovalConfirmationStartedForContext(_activeReward);
        }

        private void HandleRemovalConfirmationStartedForContext(
            ActiveRewardContext expectedContext)
        {
            ActiveRewardContext context = _activeReward;
            if (context == null
                || !ReferenceEquals(context, expectedContext)
                || !_isPanelOpen
                || context.InputLatched
                || context.UiState != RewardUiState.SelectingRemoval)
            {
                return;
            }

            if (!RunProgress.CanCompleteRewardOpportunity(
                    context.Token,
                    RewardOpportunityCompletionKind.RewardSelected))
            {
                ReturnToOriginalCandidates(
                    "보상 상태가 변경되었습니다. 동일 후보에서 다시 시도해 주세요.");
                return;
            }

            context.UiState = RewardUiState.ConfirmingRemoval;
        }

        private static bool ContainsRemovalCandidate(
            IReadOnlyList<RewardCandidate> candidates)
        {
            for (int i = 0; candidates != null && i < candidates.Count; i++)
            {
                if (candidates[i].Kind == RewardSlotKind.CardRemoval)
                {
                    return true;
                }
            }

            return false;
        }

        private void CancelRemovalSelection()
        {
            if (_activeReward == null
                || (_activeReward.UiState != RewardUiState.SelectingRemoval
                    && _activeReward.UiState != RewardUiState.ConfirmingRemoval))
            {
                return;
            }

            ReturnToOriginalCandidates(message: null);
        }

        private void ConfirmRemoval(int index, CardData expectedCard)
        {
            ActiveRewardContext context = _activeReward;
            if (context == null
                || context.InputLatched
                || context.UiState != RewardUiState.ConfirmingRemoval)
            {
                return;
            }

            context.InputLatched = true;
            context.UiState = RewardUiState.Resolving;
            PlayerDeck playerDeck = GetPlayerDeck();
            DeckRuntime runtime = GetActiveDeckRuntime();
            PlayerDeck.PreparedRemoval playerTransaction = null;
            DeckRuntime.PermanentRemovalTransaction runtimeTransaction = null;

            try
            {
                if (!RunProgress.CanCompleteRewardOpportunity(
                        context.Token,
                        RewardOpportunityCompletionKind.RewardSelected)
                    || playerDeck == null
                    || !playerDeck.EvaluateRemovalAt(index, expectedCard).IsEligible)
                {
                    ReturnToOriginalCandidates("카드 상태가 변경되었습니다. 다시 선택해 주세요.");
                    return;
                }

                if (runtime != null)
                {
                    if (!TryGetRuntimeCardAtSourceIndex(
                            runtime,
                            index,
                            out CardRuntime runtimeCard)
                        || runtimeCard == null
                        || !runtime.TryPreparePermanentRemoval(
                            index,
                            out runtimeTransaction))
                    {
                        ReturnToOriginalCandidates("카드 제거를 완료하지 못했습니다. 다시 시도해 주세요.");
                        return;
                    }
                }

                if (!playerDeck.TryPrepareRemoveAt(
                        index,
                        expectedCard,
                        out playerTransaction,
                        out _))
                {
                    RollbackRemoval(playerDeck, playerTransaction, runtime, runtimeTransaction);
                    ReturnToOriginalCandidates("카드 상태가 변경되었습니다. 다시 선택해 주세요.");
                    return;
                }

                if (!playerDeck.TryApplyRemoval(playerTransaction, out _)
                    || runtimeTransaction != null
                        && !runtime.TryApplyPermanentRemoval(runtimeTransaction))
                {
                    RollbackRemoval(playerDeck, playerTransaction, runtime, runtimeTransaction);
                    ReturnToOriginalCandidates("카드 제거를 완료하지 못했습니다. 다시 시도해 주세요.");
                    return;
                }

                _beforeTokenCommitForTests?.Invoke();
                if (!RunProgress.TryCompleteRewardOpportunity(
                        context.Token,
                        RewardOpportunityCompletionKind.RewardSelected))
                {
                    RollbackRemoval(playerDeck, playerTransaction, runtime, runtimeTransaction);
                    ReturnToOriginalCandidates("보상 상태가 변경되었습니다. 다시 시도해 주세요.");
                    return;
                }

                context.TokenCommitted = true;
                Exception committedFailure = null;
                try
                {
                    _afterTokenCommitForTests?.Invoke();
                }
                catch (Exception exception)
                {
                    committedFailure = exception;
                }

                bool playerCommitted = false;
                bool runtimeCommitted = runtimeTransaction == null;
                try
                {
                    playerCommitted = playerDeck.TryCommitRemoval(playerTransaction, out _);
                }
                catch (Exception exception)
                {
                    committedFailure = committedFailure ?? exception;
                }

                if (runtimeTransaction != null)
                {
                    try
                    {
                        runtimeCommitted =
                            runtime.TryCommitPermanentRemoval(runtimeTransaction);
                    }
                    catch (Exception exception)
                    {
                        committedFailure = committedFailure ?? exception;
                    }
                }

                if (!playerCommitted || !runtimeCommitted)
                {
                    committedFailure = committedFailure
                        ?? new InvalidOperationException(
                            "A prevalidated removal failed during deterministic commit.");
                }

                context.InternalCommitCompleted = playerCommitted && runtimeCommitted;
                RewardSourceKind source = context.Source;
                Action safeChestCompleted = context.SafeChestCompleted;
                List<PendingCompletionDelivery> completionDeliveries =
                    CaptureCompletionDeliveries(source, safeChestCompleted);
                CloseCommittedContext();
                if (runtimeTransaction != null && runtimeCommitted)
                {
                    try
                    {
                        runtime.PublishPermanentRemovalCommitted(runtimeTransaction);
                    }
                    catch (Exception observerException)
                    {
                        Debug.LogException(observerException, this);
                    }
                }

                QueueCompletionNotifications(completionDeliveries);
                if (committedFailure != null)
                {
                    Debug.LogException(
                        new InvalidOperationException(
                            "Reward removal crossed the completion-token boundary and terminated with a fatal diagnostic.",
                            committedFailure),
                        this);
                }
            }
            catch (Exception exception)
            {
                if (!context.TokenCommitted)
                {
                    RollbackRemoval(playerDeck, playerTransaction, runtime, runtimeTransaction);
                    Debug.LogException(exception, this);
                    ReturnToOriginalCandidates("카드 제거를 완료하지 못했습니다. 다시 시도해 주세요.");
                    return;
                }

                List<PendingCompletionDelivery> completionDeliveries =
                    CaptureCompletionDeliveries(
                        context.Source,
                        context.SafeChestCompleted);
                CloseCommittedContext();
                QueueCompletionNotifications(completionDeliveries);
                Debug.LogException(
                    new InvalidOperationException(
                        "Reward removal failed after the completion token committed. Rollback is forbidden.",
                        exception),
                    this);
            }
        }

        private static void RollbackRemoval(
            PlayerDeck playerDeck,
            PlayerDeck.PreparedRemoval playerTransaction,
            DeckRuntime runtime,
            DeckRuntime.PermanentRemovalTransaction runtimeTransaction)
        {
            if (runtime != null && runtimeTransaction != null)
            {
                runtime.TryRollbackPermanentRemoval(runtimeTransaction);
            }

            if (playerDeck != null && playerTransaction != null)
            {
                playerDeck.TryRollbackRemoval(playerTransaction, out _);
            }
        }

        private static bool TryGetRuntimeCardAtSourceIndex(
            DeckRuntime runtime,
            int sourceIndex,
            out CardRuntime card)
        {
            if (TryGetRuntimeCardAtSourceIndex(runtime, runtime.DrawPile, sourceIndex, out card)
                || TryGetRuntimeCardAtSourceIndex(runtime, runtime.Hand, sourceIndex, out card)
                || TryGetRuntimeCardAtSourceIndex(runtime, runtime.DiscardPile, sourceIndex, out card)
                || TryGetRuntimeCardAtSourceIndex(runtime, runtime.ExhaustPile, sourceIndex, out card))
            {
                return true;
            }

            card = null;
            return false;
        }

        private static bool TryGetRuntimeCardAtSourceIndex(
            DeckRuntime runtime,
            IReadOnlyList<CardRuntime> zone,
            int sourceIndex,
            out CardRuntime card)
        {
            for (int i = 0; i < zone.Count; i++)
            {
                if (runtime.TryGetPermanentSourceIndex(zone[i], out int candidateIndex)
                    && candidateIndex == sourceIndex)
                {
                    card = zone[i];
                    return true;
                }
            }

            card = null;
            return false;
        }

        private void ReturnToOriginalCandidates(string message)
        {
            if (_activeReward == null || _activeReward.InternalCommitCompleted)
            {
                return;
            }

            _activeReward.InputLatched = false;
            _activeReward.UiState = RewardUiState.Offering;
            _cardRemovalPanel?.Hide();
            _panel?.Hide();
            if (_panel != null && !ShowOriginalCandidates())
            {
                CancelActiveRewardFlow();
                return;
            }

            if (!string.IsNullOrEmpty(message))
            {
                _cardRemovalPanel?.ShowFailure(message);
            }
        }

        private void ConfigureRemovalFlowForTests(
            PlayerDeck playerDeck,
            DeckRuntime runtime,
            RewardOpportunityCompletionToken token,
            RewardSourceKind source,
            IReadOnlyList<RewardCandidate> candidates,
            Action safeChestCompleted)
        {
            _playerDeckOverrideForTests = playerDeck;
            _deckRuntimeOverrideForTests = runtime;
            _rewardOpportunityToken = token;
            _activeReward = new ActiveRewardContext(
                token,
                source,
                null,
                source == RewardSourceKind.SafeChest ? "test" : null,
                safeChestCompleted)
            {
                Candidates = new ReadOnlyCollection<RewardCandidate>(
                    new List<RewardCandidate>(candidates)),
                UiState = RewardUiState.SelectingRemoval
            };
            _isPanelOpen = true;
        }

        private IReadOnlyList<RewardCandidate> GetCandidateSnapshotForTests()
        {
            return _activeReward != null ? _activeReward.Candidates : null;
        }

        private void HandleSkipped()
        {
            if (!_isPanelOpen || _activeReward == null
                || !_activeReward.Token.IsValid
                || _activeReward.UiState != RewardUiState.Offering
                || _activeReward.InputLatched)
            {
                return;
            }

            Debug.Log("[RewardFlowController] 보상 건너뛰기");
            _activeReward.InputLatched = true;
            bool completed = CompleteOpportunity(
                RewardOpportunityCompletionKind.ExplicitSkip);
            if (completed)
            {
                CloseCommittedContextAndQueueNotification();
            }
        }

        private PlayerDeck GetPlayerDeck()
        {
            return _playerDeckOverrideForTests
                ?? (_cardDuel != null ? _cardDuel.PlayerDeck : null);
        }

        private DeckRuntime GetActiveDeckRuntime()
        {
            return _deckRuntimeOverrideForTests
                ?? (_cardDuel != null && _cardDuel.Session != null
                    ? _cardDuel.Session.DeckRuntime
                    : null);
        }

        private void CloseCommittedContextAndQueueNotification(bool notifyBoss = true)
        {
            ActiveRewardContext context = _activeReward;
            if (context == null)
            {
                return;
            }

            RewardSourceKind source = context.Source;
            Action safeChestCompleted = context.SafeChestCompleted;
            List<PendingCompletionDelivery> deliveries = !notifyBoss
                && source == RewardSourceKind.BossCombat
                    ? new List<PendingCompletionDelivery>()
                    : CaptureCompletionDeliveries(source, safeChestCompleted);
            CloseCommittedContext();
            QueueCompletionNotifications(deliveries);
        }

        private void CloseCommittedContext()
        {
            _activeReward = null;
            _pendingContext = null;
            _armedContext = null;
            _panelContext = null;
            _pendingReadyFrames = 0;
            _armedSafeChestRoomId = null;
            _armedSafeChestPosition = default;
            _safeChestCompleted = null;
            _rewardOpportunityToken = default;
            _pendingIsBossRoom = false;
            _pendingRewardSource = RewardSourceKind.NormalCombat;
            _isPanelOpen = false;
            _playerDeckOverrideForTests = null;
            _deckRuntimeOverrideForTests = null;
            _beforeTokenCommitForTests = null;
            _afterTokenCommitForTests = null;
            TryCleanupAction(() => _panel?.Hide());
            TryCleanupAction(() => _cardRemovalPanel?.Hide());
            TryCleanupAction(() => _chest?.Hide());
            TryCleanupAction(ResumePlay);
        }

        private void TryCleanupAction(Action cleanup)
        {
            try
            {
                cleanup.Invoke();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }

        private void CancelActiveRewardFlow()
        {
            ActiveRewardContext context = _activeReward;
            if (context != null)
            {
                if (!context.TokenCommitted)
                {
                    RunProgress.TryCancelRewardOpportunity(context.Token);
                    if (context.BattleContext != null)
                    {
                        context.BattleContext.RewardGranted = false;
                    }
                }
            }
            else if (_rewardOpportunityToken.IsValid)
            {
                RunProgress.TryCancelRewardOpportunity(_rewardOpportunityToken);
            }

            CloseCommittedContext();
        }

        private List<PendingCompletionDelivery> CaptureCompletionDeliveries(
            RewardSourceKind source,
            Action safeChestCompleted)
        {
            long runGeneration = RunProgress.CurrentRunGeneration;
            var deliveries = new List<PendingCompletionDelivery>();
            if (source == RewardSourceKind.BossCombat)
            {
                Delegate[] subscribers = OnBossRewardCompleted?.GetInvocationList();
                for (int i = 0; subscribers != null && i < subscribers.Length; i++)
                {
                    deliveries.Add(new PendingCompletionDelivery(
                        runGeneration,
                        (Action)subscribers[i]));
                }
            }
            else if (source == RewardSourceKind.SafeChest
                && safeChestCompleted != null)
            {
                deliveries.Add(new PendingCompletionDelivery(
                    runGeneration,
                    safeChestCompleted));
            }

            return deliveries;
        }

        private void QueueCompletionNotifications(
            IReadOnlyList<PendingCompletionDelivery> deliveries)
        {
            for (int i = 0; deliveries != null && i < deliveries.Count; i++)
            {
                PendingCompletionDeliveries.Enqueue(deliveries[i]);
            }

            RetryPendingCompletionNotifications();
        }

        public void RetryPendingCompletionNotifications()
        {
            if (_isDeliveringCompletionNotifications)
            {
                return;
            }

            _isDeliveringCompletionNotifications = true;
            try
            {
                int deliveryCount = PendingCompletionDeliveries.Count;
                for (int i = 0; i < deliveryCount; i++)
                {
                    PendingCompletionDelivery delivery =
                        PendingCompletionDeliveries.Dequeue();
                    if (delivery.RunGeneration != RunProgress.CurrentRunGeneration)
                    {
                        continue;
                    }

                    try
                    {
                        delivery.Callback.Invoke();
                    }
                    catch (Exception exception)
                    {
                        PendingCompletionDeliveries.Enqueue(delivery);
                        Debug.LogException(exception, this);
                    }
                }
            }
            finally
            {
                _isDeliveringCompletionNotifications = false;
            }
        }

        private bool CompleteOpportunity(RewardOpportunityCompletionKind completionKind)
        {
            return _activeReward != null
                && RunProgress.TryCompleteRewardOpportunity(
                    _activeReward.Token,
                    completionKind);
        }

        private void ResumePlay()
        {
            // 종결 정리(BattleModeController)가 걸어 둔 전투 사이 입력 잠금을 모두 해제한다:
            // GameplayAction 맵(이동)과 SuppressCombatInput(사격). 전투 사이 구간은 클리어 전과
            // 동일하게 사격이 가능해야 한다 — 잠금 유지 시 다음 전투 시작까지 총이 나가지 않는다 (#17).
            _actionMap?.Enable();
            if (_battle != null && _battle.Player != null)
            {
                _battle.Player.SuppressCombatInput = false;
            }

            _timeScale?.RequestNormalTime();
        }
    }
}
