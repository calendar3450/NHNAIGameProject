using System;
using System.Collections.Generic;
using Game.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class FanPatternTests
    {
        private static List<Vector2> Shoot(FanPattern pattern, Vector2 toPlayer)
        {
            var results = new List<Vector2>();
            pattern.GetShotDirections(toPlayer, results);
            return results;
        }

        [Test]
        public void BulletCount_MatchesBulletsPerShot()
        {
            List<Vector2> results = Shoot(new FanPattern(5, 60f), Vector2.right);

            Assert.That(results.Count, Is.EqualTo(5));
        }

        [Test]
        public void SingleBullet_IsAimDirection()
        {
            Vector2 toPlayer = new Vector2(0.6f, 0.8f);

            List<Vector2> results = Shoot(new FanPattern(1, 60f), toPlayer);

            Assert.That(results.Count, Is.EqualTo(1));
            Assert.That(results[0].x, Is.EqualTo(toPlayer.x).Within(1e-3f));
            Assert.That(results[0].y, Is.EqualTo(toPlayer.y).Within(1e-3f));
        }

        [Test]
        public void ThreeBullets_EdgesAtHalfSpread()
        {
            Vector2 toPlayer = Vector2.right;
            float spread = 60f;

            List<Vector2> results = Shoot(new FanPattern(3, spread), toPlayer);

            // 양 끝 탄과 조준 방향의 내적 = cos(spread/2)
            float expectedDot = Mathf.Cos(spread * 0.5f * Mathf.Deg2Rad);
            Assert.That(Vector2.Dot(results[0], toPlayer), Is.EqualTo(expectedDot).Within(1e-3f));
            Assert.That(Vector2.Dot(results[2], toPlayer), Is.EqualTo(expectedDot).Within(1e-3f));

            // 양 끝은 서로 반대쪽으로 벌어진다 (y 부호가 다름)
            Assert.That(results[0].y * results[2].y, Is.LessThan(0f));
        }

        [Test]
        public void OddBulletCount_CenterBulletIsAimDirection()
        {
            Vector2 toPlayer = new Vector2(0.6f, 0.8f);

            List<Vector2> results = Shoot(new FanPattern(5, 90f), toPlayer);

            Assert.That(results[2].x, Is.EqualTo(toPlayer.x).Within(1e-3f));
            Assert.That(results[2].y, Is.EqualTo(toPlayer.y).Within(1e-3f));
        }

        [Test]
        public void AllDirections_AreNormalized()
        {
            List<Vector2> results = Shoot(new FanPattern(7, 120f), new Vector2(0.6f, 0.8f));

            foreach (Vector2 direction in results)
            {
                Assert.That(direction.magnitude, Is.EqualTo(1f).Within(1e-3f));
            }
        }

        [Test]
        public void ResultsBuffer_ExistingEntriesArePreserved()
        {
            var results = new List<Vector2> { Vector2.up };

            new FanPattern(3, 60f).GetShotDirections(Vector2.right, results);

            Assert.That(results.Count, Is.EqualTo(4));
            Assert.That(results[0].y, Is.EqualTo(1f).Within(1e-3f));
        }

        [Test]
        public void Constructor_InvalidArguments_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new FanPattern(0, 60f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FanPattern(3, -0.1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FanPattern(3, 360.1f));
        }
    }
}
