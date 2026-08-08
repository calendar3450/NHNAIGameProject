using System;
using System.Collections.Generic;
using Game.Enemies;
using UnityEngine;

namespace Game.UI.Cards.Demo
{
    [CreateAssetMenu(
        menuName = "Game/Card Mode/Intent Presentation Catalog",
        fileName = "IntentPresentationCatalog")]
    public sealed class IntentPresentationCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            [SerializeField] private IntentType intentType;
            [SerializeField] private bool usesSemanticKey;
            [SerializeField] private IntentPresentationKey presentationKey;
            [SerializeField] private IntentPresentationCategory category;
            [SerializeField] private Sprite icon;

            public Entry(
                IntentType type,
                IntentPresentationCategory presentationCategory,
                Sprite sprite)
            {
                intentType = type;
                category = presentationCategory;
                icon = sprite;
            }

            public Entry(
                IntentPresentationKey key,
                IntentPresentationCategory presentationCategory,
                Sprite sprite)
            {
                presentationKey = key;
                usesSemanticKey = true;
                category = presentationCategory;
                icon = sprite;
            }

            public IntentType IntentType => intentType;
            public IntentPresentationKey PresentationKey => presentationKey;
            public IntentPresentationCategory Category => category;
            public Sprite Icon => icon;

            public bool Matches(IntentPresentationKey key)
            {
                return usesSemanticKey
                    ? presentationKey == key
                    : LegacyKey(intentType) == key;
            }

            private static IntentPresentationKey LegacyKey(IntentType type)
            {
                switch (type)
                {
                    case IntentType.Attack:
                        return IntentPresentationKey.Attack;
                    case IntentType.Defend:
                        return IntentPresentationKey.Defense;
                    case IntentType.ApplyStatus:
                        return IntentPresentationKey.Slow;
                    default:
                        return IntentPresentationKey.Attack;
                }
            }
        }

        [SerializeField] private Sprite missingIcon;
        [SerializeField] private List<Entry> entries = new List<Entry>();

        public Sprite FallbackIcon => missingIcon;

        public bool TryResolve(
            IntentType intentType,
            out IntentPresentationCategory category,
            out Sprite icon)
        {
            return TryResolve(
                intentType == IntentType.Defend
                    ? IntentPresentationKey.Defense
                    : intentType == IntentType.ApplyStatus
                        ? IntentPresentationKey.Slow
                        : IntentPresentationKey.Attack,
                out category,
                out icon);
        }

        public bool TryResolve(
            IntentPresentationKey key,
            out IntentPresentationCategory category,
            out Sprite icon)
        {
            for (int index = 0; index < entries.Count; index++)
            {
                Entry entry = entries[index];
                if (entry != null
                    && entry.Matches(key)
                    && entry.Icon != null)
                {
                    category = entry.Category;
                    icon = entry.Icon;
                    return true;
                }
            }

            category = IntentPresentationCategory.Unknown;
            icon = missingIcon;
            return false;
        }

        /// <summary>Runtime/test setup hook; asset builders serialize the same fields.</summary>
        public void Configure(Sprite fallback, IReadOnlyList<Entry> mappings)
        {
            missingIcon = fallback;
            entries.Clear();
            if (mappings == null)
            {
                return;
            }

            for (int index = 0; index < mappings.Count; index++)
            {
                entries.Add(mappings[index]);
            }
        }

        /// <summary>Replaces or appends one semantic mapping without rebuilding the catalog.</summary>
        public void Upsert(
            IntentPresentationKey key,
            IntentPresentationCategory category,
            Sprite icon)
        {
            if (icon == null)
            {
                throw new ArgumentNullException(nameof(icon));
            }

            for (int index = 0; index < entries.Count; index++)
            {
                if (entries[index] != null && entries[index].Matches(key))
                {
                    entries[index] = new Entry(key, category, icon);
                    return;
                }
            }

            entries.Add(new Entry(key, category, icon));
        }
    }
}
