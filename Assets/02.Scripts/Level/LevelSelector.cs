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
        GameManager.Instance.StartCoroutine(
            GameManager.Instance.LoadInGameScene(
                levels[selectedLevel],
                playerDatas[selectedCharacter]
            )
        );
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