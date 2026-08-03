using System;
using System.Collections.Generic;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// 일반 적 11종의 카드 모드 전용 고정 순환을 생성하고 EnemyData에 연결한다.
    /// 액션 모드 ActionList와 탄막 데이터는 이 빌더의 소유 범위가 아니다.
    /// </summary>
    public static class NormalEnemyCardPatternContentBuilder
    {
        private const string EnemyFolder = "Assets/ScriptableObjects/Enemies";
        private const string PatternFolder =
            "Assets/ScriptableObjects/EnemyCardPatterns";

        [MenuItem("Game/Setup/14. Build Normal Enemy Card Patterns", false, 1014)]
        public static void Build()
        {
            IReadOnlyList<EnemyData> enemies = EnsureContent();
            AssetDatabase.SaveAssets();
            Debug.Log(
                $"[NormalEnemyCardPatternContentBuilder] " +
                $"일반 적 카드 패턴 {enemies.Count}개 생성 및 연결 완료.");
        }

        internal static IReadOnlyList<EnemyData> EnsureContent()
        {
            PatternDefinition[] definitions = CreateDefinitions();
            ValidateDefinitions(definitions);

            // 누락된 EnemyData가 있으면 어떤 콘텐츠도 변경하기 전에 중단한다.
            var enemies = new EnemyData[definitions.Length];
            for (int index = 0; index < definitions.Length; index++)
            {
                PatternDefinition definition = definitions[index];
                enemies[index] = AssetDatabase.LoadAssetAtPath<EnemyData>(
                    definition.EnemyAssetPath);
                if (enemies[index] == null)
                {
                    throw new InvalidOperationException(
                        "Missing normal enemy asset: " + definition.EnemyAssetPath);
                }
            }

            EnsureFolder(PatternFolder);

            var patterns = new EnemyCardPatternData[definitions.Length];
            for (int index = 0; index < definitions.Length; index++)
            {
                PatternDefinition definition = definitions[index];
                EnemyCardPatternData pattern = LoadOrCreatePattern(
                    definition.PatternAssetPath);
                if (!PatternEquals(pattern, definition))
                {
                    pattern.Id = definition.PatternId;
                    pattern.Steps = CloneSteps(definition.Steps);
                    EditorUtility.SetDirty(pattern);
                }

                EnemyCardPatternValidator.EnsureValid(pattern);
                patterns[index] = pattern;
            }

            for (int index = 0; index < definitions.Length; index++)
            {
                PatternDefinition definition = definitions[index];
                EnemyData enemy = enemies[index];
                bool changed = false;

                if (enemy.CardPattern != patterns[index])
                {
                    enemy.CardPattern = patterns[index];
                    changed = true;
                }

                // 승인 범위상 기존 HP를 바꾸는 적은 이 세 종류뿐이다.
                if (definition.UpdatedHealth.HasValue
                    && enemy.MaxHealth != definition.UpdatedHealth.Value)
                {
                    enemy.MaxHealth = definition.UpdatedHealth.Value;
                    changed = true;
                }

                if (changed)
                {
                    EditorUtility.SetDirty(enemy);
                }
            }

            return enemies;
        }

        private static PatternDefinition[] CreateDefinitions()
        {
            return new[]
            {
                Define(
                    "Enemy_Normal1.asset",
                    "EnemyCardPattern_Normal1.asset",
                    "card-pattern.enemy-normal-1",
                    null,
                    Attack("normal.light-shot", 4, 1),
                    Attack("normal.heavy-shot", 7, 1)),
                Define(
                    "Enemy_Chaser1.asset",
                    "EnemyCardPattern_Chaser1.asset",
                    "card-pattern.enemy-chaser-1",
                    null,
                    Attack("chaser.double-shot", 2, 2),
                    Attack("chaser.aimed-shot", 4, 1),
                    Attack("chaser.pursuit-burst", 2, 3)),
                Define(
                    "Enemy_Territory1.asset",
                    "EnemyCardPattern_Territory1.asset",
                    "card-pattern.enemy-territory-1",
                    null,
                    Prepare("territory.prepare"),
                    Attack("territory.crossfire", 2, 2),
                    Attack("territory.enclosing-fire", 3, 2)),
                Define(
                    "Enemy_Sentinel1.asset",
                    "EnemyCardPattern_Sentinel1.asset",
                    "card-pattern.enemy-sentinel-1",
                    null,
                    Block("sentinel.guard", 5, 1),
                    Attack("sentinel.counter-volley", 4, 2)),
                Define(
                    "Enemy_Wisp1.asset",
                    "EnemyCardPattern_Wisp1.asset",
                    "card-pattern.enemy-wisp-1",
                    35,
                    Status("wisp.kindling", StatusEffects.BurnId, 2),
                    Attack("wisp.flame-volley", 3, 2),
                    AttackThenStatus(
                        "wisp.igniting-shot",
                        4,
                        1,
                        StatusEffects.BurnId,
                        1)),
                Define(
                    "Enemy_BronzeColossus.asset",
                    "EnemyCardPattern_BronzeColossus.asset",
                    "card-pattern.enemy-colossus",
                    null,
                    Prepare("colossus.prepare"),
                    Attack("colossus.opening-barrage", 4, 2),
                    Attack("colossus.heavy-barrage", 3, 3),
                    Attack("colossus.full-barrage", 3, 4)),
                Define(
                    "Enemy_StoneTortoise.asset",
                    "EnemyCardPattern_StoneTortoise.asset",
                    "card-pattern.enemy-tortoise",
                    null,
                    Block("tortoise.guard-a", 7, 1),
                    Attack("tortoise.ripple-a", 4, 2),
                    Block("tortoise.guard-b", 7, 1),
                    Attack("tortoise.ripple-b", 4, 3)),
                Define(
                    "Enemy_CursedAcolyte.asset",
                    "EnemyCardPattern_CursedAcolyte.asset",
                    "card-pattern.enemy-acolyte",
                    null,
                    Attack("acolyte.aimed-shot-a", 3, 1),
                    Attack("acolyte.aimed-shot-b", 3, 1),
                    Attack("acolyte.cursed-burst", 2, 3)),
                Define(
                    "Enemy_BarrierMonk.asset",
                    "EnemyCardPattern_BarrierMonk.asset",
                    "card-pattern.enemy-monk",
                    60,
                    Block("monk.ward", 5, 2, 12),
                    Block("monk.greater-ward", 7, 2, 12)),
                Define(
                    "Enemy_ChillCenser.asset",
                    "EnemyCardPattern_ChillCenser.asset",
                    "card-pattern.enemy-censer",
                    40,
                    Status("censer.chill", StatusEffects.SlowId, 1),
                    Attack("censer.cold-shot", 4, 1),
                    AttackThenStatus(
                        "censer.freezing-shot",
                        4,
                        1,
                        StatusEffects.SlowId,
                        1)),
                Define(
                    "Enemy_BallistaStatue.asset",
                    "EnemyCardPattern_BallistaStatue.asset",
                    "card-pattern.enemy-ballista",
                    null,
                    Prepare("ballista.aim"),
                    Attack("ballista.snipe", 14, 1))
            };
        }

        private static PatternDefinition Define(
            string enemyFileName,
            string patternFileName,
            string patternId,
            int? updatedHealth,
            params EnemyCardPatternStepData[] steps)
        {
            return new PatternDefinition(
                EnemyFolder + "/" + enemyFileName,
                PatternFolder + "/" + patternFileName,
                patternId,
                updatedHealth,
                steps);
        }

        private static EnemyCardPatternStepData Attack(
            string id,
            int damagePerHit,
            int hitCount)
        {
            return new EnemyCardPatternStepData
            {
                Id = id,
                ActionType = EnemyCardActionType.Attack,
                DamagePerHit = damagePerHit,
                HitCount = hitCount
            };
        }

        private static EnemyCardPatternStepData Block(
            string id,
            int amount,
            int lifetimeUnits,
            int cap = 0)
        {
            return new EnemyCardPatternStepData
            {
                Id = id,
                ActionType = EnemyCardActionType.Block,
                BlockAmount = amount,
                BlockLifetimeUnits = lifetimeUnits,
                BlockCap = cap
            };
        }

        private static EnemyCardPatternStepData Prepare(string id)
        {
            return new EnemyCardPatternStepData
            {
                Id = id,
                ActionType = EnemyCardActionType.Prepare
            };
        }

        private static EnemyCardPatternStepData Status(
            string id,
            string statusEffectId,
            int amount)
        {
            return new EnemyCardPatternStepData
            {
                Id = id,
                ActionType = EnemyCardActionType.ApplyStatus,
                StatusEffectId = statusEffectId,
                StatusAmount = amount
            };
        }

        private static EnemyCardPatternStepData AttackThenStatus(
            string id,
            int damagePerHit,
            int hitCount,
            string statusEffectId,
            int amount)
        {
            return new EnemyCardPatternStepData
            {
                Id = id,
                ActionType = EnemyCardActionType.AttackThenStatus,
                DamagePerHit = damagePerHit,
                HitCount = hitCount,
                StatusEffectId = statusEffectId,
                StatusAmount = amount
            };
        }

        private static void ValidateDefinitions(
            IReadOnlyList<PatternDefinition> definitions)
        {
            var enemyPaths = new HashSet<string>(StringComparer.Ordinal);
            var patternPaths = new HashSet<string>(StringComparer.Ordinal);
            var patternIds = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < definitions.Count; index++)
            {
                PatternDefinition definition = definitions[index];
                if (!enemyPaths.Add(definition.EnemyAssetPath)
                    || !patternPaths.Add(definition.PatternAssetPath)
                    || !patternIds.Add(definition.PatternId))
                {
                    throw new InvalidOperationException(
                        "Normal enemy card pattern definitions must be unique.");
                }

                EnemyCardPatternData transient =
                    ScriptableObject.CreateInstance<EnemyCardPatternData>();
                try
                {
                    transient.Id = definition.PatternId;
                    transient.Steps = CloneSteps(definition.Steps);
                    EnemyCardPatternValidator.EnsureValid(transient);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(transient);
                }
            }
        }

        private static EnemyCardPatternData LoadOrCreatePattern(string path)
        {
            EnemyCardPatternData pattern =
                AssetDatabase.LoadAssetAtPath<EnemyCardPatternData>(path);
            if (pattern != null)
            {
                return pattern;
            }

            pattern = ScriptableObject.CreateInstance<EnemyCardPatternData>();
            AssetDatabase.CreateAsset(pattern, path);
            return pattern;
        }

        private static bool PatternEquals(
            EnemyCardPatternData pattern,
            PatternDefinition definition)
        {
            if (pattern.Id != definition.PatternId
                || pattern.Steps == null
                || pattern.Steps.Length != definition.Steps.Length)
            {
                return false;
            }

            for (int index = 0; index < pattern.Steps.Length; index++)
            {
                if (!StepEquals(pattern.Steps[index], definition.Steps[index]))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool StepEquals(
            EnemyCardPatternStepData left,
            EnemyCardPatternStepData right)
        {
            return left != null
                && right != null
                && left.Id == right.Id
                && left.ActionType == right.ActionType
                && left.DamagePerHit == right.DamagePerHit
                && left.HitCount == right.HitCount
                && left.BlockAmount == right.BlockAmount
                && left.BlockLifetimeUnits == right.BlockLifetimeUnits
                && left.BlockCap == right.BlockCap
                && left.StatusEffectId == right.StatusEffectId
                && left.StatusAmount == right.StatusAmount;
        }

        private static EnemyCardPatternStepData[] CloneSteps(
            IReadOnlyList<EnemyCardPatternStepData> source)
        {
            var clones = new EnemyCardPatternStepData[source.Count];
            for (int index = 0; index < source.Count; index++)
            {
                EnemyCardPatternStepData step = source[index];
                clones[index] = new EnemyCardPatternStepData
                {
                    Id = step.Id,
                    ActionType = step.ActionType,
                    DamagePerHit = step.DamagePerHit,
                    HitCount = step.HitCount,
                    BlockAmount = step.BlockAmount,
                    BlockLifetimeUnits = step.BlockLifetimeUnits,
                    BlockCap = step.BlockCap,
                    StatusEffectId = step.StatusEffectId,
                    StatusAmount = step.StatusAmount
                };
            }

            return clones;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int split = path.LastIndexOf('/');
            if (split <= 0)
            {
                throw new InvalidOperationException("Invalid asset folder: " + path);
            }

            string parent = path.Substring(0, split);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(split + 1));
        }

        private readonly struct PatternDefinition
        {
            public PatternDefinition(
                string enemyAssetPath,
                string patternAssetPath,
                string patternId,
                int? updatedHealth,
                EnemyCardPatternStepData[] steps)
            {
                EnemyAssetPath = enemyAssetPath;
                PatternAssetPath = patternAssetPath;
                PatternId = patternId;
                UpdatedHealth = updatedHealth;
                Steps = steps;
            }

            public string EnemyAssetPath { get; }
            public string PatternAssetPath { get; }
            public string PatternId { get; }
            public int? UpdatedHealth { get; }
            public EnemyCardPatternStepData[] Steps { get; }
        }
    }
}
