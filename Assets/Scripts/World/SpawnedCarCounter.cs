using UnityEngine;

/// <summary>
/// CarSpawner가 만든 차량에 붙는 작은 표식. 차량이 살아 있는 동안 전체 차량 수에 1을 더하고,
/// 사라질 때(맵 밖으로 나가 제거되거나 씬이 바뀔 때) 다시 뺀다.
/// CarSpawner가 이 숫자로 차량 수 상한을 지킨다. 차량 AI(CarAI)와는 서로 관여하지 않는다.
/// </summary>
public class SpawnedCarCounter : MonoBehaviour
{
    private bool counted;

    private void Awake()
    {
        CarSpawner.NotifyCarCount(1);
        counted = true;
    }

    private void OnDestroy()
    {
        if (!counted) return;
        CarSpawner.NotifyCarCount(-1);
        counted = false;
    }
}
