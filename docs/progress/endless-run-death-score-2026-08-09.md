# 무한 런·사망 점수 진행 기록

## 문서 정보

- 문서 상태: 최신 main 통합 및 충돌 영향 범위 루트 재검증 완료, 최종 Game E2E 미실행
- 버전: 0.2.0
- 큰 기능: 무한 런·사망 점수
- 최초 작성일: 2026-08-09
- 최종 수정 시간: 2026-08-09 04:56 KST
- 담당자: 이서영
- 필수 공유 대상: 민정기
- 관련 브랜치 또는 작업 범위: `feature/endless-run-death-score`, 기본 무한 런·층 전환·난이도 배율·사망 점수·로컬 최고 기록·결과 UI

## 구현 결과

- 모든 새 게임은 별도 Normal 모드 없이 1층 무한 런으로 시작한다. 포털 완료 요청은 현재 층 완료 pending, carry와 다음 층 증가를 한 번 커밋하고, 다음 플레이 가능한 층 진입에서 이전 층 시간 기록을 확정한다.
- 점수용 활성 시간은 절차적 생성 진단 시간과 분리했다. 플레이 가능한 층에서만 누적하며 명시적 일시정지와 Scene 생성·로딩 시간은 제외한다. 사망한 미완료 층은 총 활성 시간에는 포함하지만 시간 등급과 시간 점수는 받지 않는다.
- 1~3층 제한 시간, 공통 등급 점수, 등급 내 선형 시간 보너스, 처치 점수, 층 우선 점수, 부가 점수 상한과 4층 이후 확장 배율을 `EndlessRunBalanceSettings` Inspector 자산으로 제공한다. 런 시작 시 검증된 불변 스냅샷을 고정한다.
- 적 최대 HP와 액션·보스·카드 직접 피해 및 적 의도 표시가 공통 `1.1^(floor - 1)` 정책을 사용한다. 상태 피해·상태 수치·지속시간에는 층 배율을 적용하지 않는다.
- Early·Mid 방의 적은 일반, Late 방의 비보스 적은 정예, 보스는 보스로 spawn 시점에 분류한다. `EnemyState` identity 기반으로 사망을 한 번만 집계하고, 사망 결산 직전 지연된 zero-health 적도 중복 없이 반영한다.
- 사망 시 현재 런 결과를 표시 지연 전에 한 번 봉인한다. 결과에는 총 활성 시간, 도달/완료 층, 분류별 처치, 층 우선·시간·분류별 처치·부가 원점수/반영점수·최종 점수, 완료 층별 시간·등급·점수를 표시한다.
- 로컬 최고 점수와 최고 도달 층은 version 1 단일 PlayerPrefs payload로 저장하고 즉시 read-back 일치를 성공 기준으로 사용한다. 저장 실패 시 이전 최고 기록과 실패 상태를 표시하고 NEW 표식을 숨긴다.
- 결과 버튼은 한 번만 동작한다. 사망 뒤 pause 메뉴 포기는 거부하고, 이전 run generation의 지연 defeat callback은 새 런 결과를 봉인하지 못한다. 일반 pause 메뉴의 메인 이동은 결과·저장 없이 transient 런만 폐기한다.

## Unity Scene 및 데이터 연결

- `Assets/ScriptableObjects/GameFlow/EndlessRunBalanceSettings.asset`을 생성하고 `Assets/Scenes/Game.unity`의 `/Systems/EndlessRunFlowController`에 연결했다.
- 같은 controller의 `TimeScaleController` 참조와 GameOver 결과 요약, 점수 분해, 최고 기록, 저장 실패, 완료 층 `ScrollRect`와 row template 참조를 확인했다.
- 최신 `main` `2b65e5f`의 전투 힌트 UI Scene 변경과 충돌한 `Game.unity`는 main Scene을 기준으로 `EndlessRunSceneSetup`을 다시 실행해 의미 병합했다. `TargetSelectPrompt`, `ActionModeHint`, `EndlessRunResults`, `CompletedFloorScroll`, `FloorRowTemplate`과 각 controller 참조가 한 Scene에 함께 존재한다.
- `PauseMenuController`는 main의 대상 선택 ESC 소비 가드와 Endless의 사망 후 런 포기 방지 가드를 모두 유지한다. `_battleMode`는 `/Systems/BattleModeController`를 참조한다.
- 최종 Editor는 Unity 6000.5.4f1, PID 15020, 프로젝트 `C:\UnityProject\NHNAIGameProject`에 연결됐다. `Game.unity`는 active·loaded·dirty false, Play Mode stopped 상태다.

## 현재 자동 검증

- Unity 컴파일: 최종 변경 뒤 `status=completed`, `failed=false`, 오류 0.
- 기능 집중 EditMode·PlayMode: 누적 127/127 통과.
  - `ActiveRunClockTests` 7, `EndlessRunBalanceSettingsTests` 4, `EndlessEnemyScalingPolicyTests` 5, `RunScoreCalculatorTests` 7, `PlayerPrefsRunRecordStoreTests` 9.
  - `RunProgressTests` 43, `RoomBattleTrackerTests` 17, `EnemyCardActionResolverTests` 23, `EnemyIntentForecastTests` 5, `ProceduralLevelSceneStructureTests` 4.
  - `GameOverFlowPlayModeTests` 3: 사망 봉인/지연 표시, 실제 Game 결과 UI의 성공·저장 실패·빈 층·row 정리·버튼 latch, stale defeat generation 거부.
- 리뷰 수정 뒤 직접 영향 테스트는 `RoomBattleTrackerTests` 17/17과 `GameOverFlowPlayModeTests` 3/3으로 재통과했다.
- 최종 Console 조회에는 실제 `Error` 또는 `Exception` 항목이 없었다. PlayMode Scene 교체 중 발생한 AudioListener 중복 메시지는 일반 Log로 남았으며 테스트 실패를 만들지 않았다.
- 최신 main 통합 뒤 충돌 영향 범위를 현재 checkout에서 다시 검증했다. Unity compile은 `completed` 뒤 최종 `up_to_date`, Console Error/Warning은 0/0이다.
  - EditMode 36/36: `RoomBattleTrackerTests` 17, `ProceduralLevelSceneStructureTests` 4, `TutorialPromptQueueTests` 15.
  - PlayMode 3/3: `GameOverFlowPlayModeTests` 3.
  - Pipeline serialized-field 조회로 Endless balance/TimeScale, BattleMode target/action hint, PauseMenu battle/battleMode, GameOver row template 참조가 모두 non-null임을 확인했다.

## 코드 리뷰 결과

- 결과 버튼 중복 입력, 분류별/상한 전후 점수 표시 누락, 저장 실패·빈 완료 층 테스트 누락, 지연 사망 처치 집계, 사망·포기 generation 경합을 수정했다.
- 최종 리뷰에 P0/P1 미해결 항목은 없다.
- PlayerPrefs의 최초 쓰기 실패 뒤 best-effort rollback까지 다시 실패하면 이후 새 store가 미확정 payload를 읽을 수 있는 잔여 위험이 있다. 완전한 해결에는 승인 범위에서 제외한 backup/revision journal 또는 별도 indeterminate 상태 계약이 필요하다.

## 비례 검증 기준과 미실행 항목

- 전체 프로젝트 EditMode/PlayMode suite, Web/Player 빌드와 브라우저 검증은 승인 계획의 기본 Gate가 아니므로 실행하지 않았다.
- 실제 `Game.unity`에서 사망부터 PlayerPrefs·결과 표시까지를 한 테스트로 잇는 장기 E2E와 실제 포털 trigger·Scene reload·다음 playable-floor commit을 한 테스트로 잇는 장기 E2E는 미실행이다. 순수 런 원장, Scene 구조, 실제 Game 결과 UI, Dev 전투 사망 흐름의 집중 테스트로 각 경계를 검증했지만 완료 Gate에서는 이 차이를 남은 증거로 기록한다.
- 전달 branch·commit·PR 상태는 현재 Git 이력과 Pull Request 기록을 기준으로 확인한다.
- 사용자 소유로 보이는 TMP font asset과 `ProjectSettings/TimeManager.asset` 변경은 보존했으며 이번 기능 범위로 되돌리거나 스테이징하지 않았다.

## 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 0.1.0 | 2026-08-09 03:09 KST | 이서영 | 무한 런·사망 점수 구현, Scene 연결, 집중 검증, 리뷰와 잔여 위험 기록 |
| 0.2.0 | 2026-08-09 04:56 KST | 이서영 | 최신 main 전투 힌트 UI와 Game Scene 의미 병합, PauseMenu 양쪽 가드 보존, 충돌 영향 범위 39/39 재검증 |
