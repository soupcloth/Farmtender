using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 사람 한 명(또는 한 체형)의 그림. 각 그림은 32x32 칸이 가로 5칸(대기, 걷기 1~4) x 세로 3줄(정면, 뒷모습, 옆-오른쪽)로 놓인 160x96 그림이다.
/// color가 있으면 색을 곱하지 않는 완성된 캐릭터 그림 한 장을 그대로 쓴다 (Tools/PixelArt/npcs.py로 만든다).
/// color가 없으면 예전 방식: 층(피부, 머리, 상의, 하의, 신발) 회색조 그림에 색을 곱해 칠한다. shape는 전체 실루엣(흰색)이다.
/// </summary>
[System.Serializable]
public class PersonArt
{
    public Texture2D skin, hair, top, bottom, shoes, shape;
    public Texture2D face;
    public Texture2D color; // 완성된 색 그림 (있으면 층 그림 대신 쓴다)
}

/// <summary>
/// 사람(행인, 펍 손님)의 모습: 층마다 SpriteRenderer를 두고 색을 칠한 뒤, 걷는 방향과 빠르기에 맞는 그림 칸을 고른다.
/// 옆모습은 오른쪽을 보는 그림만 있고 왼쪽은 flipX로 뒤집는다 (캐릭터 그림 규칙). 발밑이 오브젝트 위치다 (피벗 아래 가운데).
/// </summary>
public class PersonLook : MonoBehaviour
{
    private const int Frame = 32;            // 그림 한 칸 (픽셀)
    private const float PixelsPerUnit = 16f;
    private const float StepsPerTile = 2.6f; // 한 칸 걸을 때 넘기는 걷기 칸 수 (빠르게 걸으면 빨리 넘긴다)

    // 채도를 낮춘 색들 (캐릭터·바닥 그림의 톤). 바닥(잔디 초록, 아스팔트 회색)과 겹치지 않게 고른다
    private static readonly Color32[] SkinColors = { new Color32(236, 196, 160, 255), new Color32(214, 168, 128, 255), new Color32(178, 128, 92, 255), new Color32(132, 90, 64, 255), new Color32(242, 212, 182, 255) };
    private static readonly Color32[] HairColors = { new Color32(92, 62, 44, 255), new Color32(40, 36, 36, 255), new Color32(60, 40, 30, 255), new Color32(180, 140, 80, 255), new Color32(130, 70, 46, 255), new Color32(150, 146, 140, 255) };
    private static readonly Color32[] TopColors = { new Color32(168, 84, 70, 255), new Color32(196, 160, 82, 255), new Color32(120, 100, 150, 255), new Color32(90, 130, 150, 255), new Color32(196, 186, 164, 255), new Color32(150, 96, 120, 255), new Color32(84, 92, 120, 255), new Color32(184, 122, 80, 255) };
    private static readonly Color32[] BottomColors = { new Color32(62, 80, 112, 255), new Color32(78, 74, 70, 255), new Color32(110, 90, 70, 255), new Color32(52, 56, 70, 255), new Color32(150, 136, 110, 255) };
    private static readonly Color32[] ShoeColors = { new Color32(70, 52, 44, 255), new Color32(52, 50, 56, 255), new Color32(90, 66, 50, 255), new Color32(196, 192, 184, 255) };

    private static readonly Dictionary<Texture2D, Sprite[]> frameCache = new Dictionary<Texture2D, Sprite[]>();

    private readonly List<SpriteRenderer> layers = new List<SpriteRenderer>();
    private readonly List<Sprite[]> layerFrames = new List<Sprite[]>();
    private int row;        // 0 정면, 1 뒷모습, 2 옆
    private bool flip;
    private float phase;    // 걷기 칸 넘기기 (0 ~ 4)

    /// <summary>빛을 받는 덧칠(HeadlightReceiver)이 모양으로 쓰는 실루엣 (보이지 않게 투명하다).</summary>
    public SpriteRenderer ShapeRenderer { get; private set; }

    /// <summary>
    /// owner(발밑이 위치인 사람) 아래에 모습을 만든다. 그림이 없으면 null.
    /// 층들이 한 덩어리로 다른 것들과 앞뒤 정렬되도록 owner에 SortingGroup(정렬 sortingOrder)을 붙인다.
    /// </summary>
    public static PersonLook Create(Transform owner, PersonArt art, int sortingOrder)
    {
        if (art == null || (art.skin == null && art.color == null)) return null;
        if (owner.GetComponent<UnityEngine.Rendering.SortingGroup>() == null)
            owner.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder = sortingOrder;
        GameObject body = new GameObject("Body");
        body.transform.SetParent(owner, false);
        PersonLook look = body.AddComponent<PersonLook>();
        look.Init(art, sortingOrder);
        owner.gameObject.AddComponent<FootShadow>().Init(12, sortingOrder - 1); // 발밑 그림자 (그림보다 아래)
        return look;
    }

    /// <summary>그림과 정렬 순서를 받는다. 층 그림이면 색을 무작위로 골라 칠한다.</summary>
    public void Init(PersonArt art, int sortingOrder)
    {
        if (art.color != null)
        {
            AddLayer("Color", art.color, sortingOrder); // 색을 곱하지 않는다
            AddShape(art, sortingOrder);
            Apply(0);
            return;
        }
        Texture2D[] textures = { art.skin, art.hair, art.top, art.bottom, art.shoes };
        Color32[] colors = { Pick(SkinColors), Pick(HairColors), Pick(TopColors), Pick(BottomColors), Pick(ShoeColors) };
        for (int i = 0; i < textures.Length; i++)
        {
            if (textures[i] == null) continue;
            SpriteRenderer sr = AddLayer("Layer_" + i, textures[i], sortingOrder + i);
            sr.color = colors[i];
        }
        if (art.face != null)
            AddLayer("Face", art.face, sortingOrder + textures.Length); // 색을 곱하지 않는다 (흰 반짝임, 분홍 볼)
        AddShape(art, sortingOrder);
        Apply(0);
    }

    // 빛 받기용 실루엣 (보이지 않게 투명하다)
    private void AddShape(PersonArt art, int sortingOrder)
    {
        if (art.shape == null) return;
        ShapeRenderer = AddLayer("Shape", art.shape, sortingOrder + 10);
        ShapeRenderer.color = new Color(1f, 1f, 1f, 0f);
    }

    /// <summary>
    /// 걷는 방향(heading)과 빠르기(칸/초)에 맞춰 그림을 고른다. 서 있으면 대기 그림이고, 마지막으로 본 방향을 유지한다.
    /// </summary>
    public void SetMotion(Vector2 heading, float speed, float dt)
    {
        if (heading.sqrMagnitude > 0.0001f)
        {
            // 대각선에서 앞뒤 그림과 옆 그림이 자꾸 바뀌지 않게 여유를 둔다
            if (Mathf.Abs(heading.x) > Mathf.Abs(heading.y) * 1.15f) { row = 2; flip = heading.x < 0f; }
            else if (Mathf.Abs(heading.y) > Mathf.Abs(heading.x) * 1.15f) { row = heading.y > 0f ? 1 : 0; flip = false; }
        }

        int frame = 0;
        if (speed > 0.05f)
        {
            phase = (phase + speed * StepsPerTile * dt) % 4f;
            frame = 1 + Mathf.Min(3, (int)phase);
        }
        else
        {
            phase = 0f;
        }
        Apply(frame);
    }

    /// <summary>방향을 정해 서 있게 한다 (0 정면, 1 뒷모습, 2 옆). 예: 의자에 앉은 손님은 정면.</summary>
    public void Face(int faceRow, bool faceLeft = false)
    {
        row = Mathf.Clamp(faceRow, 0, 2);
        flip = row == 2 && faceLeft;
        phase = 0f;
        Apply(0);
    }

    private void Apply(int frame)
    {
        int index = row * 5 + frame;
        for (int i = 0; i < layers.Count; i++)
        {
            Sprite[] frames = layerFrames[i];
            if (frames == null || index >= frames.Length) continue;
            if (layers[i].sprite != frames[index]) layers[i].sprite = frames[index];
            layers[i].flipX = flip;
        }
    }

    private SpriteRenderer AddLayer(string name, Texture2D texture, int order)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(transform, false);
        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sortingOrder = order;
        layers.Add(sr);
        layerFrames.Add(FramesOf(texture));
        return sr;
    }

    // 그림 한 장을 칸마다 잘라 둔다 (같은 그림은 모든 사람이 함께 쓴다)
    private static Sprite[] FramesOf(Texture2D texture)
    {
        Sprite[] frames;
        if (frameCache.TryGetValue(texture, out frames) && frames != null && frames.Length > 0 && frames[0] != null) return frames;
        int columns = texture.width / Frame, rows = texture.height / Frame;
        frames = new Sprite[columns * rows];
        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < columns; c++)
            {
                // 그림의 맨 위 줄이 0번 줄 (텍스처 좌표는 아래에서 위로)
                Rect rect = new Rect(c * Frame, texture.height - (r + 1) * Frame, Frame, Frame);
                frames[r * columns + c] = Sprite.Create(texture, rect, new Vector2(0.5f, 0f), PixelsPerUnit, 0, SpriteMeshType.FullRect);
            }
        }
        frameCache[texture] = frames;
        return frames;
    }

    private static Color32 Pick(Color32[] colors) { return colors[Random.Range(0, colors.Length)]; }
}
