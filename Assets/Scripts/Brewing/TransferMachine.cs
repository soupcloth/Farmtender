using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 이송 시스템. 끓이기가 끝난 솥의 원액을 플레이어가 고른 발효통으로 옮기는 중계기다.
/// 화면에 고정된 기계는 없고, 이송을 시작하면 천장(방 위쪽)에서 호스 두 개가 천천히 내려와
/// 솥과 발효통에 꽂히고, 원액이 호스를 따라 흐른 뒤 다시 올라간다. 연출이 끝나면
/// 발효통의 InjectWort()로 원액을 주입해 발효를 시작시키고 솥을 비운다.
/// 연결 대상은 씬 설정 도구가 SetTargets()로 넣어 주고, 비어 있으면 씬에서 찾아서 쓴다.
/// </summary>
public class TransferMachine : MonoBehaviour
{
    public static TransferMachine Instance { get; private set; }

    [SerializeField] private List<BoilKettle> kettles = new List<BoilKettle>();
    [SerializeField] private List<FermentationTank> tanks = new List<FermentationTank>();

    [Header("Hose Animation")]
    [Tooltip("천장(호스가 내려오는 높이). 이 오브젝트 위치 기준의 y 오프셋")]
    [SerializeField] private float ceilingOffsetY = 8f;
    [Tooltip("호스가 내려오는 시간(초)")]
    [SerializeField] private float descendSeconds = 1.6f;
    [Tooltip("원액이 호스를 채우며 흘러가는 시간(초)")]
    [SerializeField] private float flowSeconds = 1.0f;
    [Tooltip("원액이 계속 흐르는 시간(초)")]
    [SerializeField] private float holdSeconds = 1.2f;
    [Tooltip("호스가 다시 올라가는 시간(초)")]
    [SerializeField] private float retractSeconds = 0.9f;
    [SerializeField] private float hoseWidth = 0.3f;
    [SerializeField] private int sortingOrder = 20; // 플레이어/설비 위에 그린다 (천장에 매달린 느낌)

    private static readonly Color HoseColor = new Color(0.22f, 0.23f, 0.26f, 1f);
    private static readonly Color NozzleColor = new Color(0.55f, 0.56f, 0.60f, 1f);
    private static Sprite pixelSprite;

    // 진행 중인 이송 하나. 중단됐을 때 솥과 발효통의 예약을 되돌리기 위해 기억해 둔다.
    private class ActiveTransfer
    {
        public BoilKettle kettle;
        public FermentationTank tank;
        public Coroutine routine;
        public GameObject hose;
        public bool resolved; // 원액이 이미 옮겨졌거나(성공) 되돌려진(실패) 뒤인지
    }

    private readonly List<ActiveTransfer> activeTransfers = new List<ActiveTransfer>();

    public IReadOnlyList<BoilKettle> Kettles
    {
        get { EnsureTargets(); return kettles; }
    }

    public IReadOnlyList<FermentationTank> Tanks
    {
        get { EnsureTargets(); return tanks; }
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // 오브젝트가 꺼지면 코루틴이 멈춘다. 솥/발효통이 "이송 중"에 갇히지 않게 예약을 되돌린다.
    private void OnDisable()
    {
        CancelAllTransfers();
    }

    /// <summary>
    /// 진행 중인 이송을 모두 중단한다. 아직 원액이 옮겨지지 않은 이송은
    /// 솥을 "완료(원액 보관)"로, 발효통을 "비어 있음"으로 되돌린다. (불러오기 전에도 호출한다)
    /// </summary>
    public void CancelAllTransfers()
    {
        for (int i = activeTransfers.Count - 1; i >= 0; i--)
        {
            ActiveTransfer transfer = activeTransfers[i];
            if (transfer.routine != null) StopCoroutine(transfer.routine);

            if (!transfer.resolved)
            {
                if (transfer.kettle != null) transfer.kettle.CancelTransfer();
                if (transfer.tank != null) transfer.tank.CancelReceive();
            }

            if (transfer.hose != null) Destroy(transfer.hose);
        }
        activeTransfers.Clear();
    }

    public void SetTargets(List<BoilKettle> newKettles, List<FermentationTank> newTanks)
    {
        kettles = newKettles ?? new List<BoilKettle>();
        tanks = newTanks ?? new List<FermentationTank>();
    }

    private void EnsureTargets()
    {
        kettles.RemoveAll(k => k == null);
        tanks.RemoveAll(t => t == null);

        if (kettles.Count == 0)
        {
            kettles.AddRange(FindObjectsByType<BoilKettle>());
            kettles.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        }
        if (tanks.Count == 0)
        {
            tanks.AddRange(FindObjectsByType<FermentationTank>());
            tanks.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        }
    }

    /// <summary>이 솥의 원액을 이 발효통으로 보낼 수 있는지.</summary>
    public bool CanTransfer(BoilKettle kettle, FermentationTank tank)
    {
        return kettle != null && tank != null && kettle.HasWort && tank.IsEmpty;
    }

    /// <summary>
    /// 이송을 시작한다. 솥과 발효통을 "이송 중"으로 잠그고 호스 연출을 재생한 뒤,
    /// 연출이 끝나면 발효통에 원액을 주입하고 솥을 비운다. 시작에 성공하면 true.
    /// 여러 솥이 동시에 각자 다른 통으로 이송할 수 있다.
    /// </summary>
    public bool TryTransfer(BoilKettle kettle, FermentationTank tank)
    {
        if (!CanTransfer(kettle, tank)) return false;
        if (!tank.BeginReceive()) return false;

        WortData wort = kettle.BeginTransfer();
        if (wort == null)
        {
            tank.CancelReceive(); // 원액을 받지 못했으면 발효통 예약을 푼다
            return false;
        }

        ActiveTransfer transfer = new ActiveTransfer { kettle = kettle, tank = tank };
        activeTransfers.Add(transfer);
        transfer.routine = StartCoroutine(TransferRoutine(transfer, wort));
        return true;
    }

    // ═══════════════════════════════════════════════════════════
    //  호스 연출
    // ═══════════════════════════════════════════════════════════

    private IEnumerator TransferRoutine(ActiveTransfer transfer, WortData wort)
    {
        BoilKettle kettle = transfer.kettle;
        FermentationTank tank = transfer.tank;

        float ceilingY = transform.position.y + ceilingOffsetY;
        Vector2 kettlePos = kettle.transform.position;
        Vector2 tankPos = tank.transform.position;
        Vector2 kettleTop = new Vector2(kettlePos.x, ceilingY);
        Vector2 tankTop = new Vector2(tankPos.x, ceilingY);
        // 발효통이 천장보다 위에 걸쳐 있어도 호스 길이가 0이 되지 않게 한다
        if (tankPos.y > ceilingY - 0.6f) tankPos.y = ceilingY - 0.6f;

        Color liquidColor = wort != null && wort.recipe != null
            ? BrewRecipe.GetCategoryColor(wort.recipe.category)
            : Color.white;

        Transform root = new GameObject("TransferHose").transform;
        root.SetParent(transform, true);
        transfer.hose = root.gameObject;

        // 천장 배관(가로) + 솥 쪽 호스 + 발효통 쪽 호스. 각 호스 안에 액체 줄이 한 겹 더 있다.
        Transform pipe = CreateBar(root, "CeilingPipe", HoseColor, 0);
        Transform kettleHose = CreateBar(root, "KettleHose", HoseColor, 0);
        Transform tankHose = CreateBar(root, "TankHose", HoseColor, 0);
        Transform kettleNozzle = CreateBar(root, "KettleNozzle", NozzleColor, 1);
        Transform tankNozzle = CreateBar(root, "TankNozzle", NozzleColor, 1);
        Transform liquidA = CreateBar(root, "LiquidKettle", liquidColor, 2);
        Transform liquidB = CreateBar(root, "LiquidPipe", liquidColor, 2);
        Transform liquidC = CreateBar(root, "LiquidTank", liquidColor, 2);

        SetBar(pipe, kettleTop, tankTop, hoseWidth);
        float liquidWidth = hoseWidth * 0.45f;

        // 1) 호스가 천장에서 천천히 내려온다 (끝에서 살짝 감속)
        for (float t = 0f; t < descendSeconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / descendSeconds);
            UpdateHose(kettleHose, kettleNozzle, kettleTop, Vector2.Lerp(kettleTop, kettlePos, k));
            UpdateHose(tankHose, tankNozzle, tankTop, Vector2.Lerp(tankTop, tankPos, k));
            yield return null;
        }
        UpdateHose(kettleHose, kettleNozzle, kettleTop, kettlePos);
        UpdateHose(tankHose, tankNozzle, tankTop, tankPos);

        // 2) 원액이 솥 → 위로 → 천장 배관 → 아래로 → 발효통 순서로 차오른다
        float lenA = Vector2.Distance(kettlePos, kettleTop);
        float lenB = Vector2.Distance(kettleTop, tankTop);
        float lenC = Vector2.Distance(tankTop, tankPos);
        float total = lenA + lenB + lenC;

        for (float t = 0f; t < flowSeconds; t += Time.deltaTime)
        {
            float head = total * Mathf.Clamp01(t / flowSeconds);
            SetBar(liquidA, kettlePos, Vector2.MoveTowards(kettlePos, kettleTop, Mathf.Min(head, lenA)), liquidWidth);
            SetBar(liquidB, kettleTop, Vector2.MoveTowards(kettleTop, tankTop, Mathf.Clamp(head - lenA, 0f, lenB)), liquidWidth);
            SetBar(liquidC, tankTop, Vector2.MoveTowards(tankTop, tankPos, Mathf.Clamp(head - lenA - lenB, 0f, lenC)), liquidWidth);
            yield return null;
        }
        SetBar(liquidA, kettlePos, kettleTop, liquidWidth);
        SetBar(liquidB, kettleTop, tankTop, liquidWidth);
        SetBar(liquidC, tankTop, tankPos, liquidWidth);

        // 3) 흐르는 동안 액체 굵기가 맥동한다
        for (float t = 0f; t < holdSeconds; t += Time.deltaTime)
        {
            float w = liquidWidth * (1f + 0.25f * Mathf.Sin(t * 14f));
            SetBar(liquidA, kettlePos, kettleTop, w);
            SetBar(liquidB, kettleTop, tankTop, w);
            SetBar(liquidC, tankTop, tankPos, w);
            yield return null;
        }

        // 원액 도착: 발효통 주입에 성공했을 때만 솥을 비운다.
        // 실패하거나 발효통이 사라졌으면 원액을 잃지 않게 솥을 "완료" 상태로 되돌린다.
        bool injected = tank != null && tank.InjectWort(wort);
        if (injected)
        {
            if (kettle != null) kettle.FinishTransfer();
        }
        else
        {
            Debug.LogError("[TransferMachine] 발효통 주입에 실패했습니다. 원액을 솥에 그대로 둡니다.");
            if (kettle != null) kettle.CancelTransfer();
            if (tank != null) tank.CancelReceive();
        }
        transfer.resolved = true;

        liquidA.gameObject.SetActive(false);
        liquidB.gameObject.SetActive(false);
        liquidC.gameObject.SetActive(false);

        // 4) 호스가 다시 천장으로 올라간다
        for (float t = 0f; t < retractSeconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / retractSeconds);
            UpdateHose(kettleHose, kettleNozzle, kettleTop, Vector2.Lerp(kettlePos, kettleTop, k));
            UpdateHose(tankHose, tankNozzle, tankTop, Vector2.Lerp(tankPos, tankTop, k));
            yield return null;
        }

        activeTransfers.Remove(transfer);
        Destroy(root.gameObject);
    }

    private void UpdateHose(Transform hose, Transform nozzle, Vector2 top, Vector2 tip)
    {
        SetBar(hose, top, tip, hoseWidth);
        // 호스 끝의 노즐 (호스보다 조금 굵은 금속 조각)
        nozzle.position = new Vector3(tip.x, tip.y + hoseWidth * 0.5f, 0f);
        nozzle.localScale = new Vector3(hoseWidth * 1.7f, hoseWidth * 1.2f, 1f);
    }

    private Transform CreateBar(Transform parent, string barName, Color color, int orderOffset)
    {
        GameObject obj = new GameObject(barName);
        obj.transform.SetParent(parent, false);
        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = GetPixelSprite();
        sr.color = color;
        sr.sortingOrder = sortingOrder + orderOffset;
        obj.transform.localScale = Vector3.zero;
        return obj.transform;
    }

    // 두 점(가로 또는 세로로 정렬된)을 잇는 막대로 배치한다
    private static void SetBar(Transform bar, Vector2 from, Vector2 to, float width)
    {
        Vector2 mid = (from + to) * 0.5f;
        float dx = Mathf.Abs(to.x - from.x);
        float dy = Mathf.Abs(to.y - from.y);

        bar.position = new Vector3(mid.x, mid.y, 0f);
        if (dx < 0.001f && dy < 0.001f)
            bar.localScale = Vector3.zero;
        else if (dx >= dy)
            bar.localScale = new Vector3(dx + width, width, 1f); // 가로: 모서리가 이어지게 굵기만큼 더 길게
        else
            bar.localScale = new Vector3(width, dy, 1f);
    }

    // 1x1 유닛 흰색 스프라이트 (모든 호스 조각이 공유)
    private static Sprite GetPixelSprite()
    {
        if (pixelSprite == null)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            tex.filterMode = FilterMode.Point;
            pixelSprite = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
        }
        return pixelSprite;
    }
}
