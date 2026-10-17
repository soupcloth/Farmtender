using UnityEngine;

/// <summary>
/// 전조등 빛의 모양 (칸 단위). 빛 그림(씬을 만들 때 생성)과, 사람이 빛 안에 서 있는지 보는 계산이 같은 모양을 쓰도록 한 곳에 둔다.
/// 범퍼 밑 바닥(0, 0)에서 앞(+y)으로 Length만큼, 폭은 NearWidth에서 FarWidth로 넓어지고 끝은 둥글다.
/// 밝기는 픽셀풍으로 5단계로 끊는다 (범퍼 바로 앞은 조금 덜 밝고, 그 앞이 가장 밝고, 멀수록 흐려진다).
/// </summary>
public static class HeadlightBeamShape
{
    public const float Length = 5.5f;
    public const float NearWidth = 1.4f;
    public const float FarWidth = 4f;
    private const float EdgeWidth = 0.125f;          // 옆 가장자리는 한 단계 더 어둡게
    private const float RoundEnd = 0.72f;            // 끝을 둥글게 하는 정도 (옆 거리에 곱한다)
    private static readonly float[] Levels = { 0.75f, 1f, 0.7f, 0.43f, 0.2f };

    /// <summary>
    /// 빛 안의 밝기 (0 ~ 1). forward = 범퍼에서 앞으로의 거리, side = 가운데 줄에서 옆으로의 거리 (칸).
    /// </summary>
    public static float Level(float forward, float side)
    {
        if (forward < 0f || forward > Length) return 0f;
        float half = Mathf.Lerp(NearWidth, FarWidth, forward / Length) * 0.5f;
        float r = Mathf.Sqrt(side * side * RoundEnd + forward * forward) / Length;
        if (Mathf.Abs(side) > half || r > 1f) return 0f;

        int band = Mathf.Min(4, (int)(r * 5f));
        if (Mathf.Abs(side) > half - EdgeWidth) band = Mathf.Min(4, band + 1);
        if (r > 0.94f) band = 4;
        return Levels[band];
    }
}
