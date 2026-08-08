using System.Collections.Generic;

namespace Game.GameFlow
{
    /// <summary>
    /// 프롬프트가 기다리는 입력 종류 — 실제 디바이스 읽기는 TutorialFlowController가 담당한다.
    /// </summary>
    public enum TutorialPromptInput
    {
        MoveKey,       // W/A/S/D 아무 키
        RightClick,    // 대시
        LeftClick,     // 사격
        ReloadKey,     // R
        TabKey,        // 카드 모드 전환
        AutoAdvance,   // 입력 없음 — 시간 경과(AutoAdvanceSeconds)로만 넘어가는 설명 프롬프트
        CardPlayed,    // 카드 모드: 카드 1장 사용 성공 (OnCardPlayed)
        TurnCompleted  // 카드 모드: 턴 종료 → 적 행동까지 완료 (OnTurnCompleted)
    }

    /// <summary>화면 중앙에 띄우는 "이 키를 눌러보세요" 안내 한 건. 게임 속도는 건드리지 않는다.</summary>
    public sealed class TutorialPrompt
    {
        public TutorialPrompt(
            string keyLabel,
            string message,
            TutorialPromptInput input,
            float autoAdvanceSeconds = 0f)
        {
            KeyLabel = keyLabel;
            Message = message;
            Input = input;
            AutoAdvanceSeconds = autoAdvanceSeconds;
        }

        /// <summary>강조 표시할 키·행동 이름 (예: "W A S D", "카드 클릭").</summary>
        public string KeyLabel { get; }

        /// <summary>키 아래에 붙는 행동 설명.</summary>
        public string Message { get; }

        /// <summary>이 입력이 실제로 눌리면(또는 해당 이벤트가 일어나면) 프롬프트가 완료된다.</summary>
        public TutorialPromptInput Input { get; }

        /// <summary>0보다 크면 이 시간(초)이 지났을 때 완료 없이 다음 프롬프트로 넘어간다.</summary>
        public float AutoAdvanceSeconds { get; }
    }

    /// <summary>
    /// 튜토리얼 단계 진입을 "키 눌러보기" 프롬프트 체인으로 환산한다
    /// (TECH 25.3 순수 로직 분리). 같은 단계는 한 번만 큐잉되고(재입장 방지),
    /// 현재 프롬프트와 일치하는 입력이 오면 다음 프롬프트로 넘어간다.
    /// </summary>
    public sealed class TutorialPromptQueue
    {
        private readonly Queue<TutorialPrompt> _pending = new Queue<TutorialPrompt>();
        private readonly HashSet<TutorialStep> _enqueuedSteps = new HashSet<TutorialStep>();
        private bool _cardBasicsEnqueued;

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

        /// <summary>
        /// 첫 카드 모드 진입 시 카드 전투 기초 체인(의도 보기 → 카드 사용 → 턴 종료)을
        /// 큐에 넣는다. 카드 모드가 화면을 차지한 상태이므로, 대기 중이던 이전 무대의
        /// 프롬프트는 버려서 카드 안내가 바로 머리에 오게 한다. 두 번째 진입부터는 false.
        /// </summary>
        public bool TryEnqueueCardModeBasics()
        {
            if (_cardBasicsEnqueued)
            {
                return false;
            }

            _cardBasicsEnqueued = true;
            _pending.Clear();
            _pending.Enqueue(new TutorialPrompt(
                "적 의도", "적의 의도 아이콘은 다음 턴 행동 예고예요 — 보고 대응하세요",
                TutorialPromptInput.AutoAdvance, autoAdvanceSeconds: 6f));
            _pending.Enqueue(new TutorialPrompt(
                "카드 클릭", "카드를 클릭해 사용해 보세요 — 카드마다 에너지를 소모해요",
                TutorialPromptInput.CardPlayed));
            _pending.Enqueue(new TutorialPrompt(
                "턴 종료", "카드를 다 썼으면 턴 종료를 누르세요 — 적이 예고한 행동을 실행해요",
                TutorialPromptInput.TurnCompleted));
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

        /// <summary>현재 프롬프트를 완료 없이 넘긴다 (AutoAdvance 시간 경과). 넘겼으면 true.</summary>
        public bool AdvanceCurrent()
        {
            if (_pending.Count == 0)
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
                        new TutorialPrompt("W A S D", "키를 눌러 이동해 보세요", TutorialPromptInput.MoveKey),
                        new TutorialPrompt(
                            "마우스 우클릭", "대시해 보세요 — 빠르게 이동하거나 적의 탄환을 피할 수 있어요",
                            TutorialPromptInput.RightClick),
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
                        new TutorialPrompt("TAB", "카드 모드로 전환해 보세요", TutorialPromptInput.TabKey),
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
