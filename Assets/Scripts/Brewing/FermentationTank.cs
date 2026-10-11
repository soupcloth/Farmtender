using System;
using TMPro;
using UnityEngine;

public enum TankState
{
    Empty,      // 비어 있음 (원액을 받을 수 있음)
    Receiving,  // 호스로 원액을 받는 중 (이송 연출 동안 다른 솥이 고르지 못하게 예약)
    Fermenting, // 발효 중
    Ready       // 발효 완료 (플레이어가 수확)
}

/// <summary>
/// 발효통. InjectWort()로 원액을 넣으면 발효가 시작되고,
/// 끝나면 플레이어가 상호작용해서 결과물을 인벤토리로 받는다.
/// 솥과 마찬가지로 각 통이 자기 타이머를 가지므로 여러 통이 동시에 발효할 수 있다.
/// </summary>
public class FermentationTank : MonoBehaviour, IInteractable
{
    [Tooltip("통 번호 (예: T01). 표시 이름은 현재 언어로 '발효통 T01' / 'TANK T01'이 된다")]
    public string tankId = "01";

    [SerializeField] private TextMeshPro statusLabel; // 통 앞에 항상 보이는 현재 상태

    public TankState State { get; private set; } = TankState.Empty;
    public WortData Wort { get; private set; }
    // 발효가 끝나는 시각 (누적 게임 분, BrewingUtil.NowMinutes 기준)
    private double finishMinute;

    /// <summary>발효가 끝나는 시각 (저장용).</summary>
    public double FinishMinute => finishMinute;

    /// <summary>발효가 끝날 때까지 남은 게임 시간(분). 발효 중이 아니면 0.</summary>
    public float RemainingMinutes =>
        State == TankState.Fermenting ? (float)Math.Max(0.0, finishMinute - BrewingUtil.NowMinutes) : 0f;
    public bool IsEmpty => State == TankState.Empty;

    /// <summary>현재 언어의 표시 이름.</summary>
    public string DisplayName => BrewingUtil.F("brew_tank", tankId);

    public event Action<FermentationTank> StateChanged;

    // 상태 글자는 "상태 / 남은 분 / 언어"가 바뀔 때만 다시 만든다 (매 프레임 문자열을 만들지 않게)
    private int lastLabelStamp = int.MinValue;

    public void SetStatusLabel(TextMeshPro label)
    {
        statusLabel = label;
        lastLabelStamp = int.MinValue;
        RefreshLabel();
    }

    // ═══════════════════════════════════════════════════════════
    //  원액 주입
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// 솥에서 넘어온 원액을 받아 발효를 시작한다. 비어 있지 않거나 데이터가 잘못되면 false.
    /// </summary>
    public bool InjectWort(WortData wort)
    {
        if ((State != TankState.Empty && State != TankState.Receiving) || wort == null || wort.recipe == null) return false;

        Wort = wort;
        finishMinute = BrewingUtil.NowMinutes + wort.recipe.FermentMinutes;
        State = TankState.Fermenting;
        NotifyChanged();
        return true;
    }

    /// <summary>이송 연출이 시작될 때 이 통을 예약한다. 비어 있지 않으면 false.</summary>
    public bool BeginReceive()
    {
        if (!IsEmpty) return false;

        State = TankState.Receiving;
        NotifyChanged();
        return true;
    }

    /// <summary>이송이 실패하거나 중단됐을 때 호출: 예약을 풀어 다시 빈 통으로 만든다.</summary>
    public void CancelReceive()
    {
        if (State != TankState.Receiving) return;

        State = TankState.Empty;
        NotifyChanged();
    }

    // ═══════════════════════════════════════════════════════════
    //  저장 / 복원
    // ═══════════════════════════════════════════════════════════

    /// <summary>저장할 때의 상태. 원액을 받는 중이면 아직 받지 않은 것으로 보고 "비어 있음"으로 저장한다.</summary>
    public TankState SaveState => State == TankState.Receiving ? TankState.Empty : State;

    /// <summary>저장된 상태로 되돌린다. 레시피를 찾지 못했으면 빈 통으로 만든다.</summary>
    public void RestoreState(TankState state, BrewRecipe recipe, double savedFinishMinute)
    {
        Wort = null;
        finishMinute = 0;
        State = TankState.Empty;

        if (recipe != null && (state == TankState.Fermenting || state == TankState.Ready))
        {
            Wort = new WortData(recipe);
            State = state;
            if (state == TankState.Fermenting)
                finishMinute = Math.Min(savedFinishMinute, BrewingUtil.NowMinutes + recipe.FermentMinutes);
        }

        NotifyChanged();
    }

    private void Update()
    {
        if (State == TankState.Fermenting && BrewingUtil.NowMinutes >= finishMinute)
        {
            State = TankState.Ready;
            NotifyChanged();
        }

        RefreshLabel(); // 상태/초/언어가 바뀔 때만 실제로 갱신한다
    }

    // ═══════════════════════════════════════════════════════════
    //  수확
    // ═══════════════════════════════════════════════════════════

    public bool CanCollect()
    {
        if (State != TankState.Ready || Wort == null || Wort.recipe == null) return false;
        BrewRecipe r = Wort.recipe;
        return InventoryManager.Instance != null && r.resultItem != null
            && InventoryManager.Instance.CanAddItem(r.resultItem, r.resultAmount);
    }

    public bool TryCollect()
    {
        if (!CanCollect()) return false;

        BrewRecipe r = Wort.recipe;
        InventoryManager.Instance.AddItem(r.resultItem, r.resultAmount);

        Wort = null;
        finishMinute = 0;
        State = TankState.Empty;
        NotifyChanged();
        return true;
    }

    // ═══════════════════════════════════════════════════════════
    //  상태 표시
    // ═══════════════════════════════════════════════════════════

    /// <summary>통 앞 글자에 쓰는 현재 상태. 비어 있으면 빈 문자열.</summary>
    public string GetStatusText()
    {
        switch (State)
        {
            case TankState.Fermenting:
                return BrewingUtil.F("brew_tank_fermenting", Wort.recipe.GetDisplayName()) + "\n" + BrewingUtil.FormatGameMinutes(RemainingMinutes);
            case TankState.Ready:
                return BrewingUtil.F("brew_tank_ready", Wort.recipe.GetDisplayName());
            case TankState.Receiving:
                return BrewingUtil.T("brew_status_transferring");
            default:
                return string.Empty;
        }
    }

    /// <summary>UI 목록에 쓰는 한 줄 상태 (비어 있는 통도 표시).</summary>
    public string GetListStatus()
    {
        switch (State)
        {
            case TankState.Fermenting:
                return Wort.recipe.GetDisplayName() + " " + BrewingUtil.FormatGameMinutes(RemainingMinutes);
            case TankState.Ready:
                return BrewingUtil.F("brew_tank_ready", Wort.recipe.GetDisplayName());
            case TankState.Receiving:
                return BrewingUtil.T("brew_status_transferring");
            default:
                return BrewingUtil.T("brew_status_empty");
        }
    }

    private void RefreshLabel()
    {
        if (statusLabel == null) return;

        int stamp = BrewingUtil.LabelStamp((int)State, State == TankState.Fermenting ? RemainingMinutes : 0f);
        if (stamp == lastLabelStamp) return;

        lastLabelStamp = stamp;
        statusLabel.text = GetStatusText();
    }

    private void NotifyChanged()
    {
        lastLabelStamp = int.MinValue; // 레시피가 바뀌었을 수 있으니 글자를 반드시 다시 만든다
        RefreshLabel();
        StateChanged?.Invoke(this);
    }

    // ═══════════════════════════════════════════════════════════
    //  IInteractable
    // ═══════════════════════════════════════════════════════════

    public string GetPromptText()
    {
        switch (State)
        {
            case TankState.Ready:
                if (!CanCollect()) return BrewingUtil.F("brew_prompt_full", DisplayName);
                return BrewingUtil.F("brew_prompt_collect", BrewingUtil.ItemName(Wort.recipe.resultItem), Wort.recipe.resultAmount);
            case TankState.Fermenting:
                return DisplayName + ": " + BrewingUtil.F("brew_tank_fermenting", Wort.recipe.GetDisplayName())
                    + " (" + BrewingUtil.FormatGameMinutes(RemainingMinutes) + ")";
            case TankState.Receiving:
                return DisplayName + ": " + BrewingUtil.T("brew_status_transferring");
            default:
                return DisplayName + ": " + BrewingUtil.T("brew_status_empty");
        }
    }

    public void Interact(GameObject player)
    {
        if (State == TankState.Ready) TryCollect();
    }
}
