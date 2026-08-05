# 절차적 레벨 연결 불변조건 수정 진행 기록

## 문서 정보

- 문서 상태: 구현 및 현재 체크아웃 자동 검증 완료
- 버전: 1.1.0
- 큰 기능 단위: 절차적 레벨 생성
- 최초 작성일: 2026-08-05
- 최종 수정 시간: 2026-08-05 18:28 KST
- 담당자: 이서영
- 관련 브랜치 또는 작업 범위: `bugfix/procedural-level-generation`, 비등록 바닥 접촉 차단 및 전투방 진입 상태 원자화

## 문제와 원인

- 기존 validator는 서로 다른 방·통로 바닥의 정확한 셀 중복은 거부했지만, 상하좌우로 맞닿는 비등록 접촉은 거부하지 않았다.
- materializer가 모든 바닥을 하나의 전역 집합으로 합치므로 비등록 바닥이 맞닿으면 사이 벽과 solid Collider가 생성되지 않았다.
- `Room`은 탐험·방문 이벤트를 먼저 발행하고 `ActionBattleController`는 별도로 전투 진입을 처리했다. 따라서 그래프 전이가 거부되거나 다른 전투가 활성화된 경우 탐험 현재 방과 활성 전투 방이 달라질 수 있었다.
- 코드 리뷰에서 문 socket의 선언 방향과 실제 방 경계가 일치하는지 검증하지 않는 경로와 사망 플레이어가 탐험 상태만 변경할 수 있는 경로를 추가로 확인했다.

## 구현 내용

- `DungeonLayoutValidator`에 바닥 소유권 기반 접촉 검증을 추가했다.
  - 서로 다른 방의 비등록 접촉 거부
  - 통로와 무관한 방의 겹침·접촉 거부
  - 서로 다른 통로의 겹침·접촉 거부
  - paired door socket에서만 endpoint 접촉 허용
  - 문 방향, socket 경계, corridor endpoint 방향 일치 검증
- `DungeonPlanGenerator`의 통로 생성을 socket 후보와 결정적 dogleg 후보 탐색 방식으로 변경했다. 방·기존 통로 소유권과 접촉 불변조건을 통과한 경로만 확정한다.
- 강화된 validator를 통과하는 고정 safe layout seed 8개를 다시 선정했다.
- 절차적 전투방은 coordinator 승인 콜백을 먼저 통과해야만 탐험·방문·전투 진입 이벤트를 발행한다.
  - stale generation, 미등록 방, 비인접 방, 다른 활성 전투 방을 fail-closed 처리
  - 사망한 플레이어 binder의 진입을 상태 변경 전에 거부
  - 승인된 진입은 탐험 현재 방 갱신 후 전투 진입 이벤트를 한 번만 발행
- Inspector 또는 Scene·Prefab 수동 연결 변경은 없다. 런타임 생성 시 coordinator가 승인 콜백을 연결한다.

## 명세 동기화

- 상위 명세 변경: 해당 없음
- 사유: 비등록 물리 연결 금지, 그래프 인접 진입, 현재 전투 방과 탐험 방의 일치 규칙은 기존 `TECH_ARCHITECTURE.md`와 `GAME_STATE_FLOW.md`의 계약을 변경하지 않고 구현 누락을 보완한 범위다.

## 자동 검증 결과

- Unity 프로젝트: `C:/UnityProject/NHNAIGameProject/Assets`
- Unity 버전: 6000.5.4f1
- 활성 Scene: `Assets/Scenes/Development/Dev_ProceduralLevel.unity`
- 최종 상태: Play Mode 아님, compile/update 유휴
- 컴파일: 성공
- 집중 EditMode: 4 pass, 0 fail, 0 skip, 0 inconclusive
  - 문 방향과 socket 경계 불일치 거부
  - 고정 seed 생성 plan anchor·보행 경로 검증
- 집중 PlayMode: 5 pass, 0 fail, 0 skip, 0 inconclusive
  - 비인접 진입 거부
  - 승인된 진입 순서와 단일 전투 시작
  - 활성 전투 중 다른 방 진입 거부
  - 사망 플레이어 진입 거부
  - stale generation 콜백 거부
- 관련 EditMode 묶음: 35 pass, 0 fail, 16 skip, 0 inconclusive
  - `DungeonPlanGeneratorTests`
  - `DungeonLayoutValidatorTests`
  - `DungeonGenerationCalibrationTests`
  - `ProceduralFloorPacingTests`
  - `RoomExplorationStateTests`
  - skip 16건은 장시간 holdout calibration으로 코드에 수동 실행이 명시된 항목이다.
- 관련 PlayMode 묶음: 35 pass, 0 fail, 0 skip, 0 inconclusive
  - `ProceduralLevelGeometryPlayModeTests`
  - `ProceduralLevelScenePlayModeTests`
  - `ProceduralRoomCombatPlayModeTests`
  - `ProjectileCollisionTests`
- PlayMode 중 commit 실패 복구 테스트의 주입된 오류 2건과 비인접 진입 테스트의 예상 경고 1건이 발생했으며 해당 테스트는 모두 통과했다. 그 외 새 컴파일 오류나 예상하지 않은 테스트 실패는 없다.
- `git diff --check`: 통과

## 수동 검증과 미실행 항목

- `Dev_ProceduralLevel.unity` Play Mode에서 seed 42를 실제 생성했다.
- 전체 15방 배치를 2D Scene capture로 확인하고 다음 경계 구간을 확대 확인했다.
  - `C3` NarrowNeck와 `C4` CShaped 사이: 방 외곽 wall이 연속되며 등록되지 않은 바닥 접촉이 없다.
  - `C4` CShaped와 `Branch2` NarrowNeck 사이: 방 경계가 solid wall로 분리되고 정식 corridor·door aperture 외의 개구부가 없다.
- 자동 PlayMode 검증은 같은 구간의 wall tile과 solid Collider, 서로 다른 방 entry volume의 플레이어 footprint 분리를 확인한다.
- 첨부 이미지의 정확한 seed가 제공되지 않아 동일 배치 자체의 1:1 육안 재현은 미실행이다.
- Web 빌드와 브라우저 검증은 요청 범위가 아니므로 미실행이다.

## 남은 위험과 TODO

- 256개 통로 경로 후보 제한은 결정적이지만 후보 열거 순서에 따라 primary generation의 fallback 비율이 달라질 수 있다. 장시간 holdout calibration은 필요 시 수동 실행한다.
- 직접적인 방-방 비등록 접촉 malformed fixture와 nonzero primary 경로 고갈을 강제하는 fixture는 아직 없다. 현재 방-통로, 통로-통로, 물리 wall/Collider 및 다중 seed 검증으로 핵심 회귀를 방어한다.
- 첨부 이미지와 동일한 seed를 확보하면 경계 구간을 육안으로 추가 확인한다.

## 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 1.0.0 | 2026-08-05 18:24 KST | 이서영 | 비등록 바닥 접촉, 통로 생성, 절차적 전투방 진입 원자화 구현과 Unity 검증 기록 |
| 1.1.0 | 2026-08-05 18:28 KST | 이서영 | seed 42 전체 배치 및 CShaped·NarrowNeck 경계 수동 2D Scene 확인 결과 추가 |
