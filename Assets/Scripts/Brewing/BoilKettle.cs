using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public enum KettleState
{
    Empty,   // 비어 있음 → 레시피 선택 가능
    Loading, // 레시피 선택됨, 재료 투입 중
    Igniting, // 재료를 다 넣음, 점화 미니게임 중 (3번 연속 성공하면 끓이기 시작)
    Boiling, // 끓이는 중
    Done,    // 끓이기 완료, 원액 보관 중 (발효통으로 보낼 때까지 대기)
    Transferring // 호스로 발효통에 원액을 옮기는 중 (연출이 끝나면 빈 상태로)
}

/// <summary>
/// 끓임 솥. 빈 상태 → 레시피 선택 → 재료 투입 → 점화(미니게임) → 끓이기 → 완료(원액 보관) 순서로 진행하고,
/// 이송 기계가 원액을 가져가면 다시 빈 상태로 초기화된다.
/// 각 솥이 자기 상태와 타이머를 가지므로 여러 솥이 동시에 독립적으로 끓일 수 있다.
/// </summary>
public class BoilKettle : MonoBehaviour, IInteractable
{
    [Tooltip("솥 이름의 번역 키 (brew_kettle_left / center / right)")]
    public string nameKey = "brew_kettle_center";

    /// <summary>현재 언어의 표시 이름.</summary>
    public string DisplayName => BrewingUtil.T(nameKey);

    /// <summary>저장 파일에서 이 솥을 구분하는 고정 이름 (씬 오브젝트 이름: Kettle_Left 등).</summary>
    public string SaveId => gameObject.name;

    [SerializeField] private TextMeshPro statusLabel;       // 솥 원 안에 항상 보이는 현재 상태
    [SerializeField] private SpriteRenderer contentRenderer; // 상태에 따라 색이 변하는 내용물

    public KettleState State { get; private set; } = KettleState.Empty;
    public BrewRecipe Recipe { get; private set; }
    // 끓이기가 끝나는 시각 (누적 게임 분, BrewingUtil.NowMinutes 기준). 남은 시간을 깎는 대신 끝나는 시각을 기억한다.
    private double finishMinute;

    /// <summary>끓이기가 끝나는 시각 (저장용).</summary>
    public double FinishMinute => finishMinute;

    /// <summary>끓이기가 끝날 때까지 남은 게임 시간(분). 끓이는 중이 아니면 0.</summary>
    public float RemainingMinutes =>
        State == KettleState.Boiling ? (float)Math.Max(0.0, finishMinute - BrewingUtil.NowMinutes) : 0f;

    public event Action<BoilKettle> StateChanged;

    private readonly Dictionary<ItemData, int> loaded = new Dictionary<ItemData, int>();
    private WortData wort;

    // 상태 글자는 "상태 / 남은 분 / 언어"가 바뀔 때만 다시 만든다 (매 프레임 문자열을 만들지 않게)
    private int lastLabelStamp = int.MinValue;

    private static readonly Color EmptyColor = new Color(0.22f, 0.22f, 0.25f);
    private static readonly Color LoadingColor = new Color(0.65f, 0.55f, 0.25f);
    private static readonly Color IgnitingColor = new Color(0.95f, 0.8f, 0.2f);
    private static readonly Color BoilingColor = new Color(1f, 0.5f, 0.15f);
    private static readonly Color DoneColor = new Color(0.4f, 0.85f, 0.45f);

    public void SetVisuals(TextMeshPro label, SpriteRenderer content)
    {
        statusLabel = label;
        contentRenderer = content;
        lastLabelStamp = int.MinValue;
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
    /// 이 레시피가 요구하는 해당 재료의 총량. 레시피에 같은 재료가 여러 줄로 적혀 있으면 합산한다.
    /// </summary>
    public int GetRequiredAmount(ItemData item)
    {
        if (Recipe == null || item == null) return 0;

        int total = 0;
        foreach (IngredientRequirement req in Recipe.ingredients)
        {
            if (req != null && req.item == item) total += Mathf.Max(0, req.amount);
        }
        return total;
    }

    /// <summary>
    /// 인벤토리에서 재료를 꺼내 솥에 넣는다. 요구량을 모두 채우면 점화 단계(Igniting)로 넘어간다.
    /// </summary>
    public bool TryLoadIngredient(ItemData item, int amount = 1)
    {
        if (State != KettleState.Loading || Recipe == null || item == null || amount <= 0) return false;
        if (InventoryManager.Instance == null) return false;

        int required = GetRequiredAmount(item);
        if (required <= 0) return false; // 이 레시피에 없는 재료

        int missing = required - GetLoadedAmount(item);
        int owned = InventoryManager.Instance.GetItemCount(item);
        int toLoad = Mathf.Min(amount, missing, owned);
        if (toLoad <= 0) return false;

        InventoryManager.Instance.RemoveItem(item, toLoad);
        loaded[item] = GetLoadedAmount(item) + toLoad;

        if (AllIngredientsLoaded())
            State = KettleState.Igniting;

        NotifyChanged();
        return true;
    }

    public bool AllIngredientsLoaded()
    {
        if (Recipe == null) return false;

        bool anyRequirement = false;
        foreach (IngredientRequirement req in Recipe.ingredients)
        {
            if (req == null || req.item == null) continue;
            anyRequirement = true;
            if (GetLoadedAmount(req.item) < GetRequiredAmount(req.item)) return false;
        }
        return anyRequirement; // 재료가 하나도 없는(잘못 만든) 레시피는 완료로 치지 않는다
    }

    /// <summary>재료 투입 단계에서 취소: 넣은 재료를 인벤토리로 돌려주고 솥을 비운다.</summary>
    public bool CancelLoading()
    {
        if (State != KettleState.Loading) return false;

        // 전부 돌려줄 수 있을 때만 취소한다 (일부만 들어가 재료가 사라지지 않게)
        if (!ReturnLoadedIngredients()) return false;

        ResetToEmpty();
        return true;
    }

    // 넣어 둔 재료를 전부 인벤토리로 돌려준다. 자리가 모자라면 아무것도 돌려주지 않고 false.
    private bool ReturnLoadedIngredients()
    {
        if (InventoryManager.Instance == null) return true;

        List<KeyValuePair<ItemData, int>> items = new List<KeyValuePair<ItemData, int>>();
        foreach (KeyValuePair<ItemData, int> pair in loaded)
        {
            if (pair.Key != null && pair.Value > 0) items.Add(pair);
        }
        return InventoryManager.Instance.TryAddItems(items);
    }

    // ═══════════════════════════════════════════════════════════
    //  점화 / 끓이기 / 원액 인계
    // ═══════════════════════════════════════════════════════════

    /// <summary>점화 미니게임 성공: 재료를 소모하고 끓이기를 시작한다.</summary>
    public bool CompleteIgnition()
    {
        if (State != KettleState.Igniting || Recipe == null) return false;

        StartBoiling();
        return true;
    }

    /// <summary>
    /// 점화 미니게임 실패: 넣은 재료를 인벤토리로 돌려주고 솥을 비운다 (레시피 선택 화면으로 돌아간다).
    /// 인벤토리에 자리가 없어 전부 돌려줄 수 없으면 아무것도 바꾸지 않고 false를 돌려준다
    /// (솥은 점화 단계에 그대로 남아 다시 도전할 수 있고, 재료는 사라지지 않는다).
    /// </summary>
    public bool FailIgnition()
    {
        if (State != KettleState.Igniting) return true;
        if (!ReturnLoadedIngredients()) return false;

        ResetToEmpty();
        return true;
    }

    private void StartBoiling()
    {
        loaded.Clear(); // 재료는 솥에 투입되어 소모됨
        finishMinute = BrewingUtil.NowMinutes + BrewRecipe.BoilMinutes; // 게임 시간 1시간 뒤
        State = KettleState.Boiling;
        NotifyChanged();
    }

    private void Update()
    {
        if (State == KettleState.Boiling && BrewingUtil.NowMinutes >= finishMinute)
        {
            wort = new WortData(Recipe); // 원액 보관
            State = KettleState.Done;
            NotifyChanged();
        }

        RefreshVisuals();
    }

    /// <summary>끓이기가 끝나 원액을 가진 상태인지.</summary>
    public bool HasWort => State == KettleState.Done && wort != null;

    /// <summary>
    /// 이송 연출을 시작한다: 솥을 "이송 중" 상태로 잠그고 원액을 넘겨준다. 원액이 없으면 null.
    /// 연출이 끝나면 FinishTransfer()를, 중단되면 CancelTransfer()를 부른다.
    /// </summary>
    public WortData BeginTransfer()
    {
        if (!HasWort) return null;

        State = KettleState.Transferring;
        NotifyChanged();
        return wort;
    }

    /// <summary>이송이 성공적으로 끝났을 때 호출: 솥을 빈 상태로 초기화한다.</summary>
    public void FinishTransfer()
    {
        if (State == KettleState.Transferring) ResetToEmpty();
    }

    /// <summary>이송이 실패하거나 중단됐을 때 호출: 원액을 그대로 가진 "완료" 상태로 되돌린다.</summary>
    public void CancelTransfer()
    {
        if (State != KettleState.Transferring) return;

        State = KettleState.Done;
        NotifyChanged();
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
        finishMinute = 0;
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
            return 1f - Mathf.Clamp01(RemainingMinutes / BrewRecipe.BoilMinutes);
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  저장 / 복원
    // ═══════════════════════════════════════════════════════════

    /// <summary>저장할 때의 상태. 이송 중이면 원액이 아직 솥에 있는 것으로 보고 "완료"로 저장한다.</summary>
    public KettleState SaveState => State == KettleState.Transferring ? KettleState.Done : State;

    /// <summary>솥에 넣어 둔 재료 목록 (저장용 복사본).</summary>
    public List<KeyValuePair<ItemData, int>> GetLoadedItems()
    {
        List<KeyValuePair<ItemData, int>> items = new List<KeyValuePair<ItemData, int>>();
        foreach (KeyValuePair<ItemData, int> pair in loaded)
        {
            if (pair.Key != null && pair.Value > 0) items.Add(pair);
        }
        return items;
    }

    /// <summary>
    /// 저장된 상태로 되돌린다. 레시피를 찾지 못했거나 값이 맞지 않으면 빈 솥으로 만든다.
    /// 이송 중이던 솥은 불러올 수 없으므로 "완료"로 취급한다.
    /// </summary>
    public void RestoreState(KettleState state, BrewRecipe recipe, List<KeyValuePair<ItemData, int>> loadedItems, double savedFinishMinute)
    {
        wort = null;
        loaded.Clear();
        Recipe = null;
        finishMinute = 0;
        State = KettleState.Empty;

        if (state == KettleState.Transferring) state = KettleState.Done;

        if (state != KettleState.Empty && recipe != null)
        {
            Recipe = recipe;
            State = state;

            if (state == KettleState.Loading || state == KettleState.Igniting)
            {
                if (loadedItems != null)
                {
                    foreach (KeyValuePair<ItemData, int> pair in loadedItems)
                    {
                        if (pair.Key == null || pair.Value <= 0) continue;
                        int required = GetRequiredAmount(pair.Key);
                        if (required <= 0) continue;
                        loaded[pair.Key] = Mathf.Min(pair.Value, required);
                    }
                }
                // 저장된 재료 수와 단계가 어긋나면 재료 수에 맞춘다
                State = AllIngredientsLoaded() ? KettleState.Igniting : KettleState.Loading;
            }
            else if (state == KettleState.Boiling)
            {
                // 끝나는 시각이 이미 지났으면 다음 프레임에 바로 완료된다. 너무 먼 미래 값은 정상 범위로 줄인다.
                finishMinute = Math.Min(savedFinishMinute, BrewingUtil.NowMinutes + BrewRecipe.BoilMinutes);
            }
            else if (state == KettleState.Done)
            {
                wort = new WortData(recipe);
            }
        }

        NotifyChanged();
    }

    // ═══════════════════════════════════════════════════════════
    //  상태 표시
    // ═══════════════════════════════════════════════════════════

    /// <summary>솥 원 안에 뜨는 한두 줄 상태.</summary>
    public string GetStatusText()
    {
        switch (State)
        {
            case KettleState.Loading:
                return Recipe.GetDisplayName() + "\n" + BrewingUtil.T("brew_status_loading");
            case KettleState.Igniting:
                return Recipe.GetDisplayName() + "\n" + BrewingUtil.T("brew_status_igniting");
            case KettleState.Boiling:
                return BrewingUtil.F("brew_status_boiling", Recipe.GetDisplayName()) + "\n" + BrewingUtil.FormatGameMinutes(RemainingMinutes);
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
            case KettleState.Igniting:
                return BrewingUtil.T("brew_status_igniting");
            case KettleState.Boiling:
                return BrewingUtil.F("brew_status_boiling", Recipe.GetDisplayName()) + " (" + BrewingUtil.FormatGameMinutes(RemainingMinutes) + ")";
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
            // 글자에 영향을 주는 값(상태, 표시되는 초, 언어)이 바뀌었을 때만 문자열을 다시 만든다
            int stamp = BrewingUtil.LabelStamp((int)State, State == KettleState.Boiling ? RemainingMinutes : 0f);
            if (stamp != lastLabelStamp)
            {
                lastLabelStamp = stamp;
                statusLabel.text = GetStatusText();
            }
        }

        if (contentRenderer != null)
        {
            switch (State)
            {
                case KettleState.Loading:
                    contentRenderer.color = LoadingColor;
                    break;
                case KettleState.Igniting:
                    contentRenderer.color = IgnitingColor;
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
        lastLabelStamp = int.MinValue; // 레시피가 바뀌었을 수 있으니 글자를 반드시 다시 만든다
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
            case KettleState.Igniting: return BrewingUtil.F("brew_prompt_ignite", DisplayName);
            case KettleState.Boiling: return BrewingUtil.F("brew_prompt_boiling", DisplayName, BrewingUtil.FormatGameMinutes(RemainingMinutes));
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
