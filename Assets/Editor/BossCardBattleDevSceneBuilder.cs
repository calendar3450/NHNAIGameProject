using System;
using System.Collections.Generic;
using Game.ActionMode;
using Game.Battle;
using Game.Development;
using Game.Enemies;
using Game.GameFlow;
using Game.Rewards;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// Creates an isolated boss-card validation harness from the existing card demo.
    /// Source scenes and the shipping Build Settings remain unchanged.
    /// </summary>
    public static class BossCardBattleDevSceneBuilder
    {
        public const string SourceScenePath =
            "Assets/Scenes/Development/Dev_CardGame.unity";
        public const string ScenePath =
            "Assets/Scenes/Development/Dev_BossCardBattle.unity";
        public const string BossPrefabPath =
            "Assets/Prefabs/Enemies/BossWarlord.prefab";

        [MenuItem("Game/Setup/16. Build Boss Card Battle Dev Scene", false, 1017)]
        public static void Build()
        {
            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid()
                || !string.Equals(active.path, BossWarlordCardModeContentBuilder.GameScenePath, StringComparison.Ordinal)
                || active.isDirty)
            {
                throw new InvalidOperationException(
                    "Open the clean Game scene before building the isolated boss-card harness.");
            }

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null
                && !AssetDatabase.DeleteAsset(ScenePath))
            {
                throw new InvalidOperationException(
                    $"Could not replace the generated development scene: {ScenePath}");
            }
            if (!AssetDatabase.CopyAsset(SourceScenePath, ScenePath))
            {
                throw new InvalidOperationException(
                    $"Could not copy '{SourceScenePath}' to '{ScenePath}'.");
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Configure(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath, false))
            {
                throw new InvalidOperationException("Could not save the boss-card harness.");
            }

            BossWarlordCardModeContentBuilder.ClearCardDemoDynamicFontCache();
            AssetDatabase.SaveAssets();
            Debug.Log(
                "[BossCardBattleDevSceneBuilder] Built Dev_BossCardBattle with "
                + "a fixed seed, block/burn deck selection, and one BossWarlord.");
        }

        private static void Configure(Scene scene)
        {
            Room bossRoom = FindNamedComponent<Room>(scene, "Room4");
            PlayerActionController player = FindSingleComponent<PlayerActionController>(scene);
            ActionBattleController battle = FindSingleComponent<ActionBattleController>(scene);
            CardDuelRunner cardDuel = FindSingleComponent<CardDuelRunner>(scene);

            EnemyController[] existingEnemies = FindComponents<EnemyController>(scene);
            for (int index = 0; index < existingEnemies.Length; index++)
            {
                UnityEngine.Object.DestroyImmediate(existingEnemies[index].gameObject);
            }

            GameObject bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefabPath);
            if (bossPrefab == null)
            {
                throw new InvalidOperationException($"Boss prefab is missing: {BossPrefabPath}");
            }
            GameObject bossObject = PrefabUtility.InstantiatePrefab(bossPrefab, scene) as GameObject;
            EnemyController boss = bossObject != null
                ? bossObject.GetComponent<EnemyController>()
                : null;
            if (boss == null)
            {
                throw new InvalidOperationException("BossWarlord prefab has no EnemyController.");
            }

            bossObject.name = "BossWarlord_CardValidation";
            bossObject.transform.position = bossRoom.transform.position + new Vector3(4f, 0f, 0f);
            bossObject.SetActive(false);
            player.transform.position = bossRoom.transform.position + new Vector3(-4f, 0f, 0f);

            Room[] rooms = FindComponents<Room>(scene);
            for (int index = 0; index < rooms.Length; index++)
            {
                SetRoomEnemies(
                    rooms[index],
                    rooms[index] == bossRoom
                        ? new[] { boss }
                        : Array.Empty<EnemyController>());
            }

            DisableComponents(FindComponents<FloorPortal>(scene));
            DisableComponents(FindComponents<RewardFlowController>(scene));

            CardDeckProfileSelector selector =
                FindSingleComponent<CardDeckProfileSelector>(scene);
            var runnerSerialized = new SerializedObject(cardDuel);
            runnerSerialized.FindProperty("_useFixedSessionSeed").boolValue = true;
            runnerSerialized.FindProperty("_fixedSessionSeed").intValue = 12345;
            runnerSerialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(cardDuel);

            var selectorSerialized = new SerializedObject(selector);
            selectorSerialized.FindProperty("_useFixedSeed").boolValue = true;
            selectorSerialized.FindProperty("_fixedSeed").intValue = 12345;
            selectorSerialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(selector);

            GameObject bootstrapObject = FindGameObject(scene, "BossCardBattleDevBootstrap");
            if (bootstrapObject == null)
            {
                bootstrapObject = new GameObject("BossCardBattleDevBootstrap");
                SceneManager.MoveGameObjectToScene(bootstrapObject, scene);
            }
            BossCardBattleDevBootstrap bootstrap =
                bootstrapObject.GetComponent<BossCardBattleDevBootstrap>()
                ?? bootstrapObject.AddComponent<BossCardBattleDevBootstrap>();
            var bootstrapSerialized = new SerializedObject(bootstrap);
            bootstrapSerialized.FindProperty("_deckSelector").objectReferenceValue = selector;
            bootstrapSerialized.FindProperty("_battle").objectReferenceValue = battle;
            bootstrapSerialized.FindProperty("_boss").objectReferenceValue = boss;
            bootstrapSerialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(bootstrap);

            if (bootstrap.gameObject.scene != scene)
            {
                throw new InvalidOperationException(
                    "Boss-card bootstrap was not authored into the target scene.");
            }
        }

        private static void SetRoomEnemies(Room room, EnemyController[] enemies)
        {
            var serialized = new SerializedObject(room);
            SerializedProperty property = serialized.FindProperty("_enemies");
            property.arraySize = enemies.Length;
            for (int index = 0; index < enemies.Length; index++)
            {
                property.GetArrayElementAtIndex(index).objectReferenceValue = enemies[index];
            }
            serialized.FindProperty("_spawnPoints").arraySize = 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(room);
        }

        private static void DisableComponents<T>(T[] components)
            where T : Behaviour
        {
            for (int index = 0; index < components.Length; index++)
            {
                components[index].enabled = false;
                EditorUtility.SetDirty(components[index]);
            }
        }

        private static T FindSingleComponent<T>(Scene scene) where T : Component
        {
            T[] matches = FindComponents<T>(scene);
            if (matches.Length != 1)
            {
                throw new InvalidOperationException(
                    $"Expected one {typeof(T).Name} in {scene.path}; found {matches.Length}.");
            }
            return matches[0];
        }

        private static T FindNamedComponent<T>(Scene scene, string name)
            where T : Component
        {
            GameObject gameObject = FindGameObject(scene, name);
            T component = gameObject != null ? gameObject.GetComponent<T>() : null;
            return component != null
                ? component
                : throw new InvalidOperationException(
                    $"'{name}' has no {typeof(T).Name} in {scene.path}.");
        }

        private static T[] FindComponents<T>(Scene scene) where T : Component
        {
            var matches = new List<T>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                matches.AddRange(root.GetComponentsInChildren<T>(true));
            }
            return matches.ToArray();
        }

        private static GameObject FindGameObject(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
                for (int index = 0; index < transforms.Length; index++)
                {
                    if (string.Equals(transforms[index].name, name, StringComparison.Ordinal))
                    {
                        return transforms[index].gameObject;
                    }
                }
            }
            return null;
        }
    }
}
