using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame
{
    public sealed class LoadingProgressBar : MonoBehaviour
    {
        private RectTransform fillRect;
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
            if (fillRect != null) fillRect.anchorMax = new Vector2(progress, 1f);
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

            GameObject trackObject = new("Track", typeof(RectTransform));
            RectTransform track = trackObject.GetComponent<RectTransform>();
            track.SetParent(background, false);
            track.anchorMin = Vector2.zero;
            track.anchorMax = Vector2.one;
            track.offsetMin = new Vector2(3f, 3f);
            track.offsetMax = new Vector2(-3f, -3f);

            GameObject fillObject = new("Fill", typeof(RectTransform), typeof(Image));
            fillRect = fillObject.GetComponent<RectTransform>();
            fillRect.SetParent(track, false);
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = new Vector2(0f, 1f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            fillObject.GetComponent<Image>().color = new Color(0.82f, 0.62f, 0.2f, 1f);
        }
    }
}
