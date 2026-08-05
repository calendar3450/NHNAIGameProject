using System;
using System.Collections.Generic;
using Game.ActionMode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// 라이팅 패스 패처 — "플래시 게임 같은 flat함"을 잡는 무드 배선.
    /// (1) 카메라 포스트프로세싱 활성화 + URP 색보정 HDR 모드,
    /// (2) 글로벌 Light2D를 차가운 톤으로 낮춰 총구·폭발의 따뜻한 라이트가 대비되게,
    /// (3) 씬 글로벌 볼륨(Bloom·비네트·색보정·톤매핑) — 프로파일은 공유 에셋 하나.
    /// PauseMenuSceneSetup과 같은 델타 전용 패처 — 반복 실행해도 안전하다(멱등).
    /// </summary>
    public static class LightingSceneSetup
    {
        private const string TutorialScenePath = "Assets/Scenes/Tutorial.unity";
        private const string GameScenePath = "Assets/Scenes/Game.unity";
        private const string IntegrationScenePath =
            "Assets/Scenes/Development/Dev_Integration.unity";

        private const string VolumeProfilePath =
            "Assets/Settings/GameLightingVolumeProfile.asset";
        private const string VolumeObjectName = "GameLightingVolume";

        /// <summary>어두워진 사원 무드의 기준 밝기 — 총구·폭발 라이트가 이 위에서 대비를 만든다.</summary>
        private const float GlobalLightIntensity = 0.72f;

        /// <summary>살짝 차가운 청회색 — 사원의 돌·그늘 톤. 순수 회색보다 색 대비가 산다.</summary>
        private static readonly Color GlobalLightColor = new Color(0.75f, 0.79f, 0.87f);

        [MenuItem("Game/Setup/20. Add Lighting Pass (Tutorial + Game + Integration)")]
        public static void PatchAllScenes()
        {
            EnableHdrColorGrading();
            VolumeProfile profile = EnsureVolumeProfile();
            PatchScene(TutorialScenePath, profile);
            PatchScene(GameScenePath, profile);
            PatchScene(IntegrationScenePath, profile);
        }

        /// <summary>배치 실행용 진입점 (-executeMethod).</summary>
        public static void PatchAllScenesBatch()
        {
            PatchAllScenes();
        }

        /// <summary>톤매핑·Bloom이 제대로 동작하도록 URP 색보정을 HDR 모드로 올린다.</summary>
        private static void EnableHdrColorGrading()
        {
            var pipeline = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline == null)
            {
                throw new InvalidOperationException("URP 파이프라인 에셋을 찾을 수 없습니다.");
            }

            if (!pipeline.supportsHDR || pipeline.colorGradingMode != ColorGradingMode.HighDynamicRange)
            {
                pipeline.supportsHDR = true;
                pipeline.colorGradingMode = ColorGradingMode.HighDynamicRange;
                EditorUtility.SetDirty(pipeline);
                AssetDatabase.SaveAssets();
            }
        }

        /// <summary>
        /// 공유 볼륨 프로파일을 만들거나(없으면) 로드해 값만 갱신한다 —
        /// 에셋 GUID가 유지되어 씬 참조가 깨지지 않는다.
        /// </summary>
        private static VolumeProfile EnsureVolumeProfile()
        {
            VolumeProfile profile =
                AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            // 은은한 발광: 총구 화염·트레이서·폭발 같은 밝은 픽셀만 번지게 한다
            Bloom bloom = EnsureVolumeComponent<Bloom>(profile);
            bloom.threshold.Override(0.9f);
            bloom.intensity.Override(0.85f);
            bloom.scatter.Override(0.65f);

            // 화면 가장자리를 살짝 눌러 시선을 중앙(전투)으로 모은다
            Vignette vignette = EnsureVolumeComponent<Vignette>(profile);
            vignette.intensity.Override(0.25f);
            vignette.smoothness.Override(0.45f);

            // 대비·채도를 조금만 올린다 — 픽셀아트 팔레트가 탁해지지 않는 선
            ColorAdjustments colorAdjustments =
                EnsureVolumeComponent<ColorAdjustments>(profile);
            colorAdjustments.contrast.Override(10f);
            colorAdjustments.saturation.Override(6f);

            // HDR로 밀린 하이라이트를 부드럽게 말아 내린다 (클리핑 방지)
            Tonemapping tonemapping = EnsureVolumeComponent<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.Neutral);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static T EnsureVolumeComponent<T>(VolumeProfile profile)
            where T : VolumeComponent
        {
            if (profile.TryGet(out T component))
            {
                return component;
            }

            component = profile.Add<T>(overrides: false);
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        private static void PatchScene(string scenePath, VolumeProfile profile)
        {
            Scene scene = OpenScene(scenePath);

            // 1) 액션 카메라: 포스트프로세싱 켜기 (볼륨이 실제로 렌더에 반영되는 스위치)
            ActionCameraController cameraController =
                FindSingle<ActionCameraController>(scene);
            var camera = cameraController.GetComponent<Camera>();
            camera.allowHDR = true;
            UniversalAdditionalCameraData cameraData =
                camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            EditorUtility.SetDirty(camera);
            EditorUtility.SetDirty(cameraData);

            // 2) 글로벌 라이트: 어둡고 차가운 기준 톤
            List<Light2D> lights = FindComponents<Light2D>(scene);
            int globalCount = 0;
            for (int i = 0; i < lights.Count; i++)
            {
                if (lights[i].lightType != Light2D.LightType.Global)
                {
                    continue;
                }

                globalCount++;
                lights[i].intensity = GlobalLightIntensity;
                lights[i].color = GlobalLightColor;
                EditorUtility.SetDirty(lights[i]);
            }

            if (globalCount == 0)
            {
                throw new InvalidOperationException(
                    $"글로벌 Light2D가 없습니다: {scenePath}");
            }

            // 3) 글로벌 볼륨 (멱등: 기존 오브젝트 재생성)
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == VolumeObjectName)
                {
                    UnityEngine.Object.DestroyImmediate(root);
                    break;
                }
            }

            var volumeObject = new GameObject(VolumeObjectName);
            SceneManager.MoveGameObjectToScene(volumeObject, scene);
            var volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;
            volume.sharedProfile = profile;

            SaveScene(scene, scenePath);
            Debug.Log($"[LightingSceneSetup] {scenePath} 라이팅 배선 완료 — "
                + $"글로벌 라이트 {GlobalLightIntensity}, 포스트프로세싱 ON, 볼륨 프로파일 공유");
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

        private static List<T> FindComponents<T>(Scene scene) where T : Component
        {
            var result = new List<T>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                result.AddRange(root.GetComponentsInChildren<T>(true));
            }

            return result;
        }

        private static T FindSingle<T>(Scene scene) where T : Component
        {
            List<T> matches = FindComponents<T>(scene);
            if (matches.Count != 1)
            {
                throw new InvalidOperationException(
                    $"Expected one {typeof(T).Name}, found {matches.Count} in {scene.path}.");
            }

            return matches[0];
        }
    }
}
