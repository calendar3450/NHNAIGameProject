using TMPro;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// 액션 모드 하단 힌트 리본 — TAB 키캡 + 상태 문구를 대상 선택 배너와 같은
    /// 스타일로 보여준다. 문구는 매 프레임 갱신될 수 있으므로 같은 내용이면
    /// 레이아웃 재계산을 건너뛴다.
    /// </summary>
    public sealed class ActionModeHintView : MonoBehaviour
    {
        [Tooltip("준비 상태에서만 보이는 키캡 (TAB)")]
        [SerializeField] private GameObject _keycap;

        [SerializeField] private TMP_Text _message;

        [Tooltip("진입 가능 상태 문구 색 (크림)")]
        [SerializeField] private Color _readyColor =
            new Color(0.937f, 0.910f, 0.855f, 1f);

        [Tooltip("대기 상태 문구 색 (저채도)")]
        [SerializeField] private Color _statusColor =
            new Color(0.541f, 0.514f, 0.471f, 1f);

        [Tooltip("봉인 등 경고 문구 색")]
        [SerializeField] private Color _warningColor =
            new Color(0.886f, 0.294f, 0.290f, 1f);

        public void ShowReady(string message)
        {
            Apply(showKeycap: true, message, _readyColor);
        }

        public void ShowStatus(string message)
        {
            Apply(showKeycap: false, message, _statusColor);
        }

        public void ShowWarning(string message)
        {
            Apply(showKeycap: false, message, _warningColor);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        private void Apply(bool showKeycap, string message, Color color)
        {
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            if (_keycap != null && _keycap.activeSelf != showKeycap)
            {
                _keycap.SetActive(showKeycap);
            }

            if (_message == null)
            {
                return;
            }

            if (_message.text != message)
            {
                _message.text = message;
            }

            if (_message.color != color)
            {
                _message.color = color;
            }
        }
    }
}
