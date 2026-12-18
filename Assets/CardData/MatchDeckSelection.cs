using System;

public static class MatchDeckSelection
{
    public static string OwnDeckData { get; set; }
    public static string OpponentDeckData { get; set; }
    public static bool PlayOffline { get; set; }
    public static (Type BotType, string EvaluatorProfile)? OfflineOpponent { get; set; }
}
