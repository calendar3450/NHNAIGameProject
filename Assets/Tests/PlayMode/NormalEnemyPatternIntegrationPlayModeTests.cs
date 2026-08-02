using System.Collections;
using Game.Battle;
using Game.Cards;
using Game.Core.Runtime;
using Game.Development;
using Game.Enemies;
using Game.GameFlow;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed class NormalEnemyPatternIntegrationPlayModeTests
    {
        [UnityTest]
        public IEnumerator DevIntegration_UsesCommonTenAndPatternLinkedEnemies()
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

            CardDuelRunner runner = Object.FindFirstObjectByType<CardDuelRunner>(
                FindObjectsInactive.Include);
            Assert.That(runner, Is.Not.Null);
            Assert.That(runner.PlayerDeck, Is.Not.Null);
            Assert.That(runner.PlayerDeck.Cards, Has.Count.EqualTo(10));
            Assert.That(runner.RequiredBasicAttackSlotCount, Is.EqualTo(4));

            EnemySpawnPoint[] spawnPoints =
                Object.FindObjectsByType<EnemySpawnPoint>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);
            Assert.That(spawnPoints, Is.Not.Empty);
            foreach (EnemySpawnPoint spawnPoint in spawnPoints)
            {
                Assert.That(spawnPoint.EnemyPrefab, Is.Not.Null, spawnPoint.name);
                Assert.That(spawnPoint.EnemyPrefab.Data, Is.Not.Null, spawnPoint.name);
                Assert.That(
                    spawnPoint.EnemyPrefab.Data.CardPattern,
                    Is.Not.Null,
                    spawnPoint.EnemyPrefab.Data.Id);
            }
        }

        [UnityTest]
        public IEnumerator DevCoreCard_ReentryPreservesPatternCursorAndBlockAcrossRepresentativeCycles()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(
                "Dev_CoreCard",
                LoadSceneMode.Single);
            Assert.That(load, Is.Not.Null);
            while (!load.isDone)
            {
                yield return null;
            }
            yield return null;

            CardRuntimeDemoController controller =
                Object.FindFirstObjectByType<CardRuntimeDemoController>();
            Assert.That(controller, Is.Not.Null);
            Assert.That(controller.EnemyStates, Has.Count.EqualTo(11));
            Assert.That(TotalCards(controller.DeckRuntime), Is.EqualTo(10));
            Assert.That(
                controller.CardTurnController.CurrentCardAction,
                Is.Not.Null);
            Assert.That(
                controller.CardTurnController.CurrentCardAction.ActionType,
                Is.EqualTo(EnemyCardActionType.Attack));

            // Territory Watcher opens with a no-damage Prepare step.
            controller.SelectNextEnemy();
            controller.SelectNextEnemy();
            int healthBeforePrepare = controller.PlayerState.CurrentHealth;
            ResolveTurn(controller);
            Assert.That(controller.PlayerState.CurrentHealth, Is.EqualTo(healthBeforePrepare));
            Assert.That(controller.EnemyState.CardPatternCursor, Is.EqualTo(1));

            // Sentinel grants Block, then a transient session re-entry must reuse
            // both its EnemyState cursor and its battle-owned BlockRuntime.
            controller.SelectNextEnemy();
            BlockRuntime sentinelBlock = controller.EnemyBlockRuntime;
            ResolveTurn(controller);
            Assert.That(controller.EnemyState.Block, Is.EqualTo(5));
            Assert.That(controller.EnemyState.CardPatternCursor, Is.EqualTo(1));
            EnemyState sentinelState = controller.EnemyState;
            controller.ReenterSelectedEnemy();
            Assert.That(controller.EnemyState, Is.SameAs(sentinelState));
            Assert.That(controller.EnemyBlockRuntime, Is.SameAs(sentinelBlock));
            Assert.That(controller.EnemyState.Block, Is.EqualTo(5));
            Assert.That(controller.EnemyState.CardPatternCursor, Is.EqualTo(1));
            Assert.That(
                controller.CardTurnController.CurrentCardAction.ActionType,
                Is.EqualTo(EnemyCardActionType.Attack));

            // Wisp and Chill Censer expose the shared Burn/Slow status rules.
            controller.SelectNextEnemy();
            ResolveTurn(controller);
            Assert.That(
                StatusEffects.GetBurnStacks(controller.PlayerState),
                Is.EqualTo(2));

            for (int index = 0; index < 5; index++)
            {
                controller.SelectNextEnemy();
            }
            Assert.That(
                controller.SelectedEnemyDefinition.Id,
                Is.EqualTo("enemy.censer"));
            ResolveTurn(controller);
            Assert.That(
                StatusEffects.HasSlow(controller.PlayerState),
                Is.True);
        }

        private static void ResolveTurn(CardRuntimeDemoController controller)
        {
            CardTurnResult end = controller.CardTurnController.RequestEndTurn();
            Assert.That(end.Succeeded, Is.True, end.FailureReason.ToString());
            CardTurnResult complete =
                controller.CardTurnController.CompleteEnemyTurn();
            Assert.That(
                complete.Succeeded,
                Is.True,
                complete.FailureReason.ToString());
        }

        private static int TotalCards(DeckRuntime deck) =>
            deck.DrawPile.Count
            + deck.Hand.Count
            + deck.DiscardPile.Count
            + deck.ExhaustPile.Count;
    }
}
