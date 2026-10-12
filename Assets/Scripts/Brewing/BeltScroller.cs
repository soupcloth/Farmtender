using UnityEngine;

/// <summary>
/// 컨베이어 벨트 한 구간의 "돌아가는" 모습. 벨트 위의 줄무늬(굴림대)들을 진행 방향으로 밀고,
/// 끝에 닿으면 반대쪽 끝에서 다시 나오게 해서 벨트가 계속 도는 것처럼 보이게 한다.
/// 발효통을 실제로 옮기는 일은 KegDeliverySystem이 하고, 이 컴포넌트는 그림만 움직인다.
/// </summary>
public class BeltScroller : MonoBehaviour
{
    [Tooltip("벨트가 가로로 놓였는지 (false면 세로)")]
    [SerializeField] private bool horizontal = true;
    [Tooltip("벨트 길이 (이 오브젝트 위치가 벨트의 한가운데)")]
    [SerializeField] private float length = 1f;
    [Tooltip("진행 방향: +1이면 오른쪽/위쪽, -1이면 왼쪽/아래쪽")]
    [SerializeField] private float direction = 1f;
    [Tooltip("움직일 줄무늬들 (이 오브젝트의 자식)")]
    [SerializeField] private Transform[] stripes;

    /// <summary>벨트가 도는 중인지.</summary>
    public bool Running { get; private set; }

    private float speed;

    public void Setup(bool isHorizontal, float beltLength, float moveDirection, Transform[] stripeTransforms)
    {
        horizontal = isHorizontal;
        length = beltLength;
        direction = moveDirection >= 0f ? 1f : -1f;
        stripes = stripeTransforms;
    }

    /// <summary>
    /// 벨트를 돌린다. unitsPerSecond는 줄무늬가 움직이는 속도(실어 나르는 물건의 속도와 같게 넣는다).
    /// reverse가 true면 평소와 반대 방향으로 돈다 (발효통을 지하로 되돌려 보낼 때).
    /// </summary>
    public void Run(float unitsPerSecond, bool reverse = false)
    {
        speed = Mathf.Max(0f, unitsPerSecond) * (reverse ? -1f : 1f);
        Running = true;
    }

    public void Stop()
    {
        Running = false;
    }

    private void Update()
    {
        if (!Running || stripes == null || length <= 0f) return;

        float half = length * 0.5f;
        float step = direction * speed * Time.deltaTime;

        foreach (Transform stripe in stripes)
        {
            if (stripe == null) continue;

            Vector3 p = stripe.localPosition;
            float along = (horizontal ? p.x : p.y) + step;
            if (along > half) along -= length;
            else if (along < -half) along += length;

            stripe.localPosition = horizontal ? new Vector3(along, p.y, p.z) : new Vector3(p.x, along, p.z);
        }
    }
}
