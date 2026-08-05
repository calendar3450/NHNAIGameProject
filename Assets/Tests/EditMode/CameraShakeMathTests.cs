using Game.ActionMode;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class CameraShakeMathTests
    {
        [Test]
        public void AddTrauma_ClampsToOne()
        {
            Assert.That(CameraShakeMath.AddTrauma(0.8f, 0.5f), Is.EqualTo(1f));
        }

        [Test]
        public void DecayTrauma_NeverGoesBelowZero()
        {
            Assert.That(CameraShakeMath.DecayTrauma(0.1f, 1f, 1.6f), Is.EqualTo(0f));
        }

        [Test]
        public void ComputeMagnitude_IsQuadratic_SmallTraumaBarelyShakes()
        {
            Assert.That(CameraShakeMath.ComputeMagnitude(0.2f), Is.EqualTo(0.04f).Within(1e-5f));
            Assert.That(CameraShakeMath.ComputeMagnitude(1f), Is.EqualTo(1f));
        }

        [Test]
        public void ComputeNoiseOffset_IsBoundedByMagnitudeTimesMaxOffset()
        {
            const float Magnitude = 0.5f;
            const float MaxOffset = 0.35f;
            float bound = Magnitude * MaxOffset * Mathf.Sqrt(2f) + 1e-4f;

            for (int i = 0; i < 50; i++)
            {
                Vector2 offset = CameraShakeMath.ComputeNoiseOffset(
                    timeSeconds: i * 0.137f, frequency: 16f, Magnitude, MaxOffset);
                Assert.That(offset.magnitude, Is.LessThanOrEqualTo(bound));
            }
        }

        [Test]
        public void ComputeNoiseOffset_ZeroMagnitude_ReturnsZero()
        {
            Assert.That(
                CameraShakeMath.ComputeNoiseOffset(1f, 16f, 0f, 0.35f),
                Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void DecayKick_HalvesAfterOneHalfLife()
        {
            Vector2 decayed = CameraShakeMath.DecayKick(
                new Vector2(0.1f, 0f), deltaSeconds: 0.05f, halfLifeSeconds: 0.05f);

            Assert.That(decayed.x, Is.EqualTo(0.05f).Within(1e-5f));
        }

        [Test]
        public void DecayKick_SnapsTinyResidualToZero()
        {
            Vector2 decayed = CameraShakeMath.DecayKick(
                new Vector2(1e-5f, 0f), deltaSeconds: 1f, halfLifeSeconds: 0.05f);

            Assert.That(decayed, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void DecayKick_FrameRateIndependent_TwoSmallStepsEqualOneBigStep()
        {
            var kick = new Vector2(0.2f, -0.1f);

            Vector2 twoSteps = CameraShakeMath.DecayKick(
                CameraShakeMath.DecayKick(kick, 0.025f, 0.05f), 0.025f, 0.05f);
            Vector2 oneStep = CameraShakeMath.DecayKick(kick, 0.05f, 0.05f);

            Assert.That((twoSteps - oneStep).magnitude, Is.LessThan(1e-5f));
        }
    }
}
