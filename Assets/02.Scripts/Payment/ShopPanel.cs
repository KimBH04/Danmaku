using DG.Tweening;
using UnityEngine;

/// <summary>
/// Shop 씬 전체 패널. LevelSelect 처럼 열릴 때 아래에서 올라오며 페이드 인,
/// 닫을 때 아래로 내려가며 페이드 아웃한 뒤 Shop 씬을 언로드합니다.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class ShopPanel : MonoBehaviour
{
    [SerializeField] private float duration = 0.3f;
    [SerializeField] private float offsetY = -100f;
    [SerializeField] private Ease ease = Ease.OutQuad;

    private CanvasGroup group;
    private RectTransform rect;
    private Sequence sequence;
    private bool closing;

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        rect = (RectTransform)transform;
    }

    private void Start()
    {
        Vector2 target = rect.anchoredPosition;
        rect.anchoredPosition = target + new Vector2(0f, offsetY);
        group.alpha = 0f;

        sequence = DOTween.Sequence()
            .Join(rect.DOAnchorPos(target, duration).SetEase(ease))
            .Join(group.DOFade(1f, duration).SetEase(ease))
            .SetAutoKill(false)
            .SetUpdate(true)
            .SetLink(gameObject)
            .OnRewind(Unload);
    }

    /// <summary>닫기: 연출을 거꾸로 재생하고 끝나면 Shop 씬을 언로드합니다.</summary>
    public void Close()
    {
        if (closing)
            return;

        closing = true;
        group.interactable = false;
        group.blocksRaycasts = false;

        if (sequence == null || !sequence.IsActive())
            Unload();
        else
            sequence.PlayBackwards();
    }

    private void Unload()
    {
        if (!closing)
            return;

        sequence?.Kill();
        UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync("Shop");
    }
}
