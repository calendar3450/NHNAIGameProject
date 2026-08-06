# 절차적 레벨 Temple 벽 시각 다양화 진행 기록

## 문서 정보

- 문서 상태: 최종 검증 완료
- 버전: 1.2.1
- 큰 기능 단위: 절차적 레벨 생성
- 최초 작성일: 2026-08-07
- 최종 수정 시간: 2026-08-07 08:55 KST
- 담당자: 이서영
- 필수 공유 대상: 민정기 (액션 모드 절차 레벨 시각·충돌 회귀 검토)
- 관련 브랜치 또는 작업 범위: `feature/temple-wall-visual-cluster-cap-fix` 최종 후보
  `b2fc047e49a1f9d6dca423d127b306a008ef9107`, 문서 작업
  `docs/temple-wall-visual-validation`, DUNGEON-018 / U1~U3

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

## 최종 Unity 검증 기준과 결과

Unity가 검증한 최종 코드 HEAD이자 `validation_commit`은
`b2fc047e49a1f9d6dca423d127b306a008ef9107`이다. 이 값은 이 문서 작업의 최종
commit이 아니라 코드·자산 검증의 기준 commit을 뜻한다.

- 검증 환경: Unity CLI `1.0.0-beta.3`, Unity `6000.5.4f1`, Pipeline
  `0.4.0-exp.1`, PID `60412`, port `7802`.
- 연결 프로젝트: `C:\UnityProject\NHNAIGameProject`.
- 최종 Scene: `Assets/Scenes/Game.unity`, active/open, clean.

| 검증 항목 | 최종 결과 |
|---|---|
| 컴파일 | `completed`, `failed=false`, errors 0 |
| EditMode `ProceduralWallVisualPolicyTests` | 13/13 통과 |
| EditMode `DungeonPlanGeneratorTests` | 6/6 통과 |
| EditMode `DungeonLayoutValidatorTests` | 20/20 통과 |
| EditMode `DeterministicSeedDeriverTests` | 8/8 통과 |
| PlayMode `ProceduralLevelGeometryPlayModeTests` | 6/6 통과 |
| PlayMode `ProceduralLevelScenePlayModeTests` | 9/9 통과 |
| PlayMode `ProceduralRoomCombatPlayModeTests` | 13/13 통과 |
| 관련 회귀 합계 | 75/75 통과 |
| Console | error 0 |
| 시각 검토 | 1280x720, 1920x1080 모두 PASS, P0-P2 없음 |
| correctness/testing 재검토 | PASS, P0-P2 없음 |

- `Game.unity` 실제 진입 경로의 `CurrentSeed=42`에서 벽 수는
  `_0=1939`, `_1=421`, `_2=256`, `_3=86`, `_4=7`, `_5=1`이다.
- 완료 조건인 컴파일 성공, 관련 회귀 75/75, Console error 0, `Game.unity` clean,
  Seed 42 수치 확인, 두 해상도 시각 PASS, correctness/testing PASS를 모두 충족했다.
- 과거 후보 `9f906aa4af4cc778c509ed383c86b189f375c7bb`와 `4c5c774`의 검증은
  구현 과정의 이력이며 현재 `validation_commit` 또는 최종 검증 결과가 아니다.

## 수동 시각 검증

- 검토 캡처:
  - `seed42-direction-safety-1280x720.png`
  - `seed42-direction-safety-1920x1080.png`
- 기존 `game-0p05-*` 캡처는 방향 안전성 보정 이전 과거 후보 이력이며 최종 검토 근거가 아니다.
- 캡처는 루트의 로컬 review bundle에서 검토했으며 공식 문서에는 절대 로컬 경로를 기록하지 않는다.
- 최종 읽기 전용 시각 리뷰 결과는 1280x720과 1920x1080 모두 PASS이며
  P0-P2 지적은 없다. 검토 범위는 Seed 42와 위 현재 캡처다.
- 한 화면에서 큰 구멍 최대 하나, 통행 가능한 틈으로 오인 없음, 노후 표현 가독성,
  clipping·누락 참조·방향 seam 없음이 확인됐다.
- 한 화면 최대 하나는 수동 시각 인수 기준이며 viewport·거리 기반 자동 배치 규칙이 아니다.

## 상위 명세 변경

- 해당 없음. 이번 갱신은 확정된 구현·검증 현황만 기록하며 게임 규칙, 상태 전환,
  아키텍처 또는 콘텐츠 수치를 변경하지 않는다.

## 미실행 항목과 남은 위험

- Web 빌드와 브라우저 검증은 실행하지 않았으며 이번 DUNGEON-018 완료 Gate에는 요구되지 않았다.
- 시각 리뷰 범위는 Seed 42와 기록된 최종 캡처 두 장이다. 다른 Seed·카메라 구성의 미술 다양성은
  이후 콘텐츠 조정 시 별도로 표본화할 수 있다.
- 벽 역할은 시각 전용이므로 향후 sprite나 tuning 변경에서도 geometry·Collider 불변과
  `Game.unity` 실제 진입 경로 검증을 유지해야 한다.

## 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 1.2.1 | 2026-08-07 08:55 KST | 이서영 | 방향 안전성 보정 이후 최종 캡처 명시와 과거 game-0p05 캡처 이력 분리 |
| 1.2.0 | 2026-08-07 08:50 KST | 이서영 | b2fc047 최종 검증 기준, 관련 회귀 75/75, Game Seed 42 수치, 두 해상도 시각·correctness/testing PASS 기록 |
| 1.1.0 | 2026-08-07 07:12 KST | 이서영 | 전역 Crack·Moss 연결 성분 수정과 9f906aa 코드 검증·646fb8e delivery identity·pending validation 분리 |
| 1.0.0 | 2026-08-07 06:42 KST | 이서영 | DUNGEON-018 구현, 최종·직전 후보 검증 귀속, Game Seed 42 및 두 해상도 수동 시각 결과 기록 |
