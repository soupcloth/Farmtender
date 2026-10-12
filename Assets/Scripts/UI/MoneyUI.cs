using TMPro;
using UnityEngine;

/// <summary>
/// 현재 잔고를 글자로 보여준다 (오른쪽 위 태블릿 HUD의 잔고 줄).
/// 잔고가 바뀔 때만 MoneyManager의 알림을 받아 갱신한다.
/// </summary>
[RequireComponent(typeof(TextMeshProUGUI))]
public class MoneyUI : MonoBehaviour
{
    [Tooltip("금액 뒤에 붙는 화폐 단위")]
    [SerializeField] private string unit = "G";

    private TextMeshProUGUI moneyText;
    private MoneyManager subscribed;

    private void Start()
    {
        moneyText = GetComponent<TextMeshProUGUI>();
        Subscribe();
        Refresh();
    }

    private void Update()
    {
        // MoneyManager가 나중에 준비되는 경우(실행 순서)를 대비해, 연결될 때까지만 확인한다
        if (subscribed == null && MoneyManager.Instance != null)
        {
            Subscribe();
            Refresh();
        }
    }

    private void Subscribe()
    {
        if (MoneyManager.Instance == null || subscribed == MoneyManager.Instance) return;

        subscribed = MoneyManager.Instance;
        subscribed.OnBalanceChanged += Refresh;
    }

    private void Refresh()
    {
        if (moneyText == null) return;

        int balance = MoneyManager.Instance != null ? MoneyManager.Instance.Balance : 0;
        moneyText.text = balance.ToString("N0") + " " + unit; // 예: 1,000 G
    }

    private void OnDestroy()
    {
        if (subscribed != null) subscribed.OnBalanceChanged -= Refresh;
    }
}
