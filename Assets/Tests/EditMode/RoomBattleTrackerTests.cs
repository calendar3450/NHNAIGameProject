using System;
using System.Collections.Generic;
using System.Reflection;
using Game.Battle;
using Game.Core.Runtime;
using Game.GameFlow;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class RoomBattleTrackerTests
    {
        private static void Kill(EnemyState enemy)
        {
            enemy.ApplyDamage(enemy.MaxHealth);
        }

        [Test]
        public void Constructor_NullOrEmpty_Throws()
        {
            Assert.Throws<ArgumentException>(() => new RoomBattleTracker(null));
            Assert.Throws<ArgumentException>(() => new RoomBattleTracker(new List<EnemyState>()));
        }

        [Test]
        public void AllDead_FalseWhileAnyAlive()
        {
            var enemies = new List<EnemyState> { new EnemyState("e1", 30), new EnemyState("e2", 30) };
            using var tracker = new RoomBattleTracker(enemies);
            int fired = 0;
            tracker.OnAllEnemiesDead += () => fired++;

            Kill(enemies[0]);

            Assert.That(tracker.AllDead, Is.False);
            Assert.That(fired, Is.Zero);
        }

        [Test]
        public void LastEnemyDeath_FiresEventOnce()
        {
            var enemies = new List<EnemyState> { new EnemyState("e1", 30), new EnemyState("e2", 30) };
            using var tracker = new RoomBattleTracker(enemies);
            int fired = 0;
            tracker.OnAllEnemiesDead += () => fired++;

            Kill(enemies[0]);
            Kill(enemies[1]);

            Assert.That(tracker.AllDead, Is.True);
            Assert.That(fired, Is.EqualTo(1));
        }

        [Test]
        public void AlreadyDeadEnemies_AreNotCounted()
        {
            var deadEnemy = new EnemyState("dead", 30);
            Kill(deadEnemy);
            var enemies = new List<EnemyState> { deadEnemy, new EnemyState("alive", 30) };
            using var tracker = new RoomBattleTracker(enemies);
            int fired = 0;
            tracker.OnAllEnemiesDead += () => fired++;

            Kill(enemies[1]);

            Assert.That(fired, Is.EqualTo(1), "생성 시점에 이미 죽은 적은 남은 생존 수에 포함되지 않는다");
        }

        [Test]
        public void AllAlreadyDead_AllDeadTrue_NoEvent()
        {
            var enemy = new EnemyState("e1", 30);
            Kill(enemy);
            using var tracker = new RoomBattleTracker(new List<EnemyState> { enemy });
            int fired = 0;
            tracker.OnAllEnemiesDead += () => fired++;

            Assert.That(tracker.AllDead, Is.True, "호출자가 생성 직후 AllDead를 직접 확인해야 한다");
            Assert.That(fired, Is.Zero);
        }

        [Test]
        public void Dispose_StopsTracking()
        {
            var enemies = new List<EnemyState> { new EnemyState("e1", 30) };
            var tracker = new RoomBattleTracker(enemies);
            int fired = 0;
            tracker.OnAllEnemiesDead += () => fired++;

            tracker.Dispose();
            Kill(enemies[0]);

            Assert.That(fired, Is.Zero);
        }

        [Test]
        public void Register_AddsReinforcementBeforeTheLastInitialEnemyDies()
        {
            var initialEnemy = new EnemyState("initial", 30);
            var reinforcement = new EnemyState("reinforcement", 30);
            using var tracker = new RoomBattleTracker(new List<EnemyState> { initialEnemy });
            int fired = 0;
            tracker.OnEnemyDied += () => tracker.Register(reinforcement);
            tracker.OnAllEnemiesDead += () => fired++;

            Kill(initialEnemy);

            Assert.That(tracker.AllDead, Is.False);
            Assert.That(fired, Is.Zero);

            Kill(reinforcement);

            Assert.That(tracker.AllDead, Is.True);
            Assert.That(fired, Is.EqualTo(1));
        }

        [Test]
        public void Register_SameEnemyTwice_OnlyTracksItOnce()
        {
            var initialEnemy = new EnemyState("initial", 30);
            var reinforcement = new EnemyState("reinforcement", 30);
            using var tracker = new RoomBattleTracker(new List<EnemyState> { initialEnemy });
            int fired = 0;
            tracker.OnAllEnemiesDead += () => fired++;

            Assert.That(tracker.Register(reinforcement), Is.True);
            Assert.That(tracker.Register(reinforcement), Is.False);

            Kill(initialEnemy);
            Assert.That(fired, Is.Zero);
            Kill(reinforcement);

            Assert.That(fired, Is.EqualTo(1));
        }

        [Test]
        public void EnemyDeath_PublishesIdentityAndScoreClassExactlyOnce()
        {
            var enemy = new EnemyState("elite", 30);
            using var tracker = new RoomBattleTracker(
                new[] { enemy },
                plannedEnemyCount: 0,
                scoreClass: RunEnemyScoreClass.Elite);
            EnemyState publishedEnemy = null;
            RunEnemyScoreClass publishedClass = RunEnemyScoreClass.Normal;
            int fired = 0;
            tracker.OnClassifiedEnemyDied += (state, scoreClass) =>
            {
                publishedEnemy = state;
                publishedClass = scoreClass;
                fired++;
            };

            Kill(enemy);
            Kill(enemy);

            Assert.That(fired, Is.EqualTo(1));
            Assert.That(publishedEnemy, Is.SameAs(enemy));
            Assert.That(publishedClass, Is.EqualTo(RunEnemyScoreClass.Elite));
        }

        [Test]
        public void TerminalFlush_PublishesPendingDeathScoreExactlyOnceWithoutCompletion()
        {
            var enemy = new EnemyState("pending", 30);
            using var tracker = new RoomBattleTracker(
                new[] { enemy },
                plannedEnemyCount: 0,
                scoreClass: RunEnemyScoreClass.Elite);
            int classifiedDeaths = 0;
            int legacyDeaths = 0;
            int completions = 0;
            tracker.OnClassifiedEnemyDied += (_, _) => classifiedDeaths++;
            tracker.OnEnemyDied += () => legacyDeaths++;
            tracker.OnAllEnemiesDead += () => completions++;

            MethodInfo applyForResolver = typeof(CombatantState).GetMethod(
                "ApplyDamageForResolver",
                BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo finalizeDeath = typeof(CombatantState).GetMethod(
                "FinalizePendingDeath",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(applyForResolver, Is.Not.Null);
            Assert.That(finalizeDeath, Is.Not.Null);
            applyForResolver.Invoke(enemy, new object[] { enemy.CurrentHealth, true });

            Assert.That(enemy.CurrentHealth, Is.Zero);
            Assert.That(enemy.IsDead, Is.False);
            Assert.That(tracker.FlushDefeatedEnemiesForTerminalResult(), Is.EqualTo(1));
            finalizeDeath.Invoke(enemy, new object[] { true });

            Assert.That(classifiedDeaths, Is.EqualTo(1));
            Assert.That(legacyDeaths, Is.Zero);
            Assert.That(completions, Is.Zero);
            Assert.That(tracker.FlushDefeatedEnemiesForTerminalResult(), Is.Zero);
        }

        [Test]
        public void PendingReservation_WithNoActualEnemies_BlocksCompletion()
        {
            var enemy = new EnemyState("initial", 30);
            using var tracker = new RoomBattleTracker(new[] { enemy }, 1);
            int fired = 0;
            tracker.OnAllEnemiesDead += () => fired++;

            Kill(enemy);

            Assert.That(tracker.AliveEnemyCount, Is.Zero);
            Assert.That(tracker.PlannedEnemyCount, Is.EqualTo(1));
            Assert.That(tracker.IsComplete, Is.False);
            Assert.That(fired, Is.Zero);
        }

        [Test]
        public void ReservationConsumedAfterCommit_CompletesExactlyOnceAfterSpawnedEnemyDies()
        {
            var initial = new EnemyState("initial", 30);
            var reinforcement = new EnemyState("reinforcement", 30);
            using var tracker = new RoomBattleTracker(new[] { initial }, 1);
            int fired = 0;
            tracker.OnAllEnemiesDead += () => fired++;
            Kill(initial);

            Assert.That(tracker.TryRegisterBatch(new[] { reinforcement }), Is.True);
            tracker.ConsumePlannedEnemies(1);
            Assert.That(fired, Is.Zero);

            Kill(reinforcement);
            tracker.CancelPlannedEnemies();

            Assert.That(tracker.IsComplete, Is.True);
            Assert.That(fired, Is.EqualTo(1));
        }

        [Test]
        public void CancelLastReservation_WhenNoLiveEnemies_FiresCompletionOnce()
        {
            var enemy = new EnemyState("initial", 30);
            using var tracker = new RoomBattleTracker(new[] { enemy }, 1);
            int fired = 0;
            tracker.OnAllEnemiesDead += () => fired++;
            Kill(enemy);

            Assert.That(tracker.CancelPlannedEnemies(), Is.True);
            Assert.That(tracker.CancelPlannedEnemies(), Is.False);

            Assert.That(tracker.IsComplete, Is.True);
            Assert.That(fired, Is.EqualTo(1));
        }

        [Test]
        public void BatchRegister_InvalidElement_PerformsNoPartialRegistration()
        {
            var initial = new EnemyState("initial", 30);
            var valid = new EnemyState("valid", 30);
            var dead = new EnemyState("dead", 30);
            Kill(dead);
            using var tracker = new RoomBattleTracker(new[] { initial }, 1);

            Assert.That(tracker.TryRegisterBatch(new[] { valid, dead }), Is.False);
            Assert.That(tracker.AliveEnemyCount, Is.EqualTo(1));

            Kill(valid);
            Assert.That(tracker.AliveEnemyCount, Is.EqualTo(1));
        }

        [Test]
        public void BatchRegister_DuplicateWithinBatch_PerformsNoMutation()
        {
            var initial = new EnemyState("initial", 30);
            var reinforcement = new EnemyState("reinforcement", 30);
            using var tracker = new RoomBattleTracker(new[] { initial }, 1);

            Assert.That(tracker.TryRegisterBatch(new[] { reinforcement, reinforcement }), Is.False);
            Assert.That(tracker.AliveEnemyCount, Is.EqualTo(1));
        }

        [Test]
        public void BatchUnregister_RollsBackWithoutPublishingCompletion()
        {
            var initial = new EnemyState("initial", 30);
            var reinforcement = new EnemyState("reinforcement", 30);
            using var tracker = new RoomBattleTracker(new[] { initial }, 1);
            int fired = 0;
            tracker.OnAllEnemiesDead += () => fired++;
            Assert.That(tracker.TryRegisterBatch(new[] { reinforcement }), Is.True);

            Assert.That(tracker.TryUnregisterBatch(new[] { reinforcement }), Is.True);
            Assert.That(tracker.AliveEnemyCount, Is.EqualTo(1));
            Assert.That(fired, Is.Zero);

            Kill(reinforcement);
            Assert.That(tracker.AliveEnemyCount, Is.EqualTo(1));
        }

        [Test]
        public void BatchOperations_AfterDispose_ThrowBeforeMutation()
        {
            var initial = new EnemyState("initial", 30);
            var reinforcement = new EnemyState("reinforcement", 30);
            var tracker = new RoomBattleTracker(new[] { initial }, 1);
            tracker.Dispose();

            Assert.Throws<ObjectDisposedException>(() => tracker.TryRegisterBatch(new[] { reinforcement }));
            Assert.Throws<ObjectDisposedException>(() => tracker.TryUnregisterBatch(new[] { initial }));
            Assert.That(tracker.IsComplete, Is.False);
        }
    }
}
