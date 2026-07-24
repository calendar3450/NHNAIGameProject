using System.Collections;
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
            EnemyController[] enemies = Object.FindObjectsByType<EnemyController>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);
            Assert.That(enemies, Has.Length.GreaterThanOrEqualTo(2));

            EnterCardMode(mode, enemies[0]);
            Assert.That(mode.HasActiveCardSession, Is.True);
            Assert.That(mode.SuppressionLeaseCount, Is.EqualTo(enemies.Length - 1));

            enemies[0].State.ApplyDamage(enemies[0].State.CurrentHealth);
            yield return null;

            Assert.That(battle.Context.BattleResult, Is.EqualTo(BattleResult.None));
            Assert.That(
                battle.Context.CurrentBattleMode,
                Is.EqualTo(BattleMode.ActionMode));
            Assert.That(mode.HasActiveCardSession, Is.False);
            Assert.That(mode.SuppressionLeaseCount, Is.Zero);

            EnemyController survivor = null;
            for (int index = 0; index < enemies.Length; index++)
            {
                if (!enemies[index].State.IsDead)
                {
                    survivor = enemies[index];
                    break;
                }
            }

            Assert.That(survivor, Is.Not.Null);
            EnterCardMode(mode, survivor);
            survivor.State.ApplyDamage(survivor.State.CurrentHealth);
            yield return null;
            yield return null;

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
            EnemyController target =
                Object.FindFirstObjectByType<EnemyController>();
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
            EnemyController target =
                Object.FindFirstObjectByType<EnemyController>();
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
    }
}
