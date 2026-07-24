using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Game.Battle;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using Game.GameFlow;
using Game.UI.Cards;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class M3IntegrationScenePlayModeTests
    {
        [UnityTest]
        public IEnumerator SelectedTargetDeath_TransitionsToSurvivorThenVictory()
        {
            yield return LoadIntegrationScene();

            ActionBattleController battle =
                Object.FindFirstObjectByType<ActionBattleController>(
                    FindObjectsInactive.Include);
            BattleModeController mode =
                Object.FindFirstObjectByType<BattleModeController>(
                    FindObjectsInactive.Include);
            Assert.That(battle, Is.Not.Null, "Dev_Integration has no ActionBattleController.");
            Assert.That(mode, Is.Not.Null, "Dev_Integration has no BattleModeController.");
            Assert.That(
                Object.FindFirstObjectByType<CardBattleHudPresenter>(
                    FindObjectsInactive.Include),
                Is.Not.Null);

            yield return WaitForBattleContext(battle);
            IReadOnlyList<EnemyController> enemies = battle.ActiveRoom.Enemies;
            Assert.That(enemies.Count, Is.EqualTo(3));
            Assert.That(battle.Context.EnemyStates.Count, Is.EqualTo(enemies.Count));

            EnterCardMode(mode, enemies[0]);
            Assert.That(mode.HasActiveCardSession, Is.True);
            AssertVisibleCardHudIsBound();
            Assert.That(
                mode.SuppressionLeaseCount,
                Is.EqualTo(battle.Context.EnemyStates.Count - 1));

            enemies[0].State.ApplyDamage(enemies[0].State.CurrentHealth);
            yield return null;

            Assert.That(battle.Context.BattleResult, Is.EqualTo(BattleResult.None));
            Assert.That(
                battle.Context.CurrentBattleMode,
                Is.EqualTo(BattleMode.ActionMode));
            Assert.That(mode.HasActiveCardSession, Is.False);
            Assert.That(mode.SuppressionLeaseCount, Is.Zero);

            Assert.That(CountLivingEnemies(enemies), Is.EqualTo(2));
            for (int index = 0; index < enemies.Count; index++)
            {
                EnemyController survivor = enemies[index];
                if (survivor.State.IsDead)
                {
                    continue;
                }

                EnterCardMode(mode, survivor);
                Assert.That(
                    mode.SuppressionLeaseCount,
                    Is.EqualTo(CountLivingEnemies(enemies) - 1));
                survivor.State.ApplyDamage(survivor.State.CurrentHealth);
                yield return null;
                yield return null;

                if (CountLivingEnemies(enemies) > 0)
                {
                    Assert.That(battle.Context.BattleResult, Is.EqualTo(BattleResult.None));
                    Assert.That(
                        battle.Context.CurrentBattleMode,
                        Is.EqualTo(BattleMode.ActionMode));
                }
            }

            Assert.That(battle.Context.BattleResult, Is.EqualTo(BattleResult.Victory));
            Assert.That(
                battle.Context.CurrentBattleMode,
                Is.EqualTo(BattleMode.BattleResolving));
            Assert.That(battle.IsTerminalSimulationLatched, Is.True);
            Assert.That(mode.HasActiveCardSession, Is.False);
            Assert.That(mode.SuppressionLeaseCount, Is.Zero);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator PlayerDeath_CleansCardSessionAndRemainsTerminal()
        {
            yield return LoadIntegrationScene();

            ActionBattleController battle =
                Object.FindFirstObjectByType<ActionBattleController>(
                    FindObjectsInactive.Include);
            BattleModeController mode =
                Object.FindFirstObjectByType<BattleModeController>(
                    FindObjectsInactive.Include);
            Assert.That(mode, Is.Not.Null, "Dev_Integration has no BattleModeController.");
            yield return WaitForBattleContext(battle);
            EnemyController target = battle.ActiveRoom.Enemies[0];
            Assert.That(target, Is.Not.Null, "Dev_Integration has no active enemy.");

            EnterCardMode(mode, target);
            battle.Context.PlayerState.ApplyDamage(
                battle.Context.PlayerState.CurrentHealth);
            yield return null;
            yield return null;

            Assert.That(battle.Context.BattleResult, Is.EqualTo(BattleResult.Defeat));
            Assert.That(
                battle.Context.CurrentBattleMode,
                Is.EqualTo(BattleMode.BattleResolving));
            Assert.That(battle.IsTerminalSimulationLatched, Is.True);
            Assert.That(mode.HasActiveCardSession, Is.False);
            Assert.That(mode.SuppressionLeaseCount, Is.Zero);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator ThreeCompletedTurnsAndFullEnergy_AllowManualActionReturn()
        {
            yield return LoadIntegrationScene();

            ActionBattleController battle =
                Object.FindFirstObjectByType<ActionBattleController>(
                    FindObjectsInactive.Include);
            BattleModeController mode =
                Object.FindFirstObjectByType<BattleModeController>(
                    FindObjectsInactive.Include);
            Assert.That(mode, Is.Not.Null, "Dev_Integration has no BattleModeController.");
            yield return WaitForBattleContext(battle);
            EnemyController target = battle.ActiveRoom.Enemies[0];
            Assert.That(target, Is.Not.Null, "Dev_Integration has no active enemy.");

            EnterCardMode(mode, target);
            CardModeSession session = GetCardSession(mode);
            Assert.That(session, Is.Not.Null, "Card mode session was not created.");
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(session.DeckRuntime.Hand, Has.Count.EqualTo(5));
            Assert.That(session.DeckRuntime.DrawPile, Has.Count.EqualTo(7));
            Assert.That(
                session.DeckRuntime.Hand.Count
                + session.DeckRuntime.DrawPile.Count
                + session.DeckRuntime.DiscardPile.Count
                + session.DeckRuntime.ExhaustPile.Count,
                Is.EqualTo(12));

            for (int turn = 0; turn < 3; turn++)
            {
                Assert.That(session.CardTurnController.RequestEndTurn().Succeeded, Is.True);
                Assert.That(session.CardTurnController.CompleteEnemyTurn().Succeeded, Is.True);
            }

            Assert.That(battle.Context.CardModeCompletedTurns, Is.EqualTo(3));
            Assert.That(session.DeckRuntime.CurrentEnergy, Is.EqualTo(3));
            Assert.That(mode.TryReturnToActionMode(), Is.True);
            Assert.That(
                battle.Context.CurrentBattleMode,
                Is.EqualTo(BattleMode.ActionMode));
            Assert.That(mode.HasActiveCardSession, Is.False);
            Assert.That(mode.SuppressionLeaseCount, Is.Zero);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        private static IEnumerator LoadIntegrationScene()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(
                "Dev_Integration",
                LoadSceneMode.Single);
            Assert.That(load, Is.Not.Null);
            while (!load.isDone)
            {
                yield return null;
            }

            yield return null;
            Assert.That(
                SceneManager.GetActiveScene().name,
                Is.EqualTo("Dev_Integration"),
                "The integration scene did not become active.");
        }

        private static IEnumerator WaitForBattleContext(
            ActionBattleController battle)
        {
            Assert.That(battle, Is.Not.Null, "Dev_Integration has no ActionBattleController.");
            for (int frame = 0; frame < 5 && battle.Context == null; frame++)
            {
                yield return null;
            }

            if (battle.Context == null)
            {
                Room room = Object.FindFirstObjectByType<Room>(
                    FindObjectsInactive.Include);
                Assert.That(room, Is.Not.Null, "Dev_Integration has no battle room.");
                MethodInfo enterRoom = typeof(ActionBattleController).GetMethod(
                    "HandleRoomEntered",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(
                    enterRoom,
                    Is.Not.Null,
                    "ActionBattleController.HandleRoomEntered was not found.");
                enterRoom.Invoke(battle, new object[] { room });
            }

            for (int frame = 0; frame < 120 && battle.Context == null; frame++)
            {
                yield return null;
            }

            Assert.That(
                battle.Context,
                Is.Not.Null,
                "The development room did not start a battle within 120 frames.");
            Assert.That(
                battle.ActiveRoom,
                Is.Not.Null,
                "The development room is not active.");
        }

        private static void EnterCardMode(
            BattleModeController mode,
            EnemyController target)
        {
            MethodInfo enter = typeof(BattleModeController).GetMethod(
                "EnterCardMode",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(enter, Is.Not.Null);
            enter.Invoke(mode, new object[] { target });
        }

        private static CardModeSession GetCardSession(BattleModeController mode)
        {
            FieldInfo field = typeof(BattleModeController).GetField(
                "_cardSession",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "BattleModeController._cardSession was not found.");
            return field.GetValue(mode) as CardModeSession;
        }

        private static void AssertVisibleCardHudIsBound()
        {
            GameObject panel = GameObject.Find("M3CardBattlePanel");
            Assert.That(panel, Is.Not.Null, "The visible M3 card panel was not activated.");
            CardBattleHudPresenter hud = panel.GetComponent<CardBattleHudPresenter>();
            Assert.That(hud, Is.Not.Null);

            CardHandPresenter hand = ReadPrivateField<CardHandPresenter>(
                hud,
                "handPresenter");
            Text playerHealth = ReadPrivateField<Text>(hud, "playerHealthText");
            Text enemyHealth = ReadPrivateField<Text>(hud, "enemyHealthText");
            Text phase = ReadPrivateField<Text>(hud, "phaseText");

            Assert.That(hand.VisibleCardCount, Is.EqualTo(5));
            Assert.That(playerHealth.text, Does.Not.Contain("-"));
            Assert.That(enemyHealth.text, Does.Not.Contain("-"));
            Assert.That(phase.text, Does.Not.Contain("NotStarted"));
        }

        private static T ReadPrivateField<T>(object target, string fieldName)
            where T : class
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, target.GetType().Name + "." + fieldName + " was not found.");
            return field.GetValue(target) as T;
        }

        private static int CountLivingEnemies(IReadOnlyList<EnemyController> enemies)
        {
            int count = 0;
            for (int index = 0; index < enemies.Count; index++)
            {
                if (enemies[index] != null
                    && enemies[index].State != null
                    && !enemies[index].State.IsDead)
                {
                    count++;
                }
            }

            return count;
        }
    }
}
