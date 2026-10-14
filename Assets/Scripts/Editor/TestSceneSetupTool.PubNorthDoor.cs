using UnityEngine;

// 펍의 북쪽(주차장 쪽) 출입구. 바깥 건물의 북쪽 벽과 실내 방의 북쪽 벽에 같은 자리로 문을 낸다.
// 바깥 건물(12칸)과 실내 방(32칸)은 폭이 달라서, 두 벽 모두 왼쪽 끝에서 폭의 같은 비율 지점에 문을 둔다
// (남쪽 문이 양쪽 다 한가운데에 있는 것과 같은 방식). 실내 오른쪽 위에는 바가 있으므로 왼쪽 위 모서리 쪽에 둔다.
public static partial class TestSceneSetupTool
{
    private const float PubNorthDoorFraction = 0.25f; // 북쪽 벽 왼쪽 끝에서 폭의 몇 비율 지점에 문을 낼지 (0 = 왼쪽 끝, 0.5 = 가운데)
    private const float PubNorthDoorWidth = 3f;       // 문 폭 (남쪽 문과 같다)

    private static readonly Color PubDoorColor = new Color(0.2f, 0.1f, 0.05f);       // 남쪽 문과 같은 어두운 갈색
    private static readonly Color PubDoorPanelColor = new Color(0.28f, 0.17f, 0.10f);

    /// <summary>
    /// 북쪽 출입구 한 쌍을 만든다: 바깥 건물 북쪽 벽의 문(주차장 → 펍 안)과 실내 북쪽 벽의 문(펍 안 → 주차장).
    /// </summary>
    private static void BuildPubNorthDoors(Transform pubExterior, Transform pubInterior)
    {
        // ── 바깥: 건물 북쪽 벽. 남쪽 문처럼 건물 안쪽에 붙여 그린다 ──
        Transform building = pubExterior.Find("Building_Visual");
        Vector2 buildingSize = building != null ? (Vector2)building.localScale : new Vector2(12f, 9f);
        float outsideX = -buildingSize.x * 0.5f + buildingSize.x * PubNorthDoorFraction;
        float buildingTop = buildingSize.y * 0.5f;

        GameObject outsideDoor = new GameObject("Door_To_Pub_North");
        outsideDoor.transform.SetParent(pubExterior, false);
        outsideDoor.transform.localPosition = new Vector3(outsideX, buildingTop - 1f, 0f); // 건물 위쪽 가장자리에 붙인다
        outsideDoor.transform.localScale = new Vector3(PubNorthDoorWidth, 2f, 1f);
        outsideDoor.layer = LayerMask.NameToLayer("Interactable");
        SpriteRenderer outsideSr = outsideDoor.AddComponent<SpriteRenderer>();
        outsideSr.sprite = GetOrCreateSquareSprite();
        outsideSr.color = PubDoorColor;
        outsideSr.sortingOrder = 2;
        BoxCollider2D outsideCol = outsideDoor.AddComponent<BoxCollider2D>();
        outsideCol.isTrigger = true;
        outsideCol.size = new Vector2(1f, 1f);
        TeleportPortal toInside = outsideDoor.AddComponent<TeleportPortal>();

        // 펍에서 나왔을 때 서는 자리: 문 바로 위 (주차장 아래쪽 통로 앞)
        GameObject spawnLot = new GameObject("Spawn_Lot");
        spawnLot.transform.SetParent(pubExterior, false);
        spawnLot.transform.localPosition = new Vector3(outsideX, buildingTop + 1.1f, 0f);

        // ── 실내: 북쪽 벽 정면(벽지)에 그린 문. 벽 앞(바닥 끝)에 서서 E를 누르면 나간다 ──
        float insideX = -PubRoomHalfWidth + PubRoomHalfWidth * 2f * PubNorthDoorFraction;
        float wallBase = PubRoomHalfHeight; // 벽 정면이 바닥과 만나는 선

        GameObject insideDoor = new GameObject("Door_To_Lot");
        insideDoor.transform.SetParent(pubInterior, false);
        insideDoor.transform.localPosition = new Vector3(insideX, wallBase, 0f);
        insideDoor.layer = LayerMask.NameToLayer("Interactable");
        // 상호작용 영역: 벽 아래쪽 바닥 끝에 걸쳐 둔다 (벽 안으로는 걸어 들어갈 수 없으므로)
        BoxCollider2D insideCol = insideDoor.AddComponent<BoxCollider2D>();
        insideCol.isTrigger = true;
        insideCol.size = new Vector2(PubNorthDoorWidth - 0.4f, 1.2f);
        insideCol.offset = new Vector2(0f, -0.3f);
        TeleportPortal toLot = insideDoor.AddComponent<TeleportPortal>();

        // 문 그림: 나무 문틀 → 문짝(위아래 두 판) → 손잡이. 벽 장식보다 앞, 플레이어보다 뒤에 그린다
        const float DoorHeight = 3.6f;
        int order = PubWallDecorOrder + 2;
        CreateFrontPiece(insideDoor.transform, "Frame", new Vector2(0f, DoorHeight * 0.5f), new Vector2(PubNorthDoorWidth, DoorHeight), PubWallTrim, order);
        CreateFrontPiece(insideDoor.transform, "Door", new Vector2(0f, (DoorHeight - 0.2f) * 0.5f), new Vector2(PubNorthDoorWidth - 0.4f, DoorHeight - 0.2f), PubDoorColor, order + 1);
        CreateFrontPiece(insideDoor.transform, "Panel_Low", new Vector2(0f, 0.95f), new Vector2(PubNorthDoorWidth - 1f, 1.2f), PubDoorPanelColor, order + 2);
        CreateFrontPiece(insideDoor.transform, "Panel_High", new Vector2(0f, 2.55f), new Vector2(PubNorthDoorWidth - 1f, 1.3f), PubDoorPanelColor, order + 2);
        CreateFrontPiece(insideDoor.transform, "Knob", new Vector2(PubNorthDoorWidth * 0.5f - 0.45f, 1.75f), new Vector2(0.18f, 0.18f), new Color(0.85f, 0.7f, 0.3f), order + 3);
        // 문 앞 발판 (바닥 위)
        CreateFrontPiece(insideDoor.transform, "Mat", new Vector2(0f, -0.45f), new Vector2(PubNorthDoorWidth - 0.6f, 0.7f), new Color(0.35f, 0.15f, 0.12f), -9);

        // 주차장에서 들어왔을 때 서는 자리: 문 앞 바닥
        GameObject spawnInside = new GameObject("Spawn_PubInterior_North");
        spawnInside.transform.SetParent(pubInterior, false);
        spawnInside.transform.localPosition = new Vector3(insideX, wallBase - 1.8f, 0f);

        // ── 두 문을 서로 잇는다. 카메라 설정은 남쪽 문과 같다 ──
        Vector2 interiorCenter = pubInterior.position;
        toInside.targetSpawnPoint = spawnInside.transform;
        toInside.lockCameraBounds = false;
        toInside.targetCameraMin = interiorCenter - new Vector2(PubRoomHalfWidth, PubRoomHalfHeight);
        toInside.targetCameraMax = interiorCenter + new Vector2(PubRoomHalfWidth, PubRoomHalfHeight);
        toInside.targetCameraSize = 10.5f;
        toInside.requireInteractKey = true;
        toInside.promptText = "[E] Enter";

        toLot.targetSpawnPoint = spawnLot.transform;
        toLot.lockCameraBounds = false;
        toLot.targetCameraMin = new Vector2(-40f, -40f);
        toLot.targetCameraMax = new Vector2(40f, 40f);
        toLot.targetCameraSize = 12f;
        toLot.requireInteractKey = true;
        toLot.promptText = "[E] Exit";
    }
}
