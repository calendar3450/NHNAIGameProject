using Game.GameFlow;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class TutorialPromptQueueTests
    {
        [Test]
        public void NewQueue_HasNoPrompt()
        {
            var queue = new TutorialPromptQueue();

            Assert.That(queue.HasPrompt, Is.False);
            Assert.That(queue.Current, Is.Null);
        }

        [Test]
        public void EnqueueMovement_ChainsMoveThenDash()
        {
            var queue = new TutorialPromptQueue();

            Assert.That(queue.TryEnqueueStep(TutorialStep.Movement), Is.True);
            Assert.That(queue.Current.Input, Is.EqualTo(TutorialPromptInput.MoveKey));

            Assert.That(queue.NotifyInput(TutorialPromptInput.MoveKey), Is.True);
            Assert.That(queue.Current.Input, Is.EqualTo(TutorialPromptInput.RightClick));

            Assert.That(queue.NotifyInput(TutorialPromptInput.RightClick), Is.True);
            Assert.That(queue.HasPrompt, Is.False);
        }

        [Test]
        public void NotifyInput_Mismatch_KeepsCurrentPrompt()
        {
            var queue = new TutorialPromptQueue();
            queue.TryEnqueueStep(TutorialStep.Movement);

            Assert.That(queue.NotifyInput(TutorialPromptInput.LeftClick), Is.False);
            Assert.That(queue.Current.Input, Is.EqualTo(TutorialPromptInput.MoveKey));
        }

        [Test]
        public void EnqueueSameStepTwice_SecondIsIgnored()
        {
            var queue = new TutorialPromptQueue();

            Assert.That(queue.TryEnqueueStep(TutorialStep.Movement), Is.True);
            Assert.That(queue.TryEnqueueStep(TutorialStep.Movement), Is.False);
        }

        [Test]
        public void StepsWithoutPrompts_EnqueueNothing()
        {
            var queue = new TutorialPromptQueue();

            Assert.That(queue.TryEnqueueStep(TutorialStep.RewardPickup), Is.False);
            Assert.That(queue.TryEnqueueStep(TutorialStep.BossApproach), Is.False);
            Assert.That(queue.TryEnqueueStep(TutorialStep.Portal), Is.False);
            Assert.That(queue.HasPrompt, Is.False);
        }

        [Test]
        public void FirstCombat_ChainsShootThenReload()
        {
            var queue = new TutorialPromptQueue();
            queue.TryEnqueueStep(TutorialStep.FirstCombat);

            Assert.That(queue.Current.Input, Is.EqualTo(TutorialPromptInput.LeftClick));
            queue.NotifyInput(TutorialPromptInput.LeftClick);
            Assert.That(queue.Current.Input, Is.EqualTo(TutorialPromptInput.ReloadKey));
        }

        [Test]
        public void CardModeIntro_EnqueuesTabPrompt()
        {
            var queue = new TutorialPromptQueue();
            queue.TryEnqueueStep(TutorialStep.CardModeIntro);

            Assert.That(queue.Current.Input, Is.EqualTo(TutorialPromptInput.TabKey));
        }

        [Test]
        public void Clear_DropsPendingPrompts_AndKeepsStepDeduplication()
        {
            var queue = new TutorialPromptQueue();
            queue.TryEnqueueStep(TutorialStep.Movement);

            queue.Clear();

            Assert.That(queue.HasPrompt, Is.False);
            Assert.That(
                queue.TryEnqueueStep(TutorialStep.Movement),
                Is.False,
                "타임아웃으로 접힌 체인이 재입장 때 다시 나오면 안 된다.");
        }

        [Test]
        public void LaterSteps_StillEnqueueAfterClear()
        {
            var queue = new TutorialPromptQueue();
            queue.TryEnqueueStep(TutorialStep.Movement);
            queue.Clear();

            Assert.That(queue.TryEnqueueStep(TutorialStep.FirstCombat), Is.True);
            Assert.That(queue.Current.Input, Is.EqualTo(TutorialPromptInput.LeftClick));
        }

        [Test]
        public void CardModeBasics_ChainsIntentThenPlayThenTurnEnd()
        {
            var queue = new TutorialPromptQueue();

            Assert.That(queue.TryEnqueueCardModeBasics(), Is.True);
            Assert.That(queue.Current.Input, Is.EqualTo(TutorialPromptInput.AutoAdvance));
            Assert.That(queue.Current.AutoAdvanceSeconds, Is.GreaterThan(0f),
                "설명 프롬프트는 시간 경과로 넘어가야 한다.");

            Assert.That(queue.AdvanceCurrent(), Is.True);
            Assert.That(queue.Current.Input, Is.EqualTo(TutorialPromptInput.CardPlayed));

            Assert.That(queue.NotifyInput(TutorialPromptInput.CardPlayed), Is.True);
            Assert.That(queue.Current.Input, Is.EqualTo(TutorialPromptInput.TurnCompleted));

            Assert.That(queue.NotifyInput(TutorialPromptInput.TurnCompleted), Is.True);
            Assert.That(queue.HasPrompt, Is.False);
        }

        [Test]
        public void CardModeBasics_SecondEnqueueIsIgnored()
        {
            var queue = new TutorialPromptQueue();

            Assert.That(queue.TryEnqueueCardModeBasics(), Is.True);
            Assert.That(queue.TryEnqueueCardModeBasics(), Is.False);
        }

        [Test]
        public void CardModeBasics_NotReenqueuedAfterClear()
        {
            var queue = new TutorialPromptQueue();
            queue.TryEnqueueCardModeBasics();

            queue.Clear();

            Assert.That(
                queue.TryEnqueueCardModeBasics(),
                Is.False,
                "타임아웃·복귀로 접힌 카드 기초 체인이 재진입 때 다시 나오면 안 된다.");
        }

        [Test]
        public void CardModeBasics_DropsStalePendingPrompts()
        {
            var queue = new TutorialPromptQueue();
            queue.TryEnqueueStep(TutorialStep.FirstCombat);   // 미완료 재장전 프롬프트가 남은 상황

            queue.TryEnqueueCardModeBasics();

            Assert.That(queue.Current.Input, Is.EqualTo(TutorialPromptInput.AutoAdvance),
                "카드 모드가 화면을 차지했으므로 카드 안내가 바로 머리에 와야 한다.");
        }

        [Test]
        public void AutoAdvancePrompt_IsNotCompletedByInputs()
        {
            var queue = new TutorialPromptQueue();
            queue.TryEnqueueCardModeBasics();

            Assert.That(queue.NotifyInput(TutorialPromptInput.CardPlayed), Is.False);
            Assert.That(queue.NotifyInput(TutorialPromptInput.LeftClick), Is.False);
            Assert.That(queue.Current.Input, Is.EqualTo(TutorialPromptInput.AutoAdvance));
        }

        [Test]
        public void AdvanceCurrent_OnEmptyQueue_ReturnsFalse()
        {
            var queue = new TutorialPromptQueue();

            Assert.That(queue.AdvanceCurrent(), Is.False);
        }
    }
}
