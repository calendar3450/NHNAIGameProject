using System;
using System.Collections;
using Game.Core.Events;
using Game.Core.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Cards.Demo
{
    /// <summary>
    /// Displays one combatant's shared Block value and emits presentation signals
    /// without applying gameplay mutations.
    /// </summary>
    public sealed class BlockHudPresenter : MonoBehaviour
    {
        [SerializeField] private GameObject shieldRoot;
        [SerializeField] private TMP_Text valueText;
        [SerializeField] private Image shieldImage;
        [SerializeField] private CardModeVisualStyle visualStyle;

        private CombatantState owner;
        private DamageResolver damageResolver;
        private Coroutine presentationRoutine;
        private readonly BlockBrokenShieldPresentationState brokenShieldState =
            new BlockBrokenShieldPresentationState();
        private Vector3 baseScale = Vector3.one;
        private bool isHoldingAbsorbedValue;

        public event Action<BlockPresentationSignal> OnPresentationRequested;

        public void Initialize(
            GameObject root,
            TMP_Text value,
            Image image = null,
            CardModeVisualStyle style = null)
        {
            shieldRoot = root;
            valueText = value;
            shieldImage = image;
            if (style != null)
            {
                visualStyle = style;
            }
            if (shieldRoot != null)
            {
                baseScale = shieldRoot.transform.localScale;
            }
            Refresh();
        }

        public bool Bind(
            CombatantState combatant,
            DamageResolver sharedDamageResolver = null)
        {
            if (combatant == null || shieldRoot == null || valueText == null)
            {
                return false;
            }

            Unbind();
            owner = combatant;
            owner.OnBlockChanged += HandleBlockChanged;
            damageResolver = sharedDamageResolver;
            if (damageResolver != null)
            {
                damageResolver.AttackResolved += HandleAttackResolved;
            }
            Refresh();
            return true;
        }

        public void Unbind()
        {
            StopPresentation();
            if (damageResolver != null)
            {
                damageResolver.AttackResolved -= HandleAttackResolved;
                damageResolver = null;
            }
            if (owner != null)
            {
                owner.OnBlockChanged -= HandleBlockChanged;
                owner = null;
            }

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

        private void HandleBlockChanged(BlockChangedEventArgs args)
        {
            BlockPresentationSignal signal = BlockPresentationMapper.Map(args);
            if (signal.Type != BlockPresentationSignalType.None)
            {
                OnPresentationRequested?.Invoke(signal);
                if (signal.Type == BlockPresentationSignalType.Absorbed
                    && signal.Current <= 0)
                {
                    StopPresentation();
                    // AttackResolved is published after the shared Block state
                    // changes. Defer the zero refresh one frame so only a direct
                    // overflow hit can replace this shield with its broken state.
                    presentationRoutine = StartCoroutine(DeferZeroRefresh());
                    return;
                }

                PlayPresentation(signal);
                return;
            }

            if (args.Reason == BlockChangeReason.Expired
                && args.Current == 0
                && presentationRoutine != null
                && isHoldingAbsorbedValue)
            {
                return;
            }

            // Expiry is a state refresh, not combat feedback. Cancel any stale
            // pulse before hiding or settling the shield at the current value.
            StopPresentation();
            Refresh();
        }

        private void HandleAttackResolved(AttackResolvedEventArgs args)
        {
            if (!isActiveAndEnabled
                || !BlockPresentationMapper.ShouldShowBrokenShield(args, owner))
            {
                return;
            }

            StopPresentation();
            if (shieldRoot == null)
            {
                return;
            }

            shieldRoot.SetActive(true);
            if (valueText != null)
            {
                valueText.text = "0";
            }

            SetShieldSprite(broken: true);
            brokenShieldState.Begin(ResolveBrokenShieldDuration());
            presentationRoutine = StartCoroutine(PresentBrokenShield());
        }

        private void PlayPresentation(BlockPresentationSignal signal)
        {
            StopPresentation();
            if (!isActiveAndEnabled || shieldRoot == null || valueText == null)
            {
                return;
            }

            isHoldingAbsorbedValue =
                signal.Type == BlockPresentationSignalType.Absorbed
                && signal.Current > 0;
            presentationRoutine = StartCoroutine(PresentSignal(signal));
        }

        private IEnumerator PresentSignal(BlockPresentationSignal signal)
        {
            // Keep the final Block value visible for the pulse instead of showing
            // an ambiguous standalone decrement such as "-3".
            shieldRoot.SetActive(true);
            SetShieldSprite(broken: false);
            valueText.text = signal.TransitionText;
            float duration = visualStyle == null
                ? 0.25f
                : visualStyle.BlockPulseSeconds;
            duration = Mathf.Max(0.01f, duration);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float scale = Mathf.Lerp(1.2f, 1f, t);
                shieldRoot.transform.localScale = baseScale * scale;
                yield return null;
            }

            presentationRoutine = null;
            isHoldingAbsorbedValue = false;
            shieldRoot.transform.localScale = baseScale;
            Refresh();
        }

        private IEnumerator DeferZeroRefresh()
        {
            yield return null;
            presentationRoutine = null;
            Refresh();
        }

        private IEnumerator PresentBrokenShield()
        {
            while (brokenShieldState.Advance(Time.unscaledDeltaTime))
            {
                yield return null;
            }

            presentationRoutine = null;
            SetShieldSprite(broken: false);
            Refresh();
        }

        private void StopPresentation()
        {
            if (presentationRoutine != null)
            {
                StopCoroutine(presentationRoutine);
                presentationRoutine = null;
            }

            isHoldingAbsorbedValue = false;
            brokenShieldState.Cancel();

            if (shieldRoot != null)
            {
                shieldRoot.transform.localScale = baseScale;
            }

            SetShieldSprite(broken: false);
        }

        private void Refresh()
        {
            int block = owner?.Block ?? 0;
            if (valueText != null)
            {
                valueText.text = block.ToString();
            }

            if (shieldRoot != null)
            {
                shieldRoot.SetActive(block > 0);
            }
        }

        private void SetShieldSprite(bool broken)
        {
            if (shieldImage == null || visualStyle == null)
            {
                return;
            }

            Sprite sprite = broken
                ? visualStyle.BrokenBlockShieldSprite
                : visualStyle.BlockShieldSprite;
            if (sprite != null)
            {
                shieldImage.sprite = sprite;
            }
        }

        private float ResolveBrokenShieldDuration()
        {
            return visualStyle == null
                ? 0.18f
                : visualStyle.BlockBreakSeconds;
        }
    }
}
