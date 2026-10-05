using System.Collections.Generic;
using UnityEngine;

// 구역별 조명 설정 전용 코드. TestSceneSetupTool.cs와 겹쳐 충돌하지 않게 partial 파일로 분리했다.
public static partial class TestSceneSetupTool
{
    // 야외(메인맵) 전역 조명. 나중에 낮/밤 시스템이 AreaLightingController.SetOutdoorIntensity로 세기를 바꾼다.
    private const float OutdoorLightIntensity = 1f;

    // 펍 실내: 어두운 남보라 분위기 (색 x 세기가 곱해져 실제 밝기가 정해진다). 바 조명이 이 위를 따뜻하게 밝힌다.
    private static readonly Color PubAtmosphereColor = new Color(0.42f, 0.38f, 0.80f);
    private const float PubAtmosphereIntensity = 0.3f;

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
                name = "Brewery", area = new Rect(100f - 15f, 50f - 11f, 30f, 22f),  // x 85~115, y 39~61
                intensity = BreweryLightIntensity, color = Color.white, bloom = false,
            },
        };

        AreaLightingController controller = globalLightObj.AddComponent<AreaLightingController>();
        controller.Setup(globalLight, OutdoorLightIntensity, Color.white, zones);

        // Bloom 볼륨 + 카메라 후처리 (볼륨은 컨트롤러가 펍 안에서만 켠다)
        BarLightingSetupTool.SetupBloomVolume();
        BarLightingSetupTool.EnableCameraPostProcessing();
    }
}
