using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class MENUPlayButton : MonoBehaviour
{
    [SerializeField] private TMP_Dropdown ownDeckDropdown;
    [SerializeField] private TMP_Dropdown opponentDeckDropdown;

    private void Start()
    {
        if (ownDeckDropdown == null || opponentDeckDropdown == null) return;
        var deckNames = DeckStorage.GetDeckNames();
        ownDeckDropdown.ClearOptions();
        ownDeckDropdown.AddOptions(deckNames);
        opponentDeckDropdown.ClearOptions();
        opponentDeckDropdown.AddOptions(deckNames);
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
        MatchDeckSelection.PlayOffline = true;
        SceneManager.LoadScene("GameScene");
    }

    public void SwitchToLobby()
    {
        MatchDeckSelection.PlayOffline = false;
        MatchDeckSelection.OwnDeckData = null;
        MatchDeckSelection.OpponentDeckData = null;
        SceneManager.LoadScene("LobbyScene");
    }

    public void SwitchToMenu()
    {
        SceneManager.LoadScene("MenuScene");
    }

    public void SwitchToAIMenu()
    {
        SceneManager.LoadScene("AIMenuScene");
    }

    public void SwitchToDeckBuilder()
    {
        SceneManager.LoadScene("DeckBuilderScene");
    }
}
