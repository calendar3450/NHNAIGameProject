using System;
using System.Collections.Generic;
using Game.Cards;
using Game.Cards.Presentation;
using Game.Core.Runtime;
using Game.Rewards;
using Game.UI.Cards.Demo;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Materializes the approved MVP cards without changing any Scene.
    /// Existing artwork is preserved while gameplay fields and Korean text are refreshed.
    /// </summary>
    public static class MvpCardContentBuilder
    {
        private const string CardsFolder = "Assets/ScriptableObjects/Cards";
        private const string EffectsFolder = "Assets/ScriptableObjects/CardEffects";
        private const string FallbackArtworkPath =
            "Assets/Art/UI/CardMode/Common/icon_missing_asset.png";
        private const string NormalRewardTablePath =
            "Assets/ScriptableObjects/Rewards/RewardTable_Normal.asset";
        private const string BossRewardTablePath =
            "Assets/ScriptableObjects/Rewards/RewardTable_Boss.asset";

        private static readonly string[] ApprovedRewardCardIds =
        {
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

        [MenuItem("Game/Setup/5. Build MVP Card Content")]
        public static void Build()
        {
            EnsureContent();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("[MvpCardContentBuilder] MVP card content is ready.");
        }

        [MenuItem("Game/Setup/5A. Refresh Card Balance Content (No Reward Pools)")]
        public static void RefreshCardBalanceContent()
        {
            IReadOnlyList<CardData> cards = EnsureCardAndPresentationContent();
            SaveCardBalanceAssetsIfDirty(cards);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log(
                "[MvpCardContentBuilder] Card balance content is ready; reward pools were not changed.");
        }

        internal static IReadOnlyList<CardData> EnsureContent()
        {
            IReadOnlyList<CardData> cards = EnsureCardAndPresentationContent();
            EnsureRewardPools(cards);
            return cards;
        }

        internal static IReadOnlyList<CardData> EnsureCardAndPresentationContent()
        {
            EnsureFolder(CardsFolder);
            EnsureFolder(EffectsFolder);
            BasicAttackCardCatalog weaponCatalog =
                WeaponBasicAttackContentBuilder.EnsureContent();

            var cards = new List<CardData>
            {
                Card("card.basic_defense", "기본 방어", "방어도를 5 얻습니다.", 1,
                    CardType.Defense, CardTargetType.Self,
                    new[] { Effect("card.basic_defense", CardEffectType.GainBlock, CardTargetRule.Self, 5) },
                    "defense"),
                Card("card.extra_draw", "추가 드로우", "카드를 최대 2장 뽑습니다.", 0,
                    CardType.Utility, CardTargetType.Self,
                    new[] { Effect("card.extra_draw", CardEffectType.Draw, CardTargetRule.Self, 2) },
                    "utility", "draw"),
                Card("card.slow", "할로포인트 탄", "적에게 4 피해를 주고 둔화를 1턴 동안 적용합니다.", 1,
                    CardType.Attack, CardTargetType.SingleEnemy,
                    new[]
                    {
                        Effect("card.slow.damage", CardEffectType.Damage, CardTargetRule.SelectedTarget,
                            3, finalDamageMultiplier: 1.5f),
                        Effect("card.slow.status", CardEffectType.ApplyStatus, CardTargetRule.SelectedTarget,
                            duration: 1f, statusId: StatusEffects.SlowId)
                    },
                    "attack", "slow"),
                Card("card.snipe", "결정적 한 발", "신중하게 노린 한 발로 피해를 20 줍니다.", 2,
                    CardType.Attack, CardTargetType.SingleEnemy,
                    new[] { Effect("card.snipe.damage", CardEffectType.Damage, CardTargetRule.SelectedTarget, 20) },
                    "attack"),
                Card("card.flame_shield", "화염 방패",
                    "방어도를 4 얻고, 적이 공격 시 화상 2를 부여합니다.", 1,
                    CardType.Defense, CardTargetType.Self,
                    new[]
                    {
                        Effect("card.flame_shield.block", CardEffectType.GainBlock, CardTargetRule.Self, 4),
                        Effect("card.flame_shield.reaction", CardEffectType.ArmAttackReaction,
                            CardTargetRule.Self, stackCount: 2, statusId: StatusEffects.BurnId)
                    },
                    "defense", "burn"),
                Card("card.shield_bash", "방패 밀치기",
                    "적에게 3 + 현재 방어도만큼 피해를 줍니다.", 1,
                    CardType.Attack, CardTargetType.SingleEnemy,
                    new[]
                    {
                        Effect("card.shield_bash.damage", CardEffectType.DamageFromBlock,
                            CardTargetRule.SelectedTarget, 3, multiplier: 1f)
                    },
                    "attack", "block"),
                Card("card.shield_throw", "방패 던지기",
                    "방어도를 모두 소모하여, 적에게 현재 방어도 x2 만큼의 피해를 줍니다.", 2,
                    CardType.Attack, CardTargetType.SingleEnemy,
                    new[]
                    {
                        Effect("card.shield_throw.damage", CardEffectType.DamageFromBlock,
                            CardTargetRule.SelectedTarget, multiplier: 2f),
                        Effect("card.shield_throw.consume", CardEffectType.ConsumeBlock, CardTargetRule.Self)
                    },
                    "attack", "block"),
                Card("card.titanium_shield", "티타늄 방패", "방어도를 12 얻습니다.", 2,
                    CardType.Defense, CardTargetType.Self,
                    new[] { Effect("card.titanium_shield.block", CardEffectType.GainBlock, CardTargetRule.Self, 12) },
                    "defense", "block"),
                Card("card.ballistic_plate_upgrade", "방탄판 강화",
                    "방어도를 5 얻고 다음 턴에도 방어도를 유지합니다.", 1,
                    CardType.Defense, CardTargetType.Self,
                    new[]
                    {
                        Effect("card.ballistic_plate_upgrade.block", CardEffectType.GainBlock,
                            CardTargetRule.Self, 5, blockLifetimeUnits: 2)
                    },
                    "defense", "block", "sustain"),
                Card("card.incendiary_round", "소이탄",
                    "적에게 7 피해를 주고 화상 2를 부여합니다.", 2,
                    CardType.Attack, CardTargetType.SingleEnemy,
                    new[]
                    {
                        Effect("card.incendiary_round.damage", CardEffectType.Damage,
                            CardTargetRule.SelectedTarget, 5,
                            finalDamageMultiplier: 1.5f),
                        Effect("card.incendiary_round.burn", CardEffectType.ApplyStatus,
                            CardTargetRule.SelectedTarget, stackCount: 2, statusId: StatusEffects.BurnId)
                    },
                    "attack", "burn"),
                Card("card.fuel_injection", "연료 투입",
                    "적에게 화상 1을 부여합니다. 적이 화상 상태였다면 카드를 1장 뽑습니다.", 1,
                    CardType.Debuff, CardTargetType.SingleEnemy,
                    new[]
                    {
                        Effect("card.fuel_injection.burn", CardEffectType.ApplyStatus,
                            CardTargetRule.SelectedTarget, stackCount: 1, statusId: StatusEffects.BurnId),
                        Effect("card.fuel_injection.draw", CardEffectType.DrawIfStatusPresentAtStart,
                            CardTargetRule.SelectedTarget, 1, statusId: StatusEffects.BurnId)
                    },
                    "burn", "utility"),
                Card("card.ignite", "점화",
                    "적에게 3 피해를 주고 화상을 즉시 한 번 발동합니다.", 1,
                    CardType.Attack, CardTargetType.SingleEnemy,
                    new[]
                    {
                        Effect("card.ignite.damage", CardEffectType.Damage,
                            CardTargetRule.SelectedTarget, 2,
                            finalDamageMultiplier: 1.5f),
                        Effect("card.ignite.trigger", CardEffectType.TriggerStatus,
                            CardTargetRule.SelectedTarget, statusId: StatusEffects.BurnId)
                    },
                    "attack", "burn"),
                Card("card.incinerate", "소각",
                    "대상의 화상을 모두 소모하고, 소모한 수치의 7배만큼 피해를 줍니다.", 2,
                    CardType.Attack, CardTargetType.SingleEnemy,
                    new[]
                    {
                        Effect("card.incinerate.consume", CardEffectType.ConsumeStatusForDamage,
                            CardTargetRule.SelectedTarget, multiplier: 7f,
                            statusId: StatusEffects.BurnId)
                    },
                    "attack", "burn")
            };

            foreach (CardData card in cards)
            {
                if (!card.TryValidate(out string error))
                {
                    throw new InvalidOperationException(
                        $"Generated card {card.Id} is invalid: {error}");
                }
            }

            EnsureBurnPresentation();
            RefreshGeneratedDescriptions(cards, weaponCatalog);
            return cards;
        }

        private static void EnsureRewardPools(IReadOnlyList<CardData> cards)
        {
            RewardTableData normal =
                AssetDatabase.LoadAssetAtPath<RewardTableData>(NormalRewardTablePath);
            RewardTableData boss =
                AssetDatabase.LoadAssetAtPath<RewardTableData>(BossRewardTablePath);
            if (normal == null || boss == null)
            {
                throw new InvalidOperationException(
                    "Normal and boss reward tables must exist before building MVP cards.");
            }

            CardData[] approvedPool = BuildApprovedRewardPool(cards);

            CardData[] oldNormalPool = normal.CardPool;
            CardData[] oldBossPool = boss.CardPool;
            normal.CardPool = approvedPool;
            boss.CardPool = (CardData[])approvedPool.Clone();
            bool normalValid = normal.TryValidate(out string normalError);
            bool bossValid = boss.TryValidate(out string bossError);
            if (!normalValid || !bossValid)
            {
                normal.CardPool = oldNormalPool;
                boss.CardPool = oldBossPool;
                throw new InvalidOperationException(
                    $"Generated reward pool is invalid. Normal: {normalError}; Boss: {bossError}");
            }

            EditorUtility.SetDirty(normal);
            EditorUtility.SetDirty(boss);
        }

        internal static CardData[] BuildApprovedRewardPool(
            IReadOnlyList<CardData> cards)
        {
            if (cards == null)
            {
                throw new ArgumentNullException(nameof(cards));
            }

            var byId = new Dictionary<string, CardData>(StringComparer.Ordinal);
            for (int index = 0; index < cards.Count; index++)
            {
                CardData card = cards[index];
                if (card == null || string.IsNullOrEmpty(card.Id))
                {
                    continue;
                }

                if (byId.ContainsKey(card.Id))
                {
                    throw new InvalidOperationException(
                        $"Duplicate generated card id: {card.Id}");
                }

                byId.Add(card.Id, card);
            }

            var approved = new CardData[ApprovedRewardCardIds.Length];
            for (int index = 0; index < ApprovedRewardCardIds.Length; index++)
            {
                string id = ApprovedRewardCardIds[index];
                if (!byId.TryGetValue(id, out CardData card))
                {
                    throw new InvalidOperationException(
                        $"Approved reward card is missing: {id}");
                }

                approved[index] = card;
            }

            return approved;
        }

        internal static CardData LoadCard(string id)
        {
            return WeaponBasicAttackContentBuilder.LoadCard(id);
        }

        private static CardData Card(
            string id,
            string displayName,
            string description,
            int cost,
            CardType cardType,
            CardTargetType targetType,
            CardEffectData[] effects,
            params string[] tags)
        {
            CardData card = LoadOrCreate<CardData>(CardsFolder + "/" + id + ".asset");
            Sprite artwork = card.Artwork;
            card.name = id;
            card.Id = id;
            card.DisplayName = displayName;
            card.Description = description;
            card.Cost = cost;
            card.CardType = cardType;
            card.TargetType = targetType;
            card.Effects = effects;
            card.Rarity = CardRarity.Common;
            card.Tags = tags ?? Array.Empty<string>();
            card.Artwork = artwork != null
                ? artwork
                : AssetDatabase.LoadAssetAtPath<Sprite>(FallbackArtworkPath);
            EditorUtility.SetDirty(card);
            return card;
        }

        private static CardEffectData Effect(
            string assetId,
            CardEffectType effectType,
            CardTargetRule targetRule,
            int baseValue = 0,
            float duration = 0f,
            int stackCount = 1,
            float multiplier = 0f,
            int limit = 0,
            string statusId = null,
            int blockLifetimeUnits = 1,
            int blockCap = 0,
            float finalDamageMultiplier = 1f)
        {
            CardEffectData effect =
                LoadOrCreate<CardEffectData>(EffectsFolder + "/" + assetId + ".asset");
            effect.name = assetId;
            effect.EffectType = effectType;
            effect.TargetRule = targetRule;
            effect.BaseValue = baseValue;
            effect.BlockLifetimeUnits = blockLifetimeUnits;
            effect.BlockCap = blockCap;
            effect.Duration = duration;
            effect.StackCount = stackCount;
            effect.Multiplier = multiplier;
            effect.FinalDamageMultiplier = finalDamageMultiplier;
            effect.Limit = limit;
            effect.StatusEffectId = statusId;
            EditorUtility.SetDirty(effect);
            return effect;
        }

        private static T LoadOrCreate<T>(string path)
            where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                return asset;
            }

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void EnsureBurnPresentation()
        {
            const string catalogPath =
                "Assets/ScriptableObjects/UI/CardMode/StatusEffectPresentationCatalog.asset";
            StatusEffectPresentationCatalog catalog =
                AssetDatabase.LoadAssetAtPath<StatusEffectPresentationCatalog>(
                    catalogPath);
            if (catalog == null || catalog.Entries == null)
            {
                return;
            }

            foreach (StatusEffectPresentationData entry in catalog.Entries)
            {
                if (entry != null
                    && entry.StatusEffectId == StatusEffects.BurnId)
                {
                    entry.DisplayName = "화상";
                    entry.Description =
                        "액션 모드에서는 주기적으로, 카드 모드에서는 적 행동 종료와 카드 턴 종료에 "
                        + $"중첩 수치의 {StatusEffects.BurnDamagePerStack}배만큼 피해를 주고 1 감소합니다.";
                    entry.CounterDisplayMode =
                        StatusEffectCounterDisplayMode.Strength;
                    EditorUtility.SetDirty(catalog);
                    return;
                }
            }
        }

        private static void RefreshGeneratedDescriptions(
            IReadOnlyList<CardData> persistentCards,
            BasicAttackCardCatalog weaponCatalog)
        {
            const string catalogPath =
                "Assets/ScriptableObjects/UI/CardMode/StatusEffectPresentationCatalog.asset";
            StatusEffectPresentationCatalog statusCatalog =
                AssetDatabase.LoadAssetAtPath<StatusEffectPresentationCatalog>(
                    catalogPath);
            if (statusCatalog == null)
            {
                throw new InvalidOperationException(
                    "Status effect presentation catalog is required to refresh card descriptions.");
            }

            var generator = new CardEffectDescriptionGenerator(statusCatalog);
            for (int index = 0; index < persistentCards.Count; index++)
            {
                RefreshGeneratedDescription(persistentCards[index], generator);
            }

            BasicAttackCardCatalog.WeaponCardMapping[] mappings =
                weaponCatalog.WeaponMappings;
            for (int index = 0; index < mappings.Length; index++)
            {
                RefreshGeneratedDescription(mappings[index].AttackCard, generator);
            }
        }

        private static void RefreshGeneratedDescription(
            CardData card,
            CardEffectDescriptionGenerator generator)
        {
            if (!generator.TryGenerate(
                    card,
                    out string description,
                    out string error))
            {
                throw new InvalidOperationException(
                    $"Generated card {card.Id} has an invalid description: {error}");
            }

            card.Description = description;
            EditorUtility.SetDirty(card);
        }

        private static void SaveCardBalanceAssetsIfDirty(
            IReadOnlyList<CardData> persistentCards)
        {
            for (int index = 0; index < persistentCards.Count; index++)
            {
                SaveCardAndEffectsIfDirty(persistentCards[index]);
            }

            BasicAttackCardCatalog weaponCatalog =
                AssetDatabase.LoadAssetAtPath<BasicAttackCardCatalog>(
                    WeaponBasicAttackContentBuilder.CatalogPath);
            if (weaponCatalog == null)
            {
                throw new InvalidOperationException(
                    "Basic attack card catalog is missing after balance authoring.");
            }

            SaveCardAndEffectsIfDirty(weaponCatalog.BasicAttackSlotCard);
            for (int index = 0;
                 index < weaponCatalog.WeaponMappings.Length;
                 index++)
            {
                SaveCardAndEffectsIfDirty(
                    weaponCatalog.WeaponMappings[index].AttackCard);
            }
            AssetDatabase.SaveAssetIfDirty(weaponCatalog);

            const string statusCatalogPath =
                "Assets/ScriptableObjects/UI/CardMode/StatusEffectPresentationCatalog.asset";
            StatusEffectPresentationCatalog statusCatalog =
                AssetDatabase.LoadAssetAtPath<StatusEffectPresentationCatalog>(
                    statusCatalogPath);
            if (statusCatalog != null)
            {
                AssetDatabase.SaveAssetIfDirty(statusCatalog);
            }
        }

        private static void SaveCardAndEffectsIfDirty(CardData card)
        {
            if (card == null)
            {
                throw new InvalidOperationException(
                    "Generated card is missing while saving balance assets.");
            }

            if (card.Effects != null)
            {
                for (int index = 0; index < card.Effects.Length; index++)
                {
                    CardEffectData effect = card.Effects[index];
                    if (effect != null)
                    {
                        AssetDatabase.SaveAssetIfDirty(effect);
                    }
                }
            }

            AssetDatabase.SaveAssetIfDirty(card);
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
