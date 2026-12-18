using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public sealed class AIMatchWindow : EditorWindow
{
    private Type[] botTypes;
    private string[] botLabels;
    private string[] decks;
    private string deckError;
    [SerializeField] private string botA;
    [SerializeField] private string botB;
    [SerializeField] private string deckA;
    [SerializeField] private string deckB;
    [SerializeField] private int rounds = 20;

    [MenuItem("Tools/TMMStone/AI Match Runner")]
    private static void Open() => GetWindow<AIMatchWindow>("AI Match Runner");

    private void OnEnable()
    {
        minSize = new Vector2(320, 410);
        botTypes = TypeCache.GetTypesDerivedFrom<AIPlayerBase>()
            .Where(type => !type.IsAbstract && !type.ContainsGenericParameters)
            .OrderBy(type => type.Name, StringComparer.Ordinal).ToArray();
        botLabels = botTypes.Select(type => type.Name).ToArray();
        RefreshDecks();
        AIMatchBatch.Changed += Repaint;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    private void OnDisable()
    {
        AIMatchBatch.Changed -= Repaint;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
    }

    private void OnFocus() => RefreshDecks();
    private void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredPlayMode && AIMatchBatch.IsRunning) Focus();
        Repaint();
    }

    private void RefreshDecks()
    {
        try
        {
            decks = DeckStorage.GetDeckNames().ToArray();
            deckError = null;
            if (string.IsNullOrEmpty(deckA)) deckA = decks.FirstOrDefault();
            if (string.IsNullOrEmpty(deckB)) deckB = decks.Skip(1).FirstOrDefault() ?? deckA;
        }
        catch (Exception exception)
        {
            decks = Array.Empty<string>();
            deckError = exception.Message;
        }
    }

    private void OnGUI()
    {
        bool running = AIMatchBatch.IsRunning;
        using (new EditorGUI.DisabledScope(running))
        {
            DrawPlayer("Player A", ref botA, ref deckA);
            EditorGUILayout.Space();
            DrawPlayer("Player B", ref botB, ref deckB);
            EditorGUILayout.Space();
            rounds = Mathf.Max(1, EditorGUILayout.IntField("Rounds", rounds));
        }

        if (deckError != null) EditorGUILayout.HelpBox(deckError, MessageType.Error);
        if (botTypes.Length == 0) EditorGUILayout.HelpBox("No AIPlayerBase implementations were found.", MessageType.Warning);
        if (EditorApplication.isPlayingOrWillChangePlaymode && !running)
            EditorGUILayout.HelpBox("Exit Play Mode to start an AI batch.", MessageType.Info);

        if (running)
        {
            if (GUILayout.Button("Stop batch")) AIMatchBatch.Stop();
        }
        else
        {
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode
                || botTypes.Length == 0 || decks.Length == 0))
            {
                if (GUILayout.Button("Run batch"))
                    AIMatchBatch.Start(botA, deckA, botB, deckB, rounds);
            }
        }

        AIMatchBatch.Report report = AIMatchBatch.LatestReport;
        if (report == null) return;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Results", EditorStyles.boldLabel);
        Rect progress = EditorGUILayout.GetControlRect();
        EditorGUI.ProgressBar(progress, (float)report.Attempted / report.requested,
            $"{report.Attempted:N0} / {report.requested:N0} rounds");
        DrawWins("A", report.playerA, report.winsA, report.Decided);
        DrawWins("B", report.playerB, report.winsB, report.Decided);
        EditorGUILayout.LabelField("Draws", report.draws.ToString("N0"));
        EditorGUILayout.LabelField("Turn limit reached", report.timedOut.ToString("N0"));
        EditorGUILayout.LabelField("Win rates use completed games, including draws.", EditorStyles.wordWrappedMiniLabel);
        if (!string.IsNullOrEmpty(report.status))
            EditorGUILayout.HelpBox(report.status, report.failed ? MessageType.Error : MessageType.Info);
    }

    private void DrawPlayer(string label, ref string bot, ref string deck)
    {
        EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
        if (botTypes.Length > 0)
        {
            string botName = bot;
            int current = Array.FindIndex(botTypes, type => type.AssemblyQualifiedName == botName);
            int selected = EditorGUILayout.Popup("AI type", Mathf.Max(0, current), botLabels);
            bot = botTypes[selected].AssemblyQualifiedName;
        }

        if (decks.Length > 0)
        {
            int current = Array.IndexOf(decks, deck);
            deck = decks[EditorGUILayout.Popup("Deck", Mathf.Max(0, current), decks)];
        }
    }

    private static void DrawWins(string seat, string player, int wins, int completed)
    {
        string rate = completed == 0 ? "—" : $"{(double)wins / completed:P1}";
        EditorGUILayout.LabelField($"{seat} · {player}", EditorStyles.wordWrappedLabel);
        EditorGUILayout.LabelField("Wins / win rate", $"{wins:N0} / {rate}");
    }
}
