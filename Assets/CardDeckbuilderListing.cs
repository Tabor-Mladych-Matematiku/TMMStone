using CardData;
using CardGame;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class CardDeckbuilderListing : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private const float PreviewHeight = 600f;

    Card visualPrefab;
    CardData.CardData cardData;
    GameObject cardVisual;
    GameObject previewHost;
    bool needsLayout;

    public string CardClass { get; private set; }

    public CardDeckbuilderListing Initialize(CardData.CardData data, Card prefab)
    {
        cardData = data;
        visualPrefab = prefab;
        CardClass = data.Class;
        GetComponent<Image>().color = Color.clear;
        cardVisual = CreateVisual(transform);
        needsLayout = true;
        return this;
    }

    void LateUpdate()
    {
        if (!needsLayout || cardVisual == null) return;
        RectTransform container = (RectTransform)transform;
        if (container.rect.width <= 0 || container.rect.height <= 0) return;
        FitVisual((RectTransform)cardVisual.transform, container);
        needsLayout = false;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (previewHost != null) return;
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) return;
        canvas = canvas.rootCanvas;

        previewHost = new GameObject("Card Hover Preview", typeof(RectTransform));
        RectTransform previewRect = (RectTransform)previewHost.transform;
        previewRect.SetParent(canvas.transform, false);
        previewRect.SetAsLastSibling();
        previewRect.anchorMin = previewRect.anchorMax = new Vector2(0.5f, 0.5f);
        previewRect.sizeDelta = new Vector2(PreviewHeight * 9f / 12f, PreviewHeight);
        GameObject previewCard = CreateVisual(previewRect);
        FitVisual((RectTransform)previewCard.transform, previewRect);
        PositionPreview(canvas, previewRect, eventData.position, eventData.enterEventCamera);
    }

    public void OnPointerExit(PointerEventData eventData) => HidePreview();
    void OnDisable() => HidePreview();
    void OnDestroy() => HidePreview();

    GameObject CreateVisual(Transform parent)
    {
        Card card = Instantiate(visualPrefab, parent);
        card.enabled = false;
        card.Initialize(cardData, loadGameplay: false);
        GameObject visual = card.gameObject;
        Destroy(card);
        if (visual.TryGetComponent(out Collider2D collider)) Destroy(collider);
        if (visual.TryGetComponent(out AudioSource audioSource)) Destroy(audioSource);
        foreach (Graphic graphic in visual.GetComponentsInChildren<Graphic>())
            graphic.raycastTarget = false;
        return visual;
    }

    static void FitVisual(RectTransform visual, RectTransform container)
    {
        visual.anchorMin = visual.anchorMax = new Vector2(0.5f, 0.5f);
        visual.anchoredPosition = Vector2.zero;
        float scale = Mathf.Min(container.rect.width / visual.rect.width,
            container.rect.height / visual.rect.height);
        visual.localScale = Vector3.one * scale;
    }

    static void PositionPreview(Canvas canvas, RectTransform previewRect, Vector2 screenPosition, Camera eventCamera)
    {
        RectTransform canvasRect = canvas.GetComponent<RectTransform>();
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPosition, eventCamera, out Vector2 localPoint))
            return;
        Vector2 halfSize = previewRect.sizeDelta * 0.5f;
        localPoint.x += halfSize.x + 24f;
        localPoint.x = Mathf.Clamp(localPoint.x, canvasRect.rect.xMin + halfSize.x, canvasRect.rect.xMax - halfSize.x);
        localPoint.y = Mathf.Clamp(localPoint.y, canvasRect.rect.yMin + halfSize.y, canvasRect.rect.yMax - halfSize.y);
        previewRect.anchoredPosition = localPoint;
    }

    void HidePreview()
    {
        if (previewHost == null) return;
        Destroy(previewHost);
        previewHost = null;
    }
}
