using UnityEngine;

namespace Game.UI.Cards.Demo
{
    /// <summary>
    /// Shared visual tokens for the card-mode demo. This asset contains presentation
    /// values only and never owns combat state.
    /// </summary>
    [CreateAssetMenu(
        menuName = "Game/Card Mode/Card Mode Visual Style",
        fileName = "CardModeVisualStyle")]
    public sealed class CardModeVisualStyle : ScriptableObject
    {
        [Header("Palette")]
        [SerializeField] private Color outline = new Color32(21, 26, 36, 255);
        [SerializeField] private Color panelBase = new Color32(40, 50, 68, 255);
        [SerializeField] private Color health = new Color32(217, 74, 74, 255);
        [SerializeField] private Color block = new Color32(79, 163, 199, 255);
        [SerializeField] private Color danger = new Color32(255, 107, 74, 255);

        [Header("Timing")]
        [SerializeField, Min(0f)] private float intentEmphasisSeconds = 0.25f;
        [SerializeField, Min(0f)] private float enemyActionPresentationSeconds = 1f;
        [SerializeField, Min(0f)] private float tooltipDelaySeconds = 0.2f;
        [SerializeField, Min(0f)] private float blockPulseSeconds = 0.25f;
        [SerializeField, Min(0f)] private float hitEffectSeconds = 0.18f;
        [SerializeField, Min(0.65f)] private float hitPopupHoldSeconds = 0.65f;
        [SerializeField, Min(0f)] private float hitPopupFadeSeconds = 0.1f;
        [SerializeField, Min(0f)] private float blockBreakSeconds = 0.18f;

        [Header("Block Feedback")]
        [SerializeField] private Sprite blockShieldSprite;
        [SerializeField] private Sprite brokenBlockShieldSprite;

        public Color Outline => outline;
        public Color PanelBase => panelBase;
        public Color Health => health;
        public Color Block => block;
        public Color Danger => danger;
        public float IntentEmphasisSeconds => intentEmphasisSeconds;
        public float EnemyActionPresentationSeconds =>
            enemyActionPresentationSeconds;
        public float TooltipDelaySeconds => tooltipDelaySeconds;
        public float BlockPulseSeconds => blockPulseSeconds;
        public float HitEffectSeconds => hitEffectSeconds;
        public float HitPopupHoldSeconds => hitPopupHoldSeconds;
        public float HitPopupFadeSeconds => hitPopupFadeSeconds;
        public float BlockBreakSeconds => blockBreakSeconds;
        public Sprite BlockShieldSprite => blockShieldSprite;
        public Sprite BrokenBlockShieldSprite => brokenBlockShieldSprite;

        /// <summary>Editor builder hook for deterministic generated asset references.</summary>
        public void ConfigureBlockFeedback(
            Sprite normalShield,
            Sprite brokenShield,
            float breakSeconds)
        {
            blockShieldSprite = normalShield;
            brokenBlockShieldSprite = brokenShield;
            blockBreakSeconds = Mathf.Max(0f, breakSeconds);
        }
    }
}
