using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class PlaytestEntry : MonoBehaviour
{
    [Tooltip("Absolute URL of the auth API index.php. Leave blank for same-origin WebGL hosting.")]
    [SerializeField] private string authEndpoint;

    [Tooltip("One label per wedge. Add labels in pairs. An odd list gets one blank wedge, and the wheel stops on the first entry.")]
    [SerializeField] private List<string> wheelEntries = new List<string> { "TMMStone", "Playtest" };

    private static readonly Color32 Background = new Color32(17, 26, 36, 255);
    private static readonly Color32 Panel = new Color32(32, 46, 60, 255);
    private static readonly Color32 Primary = new Color32(237, 193, 108, 255);
    private static readonly Color32 TextColor = new Color32(245, 241, 229, 255);
    private static readonly Color32 Muted = new Color32(182, 198, 208, 255);

    private RectTransform form;
    private TMP_InputField email;
    private TMP_InputField password;
    private TextMeshProUGUI heading;
    private TextMeshProUGUI status;
    private TextMeshProUGUI submitLabel;
    private TextMeshProUGUI modeLabel;
    private Button submit;
    private Button mode;
    private Button play;
    private TextMeshProUGUI playLabel;
    private RectTransform waitingDisplay;
    private PlaytestWheel wheel;
    private TextMeshProUGUI waitTimer;
    private Uri endpoint;
    private bool registering;
    private bool busy;
    private bool searching;
    private bool cancelSearch;
    private bool waitingForMatch;
    private double searchStarted;
    private int displayedWaitSeconds;

    [Serializable]
    private sealed class Credentials
    {
        public string email;
        public string password;
    }

    private void Awake()
    {
        endpoint = ResolveEndpoint();
        PlaytestApi.Configure(endpoint);

        var camera = new GameObject("UI Camera").AddComponent<Camera>();
        camera.transform.SetParent(transform, false);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Background;
        camera.cullingMask = 0;

        var ui = new GameObject("Playtest UI", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        ui.transform.SetParent(transform, false);
        ui.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = ui.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        scaler.referenceResolution = new Vector2(480, 540);

        var events = new GameObject("Event System", typeof(EventSystem), typeof(StandaloneInputModule));
        events.transform.SetParent(transform, false);

        RectTransform backdrop = Rect("Background", ui.transform, Vector2.zero, Vector2.zero);
        Stretch(backdrop, 0, 0);
        Paint(backdrop, Background);
        form = Rect("Account form", backdrop, Vector2.zero, new Vector2(418, 390));
        Paint(form, Panel);

        var title = Label(Rect("Title", form, new Vector2(0, 153), new Vector2(350, 44)),
            "TMMStone Playtest", 32, Primary);
        title.fontStyle = FontStyles.Bold;
        heading = Label(Rect("Form heading", form, new Vector2(0, 108), new Vector2(350, 30)),
            "Log in", 22, TextColor);

        email = Field("Email", 51, false);
        password = Field("Password", -13, true);
        password.onSubmit.AddListener(_ => Submit());
        submit = BuildButton("Submit", form, -77, Primary, Background, Submit, out submitLabel);
        mode = BuildButton("Switch form", form, -134, Background, TextColor, FlipMode, out modeLabel);
        play = BuildButton("Play", backdrop, 0, Primary, Background, OnPlayPressed, out playLabel);
        SetSignedIn(PlaytestApi.SignedIn);

        waitingDisplay = Rect("Waiting display", backdrop, Vector2.zero, Vector2.zero);
        wheel = Rect("Matchmaking wheel", waitingDisplay, Vector2.zero, new Vector2(300, 300))
            .gameObject.AddComponent<PlaytestWheel>();
        wheel.Build(wheelEntries);

        RectTransform pointer = Rect("Wheel pointer", waitingDisplay, new Vector2(0, 153), new Vector2(22, 22));
        pointer.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Paint(pointer, Primary).raycastTarget = false;
        waitTimer = Label(Rect("Elapsed wait", waitingDisplay, new Vector2(0, 188), new Vector2(350, 28)),
            "", 19, Primary);
        waitingDisplay.gameObject.SetActive(false);

        status = Label(Rect("Status", backdrop, new Vector2(0, -224), new Vector2(410, 48)),
            "", 17, TextColor);
        status.enableWordWrapping = true;
        UpdateMode();
        if (endpoint == null)
            status.text = "Set the playtest API URL on this scene.";
    }

    private Uri ResolveEndpoint()
    {
        string url = authEndpoint?.Trim();
        if (string.IsNullOrEmpty(url) &&
            Uri.TryCreate(Application.absoluteURL, UriKind.Absolute, out Uri page) &&
            (page.Scheme == Uri.UriSchemeHttps || page.Scheme == Uri.UriSchemeHttp))
        {
            url = new Uri(page, "/tmmstone-auth/index.php").AbsoluteUri;
        }

        if (Uri.TryCreate(url, UriKind.Absolute, out Uri api) &&
            (api.Scheme == Uri.UriSchemeHttps || (api.Scheme == Uri.UriSchemeHttp && api.IsLoopback)) &&
            api.UserInfo.Length == 0 && api.Query.Length == 0 && api.Fragment.Length == 0)
        {
            return api;
        }

        return null;
    }

    private void FlipMode()
    {
        registering = !registering;
        password.text = "";
        status.text = "";
        UpdateMode();
    }

    private void UpdateMode()
    {
        heading.text = registering ? "Register" : "Log in";
        submitLabel.text = registering ? "Create account" : "Log in";
        modeLabel.text = registering ? "Back to log in" : "Register";
    }

    private void Submit()
    {
        if (busy) return;
        if (endpoint == null)
        {
            status.text = "Set the playtest API URL on this scene.";
            return;
        }

        string address = email.text.Trim();
        if (address.Length == 0)
        {
            status.text = "Enter your email.";
            return;
        }

        var credentials = new Credentials { email = address, password = password.text };
        password.text = "";
        StartCoroutine(Authenticate(credentials));
    }

    private IEnumerator Authenticate(Credentials credentials)
    {
        busy = true;
        email.interactable = password.interactable = submit.interactable = mode.interactable = false;
        status.text = registering ? "Creating account..." : "Logging in...";

        PlaytestApi.Response result = null;
        yield return PlaytestApi.Post(registering ? "register" : "login", credentials, response => result = response);
        if (result.Success && !string.IsNullOrEmpty(result.token) && !string.IsNullOrEmpty(result.account))
        {
            PlaytestApi.SetSession(result);
            SetSignedIn(true);
            status.text = "";
        }
        else
        {
            status.text = result.Success
                ? "The playtest service needs the matchmaking update."
                : result.error ?? "Could not reach the playtest service. Try again.";
        }

        email.interactable = password.interactable = submit.interactable = mode.interactable = true;
        busy = false;
    }

    private void SetSignedIn(bool signedIn)
    {
        form.gameObject.SetActive(!signedIn);
        play.gameObject.SetActive(signedIn);
    }

    private void OnPlayPressed()
    {
        if (searching)
        {
            cancelSearch = true;
            waitingForMatch = false;
            UpdateWaitTimer();
            status.text = "Cancelling search...";
            play.interactable = false;
            return;
        }

        searching = true;
        cancelSearch = false;
        waitingForMatch = true;
        searchStarted = Time.realtimeSinceStartupAsDouble;
        displayedWaitSeconds = -1;
        UpdateWaitTimer();
        wheel.ResetSpin();
        waitingDisplay.gameObject.SetActive(true);
        ((RectTransform)play.transform).anchoredPosition = new Vector2(0, -196);
        status.rectTransform.anchoredPosition = new Vector2(0, 225);
        playLabel.text = "Cancel";
        status.text = "Looking for another player...";
        StartCoroutine(PlaytestMatchmaking.Search(() => cancelSearch, ShowMatchFound, SearchEnded));
    }

    private void Update()
    {
        if (!waitingForMatch) return;

        UpdateWaitTimer();
        wheel.Spin(Time.unscaledDeltaTime);
    }

    private void UpdateWaitTimer()
    {
        int seconds = (int)(Time.realtimeSinceStartupAsDouble - searchStarted);
        if (seconds == displayedWaitSeconds) return;

        displayedWaitSeconds = seconds;
        waitTimer.text = $"Wait time {seconds / 60:00}:{seconds % 60:00}";
    }

    private IEnumerator ShowMatchFound()
    {
        waitingForMatch = false;
        UpdateWaitTimer();
        play.gameObject.SetActive(false);
        status.text = "Opponent found";
        yield return wheel.StopOnFirst();
        status.text = "Starting match...";
    }

    private void SearchEnded(string message, bool expired)
    {
        searching = false;
        waitingForMatch = false;
        waitingDisplay.gameObject.SetActive(false);
        ((RectTransform)play.transform).anchoredPosition = Vector2.zero;
        status.rectTransform.anchoredPosition = new Vector2(0, -224);
        status.text = message;
        playLabel.text = "Play";
        play.interactable = true;
        if (!expired)
        {
            play.gameObject.SetActive(true);
            return;
        }

        PlaytestApi.ClearSession();
        registering = false;
        UpdateMode();
        SetSignedIn(false);
    }

    private TMP_InputField Field(string name, float y, bool secret)
    {
        RectTransform rect = Rect(name, form, new Vector2(0, y), new Vector2(350, 50));
        Image background = Paint(rect, Background);
        var field = rect.gameObject.AddComponent<TMP_InputField>();
        field.targetGraphic = background;

        RectTransform viewport = Rect("Text Area", rect, Vector2.zero, Vector2.zero);
        Stretch(viewport, 14, 4);
        viewport.gameObject.AddComponent<RectMask2D>();
        field.textViewport = viewport;

        RectTransform textRect = Rect("Text", viewport, Vector2.zero, Vector2.zero);
        Stretch(textRect, 0, 0);
        field.textComponent = Label(textRect, "", 19, TextColor, TextAlignmentOptions.MidlineLeft);

        RectTransform hintRect = Rect("Placeholder", viewport, Vector2.zero, Vector2.zero);
        Stretch(hintRect, 0, 0);
        field.placeholder = Label(hintRect, name, 19, Muted, TextAlignmentOptions.MidlineLeft);
        field.contentType = secret ? TMP_InputField.ContentType.Password : TMP_InputField.ContentType.Standard;
        if (!secret) field.keyboardType = TouchScreenKeyboardType.EmailAddress;
        field.characterLimit = secret ? 0 : 254;
        field.richText = false;
        return field;
    }

    private static Button BuildButton(string name, Transform parent, float y, Color fill, Color ink,
        UnityEngine.Events.UnityAction action, out TextMeshProUGUI label)
    {
        RectTransform rect = Rect(name, parent, new Vector2(0, y), new Vector2(350, 46));
        Image image = Paint(rect, fill);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(action);
        RectTransform labelRect = Rect("Label", rect, Vector2.zero, Vector2.zero);
        Stretch(labelRect, 0, 0);
        label = Label(labelRect, name, 19, ink);
        return button;
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static void Stretch(RectTransform rect, float horizontal, float vertical)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(horizontal, vertical);
        rect.offsetMax = new Vector2(-horizontal, -vertical);
    }

    private static Image Paint(RectTransform rect, Color color)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    private static TextMeshProUGUI Label(RectTransform rect, string text, float size, Color color,
        TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.alignment = alignment;
        label.richText = false;
        label.enableWordWrapping = false;
        label.raycastTarget = false;
        return label;
    }
}
