using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class EnemyCardPatternRuntimeTests
    {
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void CommitAndAdvance_CyclesAndUpdatesCardOnlyIntent(int stepCount)
        {
            EnemyCardPatternData pattern = CreatePattern(stepCount);
            var enemy = new EnemyState("runtime", "enemy.definition", 30);

            var runtime = new EnemyCardPatternRuntime(pattern, enemy);

            for (int i = 0; i < stepCount; i++)
            {
                Assert.That(runtime.CurrentStep.Id, Is.EqualTo("step." + i));
                Assert.That(enemy.CardPatternCursor, Is.EqualTo(i));
                Assert.That(enemy.CurrentCardActionId, Is.EqualTo("step." + i));
                Assert.That(enemy.CurrentActionId, Is.Null);
                runtime.CommitAndAdvance();
            }

            Assert.That(runtime.CurrentStep.Id, Is.EqualTo("step.0"));
            Object.DestroyImmediate(pattern);
        }

        [Test]
        public void Reentry_UsesPersistedCursorWithoutAdvancing()
        {
            EnemyCardPatternData pattern = CreatePattern(3);
            var enemy = new EnemyState("runtime", 30);
            var first = new EnemyCardPatternRuntime(pattern, enemy);
            first.CommitAndAdvance();

            var reentered = new EnemyCardPatternRuntime(pattern, enemy);

            Assert.That(reentered.CurrentStep.Id, Is.EqualTo("step.1"));
            Assert.That(enemy.CardPatternCursor, Is.EqualTo(1));
            Object.DestroyImmediate(pattern);
        }

        [Test]
        public void ReadAndAbandon_DoesNotAdvanceCursor()
        {
            EnemyCardPatternData pattern = CreatePattern(2);
            var enemy = new EnemyState("runtime", 30);
            var runtime = new EnemyCardPatternRuntime(pattern, enemy);

            _ = runtime.CurrentStep;

            Assert.That(enemy.CardPatternCursor, Is.Zero);
            Assert.That(enemy.CurrentCardActionId, Is.EqualTo("step.0"));
            Object.DestroyImmediate(pattern);
        }

        private static EnemyCardPatternData CreatePattern(int stepCount)
        {
            EnemyCardPatternData pattern =
                ScriptableObject.CreateInstance<EnemyCardPatternData>();
            pattern.Id = "pattern.runtime";
            pattern.Steps = new EnemyCardPatternStepData[stepCount];
            for (int i = 0; i < stepCount; i++)
            {
                pattern.Steps[i] = new EnemyCardPatternStepData
                {
                    Id = "step." + i,
                    ActionType = EnemyCardActionType.Attack,
                    DamagePerHit = 4,
                    HitCount = 1
                };
            }

            return pattern;
        }
    }
}
