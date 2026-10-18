using UnityEngine;

/// <summary>
/// 자리에 앉은 손님이 원하는 술을 보여 준다 (사용자가 정한 방식).
/// 앉고 조금 뒤 머리 위에 말풍선(원하는 술 아이콘)이 톡 튀어나와, 술을 받을 때까지 계속 떠 있다.
/// 그동안 손님 앞 바 위 놓는 자리는 노란 빈 네모로만 보인다 (술 그림은 없다).
/// 술을 받으면 말풍선이 들어가고 노란 네모도 사라지며, 그 자리에 손님이 마시는 술만 놓인다. 손님이 일어나면(이 컴포넌트가 사라지면) 모두 지운다.
/// 말풍선 그림은 코드로 만든다 (16 PPU 픽셀, 꼬리가 아래로 달린 둥근 네모).
/// </summary>
public class DrinkOrderDisplay : MonoBehaviour
{
    private const float PixelsPerUnit = 16f;
    private const float BubbleDelay = 2.5f;   // 앉고 나서 말풍선이 뜨기까지
    private const float PopTime = 0.15f;      // 튀어나오고 들어가는 시간
    private const float HeadHeight = 1.9f;    // 발밑에서 말풍선 꼬리 끝까지 (캐릭터 키 약 1.75칸 바로 위)
    private const float IconSize = 0.8f;      // 말풍선 안 아이콘 크기 (칸)
    private const float ServedIconSize = 0.5f; // 바 위에 놓인 술 크기 (칸)
    private static readonly Color WaitingSpotColor = new Color(0.95f, 0.8f, 0.3f, 0.95f); // 노란 빈 네모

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
    private SpriteRenderer spotRenderer;   // 놓는 자리 네모
    private Color spotColor;               // 원래 색 (손님이 일어나면 되돌린다)
    private Transform bubble;
    private SpriteRenderer bubbleRenderer, bubbleIcon;
    private GameObject servedDrink;        // 바 위에 놓인 술
    private float timer, hideTimer = -1f;

    /// <summary>원하는 술과 놓는 자리(없으면 null)를 정한다. 놓는 자리는 노란 빈 네모가 된다.</summary>
    public void Init(ItemData drink, GameObject serveSpot)
    {
        Drink = drink;
        spotRenderer = serveSpot != null ? serveSpot.GetComponent<SpriteRenderer>() : null;
        if (spotRenderer != null)
        {
            spotColor = spotRenderer.color;
            spotRenderer.color = WaitingSpotColor;
        }
        CreateBubble();
    }

    /// <summary>술을 받았다: 말풍선을 거두고 노란 네모를 지우고 그 자리에 술을 놓는다. drinkSeconds 동안 마신다.</summary>
    public void MarkServed(float drinkSeconds)
    {
        Served = true;
        drinkLeft = drinkSeconds;
        hideTimer = 0f; // 말풍선이 들어간다
        if (spotRenderer != null)
        {
            spotRenderer.enabled = false;
            if (Drink != null && Drink.icon != null)
            {
                servedDrink = new GameObject("ServedDrink");
                // 놓는 자리와 같은 자리에 (자리의 배율과 상관없이 월드 크기로 맞춘다)
                servedDrink.transform.SetParent(spotRenderer.transform.parent, false);
                servedDrink.transform.position = spotRenderer.transform.position;
                SpriteRenderer sr = servedDrink.AddComponent<SpriteRenderer>();
                sr.sprite = Drink.icon;
                sr.sortingOrder = spotRenderer.sortingOrder + 1;
                FitInside(servedDrink.transform, Drink.icon, ServedIconSize);
            }
        }
    }

    private void Update()
    {
        if (Served) drinkLeft -= Time.deltaTime;
        else
        {
            timer += Time.deltaTime;
            if (timer >= BubbleDelay) Waited += Time.deltaTime;
        }
        if (bubble == null) return;

        // 말풍선 크기: 앉고 BubbleDelay 뒤 톡 튀어나와 받을 때까지 떠 있고, 받으면 들어간다
        float scale;
        if (hideTimer >= 0f)
        {
            hideTimer += Time.deltaTime;
            scale = Mathf.Clamp01(1f - hideTimer / PopTime);
            if (scale <= 0f) { Destroy(bubble.gameObject); bubble = null; return; }
        }
        else
        {
            float t = timer - BubbleDelay;
            if (t < 0f) scale = 0f;
            else if (t < PopTime) scale = Mathf.SmoothStep(0f, 1f, t / PopTime) * 1.1f;
            else if (t < PopTime * 2f) scale = Mathf.Lerp(1.1f, 1f, (t - PopTime) / PopTime);
            else scale = 1f;
        }
        bool visible = scale > 0.001f;
        if (bubbleRenderer.enabled != visible) { bubbleRenderer.enabled = visible; bubbleIcon.enabled = visible; }
        bubble.localScale = new Vector3(scale, scale, 1f);
    }

    private void OnDestroy()
    {
        if (spotRenderer != null)
        {
            spotRenderer.color = spotColor;
            spotRenderer.enabled = true;
        }
        if (servedDrink != null) Destroy(servedDrink);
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
        icon.transform.localPosition = new Vector3(0f, BubbleBodyCenter, 0f); // 몸통 가운데 (피벗은 꼬리 끝)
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

    // 말풍선: 26x26 픽셀 (몸통 26x22 + 아래 가운데 꼬리 4줄). 흰 몸통, 어두운 외곽선 (캐릭터 그림 규칙: 순수 흰색·검정을 쓰지 않는다)
    private const int BubbleW = 26, BubbleBody = 22, BubbleTail = 4;
    // 꼬리 끝(피벗)에서 몸통 가운데까지 (칸)
    private const float BubbleBodyCenter = (BubbleTail + BubbleBody * 0.5f) / PixelsPerUnit;
    private static Sprite BubbleSprite()
    {
        if (bubbleSprite != null) return bubbleSprite;
        const int W = BubbleW, H = BubbleBody + BubbleTail, Body = BubbleBody;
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
        // 피벗은 꼬리 끝 (아래 가운데): 머리 바로 위에 두면 꼬리가 머리를 가리키고, 튀어나올 때 꼬리에서부터 커진다
        bubbleSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0f), PixelsPerUnit, 0, SpriteMeshType.FullRect);
        return bubbleSprite;
    }
}
