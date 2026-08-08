using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.UI.Cards.Demo
{
    /// <summary>
    /// Maps EnemyData definition IDs to fixed card-mode portrait sprites. Enemy data stays
    /// free of UI asset references.
    /// </summary>
    [CreateAssetMenu(
        menuName = "Game/Card Mode/Enemy Card View Catalog",
        fileName = "EnemyCardViewCatalog")]
    public sealed class EnemyCardViewCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            [SerializeField] private string enemyId;
            [SerializeField] private Sprite portrait;

            public Entry(string id, Sprite sprite)
            {
                enemyId = id;
                portrait = sprite;
            }

            public string EnemyId => enemyId;
            public string DefinitionId => enemyId;
            public Sprite Portrait => portrait;
        }

        [SerializeField] private Sprite missingPortrait;
        [SerializeField] private List<Entry> entries = new List<Entry>();

        public Sprite MissingPortrait => missingPortrait;

        /// <summary>
        /// Resolves an exact content mapping. A fallback portrait is returned for
        /// display safety, while the bool remains false so validation can fail.
        /// </summary>
        public bool TryResolve(string definitionId, out Sprite portrait)
        {
            if (!string.IsNullOrWhiteSpace(definitionId))
            {
                for (int index = 0; index < entries.Count; index++)
                {
                    Entry entry = entries[index];
                    if (entry != null
                        && entry.Portrait != null
                        && string.Equals(
                            entry.DefinitionId,
                            definitionId,
                            StringComparison.Ordinal))
                    {
                        portrait = entry.Portrait;
                        return true;
                    }
                }
            }

            portrait = missingPortrait;
            return false;
        }

        /// <summary>Runtime/test setup hook; asset builders should serialize the same fields.</summary>
        public void Configure(Sprite fallback, IReadOnlyList<Entry> mappings)
        {
            missingPortrait = fallback;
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

        /// <summary>Replaces or appends one exact mapping without rebuilding the catalog.</summary>
        public void Upsert(string definitionId, Sprite portrait)
        {
            if (string.IsNullOrWhiteSpace(definitionId))
            {
                throw new ArgumentException("Enemy definition ID is required.", nameof(definitionId));
            }
            if (portrait == null)
            {
                throw new ArgumentNullException(nameof(portrait));
            }

            for (int index = 0; index < entries.Count; index++)
            {
                if (entries[index] != null
                    && string.Equals(
                        entries[index].DefinitionId,
                        definitionId,
                        StringComparison.Ordinal))
                {
                    entries[index] = new Entry(definitionId, portrait);
                    return;
                }
            }

            entries.Add(new Entry(definitionId, portrait));
        }
    }
}
