using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Events;

public class PlayerController : MonoBehaviour
{
    private const int MAX_HP = 500;
    private const int MAX_POWER = 500;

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
        HP = LevelSelector.WatchedAd ? MAX_HP : data.InitialHP;
        Power = data.InitialPower;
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
            return;
        }

        int cnt = BulletCollision.CheckAll(transform.position, BulletTag.Item, 3f, itemParts);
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
        BulletManager.Instance.BulletPatternChain(attacks[Power / 100].BulletPatterns, transform);
        AudioManager.Instance.PlayOneShotSFX(Kind.PlayerShot);
    }

    // ───── StatusManager에서 복사한 로직 ─────

    private Coroutine hitBombCoroutine = null;

    /// <param name="point">더할 체력 (백분율)</param>
    public void AddHP(int point)
    {
        HP = Mathf.Clamp(HP + point, 0, MAX_HP);
        OnHPChanged?.Invoke(HP);
    }

    /// <param name="power">더할 파워 (백분율)</param>
    public void AddPower(int power)
    {
        this.Power = Mathf.Clamp(this.Power + power, 0, MAX_POWER);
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

            OnPlayerDie?.Invoke();
            StatusManager.PlayerDied();

            hitBombCoroutine = null;

            if (HP < 0)
            {
                StatusManager.GameOver();
                HP = data.InitialHP;
                OnHPChanged?.Invoke(HP);
            }
            //else
            {
                transform.position = new(0f, -7f);
                Power = data.InitialPower;
                OnPowerChanged?.Invoke(Power);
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
            yield return new WaitForFixedFrame(duration);
            isInvisibility = false;
            bombCooldown = true;
        }
    }
}
