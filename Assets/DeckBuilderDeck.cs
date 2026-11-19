using CardData;
using System.Collections;
using System.Collections.Generic;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.UI;
using CardGame;
using UnityEngine.SceneManagement;

public class DeckBuilderDeck : MonoBehaviour
{
    private const string DefaultDeckName = "Unnamed deck";
    [SerializeField]Button deckButton;
    [SerializeField] CardInDeckUI listing;
    [SerializeField] TMP_InputField deckNameInput;

    readonly List<int> cards = new();
    readonly List<CardData.CardData> cardDataInDeck = new();
    readonly List<CardInDeckUI> cardButtons = new();
    GameObject abilityTick;
    GameObject abilityCross;
    string deckName = DefaultDeckName;
    public event Action<string> ClassChanged;

    public string ActiveClass { get; private set; }

    private void Start()
    {
        deckButton.enabled = false;
        deckNameInput.onEndEdit.AddListener((string value) => {
            Debug.Log("Pervol black magic");
            deckName = string.IsNullOrWhiteSpace(value)
                ? DefaultDeckName
                : CDJsonUtils.SanitizeToClassName(value);
            RefreshSaveButton();
        });
        CreateBackButton();
        CreateAbilityStatus();
        RefreshSaveButton();
    }

    public void AddCard(int cardID,CardData.CardData cardData)
    {
        if (!GameManager.DEBUG && !CanAddCard(cardID, cardData, out string validationError))
        {
            Debug.LogWarning(validationError);
            return;
        }

        if (GameManager.DEBUG && IsAbility(cardData) && HasAbility())
        {
            Debug.Log("A deck can contain only one Schopnost card.");
            return;
        }
        if (GameManager.DEBUG && !IsAbility(cardData) && DeckSize >= 30)
        {
            Debug.Log("The deck already contains 30 regular cards.");
            return;
        }
        CardInDeckUI instance = Instantiate(listing, transform);
        instance.GetComponentInChildren<TextMeshProUGUI>().text = cardData.name;
        string expansion = CDJsonUtils.expansionMapping[cardData.expansion];
        Image image = instance.GetComponent<Image>();
        CardArt.Load(CardArt.PlainAddress(expansion, cardData.name), sprite =>
        {
            if (instance != null && sprite != null) image.sprite = sprite;
        });
        instance.GetComponent<Button>().onClick.AddListener(() => {
            RemoveCard(cardID);
            Destroy(instance.gameObject);
        });
        cardButtons.Add(instance);
        cards.Add(cardID);
        cardDataInDeck.Add(cardData);
        UpdateActiveClass();
        RefreshSaveButton();
    }
    public void RemoveCard(int cardID) {
        int index = cards.IndexOf(cardID);//Prasečina
        cardButtons.RemoveAt(index);
        cards.RemoveAt(index);
        cardDataInDeck.RemoveAt(index);
        UpdateActiveClass();
        RefreshSaveButton();
    }
    public void SaveDeck()
    {
        string savedName = DeckStorage.Save(deckName, MiniJson.JsonEncode(cards));
        Debug.Log("Saved deck: " + savedName);

        foreach (var item in cardButtons)
        {
            Destroy(item.gameObject);
        }
        cards.Clear();
        cardDataInDeck.Clear();
        cardButtons.Clear();
        UpdateActiveClass();
        deckButton.enabled = false;
        deckName = DefaultDeckName;
        deckNameInput.text = string.Empty;
        RefreshSaveButton();
    }

    private bool CanAddCard(int cardID, CardData.CardData cardData, out string error)
    {
        bool isAbility = IsAbility(cardData);
        int copies = 0;
        foreach (int existingID in cards)
            if (existingID == cardID) copies++;

        if (isAbility && HasAbility())
        {
            error = "A deck can contain only one Schopnost card.";
            return false;
        }

        int copyLimit = string.Equals(cardData.rarity, "Org", StringComparison.OrdinalIgnoreCase) ? 1 : 2;
        if (copies >= copyLimit)
        {
            error = copyLimit == 1
                ? $"A deck can contain only one copy of {cardData.name}."
                : $"A deck can contain only two copies of {cardData.name}.";
            return false;
        }

        if (!isAbility && DeckSize >= 30)
        {
            error = "The deck already contains 30 cards. Schopnost does not count toward this limit.";
            return false;
        }

        if (!string.IsNullOrEmpty(ActiveClass) &&
            !string.Equals(cardData.Class, "Neutral", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(cardData.Class, ActiveClass, StringComparison.OrdinalIgnoreCase))
        {
            error = $"Cannot add {cardData.name}: this is a {ActiveClass} deck.";
            return false;
        }

        error = null;
        return true;
    }

    private int DeckSize
    {
        get
        {
            int count = 0;
            foreach (CardData.CardData data in cardDataInDeck)
                if (!IsAbility(data)) count++;
            return count;
        }
    }

    private bool HasAbility()
    {
        foreach (CardData.CardData data in cardDataInDeck)
            if (IsAbility(data)) return true;
        return false;
    }

    private static bool IsAbility(CardData.CardData data) =>
        string.Equals(data.type, "Schopnost", StringComparison.OrdinalIgnoreCase);

    private void RefreshSaveButton()
    {
        deckButton.enabled = DeckSize == 30;
        deckButton.GetComponentInChildren<TextMeshProUGUI>().text = $"Save Deck ({DeckSize}/30)";
        bool hasAbility = HasAbility();
        if (abilityTick != null) abilityTick.SetActive(hasAbility);
        if (abilityCross != null) abilityCross.SetActive(!hasAbility);
    }

    private void CreateAbilityStatus()
    {
        GameObject status = new("Ability Status", typeof(RectTransform));
        RectTransform statusRect = status.GetComponent<RectTransform>();
        statusRect.SetParent(deckButton.transform, false);
        statusRect.anchorMin = statusRect.anchorMax = new Vector2(0.5f, 0f);
        statusRect.pivot = new Vector2(0.5f, 1f);
        statusRect.anchoredPosition = new Vector2(0f, -8f);
        statusRect.sizeDelta = new Vector2(220f, 30f);

        GameObject labelObject = new("Schopnost Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.SetParent(statusRect, false);
        labelRect.anchorMin = labelRect.anchorMax = new Vector2(0.5f, 0.5f);
        labelRect.sizeDelta = new Vector2(160f, 30f);
        labelRect.anchoredPosition = new Vector2(-20f, 0f);
        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.text = "Schopnost";
        label.fontSize = 24f;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;

        abilityTick = CreateStatusIcon(statusRect, "Tick");
        CreateStatusStroke(abilityTick.transform, new Vector2(-4f, -2f), new Vector2(10f, 3f), -45f, new Color(0.2f, 0.85f, 0.35f));
        CreateStatusStroke(abilityTick.transform, new Vector2(3f, 0f), new Vector2(18f, 3f), 45f, new Color(0.2f, 0.85f, 0.35f));
        abilityCross = CreateStatusIcon(statusRect, "Cross");
        CreateStatusStroke(abilityCross.transform, Vector2.zero, new Vector2(18f, 3f), 45f, new Color(0.9f, 0.25f, 0.25f));
        CreateStatusStroke(abilityCross.transform, Vector2.zero, new Vector2(18f, 3f), -45f, new Color(0.9f, 0.25f, 0.25f));
    }

    private static GameObject CreateStatusIcon(RectTransform parent, string name)
    {
        GameObject icon = new(name, typeof(RectTransform));
        RectTransform rect = icon.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(85f, 0f);
        rect.sizeDelta = new Vector2(24f, 24f);
        return icon;
    }

    private static void CreateStatusStroke(Transform parent, Vector2 position, Vector2 size, float angle, Color color)
    {
        GameObject stroke = new("Stroke", typeof(RectTransform), typeof(Image));
        RectTransform rect = stroke.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.localRotation = Quaternion.Euler(0f, 0f, angle);
        Image image = stroke.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    private void UpdateActiveClass()
    {
        string nextClass = null;
        foreach (CardData.CardData data in cardDataInDeck)
        {
            if (!string.IsNullOrWhiteSpace(data.Class) &&
                !string.Equals(data.Class, "Neutral", StringComparison.OrdinalIgnoreCase))
            {
                nextClass = data.Class;
                break;
            }
        }

        if (string.Equals(ActiveClass, nextClass, StringComparison.OrdinalIgnoreCase)) return;
        ActiveClass = nextClass;
        ClassChanged?.Invoke(ActiveClass);
    }

    private void CreateBackButton()
    {
        Button backButton = Instantiate(deckButton, deckButton.transform.parent);
        backButton.name = "BackButton";
        backButton.enabled = true;
        backButton.interactable = true;
        backButton.onClick = new Button.ButtonClickedEvent();
        backButton.onClick.AddListener(() => SceneManager.LoadScene("MenuScene"));
        backButton.GetComponentInChildren<TextMeshProUGUI>().text = "Back";

        RectTransform rect = backButton.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0, 1);
        rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(20, -20);
        rect.sizeDelta = new Vector2(140, 55);
    }
}
