using Game.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class BossLaserSweepMathTests
    {
        private const float Tolerance = 1e-4f;

        [TestCase(0f, 30f, 1f)]
        [TestCase(30f, 0f, -1f)]
        [TestCase(0f, 0f, 1f)]
        public void GetSweepDirectionSign_ShortestRotation(
            float start, float target, float expected)
        {
            Assert.That(
                BossLaserSweepMath.GetSweepDirectionSign(start, target),
                Is.EqualTo(expected));
        }

        [Test]
        public void GetSweepDirectionSign_WrapsAcross180Boundary()
        {
            // 170도 → -170도는 시계 반대(+20도)가 최단이다 — 340도 회전이 아니라.
            Assert.That(
                BossLaserSweepMath.GetSweepDirectionSign(170f, -170f),
                Is.EqualTo(1f));
            Assert.That(
                BossLaserSweepMath.GetSweepDirectionSign(-170f, 170f),
                Is.EqualTo(-1f));
        }

        [Test]
        public void GetSweepAngleDegrees_AdvancesLinearly()
        {
            Assert.That(
                BossLaserSweepMath.GetSweepAngleDegrees(10f, 1f, 60f, 0.5f),
                Is.EqualTo(40f).Within(Tolerance));
            Assert.That(
                BossLaserSweepMath.GetSweepAngleDegrees(10f, -1f, 60f, 0.5f),
                Is.EqualTo(-20f).Within(Tolerance));
            Assert.That(
                BossLaserSweepMath.GetSweepAngleDegrees(10f, 1f, 60f, 0f),
                Is.EqualTo(10f).Within(Tolerance));
        }

        [Test]
        public void AngleDirectionConversion_RoundTrips()
        {
            Vector2 right = BossLaserSweepMath.GetDirectionFromAngleDegrees(0f);
            Assert.That(right.x, Is.EqualTo(1f).Within(Tolerance));
            Assert.That(right.y, Is.EqualTo(0f).Within(Tolerance));

            Vector2 up = BossLaserSweepMath.GetDirectionFromAngleDegrees(90f);
            Assert.That(up.x, Is.EqualTo(0f).Within(Tolerance));
            Assert.That(up.y, Is.EqualTo(1f).Within(Tolerance));

            Assert.That(
                BossLaserSweepMath.GetAngleDegreesFromDirection(new Vector2(0f, -1f)),
                Is.EqualTo(-90f).Within(Tolerance));
        }

        [Test]
        public void DistancePointToSegment_PerpendicularFoot()
        {
            // 선분 (0,0)-(10,0), 점 (5,3) — 수선의 발이 선분 안에 있다
            float distance = BossLaserSweepMath.DistancePointToSegment(
                new Vector2(5f, 3f), Vector2.zero, new Vector2(10f, 0f));

            Assert.That(distance, Is.EqualTo(3f).Within(Tolerance));
        }

        [Test]
        public void DistancePointToSegment_ClampsToEndpoints()
        {
            // 수선의 발이 선분 밖 — 가까운 끝점까지의 거리를 쓴다
            float beyondEnd = BossLaserSweepMath.DistancePointToSegment(
                new Vector2(14f, 3f), Vector2.zero, new Vector2(10f, 0f));
            Assert.That(beyondEnd, Is.EqualTo(5f).Within(Tolerance));

            float beforeStart = BossLaserSweepMath.DistancePointToSegment(
                new Vector2(-4f, 3f), Vector2.zero, new Vector2(10f, 0f));
            Assert.That(beforeStart, Is.EqualTo(5f).Within(Tolerance));
        }

        [Test]
        public void DistancePointToSegment_DegenerateSegment_UsesPointDistance()
        {
            float distance = BossLaserSweepMath.DistancePointToSegment(
                new Vector2(3f, 4f), Vector2.zero, Vector2.zero);

            Assert.That(distance, Is.EqualTo(5f).Within(Tolerance));
        }

        [Test]
        public void IsCircleHitByBeam_InsideCombinedRadius_True()
        {
            // 선분-중심 거리 0.3 ≤ 반경 0.3 + 반두께 0.06
            Assert.That(
                BossLaserSweepMath.IsCircleHitByBeam(
                    new Vector2(5f, 0.3f),
                    hitRadius: 0.3f,
                    Vector2.zero,
                    new Vector2(10f, 0f),
                    beamHalfWidth: 0.06f),
                Is.True);
        }

        [Test]
        public void IsCircleHitByBeam_OutsideCombinedRadius_False()
        {
            // 선분-중심 거리 0.5 > 반경 0.3 + 반두께 0.06
            Assert.That(
                BossLaserSweepMath.IsCircleHitByBeam(
                    new Vector2(5f, 0.5f),
                    hitRadius: 0.3f,
                    Vector2.zero,
                    new Vector2(10f, 0f),
                    beamHalfWidth: 0.06f),
                Is.False);
        }

        [Test]
        public void IsCircleHitByBeam_BehindBeamOrigin_False()
        {
            // 빔 반대 방향의 점은 시작점 거리 기준으로 판정돼 빗나간다
            Assert.That(
                BossLaserSweepMath.IsCircleHitByBeam(
                    new Vector2(-3f, 0f),
                    hitRadius: 0.3f,
                    Vector2.zero,
                    new Vector2(10f, 0f),
                    beamHalfWidth: 0.06f),
                Is.False);
        }
    }
}
