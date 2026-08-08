#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Game.Core.Runtime;
using Game.UI.Cards;
using Game.UI.Cards.Demo;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class StatusEffectIconAssetTests
    {
        private const string IconRoot = "Assets/Art/UI/CardMode/Icons/";
        private const string BuilderPath =
            "Assets/Editor/CardModeDemo/CardModeDemoAssetBuilder.cs";
        private const string InlineSpriteAssetPath =
            IconRoot + "CardModeInlineStatus.asset";

        private static IEnumerable<TestCaseData> IconContracts()
        {
            yield return IconContract(
                "icon_status_burn.png",
                "12701a172db05094ba41518c29674d9c",
                "icon_status_burn",
                new Rect(15f, 11f, 35f, 42f),
                3);
            yield return IconContract(
                "icon_status_slow.png",
                "c560cb2229748564fb29aa5825b2de97",
                "icon_status_slow",
                new Rect(10f, 10f, 45f, 45f),
                4);
            yield return IconContract(
                "icon_intent_prepare.png",
                "895f08bb341a72442ab6a551136c3b8f",
                "icon_intent_prepare",
                new Rect(15f, 11f, 34f, 40f),
                6);
        }

        private static TestCaseData IconContract(
            string fileName,
            string guid,
            string spriteName,
            Rect crop,
            int minimumOpaqueColors)
        {
            return new TestCaseData(
                    fileName,
                    guid,
                    spriteName,
                    crop,
                    minimumOpaqueColors)
                .SetName($"PolishedIcon_{fileName}_RetainsProductionContract");
        }

        [TestCaseSource(nameof(IconContracts))]
        public void PolishedIcon_RetainsProductionContract(
            string fileName,
            string expectedGuid,
            string expectedSpriteName,
            Rect expectedCrop,
            int minimumOpaqueColors)
        {
            string path = IconRoot + fileName;
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;

            Assert.That(AssetDatabase.AssetPathToGUID(path), Is.EqualTo(expectedGuid));
            Assert.That(importer, Is.Not.Null, path);
            Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite));
            Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Single));
            Assert.That(importer.spritePixelsPerUnit, Is.EqualTo(100f));
            Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(importer.mipmapEnabled, Is.False);
            Assert.That(importer.alphaIsTransparency, Is.True);
            Assert.That(importer.sRGBTexture, Is.True);
            Assert.That(importer.wrapMode, Is.EqualTo(TextureWrapMode.Clamp));
            Assert.That(importer.spritePivot, Is.EqualTo(new Vector2(0.5f, 0.5f)));
            Assert.That(
                importer.textureCompression,
                Is.EqualTo(TextureImporterCompression.Uncompressed));

            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            Assert.That(sprite, Is.Not.Null, path);
            Assert.That(sprite.name, Is.EqualTo(expectedSpriteName));
            var runtimeRect = new Rect(0f, 0f, 64f, 64f);
            Assert.That(sprite.rect, Is.EqualTo(runtimeRect));
            Assert.That(
                sprite.pivot,
                Is.EqualTo(runtimeRect.size * 0.5f));
            Assert.That(sprite.pixelsPerUnit, Is.EqualTo(100f));

            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.That(
                    ImageConversion.LoadImage(
                        texture,
                        File.ReadAllBytes(Path.GetFullPath(path)),
                        false),
                    Is.True,
                    path);
                Assert.That(texture.width, Is.EqualTo(64), path);
                Assert.That(texture.height, Is.EqualTo(64), path);

                Color32[] pixels = texture.GetPixels32();
                var opaqueColors = new HashSet<uint>();
                int opaqueCount = 0;
                int chromaGreenCount = 0;
                int minX = texture.width;
                int minY = texture.height;
                int maxX = -1;
                int maxY = -1;

                for (int y = 0; y < texture.height; y++)
                for (int x = 0; x < texture.width; x++)
                {
                    Color32 pixel = pixels[y * texture.width + x];
                    if (pixel.a == 0)
                    {
                        continue;
                    }

                    opaqueCount++;
                    minX = Mathf.Min(minX, x);
                    minY = Mathf.Min(minY, y);
                    maxX = Mathf.Max(maxX, x);
                    maxY = Mathf.Max(maxY, y);
                    opaqueColors.Add(
                        ((uint)pixel.r << 16) | ((uint)pixel.g << 8) | pixel.b);
                    if (pixel.g > 200 && pixel.r < 50 && pixel.b < 50)
                    {
                        chromaGreenCount++;
                    }
                }

                Assert.That(opaqueCount, Is.GreaterThan(200), path);
                Assert.That(
                    opaqueColors.Count,
                    Is.GreaterThanOrEqualTo(minimumOpaqueColors),
                    path);
                Assert.That(chromaGreenCount, Is.Zero, path);
                Assert.That(minX, Is.GreaterThanOrEqualTo(expectedCrop.xMin), path);
                Assert.That(minY, Is.GreaterThanOrEqualTo(expectedCrop.yMin), path);
                Assert.That(maxX, Is.LessThan(expectedCrop.xMax), path);
                Assert.That(maxY, Is.LessThan(expectedCrop.yMax), path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void Builder_GuardsPolishedAndInlineAssetsFromRegeneration()
        {
            string source = File.ReadAllText(Path.GetFullPath(BuilderPath));
            Assert.That(
                source,
                Does.Contain(
                    "CreateIconIfMissing(\"Icons/icon_intent_prepare.png\""));
            Assert.That(
                source,
                Does.Contain(
                    "CreateIconIfMissing(\"Icons/icon_status_slow.png\""));
            Assert.That(
                source,
                Does.Contain(
                    "CreateIconIfMissing(\"Icons/icon_status_burn.png\""));
            Assert.That(source, Does.Contain("CreateInlineStatusSpriteAssetIfMissing();"));

            Type builder = Type.GetType(
                "Game.EditorTools.CardModeDemoAssetBuilder, Assembly-CSharp-Editor");
            Assert.That(builder, Is.Not.Null);
            MethodInfo createFileIfMissing = builder?.GetMethod(
                "CreateFileIfMissing",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(createFileIfMissing, Is.Not.Null);

            string existingPath = Path.GetTempFileName();
            string missingPath = existingPath + ".missing";
            try
            {
                bool existingCallbackInvoked = false;
                createFileIfMissing.Invoke(
                    null,
                    new object[]
                    {
                        existingPath,
                        new Action(() => existingCallbackInvoked = true)
                    });
                Assert.That(existingCallbackInvoked, Is.False);

                bool missingCallbackInvoked = false;
                createFileIfMissing.Invoke(
                    null,
                    new object[]
                    {
                        missingPath,
                        new Action(
                            () =>
                            {
                                missingCallbackInvoked = true;
                                File.WriteAllText(missingPath, "generated");
                            })
                    });
                Assert.That(missingCallbackInvoked, Is.True);
                Assert.That(File.Exists(missingPath), Is.True);
            }
            finally
            {
                File.Delete(existingPath);
                File.Delete(missingPath);
            }

            MethodInfo determineInlineAction = builder.GetMethod(
                "DetermineInlineStatusAssetBuildAction",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(determineInlineAction, Is.Not.Null);
            AssertInlineAction(
                determineInlineAction,
                atlasExists: true,
                spriteAssetExists: true,
                "Preserve");
            AssertInlineAction(
                determineInlineAction,
                atlasExists: false,
                spriteAssetExists: false,
                "Create");
            AssertInlineAction(
                determineInlineAction,
                atlasExists: true,
                spriteAssetExists: false,
                "Create");
            AssertInlineAction(
                determineInlineAction,
                atlasExists: false,
                spriteAssetExists: true,
                "FailMissingAtlas");
        }

        private static void AssertInlineAction(
            MethodInfo determine,
            bool atlasExists,
            bool spriteAssetExists,
            string expected)
        {
            object action = determine.Invoke(
                null,
                new object[] { atlasExists, spriteAssetExists });
            Assert.That(action?.ToString(), Is.EqualTo(expected));
        }

        [Test]
        public void PresentationCatalogsAndCardView_KeepPolishedIconReferences()
        {
            StatusEffectPresentationCatalog statusCatalog =
                AssetDatabase.LoadAssetAtPath<StatusEffectPresentationCatalog>(
                    "Assets/ScriptableObjects/UI/CardMode/StatusEffectPresentationCatalog.asset");
            Assert.That(statusCatalog, Is.Not.Null);

            Assert.That(
                statusCatalog.TryGetPresentation(
                    StatusEffects.BurnId,
                    out StatusEffectPresentationData burn),
                Is.True);
            Assert.That(
                AssetDatabase.GetAssetPath(burn.HudSprite),
                Is.EqualTo(IconRoot + "icon_status_burn.png"));

            Assert.That(
                statusCatalog.TryGetPresentation(
                    StatusEffects.SlowId,
                    out StatusEffectPresentationData slow),
                Is.True);
            Assert.That(
                AssetDatabase.GetAssetPath(slow.HudSprite),
                Is.EqualTo(IconRoot + "icon_status_slow.png"));

            IntentPresentationCatalog intentCatalog =
                AssetDatabase.LoadAssetAtPath<IntentPresentationCatalog>(
                    "Assets/ScriptableObjects/UI/CardMode/IntentPresentationCatalog.asset");
            Assert.That(intentCatalog, Is.Not.Null);
            Assert.That(
                intentCatalog.TryResolve(
                    IntentPresentationKey.Prepare,
                    out IntentPresentationCategory category,
                    out Sprite prepare),
                Is.True);
            Assert.That(category, Is.EqualTo(IntentPresentationCategory.Prepare));
            Assert.That(
                AssetDatabase.GetAssetPath(prepare),
                Is.EqualTo(IconRoot + "icon_intent_prepare.png"));

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Prefabs/UI/CardView.prefab");
            CardView cardView = prefab != null ? prefab.GetComponent<CardView>() : null;
            Assert.That(cardView, Is.Not.Null);
            var serializedView = new SerializedObject(cardView);
            UnityEngine.Object description = serializedView
                .FindProperty("demoDescriptionText")
                ?.objectReferenceValue;
            Assert.That(description, Is.Not.Null);
            var serializedDescription = new SerializedObject(description);
            UnityEngine.Object inlineSpriteAsset = serializedDescription
                .FindProperty("m_spriteAsset")
                ?.objectReferenceValue;
            Assert.That(inlineSpriteAsset, Is.Not.Null);
            Assert.That(
                AssetDatabase.GetAssetPath(inlineSpriteAsset),
                Is.EqualTo(InlineSpriteAssetPath));
        }
    }
}
#endif
