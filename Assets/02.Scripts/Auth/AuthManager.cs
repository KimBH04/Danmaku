using System;
using System.Collections;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;

public class AuthManager : MonoBehaviour
{
    private readonly Lazy<string> API_KEY = new(() => Resources.Load<TextAsset>("apikey").text);
    private const string REFRESH_TOKEN = "REFRESH";

    public static string UID;
    public static string Name;
    public static string IdToken;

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