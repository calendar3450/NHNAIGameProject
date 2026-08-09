using Game.Battle;
using Game.Cards;
using Game.Core.Runtime;
using Game.Infrastructure;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.GameFlow
{
    /// <summary>
    /// 0층 튜토리얼 안내 (GAME_DESIGN 4: 게임 시작 → 첫 던전 층 입장 전 안내).
    /// 방 진행 이벤트(입장·클리어)를 단계로 환산해 상단 배너에 목표를 띄우고,
    /// 조작을 처음 배우는 순간에는 화면 중앙에 "이 키를 눌러보세요" 프롬프트를 띄워
    /// 실제 입력으로 해제한다 (TutorialPromptQueue). 첫 카드 모드 진입 시에는
    /// 카드 전투 기초 체인(의도 보기 → 카드 사용 → 턴 종료)을 같은 프롬프트 UI로
    /// 띄우고, 키 대신 카드 이벤트(OnCardPlayed·OnTurnCompleted)로 완료한다.
    /// 게임 속도는 건드리지 않는다.
    /// 프롬프트 UI가 배선되지 않은 씬에서는 배너만 동작한다.
    /// 강제 요소가 아니므로 일정 시간 입력이 없으면 프롬프트는 스스로 접힌다.
    /// 1층부터는(RunProgress.CurrentFloor > 0) 스스로 꺼져 아무것도 표시하지 않는다.
    /// </summary>
    public sealed class TutorialFlowController : MonoBehaviour
    {
        /// <summary>
        /// 튜토리얼 1회 완료(보스 클리어) 또는 T 스킵 시 1로 저장 — 이후 런에서는
        /// 배너를 띄우지 않는다. 에디터 메뉴 17로 초기화할 수 있다.
        /// </summary>
        public const string CompletedPrefsKey = "Game.Tutorial.Completed";

        /// <summary>입력 없이 이 시간이 지나면 프롬프트를 접는다 — 숙련자를 붙잡지 않는다.</summary>
        private const float PromptTimeoutSeconds = 8f;

        /// <summary>
        /// 카드 모드 프롬프트의 타임아웃 — 턴제라 시간이 멈춰 있으므로 읽고 고를
        /// 여유를 더 준다. 그래도 무시하면 접는다.
        /// </summary>
        private const float CardPromptTimeoutSeconds = 20f;

        /// <summary>프롬프트 완료 직후 "좋아요!" 표시 시간 (unscaled).</summary>
        private const float PromptCelebrateSeconds = 0.6f;

        [SerializeField] private ActionBattleController _battle;

        [Tooltip("카드 세션 관찰용 — 미배선이면 카드 모드 기초 프롬프트는 표시하지 않는다")]
        [SerializeField] private BattleModeController _modeController;

        [Tooltip("전투 방 목록 — ActionBattleController._rooms와 같은 순서 (전투1 → 전투2 → 보스)")]
        [SerializeField] private Room[] _rooms;

        [Tooltip("안내 문구를 표시할 상단 배너 텍스트 (리본 뷰 미배선 시 폴백)")]
        [SerializeField] private TMP_Text _bannerText;

        [Tooltip("스타일 배너 리본 (T 키캡 포함) — 배선되면 텍스트 폴백 대신 쓴다")]
        [SerializeField] private TutorialBannerView _bannerView;

        [Header("인터랙티브 프롬프트 (둘 다 배선해야 동작 — 미배선 시 배너만)")]
        [Tooltip("중앙 프롬프트 패널 루트 — 프롬프트 표시 중에만 활성화된다")]
        [SerializeField] private GameObject _promptRoot;

        [Tooltip("프롬프트 문구 텍스트 (패널 자식)")]
        [SerializeField] private TMP_Text _promptText;

        private readonly TutorialProgression _progression = new TutorialProgression();
        private readonly TutorialPromptQueue _prompts = new TutorialPromptQueue();
        private string _currentBanner;
        private string _currentPromptText;
        private bool _isSubscribed;
        private float _promptElapsedUnscaled;
        private float _celebrateRemainingUnscaled;
        private CardModeSession _observedCardSession;

        private bool PromptUiAvailable => _promptRoot != null && _promptText != null;

        private void Awake()
        {
            if (RunProgress.CurrentFloor != 0
                || PlayerPrefs.GetInt(CompletedPrefsKey, 0) == 1)
            {
                SetBanner(null);
                SetPromptVisible(false);
                enabled = false;
                return;
            }

            if (_battle == null
                || _rooms == null
                || _rooms.Length == 0
                || (_bannerText == null && _bannerView == null))
            {
                Debug.LogError("[TutorialFlowController] 필수 참조 미설정 — 씬 셋업 메뉴 16을 다시 실행하세요", this);
                enabled = false;
                return;
            }

            Subscribe();
            SetBanner(TutorialProgression.GetHint(_progression.CurrentStep));

            if (PromptUiAvailable)
            {
                _prompts.TryEnqueueStep(TutorialStep.Movement);
            }
        }

        private void OnDestroy()
        {
            Unsubscribe();
            UnsubscribeFromCardSession();
        }

        private void Update()
        {
            // 일시정지 중에는 스킵 키·배너 갱신을 모두 멈춘다 — 일시정지 메뉴가 화면을 소유한다.
            TimeScaleController timeScale = TimeScaleController.ActiveInstance;
            if (timeScale != null && timeScale.IsPaused)
            {
                return;
            }

            // 전용 키(T)로 즉시 스킵 — 입력맵과 무관하게 동작해야 하므로
            // (카드 모드·보상 중에는 GameplayAction 맵이 꺼진다) 디바이스를 직접 읽는다.
            if (Keyboard.current != null
                && Keyboard.current.tKey.wasPressedThisFrame)
            {
                MarkCompleted();
                SetBanner(null);
                DismissPrompts();
                UnsubscribeFromCardSession();
                enabled = false;
                return;
            }

            BattleContext context = _battle.Context;
            if (context != null && context.BattleResult == BattleResult.Defeat)
            {
                SetBanner(null);   // 게임 오버 연출이 화면을 이어받는다
                DismissPrompts();
                return;
            }

            ObserveCardSession();

            // 카드 모드 중에는 단계와 무관하게 카드 조작 안내를 우선한다.
            // 기초 안내 체인이 진행 중이면 복귀 조건(CardModeHint)은 체인 뒤로 미룬다.
            bool inCardMode = context != null
                && context.CurrentBattleMode == BattleMode.CardMode;
            string hint;
            if (inCardMode)
            {
                bool basicsActive = PromptUiAvailable
                    && _prompts.Current != null
                    && IsCardModePrompt(_prompts.Current);
                hint = basicsActive
                    ? TutorialProgression.CardModeBasicsHint
                    : TutorialProgression.CardModeHint;
            }
            else
            {
                hint = TutorialProgression.GetHint(_progression.CurrentStep);
            }

            SetBanner(hint);

            if (PromptUiAvailable)
            {
                UpdatePrompts(context);
            }
        }

        private void UpdatePrompts(BattleContext context)
        {
            // 대상 선택·전환 연출 중에는 프롬프트를 잠시 숨긴다 — 액션·카드 모드가 무대다.
            bool inActionMode = context == null
                || context.CurrentBattleMode == BattleMode.ActionMode;
            bool inCardMode = context != null
                && context.CurrentBattleMode == BattleMode.CardMode;
            if (!inActionMode && !inCardMode)
            {
                SetPromptVisible(false);
                return;
            }

            if (_celebrateRemainingUnscaled > 0f)
            {
                _celebrateRemainingUnscaled -= Time.unscaledDeltaTime;
                if (_celebrateRemainingUnscaled > 0f)
                {
                    return;
                }

                _promptElapsedUnscaled = 0f;   // 다음 프롬프트의 타임아웃을 새로 센다
            }

            TutorialPrompt prompt = _prompts.Current;
            // 프롬프트는 자기 무대에서만 보인다 — 카드 프롬프트는 카드 모드에서,
            // 키 프롬프트는 액션 모드에서 (모드가 어긋나면 숨기고 시간도 세지 않는다).
            if (prompt == null || IsCardModePrompt(prompt) != inCardMode)
            {
                SetPromptVisible(false);
                return;
            }

            SetPromptVisible(true);
            SetPromptText(
                $"<size=140%><color=#FFD75A><b>{prompt.KeyLabel}</b></color></size>\n{prompt.Message}");

            _promptElapsedUnscaled += Time.unscaledDeltaTime;

            if (prompt.AutoAdvanceSeconds > 0f)
            {
                // 설명 전용 프롬프트 — 입력을 기다리지 않고 시간이 지나면 넘어간다.
                if (_promptElapsedUnscaled >= prompt.AutoAdvanceSeconds)
                {
                    _prompts.AdvanceCurrent();
                    _promptElapsedUnscaled = 0f;
                }

                return;
            }

            float timeoutSeconds = inCardMode
                ? CardPromptTimeoutSeconds
                : PromptTimeoutSeconds;
            if (_promptElapsedUnscaled >= timeoutSeconds)
            {
                // 안내는 강제가 아니다 — 반응이 없으면 접고 배너 안내만 남긴다.
                DismissPrompts();
                return;
            }

            if (inCardMode)
            {
                // 카드 프롬프트는 키가 아니라 게임 이벤트(HandleCardPlayed 등)로 완료된다.
                return;
            }

            TutorialPromptInput? pressed = ReadPromptInput();
            if (pressed == null || !_prompts.NotifyInput(pressed.Value))
            {
                return;
            }

            if (pressed.Value == TutorialPromptInput.TabKey)
            {
                // TAB: 곧바로 카드 모드 전환 연출이 시작되므로 축하 없이 바로 접는다.
                SetPromptVisible(false);
                _promptElapsedUnscaled = 0f;
                return;
            }

            _celebrateRemainingUnscaled = PromptCelebrateSeconds;
            SetPromptText("<color=#8CE99A><b>좋아요!</b></color>");
        }

        /// <summary>카드 모드에서만 표시·완료되는 프롬프트인지 (설명·카드 사용·턴 종료).</summary>
        private static bool IsCardModePrompt(TutorialPrompt prompt)
        {
            return prompt.Input == TutorialPromptInput.AutoAdvance
                || prompt.Input == TutorialPromptInput.CardPlayed
                || prompt.Input == TutorialPromptInput.TurnCompleted;
        }

        private static TutorialPromptInput? ReadPromptInput()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.wKey.wasPressedThisFrame
                    || keyboard.aKey.wasPressedThisFrame
                    || keyboard.sKey.wasPressedThisFrame
                    || keyboard.dKey.wasPressedThisFrame)
                {
                    return TutorialPromptInput.MoveKey;
                }

                if (keyboard.rKey.wasPressedThisFrame)
                {
                    return TutorialPromptInput.ReloadKey;
                }

                if (keyboard.tabKey.wasPressedThisFrame)
                {
                    return TutorialPromptInput.TabKey;
                }
            }

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.wasPressedThisFrame)
                {
                    return TutorialPromptInput.RightClick;
                }

                if (mouse.leftButton.wasPressedThisFrame)
                {
                    return TutorialPromptInput.LeftClick;
                }
            }

            return null;
        }

        private void DismissPrompts()
        {
            _prompts.Clear();
            _celebrateRemainingUnscaled = 0f;
            SetPromptVisible(false);
        }

        /// <summary>
        /// 카드 세션의 생성·종료를 관찰한다. 새 세션이 생기면 카드 이벤트를 구독하고,
        /// 첫 세션이면 기초 안내 체인을 큐잉한다. 세션이 끝나면(수동 복귀·대상 사망)
        /// 남은 카드 프롬프트를 접는다 — 액션 모드에서 카드 안내는 무의미하다.
        /// </summary>
        private void ObserveCardSession()
        {
            CardModeSession session = _modeController != null
                ? _modeController.ActiveCardSession
                : null;
            if (ReferenceEquals(session, _observedCardSession))
            {
                return;
            }

            UnsubscribeFromCardSession();
            _observedCardSession = session;

            if (session == null)
            {
                TutorialPrompt current = _prompts.Current;
                if (current != null && IsCardModePrompt(current))
                {
                    DismissPrompts();
                }

                return;
            }

            session.CardBattleController.OnCardPlayed += HandleCardPlayed;
            session.CardTurnController.OnTurnCompleted += HandleCardTurnCompleted;

            if (PromptUiAvailable && _prompts.TryEnqueueCardModeBasics())
            {
                _promptElapsedUnscaled = 0f;
                _celebrateRemainingUnscaled = 0f;
            }
        }

        private void UnsubscribeFromCardSession()
        {
            if (_observedCardSession == null)
            {
                return;
            }

            _observedCardSession.CardBattleController.OnCardPlayed -=
                HandleCardPlayed;
            _observedCardSession.CardTurnController.OnTurnCompleted -=
                HandleCardTurnCompleted;
            _observedCardSession = null;
        }

        private void HandleCardPlayed(CardPlayResult result)
        {
            if (result != null && result.Succeeded)
            {
                CompletePromptFromEvent(TutorialPromptInput.CardPlayed);
            }
        }

        private void HandleCardTurnCompleted(CardTurnResult result)
        {
            if (result != null && result.Succeeded)
            {
                CompletePromptFromEvent(TutorialPromptInput.TurnCompleted);
            }
        }

        /// <summary>게임 이벤트로 완료되는 카드 프롬프트의 완료 처리 — 키 입력 경로와 같은 축하 연출.</summary>
        private void CompletePromptFromEvent(TutorialPromptInput input)
        {
            if (!PromptUiAvailable || !_prompts.NotifyInput(input))
            {
                return;
            }

            _celebrateRemainingUnscaled = PromptCelebrateSeconds;
            SetPromptText("<color=#8CE99A><b>좋아요!</b></color>");
        }

        private void Subscribe()
        {
            for (int i = 0; i < _rooms.Length; i++)
            {
                if (_rooms[i] == null)
                {
                    continue;
                }

                _rooms[i].OnPlayerEntered += HandleRoomEntered;
                _rooms[i].OnCleared += HandleRoomCleared;
            }

            _isSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_isSubscribed || _rooms == null)
            {
                return;
            }

            for (int i = 0; i < _rooms.Length; i++)
            {
                if (_rooms[i] == null)
                {
                    continue;
                }

                _rooms[i].OnPlayerEntered -= HandleRoomEntered;
                _rooms[i].OnCleared -= HandleRoomCleared;
            }

            _isSubscribed = false;
        }

        private void HandleRoomEntered(Room room)
        {
            _progression.TryAdvanceTo(
                TutorialProgression.StepForRoomEntered(IndexOf(room)));

            if (PromptUiAvailable
                && _prompts.TryEnqueueStep(_progression.CurrentStep))
            {
                _promptElapsedUnscaled = 0f;
            }
        }

        private void HandleRoomCleared(Room room)
        {
            _progression.TryAdvanceTo(
                TutorialProgression.StepForRoomCleared(IndexOf(room)));

            // 보스 클리어(마지막 단계 도달) = 튜토리얼 1회 완주 — 다음 런부터 표시하지 않는다.
            // 배너는 포탈 안내를 위해 이번 런 동안은 계속 보여 준다.
            if (_progression.CurrentStep == TutorialStep.Portal)
            {
                MarkCompleted();
            }
        }

        private static void MarkCompleted()
        {
            PlayerPrefs.SetInt(CompletedPrefsKey, 1);
            PlayerPrefs.Save();
        }

        // 목록에 없는 방이면 -1 → StepForRoom*이 Movement로 눌러 no-op이 된다.
        private int IndexOf(Room room)
        {
            for (int i = 0; i < _rooms.Length; i++)
            {
                if (ReferenceEquals(_rooms[i], room))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>
        /// 배너 문구를 갱신한다 (스킵 안내 제외한 본문만 받는다). 리본 뷰가 있으면
        /// 뷰가 T 키캡 행을 자체 표시하므로 본문만 넘기고, 텍스트 폴백에서만
        /// 스킵 안내 꼬리표를 붙인다.
        /// </summary>
        private void SetBanner(string text)
        {
            if (_currentBanner == text)
            {
                return;
            }

            _currentBanner = text;
            if (_bannerView != null)
            {
                if (string.IsNullOrEmpty(text))
                {
                    _bannerView.Hide();
                }
                else
                {
                    _bannerView.Show(text);
                }

                return;
            }

            if (_bannerText != null)
            {
                _bannerText.text = string.IsNullOrEmpty(text)
                    ? string.Empty
                    : text + TutorialProgression.SkipHintSuffix;
            }
        }

        private void SetPromptVisible(bool visible)
        {
            if (_promptRoot != null && _promptRoot.activeSelf != visible)
            {
                _promptRoot.SetActive(visible);
            }
        }

        private void SetPromptText(string text)
        {
            if (_promptText == null || _currentPromptText == text)
            {
                return;
            }

            _currentPromptText = text;
            _promptText.text = text;
        }
    }
}
