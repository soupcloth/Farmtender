# Farmtender

2D 탑다운 농장 시뮬레이션 게임. 농사, 인벤토리, 교통 AI, 펍 주차 시스템, NPC(캐나다 거위) 등을 포함.

- Unity 버전: 6000.4.3f1
- 렌더링: 2D (Tilemap 기반 농지, SpriteRenderer)
- UI: TextMeshPro + uGUI

## 폴더 구조

```
Assets/Scripts/
├── Camera/       카메라 추적 (CameraController가 사용 중, CameraFollow는 미사용 구버전)
├── Core/         공용 인터페이스 (IHonkListener)
├── Editor/       TestSceneSetupTool - Tools>Farmtender 메뉴로 씬 전체를 코드에서 생성
├── Farming/      경작/파종/수확 (FarmingManager, CropNode, HarvestNode, TileIndicator)
├── Interaction/  IInteractable 인터페이스
├── Inventory/    인벤토리(25칸)/퀵바(10칸) (InventoryManager, ItemData, SlotUI)
├── Managers/     TimeManager, LocalizationManager
├── Player/       PlayerController(이동), PlayerInteraction(상호작용/파종/경작)
├── Save/         SaveManager, GameData (JSON 저장, persistentDataPath/SaveData.json)
├── UI/           HUD, 인벤토리 UI, 일시정지 메뉴, 메인메뉴
└── World/        CarAI, CarSpawner, IntersectionManager, PubParkingManager,
                  CanadaGoose, TeleportPortal
```

## 핵심 시스템

### 시간 (`TimeManager`)
실시간 1초 = 게임 1분. 60분→1시간, 24시간→1일, 30일→1개월, 12개월→1년. 새 게임 시 시스템 날짜로 초기화(오전 6시). `DontDestroyOnLoad` 싱글턴.

### 플레이어 (`PlayerController`, `PlayerInteraction`)
- WASD/방향키 이동, Shift 달리기, 부드러운 가속/감속.
- 상호작용 감지: 바라보는 방향(또는 마우스 커서, 제한 거리) 앞 반경 내 `IInteractable` 탐색.
- 키: **E/좌클릭**=상호작용, **F**=씨앗 심기, **Space/우클릭**=괭이질(누르고 있으면 연속 경작).

### 농사 (`FarmingManager`, `CropNode`, `HarvestNode`)
- `groundTilemap`(경작 가능 여부) + `cropTilemap`(경작된 흙) 이중 타일맵.
- 심으면 10시간 고정으로 성장(`CropNode.TARGET_GROWTH_HOURS`), 수확 시 30% 확률로 씨앗 반환.
- `HarvestNode`는 필드에 배치되는 별도 채집 오브젝트(파괴/리스폰/1회용 선택 가능).

### 인벤토리 (`InventoryManager`)
- 25칸 슬롯(아이템+수량) + 10칸 퀵바(아이템을 "가리키는" 단축키 방식).
- 드래그 앤 드롭으로 가방↔가방/가방↔퀵바/퀵바↔퀵바 이동.
- `DontDestroyOnLoad` 싱글턴 — 씬 전환 시에도 유지됨 (새 게임 시작 시 `ResetInventory()`로 명시적 초기화 필요).

### 저장/불러오기 (`SaveManager`)
- `Application.persistentDataPath/SaveData.json`에 플레이어 위치, 시간, 인벤토리, 퀵바, 작물, 경작 타일 저장.
- 아이템은 `Resources/Items/` 에셋 이름으로 저장·복원.
- 메인메뉴 "이어하기" 클릭 → `PlayerPrefs["IsNewGame"]=0` → 게임 씬 로드 → `SaveManager`가 `SceneManager.sceneLoaded`에서 감지해 자동으로 `LoadGame()` 호출.

### 씬 흐름 (`MainMenuController`, `PauseManager`)
- `MainMenuScene` ↔ `SampleScene`(게임 씬) 왕복.
- 일시정지 메뉴의 "메인메뉴로 나가기"는 실제로 `SceneManager.LoadScene("MainMenuScene")`.
- `TimeManager`/`InventoryManager`/`SaveManager`/`PauseManager`/`LocalizationManager`는 `DontDestroyOnLoad` 싱글턴 — 씬을 오가도 오브젝트 자체는 파괴되지 않으므로, "새 게임"은 상태를 **명시적으로 리셋**해야 함(인벤토리/시간 처리됨).

### 교통 AI (`CarAI`, `CarSpawner`, `IntersectionManager`, `PubParkingManager`)
- 상태 머신: `Drive → WaitIntersection → Turn → Drive`, 손님 차는 `EnterPub → Parked → ExitPub → Drive` 추가.
- 교차로는 좌표 하드코딩(중심 `(0.5, 0.5)`), 정지선에서 0.8초 이상 대기한 차 중 최장 대기 차 우선. 회전차는 교차로가 완전히 빌 때만 단독 진입, 직진차는 맞은편 직진차와만 동시 진입.
- 부채꼴(30°) + 좌우 모서리 레이캐스트로 전방 장애물 감지, 막히면 경적(`IHonkListener` 구현체가 반응 — 현재는 거위만).
- 펍 입/출차는 Catmull-Rom 스플라인(입차) / 2차 베지어(출차 합류) 경로로 이동.
- **주의**: `GiveRightOfWay()`의 회전 커브 계산은 `intent`/`spawnDirection` 필드를 기준으로 함 — 차량 상태가 스폰 시점과 달라지는 경로(펍 출입 등)를 추가할 때는 이 두 필드를 반드시 그 시점 값으로 갱신해야 함(과거 버그 원인).

### NPC (`CanadaGoose`)
상태 머신(Wander/Rest/ReturnToLeader/Flee/Interacting), 리더 추종형 무리 AI. 상호작용은 `PlayerInteraction`의 `IInteractable` 경로 하나로 처리(자체 E키 처리 중복 로직은 제거됨).

## 에디터 도구 (`Tools > Farmtender`)
- **Setup Test Scene (전체)**: 게임 씬을 코드로 완전히 재생성(농지, 플레이어, 카메라, 펍, 차량 시스템, HUD 등). 실행하면 기존 씬 오브젝트가 삭제되고 새로 만들어져 **모든 오브젝트의 fileID가 바뀜** — 씬을 손으로 다듬은 뒤에는 재실행 주의.
- **Setup Main Menu Scene**: `MainMenuScene.unity`를 코드로 생성, 현재 활성 씬 이름을 게임 씬으로 자동 연결(단, 이미 MainMenuScene이 열려있으면 자기 자신을 참조하는 버그가 있었어서 가드 추가됨).

## 알아두면 좋은 설계 특이사항
- `ItemData`(씨앗/작물)는 `resultCrop`이 보통 자기 자신을 가리킴 (씨앗=작물 동일 아이템).
- 인벤토리 퀵바는 "슬롯"이 아니라 "아이템 참조" 방식이라, 아이템이 다 떨어지면 단축키도 자동 해제됨.
- 상호작용/파종/경작 입력은 모두 `Time.timeScale == 0`(일시정지) 또는 인벤토리 열림 상태에서 비활성화됨.
