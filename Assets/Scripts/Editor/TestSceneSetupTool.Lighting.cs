using System.Collections.Generic;
using UnityEngine;

// 구역별 조명 설정 전용 코드. TestSceneSetupTool.cs와 겹쳐 충돌하지 않게 partial 파일로 분리했다.
public static partial class TestSceneSetupTool
{
    // 야외(메인맵) 전역 조명 세기. 나중에 낮/밤 시스템이 AreaLightingController.SetOutdoorIntensity로 바꾼다.
    private const float OutdoorLightIntensity = 1f;
    // 실내(펍, 지하 양조장) 전역 조명 세기. 낮을수록 실내 조명과 그림자가 또렷하다.
    private const float IndoorLightIntensity = 0.55f;

    /// <summary>
    /// 전역 조명 오브젝트에 구역별 밝기 컨트롤러를 붙인다.
    /// 실내 구역: 펍 실내(Pub_Interior, 월드 (100,100) 주변)와 지하 양조장(Brewery_Basement, (100,50) 주변). 벽까지 포함한 크기.
    /// </summary>
    private static void SetupAreaLighting(GameObject globalLightObj, UnityEngine.Rendering.Universal.Light2D globalLight)
    {
        List<Rect> indoorZones = new List<Rect>
        {
            new Rect(100f - 20f, 100f - 14f, 40f, 34f),   // 펍 실내 x 80~120, y 86~120
            new Rect(100f - 15f, 50f - 11f, 30f, 22f),    // 지하 양조장 x 85~115, y 39~61
        };

        globalLightObj.AddComponent<AreaLightingController>().Setup(globalLight, OutdoorLightIntensity, IndoorLightIntensity, indoorZones);
    }
}
