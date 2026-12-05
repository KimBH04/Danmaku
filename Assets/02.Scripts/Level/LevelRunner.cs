using System.Collections.Generic;
using UnityEngine;

public class LevelRunner : MonoBehaviour
{
    [SerializeField] private LevelData data;

    private IEnumerator<StageData> stageEnumerator;

    private StageRunner runner;

    public double LevelScoreMultiplyer => data.ScoreMultiplyer;
    public string LevelName => data.name;

    public void StartLevel()
    {
        if (stageEnumerator.MoveNext())
        {
            GameManager.Instance.Resume();
            StageData data = stageEnumerator.Current;
            runner.Initialize(data);
            runner.StartRun(); 
        }
        else    // 레벨 끝
        {
            GameManager.Instance.LoadSceneAdditive("SummitScore");
        }
    }

    private void Start()
    {
        // 레벨 셀렉터에서 확정한 레벨 데이터 (없으면 직렬화된 값 사용)
        if (LevelSelector.SelectedLevelData != null)
        {
            data = LevelSelector.SelectedLevelData;
        }

        if (data == null)
        {
            Debug.LogError("레벨 데이터가 존재하지 않습니다.");
            return;
        }

        stageEnumerator = data.Stages.GetEnumerator();
        runner = new GameObject("Runner").AddComponent<StageRunner>();
        StartLevel();
    }
}