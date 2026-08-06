using System;
using System.Collections.Generic;
using Game.Battle;
using Game.Core.Runtime;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class BattleContextTests
    {
        private sealed class CompletionGateStub : IBattleCompletionGate
        {
            public bool IsComplete { get; set; }
        }

        private static readonly DamageResolver Resolver = new DamageResolver();

        private static BattleContext CreateContext(int enemyCount = 2, int enemyHealth = 100)
        {
            var enemies = new List<EnemyState>();
            for (int i = 0; i < enemyCount; i++)
            {
                enemies.Add(new EnemyState($"e{i + 1}", enemyHealth));
            }

            return new BattleContext(new PlayerState(), enemies);
        }

        private static void Kill(CombatantState target)
        {
            Resolver.Resolve(
                new DamageRequest("test", "target", target.MaxHealth + 1),
                target);
        }

        [Test]
        public void Constructor_NullPlayer_Throws()
        {
            var enemies = new List<EnemyState> { new EnemyState("e1", 100) };

            Assert.Throws<ArgumentNullException>(() => new BattleContext(null, enemies));
        }

        [Test]
        public void Constructor_NullOrEmptyEnemies_Throws()
        {
            var player = new PlayerState();

            Assert.Throws<ArgumentException>(() => new BattleContext(player, null));
            Assert.Throws<ArgumentException>(() => new BattleContext(player, new List<EnemyState>()));
        }

        [Test]
        public void Constructor_InitialState()
        {
            BattleContext context = CreateContext();

            Assert.That(context.CurrentBattleMode, Is.EqualTo(BattleMode.BattleInitializing));
            Assert.That(context.BattleResult, Is.EqualTo(BattleResult.None));
            Assert.That(context.RewardGranted, Is.False);
            Assert.That(context.IsCardDuelActive, Is.False);
            Assert.That(context.SelectedCardTarget, Is.Null);
            Assert.That(context.CardModeCompletedTurns, Is.Zero);
            Assert.That(context.ActionModeElapsedTime, Is.Zero);
            Assert.That(context.HasCardModeCooldownBypass, Is.False);
            Assert.That(context.EnemyStates, Has.Count.EqualTo(2));
            Assert.That(context.FrozenNonSelectedEnemies, Is.Empty);
            Assert.That(context.ActiveStatusEffects, Is.Empty);
        }

        [Test]
        public void CardModeCooldownBypass_GrantAndConsume_AreIdempotent()
        {
            BattleContext context = CreateContext();

            context.GrantCardModeCooldownBypass();
            context.GrantCardModeCooldownBypass();
            Assert.That(context.HasCardModeCooldownBypass, Is.True);

            context.ConsumeCardModeCooldownBypass();
            context.ConsumeCardModeCooldownBypass();
            Assert.That(context.HasCardModeCooldownBypass, Is.False);
        }

        [Test]
        public void AreAllEnemiesDead_SomeAlive_False()
        {
            BattleContext context = CreateContext();
            Kill(context.EnemyStates[0]);

            Assert.That(context.AreAllEnemiesDead(), Is.False);
        }

        [Test]
        public void AreAllEnemiesDead_AllDead_True()
        {
            BattleContext context = CreateContext();
            Kill(context.EnemyStates[0]);
            Kill(context.EnemyStates[1]);

            Assert.That(context.AreAllEnemiesDead(), Is.True);
        }

        [Test]
        public void EvaluateBattleResult_AllEnemiesDead_Victory()
        {
            BattleContext context = CreateContext();
            Kill(context.EnemyStates[0]);
            Kill(context.EnemyStates[1]);

            BattleResult result = context.EvaluateBattleResult();

            Assert.That(result, Is.EqualTo(BattleResult.Victory));
            Assert.That(context.BattleResult, Is.EqualTo(BattleResult.Victory));
        }

        [Test]
        public void EvaluateBattleResult_AllEnemiesDeadWithIncompleteGate_RemainsUndecided()
        {
            BattleContext context = CreateContext();
            using var gate = new RoomBattleTracker(context.EnemyStates, 1);
            context.AttachBattleCompletionGate(gate);
            Kill(context.EnemyStates[0]);
            Kill(context.EnemyStates[1]);

            Assert.That(context.EvaluateBattleResult(), Is.EqualTo(BattleResult.None));

            gate.CancelPlannedEnemies();
            Assert.That(context.EvaluateBattleResult(), Is.EqualTo(BattleResult.Victory));
        }

        [Test]
        public void EvaluateBattleResult_PlayerDead_Defeat()
        {
            BattleContext context = CreateContext();
            Kill(context.PlayerState);

            Assert.That(context.EvaluateBattleResult(), Is.EqualTo(BattleResult.Defeat));
        }

        // 동시 사망 = 패배 (COMBAT_RULES 14.3)
        [Test]
        public void EvaluateBattleResult_SimultaneousDeath_Defeat()
        {
            BattleContext context = CreateContext();
            Kill(context.EnemyStates[0]);
            Kill(context.EnemyStates[1]);
            Kill(context.PlayerState);

            Assert.That(context.EvaluateBattleResult(), Is.EqualTo(BattleResult.Defeat));
        }

        [Test]
        public void EvaluateBattleResult_SimultaneousDeathWithIncompleteGate_DefeatStillWins()
        {
            BattleContext context = CreateContext();
            context.AttachBattleCompletionGate(new CompletionGateStub());
            Kill(context.EnemyStates[0]);
            Kill(context.EnemyStates[1]);
            Kill(context.PlayerState);

            Assert.That(context.EvaluateBattleResult(), Is.EqualTo(BattleResult.Defeat));
        }

        [Test]
        public void BatchRegistration_InvalidElement_DoesNotPartiallyRegister()
        {
            BattleContext context = CreateContext(1);
            var valid = new EnemyState("valid", 100);
            var dead = new EnemyState("dead", 100);
            Kill(dead);

            bool registered = context.TryRegisterEnemies(new[] { valid, dead });

            Assert.That(registered, Is.False);
            Assert.That(context.FindEnemy("valid"), Is.Null);
            Assert.That(context.EnemyStates, Has.Count.EqualTo(1));
        }

        [Test]
        public void BatchRegistration_DuplicateWithinBatch_DoesNotMutate()
        {
            BattleContext context = CreateContext(1);
            var reinforcement = new EnemyState("reinforcement", 100);

            Assert.That(context.TryRegisterEnemies(new[] { reinforcement, reinforcement }), Is.False);
            Assert.That(context.FindEnemy("reinforcement"), Is.Null);
        }

        [Test]
        public void BatchUnregister_AllowsCrossOwnerRollbackAtomically()
        {
            BattleContext context = CreateContext(1);
            var first = new EnemyState("r1", 100);
            var second = new EnemyState("r2", 100);
            Assert.That(context.TryRegisterEnemies(new[] { first, second }), Is.True);

            Assert.That(context.TryUnregisterEnemies(new[] { first, second }), Is.True);
            Assert.That(context.FindEnemy("r1"), Is.Null);
            Assert.That(context.FindEnemy("r2"), Is.Null);
            Assert.That(context.EnemyStates, Has.Count.EqualTo(1));
        }

        [Test]
        public void BatchUnregister_MissingElement_DoesNotPartiallyRemove()
        {
            BattleContext context = CreateContext(1);
            var registered = new EnemyState("registered", 100);
            var missing = new EnemyState("missing", 100);
            Assert.That(context.TryRegisterEnemies(new[] { registered }), Is.True);

            Assert.That(context.TryUnregisterEnemies(new[] { registered, missing }), Is.False);
            Assert.That(context.FindEnemy("registered"), Is.SameAs(registered));
        }

        [Test]
        public void DetachBattleCompletionGate_OnlyDetachesExpectedInstance()
        {
            BattleContext context = CreateContext();
            var oldGate = new CompletionGateStub();
            var currentGate = new CompletionGateStub();
            context.AttachBattleCompletionGate(currentGate);

            Assert.That(context.DetachBattleCompletionGate(oldGate), Is.False);
            Assert.That(context.CompletionGate, Is.SameAs(currentGate));
            Assert.That(context.DetachBattleCompletionGate(currentGate), Is.True);
            Assert.That(context.CompletionGate, Is.Null);
        }

        [Test]
        public void EvaluateBattleResult_NoOneDecided_None()
        {
            BattleContext context = CreateContext();

            Assert.That(context.EvaluateBattleResult(), Is.EqualTo(BattleResult.None));
        }

        // 이미 결정된 결과는 재평가로 뒤집히지 않음 (중복 판정 방지, COMBAT_RULES 3)
        [Test]
        public void EvaluateBattleResult_AlreadyDecided_NotOverwritten()
        {
            BattleContext context = CreateContext();
            Kill(context.EnemyStates[0]);
            Kill(context.EnemyStates[1]);
            context.EvaluateBattleResult();

            Kill(context.PlayerState);
            BattleResult result = context.EvaluateBattleResult();

            Assert.That(result, Is.EqualTo(BattleResult.Victory));
        }

        [Test]
        public void FindEnemy_ById()
        {
            BattleContext context = CreateContext();

            EnemyState found = context.FindEnemy("e2");

            Assert.That(found, Is.Not.Null);
            Assert.That(found.EnemyId, Is.EqualTo("e2"));
        }

        [Test]
        public void FindEnemy_Unknown_ReturnsNull()
        {
            BattleContext context = CreateContext();

            Assert.That(context.FindEnemy("missing"), Is.Null);
        }
    }
}
