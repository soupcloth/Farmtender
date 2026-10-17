using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 차 그림(Assets/Sprites/Cars/모델이름/car_NN.png)을 가져올 때 픽셀 아트로 보이게 맞춘다.
/// 3D로 렌더한 그림은 가장자리에 반투명 픽셀이 남아 흐릿해 보이므로, 반쯤 넘게 보이는 픽셀은 불투명하게,
/// 나머지는 완전히 투명하게 바꾼다. 원본 PNG 파일은 건드리지 않고 Unity 안의 텍스처만 바뀐다.
/// 피벗은 차 바닥 중심이다. 같은 폴더에 렌더할 때 함께 내보낸 car_positions.json이 있으면 그 값을, 없으면 기본값을 쓴다.
/// </summary>
public class CarSpriteImportProcessor : AssetPostprocessor
{
    public const string CarFolder = "Assets/Sprites/Cars/";
    public const string PositionsFileName = "car_positions.json";
    private const int PixelsPerUnit = 16; // 캐릭터와 같은 픽셀 밀도
    private const byte AlphaCutoff = 128; // 이 값 이상이면 불투명, 미만이면 투명
    // json이 없을 때의 차 바닥 중심 (80x80 그림을 재어 구한 값, 왼쪽 아래 기준 픽셀)
    private static readonly Vector2 DefaultGroundCenter = new Vector2(40f, 30f);

    // 처리 방식을 바꾸면 이 번호를 올린다 (Unity가 차 그림을 다시 가져온다)
    public override uint GetVersion() => 6;

    private bool IsCarSprite => assetPath.Replace("\\", "/").StartsWith(CarFolder) && assetPath.EndsWith(".png");

    // ── car_positions.json (Blender 렌더 스크립트가 내보낸 프레임별 위치) ──

    [System.Serializable]
    public class CarPoint
    {
        public float bottom_left_x; // 그림 왼쪽 아래 기준 픽셀 (y는 위로)
        public float bottom_left_y;
        public bool visible;
    }

    [System.Serializable]
    public class CarFrame
    {
        public string file;
        public float angle_degrees;
        public CarPoint ground_center;
        public CarPoint left_indicator;
        public CarPoint right_indicator;
        public CarPoint front_bumper_center;
        public CarPoint left_headlight;  // 없어도 된다 (없으면 깜빡이 자리를 쓴다)
        public CarPoint right_headlight;
    }

    [System.Serializable]
    public class CarPositions
    {
        public int[] image_size;
        public int frame_count;
        public CarFrame[] frames;
    }

    /// <summary>모델 폴더의 car_positions.json을 읽는다. 없거나 읽을 수 없으면 null.</summary>
    public static CarPositions LoadPositions(string modelFolder)
    {
        string path = modelFolder.TrimEnd('/') + "/" + PositionsFileName;
        if (!File.Exists(path)) return null;
        try
        {
            CarPositions positions = JsonUtility.FromJson<CarPositions>(File.ReadAllText(path));
            return positions != null && positions.frames != null && positions.frames.Length > 0 ? positions : null;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[CarSpriteImportProcessor] {path}을 읽지 못했습니다: {e.Message}");
            return null;
        }
    }

    /// <summary>
    /// 차 바닥 중심 (그림 왼쪽 아래 기준 픽셀). 픽셀 경계에 오도록 정수로 반올림한다
    /// (피벗이 반 픽셀 어긋나면 그림 전체가 픽셀 격자에서 어긋나 흐려진다).
    /// </summary>
    public static Vector2 GroundCenterPixels(CarPositions positions)
    {
        CarPoint ground = positions != null ? positions.frames[0].ground_center : null;
        if (ground == null) return DefaultGroundCenter;
        return new Vector2(Mathf.Round(ground.bottom_left_x), Mathf.Round(ground.bottom_left_y));
    }

    private void OnPreprocessTexture()
    {
        if (!IsCarSprite) return;

        TextureImporter importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = PixelsPerUnit;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = false; // 투명 픽셀 색을 번지게 채우지 않는다 (가장자리가 흐려진다)

        // 피벗: 차 바닥 중심. 이 자리가 차의 위치·충돌 상자 중심과 겹친다
        CarPositions positions = LoadPositions(Path.GetDirectoryName(assetPath).Replace("\\", "/"));
        Vector2 size = positions != null && positions.image_size != null && positions.image_size.Length >= 2
            ? new Vector2(positions.image_size[0], positions.image_size[1]) : new Vector2(80f, 80f);
        Vector2 ground = GroundCenterPixels(positions);

        TextureImporterSettings settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Custom;
        settings.spritePivot = new Vector2(ground.x / size.x, ground.y / size.y);
        importer.SetTextureSettings(settings);
    }

    private void OnPostprocessTexture(Texture2D texture)
    {
        if (!IsCarSprite) return;

        Color32[] pixels = texture.GetPixels32();
        for (int i = 0; i < pixels.Length; i++)
            pixels[i].a = pixels[i].a >= AlphaCutoff ? (byte)255 : (byte)0;
        texture.SetPixels32(pixels);
        texture.Apply(false);
    }
}
