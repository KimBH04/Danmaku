using DG.Tweening;
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(PlayerController))]
public class PlayerAnimation : MonoBehaviour
{
    private static readonly int HashRight = Animator.StringToHash("Right");

    private SpriteRenderer sprite;
    private Animator animator;
    private PlayerController controller;

    private GameObject hitpoint;

    private Tween scaleTween;

    [Header("피격 충격파")]
    [SerializeField] private float hitWaveSpeed = 22.5f;          // 큰 원의 반지름 증가 속도 (유닛/초)
    [SerializeField] private float hitWaveInnerStartRadius = 2f;       // 큰 원의 반지름이 이 값일 때 작은 원 출발
    [SerializeField] private float hitWaveCatchRadius = 20f / 3f;      // 큰 원의 반지름이 이 값이 된 뒤
    [SerializeField] private float hitWaveCatchDelay = 0.25f;     // 이 시간(초)이 지나면 작은 원이 큰 원을 따라잡음
    [SerializeField] private float hitWaveAlpha = 0.5f;
    [SerializeField] private int hitWaveSortingOrder = 100;

    [Header("무적 게이지")]
    [SerializeField] private float gaugeWidth = 1.2f;
    [SerializeField] private float gaugeHeight = 0.12f;
    [SerializeField] private float gaugeOffsetY = -0.9f;

    private GameObject gaugeRoot;
    private SpriteRenderer gaugeFill;
    private Vector3 gaugeFillBaseScale;
    private int gaugeFramesTotal;
    private int gaugeFramesLeft;

    private static Sprite circleSprite;
    private static Sprite barSprite;

    private void Start()
    {
        sprite = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();
        controller = GetComponent<PlayerController>();

        // 레벨 셀렉터에서 확정한 플레이어의 애니메이터 컨트롤러 적용 (없으면 기존 컨트롤러 유지)
        if (LevelSelector.SelectedPlayerData != null)
        {
            animator.runtimeAnimatorController = LevelSelector.SelectedPlayerData.AniCon;
        }

        hitpoint = GameObject.Find("HitPoint");
        hitpoint.transform.parent = transform;
        hitpoint.transform.localPosition = Vector3.zero + Vector3.back * 4;

        InGameInputHandler.Instance.OnMove += ChangeAnimationOnMove;

        controller.OnUseBomb += OnDieAnimationInterrupter;
        controller.OnPlayerHit += OnDieAnimation;
        controller.OnPlayerDie += OnDieAnimationPlayback;

        controller.OnInvisibility += OnInvisibility;
    }

    // 피격·무적 트윈은 AutoKill이 꺼져 있거나 길게 반복되므로, 파괴될 때(씬 전환 등) 직접 끈다
    private void OnDestroy()
    {
        DOTween.Kill(transform);
        if (sprite != null)
            DOTween.Kill(sprite);
    }

    private void ChangeAnimationOnMove(Vector2 move)
    {
        animator.SetInteger(HashRight, move.x switch
        {
            >  1e-4f =>  1,
            < -1e-4f => -1,
            _        =>  0,
        });
    }

    private void FixedUpdate()
    {
        if (gaugeRoot == null || !gaugeRoot.activeSelf) return;

        gaugeFramesLeft--;
        if (gaugeFramesLeft <= 0)
        {
            gaugeRoot.SetActive(false);
            return;
        }
        gaugeFill.transform.localScale = new Vector3(
            gaugeFillBaseScale.x * gaugeFramesLeft / gaugeFramesTotal, gaugeFillBaseScale.y, 1f);
    }

    // 플레이어 바로 아래에 무적 남은 시간을 보여주는 게이지 (자식 오브젝트, 런타임 생성)
    private void ShowInvincibleGauge(int duration)
    {
        if (gaugeRoot == null)
        {
            gaugeRoot = new GameObject("InvincibleGauge");
            gaugeRoot.transform.SetParent(transform, false);
            gaugeRoot.transform.localPosition = new Vector3(-gaugeWidth * 0.5f, gaugeOffsetY, 0f);

            var back = new GameObject("Back").AddComponent<SpriteRenderer>();
            back.transform.SetParent(gaugeRoot.transform, false);
            back.transform.localScale = new Vector3(gaugeWidth, gaugeHeight, 1f);
            back.sprite = GetBarSprite();
            back.color = new Color(0f, 0f, 0f, 0.6f);
            back.sortingOrder = hitWaveSortingOrder;

            var fill = new GameObject("Fill").AddComponent<SpriteRenderer>();
            fill.transform.SetParent(gaugeRoot.transform, false);
            fill.sprite = GetBarSprite();
            fill.color = new Color(0.4f, 0.9f, 1f, 0.9f);
            fill.sortingOrder = hitWaveSortingOrder + 1;
            gaugeFill = fill;
            // 채움은 폭 gaugeWidth 기준으로 스케일 (부모 스케일 대신 직접 지정)
            fill.transform.localScale = Vector3.one;
            gaugeFillBaseScale = new Vector3(gaugeWidth, gaugeHeight, 1f);
        }

        gaugeFramesTotal = Mathf.Max(1, duration);
        gaugeFramesLeft = gaugeFramesTotal;
        gaugeRoot.SetActive(true);
        gaugeFill.transform.localScale = gaugeFillBaseScale;
    }

    // 왼쪽 피벗, 가로 1 유닛짜리 흰색 막대 스프라이트
    private static Sprite GetBarSprite()
    {
        if (barSprite != null) return barSprite;
        var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        barSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0f, 0.5f), 1f);
        return barSprite;
    }

    private void OnInvisibility(int duration)
    {
        ShowInvincibleGauge(duration);

        float fadeTime = 0.1f;
        float time = duration / 60f - 0.5f;
        int loop = Mathf.FloorToInt(time / fadeTime);
        sprite.DOFade(0.8f, 0.5f)
            .OnComplete(() =>
                sprite.DOFade(0.1f, fadeTime)
                    .SetEase(Ease.Linear)
                    .SetLoops(loop, LoopType.Yoyo)
                    .SetDelay(time - loop)
                    .OnComplete(() => sprite.color = Color.white)
            );
    }

    private void OnDieAnimation()
    {
        PlayHitWave();
        scaleTween = transform.DOScale(new Vector3(0f, 2f, 1f), 0.3f).SetAutoKill(false);
        sprite.DOFade(0f, 0.3f).SetAutoKill(false);
    }

    private void OnDieAnimationPlayback()
    {
        scaleTween?.PlayBackwards();
        scaleTween = null;
    }

    private void OnDieAnimationInterrupter()
    {
        scaleTween?.Kill();
        scaleTween = null;
        transform.localScale = Vector3.one;
    }

    // 흰 원이 퍼지고, 절반 시간 뒤 2배 속도의 원(마스크)이 따라와 흰 원을 완전히 덮으면 사라진다.
    private void PlayHitWave()
    {
        var sprite = GetCircleSprite();
        var root = new GameObject("HitWave");
        root.transform.position = new Vector3(transform.position.x, transform.position.y, transform.position.z);

        var outerObj = new GameObject("Outer");
        outerObj.transform.SetParent(root.transform, false);
        outerObj.transform.localScale = Vector3.zero;
        var outer = outerObj.AddComponent<SpriteRenderer>();
        outer.sprite = sprite;
        outer.color = new Color(1f, 1f, 1f, hitWaveAlpha);
        outer.sortingOrder = hitWaveSortingOrder;
        outer.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;

        var innerObj = new GameObject("Inner");
        innerObj.transform.SetParent(root.transform, false);
        innerObj.transform.localScale = Vector3.zero;
        var inner = innerObj.AddComponent<SpriteMask>();
        inner.sprite = sprite;

        // 큰 원: 반지름 = speed * t, 작은 원: startTime에 출발해 catchTime에 큰 원과 같은 크기가 됨
        float startTime = hitWaveInnerStartRadius / hitWaveSpeed;
        float catchTime = hitWaveCatchRadius / hitWaveSpeed + hitWaveCatchDelay;
        float finalDiameter = 2f * hitWaveSpeed * catchTime;
        Vector3 full = new Vector3(finalDiameter, finalDiameter, 1f);
        DOTween.Sequence()
            .Append(outerObj.transform.DOScale(full, catchTime).SetEase(Ease.Linear))
            .Insert(startTime, innerObj.transform.DOScale(full, catchTime - startTime).SetEase(Ease.Linear))
            .SetLink(root)
            .OnComplete(() => Destroy(root));
    }

    // 지름 1 유닛짜리 원 스프라이트를 런타임에 한 번 만들어 공유
    private static Sprite GetCircleSprite()
    {
        if (circleSprite != null) return circleSprite;
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = x + 0.5f - r, dy = y + 0.5f - r;
            float a = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy));
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        circleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return circleSprite;
    }
}
