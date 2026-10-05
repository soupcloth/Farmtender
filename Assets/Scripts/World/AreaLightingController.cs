using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 구역별 전역 조명 밝기. 전역 조명(Global Light 2D)은 씬 전체에 적용되므로,
/// 플레이어가 실내 구역(펍 실내, 지하 양조장) 안에 있으면 어둡게, 밖에 있으면 야외 밝기로 부드럽게 바꾼다.
///
/// 야외 밝기(outdoorIntensity)는 나중에 낮/밤 시스템이 SetOutdoorIntensity()로 바꿀 수 있다.
/// 실내 밝기(indoorIntensity)는 낮밤과 상관없이 고정이고, 실내는 자기 조명(바 조명, 양조장 조명)으로 밝힌다.
/// </summary>
public class AreaLightingController : MonoBehaviour
{
    public static AreaLightingController Instance { get; private set; }

    [SerializeField] private Light2D globalLight;
    [Tooltip("야외(메인맵) 전역 조명 세기. 낮/밤 시스템이 바꿀 값")]
    [SerializeField] private float outdoorIntensity = 1f;
    [Tooltip("실내(펍, 양조장) 전역 조명 세기. 2D 그림자는 이 값이 낮을수록 또렷하게 보인다")]
    [SerializeField] private float indoorIntensity = 0.55f;
    [SerializeField] private float blendSpeed = 3f;
    [Tooltip("실내 구역들 (월드 좌표 사각형)")]
    [SerializeField] private List<Rect> indoorZones = new List<Rect>();

    private Transform player;

    public float OutdoorIntensity => outdoorIntensity;

    public void Setup(Light2D light, float outdoor, float indoor, List<Rect> zones)
    {
        globalLight = light;
        outdoorIntensity = outdoor;
        indoorIntensity = indoor;
        indoorZones = zones;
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
        if (globalLight == null) return;

        float target = IsPlayerIndoors() ? indoorIntensity : outdoorIntensity;
        globalLight.intensity = Mathf.MoveTowards(globalLight.intensity, target, blendSpeed * Time.deltaTime);
    }

    private bool IsPlayerIndoors()
    {
        if (player == null)
        {
            GameObject found = GameObject.FindWithTag("Player");
            if (found == null) return false;
            player = found.transform;
        }

        Vector2 position = player.position;
        foreach (Rect zone in indoorZones)
        {
            if (zone.Contains(position)) return true;
        }
        return false;
    }
}
