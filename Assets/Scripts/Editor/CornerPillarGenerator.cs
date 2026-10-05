using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 메뉴 'Tools > Generate Corner Pillars': 방 바닥의 네 모서리에 기둥 박스 4개를 자동으로 세운다 (그레이박싱용).
///
/// 핵심: 기둥은 천장이 아니라 "캐릭터가 밟을 수 있는 진짜 바닥 모서리"에 선다.
///  - 입력한 바닥 중심/너비/높이로 네 모서리(좌하, 우하, 좌상, 우상)를 계산한다.
///  - 기둥 스프라이트의 피벗을 맨 아래(Bottom Center)로 만들어서, 오브젝트 위치 = 기둥 밑동 = 바닥 모서리가 된다.
///  - 기둥은 위쪽(+Y)으로 'Wall Height'만큼 솟는다 (Scale Y = Wall Height, Scale X = Pillar Width).
///  - 모든 기둥의 Order in Layer를 높게(기본 10) 잡아 벽 이음새를 확실히 가린다.
///
/// 이미 만들어 둔 'CornerPillars' 오브젝트가 있으면 지우고 다시 만든다(값을 바꿔 여러 번 눌러도 안전).
/// 기존 펍/양조장 생성 코드(TestSceneSetupTool)와는 독립적으로 동작한다.
/// </summary>
public class CornerPillarGenerator : EditorWindow
{
    private const string RootName = "CornerPillars";
    private const string SpritePath = "Assets/Sprites/Generated/Square_BottomPivot.png";

    // 기본값은 펍 실내 바닥(월드 (100,100) 중심, 32x24)과 북쪽 벽 높이(5)
    [SerializeField] private Vector2 floorCenter = new Vector2(100f, 100f);
    [SerializeField] private float floorWidth = 32f;
    [SerializeField] private float floorHeight = 24f;
    [SerializeField] private float wallHeight = 5f;

    [SerializeField] private float pillarWidth = 1.2f;
    [SerializeField] private int orderInLayer = 10;
    [SerializeField] private Color pillarColor = new Color(0.34f, 0.21f, 0.12f);
    [SerializeField] private bool addFootCollider = true;
    [SerializeField] private float footColliderDepth = 0.8f;

    [MenuItem("Tools/Generate Corner Pillars")]
    public static void Open()
    {
        GetWindow<CornerPillarGenerator>("Corner Pillars");
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Floor (캐릭터가 밟을 수 있는 바닥)", EditorStyles.boldLabel);
        floorCenter = EditorGUILayout.Vector2Field("Center Position", floorCenter);
        floorWidth = EditorGUILayout.FloatField("Width", floorWidth);
        floorHeight = EditorGUILayout.FloatField("Height", floorHeight);
        wallHeight = EditorGUILayout.FloatField("North Wall Height", wallHeight);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Pillar", EditorStyles.boldLabel);
        pillarWidth = EditorGUILayout.FloatField("Pillar Width", pillarWidth);
        orderInLayer = EditorGUILayout.IntField("Order in Layer", orderInLayer);
        pillarColor = EditorGUILayout.ColorField("Color", pillarColor);
        addFootCollider = EditorGUILayout.Toggle("Add Foot Collider", addFootCollider);
        using (new EditorGUI.DisabledScope(!addFootCollider))
            footColliderDepth = EditorGUILayout.FloatField("Foot Collider Depth", footColliderDepth);

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(
            "기둥은 바닥 모서리 좌표에 밑동(피벗)을 맞춰 세워지고, 위로 North Wall Height만큼 솟습니다.\n" +
            "기둥 폭의 절반은 바닥 안쪽, 절반은 바깥쪽에 걸칩니다. 'Add Foot Collider'를 켜면 밑동 쪽에만 충돌이 생겨 " +
            "머리가 걸리지 않습니다.", MessageType.Info);

        bool valid = floorWidth > 0f && floorHeight > 0f && wallHeight > 0f && pillarWidth > 0f;
        if (!valid)
            EditorGUILayout.HelpBox("Width, Height, North Wall Height, Pillar Width는 0보다 커야 합니다.", MessageType.Warning);

        using (new EditorGUI.DisabledScope(!valid))
        {
            if (GUILayout.Button("Generate Pillars", GUILayout.Height(32)))
                GeneratePillars();
        }
    }

    private void GeneratePillars()
    {
        Sprite sprite = GetOrCreateBottomPivotSprite();
        if (sprite == null)
        {
            Debug.LogError("[CornerPillarGenerator] 기둥 스프라이트를 만들지 못했습니다.");
            return;
        }

        // 이미 만든 기둥이 있으면 지우고 다시 만든다
        GameObject oldRoot = GameObject.Find(RootName);
        if (oldRoot != null) Undo.DestroyObjectImmediate(oldRoot);

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Generate Corner Pillars");

        // 진짜 바닥의 네 모서리
        float halfW = floorWidth * 0.5f;
        float halfH = floorHeight * 0.5f;
        (string name, Vector2 position)[] corners =
        {
            ("BottomLeft",  floorCenter + new Vector2(-halfW, -halfH)),
            ("BottomRight", floorCenter + new Vector2( halfW, -halfH)),
            ("TopLeft",     floorCenter + new Vector2(-halfW,  halfH)),
            ("TopRight",    floorCenter + new Vector2( halfW,  halfH)),
        };

        // 스프라이트 크기가 1유닛이 아닐 수 있으니 실제 크기로 나눠서 원하는 월드 크기를 맞춘다
        Vector2 spriteSize = sprite.bounds.size;
        Vector3 scale = new Vector3(pillarWidth / spriteSize.x, wallHeight / spriteSize.y, 1f);

        foreach ((string name, Vector2 position) corner in corners)
        {
            GameObject pillar = new GameObject("Pillar_" + corner.name);
            pillar.transform.SetParent(root.transform, false);
            // 피벗이 맨 아래이므로 이 위치가 곧 기둥 밑동 = 바닥 모서리
            pillar.transform.position = new Vector3(corner.position.x, corner.position.y, 0f);
            pillar.transform.localScale = scale;

            SpriteRenderer sr = pillar.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = pillarColor;
            sr.sortingOrder = orderInLayer;

            if (addFootCollider)
            {
                // 충돌 상자는 스프라이트 로컬 좌표라서, 월드에서 footColliderDepth가 되도록 스케일로 나눈다.
                // 로컬 y는 밑동(0)에서 위로 늘어나므로, 밑동에서 depth만큼만 충돌시킨다.
                float worldDepth = Mathf.Clamp(footColliderDepth, 0.05f, wallHeight);
                float localDepth = worldDepth / scale.y;
                BoxCollider2D col = pillar.AddComponent<BoxCollider2D>();
                col.size = new Vector2(spriteSize.x, localDepth);
                col.offset = new Vector2(0f, localDepth * 0.5f);
            }
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = root;
        Debug.Log($"[CornerPillarGenerator] 바닥 모서리 4곳에 기둥을 만들었습니다 (폭 {pillarWidth}, 높이 {wallHeight}, Order {orderInLayer}).", root);
    }

    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// 피벗이 맨 아래(Bottom Center)인 흰색 정사각형 스프라이트를 만든다(이미 있으면 불러온다).
    /// 4x4 픽셀 / 4 PPU라서 원래 크기가 1x1 유닛이다.
    /// </summary>
    private static Sprite GetOrCreateBottomPivotSprite()
    {
        Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
        if (existing != null) return existing;

        const int Size = 4;
        string folder = System.IO.Path.GetDirectoryName(SpritePath).Replace('\\', '/');
        EnsureFolder(folder);

        Texture2D tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[Size * Size];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
        tex.SetPixels(pixels);
        tex.Apply();
        System.IO.File.WriteAllBytes(SpritePath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(SpritePath, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = AssetImporter.GetAtPath(SpritePath) as TextureImporter;
        if (importer == null) return null;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = Size;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;

        TextureImporterSettings settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
        importer.SetTextureSettings(settings);
        importer.spritePivot = new Vector2(0.5f, 0f);
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
    }

    private static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath)) return;

        string[] parts = folderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}
