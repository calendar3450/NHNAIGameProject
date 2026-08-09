using System;
using Game.Cards;
using Game.Core.Runtime;
using Game.Weapons;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Shared, idempotent editor-only source of the permanent attack slot, weapon
    /// session cards, and catalog used by both development scene generators.
    /// Existing shared-card presentation fields and artwork are intentionally preserved.
    /// </summary>
    internal static class WeaponBasicAttackContentBuilder
    {
        internal const string CardsFolder = "Assets/ScriptableObjects/Cards";
        internal const string EffectsFolder = "Assets/ScriptableObjects/CardEffects";
        internal const string CatalogPath =
            CardsFolder + "/BasicAttackCardCatalog.asset";

        internal static BasicAttackCardCatalog EnsureContent()
        {
            EnsureFolder(CardsFolder);
            EnsureFolder(EffectsFolder);

            CardData slot = EnsureSlotCard();
            CardData sniper = EnsureDamageCard(
                BasicAttackCardCatalog.SniperCardId,
                "저격 사격",
                "적에게 피해 12를 줍니다.",
                12);
            CardData rifle = EnsureDamageCard(
                BasicAttackCardCatalog.RifleCardId,
                "소총 사격",
                "적에게 피해 10을 줍니다.",
                10);
            CardData flamethrower = EnsureFlamethrowerCard();
            CardData shotgun = EnsureDamageCard(
                BasicAttackCardCatalog.ShotgunCardId,
                "샷건 사격",
                "적에게 피해 9를 줍니다.",
                9);
            CardData grenadeLauncher = EnsureDamageCard(
                BasicAttackCardCatalog.GrenadeLauncherCardId,
                "유탄 사격",
                "적에게 피해 15를 줍니다.",
                15);
            CardData handgun = EnsureDamageCard(
                BasicAttackCardCatalog.HandgunCardId,
                "권총 사격",
                "적에게 피해 5를 줍니다.",
                5);

            BasicAttackCardCatalog catalog =
                LoadOrCreate<BasicAttackCardCatalog>(CatalogPath, out _);
            catalog.BasicAttackSlotCard = slot;
            catalog.WeaponMappings = new[]
            {
                Mapping(StandardWeaponIds.Sniper, sniper),
                Mapping(StandardWeaponIds.Rifle, rifle),
                Mapping(StandardWeaponIds.Flamethrower, flamethrower),
                Mapping(StandardWeaponIds.Shotgun, shotgun),
                Mapping(StandardWeaponIds.GrenadeLauncher, grenadeLauncher),
                Mapping(StandardWeaponIds.Handgun, handgun)
            };
            EditorUtility.SetDirty(catalog);

            if (!catalog.TryValidate(out string error))
            {
                throw new InvalidOperationException(
                    "Generated BasicAttackCardCatalog is invalid: " + error);
            }

            return catalog;
        }

        internal static CardData EnsureSharedPersistentCard(
            string id,
            string displayName,
            string description,
            CardType cardType,
            CardTargetType targetType,
            CardEffectType effectType,
            CardTargetRule targetRule,
            int baseValue,
            string statusEffectId = null,
            float duration = 0f,
            int cost = 1)
        {
            CardEffectData effect =
                LoadOrCreate<CardEffectData>(EffectPath(id), out _);
            ConfigureEffect(
                effect,
                effectType,
                targetRule,
                baseValue,
                statusEffectId,
                duration);

            CardData card = LoadOrCreate<CardData>(CardPath(id), out bool created);
            if (created)
            {
                card.name = id;
                card.Id = id;
                card.DisplayName = displayName;
                card.Description = description;
                card.Rarity = CardRarity.Common;
                card.Tags = Array.Empty<string>();
            }

            // Gameplay contract is migrated while user-authored name, description,
            // rarity, tags, and artwork on existing cards remain untouched.
            card.Cost = cost;
            card.CardType = cardType;
            card.TargetType = targetType;
            card.Effects = new[] { effect };
            EditorUtility.SetDirty(card);
            return card;
        }

        internal static CardData LoadCard(string id)
        {
            return AssetDatabase.LoadAssetAtPath<CardData>(CardPath(id));
        }

        private static CardData EnsureSlotCard()
        {
            string id = BasicAttackCardCatalog.SlotCardId;
            CardData card = LoadOrCreate<CardData>(CardPath(id), out _);
            card.name = id;
            card.Id = id;
            card.DisplayName = "기본 공격 슬롯";
            card.Description = "카드 모드 진입 시 장착 무기의 기본 공격으로 변환됩니다.";
            card.Cost = 0;
            card.CardType = CardType.Slot;
            card.TargetType = CardTargetType.SingleEnemy;
            card.Effects = Array.Empty<CardEffectData>();
            card.Rarity = CardRarity.Common;
            card.Tags = Array.Empty<string>();
            EditorUtility.SetDirty(card);
            return card;
        }

        private static CardData EnsureDamageCard(
            string id,
            string displayName,
            string description,
            int damage)
        {
            CardEffectData effect =
                LoadOrCreate<CardEffectData>(EffectPath(id + ".damage"), out _);
            ConfigureEffect(
                effect,
                CardEffectType.Damage,
                CardTargetRule.SelectedTarget,
                damage,
                null,
                0f);
            return ConfigureSessionAttackCard(
                id,
                displayName,
                description,
                new[] { effect });
        }

        private static CardData EnsureFlamethrowerCard()
        {
            string id = BasicAttackCardCatalog.FlamethrowerCardId;
            CardEffectData damage =
                LoadOrCreate<CardEffectData>(EffectPath(id + ".damage"), out _);
            ConfigureEffect(
                damage,
                CardEffectType.Damage,
                CardTargetRule.SelectedTarget,
                3,
                null,
                0f);

            CardEffectData burn =
                LoadOrCreate<CardEffectData>(EffectPath(id + ".burn"), out _);
            ConfigureEffect(
                burn,
                CardEffectType.ApplyStatus,
                CardTargetRule.SelectedTarget,
                0,
                StatusEffects.BurnId,
                0f);
            burn.StackCount = 1;
            EditorUtility.SetDirty(burn);

            return ConfigureSessionAttackCard(
                id,
                "화염 방사",
                "적에게 3 피해를 주고 화상 1을 부여합니다.",
                new[] { damage, burn });
        }

        private static CardData ConfigureSessionAttackCard(
            string id,
            string displayName,
            string description,
            CardEffectData[] effects)
        {
            CardData card = LoadOrCreate<CardData>(CardPath(id), out _);
            card.name = id;
            card.Id = id;
            card.DisplayName = displayName;
            card.Description = description;
            card.Cost = 1;
            card.CardType = CardType.Attack;
            card.TargetType = CardTargetType.SingleEnemy;
            card.Effects = effects;
            card.Rarity = CardRarity.Common;
            card.Tags = new[] { ResolveWeaponTag(id) };
            EditorUtility.SetDirty(card);
            return card;
        }

        private static string ResolveWeaponTag(string cardId)
        {
            switch (cardId)
            {
                case BasicAttackCardCatalog.SniperCardId:
                    return StandardWeaponIds.Sniper;
                case BasicAttackCardCatalog.RifleCardId:
                    return StandardWeaponIds.Rifle;
                case BasicAttackCardCatalog.FlamethrowerCardId:
                    return StandardWeaponIds.Flamethrower;
                case BasicAttackCardCatalog.ShotgunCardId:
                    return StandardWeaponIds.Shotgun;
                case BasicAttackCardCatalog.GrenadeLauncherCardId:
                    return StandardWeaponIds.GrenadeLauncher;
                case BasicAttackCardCatalog.HandgunCardId:
                    return StandardWeaponIds.Handgun;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(cardId),
                        cardId,
                        "Unsupported basic attack card ID.");
            }
        }

        private static void ConfigureEffect(
            CardEffectData effect,
            CardEffectType type,
            CardTargetRule targetRule,
            int baseValue,
            string statusEffectId,
            float duration)
        {
            effect.EffectType = type;
            effect.TargetRule = targetRule;
            effect.BaseValue = baseValue;
            effect.StatusEffectId = statusEffectId;
            effect.Duration = duration;
            effect.StackCount = 1;
            effect.Multiplier = 0f;
            effect.FinalDamageMultiplier = 1f;
            effect.Limit = 0;
            EditorUtility.SetDirty(effect);
        }

        private static BasicAttackCardCatalog.WeaponCardMapping Mapping(
            string weaponId,
            CardData card)
        {
            return new BasicAttackCardCatalog.WeaponCardMapping
            {
                WeaponId = weaponId,
                AttackCard = card
            };
        }

        private static string CardPath(string id) =>
            CardsFolder + "/" + id + ".asset";

        private static string EffectPath(string id) =>
            EffectsFolder + "/" + id + ".asset";

        private static T LoadOrCreate<T>(string path, out bool created)
            where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                created = false;
                return asset;
            }

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            created = true;
            return asset;
        }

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
