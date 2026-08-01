using System.Collections;
using Game.ActionMode;
using Game.Core.Runtime;
using Game.Enemies;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed class EnemySlowProjectileSnapshotPlayModeTests
    {
        [UnityTest]
        public IEnumerator SlowChangedAfterLaunch_DoesNotRetuneInFlightProjectile()
        {
            var enemy = new EnemyState("enemy", 100);
            EnemyProjectileSnapshot beforeSlow =
                EnemyProjectileSnapshotPolicy.Create(8, 12f, slowed: false);
            Projectile first = CreateProjectile("BeforeSlow");
            first.Launch(
                new ProjectileLaunchData(
                    Vector2.zero,
                    Vector2.right,
                    beforeSlow.Speed,
                    beforeSlow.Damage,
                    ProjectileTeam.Enemy,
                    enemy.EnemyId,
                    5f),
                ownerPool: null,
                hitSink: null);

            StatusEffects.ApplySlow(enemy, 1, "test");
            EnemyProjectileSnapshot afterSlow =
                EnemyProjectileSnapshotPolicy.Create(
                    8,
                    12f,
                    StatusEffects.HasSlow(enemy));
            Projectile second = CreateProjectile("AfterSlow");
            second.Launch(
                new ProjectileLaunchData(
                    Vector2.zero,
                    Vector2.right,
                    afterSlow.Speed,
                    afterSlow.Damage,
                    ProjectileTeam.Enemy,
                    enemy.EnemyId,
                    5f),
                ownerPool: null,
                hitSink: null);

            yield return new WaitForFixedUpdate();

            Assert.That(first.Damage, Is.EqualTo(8));
            Assert.That(second.Damage, Is.EqualTo(6));
            Assert.That(first.transform.position.x, Is.GreaterThan(second.transform.position.x));
            Assert.That(
                first.transform.position.x / second.transform.position.x,
                Is.EqualTo(12f / 9f).Within(0.05f));

            Object.Destroy(first.gameObject);
            Object.Destroy(second.gameObject);
            yield return null;
        }

        private static Projectile CreateProjectile(string name)
        {
            var gameObject = new GameObject(name);
            return gameObject.AddComponent<Projectile>();
        }
    }
}
