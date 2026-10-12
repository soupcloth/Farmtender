using System;
using UnityEngine;

public enum KegSlotState
{
    Empty,    // 비어 있음 (발효통을 받을 수 있음)
    Reserved, // 발효통이 오는 중이거나 내려가는 중 (다른 이동이 고르지 못하게 잠금)
    Filled    // 발효통이 놓여 있음
}

/// <summary>
/// 펍 바의 발효통 선반. 자리가 4개이고 0번이 맨 오른쪽, 3번이 맨 왼쪽이다 (오른쪽부터 채워 나가는 순서).
/// 지하 양조장의 발효통이 통째로 컨베이어 벨트와 기계 팔을 거쳐 여기에 놓이고, 다시 지하로 내려갈 수도 있다
/// (KegDeliverySystem). 화면(UI)과 무관한 데이터 컴포넌트라서 양조 화면, 태블릿 등 어디서든 읽고 쓸 수 있다.
/// </summary>
public class BarKegShelf : MonoBehaviour
{
    public static BarKegShelf Instance { get; private set; }

    public const int SlotCount = 4;

    [Tooltip("발효통이 놓이는 위치 (0 = 맨 오른쪽)")]
    [SerializeField] private Transform[] kegPoints = new Transform[SlotCount];
    [Tooltip("자리마다 달린 표시등 (없어도 된다)")]
    [SerializeField] private SpriteRenderer[] slotLamps = new SpriteRenderer[SlotCount];
    [Tooltip("선반 위 발효통을 그리는 순서 (플레이어 5보다 낮게)")]
    [SerializeField] private int tankSortingOrder = 3;

    private readonly KegSlotState[] states = new KegSlotState[SlotCount];
    private readonly FermentationTank[] tanks = new FermentationTank[SlotCount];
    private readonly GameObject[] tankVisuals = new GameObject[SlotCount];

    /// <summary>자리 상태가 바뀌면 알린다.</summary>
    public event Action Changed;

    private static readonly Color LampOff = new Color(0.20f, 0.20f, 0.22f);
    private static readonly Color LampReserved = new Color(1f, 0.70f, 0.15f);
    private static readonly Color LampFilled = new Color(0.35f, 0.85f, 0.40f);

    public int TankSortingOrder => tankSortingOrder;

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
        // 표시등: 빈 자리는 꺼짐, 이동 중은 깜빡임, 놓여 있으면 켜짐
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

    public KegSlotState GetState(int slot) => IsValid(slot) ? states[slot] : KegSlotState.Reserved;
    public FermentationTank GetTank(int slot) => IsValid(slot) ? tanks[slot] : null;
    public bool IsFree(int slot) => IsValid(slot) && states[slot] == KegSlotState.Empty;
    public bool IsFilled(int slot) => IsValid(slot) && states[slot] == KegSlotState.Filled && tanks[slot] != null;

    /// <summary>비어 있는 자리가 하나라도 있는지.</summary>
    public bool HasFreeSlot()
    {
        for (int i = 0; i < SlotCount; i++)
            if (states[i] == KegSlotState.Empty) return true;
        return false;
    }

    /// <summary>발효통이 놓일 위치 (월드 좌표, 통의 중심).</summary>
    public Vector2 GetTankPosition(int slot)
    {
        if (IsValid(slot) && kegPoints != null && slot < kegPoints.Length && kegPoints[slot] != null)
            return kegPoints[slot].position;
        return transform.position;
    }

    // ═══════════════════════════════════════════════════════════
    //  쓰기
    // ═══════════════════════════════════════════════════════════

    /// <summary>올려 보내기를 시작할 때 빈 자리를 잠근다. 비어 있지 않으면 false.</summary>
    public bool Reserve(int slot)
    {
        if (!IsFree(slot)) return false;

        states[slot] = KegSlotState.Reserved;
        NotifyChanged();
        return true;
    }

    /// <summary>올려 보내기가 실패하거나 중단됐을 때 잠금을 풀어 빈 자리로 되돌린다.</summary>
    public void CancelReserve(int slot)
    {
        if (!IsValid(slot) || states[slot] != KegSlotState.Reserved) return;

        tanks[slot] = null;
        states[slot] = KegSlotState.Empty;
        RebuildVisual(slot);
        NotifyChanged();
    }

    /// <summary>발효통을 자리에 놓는다 (잠가 둔 자리 또는 빈 자리). 이미 통이 있으면 false.</summary>
    public bool Place(int slot, FermentationTank tank)
    {
        if (!IsValid(slot) || tank == null || states[slot] == KegSlotState.Filled) return false;

        states[slot] = KegSlotState.Filled;
        tanks[slot] = tank;
        RebuildVisual(slot);
        NotifyChanged();
        return true;
    }

    /// <summary>
    /// 내려 보내기를 시작할 때 호출: 선반에서 통을 들어내고 자리를 잠근다 (통 그림은 이동 연출이 맡는다).
    /// 들어낸 통을 돌려준다. 통이 없으면 null.
    /// </summary>
    public FermentationTank TakeForLowering(int slot)
    {
        if (!IsFilled(slot)) return null;

        FermentationTank tank = tanks[slot];
        tanks[slot] = null;
        states[slot] = KegSlotState.Reserved;
        RebuildVisual(slot);
        NotifyChanged();
        return tank;
    }

    /// <summary>내려 보내기가 끝났을 때 자리를 비운다.</summary>
    public void Clear(int slot)
    {
        if (!IsValid(slot)) return;

        states[slot] = KegSlotState.Empty;
        tanks[slot] = null;
        RebuildVisual(slot);
        NotifyChanged();
    }

    /// <summary>
    /// 이 자리의 발효통에서 술을 한 번 뽑는다. 뽑았으면 true.
    /// 통이 비게 되면 통 그림의 술 색 띠가 회색으로 바뀐다 (통은 선반에 그대로 있고, 내려 보낼 수 있다).
    /// </summary>
    public bool TryPour(int slot)
    {
        if (!IsFilled(slot)) return false;

        FermentationTank tank = tanks[slot];
        BrewRecipe before = tank.Recipe;
        if (!tank.TryPour()) return false;

        if (tank.Recipe != before) RebuildVisual(slot); // 마지막 한 번을 뽑아 빈 통이 됐다
        NotifyChanged();
        return true;
    }

    /// <summary>모든 자리를 비운다 (불러오기 전에 호출).</summary>
    public void ClearAll()
    {
        for (int i = 0; i < SlotCount; i++)
        {
            states[i] = KegSlotState.Empty;
            tanks[i] = null;
            RebuildVisual(i);
        }
        NotifyChanged();
    }

    private void RebuildVisual(int slot)
    {
        if (tankVisuals[slot] != null)
        {
            Destroy(tankVisuals[slot]);
            tankVisuals[slot] = null;
        }

        if (states[slot] != KegSlotState.Filled || tanks[slot] == null) return;

        GameObject visual = TankVisual.Create(transform, true, tanks[slot].Recipe, tankSortingOrder);
        Vector2 pos = GetTankPosition(slot);
        visual.transform.position = new Vector3(pos.x, pos.y, 0f);
        tankVisuals[slot] = visual;
    }

    private void NotifyChanged()
    {
        Changed?.Invoke();
    }
}
