using System;
using System.Collections;
using System.Text;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class PlaytestMatchmaking
{
    private const float PollInterval = 2f;
    private const float ConnectionTimeout = 55f;
    private const string GameScene = "GameScene";

    public static IEnumerator Search(Func<bool> cancelled, Func<IEnumerator> matched, Action<string, bool> finished)
    {
        var lobby = new PlaytestApi.MatchRequest { ticket = Guid.NewGuid().ToString("N") };
        PlaytestApi.Response assignment = null;
        bool joined = false;
        int failures = 0;
        while (!cancelled())
        {
            yield return PlaytestApi.Post(joined ? "assignment" : "queue", lobby, response => assignment = response);
            if (cancelled()) break;
            if (assignment.Success)
            {
                failures = 0;
                bool waiting = assignment.state == "waiting";
                if (joined && !waiting) break;
                joined = true;
                if (!waiting) continue;
            }
            else if (!Transient(assignment) || ++failures >= 3)
            {
                break;
            }

            float nextPoll = Time.realtimeSinceStartup + PollInterval;
            while (!cancelled() && Time.realtimeSinceStartup < nextPoll) yield return null;
        }

        if (cancelled())
        {
            yield return PlaytestApi.Post("cancel", lobby, _ => { });
            finished("", false);
            yield break;
        }
        if (!assignment.Success || string.IsNullOrEmpty(assignment.match) ||
            (assignment.state != "bot" && assignment.state != "pvp"))
        {
            bool expired = assignment.StatusCode == 401;
            if (!expired) yield return PlaytestApi.Post("cancel", lobby, _ => { });
            finished(assignment.error ?? "Could not reach matchmaking. Press Play to retry.", expired);
            yield break;
        }

        yield return matched();
        if (assignment.state == "bot")
        {
            SelectDecks(true);
            PlaytestResultReporter.Track(assignment.match);
            SceneManager.LoadScene(GameScene);
            yield break;
        }

        string error = null;
        bool sessionExpired = false;
        yield return ConnectOnline(assignment, lobby, (message, expired) =>
        {
            error = message;
            sessionExpired = expired;
        });
        if (error == null) yield break;

        PlaytestResultReporter.StopTracking();
        if (!sessionExpired) yield return PlaytestApi.Post("cancel", lobby, _ => { });
        finished(error, sessionExpired);
    }

    private static IEnumerator ConnectOnline(PlaytestApi.Response assignment,
        PlaytestApi.MatchRequest lobby, Action<string, bool> fail)
    {
        const string connectionError = "Could not connect to your opponent. Press Play to retry.";
        Task signIn = SignInToRelay();
        while (!signIn.IsCompleted) yield return null;
        if (signIn.Status != TaskStatus.RanToCompletion)
        {
            if (signIn.Exception != null) Debug.LogException(signIn.Exception.GetBaseException());
            fail(connectionError, false);
            yield break;
        }
        if (NetworkManager.Singleton != null)
        {
            fail(connectionError, false);
            yield break;
        }

        SelectDecks(false);
        var connection = new GameObject("Playtest Network");
        connection.SetActive(false);
        var transport = connection.AddComponent<UnityTransport>();
        var manager = connection.AddComponent<NetworkManager>();
        manager.NetworkConfig = new NetworkConfig
        {
            NetworkTransport = transport,
            ConnectionApproval = true,
            ConnectionData = Encoding.ASCII.GetBytes(assignment.match)
        };
        var relay = connection.AddComponent<TMMStoneRelay>();
        connection.SetActive(true);

        // The API gives this random match ID only to the two assigned accounts.
        if (assignment.host)
        {
            string match = assignment.match;
            manager.ConnectionApprovalCallback = (request, response) =>
            {
                response.Approved = request.Payload != null && Encoding.ASCII.GetString(request.Payload) == match;
                response.CreatePlayerObject = false;
            };
        }

        PlaytestResultReporter.Track(assignment.match);
        bool loadingGame = false;
        bool opponentConnected = false;
        bool expired = false;
        if (assignment.host) manager.OnClientConnectedCallback += OnClientConnected;
        else manager.OnClientStarted += OnClientStarted;
        try
        {
            if (assignment.host)
            {
                Task<string> create = relay.CreateRelay();
                while (!create.IsCompleted) yield return null;
                if (create.Status != TaskStatus.RanToCompletion || string.IsNullOrEmpty(create.Result))
                {
                    if (create.Exception != null) Debug.LogException(create.Exception.GetBaseException());
                    yield break;
                }

                PlaytestApi.Response published = null;
                var relayInfo = new PlaytestApi.MatchRequest { match = assignment.match, relay = create.Result };
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    yield return PlaytestApi.Post("relay", relayInfo, response => published = response);
                    if (published.Success || !Transient(published)) break;
                }
                if (!published.Success)
                {
                    expired = published.StatusCode == 401;
                    yield break;
                }

                float deadline = Time.realtimeSinceStartup + ConnectionTimeout;
                while (manager.IsListening && Time.realtimeSinceStartup < deadline)
                {
                    if (opponentConnected && manager.ConnectedClientsIds.Count == 2)
                    {
                        loadingGame = manager.SceneManager.LoadScene(GameScene, LoadSceneMode.Single)
                            == SceneEventProgressStatus.Started;
                        yield break;
                    }
                    yield return null;
                }
            }
            else
            {
                string code = assignment.relay;
                float deadline = Time.realtimeSinceStartup + ConnectionTimeout;
                while (string.IsNullOrEmpty(code) && Time.realtimeSinceStartup < deadline)
                {
                    yield return new WaitForSecondsRealtime(PollInterval);
                    PlaytestApi.Response update = null;
                    yield return PlaytestApi.Post("assignment", lobby, response => update = response);
                    if (!update.Success && Transient(update)) continue;
                    if (!update.Success || update.match != assignment.match)
                    {
                        expired = update.StatusCode == 401;
                        yield break;
                    }
                    code = update.relay;
                }
                if (string.IsNullOrEmpty(code)) yield break;

                Task<bool> join = relay.JoinRelay(code);
                while (!join.IsCompleted) yield return null;
                if (join.Status != TaskStatus.RanToCompletion || !join.Result)
                {
                    if (join.Exception != null) Debug.LogException(join.Exception.GetBaseException());
                    yield break;
                }

                deadline = Time.realtimeSinceStartup + ConnectionTimeout;
                while (!loadingGame && manager.IsListening && Time.realtimeSinceStartup < deadline)
                    yield return null;
            }
        }
        finally
        {
            manager.OnClientConnectedCallback -= OnClientConnected;
            manager.OnClientStarted -= OnClientStarted;
            if (manager.SceneManager != null) manager.SceneManager.OnSceneEvent -= OnSceneEvent;
            if (!loadingGame)
            {
                manager.Shutdown();
                UnityEngine.Object.Destroy(connection);
                fail(expired ? "Your session expired. Log in to continue." : connectionError, expired);
            }
        }

        void OnClientConnected(ulong clientId)
        {
            if (clientId != NetworkManager.ServerClientId) opponentConnected = true;
        }

        void OnClientStarted() => manager.SceneManager.OnSceneEvent += OnSceneEvent;

        void OnSceneEvent(SceneEvent sceneEvent)
        {
            if (sceneEvent.SceneEventType == SceneEventType.Load && sceneEvent.SceneName == GameScene)
                loadingGame = true;
        }
    }

    private static bool Transient(PlaytestApi.Response response) =>
        response.StatusCode == 0 || response.StatusCode >= 500;

    private static async Task SignInToRelay()
    {
        if (UnityServices.State == ServicesInitializationState.Uninitialized)
            await UnityServices.InitializeAsync();

        var auth = AuthenticationService.Instance;
        string profile = "playtest-" + PlaytestApi.Account;
        if (auth.Profile != profile)
        {
            if (auth.IsSignedIn) auth.SignOut();
            auth.SwitchProfile(profile);
        }
        if (!auth.IsSignedIn) await auth.SignInAnonymouslyAsync();
    }

    private static void SelectDecks(bool offline)
    {
        MatchDeckSelection.PlayOffline = offline;
        MatchDeckSelection.OfflineOpponent = null;
        MatchDeckSelection.OwnDeckData = Resources.Load<TextAsset>("CardData/DefaultDecks/combo-matematik").text;
        MatchDeckSelection.OpponentDeckData = offline
            ? Resources.Load<TextAsset>("CardData/DefaultDecks/zvire-fyzik").text
            : null;
    }
}
