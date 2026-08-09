using System.Linq;
using Game.GameFlow;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Tests.EditMode
{
    public sealed class FloorTransitionSceneStructureTests
    {
        private const string GameScenePath = "Assets/Scenes/Game.unity";
        private const string TutorialScenePath = "Assets/Scenes/Tutorial.unity";
        private const string ValidationScenePath = "Assets/Scenes/Dev_EndlessFloorTransition.unity";
        private const string WalkSheetPath =
            "Assets/Art/Sprites/Soldier/soldier_walk_side_sheet.png";

        [TestCase(GameScenePath)]
        [TestCase(TutorialScenePath)]
        public void ShippingScene_HasDedicatedFloorTransitionOverlay(string scenePath)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            FloorTransitionPresenter presenter = FindComponents<FloorTransitionPresenter>(scene).Single();
            var serialized = new SerializedObject(presenter);

            SerializedProperty frames = serialized.FindProperty("_walkingFrames");
            Assert.That(frames.arraySize, Is.EqualTo(4));
            for (int index = 0; index < frames.arraySize; index++)
            {
                Assert.That(
                    AssetDatabase.GetAssetPath(frames.GetArrayElementAtIndex(index).objectReferenceValue),
                    Is.EqualTo(WalkSheetPath));
            }

            Image walking = serialized.FindProperty("_walkingImage").objectReferenceValue as Image;
            Object travelText = serialized.FindProperty("_travelText").objectReferenceValue;
            Assert.That(walking, Is.Not.Null);
            Assert.That(walking.name, Is.EqualTo("WalkingPlayer"));
            Assert.That(travelText, Is.Not.Null);
            var textSerialized = new SerializedObject(travelText);
            Assert.That(textSerialized.FindProperty("m_text").stringValue, Is.EqualTo("다음 층으로..."));
            Assert.That(textSerialized.FindProperty("m_fontSize").floatValue, Is.EqualTo(28f));
            Assert.That(serialized.FindProperty("_minimumTravelSeconds").floatValue, Is.EqualTo(2.1f));
        }

        [TestCase(GameScenePath)]
        [TestCase(TutorialScenePath)]
        [TestCase(ValidationScenePath)]
        public void WalkingSheet_IsNotUsedByWorldSpriteRenderer(string scenePath)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            SpriteRenderer[] renderers = FindComponents<SpriteRenderer>(scene);

            Assert.That(
                renderers.Where(renderer => renderer.sprite != null)
                    .Select(renderer => AssetDatabase.GetAssetPath(renderer.sprite))
                    .Any(path => path == WalkSheetPath),
                Is.False);
        }

        [Test]
        public void TutorialScene_CommitsFloorZeroWithoutTrackingScoreTime()
        {
            Scene scene = EditorSceneManager.OpenScene(TutorialScenePath, OpenSceneMode.Single);
            EndlessRunFlowController flow = FindComponents<EndlessRunFlowController>(scene).Single();
            var serialized = new SerializedObject(flow);

            Assert.That(
                serialized.FindProperty("_balanceSettings").objectReferenceValue,
                Is.Not.Null);
            Assert.That(
                serialized.FindProperty("_timeScaleController").objectReferenceValue,
                Is.Not.Null);
            Assert.That(
                serialized.FindProperty("_beginAtTutorialFloorOnAwake").boolValue,
                Is.True);
            Assert.That(
                serialized.FindProperty("_commitPlayableFloorOnAwake").boolValue,
                Is.True);
            Assert.That(
                serialized.FindProperty("_trackActiveTime").boolValue,
                Is.False);
        }

        private static T[] FindComponents<T>(Scene scene) where T : Component
        {
            return scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<T>(true))
                .ToArray();
        }
    }
}
