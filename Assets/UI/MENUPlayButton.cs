using System.Collections.Generic;
using CardGame;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class MENUPlayButton : MonoBehaviour
{
    [SerializeField] private TMP_Dropdown ownDeckDropdown;
    [SerializeField] private TMP_Dropdown opponentDeckDropdown;
    [SerializeField] private RectTransform opponentAISelector;
    private TMP_Dropdown opponentAIDropdown;
    private string[] evaluatorProfiles;

    private void Start()
    {
        if (IsPlaytestResults())
            GetComponentInChildren<TMP_Text>().text = "Back to playtest";

        if (ownDeckDropdown == null || opponentDeckDropdown == null) return;
        var deckNames = DeckStorage.GetDeckNames();
        ownDeckDropdown.ClearOptions();
        ownDeckDropdown.AddOptions(deckNames);
        opponentDeckDropdown.ClearOptions();
        opponentDeckDropdown.AddOptions(deckNames);

        if (opponentAISelector != null)
        {
            evaluatorProfiles = GameStateEvaluator.GetProfileNames();
            opponentAIDropdown = Instantiate(opponentDeckDropdown, opponentAISelector, false);
            opponentAIDropdown.name = "Opponent AI Dropdown";
            RectTransform rect = (RectTransform)opponentAIDropdown.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var options = new List<string> { "Eager" };
            options.AddRange(evaluatorProfiles);
            opponentAIDropdown.ClearOptions();
            opponentAIDropdown.AddOptions(options);
        }
    }

    public void SwitchToGame()
    {
        if (ownDeckDropdown == null || opponentDeckDropdown == null ||
            ownDeckDropdown.options.Count == 0 || opponentDeckDropdown.options.Count == 0)
        {
            Debug.LogError("Select both decks before starting an AI game.");
            return;
        }

        MatchDeckSelection.OwnDeckData = DeckStorage.Read(ownDeckDropdown.options[ownDeckDropdown.value].text);
        MatchDeckSelection.OpponentDeckData = DeckStorage.Read(opponentDeckDropdown.options[opponentDeckDropdown.value].text);
        int aiOption = opponentAIDropdown != null ? opponentAIDropdown.value : 0;
        MatchDeckSelection.OfflineOpponent = aiOption > 0
            ? (typeof(AIPlayerGreedy), evaluatorProfiles[aiOption - 1]) : null;
        MatchDeckSelection.PlayOffline = true;
        SceneManager.LoadScene("GameScene");
    }

    public void SwitchToLobby()
    {
        MatchDeckSelection.PlayOffline = false;
        MatchDeckSelection.OwnDeckData = null;
        MatchDeckSelection.OpponentDeckData = null;
        MatchDeckSelection.OfflineOpponent = null;
        SceneManager.LoadScene("LobbyScene");
    }

    public void SwitchToMenu()
    {
        if (IsPlaytestResults())
        {
            if (!PlaytestResultReporter.Saving)
            {
                PlaytestResultReporter.ClearResult();
                SceneManager.LoadScene("PlaytestEntry");
            }
            return;
        }
        SceneManager.LoadScene("MenuScene");
    }

    private static bool IsPlaytestResults() =>
        SceneManager.GetActiveScene().name == "ResultsScene" &&
        PlaytestResultReporter.CompletedMatchId != null;

    public void SwitchToAIMenu()
    {
        SceneManager.LoadScene("AIMenuScene");
    }

    public void SwitchToDeckBuilder()
    {
        SceneManager.LoadScene("DeckBuilderScene");
    }
}
