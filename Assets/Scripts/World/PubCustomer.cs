using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 펍 손님 한 명 (임시 네모 모습). PubCustomerManager가 주차한 차 옆에 만든다.
/// 차 옆 → 북쪽 문 → (실내) 빈 의자에 앉아 한동안 마심 → 북쪽 문 → (바깥) 차로 돌아가 타면 차가 출차한다.
/// 사람(NPC 태그)이라 차들이 보고 멈춘다. 몸은 발밑의 작은 충돌 상자다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class PubCustomer : MonoBehaviour
{
    private enum Step { ToPubDoor, ToPlace, Staying, ToInsideDoor, ToCar }

    private PubCustomerManager manager;
    private RoadCar car;
    private Rigidbody2D rb;
    private Step step;
    private List<Vector2> path;
    private int pathIndex;
    private float stayTimer;
    private int place = -1;
    private bool seated;
    private Vector2 carPoint;  // 내린 자리 (차 옆 칸막이 선 위)
    private Vector2 carCenter; // 차가 서 있던 자리 (돌아올 길을 다시 만들 때 쓴다)

    private static readonly Color[] ShirtColors =
    {
        new Color(0.85f, 0.35f, 0.3f), new Color(0.3f, 0.55f, 0.85f), new Color(0.35f, 0.7f, 0.4f),
        new Color(0.85f, 0.7f, 0.25f), new Color(0.6f, 0.4f, 0.75f), new Color(0.9f, 0.55f, 0.2f),
    };

    public void Init(PubCustomerManager owner, RoadCar fromCar, Vector2 parkedAt, List<Vector2> outsidePath, Sprite bodySprite, PersonArt art = null)
    {
        manager = owner;
        carCenter = parkedAt;
        car = fromCar;
        path = outsidePath;
        pathIndex = 0;
        step = Step.ToPubDoor;
        carPoint = outsidePath[0];
        transform.position = carPoint;

        // 몸: 발밑 기준으로 위로 서 있는 네모 (폭 0.7, 키 1.4)
        look = PersonLook.Create(transform, art, 5);
        if (look == null)
        {
            // 사람 그림이 없으면 예전 임시 네모
            GameObject body = new GameObject("Body");
            body.transform.SetParent(transform, false);
            body.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            body.transform.localScale = new Vector3(0.7f, 1.4f, 1f);
            SpriteRenderer sr = body.AddComponent<SpriteRenderer>();
            sr.sprite = bodySprite;
            sr.color = ShirtColors[Random.Range(0, ShirtColors.Length)];
            sr.sortingOrder = 5;
            gameObject.AddComponent<HeadlightReceiver>().Init(sr); // 차 전조등 빛 안에 들어가면 몸이 밝아진다
        }
        else
        {
            gameObject.AddComponent<HeadlightReceiver>().Init(look.ShapeRenderer); // 빛은 몸 전체 실루엣 모양으로 받는다
        }

        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.position = carPoint;

        BoxCollider2D col = gameObject.AddComponent<BoxCollider2D>();
        col.size = new Vector2(0.5f, 0.4f);
        col.offset = new Vector2(0f, 0.2f);
        bodyCollider = col;
    }

    private Collider2D bodyCollider;
    private PersonLook look;          // 사람 그림 (없으면 임시 네모)
    private Vector2 heading = Vector2.down;
    private float currentSpeed;

    private void Update()
    {
        if (look == null) return;
        if (step == Step.Staying) look.Face(0); // 자리에 앉거나 서서 마시는 동안은 정면
        else look.SetMotion(heading, currentSpeed, Time.deltaTime);
    }

    private void FixedUpdate()
    {
        if (manager == null) return;
        float dt = Time.fixedDeltaTime;

        if (step == Step.Staying)
        {
            // 술을 주문했으면 다 마시거나 너무 오래 못 받았을 때, 아니면 정한 시간이 지나면 일어난다
            bool? ready = seated ? manager.ReadyToLeave(place) : null;
            if (ready.HasValue) { if (!ready.Value) return; }
            else
            {
                stayTimer -= dt;
                if (stayTimer > 0f) return;
            }
            // 다 마셨다: 자리를 내놓고 실내 문으로 (왔던 길을 거꾸로)
            manager.ReleasePlace(place, seated);
            path.Reverse();
            path.RemoveAt(0);
            path.Add(manager.InsideDoor);
            pathIndex = 0;
            step = Step.ToInsideDoor;
            return;
        }

        if (!Walk(dt)) return;

        // 길 끝에 닿았다
        switch (step)
        {
            case Step.ToPubDoor:
                // 북쪽 문으로 들어간다: 실내 문 앞에 나타나 자리로 간다. 자리가 없으면 잠깐 서 있다가 다시 나간다
                MoveTo(manager.InsideDoor);
                if (manager.TakePlace(out place, out seated, out path))
                {
                    pathIndex = 0;
                    step = Step.ToPlace;
                }
                else
                {
                    path = new List<Vector2> { manager.InsideDoor };
                    stayTimer = 3f;
                    step = Step.Staying;
                }
                break;

            case Step.ToPlace:
                stayTimer = manager.RandomStay();
                step = Step.Staying;
                if (seated) manager.SatDown(place, gameObject); // 앉았다: 앞의 놓는 자리가 보인다
                break;

            case Step.ToInsideDoor:
                // 문으로 나간다: 바깥 문 앞에 나타나 차까지 왔던 길을 거꾸로 간다
                MoveTo(manager.LotDoor);
                path = manager.OutsidePath(carCenter); // 차가 그새 떠났어도 내린 자리로 돌아간다
                path.Reverse();
                path.RemoveAt(0);
                pathIndex = 0;
                step = Step.ToCar;
                break;

            case Step.ToCar:
                // 차에 탄다 (차가 그새 사라졌거나 플레이어가 몰고 갔으면 그냥 사라진다)
                if (car != null) car.OnPassengerReturned();
                Destroy(gameObject);
                break;
        }
    }

    // 지금 길을 따라 한 걸음 걷는다. 길 끝에 닿으면 true
    private bool Walk(float dt)
    {
        if (path == null || pathIndex >= path.Count) return true;

        Vector2 position = rb.position;
        Vector2 start = position;
        float budget = manager.WalkSpeed * dt;
        while (pathIndex < path.Count && budget > 0f)
        {
            Vector2 target = path[pathIndex];
            float distance = Vector2.Distance(position, target);
            if (distance <= budget)
            {
                position = target;
                budget -= distance;
                pathIndex++;
            }
            else
            {
                position = Vector2.MoveTowards(position, target, budget);
                budget = 0f;
            }
        }
        Vector2 moved = position - start;
        currentSpeed = moved.magnitude / Mathf.Max(dt, 0.0001f);
        if (moved.sqrMagnitude > 0.000001f) heading = moved.normalized;
        position = Pedestrian.KeepClearOfCars(bodyCollider, position); // 차와 겹치면 차가 사람을 밀어낸다
        rb.MovePosition(position);
        return pathIndex >= path.Count;
    }

    // 문을 지날 때 순간이동한다 (보간 때문에 끌려가 보이지 않게 Transform과 Rigidbody를 함께 옮긴다)
    private void MoveTo(Vector2 point)
    {
        transform.position = point;
        rb.position = point;
    }

    private void OnDestroy()
    {
        if (manager != null && place >= 0 && step != Step.ToInsideDoor && step != Step.ToCar) manager.ReleasePlace(place, seated);
    }
}
