# 절차적 레벨 Temple 벽 identity·내부 장애물 콘셉트 진행 기록

## 문서 정보

- 문서 상태: 구현·자동 검증·사용자 시각 검증 완료
- 버전: 1.3.0
- 큰 기능 단위: 절차적 레벨 생성
- 최초 작성일: 2026-08-08
- 최종 수정 시간: 2026-08-08 14:14 KST
- 담당자: 이서영
- 필수 공유 대상: 민정기 (액션 모드 절차 레벨 시각·충돌 회귀 검토)
- 관련 브랜치 또는 작업 범위: `feature/interior-obstacle-wall-visuals`, C# 후보
  `d961802bcda0badbb37695d64a71ab60076cc8c0`, 성능 테스트 임시 산출물 정리
  `bef2382`, DUNGEON-020 / U1~U3

## 변경 파일과 구현 내용

- 보조 worktree 후보에서 다음 네 C# 파일을 exact commit으로 인계했다.
  - `Assets/Scripts/GameFlow/ProceduralLevel/ProceduralWallVisualPolicy.cs`
  - `Assets/Scripts/GameFlow/ProceduralLevel/ProceduralLevelMaterializer.cs`
  - `Assets/Tests/EditMode/ProceduralWallVisualPolicyTests.cs`
  - `Assets/Tests/PlayMode/ProceduralLevelGeometryPlayModeTests.cs`
- 각 내부 벽 장애물 `DungeonCellRect`는 Basic 40%, Crack 30%, Moss 30%로 콘셉트를
  선택하고 각각 80:12:8, 30:60:10, 30:10:60 역할 표를 사용한다. 지원되는 네 크기에서
  주 역할은 다른 각 역할보다 많은 strict plurality를 유지한다.
- 내부 장애물에는 Basic·Crack·Moss만 배정한다. Pillar 역할과 `temple_wall_4` 매핑은
  유지하지만 `PillarRoomCoverage`와 내부 Pillar 배정은 제거했다.
- Backdrop, 방 외벽, 통로벽과 내부 장애물 wall visual은 모두 identity 방향을 사용한다.
  `InwardDirection`은 적격성 metadata로 유지하고 모든 quarter turn은 0이다.
- Collapsed는 inward North인 화면 하단에만, LargeHole은 inward South인 화면 상단에만
  배정한다. East·West·null·door 제외 셀에는 둘 다 없다. LargeHole 목표는 기존 전체 방향
  안전 외벽 분모로 계산하고 비인접 South 가용량에서 제한한다.
- 최종 Collapsed 셀에만 identity floor underlay를 유지한다. Scene·Prefab·Material·theme·
  `.meta`와 geometry·door·Collider 생성 경로는 변경하지 않았다.

## 상위 명세 동기화

- `docs/CONTENT_DATA.md` 1.6.0: 콘셉트·역할 표, identity와 특수 역할 적격성 확정.
- `docs/TECH_ARCHITECTURE.md` 1.8.0: 정책과 Materializer 책임, metadata·transform 분리 반영.
- `docs/TEST_PLAN.md` 1.10.0: DUNGEON-E-042~045 및 자동·사용자 시각 Gate 갱신.
- `docs/DEVELOPMENT_PLAN.md` 1.6.0: 완료된 DUNGEON-018 이력을 보존하고 후속
  DUNGEON-020을 추가.

## 현재 자동 검증 결과

- 검증 환경: Unity CLI `1.0.0-beta.3`, Pipeline `0.4.0-exp.1`, Unity `6000.5.4f1`,
  Editor PID 36412, 프로젝트 `C:\UnityProject\NHNAIGameProject`.
- 활성 Scene은 `Assets/Scenes/Game.unity` 하나이며 검증 전후 active·clean, Play Mode
  stopped, compile idle 상태다.
- `recompile`은 현재 script가 이미 반영된 `up_to_date`, `recompile_status`는
  `failed=false`, error 0건이다.
- `ProceduralWallVisualPolicyTests`: 17/17 PASS.
- `ProceduralLevelThemeWallRoleTests`: 1/1 PASS.
- `DungeonPlanGeneratorTests`: 6/6 PASS.
- `DungeonLayoutValidatorTests`: 20/20 PASS.
- `DungeonGenerationCalibrationTests`: explicit 16/16 PASS, 282.84초.
- `ProceduralFloorPacingTests`: 14/14 PASS.
- `ProceduralLevelGeometryPlayModeTests`: 6/6 PASS.
- 최종 유휴 Console은 clear 이후 log·warning·error 0건이다.
- 첫 calibration 동기 실행은 CLI 30초 transport timeout으로 취소되어 증거에서 폐기했다.
  Editor·Scene·compile 상태를 정상화한 뒤 `async_tests=true`, `include_explicit=true`로 한 번
  재실행한 16/16 terminal 결과만 현재 증거로 사용한다.

## Game 진입 경로와 참조

- `Game.unity`의 `/ProceduralLevelRoot`에 `ProceduralLevelCoordinator`가 정확히 하나 있고
  같은 오브젝트의 `ProceduralLevelMaterializer`를 유효하게 참조한다.
- Materializer의 `_theme._wallTiles`는 정확히 6개이며
  `Assets/Art/Tiles/Temple/temple_wall_0.asset`부터 `temple_wall_5.asset`까지 순서대로
  모두 연결돼 있다.
- Materializer는 `Materialize`에서 현재 `ProceduralWallVisualPolicy`를 직접 생성하므로
  별도 Scene 직렬화 변경 없이 새 정책을 실제 Game 진입 경로에서 소비한다.

## 사용자 시각 관찰 행렬

Seed 42에서 다음 대상을 재현할 수 있다. 자동 결과는 위치 준비 근거이며 미감 통과를
대신하지 않는다.

| 대상 | room·rect 또는 cell | 자동 기대 |
|---|---|---|
| 최소 Basic 장애물 | `C1`, rect `57,28,2,2` | Basic 4, Crack 0, Moss 0 |
| 큰 Crack 장애물 | `C1`, rect `49,18,3,3` | Basic 2, Crack 6, Moss 1 |
| 최소 Moss 장애물 | `C2`, rect `67,43,2,2` | Basic 1, Crack 0, Moss 3 |
| 상단 LargeHole | cell `202,151` | LargeHole, inward South, identity |
| 하단 Collapsed | cell `7,38` | Collapsed, inward North, identity underlay |

사용자는 일반 Game 카메라와 타일 경계가 보이는 close crop에서 위 내부 장애물과 함께
Backdrop·방 외벽, 직선 및 dogleg 통로, door 접합부와 오목 경계를 확인한다. rotated·mirrored
벽돌 course, 경계 seam 단절, 잘못된 course의 특수 역할, underlay offset·floor bleed 또는
식별되지 않는 장애물 콘셉트가 보이면 거부할 수 있다.

사용자는 위 관찰 기준에 따른 시각 결과를 승인했다. 이 판정을 DUNGEON-020의 사용자
Game 시각 Gate 통과로 기록한다.

## 미실행 항목과 남은 위험

- Unity Performance Testing 패키지가 테스트 종료 때 삭제하는 임시 Resources JSON·`.meta`
  네 파일은 사용자 승인에 따라 `bef2382` 독립 `chore(test)` 커밋으로 추적 대상에서 제거했다.
  Temple 구현·테스트·공식 계약 커밋과 분리했으며 이후 Test Runner 정리는 기능 diff를 만들지 않는다.
- Web 빌드와 브라우저 검증은 사용자 요청 범위가 아니므로 실행하지 않았다.
- Web 빌드·브라우저 검증 외의 구현·자동·사용자 시각 Gate는 완료했다.

## 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 1.3.0 | 2026-08-08 14:14 KST | 이서영 | 최신 main의 미니맵 DUNGEON-019를 보존하고 Temple 벽 후속 작업 ID를 DUNGEON-020으로 정합화 |
| 1.2.0 | 2026-08-08 14:03 KST | 이서영 | 사용자 Game 시각 승인, DUNGEON-020 최종 완료와 EditMode 합계 74/74 정정 |
| 1.1.0 | 2026-08-08 13:26 KST | 이서영 | Performance Testing 임시 Resources 산출물 추적 제거와 DUNGEON-020 자동 검증 완료 상태 반영 |
| 1.0.0 | 2026-08-08 13:11 KST | 이서영 | 후보 통합, 공식 계약 동기화, compile·Console·74/74 EditMode·6/6 PlayMode, Game 참조와 사용자 관찰 행렬 기록 |
