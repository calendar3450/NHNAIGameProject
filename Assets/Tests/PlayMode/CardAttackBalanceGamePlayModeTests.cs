#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using Game.Battle;
using Game.Cards;
using Game.Core.Runtime;
using Game.GameFlow;
using Game.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Game.Tests.PlayMode
{
    public sealed class CardAttackBalanceGamePlayModeTests
    {
        private const string GameScenePath = "Assets/Scenes/Game.unity";

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            Scene gameScene = SceneManager.GetSceneByPath(GameScenePath);
            if (gameScene.IsValid() && gameScene.isLoaded)
            {
                BattleModeController[] controllers = Object
                    .FindObjectsByType<BattleModeController>(
                        FindObjectsInactive.Include,
                        FindObjectsSortMode.None)
                    .Where(candidate => candidate.gameObject.scene == gameScene)
                    .ToArray();
                foreach (BattleModeController controller in controllers)
                {
                    Object.Destroy(controller);
                }

                yield return null;

                Scene cleanup = SceneManager.CreateScene(
                    "CardAttackBalanceGamePlayModeTestCleanup");
                SceneManager.SetActiveScene(cleanup);
                AsyncOperation unload = SceneManager.UnloadSceneAsync(gameScene);
                if (unload != null)
                {
                    yield return unload;
                }
            }

            RunProgress.ResetRun();
            yield return null;
        }

        [UnityTest]
        public IEnumerator GameScene_UsesBalancedCardCatalogAndGeneratedDescriptions()
        {
            RunProgress.ResetRun();
            Scene scene = EditorSceneManager.LoadSceneInPlayMode(
                GameScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;

            Assert.That(scene.IsValid(), Is.True);
            Assert.That(scene.path, Is.EqualTo(GameScenePath));

            BattleModeController mode = Object
                .FindObjectsByType<BattleModeController>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None)
                .Single(candidate => candidate.gameObject.scene.path == GameScenePath);
            BasicAttackCardCatalog catalog = ReadPrivateField<BasicAttackCardCatalog>(
                mode,
                "_basicAttackCardCatalog");
            Assert.That(catalog, Is.Not.Null);

            AssertMapping(catalog, StandardWeaponIds.Sniper, 12);
            AssertMapping(catalog, StandardWeaponIds.Rifle, 10);
            AssertMapping(catalog, StandardWeaponIds.Flamethrower, 3);
            AssertMapping(catalog, StandardWeaponIds.Shotgun, 9);
            AssertMapping(catalog, StandardWeaponIds.GrenadeLauncher, 15);
            AssertMapping(catalog, StandardWeaponIds.Handgun, 5);

            CardData snipe = LoadCard("card.snipe");
            Assert.That(snipe.DisplayName, Is.EqualTo("결정적 한 발"));
            Assert.That(
                snipe.Description,
                Is.EqualTo("신중하게 노린 한 발로 피해를 20 줍니다."));

            CardData ballisticPlate = LoadCard("card.ballistic_plate_upgrade");
            Assert.That(ballisticPlate.Effects[0].BlockCap, Is.Zero);
            Assert.That(
                ballisticPlate.Description,
                Is.EqualTo("방어도를 5 얻고 다음 턴에도 방어도를 유지합니다."));

            CardData shieldBash = LoadCard("card.shield_bash");
            AssertBlockDamage(
                shieldBash,
                expectedBaseValue: 3,
                expectedMultiplier: 1f,
                expectedDescription: "적에게 3 + 현재 방어도만큼 피해를 줍니다.");

            CardData shieldThrow = LoadCard("card.shield_throw");
            AssertBlockDamage(
                shieldThrow,
                expectedBaseValue: 0,
                expectedMultiplier: 2f,
                expectedDescription:
                    "방어도를 모두 소모하여, 적에게 현재 방어도 x2 만큼의 피해를 줍니다.");
            Assert.That(
                shieldThrow.Effects.Any(
                    effect => effect.EffectType == CardEffectType.ConsumeBlock),
                Is.True);

            CardData incinerate = LoadCard("card.incinerate");
            var player = new PlayerState(maxHealth: 100);
            var enemy = new EnemyState("balance.game.enemy", maxHealth: 100);
            StatusEffects.ApplySlow(player, 1, "balance.game.slow");
            StatusEffects.ApplyBurn(enemy, 5, "balance.game.burn");
            Assert.That(
                CardCombatForecast.TryCreateSlowAttackPreview(
                    incinerate,
                    player,
                    enemy,
                    out CardCombatPreviewForecast forecast),
                Is.True);
            Assert.That(forecast.AdjustedDirectDamageHits, Is.EqualTo(new[] { 26 }));
        }

        private static void AssertMapping(
            BasicAttackCardCatalog catalog,
            string weaponId,
            int expectedDamage)
        {
            BasicAttackCardCatalog.WeaponCardMapping mapping = catalog.WeaponMappings
                .Single(candidate => candidate.WeaponId == weaponId);
            Assert.That(mapping.AttackCard, Is.Not.Null);
            Assert.That(mapping.AttackCard.Cost, Is.EqualTo(1));
            Assert.That(mapping.AttackCard.Effects, Has.Length.GreaterThanOrEqualTo(1));
            Assert.That(mapping.AttackCard.Effects[0].EffectType, Is.EqualTo(CardEffectType.Damage));
            Assert.That(mapping.AttackCard.Effects[0].BaseValue, Is.EqualTo(expectedDamage));
        }

        private static CardData LoadCard(string id)
        {
            CardData card = AssetDatabase.LoadAssetAtPath<CardData>(
                $"Assets/ScriptableObjects/Cards/{id}.asset");
            Assert.That(card, Is.Not.Null, $"Missing card asset: {id}");
            return card;
        }

        private static void AssertBlockDamage(
            CardData card,
            int expectedBaseValue,
            float expectedMultiplier,
            string expectedDescription)
        {
            CardEffectData damage = card.Effects.Single(
                effect => effect.EffectType == CardEffectType.DamageFromBlock);
            Assert.That(damage.BaseValue, Is.EqualTo(expectedBaseValue));
            Assert.That(damage.Multiplier, Is.EqualTo(expectedMultiplier));
            Assert.That(damage.FinalDamageMultiplier, Is.EqualTo(1f));
            Assert.That(card.Description, Is.EqualTo(expectedDescription));
        }

        private static T ReadPrivateField<T>(object owner, string fieldName)
        {
            FieldInfo field = owner.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"Missing field {fieldName}.");
            return (T)field.GetValue(owner);
        }
    }
}
#endif
