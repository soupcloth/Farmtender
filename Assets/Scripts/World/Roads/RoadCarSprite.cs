using UnityEngine;

/// <summary>
/// 차 그림을 방향별 그림 중 하나로 골라 보여 준다 (차의 자식 오브젝트에 붙인다).
/// 차(부모)는 물리와 운전 계산 때문에 회전하지만, 그림은 비스듬히 위에서 본 모습이라 돌리면 어색하다.
/// 그래서 그림은 돌리지 않고, 차가 향하는 방향에 가장 가까운 한 장을 고른다.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class RoadCarSprite : MonoBehaviour
{
    [Tooltip("방향별 차 그림. 0번이 오른쪽(동쪽)을 보고, 번호가 늘수록 시계 반대 방향으로 같은 간격씩 돈다")]
    [SerializeField] private Sprite[] directionSprites;
    [Tooltip("그림 위치를 이 값의 픽셀 격자에 맞춘다 (그림의 Pixels Per Unit과 같게). 0이면 맞추지 않는다")]
    [SerializeField] private float pixelsPerUnit = 16f;

    private SpriteRenderer spriteRenderer;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        Apply();
    }

    // 물리 보간까지 끝난 회전을 보고 고른다
    private void LateUpdate()
    {
        Apply();
    }

    private void Apply()
    {
        Transform car = transform.parent;
        if (car == null) return;

        transform.rotation = Quaternion.identity; // 그림은 늘 똑바로 세워 둔다

        // 픽셀이 반 칸씩 어긋나 번져 보이지 않게, 그림 위치를 픽셀 격자에 맞춘다 (차 자체의 위치는 그대로)
        Vector3 position = car.position;
        if (pixelsPerUnit > 0f)
        {
            position.x = Mathf.Round(position.x * pixelsPerUnit) / pixelsPerUnit;
            position.y = Mathf.Round(position.y * pixelsPerUnit) / pixelsPerUnit;
        }
        transform.position = position;
        if (directionSprites == null || directionSprites.Length == 0) return;

        // 차의 앞은 transform.up이라 회전 0이 위(북쪽)를 본다. 오른쪽(동쪽) 기준 각도로 바꿔 가장 가까운 칸을 고른다
        int count = directionSprites.Length;
        float heading = car.eulerAngles.z + 90f;
        int index = Mathf.RoundToInt(heading / (360f / count));
        index = ((index % count) + count) % count;

        Sprite sprite = directionSprites[index];
        if (sprite != null && spriteRenderer.sprite != sprite) spriteRenderer.sprite = sprite;
    }
}
