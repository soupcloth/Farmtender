using UnityEngine;
using UnityEngine.EventSystems;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 4f;
    [Tooltip("쉬프트를 누르고 있을 때의 달리기 속도")]
    [SerializeField] private float runSpeed = 7f;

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

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    private void Update()
    {
        movementInput = Vector2.zero;
        if (Time.timeScale == 0f) return;
        if (FullInventoryUI.Instance != null && FullInventoryUI.Instance.isOpen) return;

        // 방향키(Arrow Keys) 및 WASD 입력
        if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W))    movementInput.y += 1f;
        if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S))  movementInput.y -= 1f;
        if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) movementInput.x += 1f;
        if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A))  movementInput.x -= 1f;

        if (movementInput != Vector2.zero)
        {
            lastFacingDirection = movementInput.normalized;
        }
    }

    private void FixedUpdate()
    {
        if (FullInventoryUI.Instance != null && FullInventoryUI.Instance.isOpen)
        {
            // 인벤토리가 열려있을 때도 부드럽게 멈춤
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
