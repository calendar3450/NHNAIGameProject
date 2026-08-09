using System;
using Game.GameFlow;
using Game.GameFlow.ProceduralLevel;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    public static class EndlessScoreFloor3BossValidationSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Dev_EndlessScoreFloor3Boss.unity";
        private const string GameScenePath = "Assets/Scenes/Game.unity";
        private const string BalanceAssetPath =
            "Assets/ScriptableObjects/GameFlow/EndlessRunBalanceSettings.asset";

        [MenuItem("Tools/NHNAI/Create Endless Score Floor 3 Boss Validation Scene")]
        public static void Build()
        {
            EndlessRunBalanceSettings balance =
                AssetDatabase.LoadAssetAtPath<EndlessRunBalanceSettings>(BalanceAssetPath)
                ?? throw new InvalidOperationException($"Missing balance asset: {BalanceAssetPath}");

            Scene gameScene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            if (!EditorSceneManager.SaveScene(gameScene, ScenePath, saveAsCopy: true))
            {
                throw new InvalidOperationException($"Could not copy Game scene to {ScenePath}");
            }

            Scene validationScene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            ProceduralLevelCoordinator coordinator =
                UnityEngine.Object.FindFirstObjectByType<ProceduralLevelCoordinator>()
                ?? throw new InvalidOperationException("ProceduralLevelCoordinator was not found in the copied Game scene.");

            GameObject controllerObject = new GameObject("EndlessScoreFloor3BossValidationController");
            var controller = controllerObject.AddComponent<EndlessScoreFloor3BossValidationController>();
            var serialized = new SerializedObject(controller);
            serialized.FindProperty("_balanceSettings").objectReferenceValue = balance;
            serialized.FindProperty("_proceduralLevelCoordinator").objectReferenceValue = coordinator;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(validationScene);
            if (!EditorSceneManager.SaveScene(validationScene))
            {
                throw new InvalidOperationException($"Could not save validation scene: {ScenePath}");
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[EndlessScoreFloor3BossValidationSceneBuilder] Created {ScenePath}");
        }
    }
}
