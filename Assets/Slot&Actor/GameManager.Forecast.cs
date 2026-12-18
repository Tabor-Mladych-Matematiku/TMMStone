using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CardGame
{
    public partial class GameManager
    {
        private static GameManager liveInstance;
        private static GameManager forecastInstance;
        internal bool IsForecast { get; private set; }
        private MatchReplay replay;
        private List<GameObject> forecastPieces;
        private List<GameObject> forecastDestructions;

        private sealed class MatchReplay
        {
            public readonly int[] OwnDeck, OpponentDeck;
            public readonly P Starter;
            public readonly int Frame = Time.frameCount;
            public readonly Random.State RandomState = Random.state;
            public readonly List<ReplayCommand> Commands = new();

            public MatchReplay(int[] ownDeck, int[] opponentDeck, P starter)
            {
                OwnDeck = (int[])ownDeck.Clone();
                OpponentDeck = (int[])opponentDeck.Clone();
                Starter = starter;
            }
        }

        private readonly struct ReplayCommand
        {
            public readonly P Player;
            public readonly PlayerAction? Action;
            public readonly int Frame;
            public readonly Random.State RandomState;

            public ReplayCommand(P player, PlayerAction? action)
            {
                Player = player;
                Action = action;
                Frame = Time.frameCount;
                RandomState = Random.state;
            }
        }

        private void StartReplayableGame(int[] ownDeck, int[] opponentDeck)
        {
            replay = new MatchReplay(ownDeck, opponentDeck, PlayerOnTurn);
            LoadOpeningBoard(ownDeck, opponentDeck);
        }

        private void LoadOpeningBoard(int[] ownDeck, int[] opponentDeck)
        {
            LoadDeck(decks[P.P1], ownDeck);
            LoadDeck(decks[P.P2], opponentDeck);
            InitializeHeroHealth();
            DealOpeningHands();
            if (!gameEnding) StartTurn();
        }

        public GameState CaptureState(P player)
        {
            P opponent = player.Other();
            GameState.HandCard[] hand = GetCardsInHandOwnedBy(player).Select(card =>
                new GameState.HandCard(card.GetComponentInParent<CardSlot>().index % maxHandSlots,
                    card.ID, GetManaCost(card))).ToArray();
            GameState.MinionState[] minions = AllMinions.Where(minion => minion.Alive()).Select(minion =>
                new GameState.MinionState(minion, minion.GetComponentInParent<CardSlot>().index % maxMinionSlots)).ToArray();
            GameState.BoardCard[] effects = AllEffects.Select(effect =>
                new GameState.BoardCard(effect.Owner, effect.GetComponentInParent<CardSlot>().index % maxEffSlots,
                    effect.isExperiment && effect.Owner != player ? (int?)null : effect.CardID)).ToArray();
            Field field = FieldSlot.GetField();
            return new GameState(player, PlayerOnTurn, HPCounters[player].Health, HPCounters[opponent].Health,
                ManaCounters[player].Mana, GetCardsInHandOwnedBy(opponent).Count(), hand, minions, effects,
                field == null ? null : new GameState.BoardCard(field.Owner, FieldSlot.index, field.Original.ID));
        }

        /// <summary>Resolves one legal move on an independent copy of the current offline game.</summary>
        public GameState SimulateMove(GameMove move)
        {
            if (replay == null || forecastInstance != null || gameEnding)
                throw new InvalidOperationException("Move simulation requires an active offline game.");

            P actingPlayer = PlayerOnTurn;
            Random.State currentRandom = Random.state;
            try
            {
                GameManager forecast = CreateSimulationBoard(CardDatabase, CardPrefab,
                    SimulationMinionPrefab, SimulationFieldPrefab, SimulationEffectPrefab, forecast: true);
                forecast.forecastPieces = new List<GameObject>();
                forecast.forecastDestructions = new List<GameObject>();
                forecast.seed = seed;
                forecast.MaxHealths = new Dictionary<P, int>(MaxHealths);
                forecast.OnTurn = replay.Starter == P.P1;
                Random.state = replay.RandomState;
                forecast.LoadOpeningBoard(replay.OwnDeck, replay.OpponentDeck);

                // Match Unity's deferred destruction between the original frames.
                int frame = replay.Frame;
                foreach (ReplayCommand command in replay.Commands)
                {
                    if (command.Frame != frame) forecast.FlushForecastDestructions();
                    frame = command.Frame;
                    Random.state = command.RandomState;
                    forecast.ResolveForecastMove(command.Player, command.Action);
                }
                if (frame != Time.frameCount) forecast.FlushForecastDestructions();
                if (forecast.TurnCount != TurnCount
                    || forecast.HPCounters[P.P1].Health != HPCounters[P.P1].Health
                    || forecast.HPCounters[P.P2].Health != HPCounters[P.P2].Health)
                    throw new InvalidOperationException("The forecast could not reproduce the current game state.");

                Random.state = currentRandom;
                forecast.ResolveForecastMove(actingPlayer, move.Action);
                return forecast.CaptureState(actingPlayer);
            }
            finally
            {
                try
                {
                    if (forecastInstance != null) forecastInstance.DisposeForecast();
                }
                finally
                {
                    forecastInstance = null;
                    Random.state = currentRandom;
                }
            }
        }

        private void ResolveForecastMove(P player, PlayerAction? action)
        {
            if (gameEnding || PlayerOnTurn != player)
                throw new InvalidOperationException("The forecast could not reproduce the active turn.");
            if (action.HasValue) TakeAction(player, action.Value);
            else AdvanceOfflineTurn();
        }

        internal T CreateForecastPiece<T>(Transform parent) where T : GameActor
        {
            GameObject piece = new(typeof(T).Name);
            forecastPieces.Add(piece);
            piece.transform.SetParent(parent, false);
            return piece.AddComponent<T>();
        }

        internal static void DestroyGamePiece(GameObject piece)
        {
            GameManager game = Instance;
            if (game != null && game.IsForecast) game.forecastDestructions.Add(piece);
            else Destroy(piece);
        }

        private void FlushForecastDestructions()
        {
            foreach (GameObject piece in forecastDestructions)
                if (piece != null) DestroyImmediate(piece);
            forecastDestructions.Clear();
        }

        private void DisposeForecast()
        {
            // Destroy detached pieces as well as those still in the board hierarchy.
            if (forecastPieces != null)
                foreach (GameObject piece in forecastPieces)
                    if (piece != null && piece.transform.parent == null) DestroyImmediate(piece);
            DestroyImmediate(gameObject);
        }
    }
}
