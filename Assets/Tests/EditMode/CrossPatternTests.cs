using System;
using System.Collections.Generic;
using Game.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class CrossPatternTests
    {
        private static List<Vector2> Shoot(CrossPattern pattern, Vector2 toPlayer)
        {
            var results = new List<Vector2>();
            pattern.GetShotDirections(toPlayer, results);
            return results;
        }

        [Test]
        public void ArmCount_MatchesConfiguredArms()
        {
            List<Vector2> results = Shoot(new CrossPattern(4, 18f), Vector2.up);

            Assert.That(results.Count, Is.EqualTo(4));
        }

        [Test]
        public void FirstShot_StartsAtWorldRight_IgnoringAim()
        {
            List<Vector2> results = Shoot(new CrossPattern(4, 18f), new Vector2(0.6f, 0.8f));

            Assert.That(results[0].x, Is.EqualTo(1f).Within(1e-3f));
            Assert.That(results[0].y, Is.EqualTo(0f).Within(1e-3f));
        }

        [Test]
        public void FourArms_FormAxisAlignedCross()
        {
            List<Vector2> results = Shoot(new CrossPattern(4, 18f), Vector2.right);

            // 오른쪽에서 시작해 반시계로 90도 간격: →, ↑, ←, ↓
            Assert.That(Vector2.Dot(results[0], Vector2.right), Is.EqualTo(1f).Within(1e-3f));
            Assert.That(Vector2.Dot(results[1], Vector2.up), Is.EqualTo(1f).Within(1e-3f));
            Assert.That(Vector2.Dot(results[2], Vector2.left), Is.EqualTo(1f).Within(1e-3f));
            Assert.That(Vector2.Dot(results[3], Vector2.down), Is.EqualTo(1f).Within(1e-3f));
        }

        [Test]
        public void EachShot_RotatesByStepDegrees()
        {
            float step = 18f;
            var pattern = new CrossPattern(4, step);

            List<Vector2> first = Shoot(pattern, Vector2.right);
            List<Vector2> second = Shoot(pattern, Vector2.right);

            float dot = Vector2.Dot(first[0], second[0]);
            Assert.That(dot, Is.EqualTo(Mathf.Cos(step * Mathf.Deg2Rad)).Within(1e-3f));
        }

        [Test]
        public void ZeroArms_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new CrossPattern(0, 18f));
        }
    }
}
