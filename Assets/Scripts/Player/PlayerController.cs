using UnityEngine;
using UnityEngine.EventSystems;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 4f;
    [Tooltip("쉬프트를 누르고 있을 때의 달리기 속도")]
    [SerializeField] private float runSpeed = 8.5f;
    [Tooltip("옆으로 달리는 동안 걷기 애니메이션 재생 속도 배율 (걷기는 1)")]
    [SerializeField] private float runAnimSpeed = 2f;
    [Tooltip("위/아래로 달리는 동안 걷기 애니메이션 재생 속도 배율 (걷기는 1)")]
    [SerializeField] private float frontRunAnimSpeed = 1.5f;

    [Header("Smoothness")]
    [Tooltip("버튼을 누를 때 목표 속도에 도달하는 가속도")]
    [SerializeField] private float acceleration = 40f;
    [Tooltip("버튼을 뗐을 때 멈추는 감속도")]
    [SerializeField] private float deceleration = 40f;

    [Header("Direction")]
    [Tooltip("캐릭터가 마지막으로 바라본 방향")]
    public Vector2 lastFacingDirection = Vector2.down;

    private Rigidbody2D rb;
    private Vector2 movementInput;

    // 애니메이터 파라미터 (Raccoon_AnimatorController: MoveX/MoveY Float, IsMoving Bool)
    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveYHash = Animator.StringToHash("MoveY");
    private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
    private static readonly int AnimSpeedHash = Animator.StringToHash("AnimSpeed");
    private static readonly int FacingHash = Animator.StringToHash("Facing");
    // Facing 값: 0 정면(아래), 1 옆 (PlayerAnimationSetupTool.FacingDown/FacingSide와 같은 번호)
    private const int FacingDown = 0;
    private const int FacingSide = 1;
    private Animator animator;
    private SpriteRenderer spriteRenderer;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    private void Update()
    {
        movementInput = Vector2.zero;
        if (Time.timeScale == 0f) return;
        if ((FullInventoryUI.Instance != null && FullInventoryUI.Instance.isOpen) || BrewingUIManager.IsOpen || TabletUI.IsOpen)
        {
            UpdateAnimator();
            return;
        }

        // 이동은 WASD로만 한다 (방향키는 쓰지 않는다)
        if (Input.GetKey(KeyCode.W)) movementInput.y += 1f;
        if (Input.GetKey(KeyCode.S)) movementInput.y -= 1f;
        if (Input.GetKey(KeyCode.D)) movementInput.x += 1f;
        if (Input.GetKey(KeyCode.A)) movementInput.x -= 1f;

        if (movementInput != Vector2.zero)
        {
            lastFacingDirection = movementInput.normalized;
        }

        UpdateAnimator();
    }

    /// <summary>이동 중 여부와 바라보는 방향을 애니메이터에 전달한다. 애니메이터/컨트롤러가 없으면 아무것도 하지 않는다.</summary>
    private void UpdateAnimator()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;

        bool moving = movementInput != Vector2.zero;
        animator.SetBool(IsMovingHash, moving);
        // 멈춰 있어도 마지막으로 바라본 방향을 유지해야 대기 모션이 방향을 따른다
        animator.SetFloat(MoveXHash, lastFacingDirection.x);
        animator.SetFloat(MoveYHash, lastFacingDirection.y);

        // 옆 모습은 오른쪽 기준 그림이라 왼쪽은 좌우로 뒤집는다.
        // 대각선도 옆 모습을 쓴다 (위쪽 그림이 아직 없고, 걷는 방향이 옆으로 보이는 편이 자연스럽다).
        bool side = Mathf.Abs(lastFacingDirection.x) > 0.01f;
        animator.SetInteger(FacingHash, side ? FacingSide : FacingDown);
        if (spriteRenderer != null) spriteRenderer.flipX = side && lastFacingDirection.x < 0f;

        // 달리기(Shift)는 걷기보다 애니메이션도 더 빠르게 재생한다 (위/아래와 옆의 배율이 따로 있다)
        bool running = moving && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
        animator.SetFloat(AnimSpeedHash, running ? (side ? runAnimSpeed : frontRunAnimSpeed) : 1f);
    }

    private void FixedUpdate()
    {
        if ((FullInventoryUI.Instance != null && FullInventoryUI.Instance.isOpen) || BrewingUIManager.IsOpen || TabletUI.IsOpen)
        {
            // 인벤토리/양조 UI가 열려있을 때도 부드럽게 멈춤
            rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, Vector2.zero, deceleration * Time.fixedDeltaTime);
            return;
        }

        // Shift 키를 누르고 있으면 달리기 속도 적용
        float currentSpeed = (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) ? runSpeed : moveSpeed;
        
        Vector2 targetVelocity = movementInput.normalized * currentSpeed;

        if (movementInput != Vector2.zero)
        {
            // 가속
            rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, targetVelocity, acceleration * Time.fixedDeltaTime);
        }
        else
        {
            // 감속 (미끄러지듯 멈춤)
            rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, Vector2.zero, deceleration * Time.fixedDeltaTime);
        }
    }
}
