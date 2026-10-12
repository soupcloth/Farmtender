using System;
using System.Collections.Generic;
using UnityEngine;

public enum KegSlotState
{
    Empty,    // 비어 있음 (술통을 받을 수 있음)
    Reserved, // 술통이 오는 중 (다른 배송이 고르지 못하게 예약)
    Filled    // 술통이 놓여 있음
}

/// <summary>
/// 펍 바의 술통 선반. 자리가 4개이고 0번이 맨 오른쪽, 3번이 맨 왼쪽이다 (오른쪽부터 채워 나가는 순서).
/// 지하 양조장에서 보낸 술통이 컨베이어 벨트와 기계 팔을 거쳐 여기에 놓인다 (KegDeliverySystem).
/// 화면(UI)과 무관한 데이터 컴포넌트라서 양조 화면, 태블릿 등 어디서든 상태를 읽고 쓸 수 있다.
/// </summary>
public class BarKegShelf : MonoBehaviour
{
    public static BarKegShelf Instance { get; private set; }

    public const int SlotCount = 4;

    [Tooltip("술통이 놓이는 위치 (0 = 맨 오른쪽)")]
    [SerializeField] private Transform[] kegPoints = new Transform[SlotCount];
    [Tooltip("자리마다 달린 표시등 (없어도 된다)")]
    [SerializeField] private SpriteRenderer[] slotLamps = new SpriteRenderer[SlotCount];
    [Tooltip("선반 위 술통을 그리는 순서 (플레이어 5보다 낮게)")]
    [SerializeField] private int kegSortingOrder = 3;

    private readonly KegSlotState[] states = new KegSlotState[SlotCount];
    private readonly BrewRecipe[] recipes = new BrewRecipe[SlotCount];
    private readonly int[] amounts = new int[SlotCount];
    private readonly GameObject[] kegObjects = new GameObject[SlotCount];

    /// <summary>자리 상태가 바뀌면 알린다.</summary>
    public event Action Changed;

    private static readonly Color LampOff = new Color(0.20f, 0.20f, 0.22f);
    private static readonly Color LampReserved = new Color(1f, 0.70f, 0.15f);
    private static readonly Color LampFilled = new Color(0.35f, 0.85f, 0.40f);

    public int KegSortingOrder => kegSortingOrder;

    public void Setup(Transform[] points, SpriteRenderer[] lamps)
    {
        kegPoints = points;
        slotLamps = lamps;
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        // 표시등: 빈 자리는 꺼짐, 오는 중은 깜빡임, 놓여 있으면 켜짐
        if (slotLamps == null) return;
        for (int i = 0; i < SlotCount && i < slotLamps.Length; i++)
        {
            if (slotLamps[i] == null) continue;

            switch (states[i])
            {
                case KegSlotState.Reserved:
                    slotLamps[i].color = Mathf.Repeat(Time.time * 3f, 1f) < 0.5f ? LampReserved : LampOff;
                    break;
                case KegSlotState.Filled:
                    slotLamps[i].color = LampFilled;
                    break;
                default:
                    slotLamps[i].color = LampOff;
                    break;
            }
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  읽기
    // ═══════════════════════════════════════════════════════════

    private static bool IsValid(int slot) => slot >= 0 && slot < SlotCount;

    public KegSlotState GetState(int slot) => IsValid(slot) ? states[slot] : KegSlotState.Filled;
    public BrewRecipe GetRecipe(int slot) => IsValid(slot) ? recipes[slot] : null;
    public int GetAmount(int slot) => IsValid(slot) ? amounts[slot] : 0;
    public bool IsFree(int slot) => IsValid(slot) && states[slot] == KegSlotState.Empty;

    /// <summary>비어 있는 자리가 하나라도 있는지.</summary>
    public bool HasFreeSlot()
    {
        for (int i = 0; i < SlotCount; i++)
            if (states[i] == KegSlotState.Empty) return true;
        return false;
    }

    /// <summary>술통이 놓일 위치 (월드 좌표).</summary>
    public Vector2 GetKegPosition(int slot)
    {
        if (IsValid(slot) && kegPoints != null && slot < kegPoints.Length && kegPoints[slot] != null)
            return kegPoints[slot].position;
        return transform.position;
    }

    // ═══════════════════════════════════════════════════════════
    //  쓰기
    // ═══════════════════════════════════════════════════════════

    /// <summary>배송을 시작할 때 자리를 예약한다. 비어 있지 않으면 false.</summary>
    public bool Reserve(int slot)
    {
        if (!IsFree(slot)) return false;

        states[slot] = KegSlotState.Reserved;
        NotifyChanged();
        return true;
    }

    /// <summary>배송이 실패하거나 중단됐을 때 예약을 푼다.</summary>
    public void CancelReserve(int slot)
    {
        if (!IsValid(slot) || states[slot] != KegSlotState.Reserved) return;

        states[slot] = KegSlotState.Empty;
        NotifyChanged();
    }

    /// <summary>술통을 자리에 놓는다 (예약했던 자리 또는 빈 자리). 이미 술통이 있으면 false.</summary>
    public bool Fill(int slot, BrewRecipe recipe, int amount)
    {
        if (!IsValid(slot) || recipe == null || states[slot] == KegSlotState.Filled) return false;

        states[slot] = KegSlotState.Filled;
        recipes[slot] = recipe;
        amounts[slot] = Mathf.Max(0, amount);
        RebuildKegVisual(slot);
        NotifyChanged();
        return true;
    }

    /// <summary>자리를 비운다.</summary>
    public void Clear(int slot)
    {
        if (!IsValid(slot)) return;

        states[slot] = KegSlotState.Empty;
        recipes[slot] = null;
        amounts[slot] = 0;
        RebuildKegVisual(slot);
        NotifyChanged();
    }

    /// <summary>모든 자리를 비운다 (불러오기 전에 호출).</summary>
    public void ClearAll()
    {
        for (int i = 0; i < SlotCount; i++)
        {
            states[i] = KegSlotState.Empty;
            recipes[i] = null;
            amounts[i] = 0;
            RebuildKegVisual(i);
        }
        NotifyChanged();
    }

    /// <summary>
    /// 임시 기능: 선반의 술통에서 술을 전부 인벤토리로 꺼내고 자리를 비운다.
    /// (손님에게 따라 주는 기능이 생기면 그쪽으로 바꾼다)
    /// 인벤토리에 자리가 없으면 아무것도 바꾸지 않고 false.
    /// </summary>
    public bool TryTakeAll(int slot)
    {
        if (!IsValid(slot) || states[slot] != KegSlotState.Filled) return false;

        BrewRecipe recipe = recipes[slot];
        if (recipe != null && recipe.resultItem != null && amounts[slot] > 0)
        {
            if (InventoryManager.Instance == null) return false;

            List<KeyValuePair<ItemData, int>> items = new List<KeyValuePair<ItemData, int>>
            {
                new KeyValuePair<ItemData, int>(recipe.resultItem, amounts[slot])
            };
            if (!InventoryManager.Instance.TryAddItems(items)) return false;
        }

        Clear(slot);
        return true;
    }

    private void RebuildKegVisual(int slot)
    {
        if (kegObjects[slot] != null)
        {
            Destroy(kegObjects[slot]);
            kegObjects[slot] = null;
        }

        if (states[slot] != KegSlotState.Filled) return;

        GameObject keg = KegVisual.Create(transform, true, recipes[slot], kegSortingOrder);
        Vector2 pos = GetKegPosition(slot);
        keg.transform.position = new Vector3(pos.x, pos.y, 0f);
        kegObjects[slot] = keg;
    }

    private void NotifyChanged()
    {
        Changed?.Invoke();
    }
}
