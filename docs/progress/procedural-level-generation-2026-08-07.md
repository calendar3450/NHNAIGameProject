# 절차적 레벨 Temple 벽 시각 다양화 진행 기록

## 문서 정보

- 문서 상태: 코드 리뷰 수정 완료, 루트 재검증 대기
- 버전: 1.1.0
- 큰 기능 단위: 절차적 레벨 생성
- 최초 작성일: 2026-08-07
- 최종 수정 시간: 2026-08-07 07:12 KST
- 담당자: 이서영
- 필수 공유 대상: 민정기 (액션 모드 절차 레벨 시각·충돌 회귀 검토)
- 관련 브랜치 또는 작업 범위: `feature/temple-wall-visual-variety`, DUNGEON-018 / U1~U3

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
- floor/wall geometry, `WalkableCells`, 내부 장애물, Collider, 출입구와 예약 셀은 변경하지 않았다.
- 코드 리뷰 후 Crack·Moss 각각의 cluster·군집 밖 경계를 합친 전체 4방향 연결 성분을
  최대 3셀로 제한하는 결정론적 후처리와 강제 경계 fixture를 추가했다.
- 공식 문서 묶음으로 `CONTENT_DATA.md`, `TECH_ARCHITECTURE.md`, `TEST_PLAN.md`,
  `DEVELOPMENT_PLAN.md`를 같은 변경 범위에서 동기화했다.

## Inspector와 기존 연결

- 새 수동 Inspector 연결은 없다. `Game.unity`의 기존 Temple theme 벽 배열 여섯 항목을
  역할 이름과 순서로 검증해 사용한다.
- 기존 floor·wall Tilemap과 Collider 배선은 유지한다. 언더레이는 runtime 생성 시
  materializer가 준비 root 아래에 생성하고 기존 원자적 준비·교체 수명주기를 따른다.

## 마지막 Unity 코드 검증 기준과 delivery identity

마지막으로 Unity에서 검증된 코드 기준은 commit
`9f906aa4af4cc778c509ed383c86b189f375c7bb`이다.

- 재컴파일: 완료, `failed=false`, `errors=[]`.
- EditMode `ProceduralWallVisualPolicyTests`: 8/8 통과.
  - `Create_Seed42DefaultTuning_SelectsOneNonAdjacentLargeHole` 포함.
- PlayMode `ProceduralLevelGeometryPlayModeTests`: 6/6 통과.
- `Game.unity` 실제 진입 경로: `CurrentSeed=42`.
- runtime 관찰: 언더레이 6셀, sorting `-5 < -4`.
- 벽 타일 수: `_0=1939`, `_1=440`, `_2=255`, `_3=68`, `_4=7`, `_5=1`.
- 최종 Console: error 0, exception 0, assert 0.

코드 리뷰 수정 시작 기준 delivery HEAD는 루트 전용 `.meta` finalization commit
`646fb8e07e52072c697ed84d63db35f81787785e`였다. 이 commit과 그 이후 리뷰 수정은
아직 Unity 재검증 대상으로 확정되지 않았으며, 다음 루트 Gate가 끝날 때까지 packet의
`validation_commit`은 pending이다. 따라서 `646fb8e` 또는 이후 delivery HEAD에 위 Unity
결과를 새로 귀속하지 않는다.

## 직전 후보 회귀 증거

직전 후보 `57aeb762a36f0236cbb361659b3528a8b791d926`은 최종 후보와
`LargeHoleCoverage` 상수 및 해당 테스트 기대값만 달랐다. 아래 결과는 이 직전 후보에서
실행한 회귀 증거이며 최종 `9f906aa`의 실행 결과로 귀속하지 않는다.

- `DungeonPlanGeneratorTests`: 6/6 통과.
- `DungeonLayoutValidatorTests`: 20/20 통과.
- `DeterministicSeedDeriverTests`: 8/8 통과.
- `ProceduralLevelScenePlayModeTests`: 9/9 통과.
- `ProceduralRoomCombatPlayModeTests`: 13/13 통과.

## 수동 시각 검증

- 검토 캡처:
  - `game-0p05-seed42-1280x720.png`
  - `game-0p05-seed42-1920x1080.png`
  - `game-0p05-large-hole-clear-1280x720.png`
- 캡처는 루트의 로컬 review bundle에서 검토했으며 공식 문서에는 절대 로컬 경로를 기록하지 않는다.
- 독립 읽기 전용 시각 리뷰 결과는 PASS다. 검토 범위는 Seed 42와 위 현재 캡처다.
- 한 화면에서 큰 구멍 최대 하나, 통행 가능한 틈으로 오인 없음, 노후 표현 가독성,
  clipping·누락 참조·방향 seam 없음이 확인됐다.
- 한 화면 최대 하나는 수동 시각 인수 기준이며 viewport·거리 기반 자동 배치 규칙이 아니다.

## 미실행 항목과 남은 위험

- Web 빌드와 브라우저 검증은 실행하지 않았으며 이번 DUNGEON-018 완료 Gate에는 요구되지 않았다.
- `9f906aa`에서는 직전 후보의 다섯 전체 회귀 묶음을 다시 실행하지 않았다. 해당 결과는 위와
  같이 직전 후보에만 귀속된다.
- 현재 Crack·Moss 전역 연결 성분 수정은 이 worktree에서 Unity를 실행하지 않았으며 다음
  루트 Gate의 컴파일·집중 EditMode·영향 범위 회귀 결과를 기다린다.
- 시각 리뷰 범위는 Seed 42와 기록된 세 캡처다. 다른 Seed·카메라 구성의 미술 다양성은
  이후 콘텐츠 조정 시 별도로 표본화할 수 있다.
- 벽 역할은 시각 전용이므로 향후 sprite나 tuning 변경에서도 geometry·Collider 불변과
  `Game.unity` 실제 진입 경로 검증을 유지해야 한다.

## 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 1.1.0 | 2026-08-07 07:12 KST | 이서영 | 전역 Crack·Moss 연결 성분 수정과 9f906aa 코드 검증·646fb8e delivery identity·pending validation 분리 |
| 1.0.0 | 2026-08-07 06:42 KST | 이서영 | DUNGEON-018 구현, 최종·직전 후보 검증 귀속, Game Seed 42 및 두 해상도 수동 시각 결과 기록 |
