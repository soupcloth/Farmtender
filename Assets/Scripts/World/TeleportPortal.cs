using UnityEngine;

/// <summary>
/// 지정된 위치로 플레이어를 텔레포트시키고 카메라 바운드를 갱신하는 포탈 스크립트입니다.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class TeleportPortal : MonoBehaviour, IInteractable
{
    [Header("Teleport Destination")]
    [Tooltip("텔레포트 도착 지점의 Transform")]
    public Transform targetSpawnPoint;

    [Header("Camera Bounds")]
    [Tooltip("텔레포트 시 카메라 이동 범위를 이 구역으로 제한할지 여부")]
    public bool lockCameraBounds = false;
    [Tooltip("도착 구역의 카메라 최소 바운드 (좌하단)")]
    public Vector2 targetCameraMin;
    [Tooltip("도착 구역의 카메라 최대 바운드 (우상단)")]
    public Vector2 targetCameraMax;
    
    [Header("Camera Zoom")]
    [Tooltip("텔레포트 후 적용할 카메라 줌 사이즈 (0이면 야외 기본값으로 롤백)")]
    public float targetCameraSize = 0f;

    [Header("Interaction")]
    [Tooltip("E키를 눌러야 상호작용할지 여부. false일 경우 닿기만 해도 텔레포트됩니다.")]
    public bool requireInteractKey = true;

    [Tooltip("상호작용 시 화면에 표시될 문구")]
    public string promptText = "[E] Enter";

    [Header("Settings")]
    [Tooltip("이동 후 연속 트리거를 방지하기 위한 쿨다운(초)")]
    public float teleportCooldown = 0.5f;
    private static float lastTeleportTime = -1f;

    private void OnTriggerEnter2D(Collider2D other)
    {
        // 자동 텔레포트(상호작용 키 필요 없음)일 때만 작동
        if (!requireInteractKey && other.CompareTag("Player"))
        {
            TeleportPlayer(other.gameObject);
        }
    }

    public string GetPromptText()
    {
        if (LocalizationManager.Instance != null && LocalizationManager.Instance.currentLanguage == LocalizationManager.Language.Korean)
        {
            if (promptText == "[E] Enter") return "[E] 들어가기";
            if (promptText == "[E] Exit") return "[E] 나가기";
            if (promptText == "[E] Go Down") return "[E] 내려가기";
            if (promptText == "[E] Go Up") return "[E] 올라가기";
        }
        return promptText;
    }

    public void Interact(GameObject playerObj)
    {
        if (requireInteractKey)
        {
            TeleportPlayer(playerObj);
        }
    }

    private void TeleportPlayer(GameObject playerObj)
    {
        // 글로벌 쿨다운 체크로 포탈 간 무한 왕복 방지
        if (Time.time < lastTeleportTime + teleportCooldown)
        {
            return;
        }

        if (targetSpawnPoint == null)
        {
            Debug.LogWarning($"[TeleportPortal] {gameObject.name}에 targetSpawnPoint가 설정되지 않았습니다.");
            return;
        }

        lastTeleportTime = Time.time;

        // 플레이어 미끄러짐 방지를 위해 속도 리셋
        Rigidbody2D rb = playerObj.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
        }

        Debug.Log($"[TeleportPortal] 플레이어가 {targetSpawnPoint.name} 위치로 이동합니다.");

        // 1. 플레이어 위치 이동
        playerObj.transform.position = targetSpawnPoint.position;

        // 2. 카메라 바운드 갱신 및 스냅
        if (Camera.main != null)
        {
            CameraController camController = Camera.main.GetComponent<CameraController>();
            if (camController != null)
            {
                if (lockCameraBounds)
                {
                    camController.SetBounds(targetCameraMin, targetCameraMax);
                }
                else
                {
                    camController.ClearBounds();
                }

                if (targetCameraSize > 0f)
                {
                    camController.SetZoom(targetCameraSize);
                }
                else
                {
                    camController.ResetZoom();
                }

                camController.SnapToTarget();
            }
        }
    }
}
