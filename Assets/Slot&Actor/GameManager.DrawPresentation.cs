using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame
{
    public partial class GameManager
    {
        private const float DrawTravelTime = 0.36f;
        private const float DrawSpacing = 0.09f;

        private sealed class CardDrawPresentation
        {
            public Image Preview;
            public CanvasGroup HandVisibility;
            public float HandAlpha;
        }

        private readonly Dictionary<Card, CardDrawPresentation> drawingCards = new();
        private readonly float[] nextDrawTime = new float[2];

        private static CanvasGroup GetCardVisibility(Card card)
        {
            return card.TryGetComponent(out CanvasGroup visibility) ? visibility : card.gameObject.AddComponent<CanvasGroup>();
        }

        internal bool IsAnimatingCardDraw(Card card) => drawingCards.ContainsKey(card);

        private void StartCardDrawPresentation(P player, Transform pile, Card card)
        {
            Canvas canvas = card.GetComponentInParent<Canvas>();
            if (canvas == null || pile is not RectTransform deckRect || card.transform is not RectTransform handRect)
                return;

            canvas = canvas.rootCanvas;
            RectTransform layer = GetCardPresentationLayer(canvas);
            GameObject visual = new("Card draw preview", typeof(RectTransform), typeof(Image));
            visual.transform.SetParent(layer, false);
            Image image = visual.GetComponent<Image>();
            image.enabled = false;
            image.raycastTarget = false;
            image.sprite = card.cardBack;

            CanvasGroup visibility = GetCardVisibility(card);
            CardDrawPresentation draw = new() { Preview = image, HandVisibility = visibility, HandAlpha = visibility.alpha };
            drawingCards.Add(card, draw);
            visibility.alpha = 0f;

            int index = (int)player;
            float startTime = Mathf.Max(nextDrawTime[index], Time.unscaledTime);
            nextDrawTime[index] = startTime + DrawSpacing;
            StartCoroutine(PresentCardDraw(card, draw, canvas, layer, deckRect, handRect, startTime));
        }

        private IEnumerator PresentCardDraw(Card card, CardDrawPresentation draw, Canvas canvas, RectTransform layer,
            RectTransform deck, RectTransform hand, float startTime)
        {
            try
            {
                while (Time.unscaledTime < startTime && draw.Preview != null) yield return null;
                if (draw.Preview == null || hand == null) yield break;

                RectTransform rect = draw.Preview.rectTransform;
                Vector2 start = ToPresentationPoint(canvas, layer, deck);
                Vector2 end = ToPresentationPoint(canvas, layer, hand);
                Vector2 startSize = GetPresentationSize(canvas, layer, deck);
                Vector2 endSize = GetPresentationSize(canvas, layer, hand);
                Quaternion startRotation = Quaternion.Inverse(layer.rotation) * deck.rotation;
                Quaternion endRotation = Quaternion.Inverse(layer.rotation) * hand.rotation;
                yield return AnimateCardPresentation(DrawTravelTime, progress =>
                {
                    if (draw.Preview == null) return;
                    rect.localPosition = Vector2.Lerp(start, end, progress);
                    rect.sizeDelta = Vector2.Lerp(startSize, endSize, progress);
                    rect.localRotation = Quaternion.Slerp(startRotation, endRotation, progress);
                    draw.Preview.enabled = true;
                });
            }
            finally
            {
                if (drawingCards.TryGetValue(card, out CardDrawPresentation current) && current == draw)
                    FinishCardDrawPresentation(card);
            }
        }

        internal void FinishCardDrawPresentation(Card card)
        {
            if (!drawingCards.Remove(card, out CardDrawPresentation draw)) return;

            if (draw.HandVisibility != null) draw.HandVisibility.alpha = draw.HandAlpha;
            if (draw.Preview != null)
            {
                draw.Preview.enabled = false;
                Destroy(draw.Preview.gameObject);
                draw.Preview = null;
            }
        }
    }
}
