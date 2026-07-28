using Game.Cards;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Cards.Demo
{
    public sealed class CardPileModalEntryView : MonoBehaviour
    {
        [SerializeField] private Image artwork;
        [SerializeField] private TMP_Text cardName;
        [SerializeField] private TMP_Text cost;
        [SerializeField] private TMP_Text count;
        [SerializeField] private Sprite missingArtwork;

        public void Bind(CardPileEntry entry)
        {
            if (entry == null)
            {
                return;
            }

            CardData data = entry.Card;
            if (artwork != null)
            {
                artwork.sprite = data.Artwork != null ? data.Artwork : missingArtwork;
                artwork.enabled = artwork.sprite != null;
            }

            if (cardName != null)
            {
                cardName.text = data.DisplayName ?? string.Empty;
            }

            if (cost != null)
            {
                cost.text = data.Cost.ToString();
            }

            if (count != null)
            {
                count.text = $"× {entry.Count}";
            }
        }
    }
}
