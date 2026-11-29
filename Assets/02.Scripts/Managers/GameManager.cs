using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : SingletonBehaviour<GameManager>
{
    // 코루틴 컨디션 재할당 방지
    public static readonly WaitForFixedUpdate WaitForFixedUpdate = new();

    public static float FrameToSecond(int elapse) => elapse / 60f;

    public static int SecondToFrame(float time) => (int)(time * 60f);

    protected override bool IsPersistent => true;

    public Settings GameSettings { get; private set; }

    protected override void Awake()
    {
        base.Awake();

        // 실제로 살아남는 인스턴스만 구독 (중복 생성본은 Awake에서 파괴됨)
        if (ExistingInstance == this)
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        DataSaveLoad.LoadSettings(out var settings);
        GameSettings = settings;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // 씬이 로드될 때마다 일시정지 상태를 초기화합니다.
    // (결과창 버튼이 씬의 인스턴스가 아니라 프리팹 에셋의 LoadScene을 호출해도 이 인스턴스의 상태가 초기화됨)
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
        {
            return;
        }

        pauseCount = 0;
        Time.timeScale = 1f;
    }

    // 일시정지 요청 수 (여러 곳에서 동시에 멈춰도 모두 해제돼야 재개)
    private int pauseCount = 0;

    public bool IsPaused => pauseCount > 0;

    public void Pause()
    {
        if (pauseCount++ == 0)
        {
            Time.timeScale = 0f;
        }
    }

    public void Resume()
    {
        if (pauseCount > 0 && --pauseCount == 0)
        {
            Time.timeScale = 1f;
        }
    }

    public void LoadScene(string sceneName)
    {
        // timeScale은 씬이 바뀌어도 유지되므로 전환 전에 초기화
        pauseCount = 0;
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }

    public void LoadSceneAdditive(string sceneName)
    {
        SceneManager.LoadScene(sceneName, LoadSceneMode.Additive);
    }

    public IEnumerator LoadInGameScene(LevelData level, PlayerData player)
    {
        const string INGAME = "InGame";
        var loadingScene = SceneManager.LoadSceneAsync(INGAME);
        yield return loadingScene;

#region 인게임 오브젝트 생성
        var runnerObj = new GameObject("Runner");

        runnerObj
            .AddComponent<LevelRunner>()
            .Initialize(level);

        // 플레이어가 초기화될 때 LevelRunner의 점수 배율을 읽으므로 러너 다음에 생성
        SpawnPlayer(player);
        LevelSelector.WatchedAd = false;
#endregion
    }

    /// <summary>
    /// 플레이어 오브젝트를 만들어 시작 위치 (0, -7)에 둡니다. (인게임과 튜토리얼이 함께 사용)
    /// </summary>
    public static PlayerController SpawnPlayer(PlayerData player)
    {
        var playerObj = new GameObject("Player");

        var controller = playerObj.AddComponent<PlayerController>();
        controller.Initialize(player);

        playerObj
            .AddComponent<PlayerAnimation>()
            .GetComponent<Animator>()
            .runtimeAnimatorController = player.AniCon;

        playerObj.transform.position = new Vector3(0f, -7f);

        return controller;
    }

    public void ApplySettings(Settings settings)
    {
        if (DataSaveLoad.SaveSettings(settings))
        {
            GameSettings = settings;
        }
    }
}
