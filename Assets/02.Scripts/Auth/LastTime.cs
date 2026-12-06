using System;
using System.Collections;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// /last-time/{uid} 에 마지막 로그인·로그아웃 시간(서버 기준 Unix ms)을 저장하고,
/// 로그인 시 이전 로그아웃 시간과 이번 로그인 시간의 차이(접속하지 않은 시간)를 계산한다.
/// </summary>
public class LastTime : MonoBehaviour
{
    private static readonly Lazy<string> DB_URL = new(() => Resources.Load<TextAsset>("dburl").text.Trim());
    private const string SERVER_TIMESTAMP = "{\".sv\":\"timestamp\"}";
    private const float HEARTBEAT_SECONDS = 60f;

    private static LastTime instance;

    /// <summary>이전 로그아웃 시간 (기록이 없으면 null)</summary>
    public static DateTime? PreviousLogout { get; private set; }
    /// <summary>이전 로그인 시간 (기록이 없으면 null)</summary>
    public static DateTime? PreviousLogin { get; private set; }
    /// <summary>이번 로그인 시간</summary>
    public static DateTime? CurrentLogin { get; private set; }
    /// <summary>이전 로그아웃 → 이번 로그인 사이의 시간 (첫 접속이면 null)</summary>
    public static TimeSpan? OfflineDuration { get; private set; }

    /// <summary>계산이 끝나면 호출 (첫 접속이면 OfflineDuration == null)</summary>
    public static event Action OnCalculated;

    [Serializable]
    private class Record
    {
        public long? login;
        public long? logout;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        PreviousLogout = PreviousLogin = CurrentLogin = null;
        OfflineDuration = null;
        OnCalculated = null;
    }

    private static LastTime GetInstance()
    {
        if (instance == null)
        {
            GameObject go = new("LastTime");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<LastTime>();
        }
        return instance;
    }

    private static string Url(string uid, string token, string child = "")
        => DB_URL.Value + "/last-time/" + uid + child + ".json?auth=" + token;

    /// <summary>로그인 직후 호출: 이전 기록을 읽어 계산하고 이번 로그인 시간을 저장한다.</summary>
    public static void LogIn()
    {
        if (string.IsNullOrWhiteSpace(AuthManager.UID)) return;
        LastTime lt = GetInstance();
        lt.StopAllCoroutines();
        lt.StartCoroutine(lt.LogInRoutine(AuthManager.UID, AuthManager.IdToken));
    }

    /// <summary>로그아웃 직전 호출 (UID·토큰이 지워지기 전에)</summary>
    public static void LogOut()
    {
        if (instance == null || string.IsNullOrWhiteSpace(AuthManager.UID)) return;
        instance.StopAllCoroutines();
        instance.StartCoroutine(PutLogout(AuthManager.UID, AuthManager.IdToken));
    }

    private IEnumerator LogInRoutine(string uid, string token)
    {
        // 1. 이전 기록 읽기
        using (UnityWebRequest get = UnityWebRequest.Get(Url(uid, token)))
        {
            yield return get.SendWebRequest();
            if (get.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning("last-time 읽기 실패: " + get.error);
                yield break;
            }

            Record prev = JsonConvert.DeserializeObject<Record>(get.downloadHandler.text); // 기록 없으면 "null" → null
            PreviousLogin = ToDate(prev?.login);
            PreviousLogout = ToDate(prev?.logout);
        }

        // 2. 이번 로그인 시간 저장 (서버 시간, 응답으로 실제 값이 돌아온다)
        using (UnityWebRequest put = UnityWebRequest.Put(Url(uid, token, "/login"), SERVER_TIMESTAMP))
        {
            put.SetRequestHeader("Content-Type", "application/json");
            yield return put.SendWebRequest();
            if (put.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning("last-time 로그인 저장 실패: " + put.error);
                yield break;
            }
            CurrentLogin = long.TryParse(put.downloadHandler.text, out long ms) ? ToDate(ms) : DateTime.UtcNow;
        }

        // 3. 계산
        OfflineDuration = PreviousLogout.HasValue ? CurrentLogin - PreviousLogout : null;
        Debug.Log($"last-time 이전 로그아웃 {PreviousLogout?.ToLocalTime()}, 이번 로그인 {CurrentLogin?.ToLocalTime()}, 미접속 {OfflineDuration}");
        OnCalculated?.Invoke();

        // 4. 강제 종료(탭 닫기 등)에 대비해 주기적으로 로그아웃 시간을 갱신
        while (true)
        {
            yield return new WaitForSecondsRealtime(HEARTBEAT_SECONDS);
            if (string.IsNullOrWhiteSpace(AuthManager.UID)) yield break;
            yield return PutLogout(AuthManager.UID, AuthManager.IdToken);
        }
    }

    private static IEnumerator PutLogout(string uid, string token)
    {
        using UnityWebRequest put = UnityWebRequest.Put(Url(uid, token, "/logout"), SERVER_TIMESTAMP);
        put.SetRequestHeader("Content-Type", "application/json");
        yield return put.SendWebRequest();
        if (put.result != UnityWebRequest.Result.Success)
            Debug.LogWarning("last-time 로그아웃 저장 실패: " + put.error);
    }

    private void OnApplicationPause(bool pause)
    {
        if (pause && !string.IsNullOrWhiteSpace(AuthManager.UID))
            StartCoroutine(PutLogout(AuthManager.UID, AuthManager.IdToken));
    }

    private void OnApplicationQuit()
    {
        if (!string.IsNullOrWhiteSpace(AuthManager.UID))
            StartCoroutine(PutLogout(AuthManager.UID, AuthManager.IdToken));
    }

    private static DateTime? ToDate(long? ms)
        => ms.HasValue ? DateTimeOffset.FromUnixTimeMilliseconds(ms.Value).UtcDateTime : null;
}
