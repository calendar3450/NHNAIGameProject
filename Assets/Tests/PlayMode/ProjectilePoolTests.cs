using System.Collections;
using System.Collections.Generic;
using Game.ActionMode;
using Game.Infrastructure.Pooling;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed class ProjectilePoolTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        private Projectile CreateTemplate()
        {
            var go = new GameObject("ProjectileTemplate");
            _spawned.Add(go);
            go.SetActive(false);
            go.AddComponent<Rigidbody2D>();
            go.AddComponent<CircleCollider2D>().radius = 0.1f;
            return go.AddComponent<Projectile>();
        }

        private ProjectilePool CreatePool(int initialSize, int maxSize)
        {
            var go = new GameObject("Pool");
            _spawned.Add(go);
            ProjectilePool pool = go.AddComponent<ProjectilePool>();
            pool.Configure(CreateTemplate(), initialSize, maxSize);
            return pool;
        }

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
        public IEnumerator Prewarm_CreatesInitialSize_WithoutActivation()
        {
            ProjectilePool pool = CreatePool(10, 20);
            yield return null;

            Assert.That(pool.CreatedCount, Is.EqualTo(10));
            Assert.That(pool.ActiveCount, Is.Zero);
            Assert.That(pool.ExpansionCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator Get_Release_Get_ReusesSameInstance()
        {
            ProjectilePool pool = CreatePool(5, 10);
            yield return null;

            Projectile first = pool.Get();
            pool.Release(first);
            Projectile second = pool.Get();

            Assert.That(second, Is.SameAs(first), "반환된 인스턴스를 재사용해야 한다 (Instantiate 금지)");
            Assert.That(pool.CreatedCount, Is.EqualTo(5));
        }

        [UnityTest]
        public IEnumerator Get_WithinInitialSize_NeverExpands()
        {
            ProjectilePool pool = CreatePool(150, 300);
            yield return null;

            var taken = new List<Projectile>();
            for (int i = 0; i < 120; i++)   // 동시 100+ 시나리오 (COMBAT_RULES 16)
            {
                taken.Add(pool.Get());
            }

            Assert.That(pool.ExpansionCount, Is.Zero, "초기 크기 내 사용은 확장(추가 Instantiate)이 없어야 한다");
            Assert.That(pool.ActiveCount, Is.EqualTo(120));

            foreach (Projectile projectile in taken)
            {
                pool.Release(projectile);
            }
        }

        [UnityTest]
        public IEnumerator Get_BeyondInitialSize_ExpandsWithWarning()
        {
            ProjectilePool pool = CreatePool(2, 10);
            yield return null;

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("풀 확장"));
            pool.Get();
            pool.Get();
            pool.Get();   // 3번째 — 확장

            Assert.That(pool.ExpansionCount, Is.EqualTo(1));
            Assert.That(pool.CreatedCount, Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator ReleaseAll_DeactivatesEverything()
        {
            ProjectilePool pool = CreatePool(5, 10);
            yield return null;

            Projectile a = pool.Get();
            Projectile b = pool.Get();

            pool.ReleaseAll();

            Assert.That(pool.ActiveCount, Is.Zero);
            Assert.That(a.gameObject.activeSelf, Is.False);
            Assert.That(b.gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator Launch_AfterReuse_MovesTransformImmediately()
        {
            // 벽에서 소멸한 탄환을 재사용할 때 Transform이 발사 지점으로 즉시 옮겨져야 한다.
            // Rigidbody2D.position만 설정하면 다음 물리 스텝까지 Transform이 이전 소멸
            // 위치(벽)에 남아, 렌더 프레임에 벽 잔상 깜빡임이 생긴다.
            ProjectilePool pool = CreatePool(2, 5);
            yield return null;

            Projectile projectile = pool.Get();
            projectile.transform.position = new Vector3(30f, 40f, 0f);   // 벽에 맞아 소멸한 위치
            pool.Release(projectile);

            Projectile reused = pool.Get();
            Assert.That(reused, Is.SameAs(projectile));

            var origin = new Vector2(1f, 2f);
            reused.Launch(
                new ProjectileLaunchData(
                    origin,
                    Vector2.right,
                    speed: 5f,
                    damage: 1,
                    ProjectileTeam.Enemy,
                    "test",
                    lifetimeSeconds: 1f),
                pool,
                hitSink: null);

            Assert.That(
                (Vector2)reused.transform.position,
                Is.EqualTo(origin),
                "발사 직후 렌더 프레임에 이전 소멸 위치가 그려지지 않도록 Transform을 즉시 동기화해야 한다");

            pool.Release(reused);
        }

        [UnityTest]
        public IEnumerator Release_Twice_IsIgnored()
        {
            ProjectilePool pool = CreatePool(5, 10);
            yield return null;

            Projectile projectile = pool.Get();
            pool.Release(projectile);
            pool.Release(projectile);   // 중복 반환

            Assert.That(pool.ActiveCount, Is.Zero);
            Projectile next = pool.Get();
            Projectile another = pool.Get();
            Assert.That(next, Is.Not.SameAs(another), "중복 반환이 스택을 오염시키면 안 된다");
        }
    }
}
