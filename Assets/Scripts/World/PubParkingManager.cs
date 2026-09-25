using UnityEngine;
using System.Collections.Generic;

[System.Serializable]
public class ParkingSlot 
{
    public Transform spot;
    public bool isOccupied;
    public bool isReserved; // 다른 차가 찜했는지 여부
}

public class PubParkingManager : MonoBehaviour
{
    public static PubParkingManager Instance { get; private set; }

    public Transform entranceNode; // 도로에서 공터로 진입하는 경유점
    public Transform exitNode;     // 공터에서 도로로 나가는 출구점
    public List<ParkingSlot> slots = new List<ParkingSlot>();

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public bool TryReserveSlot(out Transform targetSpot, out int slotIndex)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            if (!slots[i].isOccupied && !slots[i].isReserved)
            {
                slots[i].isReserved = true;
                targetSpot = slots[i].spot;
                slotIndex = i;
                return true;
            }
        }

        targetSpot = null;
        slotIndex = -1;
        return false;
    }

    public void OccupySlot(int index)
    {
        if (index >= 0 && index < slots.Count)
        {
            slots[index].isOccupied = true;
            slots[index].isReserved = false;
        }
    }

    public void ReleaseSlot(int index)
    {
        if (index >= 0 && index < slots.Count)
        {
            slots[index].isOccupied = false;
            slots[index].isReserved = false;
        }
    }

    private void OnDrawGizmos()
    {
        // 씬 뷰에서 슬롯의 위치를 노란색 기즈모 박스로 표시
        Gizmos.color = Color.yellow;
        foreach (var slot in slots)
        {
            if (slot.spot != null)
            {
                Gizmos.DrawWireCube(slot.spot.position, new Vector3(2f, 3f, 1f));
                
                // 방향 표시용 (앞면)
                Vector3 forwardPos = slot.spot.position + slot.spot.up * 1.5f;
                Gizmos.color = Color.red;
                Gizmos.DrawLine(slot.spot.position, forwardPos);
                Gizmos.color = Color.yellow;
            }
        }

        Gizmos.color = Color.green;
        if (entranceNode != null) Gizmos.DrawWireSphere(entranceNode.position, 0.5f);
        
        Gizmos.color = Color.blue;
        if (exitNode != null) Gizmos.DrawWireSphere(exitNode.position, 0.5f);
    }
}
