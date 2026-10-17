using UnityEngine;

/// <summary>
/// 낮과 밤. 게임 시각(TimeManager)에 따라 바깥 하늘빛(전역 조명의 색과 밝기)을 바꾼다.
/// 시간표의 점 사이는 부드럽게 섞는다. 실내(펍, 양조장)는 AreaLightingController가 자기 조명을 그대로 쓴다.
/// 시간을 빨리 감아 보려면 플레이 중 F8 (TimeManager의 배속).
/// </summary>
[RequireComponent(typeof(AreaLightingController))]
public class DayNightCycle : MonoBehaviour
{
    [System.Serializable]
    public struct Key
    {
        [Tooltip("시각 (0 ~ 24, 예: 18.5 = 18시 30분)")]
        public float hour;
        public Color color;
        [Range(0f, 1f)] public float intensity;
        public Key(float h, string hex, float i)
        {
            hour = h;
            color = Hex(hex);
            intensity = i;
        }

        // "#RRGGBB" → 색 (필드 초기값에서 쓰므로 Unity API를 부르지 않고 직접 읽는다)
        private static Color Hex(string hex)
        {
            int v = System.Convert.ToInt32(hex.TrimStart('#'), 16);
            return new Color(((v >> 16) & 0xFF) / 255f, ((v >> 8) & 0xFF) / 255f, (v & 0xFF) / 255f, 1f);
        }
    }

    [Tooltip("하루 시간표. 시각 순서대로. 마지막 점 다음은 다음 날 첫 점으로 이어진다")]
    [SerializeField] private Key[] keys =
    {
        new Key(0f, "#3A4A7A", 0.30f),    // 밤: 짙은 남색
        new Key(4.5f, "#3A4A7A", 0.30f),
        new Key(5.25f, "#6A5A9A", 0.40f), // 새벽: 보랏빛
        new Key(6f, "#C86A5A", 0.70f),    //       → 붉은 주황
        new Key(7f, "#FFD9B0", 0.85f),    // 아침: 따뜻한 주황
        new Key(8f, "#FFFFFF", 1.00f),    // 낮: 흰색
        new Key(16.5f, "#FFFFFF", 1.00f),
        new Key(18f, "#FFE6B0", 0.90f),   // 오후: 노란빛
        new Key(19f, "#E07850", 0.65f),   // 노을: 가장 붉게
        new Key(19.5f, "#B0607A", 0.55f),
        new Key(20.25f, "#6A5A9A", 0.40f), // 저녁: 보라
        new Key(21f, "#3A4A7A", 0.30f),   //       → 남색 (밤)
    };

    private AreaLightingController lighting;

    /// <summary>지금 바깥 밝기 (0 ~ 1). 차 전조등 같은 것이 켤지 정할 때 쓴다.</summary>
    public static float OutdoorIntensity { get; private set; } = 1f;

    private void Awake()
    {
        lighting = GetComponent<AreaLightingController>();
        Apply();
    }

    private void Update()
    {
        Apply();
    }

    private void Apply()
    {
        TimeManager time = TimeManager.Instance;
        if (time == null || keys == null || keys.Length == 0) return;

        Color color;
        float intensity;
        Evaluate(time.Hour + time.Minute / 60f, out color, out intensity);
        OutdoorIntensity = intensity;
        if (lighting != null) lighting.SetOutdoor(color, intensity);
    }

    /// <summary>시각(0 ~ 24)의 하늘빛. 앞뒤 점 사이를 섞고, 마지막 점에서 다음 날 첫 점으로 넘어간다.</summary>
    public void Evaluate(float hour, out Color color, out float intensity)
    {
        hour = Mathf.Repeat(hour, 24f);
        int next = 0;
        while (next < keys.Length && keys[next].hour <= hour) next++;
        Key b = keys[next % keys.Length];
        Key a = keys[(next - 1 + keys.Length) % keys.Length];

        float span = Mathf.Repeat(b.hour - a.hour, 24f);
        float t = span < 0.0001f ? 0f : Mathf.Repeat(hour - a.hour, 24f) / span;
        color = Color.Lerp(a.color, b.color, t);
        intensity = Mathf.Lerp(a.intensity, b.intensity, t);
    }
}
