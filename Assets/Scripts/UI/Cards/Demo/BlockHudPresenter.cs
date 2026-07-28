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

        private CombatantState owner;
        private Coroutine presentationRoutine;
        private Vector3 baseScale = Vector3.one;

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
            if (owner != null)
            {
                owner.OnBlockChanged -= HandleBlockChanged;
                owner = null;
            }

            Refresh();
        }

        private void OnDisable()
        {
            StopPresentation();
            Unbind();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void HandleBlockChanged(BlockChangedEventArgs args)
        {
            BlockPresentationSignal signal = BlockPresentationMapper.Map(args);
            Refresh();
            if (signal.Type != BlockPresentationSignalType.None)
            {
                OnPresentationRequested?.Invoke(signal);
                PlayPresentation(signal);
            }
        }

        private void PlayPresentation(BlockPresentationSignal signal)
        {
            StopPresentation();
            if (!isActiveAndEnabled || shieldRoot == null || valueText == null)
            {
                return;
            }

            presentationRoutine = StartCoroutine(PresentSignal(signal));
        }

        private IEnumerator PresentSignal(BlockPresentationSignal signal)
        {
            shieldRoot.SetActive(true);
            valueText.text = signal.PopupAmount > 0
                ? $"+{signal.PopupAmount}"
                : signal.PopupAmount.ToString();
            const float duration = 0.3f;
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
