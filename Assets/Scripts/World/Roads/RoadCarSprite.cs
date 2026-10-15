using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 차 그림을 방향별 그림 중 하나로 골라 보여 준다 (차의 자식 오브젝트에 붙인다).
/// 차(부모)는 물리와 운전 계산 때문에 회전하지만, 그림은 비스듬히 위에서 본 모습이라 돌리면 어색하다.
/// 그래서 그림은 돌리지 않고, 차가 향하는 방향에 가장 가까운 한 장을 고른다.
/// 깜빡이 같은 작은 불(램프)도 이 그림 위에 붙여, 고른 그림 속 차의 모서리 자리에 놓는다.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class RoadCarSprite : MonoBehaviour
{
    [Tooltip("방향별 차 그림. 0번이 오른쪽(동쪽)을 보고, 번호가 늘수록 시계 반대 방향으로 같은 간격씩 돈다")]
    [SerializeField] private Sprite[] directionSprites;
    [Tooltip("그림 위치를 이 값의 픽셀 격자에 맞춘다 (그림의 Pixels Per Unit과 같게). 0이면 맞추지 않는다")]
    [SerializeField] private float pixelsPerUnit = 16f;

    // 그림 속 차의 모양 (픽셀). 차 바닥 한가운데가 차의 위치(충돌 상자 중심)에 오도록 그림을 놓는다.
    // 그림의 피벗이 어디에 있든(가져오기 설정이 아직 안 바뀌었어도) 바닥 중심을 기준으로 맞춘다.
    // 지금 값은 80x80 그림 64장의 외곽을 재어 맞춘 것이다: 위에서 내려다본 차는 길이 약 53 x 폭 약 26픽셀,
    // 카메라는 약 28도 내려다보고, 차 높이는 화면에서 약 18픽셀로 보인다.
    [Header("Picture Geometry (pixels)")]
    [Tooltip("위에서 내려다본 차 길이 (픽셀)")]
    [SerializeField] private float footprintLength = 52.9f;
    [Tooltip("위에서 내려다본 차 폭 (픽셀)")]
    [SerializeField] private float footprintWidth = 25.6f;
    [Tooltip("땅이 화면에서 줄어 보이는 비율 (카메라가 내려다보는 각도의 사인값)")]
    [SerializeField] private float groundScaleY = 0.473f;
    [Tooltip("차 지붕까지의 높이가 화면에서 보이는 길이 (픽셀)")]
    [SerializeField] private float bodyHeight = 18.4f;
    [Tooltip("그림 아래 끝에서 차 바닥 중심까지의 높이 (픽셀). 80x80 그림은 가운데(40)보다 약 10픽셀 아래")]
    [SerializeField] private float groundCenterY = 30f;

    // 렌더할 때 함께 내보낸 프레임별 자리 (car_positions.json, 씬을 만들 때 채운다).
    // 차 바닥 중심에서 본 픽셀 (x 오른쪽, y 위). 그림 장 수와 같으면 위의 모양 계산 대신 이 값을 쓴다
    [Header("Per-Frame Points (pixels from ground centre)")]
    [Tooltip("그림마다 왼쪽 깜빡이 자리")]
    [SerializeField] private Vector2[] leftIndicatorPoints;
    [Tooltip("그림마다 오른쪽 깜빡이 자리")]
    [SerializeField] private Vector2[] rightIndicatorPoints;
    [Tooltip("그림마다 앞 범퍼 가운데 자리")]
    [SerializeField] private Vector2[] frontBumperPoints;

    /// <summary>램프를 붙일 그림 속 자리. 프레임별 자리가 없으면 forward/left/height 비율로 계산한다</summary>
    public enum Anchor { None, LeftIndicator, RightIndicator, FrontBumper }

    private SpriteRenderer spriteRenderer;
    private float shownHeading; // 지금 보여 주는 그림의 방향 (도, 오른쪽 기준 시계 반대 방향)
    private int shownIndex = -1;  // 지금 보여 주는 그림 번호
    private Vector2 groundOffset; // 이 오브젝트(그림의 피벗)에서 차 바닥 중심까지 (칸)

    // 그림 위에 붙인 램프: 차 길이/폭/높이를 1로 본 자리 (앞 +, 왼쪽 +, 바닥 0 ~ 지붕 1)
    private struct Lamp
    {
        public SpriteRenderer renderer;
        public float forward, left, height;
        public bool alwaysVisible;
        public Anchor anchor;
        public Vector2 extraPixels; // 자리에서 더 옮기는 픽셀 (예: 경적 표시는 범퍼보다 위에)
    }
    private readonly List<Lamp> lamps = new List<Lamp>();

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        Apply();
    }

    // 물리 보간까지 끝난 회전을 보고 고른다
    private void LateUpdate()
    {
        Apply();
    }

    /// <summary>
    /// 램프(깜빡이, 경적 표시 등)를 그림 위에 붙인다. 자리는 차 크기를 1로 본 비율이다:
    /// forward는 앞(+0.5가 앞 범퍼), left는 왼쪽(+0.5가 왼쪽 옆면), height는 바닥 0 ~ 지붕 1.
    /// alwaysVisible이 아니면 차체에 가려지는 쪽에 있을 때 숨긴다.
    /// </summary>
    public void AttachLamp(SpriteRenderer lamp, float forward, float left, float height, bool alwaysVisible)
    {
        AttachLamp(lamp, Anchor.None, forward, left, height, alwaysVisible, Vector2.zero);
    }

    /// <summary>
    /// 램프를 그림 속 정해진 자리(anchor)에 붙인다. 그 자리의 프레임별 값이 없으면 forward/left/height 비율로 계산한다.
    /// extraPixels만큼 더 옮겨 놓는다.
    /// </summary>
    public void AttachLamp(SpriteRenderer lamp, Anchor anchor, float forward, float left, float height, bool alwaysVisible, Vector2 extraPixels)
    {
        if (lamp == null) return;
        lamp.transform.SetParent(transform, false);
        lamp.transform.localRotation = Quaternion.identity;
        lamps.Add(new Lamp { renderer = lamp, forward = forward, left = left, height = height, alwaysVisible = alwaysVisible,
            anchor = anchor, extraPixels = extraPixels });
        PlaceLamps();
    }

    private Vector2[] PointsFor(Anchor anchor)
    {
        switch (anchor)
        {
            case Anchor.LeftIndicator: return leftIndicatorPoints;
            case Anchor.RightIndicator: return rightIndicatorPoints;
            case Anchor.FrontBumper: return frontBumperPoints;
            default: return null;
        }
    }

    private void Apply()
    {
        Transform car = transform.parent;
        if (car == null) return;

        transform.rotation = Quaternion.identity; // 그림은 늘 똑바로 세워 둔다

        // 차의 앞은 transform.up이라 회전 0이 위(북쪽)를 본다. 오른쪽(동쪽) 기준 각도로 바꿔 가장 가까운 칸을 고른다
        float heading = car.eulerAngles.z + 90f;
        if (directionSprites != null && directionSprites.Length > 0)
        {
            int count = directionSprites.Length;
            float step = 360f / count;
            int index = Mathf.RoundToInt(heading / step);
            index = ((index % count) + count) % count;
            shownHeading = index * step; // 램프는 그림과 같은 방향 기준으로 놓는다
            shownIndex = index;

            Sprite sprite = directionSprites[index];
            if (sprite != null && spriteRenderer.sprite != sprite) spriteRenderer.sprite = sprite;
        }
        else
        {
            shownHeading = heading;
        }

        // 그림의 바닥 중심이 차의 위치에 오게 놓는다. 픽셀이 반 칸씩 어긋나 번져 보이지 않게
        // 그림 위치를 픽셀 격자에 맞춘다 (차 자체의 위치는 그대로)
        float ppu = pixelsPerUnit > 0f ? pixelsPerUnit : 16f;
        Sprite shown = spriteRenderer.sprite;
        Vector2 groundPixels = Vector2.zero;
        if (shown != null && directionSprites != null && directionSprites.Length > 0)
        {
            Vector2 ground = new Vector2(shown.rect.width * 0.5f, groundCenterY);
            groundPixels = new Vector2(Mathf.Round(ground.x - shown.pivot.x), Mathf.Round(ground.y - shown.pivot.y));
        }
        groundOffset = groundPixels / ppu;

        Vector3 position = car.position;
        if (pixelsPerUnit > 0f)
        {
            position.x = Mathf.Round(position.x * pixelsPerUnit) / pixelsPerUnit;
            position.y = Mathf.Round(position.y * pixelsPerUnit) / pixelsPerUnit;
        }
        position.x -= groundOffset.x;
        position.y -= groundOffset.y;
        transform.position = position;

        PlaceLamps();
    }

    // 램프마다 그림 속 자리를 계산해 놓는다. 그림은 위에서 비스듬히 본 모습이므로
    // 땅 위의 자리는 세로로 줄여(groundScaleY) 보이고, 높이는 그만큼 위로 올라가 보인다
    private void PlaceLamps()
    {
        if (lamps.Count == 0) return;

        float radians = shownHeading * Mathf.Deg2Rad;
        float cos = Mathf.Cos(radians), sin = Mathf.Sin(radians);
        float ppu = pixelsPerUnit > 0f ? pixelsPerUnit : 16f;

        foreach (Lamp lamp in lamps)
        {
            if (lamp.renderer == null) continue;

            float x, y;
            Vector2[] points = PointsFor(lamp.anchor);
            if (points != null && shownIndex >= 0 && directionSprites != null && points.Length == directionSprites.Length)
            {
                // 렌더할 때 기록한 자리
                x = points[shownIndex].x;
                y = points[shownIndex].y;
            }
            else
            {
                float u = lamp.forward * footprintLength;
                float v = lamp.left * footprintWidth;
                float groundX = u * cos - v * sin;
                float groundY = u * sin + v * cos;
                x = groundX;
                y = groundY * groundScaleY + lamp.height * bodyHeight;
            }
            x += lamp.extraPixels.x;
            y += lamp.extraPixels.y;

            // 화면 아래(카메라 쪽)를 향한 면에 있는 램프만 보인다
            bool frontFacesCamera = lamp.forward > 0f && sin < -0.05f;
            bool backFacesCamera = lamp.forward < 0f && sin > 0.05f;
            bool sideFacesCamera = (lamp.left > 0f && cos < -0.05f) || (lamp.left < 0f && cos > 0.05f);
            bool visible = lamp.alwaysVisible || frontFacesCamera || backFacesCamera || sideFacesCamera;

            // 픽셀 격자에 맞춘다
            lamp.renderer.transform.localPosition = new Vector3(Mathf.Round(x) / ppu + groundOffset.x, Mathf.Round(y) / ppu + groundOffset.y, 0f);
            lamp.renderer.enabled = visible;
        }
    }
}
