using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

public class AdState : MonoBehaviour
{
    private static readonly Lazy<string> DB_URL = new(() => Resources.Load<TextAsset>("dburl").text);

    public static AdState Instance;

    private void Awake()
    {
        Instance = this;
    }

    public void Count(string kind)
    {
        int n = PlayerPrefs.GetInt("ad_" + kind, 0) + 1;
        PlayerPrefs.SetInt("ad_" + kind, n);
        PlayerPrefs.Save();

        if (!string.IsNullOrWhiteSpace(AuthManager.UID))
            StartCoroutine(Put(kind, n));
    }

    private IEnumerator Put(string kind, int n)
    {
        string url = DB_URL.Value +"/adstats/" + AuthManager.UID + "/" + kind + ".json?auth=" + AuthManager.IdToken;
        UnityWebRequest req = UnityWebRequest.Put(url, n.ToString());

        req.SetRequestHeader("Content-Type", "application/json");
        yield return req.SendWebRequest();

        Debug.Log(req.result == UnityWebRequest.Result.Success ? "adstats" + kind + " = " + n : "adstats failed " + req.error);
    }
}
