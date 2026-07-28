using System.Collections;
using Game.Cards;
using TMPro;
using UnityEngine;

namespace Game.UI.Cards.Demo
{
    /// <summary>
    /// Shows the resolved enemy action at impact. It consumes the immutable result
    /// and never asks the controller to resolve an action again.
    /// </summary>
    public sealed class EnemyActionPopupPresenter : MonoBehaviour
    {
        [SerializeField] private GameObject popupRoot;
        [SerializeField] private TMP_Text popupText;
        [SerializeField, Min(0f)] private float visibleSeconds = 0.65f;

        [SerializeField] private CardEnemyTurnPresentationCoordinator coordinator;
        private Coroutine hideRoutine;
        private bool isSubscribed;

        public void Initialize(GameObject root, TMP_Text text)
        {
            popupRoot = root;
            popupText = text;
            Hide();
        }

        public bool Bind(CardEnemyTurnPresentationCoordinator source)
        {
            if (source == null || popupRoot == null || popupText == null)
            {
                return false;
            }

            Unbind();
            coordinator = source;
            Register();
            return true;
        }

        public void Unbind()
        {
            Unregister();
            coordinator = null;
            Hide();
        }

        private void OnEnable()
        {
            Register();
        }

        private void OnDisable()
        {
            Unregister();
            Hide();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Register()
        {
            if (!isSubscribed && coordinator != null && isActiveAndEnabled)
            {
                coordinator.OnImpact += HandleImpact;
                isSubscribed = true;
            }
        }

        private void Unregister()
        {
            if (isSubscribed && coordinator != null)
            {
                coordinator.OnImpact -= HandleImpact;
            }

            isSubscribed = false;
        }

        private void HandleImpact(EnemyActionResult result)
        {
            if (result?.Action == null)
            {
                return;
            }

            int healthDamage = 0;
            for (int index = 0; index < result.DamageResults.Count; index++)
            {
                healthDamage += result.DamageResults[index].HealthDamage;
            }

            popupText.text = result.BlockGained > 0
                ? $"적 행동 · 방어도 +{result.BlockGained}"
                : healthDamage > 0
                    ? $"적 행동 · {healthDamage} 피해"
                    : "적 행동";
            popupRoot.SetActive(true);
            if (hideRoutine != null)
            {
                StopCoroutine(hideRoutine);
            }

            hideRoutine = StartCoroutine(HideAfterDelay());
        }

        private IEnumerator HideAfterDelay()
        {
            yield return new WaitForSecondsRealtime(visibleSeconds);
            hideRoutine = null;
            Hide();
        }

        private void Hide()
        {
            if (hideRoutine != null)
            {
                StopCoroutine(hideRoutine);
                hideRoutine = null;
            }

            if (popupRoot != null)
            {
                popupRoot.SetActive(false);
            }
        }
    }
}
