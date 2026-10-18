using UnityEngine;

/// <summary>
/// 자리에 앉은 손님이 원하는 술을 보여 준다 (사용자가 정한 방식 C).
/// 앉고 조금 뒤 머리 위에 말풍선(술 아이콘)이 톡 튀어나왔다가 사라지고, 그 뒤로는 손님 앞 놓는 자리(흰 네모) 안에
/// 그 술 아이콘이 옅게 남아 어디에 무엇을 놓을지 알려 준다. 손님이 일어나면(이 컴포넌트가 사라지면) 옅은 아이콘도 지운다.
/// 말풍선 그림은 코드로 만든다 (16 PPU 픽셀, 꼬리가 아래로 달린 둥근 네모).
/// </summary>
public class DrinkOrderDisplay : MonoBehaviour
{
    private const float PixelsPerUnit = 16f;
    private const float BubbleDelay = 2.5f;   // 앉고 나서 말풍선이 뜨기까지
    private const float BubbleTime = 4f;      // 말풍선이 떠 있는 시간
    private const float PopTime = 0.15f;      // 튀어나오고 사라지는 시간
    private const float HeadHeight = 2.15f;   // 발밑에서 말풍선 가운데까지 (캐릭터 키 약 1.8칸 위)
    private const float IconSize = 0.7f;      // 말풍선 안 아이콘 크기 (칸)
    private const float GhostAlpha = 0.45f;   // 놓는 자리 안 옅은 아이콘의 진하기

    private static Sprite bubbleSprite;

    /// <summary>원하는 술.</summary>
    public ItemData Drink { get; private set; }
    /// <summary>주문한 뒤(말풍선이 뜬 뒤) 기다린 시간 (초). 받으면 멈춘다.</summary>
    public float Waited { get; private set; }
    /// <summary>술을 받았는지.</summary>
    public bool Served { get; private set; }
    /// <summary>받은 술을 다 마셨는지.</summary>
    public bool Finished => Served && drinkLeft <= 0f;

    private float drinkLeft;
    private SpriteRenderer spotRenderer;   // 놓는 자리 테두리 (기다릴수록 색이 바뀐다)
    private SpriteRenderer ghostRenderer;
    private Color spotColor;
    private float yellowAt = 20f, redAt = 60f;

    private Transform bubble;
    private SpriteRenderer bubbleRenderer, bubbleIcon;
    private GameObject ghost;
    private float timer;

    /// <summary>
    /// 원하는 술과, 옅은 아이콘을 띄울 놓는 자리(없으면 null)를 정한다. yellow/red = 놓는 자리 테두리가 노랗게·빨갛게 되는 기다린 시간
    /// (돈을 덜 내기 시작하는 때와 가장 덜 내는 때에 맞춘다).
    /// </summary>
    public void Init(ItemData drink, GameObject serveSpot, float yellow, float red)
    {
        Drink = drink;
        yellowAt = yellow;
        redAt = Mathf.Max(yellow + 0.1f, red);
        spotRenderer = serveSpot != null ? serveSpot.GetComponent<SpriteRenderer>() : null;
        if (spotRenderer != null) spotColor = spotRenderer.color;
        CreateBubble();
        if (serveSpot != null && drink != null && drink.icon != null)
        {
            ghost = new GameObject("WantedDrink");
            // 놓는 자리는 배율이 걸려 있으므로 같은 자리에 따로 둔다 (자리와 함께 켜지고 꺼지게 자식으로)
            ghost.transform.SetParent(serveSpot.transform, false);
            SpriteRenderer sr = ghost.AddComponent<SpriteRenderer>();
            ghostRenderer = sr;
            sr.sprite = drink.icon;
            sr.color = new Color(1f, 1f, 1f, GhostAlpha);
            SpriteRenderer spot = serveSpot.GetComponent<SpriteRenderer>();
            sr.sortingOrder = spot != null ? spot.sortingOrder + 1 : 5;
            FitInside(ghost.transform, drink.icon, 0.8f); // 흰 네모의 8할 크기 (네모의 배율 안에서)
        }
    }

    /// <summary>술을 받았다: 말풍선을 거두고 놓는 자리의 아이콘을 진하게 (술이 놓였다), drinkSeconds 동안 마신다.</summary>
    public void MarkServed(float drinkSeconds)
    {
        Served = true;
        drinkLeft = drinkSeconds;
        if (ghostRenderer != null) ghostRenderer.color = Color.white;
        if (spotRenderer != null) spotRenderer.color = spotColor;
        if (bubble != null) { bubbleRenderer.enabled = false; bubbleIcon.enabled = false; Destroy(bubble.gameObject); bubble = null; }
    }

    private void Update()
    {
        if (Served)
        {
            drinkLeft -= Time.deltaTime;
            return;
        }
        timer += Time.deltaTime;
        if (timer >= BubbleDelay) Waited += Time.deltaTime;
        UpdatePatienceColor();
        if (bubble == null) return;
        float t = timer - BubbleDelay;
        float scale;
        if (t < 0f || t > BubbleTime) scale = 0f;
        else if (t < PopTime) scale = Mathf.SmoothStep(0f, 1f, t / PopTime) * 1.1f;      // 톡 튀어나온다
        else if (t < PopTime * 2f) scale = Mathf.Lerp(1.1f, 1f, (t - PopTime) / PopTime);
        else if (t > BubbleTime - PopTime) scale = Mathf.Clamp01((BubbleTime - t) / PopTime);
        else scale = 1f;
        bool visible = scale > 0.001f;
        if (bubbleRenderer.enabled != visible) { bubbleRenderer.enabled = visible; bubbleIcon.enabled = visible; }
        bubble.localScale = new Vector3(scale, scale, 1f);
    }

    // 놓는 자리 테두리: 제때면 흰색, 돈을 덜 내기 시작하면 노랗게, 가장 덜 낼 때가 되면 빨갛게
    private void UpdatePatienceColor()
    {
        if (spotRenderer == null) return;
        Color yellow = new Color(0.95f, 0.8f, 0.3f, spotColor.a), red = new Color(0.9f, 0.3f, 0.25f, spotColor.a);
        Color c = Waited < yellowAt ? spotColor
            : Color.Lerp(yellow, red, Mathf.Clamp01((Waited - yellowAt) / (redAt - yellowAt)));
        spotRenderer.color = c;
    }

    private void OnDestroy()
    {
        if (spotRenderer != null) spotRenderer.color = spotColor;
        if (ghost != null) Destroy(ghost);
        if (bubble != null) Destroy(bubble.gameObject);
    }

    private void CreateBubble()
    {
        bubble = new GameObject("OrderBubble").transform;
        bubble.SetParent(transform, false);
        bubble.localPosition = new Vector3(0f, HeadHeight, 0f);
        bubbleRenderer = bubble.gameObject.AddComponent<SpriteRenderer>();
        bubbleRenderer.sprite = BubbleSprite();
        bubbleRenderer.sortingOrder = 30; // 사람·차·조명 위
        bubbleRenderer.enabled = false;

        GameObject icon = new GameObject("Icon");
        icon.transform.SetParent(bubble, false);
        icon.transform.localPosition = new Vector3(0f, 0.08f, 0f); // 꼬리를 뺀 몸통 가운데
        bubbleIcon = icon.AddComponent<SpriteRenderer>();
        bubbleIcon.sortingOrder = 31;
        bubbleIcon.enabled = false;
        if (Drink != null && Drink.icon != null)
        {
            bubbleIcon.sprite = Drink.icon;
            FitInside(icon.transform, Drink.icon, IconSize);
        }
        bubble.localScale = Vector3.zero;
    }

    // 그림이 size 칸에 맞도록 배율을 정한다 (부모 배율 안에서)
    private static void FitInside(Transform t, Sprite sprite, float size)
    {
        float longest = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
        float s = longest > 0.0001f ? size / longest : 1f;
        t.localScale = new Vector3(s, s, 1f);
    }

    // 말풍선: 20x18 픽셀 (몸통 20x14 + 아래 가운데 꼬리 4줄). 흰 몸통, 어두운 외곽선 (캐릭터 그림 규칙: 순수 흰색·검정을 쓰지 않는다)
    private static Sprite BubbleSprite()
    {
        if (bubbleSprite != null) return bubbleSprite;
        const int W = 20, H = 18, Body = 14;
        Color32 clear = new Color32(0, 0, 0, 0), line = new Color32(46, 40, 44, 255), fill = new Color32(236, 232, 222, 255), shade = new Color32(206, 200, 190, 255);
        Color32[] px = new Color32[W * H];
        for (int i = 0; i < px.Length; i++) px[i] = clear;
        // 몸통 (y는 아래에서 위로: 꼬리 4줄 위에 몸통)
        for (int y = 0; y < Body; y++)
        {
            for (int x = 0; x < W; x++)
            {
                bool corner = (x == 0 || x == W - 1) && (y == 0 || y == Body - 1);
                if (corner) continue;
                bool edge = x == 0 || x == W - 1 || y == 0 || y == Body - 1
                    || ((x == 1 || x == W - 2) && (y == 1 || y == Body - 2));
                Color32 c = edge ? line : (y == 1 || x == W - 2 ? shade : fill); // 아래·오른쪽 한 줄은 살짝 어둡게 (빛은 왼쪽 위)
                px[(y + 4) * W + x] = c;
            }
        }
        // 꼬리: 몸통 아래 가운데에서 아래로 좁아진다 (줄 3: 4칸, 줄 2: 2칸, 줄 1: 외곽선 1칸)
        int cx = W / 2;
        for (int x = cx - 2; x <= cx + 1; x++) px[3 * W + x] = (x == cx - 2 || x == cx + 1) ? line : fill;
        for (int x = cx - 1; x <= cx; x++) px[2 * W + x] = line;
        px[1 * W + cx - 1] = line;
        // 꼬리가 붙는 자리는 몸통 아래 외곽선을 열어 하나로 이어 보이게
        px[4 * W + cx - 1] = fill;
        px[4 * W + cx] = fill;

        Texture2D tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply();
        // 피벗은 몸통 가운데보다 조금 아래 (꼬리 끝이 머리 쪽을 가리키게)
        bubbleSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.35f), PixelsPerUnit, 0, SpriteMeshType.FullRect);
        return bubbleSprite;
    }
}
