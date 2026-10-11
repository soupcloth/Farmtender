using UnityEngine;

/// <summary>
/// 2D 탑다운 카메라 컨트롤러.
/// 타겟을 부드럽게 따라가며(SmoothDamp), 필요 시 맵 경계 제한을 걸 수 있습니다.
/// (DeadZone 값은 현재 추적 계산에 쓰이지 않습니다. 아래 필드 설명 참고)
/// </summary>
public class CameraController : MonoBehaviour
{
    [Header("Targeting")]
    [Tooltip("카메라가 따라다닐 타겟 (주로 플레이어)")]
    public Transform target;
    
    [Header("Follow Settings")]
    [Tooltip("카메라 이동의 부드러움 정도 (값이 작을수록 빠르고 타이트하게, 클수록 느긋하고 늦게 따라갑니다)")]
    public float smoothTime = 0.5f;
    
    // 주의: 아래 DeadZone 값들은 지금 LateUpdate의 추적 계산에서 읽지 않는다 (값을 바꿔도 화면이 달라지지 않는다).
    // 씬 설정 도구가 이 필드를 채우고 있어 필드는 남겨 두었다. 데드존을 실제로 쓰려면 LateUpdate에 구현해야 한다.
    [Header("DeadZone Box (현재 미적용)")]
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

    [Header("Zoom Settings")]
    [Tooltip("기본 카메라 줌 사이즈 (야외)")]
    public float defaultOrthoSize = 12f;
    [Tooltip("카메라 줌 인/아웃 속도")]
    public float zoomSpeed = 5f;
    
    private float targetOrthoSize = 12f;
    private Vector3 currentVelocity = Vector3.zero;
    private Camera cam;

    private void Start()
    {
        cam = GetComponent<Camera>();
        if (cam != null)
        {
            defaultOrthoSize = cam.orthographicSize;
            targetOrthoSize = defaultOrthoSize;
        }
        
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

    public void SetZoom(float size)
    {
        targetOrthoSize = size;
    }

    /// <summary>현재 목표 줌 크기 (저장용). 포탈이 정한 실내 줌 또는 야외 기본값.</summary>
    public float TargetZoom => targetOrthoSize;

    /// <summary>야외 기본 줌이 아닌(포탈이 정한) 줌을 쓰는 중인지.</summary>
    public bool HasCustomZoom => !Mathf.Approximately(targetOrthoSize, defaultOrthoSize);

    /// <summary>줌을 서서히 바꾸지 않고 목표 크기로 바로 맞춘다 (불러오기 직후용).</summary>
    public void SnapZoom()
    {
        if (cam == null) cam = GetComponent<Camera>();
        if (cam != null) cam.orthographicSize = targetOrthoSize;
    }

    public void ResetZoom()
    {
        targetOrthoSize = defaultOrthoSize;
    }

    private void LateUpdate()
    {
        if (cam != null)
        {
            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, targetOrthoSize, Time.deltaTime * zoomSpeed);
        }

        if (target == null) return;

        // 플레이어의 현재 위치(Transform.position)를 정확히 타겟으로 삼음
        Vector3 desiredPosition = new Vector3(target.position.x, target.position.y, transform.position.z);

        // SmoothDamp를 사용해 부드럽게 추적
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

        // Z축은 항상 고정 (2D 카메라의 렌더링 깊이 유지)
        newPosition.z = -10f;
        transform.position = newPosition;
    }
}
