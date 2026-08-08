using TMPro;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// 튜토리얼 상단 배너 리본 — 목표 문구와 T 스킵 키캡 행을 전투 힌트 리본과
    /// 같은 스타일(둥근 테두리 + 어두운 채움)로 보여준다. 문구는 매 프레임 갱신될
    /// 수 있으므로 같은 내용이면 레이아웃 재계산을 건너뛴다.
    /// </summary>
    public sealed class TutorialBannerView : MonoBehaviour
    {
        [SerializeField] private TMP_Text _message;

        public void Show(string message)
        {
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            if (_message != null && _message.text != message)
            {
                _message.text = message;
            }
        }

        public void Hide()
        {
            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }
    }
}
