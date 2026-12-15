using System;
using System.Collections;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;

public class AuthManager : MonoBehaviour
{
    private static readonly Lazy<string> API_KEY = new(() => Resources.Load<TextAsset>("apikey").text);
    private const string REFRESH_TOKEN = "REFRESH";

    /// <summary>ID 토큰 수명은 1시간. 만료 전에 여유를 두고 이 시간(초)이 지나면 갱신</summary>
    private const float TOKEN_REFRESH_AFTER = 50f * 60f;

    public static string UID;
    public static string Name;
    public static string IdToken;

    /// <summary>IdToken을 받은 시각 (realtimeSinceStartup)</summary>
    private static float tokenIssuedAt;

    /// <summary>
    /// ID 토큰이 만료됐거나 곧 만료되면(또는 force) 저장된 refresh token으로 새로 받습니다.
    /// 로그인하지 않았거나 갱신에 실패하면 onDone(false).
    /// </summary>
    public static IEnumerator EnsureToken(bool force, Action<bool> onDone)
    {
        if (string.IsNullOrEmpty(UID))
        {
            onDone?.Invoke(false);
            yield break;
        }

        if (!force && !string.IsNullOrEmpty(IdToken) &&
            Time.realtimeSinceStartup - tokenIssuedAt < TOKEN_REFRESH_AFTER)
        {
            onDone?.Invoke(true);
            yield break;
        }

        string saved = PlayerPrefs.GetString(REFRESH_TOKEN, string.Empty);
        if (string.IsNullOrWhiteSpace(saved))
        {
            onDone?.Invoke(false);
            yield break;
        }

        string refresh = "https://securetoken.googleapis.com/v1/token?key=" + API_KEY.Value;
        using UnityWebRequest req = UnityWebRequest.Post(refresh, "grant_type=refresh_token&refresh_token=" + saved, "application/x-www-form-urlencoded");
        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"토큰 갱신 실패: [{req.responseCode}] {req.error}");
            onDone?.Invoke(false);
            yield break;
        }

        AuthResponse r = JsonConvert.DeserializeObject<AuthResponse>(req.downloadHandler.text);
        IdToken = r.id_token;
        tokenIssuedAt = Time.realtimeSinceStartup;
        if (!string.IsNullOrEmpty(r.refresh_token))
        {
            PlayerPrefs.SetString(REFRESH_TOKEN, r.refresh_token);
            PlayerPrefs.Save();
        }
        onDone?.Invoke(true);
    }

    [SerializeField] private TMP_Text stateText;

    public void GuestLogIn()
    {
        stateText.text = "로그인 중...";
        StartCoroutine(SignIn());
    }

    public static void LogOut()
    {
        LastTime.LogOut();
        DummyAnalytics.Log("logout");
        DummyAnalytics.End();
        UID = Name = IdToken = string.Empty;
        GameManager.Instance.LoadScene("LogIn");
    }

    private IEnumerator SignIn()
    {
        string saved = PlayerPrefs.GetString(REFRESH_TOKEN, string.Empty);
        bool isSaved = !string.IsNullOrWhiteSpace(saved);
        string signUp = "https://identitytoolkit.googleapis.com/v1/accounts:signUp?key=" + API_KEY.Value;
        string refresh = "https://securetoken.googleapis.com/v1/token?key=" + API_KEY.Value;

        UnityWebRequest req = isSaved
            ? UnityWebRequest.Post(refresh, "grant_type=refresh_token&refresh_token=" + saved, "application/x-www-form-urlencoded")
            : UnityWebRequest.Post(signUp, "{\"returnSecureToken\":true}", "application/json");
        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            PlayerPrefs.DeleteKey(REFRESH_TOKEN);
            stateText.GetComponentInParent<UnityEngine.UI.Button>().interactable = true;
            stateText.text = "게스트로 시작하기";
            yield break;
        }

        AuthResponse r = JsonConvert.DeserializeObject<AuthResponse>(req.downloadHandler.text);
        UID = isSaved ? r.user_id : r.LocalId;
        IdToken = isSaved ? r.id_token : r.IdToken;
        tokenIssuedAt = Time.realtimeSinceStartup;

        PlayerPrefs.SetString(REFRESH_TOKEN, isSaved ? r.refresh_token : r.RefreshToken);
        PlayerPrefs.Save();

        Name = "Guest " + UID[..6];

        LastTime.LogIn();
        DummyAnalytics.Init(UID, IdToken);
        DummyAnalytics.Log("login", "returning", isSaved);

        stateText.text = "로그인 완료";
        GameManager.Instance.LoadScene("Title");
    }
}

[Serializable]
public class AuthResponse
{
    public string IdToken;
    public string LocalId;
    public string RefreshToken;

    public string id_token;
    public string user_id;
    public string refresh_token;
}