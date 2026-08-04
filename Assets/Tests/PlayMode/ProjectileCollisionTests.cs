using System.Collections;
using System.Collections.Generic;
using Game.ActionMode;
using Game.Core.Runtime;
using Game.Infrastructure.Pooling;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed class ProjectileCollisionTests
    {
        /// <summary>ActionBattleController의 HandleHit 경로를 재현하는 테스트 싱크 — 실제 DamageResolver 사용.</summary>
        private sealed class ResolvingHitSink : IProjectileHitSink
        {
            private readonly DamageResolver _resolver = new DamageResolver();

            public ResolvingHitSink()
            {
                _resolver.AttackResolved +=
                    args => ResolvedHitIndices.Add(args.HitIndex);
            }

            public int HitCount { get; private set; }

            public List<int> ResolvedHitIndices { get; } = new List<int>();

            public void HandleHit(Projectile projectile, CombatantBinder target)
            {
                HitCount++;
                var request = new DamageRequest(
                    projectile.SourceId,
                    target.CombatantId,
                    projectile.Damage,
                    hitIndex: projectile.HitIndex);
                _resolver.Resolve(request, target.State);
            }
        }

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

        private ProjectilePool CreatePool()
        {
            var templateGo = new GameObject("ProjectileTemplate");
            _spawned.Add(templateGo);
            templateGo.SetActive(false);
            templateGo.AddComponent<Rigidbody2D>();
            templateGo.AddComponent<CircleCollider2D>().radius = 0.1f;
            Projectile template = templateGo.AddComponent<Projectile>();

            var poolGo = new GameObject("Pool");
            _spawned.Add(poolGo);
            ProjectilePool pool = poolGo.AddComponent<ProjectilePool>();
            pool.Configure(template, 10, 20);
            return pool;
        }

        private CombatantBinder CreateCombatant(string id, CombatantState state, ProjectileTeam team, Vector2 position)
        {
            var go = new GameObject($"Combatant_{id}");
            _spawned.Add(go);
            go.transform.position = position;
            go.AddComponent<CircleCollider2D>().radius = 0.3f;
            CombatantBinder binder = go.AddComponent<CombatantBinder>();
            binder.Bind(id, state, team);
            return binder;
        }

        private static void Launch(
            ProjectilePool pool, IProjectileHitSink sink, Vector2 origin, Vector2 direction,
            ProjectileTeam team, int damage, float speed = 10f, float lifetime = 3f)
        {
            Projectile projectile = pool.Get();
            projectile.Launch(
                new ProjectileLaunchData(origin, direction, speed, damage, team, "test-source", lifetime),
                pool, sink);
        }

        [UnityTest]
        public IEnumerator Projectile_HitsEnemyBinder_AppliesDamageThroughResolver()
        {
            ProjectilePool pool = CreatePool();
            var sink = new ResolvingHitSink();
            var enemyState = new EnemyState("e1", 30);
            CreateCombatant("e1", enemyState, ProjectileTeam.Enemy, new Vector2(2f, 0f));

            Launch(pool, sink, Vector2.zero, Vector2.right, ProjectileTeam.Player, damage: 5);

            for (int i = 0; i < 60 && sink.HitCount == 0; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.That(sink.HitCount, Is.EqualTo(1));
            Assert.That(enemyState.CurrentHealth, Is.EqualTo(25), "피해 5가 DamageResolver 경로로 적용되어야 한다");
            Assert.That(pool.ActiveCount, Is.Zero, "피격 후 탄환은 풀로 반환되어야 한다");
        }

        [UnityTest]
        public IEnumerator ZeroDamagePlayerProjectile_StillResolvesHitWithoutMinimumDamage()
        {
            ProjectilePool pool = CreatePool();
            var battleGo = new GameObject("ActionBattleController");
            _spawned.Add(battleGo);
            var battle = battleGo.AddComponent<Game.Battle.ActionBattleController>();
            battle.enabled = false;
            int resolvedAttackCount = 0;
            DamageResult resolvedResult = default;
            battle.DamageResolver.AttackResolved += args =>
            {
                resolvedAttackCount++;
                resolvedResult = args.Result;
            };
            var enemyState = new EnemyState("e1", 30);
            enemyState.GainBlock(5);
            CreateCombatant("e1", enemyState, ProjectileTeam.Enemy, new Vector2(2f, 0f));

            Launch(pool, battle, Vector2.zero, Vector2.right, ProjectileTeam.Player, damage: 0);

            for (int i = 0; i < 60 && pool.ActiveCount > 0; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.That(resolvedAttackCount, Is.EqualTo(1),
                "0 피해도 충돌 피드백을 위한 유효 Attack으로 해결되어야 한다.");
            Assert.That(resolvedResult.FinalDamage, Is.Zero);
            Assert.That(resolvedResult.BlockedDamage, Is.Zero);
            Assert.That(resolvedResult.HealthDamage, Is.Zero);
            Assert.That(enemyState.CurrentHealth, Is.EqualTo(30),
                "Slow 스냅샷으로 0이 된 직접 피해에 최소 피해를 적용하면 안 된다.");
            Assert.That(enemyState.Block, Is.EqualTo(5),
                "0 피해 Attack은 Block을 소모하지 않아야 한다.");
            Assert.That(pool.ActiveCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator MultiProjectileLaunch_PreservesResolvedHitIndexOrder()
        {
            ProjectilePool pool = CreatePool();
            var sink = new ResolvingHitSink();
            var enemyState = new EnemyState("e1", 30);
            CombatantBinder target = CreateCombatant(
                "e1",
                enemyState,
                ProjectileTeam.Enemy,
                new Vector2(20f, 0f));

            for (int hitIndex = 0; hitIndex < 3; hitIndex++)
            {
                Projectile projectile = pool.Get();
                projectile.Launch(
                    new ProjectileLaunchData(
                        Vector2.zero,
                        Vector2.right,
                        speed: 1f,
                        damage: 1,
                        ProjectileTeam.Player,
                        "player",
                        lifetimeSeconds: 3f,
                        hitIndex: hitIndex),
                    pool,
                    sink);
                sink.HandleHit(projectile, target);
            }

            Assert.That(sink.ResolvedHitIndices, Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(enemyState.CurrentHealth, Is.EqualTo(27));
            yield return null;
        }

        [UnityTest]
        public IEnumerator Projectile_PassesThroughSameTeam()
        {
            ProjectilePool pool = CreatePool();
            var sink = new ResolvingHitSink();
            var playerState = new PlayerState();
            CreateCombatant("player", playerState, ProjectileTeam.Player, new Vector2(1f, 0f));

            Launch(pool, sink, Vector2.zero, Vector2.right, ProjectileTeam.Player, damage: 5, lifetime: 0.5f);

            for (int i = 0; i < 30; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.That(sink.HitCount, Is.Zero, "아군 탄환은 통과해야 한다");
            Assert.That(playerState.CurrentHealth, Is.EqualTo(100));
        }

        [UnityTest]
        public IEnumerator Projectile_PassesThroughInvincibleTarget()
        {
            ProjectilePool pool = CreatePool();
            var sink = new ResolvingHitSink();
            var playerState = new PlayerState();
            playerState.IsInvincible = true;   // 대시 무적
            Vector2 isolatedOrigin = new Vector2(1000f, 1000f);
            CreateCombatant(
                "player",
                playerState,
                ProjectileTeam.Player,
                isolatedOrigin + Vector2.right);

            Launch(
                pool,
                sink,
                isolatedOrigin,
                Vector2.right,
                ProjectileTeam.Enemy,
                damage: 5,
                lifetime: 0.5f);

            for (int i = 0; i < 10; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.That(sink.HitCount, Is.Zero, "무적 대상은 피격 판정 없이 관통한다");
            Assert.That(playerState.CurrentHealth, Is.EqualTo(100));
            Assert.That(pool.ActiveCount, Is.EqualTo(1), "관통한 탄환은 소멸하지 않고 계속 비행한다");

            // 수명(0.5초) 만료까지 진행 — 관통한 탄환은 수명으로만 정리된다
            for (int i = 0; i < 30 && pool.ActiveCount > 0; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.That(pool.ActiveCount, Is.Zero, "관통 탄환은 수명 만료로 풀에 반환된다");
            Assert.That(sink.HitCount, Is.Zero, "관통 후에도 피격은 발생하지 않는다");
        }

        [UnityTest]
        public IEnumerator PiercingProjectile_HitsEnemiesInLine_UntilBudgetExhausted()
        {
            ProjectilePool pool = CreatePool();
            var sink = new ResolvingHitSink();
            var firstState = new EnemyState("e1", 30);
            var secondState = new EnemyState("e2", 30);
            var thirdState = new EnemyState("e3", 30);
            CreateCombatant("e1", firstState, ProjectileTeam.Enemy, new Vector2(2f, 0f));
            CreateCombatant("e2", secondState, ProjectileTeam.Enemy, new Vector2(4f, 0f));
            CreateCombatant("e3", thirdState, ProjectileTeam.Enemy, new Vector2(6f, 0f));

            // 관통 1: 첫 대상을 뚫고 두 번째 대상에서 소멸 — 세 번째는 맞지 않는다
            Projectile projectile = pool.Get();
            projectile.Launch(
                new ProjectileLaunchData(
                    Vector2.zero, Vector2.right, speed: 10f, damage: 5,
                    ProjectileTeam.Player, "player", lifetimeSeconds: 3f,
                    pierceCount: 1),
                pool, sink);

            for (int i = 0; i < 120 && pool.ActiveCount > 0; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.That(sink.HitCount, Is.EqualTo(2), "관통 1 탄환은 정확히 두 대상을 타격해야 한다");
            Assert.That(firstState.CurrentHealth, Is.EqualTo(25), "첫 대상은 관통 시에도 피해를 받아야 한다");
            Assert.That(secondState.CurrentHealth, Is.EqualTo(25), "관통한 탄환은 다음 대상에게도 피해를 준다");
            Assert.That(thirdState.CurrentHealth, Is.EqualTo(30), "관통 예산 소진 후에는 더 타격하지 않는다");
            Assert.That(pool.ActiveCount, Is.Zero, "관통 예산이 소진된 탄환은 풀로 반환되어야 한다");
        }

        [UnityTest]
        public IEnumerator NonPiercingProjectile_KeepsExistingSingleHitBehavior()
        {
            ProjectilePool pool = CreatePool();
            var sink = new ResolvingHitSink();
            var firstState = new EnemyState("e1", 30);
            var secondState = new EnemyState("e2", 30);
            CreateCombatant("e1", firstState, ProjectileTeam.Enemy, new Vector2(2f, 0f));
            CreateCombatant("e2", secondState, ProjectileTeam.Enemy, new Vector2(4f, 0f));

            Launch(pool, sink, Vector2.zero, Vector2.right, ProjectileTeam.Player, damage: 5);

            for (int i = 0; i < 120 && pool.ActiveCount > 0; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.That(sink.HitCount, Is.EqualTo(1), "관통 0 탄환은 첫 명중에서 소멸해야 한다 (기존 동작)");
            Assert.That(secondState.CurrentHealth, Is.EqualTo(30));
        }

        [UnityTest]
        public IEnumerator Projectile_StoppedBySolidWall()
        {
            ProjectilePool pool = CreatePool();
            var sink = new ResolvingHitSink();
            var wall = new GameObject("Wall");
            _spawned.Add(wall);
            wall.transform.position = new Vector2(2f, 0f);
            wall.AddComponent<BoxCollider2D>().size = new Vector2(1f, 4f);   // 솔리드(비트리거), Binder 없음

            Launch(pool, sink, Vector2.zero, Vector2.right, ProjectileTeam.Player, damage: 5, lifetime: 3f);

            for (int i = 0; i < 60 && pool.ActiveCount > 0; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.That(pool.ActiveCount, Is.Zero, "벽(솔리드 콜라이더)에 막힌 탄환은 풀로 반환되어야 한다");
            Assert.That(sink.HitCount, Is.Zero, "벽 충돌은 피해 요청을 만들지 않는다");
        }

        [UnityTest]
        public IEnumerator Projectile_ReturnsToPool_AfterLifetime()
        {
            ProjectilePool pool = CreatePool();
            var sink = new ResolvingHitSink();

            Launch(pool, sink, Vector2.zero, Vector2.up, ProjectileTeam.Player, damage: 5, lifetime: 0.1f);
            Assert.That(pool.ActiveCount, Is.EqualTo(1));

            for (int i = 0; i < 20 && pool.ActiveCount > 0; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.That(pool.ActiveCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator Projectile_ReturnsToPool_AfterMaxTravelDistance()
        {
            ProjectilePool pool = CreatePool();
            var sink = new ResolvingHitSink();

            // 최대 비행 거리(기본 60유닛) 초과 시 반환 — 속도 40 × 2초 = 80유닛 비행 시도
            Launch(pool, sink, Vector2.zero, Vector2.up, ProjectileTeam.Player,
                damage: 5, speed: 40f, lifetime: 10f);

            for (int i = 0; i < 120 && pool.ActiveCount > 0; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.That(pool.ActiveCount, Is.Zero, "발사 지점에서 최대 비행 거리를 초과한 탄환은 반환되어야 한다");
        }
    }
}
