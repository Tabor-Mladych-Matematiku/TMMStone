using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ManaCounter : MonoBehaviour
{
    private const int SlotCount = 10;
    private static readonly Color AffordableOutline = new(0.23f, 1f, 0.3f);
    private static readonly Color UnaffordableOutline = new(1f, 0.18f, 0.2f);
    private readonly Image[] costOutlines = new Image[SlotCount];
    private Material outlineMaterial;

    int m = 0;
    public int Mana
    {
        get => m;
        set
        {
            m = value;
            if (ManaCrystalImage[0] == null) return;

            for (int i = 0; i < Mathf.Min(m, SlotCount); i++)
            {
                ManaCrystalImage[i].color = (i>= mm) ? ExtraManaColor: Color.white;
            }
            for (int i = Mathf.Min(m, SlotCount); i < ManaCrystalImage.Length; i++)
            {
                ManaCrystalImage[i].color = (i>=mm)?HiddenColor: DimColor;
            }
        }
    }
    int mm=0;
    public int MaxMana
    {
        get => mm;
        set
        {
            mm = value;
            if (ManaCrystalImage[0] == null) return;
            for (int i = 0; i < mm; i++)
            {
                if(ManaCrystalImage[i].color==HiddenColor) ManaCrystalImage[i].color = DimColor;
            }
            for (int i = mm; i < ManaCrystalImage.Length; i++)
            {
                ManaCrystalImage[i].color = HiddenColor;
            }
        }
    }
    readonly Image[] ManaCrystalImage = new Image[SlotCount];
    private Color DimColor = new (0.5f, 0.5f, 0.5f);
    private Color ExtraManaColor = new(0, 1, 0);
    private Color HiddenColor = Color.clear;
    void Start()
    {
        if (transform.childCount == 0) return;
        for (int i = 0; i < ManaCrystalImage.Length; i++) {
            ManaCrystalImage[i] = transform.GetChild(i).GetComponent<Image>();
        }
    }

    public void ShowCostPreview(int cost)
    {
        if (ManaCrystalImage[0] == null) return;

        bool affordable = cost <= Mana;
        int end = Mathf.Clamp(affordable ? Mana : cost, 0, SlotCount);
        int start = affordable ? Mathf.Max(0, end - cost) : 0;
        Color color = affordable ? AffordableOutline : UnaffordableOutline;

        for (int i = 0; i < costOutlines.Length; i++)
        {
            bool showOutline = cost > 0 && i >= start && i < end;
            Image outline = costOutlines[i];
            if (showOutline && outline == null) outline = costOutlines[i] = CreateCostOutline(ManaCrystalImage[i]);
            if (outline == null) continue;

            outline.enabled = showOutline;
            if (showOutline) outline.color = color;
        }
    }

    private Image CreateCostOutline(Image crystal)
    {
        if (outlineMaterial == null)
        {
            Shader shader = Resources.Load<Shader>("ManaCostOutline");
            if (shader == null) return null;
            outlineMaterial = new Material(shader);
        }

        GameObject visual = new("Mana cost outline", typeof(RectTransform), typeof(Image));
        RectTransform rect = (RectTransform)visual.transform;
        rect.SetParent(crystal.rectTransform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        Image outline = visual.GetComponent<Image>();
        outline.sprite = crystal.sprite;
        outline.preserveAspect = crystal.preserveAspect;
        outline.material = outlineMaterial;
        outline.raycastTarget = false;
        return outline;
    }

    private void OnDestroy()
    {
        if (outlineMaterial != null) Destroy(outlineMaterial);
    }
}
