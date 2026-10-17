using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 차 전조등 빛을 받는 대상 (사람, 플레이어, 펍 손님, 차). 전조등 빛은 바닥 높이에 그려지므로 그 위에 선 것은 밝아지지 않는다.
/// 그래서 몸 그림과 똑같은 모양의 노란 덧칠(더하기)을 몸 위에 한 장 더 얹되, 셰이더가 픽셀마다 그 자리가 빛 안인지 보고
/// 빛이 닿는 픽셀만 밝힌다 (발밑이 빛에 살짝 걸쳤다고 몸 전체가 칠해지지 않는다). 차는 자기 전조등 빛을 받지 않는다.
/// 몸과 덧칠이 함께 앞뒤 정렬되도록 SortingGroup으로 묶는다.
/// </summary>
[DefaultExecutionOrder(1000)] // 차 그림이 방향별 그림을 바꾼 뒤에 따라 그린다
public class HeadlightReceiver : MonoBehaviour
{
    private const string ShaderName = "Farmtender/Sprite Headlight Receive";
    private static Material sharedMaterial;
    private static Color glowColor = new Color(1f, 0.86f, 0.5f, 0.2f);
    private static readonly Vector4[] beams = new Vector4[16]; // 셰이더의 MAX_HEADLIGHTS와 같은 개수
    private static int uploadedFrame = -1;
    private static readonly int BeamsId = Shader.PropertyToID("_HeadlightBeams");
    private static readonly int BeamCountId = Shader.PropertyToID("_HeadlightBeamCount");
    private static readonly int ShapeId = Shader.PropertyToID("_HeadlightShape");
    private static readonly int RoundEndId = Shader.PropertyToID("_HeadlightRoundEnd");
    private static readonly int PixelsId = Shader.PropertyToID("_HeadlightPixelsPerUnit");
    private static readonly int IgnoreId = Shader.PropertyToID("_HeadlightIgnore");

    [Tooltip("빛을 받을 몸 그림")]
    [SerializeField] private SpriteRenderer body;
    [Tooltip("덧칠 재질 (Farmtender/Sprite Headlight Receive). 비어 있으면 다른 대상의 재질이나 셰이더 이름으로 찾는다")]
    [SerializeField] private Material glowMaterial;
    [Tooltip("몸에 얹는 빛의 세기 배율 (바닥 빛과 같은 세기면 1). 사람은 너무 밝아 보이지 않게 낮게 둔다")]
    [SerializeField] private float strength = 0.6f;
    [Tooltip("빛 경계를 맞출 픽셀 격자 (칸당 픽셀 수)")]
    [SerializeField] private float pixelsPerUnit = 16f;

    private SpriteRenderer glow;
    private RoadCar ownCar;
    private MaterialPropertyBlock block;

    /// <summary>전조등 빛 그림의 색 (차가 생길 때 알려 준다). 빛을 받는 대상은 같은 색으로 몸을 밝힌다.</summary>
    public static void SetColor(Color color)
    {
        glowColor = color;
    }

    /// <summary>코드로 붙일 때 쓴다 (몸 그림과, 있으면 덧칠 재질·세기 배율을 알려 준다).</summary>
    public void Init(SpriteRenderer target, Material material = null, float glowStrength = -1f)
    {
        body = target;
        if (material != null) glowMaterial = material;
        if (glowStrength >= 0f) strength = glowStrength;
    }

    private void Start()
    {
        if (body == null) body = GetComponentInChildren<SpriteRenderer>();
        if (glowMaterial != null && sharedMaterial == null) sharedMaterial = glowMaterial;
        ownCar = GetComponentInParent<RoadCar>();

        // 몸과 덧칠이 한 덩어리로 다른 것들과 앞뒤 정렬되게 묶는다
        if (GetComponent<SortingGroup>() == null)
        {
            SortingGroup group = gameObject.AddComponent<SortingGroup>();
            if (body != null)
            {
                group.sortingLayerID = body.sortingLayerID;
                group.sortingOrder = body.sortingOrder;
            }
        }
    }

    private void LateUpdate()
    {
        UploadBeams();
        if (body == null) return;

        bool lit = body.enabled && body.gameObject.activeInHierarchy && body.sprite != null
            && RoadCar.AnyHeadlightNear(body.bounds, ownCar);
        if (!lit)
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
        c.a = Mathf.Clamp01(glowColor.a * strength);
        glow.color = c;

        // 자기 차의 빛은 빼고 본다 (차가 자기 앞 빛에 밝아지지 않게)
        Vector2 ownOrigin = Vector2.zero;
        bool ignore = ownCar != null && ownCar.TryGetHeadlightOrigin(out ownOrigin);
        glow.GetPropertyBlock(block);
        block.SetVector(IgnoreId, new Vector4(ownOrigin.x, ownOrigin.y, ignore ? 1f : 0f, 0f));
        block.SetFloat(PixelsId, pixelsPerUnit);
        glow.SetPropertyBlock(block);
    }

    // 켜진 전조등 목록과 빛 모양을 셰이더 전역 값으로 넘긴다 (한 프레임에 한 번)
    private static void UploadBeams()
    {
        if (uploadedFrame == Time.frameCount) return;
        uploadedFrame = Time.frameCount;
        int count = RoadCar.CollectHeadlightBeams(beams);
        Shader.SetGlobalVectorArray(BeamsId, beams);
        Shader.SetGlobalFloat(BeamCountId, count);
        Shader.SetGlobalVector(ShapeId, new Vector4(HeadlightBeamShape.Length, HeadlightBeamShape.NearWidth, HeadlightBeamShape.FarWidth, HeadlightBeamShape.Brightness));
        Shader.SetGlobalFloat(RoundEndId, HeadlightBeamShape.RoundEnd);
    }

    private void CreateGlow()
    {
        if (sharedMaterial == null)
        {
            Shader shader = Shader.Find(ShaderName);
            if (shader == null) return;
            sharedMaterial = new Material(shader);
        }
        GameObject obj = new GameObject("Headlight_Glow");
        obj.transform.SetParent(body.transform, false);
        glow = obj.AddComponent<SpriteRenderer>();
        glow.sharedMaterial = sharedMaterial;
        glow.sortingLayerID = body.sortingLayerID;
        glow.sortingOrder = body.sortingOrder + 1; // 몸 바로 위 (SortingGroup 안에서)
        glow.spriteSortPoint = body.spriteSortPoint;
        block = new MaterialPropertyBlock();
    }
}
