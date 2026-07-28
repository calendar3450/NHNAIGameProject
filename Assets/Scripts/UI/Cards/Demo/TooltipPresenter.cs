using System.Collections;
using TMPro;
using UnityEngine;

namespace Game.UI.Cards.Demo
{
    /// <summary>Single delayed tooltip shared by card-mode HUD elements.</summary>
    public sealed class TooltipPresenter : MonoBehaviour
    {
        [SerializeField] private RectTransform tooltipRoot;
        [SerializeField] private TMP_Text tooltipText;
        [SerializeField, Min(0f)] private float delay = 0.2f;
        [SerializeField] private Vector2 offset = new Vector2(0f, 18f);

        private Coroutine pending;

        public void Initialize(RectTransform root, TMP_Text text, float showDelay = 0.2f)
        {
            tooltipRoot = root;
            tooltipText = text;
            delay = Mathf.Max(0f, showDelay);
            Hide();
        }

        public void Schedule(string content, RectTransform target)
        {
            Hide();
            if (tooltipRoot == null || tooltipText == null || target == null)
            {
                return;
            }

            pending = StartCoroutine(ShowAfterDelay(content, target));
        }

        public void Hide()
        {
            if (pending != null)
            {
                StopCoroutine(pending);
                pending = null;
            }

            if (tooltipRoot != null)
            {
                tooltipRoot.gameObject.SetActive(false);
            }
        }

        private void OnDisable()
        {
            Hide();
        }

        private IEnumerator ShowAfterDelay(string content, RectTransform target)
        {
            if (delay > 0f)
            {
                yield return new WaitForSecondsRealtime(delay);
            }

            tooltipText.text = content ?? string.Empty;
            tooltipRoot.gameObject.SetActive(true);
            tooltipRoot.position = target.position;
            tooltipRoot.anchoredPosition += offset;
            ClampToParent();
            pending = null;
        }

        private void ClampToParent()
        {
            RectTransform parent = tooltipRoot.parent as RectTransform;
            if (parent == null)
            {
                return;
            }

            Vector3[] corners = new Vector3[4];
            tooltipRoot.GetWorldCorners(corners);
            Vector3[] parentCorners = new Vector3[4];
            parent.GetWorldCorners(parentCorners);
            Vector3 correction = Vector3.zero;
            if (corners[0].x < parentCorners[0].x)
            {
                correction.x += parentCorners[0].x - corners[0].x;
            }
            else if (corners[2].x > parentCorners[2].x)
            {
                correction.x -= corners[2].x - parentCorners[2].x;
            }

            if (corners[0].y < parentCorners[0].y)
            {
                correction.y += parentCorners[0].y - corners[0].y;
            }
            else if (corners[2].y > parentCorners[2].y)
            {
                correction.y -= corners[2].y - parentCorners[2].y;
            }

            tooltipRoot.position += correction;
        }
    }
}
