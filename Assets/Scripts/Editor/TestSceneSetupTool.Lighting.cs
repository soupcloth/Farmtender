using System.Collections.Generic;
using UnityEngine;

// 구역별 조명 설정 전용 코드. TestSceneSetupTool.cs와 겹쳐 충돌하지 않게 partial 파일로 분리했다.
public static partial class TestSceneSetupTool
{
    // 야외(메인맵) 전역 조명. 나중에 낮/밤 시스템이 AreaLightingController.SetOutdoorIntensity로 세기를 바꾼다.
    private const float OutdoorLightIntensity = 1f;

    // 펍 실내: 새벽녘의 짙은 남색 (RGB 45,58,95). 사물이 잘 보이는 정도로 밝게 깔고, 따뜻한 호박색 조명이 이 위를 밝힌다.
    private static readonly Color PubAtmosphereColor = new Color(45f / 255f, 58f / 255f, 95f / 255f);
    private const float PubAtmosphereIntensity = 1f;

    // 지하 양조장: 흰색에 가까운 어두운 실내
    private const float BreweryLightIntensity = 0.55f;

    /// <summary>
    /// 전역 조명 오브젝트에 구역별 컨트롤러를 붙이고, 펍 안에서만 번지는 Bloom 볼륨을 만든다.
    /// 구역: 펍 실내(Pub_Interior, 월드 (100,100) 주변)와 지하 양조장(Brewery_Basement, (100,50) 주변). 벽까지 포함한 크기.
    /// </summary>
    private static void SetupAreaLighting(GameObject globalLightObj, UnityEngine.Rendering.Universal.Light2D globalLight)
    {
        List<AreaLightingController.LightZone> zones = new List<AreaLightingController.LightZone>
        {
            new AreaLightingController.LightZone
            {
                name = "Pub", area = new Rect(100f - 20f, 100f - 14f, 40f, 34f),     // x 80~120, y 86~120
                intensity = PubAtmosphereIntensity, color = PubAtmosphereColor, bloom = true,
            },
            new AreaLightingController.LightZone
            {
                // 양조장 바닥(Brewery* 상수) + 벽 두께 여유 2
                name = "Brewery", area = new Rect(100f + BreweryLeft - 2f, 50f + BreweryBottom - 2f, BreweryWidth + 4f, BreweryHeight + 4f),
                intensity = BreweryLightIntensity, color = Color.white, bloom = false,
            },
        };

        AreaLightingController controller = globalLightObj.AddComponent<AreaLightingController>();
        controller.Setup(globalLight, OutdoorLightIntensity, Color.white, zones);

        // 낮과 밤: 게임 시각에 따라 바깥 하늘빛을 바꾼다 (시간표는 DayNightCycle의 Inspector에서 고친다)
        globalLightObj.AddComponent<DayNightCycle>();

        // Bloom 볼륨 + 카메라 후처리 (볼륨은 컨트롤러가 펍 안에서만 켠다)
        BarLightingSetupTool.SetupBloomVolume();
        BarLightingSetupTool.EnableCameraPostProcessing();
    }
}
