using System;
using System.Collections;
using CardGame;
using UnityEngine;

public sealed class PlaytestResultReporter : MonoBehaviour
{
    private static PlaytestResultReporter current;
    private string matchId;
    public static bool Saving { get; private set; }
    public static string Status { get; private set; }
    internal static string CompletedMatchId { get; private set; }

    internal static void ClearResult()
    {
        Status = null;
        CompletedMatchId = null;
    }

    internal static void Track(string id)
    {
        StopTracking();
        ClearResult();
        var root = new GameObject("Playtest Results");
        DontDestroyOnLoad(root);
        current = root.AddComponent<PlaytestResultReporter>();
        current.matchId = id;
        MatchResults.Completed += current.OnCompleted;
    }

    internal static void StopTracking()
    {
        if (current == null) return;
        MatchResults.Completed -= current.OnCompleted;
        Destroy(current.gameObject);
        current = null;
        Saving = false;
    }

    private void OnCompleted(MatchOutcome outcome)
    {
        MatchResults.Completed -= OnCompleted;
        CompletedMatchId = matchId;
        StartCoroutine(Save(outcome));
    }

    private IEnumerator Save(MatchOutcome outcome)
    {
        Saving = true;
        Status = "Saving result...";
        var report = new PlaytestApi.MatchRequest
        {
            match = matchId,
            outcome = outcome switch
            {
                MatchOutcome.Win => "win",
                MatchOutcome.Loss => "loss",
                MatchOutcome.Abandoned => "abandoned",
                _ => throw new ArgumentOutOfRangeException(nameof(outcome))
            }
        };
        PlaytestApi.Response response = null;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            if (attempt > 0) yield return new WaitForSecondsRealtime(2f);
            yield return PlaytestApi.Post("result", report, result => response = result);
            if (response.Success || (response.StatusCode > 0 && response.StatusCode < 500)) break;
        }

        if (response.StatusCode == 401) PlaytestApi.ClearSession();
        Status = response.Success ? "Result submitted." : "Could not save your result.";
        Saving = false;
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        MatchResults.Completed -= OnCompleted;
        if (current == this)
        {
            current = null;
            Saving = false;
        }
    }
}
