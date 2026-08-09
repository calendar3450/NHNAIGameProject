using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Game.Cards;
using Game.Cards.Presentation;
using Game.Core.Runtime;
using Game.Enemies;
using Game.UI.Cards.Demo;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;

namespace Game.EditorTools
{
    /// <summary>
    /// Reproducibly creates the small pixel-art UI sprites and presentation catalogs
    /// used by the card-mode demo. User-authored card artwork is never overwritten.
    /// </summary>
    public static class CardModeDemoAssetBuilder
    {
        private const string Root = "Assets/Art/UI/CardMode";
        private const string UiAssetRoot = "Assets/ScriptableObjects/UI/CardMode";
        private const string FontPath = "Assets/Art/Fonts/NanumGothic-Regular.ttf";
        private const string DemoFontPath = "Assets/Art/Fonts/NanumGothic CardDemo SDF.asset";
        private const string InlineAtlasPath = Root + "/Icons/CardModeInlineStatus.png";
        private const string InlineSpriteAssetPath =
            "Assets/Art/UI/CardMode/Icons/CardModeInlineStatus.asset";
        private const string GeneratedHudSpriteSheetPath =
            Root + "/Source/card_mode_combat_hud_sprite_sheet.png";

        private static readonly Color32 Transparent = new Color32(0, 0, 0, 0);
        private static readonly Color32 Outline = Hex("151A24");
        private static readonly Color32 Panel = Hex("283244");
        private static readonly Color32 PanelLight = Hex("3B4A62");
        private static readonly Color32 PanelShadow = Hex("1C2330");
        private static readonly Color32 Health = Hex("D94A4A");
        private static readonly Color32 Block = Hex("4FA3C7");
        private static readonly Color32 Gold = Hex("E6B84A");
        private static readonly Color32 Danger = Hex("FF6B4A");
        private static readonly Color32 Buff = Hex("4EBF78");
        private static readonly Color32 Debuff = Hex("9B5DE5");

        private static readonly string[] RequiredCardUiTexts =
        {
            "카드 제거",
            "영구 덱에서 카드 1장을 선택해 제거합니다.",
            "영구 제거할 카드 선택",
            "선택한 카드를 영구 제거하시겠습니까?",
            "기본 공격 슬롯은 최소 1장 필요합니다.",
            "덱의 마지막 카드는 제거할 수 없습니다.",
            "기본 공격 슬롯이 없어 제거할 수 없습니다.",
            "이 카드는 지금 제거할 수 없습니다.",
            "둔화 적용"
        };

        [MenuItem("Game/Setup/4. Build Card Mode Demo Assets")]
        public static void Build()
        {
            EnsureFolder(Root + "/Hud");
            EnsureFolder(Root + "/Icons");
            EnsureFolder(Root + "/Source");
            EnsureFolder(Root + "/Cards");
            EnsureFolder(Root + "/Common");
            EnsureFolder(UiAssetRoot);

            CreateSprites();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            CreateCatalogs();
            CreateDedicatedFont();
            CreateInlineStatusSpriteAssetIfMissing();
            ConnectCardArtwork();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("[CardModeDemoAssetBuilder] Card-mode demo assets are ready.");
        }

        [MenuItem("Game/Setup/4.1 Repair Card Demo TMP Font")]
        public static void RepairDedicatedFont()
        {
            CreateDedicatedFont();
            Debug.Log(
                "[CardModeDemoAssetBuilder] Card demo TMP font is repaired.");
        }

        private static void CreateSprites()
        {
            CreatePanel("Hud/ui_cardmode_combatant_frame.png", 128, 128, 16, Panel, PanelLight);
            CreatePanel("Hud/ui_cardmode_health_bg.png", 64, 16, 4, PanelShadow, Panel);
            CreatePanel("Hud/ui_cardmode_health_fill.png", 64, 16, 4, Health, Health);
            CreateFrame("Hud/ui_cardmode_health_frame.png", 64, 16, 3, Outline);
            CreateFrame("Hud/ui_cardmode_block_frame.png", 96, 24, 4, Block);
            CreateGlow("Hud/ui_cardmode_block_glow.png", 384, 96, Block);
            CreateFrame("Hud/ui_cardmode_status_buff_frame.png", 72, 72, 5, Buff);
            CreateFrame("Hud/ui_cardmode_status_debuff_frame.png", 72, 72, 5, Debuff);

            CreateGeneratedHudIcon("Icons/icon_intent_attack.png", HudSpriteSheetQuadrant.TopLeft);
            CreateGeneratedHudIcon("Icons/icon_intent_defense.png", HudSpriteSheetQuadrant.TopRight);
            CreateIconIfMissing("Icons/icon_intent_prepare.png", Gold, IconKind.Hourglass);
            CreateIcon("Icons/icon_intent_slow.png", Debuff, IconKind.Clock);
            CreateIcon("Icons/icon_intent_burn.png", Danger, IconKind.Flame);
            CreateGeneratedHudIcon("Icons/icon_block_shield.png", HudSpriteSheetQuadrant.BottomLeft);
            CreateGeneratedHudIcon("Icons/icon_block_shield_broken.png", HudSpriteSheetQuadrant.BottomRight);
            CreateIconIfMissing("Icons/icon_status_slow.png", Debuff, IconKind.Clock);
            CreateIconIfMissing("Icons/icon_status_burn.png", Danger, IconKind.Flame);
            CreateIcon("Icons/icon_energy.png", Gold, IconKind.Bolt);

            CreatePanel("Cards/ui_card_frame_common.png", 256, 384, 12, Panel, PanelLight);
            CreatePanel("Cards/ui_card_description_panel.png", 64, 32, 8, PanelShadow, Panel);
            CreateIcon("Cards/ui_card_cost_badge.png", Gold, IconKind.Coin);

            CreatePile("Common/ui_pile_discard.png", false);
            CreateFrame("Common/ui_pile_empty.png", 192, 256, 5, PanelLight);
            CreatePanel("Common/ui_tooltip_panel.png", 96, 96, 16, Panel, PanelLight);
            CreatePanel("Common/ui_modal_panel.png", 128, 128, 24, Panel, PanelLight);
            CreateIcon("Common/icon_modal_close.png", Danger, IconKind.Close, 48);
            CreatePanel("Common/ui_scroll_track.png", 16, 64, 6, PanelShadow, Panel);
            CreatePanel("Common/ui_scroll_thumb.png", 16, 32, 6, PanelLight, Gold);
            CreatePanel("Common/ui_turn_end_button.png", 128, 64, 16, Panel, Gold);
            CreatePanel("Common/ui_action_popup_panel.png", 96, 48, 12, Panel, Danger);
            CreateIcon("Common/icon_missing_asset.png", Danger, IconKind.Missing);
        }

        private static void CreateCatalogs()
        {
            Sprite missing = LoadSprite(Root + "/Common/icon_missing_asset.png");
            var visualStyle = LoadOrCreate<CardModeVisualStyle>(
                UiAssetRoot + "/CardModeVisualStyle.asset");
            visualStyle.ConfigureBlockFeedback(
                LoadSprite(Root + "/Icons/icon_block_shield.png"),
                LoadSprite(Root + "/Icons/icon_block_shield_broken.png"),
                0.18f);
            EditorUtility.SetDirty(visualStyle);

            var enemyCatalog = LoadOrCreate<EnemyCardViewCatalog>(
                UiAssetRoot + "/EnemyCardViewCatalog.asset");
            enemyCatalog.Configure(
                missing,
                new[]
                {
                    // Keep card portraits on the first frame used by each action-mode visual.
                    new EnemyCardViewCatalog.Entry(
                        "enemy-normal-1",
                        LoadSpriteFrame(
                            "Assets/Art/Sprites/Enemies/golem_turret_idle_sheet.png",
                            "golem_turret_idle_0")),
                    new EnemyCardViewCatalog.Entry(
                        "enemy-territory-1",
                        LoadSpriteFrame(
                            "Assets/Art/Sprites/Enemies/watcher_core_idle_sheet.png",
                            "watcher_core_idle_0")),
                    new EnemyCardViewCatalog.Entry(
                        "enemy-chaser-1",
                        LoadSpriteFrame(
                            "Assets/Art/Sprites/Enemies/boss_idol_idle_sheet.png",
                            "boss_idol_idle_0")),
                    new EnemyCardViewCatalog.Entry(
                        "enemy-boss-1",
                        LoadSpriteFrame(
                            "Assets/Art/Sprites/Enemies/boss_idol_idle_sheet.png",
                            "boss_idol_idle_0")),
                    new EnemyCardViewCatalog.Entry(
                        "enemy-sentinel-1",
                        LoadSpriteFrame(
                            "Assets/Art/Sprites/Enemies/sentinel_statue_idle_sheet.png",
                            "sentinel_statue_idle_0")),
                    new EnemyCardViewCatalog.Entry(
                        "enemy-wisp-1",
                        LoadSpriteFrame(
                            "Assets/Art/Sprites/Enemies/flame_wisp_idle_sheet.png",
                            "flame_wisp_idle_0")),
                    new EnemyCardViewCatalog.Entry(
                        "enemy.colossus",
                        LoadSpriteFrame(
                            "Assets/Art/Sprites/Enemies/bronze_colossus_idle_sheet.png",
                            "bronze_colossus_idle_0")),
                    new EnemyCardViewCatalog.Entry(
                        "enemy.tortoise",
                        LoadSpriteFrame(
                            "Assets/Art/Sprites/Enemies/stone_tortoise_idle_sheet.png",
                            "stone_tortoise_idle_0")),
                    new EnemyCardViewCatalog.Entry(
                        "enemy.acolyte",
                        LoadSpriteFrame(
                            "Assets/Art/Sprites/Enemies/cursed_acolyte_idle_sheet.png",
                            "cursed_acolyte_idle_0")),
                    new EnemyCardViewCatalog.Entry(
                        "enemy.monk",
                        LoadSpriteFrame(
                            "Assets/Art/Sprites/Enemies/barrier_monk_idle_sheet.png",
                            "barrier_monk_idle_0")),
                    new EnemyCardViewCatalog.Entry(
                        "enemy.censer",
                        LoadSpriteFrame(
                            "Assets/Art/Sprites/Enemies/chill_censer_idle_sheet.png",
                            "chill_censer_idle_0")),
                    new EnemyCardViewCatalog.Entry(
                        "enemy.ballista",
                        LoadSpriteFrame(
                            "Assets/Art/Sprites/Enemies/ballista_statue_idle_sheet.png",
                            "ballista_statue_idle_0")),
                    new EnemyCardViewCatalog.Entry(
                        "boss.warlord",
                        LoadSpriteFrame(
                            "Assets/Art/Sprites/Enemies/boss_warlord_idle_sheet.png",
                            "boss_warlord_idle_0"))
                });
            EditorUtility.SetDirty(enemyCatalog);

            var intentCatalog = LoadOrCreate<IntentPresentationCatalog>(
                UiAssetRoot + "/IntentPresentationCatalog.asset");
            intentCatalog.Configure(
                missing,
                new[]
                {
                    new IntentPresentationCatalog.Entry(IntentPresentationKey.Attack, IntentPresentationCategory.Attack, LoadSprite(Root + "/Icons/icon_intent_attack.png")),
                    new IntentPresentationCatalog.Entry(IntentPresentationKey.Defense, IntentPresentationCategory.Defense, LoadSprite(Root + "/Icons/icon_intent_defense.png")),
                    new IntentPresentationCatalog.Entry(IntentPresentationKey.Prepare, IntentPresentationCategory.Prepare, LoadSprite(Root + "/Icons/icon_intent_prepare.png")),
                    new IntentPresentationCatalog.Entry(IntentPresentationKey.Slow, IntentPresentationCategory.Slow, LoadSprite(Root + "/Icons/icon_intent_slow.png")),
                    new IntentPresentationCatalog.Entry(IntentPresentationKey.Burn, IntentPresentationCategory.Burn, LoadSprite(Root + "/Icons/icon_intent_burn.png")),
                    new IntentPresentationCatalog.Entry(IntentPresentationKey.ModeSeal, IntentPresentationCategory.ModeSeal, LoadSprite(Root + "/Icons/icon_intent_harmful.png"))
                });
            EditorUtility.SetDirty(intentCatalog);

            var statusCatalog = LoadOrCreate<StatusEffectPresentationCatalog>(
                UiAssetRoot + "/StatusEffectPresentationCatalog.asset");
            statusCatalog.Entries = new[]
            {
                new StatusEffectPresentationData
                {
                    StatusEffectId = StatusEffects.SlowId,
                    DisplayName = "둔화",
                    Description = "대상이 가하는 피해가 25% 감소합니다.",
                    Polarity = StatusEffectPolarity.Debuff,
                    HudSprite = LoadSprite(Root + "/Icons/icon_status_slow.png"),
                    InlineSpriteName = "status_slow",
                    DisplayPriority = 100,
                    CounterDisplayMode = StatusEffectCounterDisplayMode.Duration
                },
                new StatusEffectPresentationData
                {
                    StatusEffectId = StatusEffects.BurnId,
                    DisplayName = "화상",
                    Description = "남은 턴 동안 지속 피해를 받습니다.",
                    Polarity = StatusEffectPolarity.Debuff,
                    HudSprite = LoadSprite(Root + "/Icons/icon_status_burn.png"),
                    InlineSpriteName = "status_burn",
                    DisplayPriority = 90,
                    CounterDisplayMode = StatusEffectCounterDisplayMode.Strength
                }
            };
            EditorUtility.SetDirty(statusCatalog);
        }

        private static void CreateDedicatedFont()
        {
            Font source = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            if (source == null)
            {
                throw new InvalidOperationException("NanumGothic source font is missing.");
            }

            TMP_FontAsset fontAsset =
                AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DemoFontPath);
            if (fontAsset == null)
            {
                fontAsset = TMP_FontAsset.CreateFontAsset(source);
                fontAsset.name = "NanumGothic CardDemo SDF";
                AssetDatabase.CreateAsset(fontAsset, DemoFontPath);
            }
            else if (fontAsset.sourceFontFile != source)
            {
                throw new InvalidOperationException(
                    "Card demo TMP font source does not match NanumGothic-Regular.ttf.");
            }

            fontAsset.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            fontAsset.isMultiAtlasTexturesEnabled = true;

            var serializedFont = new SerializedObject(fontAsset);
            SerializedProperty clearDynamicDataOnBuild =
                serializedFont.FindProperty("m_ClearDynamicDataOnBuild");
            if (clearDynamicDataOnBuild == null)
            {
                throw new InvalidOperationException(
                    "TMP font no longer exposes m_ClearDynamicDataOnBuild.");
            }

            clearDynamicDataOnBuild.boolValue = false;
            serializedFont.ApplyModifiedPropertiesWithoutUndo();

            string requiredText = CollectRequiredCardUiText();
            bool alreadyContainsRequiredText = fontAsset.HasCharacters(
                requiredText,
                out _,
                searchFallbacks: false,
                tryAddCharacter: false);
            if (!alreadyContainsRequiredText)
            {
                fontAsset.TryAddCharacters(requiredText, out _);
                if (!fontAsset.HasCharacters(
                        requiredText,
                        out uint[] missingAfterGeneration,
                        searchFallbacks: false,
                        tryAddCharacter: false))
                {
                    throw new InvalidOperationException(
                        "NanumGothic cannot generate required card UI glyphs: "
                        + string.Join(", ", missingAfterGeneration));
                }
            }

            PersistFontSubAssets(fontAsset);
            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssetIfDirty(fontAsset);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(
                DemoFontPath,
                ImportAssetOptions.ForceSynchronousImport
                | ImportAssetOptions.ForceUpdate);

            TMP_FontAsset reloaded =
                AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DemoFontPath);
            uint[] missingUnicodes = null;
            bool hasAllCharacters = reloaded != null
                && reloaded.HasCharacters(
                    requiredText,
                    out missingUnicodes,
                    searchFallbacks: false,
                    tryAddCharacter: false);
            if (!hasAllCharacters)
            {
                string missing = missingUnicodes == null
                    ? "font asset failed to reload"
                    : string.Join(", ", missingUnicodes);
                throw new InvalidOperationException(
                    "Saved card demo TMP font is missing glyphs: " + missing);
            }
        }

        private static string CollectRequiredCardUiText()
        {
            StatusEffectPresentationCatalog statusCatalog =
                AssetDatabase.LoadAssetAtPath<StatusEffectPresentationCatalog>(
                    UiAssetRoot + "/StatusEffectPresentationCatalog.asset");
            if (statusCatalog == null)
            {
                throw new InvalidOperationException(
                    "StatusEffectPresentationCatalog is missing.");
            }

            var descriptionGenerator =
                new CardEffectDescriptionGenerator(statusCatalog);
            var builder = new StringBuilder();
            string[] cardPaths = AssetDatabase.FindAssets(
                    "t:CardData",
                    new[] { "Assets/ScriptableObjects/Cards" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();
            for (int index = 0; index < cardPaths.Length; index++)
            {
                CardData card =
                    AssetDatabase.LoadAssetAtPath<CardData>(cardPaths[index]);
                if (card == null)
                {
                    throw new InvalidOperationException(
                        "CardData failed to load: " + cardPaths[index]);
                }

                builder.Append(card.DisplayName);
                builder.Append(card.Description);
                if (!card.IsPlayable)
                {
                    continue;
                }

                if (!descriptionGenerator.TryGenerate(
                        card,
                        out string generatedDescription,
                        out string error))
                {
                    throw new InvalidOperationException(
                        $"Card description generation failed for {card.Id}: {error}");
                }

                builder.Append(generatedDescription);
            }

            for (int index = 0; index < RequiredCardUiTexts.Length; index++)
            {
                builder.Append(RequiredCardUiTexts[index]);
            }

            return new string(builder
                .ToString()
                .Distinct()
                .OrderBy(character => character)
                .ToArray());
        }

        private static void PersistFontSubAssets(TMP_FontAsset fontAsset)
        {
            Material material = fontAsset.material;
            if (material != null && !AssetDatabase.Contains(material))
            {
                AssetDatabase.AddObjectToAsset(material, fontAsset);
            }

            Texture2D[] atlases = fontAsset.atlasTextures;
            for (int index = 0; index < atlases.Length; index++)
            {
                Texture2D atlas = atlases[index];
                if (atlas == null)
                {
                    continue;
                }

                if (!AssetDatabase.Contains(atlas))
                {
                    AssetDatabase.AddObjectToAsset(atlas, fontAsset);
                }

                EditorUtility.SetDirty(atlas);
            }

            if (material != null)
            {
                EditorUtility.SetDirty(material);
            }
        }

        private static void ConnectCardArtwork()
        {
            var mappings = new Dictionary<string, CardArtworkMapping>
            {
                ["card.basic_attack.sniper"] =
                    new CardArtworkMapping("art_card_basic_attack_sniper.png", "저격총 사격"),
                ["card.basic_attack.shotgun"] =
                    new CardArtworkMapping("art_card_basic_attack_shotgun.png", "산탄총 사격"),
                ["card.basic_attack.grenade_launcher"] =
                    new CardArtworkMapping(
                        "art_card_basic_attack_grenade_launcher.png",
                        "유탄 발사기 사격"),
                ["card.basic_attack.rifle"] =
                    new CardArtworkMapping("art_card_basic_attack_rifle.png", "소총 사격"),
                ["card.basic_attack.flamethrower"] =
                    new CardArtworkMapping("art_card_basic_attack_flamethrower.png", "화염 방사"),
                ["card.basic_defense"] =
                    new CardArtworkMapping("art_card_basic_defense.png", "기본 방어"),
                ["card.extra_draw"] =
                    new CardArtworkMapping("art_card_extra_draw.png", "추가 드로우"),
                ["card.slow"] =
                    new CardArtworkMapping("art_card_slow.png", "둔화")
            };

            foreach (KeyValuePair<string, CardArtworkMapping> mapping in mappings)
            {
                CardData card = AssetDatabase.LoadAssetAtPath<CardData>(
                    "Assets/ScriptableObjects/Cards/" + mapping.Key + ".asset");
                Sprite artwork = LoadSprite(
                    Root + "/Cards/Artwork/" + mapping.Value.FileName);
                if (card == null || artwork == null)
                {
                    throw new InvalidOperationException("Missing card or artwork for " + mapping.Key + ".");
                }

                card.Artwork = artwork;
                EditorUtility.SetDirty(card);
            }
        }

        private static void CreateInlineStatusSpriteAsset()
        {
            string slowIconPath = Root + "/Icons/icon_status_slow.png";
            string burnIconPath = Root + "/Icons/icon_status_burn.png";
            Texture2D slow = LoadPng(slowIconPath);
            Texture2D burn = LoadPng(burnIconPath);
            var atlas = new Texture2D(128, 64, TextureFormat.RGBA32, false);
            atlas.SetPixels32(new Color32[128 * 64]);
            atlas.SetPixels32(0, 0, 64, 64, slow.GetPixels32());
            atlas.SetPixels32(64, 0, 64, 64, burn.GetPixels32());
            atlas.Apply(false, false);
            File.WriteAllBytes(Path.GetFullPath(InlineAtlasPath), atlas.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(slow);
            UnityEngine.Object.DestroyImmediate(burn);
            UnityEngine.Object.DestroyImmediate(atlas);
            AssetDatabase.ImportAsset(
                InlineAtlasPath,
                ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(InlineAtlasPath);
            importer.textureType = TextureImporterType.Default;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();

            Texture2D atlasTexture =
                AssetDatabase.LoadAssetAtPath<Texture2D>(InlineAtlasPath);
            Sprite slowSprite = LoadSprite(slowIconPath);
            Sprite burnSprite = LoadSprite(burnIconPath);
            if (slowSprite == null || burnSprite == null)
            {
                throw new InvalidOperationException(
                    "Inline status source sprites are missing after import.");
            }

            TMP_SpriteAsset spriteAsset =
                ScriptableObject.CreateInstance<TMP_SpriteAsset>();
            spriteAsset.name = "CardModeInlineStatus";
            spriteAsset.spriteSheet = atlasTexture;
            spriteAsset.spriteGlyphTable.Clear();
            spriteAsset.spriteCharacterTable.Clear();
            AddSpriteCharacter(
                spriteAsset,
                0,
                "status_slow",
                new GlyphRect(0, 0, 64, 64),
                slowSprite);
            AddSpriteCharacter(
                spriteAsset,
                1,
                "status_burn",
                new GlyphRect(64, 0, 64, 64),
                burnSprite);
            Shader shader = Shader.Find("TextMeshPro/Sprite");
            var material = new Material(shader)
            {
                name = "CardModeInlineStatus Material",
                mainTexture = atlasTexture
            };
            spriteAsset.material = material;
            FieldInfo versionField = typeof(TMP_Asset).GetField(
                "m_Version",
                BindingFlags.Instance | BindingFlags.NonPublic);
            versionField?.SetValue(spriteAsset, "1.1.0");
            AssetDatabase.CreateAsset(spriteAsset, InlineSpriteAssetPath);
            AssetDatabase.AddObjectToAsset(material, spriteAsset);
            spriteAsset.UpdateLookupTables();
            EditorUtility.SetDirty(spriteAsset);
        }

        private static void CreateInlineStatusSpriteAssetIfMissing()
        {
            bool atlasExists = File.Exists(Path.GetFullPath(InlineAtlasPath));
            TMP_SpriteAsset spriteAsset =
                AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(InlineSpriteAssetPath);
            InlineStatusAssetBuildAction action =
                DetermineInlineStatusAssetBuildAction(
                    atlasExists,
                    spriteAsset != null);
            if (action == InlineStatusAssetBuildAction.Preserve)
            {
                return;
            }

            if (action == InlineStatusAssetBuildAction.FailMissingAtlas)
            {
                throw new InvalidOperationException(
                    "The inline status sprite asset exists but its atlas is missing. "
                    + "Refusing to recreate the serialized asset and change its GUID.");
            }

            CreateInlineStatusSpriteAsset();
        }

        private static InlineStatusAssetBuildAction
            DetermineInlineStatusAssetBuildAction(
                bool atlasExists,
                bool spriteAssetExists)
        {
            if (atlasExists && spriteAssetExists)
            {
                return InlineStatusAssetBuildAction.Preserve;
            }

            return spriteAssetExists
                ? InlineStatusAssetBuildAction.FailMissingAtlas
                : InlineStatusAssetBuildAction.Create;
        }

        private static void AddSpriteCharacter(
            TMP_SpriteAsset asset,
            uint index,
            string name,
            GlyphRect rect,
            Sprite sourceSprite)
        {
            var metrics = new GlyphMetrics(64f, 64f, 0f, 56f, 64f);
            var glyph = new TMP_SpriteGlyph(index, metrics, rect, 1f, 0);
            // TextMeshPro reads this source reference while building sprite geometry.
            // A glyph with only atlas coordinates serializes successfully but fails at render time.
            glyph.sprite = sourceSprite;
            var character = new TMP_SpriteCharacter(0xFFFEu, glyph)
            {
                name = name
            };
            asset.spriteGlyphTable.Add(glyph);
            asset.spriteCharacterTable.Add(character);
        }

        private static Texture2D LoadPng(string path)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(
                    texture,
                    File.ReadAllBytes(Path.GetFullPath(path)),
                    false))
            {
                UnityEngine.Object.DestroyImmediate(texture);
                throw new InvalidOperationException("Could not read " + path + ".");
            }

            return texture;
        }

        private static void CreatePanel(string relativePath, int width, int height, int border, Color32 fill, Color32 highlight)
        {
            WriteSprite(relativePath, width, height, new Vector4(border, border, border, border), pixels =>
            {
                Fill(pixels, width, height, fill);
                DrawBorder(pixels, width, height, border, Outline);
                FillRect(pixels, width, 2, height - border, width - 4, height - 2, highlight);
                CutCorners(pixels, width, height, Math.Max(2, border / 2));
            });
        }

        private static void CreateFrame(string relativePath, int width, int height, int thickness, Color32 color)
        {
            WriteSprite(relativePath, width, height, new Vector4(thickness, thickness, thickness, thickness), pixels =>
            {
                Fill(pixels, width, height, Transparent);
                DrawBorder(pixels, width, height, thickness, color);
                CutCorners(pixels, width, height, Math.Max(2, thickness));
            });
        }

        private static void CreateGlow(string relativePath, int width, int height, Color32 color)
        {
            WriteSprite(relativePath, width, height, Vector4.zero, pixels =>
            {
                Fill(pixels, width, height, Transparent);
                float cx = width * 0.5f;
                float cy = height * 0.5f;
                for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    float nx = Mathf.Abs(x - cx) / cx;
                    float ny = Mathf.Abs(y - cy) / cy;
                    byte alpha = (byte)(Mathf.Clamp01(1f - Mathf.Max(nx, ny)) * 110f);
                    pixels[y * width + x] = new Color32(color.r, color.g, color.b, alpha);
                }
            });
        }

        private static void CreatePile(string relativePath, bool empty)
        {
            WriteSprite(relativePath, 192, 256, Vector4.zero, pixels =>
            {
                Fill(pixels, 192, 256, Transparent);
                if (!empty)
                {
                    FillRect(pixels, 192, 22, 24, 178, 238, PanelShadow);
                    DrawRectOutline(pixels, 192, 22, 24, 178, 238, 5, Outline);
                    FillRect(pixels, 192, 10, 10, 166, 226, Panel);
                    DrawRectOutline(pixels, 192, 10, 10, 166, 226, 5, Gold);
                }
            });
        }

        private static void CreateIcon(string relativePath, Color32 color, IconKind kind, int size = 64)
        {
            WriteSprite(relativePath, size, size, Vector4.zero, pixels =>
            {
                Fill(pixels, size, size, Transparent);
                int s = size;
                switch (kind)
                {
                    case IconKind.IntentSword:
                        DrawPixelSword(pixels, s, color);
                        break;
                    case IconKind.IntentShield:
                        DrawIntentShield(pixels, s, color);
                        break;
                    case IconKind.BlockShield:
                        DrawBlockShield(pixels, s, color, broken: false);
                        break;
                    case IconKind.BrokenBlockShield:
                        DrawBlockShield(pixels, s, color, broken: true);
                        break;
                    case IconKind.Hourglass:
                        DrawRectOutline(pixels, s, s / 4, s / 5, s / 2, s * 3 / 5, 5, color);
                        FillTriangle(pixels, s, s / 3, s * 2 / 3, s * 2 / 3, s * 2 / 3, s / 2, s / 2, color);
                        FillTriangle(pixels, s, s / 3, s / 3, s * 2 / 3, s / 3, s / 2, s / 2, color);
                        break;
                    case IconKind.Clock:
                        DrawCircle(pixels, s, s / 2, s / 2, s / 3, 6, color);
                        DrawLine(pixels, s, s / 2, s / 2, s / 2, s * 2 / 3, 5, color);
                        DrawLine(pixels, s, s / 2, s / 2, s * 2 / 3, s / 2, 5, color);
                        break;
                    case IconKind.Flame:
                        FillTriangle(pixels, s, s / 2, s * 4 / 5, s / 4, s / 4, s * 3 / 4, s / 4, color);
                        FillTriangle(pixels, s, s / 2, s * 3 / 5, s * 2 / 5, s / 5, s * 3 / 5, s / 5, Gold);
                        break;
                    case IconKind.Bolt:
                        FillTriangle(pixels, s, s * 3 / 5, s * 5 / 6, s / 5, s / 2, s * 3 / 5, s / 2, color);
                        FillTriangle(pixels, s, s * 2 / 5, s / 6, s * 4 / 5, s / 2, s * 2 / 5, s / 2, color);
                        break;
                    case IconKind.Coin:
                        DrawCircle(pixels, s, s / 2, s / 2, s * 2 / 5, s / 5, color);
                        DrawCircle(pixels, s, s / 2, s / 2, s * 2 / 5, 4, Outline);
                        break;
                    case IconKind.Close:
                        DrawLine(pixels, s, s / 4, s / 4, s * 3 / 4, s * 3 / 4, 6, color);
                        DrawLine(pixels, s, s * 3 / 4, s / 4, s / 4, s * 3 / 4, 6, color);
                        break;
                    case IconKind.Up:
                    case IconKind.Down:
                        int direction = kind == IconKind.Up ? 1 : -1;
                        int centerY = s / 2;
                        DrawLine(pixels, s, s / 2, centerY + direction * s / 4, s / 2, centerY - direction * s / 4, 7, color);
                        DrawLine(pixels, s, s / 2, centerY + direction * s / 4, s / 3, centerY + direction * s / 12, 7, color);
                        DrawLine(pixels, s, s / 2, centerY + direction * s / 4, s * 2 / 3, centerY + direction * s / 12, 7, color);
                        break;
                    default:
                        DrawRectOutline(pixels, s, s / 5, s / 5, s * 3 / 5, s * 3 / 5, 5, color);
                        DrawLine(pixels, s, s / 3, s / 3, s * 2 / 3, s * 2 / 3, 5, color);
                        DrawLine(pixels, s, s * 2 / 3, s / 3, s / 3, s * 2 / 3, 5, color);
                        break;
                }
            });
        }

        private static void CreateIconIfMissing(
            string relativePath,
            Color32 color,
            IconKind kind,
            int size = 64)
        {
            string path = Path.GetFullPath(Root + "/" + relativePath);
            CreateFileIfMissing(
                path,
                () => CreateIcon(relativePath, color, kind, size));
        }

        private static void CreateFileIfMissing(string path, Action create)
        {
            if (File.Exists(path))
            {
                return;
            }

            create();
        }

        private static void CreateGeneratedHudIcon(
            string relativePath,
            HudSpriteSheetQuadrant quadrant)
        {
            string sourcePath = Path.GetFullPath(GeneratedHudSpriteSheetPath);
            if (!File.Exists(sourcePath))
            {
                throw new InvalidOperationException(
                    "The generated card-mode HUD sprite sheet is missing: "
                    + GeneratedHudSpriteSheetPath);
            }

            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(source, File.ReadAllBytes(sourcePath), false))
            {
                UnityEngine.Object.DestroyImmediate(source);
                throw new InvalidOperationException(
                    "The generated card-mode HUD sprite sheet could not be read: "
                    + GeneratedHudSpriteSheetPath);
            }

            int halfWidth = source.width / 2;
            int halfHeight = source.height / 2;
            int originX = quadrant == HudSpriteSheetQuadrant.TopRight
                || quadrant == HudSpriteSheetQuadrant.BottomRight
                ? halfWidth
                : 0;
            int originY = quadrant == HudSpriteSheetQuadrant.TopLeft
                || quadrant == HudSpriteSheetQuadrant.TopRight
                ? halfHeight
                : 0;

            WriteSprite(relativePath, 64, 64, Vector4.zero, pixels =>
            {
                for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    int sourceX = originX + Mathf.Min(
                        halfWidth - 1,
                        Mathf.FloorToInt((x + 0.5f) * halfWidth / 64f));
                    int sourceY = originY + Mathf.Min(
                        halfHeight - 1,
                        Mathf.FloorToInt((y + 0.5f) * halfHeight / 64f));
                    pixels[y * 64 + x] = source.GetPixel(sourceX, sourceY);
                }
            });
            UnityEngine.Object.DestroyImmediate(source);
        }

        private static void WriteSprite(string relativePath, int width, int height, Vector4 border, Action<Color32[]> draw)
        {
            string path = Root + "/" + relativePath;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color32[width * height];
            draw(pixels);
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            File.WriteAllBytes(Path.GetFullPath(path), texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.spriteBorder = border;
            importer.SaveAndReimport();
        }

        private static void Fill(Color32[] pixels, int width, int height, Color32 color)
        {
            for (int index = 0; index < pixels.Length; index++) pixels[index] = color;
        }

        private static void FillRect(Color32[] pixels, int width, int x, int y, int rectWidth, int rectHeight, Color32 color)
        {
            int height = pixels.Length / width;
            for (int py = Mathf.Max(0, y); py < Mathf.Min(height, y + rectHeight); py++)
            for (int px = Mathf.Max(0, x); px < Mathf.Min(width, x + rectWidth); px++)
                pixels[py * width + px] = color;
        }

        private static void DrawBorder(Color32[] pixels, int width, int height, int border, Color32 color)
        {
            FillRect(pixels, width, 0, 0, width, border, color);
            FillRect(pixels, width, 0, height - border, width, border, color);
            FillRect(pixels, width, 0, 0, border, height, color);
            FillRect(pixels, width, width - border, 0, border, height, color);
        }

        private static void DrawRectOutline(Color32[] pixels, int width, int x, int y, int rectWidth, int rectHeight, int thickness, Color32 color)
        {
            FillRect(pixels, width, x, y, rectWidth, thickness, color);
            FillRect(pixels, width, x, y + rectHeight - thickness, rectWidth, thickness, color);
            FillRect(pixels, width, x, y, thickness, rectHeight, color);
            FillRect(pixels, width, x + rectWidth - thickness, y, thickness, rectHeight, color);
        }

        private static void CutCorners(Color32[] pixels, int width, int height, int amount)
        {
            for (int y = 0; y < amount; y++)
            for (int x = 0; x < amount - y; x++)
            {
                pixels[y * width + x] = Transparent;
                pixels[y * width + (width - 1 - x)] = Transparent;
                pixels[(height - 1 - y) * width + x] = Transparent;
                pixels[(height - 1 - y) * width + (width - 1 - x)] = Transparent;
            }
        }

        private static void CutBottomShield(Color32[] pixels, int size)
        {
            for (int y = 0; y < size / 3; y++)
            {
                int cut = y / 2;
                for (int x = 0; x < cut; x++)
                {
                    pixels[y * size + size / 4 + x] = Transparent;
                    pixels[y * size + size * 3 / 4 - 1 - x] = Transparent;
                }
            }
        }

        private static void DrawPixelSword(
            Color32[] pixels,
            int size,
            Color32 bladeColor)
        {
            // A broad, outlined short sword keeps its silhouette readable at HUD size.
            DrawLine(pixels, size, 19, 17, 47, 45, 10, Outline);
            DrawLine(pixels, size, 20, 18, 47, 45, 6, bladeColor);
            DrawLine(pixels, size, 23, 21, 44, 42, 2, Gold);
            DrawLine(pixels, size, 15, 39, 31, 23, 7, Outline);
            DrawLine(pixels, size, 15, 39, 31, 23, 3, Gold);
            DrawLine(pixels, size, 12, 48, 20, 40, 8, Outline);
            DrawLine(pixels, size, 12, 48, 20, 40, 4, PanelLight);
            FillRect(pixels, size, 42, 40, 9, 9, bladeColor);
        }

        private static void DrawIntentShield(
            Color32[] pixels,
            int size,
            Color32 shieldColor)
        {
            FillRect(pixels, size, 15, 15, 34, 34, Outline);
            CutBottomShield(pixels, size);
            FillRect(pixels, size, 19, 18, 26, 27, shieldColor);
            CutBottomShield(pixels, size);
            FillRect(pixels, size, 23, 21, 18, 20, PanelLight);
            FillRect(pixels, size, 28, 23, 8, 16, shieldColor);
            DrawLine(pixels, size, 19, 18, 45, 18, 3, Gold);
            DrawCircle(pixels, size, 32, 31, 5, 3, Gold);
        }

        private static void DrawBlockShield(
            Color32[] pixels,
            int size,
            Color32 shieldColor,
            bool broken)
        {
            FillRect(pixels, size, 12, 12, 40, 40, Outline);
            CutBottomShield(pixels, size);
            FillRect(pixels, size, 16, 16, 32, 32, shieldColor);
            CutBottomShield(pixels, size);
            FillRect(pixels, size, 20, 19, 24, 24, PanelLight);
            CutBottomShield(pixels, size);
            DrawLine(pixels, size, 21, 19, 43, 19, 3, Gold);
            DrawLine(pixels, size, 25, 23, 39, 23, 2, Color.white);
            if (!broken)
            {
                DrawCircle(pixels, size, 32, 32, 6, 3, Gold);
                return;
            }

            DrawLine(pixels, size, 25, 42, 33, 34, 3, Danger);
            DrawLine(pixels, size, 33, 34, 28, 29, 3, Danger);
            DrawLine(pixels, size, 33, 34, 42, 26, 3, Danger);
            FillRect(pixels, size, 38, 13, 12, 12, Transparent);
            FillRect(pixels, size, 42, 25, 8, 10, Transparent);
        }

        private static void DrawLine(Color32[] pixels, int size, int x0, int y0, int x1, int y1, int thickness, Color32 color)
        {
            int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
            int dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
            int error = dx + dy;
            while (true)
            {
                FillRect(pixels, size, x0 - thickness / 2, y0 - thickness / 2, thickness, thickness, color);
                if (x0 == x1 && y0 == y1) break;
                int twice = 2 * error;
                if (twice >= dy) { error += dy; x0 += sx; }
                if (twice <= dx) { error += dx; y0 += sy; }
            }
        }

        private static void DrawCircle(Color32[] pixels, int size, int cx, int cy, int radius, int thickness, Color32 color)
        {
            int outer = radius * radius;
            int inner = Math.Max(0, radius - thickness);
            inner *= inner;
            for (int y = cy - radius; y <= cy + radius; y++)
            for (int x = cx - radius; x <= cx + radius; x++)
            {
                int distance = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                if (distance <= outer && distance >= inner && x >= 0 && y >= 0 && x < size && y < size)
                    pixels[y * size + x] = color;
            }
        }

        private static void FillTriangle(Color32[] pixels, int size, int ax, int ay, int bx, int by, int cx, int cy, Color32 color)
        {
            int minX = Mathf.Max(0, Mathf.Min(ax, Mathf.Min(bx, cx)));
            int maxX = Mathf.Min(size - 1, Mathf.Max(ax, Mathf.Max(bx, cx)));
            int minY = Mathf.Max(0, Mathf.Min(ay, Mathf.Min(by, cy)));
            int maxY = Mathf.Min(size - 1, Mathf.Max(ay, Mathf.Max(by, cy)));
            for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                int d1 = Sign(x, y, ax, ay, bx, by);
                int d2 = Sign(x, y, bx, by, cx, cy);
                int d3 = Sign(x, y, cx, cy, ax, ay);
                bool hasNegative = d1 < 0 || d2 < 0 || d3 < 0;
                bool hasPositive = d1 > 0 || d2 > 0 || d3 > 0;
                if (!(hasNegative && hasPositive)) pixels[y * size + x] = color;
            }
        }

        private static int Sign(int px, int py, int ax, int ay, int bx, int by)
        {
            return (px - bx) * (ay - by) - (ax - bx) * (py - by);
        }

        private static Sprite LoadSprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        private static Sprite LoadSpriteFrame(string path, string spriteName)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int index = 0; index < assets.Length; index++)
            {
                if (assets[index] is Sprite sprite
                    && string.Equals(sprite.name, spriteName, StringComparison.Ordinal))
                {
                    return sprite;
                }
            }

            throw new InvalidOperationException(
                $"Sprite frame '{spriteName}' is missing from '{path}'.");
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            // A previous generation can leave a type-less YAML asset when a
            // ScriptableObject class was moved to its correctly named script.
            if (!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path)))
            {
                AssetDatabase.DeleteAsset(path);
            }
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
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

        private enum IconKind
        {
            IntentSword,
            IntentShield,
            BlockShield,
            BrokenBlockShield,
            Hourglass,
            Down,
            Up,
            Clock,
            Flame,
            Bolt,
            Coin,
            Close,
            Missing
        }

        private enum InlineStatusAssetBuildAction
        {
            Preserve,
            Create,
            FailMissingAtlas
        }

        private enum HudSpriteSheetQuadrant
        {
            TopLeft,
            TopRight,
            BottomLeft,
            BottomRight
        }

        private readonly struct CardArtworkMapping
        {
            public CardArtworkMapping(string fileName, string displayName)
            {
                FileName = fileName;
                DisplayName = displayName;
            }

            public string FileName { get; }
            public string DisplayName { get; }
        }
    }
}
