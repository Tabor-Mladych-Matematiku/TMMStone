using CardGame;

public abstract class EvaluatingAIPlayerBase : AIPlayerBase
{
    private GameStateEvaluator stateEvaluator;
    private string evaluatorProfile = GameStateEvaluator.DefaultProfile;

    public string EvaluatorProfile
    {
        get => evaluatorProfile;
        set
        {
            string profile = string.IsNullOrEmpty(value) ? GameStateEvaluator.DefaultProfile : value;
            if (evaluatorProfile == profile) return;
            evaluatorProfile = profile;
            stateEvaluator = null;
        }
    }

    protected GameStateEvaluator StateEvaluator => stateEvaluator ??= GameStateEvaluator.Load(evaluatorProfile);
}
