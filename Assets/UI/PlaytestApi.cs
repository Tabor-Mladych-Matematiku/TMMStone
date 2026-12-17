using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

internal static class PlaytestApi
{
    [Serializable]
    internal sealed class Response
    {
        public string token;
        public string account;
        public string state;
        public string match;
        public bool host;
        public string relay;
        public string error;
        public string choice;
        public long StatusCode { get; set; }
        public bool Success { get; set; }
    }

    [Serializable]
    internal sealed class MatchRequest
    {
        public string ticket;
        public string match;
        public string relay;
        public string outcome;
    }

    [Serializable]
    internal sealed class GuessRequest
    {
        public string match;
        public string choice;
    }

    private static Uri endpoint;
    private static string token;
    public static string Account { get; private set; }
    public static bool SignedIn => !string.IsNullOrEmpty(token);

    public static void Configure(Uri url)
    {
        if (!Equals(endpoint, url)) ClearSession();
        endpoint = url;
    }

    public static void SetSession(Response response)
    {
        token = response.token;
        Account = response.account;
    }

    public static void ClearSession()
    {
        token = null;
        Account = null;
    }

    public static IEnumerator Post(string action, object body, Action<Response> receive)
    {
        using var request = new UnityWebRequest(endpoint.AbsoluteUri + "?action=" + action,
            UnityWebRequest.kHttpVerbPOST);
        request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)));
        request.downloadHandler = new DownloadHandlerBuffer();
        request.timeout = 12;
        request.redirectLimit = 0;
        request.SetRequestHeader("Content-Type", "application/json");
        if (SignedIn) request.SetRequestHeader("Authorization", "Bearer " + token);

        UnityWebRequestAsyncOperation operation = null;
        try { operation = request.SendWebRequest(); }
        catch (InvalidOperationException) { } // The Editor can block HTTP on loopback.
        if (operation != null) yield return operation;

        Response response = null;
        string json = request.downloadHandler.text;
        if (!string.IsNullOrEmpty(json))
        {
            try { response = JsonUtility.FromJson<Response>(json); }
            catch (ArgumentException) { }
        }
        response ??= new Response();
        response.StatusCode = request.responseCode;
        response.Success = request.result == UnityWebRequest.Result.Success;
        receive(response);
    }
}
