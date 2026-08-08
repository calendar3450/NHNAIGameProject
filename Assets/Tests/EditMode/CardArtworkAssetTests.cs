#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using Game.Cards;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class CardArtworkAssetTests
    {
        private const string CardsFolder = "Assets/ScriptableObjects/Cards/";
        private const string ArtworkFolder =
            "Assets/Art/UI/CardMode/Cards/Artwork/";
        private const string BuilderTypeName =
            "Game.EditorTools.MvpCardArtworkBuilder, Assembly-CSharp-Editor";

        private static readonly ArtworkExpectation[] NewArtwork =
        {
            Expected("card.snipe", "art_card_snipe.png"),
            Expected("card.flame_shield", "art_card_flame_shield.png"),
            Expected("card.shield_bash", "art_card_shield_bash.png"),
            Expected("card.shield_throw", "art_card_shield_throw.png"),
            Expected("card.titanium_shield", "art_card_titanium_shield.png"),
            Expected("card.ballistic_plate_upgrade", "art_card_ballistic_plate_upgrade.png"),
            Expected("card.incendiary_round", "art_card_incendiary_round.png"),
            Expected("card.fuel_injection", "art_card_fuel_injection.png"),
            Expected("card.ignite", "art_card_ignite.png"),
            Expected("card.incinerate", "art_card_incinerate.png"),
            Expected("card.basic_attack.shotgun", "art_card_basic_attack_shotgun.png"),
            Expected("card.basic_attack.sniper", "art_card_basic_attack_sniper.png"),
            Expected(
                "card.basic_attack.grenade_launcher",
                "art_card_basic_attack_grenade_launcher.png")
        };

        [Test]
        public void NewArtworkAssets_MatchApprovedPathsDimensionsAndImporterSettings()
        {
            AssertCurrentArtworkContract();
        }

        private static void AssertCurrentArtworkContract()
        {
            var paths = new HashSet<string>(StringComparer.Ordinal);
            var guids = new HashSet<string>(StringComparer.Ordinal);
            foreach (ArtworkExpectation expectation in NewArtwork)
            {
                CardData card = LoadCard(expectation.CardId);
                Assert.That(card.Id, Is.EqualTo(expectation.CardId));
                Assert.That(card.Artwork, Is.Not.Null, expectation.CardId);
                string actualPath = AssetDatabase.GetAssetPath(card.Artwork);
                Assert.That(actualPath, Is.EqualTo(expectation.ArtworkPath));
                Assert.That(paths.Add(actualPath), Is.True, actualPath);

                string guid = AssetDatabase.AssetPathToGUID(actualPath);
                Assert.That(guid, Is.Not.Empty, actualPath);
                Assert.That(guids.Add(guid), Is.True, guid);

                Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(actualPath);
                Assert.That(texture, Is.Not.Null, actualPath);
                Assert.That(texture.width, Is.EqualTo(512), actualPath);
                Assert.That(texture.height, Is.EqualTo(336), actualPath);

                TextureImporter importer =
                    AssetImporter.GetAtPath(actualPath) as TextureImporter;
                Assert.That(importer, Is.Not.Null, actualPath);
                Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite));
                Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Single));
                Assert.That(importer.spritePixelsPerUnit, Is.EqualTo(100f));
                Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(importer.mipmapEnabled, Is.False);
                Assert.That(
                    importer.textureCompression,
                    Is.EqualTo(TextureImporterCompression.Uncompressed));
                Assert.That(importer.alphaIsTransparency, Is.True);
                Assert.That(importer.wrapMode, Is.EqualTo(TextureWrapMode.Clamp));
                Assert.That(importer.sRGBTexture, Is.True);

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                Assert.That(settings.spriteMeshType, Is.EqualTo(SpriteMeshType.FullRect));
            }

            Assert.That(paths, Has.Count.EqualTo(13));
            Assert.That(guids, Has.Count.EqualTo(13));
        }

        [Test]
        public void NormalPlayableArtworkTargets_DoNotUseMissingFallback()
        {
            string[] cardIds =
            {
                "card.basic_attack.sniper",
                "card.basic_attack.rifle",
                "card.basic_attack.flamethrower",
                "card.basic_attack.shotgun",
                "card.basic_attack.grenade_launcher",
                "card.basic_attack.handgun",
                "card.basic_defense",
                "card.extra_draw",
                "card.slow",
                "card.snipe",
                "card.flame_shield",
                "card.shield_bash",
                "card.shield_throw",
                "card.titanium_shield",
                "card.ballistic_plate_upgrade",
                "card.incendiary_round",
                "card.fuel_injection",
                "card.ignite",
                "card.incinerate"
            };

            foreach (string cardId in cardIds)
            {
                CardData card = LoadCard(cardId);
                Assert.That(card.Artwork, Is.Not.Null, cardId);
                string path = AssetDatabase.GetAssetPath(card.Artwork);
                Assert.That(path, Does.Not.EndWith("art_card_missing.png"), cardId);
                Assert.That(path, Does.Not.EndWith("icon_missing_asset.png"), cardId);
            }
        }

        [Test]
        public void BasicAttackSlot_UsesHandgunArtwork()
        {
            CardData slot = LoadCard(BasicAttackCardCatalog.SlotCardId);
            CardData handgun = LoadCard(BasicAttackCardCatalog.HandgunCardId);

            Assert.That(handgun.Artwork, Is.Not.Null);
            Assert.That(slot.Artwork, Is.SameAs(handgun.Artwork));
            Assert.That(
                AssetDatabase.GetAssetPath(slot.Artwork),
                Is.EqualTo(ArtworkFolder + "art_card_basic_attack_pistol.png"));
        }

        [Test]
        public void MissingArtworkPreflight_PreservesEveryCardReference()
        {
            string[] cardIds = CardIds();
            string[] artworkPaths = ArtworkPaths();
            artworkPaths[artworkPaths.Length - 1] =
                ArtworkFolder + "missing_for_atomic_preflight.png";
            Sprite[] before = LoadArtworkReferences(cardIds);

            MethodInfo build = BuilderMethod("TryBuildForTests");
            object[] arguments = { cardIds, artworkPaths, null };
            bool result = (bool)build.Invoke(null, arguments);

            Assert.That(result, Is.False);
            Assert.That(arguments[2] as string, Does.Contain("Missing artwork PNG"));
            Assert.That(LoadArtworkReferences(cardIds), Is.EqualTo(before));
        }

        [Test]
        public void BuilderRunTwice_PreservesArtworkPathsAndGuids()
        {
            AssertCurrentArtworkContract();
            MethodInfo build = BuilderMethod("Build");
            string[] beforePaths = ArtworkPathsFromCards();
            string[] beforeGuids = Guids(beforePaths);
            build.Invoke(null, null);
            string[] firstPaths = ArtworkPathsFromCards();
            string[] firstGuids = Guids(firstPaths);

            build.Invoke(null, null);

            Assert.That(firstPaths, Is.EqualTo(beforePaths));
            Assert.That(firstGuids, Is.EqualTo(beforeGuids));
            Assert.That(ArtworkPathsFromCards(), Is.EqualTo(firstPaths));
            Assert.That(Guids(ArtworkPathsFromCards()), Is.EqualTo(firstGuids));
        }

        private static string[] CardIds()
        {
            var ids = new string[NewArtwork.Length];
            for (int index = 0; index < ids.Length; index++)
            {
                ids[index] = NewArtwork[index].CardId;
            }

            return ids;
        }

        private static string[] ArtworkPaths()
        {
            var paths = new string[NewArtwork.Length];
            for (int index = 0; index < paths.Length; index++)
            {
                paths[index] = NewArtwork[index].ArtworkPath;
            }

            return paths;
        }

        private static Sprite[] LoadArtworkReferences(IReadOnlyList<string> cardIds)
        {
            var artwork = new Sprite[cardIds.Count];
            for (int index = 0; index < artwork.Length; index++)
            {
                artwork[index] = LoadCard(cardIds[index]).Artwork;
            }

            return artwork;
        }

        private static string[] ArtworkPathsFromCards()
        {
            string[] cardIds = CardIds();
            var paths = new string[cardIds.Length];
            for (int index = 0; index < paths.Length; index++)
            {
                paths[index] = AssetDatabase.GetAssetPath(LoadCard(cardIds[index]).Artwork);
            }

            return paths;
        }

        private static string[] Guids(IReadOnlyList<string> paths)
        {
            var guids = new string[paths.Count];
            for (int index = 0; index < guids.Length; index++)
            {
                guids[index] = AssetDatabase.AssetPathToGUID(paths[index]);
            }

            return guids;
        }

        private static MethodInfo BuilderMethod(string methodName)
        {
            Type builderType = Type.GetType(BuilderTypeName);
            Assert.That(builderType, Is.Not.Null, BuilderTypeName);
            MethodInfo method = builderType.GetMethod(
                methodName,
                BindingFlags.Public | BindingFlags.Static);
            Assert.That(method, Is.Not.Null, methodName);
            return method;
        }

        private static CardData LoadCard(string id)
        {
            CardData card = AssetDatabase.LoadAssetAtPath<CardData>(
                CardsFolder + id + ".asset");
            Assert.That(card, Is.Not.Null, id);
            return card;
        }

        private static ArtworkExpectation Expected(string cardId, string fileName) =>
            new ArtworkExpectation(cardId, ArtworkFolder + fileName);

        private readonly struct ArtworkExpectation
        {
            public ArtworkExpectation(string cardId, string artworkPath)
            {
                CardId = cardId;
                ArtworkPath = artworkPath;
            }

            public string CardId { get; }
            public string ArtworkPath { get; }
        }
    }
}
#endif
