using System;
using UnityEngine;

/// <summary>
/// 플레이어의 잔고(돈)를 관리한다. 화폐 단위는 "홉달러(Hop Dollar)"이고 금액 앞에 "HOPE$"를 붙여 표기한다 (홍콩달러 HK$와 같은 방식).
/// 씬이 바뀌어도 유지되고, 저장 파일에 함께 저장된다.
/// 잔고가 바뀌면 OnBalanceChanged로 알려서 화면(태블릿 HUD 등)이 스스로 갱신하게 한다.
/// </summary>
public class MoneyManager : MonoBehaviour
{
    public static MoneyManager Instance { get; private set; }

    [Tooltip("새 게임을 시작할 때의 잔고")]
    [SerializeField] private int startingBalance = 1000;

    /// <summary>현재 잔고.</summary>
    public int Balance { get; private set; }

    /// <summary>잔고가 바뀌면 호출된다.</summary>
    public event Action OnBalanceChanged;

    private void Awake()
    {
        // 다른 매니저들과 같은 오브젝트(GameManagers)에 붙는다. 씬에 다시 들어와 중복이 생기면
        // 그 오브젝트는 SaveManager가 통째로 지우므로, 여기서는 기존 것을 그대로 쓰기만 한다.
        if (Instance != null && Instance != this) return;

        Instance = this;
        Balance = Mathf.Max(0, startingBalance);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>새 게임을 시작할 때 처음 잔고로 되돌린다.</summary>
    public void ResetBalance()
    {
        SetBalance(startingBalance);
    }

    /// <summary>잔고를 정해진 값으로 바꾼다 (불러오기용). 0보다 작아지지 않는다.</summary>
    public void SetBalance(int amount)
    {
        Balance = Mathf.Max(0, amount);
        OnBalanceChanged?.Invoke();
    }

    /// <summary>돈을 번다. 0 이하의 값은 무시한다.</summary>
    public void Add(int amount)
    {
        if (amount <= 0) return;
        SetBalance(Balance + amount);
    }

    /// <summary>돈을 쓸 수 있는지.</summary>
    public bool CanSpend(int amount)
    {
        return amount >= 0 && Balance >= amount;
    }

    /// <summary>돈을 쓴다. 잔고가 모자라면 아무것도 바꾸지 않고 false.</summary>
    public bool TrySpend(int amount)
    {
        if (!CanSpend(amount)) return false;
        SetBalance(Balance - amount);
        return true;
    }
}
