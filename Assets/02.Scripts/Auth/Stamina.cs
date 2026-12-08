using System;
using System.Collections;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// 접속 시간 기반 스태미나.
/// 접속 중에는 실시간으로, 미접속 중에는 LastTime.OfflineDuration 만큼 한 번에 회복한다.
/// 값은 DB /stamina/{uid} 에 { value, progress } 로 저장한다.
/// </summary>
public class Stamina : MonoBehaviour
{
    public const int MAX = 5;
    public const float REGEN_SECONDS = 600f; // 1 회복에 걸리는 시간 (10분)

    private static readonly Lazy<string> DB_URL = new(() => Resources.Load<TextAsset>("dburl").text.Trim());

    private static Stamina instance;

    /// <summary>DB에서 값을 불러왔는지 (불러오기 전에는 사용 불가)</summary>
    public static bool IsLoaded { get; private set; }
    /// <summary>현재 스태미나</summary>
    public static int Current { get; private set; } = MAX;
    /// <summary>다음 1 회복까지 진행된 시간(초)</summary>
    public static float Progress { get; private set; }
    /// <summary>다음 1 회복까지 남은 시간 (가득 차면 0)</summary>
    public static TimeSpan TimeToNext
        => Current >= MAX ? TimeSpan.Zero : TimeSpan.FromSeconds(REGEN_SECONDS - Progress);

    /// <summary>값이 바뀔 때마다 (현재, 최대)</summary>
    public static event Action<int, int> OnChanged;

    [Serializable]
    private class Record
    {
        public int value;
        public float progress;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        IsLoaded = false;
        Current = MAX;
        Progress = 0f;
        OnChanged = null;
    }

    // LastTime.ResetStatics(SubsystemRegistration) 이후에 구독해야 지워지지 않는다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        LastTime.OnCalculated += () => instance.StartCoroutine(instance.Load());

        GameObject go = new("Stamina");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<Stamina>();
    }

    private static bool LoggedIn => !string.IsNullOrWhiteSpace(AuthManager.UID);

    private static string Url() => DB_URL.Value + "/stamina/" + AuthManager.UID + ".json?auth=" + AuthManager.IdToken;

    /// <summary>로그인 시: DB 값 불러오기 → 미접속 시간만큼 회복 → 저장</summary>
    private IEnumerator Load()
    {
        IsLoaded = false;

        using (UnityWebRequest get = UnityWebRequest.Get(Url()))
        {
            yield return get.SendWebRequest();
            if (get.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning("stamina 읽기 실패: " + get.error);
                yield break;
            }

            Record r = JsonConvert.DeserializeObject<Record>(get.downloadHandler.text); // 기록 없으면 null → 가득 찬 상태로 시작
            Current = r?.value ?? MAX;
            Progress = r?.progress ?? 0f;
        }

        IsLoaded = true;
        if (LastTime.OfflineDuration is TimeSpan offline && offline > TimeSpan.Zero)
            Regen((float)offline.TotalSeconds, notifyAlways: true);
        else
            OnChanged?.Invoke(Current, MAX);

        Save();
    }

    private void Update()
    {
        // 로그인 중일 때만 접속 시간으로 회복 (일시정지 영향 없도록 unscaled)
        if (IsLoaded && LoggedIn && Regen(Time.unscaledDeltaTime))
            Save();
    }

    /// <summary>회복 처리. 값이 올랐으면 true</summary>
    private static bool Regen(float seconds, bool notifyAlways = false)
    {
        bool gained = false;

        if (Current >= MAX)
            Progress = 0f;
        else
        {
            Progress += seconds;
            int n = Mathf.FloorToInt(Progress / REGEN_SECONDS);
            if (n > 0)
            {
                Progress -= n * REGEN_SECONDS;
                Current = Mathf.Min(MAX, Current + n);
                if (Current >= MAX) Progress = 0f;
                gained = true;
            }
        }

        if (gained || notifyAlways) OnChanged?.Invoke(Current, MAX);
        return gained;
    }

    /// <summary>스태미나 사용. 불러오기 전이거나 부족하면 false</summary>
    public static bool TryUse(int amount = 1)
    {
        if (!IsLoaded || amount <= 0 || Current < amount) return false;

        if (Current >= MAX) Progress = 0f; // 가득 찬 상태에서 쓰면 그때부터 회복 시작
        Current -= amount;

        Save();
        OnChanged?.Invoke(Current, MAX);
        return true;
    }

    /// <summary>스태미나 지급 (광고 보상 등, 최대치 초과 허용)</summary>
    public static void Add(int amount)
    {
        if (!IsLoaded || amount <= 0) return;
        Current += amount;
        if (Current >= MAX) Progress = 0f;

        Save();
        OnChanged?.Invoke(Current, MAX);
    }

    private static void Save()
    {
        if (!IsLoaded || !LoggedIn || instance == null) return;
        instance.StartCoroutine(Put(Url(), JsonConvert.SerializeObject(new Record { value = Current, progress = Progress })));
    }

    private static IEnumerator Put(string url, string json)
    {
        using UnityWebRequest put = UnityWebRequest.Put(url, json);
        put.SetRequestHeader("Content-Type", "application/json");
        yield return put.SendWebRequest();
        if (put.result != UnityWebRequest.Result.Success)
            Debug.LogWarning("stamina 저장 실패: " + put.error);
    }

    // 회복 진행도는 매 프레임 저장하지 않으므로 이탈 시점에 저장
    private void OnApplicationPause(bool pause)
    {
        if (pause) Save();
    }

    private void OnApplicationQuit() => Save();
}
