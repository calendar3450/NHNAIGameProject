#if UNITY_EDITOR
using System.Collections.Generic;
using Game.Cards;
using Game.Core.Runtime;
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
            CardData pistol = Load<CardData>(
                CardsFolder + "card.basic_attack.pistol.asset");
            CardData rifle = Load<CardData>(
                CardsFolder + "card.basic_attack.rifle.asset");
            CardData flamethrower = Load<CardData>(
                CardsFolder + "card.basic_attack.flamethrower.asset");
            CardData shotgun = Load<CardData>(
                CardsFolder + "card.basic_attack.shotgun.asset");
            CardData grenadeLauncher = Load<CardData>(
                CardsFolder + "card.basic_attack.grenade_launcher.asset");
            CardEffectData pistolDamage = Load<CardEffectData>(
                EffectsFolder + "card.basic_attack.pistol.damage.asset");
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

            AssertBaseCard(
                pistol,
                "card.basic_attack.pistol",
                "저격 사격",
                expectedEffectCount: 1);
            AssertBaseCard(
                rifle,
                "card.basic_attack.rifle",
                "소총 사격",
                expectedEffectCount: 1);
            AssertBaseCard(
                flamethrower,
                "card.basic_attack.flamethrower",
                "화염 방사",
                expectedEffectCount: 2);
            AssertBaseCard(
                shotgun,
                "card.basic_attack.shotgun",
                "샷건 사격",
                expectedEffectCount: 1);
            AssertBaseCard(
                grenadeLauncher,
                "card.basic_attack.grenade_launcher",
                "유탄 사격",
                expectedEffectCount: 1);

            AssertDamageEffect(pistolDamage, expectedDamage: 4);
            AssertDamageEffect(rifleDamage, expectedDamage: 7);
            AssertDamageEffect(flamethrowerDamage, expectedDamage: 2);
            AssertDamageEffect(shotgunDamage, expectedDamage: 6);
            AssertDamageEffect(grenadeLauncherDamage, expectedDamage: 5);
            AssertBurnEffect(flamethrowerBurn);

            Assert.That(pistol.Effects[0], Is.SameAs(pistolDamage));
            Assert.That(rifle.Effects[0], Is.SameAs(rifleDamage));
            Assert.That(flamethrower.Effects[0], Is.SameAs(flamethrowerDamage),
                "Flamethrower must resolve immediate damage first.");
            Assert.That(flamethrower.Effects[1], Is.SameAs(flamethrowerBurn),
                "Flamethrower must apply burn after immediate damage.");
            Assert.That(shotgun.Effects[0], Is.SameAs(shotgunDamage));
            Assert.That(grenadeLauncher.Effects[0], Is.SameAs(grenadeLauncherDamage));

            var distinctAssets = new HashSet<Object>
            {
                pistol,
                rifle,
                flamethrower,
                shotgun,
                grenadeLauncher,
                pistolDamage,
                rifleDamage,
                flamethrowerDamage,
                flamethrowerBurn,
                shotgunDamage,
                grenadeLauncherDamage
            };
            Assert.That(distinctAssets, Has.Count.EqualTo(11),
                "Each card and effect must be a distinct persistent asset.");
        }

        private static void AssertBaseCard(
            CardData card,
            string expectedId,
            string expectedDisplayName,
            int expectedEffectCount)
        {
            Assert.That(card.TryValidate(out string error), Is.True, error);
            Assert.That(card.Id, Is.EqualTo(expectedId));
            Assert.That(card.DisplayName, Is.EqualTo(expectedDisplayName));
            Assert.That(card.Cost, Is.EqualTo(1));
            Assert.That(card.CardType, Is.EqualTo(CardType.Attack));
            Assert.That(card.TargetType, Is.EqualTo(CardTargetType.SingleEnemy));
            Assert.That(card.Effects, Has.Length.EqualTo(expectedEffectCount));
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
