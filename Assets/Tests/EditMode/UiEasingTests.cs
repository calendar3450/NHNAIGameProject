using Game.UI;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class UiEasingTests
    {
        [TestCase(UiEase.Linear)]
        [TestCase(UiEase.OutQuad)]
        [TestCase(UiEase.OutCubic)]
        [TestCase(UiEase.OutBack)]
        public void AllCurves_StartAtZero_EndAtOne(UiEase ease)
        {
            Assert.That(UiEasing.Evaluate(ease, 0f), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(UiEasing.Evaluate(ease, 1f), Is.EqualTo(1f).Within(1e-5f));
        }

        [TestCase(UiEase.Linear)]
        [TestCase(UiEase.OutQuad)]
        [TestCase(UiEase.OutCubic)]
        [TestCase(UiEase.OutBack)]
        public void ProgressOutsideRange_IsClampedToEndpoints(UiEase ease)
        {
            Assert.That(UiEasing.Evaluate(ease, -0.5f), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(UiEasing.Evaluate(ease, 1.5f), Is.EqualTo(1f).Within(1e-5f));
        }

        [Test]
        public void OutCubic_IsMonotonicallyIncreasing()
        {
            float previous = 0f;
            for (int step = 1; step <= 20; step++)
            {
                float value = UiEasing.Evaluate(UiEase.OutCubic, step / 20f);
                Assert.That(value, Is.GreaterThanOrEqualTo(previous));
                previous = value;
            }
        }

        [Test]
        public void OutCubic_DeceleratesTowardEnd()
        {
            // 초반 절반이 후반 절반보다 많이 움직여야 감속 곡선이다
            float firstHalf = UiEasing.Evaluate(UiEase.OutCubic, 0.5f);
            Assert.That(firstHalf, Is.GreaterThan(0.5f));
        }

        [Test]
        public void OutBack_OvershootsAboveOneMidway()
        {
            // 오버슛 곡선의 존재 이유 — 어느 지점에선 1을 넘어야 한다
            float maximum = 0f;
            for (int step = 1; step < 20; step++)
            {
                float value = UiEasing.Evaluate(UiEase.OutBack, step / 20f);
                maximum = value > maximum ? value : maximum;
            }

            Assert.That(maximum, Is.GreaterThan(1f));
        }
    }
}
