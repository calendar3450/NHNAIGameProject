using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Game.ActionMode;
using Game.Core.Runtime;
using Game.Infrastructure.Pooling;
using Game.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed class PlayerSlowProjectileSnapshotPlayModeTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (GameObject go in _spawned)
            {
                if (go != null)
                {
                    Object.Destroy(go);
                }
            }

            _spawned.Clear();
            yield return null;
        }

        [UnityTest]
        public IEnumerator SlowExpiry_AffectsOnlyProjectilesLaunchedAtEachSnapshotTime()
        {
            ProjectilePool pool = CreatePool();
            PlayerActionController controller = CreateController();
            var player = new PlayerState();
            var stats = new WeaponStats(
                damage: 9,
                fireRate: 2f,
                projectileSpeed: 12f,
                spread: 0f,
                magazineCapacity: 6,
                maxReserveAmmo: 12,
                reloadTime: 1f);
            controller.Initialize(player, new WeaponRuntime(stats), pool, hitSink: null);

            StatusEffects.ApplySlow(player, turns: 1, sourceId: "test.slow");
            Projectile slowedProjectile = InvokeSpawnAndFindNewProjectile(controller, pool);

            Assert.That(slowedProjectile.Damage, Is.EqualTo(6));
            Assert.That(ReadSpeed(slowedProjectile), Is.EqualTo(12f));

            StatusEffects.AdvanceActionTime(
                player,
                deltaSeconds: 3f,
                timingConfig: new StatusTimingConfig());
            Assert.That(StatusEffects.HasSlow(player), Is.False);

            Projectile normalProjectile = InvokeSpawnAndFindNewProjectile(controller, pool);

            Assert.That(slowedProjectile.Damage, Is.EqualTo(6),
                "비행 중인 투사체는 이후 Slow 만료를 다시 읽지 않아야 한다.");
            Assert.That(ReadSpeed(slowedProjectile), Is.EqualTo(12f));
            Assert.That(normalProjectile.Damage, Is.EqualTo(9));
            Assert.That(ReadSpeed(normalProjectile), Is.EqualTo(12f));
            yield return null;
        }

        private ProjectilePool CreatePool()
        {
            var templateGo = new GameObject("PlayerProjectileTemplate");
            _spawned.Add(templateGo);
            templateGo.SetActive(false);
            templateGo.AddComponent<Rigidbody2D>();
            templateGo.AddComponent<CircleCollider2D>().radius = 0.1f;
            Projectile template = templateGo.AddComponent<Projectile>();

            var poolGo = new GameObject("PlayerProjectilePool");
            _spawned.Add(poolGo);
            ProjectilePool pool = poolGo.AddComponent<ProjectilePool>();
            pool.Configure(template, initialSize: 2, maxSize: 4);
            return pool;
        }

        private PlayerActionController CreateController()
        {
            var go = new GameObject("PlayerActionController");
            _spawned.Add(go);
            go.AddComponent<Rigidbody2D>();
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("InputActionAsset"));
            return go.AddComponent<PlayerActionController>();
        }

        private static Projectile InvokeSpawnAndFindNewProjectile(
            PlayerActionController controller,
            ProjectilePool pool)
        {
            var existing = new HashSet<Projectile>();
            foreach (Projectile projectile in pool.GetComponentsInChildren<Projectile>(includeInactive: true))
            {
                if (projectile.gameObject.activeSelf)
                {
                    existing.Add(projectile);
                }
            }

            MethodInfo spawn = typeof(PlayerActionController).GetMethod(
                "SpawnProjectile",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(spawn, Is.Not.Null);
            spawn.Invoke(controller, null);

            foreach (Projectile projectile in pool.GetComponentsInChildren<Projectile>(includeInactive: true))
            {
                if (projectile.gameObject.activeSelf && !existing.Contains(projectile))
                {
                    return projectile;
                }
            }

            Assert.Fail("발사 뒤 새 활성 투사체를 찾지 못했다.");
            return null;
        }

        private static float ReadSpeed(Projectile projectile)
        {
            FieldInfo speed = typeof(Projectile).GetField(
                "_speed",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(speed, Is.Not.Null);
            return (float)speed.GetValue(projectile);
        }
    }
}
