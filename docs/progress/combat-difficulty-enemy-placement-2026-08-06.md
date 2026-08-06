# 전투 난이도·적 배치 개선 진행 기록

## 문서 정보

- 문서 상태: 구현 완료 후보 / 검증 조건부
- 버전: 1.0.0
- 큰 기능 단위: 전투 난이도·적 배치 개선
- 최초 작성일: 2026-08-06
- 최종 수정 시간: 2026-08-06 20:28 KST
- 담당자: 이서영
- 필수 공유 대상: 민정기
- 관련 브랜치 또는 작업 범위: `feature/combat-difficulty-enemy-placement`, U8-U10 적 등장 예산 리밸런스·반복 증원 임계 계약·공식 문서 동기화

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
- `Assets/Scenes/Game.unity` 승격은 이번 밸런스 조정 범위에 포함하지 않았다.

## 변경 파일

### 런타임·데이터

- `Assets/Scripts/GameFlow/NormalEnemyEncounterSettings.cs`
- `Assets/Scripts/GameFlow/NormalEnemyEncounterTuning.cs`
- `Assets/ScriptableObjects/Combat/NormalEnemyEncounterSettings.asset`

### 테스트

- `Assets/Tests/EditMode/NormalEnemyEncounterPolicyTests.cs`
- `Assets/Tests/EditMode/EnemyWaveCompositionPolicyTests.cs`
- `Assets/Tests/EditMode/ProceduralFloorPacingTests.cs`
- `Assets/Tests/EditMode/RoomReinforcementStateMachineTests.cs`
- `Assets/Tests/PlayMode/ProceduralRoomCombatPlayModeTests.cs`

### 공식 명세

- `docs/CONTENT_DATA.md`
- `docs/COMBAT_RULES.md`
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

## Unity Inspector 연결

- 새 Inspector 연결은 없다.
- 기존 `NormalEnemyEncounterSettings.asset`을 제자리 갱신했으며 `indicatorPoolCapacity = 30`과 기존 Scene 참조를 유지했다.
- `ProceduralLevelSceneStructureTests` 2/2 통과로 개발 Scene의 절차적 전투·공유 시스템 참조를 재확인했다.

## 자동 검증 결과

- Unity Editor: 6000.5.4f1, 연결 프로젝트 `C:\UnityProject\NHNAIGameProject`
- 활성 Scene: `Assets/Scenes/Development/Dev_ProceduralLevel.unity`, Play Mode 종료, Scene dirty 없음
- 재컴파일: 성공, compile error 0
- 최종 유휴 Console: error/exception 0
- 계획의 focused EditMode 14개 fixture: **203 pass, 0 fail**
- 계획의 PlayMode 4개 fixture 단독 실행: **35 pass, 0 fail**
- 전체 PlayMode 결합 run에서도 위 4개 fixture: **35 pass, 0 fail**
- 전체 EditMode 회귀: **1126 pass, 1 fail / 1127 total**
  - 비관련 기존 실패: `NormalEnemyCardPatternContentTests.Content_HasElevenValidLinkedFixedPatternsWithApprovedValues`
  - `enemy.monk` 기대 HP 60, 실제 HP 40의 콘텐츠 계약 불일치다. 이번 적 예산·증원 임계 변경 파일과 겹치지 않는다.
- 전체 PlayMode 회귀: **164 pass, 22 fail / 186 total**
  - 계획에 지정된 네 fixture는 모두 통과했다.
  - 실패는 기본 공격 카드 카탈로그의 무기 매핑 누락, 카드 UI 배치 기대값, 기존 카드 통합·MainMenu 테스트의 설정 불일치에 집중되어 있으며 이번 변경 범위 파일과 겹치지 않는다.
- `git diff --check`: C#·Markdown 변경 범위 통과. Unity 생성 Scene·폰트 YAML의 기존 trailing whitespace는 직접 수정하지 않았다.

## 수동 테스트 절차와 현재 상태

다음 항목은 구현본을 대상으로 한 플레이·시각·성능 관측이 필요하며 현재 미실행이다.

1. `Dev_ProceduralLevel`에서 초소형/Early, 중형/Mid, 초대형/Late 대표 방을 각각 플레이한다.
2. 초기 탄막 형성, 증원 사이 전투 공백, 먼 고정형 적에게 이동해야 하는 구간, 카드 처치 후 액션 복귀 증원을 기록한다.
3. 1280×720과 1920×1080에서 화면 밖 적 꺾쇠의 방향·테두리 위치·표시 해제 여백·중첩 판독성을 확인한다.
4. 초대형/Late 24체 조우에서 peak 동시 적 수, CPU frame time, GC Alloc, live projectile 수, indicator update와 pool 경고를 관측한다.
5. 전투 시간은 Early 45~75초, Mid 60~90초, Late 90~120초 임시 관측값과 함께 기록하되 자동 합격 기준으로 사용하지 않는다.

## 미실행 검증

- 대표 3개 방 수동 플레이: 미실행
- 두 해상도 시각 캡처·검토: 미실행
- 24체/동시 12체 Profiler 관측: 미실행
- Web 빌드·브라우저 검증: 요청 범위가 아니므로 미실행, 완료 차단 조건 아님

## 남은 위험과 TODO

- 첫 8~24 예산표는 최종 밸런스가 아니다. 중앙 settings asset에서 15개 값을 조정하고 같은 자산 계약 테스트 기대값·공식 콘텐츠 표를 함께 갱신할 수 있다.
- 수동 플레이 전에는 탄막 체감, 전투 공백, 지속 시간, 화면 혼잡과 실제 성능을 완료로 판정할 수 없다.
- 전체 회귀의 비관련 실패 23건은 이 기능의 focused Gate와 분리되어 있지만 저장소 전체 green 상태는 아니다. 해당 카드 콘텐츠·UI 작업 소유자와 별도 정리가 필요하다.
- `Assets/Scenes/Game.unity` 승격과 공유 데이터화는 밸런스 조절 이후의 별도 계획·구현 작업으로 남는다.

## 권장 커밋 메시지

- `feat(combat): 적 등장 예산 및 반복 증원 임계 조정`
- `docs(combat): 전투 난이도·적 배치 계약 동기화`

## 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 1.0.0 | 2026-08-06 20:28 KST | 이서영 | 8~24 예산 리밸런스, 반복 증원 임계 계약, 자동 검증 결과와 미실행 수동 Gate 기록 |
