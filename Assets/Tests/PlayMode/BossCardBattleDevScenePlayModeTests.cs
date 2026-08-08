#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using Game.Battle;
using Game.Development;
using Game.Enemies;
using Game.GameFlow;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed class BossCardBattleDevScenePlayModeTests
    {
        private const string ScenePath =
            "Assets/Scenes/Development/Dev_BossCardBattle.unity";

        [UnityTest]
        public IEnumerator DeckSelection_StartsSingleBossWithCardCooldownBypass()
        {
            RunProgress.ResetRun();
            Scene scene = EditorSceneManager.LoadSceneInPlayMode(
                ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return new WaitForFixedUpdate();

            CardDeckProfileSelector selector = Find<CardDeckProfileSelector>(scene);
            BossCardBattleDevBootstrap bootstrap = Find<BossCardBattleDevBootstrap>(scene);
            ActionBattleController battle = Find<ActionBattleController>(scene);
            EnemyController boss = ReadPrivateField<EnemyController>(bootstrap, "_boss");
            Assert.That(selector, Is.Not.Null);
            Assert.That(battle.Context, Is.Not.Null);
            Assert.That(boss.Data.Id, Is.EqualTo("boss.warlord"));
            Assert.That(boss.gameObject.activeSelf, Is.False);

            selector.SelectBurnProfile();
            yield return null;

            Assert.That(bootstrap.HasStartedEncounter, Is.True);
            Assert.That(boss.gameObject.activeSelf, Is.True);
            Assert.That(battle.ActiveRoom.Enemies, Has.Count.EqualTo(1));
            Assert.That(battle.Context.HasCardModeCooldownBypass, Is.True);
            Assert.That(
                ReadPrivateField<bool>(Find<CardDuelRunner>(scene), "_useFixedSessionSeed"),
                Is.True);
            Assert.That(
                ReadPrivateField<int>(Find<CardDuelRunner>(scene), "_fixedSessionSeed"),
                Is.EqualTo(12345));
        }

        [UnityTest]
        public IEnumerator CarriedDeck_DoesNotBypassExplicitDeckSelection()
        {
            RunProgress.ResetRun();
            RunProgress.AdvanceFloor(
                new Game.Cards.CardData[0],
                deckProfileId: "deck.starter.burn");

            Scene scene = EditorSceneManager.LoadSceneInPlayMode(
                ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return new WaitForFixedUpdate();

            BossCardBattleDevBootstrap bootstrap = Find<BossCardBattleDevBootstrap>(scene);
            EnemyController boss = ReadPrivateField<EnemyController>(bootstrap, "_boss");
            CardDuelRunner runner = Find<CardDuelRunner>(scene);

            Assert.That(bootstrap.HasStartedEncounter, Is.False);
            Assert.That(boss.gameObject.activeSelf, Is.False);
            Assert.That(runner.SelectedDeckProfileId, Is.Empty);

            Find<CardDeckProfileSelector>(scene).SelectBlockProfile();
            yield return null;

            Assert.That(bootstrap.HasStartedEncounter, Is.True);
            Assert.That(boss.gameObject.activeSelf, Is.True);
            Assert.That(runner.SelectedDeckProfileId, Is.EqualTo("deck.starter.block"));
        }

        private static T Find<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T component = root.GetComponentInChildren<T>(true);
                if (component != null)
                {
                    return component;
                }
            }
            return null;
        }

        private static T ReadPrivateField<T>(object owner, string fieldName)
        {
            Assert.That(owner, Is.Not.Null);
            FieldInfo field = owner.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, fieldName);
            return (T)field.GetValue(owner);
        }
    }
}
#endif
