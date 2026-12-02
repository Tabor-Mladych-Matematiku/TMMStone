using System.Linq;
using CardGame;

public class Rekurze : CardScriptBase
{
    private const int MaxWaves = 13;

    protected override void OnSelfPlayed(object sender, TargetlessEventArgs e)
    {
        GameManager game = GameManager.Instance;
        for (int wave = 0; wave < MaxWaves && !game.IsGameEnding; wave++)
        {
            // Host-side slots come first on both peers. New summons belong to the next wave.
            Minion[] targets = game.GetMinionsInNetworkOrder().ToArray();
            bool directDeath = false;

            foreach (Minion minion in targets)
            {
                if (game.IsGameEnding) return;
                if (minion == null || !minion.Alive() || minion.GetComponentInParent<CardSlot>() == null)
                    continue;

                int damage = CalculateSpellDamage(1, sender);
                bool lethalHit = damage > 0 && !minion.Immune && !minion.Shielded
                    && minion.Health <= damage;
                minion.Damage(damage);
                if (lethalHit && !minion.Alive()) directDeath = true;
            }

            if (!directDeath) break;
        }
    }
}
