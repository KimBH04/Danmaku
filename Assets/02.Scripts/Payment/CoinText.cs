using TMPro;
using UnityEngine;

/// <summary>보유 코인(<see cref="DummyIAP.Coins"/>)을 표시합니다.</summary>
[RequireComponent(typeof(TMP_Text))]
public class CoinText : MonoBehaviour
{
    private TMP_Text text;

    private void Start()
    {
        text = GetComponent<TMP_Text>();
        DummyIAP.OnChanged += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        DummyIAP.OnChanged -= Refresh;
    }

    private void Refresh()
    {
        if (this == null)
            return;
        text.text = $"{DummyIAP.Coins:N0} 코인";
    }
}
