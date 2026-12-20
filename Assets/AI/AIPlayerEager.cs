using System.Collections.Generic;
using System.Linq;
using CardGame;
using UnityEngine;
using UnityEngine.Serialization;

public class AIPlayerEager : AIPlayerBase
{
    [SerializeField, FormerlySerializedAs("enableTargetedSpellsAndAttacks")]
    private bool enableTargetedSpells;

    public override IEnumerable<GameManager.PlayerAction> GetTurnActions(GameManager game)
    {
        GameManager.P player = game.PlayerOnTurn;
        PlayerData ownPlayerData = game.GetPlayerData(player);
        for (int i = 0; i < ownPlayerData.hand.Count && !game.IsGameEnding; i++)
        {
            Card card = ownPlayerData.hand[i];
            if (card == null || !game.IsCardPlayable(card, player)) continue;
            if (!TryChoosePlay(game, player, card, i, out GameManager.PlayerAction play)) continue;

            yield return play;
            ownPlayerData = game.GetPlayerData(player);
            i = 0;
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

                yield return GameManager.PlayerAction.AttackAction(source.index % GameManager.maxMinionSlots, target.Value);
            }
        }
    }

    private bool TryChoosePlay(GameManager game, GameManager.P player, Card card, int index,
        out GameManager.PlayerAction action)
    {
        action = default;
        int slot = -1;
        switch (card.cardType)
        {
            case Card.CardType.Minion:
                slot = game.GetRandomFreeMinionSlot(player);
                if (slot < 0) return false;
                break;
            case Card.CardType.Spell:
                if (card.Targetted && !enableTargetedSpells) return false;
                break;
            case Card.CardType.Field:
                break;
            default:
                return false;
        }

        GameManager.CharacterTargetIndex target = GameManager.CharacterTargetIndex.None;
        if (card.Targetted && card.cardType != Card.CardType.Field)
        {
            target = game.GetRandomTargetForCard(card, player);
            if (!target.HasTarget) return false;
        }

        action = GameManager.PlayerAction.PlayCardAction(index, target.Value, slot);
        return true;
    }
}
