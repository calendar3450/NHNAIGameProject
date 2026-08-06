using Game.UI;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class OffscreenEnemyIndicatorMathTests
    {
        private static readonly Rect CameraPixelRect = new Rect(0f, 0f, 1920f, 1080f);
        private static readonly Vector2 Reference = new Vector2(1920f, 1080f);
        private static readonly Vector2 Player = new Vector2(960f, 540f);

        [TestCase(2500f, 540f, 1872f, 540f, 0f)]
        [TestCase(-500f, 540f, 48f, 540f, 180f)]
        [TestCase(960f, 1500f, 960f, 1032f, 90f)]
        [TestCase(960f, -500f, 960f, 48f, -90f)]
        public void CardinalDirections_IntersectInsetBoundaryAndPointAtEnemy(
            float enemyX,
            float enemyY,
            float expectedX,
            float expectedY,
            float expectedRotation)
        {
            bool visible = Calculate(new Vector2(enemyX, enemyY), EmptyBounds(enemyX, enemyY), false, out OffscreenEnemyIndicatorResult result);

            Assert.That(visible, Is.True);
            Assert.That(result.ScreenPosition.x, Is.EqualTo(expectedX).Within(0.01f));
            Assert.That(result.ScreenPosition.y, Is.EqualTo(expectedY).Within(0.01f));
            Assert.That(Mathf.DeltaAngle(result.RotationDegrees, expectedRotation), Is.Zero.Within(0.01f));
        }

        [Test]
        public void CornerDirection_UsesPlayerEnemyLineWithoutCornerRepositioning()
        {
            Assert.That(Calculate(new Vector2(2500f, 1540f), EmptyBounds(2500f, 1540f), false, out OffscreenEnemyIndicatorResult result), Is.True);

            Vector2 expectedDirection = new Vector2(1540f, 1000f).normalized;
            Vector2 actualDirection = (result.ScreenPosition - Player).normalized;
            Assert.That(Vector2.Dot(actualDirection, expectedDirection), Is.EqualTo(1f).Within(0.0001f));
            Assert.That(result.ScreenPosition.x, Is.EqualTo(1717.68f).Within(0.1f));
            Assert.That(result.ScreenPosition.y, Is.EqualTo(1032f).Within(0.01f));
        }

        [Test]
        public void BehindCamera_InvertsDirection()
        {
            Assert.That(Calculate(new Vector2(2500f, 540f), EmptyBounds(2500f, 540f), true, out OffscreenEnemyIndicatorResult result), Is.True);
            Assert.That(result.ScreenPosition.x, Is.EqualTo(48f).Within(0.01f));
            Assert.That(result.ScreenPosition.y, Is.EqualTo(540f).Within(0.01f));
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(result.RotationDegrees, 180f)), Is.LessThan(0.01f));
        }

        [Test]
        public void ProjectedBoundsTouchingReleaseInset_HidesImmediately()
        {
            var touching = Rect.MinMaxRect(20f, 500f, 48f, 580f);
            Assert.That(Calculate(new Vector2(-500f, 540f), touching, false, out _), Is.False);
        }

        [Test]
        public void OffsetCameraPixelRect_PreservesAbsoluteEdgePosition()
        {
            Assert.That(OffscreenEnemyIndicatorMath.TryCalculate(
                new Vector2(1060f, 590f),
                new Vector2(2500f, 590f),
                EmptyBounds(2500f, 590f),
                false,
                new Rect(100f, 50f, 1920f, 1080f),
                Reference,
                48f,
                out OffscreenEnemyIndicatorResult result), Is.True);

            Assert.That(result.ScreenPosition.x, Is.EqualTo(1972f).Within(0.01f));
            Assert.That(result.ScreenPosition.y, Is.EqualTo(590f).Within(0.01f));
        }

        [Test]
        public void OnscreenProjectedBounds_HidesIndicator()
        {
            var onscreen = Rect.MinMaxRect(900f, 480f, 1020f, 600f);
            Assert.That(Calculate(new Vector2(960f, 540f), onscreen, false, out _), Is.False);
        }

        [Test]
        public void ReferenceResolution_ScalesMarginAndIndicatorGeometryUniformly()
        {
            Assert.That(OffscreenEnemyIndicatorMath.TryCalculate(
                new Vector2(480f, 270f),
                new Vector2(1500f, 270f),
                EmptyBounds(1500f, 270f),
                false,
                new Rect(0f, 0f, 960f, 540f),
                Reference,
                48f,
                out OffscreenEnemyIndicatorResult result), Is.True);

            Assert.That(result.ScreenPosition.x, Is.EqualTo(936f).Within(0.01f));
            Assert.That(result.Scale, Is.EqualTo(0.5f).Within(0.0001f));
        }

        private static bool Calculate(
            Vector2 enemy,
            Rect bounds,
            bool behind,
            out OffscreenEnemyIndicatorResult result) =>
            OffscreenEnemyIndicatorMath.TryCalculate(
                Player,
                enemy,
                bounds,
                behind,
                CameraPixelRect,
                Reference,
                48f,
                out result);

        private static Rect EmptyBounds(float x, float y) => new Rect(x, y, 0f, 0f);
    }
}
