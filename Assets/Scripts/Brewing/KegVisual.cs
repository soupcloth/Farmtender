using UnityEngine;

/// <summary>
/// 술통 그림을 코드로 만든다 (스프라이트 에셋 없이 사각형 조각을 조합).
///  - 위에서 본 모양: 지하 양조장의 컨베이어 벨트 위를 지나갈 때
///  - 앞에서 본 모양: 펍 벽 벨트와 바 선반에 놓일 때
/// 가운데 띠의 색이 술 종류를 나타낸다.
/// </summary>
public static class KegVisual
{
    public const float TopSize = 0.9f;      // 위에서 본 술통 한 변
    public const float FrontWidth = 1.0f;   // 앞에서 본 술통 폭
    public const float FrontHeight = 1.2f;  // 앞에서 본 술통 높이

    private static readonly Color WoodColor = new Color(0.52f, 0.33f, 0.17f);
    private static readonly Color WoodDark = new Color(0.36f, 0.22f, 0.11f);
    private static readonly Color HoopColor = new Color(0.30f, 0.31f, 0.34f);

    private static Sprite pixelSprite;

    /// <summary>1x1 유닛 흰색 스프라이트 (모든 조각이 공유).</summary>
    public static Sprite Pixel
    {
        get
        {
            if (pixelSprite == null)
            {
                Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                tex.filterMode = FilterMode.Point;
                pixelSprite = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            }
            return pixelSprite;
        }
    }

    /// <summary>술통 하나를 만든다. frontView가 true면 앞에서 본 모양, false면 위에서 본 모양.</summary>
    public static GameObject Create(Transform parent, bool frontView, BrewRecipe recipe, int sortingOrder)
    {
        GameObject root = new GameObject(frontView ? "Keg_Front" : "Keg_Top");
        if (parent != null) root.transform.SetParent(parent, true);

        Color label = recipe != null ? BrewRecipe.GetCategoryColor(recipe.category) : Color.white;

        if (frontView)
        {
            AddPiece(root.transform, "Body", Vector2.zero, new Vector2(FrontWidth, FrontHeight), WoodColor, 0);
            AddPiece(root.transform, "Shade", new Vector2(FrontWidth * 0.36f, 0f), new Vector2(FrontWidth * 0.28f, FrontHeight), WoodDark, 1);
            AddPiece(root.transform, "Hoop_Top", new Vector2(0f, FrontHeight * 0.36f), new Vector2(FrontWidth + 0.06f, 0.1f), HoopColor, 2);
            AddPiece(root.transform, "Hoop_Bottom", new Vector2(0f, -FrontHeight * 0.36f), new Vector2(FrontWidth + 0.06f, 0.1f), HoopColor, 2);
            AddPiece(root.transform, "Label", Vector2.zero, new Vector2(FrontWidth * 0.62f, FrontHeight * 0.3f), label, 2);
        }
        else
        {
            AddPiece(root.transform, "Body", Vector2.zero, new Vector2(TopSize, TopSize), HoopColor, 0);
            AddPiece(root.transform, "Lid", Vector2.zero, new Vector2(TopSize - 0.16f, TopSize - 0.16f), WoodColor, 1);
            AddPiece(root.transform, "Plank", Vector2.zero, new Vector2(0.06f, TopSize - 0.16f), WoodDark, 2);
            AddPiece(root.transform, "Label", Vector2.zero, new Vector2(0.34f, 0.34f), label, 2);
        }

        SetOrder(root, sortingOrder);
        return root;
    }

    /// <summary>술통의 그리는 순서를 바꾼다 (예: 육교 위를 지날 때는 육교보다 앞에).</summary>
    public static void SetOrder(GameObject keg, int sortingOrder)
    {
        if (keg == null) return;
        foreach (KegPiece piece in keg.GetComponentsInChildren<KegPiece>(true))
            piece.Renderer.sortingOrder = sortingOrder + piece.orderOffset;
    }

    /// <summary>술통 전체의 투명도를 바꾼다 (승강기로 사라질 때).</summary>
    public static void SetAlpha(GameObject keg, float alpha)
    {
        if (keg == null) return;
        foreach (KegPiece piece in keg.GetComponentsInChildren<KegPiece>(true))
        {
            Color c = piece.Renderer.color;
            piece.Renderer.color = new Color(c.r, c.g, c.b, alpha);
        }
    }

    /// <summary>색 있는 사각형 조각 하나 (기계 팔 같은 다른 연출도 쓴다).</summary>
    public static Transform AddPiece(Transform parent, string name, Vector2 localPos, Vector2 size, Color color, int orderOffset)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = new Vector3(localPos.x, localPos.y, 0f);
        obj.transform.localScale = new Vector3(size.x, size.y, 1f);

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = Pixel;
        sr.color = color;

        KegPiece piece = obj.AddComponent<KegPiece>();
        piece.orderOffset = orderOffset;
        return obj.transform;
    }
}
