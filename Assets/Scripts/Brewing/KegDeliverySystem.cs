using System.Collections;
using UnityEngine;

/// <summary>
/// 발효통 운반 시스템. 지하 양조장의 발효통을 통째로 위층 펍의 바 선반으로 올리고, 다시 지하로 내린다.
///
/// 올리기 (TrySendUp):
///  1) 발효통이 제자리에서 사라지고(빈자리) 뒤쪽 컨베이어 벨트 위에 나타난다.
///  2) 잠깐(약 1초) 뒤 벨트가 빠르게 돌면서 승강기로 보낸다.
///     아래쪽 줄: 남쪽 벨트(오른쪽 → 왼쪽) → 육교(아래 → 위) → 북쪽 벨트(왼쪽 → 오른쪽)
///     위쪽 줄: 북쪽 벨트(왼쪽 → 오른쪽)
///  3) 승강기 문이 닫히고 위층으로 올라간다.
///  4) 펍 벽의 승강기 문에서 나와 벽 벨트를 타고 고른 자리 위까지 간다 (오른쪽 → 왼쪽).
///  5) 기계 팔이 위에서 내려와 집어서 선반 자리에 내려놓는다.
///
/// 내리기 (TryLower): 위 순서를 거꾸로. 기계 팔이 선반에서 집어 벽 벨트에 올리고,
///  승강기로 내려가 벨트를 거꾸로 타고 지하의 원래 자리로 돌아간다. 통이 비어 있든 술이 남아 있든 내릴 수 있다.
///
/// 바꾸기 (TrySwap): 선반이 가득 찼을 때. 고른 자리의 통을 먼저 내리고, 그 자리에 새 통을 올린다.
///
/// 화면(UI)과 분리된 시스템이라, 양조 화면이든 나중에 만들 태블릿이든 위 세 함수만 부르면 된다.
/// 한 번에 한 작업만 한다 (벨트와 승강기가 하나뿐이라서). 중단되면 통과 선반 자리를 출발 전 상태로 되돌린다.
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
    [SerializeField] private Transform hatchPoint;      // 펍 승강기 문 안쪽 (발효통이 나타나는 곳, 통의 중심 높이)
    [SerializeField] private Transform hatchDoor;
    [SerializeField] private SpriteRenderer hatchLamp;
    [SerializeField] private BeltScroller pubBelt;
    [SerializeField] private Transform armTop;          // 기계 팔이 내려오기 시작하는 높이 (벽 맨 위)

    [Header("Timing")]
    [Tooltip("발효통이 벨트에 나타난 뒤 벨트가 돌기 시작할 때까지의 시간(초)")]
    [SerializeField] private float startDelay = 1f;
    [Tooltip("지하 벨트 속도 (유닛/초)")]
    [SerializeField] private float breweryBeltSpeed = 12f;
    [Tooltip("펍 벽 벨트 속도 (유닛/초)")]
    [SerializeField] private float pubBeltSpeed = 5f;
    [Tooltip("승강기가 층 사이를 오가는 시간(초)")]
    [SerializeField] private float liftSeconds = 1.2f;
    [SerializeField] private float doorSeconds = 0.25f;
    [SerializeField] private float armDescendSeconds = 0.8f;
    [SerializeField] private float armCarrySeconds = 0.9f;
    [SerializeField] private float armRetractSeconds = 0.6f;
    [Tooltip("기계 팔이 통을 집은 뒤 옮기기 전에 들어 올리는 높이")]
    [SerializeField] private float armLiftHeight = 0.55f;
    [Tooltip("들어 올리는 데 걸리는 시간(초)")]
    [SerializeField] private float armLiftSeconds = 0.35f;
    [Tooltip("들어 올렸을 때 통이 커 보이는 비율 (화면 쪽으로 들린 느낌)")]
    [SerializeField] private float armLiftScale = 1.08f;

    [Header("Sorting")]
    [SerializeField] private int breweryTankOrder = 2;  // 바닥 벨트 위, 플레이어(5) 아래
    [SerializeField] private int bridgeTankOrder = 12;  // 육교(8~11) 위
    [SerializeField] private int armOrder = 4;          // 펍의 발효통(3) 위

    private static readonly Color LampOff = new Color(0.45f, 0.12f, 0.10f);
    private static readonly Color LampOn = new Color(0.35f, 0.90f, 0.40f);
    private static readonly Color ArmColor = new Color(0.55f, 0.56f, 0.60f);
    private static readonly Color ArmDark = new Color(0.25f, 0.26f, 0.29f);

    // 가로 벨트 위에서는 통을 옆으로 눕혀(90도) 통의 폭이 벨트 폭에 맞게 한다. 세로 벨트(육교)에서는 그대로.
    private static readonly Quaternion OnHorizontalBelt = Quaternion.Euler(0f, 0f, 90f);
    private static readonly Quaternion OnVerticalBelt = Quaternion.identity;

    private Coroutine routine;

    // 진행 중인 작업 기록 (중단됐을 때 출발 전 상태로 되돌리기 위해)
    private FermentationTank upTank;
    private int upSlot = -1;
    private bool upStarted;
    private bool upResolved;

    private FermentationTank downTank;
    private int downSlot = -1;
    private bool downStarted;
    private bool downResolved;

    private GameObject cargo;     // 옮겨지는 발효통 그림
    private GameObject armObject;
    private Transform armRod, armHead, armClawLeft, armClawRight;

    private Vector3 liftDoorScale;
    private Vector3 hatchDoorScale;
    private bool doorScalesCached;

    /// <summary>지금 발효통을 옮기는 중인지 (옮기는 중에는 새 작업을 시작할 수 없다).</summary>
    public bool IsBusy => routine != null;

    public BarKegShelf Shelf => shelf != null ? shelf : BarKegShelf.Instance;

    private bool IsWired => southWestCorner != null && northWestCorner != null && liftPoint != null && hatchPoint != null && Shelf != null;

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

    // 오브젝트가 꺼지면 코루틴이 멈춘다. 발효통/선반 자리가 "이동 중"에 갇히지 않게 되돌린다.
    private void OnDisable()
    {
        CancelDelivery();
    }

    // ═══════════════════════════════════════════════════════════
    //  외부에서 부르는 기능 (양조 화면, 태블릿 등)
    // ═══════════════════════════════════════════════════════════

    /// <summary>지하의 이 발효통을 선반의 이 빈 자리(0 = 맨 오른쪽)로 지금 올릴 수 있는지.</summary>
    public bool CanSendUp(FermentationTank tank, int slot)
    {
        return !IsBusy && IsWired && tank != null && tank.IsReadyToShip && Shelf.IsFree(slot);
    }

    /// <summary>선반의 이 자리에 있는 발효통을 지금 지하로 내릴 수 있는지.</summary>
    public bool CanLower(int slot)
    {
        return !IsBusy && IsWired && Shelf.IsFilled(slot);
    }

    /// <summary>선반의 이 자리 통을 내리고, 그 자리에 지하의 이 발효통을 올릴 수 있는지.</summary>
    public bool CanSwap(FermentationTank tank, int slot)
    {
        return !IsBusy && IsWired && tank != null && tank.IsReadyToShip && Shelf.IsFilled(slot);
    }

    /// <summary>올리기를 시작한다. 시작에 성공하면 true (도착까지는 연출 시간이 걸린다).</summary>
    public bool TrySendUp(FermentationTank tank, int slot)
    {
        if (!CanSendUp(tank, slot)) return false;

        routine = StartCoroutine(RunJobs(null, -1, tank, slot));
        return true;
    }

    /// <summary>내리기를 시작한다. 시작에 성공하면 true.</summary>
    public bool TryLower(int slot)
    {
        if (!CanLower(slot)) return false;

        routine = StartCoroutine(RunJobs(Shelf.GetTank(slot), slot, null, -1));
        return true;
    }

    /// <summary>선반이 가득 찼을 때: 이 자리의 통을 먼저 내린 뒤, 같은 자리에 지하의 이 발효통을 올린다.</summary>
    public bool TrySwap(FermentationTank tank, int slot)
    {
        if (!CanSwap(tank, slot)) return false;

        routine = StartCoroutine(RunJobs(Shelf.GetTank(slot), slot, tank, slot));
        return true;
    }

    /// <summary>
    /// 진행 중인 작업을 중단하고, 아직 도착하지 않은 발효통과 선반 자리를 출발 전 상태로 되돌린다.
    /// (불러오기 전에도 호출한다)
    /// </summary>
    public void CancelDelivery()
    {
        StopAllCoroutines();
        routine = null;

        BarKegShelf target = Shelf;

        // 올리던 통: 지하 제자리로 되돌리고 선반 자리의 잠금을 푼다
        if (upStarted && !upResolved)
        {
            if (upTank != null) upTank.ArriveOnFloor();
            if (target != null) target.CancelReserve(upSlot);
        }

        // 내리던 통: 선반 자리에 다시 올려놓는다
        if (downStarted && !downResolved && target != null && downTank != null)
        {
            target.CancelReserve(downSlot);
            if (target.Place(downSlot, downTank)) downTank.ArriveAtBar(downSlot);
        }

        ClearJobRecords();

        if (cargo != null) Destroy(cargo);
        if (armObject != null) Destroy(armObject);
        cargo = null;
        armObject = null;

        StopAllBelts();
        ResetDoorsAndLamps();
    }

    private void ClearJobRecords()
    {
        upTank = null;
        upSlot = -1;
        upStarted = false;
        upResolved = false;
        downTank = null;
        downSlot = -1;
        downStarted = false;
        downResolved = false;
    }

    // ═══════════════════════════════════════════════════════════
    //  작업 순서
    // ═══════════════════════════════════════════════════════════

    // 내리기(있으면) → 올리기(있으면) 순서로 실행한다
    private IEnumerator RunJobs(FermentationTank lowerTank, int lowerSlot, FermentationTank raiseTank, int raiseSlot)
    {
        CacheDoorScales();

        if (lowerTank != null)
            yield return LowerRoutine(lowerSlot);

        if (raiseTank != null && raiseTank.IsReadyToShip && Shelf.IsFree(raiseSlot))
            yield return SendUpRoutine(raiseTank, raiseSlot);

        ClearJobRecords();
        routine = null;
    }

    // ── 올리기: 지하 제자리 → 벨트 → 승강기 → 펍 벽 벨트 → 기계 팔 → 선반 ──
    private IEnumerator SendUpRoutine(FermentationTank tank, int slot)
    {
        BarKegShelf target = Shelf;
        BrewRecipe recipe = tank.Recipe;

        float southY = southWestCorner.position.y;
        float northY = northWestCorner.position.y;
        Vector2 home = tank.transform.position;
        bool southRow = Mathf.Abs(home.y - southY) < Mathf.Abs(home.y - northY);

        upTank = tank;
        upSlot = slot;
        upResolved = false;
        upStarted = true;
        target.Reserve(slot);
        tank.BeginMove(); // 제자리에서 사라진다 (빈자리)

        // 1) 뒤쪽(벽 쪽) 벨트 위에 나타난다
        cargo = TankVisual.Create(transform, false, recipe, breweryTankOrder);
        SetCargo(new Vector2(home.x, southRow ? southY : northY), OnHorizontalBelt);
        yield return PopIn(startDelay);

        // 2) 벨트가 빠르게 돌면서 승강기로 보낸다
        RunBreweryBelts(false);
        if (southRow)
        {
            yield return MoveCargo(southWestCorner.position, breweryBeltSpeed);

            cargo.transform.rotation = OnVerticalBelt;
            TankVisual.SetOrder(cargo, bridgeTankOrder); // 육교 위에서는 육교보다 앞에 그린다
            yield return MoveCargo(northWestCorner.position, breweryBeltSpeed);

            cargo.transform.rotation = OnHorizontalBelt;
            TankVisual.SetOrder(cargo, breweryTankOrder);
        }

        yield return AnimateDoor(liftDoor, liftDoorScale, true);
        yield return MoveCargo(liftPoint.position, breweryBeltSpeed);
        StopAllBelts();
        yield return AnimateDoor(liftDoor, liftDoorScale, false);

        // 3) 승강기가 위층으로 올라간다
        SetLamp(liftLamp, true);
        yield return FadeCargo(1f, 0f, liftSeconds);
        Destroy(cargo);
        cargo = null;
        SetLamp(liftLamp, false);

        // 4) 펍: 벽의 승강기 문에서 나와 벽 벨트를 타고 고른 자리 위까지 간다
        Vector2 hatchPos = hatchPoint.position;
        Vector2 slotPos = target.GetTankPosition(slot);
        Vector2 beltStop = new Vector2(slotPos.x, hatchPos.y);

        SetLamp(hatchLamp, true);
        cargo = TankVisual.Create(transform, true, recipe, target.TankSortingOrder);
        SetCargo(hatchPos, Quaternion.identity);

        yield return AnimateDoor(hatchDoor, hatchDoorScale, true);
        if (pubBelt != null) pubBelt.Run(pubBeltSpeed);
        yield return MoveCargo(beltStop, pubBeltSpeed);
        StopAllBelts();
        yield return AnimateDoor(hatchDoor, hatchDoorScale, false);
        SetLamp(hatchLamp, false);

        // 5) 기계 팔이 위에서 내려와 집어서 선반 자리에 내려놓는다
        float topY = ArmTopY(hatchPos);
        float gripY = beltStop.y + GripOffset;
        float placeY = slotPos.y + GripOffset;

        CreateArm();
        yield return MoveArm(beltStop.x, topY, topY, gripY, 1f, 1f, armDescendSeconds, false);
        yield return MoveArm(beltStop.x, topY, gripY, gripY, 1f, 0f, 0.2f, false);       // 집게 오므리기

        // 벨트에서 살짝 들어 올렸다가(통이 조금 커 보인다) 잠깐 멈춘 뒤, 선반 자리로 내려놓는다
        float liftedY = gripY + armLiftHeight;
        yield return MoveArm(beltStop.x, topY, gripY, liftedY, 0f, 0f, armLiftSeconds, true, 1f, armLiftScale);
        yield return new WaitForSeconds(0.12f);
        yield return MoveArm(beltStop.x, topY, liftedY, placeY, 0f, 0f, armCarrySeconds, true, armLiftScale, 1f);

        // 내려놓기: 여기서부터 통은 선반에 있다 (선반이 자기 그림을 만든다)
        Destroy(cargo);
        cargo = null;
        target.Place(slot, tank);
        tank.ArriveAtBar(slot);
        upResolved = true;

        yield return MoveArm(beltStop.x, topY, placeY, topY, 0f, 1f, armRetractSeconds, false);
        DestroyArm();
    }

    // ── 내리기: 선반 → 기계 팔 → 펍 벽 벨트 → 승강기 → 지하 벨트(거꾸로) → 제자리 ──
    private IEnumerator LowerRoutine(int slot)
    {
        BarKegShelf target = Shelf;

        FermentationTank tank = target.TakeForLowering(slot); // 선반에서 들어내고 자리를 잠근다
        if (tank == null) yield break;

        BrewRecipe recipe = tank.Recipe;
        downTank = tank;
        downSlot = slot;
        downResolved = false;
        downStarted = true;
        tank.BeginMove();

        Vector2 hatchPos = hatchPoint.position;
        Vector2 slotPos = target.GetTankPosition(slot);
        Vector2 beltStop = new Vector2(slotPos.x, hatchPos.y);

        cargo = TankVisual.Create(transform, true, recipe, target.TankSortingOrder);
        SetCargo(slotPos, Quaternion.identity);

        // 1) 기계 팔이 내려와 선반의 통을 집어 벽 벨트 위에 올려놓는다
        float topY = ArmTopY(hatchPos);
        float gripY = beltStop.y + GripOffset;
        float placeY = slotPos.y + GripOffset;

        CreateArm();
        yield return MoveArm(slotPos.x, topY, topY, placeY, 1f, 1f, armDescendSeconds, false);
        yield return MoveArm(slotPos.x, topY, placeY, placeY, 1f, 0f, 0.2f, false);     // 집게 오므리기

        // 선반에서 벨트보다 조금 높이 들어 올렸다가(통이 조금 커 보인다) 잠깐 멈춘 뒤, 벨트 위에 내려놓는다
        float liftedY = gripY + armLiftHeight;
        yield return MoveArm(slotPos.x, topY, placeY, liftedY, 0f, 0f, armCarrySeconds, true, 1f, armLiftScale);
        yield return new WaitForSeconds(0.12f);
        yield return MoveArm(slotPos.x, topY, liftedY, gripY, 0f, 0f, armLiftSeconds, true, armLiftScale, 1f);
        SetCargo(beltStop, Quaternion.identity);
        yield return MoveArm(slotPos.x, topY, gripY, topY, 0f, 1f, armRetractSeconds, false);
        DestroyArm();

        // 2) 벽 벨트가 거꾸로(오른쪽으로) 돌아 승강기 문으로 들어간다
        SetLamp(hatchLamp, true);
        yield return AnimateDoor(hatchDoor, hatchDoorScale, true);
        if (pubBelt != null) pubBelt.Run(pubBeltSpeed, true);
        yield return MoveCargo(hatchPos, pubBeltSpeed);
        StopAllBelts();
        yield return AnimateDoor(hatchDoor, hatchDoorScale, false);

        // 3) 승강기가 지하로 내려간다
        yield return FadeCargo(1f, 0f, liftSeconds * 0.5f);
        Destroy(cargo);
        cargo = null;
        SetLamp(hatchLamp, false);

        float southY = southWestCorner.position.y;
        float northY = northWestCorner.position.y;
        Vector2 home = tank.transform.position;
        bool southRow = Mathf.Abs(home.y - southY) < Mathf.Abs(home.y - northY);

        SetLamp(liftLamp, true);
        cargo = TankVisual.Create(transform, false, recipe, breweryTankOrder);
        SetCargo(liftPoint.position, OnHorizontalBelt);
        yield return FadeCargo(0f, 1f, liftSeconds * 0.5f);
        SetLamp(liftLamp, false);

        // 4) 지하 벨트가 거꾸로 돌아 원래 자리 뒤까지 간다
        yield return AnimateDoor(liftDoor, liftDoorScale, true);
        RunBreweryBelts(true);

        if (southRow)
        {
            yield return MoveCargo(northWestCorner.position, breweryBeltSpeed);
            StartCoroutine(AnimateDoor(liftDoor, liftDoorScale, false)); // 통이 멀어진 뒤 문을 닫는다

            cargo.transform.rotation = OnVerticalBelt;
            TankVisual.SetOrder(cargo, bridgeTankOrder);
            yield return MoveCargo(southWestCorner.position, breweryBeltSpeed);

            cargo.transform.rotation = OnHorizontalBelt;
            TankVisual.SetOrder(cargo, breweryTankOrder);
            yield return MoveCargo(new Vector2(home.x, southY), breweryBeltSpeed);
        }
        else
        {
            yield return MoveCargo(new Vector2(home.x, northY), breweryBeltSpeed);
            yield return AnimateDoor(liftDoor, liftDoorScale, false);
        }
        StopAllBelts();

        // 5) 벨트에서 제자리로 돌아온다
        yield return new WaitForSeconds(0.3f);
        Destroy(cargo);
        cargo = null;
        tank.ArriveOnFloor();
        target.Clear(slot);
        downResolved = true;
    }

    // ═══════════════════════════════════════════════════════════
    //  옮겨지는 통 (cargo)
    // ═══════════════════════════════════════════════════════════

    private void SetCargo(Vector2 position, Quaternion rotation)
    {
        if (cargo == null) return;
        cargo.transform.position = new Vector3(position.x, position.y, 0f);
        cargo.transform.rotation = rotation;
    }

    // 나타날 때 살짝 커졌다 돌아오는 연출을 하면서 기다린다
    private IEnumerator PopIn(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            if (cargo != null) cargo.transform.localScale = Vector3.one * Mathf.Lerp(1.2f, 1f, Mathf.Clamp01(t / 0.2f));
            yield return null;
        }
        if (cargo != null) cargo.transform.localScale = Vector3.one;
    }

    private IEnumerator MoveCargo(Vector2 target, float speed)
    {
        while (cargo != null)
        {
            Vector2 pos = cargo.transform.position;
            if ((pos - target).sqrMagnitude < 0.0001f) break;

            pos = Vector2.MoveTowards(pos, target, speed * Time.deltaTime);
            cargo.transform.position = new Vector3(pos.x, pos.y, 0f);
            yield return null;
        }
    }

    private IEnumerator FadeCargo(float fromAlpha, float toAlpha, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            TankVisual.SetAlpha(cargo, Mathf.Lerp(fromAlpha, toAlpha, t / seconds));
            yield return null;
        }
        TankVisual.SetAlpha(cargo, toAlpha);
    }

    // ═══════════════════════════════════════════════════════════
    //  기계 팔 (벽 위에서 내려온다)
    // ═══════════════════════════════════════════════════════════

    // 통의 중심에서 팔 끝(통 윗면 바로 위)까지의 높이
    private static float GripOffset => TankVisual.FrontHeight * 0.5f + 0.05f;

    private float ArmTopY(Vector2 hatchPos)
    {
        return armTop != null ? armTop.position.y : hatchPos.y + 4f;
    }

    private void CreateArm()
    {
        DestroyArm();

        armObject = new GameObject("Tank_Arm");
        armObject.transform.SetParent(transform, true);
        armRod = TankVisual.AddPiece(armObject.transform, "Rod", Vector2.zero, Vector2.one, ArmDark, 0);
        armHead = TankVisual.AddPiece(armObject.transform, "Head", Vector2.zero, Vector2.one, ArmColor, 1);
        armClawLeft = TankVisual.AddPiece(armObject.transform, "Claw_Left", Vector2.zero, Vector2.one, ArmColor, 1);
        armClawRight = TankVisual.AddPiece(armObject.transform, "Claw_Right", Vector2.zero, Vector2.one, ArmColor, 1);
        TankVisual.SetOrder(armObject, armOrder);
    }

    private void DestroyArm()
    {
        if (armObject != null) Destroy(armObject);
        armObject = null;
    }

    /// <summary>
    /// 팔 끝을 fromTipY에서 toTipY로 움직인다. open은 집게가 벌어진 정도(0~1).
    /// carry가 true면 통(cargo)이 팔에 매달려 같이 움직이고 살짝 흔들린다.
    /// fromScale/toScale은 매달린 통의 크기 변화 (들어 올리면 조금 커 보이게).
    /// </summary>
    private IEnumerator MoveArm(float x, float topY, float fromTipY, float toTipY, float fromOpen, float toOpen, float seconds, bool carry,
        float fromScale = 1f, float toScale = 1f)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / seconds);
            float tipY = Mathf.Lerp(fromTipY, toTipY, k);
            PlaceArm(x, topY, tipY, Mathf.Lerp(fromOpen, toOpen, k));

            if (carry && cargo != null)
            {
                float sway = Mathf.Sin(t * 14f) * 0.04f * (1f - k);
                cargo.transform.position = new Vector3(x + sway, tipY - GripOffset, 0f);
                cargo.transform.localScale = Vector3.one * Mathf.Lerp(fromScale, toScale, k);
            }
            yield return null;
        }

        PlaceArm(x, topY, toTipY, toOpen);
        if (carry && cargo != null)
        {
            cargo.transform.position = new Vector3(x, toTipY - GripOffset, 0f);
            cargo.transform.localScale = Vector3.one * toScale;
        }
    }

    private void PlaceArm(float x, float topY, float tipY, float open)
    {
        if (armObject == null) return;

        float rodLength = Mathf.Max(0.01f, topY - tipY);
        armRod.position = new Vector3(x, (topY + tipY) * 0.5f, 0f);
        armRod.localScale = new Vector3(0.16f, rodLength, 1f);

        armHead.position = new Vector3(x, tipY + 0.06f, 0f);
        armHead.localScale = new Vector3(TankVisual.FrontWidth + 0.5f, 0.14f, 1f);

        float clawX = TankVisual.FrontWidth * 0.5f + 0.06f + 0.14f * open;
        float clawY = tipY - 0.3f;
        armClawLeft.position = new Vector3(x - clawX, clawY, 0f);
        armClawRight.position = new Vector3(x + clawX, clawY, 0f);
        armClawLeft.localScale = new Vector3(0.1f, 0.72f, 1f);
        armClawRight.localScale = new Vector3(0.1f, 0.72f, 1f);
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

    private void RunBreweryBelts(bool reverse)
    {
        if (southBelt != null) southBelt.Run(breweryBeltSpeed, reverse);
        if (bridgeBelt != null) bridgeBelt.Run(breweryBeltSpeed, reverse);
        if (northBelt != null) northBelt.Run(breweryBeltSpeed, reverse);
    }

    private void StopAllBelts()
    {
        if (southBelt != null) southBelt.Stop();
        if (bridgeBelt != null) bridgeBelt.Stop();
        if (northBelt != null) northBelt.Stop();
        if (pubBelt != null) pubBelt.Stop();
    }
}
