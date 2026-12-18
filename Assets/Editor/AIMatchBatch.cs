using System;
using System.Collections.Generic;
using CardData;
using CardGame;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Random = UnityEngine.Random;

[InitializeOnLoad]
internal static class AIMatchBatch
{
    private const string RequestKey = "TMMStone.AIMatch.Request";
    private const string ReportKey = "TMMStone.AIMatch.Report";
    private const string PreviousSceneKey = "TMMStone.AIMatch.PreviousStartScene";
    private const string SimulationScene = "Assets/Editor/AIMatchScene.unity";
    private const int TurnLimit = 250;
    private static Run active;

    public static event Action Changed;
    public static bool IsRunning => !string.IsNullOrEmpty(SessionState.GetString(RequestKey, ""));
    public static Report LatestReport => JsonUtility.FromJson<Report>(SessionState.GetString(ReportKey, ""));

    [Serializable]
    private sealed class Request
    {
        public string botA, botB, deckA, deckB;
        public int rounds;
    }

    [Serializable]
    public sealed class Report
    {
        public string playerA, playerB, status;
        public int requested, winsA, winsB, draws, timedOut;
        public bool failed;
        public int Decided => winsA + winsB + draws;
        public int Attempted => Decided + timedOut;
    }

    static AIMatchBatch() => EditorApplication.playModeStateChanged += PlayModeChanged;

    public static void Start(string botA, string deckA, string botB, string deckB, int rounds)
    {
        if (IsRunning || EditorApplication.isPlayingOrWillChangePlaymode) return;

        SceneAsset scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SimulationScene);
        Report report = new()
        {
            requested = rounds,
            playerA = $"{Type.GetType(botA)?.Name} · {deckA}",
            playerB = $"{Type.GetType(botB)?.Name} · {deckB}",
            status = scene != null ? "Starting Play Mode…" : "The AI match scene could not be loaded.",
            failed = scene == null
        };
        SaveReport(report);
        if (scene == null) return;

        SessionState.SetString(RequestKey, JsonUtility.ToJson(new Request
        {
            botA = botA, botB = botB, deckA = deckA, deckB = deckB, rounds = rounds
        }));
        SceneAsset previousScene = EditorSceneManager.playModeStartScene;
        SessionState.SetString(PreviousSceneKey, previousScene == null ? "" : AssetDatabase.GetAssetPath(previousScene));
        EditorSceneManager.playModeStartScene = scene;
        EditorApplication.EnterPlaymode();
    }

    public static void Stop()
    {
        if (active != null) active.Finish("Batch stopped.");
        else EditorApplication.ExitPlaymode();
    }

    private static void PlayModeChanged(PlayModeStateChange change)
    {
        if (!IsRunning) return;

        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            Report report = LatestReport;
            try
            {
                Request request = JsonUtility.FromJson<Request>(SessionState.GetString(RequestKey, ""));
                active = new Run(request, report);
            }
            catch (Exception exception)
            {
                report.failed = true;
                report.status = exception.Message;
                SaveReport(report);
                EditorApplication.ExitPlaymode();
            }
        }
        else if (change == PlayModeStateChange.ExitingPlayMode)
        {
            active?.Finish("Batch stopped.", exitPlayMode: false);
        }
        else if (change == PlayModeStateChange.EnteredEditMode)
        {
            string path = SessionState.GetString(PreviousSceneKey, "");
            EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(path)
                ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            SessionState.EraseString(RequestKey);
            SessionState.EraseString(PreviousSceneKey);
            Report report = LatestReport;
            if (report.status == "Starting Play Mode…")
            {
                report.status = "Batch stopped before the first round started.";
                SaveReport(report);
            }
            Changed?.Invoke();
        }
    }

    private static void SaveReport(Report report)
    {
        SessionState.SetString(ReportKey, JsonUtility.ToJson(report));
        Changed?.Invoke();
    }

    private sealed class Run
    {
        private readonly Report report;
        private readonly Dictionary<int, CardData.CardData> database;
        private readonly int[] deckA, deckB;
        private readonly Type typeA, typeB;
        private readonly GameObject card, minion, field, effect;
        private readonly System.Random seeds = new();
        private Random.State gameplayRandom;
        private GameManager game;
        private AIPlayerBase botA, botB;
        private int lastFrame = -1;
        private int turnsPlayed;
        private string matchError;

        public Run(Request request, Report report)
        {
            this.report = report;
            database = CDJsonUtils.LoadCardDatabase();
            deckA = ReadDeck(request.deckA);
            deckB = ReadDeck(request.deckB);
            typeA = Type.GetType(request.botA, throwOnError: true);
            typeB = Type.GetType(request.botB, throwOnError: true);
            card = LoadPiece("Card");
            minion = LoadPiece("Minion");
            field = LoadPiece("Field");
            effect = LoadPiece("Effect");
            gameplayRandom = Random.state;
            report.status = "Running…";
            SaveReport(report);
            EditorApplication.update += Tick;
            Application.logMessageReceived += OnLog;
        }

        private int[] ReadDeck(string name)
        {
            int[] ids;
            try
            {
                ids = DeckStorage.ParseCardIds(DeckStorage.Read(name));
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException($"Could not load deck '{name}'. {exception.Message}", exception);
            }

            if (ids.Length == 0) throw new InvalidOperationException($"Deck '{name}' is empty.");
            foreach (int id in ids)
                if (!database.ContainsKey(id))
                    throw new InvalidOperationException($"Deck '{name}' contains unknown card ID {id}.");
            return ids;
        }

        private static GameObject LoadPiece(string name)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Slot&Actor/{name}.prefab");
            return prefab != null ? prefab : throw new InvalidOperationException($"Missing game piece prefab '{name}'.");
        }

        private void OnLog(string message, string stackTrace, LogType type)
        {
            if (type is LogType.Exception or LogType.Assert or LogType.Error) matchError ??= message;
        }

        private void Tick()
        {
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            Random.State previousRandom = Random.state;
            Random.state = gameplayRandom;
            try
            {
                if (matchError != null) throw new InvalidOperationException(matchError);

                if (game == null)
                {
                    game = GameManager.CreateSimulation(database, card, minion, field, effect);
                    GameObject seatA = new("Bot A");
                    seatA.transform.SetParent(game.transform, false);
                    botA = (AIPlayerBase)seatA.AddComponent(typeA);
                    GameObject seatB = new("Bot B");
                    seatB.transform.SetParent(game.transform, false);
                    botB = (AIPlayerBase)seatB.AddComponent(typeB);
                    turnsPlayed = 0;
                    GameManager.P starter = report.Attempted % 2 == 0 ? GameManager.P.P1 : GameManager.P.P2;
                    game.StartSimulation(deckA, deckB, starter, seeds.Next());
                }
                else if (game.IsGameEnding || turnsPlayed >= TurnLimit)
                {
                    RecordRound();
                }
                else
                {
                    game.RunSimulationTurn(game.PlayerOnTurn == GameManager.P.P1 ? botA : botB);
                    turnsPlayed++;
                }
            }
            catch (Exception exception)
            {
                report.failed = true;
                Finish($"Round {report.Attempted + 1} failed. {exception.Message}");
                Debug.LogException(exception);
            }
            finally
            {
                gameplayRandom = Random.state;
                Random.state = previousRandom;
            }
        }

        private void RecordRound()
        {
            if (!game.IsGameEnding) report.timedOut++;
            else
            {
                bool aAlive = game.HPCounters[GameManager.P.P1].Health > 0;
                bool bAlive = game.HPCounters[GameManager.P.P2].Health > 0;
                if (aAlive && !bAlive) report.winsA++;
                else if (bAlive && !aAlive) report.winsB++;
                else report.draws++;
            }

            UnityEngine.Object.Destroy(game.gameObject);
            game = null;
            if (report.Attempted == report.requested)
                Finish("Batch complete.");
            else SaveReport(report);
        }

        public void Finish(string status, bool exitPlayMode = true)
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            active = null;
            report.status = status;
            SaveReport(report);
            if (exitPlayMode) EditorApplication.ExitPlaymode();
        }
    }
}
