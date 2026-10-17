# Farmtender 작업 안내 (AI 코딩 도구 공용)

Codex, Claude Code 등 AI 코딩 도구가 이 저장소에서 작업할 때 따르는 규칙과 배경입니다.
사람이 읽어도 되도록 썼습니다. 규칙을 바꿀 때는 이 파일 하나만 고칩니다 (`CLAUDE.md`는 이 파일을 불러옵니다).

## 프로젝트

- Unity **6000.4.3f1**, 2D 탑다운 게임. 농사를 지어 자기 펍에 재료를 대는 스타듀밸리 풍 게임.
- 렌더링: URP 2D (Light2D, 블룸). 텍스트: TextMesh Pro.
- 사용자는 한국어로 대화합니다. 답변도 한국어로 합니다.

## 작업 시작 전

1. 최신 코드를 받습니다: `git fetch --prune origin` 후 작업 브랜치를 `git pull`.
   사용자는 윈도우 PC와 맥북 두 곳에서 작업하므로, 다른 컴퓨터에서 올린 커밋이 있을 수 있습니다.
2. **테스트 씬은 코드로 만듭니다.** `Assets/Scenes/Generated/`는 git에서 제외되어 있고, Unity 메뉴
   `Tools > Farmtender > Setup Test Scene (전체)`가 매번 빈 씬에서 전부 다시 만듭니다.
   - 씬 오브젝트를 손으로 고치지 말고 생성 코드(`Assets/Scripts/Editor/TestSceneSetupTool*.cs`)를 고칩니다.
   - 생성 코드나 컴포넌트의 기본값을 바꾸면 씬을 다시 만들어야 반영된다고 사용자에게 알립니다.
   - 메뉴는 이것과 `Tools > Farmtender > Setup Main Menu Scene` 두 개뿐입니다. 다른 메뉴를 늘리지 않습니다.

## 폴더

```
Assets/Scripts/
├── Brewing/      양조: 솥(BoilKettle), 점화 미니게임, 발효통, 이송 기계, 술통 배송(KegDeliverySystem), 바 선반
├── Camera/       CameraController
├── Core/         인터페이스 (IHonkListener, IDrivableCar)
├── Editor/       TestSceneSetupTool (partial 파일 여러 개: Brewery, PubBar, PubWalls, PubNorthDoor,
│                 KegDelivery, Lighting, Roads, Sidewalks, PubCustomers, TabletHud, TabletApps)
├── Farming/      FarmingManager, CropNode, TileIndicator
├── Interaction/  IInteractable, ISecondaryInteractable
├── Inventory/    InventoryManager, ItemData
├── Managers/     TimeManager, MoneyManager, LocalizationManager(+ .Brewing 등 partial)
├── Player/       PlayerController, PlayerInteraction, PlayerCarDriver
├── Save/         SaveManager, GameData (JSON, GameData.version으로 이전 저장 파일 호환)
├── UI/           HUD, 인벤토리, 일시정지, 태블릿(TabletUI, 상점 앱), 안내 문구
└── World/        펍 주차장(PubParkingManager), 펍 손님(PubCustomerManager, PubCustomer), 거위(CanadaGoose), 포탈(TeleportPortal)
    ├── Roads/    차량 AI (아래 참고)
    └── Walking/  행인 AI: 보행 지도(WalkGraph, WalkGraphBuilder), 행인(Pedestrian), 행인 생성기(PedestrianSpawner)
```

## 주요 시스템

### 차량 (World/Roads)

층을 나눠 만들었습니다. 위 층이 아래 층을 씁니다.

| 파일 | 역할 |
|---|---|
| `RoadGraph`, `RoadGraphBuilder` | 도로 지도: 차선, 교차로 안 회전 길(원호), 펍 주차장 출입 자리. 도로 중심선만 주면 자동 생성 |
| `RoadRoutePlanner` | 목적지까지 거칠 차선 찾기 |
| `RoadTraffic` | 앞차 따라가기, 교차로 진입 순서(먼저 온 차 먼저, 길이 안 겹치면 동시), 차선 자리 비었는지 |
| `RoadDriver` (+ `.Obstacles`, `.Maneuver`) | 한 대의 운전 계산. 뒷바퀴 축 기준 자전거 모델, 정지선, 장애물 앞 정지·경적·돌아가기·후진, 차선 밖 움직임 |
| `PubVisit` | 펍 손님: 주차장 진입 → 주차 → 후진 출차 → 출구 정지선 → 도로 합류 |
| `RoadReturn`, `FieldPathPlanner` | 도로 밖에 버려진 차가 길을 찾아 도로로 돌아가 원래 목적지로 감 |
| `RoadCar` | 위 계산을 실제 차(Rigidbody2D)에 적용, 물리 센서, 깜빡이, 플레이어 탑승(IDrivableCar) |
| `RoadCarSpawner` | 진입 지점마다 차 생성, 일부는 펍 손님 |
| `RoadCarModel`, `RoadCarSprite` | 차 모델(그림 폴더 하나)과 차 그림: 돌리지 않고 차가 향하는 방향에 맞는 그림을 고름 |

- `RoadDriver`, `RoadTraffic`, `RoadGraph`, `PubVisit` 등은 물리·Transform을 쓰지 않는 **순수 계산**입니다.
  UnityEngine 타입(Vector2, Mathf)만 흉내 내면 Unity 없이 시뮬레이션으로 검증할 수 있습니다. 이 성질을 유지합니다.
- 예전 차량 코드(`CarAI`, `CarSpawner`, `IntersectionManager`)는 삭제되었습니다. 되살리지 않습니다.

### 맵 배치

- 도로: (0.5, 0.5)에서 만나는 십자 도로, 폭 5칸, 맵 끝 ±40. 우측 통행, 차선은 중심선에서 ±1.25. 정지선은 교차로 중심에서 5.5칸.
- 도보: 모든 도로 양옆에 폭 3칸(타일 3 ~ 5, -3 ~ -5). 횡단보도는 교차로 네 갈래의 정지선 앞(교차로 쪽, 도보 띠와 같은 폭)과
  펍 주차장 입구·출구 통로가 도보를 지나는 곳에 있다. 통로 자리는 도보로 칠하지 않고 차 바닥 그대로 두고 횡단보도 줄만 긋는다.
  주차장 출구 정지선은 그 횡단보도 바로 위(y 6.4). 자리는 `TestSceneSetupTool.Sidewalks.cs` 한 곳에서 정한다.
- 펍 건물은 도보 바로 위(건물 아래쪽 y 6)에 있다. 주차장은 건물과 따로 절대 좌표로 두므로, 건물만 옮길 때 주차장 아래 통로(y 16.05)와의 간격을 확인한다.
- 펍 건물과 주차장 전체는 `TestSceneSetupTool.cs`의 `PubExteriorX` 하나를 기준으로 따라 움직입니다.
  위치를 바꿀 때 개별 좌표를 고치지 말고 이 값을 고칩니다.
- 펍 실내는 (100, 100), 지하 양조장은 (100, 50)에 따로 있고 포탈(TeleportPortal)로 오갑니다.

### 시간, 돈, 저장

- 낮과 밤: `DayNightCycle`이 게임 시각으로 바깥 하늘빛(전역 조명 색·밝기)을 바꾼다. 실내는 자기 조명 그대로.
  시간표(사용자가 정함): 밤 21:00~04:30 남색 0.30, 새벽 04:30~06:00 보라→붉은 주황, 아침 06:00~08:00 주황→흰색, 낮 08:00~16:30 흰색 1.0,
  오후 16:30~18:00 노란빛, 노을 18:00~19:30 붉은 주황(가장 붉게), 저녁 19:30~21:00 보라→남색. 하루는 현실 24분(게임 1분 = 1초).
  차 전조등은 바깥 밝기 0.7 미만에서 켠다. 주차칸에 서 있거나 버려진 동안은 끄고, 다시 출발하거나 플레이어가 타면 켠다.
  전조등 빛은 조명(Light2D)이 아니라 더하기(Additive)로 덧칠하는 노란 빛 그림이다 (탑다운 게임에서 흔한 방식, 사용자가 정함).
  빛 그림은 **바닥 높이(정렬 2, 차·사람 5보다 아래)**에 깔려 차 몸체에 가려진다. 차 그림을 눌러 그리지 않고 월드 좌표 그대로 그린다.
  빛 안의 사람(보행자, 펍 손님, 플레이어)과 다른 차는 `HeadlightReceiver`가 몸 그림 모양의 덧칠을 얹고, 셰이더
  (`Assets/Shaders/SpriteHeadlightReceive.shader`)가 **빛이 닿는 픽셀만** 밝힌다 (발밑 한 점으로 몸 전체를 칠하지 않는다, 사용자가 정함).
  차는 자기 빛을 받지 않는다. 거위·펍 건물은 정렬이 빛보다 아래라 빛 그림이 그대로 겹치는 부분만 밝아진다.
  빛 밝기는 단계로 나누지 않고 **하나로 통일** (줄이 많으면 복잡해 보여서, 사용자가 정함). 모양은 `HeadlightBeamShape` 한 곳.
  빛 방향은 차가 실제로 향하는 각도가 아니라 **보이는 차 그림의 방향(64방향)**에 맞춘다 (그림과 빛이 어긋나 보이지 않게, 사용자가 정함).
  빛은 그림 속 **차 중심축을 연장한 방향**으로, 대각선에서도 늘 차 축에 대칭으로 뻗는다 (사용자가 정함). 축과 시작점은 `car_positions.json`의
  앞 범퍼 자리에서 범퍼 높이(옆을 보는 0번·절반 번호 그림의 범퍼 y)를 뺀 범퍼 밑 바닥 자리로 그림마다 정한다 (바닥 중심 → 범퍼 밑 바닥).
  그림 위 전조등 점은 차가 거의 뒤(화면 위쪽)를 볼 때만 끄고 나머지 방향에서는 양쪽 다 켠다 (그림에 전조등이 보이는데 꺼져 있으면 고장 난 것처럼 보인다). 깜빡이 빛은 세기 0.35, 반지름 1.4로 은은하게. 가로등은 아직 없다 (나중에 넣기로 함).
- 시간: `TimeManager`의 게임 시간. 양조 같은 타이머는 실제 초가 아니라 게임 분(`ElapsedGameMinutes`) 기준입니다.
  태블릿(패드)을 열면 `Time.timeScale = 0`으로 게임이 멈춥니다.
- 돈: `MoneyManager`. 화폐 이름은 "홉달러", 표기는 금액 앞에 작게 `HOP$`.
- 저장: `SaveManager` / `GameData`. 지금 `CurrentVersion = 7`. 임시 파일에 쓴 뒤 교체하고 이전 파일은 `.bak`으로 남깁니다.

### 조작

WASD 이동, E/왼쪽 클릭 상호작용, F/오른쪽 클릭 심기·술 뽑기, R 태블릿, I 인벤토리, ESC 닫기/일시정지,
Space 괭이질, Shift 달리기. 차 안에서는 WASD 운전, Space 핸드브레이크, E 하차.

## 사용자가 정한 설계 (되돌리지 않기)

사용자가 직접 정했거나, 고쳐 달라고 해서 바뀐 것들입니다. 다르게 하는 편이 낫다고 보이면 먼저 말하고, 마음대로 바꾸지 않습니다.

- **작업 방식:** 사용자가 정한 방식은 그대로 따릅니다 (예: "발효통 자체가 선반으로 올라간다"를 별도 술통으로 바꾸지 않는다).
  요구사항이나 문제가 모호하면 추측하거나 임의로 판단해 구현하지 말고, 작업을 진행하기 전에 사용자에게 구체적으로 물어봅니다.
- **요구사항 기록:** 사용자가 요청한 내용 중 중요하고 이후 작업에도 계속 적용해야 한다고 판단되는 설계 결정, 선호, 제약은 이 파일의 알맞은 항목에 기록합니다.
  이후 작업에서도 이 기록 규칙을 계속 적용하고, 기존에 기록된 사용자 요구사항과 설계를 임의로 지우거나 바꾸지 않습니다.
- **조작:** 이동은 WASD만. E/왼쪽 클릭과 F/오른쪽 클릭이 짝. 키보드는 가까운 대상을, 커서는 플레이어 주변 5×5칸 안의 칸을 고릅니다.
  작물과 수확은 커서로만. 고른 대상 표시는 금색.
- **메뉴:** `Tools > Farmtender`에는 씬 생성 메뉴 두 개만 둡니다.
- **캐릭터 그림:** 옆 모습은 오른쪽을 보는 그림만 두고, 왼쪽은 `SpriteRenderer.flipX`로 뒤집어 씁니다.
  달리기는 따로 그리지 않고 걷기 클립을 더 빠르게 재생합니다.
- **차량:**
  - 막히면 경적을 먼저 울리고, 그래도 안 비키면 돌아갑니다. 차선을 마구 넘나드는 추월은 하지 않습니다.
  - 레이더는 가는 길만 봅니다. 회전하는 차는 굽은 길 밖의 물체 때문에 서지 않습니다.
  - 깜빡이: 주차장으로 꺾기 전에 켜고, 주차 중에는 끄고, 출차 방향은 한 번 정하면 바꾸지 않습니다.
  - 펍 손님은 빈 칸이 있으면 지나치지 않고, 가던 통로가 막히면 다른 통로의 칸을 찾아갑니다.
  - 플레이어가 버린 차는 도로로 돌아가 원래 목적지로 갑니다. 길이 전혀 없을 때만 그 자리에 남습니다.
  - 물리: AI가 모는 차는 Kinematic(계산한 자리로 옮김)이고, 플레이어가 모는 동안만 그 차가 Dynamic이 되어 부딪히면 막히고 튕깁니다.
    AI 차까지 Dynamic으로 바꾸지 않습니다 (밀려서 차선·주차칸을 벗어나고 운전 계산이 깨진다).
  - 교차로에는 정지선만 있고 정지 표지판은 없습니다.
  - 펍 주차장의 통로(동쪽 입구, 서쪽 출구, 위·아래 통로)는 포장된 바닥 띠의 한가운데로 다니고 잔디를 밟지 않습니다.
    통로를 옮기면 바닥(`isPubArea`)도 함께 맞춥니다.
  - 차 그림은 방향별 그림(지금 64장. `car_00`이 오른쪽, 번호가 늘수록 시계 반대 방향, 장 수는 파일 개수대로)을 바꿔 보여 주고, 그림 자체를 회전시키지 않습니다.
    그림과 함께 Blender에서 내보낸 `car_positions.json`(프레임별 바닥 중심, 깜빡이, 앞 범퍼 픽셀 자리)을 그대로 씁니다. 그림을 다시 뽑으면 json도 같이 바꿉니다.
  - 차 모델은 `Assets/Sprites/Cars/모델이름/` 폴더 하나에 그림(`car_00.png`~)과 `car_positions.json`을 둡니다 (예: `PickupTruck_Red`, `SedenCar_Blue`).
    폴더를 추가하면 씬을 만들 때 모델로 등록되고, 차가 생길 때마다 모델 중 하나가 무작위로 골라집니다 (비율은 `RoadCarSpawner`의 모델별 `spawnWeight`).
  - 차의 충돌 상자와 운전 계산(범퍼·바퀴 위치)은 모델마다 그림 크기에 맞춥니다 (`RoadCar.SetBodySize`, 씬을 만들 때 그림과 json에서 잼).
    차 크기를 바꾸면 교차로·주차장·합류가 영향을 받으므로 시뮬레이션으로 다시 확인합니다.
- **행인(NPC):** 차처럼 보행 지도(도보 가운데 줄, 횡단보도, 맵 끝, 펍 정문)를 따라 다닌다. 맵 끝에서 나타나 다른 맵 끝으로 가고,
  일부(`PedestrianSpawner.pubChance`, 기본 20%)는 손님이 되어 펍 정문으로 들어가 의자에 앉았다가 나와서 간다.
  도보에서는 진행 방향 오른쪽으로 비켜 걷는다. 지도는 씬의 Walk_Graph 기즈모로 보인다.
- **횡단보도는 항상 사람 우선 (사용자가 정함):** 행인은 다가오는 차를 기다리지 않고 건넌다. 차가 횡단보도를 몸으로 막고 있을 때만 비켜 기다린다.
  차는 횡단보도에 건너는 사람이나 건너려고 기다리는 사람이 있으면 그 앞에서 선다 (사람은 NPC 태그). 사람과 차가 서로를 기다리며 멈추는 일이 없어야 한다.
- **펍 손님(NPC):** 차를 타고 오는 손님도 있다. 주차하면 손님이 내려 주차칸 사이 칸막이 선을 따라 북쪽 문(주차장 쪽)으로 들어가고,
  실내에도 보인다 (바 의자에 앉고, 다 차면 홀에 선다). 다 마시면 같은 길로 차에 돌아와 타고, 그때 차가 출차한다. 모습은 아직 임시 네모.
  횡단보도에서는 사람이 우선이다 (걸어 다니는 NPC를 만들 때 차가 횡단보도 앞에서 서게 한다).
  앞으로 펍 손님이 원하는 음료를 주문하게 만든다 (계획, 사용자가 정함).
- **거위:** 도로 위에 머물지 않고, 차가 오면 미리 비키며, 도로는 차가 없을 때만 건넙니다. 무리는 함께 움직입니다.
- **펍:** 조명은 은은한 펍 분위기 (클럽처럼 번쩍이지 않게). 북쪽(주차장 쪽) 문은 바깥과 실내의 북쪽 벽에서 같은 비율 위치이고 양쪽으로 열리는 문입니다.
- **태블릿:** R 또는 오른쪽 위 태블릿 클릭으로 열고, 그 태블릿이 커지며 패드가 됩니다. 열려 있는 동안 게임 시간이 멈춥니다.
  신호·배터리 표시는 없습니다. 화폐 표기 `HOP$`는 금액보다 작게.

## 코드 규칙

- **주석과 Tooltip은 한국어**로, 주변 코드와 같은 밀도와 말투로 씁니다. 식별자는 영어.
- **화면에 보이는 글자는 코드에 직접 쓰지 않고** `LocalizationManager`에 키로 등록합니다 (한국어와 영어를 함께).
  양조·태블릿 등 새 글자는 `LocalizationManager.Brewing.cs`의 `Add(key, korean, english)` 목록에 넣습니다.
- **새 UI 창을 만들면** 열려 있는 동안 플레이어 입력이 막히도록, 기존 창(`BrewingUIManager.IsOpen`, `TabletUI.IsOpen`,
  `FullInventoryUI`)과 같은 방식으로 `PlayerController`, `PlayerInteraction`, `PlayerCarDriver`의 검사에 추가합니다.
  ESC는 `PauseManager` 한 곳에서 순서대로 처리하므로(인벤토리 → 양조 → 태블릿 → 일시정지), 새 창도 거기에 넣습니다.
- **상호작용 대상**은 `IInteractable`을 구현하고 `Interactable` 레이어에 둡니다 (F 동작은 `ISecondaryInteractable`).
- **사람**(플레이어, 거위 같은 NPC)은 `Player` / `NPC` 태그를 답니다. 차는 이 태그를 보고 사람으로 알아 더 멀리 섭니다.
- Inspector에서 조정할 값은 `[SerializeField]` + 한국어 `[Tooltip]`으로 둡니다.
- `public` 멤버와 `[SerializeField]` 필드의 **이름을 바꾸지 않습니다** (씬과 저장 파일의 값이 깨집니다).
  안 쓰게 된 필드는 지우기 전에 사용자에게 알립니다.
- 저장 형식을 바꾸면 `GameData.version`을 올리고 예전 파일을 읽을 수 있게 합니다.
- 새 `.cs` 파일에는 `.meta`가 필요합니다. Unity가 열려 있지 않은 상태에서 만들었다면 `.meta`도 함께 커밋합니다.
- Unity 6 API: `FindAnyObjectByType` / `FindObjectsByType(FindObjectsInactive.…)`,
  `ContactFilter2D.noFilter`, `Rigidbody2D.linearVelocity`를 씁니다. `GetInstanceID` 같은 폐기 예정 API는 쓰지 않습니다.

## Git 규칙

- 커밋 메시지와 PR 제목·본문은 **영어**로 씁니다.
- 브랜치 이름: `feat/`, `fix/`, `hotfix/`, `refactor/`, `docs/`, `test/`, `chore/` 접두사.
- **머지되지 않은 작업 브랜치가 있으면 새 브랜치를 만들지 말고 그 브랜치에 계속 커밋합니다.**
  주제가 달라도 마찬가지입니다. 그 브랜치가 머지된 뒤에만 새 브랜치를 만듭니다.
- `main`에 직접 커밋하지 않습니다. PR로 머지합니다.
- `docs/base`, `feature/base`, `fix/base`, `test/base`는 기준 브랜치이므로 지우지 않습니다.

## 검증과 보고

- 기본은 Unity 에디터에서 컴파일 오류가 없는지와 실제 동작을 확인하는 것입니다.
- Unity 에디터를 실행할 수 없는 환경이라면:
  - Unity가 만든 `Assembly-CSharp.csproj` / `Assembly-CSharp-Editor.csproj`로 `dotnet build`해 컴파일만 확인할 수 있습니다
    (csproj 안의 Unity 설치 경로가 그 컴퓨터와 맞아야 합니다).
  - 순수 계산 코드는 Unity 타입을 흉내 낸 작은 콘솔 프로젝트로 시뮬레이션해 검증합니다.
- 보고할 때 **Unity에서 실제로 확인했는지 여부를 분명히** 적습니다. 확인하지 못한 것은 확인했다고 하지 않습니다.
- 차량 문제를 볼 때: 씬 화면 기즈모(도로 지도, 차의 경로, 돌아가는 길)와 콘솔 로그
  (`[RoadCar] … 길이 없습니다`, `[RoadCar] … 펍에 들르지 않고 지나갑니다`)에 까닭이 나옵니다.
- 씬을 다시 만들어야 하는 변경이면 그 사실을 알립니다.

