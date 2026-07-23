using UnityEngine;

namespace Game.ActionMode
{
    /// <summary>
    /// 액션 카메라 목표 위치 계산 (TECH 20.1: 플레이어 추적 + 조준 방향 보정).
    /// 순수 계산만 담당한다 — 부드러운 이동(감쇠)은 컨트롤러가 수행한다.
    /// </summary>
    public static class CameraFollowMath
    {
        /// <summary>
        /// 플레이어 위치에서 조준점 방향으로 살짝 치우친 카메라 목표 위치.
        /// </summary>
        /// <param name="playerPosition">플레이어 위치.</param>
        /// <param name="aimWorldPosition">마우스 조준 월드 좌표.</param>
        /// <param name="aimWeight">조준점 방향으로 치우치는 비율 (0 = 플레이어 고정, 1 = 조준점).</param>
        /// <param name="maxAimOffset">치우침 최대 거리 — 마우스가 멀어도 이 이상 밀리지 않는다.</param>
        public static Vector2 ComputeTargetPosition(
            Vector2 playerPosition,
            Vector2 aimWorldPosition,
            float aimWeight,
            float maxAimOffset)
        {
            Vector2 aimOffset = (aimWorldPosition - playerPosition) * Mathf.Max(0f, aimWeight);
            aimOffset = Vector2.ClampMagnitude(aimOffset, Mathf.Max(0f, maxAimOffset));
            return playerPosition + aimOffset;
        }
    }
}
