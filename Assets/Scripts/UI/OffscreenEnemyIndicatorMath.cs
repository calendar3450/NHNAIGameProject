using System;
using UnityEngine;

namespace Game.UI
{
    public readonly struct OffscreenEnemyIndicatorResult
    {
        public OffscreenEnemyIndicatorResult(Vector2 screenPosition, float rotationDegrees, float scale)
        {
            ScreenPosition = screenPosition;
            RotationDegrees = rotationDegrees;
            Scale = scale;
        }

        public Vector2 ScreenPosition { get; }
        public float RotationDegrees { get; }
        public float Scale { get; }
    }

    public static class OffscreenEnemyIndicatorMath
    {
        public static bool TryCalculate(
            Vector2 playerScreenPosition,
            Vector2 enemyScreenPosition,
            Rect projectedEnemyBounds,
            bool isBehindCamera,
            Rect cameraPixelRect,
            Vector2 referenceResolution,
            float marginPixels,
            out OffscreenEnemyIndicatorResult result)
        {
            if (cameraPixelRect.width <= 0f || cameraPixelRect.height <= 0f)
                throw new ArgumentOutOfRangeException(nameof(cameraPixelRect));
            if (referenceResolution.x <= 0f || referenceResolution.y <= 0f)
                throw new ArgumentOutOfRangeException(nameof(referenceResolution));
            if (marginPixels < 0f) throw new ArgumentOutOfRangeException(nameof(marginPixels));

            float scale = Mathf.Min(
                cameraPixelRect.width / referenceResolution.x,
                cameraPixelRect.height / referenceResolution.y);
            float margin = marginPixels * scale;
            var inset = new Rect(
                cameraPixelRect.xMin + margin,
                cameraPixelRect.yMin + margin,
                cameraPixelRect.width - margin * 2f,
                cameraPixelRect.height - margin * 2f);
            if (inset.width <= 0f || inset.height <= 0f)
                throw new ArgumentOutOfRangeException(nameof(marginPixels));

            if (!isBehindCamera && TouchesOrOverlaps(projectedEnemyBounds, inset))
            {
                result = default;
                return false;
            }

            Vector2 direction = enemyScreenPosition - playerScreenPosition;
            if (isBehindCamera)
            {
                direction = -direction;
            }

            if (direction.sqrMagnitude <= 0.0001f)
            {
                result = default;
                return false;
            }

            if (!TryIntersectRayWithRect(playerScreenPosition, direction, inset, out Vector2 position))
            {
                result = default;
                return false;
            }

            float rotation = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            result = new OffscreenEnemyIndicatorResult(position, rotation, scale);
            return true;
        }

        private static bool TouchesOrOverlaps(Rect bounds, Rect rect) =>
            bounds.xMax >= rect.xMin
            && bounds.xMin <= rect.xMax
            && bounds.yMax >= rect.yMin
            && bounds.yMin <= rect.yMax;

        private static bool TryIntersectRayWithRect(
            Vector2 origin,
            Vector2 direction,
            Rect rect,
            out Vector2 intersection)
        {
            float best = float.PositiveInfinity;
            bool found = false;
            TrySide((rect.xMin - origin.x) / direction.x, origin, direction, rect, ref best, ref found);
            TrySide((rect.xMax - origin.x) / direction.x, origin, direction, rect, ref best, ref found);
            TrySide((rect.yMin - origin.y) / direction.y, origin, direction, rect, ref best, ref found);
            TrySide((rect.yMax - origin.y) / direction.y, origin, direction, rect, ref best, ref found);
            intersection = found ? origin + direction * best : default;
            return found;
        }

        private static void TrySide(
            float distance,
            Vector2 origin,
            Vector2 direction,
            Rect rect,
            ref float best,
            ref bool found)
        {
            if (float.IsNaN(distance) || float.IsInfinity(distance) || distance < 0f || distance >= best)
                return;

            Vector2 point = origin + direction * distance;
            const float epsilon = 0.01f;
            if (point.x < rect.xMin - epsilon || point.x > rect.xMax + epsilon
                || point.y < rect.yMin - epsilon || point.y > rect.yMax + epsilon)
                return;

            best = distance;
            found = true;
        }
    }
}
