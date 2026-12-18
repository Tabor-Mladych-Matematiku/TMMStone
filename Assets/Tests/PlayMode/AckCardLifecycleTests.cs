using System.Collections;
using System.Linq;
using CardData;
using CardGame;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Player = CardGame.GameManager.P;

public class AckCardLifecycleTests
{
    private GameObject templates;
    private GameManager game;

    [SetUp]
    public void SetUp()
    {
        templates = new GameObject("Card test templates");
        game = GameManager.CreateSimulation(CDJsonUtils.LoadCardDatabase(),
            Template<Card>(), Template<Minion>(), null, Template<Effect>());
        game.OnTurn = true;
        game.ManaCounters[Player.P1].Mana = 10;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (game != null) Object.Destroy(game.gameObject);
        Object.Destroy(templates);
        yield return null;
    }

    [Test]
    public void LeničkaGrantsChargeOnlyToNewFriendlyAnimalsAndDoesNotRevokeIt()
    {
        Minion oldAnimal = game.SummonMinion(Player.P1, 48);
        Minion source = game.SummonMinion(Player.P1, 124);
        Assert.That(oldAnimal.CanAttack, Is.False);

        Minion animal = game.SummonMinion(Player.P1, 155);
        Minion enemy = game.SummonMinion(Player.P2, 48);
        Minion nonAnimal = game.SummonMinion(Player.P1, 136);
        Assert.That(animal.CanAttack, Is.True);
        Assert.That(enemy.CanAttack, Is.False);
        Assert.That(nonAnimal.CanAttack, Is.False);

        source.Health = 0;
        Assert.That(animal.CanAttack, Is.True);
        Minion later = game.SummonMinion(Player.P1, 48);
        Assert.That(later.CanAttack, Is.False);
    }

    [Test]
    public void DeathReleasesSlotAndMovesCardToGraveBeforeDeathEffectsRun()
    {
        Minion dying = game.SummonMinion(Player.P1, 48);
        CardSlot slot = dying.GetComponentInParent<CardSlot>();
        Card original = dying.Original;
        bool slotWasFree = false;
        bool cardWasInGrave = false;
        dying.OnDeath += (_, _) =>
        {
            slotWasFree = !slot.Occupied;
            cardWasInGrave = game.graves[Player.P1].Contains(original);
        };

        dying.Health = 0;

        Assert.That(slotWasFree, Is.True);
        Assert.That(cardWasInGrave, Is.True);
    }

    [Test]
    public void RekurzeRepeatsAfterDirectDeathAndStopsWhenNextWaveHasNoDeath()
    {
        Minion dying = game.SummonMinion(Player.P1, 48);
        dying.Health = 1;
        Minion survivor = game.SummonMinion(Player.P2, 48);
        survivor.Health = 3;

        game.AddCardToHandByID(Player.P1, 109);
        game.OnUICastSpell(0);

        Assert.That(game.graves[Player.P1].Contains(dying.Original), Is.True);
        Assert.That(survivor.Health, Is.EqualTo(1));
    }

    [Test]
    public void RekurzeDoesNotRepeatAfterDeathFromDamageReaction()
    {
        Minion reacting = game.SummonMinion(Player.P1, 48);
        reacting.Health = 2;
        reacting.OnDamaged += (_, _) => reacting.Death();
        Minion survivor = game.SummonMinion(Player.P2, 48);
        survivor.Health = 10;

        game.AddCardToHandByID(Player.P1, 109);
        game.OnUICastSpell(0);

        Assert.That(game.graves[Player.P1].Contains(reacting.Original), Is.True);
        Assert.That(survivor.Health, Is.EqualTo(9));
    }

    [Test]
    public void LaboratoryTeacherDiscountIsConsumedEvenWhenExperimentIsCountered()
    {
        game.OnTurn = false;
        game.AddCardToHandByID(Player.P2, 139);
        game.PlayRandomly(game.GetCardsInHandOwnedBy(Player.P2).Single());
        Assert.That(game.GetAllEffectsOwnedBy(Player.P2).Single().isExperiment, Is.True);

        game.OnTurn = true;
        game.AddCardToHandByID(Player.P1, 136);
        game.OnUIPlayMinion(0, 0);
        game.AddCardToHandByID(Player.P1, 139);
        Card experiment = game.GetCardsInHandOwnedBy(Player.P1).Single();
        int baseCost = experiment.mana;
        int manaBeforeCast = game.ManaCounters[Player.P1].Mana;
        Assert.That(game.GetManaCost(experiment), Is.Zero);

        game.OnUICastSpell(0);

        Assert.That(game.GetAllEffectsOwnedBy(Player.P1), Is.Empty);
        Assert.That(game.GetAllEffectsOwnedBy(Player.P2), Is.Empty);
        Assert.That(game.graves[Player.P1].Contains(experiment), Is.True);
        Assert.That(game.ManaCounters[Player.P1].Mana, Is.EqualTo(manaBeforeCast));
        Assert.That(game.GetManaCost(experiment), Is.EqualTo(baseCost));
    }

    private GameObject Template<T>() where T : Component
    {
        GameObject piece = new(typeof(T).Name);
        piece.transform.SetParent(templates.transform, false);
        piece.AddComponent<T>();
        return piece;
    }
}
