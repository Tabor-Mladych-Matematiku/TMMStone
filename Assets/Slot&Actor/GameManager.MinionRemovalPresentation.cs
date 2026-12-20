using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame
{
    public partial class GameManager
    {
        private const float MinionGrayscaleTime = 0.2f;
        private const float MinionFadeTime = 0.32f;
        private static readonly int Grayscale = Shader.PropertyToID("_Grayscale");
        private readonly HashSet<Material> minionRemovalMaterials = new();
        private Shader minionGrayscaleShader;

        internal void PresentMinionRemoval(Minion minion, RectTransform visuals)
        {
            if (cursor == minion)
            {
                cursor = null;
                ClearHighlights();
            }
            else if (highlightedActor == minion) highlightedActor = null;
            if (CardHighlighter != null) CardHighlighter.Hide(minion.Original);

            if (visuals == null) return;
            Canvas canvas = visuals.GetComponentInParent<Canvas>();
            if (canvas == null) return;
            if (minionGrayscaleShader == null) minionGrayscaleShader = Resources.Load<Shader>("MinionGrayscale");
            if (minionGrayscaleShader == null) return;

            RectTransform copy = Instantiate(visuals, GetCardPresentationLayer(canvas.rootCanvas), true);
            copy.name = "Minion removal preview";
            copy.SetAsFirstSibling();
            copy.anchorMin = copy.anchorMax = new Vector2(0.5f, 0.5f);
            copy.sizeDelta = visuals.rect.size;
            copy.position = visuals.position;

            CanvasGroup visibility = copy.gameObject.AddComponent<CanvasGroup>();
            visibility.blocksRaycasts = false;
            visibility.interactable = false;
            Material material = new(minionGrayscaleShader);
            minionRemovalMaterials.Add(material);
            foreach (Graphic graphic in copy.GetComponentsInChildren<Graphic>(true))
            {
                graphic.raycastTarget = false;
                if (graphic is Image image) image.material = material;
            }

            StartCoroutine(FadeRemovedMinion(visibility, material));
        }

        private IEnumerator FadeRemovedMinion(CanvasGroup visibility, Material material)
        {
            TextMeshProUGUI[] labels = visibility.GetComponentsInChildren<TextMeshProUGUI>();
            Color[] originalColors = new Color[labels.Length];
            for (int i = 0; i < labels.Length; i++) originalColors[i] = labels[i].color;

            try
            {
                yield return AnimateCardPresentation(MinionGrayscaleTime, progress =>
                {
                    material.SetFloat(Grayscale, progress);
                    for (int i = 0; i < labels.Length; i++)
                    {
                        Color color = originalColors[i];
                        float gray = color.grayscale;
                        labels[i].color = Color.Lerp(color, new Color(gray, gray, gray, color.a), progress);
                    }
                });
                yield return AnimateCardPresentation(MinionFadeTime, progress => visibility.alpha = 1f - progress);
            }
            finally
            {
                if (visibility != null) Destroy(visibility.gameObject);
                if (minionRemovalMaterials.Remove(material)) Destroy(material);
            }
        }
    }
}
