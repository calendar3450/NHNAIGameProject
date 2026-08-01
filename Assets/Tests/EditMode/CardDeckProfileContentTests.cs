#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using Game.Cards;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class CardDeckProfileContentTests
    {
        private const string Folder =
            "Assets/ScriptableObjects/CardDeckProfiles/";

        [TestCase(
            "deck.starter.block",
            "card.shield_bash",
            "card.shield_throw",
            "card.titanium_shield",
            "card.ballistic_plate_upgrade")]
        [TestCase(
            "deck.starter.burn",
            "card.incendiary_round",
            "card.fuel_injection",
            "card.ignite",
            "card.incinerate")]
        public void ArchetypeProfile_FlattensApprovedFourteenCards(
            string profileId,
            string firstArchetypeCard,
            string secondArchetypeCard,
            string thirdArchetypeCard,
            string fourthArchetypeCard)
        {
            CardDeckProfileData profile = Load(profileId);

            Assert.That(
                CardDeckProfileSnapshotFactory.TryCreate(
                    profile,
                    out CardDeckProfileSnapshot snapshot,
                    out string error),
                Is.True,
                error);
            Assert.That(snapshot.ProfileId, Is.EqualTo(profileId));
            Assert.That(snapshot.RequiredBasicAttackSlotCount, Is.EqualTo(4));
            Assert.That(snapshot.Cards, Has.Count.EqualTo(14));
            AssertCount(snapshot.Cards, BasicAttackCardCatalog.SlotCardId, 4);
            AssertCount(snapshot.Cards, "card.basic_defense", 4);
            AssertCount(snapshot.Cards, "card.extra_draw", 1);
            AssertCount(snapshot.Cards, "card.slow", 1);
            AssertCount(snapshot.Cards, firstArchetypeCard, 1);
            AssertCount(snapshot.Cards, secondArchetypeCard, 1);
            AssertCount(snapshot.Cards, thirdArchetypeCard, 1);
            AssertCount(snapshot.Cards, fourthArchetypeCard, 1);
        }

        [Test]
        public void CommonProfile_ContainsApprovedTenCards()
        {
            CardDeckProfileData profile = Load("deck.starter.common");

            Assert.That(
                CardDeckProfileSnapshotFactory.TryCreate(
                    profile,
                    out CardDeckProfileSnapshot snapshot,
                    out string error),
                Is.True,
                error);
            Assert.That(snapshot.Cards, Has.Count.EqualTo(10));
            AssertCount(snapshot.Cards, BasicAttackCardCatalog.SlotCardId, 4);
            AssertCount(snapshot.Cards, "card.basic_defense", 4);
            AssertCount(snapshot.Cards, "card.extra_draw", 1);
            AssertCount(snapshot.Cards, "card.slow", 1);
        }

        [Test]
        public void Builder_PreservesExistingProfileAsAuthoritativeData()
        {
            CardDeckProfileData profile =
                ScriptableObject.CreateInstance<CardDeckProfileData>();
            try
            {
                profile.Id = "deck.adjusted";
                profile.DisplayName = "조정된 덱";
                profile.RequiredBasicAttackSlotCount = 5;
                profile.AdditionalEntries = Array.Empty<CardDeckEntry>();

                Type builder = Type.GetType(
                    "Game.EditorTools.MvpDeckProfileContentBuilder, Assembly-CSharp-Editor",
                    throwOnError: true);
                MethodInfo configure = builder.GetMethod(
                    "Configure",
                    BindingFlags.Static | BindingFlags.NonPublic);
                Assert.That(configure, Is.Not.Null);
                configure.Invoke(
                    null,
                    new object[]
                    {
                        profile,
                        false,
                        "deck.default",
                        "기본 덱",
                        null,
                        Array.Empty<CardDeckEntry>()
                    });

                Assert.That(profile.Id, Is.EqualTo("deck.adjusted"));
                Assert.That(profile.DisplayName, Is.EqualTo("조정된 덱"));
                Assert.That(profile.RequiredBasicAttackSlotCount, Is.EqualTo(5));
                Assert.That(profile.AdditionalEntries, Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(profile);
            }
        }

        private static CardDeckProfileData Load(string id)
        {
            CardDeckProfileData profile =
                AssetDatabase.LoadAssetAtPath<CardDeckProfileData>(
                    Folder + id + ".asset");
            Assert.That(profile, Is.Not.Null, "Missing profile asset: " + id);
            return profile;
        }

        private static void AssertCount(
            IReadOnlyList<CardData> cards,
            string id,
            int expected)
        {
            int actual = 0;
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i] != null && cards[i].Id == id)
                {
                    actual++;
                }
            }

            Assert.That(actual, Is.EqualTo(expected), id);
        }
    }
}
#endif
