using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame
{
    public sealed class LoadingProgressBar : MonoBehaviour
    {
        private Image fill;
        private TMP_Text statusText;

        private void Awake()
        {
            statusText = GetComponentInChildren<TMP_Text>();
            CreateBar();
            SetProgress(0f, "Loading...");
        }

        public void SetProgress(float progress, string status)
        {
            progress = Mathf.Clamp01(progress);
            if (fill != null) fill.fillAmount = progress;
            if (statusText != null)
                statusText.text = $"{status}  {Mathf.RoundToInt(progress * 100f)}%";
        }

        private void CreateBar()
        {
            GameObject backgroundObject = new("Progress Bar", typeof(RectTransform), typeof(Image));
            RectTransform background = backgroundObject.GetComponent<RectTransform>();
            background.SetParent(transform, false);
            background.anchorMin = new Vector2(0.2f, 0.35f);
            background.anchorMax = new Vector2(0.8f, 0.39f);
            background.offsetMin = Vector2.zero;
            background.offsetMax = Vector2.zero;
            backgroundObject.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.65f);

            GameObject fillObject = new("Fill", typeof(RectTransform), typeof(Image));
            RectTransform fillTransform = fillObject.GetComponent<RectTransform>();
            fillTransform.SetParent(background, false);
            fillTransform.anchorMin = Vector2.zero;
            fillTransform.anchorMax = Vector2.one;
            fillTransform.offsetMin = new Vector2(3f, 3f);
            fillTransform.offsetMax = new Vector2(-3f, -3f);
            fill = fillObject.GetComponent<Image>();
            fill.color = new Color(0.82f, 0.62f, 0.2f, 1f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
        }
    }
}
