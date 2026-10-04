using UnityEngine;

/// <summary>
/// 펍 실내 남쪽 벽의 투명도 전환.
/// 평소에는 불투명한 "외벽" 모양(exterior)을 보여 주다가, 플레이어가 벽에 가려질 위치에 들어오면
/// 부드럽게 반투명한 "내부 벽" 모양(interior)으로 바꿔서 캐릭터가 비쳐 보이게 한다.
/// 벽 조각(SpriteRenderer)은 씬 설정 도구가 만들어 두고, 이 컴포넌트는 알파만 조절한다.
/// </summary>
public class PubWallFader : MonoBehaviour
{
    [Tooltip("평소에 보이는 불투명한 외벽 모양의 루트. 자식 하나가 벽 한 조각(문 양옆 등)")]
    [SerializeField] private Transform exteriorRoot;
    [Tooltip("플레이어가 가려질 때 보이는 반투명 내부 벽 모양의 루트. 알파는 만들어질 때의 값을 최대로 쓴다")]
    [SerializeField] private Transform interiorRoot;
    [SerializeField] private float fadeSpeed = 6f;

    private SpriteRenderer[] exteriorRenderers;
    private SpriteRenderer[] interiorRenderers;
    private float[] interiorMaxAlpha;
    private Bounds[] segments;
    private Transform player;
    private SpriteRenderer playerSprite;
    private float blend; // 0 = 외벽(불투명), 1 = 반투명 내부 벽

    public void Setup(Transform exterior, Transform interior)
    {
        exteriorRoot = exterior;
        interiorRoot = interior;
    }

    private void Start()
    {
        exteriorRenderers = exteriorRoot.GetComponentsInChildren<SpriteRenderer>(true);
        interiorRenderers = interiorRoot.GetComponentsInChildren<SpriteRenderer>(true);

        interiorMaxAlpha = new float[interiorRenderers.Length];
        for (int i = 0; i < interiorRenderers.Length; i++)
            interiorMaxAlpha[i] = interiorRenderers[i].color.a;

        // 벽 조각(자식 하나씩)마다 차지하는 영역을 구해 둔다
        segments = new Bounds[exteriorRoot.childCount];
        for (int i = 0; i < exteriorRoot.childCount; i++)
        {
            SpriteRenderer[] renderers = exteriorRoot.GetChild(i).GetComponentsInChildren<SpriteRenderer>(true);
            Bounds b = renderers.Length > 0 ? renderers[0].bounds : new Bounds(exteriorRoot.GetChild(i).position, Vector3.zero);
            for (int r = 1; r < renderers.Length; r++) b.Encapsulate(renderers[r].bounds);
            segments[i] = b;
        }

        Apply();
    }

    private void Update()
    {
        float target = IsPlayerHidden() ? 1f : 0f;
        blend = Mathf.MoveTowards(blend, target, fadeSpeed * Time.deltaTime);
        Apply();
    }

    private bool IsPlayerHidden()
    {
        if (player == null)
        {
            GameObject found = GameObject.FindWithTag("Player");
            if (found == null) return false;
            player = found.transform;
            playerSprite = found.GetComponent<SpriteRenderer>();
        }

        // 스프라이트가 보이는 동안은 스프라이트 영역, 아니면(차량 탑승 등) 위치 한 점으로 판정
        Bounds playerBounds = playerSprite != null && playerSprite.enabled
            ? playerSprite.bounds
            : new Bounds(player.position, Vector3.zero);

        foreach (Bounds segment in segments)
        {
            // 벽 영역이 위에 덮일 때만(Z는 무시) 가려진 것으로 본다
            if (playerBounds.min.x < segment.max.x && playerBounds.max.x > segment.min.x
                && playerBounds.min.y < segment.max.y && playerBounds.max.y > segment.min.y)
                return true;
        }
        return false;
    }

    private void Apply()
    {
        float exteriorAlpha = 1f - blend;
        foreach (SpriteRenderer sr in exteriorRenderers)
        {
            Color c = sr.color;
            c.a = exteriorAlpha;
            sr.color = c;
        }

        for (int i = 0; i < interiorRenderers.Length; i++)
        {
            Color c = interiorRenderers[i].color;
            c.a = blend * interiorMaxAlpha[i];
            interiorRenderers[i].color = c;
        }
    }
}
