using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 클럽 느낌의 조명 연출. 등록된 Light2D들이 팔레트 색을 따라 천천히 돌아가며 색이 바뀌고,
/// BPM에 맞춰 박자감 있게 밝기가 출렁인다. 조명마다 위상(phase)이 달라 한꺼번에 깜빡이지 않고 물결처럼 번진다.
/// 모든 값은 인스펙터에서 조절한다.
/// </summary>
public class ClubLightShow : MonoBehaviour
{
    [SerializeField] private Light2D[] lights;
    [Tooltip("조명이 돌아가며 지나갈 색들")]
    [SerializeField] private Color[] palette =
    {
        new Color(1f, 0.15f, 0.65f),   // 핫핑크
        new Color(0.55f, 0.2f, 1f),    // 보라
        new Color(0.1f, 0.75f, 1f),    // 시안
    };
    [Tooltip("팔레트를 한 바퀴 도는 데 걸리는 시간(초)")]
    [SerializeField] private float colorCycleSeconds = 12f;
    [Tooltip("박자 속도 (분당 비트 수)")]
    [SerializeField] private float bpm = 116f;
    [Tooltip("박자에 따라 밝기가 줄어드는 폭 (0 = 일정, 0.5 = 최대 50%까지 어두워짐)")]
    [Range(0f, 1f)] [SerializeField] private float pulseDepth = 0.45f;
    [Tooltip("인접한 조명끼리의 색/박자 시차 (0 = 전부 동시)")]
    [Range(0f, 1f)] [SerializeField] private float phaseSpread = 0.6f;

    private float[] baseIntensity;

    public void Setup(Light2D[] targets)
    {
        lights = targets;
    }

    private void Awake()
    {
        CacheBase();
    }

    private void CacheBase()
    {
        int n = lights != null ? lights.Length : 0;
        baseIntensity = new float[n];
        for (int i = 0; i < n; i++)
            baseIntensity[i] = lights[i] != null ? lights[i].intensity : 0f;
    }

    private void Update()
    {
        if (lights == null || lights.Length == 0 || palette == null || palette.Length == 0) return;
        if (baseIntensity == null || baseIntensity.Length != lights.Length) CacheBase();

        float beat = Time.time * bpm / 60f;
        for (int i = 0; i < lights.Length; i++)
        {
            Light2D light = lights[i];
            if (light == null) continue;

            float phase = (float)i / lights.Length * phaseSpread;

            // 팔레트 순환 (마지막 색에서 첫 색으로 이어진다)
            float t = Mathf.Repeat(Time.time / colorCycleSeconds + phase, 1f) * palette.Length;
            int a = Mathf.FloorToInt(t) % palette.Length;
            int b = (a + 1) % palette.Length;
            light.color = Color.Lerp(palette[a], palette[b], Mathf.SmoothStep(0f, 1f, t - Mathf.Floor(t)));

            // 박자: 비트마다 확 켜졌다가 부드럽게 줄어든다
            float pulse = 1f - pulseDepth * Mathf.Repeat(beat + phase * 2f, 1f);
            light.intensity = baseIntensity[i] * pulse;
        }
    }
}
