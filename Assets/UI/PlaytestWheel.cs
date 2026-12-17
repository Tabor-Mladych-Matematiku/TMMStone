using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class PlaytestWheel : MaskableGraphic
{
    private const float SpinSpeed = 24f;
    private const float FullTurn = 360f;
    private const float FirstWedgeAngle = 90f;
    private static readonly Color32 White = new Color32(255, 255, 255, 255);
    private static readonly Color32 Brown = new Color32(105, 61, 40, 255);
    private static readonly Color32 Gold = new Color32(237, 193, 108, 255);

    private int wedgeCount = 2;
    private float rotation;

    internal void Build(IReadOnlyList<string> entries)
    {
        int count = entries?.Count ?? 0;
        wedgeCount = Mathf.Max(2, count + count % 2);
        float radius = GetPixelAdjustedRect().width * 0.5f;
        float wedgeAngle = FullTurn / wedgeCount;
        bool radialText = wedgeCount > 4;
        Vector2 labelSize = radialText
            ? new Vector2(radius * 0.61f, radius * Mathf.Min(0.30f, 0.54f * Mathf.Tan(wedgeAngle * 0.5f * Mathf.Deg2Rad)))
            : new Vector2(radius * (wedgeCount == 2 ? 1.15f : 0.54f), radius * 0.36f);
        float labelRadius = radius * (radialText ? 0.625f : 0.58f);

        for (int i = 0; i < count; i++)
        {
            float angle = FirstWedgeAngle - wedgeAngle * i;
            var label = new GameObject("Wedge label", typeof(RectTransform), typeof(TextMeshProUGUI))
                .GetComponent<TextMeshProUGUI>();
            RectTransform rect = label.rectTransform;
            rect.SetParent(rectTransform, false);
            rect.anchoredPosition = Direction(angle) * labelRadius;
            float labelAngle = radialText ? angle : angle - FirstWedgeAngle;
            float uprightAngle = Mathf.Repeat(labelAngle + 90f, 180f) - 90f;
            rect.localRotation = Quaternion.Euler(0f, 0f, uprightAngle);
            rect.sizeDelta = labelSize;

            label.text = entries[i];
            label.color = i % 2 == 0 ? Brown : White;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 3f;
            label.fontSizeMax = wedgeCount == 2 ? 24f : 18f;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.richText = false;
            label.raycastTarget = false;
        }

        raycastTarget = false;
        SetVerticesDirty();
    }

    internal void ResetSpin() => SetRotation(322f);

    internal void Spin(float seconds) => SetRotation(Mathf.Repeat(rotation + SpinSpeed * seconds, FullTurn));

    internal IEnumerator StopOnFirst()
    {
        float start = rotation;
        float remaining = Mathf.Repeat(-start, FullTurn);
        if (remaining > 0.01f)
        {
            float duration = Mathf.Lerp(0.55f, 2.2f, remaining / FullTurn);
            float initialTangent = Mathf.Min(SpinSpeed * duration, 2f * remaining);
            double started = Time.realtimeSinceStartupAsDouble;

            for (float t = 0f; t < 1f;)
            {
                float t2 = t * t;
                float t3 = t2 * t;
                // Preserve the spin's initial speed and ease to zero speed at the pointer.
                float travel = (3f * t2 - 2f * t3) * remaining + (t3 - 2f * t2 + t) * initialTangent;
                SetRotation(start + travel);
                yield return null;
                t = (float)((Time.realtimeSinceStartupAsDouble - started) / duration);
            }
        }

        SetRotation(0f);
        yield return new WaitForSecondsRealtime(0.65f);
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = GetPixelAdjustedRect();
        float radius = Mathf.Min(rect.width, rect.height) * 0.5f;
        float size = FullTurn / wedgeCount;
        int arcSteps = Mathf.CeilToInt(120f / wedgeCount);

        AddFan(mesh, rect.center, radius, 0f, FullTurn, 120, Gold);
        for (int i = 0; i < wedgeCount; i++)
        {
            float start = FirstWedgeAngle - (i + 0.5f) * size;
            AddFan(mesh, rect.center, radius - 5f, start, size, arcSteps, i % 2 == 0 ? White : Brown);
        }
        AddFan(mesh, rect.center, radius * 0.105f, 0f, FullTurn, 24, Gold);
        AddFan(mesh, rect.center, radius * 0.065f, 0f, FullTurn, 24, Brown);
    }

    private void SetRotation(float angle)
    {
        rotation = angle;
        rectTransform.localRotation = Quaternion.Euler(0f, 0f, -angle);
    }

    private static Vector2 Direction(float angle)
    {
        float radians = angle * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
    }

    private static void AddFan(VertexHelper mesh, Vector2 center, float radius, float start,
        float sweep, int steps, Color32 fill)
    {
        int origin = mesh.currentVertCount;
        mesh.AddVert(center, fill, Vector2.zero);
        for (int i = 0; i <= steps; i++)
        {
            Vector2 point = center + Direction(start + sweep * i / steps) * radius;
            mesh.AddVert(point, fill, Vector2.zero);
            if (i > 0) mesh.AddTriangle(origin, origin + i, origin + i + 1);
        }
    }
}
