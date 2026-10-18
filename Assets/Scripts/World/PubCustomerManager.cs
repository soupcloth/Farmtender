using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 펍 손님(NPC) 관리. 손님 차가 주차하면 손님 한 명을 내려 보내고(PubCustomer), 손님이 걸을 길을 정해 준다.
/// 바깥: 차 옆 → 주차칸 사이 칸막이 선을 따라 아래쪽 통로 앞 → 북쪽 문 앞 → (문으로 들어감)
/// 실내: 북쪽 문 안쪽 → 벽을 따라 바 왼쪽 통로 → 빈 의자. 의자가 다 차 있으면 홀의 빈 자리에 선다.
/// 손님이 차로 돌아오면 그 차가 출차한다 (RoadCar.OnPassengerReturned).
/// </summary>
public class PubCustomerManager : MonoBehaviour
{
    public static PubCustomerManager Instance { get; private set; }

    [Header("Doors")]
    [Tooltip("주차장 쪽 북쪽 문 앞 (손님이 문으로 들어가고 나오는 자리)")]
    [SerializeField] private Transform lotDoorPoint;
    [Tooltip("펍 실내 북쪽 문 앞 (실내에 나타나는 자리)")]
    [SerializeField] private Transform insideDoorPoint;
    [Tooltip("펍 실내 정문(남쪽) 앞 (걸어서 온 손님이 실내에 나타나는 자리)")]
    [SerializeField] private Transform frontInsideDoorPoint;

    [Header("Inside")]
    [Tooltip("손님이 앉을 의자들")]
    [SerializeField] private Transform[] seats;
    [Tooltip("의자마다 다가가는 방향 (의자에서 손님이 걸어오는 쪽으로의 거리)")]
    [SerializeField] private Vector2[] seatApproach;
    [Tooltip("실내에서 의자로 가는 세로 통로의 x (월드 좌표). 바 카운터의 왼쪽")]
    [SerializeField] private float insideAisleX;
    [Tooltip("의자가 다 찼을 때 서서 마실 자리들")]
    [SerializeField] private Transform[] standingSpots;
    [Tooltip("의자마다 그 앞 바 위의 음식·술을 놓는 자리 (의자와 같은 순서). 손님이 앉아 있는 동안만 보인다")]
    [SerializeField] private GameObject[] serveSpots;
    [Tooltip("손님이 주문하는 술들 (앉은 손님마다 이 중 하나를 무작위로 원한다)")]
    [SerializeField] private ItemData[] orderMenu;
    [Tooltip("주문하고 이 시간(초) 안에 내놓으면 술값을 다 낸다")]
    [SerializeField] private float fullPayWait = 20f;
    [Tooltip("이 시간(초)이 되면 가장 덜 낸다 (그 사이는 조금씩 줄어든다)")]
    [SerializeField] private float minPayWait = 60f;
    [Tooltip("가장 늦었을 때 내는 몫 (0.5 = 술값의 절반)")]
    [Range(0f, 1f)] [SerializeField] private float minPayRatio = 0.5f;
    [Tooltip("이 시간(초)까지 못 받으면 돈을 내지 않고 일어난다")]
    [SerializeField] private float giveUpWait = 90f;
    [Tooltip("받은 술을 마시는 시간 (초, 최소~최대)")]
    [SerializeField] private Vector2 drinkSeconds = new Vector2(10f, 18f);

    [Header("Customer")]
    [Tooltip("손님 모습 (사람 그림이 없을 때 쓰는 임시 네모)")]
    [SerializeField] private Sprite bodySprite;
    [Tooltip("사람 그림 (체형마다 하나, 손님마다 무작위로 고르고 색도 무작위로 칠한다)")]
    [SerializeField] private PersonArt[] personArts;
    [Tooltip("걷는 속도 (칸/초)")]
    [SerializeField] private float walkSpeed = 2.2f;
    [Tooltip("펍 안에 머무는 시간 (초, 최소~최대)")]
    [SerializeField] private Vector2 staySeconds = new Vector2(25f, 50f);

    private bool[] seatTaken;
    private bool[] spotTaken;
    private DrinkOrderDisplay[] orders; // 의자마다 앉은 손님의 주문 (없으면 null)

    public float WalkSpeed => walkSpeed;
    public Vector2 LotDoor => lotDoorPoint != null ? (Vector2)lotDoorPoint.position : Vector2.zero;
    public Vector2 InsideDoor => insideDoorPoint != null ? (Vector2)insideDoorPoint.position : Vector2.zero;
    public Vector2 FrontInsideDoor => frontInsideDoorPoint != null ? (Vector2)frontInsideDoorPoint.position : InsideDoor;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        seatTaken = new bool[seats != null ? seats.Length : 0];
        spotTaken = new bool[standingSpots != null ? standingSpots.Length : 0];
        orders = new DrinkOrderDisplay[seatTaken.Length];
        if (serveSpots != null) foreach (GameObject spot in serveSpots) if (spot != null) spot.SetActive(false);
    }

    /// <summary>
    /// 손님(customer)이 의자(place)에 앉았다: 그 앞 바 위의 놓는 자리를 보이게 하고, 원하는 술을 정해
    /// 머리 위 말풍선과 놓는 자리 안의 옅은 아이콘으로 보여 준다.
    /// </summary>
    public void SatDown(int place, GameObject customer)
    {
        SetServeSpot(place, true);
        ItemData drink = PickDrink();
        if (customer == null || drink == null || orders == null || place < 0 || place >= orders.Length) return;
        DrinkOrderDisplay order = customer.AddComponent<DrinkOrderDisplay>();
        order.Init(drink, ServeSpot(place), fullPayWait, minPayWait);
        orders[place] = order;
    }

    /// <summary>의자 place에 앉은 손님의 주문 (없으면 null).</summary>
    public DrinkOrderDisplay OrderDisplayAt(int place)
    {
        return orders != null && place >= 0 && place < orders.Length ? orders[place] : null;
    }

    /// <summary>
    /// 의자 place의 손님이 일어날 때인지: 주문이 있으면 받은 술을 다 마셨거나 너무 오래 못 받았을 때. 주문이 없으면 null (손님이 정한 시간대로).
    /// </summary>
    public bool? ReadyToLeave(int place)
    {
        DrinkOrderDisplay order = OrderDisplayAt(place);
        if (order == null) return null;
        return order.Finished || (!order.Served && order.Waited >= giveUpWait);
    }

    /// <summary>
    /// 의자 place의 손님이 원하는 술을 인벤토리에서 하나 꺼내 놓는다. 손님은 기다린 시간에 따라 술값을 내고 마신다.
    /// 그 술이 없거나 이미 받았으면 false.
    /// </summary>
    public bool TryServe(int place)
    {
        DrinkOrderDisplay order = OrderDisplayAt(place);
        InventoryManager inventory = InventoryManager.Instance;
        if (order == null || order.Served || order.Drink == null || inventory == null) return false;
        if (inventory.GetItemCount(order.Drink) <= 0) return false;

        inventory.RemoveItem(order.Drink, 1);
        int pay = Mathf.RoundToInt(order.Drink.sellPrice * PayRatio(order.Waited));
        if (MoneyManager.Instance != null && pay > 0) MoneyManager.Instance.Add(pay);
        order.MarkServed(Random.Range(drinkSeconds.x, drinkSeconds.y));
        return true;
    }

    // 기다린 시간에 따른 술값 비율: fullPayWait까지 1, minPayWait까지 minPayRatio로 줄어든다
    private float PayRatio(float waited)
    {
        if (waited <= fullPayWait) return 1f;
        float t = Mathf.Clamp01((waited - fullPayWait) / Mathf.Max(0.1f, minPayWait - fullPayWait));
        return Mathf.Lerp(1f, minPayRatio, t);
    }

    /// <summary>의자 place에 앉은 손님이 원하는 술 (없으면 null).</summary>
    public ItemData OrderAt(int place)
    {
        return orders != null && place >= 0 && place < orders.Length && orders[place] != null ? orders[place].Drink : null;
    }

    private ItemData PickDrink()
    {
        if (orderMenu == null || orderMenu.Length == 0) return null;
        for (int tries = 0; tries < 8; tries++)
        {
            ItemData item = orderMenu[Random.Range(0, orderMenu.Length)];
            if (item != null) return item;
        }
        return null;
    }

    /// <summary>의자 place 앞의 놓는 자리 (없으면 null). 나중에 음식·술을 놓을 때 쓴다.</summary>
    public GameObject ServeSpot(int place)
    {
        return serveSpots != null && place >= 0 && place < serveSpots.Length ? serveSpots[place] : null;
    }

    private void SetServeSpot(int place, bool visible)
    {
        GameObject spot = ServeSpot(place);
        if (spot != null) spot.SetActive(visible);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>
    /// 주차한 차에서 손님 한 명을 내린다. carPosition = 차 중심 (주차칸 중심). 문 정보가 없으면 null.
    /// </summary>
    public PubCustomer SpawnFor(RoadCar car, Vector2 carPosition)
    {
        if (lotDoorPoint == null || insideDoorPoint == null) return null;

        GameObject obj = new GameObject("PubCustomer_" + car.name);
        obj.tag = "NPC"; // 차들이 사람으로 알아보고 더 멀리 선다
        PubCustomer customer = obj.AddComponent<PubCustomer>();
        PersonArt art = personArts != null && personArts.Length > 0 ? personArts[Random.Range(0, personArts.Length)] : null;
        customer.Init(this, car, carPosition, OutsidePath(carPosition), bodySprite, art);
        return customer;
    }

    /// <summary>
    /// 차 옆에서 북쪽 문 앞까지의 길. 주차칸 사이의 칸막이 선(차와 차 사이 빈 자리)을 따라 아래쪽 통로 앞까지 내려간 뒤
    /// 문 쪽으로 간다. 칸막이 선은 문이 있는 쪽을 고른다 (입구·출구 통로 옆으로 걷지 않게).
    /// </summary>
    public List<Vector2> OutsidePath(Vector2 carPosition)
    {
        Vector2 door = LotDoor;
        float dividerX = carPosition.x + (carPosition.x > door.x ? -1.5f : 1.5f);
        return new List<Vector2>
        {
            new Vector2(dividerX, carPosition.y),
            new Vector2(dividerX, door.y),
            door,
        };
    }

    /// <summary>빈 의자를 잡는다 (없으면 서서 마실 자리). 북쪽 문에서 가는 실내 길을 돌려준다. 자리가 없으면 false.</summary>
    public bool TakePlace(out int place, out bool seated, out List<Vector2> path)
    {
        return TakePlace(InsideDoor, out place, out seated, out path);
    }

    /// <summary>빈 의자를 잡는다 (없으면 서서 마실 자리). door(실내의 문 앞)에서 가는 실내 길을 돌려준다. 자리가 없으면 false.</summary>
    public bool TakePlace(Vector2 door, out int place, out bool seated, out List<Vector2> path)
    {
        path = null;
        seated = false;
        place = PickFree(seatTaken);
        if (place >= 0)
        {
            seatTaken[place] = true;
            seated = true;
            Vector2 seat = seats[place].position;
            Vector2 approach = seat + (seatApproach != null && place < seatApproach.Length ? seatApproach[place] : Vector2.zero);
            path = InsidePath(door, approach);
            path.Add(seat);
            return true;
        }

        place = PickFree(spotTaken);
        if (place < 0) return false;
        spotTaken[place] = true;
        path = InsidePath(door, standingSpots[place].position);
        return true;
    }

    public void ReleasePlace(int place, bool seated)
    {
        bool[] taken = seated ? seatTaken : spotTaken;
        if (taken != null && place >= 0 && place < taken.Length) taken[place] = false;
        if (seated)
        {
            SetServeSpot(place, false); // 손님이 일어났다: 놓는 자리와 주문을 지운다
            if (orders != null && place >= 0 && place < orders.Length && orders[place] != null)
            {
                Destroy(orders[place]);
                orders[place] = null;
            }
        }
    }

    // 실내 문 앞에서 target까지: 문 앞에서 통로 x로 옆으로 간 뒤, 통로를 따라 target 높이까지 가서 target으로
    private List<Vector2> InsidePath(Vector2 door, Vector2 target)
    {
        return new List<Vector2>
        {
            new Vector2(insideAisleX, door.y),
            new Vector2(insideAisleX, target.y),
            target,
        };
    }

    public float RandomStay()
    {
        return Random.Range(staySeconds.x, staySeconds.y);
    }

    // 비어 있는 자리 중 하나를 무작위로 고른다 (없으면 -1)
    private static int PickFree(bool[] taken)
    {
        if (taken == null || taken.Length == 0) return -1;
        int start = Random.Range(0, taken.Length);
        for (int i = 0; i < taken.Length; i++)
        {
            int k = (start + i) % taken.Length;
            if (!taken[k]) return k;
        }
        return -1;
    }
}
