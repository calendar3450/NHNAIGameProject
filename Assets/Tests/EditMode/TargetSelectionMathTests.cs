using System.Collections.Generic;
using Game.ActionMode;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class TargetSelectionMathTests
    {
        [Test]
        public void IsWithinRadius_InsideAndBoundary_True()
        {
            Assert.That(TargetSelectionMath.IsWithinRadius(Vector2.zero, new Vector2(3f, 4f), 5f), Is.True);
            Assert.That(TargetSelectionMath.IsWithinRadius(Vector2.zero, new Vector2(3f, 4f), 5.1f), Is.True);
        }

        [Test]
        public void IsWithinRadius_Outside_False()
        {
            Assert.That(TargetSelectionMath.IsWithinRadius(Vector2.zero, new Vector2(3f, 4f), 4.9f), Is.False);
        }

        [Test]
        public void FindNearestIndex_PicksClosest()
        {
            var positions = new List<Vector2> { new Vector2(5f, 0f), new Vector2(1f, 0f), new Vector2(3f, 0f) };

            int index = TargetSelectionMath.FindNearestIndex(Vector2.zero, positions, maxDistance: 10f);

            Assert.That(index, Is.EqualTo(1));
        }

        [Test]
        public void FindNearestIndex_AllBeyondMaxDistance_ReturnsMinusOne()
        {
            var positions = new List<Vector2> { new Vector2(5f, 0f), new Vector2(3f, 0f) };

            int index = TargetSelectionMath.FindNearestIndex(Vector2.zero, positions, maxDistance: 1.5f);

            Assert.That(index, Is.EqualTo(-1));
        }

        [Test]
        public void FindNearestIndex_EmptyList_ReturnsMinusOne()
        {
            Assert.That(TargetSelectionMath.FindNearestIndex(Vector2.zero, new List<Vector2>(), 5f), Is.EqualTo(-1));
        }

        [Test]
        public void FindNearestIndex_ExactlyAtMaxDistance_Selected()
        {
            var positions = new List<Vector2> { new Vector2(2f, 0f) };

            Assert.That(TargetSelectionMath.FindNearestIndex(Vector2.zero, positions, maxDistance: 2f), Is.EqualTo(0));
        }
    }
}
