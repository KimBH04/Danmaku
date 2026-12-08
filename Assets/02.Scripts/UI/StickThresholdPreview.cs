using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 설정 화면의 스틱 임계치 미리보기.
/// 받침을 드래그하면 손잡이가 움직이고, 입력 크기(0~1)가 임계치 이상일 때만 더미 플레이어가 움직입니다.
/// </summary>
public class StickThresholdPreview : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    // 스틱 받침 반지름(176/2) = 실제 게임의 OnScreenStick.movementRange — 이 거리가 입력 1입니다.
    private const float Range = 88f;
    private const float PlayerSpeed = 120f;

    [SerializeField] private RectTransform stickBase;
    [SerializeField] private RectTransform dpadBase;
    [SerializeField] private RectTransform stickHandle;
    [SerializeField] private RectTransform dpadHandle;
    [SerializeField] private TMPro.TMP_Text valueText;
    [SerializeField] private RectTransform thresholdCircle;
    [SerializeField] private RectTransform playArea;
    [SerializeField] private RectTransform dummyPlayer;
    [SerializeField] private Image circleImage;
    [SerializeField] private Color idleColor = new(1f, 0f, 0f, 0.25f);
    [SerializeField] private Color activeColor = new(1f, 0f, 0f, 0.55f);

    private float threshold = Settings.DefaultStickThreshold;
    private Vector2 input;
    private bool dragging;

    private RectTransform Handle => dpadBase.gameObject.activeSelf ? dpadHandle : stickHandle;
    private RectTransform Base => dpadBase.gameObject.activeSelf ? dpadBase : stickBase;

    public void SetMode(Settings.MovementInputMode mode)
    {
        stickBase.gameObject.SetActive(mode == Settings.MovementInputMode.Stick);
        dpadBase.gameObject.SetActive(mode == Settings.MovementInputMode.DPad);
        ResetHandle();
    }

    public void SetThreshold(float value)
    {
        threshold = value;
        // 이동으로 인정되는 영역(임계치 바깥 ~ 가장자리)을 링으로 표시
        thresholdCircle.sizeDelta = Vector2.one * (Range * 2f);
        BuildRing(value);
        if (valueText != null)
        {
            valueText.text = value.ToString("0.00");
        }
    }

    private Texture2D ringTexture;
    private Sprite ringSprite;

    // 안쪽 반지름 비율이 inner인 링 스프라이트를 다시 만듭니다.
    private void BuildRing(float inner)
    {
        const int Size = 128;
        if (ringTexture == null)
        {
            ringTexture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            ringSprite = Sprite.Create(ringTexture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
            circleImage.sprite = ringSprite;
        }

        var pixels = new Color32[Size * Size];
        float c = (Size - 1) * 0.5f;
        float outerR = Size * 0.5f;
        float innerR = outerR * inner;
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                float a = Mathf.Clamp01(outerR - d) * Mathf.Clamp01(d - innerR + 1f);
                pixels[y * Size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }

        ringTexture.SetPixels32(pixels);
        ringTexture.Apply(false);
    }

    private void OnDestroy()
    {
        if (ringSprite != null) Destroy(ringSprite);
        if (ringTexture != null) Destroy(ringTexture);
    }

    public void OnPointerDown(PointerEventData e) => Drag(e);

    public void OnDrag(PointerEventData e) => Drag(e);

    public void OnPointerUp(PointerEventData e) => ResetHandle();

    private void Drag(PointerEventData e)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Base, e.position, e.pressEventCamera, out var local))
        {
            return;
        }

        dragging = true;
        local = Vector2.ClampMagnitude(local, Range);
        Handle.anchoredPosition = local;
        input = local / Range;
    }

    private void ResetHandle()
    {
        dragging = false;
        input = Vector2.zero;
        stickHandle.anchoredPosition = Vector2.zero;
        dpadHandle.anchoredPosition = Vector2.zero;
    }

    private void Awake()
    {
        // 아틀라스에 상하 반전으로 패킹된 스프라이트는 UI Image에서 뒤집혀 보이므로 되돌립니다.
        var img = dummyPlayer.GetComponent<Image>();
        if (img != null && img.sprite != null && img.sprite.packed && img.sprite.packingRotation == SpritePackingRotation.FlipVertical)
        {
            var scale = dummyPlayer.localScale;
            scale.y = -Mathf.Abs(scale.y);
            dummyPlayer.localScale = scale;
        }
    }

    private void OnEnable() => ResetHandle();

    private void Update()
    {
        bool moving = dragging && input.magnitude >= threshold;
        circleImage.color = moving ? activeColor : idleColor;

        if (!moving)
        {
            return;
        }

        var half = (playArea.rect.size - dummyPlayer.rect.size) * 0.5f;
        var pos = dummyPlayer.anchoredPosition + input.normalized * (PlayerSpeed * Time.unscaledDeltaTime);
        pos.x = Mathf.Clamp(pos.x, -half.x, half.x);
        pos.y = Mathf.Clamp(pos.y, -half.y, half.y);
        dummyPlayer.anchoredPosition = pos;
    }
}
