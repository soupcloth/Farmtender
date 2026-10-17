using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 구역별 전역 조명. 전역 조명(Global Light 2D)은 씬 전체에 적용되므로,
/// 플레이어가 실내 구역(펍 실내, 지하 양조장) 안에 있으면 그 구역의 색/세기로, 밖에 있으면 야외 값으로 부드럽게 바꾼다.
/// 구역마다 Bloom(네온 번짐) 사용 여부도 정할 수 있다 (예: 펍 안에서만 켬).
///
/// 야외 밝기(outdoorIntensity)는 나중에 낮/밤 시스템이 SetOutdoorIntensity()로 바꿀 수 있다.
/// 실내는 낮밤과 상관없이 고정이고, 실내는 자기 조명(바 조명, 양조장 조명)으로 밝힌다.
/// </summary>
public class AreaLightingController : MonoBehaviour
{
    public static AreaLightingController Instance { get; private set; }

    /// <summary>실내 조명 구역 하나: 월드 좌표 사각형과 그 안에서 쓸 전역 조명 값.</summary>
    [Serializable]
    public struct LightZone
    {
        public string name;
        public Rect area;
        public float intensity;
        public Color color;
        [Tooltip("이 구역 안에서 Bloom 볼륨을 켤지")]
        public bool bloom;
    }

    [SerializeField] private Light2D globalLight;
    [Tooltip("야외(메인맵) 전역 조명 세기. 낮/밤 시스템이 바꿀 값")]
    [SerializeField] private float outdoorIntensity = 1f;
    [SerializeField] private Color outdoorColor = Color.white;
    [SerializeField] private float blendSpeed = 3f;
    [Tooltip("실내 구역들")]
    [SerializeField] private List<LightZone> indoorZones = new List<LightZone>();
    [Tooltip("구역의 bloom이 켜져 있을 때만 가중치 1이 되는 Bloom 볼륨 (없으면 무시)")]
    [SerializeField] private Volume bloomVolume;

    private Transform player;

    public float OutdoorIntensity => outdoorIntensity;

    public void Setup(Light2D light, float outdoor, Color outdoorTint, List<LightZone> zones)
    {
        globalLight = light;
        outdoorIntensity = outdoor;
        outdoorColor = outdoorTint;
        indoorZones = zones;
    }

    /// <summary>펍 안에서만 번지게 할 Bloom 볼륨을 연결한다.</summary>
    public void SetBloomVolume(Volume volume)
    {
        bloomVolume = volume;
    }

    /// <summary>낮/밤 시스템(DayNightCycle)이 야외 하늘빛(색과 밝기)을 바꿀 때 호출한다.</summary>
    public void SetOutdoor(Color color, float intensity)
    {
        outdoorColor = color;
        outdoorIntensity = Mathf.Clamp01(intensity);
    }

    /// <summary>낮/밤 시스템이 야외 밝기를 바꿀 때 호출한다.</summary>
    public void SetOutdoorIntensity(float value)
    {
        outdoorIntensity = Mathf.Clamp01(value);
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        float targetIntensity = outdoorIntensity;
        Color targetColor = outdoorColor;
        bool targetBloom = false;

        if (TryGetZoneAtPlayer(out LightZone zone))
        {
            targetIntensity = zone.intensity;
            targetColor = zone.color;
            targetBloom = zone.bloom;
        }

        if (globalLight != null)
        {
            globalLight.intensity = Mathf.MoveTowards(globalLight.intensity, targetIntensity, blendSpeed * Time.deltaTime);
            globalLight.color = Color.Lerp(globalLight.color, targetColor, 1f - Mathf.Exp(-blendSpeed * Time.deltaTime));
        }

        if (bloomVolume != null)
            bloomVolume.weight = Mathf.MoveTowards(bloomVolume.weight, targetBloom ? 1f : 0f, blendSpeed * Time.deltaTime);
    }

    private bool TryGetZoneAtPlayer(out LightZone result)
    {
        result = default;

        if (player == null)
        {
            GameObject found = GameObject.FindWithTag("Player");
            if (found == null) return false;
            player = found.transform;
        }

        Vector2 position = player.position;
        foreach (LightZone zone in indoorZones)
        {
            if (zone.area.Contains(position))
            {
                result = zone;
                return true;
            }
        }
        return false;
    }
}
