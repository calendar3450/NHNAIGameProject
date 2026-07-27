using System.Collections.Generic;
using System.Reflection;
using Game.Battle;
using Game.Core.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.PlayMode
{
    public sealed class StatusActionProgressionPlayModeTests
    {
        private GameObject _battleObject;
        private ActionBattleController _battle;
        private MethodInfo _advanceActionSimulation;

        [SetUp]
        public void SetUp()
        {
            _battleObject = new GameObject("StatusActionProgressionBattle");
            _battle = _battleObject.AddComponent<ActionBattleController>();
            _battle.enabled = false;
            _advanceActionSimulation = typeof(ActionBattleController).GetMethod(
                "AdvanceActionSimulation",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(_advanceActionSimulation, Is.Not.Null);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_battleObject);
        }

        [Test]
        public void ActionMode_ExactSixSeconds_ExpiresSlowAndAdvancesCardEntryClock()
        {
            PlayerState player = new PlayerState();
            var aliveEnemy = new EnemyState("alive", 10);
            var deadEnemy = new EnemyState("dead", 1);
            StatusEffects.ApplySlow(player, 2, "player-slow");
            StatusEffects.ApplySlow(aliveEnemy, 2, "enemy-slow");
            StatusEffects.ApplySlow(deadEnemy, 2, "dead-slow");
            deadEnemy.ApplyDamage(1);
            BattleContext context = BindContext(
                player,
                new[] { aliveEnemy, deadEnemy },
                new StatusTimingConfig());

            Assert.That(StatusEffects.SlowMultiplier, Is.EqualTo(0.75f));
            InvokeAdvance(6f, isGamePaused: false);

            Assert.That(StatusEffects.HasSlow(player), Is.False);
            Assert.That(StatusEffects.HasSlow(aliveEnemy), Is.False);
            Assert.That(
                StatusEffects.HasSlow(deadEnemy),
                Is.True,
                "Dead enemies must not consume action status time.");
            Assert.That(context.ActionModeElapsedTime, Is.EqualTo(6f));
        }

        [Test]
        public void TargetSelectionCardAndTransitions_DoNotAdvanceStatusOrClock()
        {
            PlayerState player = new PlayerState();
            var enemy = new EnemyState("enemy", 10);
            StatusEffects.ApplySlow(player, 2, "player-slow");
            StatusEffects.ApplySlow(enemy, 2, "enemy-slow");
            BattleContext context = BindContext(
                player,
                new[] { enemy },
                new StatusTimingConfig());
            BattleMode[] blockedModes =
            {
                BattleMode.CardTargetSelection,
                BattleMode.ModeTransitionToCard,
                BattleMode.CardMode,
                BattleMode.ModeTransitionToAction
            };

            for (int index = 0; index < blockedModes.Length; index++)
            {
                context.CurrentBattleMode = blockedModes[index];
                InvokeAdvance(1.5f, isGamePaused: false);
            }

            Assert.That(player.StatusEffects[0].UnitProgressSeconds, Is.Zero);
            Assert.That(enemy.StatusEffects[0].UnitProgressSeconds, Is.Zero);
            Assert.That(context.ActionModeElapsedTime, Is.Zero);
        }

        [Test]
        public void ActionModePause_UsesInjectedPolicyAndCustomUnitDuration()
        {
            PlayerState defaultPlayer = new PlayerState();
            var defaultEnemy = new EnemyState("default", 10);
            StatusEffects.ApplySlow(defaultEnemy, 1, "slow");
            BattleContext defaultContext = BindContext(
                defaultPlayer,
                new[] { defaultEnemy },
                new StatusTimingConfig());

            InvokeAdvance(3f, isGamePaused: true);

            Assert.That(StatusEffects.HasSlow(defaultEnemy), Is.True);
            Assert.That(defaultEnemy.StatusEffects[0].UnitProgressSeconds, Is.Zero);
            Assert.That(defaultContext.ActionModeElapsedTime, Is.Zero);

            var customEnemy = new EnemyState("custom", 10);
            StatusEffects.ApplySlow(customEnemy, 1, "slow");
            BattleContext customContext = BindContext(
                new PlayerState(),
                new[] { customEnemy },
                new StatusTimingConfig(
                    actionSecondsPerUnit: 2f,
                    pauseDuringTransition: true,
                    pauseDuringGamePause: false));

            InvokeAdvance(2f, isGamePaused: true);

            Assert.That(StatusEffects.HasSlow(customEnemy), Is.False);
            Assert.That(customContext.ActionModeElapsedTime, Is.EqualTo(2f));
        }

        [Test]
        public void CardRoundTrip_PreservesPartialActionProgressUntilActionResumes()
        {
            var enemy = new EnemyState("enemy", 10);
            StatusEffects.ApplySlow(enemy, 2, "slow");
            BattleContext context = BindContext(
                new PlayerState(),
                new[] { enemy },
                new StatusTimingConfig());

            InvokeAdvance(1.2f, isGamePaused: false);
            context.CurrentBattleMode = BattleMode.CardMode;
            StatusEffects.AdvanceCardTurn(enemy);
            InvokeAdvance(10f, isGamePaused: false);

            Assert.That(enemy.StatusEffects[0].StackCount, Is.EqualTo(1));
            Assert.That(
                enemy.StatusEffects[0].UnitProgressSeconds,
                Is.EqualTo(1.2f).Within(0.0001f));

            context.CurrentBattleMode = BattleMode.ActionMode;
            InvokeAdvance(1.8f, isGamePaused: false);

            Assert.That(StatusEffects.HasSlow(enemy), Is.False);
            Assert.That(context.ActionModeElapsedTime, Is.EqualTo(3f).Within(0.0001f));
        }

        [Test]
        public void ActionMode_BurnUsesControllerResolverAndTicksAtBoundary()
        {
            var enemy = new EnemyState("enemy", 20);
            BattleContext context = BindContext(
                new PlayerState(),
                new[] { enemy },
                new StatusTimingConfig());
            StatusEffects.ApplyBurn(enemy, 4, 3, "card.flamethrower");

            InvokeAdvance(2.9f, isGamePaused: false);
            InvokeAdvance(0.1f, isGamePaused: false);

            Assert.That(enemy.CurrentHealth, Is.EqualTo(16));
            Assert.That(enemy.StatusEffects[0].RemainingUnits, Is.EqualTo(2));
            Assert.That(enemy.StatusEffects[0].UnitProgressSeconds, Is.Zero);
            Assert.That(context.ActionModeElapsedTime, Is.EqualTo(3f).Within(0.0001f));
        }

        [Test]
        public void PauseAndTransition_DoNotAdvanceBurnButPartialProgressSurvives()
        {
            var enemy = new EnemyState("enemy", 20);
            BattleContext context = BindContext(
                new PlayerState(),
                new[] { enemy },
                new StatusTimingConfig());
            StatusEffects.ApplyBurn(enemy, 4, 3, "card.flamethrower");

            InvokeAdvance(1.2f, isGamePaused: false);
            InvokeAdvance(1f, isGamePaused: true);
            context.CurrentBattleMode = BattleMode.ModeTransitionToCard;
            InvokeAdvance(1f, isGamePaused: false);

            Assert.That(enemy.CurrentHealth, Is.EqualTo(20));
            Assert.That(
                enemy.StatusEffects[0].UnitProgressSeconds,
                Is.EqualTo(1.2f).Within(0.0001f));

            context.CurrentBattleMode = BattleMode.ActionMode;
            InvokeAdvance(1.8f, isGamePaused: false);

            Assert.That(enemy.CurrentHealth, Is.EqualTo(16));
            Assert.That(enemy.StatusEffects[0].RemainingUnits, Is.EqualTo(2));
            Assert.That(enemy.StatusEffects[0].UnitProgressSeconds, Is.Zero);
        }

        private BattleContext BindContext(
            PlayerState player,
            IReadOnlyList<EnemyState> enemies,
            StatusTimingConfig timingConfig)
        {
            var context = new BattleContext(player, enemies, timingConfig)
            {
                CurrentBattleMode = BattleMode.ActionMode
            };
            typeof(ActionBattleController)
                .GetProperty(
                    nameof(ActionBattleController.Context),
                    BindingFlags.Instance | BindingFlags.Public)
                .SetValue(_battle, context);
            return context;
        }

        private void InvokeAdvance(float deltaSeconds, bool isGamePaused)
        {
            _advanceActionSimulation.Invoke(
                _battle,
                new object[] { deltaSeconds, isGamePaused });
        }
    }
}
