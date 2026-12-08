using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Pool;
using UnityEngine.Serialization;

public class BulletManager : SingletonBehaviour<BulletManager>
{
    [field: SerializeField]
    public BulletPattern PowerItemPattern { get; private set; }

    [field: SerializeField]
    public BulletPattern ScoreItemPattern { get; private set; }

    // 보스 처치 시 하나 떨어지는 1UP 아이템
    [field: SerializeField]
    public BulletPattern LifeItemPattern { get; private set; }

    [field: SerializeField, FormerlySerializedAs("deadzoneMinTr")]
    public Transform DeadzoneMinTr { get; private set; }

    [field: SerializeField, FormerlySerializedAs("deadzoneMaxTr")]
    public Transform DeadzoneMaxTr { get; private set; }

    private Rect deadzone = new(0f, 0f, 0f, 0f);

    private readonly ObjectPool<Bullet> bulletPool = new(
        () => new(),                // Create
        b  => b.Clear(),            // Get
        b  => b.IsAlive = false,    // Release
        defaultCapacity: 1024,
        maxSize: 4096
    );

    private readonly List<Bullet> activeBullets = new(1024);

    public IReadOnlyList<Bullet> ActiveBullets => activeBullets;

    public void BulletClearing(Vector2 presentPosition)
    {
        StartCoroutine(Clearing());

        IEnumerator Clearing()
        {
            List<Bullet> collisions = new(10);
            float radius = 1f;
            while (radius <= 25f)
            {
                var cnt = BulletCollision.CheckAll(presentPosition, BulletTag.Enemy, radius, collisions);
                for (int i = 0; i < cnt; i++)
                {
                    collisions[i].IsAlive = false;
                }
                radius *= 1.02f;
                yield return GameManager.WaitForFixedUpdate;
            }
        }
    }

    public void RemoveAllBullets()
    {
        int count = activeBullets.Count;
        for (int i = 0; i < count; i++)
        {
            var bullet = activeBullets[i];
            if (!bullet.IsAlive || bullet.Data.Tag != BulletTag.Enemy)
            {
                continue;
            }

            bullet.IsAlive = false;
            SpawnBullet(ScoreItemPattern, bullet.Position);
        }
    }

    public void SpawnBullet(BulletPattern pattern, Transform presenter)
    {
        var bullet = bulletPool.Get();
        bullet.Initialize(pattern, presenter.position);
        bullet.Start();

        activeBullets.Add(bullet);
    }

    public void SpawnBullet(BulletPattern pattern, Vector2 position)
    {
        var bullet = bulletPool.Get();
        bullet.Initialize(pattern, position);
        bullet.Start();

        activeBullets.Add(bullet);
    }

    public void SpawnPowerItem(Transform presenter)
    {
        SpawnBullet(PowerItemPattern, presenter);
    }

    public void SpawnScoreItem(Transform presenter)
    {
        SpawnBullet(ScoreItemPattern, presenter);
    }

    public void SpawnLifeItem(Transform presenter)
    {
        SpawnBullet(LifeItemPattern, presenter);
    }

    public Coroutine BulletPatternChain(IEnumerable<BulletPattern> patterns, Transform presenter) =>
        StartCoroutine(SpawnBulletChain(patterns, presenter));

    public Coroutine BurstChain(IEnumerable<BurstData> bursts, Transform presenter, UnityAction onEnd)
    {
        return StartCoroutine(Chain());

        IEnumerator Chain()
        {
            foreach (var burst in bursts)
            {
                // 대기 시간이 있는 버스트만 이동 (0이면 발사 전용 버스트로 보고 위치 유지), 등속 이동
                if (burst.WaitForFrame > 0)
                {
                    presenter.DOMove(burst.PresentPosition, GameManager.FrameToSecond(burst.WaitForFrame))
                        .SetEase(Ease.Linear)
                        .SetLink(presenter.gameObject);
                }

                var bullet = SpawnBulletChain(burst.BulletPatterns, presenter);
                while (bullet.MoveNext())
                    yield return bullet.Current;

                if (burst.WaitForFrame > 0)
                {
                    yield return new WaitForFixedFrame(burst.WaitForFrame);
                }
            }

            onEnd?.Invoke();
        }
    }

    private IEnumerator SpawnBulletChain(IEnumerable<BulletPattern> patterns, Transform presenter)
    {
        foreach (var pattern in patterns)
        {
            SpawnBullet(pattern, presenter);
            if (pattern.BulletData.Tag == BulletTag.Enemy)
            {
                AudioManager.Instance.PlayOneShotSFX(Kind.EnemyShot);
            }

            if (pattern.WaitForFrame > 0)
            {
                yield return new WaitForFixedFrame(pattern.WaitForFrame);
            }
        }
    }

    protected override void Awake()
    {
        base.Awake();

        if (DeadzoneMinTr != null && DeadzoneMaxTr != null)
        {
            var min = DeadzoneMinTr.position;
            var max = DeadzoneMaxTr.position;
            deadzone = new(
                min,
                max - min
            );
        }
        else
        {
            Debug.LogWarning("[BulletManager] 데드존 트랜스폼이 연결되지 않았습니다.", this);
        }

        for (int i = 0; i < 1024; i++)
        {
            bulletPool.Release(new());
        }
    }

    private void FixedUpdate()
    {
        HandleBulletsInFrame();
    }

    private void HandleBulletsInFrame()
    {
        int cnt = activeBullets.Count;
        int last = 0;
        for (int i = 0; i < cnt; i++)
        {
            var bullet = activeBullets[i];
            if (bullet.IsAlive && BulletValidation(bullet))
            {
                bullet.Update();
                activeBullets[last++] = activeBullets[i];
            }
            else
            {
                bulletPool.Release(bullet);
            }
        }

        activeBullets.RemoveRange(last, cnt - last);

        BulletCollision.Rebuild(activeBullets, deadzone);
    }

    private bool BulletValidation(Bullet bullet)
    {
        // todo: 보스가 처치되었을 때 제거
        return deadzone.Contains(bullet.Position);
    }
}
