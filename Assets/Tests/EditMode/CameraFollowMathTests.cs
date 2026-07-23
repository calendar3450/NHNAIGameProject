using Game.ActionMode;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class CameraFollowMathTests
    {
        [Test]
        public void ZeroWeight_StaysOnPlayer()
        {
            Vector2 target = CameraFollowMath.ComputeTargetPosition(
                new Vector2(3f, 4f), new Vector2(10f, 10f), aimWeight: 0f, maxAimOffset: 2.5f);

            Assert.That(target, Is.EqualTo(new Vector2(3f, 4f)));
        }

        [Test]
        public void Weight_MovesFractionTowardAim()
        {
            // 플레이어 (0,0), 조준 (4,0), 비율 0.25 → (1,0)
            Vector2 target = CameraFollowMath.ComputeTargetPosition(
                Vector2.zero, new Vector2(4f, 0f), aimWeight: 0.25f, maxAimOffset: 10f);

            Assert.That(target.x, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(target.y, Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void FarAim_ClampedToMaxOffset()
        {
            // 조준점이 아주 멀어도 최대 치우침(2.5)을 넘지 않는다 — "너무 휙휙 움직이지 않게"
            Vector2 target = CameraFollowMath.ComputeTargetPosition(
                Vector2.zero, new Vector2(100f, 0f), aimWeight: 0.25f, maxAimOffset: 2.5f);

            Assert.That(target.x, Is.EqualTo(2.5f).Within(1e-4f));
        }

        [Test]
        public void AimOnPlayer_NoOffset()
        {
            Vector2 target = CameraFollowMath.ComputeTargetPosition(
                new Vector2(5f, 5f), new Vector2(5f, 5f), aimWeight: 0.5f, maxAimOffset: 2.5f);

            Assert.That(target, Is.EqualTo(new Vector2(5f, 5f)));
        }

        [Test]
        public void NegativeWeightOrOffset_TreatedAsZero()
        {
            Vector2 withNegativeWeight = CameraFollowMath.ComputeTargetPosition(
                Vector2.zero, new Vector2(4f, 0f), aimWeight: -1f, maxAimOffset: 2.5f);
            Vector2 withNegativeOffset = CameraFollowMath.ComputeTargetPosition(
                Vector2.zero, new Vector2(4f, 0f), aimWeight: 0.5f, maxAimOffset: -1f);

            Assert.That(withNegativeWeight, Is.EqualTo(Vector2.zero));
            Assert.That(withNegativeOffset, Is.EqualTo(Vector2.zero));
        }
    }
}
