using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AIPlayerBase : MonoBehaviour
{
    public virtual void OnTurnStart()
    {
        if (CardGame.GameManager.Instance?.IsSimulation != true)
            Debug.Log("AIPlayerBase.OnTurnStart");
    }
}
