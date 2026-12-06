using TMPro;
using UnityEngine;

/// <summary>
/// 스태미나 표시. 붙인 오브젝트(ConfirmArea) 안에 텍스트를 만들어
/// "시작할까요?" 박스 바로 위에 두므로 박스와 함께 나타나고 사라진다.
/// </summary>
public class StaminaView : MonoBehaviour
{
    private const float BOX_TOP = 160f; // 박스(Panel) 위쪽 끝: y 100 + 높이 120 / 2
    private const float GAP = 20f;
    private const float HEIGHT = 60f;

    private TextMeshProUGUI label;

    private void Awake()
    {
        GameObject go = new("Stamina", typeof(RectTransform));
        go.layer = gameObject.layer;

        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(transform, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, BOX_TOP + GAP);
        rt.sizeDelta = new Vector2(450f, HEIGHT);

        label = go.AddComponent<TextMeshProUGUI>(); // 기본 폰트 = SuhgungMono12
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 36f;
        label.color = Color.white;
        label.raycastTarget = false;

        Refresh();
    }

    private void Update() => Refresh();

    private void Refresh()
    {
        if (!Stamina.IsLoaded)
        {
            label.text = "남은 부적 불러오는 중...";
            return;
        }

        string text = $"남은 부적 {Stamina.Current}/{Stamina.MAX}";
        if (Stamina.Current < Stamina.MAX)
        {
            System.TimeSpan t = Stamina.TimeToNext;
            text += $"  (+1 {(int)t.TotalMinutes:00}:{t.Seconds:00})";
        }
        label.text = text;
    }
}
