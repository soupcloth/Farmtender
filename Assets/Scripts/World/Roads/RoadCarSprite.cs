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
    [Tooltip("보여 줄 차 모델 (방향별 그림과 깜빡이 자리). 차 생성기가 만들 때 모델을 골라 SetModel로 바꾼다")]
    [SerializeField] private RoadCarModel model = new RoadCarModel();
    // 카메라는 픽셀 격자에 맞춰 움직이지 않으므로, 맞추면 달리는 차가 화면에서 1픽셀씩 끊겨 떨려 보인다
    [Tooltip("그림 위치를 이 값의 픽셀 격자에 맞춘다 (그림의 Pixels Per Unit과 같게). 0이면 맞추지 않는다 (기본, 떨림 방지)")]
    [SerializeField] private float pixelsPerUnit = 0f;
    [Tooltip("그림의 Pixels Per Unit (깜빡이 자리를 픽셀에서 칸으로 바꿀 때 쓴다)")]
    [SerializeField] private float spritePixelsPerUnit = 16f;

    // 그림 속 차의 모양 (픽셀). 모델에 그림마다의 깜빡이 자리가 없을 때만 쓴다. 차 바닥 한가운데가 차의 위치(충돌 상자 중심)에 오도록 그림을 놓는다.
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

    /// <summary>램프를 붙일 그림 속 자리. 프레임별 자리가 없으면 forward/left/height 비율로 계산한다</summary>
    public enum Anchor { None, LeftIndicator, RightIndicator, FrontBumper, LeftHeadlight, RightHeadlight }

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

    // 바닥에 깔리는 빛 (전조등): 그림의 앞 범퍼 자리에서 차가 향하는 쪽으로 뻗고, 바닥처럼 위아래로 눌려 보인다
    private struct GroundLight
    {
        public Transform projector; // 앞 범퍼 자리. 위아래로 눌러(groundScaleY) 바닥에 깔린 모양으로 만든다
        public Transform light;     // projector 안에서 차가 향하는 쪽으로 돈다
    }
    private readonly List<GroundLight> groundLights = new List<GroundLight>();
    private Vector2 beamOriginLocal;  // 전조등 빛이 시작하는 자리 (이 오브젝트 기준, 칸)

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
    /// <summary>보여 줄 차 모델을 바꾼다 (차를 만든 직후에 부른다)</summary>
    public void SetModel(RoadCarModel newModel)
    {
        if (newModel == null || !newModel.HasSprites) return;
        model = newModel;
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        Apply();
    }

    public string ModelName => model != null ? model.name : null;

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

    /// <summary>
    /// 바닥에 깔리는 빛(전조등)을 그림의 앞 범퍼 밑 바닥에 붙인다. light는 위쪽(+y)이 빛이 뻗는 방향인 빛 그림이다.
    /// </summary>
    public void AttachGroundLight(Transform light)
    {
        if (light == null) return;
        Transform projector = new GameObject(light.name + "_Ground").transform;
        projector.SetParent(transform, false);
        light.SetParent(projector, false);
        light.localPosition = Vector3.zero;
        groundLights.Add(new GroundLight { projector = projector, light = light });
        PlaceLamps();
    }

    private Vector2[] PointsFor(Anchor anchor)
    {
        if (model == null) return null;
        switch (anchor)
        {
            case Anchor.LeftIndicator: return model.leftIndicatorPoints;
            case Anchor.RightIndicator: return model.rightIndicatorPoints;
            case Anchor.FrontBumper: return model.frontBumperPoints;
            case Anchor.LeftHeadlight: return model.leftHeadlightPoints;
            case Anchor.RightHeadlight: return model.rightHeadlightPoints;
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
        if (model != null && model.HasSprites)
        {
            int count = model.directionSprites.Length;
            float step = 360f / count;
            int index = Mathf.RoundToInt(heading / step);
            index = ((index % count) + count) % count;
            shownHeading = index * step; // 램프는 그림과 같은 방향 기준으로 놓는다
            shownIndex = index;

            Sprite sprite = model.directionSprites[index];
            if (sprite != null && spriteRenderer.sprite != sprite) spriteRenderer.sprite = sprite;
        }
        else
        {
            shownHeading = heading;
        }

        // 그림의 바닥 중심이 차의 위치에 오게 놓는다. pixelsPerUnit을 주면 그림 위치를 픽셀 격자에 맞춘다
        // (차 자체의 위치는 그대로. 기본은 맞추지 않는다: 카메라가 격자를 따르지 않아 오히려 떨려 보인다)
        float ppu = spritePixelsPerUnit > 0f ? spritePixelsPerUnit : 16f;
        Sprite shown = spriteRenderer.sprite;
        Vector2 groundPixels = Vector2.zero;
        if (shown != null && model != null && model.HasSprites)
        {
            Vector2 ground = new Vector2(shown.rect.width * 0.5f, model.groundCenterY);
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
        if (lamps.Count == 0 && groundLights.Count == 0) return;

        float ppu = spritePixelsPerUnit > 0f ? spritePixelsPerUnit : 16f;
        float radians = shownHeading * Mathf.Deg2Rad;
        float sin = Mathf.Sin(radians), cos = Mathf.Cos(radians);

        foreach (Lamp lamp in lamps)
        {
            if (lamp.renderer == null) continue;
            Vector2 pixels = LampPixels(lamp.anchor, lamp.forward, lamp.left, lamp.height) + lamp.extraPixels;

            // 화면 아래(카메라 쪽)를 향한 면에 있는 램프만 보인다.
            // 전조등은 그림에서 앞 모서리 위쪽까지 그려져 보이므로, 차가 거의 뒤(화면 위쪽)를 볼 때만 숨긴다
            bool headlight = lamp.anchor == Anchor.LeftHeadlight || lamp.anchor == Anchor.RightHeadlight;
            if (headlight)
            {
                lamp.renderer.transform.localPosition = new Vector3(Mathf.Round(pixels.x) / ppu + groundOffset.x, Mathf.Round(pixels.y) / ppu + groundOffset.y, 0f);
                lamp.renderer.enabled = sin < 0.5f;
                continue;
            }
            bool frontFacesCamera = lamp.forward > 0f && sin < -0.05f;
            bool backFacesCamera = lamp.forward < 0f && sin > 0.05f;
            bool sideFacesCamera = (lamp.left > 0f && cos < -0.05f) || (lamp.left < 0f && cos > 0.05f);
            bool visible = lamp.alwaysVisible || frontFacesCamera || backFacesCamera || sideFacesCamera;

            // 픽셀 격자에 맞춘다
            lamp.renderer.transform.localPosition = new Vector3(Mathf.Round(pixels.x) / ppu + groundOffset.x, Mathf.Round(pixels.y) / ppu + groundOffset.y, 0f);
            lamp.renderer.enabled = visible;
        }

        // 바닥 빛: 앞 범퍼 바로 밑 바닥에서, 보이는 그림이 향하는 쪽으로 (그림이 64방향이면 빛도 그 64방향으로만 돈다)
        foreach (GroundLight g in groundLights)
        {
            if (g.projector == null || g.light == null) continue;
            Vector2 pixels = GroundFrontPixels();
            g.projector.localPosition = new Vector3(Mathf.Round(pixels.x) / ppu + groundOffset.x, Mathf.Round(pixels.y) / ppu + groundOffset.y, 0f);
            g.projector.localScale = Vector3.one; // 게임 세계(도로, 사람 위치)는 위에서 똑바로 본 좌표라 빛도 누르지 않는다
            beamOriginLocal = g.projector.localPosition;
            g.light.localRotation = Quaternion.Euler(0f, 0f, BeamHeading() - 90f); // 빛의 위쪽(+y)이 그림 속 차의 앞
        }
    }

    // 전조등 빛이 뻗는 방향 (도): 그림 속 차의 중심축 (바닥 중심 → 앞 범퍼 밑 바닥)을 그대로 연장한 방향.
    // car_positions.json이 있으면 그림마다 기록된 범퍼 자리로 정확히 맞추고, 없으면 바닥을 세로로 눌러(groundScaleY) 어림한다.
    // 실제 각도로 뻗으면 대각선일 때 빛이 차의 축에서 벗어나 비대칭 부채꼴처럼 보인다
    private float BeamHeading()
    {
        Vector2 front;
        if (TryRecordedFrontGround(out front)) return Mathf.Atan2(front.y, front.x) * Mathf.Rad2Deg;
        float radians = shownHeading * Mathf.Deg2Rad;
        return Mathf.Atan2(Mathf.Sin(radians) * groundScaleY, Mathf.Cos(radians)) * Mathf.Rad2Deg;
    }

    // 전조등 빛이 시작하는 자리 (차 바닥 중심에서 본 픽셀): 그림 속 앞 범퍼 밑 바닥.
    // 빛은 바닥 높이(차·사람 아래)에 그려지므로, 차체에 덮이는 부분은 그대로 가려진다
    private Vector2 GroundFrontPixels()
    {
        Vector2 front;
        if (TryRecordedFrontGround(out front)) return front;
        float ppu = spritePixelsPerUnit > 0f ? spritePixelsPerUnit : 16f;
        float halfLength = model != null && model.bodyLength > 0f ? model.bodyLength * 0.5f * ppu : footprintLength * 0.5f;
        float radians = shownHeading * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(radians) * halfLength, Mathf.Sin(radians) * halfLength * groundScaleY);
    }

    // car_positions.json에 기록된 앞 범퍼 자리(전조등 높이)에서 범퍼 높이만큼 내려 범퍼 밑 바닥 자리를 구한다 (차 바닥 중심에서 본 픽셀).
    // 정면으로 옆을 보는 그림(0번: 오른쪽, 절반 번호: 왼쪽)은 범퍼 밑 바닥이 바닥 중심과 같은 높이라, 그 그림의 범퍼 y가 곧 범퍼 높이다.
    // 비스듬히 내려다본 그림이라 높이는 어느 방향에서나 화면 위로 같은 만큼 올라가 보인다
    private bool TryRecordedFrontGround(out Vector2 pixels)
    {
        pixels = Vector2.zero;
        if (model == null || !model.HasSprites || shownIndex < 0) return false;
        Vector2[] points = model.frontBumperPoints;
        int count = model.directionSprites.Length;
        if (points == null || points.Length != count || count < 2) return false;

        float height = (points[0].y + points[count / 2].y) * 0.5f;
        pixels = points[shownIndex] - new Vector2(0f, height);
        return pixels.sqrMagnitude > 0.01f;
    }

    /// <summary>
    /// 전조등 빛이 바닥에 깔린 자리: 시작점(월드)과 뻗는 방향. 빛을 받는 대상(HeadlightReceiver)이 자기가 빛 안에 있는지 볼 때 쓴다.
    /// 빛이 붙어 있지 않으면 false.
    /// </summary>
    public bool TryGetBeam(out Vector2 origin, out Vector2 direction)
    {
        origin = transform.TransformPoint(beamOriginLocal);
        float radians = BeamHeading() * Mathf.Deg2Rad; // 바닥 빛 그림과 같은 방향
        direction = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        return groundLights.Count > 0;
    }

    // 그림 속 램프 자리 (차 바닥 중심에서 본 픽셀). 렌더할 때 기록한 자리가 있으면 그것을, 없으면 그림 모양으로 계산한다
    private Vector2 LampPixels(Anchor anchor, float forward, float left, float height)
    {
        Vector2[] points = PointsFor(anchor);
        if (points != null && shownIndex >= 0 && model != null && model.HasSprites && points.Length == model.directionSprites.Length)
            return points[shownIndex];

        float radians = shownHeading * Mathf.Deg2Rad;
        float cos = Mathf.Cos(radians), sin = Mathf.Sin(radians);
        float u = forward * footprintLength;
        float v = left * footprintWidth;
        float groundX = u * cos - v * sin;
        float groundY = u * sin + v * cos;
        return new Vector2(groundX, groundY * groundScaleY + height * bodyHeight);
    }
}
