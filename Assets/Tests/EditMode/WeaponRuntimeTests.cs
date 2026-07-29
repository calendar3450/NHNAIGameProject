using System;
using Game.Weapons;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class WeaponRuntimeTests
    {
        // 기본 총기 (CONTENT_DATA 4.2): 피해 5, 연사 3/s. 탄창 12·예비 999·재장전 1.2s는 임시 확정.
        private static WeaponStats BasicStats(int magazine = 12, int reserve = 999, float reloadTime = 1.2f)
        {
            return new WeaponStats(
                damage: 5, fireRate: 3f, projectileSpeed: 10f, spread: 0f,
                magazineCapacity: magazine, maxReserveAmmo: reserve, reloadTime: reloadTime);
        }

        [Test]
        public void Constructor_StartsWithFullMagazineAndReserve()
        {
            var weapon = new WeaponRuntime(BasicStats());

            Assert.That(weapon.CurrentMagazineAmmo, Is.EqualTo(12));
            Assert.That(weapon.CurrentReserveAmmo, Is.EqualTo(999));
            Assert.That(weapon.IsReloading, Is.False);
            Assert.That(weapon.CanFire, Is.True);
        }

        [Test]
        public void Constructor_WithSavedAmmo_RestoresState()
        {
            var weapon = new WeaponRuntime(BasicStats(), magazineAmmo: 7, reserveAmmo: 120);

            Assert.That(weapon.CurrentMagazineAmmo, Is.EqualTo(7));
            Assert.That(weapon.CurrentReserveAmmo, Is.EqualTo(120));
        }

        [Test]
        public void Constructor_WithSavedAmmo_ClampsToCapacity()
        {
            var weapon = new WeaponRuntime(BasicStats(magazine: 12, reserve: 999), magazineAmmo: 99, reserveAmmo: 5000);
            Assert.That(weapon.CurrentMagazineAmmo, Is.EqualTo(12));
            Assert.That(weapon.CurrentReserveAmmo, Is.EqualTo(999));

            var emptied = new WeaponRuntime(BasicStats(), magazineAmmo: -3, reserveAmmo: -1);
            Assert.That(emptied.CurrentMagazineAmmo, Is.EqualTo(0));
            Assert.That(emptied.CurrentReserveAmmo, Is.EqualTo(0));
            Assert.That(emptied.CanFire, Is.False);
        }

        [TestCase(0)]
        [TestCase(-5)]
        public void WeaponStats_NonPositiveDamage_Throws(int damage)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new WeaponStats(
                damage, 3f, 10f, 0f, 12, 999, 1.2f));
        }

        [Test]
        public void TryFire_ConsumesOneRound_AndRaisesEvent()
        {
            var weapon = new WeaponRuntime(BasicStats());
            AmmoChangedEventArgs? received = null;
            weapon.OnAmmoChanged += args => received = args;

            bool fired = weapon.TryFire();

            Assert.That(fired, Is.True);
            Assert.That(weapon.CurrentMagazineAmmo, Is.EqualTo(11));
            Assert.That(received, Is.Not.Null);
            Assert.That(received.Value.MagazineAmmo, Is.EqualTo(11));
            Assert.That(received.Value.ReserveAmmo, Is.EqualTo(999));
        }

        [Test]
        public void TryFire_DuringCooldown_Fails()
        {
            var weapon = new WeaponRuntime(BasicStats());
            weapon.TryFire();

            Assert.That(weapon.TryFire(), Is.False);
            Assert.That(weapon.CurrentMagazineAmmo, Is.EqualTo(11));
        }

        [Test]
        public void TryFire_AfterCooldownElapsed_Succeeds()
        {
            var weapon = new WeaponRuntime(BasicStats());
            weapon.TryFire();

            weapon.Tick(1f / 3f);   // 연사 3/s → 쿨다운 1/3초

            Assert.That(weapon.TryFire(), Is.True);
        }

        [Test]
        public void TryFire_CooldownAccumulatesAcrossSmallTicks()
        {
            var weapon = new WeaponRuntime(BasicStats());
            weapon.TryFire();

            for (int i = 0; i < 21; i++)   // 0.016 × 21 ≈ 0.336초 > 1/3초
            {
                weapon.Tick(0.016f);
            }

            Assert.That(weapon.CanFire, Is.True);
        }

        [Test]
        public void TryFire_EmptyMagazine_Fails()
        {
            var weapon = new WeaponRuntime(BasicStats(magazine: 2));
            weapon.TryFire();
            weapon.Tick(1f);
            weapon.TryFire();
            weapon.Tick(1f);

            Assert.That(weapon.CurrentMagazineAmmo, Is.Zero);
            Assert.That(weapon.TryFire(), Is.False);
        }

        [Test]
        public void TryStartReload_RefillsMagazine_FromReserve()
        {
            var weapon = new WeaponRuntime(BasicStats(magazine: 12, reserve: 100));
            weapon.TryFire();   // 11발

            bool started = weapon.TryStartReload();
            weapon.Tick(1.2f);

            Assert.That(started, Is.True);
            Assert.That(weapon.IsReloading, Is.False);
            Assert.That(weapon.CurrentMagazineAmmo, Is.EqualTo(12));
            Assert.That(weapon.CurrentReserveAmmo, Is.EqualTo(99));
        }

        [Test]
        public void TryStartReload_RaisesReloadStateEvents()
        {
            var weapon = new WeaponRuntime(BasicStats());
            weapon.TryFire();
            var states = new System.Collections.Generic.List<bool>();
            weapon.OnReloadStateChanged += state => states.Add(state);

            weapon.TryStartReload();
            weapon.Tick(0.6f);
            Assert.That(weapon.IsReloading, Is.True);
            weapon.Tick(0.6f);

            Assert.That(states, Is.EqualTo(new[] { true, false }));
        }

        [Test]
        public void TryFire_WhileReloading_Fails()
        {
            var weapon = new WeaponRuntime(BasicStats());
            weapon.TryFire();
            weapon.Tick(1f);
            weapon.TryStartReload();

            Assert.That(weapon.TryFire(), Is.False);
        }

        [Test]
        public void TryStartReload_FullMagazine_Fails()
        {
            var weapon = new WeaponRuntime(BasicStats());

            Assert.That(weapon.TryStartReload(), Is.False);
        }

        [Test]
        public void TryStartReload_WhileReloading_Fails()
        {
            var weapon = new WeaponRuntime(BasicStats());
            weapon.TryFire();
            weapon.TryStartReload();

            Assert.That(weapon.TryStartReload(), Is.False);
        }

        [Test]
        public void TryStartReload_NoReserve_Fails()
        {
            var weapon = new WeaponRuntime(BasicStats(magazine: 2, reserve: 0));
            weapon.TryFire();

            Assert.That(weapon.TryStartReload(), Is.False);
        }

        [Test]
        public void Reload_PartialRefill_WhenReserveInsufficient()
        {
            var weapon = new WeaponRuntime(BasicStats(magazine: 12, reserve: 3));
            for (int i = 0; i < 12; i++)
            {
                weapon.TryFire();
                weapon.Tick(1f);
            }

            weapon.TryStartReload();
            weapon.Tick(1.2f);

            Assert.That(weapon.CurrentMagazineAmmo, Is.EqualTo(3));
            Assert.That(weapon.CurrentReserveAmmo, Is.Zero);
        }

        [Test]
        public void Reload_CompletesExactlyAtReloadTime_AcrossSplitTicks()
        {
            var weapon = new WeaponRuntime(BasicStats(reloadTime: 1.0f));
            weapon.TryFire();
            weapon.TryStartReload();

            weapon.Tick(0.5f);
            Assert.That(weapon.IsReloading, Is.True);
            weapon.Tick(0.5f);

            Assert.That(weapon.IsReloading, Is.False);
            Assert.That(weapon.CurrentMagazineAmmo, Is.EqualTo(12));
        }

        [Test]
        public void Tick_NegativeDeltaTime_Throws()
        {
            var weapon = new WeaponRuntime(BasicStats());

            Assert.Throws<ArgumentOutOfRangeException>(() => weapon.Tick(-0.1f));
        }
    }
}
