using System;
using Game.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class TerritoryMovePolicyTests
    {
        private static readonly Vector2 Home = Vector2.zero;

        private static TerritoryMovePolicy Default(float territoryRadius = 5f) =>
            new TerritoryMovePolicy(Home, territoryRadius, arriveTolerance: 0.5f);

        [Test]
        public void PlayerOutside_SelfFarFromHome_ReturnsHomeDirection()
        {
            TerritoryMovePolicy policy = Default();

            // 플레이어(20,0)는 영역 밖, 자신(10,0)은 홈에서 멀다 → 홈 방향 복귀
            Vector2 direction = policy.GetMoveDirection(new Vector2(10f, 0f), new Vector2(20f, 0f));

            Assert.That(direction.x, Is.EqualTo(-1f).Within(1e-3f));
            Assert.That(direction.y, Is.EqualTo(0f).Within(1e-3f));
        }

        [Test]
        public void PlayerOutside_SelfNearHome_ReturnsZero()
        {
            TerritoryMovePolicy policy = Default();

            // 홈에서 0.3 ≤ arriveTolerance(0.5) → 정지 데드존
            Vector2 direction = policy.GetMoveDirection(new Vector2(0.3f, 0f), new Vector2(20f, 0f));

            Assert.That(direction.x, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(direction.y, Is.EqualTo(0f).Within(1e-3f));
        }

        [Test]
        public void PlayerInside_SelfFar_DelegatesToChaseApproach()
        {
            TerritoryMovePolicy policy = Default();

            // 플레이어는 홈(=영역 중심)에 있고 자신은 멀리(0,-20) → chase 접근 방향 (0,1)
            // 자신이 경계 밖이지만 안쪽으로 향하므로 보정되지 않는다
            Vector2 direction = policy.GetMoveDirection(new Vector2(0f, -20f), Home);

            Assert.That(direction.x, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(direction.y, Is.EqualTo(1f).Within(1e-3f));
        }

        [Test]
        public void PlayerInside_SelfBeyondBoundaryHeadingOutward_CorrectedTowardHome()
        {
            TerritoryMovePolicy policy = Default();

            // 자신(6,0)은 경계(반경 5) 밖, 플레이어(4,0)는 영역 안·너무 가까움
            // → chase는 후퇴(1,0) = 바깥 방향 → 홈 방향(-1,0)으로 보정
            Vector2 direction = policy.GetMoveDirection(new Vector2(6f, 0f), new Vector2(4f, 0f));

            Assert.That(direction.x, Is.EqualTo(-1f).Within(1e-3f));
            Assert.That(direction.y, Is.EqualTo(0f).Within(1e-3f));
        }

        [Test]
        public void PlayerInside_SelfOnBoundaryHeadingOutward_CorrectedTowardHome()
        {
            TerritoryMovePolicy policy = Default();

            // 자신(5,0)은 경계 위, chase 후퇴 방향(1,0)이 바깥쪽 → 홈 방향 보정
            Vector2 direction = policy.GetMoveDirection(new Vector2(5f, 0f), new Vector2(3f, 0f));

            Assert.That(direction.x, Is.EqualTo(-1f).Within(1e-3f));
        }

        [Test]
        public void Tick_DelegatesToChase_StrafeFlips()
        {
            TerritoryMovePolicy policy = Default(territoryRadius: 10f);

            // 거리 6 = chase 선호 거리 → 접선(0,1), Tick(2초) 후 뒤집혀 (0,-1)
            policy.Tick(2f);
            Vector2 direction = policy.GetMoveDirection(Home, new Vector2(6f, 0f));

            Assert.That(direction.y, Is.EqualTo(-1f).Within(1e-3f));
        }

        [Test]
        public void Direction_IsAlwaysNormalized_ExceptZero()
        {
            TerritoryMovePolicy policy = Default();

            Vector2 returning = policy.GetMoveDirection(new Vector2(7f, 9f), new Vector2(30f, 30f));
            Vector2 corrected = policy.GetMoveDirection(new Vector2(4f, 4f), new Vector2(3f, 3f));
            Vector2 chasing = policy.GetMoveDirection(new Vector2(-12f, 5f), new Vector2(2f, 2f));

            Assert.That(returning.magnitude, Is.EqualTo(1f).Within(1e-3f));
            Assert.That(corrected.magnitude, Is.EqualTo(1f).Within(1e-3f));
            Assert.That(chasing.magnitude, Is.EqualTo(1f).Within(1e-3f));
        }

        [Test]
        public void Constructor_InvalidArguments_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new TerritoryMovePolicy(Home, territoryRadius: 0f));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new TerritoryMovePolicy(Home, territoryRadius: 5f, arriveTolerance: -0.1f));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new TerritoryMovePolicy(Home, territoryRadius: 5f, arriveTolerance: 5f));
        }
    }
}
