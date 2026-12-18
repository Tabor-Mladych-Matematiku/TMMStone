using System;
using CardData;
using CardGame;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;
using Player = CardGame.GameManager.P;

public class GameStateEvaluatorTests
{
    private const string Weights = @"
own_hero_health: 1.5
own_hand_size: 0.5 # One point of score per two cards
own_minion_health: 4
own_minion_attack: 5
opponent_hero_health: 2
opponent_hand_size: 3
opponent_minion_health: 6
opponent_minion_attack: 7
";

    private GameManager game;

    [TearDown]
    public void TearDown()
    {
        if (game != null) Object.DestroyImmediate(game.gameObject);
    }

    [Test]
    public void BundledProfilesAreDiscoverableAndLoadable()
    {
        Assert.That(GameStateEvaluator.GetProfileNames(), Has.Member("Aggro").And.Member("Control"));
        Assert.That(GameStateEvaluator.Load("Aggro"), Is.Not.Null);
        Assert.That(GameStateEvaluator.Load("Control"), Is.Not.Null);
    }

    [Test]
    public void WeightsApplyIndependentlyFromBothPlayersPerspectives()
    {
        CreateGame();
        SetPosition(Player.P1, health: 20, handSize: 2, minionHealth: 4, minionAttack: 5);
        SetPosition(Player.P2, health: 16, handSize: 3, minionHealth: 7, minionAttack: 8);
        GameStateEvaluator evaluator = GameStateEvaluator.FromYaml(Weights);

        double p1Score = (20 * 1.5 + 2 * 0.5 + 4 * 4 + 5 * 5) - (16 * 2 + 3 * 3 + 7 * 6 + 8 * 7);
        double p2Score = (16 * 1.5 + 3 * 0.5 + 7 * 4 + 8 * 5) - (20 * 2 + 2 * 3 + 4 * 6 + 5 * 7);
        Assert.That(evaluator.Evaluate(game.CaptureState(Player.P1)), Is.EqualTo(p1Score));
        Assert.That(evaluator.Evaluate(game.CaptureState(Player.P2)), Is.EqualTo(p2Score));
    }

    [TestCase(30, 0, double.PositiveInfinity)]
    [TestCase(0, 30, double.NegativeInfinity)]
    [TestCase(0, 0, 0d)]
    public void TerminalScoresTakePriorityWithBundledWeights(int ownHealth, int opponentHealth, double expected)
    {
        CreateGame();
        SetPosition(Player.P1, ownHealth, handSize: 0, minionHealth: 4, minionAttack: 2);
        SetPosition(Player.P2, opponentHealth, handSize: 2, minionHealth: 10, minionAttack: 10);

        Assert.That(GameStateEvaluator.Load().Evaluate(game.CaptureState(Player.P1)), Is.EqualTo(expected));
    }

    [TestCase("", "Missing evaluation weight 'own_hand_size'")]
    [TestCase("own_hand_size: NaN", "Expected a finite number for 'own_hand_size'")]
    [TestCase("own_hand_size: 0.5\nown_hand_size: 1", "Duplicate weight 'own_hand_size'")]
    [TestCase("own_hand_size: 0.5\nunknown_weight: 1", "Unknown evaluation weights (unknown_weight)")]
    public void InvalidConfigurationReportsTheProblem(string line, string message)
    {
        string yaml = Weights.Replace("own_hand_size: 0.5 # One point of score per two cards", line);
        Assert.That(() => GameStateEvaluator.FromYaml(yaml), Throws.TypeOf<FormatException>().With.Message.Contains(message));
    }

    private void CreateGame()
    {
        GameObject cardTemplate = new("Card template", typeof(Card));
        GameObject minionTemplate = new("Minion template", typeof(Minion));
        GameObject effectTemplate = new("Effect template", typeof(Effect));
        game = GameManager.CreateSimulation(CDJsonUtils.LoadCardDatabase(), cardTemplate, minionTemplate, null, effectTemplate);
        cardTemplate.transform.SetParent(game.transform, false);
        minionTemplate.transform.SetParent(game.transform, false);
        effectTemplate.transform.SetParent(game.transform, false);
    }

    private void SetPosition(Player player, int health, int handSize, int minionHealth, int minionAttack)
    {
        for (int i = 0; i < handSize; i++) game.AddCardToHandByID(player, 1);
        Minion minion = game.SummonMinion(player, 48);
        minion.MaxHealth = minionHealth;
        minion.Health = minionHealth;
        minion.Attack = minionAttack;
        game.HPCounters[player].Health = health;
    }
}
