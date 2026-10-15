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

    // 처리 방식을 바꾸면 이 번호를 올린다 (Unity가 차 그림을 다시 가져온다)
    public override uint GetVersion() => 1;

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
