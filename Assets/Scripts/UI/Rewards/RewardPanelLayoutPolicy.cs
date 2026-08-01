using UnityEngine;

namespace Game.UI.Rewards
{
    public readonly struct RewardPanelLayout
    {
        public RewardPanelLayout(int visibleCount, float slotWidth, float gap)
        {
            VisibleCount = visibleCount;
            SlotWidth = slotWidth;
            Gap = gap;
        }

        public int VisibleCount { get; }
        public float SlotWidth { get; }
        public float Gap { get; }
        public float TotalWidth => VisibleCount <= 0
            ? 0f
            : VisibleCount * SlotWidth + (VisibleCount - 1) * Gap;
        public float LeftEdge => -TotalWidth * 0.5f;
        public float RightEdge => TotalWidth * 0.5f;

        public float CenterX(int index)
        {
            return LeftEdge + SlotWidth * 0.5f + index * (SlotWidth + Gap);
        }
    }

    public static class RewardPanelLayoutPolicy
    {
        public const float OuterMargin = 24f;
        public const float MinimumGap = 12f;
        public const float PreferredSlotWidth = 240f;

        public static RewardPanelLayout Calculate(float availableWidth, int visibleCount)
        {
            if (availableWidth <= 0f || visibleCount <= 0)
            {
                return default;
            }

            float usableWidth = availableWidth
                - OuterMargin * 2f
                - MinimumGap * (visibleCount - 1);
            if (usableWidth <= 0f)
            {
                return default;
            }

            float slotWidth = Mathf.Min(
                PreferredSlotWidth,
                usableWidth / visibleCount);
            return new RewardPanelLayout(visibleCount, slotWidth, MinimumGap);
        }
    }
}
