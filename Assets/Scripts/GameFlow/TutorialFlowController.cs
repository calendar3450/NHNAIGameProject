using Game.Battle;
using Game.Core.Runtime;
using Game.Infrastructure;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.GameFlow
{
    /// <summary>
    /// 1층 튜토리얼 안내 (GAME_DESIGN 4: 게임 시작 → 층 입장의 첫 층).
    /// 방 진행 이벤트(입장·클리어)를 단계로 환산해 상단 배너에 목표를 띄우고,
    /// 조작을 처음 배우는 순간에는 슬로우 모션을 걸고 화면 중앙에
    /// "이 키를 눌러보세요" 프롬프트를 띄워 실제 입력으로 해제한다
    /// (TutorialPromptQueue). 프롬프트 UI가 배선되지 않은 씬에서는 배너만 동작한다.
    /// 강제 요소가 아니므로 일정 시간 입력이 없으면 프롬프트는 스스로 접힌다.
    /// 2층부터는(RunProgress.CurrentFloor > 1) 스스로 꺼져 아무것도 표시하지 않는다.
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

        /// <summary>프롬프트 완료 직후 "좋아요!" 표시 시간 (unscaled).</summary>
        private const float PromptCelebrateSeconds = 0.6f;

        [SerializeField] private ActionBattleController _battle;

        [Tooltip("전투 방 목록 — ActionBattleController._rooms와 같은 순서 (전투1 → 전투2 → 보스)")]
        [SerializeField] private Room[] _rooms;

        [Tooltip("안내 문구를 표시할 상단 배너 텍스트")]
        [SerializeField] private TMP_Text _bannerText;

        [Header("인터랙티브 프롬프트 (셋 다 배선해야 동작 — 미배선 시 배너만)")]
        [Tooltip("프롬프트 동안 슬로우 모션을 걸 시간 배율 컨트롤러")]
        [SerializeField] private TimeScaleController _timeScale;

        [Tooltip("중앙 프롬프트 패널 루트 — 프롬프트 표시 중에만 활성화된다")]
        [SerializeField] private GameObject _promptRoot;

        [Tooltip("프롬프트 문구 텍스트 (패널 자식)")]
        [SerializeField] private TMP_Text _promptText;

        private readonly TutorialProgression _progression = new TutorialProgression();
        private readonly TutorialPromptQueue _prompts = new TutorialPromptQueue();
        private string _currentBanner;
        private string _currentPromptText;
        private bool _isSubscribed;
        private bool _isSlowMotionActive;
        private bool _celebrateWithSlowMotion;
        private float _promptElapsedUnscaled;
        private float _celebrateRemainingUnscaled;

        private bool PromptUiAvailable =>
            _timeScale != null && _promptRoot != null && _promptText != null;

        private void Awake()
        {
            if (RunProgress.CurrentFloor != 1
                || PlayerPrefs.GetInt(CompletedPrefsKey, 0) == 1)
            {
                SetBanner(null);
                SetPromptVisible(false);
                enabled = false;
                return;
            }

            if (_battle == null || _rooms == null || _rooms.Length == 0 || _bannerText == null)
            {
                Debug.LogError("[TutorialFlowController] 필수 참조 미설정 — 씬 셋업 메뉴 16을 다시 실행하세요", this);
                enabled = false;
                return;
            }

            Subscribe();
            SetBanner(TutorialProgression.GetHint(_progression.CurrentStep)
                + TutorialProgression.SkipHintSuffix);

            if (PromptUiAvailable)
            {
                _prompts.TryEnqueueStep(TutorialStep.Movement);
            }
        }

        private void OnDisable()
        {
            // 어떤 경로로든(스킵·씬 전환·파괴) 슬로우 모션이 남지 않게 한다 (TECH 13.3).
            DismissPrompts(restoreTime: true);
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void Update()
        {
            // 전용 키(T)로 즉시 스킵 — 입력맵과 무관하게 동작해야 하므로
            // (카드 모드·보상 중에는 GameplayAction 맵이 꺼진다) 디바이스를 직접 읽는다.
            if (Keyboard.current != null
                && Keyboard.current.tKey.wasPressedThisFrame)
            {
                MarkCompleted();
                SetBanner(null);
                DismissPrompts(restoreTime: true);
                enabled = false;
                return;
            }

            BattleContext context = _battle.Context;
            if (context != null && context.BattleResult == BattleResult.Defeat)
            {
                SetBanner(null);   // 게임 오버 연출이 화면을 이어받는다
                DismissPrompts(restoreTime: true);
                return;
            }

            // 카드 모드 중에는 단계와 무관하게 카드 조작 안내를 우선한다.
            bool inCardMode = context != null
                && context.CurrentBattleMode == BattleMode.CardMode;
            string hint = inCardMode
                ? TutorialProgression.CardModeHint
                : TutorialProgression.GetHint(_progression.CurrentStep);
            SetBanner(hint + TutorialProgression.SkipHintSuffix);

            if (PromptUiAvailable)
            {
                UpdatePrompts(context);
            }
        }

        private void UpdatePrompts(BattleContext context)
        {
            // 액션 모드가 아니면(대상 선택·카드 전투·전환 연출) 시간 배율은
            // BattleModeController 소유 — 프롬프트를 숨기고 손을 뗀다.
            bool inActionMode = context == null
                || context.CurrentBattleMode == BattleMode.ActionMode;
            if (!inActionMode)
            {
                SetPromptVisible(false);
                _isSlowMotionActive = false;
                return;
            }

            if (_celebrateRemainingUnscaled > 0f)
            {
                _celebrateRemainingUnscaled -= Time.unscaledDeltaTime;
                if (_celebrateWithSlowMotion)
                {
                    HoldSlowMotion();
                }
                else
                {
                    ReleaseSlowMotion();
                }

                if (_celebrateRemainingUnscaled > 0f)
                {
                    return;
                }

                _promptElapsedUnscaled = 0f;   // 다음 프롬프트의 타임아웃을 새로 센다
            }

            TutorialPrompt prompt = _prompts.Current;
            if (prompt == null)
            {
                SetPromptVisible(false);
                ReleaseSlowMotion();
                return;
            }

            SetPromptVisible(true);
            SetPromptText(
                $"<size=140%><color=#FFD75A><b>{prompt.KeyLabel}</b></color></size>\n{prompt.Message}");
            if (prompt.UseSlowMotion)
            {
                HoldSlowMotion();
            }
            else
            {
                ReleaseSlowMotion();
            }

            _promptElapsedUnscaled += Time.unscaledDeltaTime;
            if (_promptElapsedUnscaled >= PromptTimeoutSeconds)
            {
                // 안내는 강제가 아니다 — 반응이 없으면 접고 배너 안내만 남긴다.
                DismissPrompts(restoreTime: true);
                return;
            }

            TutorialPromptInput? pressed = ReadPromptInput();
            if (pressed == null || !_prompts.NotifyInput(pressed.Value))
            {
                return;
            }

            if (!prompt.RestoreTimeOnComplete)
            {
                // TAB(카드 모드): 전환 시스템이 불릿 타임 → 정지를 이어받는다.
                SetPromptVisible(false);
                _isSlowMotionActive = false;
                _promptElapsedUnscaled = 0f;
                return;
            }

            _celebrateRemainingUnscaled = PromptCelebrateSeconds;
            _celebrateWithSlowMotion = prompt.UseSlowMotion;
            SetPromptText("<color=#8CE99A><b>좋아요!</b></color>");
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

        private void HoldSlowMotion()
        {
            if (_timeScale == null)
            {
                return;
            }

            // 매 프레임 다시 요청 — 다른 시스템이 전환 시점에 배율을 바꿔도
            // 액션 모드로 돌아온 프레임부터 프롬프트가 다시 이어받는다.
            _timeScale.RequestBulletTime();
            _isSlowMotionActive = true;
        }

        private void ReleaseSlowMotion()
        {
            if (!_isSlowMotionActive)
            {
                return;
            }

            _isSlowMotionActive = false;
            if (_timeScale != null)
            {
                _timeScale.RequestNormalTime();
            }
        }

        private void DismissPrompts(bool restoreTime)
        {
            _prompts.Clear();
            _celebrateRemainingUnscaled = 0f;
            SetPromptVisible(false);
            if (restoreTime)
            {
                ReleaseSlowMotion();
            }
            else
            {
                _isSlowMotionActive = false;
            }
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

        private void SetBanner(string text)
        {
            if (_bannerText == null || _currentBanner == text)
            {
                return;
            }

            _currentBanner = text;
            _bannerText.text = text ?? string.Empty;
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
