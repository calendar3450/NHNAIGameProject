using Game.Core.Events;
using Game.Core.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 읽기 전용 체력 상태를 UGUI Slider와 Text에 표시한다.
    /// </summary>
    public sealed class HealthHudPresenter : MonoBehaviour
    {
        private const string EmptyHealthText = "0 / 0";

        [SerializeField]
        private Slider healthSlider;

        [SerializeField]
        private Text healthText;

        private IHealthState healthState;
        private bool isSubscribed;

        public bool Initialize(Slider slider, Text text)
        {
            if (slider == null || text == null)
            {
                Debug.LogError(
                    "HealthHudPresenter requires both a Slider and Text.",
                    this);
                return false;
            }

            healthSlider = slider;
            healthText = text;
            ConfigureSlider();

            if (healthState == null)
            {
                ResetDisplay();
            }
            else
            {
                Refresh();
            }

            return true;
        }

        public bool Bind(IHealthState state)
        {
            if (state == null)
            {
                Debug.LogError(
                    "HealthHudPresenter cannot bind a null health state.",
                    this);
                return false;
            }

            if (!HasValidView())
            {
                Debug.LogError(
                    "HealthHudPresenter must be initialized with a Slider and Text before binding.",
                    this);
                return false;
            }

            Unsubscribe();
            healthState = state;

            if (isActiveAndEnabled)
            {
                Subscribe();
            }

            Refresh();
            return true;
        }

        public void Unbind()
        {
            Unsubscribe();
            healthState = null;

            if (HasValidView())
            {
                ResetDisplay();
            }
        }

        private void OnEnable()
        {
            if (healthState == null || !HasValidView())
            {
                return;
            }

            Subscribe();
            Refresh();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (isSubscribed || healthState == null)
            {
                return;
            }

            healthState.OnHealthChanged += OnHealthChanged;
            isSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (!isSubscribed || healthState == null)
            {
                isSubscribed = false;
                return;
            }

            healthState.OnHealthChanged -= OnHealthChanged;
            isSubscribed = false;
        }

        private void OnHealthChanged(HealthChangedEventArgs eventArgs)
        {
            Refresh();
        }

        private void Refresh()
        {
            if (healthState == null || !HasValidView())
            {
                return;
            }

            ConfigureSlider();
            healthSlider.maxValue = healthState.MaxHealth;
            healthSlider.SetValueWithoutNotify(healthState.CurrentHealth);
            healthText.text = $"{healthState.CurrentHealth} / {healthState.MaxHealth}";
        }

        private void ResetDisplay()
        {
            ConfigureSlider();
            healthSlider.maxValue = 1f;
            healthSlider.SetValueWithoutNotify(0f);
            healthText.text = EmptyHealthText;
        }

        private void ConfigureSlider()
        {
            healthSlider.minValue = 0f;
            healthSlider.wholeNumbers = true;
            healthSlider.interactable = false;
        }

        private bool HasValidView()
        {
            return healthSlider != null && healthText != null;
        }
    }
}
