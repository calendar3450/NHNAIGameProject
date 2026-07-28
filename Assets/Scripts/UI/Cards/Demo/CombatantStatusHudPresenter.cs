using System.Collections.Generic;
using Game.Core.Events;
using Game.Core.Runtime;
using UnityEngine;

namespace Game.UI.Cards.Demo
{
    /// <summary>
    /// Mirrors a combatant's read-only status collection into pooled icon views.
    /// </summary>
    public sealed class CombatantStatusHudPresenter : MonoBehaviour
    {
        [SerializeField] private RectTransform iconRoot;
        [SerializeField] private StatusEffectIconView iconPrefab;
        [SerializeField] private StatusEffectPresentationCatalog catalog;
        [SerializeField] private TooltipPresenter tooltip;

        private readonly List<StatusEffectIconView> pool =
            new List<StatusEffectIconView>();
        private CombatantState owner;

        public int VisibleCount { get; private set; }
        public StatusEffectsChangeKind LastChangeKind { get; private set; }
        public string LastChangedStatusId { get; private set; }

        public void Initialize(
            RectTransform root,
            StatusEffectIconView prefab,
            StatusEffectPresentationCatalog presentationCatalog,
            TooltipPresenter tooltipPresenter)
        {
            iconRoot = root;
            iconPrefab = prefab;
            catalog = presentationCatalog;
            tooltip = tooltipPresenter;
            Refresh();
        }

        public bool Bind(CombatantState combatant)
        {
            if (combatant == null
                || iconRoot == null
                || iconPrefab == null
                || catalog == null)
            {
                return false;
            }

            Unbind();
            owner = combatant;
            owner.OnStatusEffectsChanged += HandleStatusEffectsChanged;
            Refresh();
            return true;
        }

        public void Unbind()
        {
            if (owner != null)
            {
                owner.OnStatusEffectsChanged -= HandleStatusEffectsChanged;
                owner = null;
            }

            tooltip?.Hide();
            LastChangedStatusId = null;
            VisibleCount = 0;
            Refresh();
        }

        private void OnDisable()
        {
            Unbind();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void HandleStatusEffectsChanged(StatusEffectsChangedEventArgs args)
        {
            LastChangeKind = args.Kind;
            LastChangedStatusId = args.StatusEffectId;
            Refresh();
            if (args.Kind == StatusEffectsChangeKind.Applied
                || args.Kind == StatusEffectsChangeKind.Reapplied)
            {
                PlayPulse(args.StatusEffectId);
            }
        }

        private void Refresh()
        {
            IReadOnlyList<StatusEffectDisplayModel> models =
                owner == null
                    ? System.Array.Empty<StatusEffectDisplayModel>()
                    : catalog.CreateDisplayModels(owner.StatusEffects);
            EnsurePool(models.Count);
            VisibleCount = models.Count;
            for (int index = 0; index < pool.Count; index++)
            {
                StatusEffectIconView view = pool[index];
                if (view == null)
                {
                    // Unity can destroy child views before the host presenter
                    // receives its scene-unload disable callback.
                    continue;
                }

                bool visible = index < models.Count;
                view.gameObject.SetActive(visible);
                if (visible)
                {
                    view.Bind(models[index]);
                }
            }
        }

        private void EnsurePool(int count)
        {
            while (pool.Count < count)
            {
                StatusEffectIconView view = Instantiate(iconPrefab, iconRoot);
                pool.Add(view);
            }
        }

        private void PlayPulse(string statusEffectId)
        {
            for (int index = 0; index < pool.Count; index++)
            {
                StatusEffectIconView view = pool[index];
                if (view != null
                    && view.gameObject.activeSelf
                    && view.BoundStatusId == statusEffectId)
                {
                    view.PlayPulse();
                    return;
                }
            }
        }
    }
}
