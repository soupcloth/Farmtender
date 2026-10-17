using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 차 전조등 빛을 받는 대상 (사람, 플레이어, 펍 손님). 전조등 빛은 바닥 높이에 그려지므로 그 위에 선 사람은 밝아지지 않는다.
/// 그래서 발밑이 빛 안에 있으면, 몸 그림과 똑같은 모양의 노란 덧칠(더하기)을 몸 위에 한 장 더 얹어 빛을 받은 것처럼 보이게 한다.
/// 덧칠 세기는 발밑의 빛 밝기를 따른다. 몸과 덧칠이 함께 앞뒤 정렬되도록 SortingGroup으로 묶는다.
/// </summary>
public class HeadlightReceiver : MonoBehaviour
{
    private static Material glowMaterial;
    private static Color glowColor = new Color(1f, 0.86f, 0.5f, 0.28f);

    [Tooltip("빛을 받을 몸 그림")]
    [SerializeField] private SpriteRenderer body;
    [Tooltip("몸에 얹는 빛의 세기 배율 (바닥 빛과 같은 세기면 1)")]
    [SerializeField] private float strength = 1.3f;

    private SpriteRenderer glow;
    private float level;

    /// <summary>전조등 빛 그림의 재질과 색 (차가 생길 때 알려 준다). 빛을 받는 대상은 같은 재질·색으로 몸을 밝힌다.</summary>
    public static void SetLook(Material material, Color color)
    {
        if (material != null) glowMaterial = material;
        glowColor = color;
    }

    /// <summary>코드로 붙일 때 쓴다 (몸 그림을 알려 준다).</summary>
    public void Init(SpriteRenderer target)
    {
        body = target;
    }

    private void Start()
    {
        if (body == null) body = GetComponentInChildren<SpriteRenderer>();
        // 몸과 덧칠이 한 덩어리로 다른 것들과 앞뒤 정렬되게 묶는다 (발밑 위치로 정렬)
        if (GetComponent<SortingGroup>() == null)
        {
            SortingGroup group = gameObject.AddComponent<SortingGroup>();
            if (body != null) group.sortingOrder = body.sortingOrder;
        }
    }

    private void LateUpdate()
    {
        if (body == null) return;

        float target = body.enabled && body.gameObject.activeInHierarchy ? RoadCar.HeadlightLevelAt(transform.position, transform) : 0f;
        level = Mathf.MoveTowards(level, target, 6f * Time.deltaTime); // 빛 단계가 바뀔 때 깜빡이지 않게 살짝 부드럽게

        if (level <= 0.001f)
        {
            if (glow != null && glow.enabled) glow.enabled = false;
            return;
        }

        if (glow == null) CreateGlow();
        if (glow == null) return;
        glow.enabled = true;
        glow.sprite = body.sprite;
        glow.flipX = body.flipX;
        glow.flipY = body.flipY;
        Color c = glowColor;
        c.a = Mathf.Clamp01(glowColor.a * level * strength);
        glow.color = c;
    }

    private void CreateGlow()
    {
        if (glowMaterial == null) return;
        GameObject obj = new GameObject("Headlight_Glow");
        obj.transform.SetParent(body.transform, false);
        glow = obj.AddComponent<SpriteRenderer>();
        glow.sharedMaterial = glowMaterial;
        glow.sortingLayerID = body.sortingLayerID;
        glow.sortingOrder = body.sortingOrder + 1; // 몸 바로 위 (SortingGroup 안에서)
    }
}
