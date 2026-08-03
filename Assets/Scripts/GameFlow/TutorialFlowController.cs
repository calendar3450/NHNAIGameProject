using Game.Battle;
using Game.Core.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.GameFlow
{
    /// <summary>
    /// 1층 튜토리얼 안내 배너 (GAME_DESIGN 4: 게임 시작 → 층 입장의 첫 층).
    /// 별도 튜토리얼 씬 없이 방 진행 이벤트(입장·클리어)를 단계로 환산해
    /// 상단 배너에 조작·목표 안내를 띄운다. 강제 요소가 없어 숙련자는 무시하고
    /// 그대로 진행할 수 있다. 2층부터는(RunProgress.CurrentFloor > 1) 스스로 꺼져
    /// 아무것도 표시하지 않는다 — 실제 층 콘텐츠가 생기면 이 층을 교체하면 된다.
    /// </summary>
    public sealed class TutorialFlowController : MonoBehaviour
    {
        /// <summary>
        /// 튜토리얼 1회 완료(보스 클리어) 또는 T 스킵 시 1로 저장 — 이후 런에서는
        /// 배너를 띄우지 않는다. 에디터 메뉴 17로 초기화할 수 있다.
        /// </summary>
        public const string CompletedPrefsKey = "Game.Tutorial.Completed";

        [SerializeField] private ActionBattleController _battle;

        [Tooltip("전투 방 목록 — ActionBattleController._rooms와 같은 순서 (전투1 → 전투2 → 보스)")]
        [SerializeField] private Room[] _rooms;

        [Tooltip("안내 문구를 표시할 상단 배너 텍스트")]
        [SerializeField] private TMP_Text _bannerText;

        private readonly TutorialProgression _progression = new TutorialProgression();
        private string _currentBanner;
        private bool _isSubscribed;

        private void Awake()
        {
            if (RunProgress.CurrentFloor != 1
                || PlayerPrefs.GetInt(CompletedPrefsKey, 0) == 1)
            {
                SetBanner(null);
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
                enabled = false;
                return;
            }

            BattleContext context = _battle.Context;
            if (context != null && context.BattleResult == BattleResult.Defeat)
            {
                SetBanner(null);   // 게임 오버 연출이 화면을 이어받는다
                return;
            }

            // 카드 모드 중에는 단계와 무관하게 카드 조작 안내를 우선한다.
            bool inCardMode = context != null
                && context.CurrentBattleMode == BattleMode.CardMode;
            string hint = inCardMode
                ? TutorialProgression.CardModeHint
                : TutorialProgression.GetHint(_progression.CurrentStep);
            SetBanner(hint + TutorialProgression.SkipHintSuffix);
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
    }
}
