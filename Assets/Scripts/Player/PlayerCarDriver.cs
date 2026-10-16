using UnityEngine;

/// <summary>
/// GTA 스타일 차량 탈취/운전. 플레이어 오브젝트에 부착한다.
///  - 차 근처에서 E: 탑승 (플레이어는 숨겨지고 카메라가 차를 따라감)
///  - W/↑ 가속, S/↓ 브레이크→후진, A/D(←/→) 조향, Space 핸드브레이크
///  - 운전 중 E: 하차 (속도가 충분히 줄었을 때만). 내린 차는 원래 가려던 도로로 복귀해 AI 주행을 이어간다.
/// 이동은 자전거 모델(앞바퀴 조향)이라 속도가 있어야 방향이 바뀌고, 후진하면 조향이 반대로 먹는다.
/// 운전하는 동안 그 차는 물리엔진이 움직이는 차(Dynamic)가 된다: 벽이나 다른 차에 부딪히면 막히고 살짝 튕기며,
/// 핸드브레이크를 당기면 옆으로 미끄러진다. 내리면 원래대로(Kinematic) 돌아가 AI가 다시 몬다.
/// </summary>
public class PlayerCarDriver : MonoBehaviour
{
    [Header("Enter / Exit")]
    [SerializeField] private float enterRange = 2.5f;
    [Tooltip("이 속도(절댓값) 이하일 때만 하차할 수 있다")]
    [SerializeField] private float maxExitSpeed = 2f;

    [Header("Driving")]
    [SerializeField] private float maxForwardSpeed = 10f;
    [SerializeField] private float maxReverseSpeed = 4f;
    [SerializeField] private float acceleration = 9f;
    [SerializeField] private float brakeDeceleration = 16f;
    [SerializeField] private float coastDeceleration = 4f;
    [Tooltip("앞바퀴 최대 조향각(도)")]
    [SerializeField] private float maxSteerAngle = 38f;
    [Tooltip("조향각이 변하는 속도(도/초)")]
    [SerializeField] private float steerRate = 160f;
    [Tooltip("고속에서 조향각을 줄이는 비율 (1이면 줄이지 않음)")]
    [SerializeField, Range(0.1f, 1f)] private float highSpeedSteerFactor = 0.4f;
    [Tooltip("차 길이 대비 축간거리 비율")]
    [SerializeField, Range(0.3f, 1f)] private float wheelbaseRatio = 0.6f;

    [Header("Physics (운전하는 동안)")]
    [Tooltip("운전하는 동안 차의 질량. 거위 같은 가벼운 물체는 밀어내고, AI 차(움직이지 않는 물체로 취급)에는 막힌다")]
    [SerializeField] private float carMass = 20f;
    [Tooltip("옆으로 미끄러지는 속도를 줄이는 정도 (클수록 바닥을 꽉 잡는다)")]
    [SerializeField] private float lateralGrip = 14f;
    [Tooltip("핸드브레이크를 당겼을 때의 옆 미끄러짐 억제 (작을수록 많이 미끄러진다)")]
    [SerializeField] private float handbrakeGrip = 2.5f;
    [Tooltip("부딪혔을 때 튕기는 정도 (0 = 튕기지 않음)")]
    [SerializeField, Range(0f, 1f)] private float bounciness = 0.2f;
    [Tooltip("벽이나 다른 차에 스칠 때의 마찰 (작을수록 미끄러지듯 스쳐 지나간다)")]
    [SerializeField, Range(0f, 1f)] private float contactFriction = 0.15f;

    [Header("Camera")]
    [SerializeField] private float drivingCameraSmoothTime = 0.25f;

    private PlayerController playerController;
    private PlayerInteraction playerInteraction;
    private Rigidbody2D playerRb;
    private SpriteRenderer playerSprite;
    private Collider2D[] playerColliders;

    private IDrivableCar drivenCar;   // 타고 있는 차
    private Component drivenCarObject; // 같은 차의 컴포넌트 (차가 사라졌는지 확인하는 데 쓴다)
    private Rigidbody2D carRb;
    private BoxCollider2D carCol;
    // 탈 때 바꾼 차의 물리 설정 (내릴 때 되돌린다)
    private RigidbodyType2D savedBodyType;
    private float savedMass;
    private PhysicsMaterial2D savedMaterial;
    private PhysicsMaterial2D drivingMaterial;
    private CameraController cam;
    private Transform previousCameraTarget;
    private float previousCameraSmoothTime;
    private GameObject tileIndicatorObj;

    private float speed;
    private float steerAngle;
    private float throttleInput;
    private float steerInput;
    private bool handbrakeInput;

    private Component nearbyCar;
    private bool promptShown;
    private Component promptCar;                                               // 안내가 붙어 있는 차
    private static readonly Vector3 PromptOffset = new Vector3(0f, 1.6f, 0f); // 차 중심에서 안내까지의 높이
    private string shownPromptText;
    private float nextScanTime;

    // "운전 중인가"는 차량 참조와 따로 기억한다. 차량이 파괴되면 참조는 null이 되지만
    // 운전 상태는 남아 있어야 ForceExit로 플레이어를 다시 꺼내 줄 수 있다.
    private bool isDriving;

    public bool IsDriving => isDriving;

    private void Awake()
    {
        playerController = GetComponent<PlayerController>();
        playerInteraction = GetComponent<PlayerInteraction>();
        playerRb = GetComponent<Rigidbody2D>();
        playerSprite = GetComponent<SpriteRenderer>();
        playerColliders = GetComponents<Collider2D>();
    }

    private void Update()
    {
        // 운전하던 차량이 사라졌으면 (맵 밖 제거 등) 먼저 플레이어를 복구한다
        if (isDriving && drivenCarObject == null) { ForceExit(); return; }

        // 입력을 받지 않는 동안에는 직전 가속/조향이 FixedUpdate에 계속 적용되지 않게 중립으로 돌린다
        bool inputBlocked = Time.timeScale == 0f
            || (FullInventoryUI.Instance != null && FullInventoryUI.Instance.isOpen)
            || BrewingUIManager.IsOpen
            || TabletUI.IsOpen;
        if (inputBlocked)
        {
            ClearDriveInput();
            return;
        }

        if (isDriving)
        {

            throttleInput = 0f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) throttleInput += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) throttleInput -= 1f;

            steerInput = 0f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) steerInput += 1f;  // 왼쪽 = 반시계
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) steerInput -= 1f;

            handbrakeInput = Input.GetKey(KeyCode.Space);

            if (Input.GetKeyDown(KeyCode.E)) TryExitCar();
            return;
        }

        // ── 운전 중이 아닐 때: 근처 차 탐색 ──
        if (Time.unscaledTime >= nextScanTime)
        {
            nextScanTime = Time.unscaledTime + 0.1f;
            nearbyCar = FindNearestCar();
            UpdatePrompt(nearbyCar != null);
        }

        if (nearbyCar != null && Input.GetKeyDown(KeyCode.E) && !HasInteractableNearby())
        {
            EnterCar(nearbyCar);
        }
    }

    private void ClearDriveInput()
    {
        throttleInput = 0f;
        steerInput = 0f;
        handbrakeInput = false;
    }

    private void FixedUpdate()
    {
        if (!isDriving) return;
        if (drivenCarObject == null) { ForceExit(); return; }
        if (Time.timeScale == 0f) return;

        float dt = Time.fixedDeltaTime;

        // ── 속도: 실제로 움직이는 앞뒤 속도에서 이어 간다 (벽에 부딪혀 멈췄으면 0부터) ──
        speed = Vector2.Dot(carRb.linearVelocity, AngleToUp(carRb.rotation));

        if (throttleInput > 0f)
            speed += (speed < 0f ? brakeDeceleration : acceleration) * dt;
        else if (throttleInput < 0f)
            speed -= (speed > 0f ? brakeDeceleration : acceleration * 0.6f) * dt;
        else
            speed = Mathf.MoveTowards(speed, 0f, coastDeceleration * dt);

        if (handbrakeInput)
            speed = Mathf.MoveTowards(speed, 0f, brakeDeceleration * 1.5f * dt);

        speed = Mathf.Clamp(speed, -maxReverseSpeed, maxForwardSpeed);

        // ── 조향각 (고속일수록 덜 꺾임) ──
        float speedRatio = Mathf.Clamp01(Mathf.Abs(speed) / maxForwardSpeed);
        float steerLimit = maxSteerAngle * Mathf.Lerp(1f, highSpeedSteerFactor, speedRatio);
        steerAngle = Mathf.MoveTowards(steerAngle, steerInput * steerLimit, steerRate * dt);

        // ── 자전거 모델: 차체 회전 = 속도 / 축간거리 * tan(조향각). 후진하면 부호가 반대로 된다 ──
        Vector2 size = CarSize();
        float wheelbase = Mathf.Max(0.5f, size.y * wheelbaseRatio);
        float yawRateDeg = (speed / wheelbase) * Mathf.Tan(steerAngle * Mathf.Deg2Rad) * Mathf.Rad2Deg;

        // ── 물리엔진에 속도로 넘긴다: 앞뒤로는 위에서 정한 속도, 옆으로는 바퀴가 잡아 주는 만큼 줄인다 ──
        // (부딪힘은 물리엔진이 처리한다. 벽에 막히면 실제 속도가 줄고, 다음 프레임에 그 속도에서 이어 간다)
        float curAngle = carRb.rotation;
        Vector2 forward = AngleToUp(curAngle);
        Vector2 right = new Vector2(forward.y, -forward.x);
        float lateral = Vector2.Dot(carRb.linearVelocity, right);
        lateral *= Mathf.Exp(-(handbrakeInput ? handbrakeGrip : lateralGrip) * dt);

        carRb.angularVelocity = yawRateDeg;
        carRb.linearVelocity = forward * speed + right * lateral;
        Vector2 newPos = carRb.position;
        float newAngle = curAngle;

        // 다른 차들이 이 차의 방향과 속도를 참고하므로 알려 준다
        drivenCar.OnPlayerDriving(AngleToUp(newAngle), speed);

        // 플레이어 오브젝트도 차를 따라다니게 해서 거리 기반 로직(거위 등)이 어긋나지 않게 한다
        transform.position = new Vector3(newPos.x, newPos.y, transform.position.z);
    }

    // ═══════════════════════════════════════════════════════════
    //  탑승 / 하차
    // ═══════════════════════════════════════════════════════════

    private void EnterCar(Component car)
    {
        IDrivableCar drivable = car as IDrivableCar;
        if (drivable == null) return;

        UpdatePrompt(false);

        drivable.BeginPlayerControl();
        drivenCar = drivable;
        drivenCarObject = car;
        isDriving = true;
        ClearDriveInput();
        carRb = car.GetComponent<Rigidbody2D>();
        carCol = car.GetComponent<BoxCollider2D>();
        speed = 0f;
        steerAngle = 0f;
        MakeCarDynamic(true);

        SetPlayerVisible(false);

        cam = Camera.main != null ? Camera.main.GetComponent<CameraController>() : null;
        if (cam != null)
        {
            previousCameraTarget = cam.target;
            previousCameraSmoothTime = cam.smoothTime;
            cam.target = car.transform;
            cam.smoothTime = drivingCameraSmoothTime;
        }
    }

    private void TryExitCar()
    {
        if (Mathf.Abs(speed) > maxExitSpeed) return; // 달리는 차에서는 못 내린다

        Vector2 exitPos = FindExitPosition();
        ExitCar(exitPos);
    }

    private void ForceExit()
    {
        ExitCar(transform.position);
    }

    /// <summary>
    /// 운전 중이면 그 자리에서 바로 내린다. 저장을 불러와 플레이어 위치를 옮기기 전에 호출한다
    /// (그러지 않으면 차량을 따라가는 처리가 불러온 위치를 다시 덮어쓴다).
    /// </summary>
    public void ExitForLoad()
    {
        if (isDriving) ForceExit();
    }

    private void ExitCar(Vector2 exitPos)
    {
        if (drivenCarObject != null)
        {
            MakeCarDynamic(false); // AI가 다시 몰 수 있게 원래 물리 설정으로 (속도도 0)
            drivenCar.EndPlayerControl(); // 도로 차선으로 복귀해 스스로 주행을 이어 간다 (갈 수 없는 곳이면 그 자리에 선다)
        }

        transform.position = new Vector3(exitPos.x, exitPos.y, transform.position.z);
        SetPlayerVisible(true);

        if (cam != null)
        {
            cam.target = previousCameraTarget != null ? previousCameraTarget : transform;
            cam.smoothTime = previousCameraSmoothTime;
        }

        drivenCar = null;
        drivenCarObject = null;
        carRb = null;
        carCol = null;
        speed = 0f;
        steerAngle = 0f;
        isDriving = false;
        ClearDriveInput();
    }

    /// <summary>
    /// 운전하는 동안 차를 물리엔진이 움직이는 차(Dynamic)로 바꾼다. false면 탈 때의 설정으로 되돌리고 멈춘다.
    /// </summary>
    private void MakeCarDynamic(bool dynamic)
    {
        if (carRb == null) return;

        if (dynamic)
        {
            savedBodyType = carRb.bodyType;
            savedMass = carRb.mass;
            savedMaterial = carCol != null ? carCol.sharedMaterial : null;
            if (drivingMaterial == null) drivingMaterial = new PhysicsMaterial2D("PlayerCar") { bounciness = bounciness, friction = contactFriction };

            carRb.bodyType = RigidbodyType2D.Dynamic;
            carRb.gravityScale = 0f;
            carRb.mass = carMass;
            carRb.linearDamping = 0f;
            carRb.angularDamping = 0f;
            carRb.interpolation = RigidbodyInterpolation2D.Interpolate;
            carRb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            if (carCol != null) carCol.sharedMaterial = drivingMaterial;
        }
        else
        {
            carRb.linearVelocity = Vector2.zero;
            carRb.angularVelocity = 0f;
            carRb.bodyType = savedBodyType;
            if (savedBodyType == RigidbodyType2D.Dynamic) carRb.mass = savedMass;
            if (carCol != null) carCol.sharedMaterial = savedMaterial;
        }
    }

    private void SetPlayerVisible(bool visible)
    {
        if (playerSprite != null) playerSprite.enabled = visible;
        foreach (Collider2D c in playerColliders) if (c != null) c.enabled = visible;
        if (playerController != null) playerController.enabled = visible;
        if (playerInteraction != null) playerInteraction.enabled = visible;

        if (playerRb != null)
        {
            playerRb.linearVelocity = Vector2.zero;
            playerRb.simulated = visible;
        }

        if (tileIndicatorObj == null)
        {
            TileIndicator indicator = FindAnyObjectByType<TileIndicator>();
            if (indicator != null) tileIndicatorObj = indicator.gameObject;
        }
        if (tileIndicatorObj != null) tileIndicatorObj.SetActive(visible);
    }

    /// <summary>차 왼쪽 → 오른쪽 → 뒤 → 앞 순서로 비어 있는 곳을 찾는다. 없으면 차 왼쪽.</summary>
    private Vector2 FindExitPosition()
    {
        Vector2 size = CarSize();
        Vector2 center = carRb.position;
        float angle = carRb.rotation;
        Vector2 up = AngleToUp(angle);
        Vector2 right = new Vector2(up.y, -up.x);

        float side = size.x * 0.5f + 0.9f;
        float end = size.y * 0.5f + 0.9f;
        Vector2[] candidates =
        {
            center - right * side,
            center + right * side,
            center - up * end,
            center + up * end,
        };

        foreach (Vector2 p in candidates)
        {
            if (!IsCircleBlocked(p, 0.45f)) return p;
        }
        return candidates[0];
    }

    // ═══════════════════════════════════════════════════════════
    //  보조
    // ═══════════════════════════════════════════════════════════

    private Component FindNearestCar()
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, enterRange);
        Component best = null;
        float bestDist = float.MaxValue;
        foreach (Collider2D h in hits)
        {
            Component car = h.GetComponent<IDrivableCar>() as Component;
            if (car == null) continue;
            float d = Vector2.Distance(transform.position, car.transform.position);
            if (d < bestDist) { bestDist = d; best = car; }
        }
        return best;
    }

    // 문/표지판 같은 기존 E 상호작용이 가까이 있으면 그쪽이 우선이다
    private bool HasInteractableNearby()
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, 1.5f);
        foreach (Collider2D h in hits)
        {
            if (h.GetComponent<IInteractable>() != null) return true;
        }
        return false;
    }

    private void UpdatePrompt(bool show)
    {
        if (InteractionHUD.Instance == null) return;

        if (show)
        {
            bool english = LocalizationManager.Instance != null
                && LocalizationManager.Instance.currentLanguage == LocalizationManager.Language.English;
            string text = english ? "[E] Drive" : "[E] 차량 탑승";

            // 안내가 떠 있는 동안 언어를 바꿔도 바로 반영되게, 글자가 달라지면 다시 보여 준다
            if (!promptShown || text != shownPromptText)
            {
                // 안내는 탈 수 있는 차 바로 위에 띄우고, 차가 움직이면 매 프레임 따라간다
                InteractionHUD.Instance.ShowPrompt(text, nearbyCar != null ? nearbyCar.transform : transform, PromptOffset);
                promptShown = true;
                shownPromptText = text;
                promptCar = nearbyCar;
            }
            else if (nearbyCar != promptCar)
            {
                // 가까운 차가 다른 차로 바뀌면 안내도 그 차로 옮긴다
                InteractionHUD.Instance.ShowPrompt(text, nearbyCar != null ? nearbyCar.transform : transform, PromptOffset);
                promptCar = nearbyCar;
            }
        }
        else if (promptShown)
        {
            InteractionHUD.Instance.HidePrompt();
            promptShown = false;
            shownPromptText = null;
        }
    }

    private Vector2 CarSize()
    {
        Vector2 lossy = carCol.transform.lossyScale;
        return new Vector2(carCol.size.x * Mathf.Abs(lossy.x), carCol.size.y * Mathf.Abs(lossy.y));
    }

    private static Vector2 AngleToUp(float angleDeg)
    {
        float r = angleDeg * Mathf.Deg2Rad;
        return new Vector2(-Mathf.Sin(r), Mathf.Cos(r));
    }

    private bool IsCircleBlocked(Vector2 pos, float radius)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(pos, radius);
        foreach (Collider2D h in hits)
        {
            if (h == null || h.isTrigger || h == carCol) continue;
            if (h.transform.IsChildOf(transform)) continue;
            return true;
        }
        return false;
    }

    private void OnDisable()
    {
        UpdatePrompt(false);
    }
}
