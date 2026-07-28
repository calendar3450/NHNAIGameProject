using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.UI.Cards.Demo
{
    /// <summary>
    /// Toggles presentation-only diagnostics. It never changes battle state.
    /// </summary>
    public sealed class CardDebugHudTogglePresenter : MonoBehaviour
    {
        [SerializeField] private GameObject debugHudRoot;
        [SerializeField] private bool visibleOnStart;

        private bool initialized;

        public bool IsVisible =>
            debugHudRoot != null && debugHudRoot.activeSelf;

        public bool Initialize(GameObject root, bool initiallyVisible = false)
        {
            if (root == null)
            {
                Debug.LogError("CardDebugHudTogglePresenter requires a HUD root.", this);
                return false;
            }

            debugHudRoot = root;
            visibleOnStart = initiallyVisible;
            initialized = true;
            SetVisible(visibleOnStart);
            return true;
        }

        public void Toggle()
        {
            SetVisible(!IsVisible);
        }

        public void SetVisible(bool visible)
        {
            if (debugHudRoot != null)
            {
                debugHudRoot.SetActive(visible);
            }
        }

        private void Awake()
        {
            if (!initialized)
            {
                SetVisible(visibleOnStart);
                initialized = true;
            }
        }

        private void Update()
        {
            if (Keyboard.current != null
                && Keyboard.current.f8Key.wasPressedThisFrame)
            {
                Toggle();
            }
        }
    }
}
