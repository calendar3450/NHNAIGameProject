using System;
using System.Collections.Generic;
using Game.Cards;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    public static class MvpDeckProfileContentBuilder
    {
        public const string CommonProfileId = "deck.starter.common";
        public const string BlockProfileId = "deck.starter.block";
        public const string BurnProfileId = "deck.starter.burn";

        private const string ProfilesFolder =
            "Assets/ScriptableObjects/CardDeckProfiles";

        [MenuItem("Game/Setup/6. Build Archetype Starter Deck Profiles")]
        public static void Build()
        {
            EnsureContent();
            AssetDatabase.SaveAssets();
            Debug.Log("[MvpDeckProfileContentBuilder] Starter deck profiles are ready.");
        }

        internal static IReadOnlyList<CardDeckProfileData> EnsureContent()
        {
            MvpCardContentBuilder.EnsureContent();
            EnsureFolder(ProfilesFolder);

            CardDeckProfileData common = Configure(
                LoadOrCreate(CommonProfileId, out bool commonCreated),
                commonCreated,
                CommonProfileId,
                "공통 시작 덱",
                null,
                Entry(BasicAttackCardCatalog.SlotCardId, 4),
                Entry("card.basic_defense", 4),
                Entry("card.extra_draw", 1),
                Entry("card.slow", 1));
            CardDeckProfileData block = Configure(
                LoadOrCreate(BlockProfileId, out bool blockCreated),
                blockCreated,
                BlockProfileId,
                "방밀 시작 덱",
                common,
                Entry("card.shield_bash", 1),
                Entry("card.shield_throw", 1),
                Entry("card.titanium_shield", 1),
                Entry("card.ballistic_plate_upgrade", 1));
            CardDeckProfileData burn = Configure(
                LoadOrCreate(BurnProfileId, out bool burnCreated),
                burnCreated,
                BurnProfileId,
                "화상 시작 덱",
                common,
                Entry("card.incendiary_round", 1),
                Entry("card.fuel_injection", 1),
                Entry("card.ignite", 1),
                Entry("card.incinerate", 1));

            Validate(common);
            Validate(block);
            Validate(burn);
            return new[] { common, block, burn };
        }

        internal static CardDeckProfileData LoadProfile(string profileId) =>
            AssetDatabase.LoadAssetAtPath<CardDeckProfileData>(ProfilePath(profileId));

        private static CardDeckEntry Entry(string cardId, int count)
        {
            CardData card = MvpCardContentBuilder.LoadCard(cardId);
            if (card == null)
            {
                throw new InvalidOperationException("Missing deck card asset: " + cardId);
            }

            return new CardDeckEntry { Card = card, Count = count };
        }

        private static CardDeckProfileData Configure(
            CardDeckProfileData profile,
            bool applyDefaults,
            string id,
            string displayName,
            CardDeckProfileData baseProfile,
            params CardDeckEntry[] entries)
        {
            if (!applyDefaults
                || (profile.Id == id
                && profile.DisplayName == displayName
                && profile.RequiredBasicAttackSlotCount == 4
                && profile.BaseProfile == baseProfile
                && EntriesEqual(profile.AdditionalEntries, entries)))
            {
                return profile;
            }

            profile.Id = id;
            profile.DisplayName = displayName;
            profile.RequiredBasicAttackSlotCount = 4;
            profile.BaseProfile = baseProfile;
            profile.AdditionalEntries = entries;
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static bool EntriesEqual(
            IReadOnlyList<CardDeckEntry> left,
            IReadOnlyList<CardDeckEntry> right)
        {
            if (left == null || right == null || left.Count != right.Count)
            {
                return false;
            }

            for (int i = 0; i < left.Count; i++)
            {
                if (left[i].Card != right[i].Card
                    || left[i].Count != right[i].Count)
                {
                    return false;
                }
            }

            return true;
        }

        private static void Validate(CardDeckProfileData profile)
        {
            if (!CardDeckProfileSnapshotFactory.TryCreate(
                    profile,
                    out _,
                    out string error))
            {
                throw new InvalidOperationException(
                    $"Deck profile '{profile.Id}' is invalid: {error}");
            }
        }

        private static CardDeckProfileData LoadOrCreate(
            string id,
            out bool created)
        {
            string path = ProfilePath(id);
            CardDeckProfileData profile =
                AssetDatabase.LoadAssetAtPath<CardDeckProfileData>(path);
            if (profile != null)
            {
                created = false;
                return profile;
            }

            profile = ScriptableObject.CreateInstance<CardDeckProfileData>();
            AssetDatabase.CreateAsset(profile, path);
            created = true;
            return profile;
        }

        private static string ProfilePath(string id) =>
            ProfilesFolder + "/" + id + ".asset";

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int split = path.LastIndexOf('/');
            string parent = path.Substring(0, split);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(split + 1));
        }
    }
}
