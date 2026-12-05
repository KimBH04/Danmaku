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

    private void ChangeAnimationOnMove(Vector2 move)
    {
        animator.SetInteger(HashRight, move.x switch
        {
            >  1e-4f =>  1,
            < -1e-4f => -1,
            _        =>  0,
        });
    }

    private void OnInvisibility(int duration)
    {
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
}
