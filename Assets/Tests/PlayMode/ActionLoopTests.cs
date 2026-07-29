using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Game.ActionMode;
using Game.Battle;
using Game.Core.Runtime;
using Game.Infrastructure.Pooling;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    /// <summary>
    /// M2 완료 조건 "이동→조준→발사→적 피격→체력 감소→사망"의 자동화판.
    /// 탄환 충돌 → 히트 싱크 → DamageResolver → 공유 상태 → 승패 판정의 통합 경로를 검증한다.
    /// 실제 입력 장치 시뮬레이션은 M4(TEST-004)에서 다룬다.
    /// </summary>
    public sealed class ActionLoopTests
    {
        private sealed class BattleHitSink : IProjectileHitSink
        {
            private readonly DamageResolver _resolver = new DamageResolver();
            private readonly BattleContext _context;

            public BattleHitSink(BattleContext context)
            {
                _context = context;
            }

            public BattleResult LastResult { get; private set; } = BattleResult.None;

            public void HandleHit(Projectile projectile, CombatantBinder target)
            {
                var request = new DamageRequest(
                    projectile.SourceId,
                    target.CombatantId,
                    projectile.Damage,
                    hitIndex: projectile.HitIndex);
                _resolver.Resolve(request, target.State);
                LastResult = _context.EvaluateBattleResult();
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

        private static IEnumerator FireAndWaitForHit(
            ProjectilePool pool, BattleHitSink sink, Vector2 origin, Vector2 direction,
            ProjectileTeam team, int damage, string sourceId)
        {
            Projectile projectile = pool.Get();
            projectile.Launch(
                new ProjectileLaunchData(origin, direction, 10f, damage, team, sourceId, 3f),
                pool, sink);

            for (int i = 0; i < 60 && pool.ActiveCount > 0; i++)
            {
                yield return new WaitForFixedUpdate();
            }
        }

        [UnityTest]
        public IEnumerator EnemyShot_DamagesPlayer_ThroughSharedState()
        {
            var playerState = new PlayerState();
            var enemyState = new EnemyState("e1", 30);
            var context = new BattleContext(playerState, new List<EnemyState> { enemyState });
            var sink = new BattleHitSink(context);
            ProjectilePool pool = CreatePool();
            CreateCombatant("player", playerState, ProjectileTeam.Player, new Vector2(2f, 0f));

            // 일반 적1 행동: 피해 3 (CONTENT_DATA 5.3).
            yield return FireAndWaitForHit(pool, sink, Vector2.zero, Vector2.right, ProjectileTeam.Enemy, 3, "e1");

            Assert.That(playerState.CurrentHealth, Is.EqualTo(97));
            Assert.That(sink.LastResult, Is.EqualTo(BattleResult.None));
        }

        [UnityTest]
        public IEnumerator InvinciblePlayer_ProjectilePassesThroughWithoutDamage()
        {
            var playerState = new PlayerState();
            var enemyState = new EnemyState("e1", 30);
            var context = new BattleContext(playerState, new List<EnemyState> { enemyState });
            var sink = new BattleHitSink(context);
            ProjectilePool pool = CreatePool();
            CreateCombatant("player", playerState, ProjectileTeam.Player, new Vector2(2f, 0f));

            playerState.IsInvincible = true;   // 대시 무적 (DashPolicy가 설정하는 상태의 재현)
            yield return FireAndWaitForHit(pool, sink, Vector2.zero, Vector2.right, ProjectileTeam.Enemy, 3, "e1");

            Assert.That(playerState.CurrentHealth, Is.EqualTo(100), "무적 중에는 피해 0 (COMBAT_RULES 12.2)");
            Assert.That(pool.ActiveCount, Is.EqualTo(1), "무적 대상은 관통 — 탄환이 소멸하지 않고 계속 비행한다");
        }

        [UnityTest]
        public IEnumerator SixPlayerShots_KillEnemy_AndReachVictory()
        {
            var playerState = new PlayerState();
            var enemyState = new EnemyState("e1", 30);
            var context = new BattleContext(playerState, new List<EnemyState> { enemyState });
            var sink = new BattleHitSink(context);
            ProjectilePool pool = CreatePool();
            CreateCombatant("e1", enemyState, ProjectileTeam.Enemy, new Vector2(2f, 0f));

            int diedCount = 0;
            enemyState.OnDied += () => diedCount++;

            for (int shot = 0; shot < 6; shot++)   // 기본 총기 피해 5 × 6발 = 30
            {
                yield return FireAndWaitForHit(pool, sink, Vector2.zero, Vector2.right, ProjectileTeam.Player, 5, "player");
            }

            Assert.That(enemyState.IsDead, Is.True);
            Assert.That(enemyState.CurrentHealth, Is.Zero);
            Assert.That(diedCount, Is.EqualTo(1), "사망 이벤트는 정확히 1회");
            Assert.That(sink.LastResult, Is.EqualTo(BattleResult.Victory));
        }

        [UnityTest]
        public IEnumerator TerminalSimulationLatch_RemainsActiveForTenFrames()
        {
            var battleObject = new GameObject("TerminalLatchBattle");
            _spawned.Add(battleObject);
            ActionBattleController battle =
                battleObject.AddComponent<ActionBattleController>();
            battle.enabled = false;
            ProjectilePool playerPool = CreatePool();
            ProjectilePool enemyPool = CreatePool();
            Assert.That(playerPool.Get(), Is.Not.Null);
            Assert.That(enemyPool.Get(), Is.Not.Null);
            typeof(ActionBattleController)
                .GetField(
                    "_playerProjectilePool",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(battle, playerPool);
            typeof(ActionBattleController)
                .GetField(
                    "_enemyProjectilePool",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(battle, enemyPool);

            battle.LatchTerminalSimulation();
            battle.LatchTerminalSimulation();

            Assert.That(battle.IsTerminalSimulationLatched, Is.True);
            Assert.That(playerPool.ActiveCount, Is.Zero);
            Assert.That(enemyPool.ActiveCount, Is.Zero);
            for (int frame = 0; frame < 10; frame++)
            {
                yield return null;
                Assert.That(
                    battle.IsTerminalSimulationLatched,
                    Is.True,
                    $"Terminal simulation resumed on frame {frame + 1}.");
                Assert.That(playerPool.ActiveCount, Is.Zero);
                Assert.That(enemyPool.ActiveCount, Is.Zero);
            }
        }

        [UnityTest]
        public IEnumerator TerminalSimulationLatch_CanPreserveProjectilesForNaturalExpiry()
        {
            var battleObject = new GameObject("NaturalExpiryTerminalLatchBattle");
            _spawned.Add(battleObject);
            ActionBattleController battle =
                battleObject.AddComponent<ActionBattleController>();
            battle.enabled = false;
            ProjectilePool playerPool = CreatePool();
            ProjectilePool enemyPool = CreatePool();
            Projectile playerProjectile = playerPool.Get();
            Projectile enemyProjectile = enemyPool.Get();
            Assert.That(playerProjectile, Is.Not.Null);
            Assert.That(enemyProjectile, Is.Not.Null);
            playerProjectile.Launch(
                new ProjectileLaunchData(
                    Vector2.zero,
                    Vector2.right,
                    speed: 1f,
                    damage: 1,
                    ProjectileTeam.Player,
                    "player",
                    lifetimeSeconds: 5f),
                playerPool,
                hitSink: null);
            enemyProjectile.Launch(
                new ProjectileLaunchData(
                    Vector2.zero,
                    Vector2.left,
                    speed: 1f,
                    damage: 1,
                    ProjectileTeam.Enemy,
                    "enemy",
                    lifetimeSeconds: 5f),
                enemyPool,
                hitSink: null);
            typeof(ActionBattleController)
                .GetField(
                    "_playerProjectilePool",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(battle, playerPool);
            typeof(ActionBattleController)
                .GetField(
                    "_enemyProjectilePool",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(battle, enemyPool);

            battle.LatchTerminalSimulation(releaseProjectiles: false);
            battle.LatchTerminalSimulation();

            Assert.That(battle.IsTerminalSimulationLatched, Is.True);
            Assert.That(playerPool.ActiveCount, Is.EqualTo(1));
            Assert.That(enemyPool.ActiveCount, Is.EqualTo(1));
            yield return null;
            Assert.That(playerPool.ActiveCount, Is.EqualTo(1));
            Assert.That(enemyPool.ActiveCount, Is.EqualTo(1));
        }
    }
}
