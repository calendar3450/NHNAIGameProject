using System.Collections;
using Game.Core.Runtime;
using UnityEngine;

namespace Game.ActionMode
{
    /// <summary>
    /// 낙하 연출 (HazardPit이 낙하 판정 시 플레이어에 런타임 부착):
    /// 구멍 중심으로 빨려들며 점점 작아지는 모션을 약 1.2초 재생한 뒤
    /// 낙하 피해를 적용하고 가장자리 안전 지점으로 복귀시킨다.
    /// 연출 동안 조작(PlayerActionController)과 물리(Rigidbody2D.simulated)를 꺼서
    /// 바닥 아래로 떨어진 동안에는 탄환에 맞지 않는다.
    /// 불릿 타임·카드 모드의 시간 배율을 그대로 따른다 (Time.deltaTime 기반).
    /// </summary>
    public sealed class PitFallSequence : MonoBehaviour
    {
        /// <summary>연출 길이 — 기획 요청 1~1.5초 범위의 임시 확정값.</summary>
        private const float FallDurationSeconds = 1.2f;

        /// <summary>연출 끝에서의 크기 배율 — 0이면 스프라이트가 한 프레임 일찍 사라져 보인다.</summary>
        private const float EndScale = 0.05f;

        /// <summary>연출 동안 도는 총 회전각 — 한 바퀴 돌며 떨어진다.</summary>
        private const float SpinDegrees = 360f;

        public bool IsFalling { get; private set; }

        /// <summary>낙하 연출을 시작한다. 이미 재생 중이면 무시한다 (겹침 구멍 이중 판정 방지).</summary>
        public void Play(Vector2 pitCenter, Vector2 safePosition, int fallDamage, CombatantState state)
        {
            if (IsFalling)
            {
                return;
            }

            StartCoroutine(FallRoutine(pitCenter, safePosition, fallDamage, state));
        }

        private IEnumerator FallRoutine(Vector2 pitCenter, Vector2 safePosition, int fallDamage, CombatantState state)
        {
            IsFalling = true;

            TryGetComponent(out Rigidbody2D body);
            TryGetComponent(out PlayerActionController controller);
            Vector3 startScale = transform.localScale;
            Vector3 startPosition = transform.position;
            Quaternion startRotation = transform.rotation;

            if (controller != null)
            {
                controller.enabled = false;   // OnDisable이 게임플레이 입력 맵까지 끈다
            }

            if (body != null)
            {
                body.linearVelocity = Vector2.zero;
                body.simulated = false;       // 바닥 아래 상태 — 탄환·충돌 무시
            }

            float elapsed = 0f;
            while (elapsed < FallDurationSeconds)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / FallDurationSeconds);
                float eased = progress * progress;   // 점점 빨라지는 흡입감 (ease-in)
                transform.position = Vector3.Lerp(startPosition, pitCenter, eased);
                transform.localScale = startScale * Mathf.Lerp(1f, EndScale, eased);
                // 빨려들며 한 바퀴 회전 — 흡입 가속과 같은 커브라 뒤로 갈수록 빨리 돈다
                transform.rotation = startRotation * Quaternion.Euler(0f, 0f, SpinDegrees * eased);
                yield return null;
            }

            // 복귀 — 크기·위치·회전을 되돌린 뒤 물리와 조작을 살리고 마지막에 피해를 적용한다
            transform.localScale = startScale;
            transform.rotation = startRotation;
            transform.position = safePosition;
            if (body != null)
            {
                body.position = safePosition;
                body.simulated = true;
            }

            if (controller != null)
            {
                controller.enabled = true;
            }

            (int blocked, int healthDamage) = state.ApplyDamage(fallDamage);
            Debug.Log($"[PitFallSequence] 낙하 연출 종료 — 피해 {healthDamage} (방어도 {blocked} 흡수), 가장자리 복귀", this);
            IsFalling = false;
        }
    }
}
