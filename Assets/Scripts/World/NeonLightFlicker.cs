using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 네온사인/오래된 펍 조명 효과. 바 간판이나 특정 포인트 조명(Light2D)이 있는 오브젝트에 붙인다.
///  1) 기본 흔들림: Perlin Noise로 빛 세기가 부드럽고 불규칙하게 출렁인다.
///  2) 고장 깜빡임: 가끔씩 '탁, 탁' 하고 꺼졌다 켜지기를 몇 번 반복한 뒤 원래대로 돌아온다.
/// 모든 값은 인스펙터에서 조절한다. 간판 스프라이트를 linkedRenderers에 넣으면 밝기를 같이 따라 한다.
/// </summary>
[RequireComponent(typeof(Light2D))]
public class NeonLightFlicker : MonoBehaviour
{
    [Header("Wobble (부드러운 흔들림)")]
    [Tooltip("기본 세기에서 흔들리는 폭 (0 = 흔들림 없음, 0.2 = ±20%)")]
    [Range(0f, 1f)] [SerializeField] private float wobbleAmount = 0.12f;
    [Tooltip("흔들림 속도 (클수록 빠르게 출렁임)")]
    [SerializeField] private float wobbleSpeed = 2.5f;

    [Header("Broken Flicker (탁, 탁 꺼졌다 켜지기)")]
    [SerializeField] private bool enableBlackouts = true;
    [Tooltip("다음 깜빡임까지 기다리는 시간(초) 최소/최대")]
    [SerializeField] private Vector2 intervalRange = new Vector2(3f, 9f);
    [Tooltip("한 번 깜빡일 때 꺼졌다 켜지는 횟수 최소/최대")]
    [SerializeField] private Vector2Int blinkCountRange = new Vector2Int(2, 4);
    [Tooltip("꺼져 있는 시간(초) 최소/최대")]
    [SerializeField] private Vector2 offDurationRange = new Vector2(0.04f, 0.12f);
    [Tooltip("다시 켜져 있는 시간(초) 최소/최대")]
    [SerializeField] private Vector2 onDurationRange = new Vector2(0.05f, 0.18f);
    [Tooltip("꺼졌을 때 남는 밝기 비율 (0 = 완전히 꺼짐)")]
    [Range(0f, 1f)] [SerializeField] private float offIntensityRatio = 0.05f;

    [Header("Linked Sprites (선택)")]
    [Tooltip("간판 스프라이트처럼 빛과 함께 밝기가 변해야 하는 렌더러")]
    [SerializeField] private SpriteRenderer[] linkedRenderers;

    private Light2D cachedLight;
    private float baseIntensity;
    private Color[] baseColors;
    private float noiseSeed;
    private float blinkMultiplier = 1f; // 깜빡임 코루틴이 바꾸는 값 (1 = 켜짐)
    private Coroutine blinkRoutine;

    private void Awake()
    {
        cachedLight = GetComponent<Light2D>();
        baseIntensity = cachedLight.intensity;
        noiseSeed = Random.value * 100f; // 여러 개를 붙여도 서로 다른 타이밍으로 흔들리게 한다

        baseColors = new Color[linkedRenderers != null ? linkedRenderers.Length : 0];
        for (int i = 0; i < baseColors.Length; i++)
            baseColors[i] = linkedRenderers[i] != null ? linkedRenderers[i].color : Color.white;
    }

    private void OnEnable()
    {
        blinkMultiplier = 1f;
        if (enableBlackouts) blinkRoutine = StartCoroutine(BlackoutRoutine());
    }

    private void OnDisable()
    {
        if (blinkRoutine != null) StopCoroutine(blinkRoutine);
        blinkRoutine = null;
        blinkMultiplier = 1f;
        Apply(1f); // 꺼질 때 원래 밝기로 복구
    }

    private void Update()
    {
        // Perlin Noise(0~1)를 -1~1로 바꿔 기본 세기 주변에서 출렁이게 한다
        float noise = Mathf.PerlinNoise(noiseSeed, Time.time * wobbleSpeed) * 2f - 1f;
        float wobble = 1f + noise * wobbleAmount;
        Apply(Mathf.Max(0f, wobble) * blinkMultiplier);
    }

    private IEnumerator BlackoutRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(Random.Range(intervalRange.x, intervalRange.y));

            int blinks = Random.Range(blinkCountRange.x, blinkCountRange.y + 1);
            for (int i = 0; i < blinks; i++)
            {
                blinkMultiplier = offIntensityRatio; // 탁
                yield return new WaitForSeconds(Random.Range(offDurationRange.x, offDurationRange.y));
                blinkMultiplier = 1f;                // 탁
                yield return new WaitForSeconds(Random.Range(onDurationRange.x, onDurationRange.y));
            }
        }
    }

    // ratio: 기본 밝기 대비 비율
    private void Apply(float ratio)
    {
        if (cachedLight == null) return;

        cachedLight.intensity = baseIntensity * ratio;

        for (int i = 0; i < baseColors.Length; i++)
        {
            if (linkedRenderers[i] == null) continue;
            Color c = baseColors[i];
            float brightness = Mathf.Clamp01(ratio);
            linkedRenderers[i].color = new Color(c.r * brightness, c.g * brightness, c.b * brightness, c.a);
        }
    }
}
