using System.Collections.Generic;
using System.Linq;
using CardGame;

public sealed class AIPlayerGreedy : EvaluatingAIPlayerBase
{
    public override IEnumerable<GameManager.PlayerAction> GetTurnActions(GameManager game)
    {
        GameStateEvaluator evaluator = StateEvaluator;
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
            yield return action;
        }
    }
}
