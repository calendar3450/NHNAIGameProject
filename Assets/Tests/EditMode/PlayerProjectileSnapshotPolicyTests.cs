using System;
using Game.ActionMode;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class PlayerProjectileSnapshotPolicyTests
    {
        [TestCase(false, 9, 12f, 9)]
        [TestCase(true, 9, 12f, 6)]
        [TestCase(true, 1, 12f, 0)]
        public void Create_SnapshotsFlooredDamageWithoutChangingSpeed(
            bool slowed,
            int damage,
            float speed,
            int expectedDamage)
        {
            PlayerProjectileSnapshot snapshot =
                PlayerProjectileSnapshotPolicy.Create(damage, speed, slowed);

            Assert.That(snapshot.Damage, Is.EqualTo(expectedDamage));
            Assert.That(snapshot.Speed, Is.EqualTo(speed));
        }

        [TestCase(-1, 1f)]
        [TestCase(1, -1f)]
        [TestCase(1, float.NaN)]
        [TestCase(1, float.PositiveInfinity)]
        public void Create_InvalidInputsThrow(int damage, float speed)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                PlayerProjectileSnapshotPolicy.Create(damage, speed, slowed: true));
        }
    }
}
