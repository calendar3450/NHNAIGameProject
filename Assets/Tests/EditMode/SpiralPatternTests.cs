using System;
using System.Collections.Generic;
using Game.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class SpiralPatternTests
    {
        private static List<Vector2> Shoot(SpiralPattern pattern, Vector2 toPlayer)
        {
            var results = new List<Vector2>();
            pattern.GetShotDirections(toPlayer, results);
            return results;
        }

        [Test]
        public void ArmCount_MatchesConfiguredArms()
        {
            List<Vector2> results = Shoot(new SpiralPattern(3, 20f), Vector2.right);

            Assert.That(results.Count, Is.EqualTo(3));
        }

        [Test]
        public void FirstShot_FirstArm_IsAimDirection()
        {
            Vector2 toPlayer = new Vector2(0.6f, 0.8f);

            List<Vector2> results = Shoot(new SpiralPattern(2, 25f), toPlayer);

            Assert.That(results[0].x, Is.EqualTo(toPlayer.x).Within(1e-3f));
            Assert.That(results[0].y, Is.EqualTo(toPlayer.y).Within(1e-3f));
        }

        [Test]
        public void EachShot_RotatesByStepDegrees()
        {
            float step = 30f;
            var pattern = new SpiralPattern(1, step);

            List<Vector2> first = Shoot(pattern, Vector2.right);
            List<Vector2> second = Shoot(pattern, Vector2.right);

            float dot = Vector2.Dot(first[0], second[0]);
            Assert.That(dot, Is.EqualTo(Mathf.Cos(step * Mathf.Deg2Rad)).Within(1e-3f));
        }

        [Test]
        public void AimDirection_IsAnchoredAtFirstShot_AndIgnoredAfterwards()
        {
            var pattern = new SpiralPattern(1, 0f);

            Shoot(pattern, Vector2.right);
            // 회전각 0이므로 기준축이 유지되면 두 번째 발사도 첫 조준 방향 그대로여야 한다
            List<Vector2> second = Shoot(pattern, Vector2.up);

            Assert.That(second[0].x, Is.EqualTo(1f).Within(1e-3f));
            Assert.That(second[0].y, Is.EqualTo(0f).Within(1e-3f));
        }

        [Test]
        public void Arms_AreEvenlySpaced()
        {
            int arms = 4;
            List<Vector2> results = Shoot(new SpiralPattern(arms, 15f), new Vector2(0.6f, 0.8f));

            float expectedDot = Mathf.Cos(360f / arms * Mathf.Deg2Rad);
            for (int i = 0; i < arms; i++)
            {
                float dot = Vector2.Dot(results[i], results[(i + 1) % arms]);
                Assert.That(dot, Is.EqualTo(expectedDot).Within(1e-3f));
            }
        }

        [Test]
        public void ZeroArms_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpiralPattern(0, 15f));
        }
    }
}
