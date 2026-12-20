using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using CardType = CardGame.Card.CardType;

namespace CardGame
{
    public partial class GameManager
    {
        private const float CardMoveDuration = 0.32f;
        private const float CardFlipHalfDuration = 0.22f;
        private const float CardHoverDuration = 1f;
        private const float CardFadeHalfDuration = 0.12f;
        private const float FlipTilt = 30f;

        private bool offlineOpponentPlaying;
        private bool presentingOpponentAction;
        private RectTransform cardPresentationLayer;

        private IEnumerator PlayOfflineOpponentTurn()
        {
            offlineOpponentPlaying = true;
            try
            {
                // Let any deferred removals from the turn transition clear before the bot plans.
                yield return null;
                while (drawingCards.Count > 0 && !gameEnding) yield return null;
                if (gameEnding) yield break;

                foreach (PlayerAction action in AIPlayer.GetTurnActions(this))
                {
                    presentingOpponentAction = true;
                    try
                    {
                        if (action.Actiontype == PlayerAction.ActionType.Play)
                            yield return PresentOpponentCard(action);
                        else
                            yield return PresentOpponentAttack(action);
                    }
                    finally
                    {
                        presentingOpponentAction = false;
                    }

                    while (drawingCards.Count > 0 && !gameEnding) yield return null;
                    if (gameEnding) yield break;
                }

                AdvanceOfflineTurn();
            }
            finally
            {
                offlineOpponentPlaying = false;
            }
        }

        private IEnumerator PresentOpponentCard(PlayerAction action)
        {
            Card source = HandSlots[P.P2][action.Source].GetCard();
            Canvas canvas = source != null ? source.GetComponentInParent<Canvas>()?.rootCanvas : null;
            if (canvas == null || CardPrefab == null || source.transform is not RectTransform sourceRect)
            {
                TakeAction(P.P2, action);
                yield break;
            }

            RectTransform layer = GetCardPresentationLayer(canvas);
            bool faceDown = source.IsExperiment;
            Transform destination = GetOpponentCardDestination(source, action);
            Transform target = action.CharacterTarget.HasTarget
                ? ResolveCharacterTarget(P.P2, action.CharacterTarget).GetComponentInChildren<DamageableActor>()?.transform
                : null;

            Card preview = Instantiate(CardPrefab, layer).GetComponent<Card>();
            preview.name = "Opponent card preview";
            preview.enabled = false;
            foreach (Collider2D collider in preview.GetComponentsInChildren<Collider2D>(true)) collider.enabled = false;
            foreach (Graphic graphic in preview.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            preview.SetVisualFrom(source);
            preview.Hidden = faceDown || source.Hidden;

            RectTransform rect = (RectTransform)preview.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.localScale = Vector3.one;
            Vector2 start = ToPresentationPoint(canvas, layer, sourceRect);
            Vector2 startSize = GetPresentationSize(canvas, layer, sourceRect);
            Quaternion startRotation = Quaternion.Inverse(layer.rotation) * sourceRect.rotation;
            float aspect = rect.rect.width / rect.rect.height;
            rect.localPosition = start;
            rect.sizeDelta = startSize;
            rect.localRotation = startRotation;
            Vector2 hoverSize = FitCard(new Vector2(layer.rect.width * 0.22f, layer.rect.height * 0.30f), aspect);
            Vector2 hero = ToPresentationPoint(canvas, layer, OppHPCounter.transform);
            Vector2 inward = (layer.rect.center - hero).normalized;
            Vector2 hover = hero + inward * (hoverSize.y * 0.5f + layer.rect.height * 0.035f);
            Vector2 end = ToPresentationPoint(canvas, layer, destination);
            Vector2 endSize = destination is RectTransform destinationRect
                ? FitCard(GetPresentationSize(canvas, layer, destinationRect), aspect) : startSize;

            CanvasGroup previewFade = preview.gameObject.AddComponent<CanvasGroup>();
            previewFade.blocksRaycasts = false;
            CanvasGroup handVisibility = GetCardVisibility(source);
            float originalAlpha = handVisibility.alpha;
            handVisibility.alpha = 0f;
            bool handMasked = true;
            RectTransform targetLine = null;
            try
            {
                yield return AnimateCardPresentation(CardMoveDuration, progress =>
                {
                    rect.localPosition = Vector2.Lerp(start, hover, progress);
                    rect.sizeDelta = Vector2.Lerp(startSize, hoverSize, progress);
                    rect.localRotation = Quaternion.Slerp(startRotation, Quaternion.identity, progress);
                });
                yield return AnimateCardPresentation(CardFlipHalfDuration, progress => SetFlip(rect, progress));
                preview.Hidden = faceDown;
                yield return AnimateCardPresentation(CardFlipHalfDuration, progress => SetFlip(rect, 1f - progress));

                if (target != null) targetLine = CreateOpponentTargetLine(layer);
                yield return AnimateCardPresentation(CardHoverDuration, _ =>
                {
                    if (targetLine != null && target != null)
                        UpdateOpponentTargetLine(targetLine, rect, ToPresentationPoint(canvas, layer, target));
                });
                if (targetLine != null) targetLine.gameObject.SetActive(false);

                yield return AnimateCardPresentation(CardMoveDuration, progress =>
                {
                    rect.localPosition = Vector2.Lerp(hover, end, progress);
                    rect.sizeDelta = Vector2.Lerp(hoverSize, endSize, progress);
                });
                yield return AnimateCardPresentation(CardFadeHalfDuration, progress => previewFade.alpha = 1f - 0.5f * progress);
                if (!gameEnding)
                {
                    if (handVisibility != null) handVisibility.alpha = originalAlpha;
                    handMasked = false;
                    TakeAction(P.P2, action);
                }
                yield return AnimateCardPresentation(CardFadeHalfDuration, progress => previewFade.alpha = 0.5f * (1f - progress));
            }
            finally
            {
                if (handMasked && handVisibility != null) handVisibility.alpha = originalAlpha;
                if (preview != null) Destroy(preview.gameObject);
                if (targetLine != null) Destroy(targetLine.gameObject);
            }
        }

        private Transform GetOpponentCardDestination(Card card, PlayerAction action) => card.cardType switch
        {
            CardType.Minion => minionSlots[P.P2][action.Slot].transform,
            CardType.Field => FieldSlot.transform,
            _ => (card.IsExperiment ? GetFreeEffectSlot(P.P2)?.transform : null) ?? graves[P.P2].transform,
        };

        private IEnumerator PresentOpponentAttack(PlayerAction action)
        {
            CardSlot source = minionSlots[P.P2][action.Source];
            Minion attacker = source.GetMinion();
            CardSlot target = ResolveCharacterTarget(P.P2, action.CharacterTarget);
            if (attacker == null) yield break;

            Transform actor = attacker.transform;
            Vector3 home = actor.localPosition;
            Vector3 contact = source.transform.InverseTransformPoint(target.transform.position);
            contact.z = home.z;
            contact = Vector3.Lerp(home, contact, 0.88f);
            try
            {
                yield return AnimateCardPresentation(0.18f, progress => actor.localPosition = Vector3.Lerp(home, contact, progress));
                if (!gameEnding) TakeAction(P.P2, action);
                if (attacker != null && actor.parent == source.transform)
                    yield return AnimateCardPresentation(0.16f, progress => actor.localPosition = Vector3.Lerp(contact, home, progress));
            }
            finally
            {
                if (attacker != null && actor.parent == source.transform) actor.localPosition = home;
            }
        }

        private RectTransform GetCardPresentationLayer(Canvas canvas)
        {
            if (cardPresentationLayer != null) return cardPresentationLayer;

            GameObject layer = new("Card presentation", typeof(RectTransform));
            cardPresentationLayer = (RectTransform)layer.transform;
            cardPresentationLayer.SetParent(canvas.transform, false);
            cardPresentationLayer.anchorMin = Vector2.zero;
            cardPresentationLayer.anchorMax = Vector2.one;
            cardPresentationLayer.offsetMin = cardPresentationLayer.offsetMax = Vector2.zero;
            return cardPresentationLayer;
        }

        private static Vector2 ToPresentationPoint(Canvas canvas, RectTransform layer, Transform source)
        {
            Vector3 center = source is RectTransform rect ? rect.TransformPoint(rect.rect.center) : source.position;
            return ProjectToPresentationLayer(canvas, layer, center);
        }

        private static Vector2 ProjectToPresentationLayer(Canvas canvas, RectTransform layer, Vector3 world)
        {
            Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(camera, world);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, screen, camera, out Vector2 point);
            return point;
        }

        private static Vector2 GetPresentationSize(Canvas canvas, RectTransform layer, RectTransform rect)
        {
            Vector3[] corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector2 origin = ProjectToPresentationLayer(canvas, layer, corners[0]);
            return new Vector2(Vector2.Distance(origin, ProjectToPresentationLayer(canvas, layer, corners[3])),
                Vector2.Distance(origin, ProjectToPresentationLayer(canvas, layer, corners[1])));
        }

        private static Vector2 FitCard(Vector2 bounds, float aspect)
        {
            float height = Mathf.Min(bounds.y, bounds.x / aspect);
            return new Vector2(height * aspect, height);
        }

        private static void SetFlip(RectTransform rect, float edgeOn)
            => rect.localRotation = Quaternion.Euler(FlipTilt * edgeOn, 90f * edgeOn, 0f);

        private static RectTransform CreateOpponentTargetLine(RectTransform layer)
        {
            GameObject line = new("Opponent card target", typeof(RectTransform), typeof(Image));
            RectTransform rect = (RectTransform)line.transform;
            rect.SetParent(layer, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            Image image = line.GetComponent<Image>();
            image.color = Color.red;
            image.raycastTarget = false;
            return rect;
        }

        private static void UpdateOpponentTargetLine(RectTransform line, RectTransform card, Vector2 target)
        {
            Transform layer = line.parent;
            Vector2 point = card.InverseTransformPoint(layer.TransformPoint(target));
            Rect bounds = card.rect;
            Vector2 edge = new(Mathf.Clamp(point.x, bounds.xMin, bounds.xMax), Mathf.Clamp(point.y, bounds.yMin, bounds.yMax));
            if (bounds.Contains(point))
            {
                float x = point.x < bounds.center.x ? bounds.xMin : bounds.xMax;
                float y = point.y < bounds.center.y ? bounds.yMin : bounds.yMax;
                if (Mathf.Abs(point.x - x) <= Mathf.Abs(point.y - y)) edge.x = x;
                else edge.y = y;
            }

            Vector2 start = layer.InverseTransformPoint(card.TransformPoint(edge));
            Vector2 direction = target - start;
            line.localPosition = start;
            line.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            line.sizeDelta = new Vector2(direction.magnitude, 4f);
        }

        private static IEnumerator AnimateCardPresentation(float duration, Action<float> sample)
        {
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                sample(Mathf.SmoothStep(0f, 1f, elapsed / duration));
                yield return null;
            }
            sample(1f);
        }
    }
}
