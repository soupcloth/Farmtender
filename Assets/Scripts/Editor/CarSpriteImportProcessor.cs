using UnityEditor;
using UnityEngine;

/// <summary>
/// 차 그림(Assets/Sprites/Cars)을 가져올 때 픽셀 아트로 보이게 맞춘다.
/// 3D로 렌더한 그림은 가장자리에 반투명 픽셀이 남아 흐릿해 보이므로, 반쯤 넘게 보이는 픽셀은 불투명하게,
/// 나머지는 완전히 투명하게 바꾼다. 원본 PNG 파일은 건드리지 않고 Unity 안의 텍스처만 바뀐다.
/// </summary>
public class CarSpriteImportProcessor : AssetPostprocessor
{
    private const string CarFolder = "Assets/Sprites/Cars/";
    private const int PixelsPerUnit = 16; // 캐릭터와 같은 픽셀 밀도
    private const byte AlphaCutoff = 128; // 이 값 이상이면 불투명, 미만이면 투명
    // 피벗: 차 바닥 한가운데. 그림은 차 전체(지붕 포함)를 가운데에 두고 렌더되어서, 바닥 중심은 그림 가운데보다
    // 약 10픽셀 아래에 있다 (80x80 그림 64장의 외곽을 재어 구한 값). 이 자리가 차의 위치·충돌 상자 중심과 겹친다.
    // 픽셀 경계에 오도록 정수 픽셀(아래에서 30픽셀)로 둔다 (RoadCarSprite.groundCenterY와 같은 값)
    internal static readonly Vector2 Pivot = new Vector2(0.5f, 30f / 80f);

    // 처리 방식을 바꾸면 이 번호를 올린다 (Unity가 차 그림을 다시 가져온다)
    public override uint GetVersion() => 4;

    private bool IsCarSprite => assetPath.Replace("\\", "/").StartsWith(CarFolder);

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

        TextureImporterSettings settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Custom;
        settings.spritePivot = Pivot;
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
