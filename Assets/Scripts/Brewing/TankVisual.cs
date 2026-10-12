using UnityEngine;

/// <summary>
/// 옮겨지는 발효통의 그림을 코드로 만든다 (스프라이트 에셋 없이 사각형 조각을 조합).
///  - 위에서 본 모양: 지하 양조장의 컨베이어 벨트 위를 지나갈 때. 바닥에 놓인 발효통과 같은 크기와 색이다.
///  - 앞에서 본 모양: 펍 벽 벨트와 바 선반에 놓일 때.
/// 가운데 띠의 색이 담긴 술의 종류를 나타낸다 (비어 있으면 회색).
/// </summary>
public static class TankVisual
{
    // 위에서 본 크기 (씬 설정 도구의 발효통 크기와 같다: 폭 1.9, 길이 2.5)
    public const float TopWidth = 1.9f;
    public const float TopLength = 2.5f;

    // 앞에서 본 크기 (펍)
    public const float FrontWidth = 1.4f;
    public const float FrontHeight = 1.4f;

    private static readonly Color Copper = new Color(0.72f, 0.45f, 0.22f);
    private static readonly Color CopperDark = new Color(0.50f, 0.30f, 0.14f);
    private static readonly Color CopperLight = new Color(0.93f, 0.70f, 0.45f);
    private static readonly Color Metal = new Color(0.20f, 0.20f, 0.22f);
    private static readonly Color EmptyLabel = new Color(0.45f, 0.45f, 0.48f);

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

    /// <summary>발효통 그림 하나를 만든다. frontView가 true면 앞에서 본 모양, false면 위에서 본 모양.</summary>
    public static GameObject Create(Transform parent, bool frontView, BrewRecipe recipe, int sortingOrder)
    {
        GameObject root = new GameObject(frontView ? "Tank_Front" : "Tank_Top");
        if (parent != null) root.transform.SetParent(parent, true);

        Color label = recipe != null ? BrewRecipe.GetCategoryColor(recipe.category) : EmptyLabel;

        if (frontView)
        {
            float w = FrontWidth;
            float h = FrontHeight;
            AddPiece(root.transform, "Leg_Left", new Vector2(-w * 0.32f, -h * 0.5f + 0.06f), new Vector2(0.14f, 0.12f), Metal, 0);
            AddPiece(root.transform, "Leg_Right", new Vector2(w * 0.32f, -h * 0.5f + 0.06f), new Vector2(0.14f, 0.12f), Metal, 0);
            AddPiece(root.transform, "Body", new Vector2(0f, 0.04f), new Vector2(w, h - 0.12f), Copper, 0);
            AddPiece(root.transform, "Shade", new Vector2(w * 0.36f, 0.04f), new Vector2(w * 0.28f, h - 0.12f), CopperDark, 1);
            AddPiece(root.transform, "Highlight", new Vector2(-w * 0.30f, 0.04f), new Vector2(0.1f, h * 0.6f), CopperLight, 1);
            AddPiece(root.transform, "Band_Top", new Vector2(0f, h * 0.36f), new Vector2(w + 0.06f, 0.1f), CopperDark, 2);
            AddPiece(root.transform, "Band_Bottom", new Vector2(0f, -h * 0.26f), new Vector2(w + 0.06f, 0.1f), CopperDark, 2);
            AddPiece(root.transform, "Label", new Vector2(0f, 0.06f), new Vector2(w * 0.5f, h * 0.26f), label, 2);
            AddPiece(root.transform, "Valve", new Vector2(0f, -h * 0.38f), new Vector2(0.2f, 0.14f), Metal, 3);
        }
        else
        {
            float w = TopWidth;
            float l = TopLength;
            AddPiece(root.transform, "Body", Vector2.zero, new Vector2(w, l), Copper, 0);
            AddPiece(root.transform, "Band", new Vector2(0f, l * 0.4f), new Vector2(w, l * 0.2f), CopperDark, 1);
            AddPiece(root.transform, "Highlight", new Vector2(-w * 0.3f, 0f), new Vector2(w * 0.12f, l * 0.7f), CopperLight, 1);
            AddPiece(root.transform, "Label", Vector2.zero, new Vector2(w * 0.4f, w * 0.4f), label, 1);
            AddPiece(root.transform, "Valve", new Vector2(0f, -l * 0.35f), new Vector2(0.4f, 0.4f), Metal, 2);
        }

        SetOrder(root, sortingOrder);
        return root;
    }

    /// <summary>그리는 순서를 바꾼다 (예: 육교 위를 지날 때는 육교보다 앞에).</summary>
    public static void SetOrder(GameObject visual, int sortingOrder)
    {
        if (visual == null) return;
        foreach (TankPiece piece in visual.GetComponentsInChildren<TankPiece>(true))
            piece.Renderer.sortingOrder = sortingOrder + piece.orderOffset;
    }

    /// <summary>전체 투명도를 바꾼다 (승강기로 사라지거나 나타날 때).</summary>
    public static void SetAlpha(GameObject visual, float alpha)
    {
        if (visual == null) return;
        foreach (TankPiece piece in visual.GetComponentsInChildren<TankPiece>(true))
        {
            Color c = piece.Renderer.color;
            piece.Renderer.color = new Color(c.r, c.g, c.b, alpha);
        }
    }

    /// <summary>색 있는 사각형 조각 하나 (기계 팔도 이걸로 만든다).</summary>
    public static Transform AddPiece(Transform parent, string name, Vector2 localPos, Vector2 size, Color color, int orderOffset)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = new Vector3(localPos.x, localPos.y, 0f);
        obj.transform.localScale = new Vector3(size.x, size.y, 1f);

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = Pixel;
        sr.color = color;

        TankPiece piece = obj.AddComponent<TankPiece>();
        piece.orderOffset = orderOffset;
        return obj.transform;
    }
}
