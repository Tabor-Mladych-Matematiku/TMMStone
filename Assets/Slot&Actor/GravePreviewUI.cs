using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CardGame
{
    /// <summary>Read-only, paged view of a grave's current contents.</summary>
    public sealed class GravePreviewUI : MonoBehaviour, IPointerClickHandler
    {
        private const int PageSize = 6;

        [SerializeField] private RectTransform content;
        [SerializeField] private GridLayoutGroup cards;
        [SerializeField] private TextMeshProUGUI pageLabel;
        [SerializeField] private Button previous;
        [SerializeField] private Button next;

        private Grave grave;
        private int page;

        internal static bool IsOpen { get; private set; }

        public static void Show(Grave source)
        {
            Canvas canvas = source.GetComponentInParent<Canvas>();
            if (canvas == null || GameManager.Instance == null) return;

            GravePreviewUI preview = canvas.rootCanvas.GetComponentInChildren<GravePreviewUI>(true);
            if (preview == null) return;

            preview.grave = source;
            preview.page = 0;
            preview.transform.SetAsLastSibling();
            preview.gameObject.SetActive(true);
            preview.Refresh();
        }

        private void Awake()
        {
            previous.onClick.AddListener(() => SetPage(page - 1));
            next.onClick.AddListener(() => SetPage(page + 1));
        }

        private void OnEnable() => IsOpen = true;

        private void OnDisable() => IsOpen = false;

        private void Update()
        {
            if (Input.GetMouseButtonDown(1)) gameObject.SetActive(false);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            if (RectTransformUtility.RectangleContainsScreenPoint(content, eventData.position, eventData.pressEventCamera)) return;

            gameObject.SetActive(false);
        }

        private void SetPage(int newPage)
        {
            int lastPage = Mathf.Max(0, (grave.Count - 1) / PageSize);
            page = Mathf.Clamp(newPage, 0, lastPage);
            Refresh();
        }

        private void Refresh()
        {
            for (int i = cards.transform.childCount - 1; i >= 0; i--)
            {
                GameObject oldCard = cards.transform.GetChild(i).gameObject;
                oldCard.SetActive(false);
                Destroy(oldCard);
            }

            int count = grave.Count;
            int lastPage = Mathf.Max(0, (count - 1) / PageSize);
            page = Mathf.Min(page, lastPage);
            int first = page * PageSize;
            for (int i = first; i < Mathf.Min(first + PageSize, count); i++)
            {
                Card source = grave[i];
                if (source == null) continue;
                RectTransform cell = new GameObject("CardCell", typeof(RectTransform)).GetComponent<RectTransform>();
                cell.SetParent(cards.transform, false);
                GameObject visual = Instantiate(GameManager.Instance.CardVisualPrefab, cell);
                Card card = visual.GetComponent<Card>();
                card.enabled = false;
                card.SetVisualFrom(source);
                Destroy(card);
                if (visual.TryGetComponent(out Collider2D collider)) collider.enabled = false;

                RectTransform cardRect = visual.GetComponent<RectTransform>();
                cardRect.anchorMin = cardRect.anchorMax = new Vector2(0.5f, 0.5f);
                cardRect.anchoredPosition = Vector2.zero;
                cardRect.localScale = Vector3.one * Mathf.Min(
                    cards.cellSize.x / cardRect.rect.width,
                    cards.cellSize.y / cardRect.rect.height);
                foreach (Graphic graphic in visual.GetComponentsInChildren<Graphic>())
                    graphic.raycastTarget = false;
            }

            pageLabel.text = count == 0 ? "Empty" : $"{page + 1} / {lastPage + 1}";
            previous.interactable = page > 0;
            next.interactable = page < lastPage;
        }
    }
}
