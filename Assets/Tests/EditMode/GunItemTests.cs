using System;
using System.Collections.Generic;
using Game.Core.Runtime;
using Game.Items;
using Game.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// GunItem의 IItem 계약: WeaponData 위임과 무기 장착 훅 기반 TryApply(훅 없으면 실패)를 검증한다.
    /// </summary>
    public sealed class GunItemTests
    {
        private readonly List<ScriptableObject> _createdObjects = new List<ScriptableObject>();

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
        public void IdAndDisplayName_DelegateToWeaponData()
        {
            WeaponData weapon = CreateWeapon("gun-basic", "기본 권총");

            var item = new GunItem(weapon);

            Assert.That(item.Id, Is.EqualTo("gun-basic"));
            Assert.That(item.DisplayName, Is.EqualTo("기본 권총"));
            Assert.That(item.Weapon, Is.SameAs(weapon));
        }

        [Test]
        public void TryApply_WithoutWeaponEquipper_ReturnsFalseWithError()
        {
            var item = new GunItem(CreateWeapon("gun-basic", "기본 권총"));
            var context = new ItemApplyContext(new PlayerState());

            bool applied = item.TryApply(context, out string error);

            Assert.That(applied, Is.False);
            Assert.That(error, Is.Not.Empty);
        }

        [Test]
        public void TryApply_WithWeaponEquipper_DelegatesWeaponData()
        {
            WeaponData weapon = CreateWeapon("gun-rifle", "소총");
            var item = new GunItem(weapon);
            WeaponData equipped = null;
            var context = new ItemApplyContext(
                new PlayerState(),
                data =>
                {
                    equipped = data;
                    return true;
                });

            bool applied = item.TryApply(context, out string error);

            Assert.That(applied, Is.True);
            Assert.That(error, Is.Empty);
            Assert.That(equipped, Is.SameAs(weapon));
        }

        [Test]
        public void TryApply_EquipperFails_ReturnsFalseWithError()
        {
            var item = new GunItem(CreateWeapon("gun-rifle", "소총"));
            var context = new ItemApplyContext(new PlayerState(), _ => false);

            bool applied = item.TryApply(context, out string error);

            Assert.That(applied, Is.False);
            Assert.That(error, Does.Contain("gun-rifle"));
        }

        [Test]
        public void NullArguments_Throw()
        {
            Assert.That(
                () => new GunItem(null),
                Throws.TypeOf<ArgumentNullException>());

            var item = new GunItem(CreateWeapon("gun-basic", "기본 권총"));
            Assert.That(
                () => item.TryApply(null, out _),
                Throws.TypeOf<ArgumentNullException>());

            Assert.That(
                () => new ItemApplyContext(null),
                Throws.TypeOf<ArgumentNullException>());
        }

        private WeaponData CreateWeapon(string id, string displayName)
        {
            WeaponData weapon = ScriptableObject.CreateInstance<WeaponData>();
            weapon.Id = id;
            weapon.DisplayName = displayName;
            _createdObjects.Add(weapon);
            return weapon;
        }
    }
}
