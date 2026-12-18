using System;
using System.Collections.Generic;

namespace CardGame
{
    public sealed class GameState
    {
        public readonly struct HandCard
        {
            public readonly int Slot, CardId, ManaCost;

            internal HandCard(int slot, int cardId, int manaCost)
            {
                Slot = slot;
                CardId = cardId;
                ManaCost = manaCost;
            }
        }

        public readonly struct MinionState
        {
            public readonly GameManager.P Owner;
            public readonly int Slot, CardId, Health, Attack;
            public readonly bool CanAttack, Frozen, Shielded;

            internal MinionState(Minion minion, int slot)
            {
                Owner = minion.Owner;
                Slot = slot;
                CardId = minion.CardID;
                Health = minion.Health;
                Attack = minion.Attack;
                CanAttack = minion.CanAttack && !minion.Frozen;
                Frozen = minion.Frozen;
                Shielded = minion.Shielded;
            }
        }

        public readonly struct BoardCard
        {
            public readonly GameManager.P Owner;
            public readonly int Slot;
            public readonly int? CardId;

            internal BoardCard(GameManager.P owner, int slot, int? cardId)
            {
                Owner = owner;
                Slot = slot;
                CardId = cardId;
            }
        }

        public GameManager.P Player { get; }
        public GameManager.P PlayerOnTurn { get; }
        public int OwnHealth { get; }
        public int OpponentHealth { get; }
        public int Mana { get; }
        public int OpponentHandSize { get; }
        public IReadOnlyList<HandCard> Hand { get; }
        public IReadOnlyList<MinionState> Minions { get; }
        public IReadOnlyList<BoardCard> Effects { get; }
        public BoardCard? Field { get; }

        internal GameState(GameManager.P player, GameManager.P playerOnTurn, int ownHealth, int opponentHealth,
            int mana, int opponentHandSize, HandCard[] hand, MinionState[] minions, BoardCard[] effects, BoardCard? field)
        {
            Player = player;
            PlayerOnTurn = playerOnTurn;
            OwnHealth = ownHealth;
            OpponentHealth = opponentHealth;
            Mana = mana;
            OpponentHandSize = opponentHandSize;
            Hand = Array.AsReadOnly(hand);
            Minions = Array.AsReadOnly(minions);
            Effects = Array.AsReadOnly(effects);
            Field = field;
        }
    }

    public static class GameStateEvaluator
    {
        /// <summary>A higher score is better for the player whose perspective the state uses.</summary>
        public static double Evaluate(GameState state)
        {
            if (state.OwnHealth <= 0) return state.OpponentHealth <= 0 ? 0 : double.NegativeInfinity;
            if (state.OpponentHealth <= 0) return double.PositiveInfinity;

            double score = (double)state.OwnHealth - state.OpponentHealth;
            foreach (GameState.MinionState minion in state.Minions)
            {
                double value = (double)minion.Health + minion.Attack;
                score += minion.Owner == state.Player ? value : -value;
            }
            return score;
        }
    }

    public readonly struct GameMove
    {
        public GameManager.PlayerAction? Action { get; }
        public static GameMove EndTurn => default;

        public GameMove(GameManager.PlayerAction action) => Action = action;
    }
}
