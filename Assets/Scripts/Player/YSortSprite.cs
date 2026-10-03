using UnityEngine;

/// <summary>
/// Y좌표에 따른 앞뒤 정렬(탑뷰에서 나무/벽 앞뒤로 지나가기).
///
/// 두 가지 방식 중 하나를 쓴다.
///  A) Custom Axis (권장, 기본값): 카메라의 Transparency Sort Mode를 Custom Axis (0,1,0)으로 두면
///     "같은 Sorting Layer + 같은 Order"의 스프라이트끼리 피벗의 Y가 낮을수록 앞에 그려진다.
///     이 프로젝트는 Setup Test Scene이 메인 카메라에 이미 설정한다. 이 경우 이 컴포넌트는 필요 없다.
///     (플레이어/차량/나무/벽 스프라이트를 모두 같은 Sorting Order로 맞추면 된다)
///  B) 동적 Order: useDynamicOrder를 켜면 매 프레임 sortingOrder = baseOrder + round(-y * multiplier).
///     이 방식은 "Y정렬 대상 오브젝트 전부"에 이 컴포넌트를 붙여야 서로 올바르게 겹친다.
///     (다른 고정 Order 오브젝트와는 섞이지 않는다)
///
/// 피벗(발바닥)의 월드 Y를 기준으로 하므로 스프라이트 Pivot을 Bottom으로 두는 것을 전제한다.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class YSortSprite : MonoBehaviour
{
    [SerializeField] private bool useDynamicOrder = false;
    [Tooltip("동적 Order 방식의 기준값")]
    [SerializeField] private int baseOrder = 0;
    [Tooltip("Y 1유닛당 Order 변화량 (-y * multiplier)")]
    [SerializeField] private int multiplier = 100;

    private SpriteRenderer sr;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
    }

    private void LateUpdate()
    {
        if (!useDynamicOrder) return;
        sr.sortingOrder = baseOrder + Mathf.RoundToInt(-transform.position.y * multiplier);
    }
}
