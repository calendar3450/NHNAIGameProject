using Game.GameFlow;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class TutorialProgressionTests
    {
        [Test]
        public void InitialStep_IsMovement()
        {
            var progression = new TutorialProgression();

            Assert.That(progression.CurrentStep, Is.EqualTo(TutorialStep.Movement));
        }

        [Test]
        public void TryAdvanceTo_ForwardStep_Advances()
        {
            var progression = new TutorialProgression();

            bool advanced = progression.TryAdvanceTo(TutorialStep.FirstCombat);

            Assert.That(advanced, Is.True);
            Assert.That(progression.CurrentStep, Is.EqualTo(TutorialStep.FirstCombat));
        }

        [Test]
        public void TryAdvanceTo_SameStep_DoesNothing()
        {
            var progression = new TutorialProgression();
            progression.TryAdvanceTo(TutorialStep.RewardPickup);

            bool advanced = progression.TryAdvanceTo(TutorialStep.RewardPickup);

            Assert.That(advanced, Is.False);
            Assert.That(progression.CurrentStep, Is.EqualTo(TutorialStep.RewardPickup));
        }

        [Test]
        public void TryAdvanceTo_BackwardStep_KeepsCurrentStep()
        {
            var progression = new TutorialProgression();
            progression.TryAdvanceTo(TutorialStep.BossFight);

            bool advanced = progression.TryAdvanceTo(TutorialStep.FirstCombat);

            Assert.That(advanced, Is.False);
            Assert.That(progression.CurrentStep, Is.EqualTo(TutorialStep.BossFight));
        }

        [Test]
        public void TryAdvanceTo_SkippedIntermediateSteps_JumpsForward()
        {
            // 카드 모드를 쓰지 않고 방을 클리어해도 다음 이벤트 단계로 바로 넘어간다.
            var progression = new TutorialProgression();
            progression.TryAdvanceTo(TutorialStep.FirstCombat);

            bool advanced = progression.TryAdvanceTo(TutorialStep.BossApproach);

            Assert.That(advanced, Is.True);
            Assert.That(progression.CurrentStep, Is.EqualTo(TutorialStep.BossApproach));
        }

        [TestCase(0, TutorialStep.FirstCombat)]
        [TestCase(1, TutorialStep.CardModeIntro)]
        [TestCase(2, TutorialStep.BossFight)]
        public void StepForRoomEntered_MapsBattleRoomOrder(
            int roomIndex, TutorialStep expected)
        {
            Assert.That(
                TutorialProgression.StepForRoomEntered(roomIndex),
                Is.EqualTo(expected));
        }

        [TestCase(0, TutorialStep.RewardPickup)]
        [TestCase(1, TutorialStep.BossApproach)]
        [TestCase(2, TutorialStep.Portal)]
        public void StepForRoomCleared_MapsBattleRoomOrder(
            int roomIndex, TutorialStep expected)
        {
            Assert.That(
                TutorialProgression.StepForRoomCleared(roomIndex),
                Is.EqualTo(expected));
        }

        [Test]
        public void StepForRoom_OutOfRangeIndex_ClampsToValidSteps()
        {
            // 목록에 없는 방(-1)은 Movement로 눌려 no-op 전진이 된다.
            Assert.That(
                TutorialProgression.StepForRoomEntered(-1),
                Is.EqualTo(TutorialStep.Movement));
            // 방이 늘어나도 마지막 단계(Portal)를 넘어가지 않는다.
            Assert.That(
                TutorialProgression.StepForRoomCleared(5),
                Is.EqualTo(TutorialStep.Portal));
        }

        [Test]
        public void RoomEventSequence_ProducesTutorialStepOrder()
        {
            var progression = new TutorialProgression();
            var visited = new System.Collections.Generic.List<TutorialStep>
            {
                progression.CurrentStep
            };

            for (int room = 0; room < 3; room++)
            {
                progression.TryAdvanceTo(TutorialProgression.StepForRoomEntered(room));
                visited.Add(progression.CurrentStep);
                progression.TryAdvanceTo(TutorialProgression.StepForRoomCleared(room));
                visited.Add(progression.CurrentStep);
            }

            Assert.That(visited, Is.EqualTo(new[]
            {
                TutorialStep.Movement,
                TutorialStep.FirstCombat,
                TutorialStep.RewardPickup,
                TutorialStep.CardModeIntro,
                TutorialStep.BossApproach,
                TutorialStep.BossFight,
                TutorialStep.Portal
            }));
        }

        [Test]
        public void GetHint_EveryStep_ReturnsNonEmptyText()
        {
            foreach (TutorialStep step in
                System.Enum.GetValues(typeof(TutorialStep)))
            {
                Assert.That(
                    TutorialProgression.GetHint(step),
                    Is.Not.Null.And.Not.Empty,
                    $"{step} 단계 안내 문구가 비어 있습니다.");
            }

            Assert.That(TutorialProgression.CardModeHint, Is.Not.Empty);
        }
    }
}
