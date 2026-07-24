using System;
using Game.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class ChaseMovePolicyTests
    {
        private static ChaseMovePolicy Default() => new ChaseMovePolicy(
            preferredDistance: 6f, distanceTolerance: 1.5f, strafeSwitchIntervalSeconds: 2f);

        [Test]
        public void FarFromPlayer_MovesTowardPlayer()
        {
            ChaseMovePolicy policy = Default();

            Vector2 direction = policy.GetMoveDirection(Vector2.zero, new Vector2(10f, 0f));

            Assert.That(direction.x, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(direction.y, Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void TooClose_MovesAwayFromPlayer()
        {
            ChaseMovePolicy policy = Default();

            Vector2 direction = policy.GetMoveDirection(Vector2.zero, new Vector2(2f, 0f));

            Assert.That(direction.x, Is.EqualTo(-1f).Within(1e-4f));
            Assert.That(direction.y, Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void WithinPreferredBand_StrafesPerpendicular()
        {
            ChaseMovePolicy policy = Default();

            // 거리 6 = 선호 거리 → 접선 방향 (toPlayer가 오른쪽이면 위쪽)
            Vector2 direction = policy.GetMoveDirection(Vector2.zero, new Vector2(6f, 0f));

            Assert.That(direction.x, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(direction.y, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void Strafe_FlipsAfterSwitchInterval()
        {
            ChaseMovePolicy policy = Default();

            policy.Tick(2f);
            Vector2 direction = policy.GetMoveDirection(Vector2.zero, new Vector2(6f, 0f));

            Assert.That(direction.y, Is.EqualTo(-1f).Within(1e-4f));
        }

        [Test]
        public void Strafe_FlipsBackAfterTwoIntervals()
        {
            ChaseMovePolicy policy = Default();

            policy.Tick(4f);   // 두 번 뒤집혀 원래 방향
            Vector2 direction = policy.GetMoveDirection(Vector2.zero, new Vector2(6f, 0f));

            Assert.That(direction.y, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void Strafe_AccumulatesAcrossSmallTicks()
        {
            ChaseMovePolicy policy = Default();

            // 딱 2.0초를 노리면 부동소수점 누적 오차로 경계에 걸린다 — 2.1초로 한 번 뒤집힘을 확인
            for (int i = 0; i < 105; i++)
            {
                policy.Tick(0.02f);
            }

            Vector2 direction = policy.GetMoveDirection(Vector2.zero, new Vector2(6f, 0f));
            Assert.That(direction.y, Is.EqualTo(-1f).Within(1e-3f));
        }

        [Test]
        public void SamePosition_RetreatsFromDegenerateAim()
        {
            ChaseMovePolicy policy = Default();

            // 같은 위치면 AimMath가 오른쪽을 반환 → 후퇴는 왼쪽
            Vector2 direction = policy.GetMoveDirection(Vector2.zero, Vector2.zero);

            Assert.That(direction.x, Is.EqualTo(-1f).Within(1e-4f));
        }

        [Test]
        public void Direction_IsAlwaysNormalized()
        {
            ChaseMovePolicy policy = Default();

            Vector2 far = policy.GetMoveDirection(new Vector2(1f, 2f), new Vector2(30f, -14f));
            Vector2 near = policy.GetMoveDirection(new Vector2(1f, 2f), new Vector2(2f, 3f));
            Vector2 band = policy.GetMoveDirection(Vector2.zero, new Vector2(3f, 4f));   // 거리 5 → 대역

            Assert.That(far.magnitude, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(near.magnitude, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(band.magnitude, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void Constructor_InvalidArguments_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ChaseMovePolicy(preferredDistance: 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ChaseMovePolicy(distanceTolerance: -0.1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ChaseMovePolicy(strafeSwitchIntervalSeconds: 0f));
        }

        [Test]
        public void Tick_NegativeDeltaTime_Throws()
        {
            ChaseMovePolicy policy = Default();

            Assert.Throws<ArgumentOutOfRangeException>(() => policy.Tick(-0.01f));
        }
    }
}
