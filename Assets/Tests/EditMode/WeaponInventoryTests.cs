using System.Collections.Generic;
using Game.Battle;
using Game.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class WeaponInventoryTests
    {
        [Test]
        public void RegisterPistol_EquipsDefaultAndRaisesOneChange()
        {
            var inventory = new WeaponInventory();
            var changes = new List<string>();
            inventory.OnEquippedWeaponChanged += changes.Add;

            bool registered = inventory.TryRegister(StandardWeaponIds.Pistol);

            Assert.That(registered, Is.True);
            Assert.That(inventory.IsRegistered(StandardWeaponIds.Pistol), Is.True);
            Assert.That(inventory.EquippedWeaponId, Is.EqualTo(StandardWeaponIds.Pistol));
            Assert.That(changes, Is.EqualTo(new[] { StandardWeaponIds.Pistol }));
        }

        [Test]
        public void EquipRegisteredWeapon_ChangesOnce()
        {
            var inventory = CreateInventoryWithStandardWeapons();
            var changes = new List<string>();
            inventory.OnEquippedWeaponChanged += changes.Add;

            bool equipped = inventory.TryEquip(StandardWeaponIds.Rifle);

            Assert.That(equipped, Is.True);
            Assert.That(inventory.EquippedWeaponId, Is.EqualTo(StandardWeaponIds.Rifle));
            Assert.That(changes, Is.EqualTo(new[] { StandardWeaponIds.Rifle }));
        }

        [Test]
        public void ReequipCurrentWeapon_SucceedsWithoutDuplicateEvent()
        {
            var inventory = CreateInventoryWithStandardWeapons();
            int eventCount = 0;
            inventory.OnEquippedWeaponChanged += _ => eventCount++;

            bool first = inventory.TryEquip(StandardWeaponIds.Rifle);
            bool second = inventory.TryEquip(StandardWeaponIds.Rifle);

            Assert.That(first, Is.True);
            Assert.That(second, Is.True);
            Assert.That(eventCount, Is.EqualTo(1));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("weapon.unknown")]
        public void EquipInvalidWeapon_FailsAndKeepsCurrent(string weaponId)
        {
            var inventory = CreateInventoryWithStandardWeapons();
            int eventCount = 0;
            inventory.OnEquippedWeaponChanged += _ => eventCount++;

            bool equipped = inventory.TryEquip(weaponId);

            Assert.That(equipped, Is.False);
            Assert.That(inventory.EquippedWeaponId, Is.EqualTo(StandardWeaponIds.Pistol));
            Assert.That(eventCount, Is.Zero);
        }

        [Test]
        public void DuplicateRegistration_FailsWithoutChangingState()
        {
            var inventory = new WeaponInventory();
            int eventCount = 0;
            inventory.OnEquippedWeaponChanged += _ => eventCount++;

            bool first = inventory.TryRegister(StandardWeaponIds.Pistol);
            bool duplicate = inventory.TryRegister(StandardWeaponIds.Pistol);

            Assert.That(first, Is.True);
            Assert.That(duplicate, Is.False);
            Assert.That(inventory.RegisteredWeaponCount, Is.EqualTo(1));
            Assert.That(inventory.EquippedWeaponId, Is.EqualTo(StandardWeaponIds.Pistol));
            Assert.That(eventCount, Is.EqualTo(1));
        }

        [Test]
        public void RegisterAndEquip_PreRegisteredPistol_SucceedsWithoutDuplicateEvent()
        {
            var inventory = new WeaponInventory();
            Assert.That(inventory.TryRegister(StandardWeaponIds.Pistol), Is.True);
            int eventCount = 0;
            inventory.OnEquippedWeaponChanged += _ => eventCount++;

            bool initialized = inventory.TryRegisterAndEquip(StandardWeaponIds.Pistol);

            Assert.That(initialized, Is.True);
            Assert.That(inventory.RegisteredWeaponCount, Is.EqualTo(1));
            Assert.That(inventory.EquippedWeaponId, Is.EqualTo(StandardWeaponIds.Pistol));
            Assert.That(eventCount, Is.Zero);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("  ")]
        public void RegisterBlankId_FailsWithoutMutation(string weaponId)
        {
            var inventory = new WeaponInventory();
            int eventCount = 0;
            inventory.OnEquippedWeaponChanged += _ => eventCount++;

            bool registered = inventory.TryRegister(weaponId);

            Assert.That(registered, Is.False);
            Assert.That(inventory.RegisteredWeaponCount, Is.Zero);
            Assert.That(inventory.EquippedWeaponId, Is.Null);
            Assert.That(eventCount, Is.Zero);
        }

        [Test]
        public void NonPistolRegistration_DoesNotCreateAnImplicitEquipment()
        {
            var inventory = new WeaponInventory();

            bool registered = inventory.TryRegister(StandardWeaponIds.Rifle);

            Assert.That(registered, Is.True);
            Assert.That(inventory.EquippedWeaponId, Is.Null);
        }

        [Test]
        public void ActionBattleController_ExposesOneInventoryInstance()
        {
            var gameObject = new GameObject(nameof(ActionBattleController_ExposesOneInventoryInstance));
            try
            {
                ActionBattleController controller = gameObject.AddComponent<ActionBattleController>();

                Assert.That(controller.WeaponInventory, Is.Not.Null);
                Assert.That(controller.WeaponInventory, Is.SameAs(controller.WeaponInventory));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }

        private static WeaponInventory CreateInventoryWithStandardWeapons()
        {
            var inventory = new WeaponInventory();
            Assert.That(inventory.TryRegister(StandardWeaponIds.Pistol), Is.True);
            Assert.That(inventory.TryRegister(StandardWeaponIds.Rifle), Is.True);
            Assert.That(inventory.TryRegister(StandardWeaponIds.Flamethrower), Is.True);
            return inventory;
        }
    }
}
