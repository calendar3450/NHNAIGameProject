using System.Collections;
using System.Collections.Generic;
using Game.Core.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Cards.Demo
{
    /// <summary>
    /// Replays immutable hit results and restores the target view on every
    /// lifecycle exit. Shared materials are never modified.
    /// </summary>
    public sealed class CombatHitFeedbackPresenter : MonoBehaviour
    {
        public const float MinimumPopupHoldSeconds = 0.65f;

        [SerializeField] private RectTransform spriteRoot;
        [SerializeField] private Graphic tintGraphic;
        [SerializeField] private Text blockPopup;
        [SerializeField] private Text healthPopup;
        [SerializeField] private CardModeVisualStyle visualStyle;
        [SerializeField, Min(0f)] private float hitDuration = 0.18f;
        [SerializeField, Min(MinimumPopupHoldSeconds)]
        private float popupHoldDuration = MinimumPopupHoldSeconds;
        [SerializeField, Min(0f)] private float popupFadeDuration = 0.1f;
        [SerializeField, Min(0f)] private float shakeDistance = 8f;
        [SerializeField] private Color healthFlashColor =
            new Color(1f, 0.25f, 0.25f, 1f);

        private readonly Queue<CombatHitFeedback> pending =
            new Queue<CombatHitFeedback>();
        private DamageResolver resolver;
        private CombatantState target;
        private Coroutine playback;
        private Vector2 originalPosition;
        private Color originalColor = Color.white;
        private bool isBound;

        public bool Bind(DamageResolver damageResolver, CombatantState combatant)
        {
            if (damageResolver == null || combatant == null || spriteRoot == null)
            {
                Debug.LogError(
                    "CombatHitFeedbackPresenter requires resolver, target, and sprite root.",
                    this);
                return false;
            }

            Unbind();
            resolver = damageResolver;
            target = combatant;
            originalPosition = spriteRoot.anchoredPosition;
            originalColor = tintGraphic != null ? tintGraphic.color : Color.white;
            resolver.AttackResolved += HandleAttackResolved;
            isBound = true;
            RestoreView();
            return true;
        }

        public void Unbind()
        {
            if (isBound && resolver != null)
            {
                resolver.AttackResolved -= HandleAttackResolved;
            }

            isBound = false;
            resolver = null;
            target = null;
            pending.Clear();
            StopPlayback();
            RestoreView();
        }

        private void OnDisable()
        {
            pending.Clear();
            StopPlayback();
            RestoreView();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void HandleAttackResolved(AttackResolvedEventArgs args)
        {
            if (!isActiveAndEnabled
                || args == null
                || !ReferenceEquals(args.Target, target))
            {
                return;
            }

            CombatHitFeedback feedback = CombatHitFeedbackMapper.Map(args);
            if (!feedback.HasVisual)
            {
                return;
            }

            pending.Enqueue(feedback);
        }

        private void LateUpdate()
        {
            // DamageResolver emits every hit in one synchronous combat step.
            // Starting in LateUpdate lets that burst form one readable total rather
            // than extending the enemy-action gate by one hold duration per hit.
            if (playback == null && pending.Count > 0)
            {
                playback = StartCoroutine(PlayQueue());
            }
        }

        private IEnumerator PlayQueue()
        {
            while (pending.Count > 0)
            {
                CombatHitFeedback feedback = pending.Dequeue();
                while (pending.Count > 0)
                {
                    feedback = feedback.Combine(pending.Dequeue());
                }

                if (blockPopup != null)
                {
                    blockPopup.gameObject.SetActive(false);
                }
                ShowPopup(healthPopup, feedback.HealthDamage, new Color(1f, 0.3f, 0.3f));

                // Shake and tint are deliberately brief, while damage numbers
                // remain readable. Both tracks use unscaled time and run in
                // parallel so the default presentation stays within one second.
                float effectDuration = Mathf.Max(0.01f, ResolveHitEffectDuration());
                float popupHold = Mathf.Max(0f, ResolvePopupHoldDuration());
                float popupFade = Mathf.Max(0f, ResolvePopupFadeDuration());
                float popupDuration = healthPopup != null && feedback.HealthDamage > 0
                    ? popupHold + popupFade
                    : 0f;
                float duration = Mathf.Max(effectDuration, popupDuration);
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float effectProgress =
                        Mathf.Clamp01(elapsed / effectDuration);
                    if (elapsed < effectDuration
                        && feedback.Shake
                        && spriteRoot != null)
                    {
                        float offset = Mathf.Sin(effectProgress * Mathf.PI * 4f)
                            * shakeDistance
                            * (1f - effectProgress);
                        spriteRoot.anchoredPosition =
                            originalPosition + Vector2.right * offset;
                    }
                    else if (spriteRoot != null)
                    {
                        spriteRoot.anchoredPosition = originalPosition;
                    }

                    if (elapsed < effectDuration
                        && feedback.FlashHealth
                        && tintGraphic != null)
                    {
                        tintGraphic.color = Color.Lerp(
                            healthFlashColor,
                            originalColor,
                            effectProgress);
                    }
                    else if (tintGraphic != null)
                    {
                        tintGraphic.color = originalColor;
                    }

                    float popupAlpha = ResolvePopupAlpha(
                        elapsed,
                        popupHold,
                        popupFade);
                    SetPopupAlpha(blockPopup, popupAlpha);
                    SetPopupAlpha(healthPopup, popupAlpha);

                    yield return null;
                }

                RestoreView();
            }

            playback = null;
        }

        private float ResolveHitEffectDuration()
        {
            return visualStyle == null
                ? hitDuration
                : visualStyle.HitEffectSeconds;
        }

        private float ResolvePopupHoldDuration()
        {
            float configured = visualStyle == null
                ? popupHoldDuration
                : visualStyle.HitPopupHoldSeconds;
            return Mathf.Max(MinimumPopupHoldSeconds, configured);
        }

        private float ResolvePopupFadeDuration()
        {
            return visualStyle == null
                ? popupFadeDuration
                : visualStyle.HitPopupFadeSeconds;
        }

        private static float ResolvePopupAlpha(
            float elapsed,
            float holdDuration,
            float fadeDuration)
        {
            if (elapsed <= holdDuration)
            {
                return 1f;
            }

            if (fadeDuration <= 0f)
            {
                return 0f;
            }

            return 1f - Mathf.Clamp01(
                (elapsed - holdDuration) / fadeDuration);
        }

        private static void SetPopupAlpha(Text text, float alpha)
        {
            if (text == null || !text.gameObject.activeSelf)
            {
                return;
            }

            Color color = text.color;
            color.a = alpha;
            text.color = color;
        }

        private static void ShowPopup(Text text, int amount, Color color)
        {
            if (text == null)
            {
                return;
            }

            text.gameObject.SetActive(amount > 0);
            text.text = amount > 0 ? $"-{amount}" : string.Empty;
            text.color = color;
        }

        private void StopPlayback()
        {
            if (playback == null)
            {
                return;
            }

            StopCoroutine(playback);
            playback = null;
        }

        private void RestoreView()
        {
            if (spriteRoot != null)
            {
                spriteRoot.anchoredPosition = originalPosition;
            }

            if (tintGraphic != null)
            {
                tintGraphic.color = originalColor;
            }

            if (blockPopup != null)
            {
                blockPopup.gameObject.SetActive(false);
            }

            if (healthPopup != null)
            {
                healthPopup.gameObject.SetActive(false);
            }
        }
    }
}
