using System;
using UnityEngine;

public class DatabaseAPI : MonoBehaviour
{
    public void PostScore(int score, Action<bool> onDone)
    {
        StartCoroutine(DataSaveLoad.PostScore(score, onDone));
    }

    public void GetScores(Action<ScoreEntry[]> onDone)
    {
        StartCoroutine(DataSaveLoad.GetScores(onDone));
    }
}