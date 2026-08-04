using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using Game.ActionMode;
using Game.Core.Runtime;
using Game.Enemies;
using Game.GameFlow;
using Game.GameFlow.ProceduralLevel;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Room 스폰 구조 검증: 스폰 지점이 있는 방은 클리어 상태로 시작하지 않고,
    /// Activate 시 소환된 적이 미리 배치된 적과 동일한 상태 생성·바인딩 흐름을 거친다.
    /// EditMode에서는 Awake가 자동 호출되지 않으므로 리플렉션으로 직접 호출한다.
    /// </summary>
    public sealed class RoomSpawnPointTests
    {
        private readonly List<Object> _cleanup = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _cleanup.Count; i++)
            {
                if (_cleanup[i] != null)
                {
                    Object.DestroyImmediate(_cleanup[i]);
                }
            }

            _cleanup.Clear();
        }

        [Test]
        public void Awake_SpawnPointOnlyRoom_DoesNotStartCleared()
        {
            EnemyController prefab = CreateEnemyPrefabObject(CreateEnemyData("spawn-only"));
            EnemySpawnPoint spawnPoint = CreateSpawnPoint(Vector2.zero, prefab);
            Room room = CreateRoom(enemies: null, spawnPoints: new[] { spawnPoint });

            InvokeAwake(room);

            Assert.That(room.IsCleared, Is.False,
                "스폰 지점이 있는 방은 _enemies가 비어 있어도 클리어 상태로 시작하면 안 된다");
        }

        [Test]
        public void Awake_NoEnemiesAndNoSpawnPoints_StartsCleared()
        {
            Room room = CreateRoom(enemies: null, spawnPoints: null);

            InvokeAwake(room);

            Assert.That(room.IsCleared, Is.True, "적도 스폰 지점도 없는 방은 시작부터 클리어 상태다");
        }

        [Test]
        public void Activate_MixedRoom_SpawnsAndBindsAllEnemies()
        {
            EnemyController preplaced = CreateSceneEnemy(CreateEnemyData("preplaced"), new Vector2(3f, 0f));
            EnemyController prefab = CreateEnemyPrefabObject(CreateEnemyData("spawned"));
            EnemySpawnPoint spawnPoint = CreateSpawnPoint(new Vector2(5f, 2f), prefab);
            Room room = CreateRoom(new[] { preplaced }, new[] { spawnPoint });
            Transform player = CreatePlayerTransform();

            IReadOnlyList<EnemyState> states =
                room.Activate(player, enemyProjectilePool: null, hitSink: null);

            Assert.That(states, Has.Count.EqualTo(2), "미리 배치 1 + 스폰 1 = 상태 2개");
            Assert.That(room.Enemies, Has.Count.EqualTo(2), "Enemies는 소환된 적을 포함해야 한다");
            Assert.That(room.Enemies[0], Is.SameAs(preplaced));

            EnemyController spawned = room.Enemies[1];
            Assert.That(spawned, Is.Not.SameAs(prefab), "프리팹 원본이 아닌 복제 인스턴스가 소환된다");
            Assert.That(spawned.transform.parent, Is.SameAs(room.transform), "소환된 적은 방 아래에 부모 지정된다");
            Assert.That(spawned.gameObject.activeSelf, Is.True, "비활성 프리팹이라도 소환 시 활성화된다");
            Assert.That((Vector2)spawned.transform.position, Is.EqualTo(new Vector2(5f, 2f)),
                "소환 위치는 스폰 지점 위치를 따른다");
            Assert.That(spawned.State, Is.SameAs(states[1]), "소환된 적도 Initialize로 상태가 연결된다");

            Assert.That(spawned.TryGetComponent(out CombatantBinder binder), Is.True);
            Assert.That(binder.State, Is.SameAs(states[1]), "소환된 적도 CombatantBinder.Bind를 거친다");
            Assert.That(binder.Team, Is.EqualTo(ProjectileTeam.Enemy));
            Assert.That(binder.CombatantId, Does.Contain("spawned"));
        }

        [Test]
        public void Activate_SpawnPointWithoutPrefab_IsSkipped()
        {
            EnemyController prefab = CreateEnemyPrefabObject(CreateEnemyData("valid"));
            EnemySpawnPoint validPoint = CreateSpawnPoint(Vector2.zero, prefab);
            EnemySpawnPoint emptyPoint = CreateSpawnPoint(Vector2.one, enemyPrefab: null);
            Room room = CreateRoom(enemies: null, spawnPoints: new[] { emptyPoint, validPoint });
            Transform player = CreatePlayerTransform();

            LogAssert.Expect(LogType.Error, new Regex("적 프리팹 미설정"));
            IReadOnlyList<EnemyState> states =
                room.Activate(player, enemyProjectilePool: null, hitSink: null);

            Assert.That(states, Has.Count.EqualTo(1), "프리팹 없는 스폰 지점은 건너뛰고 나머지는 소환한다");
            Assert.That(room.Enemies, Has.Count.EqualTo(1));
        }

        [Test]
        public void ProceduralCombat_SpawnsInitialAndOneReinforcementWave()
        {
            EnemyController initialPrefab = CreateEnemyPrefabObject(CreateEnemyData("initial"));
            EnemyController reinforcementPrefab = CreateEnemyPrefabObject(CreateEnemyData("reinforcement"));
            Room room = CreateRoom(enemies: null, spawnPoints: null);
            Transform player = CreatePlayerTransform();
            room.ConfigureProceduralCombat(
                new[] { initialPrefab },
                new[] { reinforcementPrefab },
                isBossRoom: false);

            InvokeAwake(room);
            IReadOnlyList<EnemyState> initial =
                room.Activate(player, enemyProjectilePool: null, hitSink: null);
            IReadOnlyList<EnemyState> reinforcement =
                room.ActivateReinforcements(player, enemyProjectilePool: null, hitSink: null);

            Assert.That(room.IsCleared, Is.False);
            Assert.That(initial, Has.Count.EqualTo(1));
            Assert.That(reinforcement, Has.Count.EqualTo(1));
            Assert.That(room.ActivateReinforcements(player, null, null), Is.Empty);
        }

        [Test]
        public void ProceduralCombat_UsesInjectedInitialAndReinforcementAnchors()
        {
            EnemyController initialPrefab = CreateEnemyPrefabObject(CreateEnemyData("anchored-initial"));
            EnemyController reinforcementPrefab = CreateEnemyPrefabObject(CreateEnemyData("anchored-reinforcement"));
            Room room = CreateRoom(enemies: null, spawnPoints: null);
            room.transform.position = new Vector3(10f, 20f, 0f);
            room.ConfigureProceduralCombat(
                new[] { initialPrefab },
                new[] { reinforcementPrefab },
                isBossRoom: false);
            room.ConfigureProceduralSpawnAnchors(
                new[] { new Vector2(-2f, 3f) },
                new[] { new Vector2(4f, -1f) });

            room.Activate(CreatePlayerTransform(), null, null);
            room.ActivateReinforcements(CreatePlayerTransform(), null, null);

            Assert.That((Vector2)room.Enemies[0].transform.position, Is.EqualTo(new Vector2(8f, 23f)));
            Assert.That((Vector2)room.Enemies[1].transform.position, Is.EqualTo(new Vector2(14f, 19f)));
        }

        [Test]
        public void ConfigureProceduralBounds_CoversTheGeneratedRoomShell()
        {
            Room room = CreateRoom(enemies: null, spawnPoints: null);

            room.ConfigureProceduralBounds(new Vector2(17.5f, 13.5f));

            BoxCollider2D trigger = room.GetComponent<BoxCollider2D>();
            Assert.That(trigger.isTrigger, Is.True);
            Assert.That(trigger.size, Is.EqualTo(new Vector2(17.5f, 13.5f)));
        }

        [Test]
        public void CalculateCombatEntryTriggerSize_LeavesTheDoorwayOutsideTheCombatTrigger()
        {
            Vector2 size = ProceduralLevelCoordinator.CalculateCombatEntryTriggerSize(18f, 14f);

            Assert.That(size, Is.EqualTo(new Vector2(13.5f, 9.5f)));
            Assert.That((18f - size.x) * 0.5f, Is.GreaterThan(1.5f),
                "The trigger edge must remain beyond the 3-unit doorway half-width.");
            Assert.That((14f - size.y) * 0.5f, Is.GreaterThan(1.5f));
        }

        [Test]
        public void CalculateCombatEntryTriggerSize_RejectsAShellThatCannotContainTheInset()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                ProceduralLevelCoordinator.CalculateCombatEntryTriggerSize(4f, 14f));
        }

        private EnemyData CreateEnemyData(string id)
        {
            var action = ScriptableObject.CreateInstance<EnemyActionData>();
            action.Id = id + "-action";
            action.IntentType = IntentType.Attack;
            action.DamagePerHit = 3;
            action.HitCount = 1;
            _cleanup.Add(action);

            var data = ScriptableObject.CreateInstance<EnemyData>();
            data.Id = id;
            data.MaxHealth = 30;
            data.ActionList = new[] { action };
            _cleanup.Add(data);
            return data;
        }

        /// <summary>프리팹 역할의 비활성 원본 — Spawn이 복제 후 활성화해야 한다.</summary>
        private EnemyController CreateEnemyPrefabObject(EnemyData data)
        {
            EnemyController controller = CreateSceneEnemy(data, Vector2.zero);
            controller.gameObject.SetActive(false);
            return controller;
        }

        private EnemyController CreateSceneEnemy(EnemyData data, Vector2 position)
        {
            var go = new GameObject("Enemy_" + data.Id);
            go.transform.position = position;
            var controller = go.AddComponent<EnemyController>();
            go.AddComponent<CombatantBinder>();
            SetPrivateField(controller, "_data", data);
            _cleanup.Add(go);
            return controller;
        }

        private EnemySpawnPoint CreateSpawnPoint(Vector2 position, EnemyController enemyPrefab)
        {
            var go = new GameObject("SpawnPoint");
            go.transform.position = position;
            var spawnPoint = go.AddComponent<EnemySpawnPoint>();
            SetPrivateField(spawnPoint, "_enemyPrefab", enemyPrefab);
            _cleanup.Add(go);
            return spawnPoint;
        }

        private Room CreateRoom(EnemyController[] enemies, EnemySpawnPoint[] spawnPoints)
        {
            var go = new GameObject("Room");
            var room = go.AddComponent<Room>();   // RequireComponent가 BoxCollider2D를 함께 추가한다
            SetPrivateField(room, "_enemies", enemies);
            SetPrivateField(room, "_spawnPoints", spawnPoints);
            _cleanup.Add(go);
            return room;
        }

        private Transform CreatePlayerTransform()
        {
            var go = new GameObject("Player");
            _cleanup.Add(go);
            return go.transform;
        }

        private static void InvokeAwake(Room room)
        {
            typeof(Room)
                .GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(room, null);
        }

        private static void SetPrivateField(Component component, string fieldName, object value)
        {
            FieldInfo field = component.GetType()
                .GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null,
                component.GetType().Name + "에 " + fieldName + " 필드가 없습니다");
            field.SetValue(component, value);
        }
    }
}
