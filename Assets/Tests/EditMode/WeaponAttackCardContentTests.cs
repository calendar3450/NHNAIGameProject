#if UNITY_EDITOR
using System.Collections.Generic;
using Game.Cards;
using Game.Core.Runtime;
using Game.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Verifies the persistent weapon attack cards generated for WEAPON-CARD-003.
    /// </summary>
    public sealed class WeaponAttackCardContentTests
    {
        private const string CardsFolder = "Assets/ScriptableObjects/Cards/";
        private const string EffectsFolder =
            "Assets/ScriptableObjects/CardEffects/";

        [Test]
        public void PersistentWeaponAttackCards_MatchApprovedContentContract()
        {
            CardData sniper = Load<CardData>(
                CardsFolder + "card.basic_attack.sniper.asset");
            CardData rifle = Load<CardData>(
                CardsFolder + "card.basic_attack.rifle.asset");
            CardData flamethrower = Load<CardData>(
                CardsFolder + "card.basic_attack.flamethrower.asset");
            CardData shotgun = Load<CardData>(
                CardsFolder + "card.basic_attack.shotgun.asset");
            CardData grenadeLauncher = Load<CardData>(
                CardsFolder + "card.basic_attack.grenade_launcher.asset");
            CardData handgun = Load<CardData>(
                CardsFolder + "card.basic_attack.handgun.asset");
            CardEffectData sniperDamage = Load<CardEffectData>(
                EffectsFolder + "card.basic_attack.sniper.damage.asset");
            CardEffectData rifleDamage = Load<CardEffectData>(
                EffectsFolder + "card.basic_attack.rifle.damage.asset");
            CardEffectData flamethrowerDamage = Load<CardEffectData>(
                EffectsFolder + "card.basic_attack.flamethrower.damage.asset");
            CardEffectData flamethrowerBurn = Load<CardEffectData>(
                EffectsFolder + "card.basic_attack.flamethrower.burn.asset");
            CardEffectData shotgunDamage = Load<CardEffectData>(
                EffectsFolder + "card.basic_attack.shotgun.damage.asset");
            CardEffectData grenadeLauncherDamage = Load<CardEffectData>(
                EffectsFolder + "card.basic_attack.grenade_launcher.damage.asset");
            CardEffectData handgunDamage = Load<CardEffectData>(
                EffectsFolder + "card.basic_attack.handgun.damage.asset");

            AssertBaseCard(
                sniper,
                "card.basic_attack.sniper",
                "저격 사격",
                StandardWeaponIds.Sniper,
                expectedEffectCount: 1);
            AssertBaseCard(
                rifle,
                "card.basic_attack.rifle",
                "소총 사격",
                StandardWeaponIds.Rifle,
                expectedEffectCount: 1);
            AssertBaseCard(
                flamethrower,
                "card.basic_attack.flamethrower",
                "화염 방사",
                StandardWeaponIds.Flamethrower,
                expectedEffectCount: 2);
            AssertBaseCard(
                shotgun,
                "card.basic_attack.shotgun",
                "샷건 사격",
                StandardWeaponIds.Shotgun,
                expectedEffectCount: 1);
            AssertBaseCard(
                grenadeLauncher,
                "card.basic_attack.grenade_launcher",
                "유탄 사격",
                StandardWeaponIds.GrenadeLauncher,
                expectedEffectCount: 1);
            AssertBaseCard(
                handgun,
                "card.basic_attack.handgun",
                "권총 사격",
                StandardWeaponIds.Handgun,
                expectedEffectCount: 1);

            AssertDamageEffect(sniperDamage, expectedDamage: 12);
            AssertDamageEffect(rifleDamage, expectedDamage: 10);
            AssertDamageEffect(flamethrowerDamage, expectedDamage: 3);
            AssertDamageEffect(shotgunDamage, expectedDamage: 9);
            AssertDamageEffect(grenadeLauncherDamage, expectedDamage: 15);
            AssertDamageEffect(handgunDamage, expectedDamage: 5);
            AssertBurnEffect(flamethrowerBurn);

            Assert.That(sniper.Effects[0], Is.SameAs(sniperDamage));
            Assert.That(rifle.Effects[0], Is.SameAs(rifleDamage));
            Assert.That(flamethrower.Effects[0], Is.SameAs(flamethrowerDamage),
                "Flamethrower must resolve immediate damage first.");
            Assert.That(flamethrower.Effects[1], Is.SameAs(flamethrowerBurn),
                "Flamethrower must apply burn after immediate damage.");
            Assert.That(shotgun.Effects[0], Is.SameAs(shotgunDamage));
            Assert.That(grenadeLauncher.Effects[0], Is.SameAs(grenadeLauncherDamage));
            Assert.That(handgun.Effects[0], Is.SameAs(handgunDamage));
            Assert.That(handgunDamage, Is.Not.SameAs(sniperDamage));

            var distinctAssets = new HashSet<Object>
            {
                sniper,
                rifle,
                flamethrower,
                shotgun,
                grenadeLauncher,
                handgun,
                sniperDamage,
                rifleDamage,
                flamethrowerDamage,
                flamethrowerBurn,
                shotgunDamage,
                grenadeLauncherDamage,
                handgunDamage
            };
            Assert.That(distinctAssets, Has.Count.EqualTo(13),
                "Each card and effect must be a distinct persistent asset.");

            BasicAttackCardCatalog catalog = Load<BasicAttackCardCatalog>(
                CardsFolder + "BasicAttackCardCatalog.asset");
            Assert.That(catalog.WeaponMappings, Has.Length.EqualTo(6));
            string[] expectedWeaponIds =
            {
                StandardWeaponIds.Sniper,
                StandardWeaponIds.Rifle,
                StandardWeaponIds.Flamethrower,
                StandardWeaponIds.Shotgun,
                StandardWeaponIds.GrenadeLauncher,
                StandardWeaponIds.Handgun
            };
            CardData[] expectedCards =
            {
                sniper,
                rifle,
                flamethrower,
                shotgun,
                grenadeLauncher,
                handgun
            };
            for (int index = 0; index < expectedWeaponIds.Length; index++)
            {
                Assert.That(
                    catalog.WeaponMappings[index].WeaponId,
                    Is.EqualTo(expectedWeaponIds[index]));
                Assert.That(
                    catalog.WeaponMappings[index].AttackCard,
                    Is.SameAs(expectedCards[index]));
            }
        }

        private static void AssertBaseCard(
            CardData card,
            string expectedId,
            string expectedDisplayName,
            string expectedWeaponTag,
            int expectedEffectCount)
        {
            Assert.That(card.TryValidate(out string error), Is.True, error);
            Assert.That(card.Id, Is.EqualTo(expectedId));
            Assert.That(card.DisplayName, Is.EqualTo(expectedDisplayName));
            Assert.That(card.Cost, Is.EqualTo(1));
            Assert.That(card.CardType, Is.EqualTo(CardType.Attack));
            Assert.That(card.TargetType, Is.EqualTo(CardTargetType.SingleEnemy));
            Assert.That(card.Effects, Has.Length.EqualTo(expectedEffectCount));
            Assert.That(card.Tags, Is.EqualTo(new[] { expectedWeaponTag }));
            Assert.That(card.Artwork, Is.Not.Null);
        }

        private static void AssertDamageEffect(
            CardEffectData effect,
            int expectedDamage)
        {
            Assert.That(effect.TryValidate(out string error), Is.True, error);
            Assert.That(effect.EffectType, Is.EqualTo(CardEffectType.Damage));
            Assert.That(effect.TargetRule,
                Is.EqualTo(CardTargetRule.SelectedTarget));
            Assert.That(effect.BaseValue, Is.EqualTo(expectedDamage));
            Assert.That(effect.FinalDamageMultiplier, Is.EqualTo(1f));
            Assert.That(effect.Duration, Is.Zero);
            Assert.That(effect.StackCount, Is.EqualTo(1));
            Assert.That(effect.StatusEffectId, Is.Null.Or.Empty);
        }

        private static void AssertBurnEffect(CardEffectData effect)
        {
            Assert.That(effect.TryValidate(out string error), Is.True, error);
            Assert.That(effect.EffectType,
                Is.EqualTo(CardEffectType.ApplyStatus));
            Assert.That(effect.TargetRule,
                Is.EqualTo(CardTargetRule.SelectedTarget));
            Assert.That(effect.BaseValue, Is.Zero);
            Assert.That(effect.Duration, Is.Zero);
            Assert.That(effect.StackCount, Is.EqualTo(1));
            Assert.That(effect.StatusEffectId, Is.EqualTo(StatusEffects.BurnId));
        }

        private static T Load<T>(string path) where T : Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(asset, Is.Not.Null, path + " is missing.");
            return asset;
        }
    }
}
#endif
