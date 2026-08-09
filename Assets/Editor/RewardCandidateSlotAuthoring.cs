using System;
using System.Collections.Generic;
using Game.UI;
using Game.UI.Cards;
using Game.UI.Rewards;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// 보상 후보가 전투 CardView의 시각 셸을 공유하도록 전용 Variant를 생성한다.
    /// 전투 상호작용은 비활성 CardView 대신 RewardSlotView가 단독 소유한다.
    /// </summary>
    public static class RewardCandidateSlotAuthoring
    {
        public const string CardViewPrefabPath = "Assets/Prefabs/UI/CardView.prefab";
        public const string RewardSlotPrefabPath =
            "Assets/Prefabs/UI/RewardCandidateSlotView.prefab";
        public const string RemovalRewardArtworkPath =
            "Assets/Resources/Sprites/Rewards/art_reward_card_removal.png";
        public const string RebuildMenuPath =
            "Game/Setup/20.4. Rebuild Reward Candidate Slot Prefab";

        [MenuItem(RebuildMenuPath)]
        public static void RebuildPrefab()
        {
            EnsurePrefab();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log(
                "[RewardCandidateSlotAuthoring] Reward candidate slot Prefab rebuilt.");
        }

        public static GameObject EnsurePrefab()
        {
            ConfigureRemovalRewardArtworkImporter();

            GameObject basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                CardViewPrefabPath);
            if (basePrefab == null)
            {
                throw new InvalidOperationException(
                    "Missing production card prefab: " + CardViewPrefabPath);
            }

            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(
                RewardSlotPrefabPath);
            if (existing != null
                && PrefabUtility.GetCorrespondingObjectFromSource(existing)
                    != basePrefab)
            {
                throw new InvalidOperationException(
                    "Existing reward slot Prefab must remain a CardView variant: "
                    + RewardSlotPrefabPath);
            }
            Scene previewScene = default;
            GameObject root;
            if (existing != null)
            {
                root = PrefabUtility.LoadPrefabContents(RewardSlotPrefabPath);
            }
            else
            {
                previewScene = EditorSceneManager.NewPreviewScene();
                root = PrefabUtility.InstantiatePrefab(basePrefab, previewScene)
                    as GameObject;
            }

            if (root == null)
            {
                throw new InvalidOperationException(
                    "Reward candidate slot Prefab contents could not be created.");
            }

            try
            {
                root.name = "RewardCandidateSlotView";
                CardView cardView = root.GetComponent<CardView>();
                if (cardView == null)
                {
                    throw new InvalidOperationException(
                        "The CardView base component is required.");
                }

                cardView.enabled = false;
                SetObjectActive(root, "Unavailable", false);
                SetObjectActive(root, "CombatPreviewStatusIcon", false);

                Button button = root.GetComponent<Button>();
                if (button == null)
                {
                    throw new InvalidOperationException(
                        "CardView requires a root Button component.");
                }

                UiButtonFeedback.Apply(button);

                Image artwork = RequireComponentAtPath<Image>(root, "Artwork");
                TMP_Text cost = RequireComponentAtPath<TMP_Text>(
                    root,
                    "CostBadge/Cost");
                TMP_Text slotName = RequireComponentAtPath<TMP_Text>(root, "Name");
                TMP_Text description = RequireComponentAtPath<TMP_Text>(
                    root,
                    "DescriptionPanel/Description");
                Transform costBadge = RequireTransformAtPath(root, "CostBadge");

                RewardSlotView rewardView = root.GetComponent<RewardSlotView>();
                if (rewardView == null)
                {
                    rewardView = root.AddComponent<RewardSlotView>();
                }

                if (!rewardView.InitializeModern(
                        button,
                        artwork,
                        cost,
                        slotName,
                        description,
                        costBadge.gameObject))
                {
                    throw new InvalidOperationException(
                        "RewardSlotView modern references could not be initialized.");
                }

                EditorUtility.SetDirty(cardView);
                EditorUtility.SetDirty(rewardView);
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(
                    root,
                    RewardSlotPrefabPath);
                if (saved == null)
                {
                    throw new InvalidOperationException(
                        "Reward candidate slot Prefab could not be saved: "
                        + RewardSlotPrefabPath);
                }

                return saved;
            }
            finally
            {
                if (existing != null)
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
                else if (previewScene.IsValid())
                {
                    EditorSceneManager.ClosePreviewScene(previewScene);
                }
            }
        }

        private static void ConfigureRemovalRewardArtworkImporter()
        {
            AssetDatabase.ImportAsset(
                RemovalRewardArtworkPath,
                ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(RemovalRewardArtworkPath)
                as TextureImporter;
            if (importer == null)
            {
                throw new InvalidOperationException(
                    "Card removal reward artwork importer is required: "
                    + RemovalRewardArtworkPath);
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.sRGBTexture = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        public static RewardSlotView InstantiateSlot(
            Transform parent,
            string name,
            Vector2 anchoredPosition)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                RewardSlotPrefabPath);
            if (prefab == null)
            {
                prefab = EnsurePrefab();
            }
            GameObject instance = PrefabUtility.InstantiatePrefab(prefab, parent)
                as GameObject;
            if (instance == null)
            {
                throw new InvalidOperationException(
                    "Reward candidate slot Prefab could not be instantiated.");
            }

            instance.name = name;
            RectTransform rect = instance.GetComponent<RectTransform>();
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = new Vector2(
                RewardPanelLayoutPolicy.PreferredSlotWidth,
                336f);
            RewardSlotView view = instance.GetComponent<RewardSlotView>();
            if (view == null)
            {
                throw new InvalidOperationException(
                    "Reward candidate slot instance has no RewardSlotView.");
            }

            return view;
        }

        public static bool EnsureGameSlots(
            RewardPanelPresenter rewardPanel,
            int slotCount)
        {
            if (rewardPanel == null || slotCount <= 0)
            {
                throw new ArgumentException("A reward panel and slot count are required.");
            }

            var serializedPanel = new SerializedObject(rewardPanel);
            SerializedProperty slotsProperty = serializedPanel.FindProperty("_slots");
            if (slotsProperty == null)
            {
                throw new InvalidOperationException(
                    "RewardPanelPresenter._slots could not be serialized.");
            }

            Transform parent = rewardPanel.transform;
            if (HasExpectedInstances(slotsProperty, slotCount, parent))
            {
                return false;
            }

            var oldSlots = new HashSet<GameObject>();
            for (int index = 0; index < parent.childCount; index++)
            {
                if (TryGetOwnedSlot(parent.GetChild(index), out RewardSlotView oldView))
                {
                    oldSlots.Add(oldView.gameObject);
                }
            }

            var newSlots = new RewardSlotView[slotCount];
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Replace Reward Candidate Slots");
            Undo.RecordObject(rewardPanel, "Replace Reward Candidate Slots");
            try
            {
                float spacing = RewardPanelLayoutPolicy.PreferredSlotWidth
                    + RewardPanelLayoutPolicy.MinimumGap;
                float startX = -spacing * (slotCount - 1) * 0.5f;
                for (int index = 0; index < slotCount; index++)
                {
                    newSlots[index] = InstantiateSlot(
                        parent,
                        $"RewardSlot_{index}",
                        new Vector2(startX + spacing * index, 20f));
                    Undo.RegisterCreatedObjectUndo(
                        newSlots[index].gameObject,
                        "Create Reward Candidate Slot");
                }

                slotsProperty.arraySize = slotCount;
                for (int index = 0; index < slotCount; index++)
                {
                    slotsProperty.GetArrayElementAtIndex(index).objectReferenceValue =
                        newSlots[index];
                }

                serializedPanel.ApplyModifiedProperties();
                foreach (GameObject oldSlot in oldSlots)
                {
                    Undo.DestroyObjectImmediate(oldSlot);
                }

                EditorUtility.SetDirty(rewardPanel);
                Undo.CollapseUndoOperations(undoGroup);
                return true;
            }
            catch
            {
                Undo.RevertAllDownToGroup(undoGroup);
                throw;
            }
        }

        private static bool HasExpectedInstances(
            SerializedProperty slotsProperty,
            int slotCount,
            Transform parent)
        {
            if (slotsProperty.arraySize != slotCount)
            {
                return false;
            }

            var referencedSlots = new HashSet<GameObject>();
            for (int index = 0; index < slotCount; index++)
            {
                RewardSlotView view = slotsProperty
                    .GetArrayElementAtIndex(index)
                    .objectReferenceValue as RewardSlotView;
                if (view == null
                    || view.transform.parent != parent
                    || !string.Equals(
                        view.name,
                        $"RewardSlot_{index}",
                        StringComparison.Ordinal)
                    || !referencedSlots.Add(view.gameObject)
                    || PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(
                        view.gameObject) != RewardSlotPrefabPath
                    || !HasValidInstanceReferences(view))
                {
                    return false;
                }
            }

            int ownedChildCount = 0;
            for (int index = 0; index < parent.childCount; index++)
            {
                if (!TryGetOwnedSlot(parent.GetChild(index), out RewardSlotView childView))
                {
                    continue;
                }

                ownedChildCount++;
                if (!referencedSlots.Contains(childView.gameObject))
                {
                    return false;
                }
            }

            return ownedChildCount == slotCount;
        }

        private static bool TryGetOwnedSlot(
            Transform child,
            out RewardSlotView view)
        {
            view = null;
            const string prefix = "RewardSlot_";
            if (child == null
                || !child.name.StartsWith(prefix, StringComparison.Ordinal)
                || !int.TryParse(child.name.Substring(prefix.Length), out int slotIndex)
                || slotIndex < 0
                || !string.Equals(
                    child.name,
                    prefix + slotIndex,
                    StringComparison.Ordinal))
            {
                return false;
            }

            view = child.GetComponent<RewardSlotView>();
            return view != null;
        }

        private static bool HasValidInstanceReferences(RewardSlotView view)
        {
            GameObject root = view.gameObject;
            CardView cardView = root.GetComponent<CardView>();
            Transform artwork = root.transform.Find("Artwork");
            Transform costBadge = root.transform.Find("CostBadge");
            Transform cost = root.transform.Find("CostBadge/Cost");
            Transform slotName = root.transform.Find("Name");
            Transform description = root.transform.Find(
                "DescriptionPanel/Description");
            Transform unavailable = root.transform.Find("Unavailable");
            Transform previewIcon = root.transform.Find("CombatPreviewStatusIcon");
            if (cardView == null
                || cardView.enabled
                || artwork == null
                || costBadge == null
                || cost == null
                || slotName == null
                || description == null
                || unavailable == null
                || unavailable.gameObject.activeSelf
                || previewIcon == null
                || previewIcon.gameObject.activeSelf)
            {
                return false;
            }

            var serializedView = new SerializedObject(view);
            return serializedView.FindProperty("_selectButton").objectReferenceValue
                    == root.GetComponent<Button>()
                && serializedView.FindProperty("_artworkImage").objectReferenceValue
                    == artwork.GetComponent<Image>()
                && serializedView.FindProperty("_costTmpText").objectReferenceValue
                    == cost.GetComponent<TMP_Text>()
                && serializedView.FindProperty("_nameTmpText").objectReferenceValue
                    == slotName.GetComponent<TMP_Text>()
                && serializedView.FindProperty("_descriptionTmpText").objectReferenceValue
                    == description.GetComponent<TMP_Text>()
                && serializedView.FindProperty("_costBadgeRoot").objectReferenceValue
                    == costBadge.gameObject;
        }

        private static T RequireComponentAtPath<T>(GameObject root, string path)
            where T : Component
        {
            Transform target = RequireTransformAtPath(root, path);
            T component = target.GetComponent<T>();
            if (component != null)
            {
                return component;
            }

            throw new InvalidOperationException(
                $"{root.name}/{path} has no {typeof(T).Name}.");
        }

        private static Transform RequireTransformAtPath(GameObject root, string path)
        {
            Transform target = root.transform.Find(path);
            if (target != null)
            {
                return target;
            }

            throw new InvalidOperationException(
                $"{root.name} has no child path '{path}'.");
        }

        private static void SetObjectActive(
            GameObject root,
            string path,
            bool active)
        {
            RequireTransformAtPath(root, path).gameObject.SetActive(active);
        }
    }
}
