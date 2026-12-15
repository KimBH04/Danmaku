using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

public static class DataSaveLoad
{
    private const string HIGH_SOCRE_KEY = "HIGH_SCORE";
    private const string OPTION_KEY = "OPT";

    private static readonly Lazy<string> DB_URL = new(() => Resources.Load<TextAsset>("dburl").text);
    private const int TRYCOUNT = 5;

    public static int HighScore
    {
        get => PlayerPrefs.GetInt(HIGH_SOCRE_KEY, 0);
        set
        {
            var hs = HighScore;
            if (hs < value)
            {
                PlayerPrefs.SetInt(HIGH_SOCRE_KEY, value);
            }
        }
    }

    public static bool SaveSettings(Settings settings)
    {
        try
        {
            string json = JsonConvert.SerializeObject(settings);
            PlayerPrefs.SetString(OPTION_KEY, json);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool LoadSettings(out Settings settings)
    {
        settings = Settings.Default;

        try
        {
            string json = PlayerPrefs.GetString(OPTION_KEY);
            settings = JsonConvert.DeserializeObject<Settings>(json);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static IEnumerator PostScore(int score, Action<bool> onDone)
    {
        // ID 토큰은 1시간 뒤 만료되므로 업로드 전에 필요하면 갱신
        bool tokenOk = false;
        yield return AuthManager.EnsureToken(false, ok => tokenOk = ok);
        if (!tokenOk)
        {
            onDone?.Invoke(false);
            yield break;
        }

        string url = DB_URL.Value + "/scores/" + AuthManager.UID + ".json?auth=" + AuthManager.IdToken;
        UnityWebRequest get = UnityWebRequest.Get(url);
        yield return get.SendWebRequest();

        // 토큰이 거부되면(만료 등) 한 번 강제로 갱신하고 다시 시도
        if (get.responseCode == 401)
        {
            yield return AuthManager.EnsureToken(true, ok => tokenOk = ok);
            if (!tokenOk)
            {
                onDone?.Invoke(false);
                yield break;
            }

            url = DB_URL.Value + "/scores/" + AuthManager.UID + ".json?auth=" + AuthManager.IdToken;
            get = UnityWebRequest.Get(url);
            yield return get.SendWebRequest();
        }

        if (get.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"점수 조회 실패: [{get.responseCode}] {get.error}");
            onDone?.Invoke(false);
            yield break;
        }

        string old = get.downloadHandler.text;
        int best = old.StartsWith('{') ? JsonConvert.DeserializeObject<ScoreEntry>(old).Score : 0;
        if (score <= best)
        {
            onDone?.Invoke(true);
            yield break;
        }

        string body = JsonConvert.SerializeObject(new ScoreEntry
        {
            Name = AuthManager.Name,
            Score = score,
            Time = DateTime.UtcNow.Ticks
        });
        UnityWebRequest req = UnityWebRequest.Put(url, body);
        req.SetRequestHeader("Content-Type", "application/json");
        yield return req.SendWebRequest();

        onDone?.Invoke(req.result == UnityWebRequest.Result.Success);
    }

    public static IEnumerator GetScores(Action<ScoreEntry[]> onDone)
    {
        for (int i = 0; i < TRYCOUNT; i++)
        {
            using var req = UnityWebRequest.Get(DB_URL.Value + "/scores.json");
            req.timeout = 10;

            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    var list = JsonConvert.DeserializeObject<Dictionary<string, ScoreEntry>>(req.downloadHandler.text)
                        .Values.ToArray();
                    onDone?.Invoke(list ?? Array.Empty<ScoreEntry>());
                }
                catch
                {
                    onDone?.Invoke(null);
                }
                yield break;
            }

            Debug.LogWarning($"조회 실패 {i + 1} 회: [{req.responseCode}] {req.error}");
            if (!ShouldRetry(req))
            {
                break;
            }
        }
        onDone?.Invoke(null);
    }

    private static bool ShouldRetry(UnityWebRequest req) =>
        req.result == UnityWebRequest.Result.ConnectionError ||
        req.responseCode == 429 || req.responseCode >= 500;
}

[Serializable]
public struct ScoreEntry : IComparable<ScoreEntry>
{
    [JsonProperty("name")] public string Name { get; set; }
    [JsonProperty("score")] public int Score { get; set; }
    [JsonProperty("time")] public long Time { get; set; }

    public readonly int CompareTo(ScoreEntry other)
    {
        bool empty = Name == null, otherEmpty = other.Name == null;
        if (empty != otherEmpty)
        {
            return empty ? 1 : -1;
        }

        int score = other.Score.CompareTo(Score);
        return score != 0 ? score : Time.CompareTo(other.Time);
    }
}