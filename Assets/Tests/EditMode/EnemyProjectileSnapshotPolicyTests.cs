using System;
using Game.Core.Runtime;
using Game.Enemies;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class EnemyProjectileSnapshotPolicyTests
    {
        [TestCase(false, 7, 8f, 7, 8f)]
        [TestCase(true, 7, 8f, 5, 6f)]
        [TestCase(true, 1, 3f, 0, 2.25f)]
        public void Create_SnapshotsFlooredDamageAndSpeed(
            bool slowed,
            int damage,
            float speed,
            int expectedDamage,
            float expectedSpeed)
        {
            EnemyProjectileSnapshot snapshot =
                EnemyProjectileSnapshotPolicy.Create(damage, speed, slowed);

            Assert.That(snapshot.Damage, Is.EqualTo(expectedDamage));
            Assert.That(snapshot.Speed, Is.EqualTo(expectedSpeed).Within(0.0001f));
        }

        [TestCase(-1, 1f)]
        [TestCase(1, -1f)]
        [TestCase(1, float.NaN)]
        [TestCase(1, float.PositiveInfinity)]
        public void Create_InvalidInputsThrow(int damage, float speed)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                EnemyProjectileSnapshotPolicy.Create(damage, speed, slowed: true));
        }
    }
}
