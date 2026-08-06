# 전투 난이도·적 배치 개선 진행 기록

## 문서 정보

- 문서 상태: 구현 및 필수 검증 완료
- 버전: 1.1.2
- 큰 기능 단위: 전투 난이도·적 배치 개선
- 최초 작성일: 2026-08-06
- 최종 수정 시간: 2026-08-07 00:01 KST
- 담당자: 이서영
- 필수 공유 대상: 민정기
- 관련 브랜치 또는 작업 범위: `feature/combat-difficulty-enemy-placement`, 적 등장 예산·반복 증원, U1-U5 공유 catalog·Dev 전환·실제 Game 승격·집중 검증·공식 문서 동기화

## 이번 변경 범위

- 5단계 방 크기와 Early/Mid/Late 진행도에 따른 전체 적 예산을 아래 첫 플레이테스트 기준값으로 조정했다.

| 방 크기 | Early | Mid | Late |
|---|---:|---:|---:|
| 초소형 | 8 | 11 | 14 |
| 소형 | 9 | 12 | 16 |
| 중형 | 11 | 14 | 18 |
| 대형 | 12 | 16 | 21 |
| 초대형 | 14 | 18 | 24 |

- 전체 적 상한은 24체, 파동 분할상 예상 동시 생존 상한은 12체로 고정했다.
- 화면 밖 적 표시기 pool 30개는 적 예산과 독립된 시각 여유 용량이므로 유지했다.
- `Planned`와 `Rearming`의 모든 증원이 초기 파동에서 계산한 같은 고정 생존 임계값을 재사용하는 현재 상태기 동작을 공식 계약과 테스트로 고정했다.
- 카드 모드 처치로 예약된 첫 증원은 실제 `BattleModeController` 정리·액션 복귀 경로에서 한 파동만 소환되고, 두 번째 증원은 첫 증원 뒤의 새 처치가 같은 임계값을 만족할 때만 소환됨을 검증했다.
- 화력, 적 공격력, 투사체 수치, 파동 비율, 방 크기 경계, 적 구성 규칙은 변경하지 않았다.
- 후속 승인 범위에서 `NormalEnemyEncounterCatalog.asset`을 Game과 Dev의 공유 콘텐츠 원천으로
  추가하고 `Assets/Scenes/Game.unity`에 기존 시스템을 보존하는 선택적 delta 승격을 완료했다.
- 실제 플레이 흐름은 `MainMenu → Tutorial → Game`이며 Development Scene은 개발자 테스트
  전용이다. Boss 보상 완료 뒤 `FloorPortal → AdvanceFloor()` 정확히 1회 → Game 단일 reload
  → 다음 절차 층으로 이어지며 현재 `GameClear`는 추가하지 않았다.

## 변경 파일

### 런타임·데이터

- `Assets/Scripts/GameFlow/NormalEnemyEncounterSettings.cs`
- `Assets/Scripts/GameFlow/NormalEnemyEncounterTuning.cs`
- `Assets/Scripts/GameFlow/NormalEnemyEncounterCatalog.cs`
- `Assets/Scripts/GameFlow/ProceduralLevel/ProceduralLevelCoordinator.cs`
- `Assets/ScriptableObjects/Combat/NormalEnemyEncounterSettings.asset`
- `Assets/ScriptableObjects/Combat/NormalEnemyEncounterCatalog.asset`
- `Assets/Editor/ProceduralLevelSceneBuilder.cs`
- `Assets/Editor/ProceduralCombatPromotionSceneSetup.cs`
- `Assets/Scenes/Development/Dev_ProceduralLevel.unity`
- `Assets/Scenes/Game.unity`

### 테스트

- `Assets/Tests/EditMode/NormalEnemyEncounterPolicyTests.cs`
- `Assets/Tests/EditMode/EnemyWaveCompositionPolicyTests.cs`
- `Assets/Tests/EditMode/ProceduralFloorPacingTests.cs`
- `Assets/Tests/EditMode/RoomReinforcementStateMachineTests.cs`
- `Assets/Tests/EditMode/NormalEnemyEncounterCatalogTests.cs`
- `Assets/Tests/EditMode/ProceduralLevelSceneStructureTests.cs`
- `Assets/Tests/EditMode/ProceduralCombatPromotionSceneStructureTests.cs`
- `Assets/Tests/EditMode/OffscreenEnemyIndicatorMathTests.cs`
- `Assets/Tests/EditMode/RunProgressTests.cs`
- `Assets/Tests/PlayMode/ProceduralRoomCombatPlayModeTests.cs`
- `Assets/Tests/PlayMode/ProceduralCombatPromotionPlayModeTests.cs`
- `Assets/Tests/PlayMode/MainMenuPlayModeTests.cs`

### 공식 명세

- `docs/CONTENT_DATA.md`
- `docs/COMBAT_RULES.md`
- `docs/GAME_DESIGN.md`
- `docs/GAME_STATE_FLOW.md`
- `docs/TECH_ARCHITECTURE.md`
- `docs/DEVELOPMENT_PLAN.md`
- `docs/TEST_PLAN.md`

## 구현 내용

- 코드 기본값과 기존 `NormalEnemyEncounterSettings.asset`의 15개 예산을 같은 8~24 표로 동기화했다.
- 직렬화 자산을 직접 로드해 코드 기본값의 15개 예산·파동 분할과 일치하는지, `IndicatorPoolCapacity`가 30인지 검증하는 EditMode 계약 테스트를 추가했다.
- 2회 증원에서 첫 증원 뒤에도 고정 임계값 초과 처치를 거절하고 경계 이하의 새 처치만 두 번째 증원을 확정하는 상태기 테스트를 강화했다.
- 카드 모드 통합 테스트가 상태를 직접 바꾸지 않고 실제 `BattleModeController`의 카드 정리·액션 복귀 seam을 통과하도록 강화했다.
- 프로덕션 증원 상태기는 이미 확정 계약과 일치해 변경하지 않았다.
- `NormalEnemyEncounterCatalog.asset`은 Early/Mid/Late pool membership과 일반 적·Boss prefab
  연결만 소유한다. 안정적인 ID와 고정형·이동형 분류는 `EnemyData`, 투사체 가능 여부는
  `ActionList`에서 파생하며 `NormalEnemyEncounterSettings.asset`은 밸런스 조정 원천을 유지한다.
- Coordinator는 catalog에서 runtime profile·prefab map을 만들고 잘못된 연결을 fail-closed한다.
- Game 전용 멱등 delta patcher는 settings/catalog를 연결하고 `ActionHUD` 아래 비활성
  `M3CardBattlePanel` 바로 앞에 `OffscreenEnemyIndicators`를 추가했다. Camera에는 없을 때만
  `AudioListener` 하나를 추가하고 모든 indicator Image raycast를 껐다.

## Unity Inspector 연결

- 기존 `NormalEnemyEncounterSettings.asset`을 제자리 갱신했으며 `indicatorPoolCapacity = 30`을 유지했다.
- Game과 `Dev_ProceduralLevel`의 Coordinator가 같은 settings/catalog를 참조하도록 연결했다.
- Game의 기존 전투·무기·HUD·미니맵·보상·Pause·GameOver 시스템은 보존했다.

## 자동 검증 결과

- 최종 코드 수정 뒤 재컴파일: `completed`, `failed=false`
- EditMode: `NormalEnemyEncounterCatalogTests` 16/16,
  `ProceduralLevelSceneStructureTests` 2/2,
  `ProceduralCombatPromotionSceneStructureTests` 4/4,
  `NormalEnemyEncounterPolicyTests` 26/26,
  `EnemyWaveCompositionPolicyTests` 18/18,
  `EnemySpawnPlacementPolicyTests` 17/17,
  `RoomSpawnPointTests` 17/17,
  `RoomReinforcementStateMachineTests` 8/8,
  `RoomBattleTrackerTests` 15/15,
  `OffscreenEnemyIndicatorMathTests` 10/10,
  `RunProgressTests` 33/33
- PlayMode: `ProceduralCombatPromotionPlayModeTests` 2/2,
  `MainMenuPlayModeTests` 4/4,
  `ProceduralLevelScenePlayModeTests` 9/9,
  `ProceduralRoomCombatPlayModeTests` 13/13,
  `OffscreenEnemyIndicatorPlayModeTests` 3/3
- 결합 `testName=Procedural` 31/31, 이후 `ProjectileCollisionTests` 10/10
- `OffscreenEnemyIndicatorPlayModeTests`는 결합 절차 테스트 뒤 다시 실행해 3/3을 확인했다.
- Game 통합 2개 테스트는 Game smoke·indicator와 Boss 보상·portal·단일 reload·다음 계획·
  체력 이월을 확인했다. MainMenu 4개 테스트에는 첫 실행 Tutorial 경로가 포함된다.
- 초기 test-first missing type compile red, delegate compile 문제, 적 1체 indicator assertion 오류,
  `NewScene(Single)` 뒤 asset wrapper 무효화는 중간 문제였으며 모두 해결했다. Scene 생성 뒤
  settings/catalog를 다시 로드한 후 구조 테스트 2/2를 확인했으므로 현재 실패가 아니다.
- 전체 EditMode·PlayMode suite는 이번 승격 뒤 실행하지 않았다. 위 집중 범위가 승인된 필수 Gate다.
- 리뷰 수정 뒤 `ProceduralCombatPromotionSceneStructureTests` 4/4,
  `ProceduralLevelSceneStructureTests` 2/2, `NormalEnemyEncounterCatalogTests` 16/16,
  실제 portal 물리 진입을 사용하는 `ProceduralCombatPromotionPlayModeTests` 2/2와
  `MainMenuPlayModeTests` 4/4, 후속 `ProjectileCollisionTests` 10/10을 다시 확인했다.
- 최종 live Editor는 Play Mode 종료·컴파일 유휴·Dev Scene clean 상태이며 Pipeline Console
  cursor `299959` 이후 새 error/exception은 0건이다. cursor 이전의 취소된 잘못된
  전체-suite 실행 로그는 현재 검증 결과로 사용하지 않는다.
- 정확성·프로젝트 규칙·테스트·유지보수성·신뢰성·적대적 조합 리뷰의 actionable finding은
  모두 수정·재검토되어 0건이다. catalog 최초 bootstrap authoring의 자동 failure-injection
  테스트는 추가하지 않고 남은 testing gap으로 기록한다.
- C#·Markdown 대상 `git diff --check`는 통과했다. Unity Editor가 저장한 Game·Dev Scene의
  빈 `m_Name`·`m_Text` 직렬화 줄에는 trailing whitespace가 남아 있으나 보호 파일 정책에 따라
  YAML을 직접 수정하지 않았다.

## 수동 테스트 절차와 현재 상태

사용자가 실제 Game 구현본에서 다음 플레이·시각·성능 항목을 직접 확인하고 완료를 보고했다.

1. 실제 `Game`에서 초소형/Early, 중형/Mid, 초대형/Late 대표 방을 각각 플레이한다.
2. 초기 탄막 형성, 증원 사이 전투 공백, 먼 고정형 적에게 이동해야 하는 구간, 카드 처치 후 액션 복귀 증원을 기록한다.
3. 1280×720과 1920×1080에서 화면 밖 적 꺾쇠의 방향·테두리 위치·표시 해제 여백·중첩 판독성을 확인한다.
4. 초대형/Late 24체 조우에서 peak 동시 적 수, CPU frame time, GC Alloc, live projectile 수, indicator update와 pool 경고를 관측한다.
5. 전투 시간은 Early 45~75초, Mid 60~90초, Late 90~120초 임시 관측값과 함께 기록하되 자동 합격 기준으로 사용하지 않는다.

## 미실행 검증

- 실제 Game 대표 3개 방 수동 플레이: 사용자 직접 확인 완료
- 두 해상도 시각 검토: 사용자 직접 확인 완료
- 최대 적 예산 상황의 플레이 성능·전투 종료 확인: 사용자 직접 확인 완료
- Web 빌드·브라우저 검증: 요청 범위가 아니므로 미실행, 완료 차단 조건 아님
- 전체 EditMode·PlayMode suite: 미실행, 승인된 집중 Gate와 구분
- 문서 통합 뒤 live Editor 최종 유휴 Console 확인: cursor 이후 error/exception 0건

## 남은 위험과 TODO

- 첫 8~24 예산표는 최종 밸런스가 아니다. 중앙 settings asset에서 15개 값을 조정하고 같은 자산 계약 테스트 기대값·공식 콘텐츠 표를 함께 갱신할 수 있다.
- 수동 검증은 사용자 완료 보고를 근거로 한다. 별도의 영상·Profiler 캡처는 PR 증거로 첨부하지 않았다.
- 무한 층의 종료 조건과 최종 `GameClear`는 후속 범위다. 현재는 Boss 보상·portal·다음 층
  반복까지만 자동 검증했다.
- 기존 unrelated dirty worktree 파일은 보존했으며 이 문서 작업 범위에 포함하지 않았다.

## 권장 커밋 메시지

- `feat(combat): 적 등장 예산 및 반복 증원 임계 조정`
- `docs(combat): 전투 난이도·적 배치 계약 동기화`

## 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 1.1.2 | 2026-08-07 00:01 KST | 이서영 | 사용자 직접 Game 수동 플레이·두 해상도 시각·최대 예산 성능 확인 완료와 최종 완료 Gate 반영 |
| 1.1.1 | 2026-08-06 23:38 KST | 이서영 | 원자적 authoring·실제 portal 물리 진입·Scene 정리 리뷰 수정, 집중 재검증과 최종 유휴 Console 0건 반영 |
| 1.1.0 | 2026-08-06 22:45 KST | 이서영 | 공유 catalog·Dev 전환·실제 Game delta 승격과 다음 층 흐름, 집중 자동 통과 및 잔여 Console·수동·Web·전체 suite 경계 통합 |
| 1.0.0 | 2026-08-06 20:28 KST | 이서영 | 8~24 예산 리밸런스, 반복 증원 임계 계약, 자동 검증 결과와 미실행 수동 Gate 기록 |
