using System;
using TMPro;
using UnityEngine;

public enum TankState
{
    Empty,      // 비어 있음 (원액을 받을 수 있음)
    Receiving,  // 호스로 원액을 받는 중 (이송 연출 동안 다른 솥이 고르지 못하게 예약)
    Fermenting, // 발효 중
    Ready       // 발효 완료 (술이 담겨 있음. 바 선반으로 올려 보낼 수 있음)
}

/// <summary>발효통이 지금 어디에 있는지.</summary>
public enum TankPlace
{
    Floor,  // 지하 양조장의 제자리
    Moving, // 컨베이어 벨트/승강기/기계 팔로 옮겨지는 중
    Bar     // 위층 펍의 바 선반
}

/// <summary>
/// 발효통. InjectWort()로 원액을 넣으면 발효가 시작되고, 끝나면 통째로 컨베이어 벨트를 타고
/// 위층 바 선반으로 올라간다 (KegDeliverySystem). 올라가 있는 동안 지하의 제자리는 빈자리가 되고,
/// 다시 내려 보내면 제자리로 돌아온다.
/// 솥과 마찬가지로 각 통이 자기 타이머를 가지므로 여러 통이 동시에 발효할 수 있다.
/// </summary>
public class FermentationTank : MonoBehaviour, IInteractable
{
    [Tooltip("통 번호 (예: T01). 표시 이름은 현재 언어로 '발효통 T01' / 'TANK T01'이 된다")]
    public string tankId = "01";

    [SerializeField] private TextMeshPro statusLabel; // 통 앞에 항상 보이는 현재 상태

    public TankState State { get; private set; } = TankState.Empty;
    public WortData Wort { get; private set; }

    /// <summary>통이 있는 곳. 지하 제자리가 아니면 지하에서는 보이지 않는다.</summary>
    public TankPlace Place { get; private set; } = TankPlace.Floor;

    /// <summary>바 선반의 몇 번 자리에 있는지 (0 = 맨 오른쪽). 선반에 없으면 -1.</summary>
    public int BarSlot { get; private set; } = -1;

    // 발효가 끝나는 시각 (누적 게임 분, BrewingUtil.NowMinutes 기준)
    private double finishMinute;

    /// <summary>발효가 끝나는 시각 (저장용).</summary>
    public double FinishMinute => finishMinute;

    /// <summary>발효가 끝날 때까지 남은 게임 시간(분). 발효 중이 아니면 0.</summary>
    public float RemainingMinutes =>
        State == TankState.Fermenting ? (float)Math.Max(0.0, finishMinute - BrewingUtil.NowMinutes) : 0f;

    /// <summary>지하 제자리에 있고 비어 있는지 (솥의 원액을 받을 수 있는지).</summary>
    public bool IsEmpty => State == TankState.Empty && Place == TankPlace.Floor;

    /// <summary>지하 제자리에 있고 발효가 끝나, 바 선반으로 올려 보낼 수 있는 상태인지.</summary>
    public bool IsReadyToShip => State == TankState.Ready && Place == TankPlace.Floor && Wort != null && Wort.recipe != null;

    /// <summary>담긴 술의 레시피 (비어 있으면 null).</summary>
    public BrewRecipe Recipe => Wort != null ? Wort.recipe : null;

    /// <summary>이 통에서 앞으로 술을 뽑을 수 있는 횟수. 0이 되면 빈 통이 된다.</summary>
    public int PoursLeft { get; private set; }

    /// <summary>가득 찼을 때의 횟수 (담긴 술의 종류에 따라 다르다: 맥주 15, 와인 20, 증류주 30).</summary>
    public int PoursMax => Recipe != null ? Recipe.PourCount : 0;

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
        if (Place != TankPlace.Floor) return false;
        if ((State != TankState.Empty && State != TankState.Receiving) || wort == null || wort.recipe == null) return false;

        Wort = wort;
        PoursLeft = wort.recipe.PourCount;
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
    //  술 뽑기 (바 선반에 있을 때)
    // ═══════════════════════════════════════════════════════════

    /// <summary>지금 이 통에서 술을 뽑을 수 있는지 (바 선반에 있고, 술이 남아 있어야 한다).</summary>
    public bool CanPour => Place == TankPlace.Bar && State == TankState.Ready && Recipe != null && PoursLeft > 0;

    /// <summary>
    /// 술을 한 번 뽑아 인벤토리에 넣는다. 뽑았으면 true.
    /// 인벤토리에 자리가 없으면 아무것도 바꾸지 않고 false. 마지막 한 번을 뽑으면 빈 통이 된다.
    /// </summary>
    public bool TryPour()
    {
        if (!CanPour) return false;

        ItemData drink = Recipe.resultItem;
        if (drink != null)
        {
            if (InventoryManager.Instance == null || !InventoryManager.Instance.CanAddItem(drink, 1)) return false;
            InventoryManager.Instance.AddItem(drink, 1);
        }

        PoursLeft--;
        if (PoursLeft <= 0)
        {
            PoursLeft = 0;
            Wort = null;
            finishMinute = 0;
            State = TankState.Empty; // 빈 통 (지하로 내려 다시 쓸 수 있다)
        }

        NotifyChanged();
        return true;
    }

    // ═══════════════════════════════════════════════════════════
    //  위치 이동 (연출은 KegDeliverySystem이 맡는다. 여기서는 "어디에 있는지"만 바꾼다)
    // ═══════════════════════════════════════════════════════════

    /// <summary>옮겨지기 시작한다: 지하 제자리에서 사라지고(빈자리), 도착할 때까지 "이동 중"이 된다.</summary>
    public void BeginMove()
    {
        Place = TankPlace.Moving;
        ApplyFloorVisibility();
        NotifyChanged();
    }

    /// <summary>바 선반의 자리에 놓였다.</summary>
    public void ArriveAtBar(int slot)
    {
        Place = TankPlace.Bar;
        BarSlot = slot;
        ApplyFloorVisibility();
        NotifyChanged();
    }

    /// <summary>지하 제자리로 돌아왔다 (다시 보이고 상호작용할 수 있다).</summary>
    public void ArriveOnFloor()
    {
        Place = TankPlace.Floor;
        BarSlot = -1;
        ApplyFloorVisibility();
        NotifyChanged();
    }

    // 지하 제자리에 있을 때만 통과 상태 글자가 보이고, 부딪히고, 상호작용할 수 있다
    private void ApplyFloorVisibility()
    {
        bool onFloor = Place == TankPlace.Floor;

        foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.enabled = onFloor;
        foreach (Collider2D c in GetComponents<Collider2D>()) c.enabled = onFloor;
        if (statusLabel != null) statusLabel.gameObject.SetActive(onFloor);
    }

    // ═══════════════════════════════════════════════════════════
    //  저장 / 복원
    // ═══════════════════════════════════════════════════════════

    /// <summary>저장할 때의 상태. 원액을 받는 중이면 아직 받지 않은 것으로("비어 있음") 저장한다.</summary>
    public TankState SaveState => State == TankState.Receiving ? TankState.Empty : State;

    /// <summary>
    /// 저장된 상태로 되돌린다. 레시피를 찾지 못했으면 빈 통으로 만든다.
    /// 위치는 일단 지하 제자리로 두고, 바 선반에 있던 통은 SaveManager가 선반에 다시 올려놓는다.
    /// </summary>
    public void RestoreState(TankState state, BrewRecipe recipe, double savedFinishMinute, int savedPoursLeft = 0)
    {
        Wort = null;
        PoursLeft = 0;
        finishMinute = 0;
        State = TankState.Empty;
        Place = TankPlace.Floor;
        BarSlot = -1;

        if (recipe != null && (state == TankState.Fermenting || state == TankState.Ready))
        {
            Wort = new WortData(recipe);
            State = state;
            // 횟수 기록이 없는 예전 저장 파일은 가득 찬 것으로 본다
            PoursLeft = savedPoursLeft > 0 ? Mathf.Min(savedPoursLeft, recipe.PourCount) : recipe.PourCount;
            if (state == TankState.Fermenting)
                finishMinute = Math.Min(savedFinishMinute, BrewingUtil.NowMinutes + recipe.FermentMinutes);
        }

        ApplyFloorVisibility();
        NotifyChanged();
    }

    private void Update()
    {
        if (State == TankState.Fermenting && BrewingUtil.NowMinutes >= finishMinute)
        {
            State = TankState.Ready;
            NotifyChanged();
        }

        RefreshLabel(); // 상태/분/언어가 바뀔 때만 실제로 갱신한다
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
        if (Place == TankPlace.Bar) return BrewingUtil.T("brew_status_at_bar");
        if (Place == TankPlace.Moving) return BrewingUtil.T("brew_status_shipping");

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
    //  IInteractable (지하 제자리에 있을 때)
    // ═══════════════════════════════════════════════════════════

    public string GetPromptText()
    {
        switch (State)
        {
            case TankState.Ready:
                return BrewingUtil.F("brew_prompt_ship", DisplayName);
            case TankState.Fermenting:
                return DisplayName + ": " + BrewingUtil.F("brew_tank_fermenting", Wort.recipe.GetDisplayName())
                    + " (" + BrewingUtil.FormatGameMinutes(RemainingMinutes) + ")";
            case TankState.Receiving:
                return DisplayName + ": " + BrewingUtil.T("brew_status_transferring");
            default:
                return DisplayName + ": " + BrewingUtil.T("brew_status_empty");
        }
    }

    /// <summary>발효가 끝난 통에 E: 바 선반의 어느 자리로 올려 보낼지 고르는 화면을 연다.</summary>
    public void Interact(GameObject player)
    {
        if (!IsReadyToShip) return;
        if (BrewingUIManager.Instance != null) BrewingUIManager.Instance.OpenDelivery(this);
    }
}
