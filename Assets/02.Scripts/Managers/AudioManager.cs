using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

public class AudioManager : SingletonBehaviour<AudioManager>
{
    protected override bool IsPersistent => true;

    private const string BGM_KEY = "BGM";

    private const string SFX_KEY = "SFX";

    [SerializeField] private AudioMixer master;

    [SerializeField] private AudioSource bgmSource;
    [SerializeField] private AudioSource sfxSource;

    [SerializeField] private KeyValue[] sfxClips;

    [Serializable]
    private class KeyValue
    {
        public Kind SFXKind;
        public AudioClip Clip;
    }

    private readonly Dictionary<Kind, AudioClip> clips = new();

    private readonly bool[] isPlayedInFrame = new bool[10];

    public void SetBGMVolume(float volume)
    {
        master.SetFloat(BGM_KEY,
            Mathf.Log10(
                Mathf.Clamp(volume, 0.0001f, 1f)
            ) * 20f
        );
    }

    public void SetSFXVolume(float volume)
    {
        master.SetFloat(SFX_KEY,
            Mathf.Log10(
                Mathf.Clamp(volume, 0.0001f, 1f)
            ) * 20f
        );
    }
    
    public void PlayBGM(AudioClip clip)
    {
        bgmSource.clip = clip;
        bgmSource.Play();
    }

    public void StopBGM()
    {
        bgmSource.Stop();
    }

    public void PlayOneShotSFX(AudioClip clip)
    {
        sfxSource.PlayOneShot(clip);
    }

    public void PlayOneShotSFX(Kind kind)
    {
        if (!clips.TryGetValue(kind, out var clip))
        {
            Debug.LogError("없음: " + kind);
            return;
        }

        if (isPlayedInFrame[(int)kind])
        {
            return;
        }

        // 같은 종류가 이미 MAX_VOICES_PER_KIND개 재생 중이면 건너뜀 (탄이 많을 때 가상 채널 고갈 방지)
        double now = AudioSettings.dspTime;
        var ends = playingEnds[(int)kind];
        int slot = -1;
        for (int i = 0; i < MAX_VOICES_PER_KIND; i++)
        {
            if (ends[i] <= now)
            {
                slot = i;
                break;
            }
        }
        if (slot < 0)
        {
            return;
        }

        float pitch = Mathf.Max(0.01f, Mathf.Abs(sfxSource.pitch));
        ends[slot] = now + clip.length / pitch;

        isPlayedInFrame[(int)kind] = true;
        sfxSource.PlayOneShot(clip);
    }

    /// <summary>한 종류의 효과음이 동시에 재생될 수 있는 최대 개수</summary>
    private const int MAX_VOICES_PER_KIND = 4;

    /// <summary>종류별로 재생 중인 소리가 끝나는 dspTime</summary>
    private readonly double[][] playingEnds = CreatePlayingEnds();

    private static double[][] CreatePlayingEnds()
    {
        var arr = new double[10][];
        for (int i = 0; i < arr.Length; i++)
        {
            arr[i] = new double[MAX_VOICES_PER_KIND];
        }
        return arr;
    }

    protected override void Awake()
    {
        base.Awake();

        int len = sfxClips.Length;
        for (int i = 0; i < len; i++)
        {
            var kv = sfxClips[i];
            if (!clips.TryAdd(kv.SFXKind, kv.Clip))
            {
                Debug.LogError("겹침: " + kv.SFXKind);
            }
        }
    }

    private void Start()
    {
        SetBGMVolume(GameManager.Instance.GameSettings.BGM);
        SetSFXVolume(GameManager.Instance.GameSettings.SFX);
    }

    private void FixedUpdate()
    {
        for (int i = 0; i < 10; i++)
        {
            isPlayedInFrame[i] = false;
        }
    }
}

public enum Kind
{
    EnemyShot,
    PlayerShot,
    EnemyHit,
    EnemyDie,
    PlayerHit,
    GetItem,
    Bomb,
    PowerUp,
    Enter,
    Exit,
}