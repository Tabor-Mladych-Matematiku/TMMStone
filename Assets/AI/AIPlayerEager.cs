using CardGame;
using System.Linq;
using UnityEngine;
using UnityEngine.Serialization;

public class AIPlayerEager : AIPlayerBase
{
    [SerializeField, FormerlySerializedAs("enableTargetedSpellsAndAttacks")]
    private bool enableTargetedSpells = false;

    public override void OnTurnStart()
    {
        base.OnTurnStart();
        PlayerData ownPlayerData = GameManager.Instance.GetPlayerData(GameManager.Instance.PlayerOnTurn);
        for (int i = 0; i < ownPlayerData.hand.Count; i++)
        {
            Card card = ownPlayerData.hand[i];
            if (card && GameManager.Instance.IsCardPlayable(card, GameManager.Instance.PlayerOnTurn))
            {
                Debug.Log("card mana:" + card.mana + " Player mana: " + ownPlayerData.mana);
                switch (card.cardType)
                {
                    case Card.CardType.Minion:
                        int freeIndex = GameManager.Instance.GetRandomFreeMinionSlot(GameManager.Instance.PlayerOnTurn);
                        if (freeIndex == -1)
                        {
                            Debug.Log("No free minion slot available.");
                            break;
                        }
                        if (card.Targetted)
                        {
                            GameManager.CharacterTargetIndex target = GameManager.Instance.GetRandomTargetForCard(card, GameManager.Instance.PlayerOnTurn);
                            if (!target.HasTarget)
                            {
                                Debug.LogWarning("AIPlayerEager found no valid target for: " + card.cardname);
                                break;
                            }

                            Debug.Log("AIPlayerEager playing targeted minion: " + card.cardname + " on target: " + target);
                            GameManager.Instance.OnAIPlayMinion(i, freeIndex, target);
                        }
                        else
                        {
                            Debug.Log("AIPlayerEager playing minion: " + card.cardname);
                            GameManager.Instance.OnAIPlayMinion(i, freeIndex, GameManager.CharacterTargetIndex.None);
                        }
                        i = 0;
                        break;
                    case Card.CardType.Spell:
                        if (!card.Targetted)
                        {
                            Debug.Log("AIPlayerEager playing untargeted spell: " + card.cardname);
                            GameManager.Instance.OnAICastSpell(i);
                            i = 0;
                        }
                        else if (enableTargetedSpells)
                        {
                            GameManager.CharacterTargetIndex target = GameManager.Instance.GetRandomTargetForCard(card, GameManager.Instance.PlayerOnTurn);
                            if (target.HasTarget)
                            {
                                Debug.Log("AIPlayerEager playing targeted spell: " + card.cardname + " on target: " + target);
                                GameManager.Instance.OnAICastSpell(i, target.Value);
                                i = 0;
                            }
                        }
                        break;
                    case Card.CardType.Field:
                        GameManager.Instance.OnAIPlayField(i);
                        i = 0;
                        break;
                    default:
                        break;
                }
            }
            if (i == 0) ownPlayerData = GameManager.Instance.GetPlayerData(GameManager.Instance.PlayerOnTurn);//Reset if something happened to the hand or mana. It will reset extra time, but at least we stop it from reloading after every card.
        }

        GameManager game = GameManager.Instance;
        GameManager.P player = game.PlayerOnTurn;
        foreach (Minion attacker in game.GetAllMinionsOwnedBy(player).ToArray())
        {
            if (attacker == null) continue;

            for (int attempts = attacker.AttackCount; attempts > 0 && !game.IsGameEnding; attempts--)
            {
                if (attacker == null || !attacker.Alive() || !attacker.CanAttack || attacker.Attack <= 0) break;

                CardSlot source = attacker.GetComponentInParent<CardSlot>();
                if (source == null || source.Owner != player) break;

                GameManager.CharacterTargetIndex target = game.GetFirstMinionAttackTarget(attacker);
                if (!target.HasTarget) break;

                game.OnAIMinionAttack(source.index % GameManager.maxMinionSlots, target.Value);
            }
        }

        if (game.IsGameEnding) return;
        Debug.Log("Ending turn.");
        game.ToggleTurnOffline();

    }
}
