using System;
using System.Collections.Generic;
using UnityEngine;

namespace CardGame
{
    public partial class GameManager
    {
        public const int MaxActionsPerAiTurn = 200;
        public bool IsSimulation { get; private set; }
        internal GameObject SimulationMinionPrefab { get; private set; }
        internal GameObject SimulationFieldPrefab { get; private set; }
        internal GameObject SimulationEffectPrefab { get; private set; }
        private bool simulationLocalTurn;
        private bool simulationBotPlaying;
        private bool simulationTurnEnded;
        private int simulationActions;

        public static GameManager CreateSimulation(Dictionary<int, CardData.CardData> database,
            GameObject cardPrefab, GameObject minionPrefab, GameObject fieldPrefab, GameObject effectPrefab)
        {
            if (Instance != null)
                throw new InvalidOperationException("A game is already active.");

            return CreateSimulationBoard(database, cardPrefab, minionPrefab, fieldPrefab, effectPrefab);
        }

        private static GameManager CreateSimulationBoard(Dictionary<int, CardData.CardData> database,
            GameObject cardPrefab, GameObject minionPrefab, GameObject fieldPrefab, GameObject effectPrefab, bool forecast = false)
        {
            GameObject root = new(forecast ? "AI forecast" : "AI match");
            root.SetActive(false);
            GameManager game = root.AddComponent<GameManager>();
            game.IsSimulation = true;
            game.IsForecast = forecast;
            if (forecast) forecastInstance = game;
            game.CardDatabase = database;
            game.CardPrefab = cardPrefab;
            game.SimulationMinionPrefab = minionPrefab;
            game.SimulationFieldPrefab = fieldPrefab;
            game.SimulationEffectPrefab = effectPrefab;
            game.OwnMin = game.CreateSimulationSlots<MinionSlot>("A minions", maxMinionSlots);
            game.OppMin = game.CreateSimulationSlots<CardSlot>("B minions", maxMinionSlots);
            game.OwnEff = game.CreateSimulationSlots<EffectSlot>("A effects", maxEffSlots);
            game.OppEff = game.CreateSimulationSlots<CardSlot>("B effects", maxEffSlots);
            game.OwnHand = game.CreateSimulationSlots<HandSlot>("A hand", maxHandSlots);
            game.OppHand = game.CreateSimulationSlots<CardSlot>("B hand", maxHandSlots);
            game.OwnDeck = game.CreateSimulationChild("A deck").AddComponent<Deck>();
            game.OppDeck = game.CreateSimulationChild("B deck").AddComponent<Deck>();
            game.OwnGrave = game.CreateSimulationChild("A grave").AddComponent<Grave>();
            game.OppGrave = game.CreateSimulationChild("B grave").AddComponent<Grave>();
            game.OwnManaCounter = game.CreateSimulationChild("A mana").AddComponent<ManaCounter>();
            game.OppManaCounter = game.CreateSimulationChild("B mana").AddComponent<ManaCounter>();
            game.OwnHPCounter = game.CreateSimulationHero("A hero");
            game.OppHPCounter = game.CreateSimulationHero("B hero");
            game.FieldSlot = game.CreateSimulationChild("Field").AddComponent<FieldSlot>();
            root.SetActive(true);
            game.InitializeBoard();
            return game;
        }

        private GameObject CreateSimulationChild(string name)
        {
            GameObject child = new(name);
            child.transform.SetParent(transform, false);
            return child;
        }

        private Transform CreateSimulationSlots<T>(string name, int count) where T : CardSlot
        {
            Transform group = CreateSimulationChild(name).transform;
            for (int i = 0; i < count; i++)
            {
                GameObject slot = new($"Slot {i + 1}");
                slot.transform.SetParent(group, false);
                slot.AddComponent<T>();
            }
            return group;
        }

        private HPCounter CreateSimulationHero(string name)
        {
            HPCounter counter = CreateSimulationChild(name).AddComponent<HPCounter>();
            GameObject face = new("Face");
            face.transform.SetParent(counter.transform, false);
            face.AddComponent<Face>();
            return counter;
        }

        public void StartSimulation(int[] firstDeck, int[] secondDeck, P startingPlayer, int matchSeed)
        {
            if (!IsSimulation || TurnCount != 0)
                throw new InvalidOperationException("Simulation startup requires a fresh game.");

            seed = matchSeed;
            UnityEngine.Random.InitState(seed);
            OnTurn = startingPlayer == P.P1;

            int[] ownCards = (int[])firstDeck.Clone();
            int[] opponentCards = (int[])secondDeck.Clone();
            ownCards.Shuffle();
            opponentCards.Shuffle();
            StartReplayableGame(ownCards, opponentCards);
        }

        public void RunSimulationTurn(AIPlayerBase bot)
        {
            if (!IsSimulation || TurnCount == 0 || gameEnding || simulationBotPlaying)
                throw new InvalidOperationException("There is no simulation turn to play.");

            simulationActions = 0;
            simulationTurnEnded = false;
            simulationBotPlaying = true;
            try
            {
                bot.OnTurnStart();
            }
            finally
            {
                simulationBotPlaying = false;
            }

            if (gameEnding) return;
            if (!simulationTurnEnded)
                throw new InvalidOperationException($"{bot.GetType().Name} returned without ending its turn.");

            AdvanceOfflineTurn();
        }

        private void TakeSimulationAction(PlayerAction action)
        {
            if (gameEnding) return;
            if (!simulationBotPlaying || simulationTurnEnded)
                throw new InvalidOperationException("The bot submitted an action outside its turn.");
            if (++simulationActions > MaxActionsPerAiTurn)
                throw new InvalidOperationException($"The bot exceeded {MaxActionsPerAiTurn} actions in one turn.");

            TakeAction(PlayerOnTurn, action);
        }
    }
}
