using Game.Enemies;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class LaserAimGuideTests
    {
        [Test]
        public void EvaluateTelegraphAlpha_WindowStart_ReturnsMinAlpha()
        {
            float alpha = LaserAimGuide.EvaluateTelegraphAlpha(1.2f, 1.2f, 0.15f, 0.9f);

            Assert.That(alpha, Is.EqualTo(0.15f).Within(1e-4f));
        }

        [Test]
        public void EvaluateTelegraphAlpha_AtFireMoment_ReturnsMaxAlpha()
        {
            float alpha = LaserAimGuide.EvaluateTelegraphAlpha(0f, 1.2f, 0.15f, 0.9f);

            Assert.That(alpha, Is.EqualTo(0.9f).Within(1e-4f));
        }

        [Test]
        public void EvaluateTelegraphAlpha_Halfway_ReturnsMidpoint()
        {
            float alpha = LaserAimGuide.EvaluateTelegraphAlpha(0.6f, 1.2f, 0.15f, 0.9f);

            Assert.That(alpha, Is.EqualTo(0.525f).Within(1e-4f));
        }

        [Test]
        public void EvaluateTelegraphAlpha_BeyondWindow_ClampsToMinAlpha()
        {
            float alpha = LaserAimGuide.EvaluateTelegraphAlpha(5f, 1.2f, 0.15f, 0.9f);

            Assert.That(alpha, Is.EqualTo(0.15f).Within(1e-4f));
        }

        [Test]
        public void EvaluateTelegraphAlpha_NegativeTime_ClampsToMaxAlpha()
        {
            float alpha = LaserAimGuide.EvaluateTelegraphAlpha(-0.5f, 1.2f, 0.15f, 0.9f);

            Assert.That(alpha, Is.EqualTo(0.9f).Within(1e-4f));
        }

        [Test]
        public void EvaluateTelegraphAlpha_ZeroWindow_ReturnsMaxAlpha()
        {
            float alpha = LaserAimGuide.EvaluateTelegraphAlpha(0.3f, 0f, 0.15f, 0.9f);

            Assert.That(alpha, Is.EqualTo(0.9f).Within(1e-4f));
        }
    }
}
