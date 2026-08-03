using System;
using System.Collections.Generic;
using Game.Battle;
using Game.GameFlow;
using Game.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// 1층 튜토리얼 배너와 진행 컨트롤러를 통합 씬에 추가한다.
    /// CardModeUiScenePatcher와 같은 델타 전용 패처 — 액션 모드·보상 흐름
    /// 오브젝트는 재생성하지 않으며, 반복 실행해도 안전하다(멱등).
    /// </summary>
    public static class TutorialScenePatcher
    {
        public const string IntegrationScenePath =
            "Assets/Scenes/Development/Dev_Integration.unity";
        private const string KoreanFontAssetPath = "Assets/Art/Fonts/NanumGothic SDF.asset";
        private const string BannerObjectName = "TutorialBannerText";
        private const string FlowObjectName = "TutorialFlow";

        /// <summary>
        /// 튜토리얼 1회 완료(또는 T 스킵) 기록을 지운다 — 다음 플레이에서 배너가 다시 나온다.
        /// 에디터 PlayerPrefs는 플레이 모드와 같은 저장소를 쓰므로 바로 반영된다.
        /// </summary>
        [MenuItem("Game/Setup/17. Reset Tutorial Completion")]
        public static void ResetTutorialCompletion()
        {
            PlayerPrefs.DeleteKey(TutorialFlowController.CompletedPrefsKey);
            PlayerPrefs.Save();
            Debug.Log("[TutorialScenePatcher] 튜토리얼 완료 기록 초기화 — 다음 1층부터 배너가 다시 표시됩니다");
        }

        /// <summary>배치 실행용 진입점 (-executeMethod): 통합 씬을 직접 열고 패치한다.</summary>
        public static void PatchIntegrationSceneBatch()
        {
            EditorSceneManager.OpenScene(IntegrationScenePath, OpenSceneMode.Single);
            PatchIntegrationScene();
        }

        [MenuItem("Game/Setup/16. Patch Tutorial into Integration Scene")]
        public static void PatchIntegrationScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != IntegrationScenePath)
            {
                throw new InvalidOperationException(
                    "Open Dev_Integration before applying the tutorial patch.");
            }

            ActionBattleController battle = FindSingle<ActionBattleController>(scene);
            Room[] rooms = ReadBattleRooms(battle);
            ActionHudPresenter hud = FindSingle<ActionHudPresenter>(scene);
            TMP_Text banner = EnsureBanner(hud.gameObject);
            TutorialFlowController flow = EnsureFlowController(scene);

            var serialized = new SerializedObject(flow);
            serialized.FindProperty("_battle").objectReferenceValue = battle;
            SerializedProperty roomsProperty = serialized.FindProperty("_rooms");
            roomsProperty.arraySize = rooms.Length;
            for (int i = 0; i < rooms.Length; i++)
            {
                roomsProperty.GetArrayElementAtIndex(i).objectReferenceValue = rooms[i];
            }

            serialized.FindProperty("_bannerText").objectReferenceValue = banner;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, IntegrationScenePath, false))
            {
                throw new InvalidOperationException(
                    "Could not save the patched Dev_Integration scene.");
            }

            Debug.Log(
                $"[TutorialScenePatcher] 튜토리얼 배너·컨트롤러 배선 완료 — 방 {rooms.Length}개 "
                + "(1층에서만 동작, 2층부터는 자동 비활성)");
        }

        /// <summary>
        /// ActionBattleController._rooms를 그대로 읽어 전투 순서를 보존한다
        /// (전투1 → 전투2 → 보스). 마지막 방이 보스 방이 아니면 씬 구성이 기대와
        /// 다른 것이므로 아무것도 바꾸지 않고 중단한다.
        /// </summary>
        private static Room[] ReadBattleRooms(ActionBattleController battle)
        {
            var serialized = new SerializedObject(battle);
            SerializedProperty property = serialized.FindProperty("_rooms");
            if (property == null || !property.isArray || property.arraySize == 0)
            {
                throw new InvalidOperationException(
                    "ActionBattleController._rooms is empty; run scene setup menu 3 first.");
            }

            var rooms = new Room[property.arraySize];
            for (int i = 0; i < rooms.Length; i++)
            {
                rooms[i] = property.GetArrayElementAtIndex(i).objectReferenceValue as Room;
                if (rooms[i] == null)
                {
                    throw new InvalidOperationException(
                        $"ActionBattleController._rooms[{i}] is missing; no Scene changes were applied.");
                }
            }

            if (!rooms[rooms.Length - 1].IsBossRoom)
            {
                throw new InvalidOperationException(
                    "The last battle room is not a boss room; no Scene changes were applied.");
            }

            return rooms;
        }

        private static TMP_Text EnsureBanner(GameObject hudCanvas)
        {
            var koreanFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(KoreanFontAssetPath);
            if (koreanFont == null)
            {
                throw new InvalidOperationException(
                    "Missing Korean TMP font: " + KoreanFontAssetPath);
            }

            Transform existing = hudCanvas.transform.Find(BannerObjectName);
            GameObject target = existing != null
                ? existing.gameObject
                : new GameObject(BannerObjectName, typeof(RectTransform));
            target.transform.SetParent(hudCanvas.transform, false);
            // 카드 모드 패널보다 나중 형제로 두어 항상 위에 그려지게 한다.
            target.transform.SetAsLastSibling();

            TMP_Text text = target.GetComponent<TextMeshProUGUI>();
            if (text == null)
            {
                text = target.AddComponent<TextMeshProUGUI>();
            }

            text.font = koreanFont;
            text.fontSize = 30f;
            text.alignment = TextAlignmentOptions.Top;
            text.color = new Color(1f, 0.92f, 0.6f, 1f);
            text.raycastTarget = false;
            text.text = string.Empty;

            RectTransform rect = text.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -14f);
            rect.sizeDelta = new Vector2(1200f, 84f);
            return text;
        }

        private static TutorialFlowController EnsureFlowController(Scene scene)
        {
            List<TutorialFlowController> found =
                FindComponents<TutorialFlowController>(scene);
            if (found.Count > 1)
            {
                throw new InvalidOperationException(
                    $"Expected at most one TutorialFlowController, found {found.Count}.");
            }

            if (found.Count == 1)
            {
                return found[0];
            }

            var flowGo = new GameObject(FlowObjectName);
            SceneManager.MoveGameObjectToScene(flowGo, scene);
            return flowGo.AddComponent<TutorialFlowController>();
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
                    $"Expected one {typeof(T).Name}, found {matches.Count}.");
            }

            return matches[0];
        }
    }
}
