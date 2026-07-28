using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// Applies every presentation-only pixel-art decorator required by the action and
    /// integration development scenes. Keeping the order in one place prevents a base
    /// scene regeneration from silently restoring placeholder geometry and characters.
    /// </summary>
    public static class DevelopmentSceneVisualSetup
    {
        [MenuItem("Game/Setup/Visuals/Restore Active Development Scene Visuals")]
        public static void ApplyToActiveScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                Debug.LogError(
                    "[DevelopmentSceneVisualSetup] A loaded active scene is required.");
                return;
            }

            // Environment must be applied first because it hides the collision-only
            // floor and wall renderers and rebuilds the visual door children.
            TempleTilemapSceneSetup.Build();
            SoldierVisualSceneSetup.Attach();
            GolemVisualSceneSetup.Attach();
            WatcherVisualSceneSetup.Attach();
            BossVisualSceneSetup.Attach();
            SentinelStatueVisualSceneSetup.Attach();
            FlameWispVisualSceneSetup.Attach();

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log(
                $"[DevelopmentSceneVisualSetup] Restored pixel-art visuals in {scene.path}.",
                FindContextObject());
        }

        private static Object FindContextObject()
        {
            GameObject player = GameObject.Find("Player");
            return player != null ? player : Selection.activeObject;
        }
    }
}
