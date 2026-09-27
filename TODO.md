# TODO

## 남은 작업 / 알려진 이슈

### 정리(Cleanup)
- [ ] `Assets/Scripts/Camera/CameraFollow.cs` — `CameraController.cs`와 역할 완전 중복. 실제로 안 쓰인다면 삭제.
- [ ] `Assets/Scripts/World/IntersectionDebugger.cs` — 매초 `intersection_log.txt`를 디스크에 쓰는 디버그용 스크립트. 배포 전 제거 또는 `#if UNITY_EDITOR`로 감싸기.
- [ ] `ItemData.daysToGrow` — 실제 성장은 `CropNode.TARGET_GROWTH_HOURS`(10시간 고정)로 처리돼서 이 필드는 아무 데서도 안 읽힘. 필드 제거 또는 실제 성장 로직에 반영.
- [ ] `CarAI.isReversingExit` — true로 세팅되는 곳이 없는 죽은 필드.
- [ ] `IntersectionManager.GetExitDirection()` — 호출되는 곳 없음.

### 성능
- [ ] `CarAI.RadarTickRoutine()`의 `Physics2D.OverlapCircleAll` / `RaycastAll` 호출에 레이어마스크가 없어서 매 0.15초마다 씬의 모든 콜라이더를 검사하고 GC 할당이 발생함. 차량 수가 늘면 부담이 커짐 — `LayerMask`를 지정해서 범위를 좁히거나, `NonAlloc` 계열 API로 교체 권장.

### 안정성
- [ ] `PlayerInteraction.Update()`가 `EventSystem.current`를 null 체크 없이 사용 — 씬에 EventSystem이 없으면 NRE.
- [ ] `TestSceneSetupTool.SetupTestScene()` ("전체" 재생성)은 실행할 때마다 씬의 모든 오브젝트를 지우고 새로 만들어 fileID가 전부 바뀜. 씬을 손으로 다듬은 뒤에는 재실행하면 그 작업이 다 날아가니 주의. (대안: 씬을 프리팹/개별 오브젝트 단위로 나눠서 부분 재생성 가능하게 리팩터링하면 좋음.)

### 확인 필요 (실기기/빌드 테스트)
- [ ] "새 게임 → 메인메뉴로 나가기 → 이어하기 → 다시 메인메뉴로 나가기 → 새 게임" 왕복을 실제 플레이로 여러 번 반복 테스트. `SceneManager.sceneLoaded` 기반 자동 로드와 인벤토리/시간 리셋이 실제 빌드(에디터 아닌 스탠드얼론)에서도 동일하게 동작하는지 확인.
- [ ] `MainMenuController`의 "환경설정" 패널은 현재 텍스트만 있고("준비중") 실제 설정 UI는 `PauseManager`의 설정 패널과 별개로 존재하지 않음 — 메인메뉴에서도 해상도/언어/볼륨 설정이 필요한지 결정.

### 기능 아이디어 (미결정)
- [ ] 씨앗과 작물이 동일 아이템(`resultCrop = 자기 자신`)인 현재 구조를 유지할지, 씨앗/작물을 분리된 아이템으로 바꿀지 결정 필요.
- [ ] 작물 성장 시간이 전부 10시간 고정 — 작물별 성장 속도 차등화(예: `daysToGrow` 필드를 실제로 활용) 여부 결정.

## 해결됨 (참고용 — 재발 여부 확인 시 참고)

- [x] 메인메뉴 "이어하기" 버튼이 항상 비활성화되던 문제 (저장 파일 경로 불일치)
- [x] 이어하기 시 세이브가 자동으로 로드되지 않던 문제
- [x] E/좌클릭 상호작용이 `GetKey`로 인해 매 프레임 반복 호출되던 문제
- [x] 캐나다 거위의 중복 E키 처리 경로
- [x] 펍 출차 후 교차로 정지선을 무시하던 문제 (`hasCrossed`, `intent`/`spawnDirection` 갱신 누락)
- [x] 펍 출차 후 같은 펍에 재입차하던 루프
- [x] 세이브 불러오기 시 방금 심은 작물이 옛 노드에 잘못 복원될 위험
- [x] 인벤토리/일시정지 ESC 처리가 스크립트 실행 순서에 의존하던 문제
- [x] 차량 스폰마다 텍스처를 새로 생성해 누적되던 메모리 누수
- [x] 조작 가이드 문구와 실제 조작 불일치 (F=심기 미반영, Tab 미매핑)
- [x] `KeyHelpPanel.cs` 인코딩 손상(CP949 → UTF-8)
- [x] 메인메뉴 씬 자기참조로 "새 게임"이 메인메뉴를 다시 로드하던 문제
- [x] "메인메뉴로 나가기"가 실제 씬 전환 없이 플레이 모드만 종료하던 문제
- [x] 메인메뉴 왕복 시 인벤토리/시간이 리셋되지 않던 문제
- [x] 메인메뉴 씬에서 ESC 누르면 `Time.timeScale`이 멈춰버리던 문제
