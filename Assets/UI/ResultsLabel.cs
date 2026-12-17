using CardGame;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ResultsLabel : MonoBehaviour
{
    [SerializeField] private Button backButton;

    private const string Question = "Do you think your opponent was: ";
    private TextMeshProUGUI resultLabel;
    private TextMeshProUGUI questionLabel;
    private Button humanButton;
    private Button botButton;
    private string choice;
    private string answerStatus;
    private bool submitting;
    private bool submitted;

    private void Awake()
    {
        backButton.interactable = false;
        resultLabel = GetComponentInChildren<TextMeshProUGUI>();
        questionLabel = CreateLabel((RectTransform)transform.parent, "Opponent question", Question + "_______", 24);
        Place(questionLabel.rectTransform, 0.08f, 0.92f, 48, 44);
        humanButton = CreateChoice("Human", "human", 0.22f, 0.48f);
        botButton = CreateChoice("Bot", "bot", 0.52f, 0.78f);
    }

    private IEnumerator Start()
    {
        while (PlaytestResultReporter.Saving)
        {
            Refresh();
            yield return new WaitForSecondsRealtime(0.25f);
        }
        Refresh();
    }

    private void Choose(string answer)
    {
        if (submitting || submitted) return;

        choice = answer;
        string matchId = PlaytestResultReporter.CompletedMatchId;
        if (matchId == null)
        {
            submitted = true;
            Refresh();
        }
        else
        {
            StartCoroutine(SaveGuess(matchId, answer));
        }
    }

    private IEnumerator SaveGuess(string matchId, string answer)
    {
        if (!PlaytestApi.SignedIn)
        {
            answerStatus = "Your session expired. Your answer could not be saved.";
            Refresh();
            yield break;
        }

        submitting = true;
        answerStatus = "Saving your answer...";
        Refresh();

        PlaytestApi.Response response = null;
        var guess = new PlaytestApi.GuessRequest { match = matchId, choice = answer };
        yield return PlaytestApi.Post("guess", guess, result => response = result);

        submitting = false;
        submitted = response.Success && (response.choice == "human" || response.choice == "bot");
        if (submitted)
        {
            choice = response.choice;
            answerStatus = null;
        }
        else if (response.StatusCode == 401)
        {
            PlaytestApi.ClearSession();
            answerStatus = "Your session expired. Your answer could not be saved.";
        }
        else
        {
            answerStatus = "Could not save your answer. Select a choice to retry.";
        }
        Refresh();
    }

    private void Refresh()
    {
        string displayChoice = choice == null ? "_______" : choice == "human" ? "Human" : "Bot";
        questionLabel.text = Question + displayChoice;
        string feedback = answerStatus ?? PlaytestResultReporter.Status;
        resultLabel.text = string.IsNullOrEmpty(feedback) ? MatchResults.result : MatchResults.result + "\n" + feedback;
        humanButton.interactable = botButton.interactable = !submitting && !submitted;

        bool couldLeave = backButton.interactable;
        backButton.interactable = choice != null && !submitting && !PlaytestResultReporter.Saving;
        if (backButton.interactable && !couldLeave) backButton.Select();
    }

    private Button CreateChoice(string title, string answer, float left, float right)
    {
        var button = new GameObject(title, typeof(RectTransform), typeof(Image), typeof(Button))
            .GetComponent<Button>();
        var rect = (RectTransform)button.transform;
        rect.SetParent(transform.parent, false);
        Place(rect, left, right, -10, 48);

        var image = button.GetComponent<Image>();
        image.sprite = ((Image)backButton.targetGraphic).sprite;
        button.targetGraphic = image;
        button.onClick.AddListener(() => Choose(answer));

        var label = CreateLabel(rect, "Label", title, 24);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.anchoredPosition = Vector2.zero;
        label.rectTransform.sizeDelta = new Vector2(-12, 0);
        return button;
    }

    private TextMeshProUGUI CreateLabel(RectTransform parent, string name, string text, float maxSize)
    {
        var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI))
            .GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent, false);
        label.font = resultLabel.font;
        label.color = resultLabel.color;
        label.alignment = TextAlignmentOptions.Center;
        label.enableAutoSizing = true;
        label.fontSizeMin = 14;
        label.fontSizeMax = maxSize;
        label.raycastTarget = false;
        label.text = text;
        return label;
    }

    private static void Place(RectTransform rect, float left, float right, float y, float height)
    {
        rect.anchorMin = new Vector2(left, 0.5f);
        rect.anchorMax = new Vector2(right, 0.5f);
        rect.anchoredPosition = new Vector2(0, y);
        rect.sizeDelta = new Vector2(0, height);
    }
}
