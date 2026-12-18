using CardGame;
using System.Linq;

public sealed class AIPlayerGreedy : EvaluatingAIPlayerBase
{
    public override void OnTurnStart()
    {
        GameStateEvaluator evaluator = StateEvaluator;
        GameManager game = GameManager.Instance;
        for (int played = 0; played < GameManager.MaxActionsPerAiTurn && !game.IsGameEnding; played++)
        {
            GameMove[] moves = game.GetLegalMoves().ToArray();
            if (moves.Length <= 1) break;

            GameMove best = GameMove.EndTurn;
            double bestScore = double.NegativeInfinity;
            foreach (GameMove move in moves)
            {
                double score = evaluator.Evaluate(game.SimulateMove(move));
                if (score <= bestScore) continue;

                best = move;
                bestScore = score;
                if (double.IsPositiveInfinity(score)) break;
            }

            if (best.Action is not GameManager.PlayerAction action) break;
            game.OnAITakeAction(action);
        }

        if (!game.IsGameEnding) game.ToggleTurnOffline();
    }
}
