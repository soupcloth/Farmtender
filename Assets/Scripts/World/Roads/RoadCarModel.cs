using UnityEngine;

/// <summary>
/// 차 모델 하나 (예: 빨간 픽업트럭, 파란 세단). 방향별 그림과 그림마다의 깜빡이·범퍼 자리를 묶어 둔다.
/// 그림은 Assets/Sprites/Cars/모델이름/ 폴더에 car_00.png부터 두고, Blender에서 함께 내보낸 car_positions.json을 같은 폴더에 둔다.
/// 씬을 만들 때 폴더마다 하나씩 만들어 차 생성기(RoadCarSpawner)에 넣는다.
/// </summary>
[System.Serializable]
public class RoadCarModel
{
    [Tooltip("모델 이름 (그림 폴더 이름)")]
    public string name;
    [Tooltip("이 모델이 생성되는 비율 (다른 모델과 비교한 상대값. 0이면 생성되지 않는다)")]
    public float spawnWeight = 1f;
    [Tooltip("방향별 그림. 0번이 오른쪽(동쪽)을 보고, 번호가 늘수록 시계 반대 방향으로 같은 간격씩 돈다")]
    public Sprite[] directionSprites;
    [Tooltip("그림 아래 끝에서 차 바닥 중심까지의 높이 (픽셀)")]
    public float groundCenterY = 30f;
    [Tooltip("차 길이 (칸, 앞 범퍼에서 뒤 범퍼까지). 충돌 상자와 운전 계산(범퍼·바퀴 위치)에 쓴다. 0이면 원본 크기 그대로")]
    public float bodyLength;
    [Tooltip("차 폭 (칸). 충돌 상자에 쓴다. 0이면 원본 크기 그대로")]
    public float bodyWidth;

    // 그림마다의 자리 (car_positions.json). 차 바닥 중심에서 본 픽셀 (x 오른쪽, y 위).
    // 그림 장 수와 같지 않으면 RoadCarSprite가 모양 계산으로 자리를 정한다
    [Tooltip("그림마다 왼쪽 깜빡이 자리")]
    public Vector2[] leftIndicatorPoints;
    [Tooltip("그림마다 오른쪽 깜빡이 자리")]
    public Vector2[] rightIndicatorPoints;
    [Tooltip("그림마다 앞 범퍼 가운데 자리")]
    public Vector2[] frontBumperPoints;
    [Tooltip("그림마다 왼쪽 전조등 자리 (json에 없으면 왼쪽 깜빡이 자리)")]
    public Vector2[] leftHeadlightPoints;
    [Tooltip("그림마다 오른쪽 전조등 자리 (json에 없으면 오른쪽 깜빡이 자리)")]
    public Vector2[] rightHeadlightPoints;

    public bool HasSprites => directionSprites != null && directionSprites.Length > 0;
}
