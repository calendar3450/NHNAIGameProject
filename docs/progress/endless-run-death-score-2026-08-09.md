# 무한 런·사망 점수 진행 기록

## 문서 정보

- 문서 상태: 층별 점수 개편 및 결과 UI 집중 검증 완료, 층 클리어 HP 회복 Unity 검증 대기
- 버전: 0.6.0
- 큰 기능: 무한 런·사망 점수
- 최초 작성일: 2026-08-09
- 최종 수정 시간: 2026-08-09 23:11 KST
- 담당자: 이서영
- 필수 공유 대상: 민정기
- 관련 브랜치 또는 작업 범위: `feature/endless-score-ui-rework`, 기본 무한 런·층 전환·난이도 배율·층별 점수·로컬 최고 기록·결과 UI

## 구현 결과

- 모든 새 게임은 별도 Normal 모드 없이 1층 무한 런으로 시작한다. 포털 완료 요청은 현재 층 완료 pending, carry와 다음 층 증가를 한 번 커밋하고, 다음 플레이 가능한 층 진입에서 이전 층 시간 기록을 확정한다.
- 점수용 활성 시간은 절차적 생성 진단 시간과 분리했다. 플레이 가능한 층에서만 누적하며 명시적 일시정지와 Scene 생성·로딩 시간은 제외한다. 사망한 미완료 층은 총 활성 시간에는 포함하지만 시간 등급과 시간 점수는 받지 않는다.
- 1~3층 시간 경계는 `5/8/12/15분`, `7/11/16/20분`, `9/14/20/27분`이며 4층 이후에는 3층 경계를 `1.1^(floor-3)`으로 확장한다. 시간 점수는 `S/A/B/C/초과 = 250/200/150/100/50`의 고정값이다.
- 완료 층은 `클리어 500 + 일반/정예/보스 처치 2/6/20 + 시간 점수`를 원점수로 합산하고 `1.0 + (floor-1) × 0.05`를 마지막에 한 번 적용해 반올림한다. 전역 부가 점수 상한은 사용하지 않는다.
- 보스 보상까지 완료하고 포털로 다음 층에 진입하면 최대 HP의 50%를 올림해 회복하며 최대 HP를 넘지 않는다. Tutorial 0층에서 Game 1층으로 이동할 때는 회복을 적용하지 않는다.
- 적 최대 HP와 액션·보스·카드 직접 피해 및 적 의도 표시가 공통 `1.1^(floor - 1)` 정책을 사용한다. 상태 피해·상태 수치·지속시간에는 층 배율을 적용하지 않는다.
- Early·Mid 방의 적은 일반, Late 방의 비보스 적은 정예, 보스는 보스로 spawn 시점에 분류한다. `EnemyState` identity 기반으로 사망을 한 번만 집계하고, 사망 결산 직전 지연된 zero-health 적도 중복 없이 반영한다.
- 사망 시 현재 런 결과를 표시 지연 전에 한 번 봉인한다. 결과에는 완료 층과 미완료 사망 층을 모두 행으로 표시하고, 각 행에 클리어·분류별 처치·시간·층 배율·반올림된 층 최종 점수를 표시한다. 미완료 층은 처치 점수에만 현재 층 배율을 적용한다.
- 로컬 기록은 version 2 단일 PlayerPrefs payload로 저장한다. version 1 기록은 과거 점수 스케일과 호환되지 않으므로 최고 점수는 0으로 초기화하고 최고 도달 층만 유지한다.
- 결과 버튼은 한 번만 동작한다. 사망 뒤 pause 메뉴 포기는 거부하고, 이전 run generation의 지연 defeat callback은 새 런 결과를 봉인하지 못한다. 일반 pause 메뉴의 메인 이동은 결과·저장 없이 transient 런만 폐기한다.
- 포털 진입 시 전체 화면 전환 오버레이를 표시하고 우측 하단의 `다음 층으로...` 문구와 전용 군인 4프레임 보행을 재생한다. 0.6초 fade-in 직후 Scene reload와 던전 생성을 시작하고, Inspector 변수 `_minimumTravelSeconds=2.1`과 실제 던전 생성 완료를 모두 충족할 때까지 유지한 뒤 fade-out과 `N층` 표시를 순서대로 실행한다.
- 층 전환 오버레이가 활성인 동안 기존 IMGUI `GENERATING DUNGEON` 화면은 그리지 않는다. 생성 오류는 억제 대상에서 제외해 오류와 재시도 UI를 표시한다.

## Unity Scene 및 데이터 연결

- `Assets/ScriptableObjects/GameFlow/EndlessRunBalanceSettings.asset`을 생성하고 `Assets/Scenes/Game.unity`의 `/Systems/EndlessRunFlowController`에 연결했다.
- 같은 controller의 `TimeScaleController` 참조와 GameOver 결과 요약, 점수 분해, 최고 기록, 저장 실패, 완료 층 `ScrollRect`와 row template 참조를 확인했다.
- 최신 `main` `2b65e5f`의 전투 힌트 UI Scene 변경과 충돌한 `Game.unity`는 main Scene을 기준으로 `EndlessRunSceneSetup`을 다시 실행해 의미 병합했다. `TargetSelectPrompt`, `ActionModeHint`, `EndlessRunResults`, `CompletedFloorScroll`, `FloorRowTemplate`과 각 controller 참조가 한 Scene에 함께 존재한다.
- `PauseMenuController`는 main의 대상 선택 ESC 소비 가드와 Endless의 사망 후 런 포기 방지 가드를 모두 유지한다. `_battleMode`는 `/Systems/BattleModeController`를 참조한다.
- `Assets/Scenes/Game.unity`와 `Assets/Scenes/Tutorial.unity`에 각각 `FloorTransitionCanvas`를 배선했다. Tutorial의 기존 `FloorPortal`은 `Game` 로드 전에 같은 Presenter를 호출하며, `DontDestroyOnLoad` 인스턴스가 Game으로 이어진 뒤 절차적 층 생성 성공 통지를 받아 오버레이를 닫는다.
- Tutorial의 `/SystemsRoot/EndlessRunFlowController`가 시작 시 0층을 플레이 가능한 층으로 커밋하되 활성 시간을 기록하지 않는다. 0층 완료 기록과 처치 점수는 생성하지 않고 포털 완료 시 Game 1층으로 전환한다. 0층 적 스케일 조회는 1층 배율을 사용한다.
- 신규 `soldier_walk_side_sheet.png`는 세 Scene 모두 `FloorTransitionPresenter`의 UI `Image`와 프레임 배열에서만 참조한다. 월드 `SpriteRenderer`는 이 시트를 사용하지 않으며 검증 씬 플레이어도 기존 idle 시트를 유지한다.
- 최종 Editor는 Unity 6000.5.4f1, PID 38272, 프로젝트 `C:\UnityProject\NHNAIGameProject`에 연결됐다. `Game.unity`는 active·loaded·dirty false, Play Mode stopped 상태다.

## 현재 자동 검증

- Unity 컴파일: 최종 변경 뒤 `status=completed`, `failed=false`, 오류 0.
- 층별 점수 개편 집중 검증:
  - EditMode `RunScoreCalculatorTests` 7/7, `EndlessRunBalanceSettingsTests` 3/3, `PlayerPrefsRunRecordStoreTests` 10/10, `RunProgressTests` 44/44 통과.
  - PlayMode `GameOverFlowPlayModeTests` 3/3 통과. 실제 `Game.unity` 결과 패널에서 완료 2개 층과 미완료 1개 층의 행, 합계, 최고 기록, 저장 실패, 버튼 latch를 검증했다.
  - `EndlessRunSceneSetup`을 Unity Editor 메뉴로 실행해 새 점수 필드와 넓어진 층별 결과 행을 `EndlessRunBalanceSettings.asset` 및 `Game.unity`에 직렬화했다.
- 층 클리어 HP 회복은 순수 계산 경계 테스트와 실제 Game 포털 재진입 PlayMode 검증을 추가했으나, 서브 체크아웃 정책에 따라 Unity 실행은 주 체크아웃 인계 전까지 미실행이다.
- 기능 집중 EditMode·PlayMode: 기존 범위와 이번 추가분을 합쳐 누적 129/129 통과.
  - `ActiveRunClockTests` 8, `EndlessRunBalanceSettingsTests` 4, `EndlessEnemyScalingPolicyTests` 5, `RunScoreCalculatorTests` 7, `PlayerPrefsRunRecordStoreTests` 9.
  - `RunProgressTests` 44, `RoomBattleTrackerTests` 17, `EnemyCardActionResolverTests` 23, `EnemyIntentForecastTests` 5, `ProceduralLevelSceneStructureTests` 4.
  - `GameOverFlowPlayModeTests` 3: 사망 봉인/지연 표시, 실제 Game 결과 UI의 성공·저장 실패·빈 층·row 정리·버튼 latch, stale defeat generation 거부.
- 리뷰 수정 뒤 직접 영향 테스트는 `RoomBattleTrackerTests` 17/17과 `GameOverFlowPlayModeTests` 3/3으로 재통과했다.
- 최종 Console 조회에는 실제 `Error` 또는 `Exception` 항목이 없었다. PlayMode Scene 교체 중 발생한 AudioListener 중복 메시지는 일반 Log로 남았으며 테스트 실패를 만들지 않았다.
- 최신 main 통합 뒤 충돌 영향 범위를 현재 checkout에서 다시 검증했다. Unity compile은 `completed` 뒤 최종 `up_to_date`, Console Error/Warning은 0/0이다.
  - EditMode 36/36: `RoomBattleTrackerTests` 17, `ProceduralLevelSceneStructureTests` 4, `TutorialPromptQueueTests` 15.
  - PlayMode 3/3: `GameOverFlowPlayModeTests` 3.
  - Pipeline serialized-field 조회로 Endless balance/TimeScale, BattleMode target/action hint, PauseMenu battle/battleMode, GameOver row template 참조가 모두 non-null임을 확인했다.
- 층 전환 집중 검증을 추가했다.
  - EditMode `FloorTransitionSceneStructureTests` 6/6: Game·Tutorial 전환 Canvas 배선, Tutorial 런 흐름 참조와 초기 커밋 설정, UI 전용 보행 시트 참조, Game·Tutorial·검증 씬 월드 SpriteRenderer 미사용.
  - PlayMode `FloorTransitionPresenterPlayModeTests` 5/5: 로드 전 화면 덮기, 빠른 생성의 최소 표시 시간 보장, 느린 생성 완료 전 유지, 층 제목 표시 후 제거, 전환 중 일반 생성 문구 억제와 오류 우선 표시.
  - Tutorial Play Mode에서 로딩창을 활성화한 뒤 Game을 로드한 수동 E2E에서 Presenter 1개 유지, 절차적 생성 version 1 성공, 생성 오류 없음, `DisplayedFloor=1`, 로딩창 종료를 확인했다. 최종 Console Error는 0이다.
  - 실제 Tutorial 플레이어 Collider를 열린 `FloorPortal` 바깥에서 안으로 이동시키는 E2E에서 `OnTriggerEnter2D`가 0층 완료를 수락하고 Game 1층으로 이동했다. Tutorial에서 `CurrentFloor=0`, 활성 시간 0, 완료 층 0을 확인했고, 전환 뒤 완료 층 0, `DisplayedFloor=1`, 생성 version 1, 생성 오류 없음, 전환 overlay 종료, Console Error 0을 확인했다.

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
| 0.3.0 | 2026-08-09 19:54 KST | 이서영 | Game·Tutorial 공용 층 전환 UI, 전용 보행 시트 격리, 층 생성 완료 연동과 집중 검증 추가 |
| 0.3.1 | 2026-08-09 20:09 KST | 이서영 | Tutorial 플레이 가능 층 초기 커밋·시간 계측 누락 수정 및 실제 포털 충돌→Game 2층 E2E 검증 |
| 0.4.0 | 2026-08-09 20:37 KST | 이서영 | Tutorial 0층 비점수 처리, 최소 표시 시간·던전 생성 완료 이중 Gate, 일반 생성 문구 억제 및 Tutorial→Game 1층 E2E 검증 |
| 0.5.0 | 2026-08-09 22:13 KST | 이서영 | 층별 클리어·처치·고정 시간 점수, 5%p 배율, 미완료 처치 점수, 결과 행 UI와 v1 최고 점수 0 초기화 구현 및 집중 검증 |
| 0.6.0 | 2026-08-09 23:11 KST | 이서영 | 보스 층 포털 전환 시 최대 HP 50% 회복, Tutorial 0층 제외 및 관련 테스트 추가; Unity 검증 대기 상태 기록 |
