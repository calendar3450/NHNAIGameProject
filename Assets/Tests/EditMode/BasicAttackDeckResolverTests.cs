using System;
using System.Collections.Generic;
using Game.Cards;
using Game.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class BasicAttackDeckResolverTests
    {
        private readonly List<ScriptableObject> _createdObjects =
            new List<ScriptableObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (ScriptableObject createdObject in _createdObjects)
            {
                if (createdObject != null)
                {
                    UnityEngine.Object.DestroyImmediate(createdObject);
                }
            }

            _createdObjects.Clear();
        }

        [Test]
        public void CardType_PreservesSerializedValuesAndAppendsSlot()
        {
            Assert.That((int)CardType.Attack, Is.EqualTo(0));
            Assert.That((int)CardType.Defense, Is.EqualTo(1));
            Assert.That((int)CardType.Utility, Is.EqualTo(2));
            Assert.That((int)CardType.Debuff, Is.EqualTo(3));
            Assert.That((int)CardType.Slot, Is.EqualTo(4));
        }

        [Test]
        public void SlotCard_ValidatesButCannotCreateRuntimeCard()
        {
            CardData slot = CreateSlotCard();

            Assert.That(slot.TryValidate(out string error), Is.True, error);
            Assert.That(slot.IsPlayable, Is.False);
            Assert.That(
                () => new CardRuntime(slot),
                Throws.TypeOf<ArgumentException>().With.Message.Contains("resolved"));
        }

        [TestCase(1, false)]
        [TestCase(0, true)]
        public void SlotCard_RequiresZeroCost(int cost, bool expected)
        {
            CardData slot = CreateSlotCard();
            slot.Cost = cost;

            Assert.That(slot.TryValidate(out _), Is.EqualTo(expected));
        }

        [Test]
        public void SlotCard_RequiresNonNullEmptyEffects()
        {
            CardData slot = CreateSlotCard();
            slot.Effects = null;
            Assert.That(slot.TryValidate(out string nullError), Is.False);
            Assert.That(nullError, Does.Contain("Effects"));

            slot.Effects = new[] { CreateDamageEffect(1) };
            Assert.That(slot.TryValidate(out string populatedError), Is.False);
            Assert.That(populatedError, Does.Contain("effects").IgnoreCase);
        }

        [TestCase(StandardWeaponIds.Sniper, BasicAttackCardCatalog.SniperCardId)]
        [TestCase(StandardWeaponIds.Rifle, BasicAttackCardCatalog.RifleCardId)]
        [TestCase(
            StandardWeaponIds.Flamethrower,
            BasicAttackCardCatalog.FlamethrowerCardId)]
        [TestCase(StandardWeaponIds.Shotgun, BasicAttackCardCatalog.ShotgunCardId)]
        [TestCase(
            StandardWeaponIds.GrenadeLauncher,
            BasicAttackCardCatalog.GrenadeLauncherCardId)]
        [TestCase(StandardWeaponIds.Handgun, BasicAttackCardCatalog.HandgunCardId)]
        public void Resolve_InferredThreeSlots_ReplacesInPlaceWithMappedReference(
            string weaponId,
            string expectedCardId)
        {
            BasicAttackCardCatalog catalog = CreateValidCatalog();
            CardData first = CreateAttackCard("card.other.first");
            CardData last = CreateAttackCard("card.other.last");
            var permanentDeck = new List<CardData>
            {
                first,
                catalog.BasicAttackSlotCard,
                catalog.BasicAttackSlotCard,
                CreateAttackCard("card.other.middle"),
                catalog.BasicAttackSlotCard,
                last
            };
            CardData[] originalReferences = permanentDeck.ToArray();
            var resolver = new BasicAttackDeckResolver();

            bool succeeded = resolver.TryResolve(
                permanentDeck,
                CreateStandardInventorySnapshot(weaponId),
                catalog,
                out BasicAttackDeckResolution resolution,
                out string error);

            Assert.That(succeeded, Is.True, error);
            Assert.That(resolution.EffectiveWeaponId, Is.EqualTo(weaponId));
            Assert.That(resolution.RequiresSniperRecovery, Is.False);
            Assert.That(resolution.Cards, Has.Count.EqualTo(permanentDeck.Count));
            Assert.That(resolution.Cards[0], Is.SameAs(first));
            Assert.That(resolution.Cards[3], Is.SameAs(permanentDeck[3]));
            Assert.That(resolution.Cards[5], Is.SameAs(last));

            Assert.That(catalog.TryGetAttackCard(weaponId, out CardData expected), Is.True);
            Assert.That(expected.Id, Is.EqualTo(expectedCardId));
            Assert.That(resolution.Cards[1], Is.SameAs(expected));
            Assert.That(resolution.Cards[2], Is.SameAs(expected));
            Assert.That(resolution.Cards[4], Is.SameAs(expected));
            Assert.That(permanentDeck, Is.EqualTo(originalReferences));
        }

        [TestCase(0)]
        [TestCase(2)]
        [TestCase(5)]
        public void Resolve_WrongSlotCount_FailsWithoutOutput(int slotCount)
        {
            BasicAttackCardCatalog catalog = CreateValidCatalog();
            var permanentDeck = new List<CardData> { CreateAttackCard("card.other") };
            for (int index = 0; index < slotCount; index++)
            {
                permanentDeck.Add(catalog.BasicAttackSlotCard);
            }

            var resolver = new BasicAttackDeckResolver();
            bool succeeded = resolver.TryResolve(
                permanentDeck,
                4,
                CreateStandardInventorySnapshot(StandardWeaponIds.Sniper),
                catalog,
                out BasicAttackDeckResolution resolution,
                out string error);

            Assert.That(succeeded, Is.False);
            Assert.That(resolution, Is.Null);
            Assert.That(error, Does.Contain("exactly 4"));
        }

        [Test]
        public void Resolve_LegacyFourSlotDevelopmentDeck_RemainsCompatible()
        {
            BasicAttackCardCatalog catalog = CreateValidCatalog();
            List<CardData> permanentDeck = CreateThreeSlotDeck(catalog);
            permanentDeck.Add(catalog.BasicAttackSlotCard);
            var resolver = new BasicAttackDeckResolver();

            bool succeeded = resolver.TryResolve(
                permanentDeck,
                4,
                CreateStandardInventorySnapshot(StandardWeaponIds.Sniper),
                catalog,
                out BasicAttackDeckResolution resolution,
                out string error);

            Assert.That(succeeded, Is.True, error);
            Assert.That(resolution.Cards, Has.Count.EqualTo(4));
        }

        [TestCase(1)]
        [TestCase(4)]
        [TestCase(5)]
        public void Resolve_ExplicitSupportedSlotCount_Succeeds(int slotCount)
        {
            BasicAttackCardCatalog catalog = CreateValidCatalog();
            var permanentDeck = new List<CardData>();
            for (int index = 0; index < slotCount; index++)
            {
                permanentDeck.Add(catalog.BasicAttackSlotCard);
            }

            var resolver = new BasicAttackDeckResolver();
            bool succeeded = resolver.TryResolve(
                permanentDeck,
                slotCount,
                CreateStandardInventorySnapshot(StandardWeaponIds.Sniper),
                catalog,
                out BasicAttackDeckResolution resolution,
                out string error);

            Assert.That(succeeded, Is.True, error);
            Assert.That(resolution.Cards, Has.Count.EqualTo(slotCount));
            Assert.That(
                resolution.Cards,
                Has.All.Matches<CardData>(card =>
                    card.Id == BasicAttackCardCatalog.SniperCardId));
        }

        [Test]
        public void Resolve_NullCard_FailsAtomically()
        {
            BasicAttackCardCatalog catalog = CreateValidCatalog();
            List<CardData> permanentDeck = CreateThreeSlotDeck(catalog);
            permanentDeck.Insert(2, null);

            AssertResolutionFails(permanentDeck, StandardWeaponIds.Sniper, catalog, "null");
        }

        [TestCase("card.basic_attack")]
        [TestCase("card-basicattack")]
        [TestCase(BasicAttackCardCatalog.SniperCardId)]
        [TestCase(BasicAttackCardCatalog.RifleCardId)]
        [TestCase(BasicAttackCardCatalog.FlamethrowerCardId)]
        public void Resolve_ConcreteOrLegacyBasicAttackInPermanentDeck_FailsAtomically(
            string forbiddenCardId)
        {
            BasicAttackCardCatalog catalog = CreateValidCatalog();
            List<CardData> permanentDeck = CreateThreeSlotDeck(catalog);
            permanentDeck.Add(CreateAttackCard(forbiddenCardId));

            AssertResolutionFails(
                permanentDeck,
                StandardWeaponIds.Sniper,
                catalog,
                "basic attack");
        }

        [Test]
        public void Resolve_DifferentValidSlotObjectWithCanonicalId_Succeeds()
        {
            BasicAttackCardCatalog catalog = CreateValidCatalog();
            List<CardData> permanentDeck = CreateThreeSlotDeck(catalog);
            permanentDeck[1] = CreateSlotCard();
            var resolver = new BasicAttackDeckResolver();

            Assert.That(
                resolver.TryResolve(
                    permanentDeck,
                    CreateStandardInventorySnapshot(StandardWeaponIds.Sniper),
                    catalog,
                    out BasicAttackDeckResolution resolution,
                    out string error),
                Is.True,
                error);
            Assert.That(
                resolution.Cards[1].Id,
                Is.EqualTo(BasicAttackCardCatalog.SniperCardId));
        }

        [Test]
        public void Catalog_DuplicateWeaponMapping_Fails()
        {
            BasicAttackCardCatalog catalog = CreateValidCatalog();
            catalog.WeaponMappings[1].WeaponId = StandardWeaponIds.Sniper;

            Assert.That(catalog.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("duplicate"));
        }

        [Test]
        public void Catalog_MissingMapping_Fails()
        {
            BasicAttackCardCatalog catalog = CreateValidCatalog();
            catalog.WeaponMappings = new[]
            {
                catalog.WeaponMappings[0],
                catalog.WeaponMappings[1]
            };

            Assert.That(catalog.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("missing"));
        }

        [Test]
        public void Catalog_NullMappingOrCard_Fails()
        {
            BasicAttackCardCatalog catalog = CreateValidCatalog();
            catalog.WeaponMappings[1] = null;
            Assert.That(catalog.TryValidate(out string mappingError), Is.False);
            Assert.That(mappingError, Does.Contain("[1]"));

            catalog = CreateValidCatalog();
            catalog.WeaponMappings[2].AttackCard = null;
            Assert.That(catalog.TryValidate(out string cardError), Is.False);
            Assert.That(cardError, Does.Contain("AttackCard"));
        }

        [Test]
        public void Catalog_DuplicateOrWrongCardMapping_Fails()
        {
            BasicAttackCardCatalog catalog = CreateValidCatalog();
            catalog.WeaponMappings[1].AttackCard = catalog.WeaponMappings[0].AttackCard;

            Assert.That(catalog.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain(BasicAttackCardCatalog.RifleCardId));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Resolve_BlankEquipment_ReportsSniperRecoveryWithoutMutation(
            string equippedWeaponId)
        {
            BasicAttackCardCatalog catalog = CreateValidCatalog();
            var resolver = new BasicAttackDeckResolver();
            var inventory = new WeaponInventory();
            Assert.That(inventory.TryRegister(StandardWeaponIds.Sniper), Is.True);
            string inventoryBefore = inventory.EquippedWeaponId;

            bool succeeded = resolver.TryResolve(
                CreateThreeSlotDeck(catalog),
                new WeaponInventorySnapshot(
                    equippedWeaponId,
                    StandardWeaponIdArray()),
                catalog,
                out BasicAttackDeckResolution resolution,
                out string error);

            Assert.That(succeeded, Is.True, error);
            Assert.That(resolution.EffectiveWeaponId, Is.EqualTo(StandardWeaponIds.Sniper));
            Assert.That(resolution.RequiresSniperRecovery, Is.True);
            Assert.That(inventory.EquippedWeaponId, Is.EqualTo(inventoryBefore));
        }

        [Test]
        public void Resolve_BlankEquipmentWithoutRegisteredSniper_Fails()
        {
            BasicAttackCardCatalog catalog = CreateValidCatalog();
            var resolver = new BasicAttackDeckResolver();

            bool succeeded = resolver.TryResolve(
                CreateThreeSlotDeck(catalog),
                new WeaponInventorySnapshot(
                    null,
                    new[]
                    {
                        StandardWeaponIds.Rifle,
                        StandardWeaponIds.Flamethrower
                    }),
                catalog,
                out BasicAttackDeckResolution resolution,
                out string error);

            Assert.That(succeeded, Is.False);
            Assert.That(resolution, Is.Null);
            Assert.That(error, Does.Contain("recovery"));
        }

        [Test]
        public void Resolve_BlankEquipmentWithMissingSniperMapping_Fails()
        {
            BasicAttackCardCatalog catalog = CreateValidCatalog();
            catalog.WeaponMappings = new[]
            {
                catalog.WeaponMappings[1],
                catalog.WeaponMappings[2]
            };

            AssertResolutionFails(
                CreateThreeSlotDeck(catalog),
                null,
                catalog,
                "missing");
        }

        [Test]
        public void Resolve_RegisteredWeaponPistol_IsNotSupported()
        {
            BasicAttackCardCatalog catalog = CreateValidCatalog();
            var resolver = new BasicAttackDeckResolver();
            const string pistolId = "weapon.pistol";

            bool succeeded = resolver.TryResolve(
                CreateThreeSlotDeck(catalog),
                new WeaponInventorySnapshot(
                    pistolId,
                    new[] { pistolId, StandardWeaponIds.Sniper }),
                catalog,
                out BasicAttackDeckResolution resolution,
                out string error);

            Assert.That(succeeded, Is.False);
            Assert.That(resolution, Is.Null);
            Assert.That(error, Does.Contain(pistolId));
            Assert.That(error, Does.Contain("mapped").IgnoreCase);
        }

        [TestCase("weapon.unknown")]
        [TestCase(StandardWeaponIds.Rifle)]
        public void Resolve_NonNullUnregisteredEquipment_FailsWithoutFallback(
            string equippedWeaponId)
        {
            BasicAttackCardCatalog catalog = CreateValidCatalog();
            var resolver = new BasicAttackDeckResolver();

            bool succeeded = resolver.TryResolve(
                CreateThreeSlotDeck(catalog),
                new WeaponInventorySnapshot(
                    equippedWeaponId,
                    new[] { StandardWeaponIds.Sniper }),
                catalog,
                out BasicAttackDeckResolution resolution,
                out string error);

            Assert.That(succeeded, Is.False);
            Assert.That(resolution, Is.Null);
            Assert.That(error, Does.Contain("not registered"));
        }

        [Test]
        public void WeaponSnapshot_InvalidRegisteredIds_FailAtConstruction()
        {
            Assert.That(
                () => new WeaponInventorySnapshot(
                    StandardWeaponIds.Sniper,
                    new[] { StandardWeaponIds.Sniper, StandardWeaponIds.Sniper }),
                Throws.TypeOf<ArgumentException>().With.Message.Contains("duplicate"));

            Assert.That(
                () => new WeaponInventorySnapshot(
                    StandardWeaponIds.Sniper,
                    new[] { StandardWeaponIds.Sniper, null }),
                Throws.TypeOf<ArgumentException>().With.Message.Contains("blank"));
        }

        [Test]
        public void Resolve_ResultIsIsolatedFromLaterSnapshotAndDeckChanges()
        {
            BasicAttackCardCatalog catalog = CreateValidCatalog();
            List<CardData> permanentDeck = CreateThreeSlotDeck(catalog);
            WeaponInventorySnapshot weaponSnapshot =
                CreateStandardInventorySnapshot(StandardWeaponIds.Rifle);
            var resolver = new BasicAttackDeckResolver();

            Assert.That(
                resolver.TryResolve(
                    permanentDeck,
                    weaponSnapshot,
                    catalog,
                    out BasicAttackDeckResolution resolution,
                    out string error),
                Is.True,
                error);

            permanentDeck.Clear();
            catalog.WeaponMappings[1].AttackCard =
                CreateAttackCard(BasicAttackCardCatalog.RifleCardId);

            Assert.That(resolution.Cards, Has.Count.EqualTo(3));
            Assert.That(
                resolution.Cards[0].Id,
                Is.EqualTo(BasicAttackCardCatalog.RifleCardId));
            Assert.That(resolution.EffectiveWeaponId, Is.EqualTo(StandardWeaponIds.Rifle));
        }

        [Test]
        public void WeaponInventorySnapshot_CopiesSourceAndFreezesInventoryState()
        {
            var source = new List<string>
            {
                StandardWeaponIds.Sniper,
                StandardWeaponIds.Rifle
            };
            var directSnapshot =
                new WeaponInventorySnapshot(StandardWeaponIds.Sniper, source);
            source.Clear();

            Assert.That(directSnapshot.RegisteredWeaponIds, Has.Count.EqualTo(2));
            Assert.That(directSnapshot.IsRegistered(StandardWeaponIds.Rifle), Is.True);
            Assert.That(
                () => ((IList<string>)directSnapshot.RegisteredWeaponIds)[0] =
                    StandardWeaponIds.Flamethrower,
                Throws.TypeOf<NotSupportedException>());

            var inventory = new WeaponInventory();
            Assert.That(inventory.TryRegister(StandardWeaponIds.Sniper), Is.True);
            Assert.That(inventory.TryRegister(StandardWeaponIds.Rifle), Is.True);
            WeaponInventorySnapshot inventorySnapshot = inventory.CreateSnapshot();

            Assert.That(inventory.TryEquip(StandardWeaponIds.Rifle), Is.True);
            Assert.That(
                inventorySnapshot.EquippedWeaponId,
                Is.EqualTo(StandardWeaponIds.Sniper));
            Assert.That(inventory.EquippedWeaponId, Is.EqualTo(StandardWeaponIds.Rifle));
        }

        private void AssertResolutionFails(
            IReadOnlyList<CardData> permanentDeck,
            string equippedWeaponId,
            BasicAttackCardCatalog catalog,
            string errorFragment)
        {
            var resolver = new BasicAttackDeckResolver();

            bool succeeded = resolver.TryResolve(
                permanentDeck,
                string.IsNullOrWhiteSpace(equippedWeaponId)
                    ? new WeaponInventorySnapshot(
                        equippedWeaponId,
                        StandardWeaponIdArray())
                    : CreateStandardInventorySnapshot(equippedWeaponId),
                catalog,
                out BasicAttackDeckResolution resolution,
                out string error);

            Assert.That(succeeded, Is.False);
            Assert.That(resolution, Is.Null);
            Assert.That(error, Does.Contain(errorFragment).IgnoreCase);
        }

        private BasicAttackCardCatalog CreateValidCatalog()
        {
            BasicAttackCardCatalog catalog = Create<BasicAttackCardCatalog>();
            catalog.BasicAttackSlotCard = CreateSlotCard();
            catalog.WeaponMappings = new[]
            {
                CreateMapping(
                    StandardWeaponIds.Sniper,
                    BasicAttackCardCatalog.SniperCardId),
                CreateMapping(
                    StandardWeaponIds.Rifle,
                    BasicAttackCardCatalog.RifleCardId),
                CreateMapping(
                    StandardWeaponIds.Flamethrower,
                    BasicAttackCardCatalog.FlamethrowerCardId),
                CreateMapping(
                    StandardWeaponIds.Shotgun,
                    BasicAttackCardCatalog.ShotgunCardId),
                CreateMapping(
                    StandardWeaponIds.GrenadeLauncher,
                    BasicAttackCardCatalog.GrenadeLauncherCardId),
                CreateMapping(
                    StandardWeaponIds.Handgun,
                    BasicAttackCardCatalog.HandgunCardId)
            };
            return catalog;
        }

        private BasicAttackCardCatalog.WeaponCardMapping CreateMapping(
            string weaponId,
            string cardId)
        {
            return new BasicAttackCardCatalog.WeaponCardMapping
            {
                WeaponId = weaponId,
                AttackCard = CreateAttackCard(cardId)
            };
        }

        private List<CardData> CreateThreeSlotDeck(BasicAttackCardCatalog catalog)
        {
            return new List<CardData>
            {
                catalog.BasicAttackSlotCard,
                catalog.BasicAttackSlotCard,
                catalog.BasicAttackSlotCard
            };
        }

        private CardData CreateSlotCard()
        {
            CardData card = Create<CardData>();
            card.Id = BasicAttackCardCatalog.SlotCardId;
            card.DisplayName = "Basic Attack Slot";
            card.Cost = 0;
            card.CardType = CardType.Slot;
            card.TargetType = CardTargetType.Self;
            card.Effects = Array.Empty<CardEffectData>();
            card.Rarity = CardRarity.Common;
            card.Tags = Array.Empty<string>();
            return card;
        }

        private CardData CreateAttackCard(string id)
        {
            CardData card = Create<CardData>();
            card.Id = id;
            card.DisplayName = id;
            card.Cost = 1;
            card.CardType = CardType.Attack;
            card.TargetType = CardTargetType.SingleEnemy;
            card.Effects = new[] { CreateDamageEffect(1) };
            card.Rarity = CardRarity.Common;
            card.Tags = Array.Empty<string>();
            return card;
        }

        private CardEffectData CreateDamageEffect(int value)
        {
            CardEffectData effect = Create<CardEffectData>();
            effect.EffectType = CardEffectType.Damage;
            effect.BaseValue = value;
            effect.StackCount = 1;
            effect.TargetRule = CardTargetRule.SelectedTarget;
            return effect;
        }

        private T Create<T>() where T : ScriptableObject
        {
            T instance = ScriptableObject.CreateInstance<T>();
            _createdObjects.Add(instance);
            return instance;
        }

        private static WeaponInventorySnapshot CreateStandardInventorySnapshot(
            string equippedWeaponId)
        {
            var inventory = new WeaponInventory();
            Assert.That(inventory.TryRegister(StandardWeaponIds.Sniper), Is.True);
            Assert.That(inventory.TryRegister(StandardWeaponIds.Rifle), Is.True);
            Assert.That(inventory.TryRegister(StandardWeaponIds.Flamethrower), Is.True);
            Assert.That(inventory.TryRegister(StandardWeaponIds.Shotgun), Is.True);
            Assert.That(inventory.TryRegister(StandardWeaponIds.GrenadeLauncher), Is.True);
            Assert.That(inventory.TryRegister(StandardWeaponIds.Handgun), Is.True);
            Assert.That(inventory.TryEquip(equippedWeaponId), Is.True);
            return inventory.CreateSnapshot();
        }

        private static string[] StandardWeaponIdArray()
        {
            return new[]
            {
                StandardWeaponIds.Sniper,
                StandardWeaponIds.Rifle,
                StandardWeaponIds.Flamethrower,
                StandardWeaponIds.Shotgun,
                StandardWeaponIds.GrenadeLauncher,
                StandardWeaponIds.Handgun
            };
        }
    }
}
