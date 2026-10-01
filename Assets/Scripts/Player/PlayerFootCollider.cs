using UnityEngine;

/// <summary>
/// 탑뷰 캐릭터의 충돌 판정을 "발밑 1칸"으로 줄여서 설정한다.
/// 스프라이트가 32x32px(16 PPU, 세로 2타일)여도 머리/어깨가 벽에 걸리지 않고 1타일 폭 길을 지나갈 수 있다.
///
/// 인스펙터 세팅 가이드
///  1) 스프라이트: Pixels Per Unit 16, Filter Mode Point, Pivot Bottom (발바닥 중심)
///  2) Player 오브젝트에 이 컴포넌트를 붙이면 BoxCollider2D / Rigidbody2D가 자동으로 추가·설정된다
///  3) Foot Width/Height(px)로 발 크기를 조절한다. Scene 뷰에서 Player를 선택하면 초록색 박스로 확인할 수 있다
///  4) 우클릭(컨텍스트 메뉴) → "Apply Foot Collider" 로 에디터에서 즉시 다시 적용할 수 있다
///
/// 콜라이더 위치는 스프라이트의 Pivot을 기준으로 계산하므로, Pivot이 Bottom이 아니어도 "스프라이트의 발바닥 선" 위에 놓인다.
/// </summary>
[RequireComponent(typeof(BoxCollider2D), typeof(Rigidbody2D))]
public class PlayerFootCollider : MonoBehaviour
{
    [Header("Foot Box (pixels)")]
    [Tooltip("발 충돌 박스의 가로 크기(px). 16 PPU에서 14px = 0.875 유닛")]
    [SerializeField] private float footWidthPx = 14f;
    [Tooltip("발 충돌 박스의 세로 크기(px). 16 PPU에서 9px = 약 0.56 유닛")]
    [SerializeField] private float footHeightPx = 9f;
    [Tooltip("박스를 발바닥 선에서 위로 더 띄울 거리(px). 0이면 발바닥 선에 딱 붙는다")]
    [SerializeField] private float footLiftPx = 0f;
    [Tooltip("박스를 좌우로 옮길 거리(px)")]
    [SerializeField] private float footShiftXPx = 0f;

    [Header("Pixels Per Unit")]
    [Tooltip("켜면 SpriteRenderer의 스프라이트 PPU를 그대로 사용한다")]
    [SerializeField] private bool useSpritePpu = true;
    [SerializeField] private float pixelsPerUnit = 16f;

    private BoxCollider2D box;
    private SpriteRenderer sr;

    private void Reset()
    {
        ApplyFootCollider();
    }

    private void Awake()
    {
        ApplyFootCollider();
    }

    private void OnValidate()
    {
        // 인스펙터에서 값을 바꾸면 에디터에서도 바로 박스가 갱신되게 한다 (콜라이더만, 가볍다)
        if (isActiveAndEnabled) ApplyFootCollider();
    }

    [ContextMenu("Apply Foot Collider")]
    public void ApplyFootCollider()
    {
        if (box == null) box = GetComponent<BoxCollider2D>();
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (box == null) return;

        float ppu = GetPpu();

        // 스프라이트 발바닥 선(로컬 y). Pivot이 Bottom이면 0, Center면 스프라이트 높이의 -절반.
        float bottomY = 0f;
        if (sr != null && sr.sprite != null)
            bottomY = -sr.sprite.pivot.y / sr.sprite.pixelsPerUnit;

        float w = footWidthPx / ppu;
        float h = footHeightPx / ppu;

        box.isTrigger = false;
        box.size = new Vector2(w, h);
        box.offset = new Vector2(footShiftXPx / ppu, bottomY + footLiftPx / ppu + h * 0.5f);

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        }
    }

    private float GetPpu()
    {
        if (useSpritePpu)
        {
            if (sr == null) sr = GetComponent<SpriteRenderer>();
            if (sr != null && sr.sprite != null) return sr.sprite.pixelsPerUnit;
        }
        return Mathf.Max(1f, pixelsPerUnit);
    }

    private void OnDrawGizmosSelected()
    {
        BoxCollider2D b = box != null ? box : GetComponent<BoxCollider2D>();
        if (b == null) return;

        Gizmos.color = new Color(0.2f, 1f, 0.2f, 1f);
        Matrix4x4 old = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(b.offset, b.size);
        Gizmos.color = new Color(0.2f, 1f, 0.2f, 0.25f);
        Gizmos.DrawCube(b.offset, b.size);
        Gizmos.matrix = old;

        // 발바닥 기준점(트랜스폼 위치)
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, 0.06f);
    }
}
