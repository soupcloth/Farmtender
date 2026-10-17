using UnityEngine;

/// <summary>
/// 전조등 빛의 모양 (칸 단위). 바닥 빛 그림(씬을 만들 때 생성)과, 빛을 받는 대상의 셰이더(HeadlightReceiver가 값을 넘긴다)가 같은 모양을 쓰도록 한 곳에 둔다.
/// 범퍼 밑 바닥(0, 0)에서 앞(+y)으로 Length만큼, 폭은 NearWidth에서 FarWidth로 넓어지고 끝은 둥글다.
/// 밝기는 빛 안 어디서나 한 가지 (단계로 나누면 줄이 많아 복잡해 보여서 하나로 통일, 사용자가 정함).
/// </summary>
public static class HeadlightBeamShape
{
    public const float Length = 5.5f;
    public const float NearWidth = 1.4f;
    public const float FarWidth = 4f;
    public const float RoundEnd = 0.72f;   // 끝을 둥글게 하는 정도 (옆 거리에 곱한다)
    public const float Brightness = 0.8f;  // 빛 안의 밝기

    /// <summary>
    /// 빛 안의 밝기 (빛 밖이면 0). forward = 범퍼에서 앞으로의 거리, side = 가운데 줄에서 옆으로의 거리 (칸).
    /// </summary>
    public static float Level(float forward, float side)
    {
        if (forward < 0f || forward > Length) return 0f;
        float half = Mathf.Lerp(NearWidth, FarWidth, forward / Length) * 0.5f;
        float r = Mathf.Sqrt(side * side * RoundEnd + forward * forward) / Length;
        if (Mathf.Abs(side) > half || r > 1f) return 0f;
        return Brightness;
    }
}
