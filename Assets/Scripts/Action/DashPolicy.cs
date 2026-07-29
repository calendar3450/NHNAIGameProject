using System;
using UnityEngine;

// 네임스페이스가 Game.Action이 아닌 이유: System.Action(비제네릭)과 단순 이름 조회가 충돌해
// Game.* 네임스페이스 전체에서 CS0118을 유발하기 때문. 폴더는 TECH 23절대로 Action/을 유지한다.
namespace Game.ActionMode
{
    /// <summary>
    /// 대시의 쿨다운·지속·무적 판정 (ACT-006, COMBAT_RULES 7.1: 쿨다운 0.5초).
    /// 지속 0.25초·무적 0.25초·속도 12는 문서 미확정 임시값 — 생성자 주입으로 조정한다.
    /// 시간은 Controller가 Tick으로 주입한다. 무적 플래그를 CombatantState에 반영하는 것은 Controller 책임.
    /// </summary>
    public sealed class DashPolicy
    {
        private readonly float _cooldownSeconds;
        private readonly float _dashDurationSeconds;
        private readonly float _invincibleDurationSeconds;

        private float _cooldownRemaining;
        private float _dashTimeRemaining;
        private float _invincibleTimeRemaining;

        public DashPolicy(
            float cooldownSeconds = 0.5f,
            float dashDurationSeconds = 0.25f,
            float invincibleDurationSeconds = 0.25f,
            float dashSpeed = 12f)
        {
            if (cooldownSeconds <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(cooldownSeconds), cooldownSeconds, "쿨다운은 0보다 커야 합니다.");
            }

            if (dashDurationSeconds <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(dashDurationSeconds), dashDurationSeconds, "대시 지속 시간은 0보다 커야 합니다.");
            }

            if (invincibleDurationSeconds < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(invincibleDurationSeconds), invincibleDurationSeconds, "무적 시간은 음수일 수 없습니다.");
            }

            if (dashSpeed <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(dashSpeed), dashSpeed, "대시 속도는 0보다 커야 합니다.");
            }

            _cooldownSeconds = cooldownSeconds;
            _dashDurationSeconds = dashDurationSeconds;
            _invincibleDurationSeconds = invincibleDurationSeconds;
            DashSpeed = dashSpeed;
        }

        public bool IsDashing => _dashTimeRemaining > 0f;

        /// <summary>대시 진행률 0→1. 대시 중이 아니면 1. 표현 계층의 프레임 선택용.</summary>
        public float DashProgress => 1f - _dashTimeRemaining / _dashDurationSeconds;

        public bool IsInvincible => _invincibleTimeRemaining > 0f;

        public bool CanDash => !IsDashing && _cooldownRemaining <= 0f;

        public float CooldownRemaining => _cooldownRemaining;

        public Vector2 DashDirection { get; private set; }

        public float DashSpeed { get; }

        /// <summary>대시를 시도한다. 쿨다운 중이거나 영벡터 방향이면 실패.</summary>
        public bool TryStartDash(Vector2 direction)
        {
            if (!CanDash || direction.sqrMagnitude < 1e-6f)
            {
                return false;
            }

            DashDirection = direction.normalized;
            _dashTimeRemaining = _dashDurationSeconds;
            _invincibleTimeRemaining = _invincibleDurationSeconds;
            _cooldownRemaining = _cooldownSeconds;
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "deltaTime은 음수일 수 없습니다.");
            }

            _cooldownRemaining = Math.Max(0f, _cooldownRemaining - deltaTime);
            _dashTimeRemaining = Math.Max(0f, _dashTimeRemaining - deltaTime);
            _invincibleTimeRemaining = Math.Max(0f, _invincibleTimeRemaining - deltaTime);
        }
    }
}
