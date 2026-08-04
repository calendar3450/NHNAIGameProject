# 1층 튜토리얼 안내 진행 기록

## 문서 정보

| 항목 | 내용 |
|---|---|
| 문서 상태 | 구현·자동 검증 완료 · 인게임 수동 확인 대기 |
| 버전 | 1.0.0 |
| 큰 기능 단위 | 1층 튜토리얼 안내 배너 |
| 최초 작성일 | 2026-08-03 |
| 담당자 | JK.Min |
| 관련 브랜치 또는 작업 범위 | `claude/tutorial-level-design-13b374` |

## 설계 결정

- 별도 튜토리얼 씬을 만들지 않고 **1층(RunProgress.CurrentFloor == 1)을 튜토리얼로 취급**한다.
  - 층 이동이 같은 씬 재로드(FloorPortal → SceneReloader)이므로 1층만 다르게 동작시키는 것이
    씬 복제 없이 가장 저렴하다. `CardDuelRunner.CanChooseStarterDeckProfile`의 1층 전용
    스타터 덱 선택이 같은 패턴의 선례다.
  - 이후 실제 층 콘텐츠가 생기면 2층부터를 교체하면 되므로 작업이 버려지지 않는다.
- 안내는 **강제 없이 배너 문구로만** 진행한다. 방 진행 이벤트(입장·클리어)를 단계로 환산해
  상단 배너에 조작·목표를 띄우고, 숙련자는 무시하고 그대로 플레이할 수 있다.
- 판정 로직은 TECH 25.3 컨벤션대로 순수 클래스(`TutorialProgression`)로 분리해
  EditMode 테스트를 붙였다.

## 구현 범위

- `Assets/Scripts/GameFlow/TutorialProgression.cs` (신규)
  - `TutorialStep` 7단계: Movement → FirstCombat → RewardPickup → CardModeIntro →
    BossApproach → BossFight → Portal.
  - 방 입장/클리어 인덱스 → 단계 환산(`StepForRoomEntered/Cleared`), 단조 전진(`TryAdvanceTo`),
    단계별 한국어 안내 문구(`GetHint`), 카드 모드 중 우선 문구(`CardModeHint`).
- `Assets/Scripts/GameFlow/TutorialFlowController.cs` (신규)
  - 1층에서만 활성화, 2층부터 자동 비활성. `ActionBattleController._rooms` 순서와 같은
    방 목록의 `OnPlayerEntered`/`OnCleared`를 구독해 단계를 전진시킨다.
  - 카드 모드(`BattleMode.CardMode`) 중에는 카드 조작 안내를 우선 표시하고,
    패배(`BattleResult.Defeat`) 시 배너를 숨겨 게임 오버 연출에 양보한다.
- `Assets/Editor/TutorialScenePatcher.cs` (신규)
  - 메뉴 `Game/Setup/16. Patch Tutorial into Integration Scene`.
  - CardModeUiScenePatcher와 같은 델타 전용 패처: ActionHUD 캔버스에 상단 배너
    `TutorialBannerText`(나눔고딕 SDF)를 추가하고 `TutorialFlow` 오브젝트에 컨트롤러를
    붙여 `_battle`/`_rooms`/`_bannerText`를 배선한다. 반복 실행 멱등.
  - `_rooms`는 `ActionBattleController._rooms`를 그대로 읽어 전투 순서를 보존하며,
    마지막 방이 보스 방이 아니면 아무것도 바꾸지 않고 중단한다.
  - 배치 실행용 `PatchIntegrationSceneBatch` 진입점 제공 (`-executeMethod`).
- `Assets/Tests/EditMode/TutorialProgressionTests.cs` (신규) — 단계 전이 11케이스.
- `Assets/Scenes/Development/Dev_Integration.unity` — 패처 적용으로 배너·컨트롤러 추가.

## 단계 ↔ 이벤트 매핑

| 단계 | 트리거 | 배너 문구 요지 |
|---|---|---|
| Movement | 1층 시작 | WASD 이동 · 마우스 조준 · 좌클릭 사격 · 우클릭 대시 |
| FirstCombat | 전투1(Room2) 입장 | 좌클릭 사격, R 재장전 |
| RewardPickup | 전투1 클리어 | 보상 상자 개봉·선택 |
| CardModeIntro | 전투2(Room3) 입장 | TAB 카드 모드 (방마다 첫 1회 즉시, 복귀 후 20초) |
| BossApproach | 전투2 클리어 | 보스 방 예고 |
| BossFight | 보스(Room4) 입장 | 대시 회피·카드 모드 활용 |
| Portal | 보스 클리어 | 포탈 → 2층부터 본 게임 |
| (오버레이) | 카드 모드 중 | 카드 클릭 사용, 3턴+에너지 3 → TAB 복귀 |

## 검증 결과

| 검증 | 현재 결과 | 근거 |
|---|---|---|
| Unity 컴파일 | 통과 (error CS 0건) | Unity 6000.5.4f1 배치 모드 |
| 전체 EditMode | 786/786 통과 | 신규 TutorialProgressionTests 14케이스 포함 |
| 씬 패치 적용 | 통과 | PatchIntegrationSceneBatch 배치 실행, 방 3개 배선 |
| 씬 diff 범위 | 순수 추가 189줄, 삭제 0줄 | 배너·컨트롤러 오브젝트만 추가, 기존 오브젝트 무변경 |
| 참조 배선 | 통과 | `_battle`/`_rooms`(3)/`_bannerText` 모두 실제 fileID 연결 확인 |
| 인게임 수동 플레이 | 미실행 | 에디터에서 1층 진행하며 배너 문구 전환 확인 필요 |

## 1회 완료·스킵 (1.1.0 추가)

- 배너 하단에 항상 `T: 튜토리얼 안내 끄기` 안내가 붙는다. T를 누르면 즉시 배너가 꺼지고
  완료로 기록된다 (입력맵과 무관하게 동작 — 카드 모드·보상 중에도 가능).
- 보스 방 클리어(Portal 단계 도달) 시 완료로 기록된다. 이번 런의 포탈 안내는 유지되고,
  다음 런부터 배너가 나오지 않는다.
- 저장은 `PlayerPrefs["Game.Tutorial.Completed"]` — 앱을 껐다 켜도 유지된다.
- 초기화: 에디터 메뉴 `Game/Setup/17. Reset Tutorial Completion`.
- 카드 모드 안내 문구를 실제 동작(방 입장 시 1회 즉시 진입 가능 — `GrantCardModeCooldownBypass`)에
  맞게 수정했다. 기존 문구는 20초 대기가 항상 필요한 것처럼 읽혔다.

## 남은 항목 / 후속 제안
- 빌드 설정 0번 씬이 빈 `SampleScene`이라 실제 빌드가 빈 화면으로 부팅되는 문제는
  본 작업 범위 밖으로 별도 처리 필요.
