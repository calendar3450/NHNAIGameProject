#if UNITY_EDITOR
using Game.Cards;
using Game.Cards.Presentation;
using Game.Core.Runtime;
using Game.Rewards;
using Game.UI.Cards.Demo;
using NUnit.Framework;
using UnityEditor;

namespace Game.Tests.EditMode
{
    public sealed class MvpCardContentTests
    {
        private const string Cards = "Assets/ScriptableObjects/Cards/";

        [Test]
        public void PersistentMvpCards_MatchApprovedMetadataAndEffectOrder()
        {
            AssertCard("card.snipe", 2, CardType.Attack, CardTargetType.SingleEnemy,
                CardEffectType.Damage);
            AssertCard("card.flame_shield", 1, CardType.Defense, CardTargetType.Self,
                CardEffectType.GainBlock, CardEffectType.ArmAttackReaction);
            AssertCard("card.shield_bash", 1, CardType.Attack, CardTargetType.SingleEnemy,
                CardEffectType.DamageFromBlock);
            AssertCard("card.shield_throw", 2, CardType.Attack, CardTargetType.SingleEnemy,
                CardEffectType.DamageFromBlock, CardEffectType.ConsumeBlock);
            AssertCard("card.titanium_shield", 2, CardType.Defense, CardTargetType.Self,
                CardEffectType.GainBlock);
            AssertCard("card.ballistic_plate_upgrade", 1, CardType.Defense, CardTargetType.Self,
                CardEffectType.GainBlock);
            AssertCard("card.incendiary_round", 2, CardType.Attack, CardTargetType.SingleEnemy,
                CardEffectType.Damage, CardEffectType.ApplyStatus);
            AssertCard("card.fuel_injection", 1, CardType.Debuff, CardTargetType.SingleEnemy,
                CardEffectType.ApplyStatus, CardEffectType.DrawIfStatusPresentAtStart);
            AssertCard("card.ignite", 1, CardType.Attack, CardTargetType.SingleEnemy,
                CardEffectType.Damage, CardEffectType.TriggerStatus);
            AssertCard("card.incinerate", 2, CardType.Attack, CardTargetType.SingleEnemy,
                CardEffectType.ConsumeStatusForDamage);

            CardData shieldBash = Load("card.shield_bash");
            Assert.That(shieldBash.Effects[0].BaseValue, Is.EqualTo(3));
            Assert.That(shieldBash.Effects[0].Multiplier, Is.EqualTo(1f));
            Assert.That(shieldBash.Effects[0].FinalDamageMultiplier, Is.EqualTo(1f));
            Assert.That(
                shieldBash.Description,
                Is.EqualTo("적에게 3 + 현재 방어도만큼 피해를 줍니다."));

            CardData shieldThrow = Load("card.shield_throw");
            Assert.That(shieldThrow.Effects[0].BaseValue, Is.Zero);
            Assert.That(shieldThrow.Effects[0].Multiplier, Is.EqualTo(2f));
            Assert.That(shieldThrow.Effects[0].FinalDamageMultiplier, Is.EqualTo(1f));
            Assert.That(
                shieldThrow.Description,
                Is.EqualTo(
                    "방어도를 모두 소모하여, 적에게 현재 방어도 x2 만큼의 피해를 줍니다."));

            CardData flameShield = Load("card.flame_shield");
            Assert.That(flameShield.Effects[0].BaseValue, Is.EqualTo(4));
            Assert.That(flameShield.Effects[1].StackCount, Is.EqualTo(2));
            Assert.That(
                flameShield.Effects[1].StatusEffectId,
                Is.EqualTo(StatusEffects.BurnId));
            Assert.That(
                flameShield.Description,
                Is.EqualTo("방어도를 4 얻고, 적이 공격 시 화상 2를 부여합니다."));

            CardData plate = Load("card.ballistic_plate_upgrade");
            Assert.That(plate.Effects[0].BaseValue, Is.EqualTo(5));
            Assert.That(plate.Effects[0].BlockLifetimeUnits, Is.EqualTo(2));
            Assert.That(plate.Effects[0].BlockCap, Is.Zero);
            Assert.That(
                plate.Description,
                Is.EqualTo("방어도를 5 얻고 다음 턴에도 방어도를 유지합니다."));

            CardData fuel = Load("card.fuel_injection");
            Assert.That(fuel.Effects[0].StackCount, Is.EqualTo(1));
            Assert.That(fuel.Effects[1].BaseValue, Is.EqualTo(1));
            Assert.That(
                fuel.Description,
                Is.EqualTo(
                    "적에게 화상<sprite name=\"status_burn\">을 1 부여합니다.\n"
                    + "적이 화상 상태였다면 카드를 1장 뽑습니다."));

            CardData incinerate = Load("card.incinerate");
            Assert.That(incinerate.Effects[0].Multiplier, Is.EqualTo(7f));
            Assert.That(incinerate.Effects[0].FinalDamageMultiplier, Is.EqualTo(1f));
            Assert.That(
                incinerate.Description,
                Is.EqualTo(
                    "대상의 화상을 모두 소모하고, 소모한 수치의 7배만큼 피해를 줍니다."));

            Assert.That(
                Load("card.slow").Description,
                Is.EqualTo(
                    "적에게 4 피해를 주고 둔화<sprite name=\"status_slow\">를 1턴 동안 적용합니다."));
            Assert.That(
                Load("card.incendiary_round").Description,
                Is.EqualTo(
                    "적에게 7 피해를 주고 화상<sprite name=\"status_burn\">을 2 부여합니다."));
            Assert.That(
                Load("card.ignite").Description,
                Is.EqualTo("적에게 3 피해를 주고 화상을 즉시 한 번 발동합니다."));
            Assert.That(
                Load("card.basic_attack.flamethrower").Description,
                Is.EqualTo(
                    "적에게 3 피해를 주고 화상<sprite name=\"status_burn\">을 1 부여합니다."));

            CardData snipe = Load("card.snipe");
            Assert.That(snipe.DisplayName, Is.EqualTo("결정적 한 발"));
            Assert.That(snipe.Description,
                Is.EqualTo("신중하게 노린 한 발로 피해를 20 줍니다."));
            Assert.That(snipe.Effects[0].BaseValue, Is.EqualTo(20));
            Assert.That(snipe.Effects[0].FinalDamageMultiplier, Is.EqualTo(1f));

            AssertFinalDamageContract("card.incendiary_round", 5, 7);
            AssertFinalDamageContract("card.ignite", 2, 3);
        }

        [Test]
        public void SharedStarterCards_MatchApprovedTenCardContracts()
        {
            AssertCard("card.basic_defense", 1, CardType.Defense, CardTargetType.Self,
                CardEffectType.GainBlock);
            Assert.That(Load("card.basic_defense").Effects[0].BaseValue, Is.EqualTo(5));

            AssertCard("card.extra_draw", 0, CardType.Utility, CardTargetType.Self,
                CardEffectType.Draw);
            Assert.That(Load("card.extra_draw").Effects[0].BaseValue, Is.EqualTo(2));

            AssertCard("card.slow", 1, CardType.Attack, CardTargetType.SingleEnemy,
                CardEffectType.Damage, CardEffectType.ApplyStatus);
            CardData hollowPoint = Load("card.slow");
            Assert.That(hollowPoint.DisplayName, Is.EqualTo("할로포인트 탄"));
            Assert.That(hollowPoint.Effects[0].BaseValue, Is.EqualTo(3));
            Assert.That(hollowPoint.Effects[0].FinalDamageMultiplier, Is.EqualTo(1.5f));
            Assert.That(
                CardEffectResolver.TryCalculateFinalDirectDamage(
                    hollowPoint.Effects[0].BaseValue,
                    hollowPoint.Effects[0].FinalDamageMultiplier,
                    out int hollowPointDamage),
                Is.True);
            Assert.That(hollowPointDamage, Is.EqualTo(4));
            Assert.That(
                hollowPoint.Effects[1].StatusEffectId,
                Is.EqualTo(StatusEffects.SlowId));
            Assert.That(hollowPoint.Effects[1].Duration, Is.EqualTo(1f));
        }

        [Test]
        public void ApprovedCards_AreExactlyTheNormalAndBossRewardPools()
        {
            string[] expectedCardIds =
            {
                "card.extra_draw",
                "card.slow",
                "card.snipe",
                "card.flame_shield",
                "card.shield_bash",
                "card.shield_throw",
                "card.titanium_shield",
                "card.ballistic_plate_upgrade",
                "card.incendiary_round",
                "card.fuel_injection",
                "card.ignite",
                "card.incinerate"
            };
            string[] rewardTablePaths =
            {
                "Assets/ScriptableObjects/Rewards/RewardTable_Normal.asset",
                "Assets/ScriptableObjects/Rewards/RewardTable_Boss.asset"
            };

            foreach (string rewardTablePath in rewardTablePaths)
            {
                RewardTableData rewardTable =
                    AssetDatabase.LoadAssetAtPath<RewardTableData>(rewardTablePath);
                Assert.That(rewardTable, Is.Not.Null, rewardTablePath + " is missing.");
                Assert.That(
                    rewardTable.CardPool,
                    Is.Not.Null,
                    rewardTablePath + " has no CardPool.");

                Assert.That(
                    rewardTable.CardPool,
                    Has.Length.EqualTo(expectedCardIds.Length));
                for (int index = 0; index < expectedCardIds.Length; index++)
                {
                    CardData rewardCard = rewardTable.CardPool[index];
                    Assert.That(
                        rewardCard,
                        Is.Not.Null,
                        rewardTablePath + " contains a null card.");
                    Assert.That(
                        rewardCard.Id,
                        Is.EqualTo(expectedCardIds[index]),
                        rewardTablePath + " has an unexpected CardPool order.");
                }
            }
        }

        [Test]
        public void RewardPoolBuilder_ProducesExactTwelveCardsIdempotently()
        {
            var allCards = new CardData[13];
            string[] ids =
            {
                "card.basic_defense",
                "card.extra_draw",
                "card.slow",
                "card.snipe",
                "card.flame_shield",
                "card.shield_bash",
                "card.shield_throw",
                "card.titanium_shield",
                "card.ballistic_plate_upgrade",
                "card.incendiary_round",
                "card.fuel_injection",
                "card.ignite",
                "card.incinerate"
            };
            for (int index = 0; index < ids.Length; index++)
            {
                allCards[index] = AssetDatabase.LoadAssetAtPath<CardData>(
                    Cards + ids[index] + ".asset");
                Assert.That(allCards[index], Is.Not.Null, ids[index]);
            }

            System.Type builder = System.Type.GetType(
                "Game.EditorTools.MvpCardContentBuilder, Assembly-CSharp-Editor");
            Assert.That(builder, Is.Not.Null);
            System.Reflection.MethodInfo method = builder.GetMethod(
                "BuildApprovedRewardPool",
                System.Reflection.BindingFlags.Static
                | System.Reflection.BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            CardData[] first = (CardData[])method.Invoke(null, new object[] { allCards });
            CardData[] second = (CardData[])method.Invoke(null, new object[] { allCards });

            Assert.That(first, Has.Length.EqualTo(12));
            Assert.That(second, Has.Length.EqualTo(12));
            for (int index = 0; index < first.Length; index++)
            {
                Assert.That(second[index], Is.SameAs(first[index]));
                Assert.That(first[index].Id, Is.EqualTo(ids[index + 1]));
                Assert.That(
                    BasicAttackCardCatalog.IsConcreteOrLegacyBasicAttackCardId(
                        first[index].Id),
                    Is.False);
            }
        }

        private static void AssertCard(
            string id,
            int cost,
            CardType cardType,
            CardTargetType targetType,
            params CardEffectType[] effectTypes)
        {
            CardData card = Load(id);
            Assert.That(card.TryValidate(out string error), Is.True, error);
            Assert.That(card.Id, Is.EqualTo(id));
            Assert.That(card.DisplayName, Is.Not.Empty);
            Assert.That(card.Description, Is.Not.Empty);
            Assert.That(card.Artwork, Is.Not.Null);
            Assert.That(card.Cost, Is.EqualTo(cost));
            Assert.That(card.CardType, Is.EqualTo(cardType));
            Assert.That(card.TargetType, Is.EqualTo(targetType));
            Assert.That(card.Effects, Has.Length.EqualTo(effectTypes.Length));
            for (int index = 0; index < effectTypes.Length; index++)
            {
                Assert.That(
                    card.Effects[index].EffectType,
                    Is.EqualTo(effectTypes[index]),
                    id + " effect order");
            }
        }

        private static CardData Load(string id)
        {
            CardData card = AssetDatabase.LoadAssetAtPath<CardData>(
                Cards + id + ".asset");
            Assert.That(card, Is.Not.Null, id + " asset is missing.");
            return card;
        }

        [Test]
        public void PlayableCards_HaveNineteenEffectGeneratedDescriptions()
        {
            string[] persistentIds =
            {
                "card.basic_defense",
                "card.extra_draw",
                "card.slow",
                "card.snipe",
                "card.flame_shield",
                "card.shield_bash",
                "card.shield_throw",
                "card.titanium_shield",
                "card.ballistic_plate_upgrade",
                "card.incendiary_round",
                "card.fuel_injection",
                "card.ignite",
                "card.incinerate"
            };
            BasicAttackCardCatalog weaponCatalog =
                AssetDatabase.LoadAssetAtPath<BasicAttackCardCatalog>(
                    Cards + "BasicAttackCardCatalog.asset");
            StatusEffectPresentationCatalog statusCatalog =
                AssetDatabase.LoadAssetAtPath<StatusEffectPresentationCatalog>(
                    "Assets/ScriptableObjects/UI/CardMode/StatusEffectPresentationCatalog.asset");
            Assert.That(weaponCatalog, Is.Not.Null);
            Assert.That(statusCatalog, Is.Not.Null);
            Assert.That(weaponCatalog.WeaponMappings, Has.Length.EqualTo(6));

            var cards = new System.Collections.Generic.List<CardData>();
            foreach (string id in persistentIds)
            {
                cards.Add(Load(id));
            }
            foreach (BasicAttackCardCatalog.WeaponCardMapping mapping
                     in weaponCatalog.WeaponMappings)
            {
                cards.Add(mapping.AttackCard);
            }

            Assert.That(cards, Has.Count.EqualTo(19));
            Assert.That(
                new System.Collections.Generic.HashSet<CardData>(cards),
                Has.Count.EqualTo(19));
            var generator = new CardEffectDescriptionGenerator(statusCatalog);
            foreach (CardData card in cards)
            {
                Assert.That(
                    generator.TryGenerate(
                        card,
                        out string generated,
                        out string error),
                    Is.True,
                    card.Id + ": " + error);
                Assert.That(card.Description, Is.EqualTo(generated), card.Id);
            }

            Assert.That(
                Load("card.ballistic_plate_upgrade").Description,
                Is.EqualTo("방어도를 5 얻고 다음 턴에도 방어도를 유지합니다."));

            Assert.That(
                statusCatalog.TryGetPresentation(
                    StatusEffects.BurnId,
                    out StatusEffectPresentationData burn),
                Is.True);
            Assert.That(burn.Description, Does.Contain("액션 모드에서는 주기적으로"));
            Assert.That(
                burn.Description,
                Does.Contain($"중첩 수치의 {StatusEffects.BurnDamagePerStack}배"));
        }

        private static void AssertFinalDamageContract(
            string id,
            int expectedBaseDamage,
            int expectedFinalDamage)
        {
            CardEffectData effect = Load(id).Effects[0];
            Assert.That(effect.BaseValue, Is.EqualTo(expectedBaseDamage));
            Assert.That(effect.FinalDamageMultiplier, Is.EqualTo(1.5f));
            Assert.That(
                CardEffectResolver.TryCalculateFinalDirectDamage(
                    effect.BaseValue,
                    effect.FinalDamageMultiplier,
                    out int finalDamage),
                Is.True);
            Assert.That(finalDamage, Is.EqualTo(expectedFinalDamage));
        }
    }
}
#endif
