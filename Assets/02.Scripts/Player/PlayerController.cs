using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Events;

public class PlayerController : MonoBehaviour
{
    private const int MAX_HP = StatusManager.MAX_HP;
    private const int MAX_POWER = StatusManager.MAX_POWER;
    /// <summary>광고 시청 보상: 체력·파워 각각 +2.00 (최대치도 그만큼 늘어남)</summary>
    private const int AD_BONUS = StatusManager.AD_BONUS;


    [SerializeField] private PlayerData data;

    private float speed;
    private float slowSpeed;
    public int HP { get; private set; } = 0;
    public int Power { get; private set; } = 0;
    private BurstData[] attacks;

    private Vector2 move;

    private Rect deadzone = new(0f, 0f, 0f, 0f);

    private bool usedBomb = false;
    private bool bombCooldown = true;
    private bool alive = true;
    private bool isInvisibility = false;

    private readonly List<Bullet> itemParts = new();

    /// <summary>이 높이(월드 y) 이상으로 올라가면 필드의 모든 아이템을 끌어온다</summary>
    [SerializeField] private float autoCollectHeight = 4f;
    /// <summary>끌어오는 중인 아이템 (선 아래로 내려가도 다 모일 때까지 계속 끌어옴)</summary>
    private readonly HashSet<Bullet> collectingItems = new();

    private int atkCooldown = 0;

    public event UnityAction<int> OnInvisibility;
    /// <summary>체력이 바뀔 때 호출. 인자: 현재 체력</summary>
    public event UnityAction<int> OnHPChanged;
    /// <summary>파워 개수가 바뀔 때 호출. 인자: 현재 파워 개수</summary>
    public event UnityAction<int> OnPowerChanged;

    public event UnityAction OnUseBomb;

    public event UnityAction OnPlayerHit;

    public event UnityAction OnPlayerDie;

    private void Start()
    {
        // 레벨 셀렉터에서 확정한 플레이어 데이터 (없으면 직렬화된 값 사용)
        if (LevelSelector.SelectedPlayerData != null)
        {
            data = LevelSelector.SelectedPlayerData;
        }
        speed = data.Speed;
        slowSpeed = data.SlowSpeed;
        int bonus = LevelSelector.WatchedAd ? AD_BONUS : 0;
        HP = Mathf.Clamp(data.InitialHP, 0, MAX_HP) + bonus;
        Power = Mathf.Clamp(data.InitialPower, 0, MAX_POWER) + bonus;
        attacks = data.PlayerAttacks.ToArray();

        UIManager.Instance.SetHPSlider(HP / 100f);
        UIManager.Instance.SetPowerSlider(Power / 100f);

        var deadzoneTr = GameObject.Find("Deadzone").transform;
        Vector2 min = deadzoneTr.Find("Min").position;
        Vector2 max = deadzoneTr.Find("Max").position;
        deadzone = Rect.MinMaxRect(min.x, min.y, max.x, max.y);

        InGameInputHandler.Instance.OnMove += Move;
        InGameInputHandler.Instance.OnUseBomb += Bomb;

        OnHPChanged += hp => UIManager.Instance.SetHPSlider(hp / 100f);
        OnPowerChanged += power => UIManager.Instance.SetPowerSlider(power / 100f);
        OnPowerChanged += _ => RefreshBombButton();
        RefreshBombButton();

        PlaceAutoCollectLine();
    }

    /// <summary>게임 영역 UI(RawImage)의 자식으로 미리 배치한 수집선 이미지. 실행 시 높이만 맞춘다</summary>
    [SerializeField] private RectTransform autoCollectLine;

    /// <summary>
    /// 수집선 이미지를 월드 y = autoCollectHeight 에 해당하는 높이로 옮긴다.
    /// (게임 카메라 뷰포트 → 부모 RawImage uvRect 보정 → 앵커 y)
    /// </summary>
    private void PlaceAutoCollectLine()
    {
        if (autoCollectLine == null)
            return;

        var gameArea = autoCollectLine.parent != null
            ? autoCollectLine.parent.GetComponent<UnityEngine.UI.RawImage>()
            : null;
        if (gameArea == null)
            return;

        Camera gameCamera = null;
        foreach (var cam in FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            if (cam.targetTexture != null && cam.targetTexture == gameArea.texture) { gameCamera = cam; break; }
        }
        if (gameCamera == null)
            return;

        float viewportY = gameCamera.WorldToViewportPoint(new Vector3(0f, autoCollectHeight, 0f)).y;
        Rect uv = gameArea.uvRect;
        float normY = (viewportY - uv.y) / uv.height;

        autoCollectLine.anchorMin = new Vector2(autoCollectLine.anchorMin.x, normY);
        autoCollectLine.anchorMax = new Vector2(autoCollectLine.anchorMax.x, normY);
        autoCollectLine.anchoredPosition = new Vector2(autoCollectLine.anchoredPosition.x, 0f);
    }

    /// <summary>파워가 100 미만이거나 무적(폭탄 쿨다운) 중이면 폭탄 버튼을 비활성화합니다.</summary>
    private void RefreshBombButton()
    {
        UIManager.Instance.SetBombInteractable(bombCooldown && Power >= 100);
    }

    private void FixedUpdate()
    {
        FiexdMove();
        FixedBomb();

        if (BulletCollision.Check(transform.position, BulletTag.Enemy, 0f, out var bullet))
        {
            bullet.IsAlive = false;
            
            if (!isInvisibility)
            {
                Hit();
                isInvisibility = true;
                alive = false;
            }
        }

        Attack();
        InhaleItem();
    }

    private void FiexdMove()
    {
        if (!alive)
        {
            return;
        }

        Vector3 target = move * ((
                InGameInputHandler.Instance.IsSlowMoving
                ? slowSpeed
                : speed
            ) * Time.fixedDeltaTime
        ) + (Vector2)transform.position;

        transform.position = new(
            Mathf.Clamp(target.x, deadzone.xMin, deadzone.xMax),
            Mathf.Clamp(target.y, deadzone.yMin, deadzone.yMax)
        );
    }

    private void FixedBomb()
    {
        if (bombCooldown)
        {
            if (usedBomb && TryUsePower())
            {
                Debug.Log("펑");
                BulletManager.Instance.BulletClearing(transform.position);
                BulletManager.Instance.BurstChain(data.PlayerSpell.Bursts, transform, null);

                AudioManager.Instance.PlayOneShotSFX(Kind.Bomb);
                Camera.main.DOShakePosition(3f, 0.2f, 100);

                // 폭탄 사용 스테이지, 스테이지 시작 후 초, 위치, 피격 직후 사용(데스밤) 여부 (튜토리얼은 기록하지 않음)
                if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Tutorial")
                    DummyAnalytics.Log("player_bomb",
                    "level", LevelSelector.SelectedLevelData != null ? LevelSelector.SelectedLevelData.name : "",
                    "character", data.name,
                    "stage", StageRunner.CurrentStageID,
                    "seconds", StageRunner.CurrentStageID > 0 ? Time.time - StageRunner.StageStartTime : 0f,
                    "x", transform.position.x,
                    "y", transform.position.y,
                    "after_hit", hitBombCoroutine != null);

                if (hitBombCoroutine != null)
                {
                    StopCoroutine(hitBombCoroutine);
                    hitBombCoroutine = null;
                }

                OnUseBomb?.Invoke();

                SetInvisivility(300);
            }
        }

        usedBomb = false;
    }

    private void InhaleItem()
    {
        if (!alive)
        {
            itemParts.ForEach(i => { if (i.IsAlive) i.Velocity = Vector2.down * 2f; });
            itemParts.Clear();
            foreach (var i in collectingItems) { if (i.IsAlive) i.Velocity = Vector2.down * 2f; }
            collectingItems.Clear();
            return;
        }

        // 풀에서 재사용된 탄환(죽었거나 아이템이 아니게 된 것)은 제외
        collectingItems.RemoveWhere(b => !b.IsAlive || (b.Data.Tag & BulletTag.Item) == 0);

        if (transform.position.y >= autoCollectHeight)
        {
            var bullets = BulletManager.Instance.ActiveBullets;
            for (int i = 0; i < bullets.Count; i++)
            {
                var b = bullets[i];
                if (b.IsAlive && (b.Data.Tag & BulletTag.Item) != 0)
                {
                    collectingItems.Add(b);
                }
            }
        }

        BulletCollision.CheckAll(transform.position, BulletTag.Item, 3f, itemParts);
        foreach (var b in collectingItems)
        {
            if (!itemParts.Contains(b)) itemParts.Add(b);
        }

        int cnt = itemParts.Count;
        for (int i = 0; i < cnt; i++)
        {
            var bullet = itemParts[i];
            var vel = (Vector2)transform.position - bullet.Position;
            if (vel.sqrMagnitude <= 0.2f)
            {
                bullet.IsAlive = false;
                if (bullet.Data.Tag == BulletTag.Power)
                {
                    AddPower(1);
                    StatusManager.Instance.AddScore(100);
                }
                else if (bullet.Data.Tag == BulletTag.Life)
                {
                    // 1UP: 하트 한 칸 (1.00)
                    AddHP(100);
                }
                else
                {
                    StatusManager.Instance.AddScore(1000);
                }
                AudioManager.Instance.PlayOneShotSFX(Kind.GetItem);
                continue;
            }

            bullet.Velocity = vel.normalized * 20f;
        }
    }

    private void Move(Vector2 m)
    {
        move = m.normalized;
    }

    private void Bomb()
    {
        usedBomb = true;
    }

    private void Attack()
    {
        if (--atkCooldown > 0 || !alive)
        {
            return;
        }

        atkCooldown = 5;
        BulletManager.Instance.BulletPatternChain(attacks[Mathf.Min(Power / 100, attacks.Length - 1)].BulletPatterns, transform);
        AudioManager.Instance.PlayOneShotSFX(Kind.PlayerShot);
    }

    // ───── StatusManager에서 복사한 로직 ─────

    private Coroutine hitBombCoroutine = null;

    /// <summary>
    /// 회복·획득은 최대치(4)까지만 채웁니다. 광고 보상으로 이미 최대치를 넘었으면 더 늘지 않고, 줄어드는 건 그대로 줄어듭니다.
    /// </summary>
    private static int AddCapped(int current, int amount, int max)
    {
        int cap = Mathf.Max(current, max);
        return Mathf.Clamp(current + amount, 0, cap);
    }

    /// <param name="point">더할 체력 (백분율)</param>
    public void AddHP(int point)
    {
        HP = AddCapped(HP, point, MAX_HP);
        OnHPChanged?.Invoke(HP);
    }

    /// <param name="power">더할 파워 (백분율)</param>
    public void AddPower(int power)
    {
        this.Power = AddCapped(this.Power, power, MAX_POWER);
        OnPowerChanged?.Invoke(this.Power);
    }

    public void Hit()
    {
        hitBombCoroutine ??= StartCoroutine(HitBomb());
        AudioManager.Instance.PlayOneShotSFX(Kind.PlayerHit);
        OnPlayerHit?.Invoke();

        IEnumerator HitBomb()
        {
            yield return new WaitForFixedFrame(18);
            HP -= 100;
            OnHPChanged?.Invoke(HP);

            // 죽은 스테이지, 스테이지 시작 후 초, 위치, 게임 오버 여부 (튜토리얼에서 죽은 건 기록하지 않음)
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Tutorial")
                DummyAnalytics.Log("player_die",
                "level", LevelSelector.SelectedLevelData != null ? LevelSelector.SelectedLevelData.name : "",
                "character", data.name,
                "stage", StageRunner.CurrentStageID,
                "seconds", StageRunner.CurrentStageID > 0 ? Time.time - StageRunner.StageStartTime : 0f,
                "x", transform.position.x,
                "y", transform.position.y,
                "game_over", HP < 0);

            OnPlayerDie?.Invoke();

            hitBombCoroutine = null;

            if (HP < 0)
            {
                // 전면 광고는 목숨을 하나 잃을 때가 아니라 체력이 모두 닳았을 때만 검사
                StatusManager.PlayerDied();
                StatusManager.GameOver();
                HP = data.InitialHP;
                OnHPChanged?.Invoke(HP);
            }
            //else
            {
                transform.position = new(0f, -7f);
                // 파워가 최대치(4) 이상이면 (광고 보상분 포함) 그대로 유지
                if (Power < MAX_POWER)
                {
                    Power = data.InitialPower;
                    OnPowerChanged?.Invoke(Power);
                }
                SetInvisivility(300);
            }
        }
    }

    public bool TryUsePower()
    {
        if (Power < 100)
        {
            return false;
        }

        Power -= 100;
        OnPowerChanged?.Invoke(Power);

        return true;
    }

    private void SetInvisivility(int duration)
    {
        StartCoroutine(Invisibility());
        OnInvisibility?.Invoke(duration);

        IEnumerator Invisibility()
        {
            isInvisibility = true;
            bombCooldown = false;
            alive = true;
            RefreshBombButton();
            yield return new WaitForFixedFrame(duration);
            isInvisibility = false;
            bombCooldown = true;
            RefreshBombButton();
        }
    }
}
