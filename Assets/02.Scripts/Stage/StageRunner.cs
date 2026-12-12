using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class StageRunner : MonoBehaviour
{
    [SerializeField] private StageData data;

    private readonly UnityEvent onStageStart = new();

    private readonly UnityEvent onStageEnd = new();

    public event UnityAction OnStageStart
    {
        add => onStageStart.AddListener(value);
        remove => onStageStart.RemoveListener(value);
    }

    public event UnityAction OnStageEnd
    {
        add => onStageEnd.AddListener(value);
        remove => onStageEnd.RemoveListener(value);
    }

    private bool isRunning;

    /// <summary>진행 중인 스테이지 번호 (스테이지 밖, 예: 튜토리얼이면 0)</summary>
    public static int CurrentStageID { get; private set; }
    /// <summary>진행 중인 스테이지를 시작한 <see cref="Time.time"/> (정지 중에는 흐르지 않음)</summary>
    public static float StageStartTime { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        CurrentStageID = 0;
        StageStartTime = 0f;
    }

    public void Initialize(StageData stageData)
    {
        data = stageData;
    }

    public void StartRun()
    {
        // Start 자동 실행 + 에디터 "시작" 버튼 등으로 스테이지가 겹쳐 실행되는 것 방지
        if (isRunning)
        {
            return;
        }

        StartCoroutine(RunStage());

        IEnumerator RunStage()
        {
            isRunning = true;
            CurrentStageID = data.StageID;
            StageStartTime = Time.time;
            onStageStart.Invoke();
            foreach (var phase in data.Phases)
            {
                yield return new WaitForFixedFrame(phase.WaitForFirstEmenyFrame);

                foreach (var chain in phase.EnemyChains)
                {
                    foreach (var pattern in chain.EnemyPatterns)
                    {
                        EnemyManager.Instance.SpawnEnemy(pattern);

                        yield return new WaitForFixedFrame(chain.WaitForNextEmenyFrame);
                    }
                }

                // 보스 칸이 비어 있으면(기본값 Type = Common) 보스 없이 다음 페이즈로
                if (phase.Boss.Type == EnemyType.Common)
                {
                    continue;
                }

                var maybeBoss = EnemyManager.Instance.SpawnEnemy(phase.Boss);
                if (maybeBoss is EnemyBoss boss)
                {
                    yield return boss.BossAlive();
                    UIManager.Instance.SetBossHP(0, 1);
                    UIManager.Instance.BossStatusOff();
                }
                else
                {
                    Debug.LogError(maybeBoss + " is not a boss.");
                }
            }

            yield return new WaitForFixedFrame(300);

            // 클리어도 게임 오버처럼 멈춘 뒤 결과창 표시
            GameManager.Instance.Pause();

            StatusManager.Instance.CalculateResultScore(data.StageID);
            UIManager.Instance.ResultBoardOn();

            onStageEnd.Invoke();
            isRunning = false;
        }
    }

    private void OnDestroy()
    {
        CurrentStageID = 0;
        onStageStart.RemoveAllListeners();
        onStageEnd.RemoveAllListeners();
    }
}
