using UnityEngine;
using UnityEngine.UI;

public class LevelSelector : MonoBehaviour
{
    [SerializeField] LevelData[] levels;
    [SerializeField] PlayerData[] playerDatas;

    [SerializeField] GameObject adButton;

    private int selectedLevel;
    private int selectedCharacter;

    public static bool WatchedAd { get; set; } = false;

    /// <summary>마지막으로 확정(Confirm)한 레벨 데이터. 아직 확정 전이면 null</summary>
    public static LevelData SelectedLevelData { get; private set; }

    /// <summary>마지막으로 확정(Confirm)한 플레이어 데이터. 아직 확정 전이면 null</summary>
    public static PlayerData SelectedPlayerData { get; private set; }

    // 도메인 리로드가 꺼져 있으므로 플레이 세션마다 정적 상태 초기화
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        SelectedLevelData = null;
        SelectedPlayerData = null;
    }

    private void Start()
    {
        // "시작할까요?" 오버레이 안에 스태미나 표시 생성
        GameObject confirmArea = GameObject.Find("ConfirmArea");
        if (confirmArea != null && !confirmArea.TryGetComponent<StaminaView>(out _))
            confirmArea.AddComponent<StaminaView>();
    }

    public void SelectLevel(int level)
    {
        Debug.Log(level switch
        {
            0 => "쉬움",
            1 => "보통",
            2 => "어려움",
            _ => nameof(level) + "에 이상한 값",
        });

        selectedLevel = level;
    }

    public void SelectCharacter(int character)
    {
        Debug.Log(character switch
        {
            0 => "백연",
            1 => "유진",
            _ => nameof(character) + "에 이상한 값",
        });

        if (selectedCharacter == character)
        {
            DG.Tweening.DOTween.PlayForward("CONFIRM");
        }
        else
        {
            selectedCharacter = character;

            adButton.SetActive(
                DummyAds.Instance.IsRewardedReady() &&
                !WatchedAd
            );
        }
    }

    public void Confirm()
    {
        // 스태미나 1 사용, 부족하거나 아직 불러오지 못했으면 시작하지 않음
        if (!Stamina.TryUse(1))
        {
            Debug.Log("스태미나 부족");

            // 불러온 뒤인데 부적이 없으면 상점을 띄움 (이미 떠 있으면 다시 열지 않음)
            if (Stamina.IsLoaded && !UnityEngine.SceneManagement.SceneManager.GetSceneByName("Shop").isLoaded)
                GameManager.Instance.LoadSceneAdditive("Shop");
            return;
        }

        SelectedLevelData = levels[selectedLevel];
        SelectedPlayerData = playerDatas[selectedCharacter];
        DummyAnalytics.Log("game_start", "level", SelectedLevelData.name, "character", SelectedPlayerData.name);

        GameManager.Instance.StartCoroutine(GameManager.Instance.LoadInGameScene());
        Debug.Log("시작");
    }

    public void WatchAd()
    {
        DummyAds.Instance.ShowRewarded(earned =>
        {
            if (!earned)
                return;
            
            AdState.Instance.Count("rewarded");
            WatchedAd = true;
            adButton.SetActive(false);
        });
    }

    public void ReturnToTitle()
    {
        UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync("LevelSelect");
    }
}