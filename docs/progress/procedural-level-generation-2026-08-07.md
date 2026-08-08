# 절차적 레벨 생성 진행 기록

## 문서 정보

- 문서 상태: DUNGEON-018 최종 검증 완료 / DUNGEON-019 루트 통합·집중·수동 검증 완료, 전체 회귀 기준 실패 분리
- 버전: 1.5.2
- 큰 기능 단위: 절차적 레벨 생성
- 최초 작성일: 2026-08-07
- 최종 수정 시간: 2026-08-08 12:23 KST
- 담당자: 이서영
- 필수 공유 대상: 민정기 (액션 모드 절차 레벨 시각·충돌 회귀 검토)
- 관련 브랜치 또는 작업 범위: `bugfix/temple-wall-inward-collapse`, root-validated delivery
  `f42c9e7219b8ccc0efe80adfb069915fd878496a`, Task-ID
  `temple-wall-inward-collapse-fix`, DUNGEON-018 / U1~U3 후속 방향·무늬 연속성 수정;
  `feature/procedural-minimap-navigation-v2`, Task-ID `procedural-minimap-navigation-v2`,
  DUNGEON-019 후보 통합, Game·Dev Scene authoring과 루트 Unity 집중 검증

## 변경 파일과 구현 내용

- 구현·테스트 변경 범위:
  - `Assets/Scripts/GameFlow/ProceduralLevel/ProceduralWallVisualPolicy.cs`
  - `Assets/Scripts/GameFlow/ProceduralLevel/ProceduralLevelTheme.cs`
  - `Assets/Scripts/GameFlow/ProceduralLevel/ProceduralLevelMaterializer.cs`
  - `Assets/Tests/EditMode/ProceduralWallVisualPolicyTests.cs`
  - `Assets/Tests/PlayMode/ProceduralLevelGeometryPlayModeTests.cs`
- `ProceduralWallVisualPolicy`가 `DungeonFloorPlan`, 생성 Seed와 확정 튜닝으로 순수하고
  결정론적인 벽 시각 계획을 만든다.
- 벽 역할은 Basic=`temple_wall_0`, Crack=`temple_wall_1`, Moss=`temple_wall_2`,
  Collapsed=`temple_wall_3`, Pillar=`temple_wall_4`, LargeHole=`temple_wall_5`로 고정했다.
- 확정 튜닝은 노후 외곽 벽 24%, 군집 4~8셀, 군집 Crack:Moss:Collapsed 5:3:1,
  군집 밖 Basic:Crack:Moss 90:6:4, `LargeHoleCoverage=0.0005`(0.05%),
  `PillarRoomCoverage=35%`다.
- `ProceduralLevelTheme`는 여섯 타일 이름과 순서를 검증하고 잘못된 구성은 fail-fast한다.
- `ProceduralLevelMaterializer`는 기존 벽 Tilemap에 역할을 투영하고 Collapsed 셀에만
  `WallUnderlayTilemap`을 만든다. 언더레이 sorting order는 `-5`, 벽은 `-4`다.
- Collapsed·LargeHole의 열린 면은 북·남·동·서 모든 벽에서 방 안쪽을 향하며, 같은 벽면의
  Basic·Crack·Moss와 full right/up/anchor basis를 맞춰 벽돌 무늬가 연속된다.
- floor visual인 Collapsed underlay는 벽 회전·반사를 적용하지 않고 world-aligned로 유지한다.
- floor/wall geometry, `WalkableCells`, 내부 장애물, Collider, 출입구와 예약 셀은 변경하지 않았다.
- 코드 리뷰 후 Crack·Moss 각각의 cluster·군집 밖 경계를 합친 전체 4방향 연결 성분을
  최대 3셀로 제한하는 결정론적 후처리와 강제 경계 fixture를 추가했다.
- 공식 문서 묶음으로 `CONTENT_DATA.md`, `TECH_ARCHITECTURE.md`, `TEST_PLAN.md`,
  `DEVELOPMENT_PLAN.md`를 같은 변경 범위에서 동기화했다.

## DUNGEON-019 후보 구현

- 모든 visited 방과 각 visited 방의 direct neighbour를 합친 1-hop frontier를 계산한다.
  실제 graph edge의 양 끝이 visible이고 최소 한쪽이 visited인 경우만 전체 corridor
  geometry를 표시해 preview-preview edge와 2-hop 구조를 숨긴다.
- 미방문 일반 방은 기존 `?`를 유지하고 Boss는
  `boss_warlord_idle_sheet.png`의 `boss_warlord_idle_0`, SafeChest는
  `reward_chest.png`를 사용하는 자식 `Image`로 구분한다. 방문 revision에는 의미 이미지를
  제거하고 visited silhouette만 남긴다.
- `ProceduralMinimapPresenter`의 기존 serialized `Text` 필드와 `ConfigureUi` signature를
  유지했다. player marker의 부모 Text는 빈 값이고 `UI/Skin/Knob.psd`를 사용하는 12×12
  원형 `PlayerDot`이 위치만 표시한다.
- `ActionBattleController.ActiveRoom != null`인 전체 기간에 미니맵을 숨기고 null이 되는
  첫 표시 frame에 최신 플레이어 위치와 탐색 snapshot을 복원한다.
- `ProceduralLevelSceneBuilder`에 현재 열린 Game 또는 Dev Scene의 기존 marker hierarchy만
  멱등 보정하는 root 전용 authoring entry를 추가했다. 루트에서 이 명령을 Game과 Dev Scene에
  각각 적용하고 저장했다.
- 정책·frozen interface·Game/Dev 구조·PlayMode 기대값을 승인된 EditMode·PlayMode 테스트에
  반영했다. 컴파일 오류로 확인된 namespace와 Unity `Object` 모호성을 수정했고,
  reinforcement가 남아 있는 동안 `ActiveRoom`이 유지되는 실제 전투 종료 수명주기에 맞춰
  PlayMode 검증을 보강했다.

## DUNGEON-019 루트 Unity 검증 결과

- 검증 환경: Unity `6000.5.4f1`, Unity CLI `1.0.0-beta.3`, Pipeline `0.4.0-exp.1`.
- 최종 대상 Scene: `Assets/Scenes/Game.unity`, 보조 회귀 Scene:
  `Assets/Scenes/Development/Dev_ProceduralLevel.unity`.
- Game과 Dev Scene 모두 Boss marker는 `boss_warlord_idle_0`, SafeChest marker는
  `reward_chest`, player marker는 12×12 원형 `PlayerDot`으로 연결했다. 의미 이미지의
  raycast는 비활성이고 미방문 일반 방의 `?` 표현은 유지한다.

| 검증 항목 | 현재 결과 |
|---|---|
| 재컴파일 | `completed`, `failed=false` |
| EditMode `ProceduralMinimapPolicyTests` | 13/13 통과 |
| EditMode `RoomExplorationStateTests` | 5/5 통과 |
| EditMode `ProceduralLevelSceneStructureTests` | 3/3 통과 |
| PlayMode `ProceduralLevelScenePlayModeTests` | 10/10 통과 |
| 전체 EditMode | 1241/1242 통과, `enemy.monk` 기대 체력 60과 main 자산 값 40의 기존 불일치 1건 |
| 전체 PlayMode | 205/224 통과, weapon mapping·Card UI·M3·MVP validation·card-removal input의 latest-main 계열 19건 실패 |
| 구조·serialized reference | Game·Dev의 Boss/SafeChest/Player 이미지, 크기, sprite, raycast 상태 확인 |
| 코드 리뷰 | primary/actionable finding 없음; authoring 명령 자동 멱등성 검증은 testing gap으로 기록 |
| 최종 유휴 Console | Error 0, Editor ready·Play Mode stopped, Game active/loaded/clean |
| 실제 Game 미니맵 수동 확인 | 사용자 확인 PASS; 탐색·의미 이미지·player dot이 정상 표시됨 |

- 전체 EditMode 단일 실패는 `origin/main`의 `Enemy_BarrierMonk.asset`도 MaxHealth 40인 상태에서
  테스트가 60을 기대하는 기준 불일치로 재현된다.
- 전체 PlayMode 19건은 미니맵·절차 geometry·combat 범위가 아니라 weapon mapping,
  CardHandPresenter/CardView, M3 integration, MVP validation Scene과 card-removal input의
  latest-main 기준 실패다.
  집중 미니맵 PlayMode 10/10은 이후 최종 코드 정리 상태에서 다시 통과했다.
- 코드 리뷰는 correctness, project standards, testing, maintainability, adversarial 관점으로
  수행했다. 외부 모델 리뷰는 코드 외부 전송 승인이 없어 시작하지 않았고 로컬 adversarial
  fallback으로 대체했다.

## DUNGEON-018 Inspector와 기존 연결

- 새 수동 Inspector 연결은 없다. `Game.unity`의 기존 Temple theme 벽 배열 여섯 항목을
  역할 이름과 순서로 검증해 사용한다.
- 기존 floor·wall Tilemap과 Collider 배선은 유지한다. 언더레이는 runtime 생성 시
  materializer가 준비 root 아래에 생성하고 기존 원자적 준비·교체 수명주기를 따른다.

## DUNGEON-018 최종 Unity 검증 기준과 결과

루트가 exact 12/12 overlay로 검증한 코드 후보는
`fe81ae7a23c365f5fc0dded8738169d805f1b3ee`이며, 문서 정규화까지 포함해 확정한
root-validated delivery HEAD와 `validation_commit`은
`f42c9e7219b8ccc0efe80adfb069915fd878496a`이다.

- 검증 환경: Unity `6000.5.4f1`.
- 최종 Scene: `Assets/Scenes/Game.unity`, active/loaded/clean.
- 검증 입력: Seed 42.

| 검증 항목 | 최종 결과 |
|---|---|
| exact candidate overlay | 12/12 적용, `fe81ae7a23c365f5fc0dded8738169d805f1b3ee` 일치 |
| 재컴파일 | `completed`, `failed=false` |
| EditMode `ProceduralWallVisualPolicyTests` | 17/17 통과 |
| PlayMode 단일 `Materialize_TilemapsAndPhysicsUsePlanCellsAndBounds` | 1/1 통과 |
| PlayMode `ProceduralLevelGeometryPlayModeTests` | 6/6 통과 |
| Console | Error 0, Exception 0 |
| Scene 상태 | `Game.unity` active/loaded/clean |
| Seed 42 북쪽 inward-South 근접 시각 | 1920x1080 PASS, 인접 Basic wall basis 연속·붕괴부 방 안쪽 |
| Seed 42 서쪽 inward-East 근접 시각 | 1920x1080 PASS, 인접 Basic wall basis 연속·붕괴부 방 안쪽 |

- 이전 최종 기록 `b2fc047e49a1f9d6dca423d127b306a008ef9107`의 관련 회귀 75/75,
  Seed 42 벽 수와 1280x720·1920x1080 시각 결과는 방향·무늬 연속성 후속 수정 전의
  역사적 검증이다. 현재 candidate의 최종 PASS나 `validation_commit`으로 사용하지 않는다.
- 과거 후보 `9f906aa4af4cc778c509ed383c86b189f375c7bb`와 `4c5c774` 역시 구현 과정의
  이력이며 현재 최종 검증 결과가 아니다.

## 수동 시각 검증

- Seed 42에서 북쪽 inward-South와 서쪽 inward-East 대상을 각각 1920x1080 근접 캡처로
  검토했다. 두 방향 모두 파손 셀의 남은 벽돌 무늬가 인접 Basic wall basis와 이어지고,
  Collapsed·LargeHole의 열린 면이 방 안쪽을 향해 PASS했다.
- 캡처는 루트의 로컬 review bundle에서 검토했으며 공식 문서에는 절대 로컬 경로를 기록하지 않는다.
- 남쪽 inward-North와 동쪽 inward-West, underlay world X/Y basis는 같은 Seed 42의
  `ProceduralLevelGeometryPlayModeTests` 6/6 및 단일 materialization test 1/1로 회귀 확인했다.
- 기존 양 해상도 캡처와 `game-0p05-*` 결과는 이전 후보의 역사적 시각 근거이며 현재
  `fe81ae7`의 최종 근접 시각 근거로 사용하지 않는다.

## DUNGEON-018 상위 명세 변경

- 해당 없음. 이번 갱신은 확정된 구현·검증 현황만 기록하며 게임 규칙, 상태 전환,
  아키텍처 또는 콘텐츠 수치를 변경하지 않는다.

## DUNGEON-019 상위 명세 변경

- `GAME_DESIGN.md`, `GAME_STATE_FLOW.md`, `TECH_ARCHITECTURE.md`, `TEST_PLAN.md`,
  `DEVELOPMENT_PLAN.md`를 visited frontier, edge privacy, 의미 이미지, `ActiveRoom` 가시성,
  Game 최종 권위와 Dev 보조 회귀 계약으로 동기화했다.
- 전투 수치, 콘텐츠 수치, 카드 효과, 방 topology·geometry·Collider·안개 공개 규칙은
  변경하지 않았다.

## 미실행 항목과 남은 위험

- DUNGEON-019의 `validation_commit`은 pending이다. 현재 HEAD 뒤에 Scene·테스트·progress
  변경이 남아 있어 exact delivery identity Gate를 충족하지 않는다.
- 자동 캡처는 Screen Space Overlay Canvas를 포함하지 않았지만 사용자가 실제 Game에서
  탐색·의미 이미지·player dot이 정상 표시되는 것을 수동 확인했다. 1280×720·1920×1080
  각각의 독립 캡처 증거는 남기지 않았다.
- Test Runner가 만든 무관한 두 Font SDF asset과 `TimeManager.asset` 변경은 사용자 승인 후
  현재 HEAD로 복원해 기능 diff에서 제거했다. Performance Test 설정 4개 경로도 HEAD와 일치한다.
- authoring 명령을 두 Scene에 적용해 결과 구조는 검증했지만, 명령을 자동 호출하고 두 번째 실행의
  dirty 여부까지 증명하는 EditMode Editor 테스트는 없다.
- 전체 실패 테스트와 의도적으로 주입한 exception 이력을 검토한 뒤 Console을 정리했고,
  최종 유휴 조회는 Error 0건이다. 다만 전체 suite 실패 자체는 별도 regression Gate 실패로 유지한다.
- Web 빌드와 브라우저 검증은 실행하지 않았으며 승인된 DUNGEON-019 계획 범위에는 포함되지 않았다.
- 시각 리뷰 범위는 Seed 42의 북쪽·서쪽 1920x1080 근접 검토다. 다른 Seed·카메라 구성의 미술 다양성은
  이후 콘텐츠 조정 시 별도로 표본화할 수 있다.
- 벽 역할은 시각 전용이므로 향후 sprite나 tuning 변경에서도 geometry·Collider 불변과
  `Game.unity` 실제 진입 경로 검증을 유지해야 한다.

## 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 1.5.2 | 2026-08-08 12:23 KST | 이서영 | exact HEAD 전체 PlayMode 재실행 205/224와 card-removal input 포함 19건 실패, Test Runner 생성물 복원 기록 |
| 1.5.1 | 2026-08-08 12:11 KST | 이서영 | 실제 Game 미니맵 수동 표시 PASS와 전체 회귀 19건의 별도 기준 불일치 분리 기록 |
| 1.5.0 | 2026-08-08 10:30 KST | 이서영 | DUNGEON-019 Game·Dev authoring, 컴파일, 집중 13/13·5/5·3/3·10/10, 전체 suite 기준 실패, 구조 참조와 미완료 시각·Console·delivery Gate 기록 |
| 1.4.0 | 2026-08-07 18:46 KST | 이서영 | DUNGEON-018 root-validated `f42c9e7` 보존과 DUNGEON-019 visited frontier·특수 방 의미 이미지·ActiveRoom 후보 구현 및 루트 Game Unity 검증 대기 상태 통합 |
| 1.3.0 | 2026-08-07 18:14 KST | 이서영 | fe81ae7 exact overlay의 compile·Console·17/17·1/1·6/6 및 Seed 42 북·서 근접 시각 PASS 기록, b2fc047 결과 역사화 |
| 1.2.1 | 2026-08-07 08:55 KST | 이서영 | 방향 안전성 보정 이후 최종 캡처 명시와 과거 game-0p05 캡처 이력 분리 |
| 1.2.0 | 2026-08-07 08:50 KST | 이서영 | b2fc047 최종 검증 기준, 관련 회귀 75/75, Game Seed 42 수치, 두 해상도 시각·correctness/testing PASS 기록 |
| 1.1.0 | 2026-08-07 07:12 KST | 이서영 | 전역 Crack·Moss 연결 성분 수정과 9f906aa 코드 검증·646fb8e delivery identity·pending validation 분리 |
| 1.0.0 | 2026-08-07 06:42 KST | 이서영 | DUNGEON-018 구현, 최종·직전 후보 검증 귀속, Game Seed 42 및 두 해상도 수동 시각 결과 기록 |
