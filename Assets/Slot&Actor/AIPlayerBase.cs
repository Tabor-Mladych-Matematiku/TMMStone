using CardGame;
using UnityEngine;

public class AIPlayerBase : MonoBehaviour
{
    public virtual void OnTurnStart()
    {
        if (GameManager.Instance?.IsSimulation != true)
            Debug.Log("AIPlayerBase.OnTurnStart");
    }
}
