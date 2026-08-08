#if UNITY_EDITOR
using System.Linq;
using Game.Development;
using Game.UI.Rewards;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Tests.EditMode
{
    public sealed class CardRemovalSelectionDevSceneAssetTests
    {
        private const string ScenePath =
            "Assets/Scenes/Development/Dev_CardRemovalSelection.unity";
        private const string OverlayPrefabPath =
            "Assets/Prefabs/UI/CardRemovalOverlay.prefab";

        [Test]
        public void Scene_ReusesProductionOverlayAndHasCompleteHarness()
        {
            Scene scene = EditorSceneManager.OpenScene(
                ScenePath,
                OpenSceneMode.Additive);
            try
            {
                CardRemovalSelectionDevController controller =
                    FindComponent<CardRemovalSelectionDevController>(scene);
                Assert.That(controller, Is.Not.Null);
                Assert.That(controller.Presenter, Is.Not.Null);
                Assert.That(controller.SampleDeck.Count, Is.EqualTo(20));
                Assert.That(
                    controller.SampleDeck.Count(card => card.Id == "card.basic_defense"),
                    Is.EqualTo(2));

                GameObject overlay = controller.Presenter.gameObject;
                Assert.That(
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(overlay),
                    Is.EqualTo(OverlayPrefabPath));
                Assert.That(FindComponent<Camera>(scene), Is.Not.Null);
                Canvas canvas = FindComponent<Canvas>(scene);
                Assert.That(canvas, Is.Not.Null);
                Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceCamera));
                Assert.That(canvas.worldCamera, Is.SameAs(FindComponent<Camera>(scene)));
                Assert.That(FindComponent<CanvasScaler>(scene), Is.Not.Null);
                Assert.That(FindComponent<EventSystem>(scene), Is.Not.Null);
                Assert.That(FindComponent<InputSystemUIInputModule>(scene), Is.Not.Null);
                Assert.That(
                    scene.GetRootGameObjects()
                        .SelectMany(root => root.GetComponentsInChildren<Component>(true))
                        .Any(component => component == null),
                    Is.False,
                    "Development scene must not contain missing scripts.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        private static T FindComponent<T>(Scene scene)
            where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T component = root.GetComponentInChildren<T>(true);
                if (component != null)
                {
                    return component;
                }
            }

            return null;
        }
    }
}
#endif
