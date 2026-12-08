using System;

[Serializable]
public struct Settings
{
    public static readonly Settings Default = new()
    {
        BGM = 0.3f,
        SFX = 0.3f,
        Mode = MovementInputMode.Stick,
        Position = MovementInputPosition.Left,
        Above = AboveButton.Slow,
        HUDPos = HUDPosition.Top,
        StickThreshold = DefaultStickThreshold,
    };

    public const float DefaultStickThreshold = 0.3f;
    public const float MinStickThreshold = 0.1f;
    public const float MaxStickThreshold = 0.9f;

    public float BGM;
    public float SFX;

    public MovementInputMode Mode;
    public MovementInputPosition Position;
    public AboveButton Above;
    public HUDPosition HUDPos;

    /// <summary>스틱/십자키 입력이 이 크기(0~1) 이상이어야 이동으로 인정합니다. 예전 저장값(0)은 기본값으로 취급합니다.</summary>
    public float StickThreshold;

    public readonly float EffectiveStickThreshold => StickThreshold <= 0f
        ? DefaultStickThreshold
        : System.Math.Clamp(StickThreshold, MinStickThreshold, MaxStickThreshold);

    public enum MovementInputMode
    {
        Stick,
        DPad,
    }

    public enum MovementInputPosition
    {
        Left,
        Right,
    }

    public enum AboveButton
    {
        Slow,
        Bomb,
    }

    public enum HUDPosition
    {
        Top,
        Down,
    }
}
