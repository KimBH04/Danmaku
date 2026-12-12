using UnityEngine;
using UnityEngine.Networking;
using System;
using System.Collections;
using System.Globalization;
using System.Text;

// DummyAnalytics — 수업용 데이터 추적 모듈
// 게임에서 일어난 일을 이벤트로 서버 (Firebase Realtime Database) 에 쌓음. 쌓인 이벤트는 '지표 보기.html' 로 확인.
// 게임 쪽에서는 아래 두 가지만 부르면 됨.
//
//   DummyAnalytics.Init(uid, idToken);                         로그인한 뒤 한 번. session_start 이벤트가 자동으로 기록됨
//   DummyAnalytics.Log("game_start");                          이벤트 기록
//   DummyAnalytics.Log("game_over", "score", 120);             매개변수 하나
//   DummyAnalytics.Log("purchase", "product", "coin_100", "state", "Success");     매개변수 둘
//
// 설치: 처음 쓸 때 오브젝트를 직접 만듦. 주소는 Resources/dburl.txt 에 적음. 씬이 바뀌어도 유지됨.
// 서버: 같은 폴더의 firebase_rules.txt 를 Firebase 규칙에 추가해야 저장됨.

public class DummyAnalytics : MonoBehaviour
{
    // Realtime Database 주소. Resources/dburl.txt 에서 처음 쓸 때 한 번 읽음
    static readonly Lazy<string> dbUrl = new(() =>
    {
        TextAsset asset = Resources.Load<TextAsset>("dburl");
        if (asset == null) { Debug.LogError("DummyAnalytics: Resources/dburl.txt 를 찾을 수 없음"); return ""; }
        return asset.text.Trim();
    });

    [Header("테스트")]
    public bool logToConsole = true;               // 보낸 이벤트를 Console 에도 표시

    // ---------- 게임 쪽에서 쓰는 것
    public static bool IsReady { get; private set; }
    public static string SessionId { get; private set; }

    public static void Init(string uid, string idToken)
    {
        if (!Check()) return;
        if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(idToken))
        {
            Debug.LogError("DummyAnalytics: 초기화 실패. 로그인 정보가 없음 → Login 씬에서 재생해 로그인한 뒤 들어왔는지 확인");
            return;
        }
        if (string.IsNullOrEmpty(dbUrl.Value))
        {
            Debug.LogError("DummyAnalytics: 초기화 실패. Resources/dburl.txt 의 주소가 비어 있음");
            return;
        }
        token = idToken;                                           // 토큰은 매번 새것으로
        if (IsReady && uid == userId) return;                      // 같은 사용자가 Menu 로 돌아온 것이면 세션을 이어 감
        userId = uid; SessionId = "S" + DateTime.Now.Ticks; IsReady = true;
        bool first = PlayerPrefs.GetInt("da_first_" + uid, 0) == 0;    // 이 브라우저에서 이 계정의 첫 접속인가
        if (first) { PlayerPrefs.SetInt("da_first_" + uid, 1); PlayerPrefs.Save(); }
        Log("session_start", "first", first);
    }

    public static void Log(string name) { Send(name, null, null, null, null); }
    public static void Log(string name, string key, object value) { Send(name, key, value, null, null); }
    public static void Log(string name, string key1, object value1, string key2, object value2) { Send(name, key1, value1, key2, value2); }
    // 매개변수 셋 이상: Log("player_die", "stage", 2, "x", 1.5f, "y", -3f)  (이름, 값 순서로 짝지어 넣음)
    public static void Log(string name, params object[] keyValues) { Send(name, keyValues); }

    // 로그아웃: 다음 로그인 때 새 세션으로 시작
    public static void End() { IsReady = false; userId = token = ""; }

    // ---------- 내부
    static DummyAnalytics instance;
    static string userId = "", token = "";

    // 도메인 리로드가 꺼져 있으므로 플레이 세션마다 정적 상태 초기화
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; IsReady = false; SessionId = null; userId = token = ""; }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }      // 씬에 다시 들어와도 하나만 유지
        instance = this; DontDestroyOnLoad(gameObject);
    }

    // 씬에 오브젝트가 없으면 직접 만듦
    static bool Check()
    {
        if (instance == null) new GameObject("DummyAnalytics").AddComponent<DummyAnalytics>();
        return instance != null;
    }

    static void Send(string name, string key1, object value1, string key2, object value2)
    {
        if (key1 == null) Send(name, new object[0]);
        else if (key2 == null) Send(name, new object[] { key1, value1 });
        else Send(name, new object[] { key1, value1, key2, value2 });
    }

    static void Send(string name, object[] keyValues)
    {
        if (!Check()) return;
        if (!IsReady) { Debug.LogWarning("DummyAnalytics: Init 전에 부른 이벤트는 버림 → " + name); return; }
        if (!ValidName(name)) { Debug.LogError("DummyAnalytics: 이벤트 이름은 소문자, 숫자, 밑줄만 → " + name); return; }
        if (keyValues == null) keyValues = new object[0];
        if (keyValues.Length % 2 != 0) { Debug.LogError("DummyAnalytics: 매개변수는 이름, 값 짝으로 → " + name); return; }
        StringBuilder json = new StringBuilder();
        json.Append("{\"name\":\"").Append(name).Append("\",\"session\":\"").Append(SessionId).Append("\",\"time\":{\".sv\":\"timestamp\"}");
        string shown = "";
        for (int i = 0; i < keyValues.Length; i += 2)
        {
            string key = keyValues[i] as string;
            if (!Add(json, key, keyValues[i + 1])) return;
            shown += " " + key + "=" + keyValues[i + 1];
        }
        json.Append("}");
        instance.StartCoroutine(instance.Post(json.ToString(), name + shown));
    }

    static bool ValidName(string s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        foreach (char c in s) if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_')) return false;
        return true;
    }

    static bool Add(StringBuilder json, string key, object value)
    {
        if (!ValidName(key) || key == "name" || key == "session" || key == "time")
        {
            Debug.LogError("DummyAnalytics: 매개변수 이름은 소문자, 숫자, 밑줄만. name, session, time 은 쓸 수 없음 → " + key);
            return false;
        }
        json.Append(",\"").Append(key).Append("\":");
        if (value is bool) json.Append((bool)value ? "true" : "false");
        else if (value is int || value is long || value is float || value is double)
            json.Append(Convert.ToDouble(value).ToString("0.###", CultureInfo.InvariantCulture));
        else
        {
            string text = value == null ? "" : value.ToString();
            json.Append("\"").Append(text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ")).Append("\"");
        }
        return true;
    }

    // 이벤트 한 줄을 events/uid 아래에 추가 (POST: 서버가 줄 이름을 붙임)
    IEnumerator Post(string json, string shown)
    {
        string url = dbUrl.Value.TrimEnd('/') + "/events/" + userId + ".json?auth=" + token;
        using (UnityWebRequest req = UnityWebRequest.Post(url, json, "application/json"))
        {
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success)
            {
                if (logToConsole) Debug.Log("DummyAnalytics: " + shown);
            }
            else if (req.responseCode == 401)
                Debug.LogError("DummyAnalytics: 저장 거절 (401). ① Firebase 규칙에 events 블록을 붙여 넣고 게시했는지 ② 로그인한 지 1시간이 지났으면 다시 로그인 → " + shown);
            else Debug.LogError("DummyAnalytics: 저장 실패. Db Url 과 네트워크 확인 (" + req.error + ") → " + shown);
        }
    }
}
