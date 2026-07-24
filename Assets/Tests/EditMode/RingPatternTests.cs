using System;
using System.Collections.Generic;
using Game.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class RingPatternTests
    {
        private static List<Vector2> Shoot(RingPattern pattern, Vector2 toPlayer)
        {
            var results = new List<Vector2>();
            pattern.GetShotDirections(toPlayer, results);
            return results;
        }

        [Test]
        public void BulletCount_MatchesBulletsPerShot()
        {
            List<Vector2> results = Shoot(new RingPattern(8), Vector2.right);

            Assert.That(results.Count, Is.EqualTo(8));
        }

        [Test]
        public void FirstBullet_IsAimDirection()
        {
            Vector2 toPlayer = new Vector2(0.6f, 0.8f);

            List<Vector2> results = Shoot(new RingPattern(6), toPlayer);

            Assert.That(results[0].x, Is.EqualTo(toPlayer.x).Within(1e-3f));
            Assert.That(results[0].y, Is.EqualTo(toPlayer.y).Within(1e-3f));
        }

        [Test]
        public void AdjacentBullets_AreSpacedByEqualAngle()
        {
            int count = 8;
            List<Vector2> results = Shoot(new RingPattern(count), new Vector2(0.6f, 0.8f));

            // 인접 탄 사이 내적 = cos(360/N)
            float expectedDot = Mathf.Cos(360f / count * Mathf.Deg2Rad);
            for (int i = 0; i < count; i++)
            {
                float dot = Vector2.Dot(results[i], results[(i + 1) % count]);
                Assert.That(dot, Is.EqualTo(expectedDot).Within(1e-3f));
            }
        }

        [Test]
        public void TwoOrMoreBullets_DirectionsSumToZero()
        {
            foreach (int count in new[] { 2, 3, 4, 12 })
            {
                List<Vector2> results = Shoot(new RingPattern(count), new Vector2(0.6f, 0.8f));

                Vector2 sum = Vector2.zero;
                foreach (Vector2 direction in results)
                {
                    sum += direction;
                }

                Assert.That(sum.x, Is.EqualTo(0f).Within(1e-3f));
                Assert.That(sum.y, Is.EqualTo(0f).Within(1e-3f));
            }
        }

        [Test]
        public void AllDirections_AreNormalized()
        {
            List<Vector2> results = Shoot(new RingPattern(10), new Vector2(0.6f, 0.8f));

            foreach (Vector2 direction in results)
            {
                Assert.That(direction.magnitude, Is.EqualTo(1f).Within(1e-3f));
            }
        }

        [Test]
        public void ResultsBuffer_ExistingEntriesArePreserved()
        {
            var results = new List<Vector2> { Vector2.up };

            new RingPattern(4).GetShotDirections(Vector2.right, results);

            Assert.That(results.Count, Is.EqualTo(5));
            Assert.That(results[0].y, Is.EqualTo(1f).Within(1e-3f));
        }

        [Test]
        public void Constructor_InvalidArguments_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new RingPattern(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RingPattern(-3));
        }
    }
}
