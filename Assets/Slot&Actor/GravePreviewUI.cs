using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame
{
    /// <summary>Read-only, paged view of a grave's current contents.</summary>
    public sealed class GravePreviewUI : MonoBehaviour
    {
        private const int PageSize = 6;

        [SerializeField] private GridLayoutGroup cards;
        [SerializeField] private TextMeshProUGUI pageLabel;
        [SerializeField] private Button previous;
        [SerializeField] private Button next;

        private Grave grave;
        private int page;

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

        private void Update()
        {
            if (Input.GetMouseButtonDown(1)) gameObject.SetActive(false);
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
                GameObject visual = Instantiate(GameManager.Instance.CardVisualPrefab, cards.transform);
                Card card = visual.GetComponent<Card>();
                card.enabled = false;
                card.SetVisualFrom(source);
                Destroy(card);

                // GridLayoutGroup gives each card its cell size; scaling it as well
                // makes the rendered card four times larger than its layout cell.
                visual.transform.localScale = Vector3.one;
                foreach (Graphic graphic in visual.GetComponentsInChildren<Graphic>())
                    graphic.raycastTarget = false;
            }

            pageLabel.text = count == 0 ? "Empty" : $"{page + 1} / {lastPage + 1}";
            previous.interactable = page > 0;
            next.interactable = page < lastPage;
        }
    }
}
