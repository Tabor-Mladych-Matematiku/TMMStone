using UnityEngine;
using UnityEngine.SceneManagement;

public class MENUPlayButton : MonoBehaviour
{
    public void SwitchToGame()
    {
        SceneManager.LoadScene("GameScene");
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
