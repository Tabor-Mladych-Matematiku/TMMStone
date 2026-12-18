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
        GameManager game = GameManager.Instance;
        GameManager.P player = game.PlayerOnTurn;
        PlayerData ownPlayerData = game.GetPlayerData(player);
        for (int i = 0; i < ownPlayerData.hand.Count && !game.IsGameEnding; i++)
        {
            Card card = ownPlayerData.hand[i];
            if (card && game.IsCardPlayable(card, player))
            {
                if (!game.IsSimulation) Debug.Log("card mana:" + card.mana + " Player mana: " + ownPlayerData.mana);
                switch (card.cardType)
                {
                    case Card.CardType.Minion:
                        int freeIndex = game.GetRandomFreeMinionSlot(player);
                        if (freeIndex == -1)
                        {
                            if (!game.IsSimulation) Debug.Log("No free minion slot available.");
                            break;
                        }
                        if (card.Targetted)
                        {
                            GameManager.CharacterTargetIndex target = game.GetRandomTargetForCard(card, player);
                            if (!target.HasTarget)
                            {
                                if (!game.IsSimulation) Debug.LogWarning("AIPlayerEager found no valid target for: " + card.cardname);
                                break;
                            }

                            if (!game.IsSimulation) Debug.Log("AIPlayerEager playing targeted minion: " + card.cardname + " on target: " + target);
                            game.OnAIPlayMinion(i, freeIndex, target);
                        }
                        else
                        {
                            if (!game.IsSimulation) Debug.Log("AIPlayerEager playing minion: " + card.cardname);
                            game.OnAIPlayMinion(i, freeIndex, GameManager.CharacterTargetIndex.None);
                        }
                        i = 0;
                        break;
                    case Card.CardType.Spell:
                        if (!card.Targetted)
                        {
                            if (!game.IsSimulation) Debug.Log("AIPlayerEager playing untargeted spell: " + card.cardname);
                            game.OnAICastSpell(i);
                            i = 0;
                        }
                        else if (enableTargetedSpells)
                        {
                            GameManager.CharacterTargetIndex target = game.GetRandomTargetForCard(card, player);
                            if (target.HasTarget)
                            {
                                if (!game.IsSimulation) Debug.Log("AIPlayerEager playing targeted spell: " + card.cardname + " on target: " + target);
                                game.OnAICastSpell(i, target.Value);
                                i = 0;
                            }
                        }
                        break;
                    case Card.CardType.Field:
                        game.OnAIPlayField(i);
                        i = 0;
                        break;
                    default:
                        break;
                }
            }
            if (i == 0) ownPlayerData = game.GetPlayerData(player);//Reset if something happened to the hand or mana. It will reset extra time, but at least we stop it from reloading after every card.
        }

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
        if (!game.IsSimulation) Debug.Log("Ending turn.");
        game.ToggleTurnOffline();

    }
}
