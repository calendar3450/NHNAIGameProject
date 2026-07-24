using Game.Battle;
using Game.Core.Runtime;
using Game.Infrastructure;
using Game.Infrastructure.Randomness;
using Game.UI.Rewards;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Rewards
{
    /// <summary>
    /// 방 클리어 보상 흐름 조립자 (GAME_DESIGN의 RewardController, M7 / CONTENT_DATA 9.1).
    /// ActionBattleController.OnRoomCleared를 구독해 후보를 굴리고, 카드 모드와 같은
    /// 일시정지 패턴(액션 입력맵 비활성 + 월드 정지)으로 선택 패널을 연다.
    /// 카드 듀얼 중 클리어되면(카드 데미지로 마지막 적 처치) 듀얼이 액션 모드로
    /// 복귀한 다음 프레임에 연다 — 입력맵·타임스케일 소유권 충돌 방지.
    /// </summary>
    public sealed class RewardFlowController : MonoBehaviour
    {
        [SerializeField] private ActionBattleController _battle;
        [SerializeField] private CardDuelRunner _cardDuel;
        [SerializeField] private TimeScaleController _timeScale;
        [SerializeField] private InputActionAsset _inputActions;
        [SerializeField] private RewardTableData _rewardTable;
        [SerializeField] private RewardPanelPresenter _panel;

        private InputActionMap _actionMap;
        private BattleContext _pendingContext;
        private bool _isPanelOpen;

        private void Start()
        {
            if (_battle == null || _cardDuel == null || _timeScale == null
                || _inputActions == null || _rewardTable == null || _panel == null)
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

            _actionMap = _inputActions.FindActionMap("GameplayAction", throwIfNotFound: true);
            _battle.OnRoomCleared += HandleRoomCleared;
        }

        private void OnDestroy()
        {
            if (_battle != null)
            {
                _battle.OnRoomCleared -= HandleRoomCleared;
            }
        }

        private void Update()
        {
            // 클리어 시점의 모드(대상 선택·카드 듀얼)가 액션 모드로 정리된 뒤에 연다.
            if (_pendingContext == null || _isPanelOpen)
            {
                return;
            }

            if (_pendingContext.CurrentBattleMode != BattleMode.ActionMode)
            {
                return;
            }

            BattleContext context = _pendingContext;
            _pendingContext = null;
            OpenPanel(context);
        }

        private void HandleRoomCleared(BattleContext context)
        {
            if (context == null || context.RewardGranted || _isPanelOpen)
            {
                return;
            }

            _pendingContext = context;
        }

        private void OpenPanel(BattleContext context)
        {
            // 열리는 순간 플래그를 세워 같은 전투의 재지급을 차단한다 (BattleContext.RewardGranted, M7).
            context.RewardGranted = true;

            var roller = new RewardRoller(
                new UnityRandomProvider(), _rewardTable.CardPool, _rewardTable.CardProbability, _rewardTable.SlotCount);
            var candidates = roller.Roll();

            // 카드 모드와 동일한 일시정지: 액션 입력 차단 + 월드 보존 정지 (TECH 16.2). UI는 unscaled로 동작.
            _actionMap.Disable();
            _timeScale.RequestWorldFreeze();

            if (!_panel.Show(candidates, HandleSelected, HandleSkipped))
            {
                Debug.LogError("[RewardFlowController] 보상 패널 표시 실패 — 흐름을 건너뜁니다", this);
                ResumePlay();
                return;
            }

            _isPanelOpen = true;

            int selectableCount = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (candidates[i].IsSelectable)
                {
                    selectableCount++;
                }
            }

            if (selectableCount == 0)
            {
                // 모든 슬롯이 총기(≈25%^슬롯 수) — 획득 가능한 총기가 없어 건너뛰기만 가능하다.
                Debug.Log("[RewardFlowController] 선택 가능한 보상 없음 (전 슬롯 총기) — 건너뛰기만 가능");
            }

            Debug.Log($"[RewardFlowController] 보상 선택 시작 — 후보 {candidates.Count}개");
        }

        private void HandleSelected(RewardCandidate candidate)
        {
            if (candidate.Kind == RewardSlotKind.Card && candidate.Card != null)
            {
                _cardDuel.PlayerDeck.Add(candidate.Card);
                Debug.Log($"[RewardFlowController] 카드 보상 획득: {candidate.Card.DisplayName} — 보유 {_cardDuel.PlayerDeck.Cards.Count}장");
            }
            // 총기 분기는 현재 도달 불가(빈 슬롯은 선택 불가) — 총기 풀이 생기면
            // candidate.Item.TryApply(new ItemApplyContext(...))를 여기서 호출한다.

            ClosePanel();
        }

        private void HandleSkipped()
        {
            Debug.Log("[RewardFlowController] 보상 건너뛰기");
            ClosePanel();
        }

        private void ClosePanel()
        {
            _panel.Hide();
            _isPanelOpen = false;
            ResumePlay();
        }

        private void ResumePlay()
        {
            _actionMap.Enable();
            _timeScale.RequestNormalTime();
        }
    }
}
