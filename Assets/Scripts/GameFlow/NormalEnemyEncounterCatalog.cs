using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Game.Enemies;
using Game.GameFlow.ProceduralLevel;
using UnityEngine;

namespace Game.GameFlow
{
    [CreateAssetMenu(
        menuName = "Game/Combat/Normal Enemy Encounter Catalog",
        fileName = "NormalEnemyEncounterCatalog")]
    public sealed class NormalEnemyEncounterCatalog : ScriptableObject
    {
        [SerializeField] private EnemyController[] _earlyEnemyPrefabs;
        [SerializeField] private EnemyController[] _midEnemyPrefabs;
        [SerializeField] private EnemyController[] _lateEnemyPrefabs;
        [SerializeField] private EnemyController _bossEnemyPrefab;

        public EnemyController BossPrefab => _bossEnemyPrefab;

        public bool TryBuildRuntimeData(
            out IReadOnlyList<EnemyCompositionProfile> profiles,
            out IReadOnlyDictionary<string, EnemyController> prefabById,
            out string error)
        {
            profiles = null;
            prefabById = null;

            var mutableProfiles = new List<EnemyCompositionProfile>();
            var mutablePrefabById = new Dictionary<string, EnemyController>(StringComparer.Ordinal);

            if (!TryAppendBand(
                    _earlyEnemyPrefabs,
                    NormalEnemyEncounterBand.Early,
                    mutableProfiles,
                    mutablePrefabById,
                    out error)
                || !TryAppendBand(
                    _midEnemyPrefabs,
                    NormalEnemyEncounterBand.Mid,
                    mutableProfiles,
                    mutablePrefabById,
                    out error)
                || !TryAppendBand(
                    _lateEnemyPrefabs,
                    NormalEnemyEncounterBand.Late,
                    mutableProfiles,
                    mutablePrefabById,
                    out error))
            {
                return false;
            }

            if (!TryValidatePrefab(_bossEnemyPrefab, "Boss", 0, out _, out error))
            {
                return false;
            }

            profiles = Array.AsReadOnly(mutableProfiles.ToArray());
            prefabById = new ReadOnlyDictionary<string, EnemyController>(mutablePrefabById);
            error = null;
            return true;
        }

        private static bool TryAppendBand(
            EnemyController[] prefabs,
            NormalEnemyEncounterBand band,
            List<EnemyCompositionProfile> profiles,
            Dictionary<string, EnemyController> prefabById,
            out string error)
        {
            if (prefabs == null)
            {
                error = $"Enemy prefab band {band} is null.";
                return false;
            }

            if (prefabs.Length == 0)
            {
                error = $"Enemy prefab band {band} is empty.";
                return false;
            }

            for (int index = 0; index < prefabs.Length; index++)
            {
                EnemyController prefab = prefabs[index];
                if (!TryValidatePrefab(prefab, band.ToString(), index, out EnemyData data, out error))
                {
                    return false;
                }

                bool canFireProjectile = false;
                for (int actionIndex = 0; actionIndex < data.ActionList.Length; actionIndex++)
                {
                    canFireProjectile |= data.ActionList[actionIndex].BulletPattern != null;
                }

                if (!prefabById.TryAdd(data.Id, prefab))
                {
                    error = $"Duplicate stable EnemyData ID '{data.Id}' in normal enemy bands.";
                    return false;
                }

                profiles.Add(new EnemyCompositionProfile(
                    data.Id,
                    band,
                    data.MovePattern == MovePatternType.Stationary,
                    canFireProjectile));
            }

            error = null;
            return true;
        }

        private static bool TryValidatePrefab(
            EnemyController prefab,
            string groupName,
            int index,
            out EnemyData data,
            out string error)
        {
            data = null;
            string location = $"{groupName}[{index}]";

            if (prefab == null)
            {
                error = $"Enemy prefab {location} is null.";
                return false;
            }

            data = prefab.Data;
            if (data == null)
            {
                error = $"Enemy prefab {location} has no EnemyData.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(data.Id))
            {
                error = $"Enemy prefab {location} has no stable EnemyData ID.";
                return false;
            }

            if (data.ActionList == null)
            {
                error = $"Enemy '{data.Id}' at {location} has a null ActionList.";
                return false;
            }

            if (data.ActionList.Length == 0)
            {
                error = $"Enemy '{data.Id}' at {location} has an empty ActionList.";
                return false;
            }

            for (int actionIndex = 0; actionIndex < data.ActionList.Length; actionIndex++)
            {
                if (data.ActionList[actionIndex] == null)
                {
                    error = $"Enemy '{data.Id}' at {location} has a null ActionList[{actionIndex}].";
                    return false;
                }
            }

            error = null;
            return true;
        }
    }
}
