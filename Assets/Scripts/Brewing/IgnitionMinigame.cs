using UnityEngine;

/// <summary>
/// 솥 점화 미니게임의 규칙. 화면 없이 계산만 한다 (그리는 일은 BrewingUIManager가 한다).
/// 바가 왼쪽부터 차오르고, 노란 구간(Zone) 안에서 스페이스를 눌러야 성공이다.
/// 3번 연속 성공하면 점화 성공. 구간 밖에서 누르거나 바가 끝까지 차면 실패다.
/// </summary>
public class IgnitionMinigame
{
    public enum Result { Running, Success, Failed }

    /// <summary>점화에 필요한 연속 성공 횟수.</summary>
    public const int RequiredHits = 3;

    // ── 조절 값 ──
    private const float FillSeconds = 1.6f;                  // 바가 처음부터 끝까지 차는 시간
    private const float HitPauseSeconds = 0.4f;              // 성공 직후 잠깐 멈춰서 보여주는 시간
    private static readonly float[] ZoneWidths = { 0.20f, 0.16f, 0.12f }; // 라운드가 갈수록 좁아진다
    private const float ZoneMinStart = 0.30f;                // 노란 구간이 나올 수 있는 범위 (바 길이 비율)
    private const float ZoneMaxEnd = 0.92f;

    public Result Current { get; private set; } = Result.Running;
    public int Hits { get; private set; }
    public float Progress { get; private set; }
    public float ZoneStart { get; private set; }
    public float ZoneEnd { get; private set; }

    /// <summary>성공 직후 잠깐 멈춘 상태인지 (이 동안은 입력을 받지 않는다).</summary>
    public bool IsPausedOnHit => pauseLeft > 0f;

    private float pauseLeft;

    public IgnitionMinigame()
    {
        StartRound();
    }

    private void StartRound()
    {
        float width = ZoneWidths[Mathf.Clamp(Hits, 0, ZoneWidths.Length - 1)];
        ZoneStart = Random.Range(ZoneMinStart, ZoneMaxEnd - width);
        ZoneEnd = ZoneStart + width;
        Progress = 0f;
    }

    /// <summary>매 프레임 시간을 흘려보낸다 (일시정지 영향을 받지 않게 unscaled 시간을 넘긴다).</summary>
    public void Tick(float deltaTime)
    {
        if (Current != Result.Running) return;

        if (pauseLeft > 0f)
        {
            pauseLeft -= deltaTime;
            if (pauseLeft <= 0f)
            {
                pauseLeft = 0f;
                if (Hits >= RequiredHits) Current = Result.Success;
                else StartRound();
            }
            return;
        }

        Progress += deltaTime / FillSeconds;
        if (Progress >= 1f)
        {
            Progress = 1f;
            Current = Result.Failed; // 못 누르고 끝까지 참
        }
    }

    /// <summary>스페이스를 눌렀을 때 호출한다. 노란 구간 안이면 true.</summary>
    public bool Press()
    {
        if (Current != Result.Running || pauseLeft > 0f) return false;

        if (Progress >= ZoneStart && Progress <= ZoneEnd)
        {
            Hits++;
            pauseLeft = HitPauseSeconds;
            return true;
        }

        Current = Result.Failed;
        return false;
    }
}
