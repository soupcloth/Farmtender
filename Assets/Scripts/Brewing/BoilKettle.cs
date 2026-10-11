using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public enum KettleState
{
    Empty,   // 비어 있음 → 레시피 선택 가능
    Loading, // 레시피 선택됨, 재료 투입 중
    Boiling, // 끓이는 중
    Done,    // 끓이기 완료, 원액 보관 중 (발효통으로 보낼 때까지 대기)
    Transferring // 호스로 발효통에 원액을 옮기는 중 (연출이 끝나면 빈 상태로)
}

/// <summary>
/// 끓임 솥. 빈 상태 → 레시피 선택 → 재료 투입 → 끓이기 → 완료(원액 보관) 순서로 진행하고,
/// 이송 기계가 원액을 가져가면 다시 빈 상태로 초기화된다.
/// 각 솥이 자기 상태와 타이머를 가지므로 여러 솥이 동시에 독립적으로 끓일 수 있다.
/// </summary>
public class BoilKettle : MonoBehaviour, IInteractable
{
    [Tooltip("솥 이름의 번역 키 (brew_kettle_left / center / right)")]
    public string nameKey = "brew_kettle_center";

    /// <summary>현재 언어의 표시 이름.</summary>
    public string DisplayName => BrewingUtil.T(nameKey);

    [SerializeField] private TextMeshPro statusLabel;       // 솥 위에 항상 보이는 현재 상태
    [SerializeField] private SpriteRenderer contentRenderer; // 상태에 따라 색이 변하는 내용물

    public KettleState State { get; private set; } = KettleState.Empty;
    public BrewRecipe Recipe { get; private set; }
    public float RemainingSeconds { get; private set; }

    public event Action<BoilKettle> StateChanged;

    private readonly Dictionary<ItemData, int> loaded = new Dictionary<ItemData, int>();
    private WortData wort;
    private string lastLabel;

    private static readonly Color EmptyColor = new Color(0.22f, 0.22f, 0.25f);
    private static readonly Color LoadingColor = new Color(0.65f, 0.55f, 0.25f);
    private static readonly Color BoilingColor = new Color(1f, 0.5f, 0.15f);
    private static readonly Color DoneColor = new Color(0.4f, 0.85f, 0.45f);

    public void SetVisuals(TextMeshPro label, SpriteRenderer content)
    {
        statusLabel = label;
        contentRenderer = content;
        RefreshVisuals();
    }

    // ═══════════════════════════════════════════════════════════
    //  레시피 선택 / 재료 투입
    // ═══════════════════════════════════════════════════════════

    /// <summary>빈 솥에 레시피를 정한다. 재료 투입 단계(Loading)로 넘어간다.</summary>
    public bool SelectRecipe(BrewRecipe recipe)
    {
        if (State != KettleState.Empty || recipe == null) return false;

        Recipe = recipe;
        loaded.Clear();
        State = KettleState.Loading;
        NotifyChanged();
        return true;
    }

    public int GetLoadedAmount(ItemData item)
    {
        return item != null && loaded.TryGetValue(item, out int n) ? n : 0;
    }

    /// <summary>
    /// 인벤토리에서 재료를 꺼내 솥에 넣는다. 요구량을 모두 채우면 자동으로 끓이기가 시작된다.
    /// </summary>
    public bool TryLoadIngredient(ItemData item, int amount = 1)
    {
        if (State != KettleState.Loading || Recipe == null || item == null || amount <= 0) return false;
        if (InventoryManager.Instance == null) return false;

        IngredientRequirement requirement = FindRequirement(item);
        if (requirement == null) return false;

        int missing = requirement.amount - GetLoadedAmount(item);
        int owned = InventoryManager.Instance.GetItemCount(item);
        int toLoad = Mathf.Min(amount, missing, owned);
        if (toLoad <= 0) return false;

        InventoryManager.Instance.RemoveItem(item, toLoad);
        loaded[item] = GetLoadedAmount(item) + toLoad;

        if (AllIngredientsLoaded())
            StartBoiling();
        else
            NotifyChanged();

        return true;
    }

    public bool AllIngredientsLoaded()
    {
        if (Recipe == null) return false;
        foreach (IngredientRequirement req in Recipe.ingredients)
        {
            if (req.item == null) continue;
            if (GetLoadedAmount(req.item) < req.amount) return false;
        }
        return true;
    }

    /// <summary>재료 투입 단계에서 취소: 넣은 재료를 인벤토리로 돌려주고 솥을 비운다.</summary>
    public bool CancelLoading()
    {
        if (State != KettleState.Loading) return false;

        // 돌려줄 공간이 없으면 재료가 사라지지 않게 취소를 거부한다
        if (InventoryManager.Instance != null)
        {
            foreach (KeyValuePair<ItemData, int> pair in loaded)
            {
                if (pair.Value > 0 && !InventoryManager.Instance.CanAddItem(pair.Key, pair.Value))
                    return false;
            }

            foreach (KeyValuePair<ItemData, int> pair in loaded)
            {
                if (pair.Value > 0) InventoryManager.Instance.AddItem(pair.Key, pair.Value);
            }
        }

        ResetToEmpty();
        return true;
    }

    private IngredientRequirement FindRequirement(ItemData item)
    {
        foreach (IngredientRequirement req in Recipe.ingredients)
            if (req.item == item) return req;
        return null;
    }

    // ═══════════════════════════════════════════════════════════
    //  끓이기 / 원액 인계
    // ═══════════════════════════════════════════════════════════

    private void StartBoiling()
    {
        loaded.Clear(); // 재료는 솥에 투입되어 소모됨
        RemainingSeconds = Recipe.boilSeconds;
        State = KettleState.Boiling;
        NotifyChanged();
    }

    private void Update()
    {
        if (State == KettleState.Boiling)
        {
            RemainingSeconds -= Time.deltaTime;
            if (RemainingSeconds <= 0f)
            {
                RemainingSeconds = 0f;
                wort = new WortData(Recipe); // 원액 보관
                State = KettleState.Done;
                NotifyChanged();
            }
        }

        RefreshVisuals();
    }

    /// <summary>끓이기가 끝나 원액을 가진 상태인지.</summary>
    public bool HasWort => State == KettleState.Done && wort != null;

    /// <summary>
    /// 이송 연출을 시작한다: 솥을 "이송 중" 상태로 잠그고 원액을 넘겨준다. 원액이 없으면 null.
    /// 연출이 끝나면 FinishTransfer()를 불러 솥을 비운다.
    /// </summary>
    public WortData BeginTransfer()
    {
        if (!HasWort) return null;

        State = KettleState.Transferring;
        NotifyChanged();
        return wort;
    }

    /// <summary>이송 연출이 끝났을 때 호출: 솥을 빈 상태로 초기화한다.</summary>
    public void FinishTransfer()
    {
        if (State == KettleState.Transferring) ResetToEmpty();
    }

    /// <summary>원액을 꺼내지 않고 내용만 확인한다 (원액이 없으면 null).</summary>
    public WortData PeekWort()
    {
        return HasWort ? wort : null;
    }

    /// <summary>
    /// 이송 기계가 원액을 가져간다. 가져가면 솥은 즉시 빈 상태로 초기화된다.
    /// 끓이기가 끝나지 않았으면 null.
    /// </summary>
    public WortData TakeWort()
    {
        if (!HasWort) return null;

        WortData result = wort;
        ResetToEmpty();
        return result;
    }

    private void ResetToEmpty()
    {
        wort = null;
        Recipe = null;
        loaded.Clear();
        RemainingSeconds = 0f;
        State = KettleState.Empty;
        NotifyChanged();
    }

    /// <summary>끓이기 진행률 0~1 (끓이는 중이 아니면 0 또는 1).</summary>
    public float BoilProgress
    {
        get
        {
            if (State == KettleState.Done) return 1f;
            if (State != KettleState.Boiling || Recipe == null) return 0f;
            return 1f - Mathf.Clamp01(RemainingSeconds / Recipe.boilSeconds);
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  상태 표시
    // ═══════════════════════════════════════════════════════════

    /// <summary>솥 위에 뜨는 한두 줄 상태.</summary>
    public string GetStatusText()
    {
        switch (State)
        {
            case KettleState.Loading:
                return Recipe.GetDisplayName() + "\n" + BrewingUtil.T("brew_status_loading");
            case KettleState.Boiling:
                return BrewingUtil.F("brew_status_boiling", Recipe.GetDisplayName()) + "\n" + BrewingUtil.FormatSeconds(RemainingSeconds);
            case KettleState.Done:
                return BrewingUtil.F("brew_status_done", Recipe.GetDisplayName()) + "\n" + BrewingUtil.T("brew_status_wait");
            case KettleState.Transferring:
                return Recipe.GetDisplayName() + "\n" + BrewingUtil.T("brew_status_transferring");
            default:
                return BrewingUtil.T("brew_status_empty");
        }
    }

    /// <summary>UI 목록에 쓰는 한 줄 상태.</summary>
    public string GetListStatus()
    {
        switch (State)
        {
            case KettleState.Loading:
                return BrewingUtil.T("brew_status_loading");
            case KettleState.Boiling:
                return BrewingUtil.F("brew_status_boiling", Recipe.GetDisplayName()) + " (" + BrewingUtil.FormatSeconds(RemainingSeconds) + ")";
            case KettleState.Done:
                return BrewingUtil.F("brew_status_done", Recipe.GetDisplayName());
            case KettleState.Transferring:
                return BrewingUtil.T("brew_status_transferring");
            default:
                return BrewingUtil.T("brew_status_empty");
        }
    }

    private void RefreshVisuals()
    {
        if (statusLabel != null)
        {
            string text = GetStatusText();
            if (text != lastLabel)
            {
                lastLabel = text;
                statusLabel.text = text;
            }
        }

        if (contentRenderer != null)
        {
            switch (State)
            {
                case KettleState.Loading:
                    contentRenderer.color = LoadingColor;
                    break;
                case KettleState.Boiling:
                    // 끓는 느낌으로 살짝 깜빡인다
                    float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 6f);
                    contentRenderer.color = BoilingColor * pulse;
                    break;
                case KettleState.Done:
                    contentRenderer.color = DoneColor;
                    break;
                case KettleState.Transferring:
                    // 원액이 빠져나가는 느낌으로 천천히 깜빡인다
                    contentRenderer.color = Color.Lerp(EmptyColor, DoneColor, 0.5f + 0.5f * Mathf.Sin(Time.time * 4f));
                    break;
                default:
                    contentRenderer.color = EmptyColor;
                    break;
            }
        }
    }

    private void NotifyChanged()
    {
        RefreshVisuals();
        StateChanged?.Invoke(this);
    }

    // ═══════════════════════════════════════════════════════════
    //  IInteractable
    // ═══════════════════════════════════════════════════════════

    public string GetPromptText()
    {
        switch (State)
        {
            case KettleState.Empty: return BrewingUtil.F("brew_prompt_select", DisplayName);
            case KettleState.Loading: return BrewingUtil.F("brew_prompt_load", DisplayName);
            case KettleState.Boiling: return BrewingUtil.F("brew_prompt_boiling", DisplayName, BrewingUtil.FormatSeconds(RemainingSeconds));
            case KettleState.Transferring: return DisplayName + ": " + BrewingUtil.T("brew_status_transferring");
            default: return BrewingUtil.F("brew_prompt_done", DisplayName);
        }
    }

    public void Interact(GameObject player)
    {
        if (State == KettleState.Transferring) return; // 이송 연출 중에는 조작 불가
        if (BrewingUIManager.Instance != null) BrewingUIManager.Instance.OpenKettle(this);
    }
}
