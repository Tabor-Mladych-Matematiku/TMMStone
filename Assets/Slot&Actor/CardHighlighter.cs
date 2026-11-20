using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame
{
    public class CardHighlighter : MonoBehaviour
    {
        [SerializeField] Image cardBack;
        [SerializeField] Image playableOutline;
        [SerializeField] Image cardArt;
        [SerializeField] Image textBox;
        [SerializeField] Image classImage;
        [SerializeField] Image CardFrame;
        [SerializeField] Image attackSymbol;
        [SerializeField] Image healthSymbol;
        [SerializeField] Color commonColor = Color.gray;
        [SerializeField] Color rareColor = Color.blue;
        [SerializeField] Color epicColor = new(0.5f, 0f, 0.5f);
        [SerializeField] Color orgColor = Color.yellow;
        [SerializeField] TextMeshProUGUI manaCostLabel;
        [SerializeField] TextMeshProUGUI cardNameLabel;
        [SerializeField] TextMeshProUGUI attackLabel;
        [SerializeField] TextMeshProUGUI healthLabel;
        [SerializeField] TextMeshProUGUI cardTagsLabel;
        [SerializeField] TextMeshProUGUI effectLabel;

        Card currentCard;

        void Update()
        {
            if (currentCard != null) RefreshMana(currentCard);
        }

        public void Show(Card card)
        {
            currentCard = card;
            if (cardBack != null) cardBack.sprite = card.cardBack;
            if (playableOutline != null) playableOutline.enabled = false;
            RefreshArt(card);
            if (textBox != null) textBox.color = Card.GetClassColor(card.CardClass);
            if (classImage != null)
            {
                classImage.sprite = card.ClassSprite;
                classImage.enabled = card.ClassSprite != null;
            }
            if (CardFrame != null)
                CardFrame.color = Card.GetRarityColor(card.Rarity, commonColor, rareColor, epicColor, orgColor);
            Card.ApplyFrame(card.cardType, CardFrame, attackSymbol, healthSymbol);
            if (cardNameLabel != null) cardNameLabel.text = card.cardname;
            if (attackLabel != null)
                attackLabel.text = card.cardType == Card.CardType.Minion ? card.stats[0].ToString() : string.Empty;
            if (healthLabel != null)
                healthLabel.text = card.cardType == Card.CardType.Minion ? card.stats[1].ToString() : string.Empty;
            if (cardTagsLabel != null) cardTagsLabel.text = card.CardTagText;
            if (effectLabel != null) effectLabel.text = card.EffectText;
            RefreshMana(card);
            transform.parent.gameObject.SetActive(true);
        }

        public void RefreshArt(Card card)
        {
            if (currentCard == card && cardArt != null) cardArt.sprite = card.ArtSprite;
        }

        public void RefreshMana(Card card)
        {
            if (currentCard != card || manaCostLabel == null || GameManager.Instance == null) return;
            int cost = GameManager.Instance.GetManaCost(card);
            manaCostLabel.text = cost.ToString();
            manaCostLabel.color = cost < card.mana ? Color.green : cost > card.mana ? Color.red : Color.white;
        }

        public void Hide(Card card)
        {
            if (currentCard != card) return;
            currentCard = null;
            transform.parent.gameObject.SetActive(false);
        }
    }
}
