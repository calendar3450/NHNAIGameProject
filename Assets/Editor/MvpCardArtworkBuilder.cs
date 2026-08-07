using System;
using System.Collections.Generic;
using System.IO;
using Game.Cards;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Imports and atomically links the approved MVP card artwork set.
    /// CardData references are not changed until every required input and Sprite is valid.
    /// </summary>
    public static class MvpCardArtworkBuilder
    {
        private const string CardsFolder = "Assets/ScriptableObjects/Cards/";
        private const string ArtworkFolder =
            "Assets/Art/UI/CardMode/Cards/Artwork/";

        private static readonly ArtworkBinding[] Bindings =
        {
            Binding("card.snipe", "art_card_snipe.png"),
            Binding("card.flame_shield", "art_card_flame_shield.png"),
            Binding("card.shield_bash", "art_card_shield_bash.png"),
            Binding("card.shield_throw", "art_card_shield_throw.png"),
            Binding("card.titanium_shield", "art_card_titanium_shield.png"),
            Binding("card.ballistic_plate_upgrade", "art_card_ballistic_plate_upgrade.png"),
            Binding("card.incendiary_round", "art_card_incendiary_round.png"),
            Binding("card.fuel_injection", "art_card_fuel_injection.png"),
            Binding("card.ignite", "art_card_ignite.png"),
            Binding("card.incinerate", "art_card_incinerate.png"),
            Binding("card.basic_attack.shotgun", "art_card_basic_attack_shotgun.png"),
            Binding("card.basic_attack.sniper", "art_card_basic_attack_sniper.png"),
            Binding(
                "card.basic_attack.grenade_launcher",
                "art_card_basic_attack_grenade_launcher.png")
        };

        [MenuItem("Game/Setup/7. Import and Link MVP Card Artwork")]
        public static void Build()
        {
            if (!TryBuild(Bindings, out string error))
            {
                throw new InvalidOperationException(error);
            }

            Debug.Log("[MvpCardArtworkBuilder] Imported and linked 13 card artworks.");
        }

        public static bool TryBuildForTests(
            string[] cardIds,
            string[] artworkPaths,
            out string error)
        {
            if (!TryCreateBindings(cardIds, artworkPaths, out ArtworkBinding[] bindings, out error))
            {
                return false;
            }

            return TryBuild(bindings, out error);
        }

        private static bool TryBuild(
            IReadOnlyList<ArtworkBinding> bindings,
            out string error)
        {
            if (!TryPreflight(bindings, out CardData[] cards, out error))
            {
                return false;
            }

            for (int index = 0; index < bindings.Count; index++)
            {
                ConfigureImporter(bindings[index].ArtworkPath);
            }

            var sprites = new Sprite[bindings.Count];
            var spritePaths = new HashSet<string>(StringComparer.Ordinal);
            var spriteGuids = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < bindings.Count; index++)
            {
                ArtworkBinding binding = bindings[index];
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(binding.ArtworkPath);
                if (sprite == null)
                {
                    throw new InvalidOperationException(
                        "Artwork did not import as a Sprite: " + binding.ArtworkPath);
                }

                string path = AssetDatabase.GetAssetPath(sprite);
                string guid = AssetDatabase.AssetPathToGUID(path);
                if (!spritePaths.Add(path) || string.IsNullOrEmpty(guid) || !spriteGuids.Add(guid))
                {
                    throw new InvalidOperationException(
                        "Artwork Sprite path and GUID must be unique: " + path);
                }

                if (!TryValidateImportedArtwork(path, out error))
                {
                    return false;
                }

                sprites[index] = sprite;
            }

            for (int index = 0; index < cards.Length; index++)
            {
                if (cards[index].Artwork == sprites[index])
                {
                    continue;
                }

                cards[index].Artwork = sprites[index];
                EditorUtility.SetDirty(cards[index]);
            }

            AssetDatabase.SaveAssets();
            error = string.Empty;
            return true;
        }

        /// <summary>
        /// Exposes the exact preflight path to EditMode tests without modifying assets.
        /// </summary>
        public static bool TryPreflightForTests(
            string[] cardIds,
            string[] artworkPaths,
            out string error)
        {
            if (!TryCreateBindings(cardIds, artworkPaths, out ArtworkBinding[] bindings, out error))
            {
                return false;
            }

            return TryPreflight(bindings, out _, out error);
        }

        private static bool TryCreateBindings(
            string[] cardIds,
            string[] artworkPaths,
            out ArtworkBinding[] bindings,
            out string error)
        {
            bindings = null;
            if (cardIds == null || artworkPaths == null || cardIds.Length != artworkPaths.Length)
            {
                error = "Card ID and artwork path arrays must be non-null and have equal lengths.";
                return false;
            }

            bindings = new ArtworkBinding[cardIds.Length];
            for (int index = 0; index < bindings.Length; index++)
            {
                bindings[index] = new ArtworkBinding(cardIds[index], artworkPaths[index]);
            }

            error = string.Empty;
            return true;
        }

        private static bool TryPreflight(
            IReadOnlyList<ArtworkBinding> bindings,
            out CardData[] cards,
            out string error)
        {
            cards = new CardData[bindings.Count];
            var cardIds = new HashSet<string>(StringComparer.Ordinal);
            var artworkPaths = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < bindings.Count; index++)
            {
                ArtworkBinding binding = bindings[index];
                if (string.IsNullOrWhiteSpace(binding.CardId) || !cardIds.Add(binding.CardId))
                {
                    error = "Card IDs must be non-empty and unique: " + binding.CardId;
                    return false;
                }

                if (string.IsNullOrWhiteSpace(binding.ArtworkPath)
                    || !artworkPaths.Add(binding.ArtworkPath))
                {
                    error = "Artwork paths must be non-empty and unique: " + binding.ArtworkPath;
                    return false;
                }

                CardData card = AssetDatabase.LoadAssetAtPath<CardData>(
                    CardsFolder + binding.CardId + ".asset");
                if (card == null)
                {
                    error = "Missing CardData asset: " + binding.CardId;
                    return false;
                }

                if (!string.Equals(card.Id, binding.CardId, StringComparison.Ordinal))
                {
                    error = "CardData ID does not match its artwork binding: "
                        + binding.CardId + " != " + card.Id;
                    return false;
                }

                string absoluteArtworkPath = Path.GetFullPath(binding.ArtworkPath);
                if (!File.Exists(absoluteArtworkPath))
                {
                    error = "Missing artwork PNG: " + binding.ArtworkPath;
                    return false;
                }

                cards[index] = card;
            }

            error = string.Empty;
            return true;
        }

        private static void ConfigureImporter(string artworkPath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(artworkPath) as TextureImporter;
            if (importer == null)
            {
                throw new InvalidOperationException(
                    "Missing TextureImporter for artwork: " + artworkPath);
            }

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            bool needsReimport =
                importer.textureType != TextureImporterType.Sprite
                || importer.spriteImportMode != SpriteImportMode.Single
                || !Mathf.Approximately(importer.spritePixelsPerUnit, 100f)
                || importer.filterMode != FilterMode.Point
                || importer.mipmapEnabled
                || importer.textureCompression != TextureImporterCompression.Uncompressed
                || !importer.alphaIsTransparency
                || importer.wrapMode != TextureWrapMode.Clamp
                || !importer.sRGBTexture
                || settings.spriteMeshType != SpriteMeshType.FullRect;

            if (!needsReimport)
            {
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.sRGBTexture = true;
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        private static bool TryValidateImportedArtwork(
            string artworkPath,
            out string error)
        {
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(artworkPath);
            if (texture == null || texture.width != 512 || texture.height != 336)
            {
                error = "Artwork must be exactly 512x336: " + artworkPath;
                return false;
            }

            TextureImporter importer = AssetImporter.GetAtPath(artworkPath) as TextureImporter;
            if (importer == null)
            {
                error = "Missing TextureImporter for artwork: " + artworkPath;
                return false;
            }

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            bool valid = importer.textureType == TextureImporterType.Sprite
                && importer.spriteImportMode == SpriteImportMode.Single
                && Mathf.Approximately(importer.spritePixelsPerUnit, 100f)
                && importer.filterMode == FilterMode.Point
                && !importer.mipmapEnabled
                && importer.textureCompression == TextureImporterCompression.Uncompressed
                && importer.alphaIsTransparency
                && importer.wrapMode == TextureWrapMode.Clamp
                && importer.sRGBTexture
                && settings.spriteMeshType == SpriteMeshType.FullRect;
            if (!valid)
            {
                error = "Artwork importer contract is invalid: " + artworkPath;
                return false;
            }

            error = string.Empty;
            return true;
        }

        private static ArtworkBinding Binding(string cardId, string fileName) =>
            new ArtworkBinding(cardId, ArtworkFolder + fileName);

        private readonly struct ArtworkBinding
        {
            public ArtworkBinding(string cardId, string artworkPath)
            {
                CardId = cardId;
                ArtworkPath = artworkPath;
            }

            public string CardId { get; }
            public string ArtworkPath { get; }
        }
    }
}
