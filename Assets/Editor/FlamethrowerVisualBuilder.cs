using System;
using System.IO;
using Game.ActionMode;
using Game.Battle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// 화염방사기 분사 연출 콘텐츠를 구성한다: 불꽃 플립북 프레임(절차 생성),
    /// PlayerProjectile 프리팹의 ProjectileFlipbookVisual 부착, 두 개발 씬의
    /// ActionBattleController._flamethrowerProjectileStyle 배선. 멱등 — 재실행 시 갱신한다.
    /// </summary>
    public static class FlamethrowerVisualBuilder
    {
        private const string EffectsRoot = "Assets/Art/Effects";
        private const string PlayerProjectilePrefabPath = "Assets/Prefabs/Projectiles/PlayerProjectile.prefab";
        private const int FrameCount = 4;
        private const int FrameSize = 16;

        private static readonly string[] ScenePaths =
        {
            "Assets/Scenes/Development/Dev_ActionEnemy.unity",
            "Assets/Scenes/Development/Dev_Integration.unity",
        };

        private static readonly Color32 Transparent = new Color32(0, 0, 0, 0);
        private static readonly Color32 FlameCore = Hex("FFF6D8");
        private static readonly Color32 FlameLight = Hex("F2D27E");
        private static readonly Color32 FlameGold = Hex("E6B84A");
        private static readonly Color32 FlameRed = Hex("FF6B4A");

        [MenuItem("Game/Setup/9. Build Flamethrower Spray Visuals")]
        public static void Build()
        {
            EnsureFolder(EffectsRoot);

            var frames = new Sprite[FrameCount];
            for (int i = 0; i < FrameCount; i++)
            {
                string path = $"{EffectsRoot}/flame_spray_{i}.png";
                WriteFlameFrame(path, i);
                frames[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (frames[i] == null)
                {
                    Debug.LogError($"[FlamethrowerVisualBuilder] {path} 임포트 실패");
                    return;
                }
            }

            if (!EnsurePrefabFlipbook())
            {
                return;
            }

            foreach (string scenePath in ScenePaths)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
                {
                    Debug.LogWarning($"[FlamethrowerVisualBuilder] {scenePath} 없음 — 건너뜁니다.");
                    continue;
                }

                Scene scene = SceneManager.GetActiveScene();
                if (scene.path != scenePath)
                {
                    scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                }

                ActionBattleController battle = FindComponent<ActionBattleController>(scene);
                if (battle == null)
                {
                    Debug.LogWarning($"[FlamethrowerVisualBuilder] {scenePath}에 ActionBattleController 없음 — 건너뜁니다.");
                    continue;
                }

                WireStyle(battle, frames);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, scenePath);
                Debug.Log($"[FlamethrowerVisualBuilder] {scenePath} 분사 연출 배선 완료.");
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[FlamethrowerVisualBuilder] 화염방사기 분사 연출 준비 완료.");
        }

        /// <summary>
        /// 진행 방향(+X) 기준의 불꽃 한 프레임: 꼬리(왼쪽)에서 머리(오른쪽)로 커지는 물방울형,
        /// 프레임마다 꼬리 길이·흔들림 위상을 바꿔 깜빡임을 만든다.
        /// </summary>
        internal static void ApplyExistingVisuals(ActionBattleController battle)
        {
            if (battle == null)
            {
                throw new ArgumentNullException(nameof(battle));
            }

            var frames = new Sprite[FrameCount];
            for (int index = 0; index < frames.Length; index++)
            {
                string path = $"{EffectsRoot}/flame_spray_{index}.png";
                frames[index] = AssetDatabase.LoadAssetAtPath<Sprite>(path)
                    ?? throw new InvalidOperationException($"Missing flamethrower frame: {path}");
            }

            if (!EnsurePrefabFlipbook())
            {
                throw new InvalidOperationException("Player projectile flipbook setup failed.");
            }

            WireStyle(battle, frames);
            SerializedProperty wiredFrames = new SerializedObject(battle)
                .FindProperty("_flamethrowerProjectileStyle.Frames");
            if (wiredFrames == null || wiredFrames.arraySize != FrameCount)
            {
                throw new InvalidOperationException("Flamethrower style wiring failed.");
            }
        }

        private static void WriteFlameFrame(string path, int frameIndex)
        {
            var pixels = new Color32[FrameSize * FrameSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = Transparent;
            }

            float phase = frameIndex * Mathf.PI * 0.5f;
            int tailStart = 1 + (frameIndex % 2);
            const float headX = 11f;
            const float maxRadius = 4.4f;

            for (int x = tailStart; x < FrameSize; x++)
            {
                float radius;
                if (x <= headX)
                {
                    float t = Mathf.InverseLerp(tailStart, headX, x);
                    float smooth = t * t * (3f - 2f * t);
                    radius = Mathf.Lerp(0.7f, maxRadius, smooth);
                }
                else
                {
                    float u = (x - headX) / (FrameSize - 1f - headX);
                    radius = maxRadius * Mathf.Sqrt(Mathf.Max(0f, 1f - u * u));
                }

                if (radius <= 0f)
                {
                    continue;
                }

                // 꼬리 쪽일수록 크게 흔들리는 중심축 (프레임 위상으로 깜빡임)
                float tt = Mathf.InverseLerp(tailStart, FrameSize - 1f, x);
                float centerY = 7.5f + Mathf.Sin(x * 0.9f + phase) * (1f - tt) * 1.2f;

                for (int y = 0; y < FrameSize; y++)
                {
                    float distance = Mathf.Abs(y - centerY);
                    if (distance > radius)
                    {
                        continue;
                    }

                    float n = distance / radius;
                    Color32 color = n < 0.30f ? FlameCore
                        : n < 0.55f ? FlameLight
                        : n < 0.80f ? FlameGold
                        : FlameRed;
                    pixels[y * FrameSize + x] = color;
                }
            }

            // 꼬리 뒤 불티 (프레임마다 위치가 다른 깜빡임)
            int emberX = Mathf.Max(0, tailStart - 1);
            int emberY = 7 + ((frameIndex % 2 == 0) ? 3 : -3);
            pixels[emberY * FrameSize + emberX] = FlameRed;

            var texture = new Texture2D(FrameSize, FrameSize, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            File.WriteAllBytes(Path.GetFullPath(path), texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;   // 중앙 피벗 기본값 유지 (회전 정렬용)
            importer.spritePixelsPerUnit = 20f;                    // 월드 스프라이트와 동일 PPU
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }

        /// <summary>PlayerProjectile 프리팹에 플립북 컴포넌트를 부착하고 View 렌더러를 배선한다.</summary>
        private static bool EnsurePrefabFlipbook()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerProjectilePrefabPath);
            if (root == null)
            {
                Debug.LogError($"[FlamethrowerVisualBuilder] {PlayerProjectilePrefabPath} 로드 실패 — Setup 1/2를 먼저 실행하세요.");
                return false;
            }

            try
            {
                SpriteRenderer viewRenderer = root.GetComponentInChildren<SpriteRenderer>(includeInactive: true);
                if (viewRenderer == null)
                {
                    Debug.LogError("[FlamethrowerVisualBuilder] PlayerProjectile 프리팹에 View 렌더러가 없습니다.");
                    return false;
                }

                if (!root.TryGetComponent(out ProjectileFlipbookVisual flipbook))
                {
                    flipbook = root.AddComponent<ProjectileFlipbookVisual>();
                }

                var serialized = new SerializedObject(flipbook);
                serialized.FindProperty("_renderer").objectReferenceValue = viewRenderer;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, PlayerProjectilePrefabPath);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void WireStyle(ActionBattleController battle, Sprite[] frames)
        {
            var serialized = new SerializedObject(battle);
            SerializedProperty style = serialized.FindProperty("_flamethrowerProjectileStyle");
            if (style == null)
            {
                Debug.LogError("[FlamethrowerVisualBuilder] _flamethrowerProjectileStyle 필드가 없습니다.");
                return;
            }

            SerializedProperty frameArray = style.FindPropertyRelative("Frames");
            frameArray.arraySize = frames.Length;
            for (int i = 0; i < frames.Length; i++)
            {
                frameArray.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
            }

            style.FindPropertyRelative("FramesPerSecond").floatValue = 12f;
            style.FindPropertyRelative("StartScale").floatValue = 0.6f;
            style.FindPropertyRelative("EndScale").floatValue = 1.25f;
            style.FindPropertyRelative("GrowSeconds").floatValue = 0.3f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static T FindComponent<T>(Scene scene) where T : Component
        {
            foreach (GameObject sceneRoot in scene.GetRootGameObjects())
            {
                T component = sceneRoot.GetComponentInChildren<T>(includeInactive: true);
                if (component != null)
                {
                    return component;
                }
            }

            return null;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int split = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, split));
            AssetDatabase.CreateFolder(path.Substring(0, split), path.Substring(split + 1));
        }

        private static Color32 Hex(string rgb)
        {
            return new Color32(
                Convert.ToByte(rgb.Substring(0, 2), 16),
                Convert.ToByte(rgb.Substring(2, 2), 16),
                Convert.ToByte(rgb.Substring(4, 2), 16),
                255);
        }
    }
}
