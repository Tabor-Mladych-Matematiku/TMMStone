using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using UnityEngine;
using UnityEngine.UI;

public class LobbyUI : MonoBehaviour
{
    public static LobbyUI Instance { get; private set; }

    [SerializeField] Button CreateLobbyButton;
    [SerializeField] GameObject lobbyListingPrefab;
    [SerializeField] Transform container;
    [SerializeField] Button refreshButton;
    [SerializeField] TMP_InputField PlayerNameField;
    [SerializeField] Button AuthenticationButton;
    [SerializeField] Button JoinByCodeButton;
    [SerializeField] Button QuickJoinButton;
    [SerializeField] TMP_Dropdown OwnDeckDropdown;
    private GameObject createLobbyPopup;
    private TMP_InputField lobbyNameField;
    private Button lobbyPrivacyButton;
    private bool isPrivateLobby;
    private Button confirmCreateButton;
    private Button backFromCreateButton;
    private TextMeshProUGUI createLobbyError;
    private bool creatingLobby;
    private GameObject joinCodePopup;
    private TMP_InputField joinCodeField;
    private Button confirmJoinButton;
    private Button backFromCodeButton;
    private TextMeshProUGUI joinCodeError;
    private bool joiningByCode;
    private static bool IsAuthenticated =>
        UnityServices.State == ServicesInitializationState.Initialized && AuthenticationService.Instance.IsSignedIn;
    public string PlayerName
    {
        get {
            string r = PlayerNameField.text.Trim();
#if UNITY_ANDROID
        if (r == "") r = "Androidymous";
#else
        if (r == "") r = "An only mouse";
#endif
        if(Debug.isDebugBuild) r += UnityEngine.Random.Range(0, 200);
            return Sanitize(r);
        }
    }
    private void Awake()
    {
        Instance = this;
    }
    void Start()
    {
        MatchDeckSelection.PlayOffline = false;
        MatchDeckSelection.OpponentDeckData = null;
        OwnDeckDropdown.ClearOptions();
        OwnDeckDropdown.AddOptions(DeckStorage.GetDeckNames());
        SetAuthenticatedControls(IsAuthenticated);
        TMMStoneLobby.Instance.OnAuthenticated += HandleAuthenticated;

        CreateLobbyButton.onClick.AddListener(OpenCreateLobbyPopup);
        JoinByCodeButton.onClick.AddListener(OpenJoinCodePopup);
        QuickJoinButton.onClick.AddListener(() =>
        {
            if (!IsAuthenticated) return;
            TMMStoneLobby.Instance.QuickJoin();
        });
        refreshButton.onClick.AddListener(RefreshButtonClick);
        TMMStoneLobby.Instance.OnLobbyListChanged += LobbyManager_OnLobbyListChanged;
        TMMStoneLobby.Instance.OnLobbyUpdated += LobbyManager_OnLobbyUpdated;
    }
    private void LobbyManager_OnLobbyUpdated(object sender, TMMStoneLobby.LobbyUpdateEventArgs args)
    {
        if (args.lobby != null) JoinedLobbyUI.Instance.Show();
    }

    private void HandleAuthenticated() => SetAuthenticatedControls(true);

    private void SetAuthenticatedControls(bool authenticated)
    {
        CreateLobbyButton.gameObject.SetActive(authenticated);
        refreshButton.gameObject.SetActive(authenticated);
        PlayerNameField.gameObject.SetActive(!authenticated);
        AuthenticationButton.gameObject.SetActive(!authenticated);
        JoinByCodeButton.gameObject.SetActive(authenticated);
        QuickJoinButton.gameObject.SetActive(authenticated);
    }

    private void OpenCreateLobbyPopup()
    {
        if (!IsAuthenticated) return;
        if (createLobbyPopup == null) CreateLobbyPopup();
        lobbyNameField.text = string.Empty;
        isPrivateLobby = false;
        UpdateLobbyPrivacyButton();
        createLobbyError.text = string.Empty;
        confirmCreateButton.interactable = false;
        createLobbyPopup.SetActive(true);
        createLobbyPopup.transform.SetAsLastSibling();
        lobbyNameField.ActivateInputField();
    }

    private void CreateLobbyPopup()
    {
        RectTransform panel = CreatePopupPanel("Create Lobby Popup", 370f, out createLobbyPopup);
        CreatePopupLabel(panel, "Title", "Create lobby", new Vector2(0f, 140f), Color.white);

        lobbyNameField = CreatePopupInputField(panel, "Lobby Name", "Enter lobby name...", new Vector2(0f, 65f));

        lobbyPrivacyButton = CreatePopupButton(panel, "Public", new Vector2(0f, -5f));
        TextMeshProUGUI privacyLabel = lobbyPrivacyButton.GetComponentInChildren<TextMeshProUGUI>();
        privacyLabel.color = Color.black;
        privacyLabel.faceColor = Color.black;
        lobbyPrivacyButton.onClick.AddListener(ToggleLobbyPrivacy);

        confirmCreateButton = CreatePopupButton(panel, "Create", new Vector2(-95f, -85f));
        backFromCreateButton = CreatePopupButton(panel, "Back", new Vector2(95f, -85f));
        createLobbyError = CreatePopupLabel(panel, "Create Error", string.Empty, new Vector2(0f, -155f), Color.red);
        lobbyNameField.onValueChanged.AddListener(UpdateLobbyNameState);
        confirmCreateButton.onClick.AddListener(CreateLobby);
        backFromCreateButton.onClick.AddListener(CloseCreateLobbyPopup);
    }

    private void UpdateLobbyNameState(string value)
    {
        bool valid = TryValidateLobbyName(value, out _, out string error);
        confirmCreateButton.interactable = !creatingLobby && valid;
        createLobbyError.text = string.IsNullOrWhiteSpace(value) ? string.Empty : error;
    }

    private async void CreateLobby()
    {
        if (!IsAuthenticated || !TryValidateLobbyName(lobbyNameField.text, out string lobbyName, out _)) return;
        creatingLobby = true;
        confirmCreateButton.interactable = false;
        backFromCreateButton.interactable = false;
        createLobbyError.text = string.Empty;

        LobbyServiceException error;
        try
        {
            error = await TMMStoneLobby.Instance.CreateLobbyAsync(isPrivateLobby, lobbyName);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            if (this == null) return;
            creatingLobby = false;
            backFromCreateButton.interactable = true;
            UpdateLobbyNameState(lobbyNameField.text);
            createLobbyError.text = "Could not create the lobby. Please try again.";
            return;
        }
        if (this == null) return;
        creatingLobby = false;
        backFromCreateButton.interactable = true;
        if (error == null)
        {
            CloseCreateLobbyPopup();
            return;
        }

        UpdateLobbyNameState(lobbyNameField.text);
        createLobbyError.text = error.Reason == LobbyExceptionReason.ValidationError
            ? error.Message
            : "Could not create the lobby. Please try again.";
    }

    private void CloseCreateLobbyPopup() => createLobbyPopup.SetActive(false);

    private void OpenJoinCodePopup()
    {
        if (!IsAuthenticated) return;
        if (joinCodePopup == null) CreateJoinCodePopup();
        joinCodeField.text = string.Empty;
        joinCodeError.text = string.Empty;
        confirmJoinButton.interactable = false;
        joinCodePopup.SetActive(true);
        joinCodePopup.transform.SetAsLastSibling();
        joinCodeField.ActivateInputField();
    }

    private void CreateJoinCodePopup()
    {
        RectTransform panel = CreatePopupPanel("Join Code Popup", 320f, out joinCodePopup);

        CreatePopupLabel(panel, "Title", "Join by lobby code", new Vector2(0f, 115f), Color.white);
        joinCodeField = CreatePopupInputField(panel, "Lobby Code", "Enter lobby code...", new Vector2(0f, 35f));
        joinCodeField.characterLimit = 16;

        confirmJoinButton = CreatePopupButton(panel, "Join", new Vector2(-95f, -45f));
        backFromCodeButton = CreatePopupButton(panel, "Back", new Vector2(95f, -45f));
        joinCodeError = CreatePopupLabel(panel, "Join Error", string.Empty, new Vector2(0f, -120f), Color.red);
        joinCodeField.onValueChanged.AddListener(UpdateJoinCodeState);
        confirmJoinButton.onClick.AddListener(JoinByCode);
        backFromCodeButton.onClick.AddListener(CloseJoinCodePopup);
    }

    private RectTransform CreatePopupPanel(string name, float height, out GameObject popup)
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        popup = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        popup.transform.SetParent(canvas.transform, false);
        RectTransform overlay = popup.GetComponent<RectTransform>();
        overlay.anchorMin = Vector2.zero;
        overlay.anchorMax = Vector2.one;
        overlay.offsetMin = overlay.offsetMax = Vector2.zero;
        popup.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.75f);

        GameObject panelObject = new("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panelObject.transform.SetParent(overlay, false);
        RectTransform panel = panelObject.GetComponent<RectTransform>();
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(500f, height);
        panelObject.GetComponent<Image>().color = new Color(0.15f, 0.2f, 0.3f, 1f);
        return panel;
    }

    private TMP_InputField CreatePopupInputField(RectTransform parent, string name, string hint, Vector2 position)
    {
        GameObject inputObject = new(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        inputObject.SetActive(false);
        inputObject.transform.SetParent(parent, false);
        RectTransform rect = inputObject.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(360f, 55f);
        Image background = inputObject.GetComponent<Image>();
        background.color = new Color(0.08f, 0.12f, 0.18f, 1f);

        GameObject viewportObject = new("Text Area", typeof(RectTransform), typeof(RectMask2D));
        viewportObject.transform.SetParent(rect, false);
        RectTransform viewport = viewportObject.GetComponent<RectTransform>();
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(12f, 6f);
        viewport.offsetMax = new Vector2(-12f, -6f);

        GameObject placeholderObject = new("Placeholder", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        placeholderObject.transform.SetParent(viewport, false);
        TextMeshProUGUI placeholder = placeholderObject.GetComponent<TextMeshProUGUI>();
        ConfigureInputText(placeholder, new Color(1f, 1f, 1f, 0.55f));
        placeholder.text = hint;

        GameObject textObject = new("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(viewport, false);
        TextMeshProUGUI textComponent = textObject.GetComponent<TextMeshProUGUI>();
        ConfigureInputText(textComponent, Color.white);

        TMP_InputField input = inputObject.AddComponent<TMP_InputField>();
        input.targetGraphic = background;
        input.textViewport = viewport;
        input.textComponent = textComponent;
        input.placeholder = placeholder;
        input.text = string.Empty;
        MobileWebGLKeyboard.Attach(input);
        inputObject.SetActive(true);
        return input;
    }

    private void ConfigureInputText(TextMeshProUGUI label, Color color)
    {
        RectTransform rect = label.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        label.font = JoinByCodeButton.GetComponentInChildren<TextMeshProUGUI>().font;
        label.fontSize = 22f;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.color = color;
        label.raycastTarget = false;
    }

    private void ToggleLobbyPrivacy()
    {
        isPrivateLobby = !isPrivateLobby;
        UpdateLobbyPrivacyButton();
    }

    private void UpdateLobbyPrivacyButton()
    {
        lobbyPrivacyButton.GetComponentInChildren<TextMeshProUGUI>().text = isPrivateLobby ? "Private" : "Public";
    }

    private Button CreatePopupButton(RectTransform parent, string label, Vector2 position)
    {
        Button button = Instantiate(JoinByCodeButton, parent);
        button.name = label;
        button.onClick = new Button.ButtonClickedEvent();
        button.gameObject.SetActive(true);
        RectTransform rect = button.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(160f, 50f);
        button.GetComponentInChildren<TextMeshProUGUI>().text = label;
        return button;
    }

    private TextMeshProUGUI CreatePopupLabel(RectTransform parent, string name, string value, Vector2 position, Color color)
    {
        GameObject labelObject = new(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(parent, false);
        RectTransform rect = labelObject.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(450f, 55f);
        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.font = JoinByCodeButton.GetComponentInChildren<TextMeshProUGUI>().font;
        label.text = value;
        label.color = color;
        label.fontSize = 25f;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        if (name.EndsWith("Error", StringComparison.Ordinal))
        {
            label.fontSize = 19f;
            label.enableAutoSizing = true;
            label.fontSizeMin = 14f;
            label.fontSizeMax = 19f;
            label.enableWordWrapping = true;
        }
        return label;
    }

    private void UpdateJoinCodeState(string value)
    {
        string code = value.Trim().ToUpperInvariant();
        confirmJoinButton.interactable = !joiningByCode && code.Length > 0 && IsAlphaNumeric(code);
        joinCodeError.text = string.Empty;
    }

    private async void JoinByCode()
    {
        string code = joinCodeField.text.Trim().ToUpperInvariant();
        if (!IsAuthenticated || code.Length == 0 || !IsAlphaNumeric(code)) return;
        joiningByCode = true;
        confirmJoinButton.interactable = false;
        backFromCodeButton.interactable = false;
        joinCodeError.text = string.Empty;
        LobbyServiceException error;
        try
        {
            error = await TMMStoneLobby.Instance.JoinLobbyByCodeAsync(code);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            if (this == null) return;
            joiningByCode = false;
            backFromCodeButton.interactable = true;
            UpdateJoinCodeState(joinCodeField.text);
            joinCodeError.text = "Could not join the lobby. Please try again.";
            return;
        }
        if (this == null) return;
        joiningByCode = false;
        backFromCodeButton.interactable = true;
        if (error == null)
        {
            CloseJoinCodePopup();
            return;
        }

        UpdateJoinCodeState(joinCodeField.text);
        joinCodeError.text = error.Reason switch
        {
            LobbyExceptionReason.LobbyNotFound or LobbyExceptionReason.InvalidJoinCode => "No lobby found with that code.",
            LobbyExceptionReason.LobbyFull => "That lobby is full.",
            LobbyExceptionReason.LobbyLocked => "That lobby is locked.",
            _ => "Could not join the lobby. Please try again."
        };
    }

    private void CloseJoinCodePopup()
    {
        joinCodePopup.SetActive(false);
    }

    public static bool TryValidateLobbyName(string input, out string normalizedName, out string error)
    {
        normalizedName = (input ?? string.Empty).Normalize(NormalizationForm.FormC).Trim();
        StringBuilder collapsed = new();
        bool previousWasSpace = false;

        foreach (char character in normalizedName)
        {
            if (character == ' ')
            {
                if (!previousWasSpace) collapsed.Append(character);
                previousWasSpace = true;
                continue;
            }

            previousWasSpace = false;
            UnicodeCategory category = char.GetUnicodeCategory(character);
            bool isLetterOrNumber = category == UnicodeCategory.UppercaseLetter
                || category == UnicodeCategory.LowercaseLetter
                || category == UnicodeCategory.TitlecaseLetter
                || category == UnicodeCategory.ModifierLetter
                || category == UnicodeCategory.OtherLetter
                || category == UnicodeCategory.NonSpacingMark
                || category == UnicodeCategory.SpacingCombiningMark
                || category == UnicodeCategory.EnclosingMark
                || category == UnicodeCategory.DecimalDigitNumber
                || category == UnicodeCategory.LetterNumber
                || category == UnicodeCategory.OtherNumber;
            if (!isLetterOrNumber && character != '-' && character != '_' && character != '\'' && character != '’')
            {
                error = "Use letters, numbers, spaces, hyphens, underscores, or apostrophes only.";
                return false;
            }

            collapsed.Append(character);
        }

        normalizedName = collapsed.ToString();
        int length = new StringInfo(normalizedName).LengthInTextElements;
        if (length < 1 || length > 32)
        {
            error = "Lobby names must contain between 1 and 32 characters.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    private static bool IsAlphaNumeric(string value)
    {
        foreach (char character in value)
            if (!(character >= 'A' && character <= 'Z') && !(character >= '0' && character <= '9')) return false;
        return true;
    }
    public void Hide()
    {
        gameObject.SetActive(false);
        JoinByCodeButton.gameObject.SetActive(false);
        QuickJoinButton.gameObject.SetActive(false);
        if (createLobbyPopup != null) createLobbyPopup.SetActive(false);
        if (joinCodePopup != null) joinCodePopup.SetActive(false);
    }
    public void Show()
    {
        gameObject.SetActive(true);
        SetAuthenticatedControls(IsAuthenticated);
    }

    private void OnDestroy()
    {
        if (TMMStoneLobby.Instance != null)
            TMMStoneLobby.Instance.OnAuthenticated -= HandleAuthenticated;
        if (createLobbyPopup != null) Destroy(createLobbyPopup);
        if (joinCodePopup != null) Destroy(joinCodePopup);
        if (Instance == this) Instance = null;
    }
    public string SelectedDeckData => OwnDeckDropdown.options.Count == 0
        ? null
        : DeckStorage.Read(OwnDeckDropdown.options[OwnDeckDropdown.value].text);
    void RefreshButtonClick()
    {
        TMMStoneLobby.Instance.ListLobbies();
    }
    void LobbyManager_OnLobbyListChanged(object sender, TMMStoneLobby.LobbyEventArgs args)
    {
        UpdateLobbyList(args.lobbyList);
    }
    void UpdateLobbyList(List<Lobby> lobbyList)
    {
        foreach (Transform lobby in container)
        {
            Destroy(lobby.gameObject);
        }


        foreach (Lobby lobby in lobbyList)
        {
            var instance = Instantiate(lobbyListingPrefab, container);
            LobbyListingUI ui = instance.GetComponent<LobbyListingUI>();
            Debug.Log(ui.ToString());
            ui.Initialize(lobby);
        }
    }
    /// <summary>
    /// Sanitizes input into valid C# classname
    /// ChatGPTied
    /// Its duplicated but its like in completely different assembly and I did not want to clean that up
    /// </summary>
    /// <param name="input"></param>
    /// <returns>Sanitized input</returns>
    /// <exception cref="ArgumentException"></exception>
    public static string Sanitize(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            throw new ArgumentException("Input cannot be null or empty.");
        }
        var sanitized = new StringBuilder();

        // Ensure the first character is a letter or underscore
        if (!char.IsLetter(input[0]) && input[0] != '_')
        {
            sanitized.Append('_');
        }

        foreach (var ch in input)
        {
            // Allow letters, digits, and underscores
            if (char.IsLetterOrDigit(ch) || ch == '_')
            {
                sanitized.Append(ch);
            }
            else
            {
                sanitized.Append('_');  // Replace invalid characters with underscores
            }
        }

        // Ensure it does not start with a digit (if it's not already handled)
        if (char.IsDigit(sanitized[0]))
        {
            sanitized.Insert(0, '_');
        }

        // Return sanitized string (e.g., "MyClassName123")
        return sanitized.ToString();
    }
}
