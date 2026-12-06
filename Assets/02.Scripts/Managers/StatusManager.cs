using DG.Tweening;
using UnityEngine;
using UnityEngine.Events;

public class StatusManager : SingletonBehaviour<StatusManager>
{
    /// <summary>체력 최대치 (백분율, 500 = 5.00)</summary>
    public const int MAX_HP = 500;
    /// <summary>파워 최대치 (백분율, 500 = 5.00)</summary>
    public const int MAX_POWER = 500;

    [SerializeField] private PlayerController player;
    
    [SerializeField] private UnityEvent<int> updateCurrentScore;

    [SerializeField] private UnityEvent<int> updateHighScore;

    [SerializeField] private UnityEvent onPlayerHit;

    [SerializeField] private UnityEvent onUseBomb;

    [SerializeField] private UnityEvent onPlayerDie;

    [SerializeField] private UnityEvent onGameOver;

    public event UnityAction<int> UpdateCurrentScore
    {
        add => updateCurrentScore.AddListener(value);
        remove => updateCurrentScore.RemoveListener(value);
    }

    public event UnityAction<int> UpdateHighScore
    {
        add => updateHighScore.AddListener(value);
        remove => updateHighScore.RemoveListener(value);
    }

    public event UnityAction OnPlayerHit
    {
        add => onPlayerHit.AddListener(value);
        remove => onPlayerHit.RemoveListener(value);
    }

    public event UnityAction OnUseBomb
    {
        add => onUseBomb.AddListener(value);
        remove => onUseBomb.RemoveListener(value);
    }

    public event UnityAction OnPlayerDie
    {
        add => onPlayerDie.AddListener(value);
        remove => onPlayerDie.RemoveListener(value);
    }

    public event UnityAction OnGameOver
    {
        add => onGameOver.AddListener(value);
        remove => onGameOver.RemoveListener(value);
    }

    private static int currentScore = 0;
    private static int highScore = 0;

    private double scoreMultiplyer;
    private string levelName;

    public static int TotalScore { get; private set; }
    public static bool IsPlayerDie { get; private set; } = false;

    private static int adCount = 2;

    public void Initialize(double multi, string level)
    {
        TotalScore = 0;
        scoreMultiplyer = multi;
        levelName = level;
    }

    public void AddScore(int point)
    {
        currentScore += point;
        updateCurrentScore.Invoke(currentScore);
        
        if (highScore < currentScore)
        {
            highScore = currentScore;
            updateHighScore.Invoke(highScore);
        }

        TotalScore = currentScore;
    }

    public void CalculateResultScore(int stageID)
    {
        var level = LevelSelector.SelectedLevelData;
        var hp = player.HP * 10;
        var power = player.Power * 10;
        var stage = stageID * 10000;
        var total = (int)((hp + power + stage) * level.ScoreMultiplyer);
        AddScore(total);

        UIManager.Instance.SetHPResultScore(hp);
        UIManager.Instance.SetPowerResultScore(power);
        UIManager.Instance.SetStageResultScore(stage);
        UIManager.Instance.SetLevelResultScore(level.name, level.ScoreMultiplyer, total);
    }

    public void Retry()
    {
        if (adCount-- > 0)
        {
            Retry();
        }
        else
        {
            adCount = 2;
            AdState.Instance.Count("interstitial");
            DummyAds.Instance.ShowInterstitial(Retry);
        }

        void Retry()
        {
            Start();
            GameManager.Instance.Resume();
            FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include).transform.position = new Vector3(0f, -7f);
        }
    }

    private void Start()
    {
        TotalScore = currentScore = 0;
        highScore = DataSaveLoad.HighScore;
        IsPlayerDie = false;

        updateCurrentScore.Invoke(currentScore);
        UIManager.Instance.SetHighScoreText(highScore);
    }

    /// <summary>
    /// 체력이 모두 소진되면 게임을 멈추고 결과창을 띄웁니다.
    /// </summary>
    public static void GameOver()
    {
        IsPlayerDie = true;

        SaveHighScore();
        if (adCount == 0)
        {
            if (DummyAds.Instance.IsInterstitialReady())
            {
                UIManager.Instance.SetRetryText("계속 하기 (광고 시청)");
            }
            else
            {
                UIManager.Instance.SetRetryText("광고가 준비되지\n않았습니다.");
                UIManager.Instance.SetRetryButtonInteractable(false);
            }
        }
        else
        {
            UIManager.Instance.SetRetryText($"계속 하기 ({adCount} 회)");
        }

        GameManager.Instance.Pause();
        GameManager.Instance.LoadSceneAdditive("SummitScore");
    }

    /// <summary>
    /// 저장된 최고 점수보다 높을 때만 저장합니다. (Initialize 전이라 highScore가 0이어도 기존 기록 보존)
    /// </summary>
    private static void SaveHighScore()
    {
        if (highScore > DataSaveLoad.HighScore)
        {
            DataSaveLoad.HighScore = highScore;
        }
    }

    private void OnDisable()
    {
        SaveHighScore();
        updateCurrentScore.RemoveAllListeners();
        updateHighScore.RemoveAllListeners();
        onPlayerHit.RemoveAllListeners();
        onPlayerDie.RemoveAllListeners();
    }

    private void OnDestroy()
    {
        SaveHighScore();
        updateCurrentScore.RemoveAllListeners();
        updateHighScore.RemoveAllListeners();
        onPlayerHit.RemoveAllListeners();
        onPlayerDie.RemoveAllListeners();
    }

    private void OnApplicationQuit()
    {
        SaveHighScore();
        updateCurrentScore.RemoveAllListeners();
        updateHighScore.RemoveAllListeners();
        onPlayerHit.RemoveAllListeners();
        onPlayerDie.RemoveAllListeners();
    }
}