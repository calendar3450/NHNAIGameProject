using UnityEngine;

namespace Game.UI
{
    /// <summary>트윈에 쓰는 이징 곡선 종류.</summary>
    public enum UiEase
    {
        Linear,
        OutQuad,
        OutCubic,

        /// <summary>목표를 살짝 지나쳤다 돌아온다 — 호버 팝처럼 "튀는" 손맛용.</summary>
        OutBack
    }

    /// <summary>
    /// 자체 이징 함수 (외부 트윈 라이브러리 불사용 — 공모전 규정·의존성 제로 유지).
    /// 입력 진행률은 0~1로 클램프되며, 모든 곡선은 0→0, 1→1을 보장한다.
    /// </summary>
    public static class UiEasing
    {
        /// <summary>OutBack 오버슛 강도 — 표준 계수 (약 10% 오버슛).</summary>
        private const float BackOvershoot = 1.70158f;

        public static float Evaluate(UiEase ease, float progress01)
        {
            float t = Mathf.Clamp01(progress01);
            switch (ease)
            {
                case UiEase.OutQuad:
                    return 1f - (1f - t) * (1f - t);
                case UiEase.OutCubic:
                {
                    float inverse = 1f - t;
                    return 1f - inverse * inverse * inverse;
                }

                case UiEase.OutBack:
                {
                    float shifted = t - 1f;
                    return 1f
                        + shifted * shifted
                        * ((BackOvershoot + 1f) * shifted + BackOvershoot);
                }

                default:
                    return t;
            }
        }
    }
}
