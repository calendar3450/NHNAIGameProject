# M3 공유 전투 후속 통합 진행 보고서 — 2026-07-27

## 0. 문서 정보

| 항목 | 내용 |
|---|---|
| 문서 상태 | 최신 완료본 |
| 버전 | 1.1.2 |
| 큰 기능 단위 | M3 공유 전투 상태·방어도·통합 Gate |
| 최초 작성일 | 2026-07-27 |
| 최종 수정 시간 | 2026-07-28 01:35 KST |
| 담당자 | 이서영 |
| 필수 공유 대상 | 민정기 (액션 모드 후속 범위) |
| 관련 브랜치 | `codex/m3-followup-gates` |
| 관련 작업 범위 | `FOLLOWUP-M3-ACCEPTANCE`, `STATUS-001/002/004`, `BLOCK-001` |
| 검증 Scene | `Assets/Scenes/Development/Dev_Integration.unity` |

## FOLLOWUP-M3-ACCEPTANCE

- 보상 후보 수 검증을 Unity의 NUnit 호환 방식인 `candidates.Count` 직접 비교로 수정했다.
- `Dev_Integration` PlayMode 테스트가 임의의 방 대신 적 3기가 구성된 `Room2`를 명시적으로 활성화한다.
- 테스트용 Keyboard/Mouse 장치를 생성해 TAB 진입, 마우스 대상 선택, EventSystem을 통한 실제 CardView 및 턴 버튼 클릭 경로를 검증한다.
- Victory/Defeat 이후 10프레임 동안 결과, terminal latch, 카드 세션, suppression 및 컨텍스트 정리 상태가 불변인지 검증한다.
- 세션 생성·suppression·입력 freeze 이후 카메라 전환 실패 rollback과 활성 세션의 Disable/Destroy/Scene unload 정리를 검증한다.

검증 결과:

- Unity 6000.5.4f1 스크립트 컴파일 완료, Console 컴파일 오류 0건.
- EditMode `Game.Tests.EditMode.RewardRollerTests`: 8 passed, 0 failed.
- PlayMode `Game.Tests.PlayMode.M3IntegrationScenePlayModeTests`: 7 passed, 0 failed.

## STATUS-001

- 순수 C# `StatusTimingConfig`를 추가하고 액션 상태 단위의 기본값을 3초로 정의했다.
- 모드 전환과 게임 일시정지 중 진행을 멈추는 정책을 기본값으로 제공한다.
- 액션 상태 단위 시간은 유한한 양수만 허용하며 잘못된 값은 생성 시 거부한다.
- `BattleContext`의 기존 생성자는 유지하고, 설정 주입 생성자와 읽기 전용 설정 속성을 추가했다.

검증 결과:

- Unity 6000.5.4f1 스크립트 컴파일 완료, Console 컴파일 오류 0건.
- EditMode `Game.Tests.EditMode.StatusTimingConfigTests`: 10 passed, 0 failed.
- EditMode `Game.Tests.EditMode.BattleContextTests`: 12 passed, 0 failed.

## STATUS-002

- `StatusEffects.AdvanceActionTime`을 추가해 상태 효과의 액션 경과 초를 현재 단위 진행률에 누적하고, 단위 경계에서 중첩을 감소시키도록 했다.
- 큰 delta에서 여러 단위를 한 번에 소모하고 마지막 단위가 끝나는 즉시 효과를 제거하도록 구현했다.
- 상태 효과 재적용과 카드 턴 감소는 액션 모드에서 누적한 부분 진행률을 보존한다.
- 음수, NaN, Infinity delta는 변경 없이 거부하고 0초는 명시적인 무변경으로 처리한다.

검증 결과:

- Unity 6000.5.4f1 스크립트 컴파일 완료, Console 컴파일 오류 0건.
- EditMode `Game.Tests.EditMode.StatusEffectsTests`: 18 passed, 0 failed.

## STATUS-004

- `ActionBattleController`가 주입된 delta를 사용하는 단일 진행 경로에서만 액션 경과 시간과 PlayerState 및 생존 EnemyState의 상태 시간을 진행하도록 통합했다.
- ActionMode, 비terminal 조건을 만족하고 Pause 정책이 진행을 허용할 때만 tick하며, CardTargetSelection/CardMode/ModeTransitionToCard/ModeTransitionToAction에서는 진행하지 않는다.
- `BattleModeController`는 카드 진입과 액션 복귀 전에 전환 모드를 명시하고, 카드 세션과 HUD 바인딩 준비 뒤 패널을 활성화하기 직전에 최종 모드로 커밋한다. 실패 시 기존 정리 경로를 통해 ActionMode와 공유 상태를 rollback한다.
- `CardModeSessionInitializer`는 ModeTransitionToCard 계약을 허용하고, 첫 카드 턴 초기화 중에만 동기적으로 CardMode 계약을 노출한 뒤 전환 상태를 복원한다.
- Slow의 기존 탄환 속도 `x0.75` 경로는 유지되며, 기본 설정 6초 만료 후 `HasSlow`가 false로 복귀하는 것을 검증했다.

검증 결과:

- Unity 6000.5.4f1 스크립트 컴파일 완료, Console 컴파일 오류 0건.
- PlayMode `Game.Tests.PlayMode.StatusActionProgressionPlayModeTests`: 4 passed, 0 failed.
- EditMode `Game.Tests.EditMode.CardModeSessionTests`: 5 passed, 0 failed (job `515988a57cc944c7a72be27d9b7e36d6`).
- 보정 후 PlayMode `StatusActionProgressionPlayModeTests`와 `M3IntegrationScenePlayModeTests` 조합 실행: 11 passed, 0 failed (job `fa7f0026b7ca4346bd073be1a3594c9c`).

## BLOCK-001

- `BlockRuntime`에 액션 모드 부분 진행 시간과 주입형 시간 진행 경로를 추가했다. 정확한 단위 경계와 큰 delta를 한 번에 처리하며, 만료 시 공유 `PlayerState.Block`을 한 번만 제거한다.
- 피해로 방어도가 먼저 소진되면 남은 단위와 부분 진행 시간을 함께 초기화하고, 방어도 추가 획득 시 전체 유지시간 1단위와 진행률 0으로 갱신한다.
- 카드 턴 단위 감소는 액션 모드에서 누적된 부분 진행률을 보존한다.
- `BattleModeController`가 공유 PlayerState 기준 `BlockRuntime`을 지연 생성하고, `CardDuelRunner` → `CardModeSessionInitializer` → `CardTurnController` 경로에 비소유 참조로 주입한다. 카드 세션 종료는 공유 런타임을 폐기하지 않으며 Controller Disable/Destroy에서만 구독을 해제한다.
- 방어도 시간은 상태 이상·액션 진입 시계와 같은 `ActionBattleController`의 단일 tick에서 진행한다. 비terminal·비Pause `ActionMode`에서만 함께 진행하며 CardTargetSelection, CardMode, 양방향 전환 중에는 함께 정지한다.

검증 결과:

- Unity 6000.5.4f1 스크립트 컴파일 완료, Console 컴파일 오류 0건.
- EditMode `BlockRuntimeTests`, `CardModeSessionTests`, `CardTurnControllerTests`: 41 passed, 0 failed (job `d35f00511d2249088ae021501f7e2aaf`).
- PlayMode `Game.Tests.PlayMode.BlockDurationPlayModeTests`: 2 passed, 0 failed (job `2b6bddd9bbc547baae4f4fe5bbd1983d`).
- PlayMode `BlockDurationPlayModeTests`와 `M3IntegrationScenePlayModeTests` 회귀 조합: 9 passed, 0 failed (job `c0aa204bd5bb42768383ffdf1259005d`).

## 최종 통합 Gate

- Victory 보상 패널의 의도적인 `Time.timeScale = 0`이 뒤따르는 물리 PlayMode 테스트에 누출되지 않도록 `M3IntegrationScenePlayModeTests`의 fixture teardown에서 전역 시간 배율을 복원했다.
- 전체 EditMode: 424 passed, 0 failed (job `03dea8214ebc4e7c9c89c27c90d048d4`).
- 전체 PlayMode: 75 passed, 0 failed (job `2e2253990b074db69aac7c8fe656f63c`).

## 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 1.0.0 | 2026-07-27 KST | 이서영 | M3 acceptance, 상태 시간 환산, Slow 만료, Block 공유 수명주기와 통합 Gate 결과 기록 |
| 1.1.0 | 2026-07-27 13:58 KST | 이서영 | 큰 기능 단위를 공유 전투 상태·방어도·통합 Gate로 명시하고 표준 문서 정보·변경 이력 추가 |
| 1.1.1 | 2026-07-27 14:07 KST | 이서영 | 카드 모드·통합과 액션 모드의 실제 담당자 구분을 문서 정보에 반영 |
| 1.1.2 | 2026-07-28 01:35 KST | 이서영 | 문서 담당자를 실제 수정자로 정정하고 액션 협업자는 필수 공유 대상으로 분리 |
