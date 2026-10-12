using System.Collections;
using UnityEngine;

/// <summary>
/// 술통 배송 시스템. 발효가 끝난 발효통의 술을 술통에 담아 위층 펍의 바 선반 자리로 보낸다.
///
/// 순서:
///  1) 술통이 발효통 뒤쪽 컨베이어 벨트 위에 나타난다.
///  2) 잠깐(약 1초) 뒤 벨트가 빠르게 돌면서 술통을 승강기로 보낸다.
///     아래쪽 줄: 남쪽 벨트(오른쪽 → 왼쪽) → 육교(아래 → 위) → 북쪽 벨트(왼쪽 → 오른쪽)
///     위쪽 줄: 북쪽 벨트(왼쪽 → 오른쪽)
///  3) 승강기 문이 닫히고 술통이 위층으로 올라간다.
///  4) 펍 벽의 승강기 문에서 술통이 나와 벽 벨트를 타고 고른 자리 위까지 간다 (오른쪽 → 왼쪽).
///  5) 기계 팔이 위에서 내려와 술통을 집어 선반 자리에 내려놓는다.
///
/// 화면(UI)과 분리된 시스템이라, 양조 화면이든 나중에 만들 태블릿이든 TryDeliver() 하나만 부르면 된다.
/// 한 번에 한 통만 보낸다 (벨트와 승강기가 하나뿐이라서). 중단되면 발효통과 선반 자리를 원래대로 되돌린다.
/// </summary>
public class KegDeliverySystem : MonoBehaviour
{
    public static KegDeliverySystem Instance { get; private set; }

    [Header("Brewery (지하)")]
    [SerializeField] private Transform southWestCorner; // 남쪽 벨트의 왼쪽 끝 = 육교 아래 끝
    [SerializeField] private Transform northWestCorner; // 육교 위 끝 = 북쪽 벨트의 왼쪽 끝
    [SerializeField] private Transform liftPoint;       // 승강기 안
    [SerializeField] private BeltScroller southBelt;
    [SerializeField] private BeltScroller bridgeBelt;
    [SerializeField] private BeltScroller northBelt;
    [SerializeField] private Transform liftDoor;
    [SerializeField] private SpriteRenderer liftLamp;

    [Header("Pub (지상)")]
    [SerializeField] private BarKegShelf shelf;
    [SerializeField] private Transform hatchPoint;      // 펍 승강기 문 안쪽 (술통이 나타나는 곳)
    [SerializeField] private Transform hatchDoor;
    [SerializeField] private SpriteRenderer hatchLamp;
    [SerializeField] private BeltScroller pubBelt;
    [SerializeField] private Transform armTop;          // 기계 팔이 내려오기 시작하는 높이 (벽 맨 위)

    [Header("Timing")]
    [Tooltip("술통이 벨트에 나타난 뒤 벨트가 돌기 시작할 때까지의 시간(초)")]
    [SerializeField] private float startDelay = 1f;
    [Tooltip("지하 벨트 속도 (유닛/초)")]
    [SerializeField] private float breweryBeltSpeed = 12f;
    [Tooltip("펍 벽 벨트 속도 (유닛/초)")]
    [SerializeField] private float pubBeltSpeed = 5f;
    [Tooltip("승강기가 위층으로 올라가는 시간(초)")]
    [SerializeField] private float liftSeconds = 1.2f;
    [SerializeField] private float doorSeconds = 0.25f;
    [SerializeField] private float armDescendSeconds = 0.8f;
    [SerializeField] private float armCarrySeconds = 0.9f;
    [SerializeField] private float armRetractSeconds = 0.6f;

    [Header("Sorting")]
    [SerializeField] private int breweryKegOrder = 2;  // 바닥 벨트 위, 플레이어(5) 아래
    [SerializeField] private int bridgeKegOrder = 11;  // 육교(8~9) 위
    [SerializeField] private int armOrder = 4;         // 펍 술통(3) 위

    private static readonly Color LampOff = new Color(0.45f, 0.12f, 0.10f);
    private static readonly Color LampOn = new Color(0.35f, 0.90f, 0.40f);
    private static readonly Color ArmColor = new Color(0.55f, 0.56f, 0.60f);
    private static readonly Color ArmDark = new Color(0.25f, 0.26f, 0.29f);

    // 진행 중인 배송 (없으면 null). 중단됐을 때 되돌리기 위해 기억한다.
    private Coroutine routine;
    private FermentationTank activeTank;
    private int activeSlot = -1;
    private bool resolved;      // 술통이 이미 선반에 놓였는지
    private GameObject kegObject;
    private GameObject armObject;

    private Vector3 liftDoorScale;
    private Vector3 hatchDoorScale;
    private bool doorScalesCached;

    /// <summary>지금 술통을 옮기는 중인지 (옮기는 중에는 새로 보낼 수 없다).</summary>
    public bool IsBusy => routine != null;

    public BarKegShelf Shelf => shelf != null ? shelf : BarKegShelf.Instance;

    public void SetupBrewery(Transform southWest, Transform northWest, Transform lift,
        BeltScroller south, BeltScroller bridge, BeltScroller north, Transform door, SpriteRenderer lamp)
    {
        southWestCorner = southWest;
        northWestCorner = northWest;
        liftPoint = lift;
        southBelt = south;
        bridgeBelt = bridge;
        northBelt = north;
        liftDoor = door;
        liftLamp = lamp;
    }

    public void SetupPub(BarKegShelf kegShelf, Transform hatch, Transform door, SpriteRenderer lamp, BeltScroller belt, Transform armStart)
    {
        shelf = kegShelf;
        hatchPoint = hatch;
        hatchDoor = door;
        hatchLamp = lamp;
        pubBelt = belt;
        armTop = armStart;
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // 오브젝트가 꺼지면 코루틴이 멈춘다. 발효통/선반 자리가 "배송 중"에 갇히지 않게 되돌린다.
    private void OnDisable()
    {
        CancelDelivery();
    }

    // ═══════════════════════════════════════════════════════════
    //  외부에서 부르는 기능 (양조 화면, 태블릿 등)
    // ═══════════════════════════════════════════════════════════

    /// <summary>이 발효통의 술을 이 자리(0 = 맨 오른쪽)로 지금 보낼 수 있는지.</summary>
    public bool CanDeliver(FermentationTank tank, int slot)
    {
        BarKegShelf target = Shelf;
        return !IsBusy && tank != null && tank.IsReadyToShip && target != null && target.IsFree(slot)
            && southWestCorner != null && northWestCorner != null && liftPoint != null && hatchPoint != null;
    }

    /// <summary>배송을 시작한다. 시작에 성공하면 true (도착까지는 연출 시간이 걸린다).</summary>
    public bool TryDeliver(FermentationTank tank, int slot)
    {
        if (!CanDeliver(tank, slot)) return false;

        BarKegShelf target = Shelf;
        if (!target.Reserve(slot)) return false;

        BrewRecipe recipe = tank.BeginShipping();
        if (recipe == null)
        {
            target.CancelReserve(slot);
            return false;
        }

        activeTank = tank;
        activeSlot = slot;
        resolved = false;
        routine = StartCoroutine(DeliveryRoutine(tank, slot, recipe));
        return true;
    }

    /// <summary>
    /// 진행 중인 배송을 중단한다. 술통이 아직 선반에 놓이지 않았으면
    /// 발효통을 "발효 완료"로, 선반 자리를 "비어 있음"으로 되돌린다. (불러오기 전에도 호출한다)
    /// </summary>
    public void CancelDelivery()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;

        if (activeSlot >= 0 && !resolved)
        {
            if (activeTank != null) activeTank.CancelShipping();
            BarKegShelf target = Shelf;
            if (target != null) target.CancelReserve(activeSlot);
        }
        activeTank = null;
        activeSlot = -1;
        resolved = false;

        if (kegObject != null) Destroy(kegObject);
        if (armObject != null) Destroy(armObject);
        kegObject = null;
        armObject = null;

        StopAllBelts();
        ResetDoorsAndLamps();
    }

    // ═══════════════════════════════════════════════════════════
    //  연출
    // ═══════════════════════════════════════════════════════════

    private IEnumerator DeliveryRoutine(FermentationTank tank, int slot, BrewRecipe recipe)
    {
        CacheDoorScales();
        BarKegShelf target = Shelf;

        float southY = southWestCorner.position.y;
        float northY = northWestCorner.position.y;
        Vector2 tankPos = tank.transform.position;
        bool fromSouthRow = Mathf.Abs(tankPos.y - southY) < Mathf.Abs(tankPos.y - northY);

        // 1) 술통이 발효통 뒤쪽(벽 쪽) 벨트 위에 나타난다
        Vector2 start = new Vector2(tankPos.x, fromSouthRow ? southY : northY);
        kegObject = KegVisual.Create(transform, false, recipe, breweryKegOrder);
        kegObject.transform.position = new Vector3(start.x, start.y, 0f);

        // 나타날 때 살짝 커졌다 돌아오는 연출을 하면서 기다린다
        for (float t = 0f; t < startDelay; t += Time.deltaTime)
        {
            float pop = Mathf.Clamp01(t / 0.2f);
            kegObject.transform.localScale = Vector3.one * Mathf.Lerp(1.35f, 1f, pop);
            yield return null;
        }
        kegObject.transform.localScale = Vector3.one;

        // 2) 벨트가 빠르게 돌면서 승강기로 보낸다
        RunBelt(southBelt, breweryBeltSpeed);
        RunBelt(bridgeBelt, breweryBeltSpeed);
        RunBelt(northBelt, breweryBeltSpeed);

        if (fromSouthRow)
        {
            yield return MoveKeg(southWestCorner.position, breweryBeltSpeed);

            KegVisual.SetOrder(kegObject, bridgeKegOrder); // 육교 위에서는 육교보다 앞에 그린다
            yield return MoveKeg(northWestCorner.position, breweryBeltSpeed);
            KegVisual.SetOrder(kegObject, breweryKegOrder);
        }

        yield return AnimateDoor(liftDoor, liftDoorScale, true);
        yield return MoveKeg(liftPoint.position, breweryBeltSpeed);
        StopAllBelts();
        yield return AnimateDoor(liftDoor, liftDoorScale, false);

        // 3) 승강기가 위층으로 올라간다 (술통이 서서히 사라지고 표시등이 켜진다)
        SetLamp(liftLamp, true);
        for (float t = 0f; t < liftSeconds; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01(t / liftSeconds);
            KegVisual.SetAlpha(kegObject, 1f - k);
            kegObject.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.6f, k);
            yield return null;
        }
        Destroy(kegObject);
        kegObject = null;
        SetLamp(liftLamp, false);

        // 4) 펍: 벽의 승강기 문에서 술통이 나와 벽 벨트를 타고 고른 자리 위까지 간다
        Vector2 hatchPos = hatchPoint.position;
        Vector2 slotPos = target.GetKegPosition(slot);
        Vector2 beltStop = new Vector2(slotPos.x, hatchPos.y);

        SetLamp(hatchLamp, true);
        kegObject = KegVisual.Create(transform, true, recipe, target.KegSortingOrder);
        kegObject.transform.position = new Vector3(hatchPos.x, hatchPos.y, 0f);

        yield return AnimateDoor(hatchDoor, hatchDoorScale, true);
        RunBelt(pubBelt, pubBeltSpeed);
        yield return MoveKeg(beltStop, pubBeltSpeed);
        StopAllBelts();
        yield return AnimateDoor(hatchDoor, hatchDoorScale, false);
        SetLamp(hatchLamp, false);

        // 5) 기계 팔이 위에서 내려와 술통을 집어 선반 자리에 내려놓는다
        float topY = armTop != null ? armTop.position.y : hatchPos.y + 4f;
        float gripOffset = KegVisual.FrontHeight * 0.5f + 0.05f; // 술통 중심에서 팔 끝(술통 윗면 바로 위)까지

        armObject = new GameObject("Keg_Arm");
        armObject.transform.SetParent(transform, true);
        Transform rod = KegVisual.AddPiece(armObject.transform, "Rod", Vector2.zero, Vector2.one, ArmDark, 0);
        Transform head = KegVisual.AddPiece(armObject.transform, "Head", Vector2.zero, Vector2.one, ArmColor, 1);
        Transform clawLeft = KegVisual.AddPiece(armObject.transform, "Claw_Left", Vector2.zero, Vector2.one, ArmColor, 1);
        Transform clawRight = KegVisual.AddPiece(armObject.transform, "Claw_Right", Vector2.zero, Vector2.one, ArmColor, 1);
        KegVisual.SetOrder(armObject, armOrder);

        // 내려오기 (집게는 벌린 채로)
        float gripY = beltStop.y + gripOffset;
        for (float t = 0f; t < armDescendSeconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / armDescendSeconds);
            PlaceArm(rod, head, clawLeft, clawRight, beltStop.x, topY, Mathf.Lerp(topY, gripY, k), 1f);
            yield return null;
        }

        // 집게 오므리기
        for (float t = 0f; t < 0.2f; t += Time.deltaTime)
        {
            PlaceArm(rod, head, clawLeft, clawRight, beltStop.x, topY, gripY, 1f - Mathf.Clamp01(t / 0.2f));
            yield return null;
        }

        // 선반 자리로 옮기기 (술통이 팔에 매달려 살짝 흔들린다)
        float placeY = slotPos.y + gripOffset;
        for (float t = 0f; t < armCarrySeconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / armCarrySeconds);
            float tipY = Mathf.Lerp(gripY, placeY, k);
            float sway = Mathf.Sin(t * 14f) * 0.04f * (1f - k);
            PlaceArm(rod, head, clawLeft, clawRight, beltStop.x, topY, tipY, 0f);
            kegObject.transform.position = new Vector3(slotPos.x + sway, tipY - gripOffset, 0f);
            yield return null;
        }

        // 내려놓기: 여기서부터 술통은 선반의 것이다 (선반이 자기 술통 그림을 만든다)
        Destroy(kegObject);
        kegObject = null;
        target.Fill(slot, recipe, recipe.resultAmount);
        tank.FinishShipping();
        resolved = true;

        // 집게를 벌리고 다시 올라간다
        for (float t = 0f; t < armRetractSeconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / armRetractSeconds);
            PlaceArm(rod, head, clawLeft, clawRight, beltStop.x, topY, Mathf.Lerp(placeY, topY, k), Mathf.Clamp01(t / 0.15f));
            yield return null;
        }

        Destroy(armObject);
        armObject = null;

        activeTank = null;
        activeSlot = -1;
        resolved = false;
        routine = null;
    }

    private IEnumerator MoveKeg(Vector2 target, float speed)
    {
        while (kegObject != null)
        {
            Vector2 pos = kegObject.transform.position;
            if ((pos - target).sqrMagnitude < 0.0001f) break;

            pos = Vector2.MoveTowards(pos, target, speed * Time.deltaTime);
            kegObject.transform.position = new Vector3(pos.x, pos.y, 0f);
            yield return null;
        }
    }

    // 기계 팔 배치. tipY = 팔 끝(술통 윗면 바로 위) 높이, open = 집게가 벌어진 정도(0~1)
    private static void PlaceArm(Transform rod, Transform head, Transform clawLeft, Transform clawRight,
        float x, float topY, float tipY, float open)
    {
        float rodLength = Mathf.Max(0.01f, topY - tipY);
        rod.position = new Vector3(x, (topY + tipY) * 0.5f, 0f);
        rod.localScale = new Vector3(0.16f, rodLength, 1f);

        head.position = new Vector3(x, tipY + 0.06f, 0f);
        head.localScale = new Vector3(KegVisual.FrontWidth + 0.5f, 0.14f, 1f);

        float clawX = KegVisual.FrontWidth * 0.5f + 0.06f + 0.14f * open;
        float clawY = tipY - 0.3f;
        clawLeft.position = new Vector3(x - clawX, clawY, 0f);
        clawRight.position = new Vector3(x + clawX, clawY, 0f);
        clawLeft.localScale = new Vector3(0.1f, 0.72f, 1f);
        clawRight.localScale = new Vector3(0.1f, 0.72f, 1f);
    }

    // ═══════════════════════════════════════════════════════════
    //  문 / 표시등 / 벨트
    // ═══════════════════════════════════════════════════════════

    private void CacheDoorScales()
    {
        if (doorScalesCached) return;

        if (liftDoor != null) liftDoorScale = liftDoor.localScale;
        if (hatchDoor != null) hatchDoorScale = hatchDoor.localScale;
        doorScalesCached = true;
    }

    // 문은 셔터처럼 세로로 줄어들며 열린다
    private IEnumerator AnimateDoor(Transform door, Vector3 closedScale, bool open)
    {
        if (door == null) yield break;

        float from = open ? 1f : 0.05f;
        float to = open ? 0.05f : 1f;
        for (float t = 0f; t < doorSeconds; t += Time.deltaTime)
        {
            float k = Mathf.Lerp(from, to, t / doorSeconds);
            door.localScale = new Vector3(closedScale.x, closedScale.y * k, closedScale.z);
            yield return null;
        }
        door.localScale = new Vector3(closedScale.x, closedScale.y * to, closedScale.z);
    }

    private void ResetDoorsAndLamps()
    {
        if (doorScalesCached)
        {
            if (liftDoor != null) liftDoor.localScale = liftDoorScale;
            if (hatchDoor != null) hatchDoor.localScale = hatchDoorScale;
        }
        SetLamp(liftLamp, false);
        SetLamp(hatchLamp, false);
    }

    private static void SetLamp(SpriteRenderer lamp, bool on)
    {
        if (lamp != null) lamp.color = on ? LampOn : LampOff;
    }

    private static void RunBelt(BeltScroller belt, float speed)
    {
        if (belt != null) belt.Run(speed);
    }

    private void StopAllBelts()
    {
        if (southBelt != null) southBelt.Stop();
        if (bridgeBelt != null) bridgeBelt.Stop();
        if (northBelt != null) northBelt.Stop();
        if (pubBelt != null) pubBelt.Stop();
    }
}
