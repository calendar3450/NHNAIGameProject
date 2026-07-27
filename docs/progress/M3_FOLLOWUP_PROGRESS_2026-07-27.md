# M3 Follow-up Progress — 2026-07-27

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
