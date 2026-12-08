using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UIManager : SingletonBehaviour<UIManager>
{
    [Header("Player Status")]
    [SerializeField] private Image hpImgMask;
    [SerializeField] private Image powerImgMask;

    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI highScoreText;

    [Header("Boss Status")]
    [SerializeField] private GameObject bossStatusUIObj;
    [SerializeField] private TextMeshProUGUI bossNameText;
    [SerializeField] private Image bossHPImg;
    [SerializeField] private TMP_Text bossRemainingSpellCountText;
    [SerializeField] private TMP_Text bossRemainingTimeText;

    [Header("Result")]
    [SerializeField] private DOTweenAnimation resultPanelAnimation;
    [SerializeField] private TMP_Text resultScoreText;
    [SerializeField] private TMP_Text resultHighScoreText;

    [SerializeField] private TMP_Text hpScoreText;
    [SerializeField] private TMP_Text powerScoreText;
    [SerializeField] private TMP_Text stageScoreText;
    [SerializeField] private TMP_Text levelLabelText;
    [SerializeField] private TMP_Text levelMultiText;
    [SerializeField] private TMP_Text levelScoreText;

    [Header("Button Arrangement")]
    [SerializeField] private GameObject leftHand;
    [SerializeField] private GameObject rightHand;

    [SerializeField] private GameObject lStick;
    [SerializeField] private GameObject rStick;
    [SerializeField] private GameObject lDpad;
    [SerializeField] private GameObject rDpad;

    [SerializeField] private GameObject lSlowAbove;
    [SerializeField] private GameObject rSlowAbove;
    [SerializeField] private GameObject lBombAbove;
    [SerializeField] private GameObject rBombAbove;
    [SerializeField] private System.Collections.Generic.List<Button> bombButtons;

    [Header("Retry")]
    [SerializeField] private GameObject retryPanel;
    [SerializeField] private Button retryButton;
    [SerializeField] private TMP_Text retryText;
    [SerializeField] private DOTweenAnimation retryPanelAnimation;
    [SerializeField] private Button retryTitleButton;

    private Tween runFillAmount = null;

    protected override void Awake()
    {
        base.Awake();

        // StatusManager 프리팹의 UnityEvent 대상이 비어 있어서, 코드로 직접 연결합니다.
        // (StatusManager가 Initialize 하는 시점보다 먼저 연결돼야 하므로 Start가 아니라 Awake)
        if (ExistingInstance == this)
        {
            var status = StatusManager.Instance;
            status.UpdateCurrentScore += SetScoreText;
            status.UpdateHighScore += SetHighScoreText;
        }
    }

    /// <summary>
    /// 마스크 이미지는 광고 보상까지 포함한 6칸 폭이라, 값 / (기본 최대치 + 광고 보너스) 로 채웁니다.
    /// (기본 최대치 4칸이면 2/3)
    /// </summary>
    private static void FillResourceBar(Image mask, float value, int max)
    {
        mask.fillAmount = Mathf.Clamp01(value * 100f / (max + StatusManager.AD_BONUS));
    }

    private void OnDestroy()
    {
        runFillAmount?.Kill();

        var status = StatusManager.ExistingInstance;
        if (status != null)
        {
            status.UpdateCurrentScore -= SetScoreText;
            status.UpdateHighScore -= SetHighScoreText;
        }
    }

    private void Start()
    {
        bossHPImg.fillAmount = 0f;
        bossStatusUIObj.SetActive(false);
        resultPanelAnimation.DORewindAllById("RESULT");

        var settings = GameManager.Instance.GameSettings;

        bool left = settings.Position == Settings.MovementInputPosition.Left;
        leftHand.SetActive(left);
        rightHand.SetActive(!left);

        bool stick = settings.Mode == Settings.MovementInputMode.Stick;
        lStick.SetActive(stick);
        rStick.SetActive(stick);
        lDpad.SetActive(!stick);
        rDpad.SetActive(!stick);

        bool slowUp = settings.Above == Settings.AboveButton.Slow;
        lSlowAbove.SetActive(slowUp);
        rSlowAbove.SetActive(slowUp);
        lBombAbove.SetActive(!slowUp);
        rBombAbove.SetActive(!slowUp);
    }

    public void SetBombButton(bool active)
    {
        bombButtons.ForEach(b => b.gameObject.SetActive(active));
    }

    /// <summary>폭탄 버튼의 누를 수 있음 여부 (파워 부족·무적 중에는 false)</summary>
    public void SetBombInteractable(bool interactable)
    {
        bombButtons.ForEach(b => { if (b != null) b.interactable = interactable; });
    }

    /// <param name="hp">체력 소수 값 (0 ~ 4, 광고 보상 시 6)</param>
    public void SetHPSlider(float hp)
    {
        FillResourceBar(hpImgMask, hp, StatusManager.MAX_HP);
    }

    /// <param name="power">파워 소수 값 (0 ~ 4, 광고 보상 시 6)</param>
    public void SetPowerSlider(float power)
    {
        FillResourceBar(powerImgMask, power, StatusManager.MAX_POWER);
    }

    public void SetScoreText(int score)
    {
        resultScoreText.text = scoreText.text = score.ToString("#,##0");
    }

    public void SetHighScoreText(int score)
    {
        resultHighScoreText.text = highScoreText.text = score.ToString("#,##0");
    }

    public void BossStatusOn()
    {
        bossStatusUIObj.SetActive(true);
    }

    public void BossStatusOff()
    {
        bossStatusUIObj.SetActive(false);
    }

    public void SetBossName(string name)
    {
        bossNameText.text = name;
    }

    public void SetBossHP(int current, int max)
    {
        runFillAmount?.Kill();
        runFillAmount = bossHPImg.DOFillAmount((float) current / max, 0.4f);
    }

    public void SetBossRemainingSpellCount(int count)
    {
        bossRemainingSpellCountText.text = $"남은 스펠 수: {count}";
    }

    // 남은 시간이 이 값(초) 이하면 타이머를 경고색으로 표시
    private const float TIME_WARNING_SECONDS = 10f;
    [SerializeField] private Color timeWarningColor = Color.red;
    private Color? timeNormalColor;

    public void SetBossRemainingTime(float remaining)
    {
        bossRemainingTimeText.text = $"{remaining:0.00}";

        // 원래 색은 처음 한 번만 기억 (다음 스펠에서 시간이 다시 차면 원래 색으로)
        timeNormalColor ??= bossRemainingTimeText.color;
        bossRemainingTimeText.color = remaining <= TIME_WARNING_SECONDS
            ? timeWarningColor
            : timeNormalColor.Value;
    }

    public void ResultBoardOn()
    {
        resultPanelAnimation.DOPlayForwardById("RESULT");
        var cg = resultPanelAnimation.GetComponent<CanvasGroup>();
        cg.interactable = true;
        cg.blocksRaycasts = true;
    }

    public void SetHPResultScore(int score)
    {
        hpScoreText.text = score.ToString("#,##0");
    }

    public void SetPowerResultScore(int score)
    {
        powerScoreText.text = score.ToString("#,##0");
    }

    public void SetStageResultScore(int score)
    {
        stageScoreText.text = score.ToString("#,##0");
    }

    public void SetLevelResultScore(string levelName, double multiplyer, int finalScore)
    {
        levelLabelText.text = $"{levelName} Rank";
        levelMultiText.text = $"* {multiplyer:0.##}";
        levelScoreText.text = $"= {finalScore:#,##0}";
    }

    public void OpenRetryPanel()
    {
        retryPanel.SetActive(true);
    }

    /// <summary>
    /// 리트라이 패널을 닫습니다. 패널 애니메이션을 재생하고, 닫히는 동안 두 버튼을 잠급니다.<br/>
    /// (애니메이션이 끝나면 onComplete에서 패널을 끄고 계속 하기 버튼을 다시 켭니다)
    /// </summary>
    public void CloseRetryPanel()
    {
        retryPanelAnimation.DOPlay();
        retryButton.interactable = false;
        retryTitleButton.interactable = false;
    }

    public void SetRetryButtonInteractable(bool active)
    {
        retryButton.interactable = active;
    }

    public void SetRetryText(string bracketText)
    {
        retryText.text = bracketText;
    }
}