#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using Game.Cards;
using Game.Development;
using Game.UI.Rewards;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class CardRemovalSelectionDevScenePlayModeTests
    {
        private const string ScenePath =
            "Assets/Scenes/Development/Dev_CardRemovalSelection.unity";

        [UnityTearDown]
        public IEnumerator UnloadDevelopmentScene()
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                yield break;
            }

            if (SceneManager.GetActiveScene() == scene)
            {
                Scene cleanup = SceneManager.CreateScene(
                    "CardRemovalSelectionDevSceneCleanup");
                SceneManager.SetActiveScene(cleanup);
            }

            AsyncOperation unload = SceneManager.UnloadSceneAsync(scene);
            while (unload != null && !unload.isDone)
            {
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Scene_OpensStableDuplicatesAndDisabledLastSlot()
        {
            Scene scene = EditorSceneManager.LoadSceneInPlayMode(
                ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;

            CardRemovalSelectionDevController controller =
                FindComponent<CardRemovalSelectionDevController>(scene);
            Assert.That(controller, Is.Not.Null);
            Assert.That(controller.Presenter.gameObject.activeInHierarchy, Is.True);

            CardRemovalEntryView[] entries = controller.Presenter
                .GetComponentsInChildren<CardRemovalEntryView>(true)
                .Where(entry => entry.gameObject.activeSelf)
                .OrderBy(entry => entry.Index)
                .ToArray();
            Assert.That(entries, Has.Length.EqualTo(20));
            Assert.That(entries.Select(entry => entry.Index), Is.EqualTo(Enumerable.Range(0, 20)));
            Assert.That(
                entries[0].Card.Id,
                Is.EqualTo(BasicAttackCardCatalog.SlotCardId));
            Assert.That(entries[0].IsEligible, Is.False);
            Assert.That(entries[0].DisplayedArtwork, Is.Not.Null);
            Assert.That(entries[1].Card, Is.SameAs(entries[2].Card));
            Assert.That(entries[1].IsEligible, Is.True);
            Assert.That(entries[2].IsEligible, Is.True);

            Button firstEligible = entries[1].Selectable.GetComponent<Button>();
            firstEligible.onClick.Invoke();
            yield return null;

            Button confirm = controller.Presenter
                .GetComponentsInChildren<Button>(true)
                .Single(button => button.name == "ConfirmRemovalButton");
            confirm.onClick.Invoke();
            confirm.onClick.Invoke();
            yield return null;
            yield return null;

            Assert.That(controller.ConfirmationCount, Is.EqualTo(1));
            Assert.That(controller.LastConfirmedIndex, Is.EqualTo(1));
            Assert.That(controller.Presenter.gameObject.activeInHierarchy, Is.True);

            Button selectionCancel = controller.Presenter
                .GetComponentsInChildren<Button>(true)
                .Single(button => button.name == "SelectionCancelButton");
            selectionCancel.onClick.Invoke();
            yield return null;
            yield return null;

            Assert.That(controller.CancellationCount, Is.EqualTo(1));
            Assert.That(controller.Presenter.gameObject.activeInHierarchy, Is.True);

            entries = controller.Presenter
                .GetComponentsInChildren<CardRemovalEntryView>(true)
                .Where(entry => entry.gameObject.activeSelf)
                .OrderBy(entry => entry.Index)
                .ToArray();
            entries[1].Selectable.GetComponent<Button>().onClick.Invoke();
            Button confirmationCancel = controller.Presenter
                .GetComponentsInChildren<Button>(true)
                .Single(button => button.name == "ConfirmationCancelButton");
            confirmationCancel.onClick.Invoke();
            yield return null;
            yield return null;

            Assert.That(controller.CancellationCount, Is.EqualTo(2));
            Assert.That(controller.Presenter.gameObject.activeInHierarchy, Is.True);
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
