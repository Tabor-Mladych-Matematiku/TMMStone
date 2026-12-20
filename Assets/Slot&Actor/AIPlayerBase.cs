using System.Collections.Generic;
using CardGame;
using UnityEngine;

public class AIPlayerBase : MonoBehaviour
{
    public virtual void OnTurnStart()
    {
        GameManager game = GameManager.Instance;
        foreach (GameManager.PlayerAction action in GetTurnActions(game))
        {
            game.OnAITakeAction(action);
            if (game.IsGameEnding) return;
        }

        if (!game.IsGameEnding) game.ToggleTurnOffline();
    }

    // The caller resolves each action before requesting the next decision.
    public virtual IEnumerable<GameManager.PlayerAction> GetTurnActions(GameManager game)
    {
        yield break;
    }
}
