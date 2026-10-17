using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 발밑 그림자: 발 아래 바닥에 깔리는 반투명한 작은 픽셀 타원 (사람이 바닥에 붙은 스티커처럼 보이지 않게).
/// 그림은 코드로 만든다 (16 PPU, 폭 widthPixels, 높이 4px). 오브젝트 위치가 발밑(그림 피벗 아래 가운데)이라고 본다.
/// 같은 오브젝트에 캐릭터 그림(SpriteRenderer)이 있으면 그 그림이 보일 때만 그림자도 보인다 (예: 플레이어가 차에 타면 그림이 숨으므로 그림자도 숨는다).
/// </summary>
public class FootShadow : MonoBehaviour
{
    private const float PixelsPerUnit = 16f;
    private static readonly Dictionary<int, Sprite> sprites = new Dictionary<int, Sprite>();

    private SpriteRenderer shadow;
    private SpriteRenderer owner; // 그림자를 따라 보이고 숨을 캐릭터 그림 (없으면 늘 보인다)

    [Tooltip("그림자 폭 (픽셀)")]
    [SerializeField] private int widthPixels = 12;
    [Tooltip("발밑에서 그림자 가운데까지의 높이 (칸). 캐릭터 그림은 발이 맨 아래에서 2px 위에 있다")]
    [SerializeField] private float offsetY = 0.16f;
    [Tooltip("정렬 순서 (캐릭터 그림보다 낮게)")]
    [SerializeField] private int sortingOrder = 4;
    [Tooltip("그림자 진하기 (0 ~ 1)")]
    [SerializeField] private float opacity = 0.35f;

    /// <summary>코드로 붙일 때 쓴다.</summary>
    public void Init(int width, int order)
    {
        widthPixels = width;
        sortingOrder = order;
    }

    private void Start()
    {
        GameObject obj = new GameObject("FootShadow");
        obj.transform.SetParent(transform, false);
        obj.transform.localPosition = new Vector3(0f, offsetY, 0f);
        shadow = obj.AddComponent<SpriteRenderer>();
        shadow.sprite = SpriteFor(Mathf.Clamp(widthPixels, 4, 32));
        shadow.color = new Color(0.08f, 0.07f, 0.1f, opacity);
        shadow.sortingOrder = sortingOrder;
        owner = GetComponent<SpriteRenderer>();
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (shadow == null || owner == null) return;
        if (shadow.enabled != owner.enabled) shadow.enabled = owner.enabled;
    }

    // 폭마다 한 장: 위아래 줄은 양 끝을 2픽셀씩 깎아 둥글게
    private static Sprite SpriteFor(int width)
    {
        Sprite sprite;
        if (sprites.TryGetValue(width, out sprite) && sprite != null) return sprite;
        const int height = 4;
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        {
            int inset = (y == 0 || y == height - 1) ? 2 : 0;
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = x >= inset && x < width - inset ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        sprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), PixelsPerUnit, 0, SpriteMeshType.FullRect);
        sprites[width] = sprite;
        return sprite;
    }
}
