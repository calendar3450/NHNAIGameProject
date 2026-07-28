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
        [SerializeField] private RectTransform spriteRoot;
        [SerializeField] private Graphic tintGraphic;
        [SerializeField] private Text blockPopup;
        [SerializeField] private Text healthPopup;
        [SerializeField, Min(0f)] private float hitDuration = 0.16f;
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
            if (playback == null)
            {
                playback = StartCoroutine(PlayQueue());
            }
        }

        private IEnumerator PlayQueue()
        {
            while (pending.Count > 0)
            {
                CombatHitFeedback feedback = pending.Dequeue();
                ShowPopup(blockPopup, feedback.BlockedDamage, new Color(0.35f, 0.75f, 1f));
                ShowPopup(healthPopup, feedback.HealthDamage, new Color(1f, 0.3f, 0.3f));

                float duration = Mathf.Max(0.01f, hitDuration);
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float normalized = Mathf.Clamp01(elapsed / duration);
                    if (feedback.Shake && spriteRoot != null)
                    {
                        float offset = Mathf.Sin(normalized * Mathf.PI * 4f)
                            * shakeDistance
                            * (1f - normalized);
                        spriteRoot.anchoredPosition =
                            originalPosition + Vector2.right * offset;
                    }

                    if (feedback.FlashHealth && tintGraphic != null)
                    {
                        tintGraphic.color = Color.Lerp(
                            healthFlashColor,
                            originalColor,
                            normalized);
                    }

                    yield return null;
                }

                RestoreView();
            }

            playback = null;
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
