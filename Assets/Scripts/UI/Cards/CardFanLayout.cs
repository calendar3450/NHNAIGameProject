using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.UI.Cards
{
    /// <summary>
    /// Computes a centered, bounded fan without depending on scene objects.
    /// Increasing card counts reduce the step and therefore increase overlap.
    /// </summary>
    public static class CardFanLayout
    {
        public readonly struct Pose
        {
            public Pose(Vector2 position, float rotationDegrees, float scale)
            {
                Position = position;
                RotationDegrees = rotationDegrees;
                Scale = scale;
            }

            public Vector2 Position { get; }
            public float RotationDegrees { get; }
            public float Scale { get; }
        }

        public static IReadOnlyList<Pose> Calculate(
            int count,
            float availableWidth,
            float cardWidth,
            float maximumStep,
            float rotationStep,
            float verticalDrop,
            float scale = 1f)
        {
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            if (count == 0)
            {
                return Array.Empty<Pose>();
            }

            float safeScale = Mathf.Clamp01(scale);
            float scaledWidth = Mathf.Max(0f, cardWidth) * safeScale;
            float span = Mathf.Max(0f, availableWidth - scaledWidth);
            float step = count <= 1
                ? 0f
                : Mathf.Min(Mathf.Max(0f, maximumStep), span / (count - 1));
            float center = (count - 1) * 0.5f;
            var poses = new Pose[count];

            for (int index = 0; index < count; index++)
            {
                float offset = index - center;
                poses[index] = new Pose(
                    new Vector2(
                        offset * step,
                        -Mathf.Abs(offset) * Mathf.Max(0f, verticalDrop)),
                    -offset * rotationStep,
                    safeScale);
            }

            return poses;
        }
    }
}
