using System;
using System.Collections;
using Game.Core.Events;
using Game.Core.Runtime;
using TMPro;
using UnityEngine;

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
        [SerializeField] private CardModeVisualStyle visualStyle;

        private CombatantState owner;
        private Coroutine presentationRoutine;
        private Vector3 baseScale = Vector3.one;
        private bool isHoldingAbsorbedValue;

        public event Action<BlockPresentationSignal> OnPresentationRequested;

        public void Initialize(GameObject root, TMP_Text value)
        {
            shieldRoot = root;
            valueText = value;
            if (shieldRoot != null)
            {
                baseScale = shieldRoot.transform.localScale;
            }
            Refresh();
        }

        public bool Bind(CombatantState combatant)
        {
            if (combatant == null || shieldRoot == null || valueText == null)
            {
                return false;
            }

            Unbind();
            owner = combatant;
            owner.OnBlockChanged += HandleBlockChanged;
            Refresh();
            return true;
        }

        public void Unbind()
        {
            StopPresentation();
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
                    Refresh();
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

        private void StopPresentation()
        {
            if (presentationRoutine != null)
            {
                StopCoroutine(presentationRoutine);
                presentationRoutine = null;
            }

            isHoldingAbsorbedValue = false;

            if (shieldRoot != null)
            {
                shieldRoot.transform.localScale = baseScale;
            }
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
    }
}
