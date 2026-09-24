using UnityEngine;

/// <summary>
/// 2D 탑다운 카메라 컨트롤러.
/// 데드존(DeadZone)을 통해 화면 떨림 없이 여유로운 무빙을 제공하며, 필요 시 맵 경계 제한을 걸 수 있습니다.
/// </summary>
public class CameraController : MonoBehaviour
{
    [Header("Targeting")]
    [Tooltip("카메라가 따라다닐 타겟 (주로 플레이어)")]
    public Transform target;
    
    [Header("Follow Settings")]
    [Tooltip("카메라 이동의 부드러움 정도 (값이 작을수록 빠르고 타이트하게, 클수록 느긋하고 늦게 따라갑니다)")]
    public float smoothTime = 0.5f;
    
    [Header("DeadZone Box")]
    [Tooltip("좌측 여유 공간")] public float deadZoneLeft = 5.0f;
    [Tooltip("우측 여유 공간")] public float deadZoneRight = 5.0f;
    [Tooltip("상단 여유 공간")] public float deadZoneTop = 2.0f;
    [Tooltip("하단 여유 공간 (UI가 있으므로 다른 곳보다 좁게 설정)")] public float deadZoneBottom = 1.0f;

    [Header("Map Bounds")]
    [Tooltip("체크하면 카메라가 지정된 경계를 벗어나지 않도록 막습니다.")]
    public bool useMapBounds = false;
    [Tooltip("에디터에서 초기 경계 영역을 지정할 콜라이더 (시작 시 boundsMin/Max로 자동 변환)")]
    public Collider2D mapBounds;

    public Vector2 boundsMin;
    public Vector2 boundsMax;

    private Vector3 currentVelocity = Vector3.zero;
    private Camera cam;

    private void Start()
    {
        cam = GetComponent<Camera>();
        
        // 초기 mapBounds가 있다면 값 복사
        if (mapBounds != null)
        {
            boundsMin = mapBounds.bounds.min;
            boundsMax = mapBounds.bounds.max;
        }
    }

    /// <summary>
    /// 외부(예: 텔레포트 포탈)에서 카메라 바운드를 강제로 갱신할 때 호출합니다.
    /// </summary>
    public void SetBounds(Vector2 min, Vector2 max)
    {
        boundsMin = min;
        boundsMax = max;
        useMapBounds = true;
    }

    /// <summary>
    /// 카메라 바운드 제한을 해제하여 맵 밖에서도 타겟을 계속 따라가게 합니다.
    /// </summary>
    public void ClearBounds()
    {
        useMapBounds = false;
    }

    /// <summary>
    /// 카메라를 대상의 현재 위치로 즉시 스냅합니다. (텔레포트 직후 호출 권장)
    /// </summary>
    public void SnapToTarget()
    {
        if (target == null) return;
        Vector3 pos = target.position;
        pos.z = transform.position.z;
        transform.position = pos;
        currentVelocity = Vector3.zero;
        
        // 스냅 시에도 바운드를 벗어나지 않도록 즉시 처리
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (target == null) return;

        Vector2 camPos = new Vector2(transform.position.x, transform.position.y);
        Vector2 targetPos = new Vector2(target.position.x, target.position.y);
        
        Vector2 diff = targetPos - camPos;
        Vector2 targetDestination = camPos;
        bool isOutsideDeadzone = false;

        if (diff.x > deadZoneRight) 
        {
            targetDestination.x = targetPos.x - deadZoneRight;
            isOutsideDeadzone = true;
        } 
        else if (diff.x < -deadZoneLeft) 
        {
            targetDestination.x = targetPos.x + deadZoneLeft;
            isOutsideDeadzone = true;
        }

        if (diff.y > deadZoneTop) 
        {
            targetDestination.y = targetPos.y - deadZoneTop;
            isOutsideDeadzone = true;
        } 
        else if (diff.y < -deadZoneBottom) 
        {
            targetDestination.y = targetPos.y + deadZoneBottom;
            isOutsideDeadzone = true;
        }

        Vector3 desiredPosition = transform.position;
        if (isOutsideDeadzone)
        {
            desiredPosition = new Vector3(targetDestination.x, targetDestination.y, transform.position.z);
        }

        Vector3 newPosition = Vector3.SmoothDamp(transform.position, desiredPosition, ref currentVelocity, smoothTime);

        if (useMapBounds && cam != null)
        {
            float halfHeight = cam.orthographicSize;
            float halfWidth = halfHeight * cam.aspect;
            
            float minX = boundsMin.x + halfWidth;
            float maxX = boundsMax.x - halfWidth;
            float minY = boundsMin.y + halfHeight;
            float maxY = boundsMax.y - halfHeight;

            float centerX = (boundsMin.x + boundsMax.x) / 2f;
            float centerY = (boundsMin.y + boundsMax.y) / 2f;

            if (minX > maxX) minX = maxX = centerX;
            if (minY > maxY) minY = maxY = centerY;

            newPosition.x = Mathf.Clamp(newPosition.x, minX, maxX);
            newPosition.y = Mathf.Clamp(newPosition.y, minY, maxY);
        }

        transform.position = newPosition;
    }
}
