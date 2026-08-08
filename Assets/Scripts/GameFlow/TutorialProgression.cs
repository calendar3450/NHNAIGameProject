using System;

namespace Game.GameFlow
{
    /// <summary>
    /// 튜토리얼 단계 — 1층의 방 진행(입장 → 클리어) 순서를 그대로 따른다.
    /// 값의 크기가 곧 진행 순서이므로 단계는 앞으로만 이동한다 (TryAdvanceTo).
    /// </summary>
    public enum TutorialStep
    {
        Movement = 0,        // 시작 방: 기본 조작 안내
        FirstCombat = 1,     // 전투1 입장: 사격·재장전
        RewardPickup = 2,    // 전투1 클리어: 보상 상자 안내
        CardModeIntro = 3,   // 전투2 입장: 카드 모드 진입 안내
        BossApproach = 4,    // 전투2 클리어: 보스 방 예고
        BossFight = 5,       // 보스 방 입장
        Portal = 6           // 보스 클리어: 다음 층 포탈 안내
    }

    /// <summary>
    /// 튜토리얼 진행 판정 (TECH 25.3 순수 로직 분리): 방 입장·클리어 이벤트를
    /// 단계로 환산하고, 단계가 뒤로 돌아가지 않게만 지킨다.
    /// 안내는 강제가 아니라 배너 문구이므로 중간 단계를 건너뛰어도(예: 카드 모드
    /// 없이 방 클리어) 다음 이벤트에서 해당 단계로 바로 넘어간다.
    /// </summary>
    public sealed class TutorialProgression
    {
        /// <summary>카드 모드 진행 중 배너 문구 — 현재 단계와 무관하게 우선 표시한다.</summary>
        public const string CardModeHint =
            "카드를 클릭해 사용하세요 — 3턴 완료 + 에너지 3이면 TAB으로 액션 복귀";

        /// <summary>
        /// 첫 카드 모드의 기초 안내 체인(TutorialPromptQueue)이 진행 중일 때의 배너 문구 —
        /// 복귀 조건(CardModeHint)은 체인이 끝난 뒤에 보여준다.
        /// </summary>
        public const string CardModeBasicsHint =
            "카드 전투 — 화면 가운데 안내를 따라해 보세요";

        /// <summary>
        /// 평문 배너 폴백에서만 붙는 스킵 안내 꼬리표 — 리본 뷰(TutorialBannerView)는
        /// T 키캡 행을 자체 표시하므로 붙이지 않는다.
        /// </summary>
        public const string SkipHintSuffix =
            "\n<size=60%>T: 튜토리얼 안내 끄기 (다시 표시되지 않음)</size>";

        public TutorialStep CurrentStep { get; private set; } = TutorialStep.Movement;

        /// <summary>현재보다 뒤 단계로만 이동한다. 이동했으면 true.</summary>
        public bool TryAdvanceTo(TutorialStep step)
        {
            if (step <= CurrentStep)
            {
                return false;
            }

            CurrentStep = step;
            return true;
        }

        /// <summary>전투 방 입장을 단계로 환산한다 (0=전투1, 1=전투2, 2=보스).</summary>
        public static TutorialStep StepForRoomEntered(int roomIndex)
        {
            return Clamp(1 + roomIndex * 2);
        }

        /// <summary>전투 방 클리어를 단계로 환산한다 (0=전투1, 1=전투2, 2=보스).</summary>
        public static TutorialStep StepForRoomCleared(int roomIndex)
        {
            return Clamp(2 + roomIndex * 2);
        }

        /// <summary>단계별 배너 안내 문구. 조작 표기는 GameControls.inputactions 바인딩 기준.</summary>
        public static string GetHint(TutorialStep step)
        {
            switch (step)
            {
                case TutorialStep.Movement:
                    return "이동 WASD · 조준 마우스 · 사격 좌클릭 · 대시 우클릭 — 오른쪽 방으로 이동하세요";
                case TutorialStep.FirstCombat:
                    return "첫 전투! 좌클릭으로 사격해 적을 모두 처치하세요 (R: 재장전)";
                case TutorialStep.RewardPickup:
                    return "방 클리어! 방 가운데 보상 상자를 열고 보상을 선택하세요";
                case TutorialStep.CardModeIntro:
                    return "이 방에서는 TAB으로 카드 모드를 써보세요 — 방마다 첫 1회는 즉시, 복귀 후엔 20초 뒤 다시 열립니다";
                case TutorialStep.BossApproach:
                    return "다음 방은 보스 방입니다 — 준비되면 진입하세요";
                case TutorialStep.BossFight:
                    return "보스전! 우클릭 대시로 탄막을 피하고 카드 모드를 활용하세요";
                case TutorialStep.Portal:
                    return "튜토리얼 완료! 열린 포탈을 밟으면 2층부터 본 게임이 시작됩니다";
                default:
                    return string.Empty;
            }
        }

        private static TutorialStep Clamp(int value)
        {
            int clamped = Math.Min(
                Math.Max(value, (int)TutorialStep.Movement),
                (int)TutorialStep.Portal);
            return (TutorialStep)clamped;
        }
    }
}
