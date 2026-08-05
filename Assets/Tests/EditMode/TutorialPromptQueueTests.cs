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
        public void CardModeIntro_TabPrompt_DoesNotRestoreTime()
        {
            var queue = new TutorialPromptQueue();
            queue.TryEnqueueStep(TutorialStep.CardModeIntro);

            Assert.That(queue.Current.Input, Is.EqualTo(TutorialPromptInput.TabKey));
            Assert.That(queue.Current.RestoreTimeOnComplete, Is.False);
        }

        [Test]
        public void ActionPrompts_RestoreTimeByDefault()
        {
            var queue = new TutorialPromptQueue();
            queue.TryEnqueueStep(TutorialStep.Movement);

            Assert.That(queue.Current.RestoreTimeOnComplete, Is.True);
        }

        [Test]
        public void StartRoomPrompts_RunAtNormalSpeed()
        {
            var queue = new TutorialPromptQueue();
            queue.TryEnqueueStep(TutorialStep.Movement);

            Assert.That(queue.Current.UseSlowMotion, Is.False, "이동 연습은 일반 속도");
            queue.NotifyInput(TutorialPromptInput.MoveKey);
            Assert.That(queue.Current.UseSlowMotion, Is.False, "대시 연습도 일반 속도");
        }

        [Test]
        public void CombatPrompts_UseSlowMotion()
        {
            var queue = new TutorialPromptQueue();
            queue.TryEnqueueStep(TutorialStep.FirstCombat);
            Assert.That(queue.Current.UseSlowMotion, Is.True);

            queue.Clear();
            queue.TryEnqueueStep(TutorialStep.CardModeIntro);
            Assert.That(queue.Current.UseSlowMotion, Is.True);

            queue.Clear();
            queue.TryEnqueueStep(TutorialStep.BossFight);
            Assert.That(queue.Current.UseSlowMotion, Is.True);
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
    }
}
