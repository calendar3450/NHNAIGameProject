using System.Collections.Generic;

namespace Game.GameFlow
{
    /// <summary>
    /// 프롬프트가 기다리는 입력 종류 — 실제 디바이스 읽기는 TutorialFlowController가 담당한다.
    /// </summary>
    public enum TutorialPromptInput
    {
        MoveKey,      // W/A/S/D 아무 키
        RightClick,   // 대시
        LeftClick,    // 사격
        ReloadKey,    // R
        TabKey        // 카드 모드 전환
    }

    /// <summary>화면 중앙에 띄우는 "이 키를 눌러보세요" 안내 한 건.</summary>
    public sealed class TutorialPrompt
    {
        public TutorialPrompt(
            string keyLabel,
            string message,
            TutorialPromptInput input,
            bool useSlowMotion = true,
            bool restoreTimeOnComplete = true)
        {
            KeyLabel = keyLabel;
            Message = message;
            Input = input;
            UseSlowMotion = useSlowMotion;
            RestoreTimeOnComplete = restoreTimeOnComplete;
        }

        /// <summary>강조 표시할 키 이름 (예: "W A S D", "마우스 좌클릭").</summary>
        public string KeyLabel { get; }

        /// <summary>키 아래에 붙는 행동 설명.</summary>
        public string Message { get; }

        /// <summary>이 입력이 실제로 눌리면 프롬프트가 완료된다.</summary>
        public TutorialPromptInput Input { get; }

        /// <summary>
        /// 표시 중 슬로우 모션을 걸지. 위협이 없는 시작 방의 이동·대시 연습은
        /// 일반 속도로 두어 조작감을 그대로 느끼게 한다.
        /// </summary>
        public bool UseSlowMotion { get; }

        /// <summary>
        /// 완료 시 시간 배율을 정상으로 복구할지. TAB(카드 모드)은 전환 시스템이
        /// 시간을 이어받으므로 복구하지 않는다.
        /// </summary>
        public bool RestoreTimeOnComplete { get; }
    }

    /// <summary>
    /// 튜토리얼 단계 진입을 "슬로우 모션 + 키 눌러보기" 프롬프트 체인으로 환산한다
    /// (TECH 25.3 순수 로직 분리). 같은 단계는 한 번만 큐잉되고(재입장 방지),
    /// 현재 프롬프트와 일치하는 입력이 오면 다음 프롬프트로 넘어간다.
    /// </summary>
    public sealed class TutorialPromptQueue
    {
        private readonly Queue<TutorialPrompt> _pending = new Queue<TutorialPrompt>();
        private readonly HashSet<TutorialStep> _enqueuedSteps = new HashSet<TutorialStep>();

        public bool HasPrompt => _pending.Count > 0;

        public TutorialPrompt Current => _pending.Count > 0 ? _pending.Peek() : null;

        /// <summary>
        /// 단계에 해당하는 프롬프트 체인을 큐에 넣는다. 이미 큐잉했던 단계이거나
        /// 프롬프트가 없는 단계(보상·예고·포탈)면 false.
        /// </summary>
        public bool TryEnqueueStep(TutorialStep step)
        {
            if (_enqueuedSteps.Contains(step))
            {
                return false;
            }

            TutorialPrompt[] prompts = PromptsForStep(step);
            if (prompts.Length == 0)
            {
                return false;
            }

            _enqueuedSteps.Add(step);
            for (int i = 0; i < prompts.Length; i++)
            {
                _pending.Enqueue(prompts[i]);
            }

            return true;
        }

        /// <summary>현재 프롬프트가 기다리던 입력이면 완료 처리하고 true.</summary>
        public bool NotifyInput(TutorialPromptInput input)
        {
            if (_pending.Count == 0 || _pending.Peek().Input != input)
            {
                return false;
            }

            _pending.Dequeue();
            return true;
        }

        /// <summary>남은 프롬프트를 모두 버린다 (스킵·타임아웃·패배). 큐잉 기록은 남겨 재표시하지 않는다.</summary>
        public void Clear()
        {
            _pending.Clear();
        }

        private static TutorialPrompt[] PromptsForStep(TutorialStep step)
        {
            switch (step)
            {
                case TutorialStep.Movement:
                    return new[]
                    {
                        new TutorialPrompt(
                            "W A S D", "키를 눌러 이동해 보세요", TutorialPromptInput.MoveKey,
                            useSlowMotion: false),
                        new TutorialPrompt(
                            "마우스 우클릭", "대시해 보세요 — 빠르게 이동하거나 적의 탄환을 피할 수 있어요",
                            TutorialPromptInput.RightClick,
                            useSlowMotion: false),
                    };
                case TutorialStep.FirstCombat:
                    return new[]
                    {
                        new TutorialPrompt("마우스 좌클릭", "사격으로 적을 처치해 보세요", TutorialPromptInput.LeftClick),
                        new TutorialPrompt("R", "재장전해 보세요", TutorialPromptInput.ReloadKey),
                    };
                case TutorialStep.CardModeIntro:
                    return new[]
                    {
                        new TutorialPrompt(
                            "TAB", "카드 모드로 전환해 보세요", TutorialPromptInput.TabKey,
                            useSlowMotion: true,
                            restoreTimeOnComplete: false),
                    };
                case TutorialStep.BossFight:
                    return new[]
                    {
                        new TutorialPrompt("마우스 우클릭", "대시로 보스 공격을 피해 보세요", TutorialPromptInput.RightClick),
                    };
                default:
                    return System.Array.Empty<TutorialPrompt>();
            }
        }
    }
}
