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

            public IntentType IntentType => intentType;
            public IntentPresentationCategory Category => category;
            public Sprite Icon => icon;
        }

        [SerializeField] private Sprite missingIcon;
        [SerializeField] private List<Entry> entries = new List<Entry>();

        public bool TryResolve(
            IntentType intentType,
            out IntentPresentationCategory category,
            out Sprite icon)
        {
            for (int index = 0; index < entries.Count; index++)
            {
                Entry entry = entries[index];
                if (entry != null
                    && entry.IntentType == intentType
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
    }
}
