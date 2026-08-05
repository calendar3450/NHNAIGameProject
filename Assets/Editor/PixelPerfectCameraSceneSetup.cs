using System;
using System.Collections.Generic;
using Game.ActionMode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// 픽셀 일관성 패처 — 액션 카메라에 URP Pixel Perfect Camera를 배선한다.
    /// 스프라이트가 화면 픽셀 격자에 스냅되어(서브픽셀 이동 제거) 픽셀 크기가
    /// 균일하게 보인다. 기준 해상도는 씬의 현재 orthographic size에서 역산해
    /// 기존 화면 구도를 그대로 보존한다 (refY = ortho × 2 × PPU).
    /// PauseMenuSceneSetup과 같은 델타 전용 패처 — 반복 실행해도 안전하다(멱등,
    /// 재실행 시 현재 ortho 값 기준으로 다시 동기화).
    /// </summary>
    public static class PixelPerfectCameraSceneSetup
    {
        private const string TutorialScenePath = "Assets/Scenes/Tutorial.unity";
        private const string GameScenePath = "Assets/Scenes/Game.unity";
        private const string IntegrationScenePath =
            "Assets/Scenes/Development/Dev_Integration.unity";

        /// <summary>프로젝트 표준 픽셀 밀도 — PixelArtSpriteImporter.PixelsPerUnit과 같아야 한다.</summary>
        private const int AssetsPixelsPerUnit = 20;

        [MenuItem("Game/Setup/19. Add Pixel Perfect Camera (Tutorial + Game + Integration)")]
        public static void PatchAllScenes()
        {
            PatchScene(TutorialScenePath);
            PatchScene(GameScenePath);
            PatchScene(IntegrationScenePath);
        }

        /// <summary>배치 실행용 진입점 (-executeMethod).</summary>
        public static void PatchAllScenesBatch()
        {
            PatchAllScenes();
        }

        private static void PatchScene(string scenePath)
        {
            Scene scene = OpenScene(scenePath);

            ActionCameraController controller = FindSingle<ActionCameraController>(scene);
            if (!controller.TryGetComponent(out Camera camera))
            {
                throw new InvalidOperationException(
                    $"ActionCameraController에 Camera가 없습니다: {scenePath}");
            }

            if (!camera.orthographic)
            {
                throw new InvalidOperationException(
                    $"액션 카메라가 orthographic이 아닙니다: {scenePath}");
            }

            // 현재 구도 보존: ortho size → 기준 해상도 역산. X는 16:9 기준 짝수로 맞춘다.
            int referenceY = Mathf.RoundToInt(camera.orthographicSize * 2f * AssetsPixelsPerUnit);
            int referenceX = Mathf.RoundToInt(referenceY * 16f / 9f);
            referenceX -= referenceX % 2;

            if (!camera.TryGetComponent(out PixelPerfectCamera pixelPerfect))
            {
                pixelPerfect = camera.gameObject.AddComponent<PixelPerfectCamera>();
            }

            pixelPerfect.assetsPPU = AssetsPixelsPerUnit;
            pixelPerfect.refResolutionX = referenceX;
            pixelPerfect.refResolutionY = referenceY;
            // 크롭 없음(레터박스 금지) + 픽셀 스냅만 — 업스케일 RT는 UI·회전 연출 제약이 커서 쓰지 않는다
            pixelPerfect.cropFrame = PixelPerfectCamera.CropFrame.None;
            pixelPerfect.gridSnapping = PixelPerfectCamera.GridSnapping.PixelSnapping;
            EditorUtility.SetDirty(pixelPerfect);

            SaveScene(scene, scenePath);
            Debug.Log($"[PixelPerfectCameraSceneSetup] {scenePath} 배선 완료 — "
                + $"PPU {AssetsPixelsPerUnit}, 기준 해상도 {referenceX}x{referenceY} "
                + $"(ortho {camera.orthographicSize} 보존)");
        }

        private static Scene OpenScene(string scenePath)
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid() && active.path == scenePath)
            {
                return active;
            }

            return EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        }

        private static void SaveScene(Scene scene, string scenePath)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, scenePath, false))
            {
                throw new InvalidOperationException(
                    $"Could not save the patched scene: {scenePath}");
            }
        }

        private static T FindSingle<T>(Scene scene) where T : Component
        {
            var matches = new List<T>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                matches.AddRange(root.GetComponentsInChildren<T>(true));
            }

            if (matches.Count != 1)
            {
                throw new InvalidOperationException(
                    $"Expected one {typeof(T).Name}, found {matches.Count} in {scene.path}.");
            }

            return matches[0];
        }
    }
}
