using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Game.Enemies;
using Game.GameFlow;
using Game.GameFlow.ProceduralLevel;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Tests.EditMode
{
    public sealed class NormalEnemyEncounterCatalogTests
    {
        private const BindingFlags PrivateInstance =
            BindingFlags.Instance | BindingFlags.NonPublic;

        private readonly List<Object> _cleanup = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int index = _cleanup.Count - 1; index >= 0; index--)
            {
                if (_cleanup[index] != null)
                {
                    Object.DestroyImmediate(_cleanup[index]);
                }
            }

            _cleanup.Clear();
        }

        [Test]
        public void TryBuildRuntimeData_ValidCatalog_BuildsDeterministicNormalProfilesAndPrefabMap()
        {
            EnemyController earlyStationary = CreateEnemyPrefab(
                "early-stationary",
                MovePatternType.Stationary,
                canFireProjectile: true);
            EnemyController earlyMobile = CreateEnemyPrefab(
                "early-mobile",
                MovePatternType.Chase,
                canFireProjectile: false);
            EnemyController mid = CreateEnemyPrefab(
                "mid-enemy",
                MovePatternType.Territory,
                canFireProjectile: true);
            EnemyController late = CreateEnemyPrefab(
                "late-enemy",
                MovePatternType.WanderChase,
                canFireProjectile: false);
            EnemyController boss = CreateEnemyPrefab(
                "boss-enemy",
                MovePatternType.Stationary,
                canFireProjectile: true);
            NormalEnemyEncounterCatalog catalog = CreateCatalog(
                new[] { earlyStationary, earlyMobile },
                new[] { mid },
                new[] { late },
                boss);

            bool succeeded = catalog.TryBuildRuntimeData(
                out IReadOnlyList<EnemyCompositionProfile> profiles,
                out IReadOnlyDictionary<string, EnemyController> prefabById,
                out string error);

            Assert.That(succeeded, Is.True, error);
            Assert.That(error, Is.Null);
            Assert.That(catalog.BossPrefab, Is.SameAs(boss));
            Assert.That(profiles, Has.Count.EqualTo(4));
            AssertProfile(profiles[0], "early-stationary", NormalEnemyEncounterBand.Early, true, true);
            AssertProfile(profiles[1], "early-mobile", NormalEnemyEncounterBand.Early, false, false);
            AssertProfile(profiles[2], "mid-enemy", NormalEnemyEncounterBand.Mid, false, true);
            AssertProfile(profiles[3], "late-enemy", NormalEnemyEncounterBand.Late, false, false);

            Assert.That(prefabById, Has.Count.EqualTo(4));
            Assert.That(prefabById["early-stationary"], Is.SameAs(earlyStationary));
            Assert.That(prefabById["early-mobile"], Is.SameAs(earlyMobile));
            Assert.That(prefabById["mid-enemy"], Is.SameAs(mid));
            Assert.That(prefabById["late-enemy"], Is.SameAs(late));
            Assert.That(prefabById.ContainsKey("boss-enemy"), Is.False,
                "Boss must not participate in normal encounter composition or materialization maps.");

            Assert.That(catalog.TryBuildRuntimeData(
                out IReadOnlyList<EnemyCompositionProfile> repeatedProfiles,
                out IReadOnlyDictionary<string, EnemyController> repeatedMap,
                out string repeatedError), Is.True, repeatedError);
            Assert.That(ProfileIds(repeatedProfiles), Is.EqualTo(ProfileIds(profiles)));
            Assert.That(MapIds(repeatedMap), Is.EqualTo(MapIds(prefabById)));
        }

        [TestCaseSource(nameof(InvalidNormalCatalogCases))]
        public void TryBuildRuntimeData_InvalidNormalCatalog_FailsClosed(string caseName)
        {
            NormalEnemyEncounterCatalog catalog = CreateValidCatalog();
            ApplyInvalidNormalCase(catalog, caseName);

            bool succeeded = catalog.TryBuildRuntimeData(
                out IReadOnlyList<EnemyCompositionProfile> profiles,
                out IReadOnlyDictionary<string, EnemyController> prefabById,
                out string error);

            Assert.That(succeeded, Is.False);
            Assert.That(profiles, Is.Null);
            Assert.That(prefabById, Is.Null);
            Assert.That(error, Is.Not.Null.And.Not.Empty);
        }

        [TestCaseSource(nameof(InvalidBossCases))]
        public void TryBuildRuntimeData_InvalidBoss_FailsClosed(string caseName)
        {
            NormalEnemyEncounterCatalog catalog = CreateValidCatalog();
            ApplyInvalidBossCase(catalog, caseName);

            bool succeeded = catalog.TryBuildRuntimeData(
                out IReadOnlyList<EnemyCompositionProfile> profiles,
                out IReadOnlyDictionary<string, EnemyController> prefabById,
                out string error);

            Assert.That(succeeded, Is.False);
            Assert.That(profiles, Is.Null);
            Assert.That(prefabById, Is.Null);
            Assert.That(error, Is.Not.Null.And.Not.Empty);
        }

        private static IEnumerable InvalidNormalCatalogCases()
        {
            yield return new TestCaseData("null-band").SetName("NullBand");
            yield return new TestCaseData("empty-band").SetName("EmptyBand");
            yield return new TestCaseData("null-prefab").SetName("NullPrefab");
            yield return new TestCaseData("missing-enemy-data").SetName("MissingEnemyData");
            yield return new TestCaseData("empty-id").SetName("EmptyStableId");
            yield return new TestCaseData("null-action-list").SetName("NullActionList");
            yield return new TestCaseData("empty-action-list").SetName("EmptyActionList");
            yield return new TestCaseData("null-action-element").SetName("NullActionElement");
            yield return new TestCaseData("duplicate-across-bands").SetName("DuplicateIdAcrossBands");
        }

        private static IEnumerable InvalidBossCases()
        {
            yield return new TestCaseData("missing-boss").SetName("MissingBossPrefab");
            yield return new TestCaseData("missing-enemy-data").SetName("BossMissingEnemyData");
            yield return new TestCaseData("empty-id").SetName("BossEmptyStableId");
            yield return new TestCaseData("null-action-list").SetName("BossNullActionList");
            yield return new TestCaseData("empty-action-list").SetName("BossEmptyActionList");
            yield return new TestCaseData("null-action-element").SetName("BossNullActionElement");
        }

        private NormalEnemyEncounterCatalog CreateValidCatalog()
        {
            return CreateCatalog(
                new[] { CreateEnemyPrefab("early") },
                new[] { CreateEnemyPrefab("mid") },
                new[] { CreateEnemyPrefab("late") },
                CreateEnemyPrefab("boss"));
        }

        private NormalEnemyEncounterCatalog CreateCatalog(
            EnemyController[] early,
            EnemyController[] mid,
            EnemyController[] late,
            EnemyController boss)
        {
            var catalog = ScriptableObject.CreateInstance<NormalEnemyEncounterCatalog>();
            _cleanup.Add(catalog);
            SetPrivateField(catalog, "_earlyEnemyPrefabs", early);
            SetPrivateField(catalog, "_midEnemyPrefabs", mid);
            SetPrivateField(catalog, "_lateEnemyPrefabs", late);
            SetPrivateField(catalog, "_bossEnemyPrefab", boss);
            return catalog;
        }

        private EnemyController CreateEnemyPrefab(
            string id,
            MovePatternType movePattern = MovePatternType.Stationary,
            bool canFireProjectile = false)
        {
            EnemyData data = CreateEnemyData(id, movePattern, canFireProjectile);
            var gameObject = new GameObject(id + "-prefab");
            _cleanup.Add(gameObject);
            EnemyController controller = gameObject.AddComponent<EnemyController>();
            SetPrivateField(controller, "_data", data);
            return controller;
        }

        private EnemyData CreateEnemyData(
            string id,
            MovePatternType movePattern = MovePatternType.Stationary,
            bool canFireProjectile = false)
        {
            var action = ScriptableObject.CreateInstance<EnemyActionData>();
            action.Id = id + "-action";
            if (canFireProjectile)
            {
                action.BulletPattern = ScriptableObject.CreateInstance<BulletPatternData>();
                action.BulletPattern.Id = id + "-pattern";
                _cleanup.Add(action.BulletPattern);
            }
            _cleanup.Add(action);

            var data = ScriptableObject.CreateInstance<EnemyData>();
            data.Id = id;
            data.MovePattern = movePattern;
            data.ActionList = new[] { action };
            _cleanup.Add(data);
            return data;
        }

        private void ApplyInvalidNormalCase(NormalEnemyEncounterCatalog catalog, string caseName)
        {
            switch (caseName)
            {
                case "null-band":
                    SetPrivateField(catalog, "_earlyEnemyPrefabs", (EnemyController[])null);
                    break;
                case "empty-band":
                    SetPrivateField(catalog, "_midEnemyPrefabs", Array.Empty<EnemyController>());
                    break;
                case "null-prefab":
                    SetPrivateField(catalog, "_lateEnemyPrefabs", new EnemyController[] { null });
                    break;
                case "missing-enemy-data":
                    SetPrivateField(catalog, "_earlyEnemyPrefabs", new[] { CreateEnemyPrefabWithoutData() });
                    break;
                case "empty-id":
                    SetFirstNormalData(catalog, data => data.Id = "   ");
                    break;
                case "null-action-list":
                    SetFirstNormalData(catalog, data => data.ActionList = null);
                    break;
                case "empty-action-list":
                    SetFirstNormalData(catalog, data => data.ActionList = Array.Empty<EnemyActionData>());
                    break;
                case "null-action-element":
                    SetFirstNormalData(catalog, data => data.ActionList = new EnemyActionData[] { null });
                    break;
                case "duplicate-across-bands":
                    EnemyController early = GetPrivateField<EnemyController[]>(catalog, "_earlyEnemyPrefabs")[0];
                    GetPrivateField<EnemyController[]>(catalog, "_lateEnemyPrefabs")[0].Data.Id = early.Data.Id;
                    break;
                default:
                    Assert.Fail("Unknown invalid normal catalog case: " + caseName);
                    break;
            }
        }

        private void ApplyInvalidBossCase(NormalEnemyEncounterCatalog catalog, string caseName)
        {
            if (caseName == "missing-boss")
            {
                SetPrivateField(catalog, "_bossEnemyPrefab", (EnemyController)null);
                return;
            }

            if (caseName == "missing-enemy-data")
            {
                SetPrivateField(catalog, "_bossEnemyPrefab", CreateEnemyPrefabWithoutData());
                return;
            }

            EnemyData bossData = GetPrivateField<EnemyController>(catalog, "_bossEnemyPrefab").Data;
            switch (caseName)
            {
                case "empty-id":
                    bossData.Id = string.Empty;
                    break;
                case "null-action-list":
                    bossData.ActionList = null;
                    break;
                case "empty-action-list":
                    bossData.ActionList = Array.Empty<EnemyActionData>();
                    break;
                case "null-action-element":
                    bossData.ActionList = new EnemyActionData[] { null };
                    break;
                default:
                    Assert.Fail("Unknown invalid boss case: " + caseName);
                    break;
            }
        }

        private EnemyController CreateEnemyPrefabWithoutData()
        {
            var gameObject = new GameObject("enemy-without-data");
            _cleanup.Add(gameObject);
            return gameObject.AddComponent<EnemyController>();
        }

        private static void SetFirstNormalData(
            NormalEnemyEncounterCatalog catalog,
            Action<EnemyData> mutate)
        {
            EnemyController enemy = GetPrivateField<EnemyController[]>(
                catalog,
                "_earlyEnemyPrefabs")[0];
            mutate(enemy.Data);
        }

        private static void AssertProfile(
            EnemyCompositionProfile profile,
            string id,
            NormalEnemyEncounterBand band,
            bool isStationary,
            bool canFireProjectile)
        {
            Assert.That(profile.Id, Is.EqualTo(id));
            Assert.That(profile.Band, Is.EqualTo(band));
            Assert.That(profile.IsStationary, Is.EqualTo(isStationary));
            Assert.That(profile.CanFireProjectile, Is.EqualTo(canFireProjectile));
        }

        private static string[] ProfileIds(IReadOnlyList<EnemyCompositionProfile> profiles)
        {
            var ids = new string[profiles.Count];
            for (int index = 0; index < profiles.Count; index++)
            {
                ids[index] = profiles[index].Id;
            }

            return ids;
        }

        private static string[] MapIds(IReadOnlyDictionary<string, EnemyController> prefabById)
        {
            var ids = new List<string>(prefabById.Keys);
            return ids.ToArray();
        }

        private static void SetPrivateField<T>(object target, string fieldName, T value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, PrivateInstance);
            Assert.That(field, Is.Not.Null, $"Expected serialized field '{fieldName}'.");
            field.SetValue(target, value);
        }

        private static T GetPrivateField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(fieldName, PrivateInstance);
            Assert.That(field, Is.Not.Null, $"Expected serialized field '{fieldName}'.");
            return (T)field.GetValue(target);
        }
    }
}
