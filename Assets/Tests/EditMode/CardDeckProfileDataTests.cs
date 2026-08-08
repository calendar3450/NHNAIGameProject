using System.Collections.Generic;
using Game.Cards;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class CardDeckProfileDataTests
    {
        private readonly List<ScriptableObject> created = new List<ScriptableObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (ScriptableObject item in created)
            {
                if (item != null)
                {
                    Object.DestroyImmediate(item);
                }
            }

            created.Clear();
        }

        [Test]
        public void CreateSnapshot_FlattensOneBaseLevelAndPreservesCounts()
        {
            CardData slot = CreateCard(BasicAttackCardCatalog.SlotCardId, CardType.Slot);
            CardData defense = CreateCard("card.basic_defense", CardType.Defense);
            CardData draw = CreateCard("card.extra_draw", CardType.Utility);
            CardData slow = CreateCard("card.slow", CardType.Attack);
            CardData bash = CreateCard("card.shield_bash", CardType.Attack);
            CardDeckProfileData common = CreateProfile(
                "deck.starter.common",
                4,
                null,
                Entry(slot, 4),
                Entry(defense, 4),
                Entry(draw, 1),
                Entry(slow, 1));
            CardDeckProfileData block = CreateProfile(
                "deck.starter.block",
                4,
                common,
                Entry(bash, 4));

            Assert.That(
                CardDeckProfileSnapshotFactory.TryCreate(
                    block,
                    out CardDeckProfileSnapshot snapshot,
                    out string error),
                Is.True,
                error);
            Assert.That(snapshot.ProfileId, Is.EqualTo("deck.starter.block"));
            Assert.That(snapshot.RequiredBasicAttackSlotCount, Is.EqualTo(4));
            Assert.That(snapshot.Cards, Has.Count.EqualTo(14));
            Assert.That(Count(snapshot.Cards, BasicAttackCardCatalog.SlotCardId), Is.EqualTo(4));
            Assert.That(Count(snapshot.Cards, "card.shield_bash"), Is.EqualTo(4));
        }

        [TestCase(3)]
        [TestCase(5)]
        public void CreateSnapshot_RejectsDeclaredSlotMismatch(int declaredSlots)
        {
            CardData slot = CreateCard(BasicAttackCardCatalog.SlotCardId, CardType.Slot);
            CardDeckProfileData profile = CreateProfile(
                "deck.test",
                declaredSlots,
                null,
                Entry(slot, 4));

            Assert.That(
                CardDeckProfileSnapshotFactory.TryCreate(
                    profile,
                    out _,
                    out string error),
                Is.False);
            Assert.That(error, Does.Contain("slots").IgnoreCase);
        }

        [Test]
        public void CreateSnapshot_StartingProfileWithThreeSlots_IsRejected()
        {
            CardData slot = CreateCard(
                BasicAttackCardCatalog.SlotCardId,
                CardType.Slot);
            CardDeckProfileData profile = CreateProfile(
                "deck.three",
                3,
                null,
                Entry(slot, 3));

            Assert.That(
                CardDeckProfileSnapshotFactory.TryCreate(
                    profile,
                    out _,
                    out string error),
                Is.False);
            Assert.That(error, Does.Contain("at least four").IgnoreCase);
        }

        [TestCase(4)]
        [TestCase(5)]
        public void CreateSnapshot_StartingProfileWithAtLeastFourSlots_IsAccepted(
            int slotCount)
        {
            CardData slot = CreateCard(
                BasicAttackCardCatalog.SlotCardId,
                CardType.Slot);
            CardDeckProfileData profile = CreateProfile(
                "deck.valid." + slotCount,
                slotCount,
                null,
                Entry(slot, slotCount));

            Assert.That(
                CardDeckProfileSnapshotFactory.TryCreate(
                    profile,
                    out CardDeckProfileSnapshot snapshot,
                    out string error),
                Is.True,
                error);
            Assert.That(snapshot.Cards, Has.Count.EqualTo(slotCount));
            Assert.That(snapshot.RequiredBasicAttackSlotCount, Is.EqualTo(slotCount));
        }

        [Test]
        public void CreateSnapshot_RejectsNestedBaseAndConcreteBasicAttack()
        {
            CardDeckProfileData root = CreateProfile("deck.root", 4, null,
                Entry(CreateCard(BasicAttackCardCatalog.SlotCardId, CardType.Slot), 4));
            CardDeckProfileData middle = CreateProfile("deck.middle", 4, root);
            CardDeckProfileData leaf = CreateProfile("deck.leaf", 4, middle);
            Assert.That(
                CardDeckProfileSnapshotFactory.TryCreate(
                    leaf,
                    out _,
                    out string depthError),
                Is.False);
            Assert.That(depthError, Does.Contain("base").IgnoreCase);

            CardDeckProfileData concrete = CreateProfile("deck.concrete", 4, null,
                Entry(CreateCard(BasicAttackCardCatalog.SniperCardId, CardType.Attack), 1));
            Assert.That(
                CardDeckProfileSnapshotFactory.TryCreate(
                    concrete,
                    out _,
                    out string concreteError),
                Is.False);
            Assert.That(concreteError, Does.Contain("basic attack").IgnoreCase);
        }

        [Test]
        public void CreateSnapshot_RejectsMissingIdentityAndSelfBase()
        {
            CardDeckProfileData profile = CreateProfile(
                "deck.test",
                4,
                null,
                Entry(
                    CreateCard(BasicAttackCardCatalog.SlotCardId, CardType.Slot),
                    4));
            profile.DisplayName = string.Empty;
            Assert.That(
                CardDeckProfileSnapshotFactory.TryCreate(
                    profile,
                    out _,
                    out string displayError),
                Is.False);
            Assert.That(displayError, Does.Contain("DisplayName"));

            profile.DisplayName = "Test";
            profile.BaseProfile = profile;
            Assert.That(
                CardDeckProfileSnapshotFactory.TryCreate(
                    profile,
                    out _,
                    out string baseError),
                Is.False);
            Assert.That(baseError, Does.Contain("itself"));
        }

        [Test]
        public void CreateSnapshot_RejectsNullEntriesAndNonPositiveCount()
        {
            CardDeckProfileData profile = CreateProfile("deck.test", 4, null);
            profile.AdditionalEntries = null;
            Assert.That(
                CardDeckProfileSnapshotFactory.TryCreate(
                    profile,
                    out _,
                    out string nullError),
                Is.False);
            Assert.That(nullError, Does.Contain("entries").IgnoreCase);

            profile.AdditionalEntries = new[]
            {
                Entry(
                    CreateCard(BasicAttackCardCatalog.SlotCardId, CardType.Slot),
                    0)
            };
            Assert.That(
                CardDeckProfileSnapshotFactory.TryCreate(
                    profile,
                    out _,
                    out string countError),
                Is.False);
            Assert.That(countError, Does.Contain("at least one"));
        }

        [Test]
        public void CreateSnapshot_RejectsUnsupportedAndMistypedSlots()
        {
            CardDeckProfileData unsupported = CreateProfile(
                "deck.unsupported",
                4,
                null,
                Entry(CreateCard("card.slot.other", CardType.Slot), 5));
            Assert.That(
                CardDeckProfileSnapshotFactory.TryCreate(
                    unsupported,
                    out _,
                    out string unsupportedError),
                Is.False);
            Assert.That(unsupportedError, Does.Contain("unsupported Slot"));

            CardDeckProfileData mistyped = CreateProfile(
                "deck.mistyped",
                4,
                null,
                Entry(
                    CreateCard(
                        BasicAttackCardCatalog.SlotCardId,
                        CardType.Attack),
                    5));
            Assert.That(
                CardDeckProfileSnapshotFactory.TryCreate(
                    mistyped,
                    out _,
                    out string mistypedError),
                Is.False);
            Assert.That(mistypedError, Does.Contain("valid basic attack slot"));
        }

        [Test]
        public void CreateSnapshot_IsolatedFromLaterEntryArrayMutation()
        {
            CardData slot = CreateCard(
                BasicAttackCardCatalog.SlotCardId,
                CardType.Slot);
            CardData defense = CreateCard(
                "card.basic_defense",
                CardType.Defense);
            CardDeckProfileData profile = CreateProfile(
                "deck.test",
                4,
                null,
                Entry(slot, 4),
                Entry(defense, 1));

            Assert.That(
                CardDeckProfileSnapshotFactory.TryCreate(
                    profile,
                    out CardDeckProfileSnapshot snapshot,
                    out string error),
                Is.True,
                error);
            profile.AdditionalEntries[0] = Entry(defense, 10);

            Assert.That(snapshot.Cards, Has.Count.EqualTo(5));
            Assert.That(snapshot.Cards[0], Is.SameAs(slot));
        }

        private CardDeckProfileData CreateProfile(
            string id,
            int slots,
            CardDeckProfileData baseProfile,
            params CardDeckEntry[] entries)
        {
            CardDeckProfileData profile = ScriptableObject.CreateInstance<CardDeckProfileData>();
            profile.Id = id;
            profile.DisplayName = id;
            profile.RequiredBasicAttackSlotCount = slots;
            profile.BaseProfile = baseProfile;
            profile.AdditionalEntries = entries;
            created.Add(profile);
            return profile;
        }

        private CardData CreateCard(string id, CardType type)
        {
            CardData card = ScriptableObject.CreateInstance<CardData>();
            card.Id = id;
            card.DisplayName = id;
            card.CardType = type;
            card.Cost = type == CardType.Slot ? 0 : 1;
            card.TargetType = type == CardType.Defense || type == CardType.Utility
                ? CardTargetType.Self
                : CardTargetType.SingleEnemy;
            card.Effects = type == CardType.Slot
                ? System.Array.Empty<CardEffectData>()
                : new[] { CreateEffect() };
            card.Tags = System.Array.Empty<string>();
            created.Add(card);
            return card;
        }

        private CardEffectData CreateEffect()
        {
            CardEffectData effect = ScriptableObject.CreateInstance<CardEffectData>();
            effect.EffectType = CardEffectType.Damage;
            effect.TargetRule = CardTargetRule.SelectedTarget;
            effect.BaseValue = 1;
            created.Add(effect);
            return effect;
        }

        private static CardDeckEntry Entry(CardData card, int count) =>
            new CardDeckEntry { Card = card, Count = count };

        private static int Count(IReadOnlyList<CardData> cards, string id)
        {
            int count = 0;
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i].Id == id)
                {
                    count++;
                }
            }

            return count;
        }
    }
}
