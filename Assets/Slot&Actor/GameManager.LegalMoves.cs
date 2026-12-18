using System;
using System.Collections.Generic;
using System.Linq;

namespace CardGame
{
    public partial class GameManager
    {
        public IEnumerable<GameMove> GetLegalMoves()
        {
            if (gameEnding) yield break;

            P player = PlayerOnTurn;
            yield return GameMove.EndTurn;
            CardSlot[] hand = HandSlots[player];
            for (int index = 0; index < hand.Length; index++)
            {
                Card card = hand[index].GetCard();
                if (card == null || card.cardType == Card.CardType.Ability || !IsCardPlayable(card, player)) continue;

                IEnumerable<int> slots = card.cardType == Card.CardType.Minion
                    ? Enumerable.Range(0, maxMinionSlots).Where(i => !minionSlots[player][i].Occupied)
                    : new[] { -1 };
                DamageableActor[] targets = card.Targetted
                    ? AllCharacters.Where(target => card.IsTargetValid(target)).ToArray()
                    : new DamageableActor[] { null };
                CardScriptBase[] scripts = card.GetComponents<CardScriptBase>();

                foreach (int slot in slots)
                foreach (DamageableActor target in targets)
                {
                    int targetIndex = target == null ? CharacterTargetIndex.NoTargetValue
                        : EncodeCharacterTarget(player, target.GetComponentInParent<CardSlot>()).Value;
                    foreach (int[] choices in GetPlayChoices(card, scripts, index, slot, target, targetIndex, Array.Empty<int[]>()))
                        yield return new GameMove(PlayerAction.PlayCardAction(index, targetIndex, slot, choices));
                }
            }

            DamageableActor[] enemies = GetAllCharactersOwnedBy(player.Other()).ToArray();
            foreach (Minion attacker in GetAllMinionsOwnedBy(player))
            {
                if (!attacker.Alive() || !attacker.CanAttack || attacker.Frozen || attacker.Attack <= 0) continue;

                int slot = attacker.GetComponentInParent<CardSlot>().index % maxMinionSlots;
                foreach (DamageableActor target in enemies)
                {
                    if (!attacker.IsTargetValid(target)) continue;
                    int targetIndex = EncodeCharacterTarget(player, target.GetComponentInParent<CardSlot>()).Value;
                    yield return new GameMove(PlayerAction.AttackAction(slot, targetIndex));
                }
            }
        }

        private static IEnumerable<int[]> GetPlayChoices(Card card, CardScriptBase[] scripts, int hand, int slot,
            TableActor target, int targetIndex, IReadOnlyList<int[]> chosen)
        {
            CardPlayContext context = new(card, hand, slot, enumerateChoices: true);
            context.AddInitialTarget(target, targetIndex);
            foreach (int[] group in chosen) context.AddChoices(group);

            if (scripts.All(script => script.OnBeforePlayed(context)))
            {
                int[] choices = context.ChoiceGroups.SelectMany(group => group).ToArray();
                if (choices.Length <= PlayerAction.MaxChoices) yield return choices;
                yield break;
            }

            CardChoiceRequest request = context.PendingChoice;
            if (request == null) yield break;

            int count = Math.Min(request.RequiredSelections, request.Options.Count);
            int[] options = request.Options.Select(option => option.Value).Distinct().ToArray();
            if (count + context.ChoiceGroups.Sum(group => group.Length) > PlayerAction.MaxChoices) yield break;

            foreach (int[] selection in SelectChoices(options, new int[count], 0))
            {
                int[][] groups = context.ChoiceGroups.Append(selection).ToArray();
                foreach (int[] choices in GetPlayChoices(card, scripts, hand, slot, target, targetIndex, groups))
                    yield return choices;
            }
        }

        private static IEnumerable<int[]> SelectChoices(int[] options, int[] selected, int index)
        {
            if (index == selected.Length)
            {
                yield return (int[])selected.Clone();
                yield break;
            }

            foreach (int option in options)
            {
                if (Array.IndexOf(selected, option, 0, index) >= 0) continue;
                selected[index] = option;
                foreach (int[] choices in SelectChoices(options, selected, index + 1)) yield return choices;
            }
        }
    }
}
