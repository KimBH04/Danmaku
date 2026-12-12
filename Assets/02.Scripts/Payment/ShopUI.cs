using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shop 씬의 상품 칸 하나.<br/>
/// <see cref="coinCost"/>가 0이면 <see cref="DummyIAP"/>로 <see cref="productId"/>를 현금 결제하고,
/// 0보다 크면 코인 <see cref="coinCost"/>개로 부적(스태미나) <see cref="staminaAmount"/>개를 삽니다.
/// </summary>
public class ShopUI : MonoBehaviour
{
    public const string NO_ADS = "no_ads";

    [SerializeField] private string productId = NO_ADS;
    [Header("코인 상품 (coinCost > 0 이면 현금 결제 대신 코인으로 구매)")]
    [SerializeField] private int coinCost;
    [SerializeField] private int staminaAmount;
    [Header("UI")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text priceText;
    [SerializeField] private Button buyButton;

    private bool IsCoinItem => coinCost > 0;
    private bool spending;

    private void Start()
    {
        buyButton.onClick.AddListener(Buy);
        DummyIAP.OnChanged += Refresh;
        Stamina.OnChanged += OnStaminaChanged;
        Refresh();
    }

    private void OnDestroy()
    {
        DummyIAP.OnChanged -= Refresh;
        Stamina.OnChanged -= OnStaminaChanged;
    }

    private void OnStaminaChanged(int current, int max) => Refresh();

    private void Buy()
    {
        if (IsCoinItem)
        {
            if (spending || !Stamina.IsLoaded)
                return;

            spending = true;
            Refresh();
            DummyIAP.Spend(coinCost, ok =>
            {
                spending = false;
                DummyAnalytics.Log("coin_spend", "amount", coinCost, "item", "stamina", "count", staminaAmount, "success", ok, "coins_left", DummyIAP.Coins);
                if (ok)
                    Stamina.Add(staminaAmount);
                else
                    Debug.Log("코인 부족 또는 저장 실패");
                Refresh();
            });
            return;
        }

        DummyIAP.Buy(productId, result =>
        {
            if (result.state != PurchaseState.Success)
                Debug.Log("구매 안 됨: " + result.message);
            Refresh();
        });
    }

    private void Refresh()
    {
        if (this == null)
            return;

        if (IsCoinItem)
        {
            titleText.text = $"부적 {staminaAmount}개";
            priceText.text = $"{coinCost}코인";
            buyButton.interactable = !spending && DummyIAP.IsReady && Stamina.IsLoaded && DummyIAP.Coins >= coinCost;
            return;
        }

        var product = DummyIAP.IsReady ? DummyIAP.GetProduct(productId) : null;
        if (product != null)
            titleText.text = product.title;

        if (DummyIAP.IsOwned(productId))
        {
            priceText.text = "구매 완료";
            buyButton.interactable = false;
        }
        else
        {
            priceText.text = product != null ? product.price : "불러오는 중";
            buyButton.interactable = product != null;
        }
    }
}
