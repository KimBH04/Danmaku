using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 일시 정지 패널. 열면 GameManager.Pause, 계속 하기로 닫으면 Resume 합니다.<br/>
/// 처음부터 다시 / 타이틀로는 확인 패널에서 한 번 더 묻습니다.<br/>
/// (timeScale이 0인 동안 열고 닫으므로 페이드는 SetUpdate(true)로 실제 시간 기준)
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class PausePanel : MonoBehaviour
{
    private const string TITLE_SCENE = "Title";
    private const float FADE_SECONDS = 0.15f;

    [Header("Menu")]
    [SerializeField] private GameObject menuGroup;
    [SerializeField] private Button continueButton;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button titleButton;

    [Header("Confirm")]
    [SerializeField] private GameObject confirmGroup;
    [SerializeField] private TMP_Text confirmText;
    [SerializeField] private Button yesButton;
    [SerializeField] private Button noButton;

    private CanvasGroup canvasGroup;
    private Tween fadeTween;

    private bool isOpen;
    private System.Action pendingAction;

    public bool IsOpen => isOpen;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();

        continueButton.onClick.AddListener(Close);
        restartButton.onClick.AddListener(() => AskConfirm("처음부터 다시 할까요?", Restart));
        titleButton.onClick.AddListener(() => AskConfirm("타이틀로 돌아갈까요?", GoToTitle));
        yesButton.onClick.AddListener(() => pendingAction?.Invoke());
        noButton.onClick.AddListener(ShowMenu);

        SetVisible(false);
    }

    private void Start()
    {
        InGameInputHandler.Instance.OnPause += OnPauseInput;
    }

    private void OnDestroy()
    {
        fadeTween?.Kill();

        var input = InGameInputHandler.ExistingInstance;
        if (input != null)
            input.OnPause -= OnPauseInput;
    }

    /// <summary>
    /// Esc 액션: 닫혀 있으면 열고, 확인 패널이면 메뉴로, 메뉴면 계속 하기
    /// </summary>
    private void OnPauseInput()
    {
        if (!isOpen)
            Open();
        else if (confirmGroup.activeSelf)
            ShowMenu();
        else
            Close();
    }

    /// <summary>
    /// 일시 정지 패널을 엽니다. 이미 다른 이유(결과창, 게임 오버, 광고 등)로 멈춰 있으면 열지 않습니다.
    /// </summary>
    public void Open()
    {
        if (isOpen || GameManager.Instance.IsPaused)
            return;

        isOpen = true;
        GameManager.Instance.Pause();

        ShowMenu();
        SetVisible(true);
        canvasGroup.alpha = 0f;
        fadeTween?.Kill();
        fadeTween = canvasGroup.DOFade(1f, FADE_SECONDS).SetUpdate(true);
    }

    /// <summary>계속 하기: 패널을 닫고 게임을 재개합니다.</summary>
    public void Close()
    {
        if (!isOpen)
            return;

        isOpen = false;
        canvasGroup.interactable = false;
        GameManager.Instance.Resume();

        fadeTween?.Kill();
        fadeTween = canvasGroup.DOFade(0f, FADE_SECONDS).SetUpdate(true)
            .OnComplete(() => SetVisible(false));
    }

    private void ShowMenu()
    {
        pendingAction = null;
        menuGroup.SetActive(true);
        confirmGroup.SetActive(false);
    }

    private void AskConfirm(string message, System.Action onYes)
    {
        pendingAction = onYes;
        confirmText.text = message;
        menuGroup.SetActive(false);
        confirmGroup.SetActive(true);
    }

    private void Restart()
    {
        // 지금 씬(InGame)을 다시 불러옵니다. 선택한 레벨·캐릭터는 LevelSelector의 정적 값으로 유지됨
        GameManager.Instance.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void GoToTitle()
    {
        GameManager.Instance.LoadScene(TITLE_SCENE);
    }

    private void SetVisible(bool visible)
    {
        canvasGroup.alpha = visible ? 1f : 0f;
        canvasGroup.interactable = visible;
        canvasGroup.blocksRaycasts = visible;
    }
}
