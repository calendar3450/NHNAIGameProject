# M3 Playable Integration 현재 진행내역 감사

> 이 문서는 최초 감사 시점의 기록이다. 이후 카드 둔화와 통합 씬 변경은
> [M3_CARD_SLOW_FOLLOWUP_IMPLEMENTATION_REPORT_2026-07-24.md](M3_CARD_SLOW_FOLLOWUP_IMPLEMENTATION_REPORT_2026-07-24.md)를 참조한다.

## 1. 문서 목적

이 문서는 `codex/feat/m3-playable-integration` 브랜치의 진행 상태를 다음 세 근거로 다시 판정한다.

1. `docs/` 아래 기획·규칙·아키텍처·테스트·기존 진행 보고서
2. `origin/main` 이후 현재 브랜치의 커밋 기록
3. 현재 브랜치에 실제로 존재하는 런타임 코드, 에셋, Scene, 자동화 테스트

작성일은 2026-07-24이며 최초 감사 기준 커밋은 `8b0d227`이다. 이후 PR 충돌 해결에서 `origin/main`의 `a48fe8c`까지 병합한 결과를 보정 반영했다. 로컬에만 존재하는 폰트, Render Pipeline, Unity MCP 패키지·Editor 설정 및 `.omc/` 기록은 구현 판정에서 제외했다.

## 2. 검토 범위

### 2.1 검토한 문서

구현 상태 판정에 사용한 문서:

- [COMBAT_RULES.md](../COMBAT_RULES.md)
- [CONTENT_DATA.md](../CONTENT_DATA.md)
- [DEVELOPMENT_PLAN.md](../DEVELOPMENT_PLAN.md)
- [GAME_DESIGN.md](../GAME_DESIGN.md)
- [GAME_STATE_FLOW.md](../GAME_STATE_FLOW.md)
- [TECH_ARCHITECTURE.md](../TECH_ARCHITECTURE.md)
- [TEST_PLAN.md](../TEST_PLAN.md)
- [M3_IMPLEMENTATION_STATUS_2026-07-23.md](M3_IMPLEMENTATION_STATUS_2026-07-23.md)
- [M3_PLAYABLE_INTEGRATION_IMPLEMENTATION_REPORT_2026-07-24.md](M3_PLAYABLE_INTEGRATION_IMPLEMENTATION_REPORT_2026-07-24.md)

다음 파일은 작업 양식이므로 상태 판정 근거에는 포함하지 않았다.

- [GAME_ISSUE_TEMPLATE.md](../GAME_ISSUE_TEMPLATE.md)
- [PULL_REQUEST_TEMPLATE.md](../PULL_REQUEST_TEMPLATE.md)

### 2.2 현재 브랜치 커밋

| 커밋 | 역할 |
|---|---|
| `26bb642` | 카드 모드 세션 생성·재초기화·rollback·Dispose |
| `ff7d5ce` | 액션↔카드 전환 정책, 적 suppression, 대상 사망, terminal 처리, 20초 UX |
| `008693c` | 체력·Block HUD, 실제 카드 에셋, 12장 데모 덱, `Dev_Integration` |
| `8b0d227` | 개발 계획·M3 상태·구현 보고서 갱신 |

## 3. 현재 상태 요약

| 범위 | 현재 판정 | 설명 |
|---|---|---|
| `CARD-001`~`CARD-009` 카드 런타임 | 완료 | 데이터, 덱 영역, 드로우·셔플, 에너지, 공격·방어·드로우, 턴, UI, 재진입 세션 초기화 구현 |
| M3 핵심 기능 목록 | 구현 완료 | `DEVELOPMENT_PLAN.md`의 M3 17개 항목에 대응하는 카드 루프와 자동화 근거가 존재 |
| M3 개발 Scene 구성 | 구현 완료·검증 연결 부분 완료 | Scene 구성과 참조는 구현됐지만 현재 Build Profile/공유 Scene 목록에 등록되지 않아 Scene PlayMode 테스트 3개가 clean branch 상태에서 로드에 실패 |
| M4 액션→카드 핵심 전환 | 부분 완료 | 20초, 반경 대상, 대상 선택, 입력 전환, 불릿 타임, 카드 진입은 구현됐으나 실제 입력 전체 E2E Gate가 남음 |
| M5 카드→액션 핵심 전환 | 기능 구현 완료·인수 Gate 부분 완료 | 완료 턴 3회, 에너지 3, 처리 단계·중복 전환 조건과 원자적 차감은 구현됐지만 현재 Scene 자동화 실행 전제가 누락됨 |
| M3 엄격 인수 Gate | 부분 완료 | 실제 입력 E2E, Victory/Defeat별 다중 frame 불변성, 실패 주입·Scene unload 수명주기 검증이 남음 |
| 상태 이상 | 미완료 | `ApplyStatus` 데이터 타입만 존재하며 화상·둔화·약화 런타임과 시간 환산은 미구현 |
| 액션 시간 기반 Block | 부분 완료 | 카드 턴 단위 만료는 구현됐지만 액션 3초, Pause·전환 정지, 진행률 환산은 미구현 |
| M6 전체 수직 슬라이스 | 부분 완료 | 전투와 양방향 모드 전환은 연결됐지만 보상·다음 전투·보스·클리어까지 연결되지 않음 |
| 운영 `Game.unity` | 미완료 | 현재 브랜치는 운영 Scene을 수정하지 않고 개발 Scene만 추가 |
| Web 제출 Gate | 미완료 | Windows Development Build 기록은 있으나 WebGL, Chrome, Edge, 배포 URL 검증은 없음 |

`M3 핵심 기능 구현 완료`와 `M3 전체 Gate 완료`는 같은 의미가 아니다. 현재 브랜치는 카드 전투와 모드 전환의 개발용 플레이 루프를 구현했지만, 상위 게임 흐름과 배포 Gate까지 완료하지 않았다.

## 4. 문서에 명시됐고 실제 코드에서도 확인된 완료 사항

### 4.1 카드 데이터, 덱, 손패, 에너지

문서 계획:

- `CARD-001`~`CARD-004`
- `CARD-E-001`~`CARD-E-008`
- `CARD-E-020`~`CARD-E-025`

실제 구현:

- `CardData`, `CardEffectData`와 데이터 검증
- `CardRuntime` 인스턴스와 Draw·Hand·Discard·Exhaust 영역
- Fisher–Yates 셔플과 버림 더미 재사용
- 손패 드로우와 전체 손패 버림
- 최대 에너지 회복과 원자적 비용 지불

기존 M3 상태 보고서의 완료 판정과 현재 코드가 일치한다.

### 4.2 공격·방어·드로우 카드와 카드 턴

문서 계획:

- `CARD-005`~`CARD-007`
- `CARD-E-030`~`CARD-E-032`
- `CARD-E-040`~`CARD-E-045`

실제 구현:

- 공격 카드는 `CardBattleController → CardEffectResolver → DamageResolver → EnemyState` 공통 피해 경로 사용
- 방어 카드는 공통 `PlayerState.Block` 증가
- 드로우 카드는 실제 가능한 수만큼 손패 추가
- 적 행동 전까지 완료 턴을 올리지 않고 적 행동 완료 후 증가
- 다음 턴에 에너지 회복, 손패 드로우, 적 의도 재설정 및 표시

### 4.3 카드 UI

문서 계획:

- `CARD-008`
- 에너지, 손패, 턴, 적 의도 표시와 카드·턴 버튼 입력

실제 구현:

- `CardView`, `CardHandPresenter`, `CardBattleHudPresenter`
- 카드 View 풀 재사용
- 카드 클릭, 턴 종료, 적 행동 완료 요청
- Energy, Draw, Hand, Discard, Exhaust 및 총 카드 수 표시
- phase, duel 활성 여부, 선택 대상 생존, resolving, energy에 따른 입력 잠금

### 4.4 카드 모드 재진입

문서 계획:

- `CARD-009`
- 이전 카드 영역 정리
- 전투 덱 재구성·셔플
- 시작 손패, 에너지, 완료 턴, 적 의도 재초기화

실제 구현:

- `CardModeSessionInitializer`가 매 진입마다 새 `DeckRuntime`, `CardBattleController`, `CardTurnController` 생성
- 시작 손패 5장, 에너지 3, 완료 턴 0
- 첫 턴 시작 실패 시 이전 turn bookkeeping 복원
- 세션 종료 시 `BlockRuntime` 구독, 적 의도, resolving 상태 정리
- HUD의 deck·turn·combatant listener는 `CardBattleHudPresenter.Unbind()`에서 별도 정리

근거:

- `Assets/Scripts/Cards/CardModeSession.cs`
- `Assets/Scripts/Cards/CardModeSessionInitializer.cs`
- `Assets/Tests/EditMode/CardModeSessionTests.cs`

### 4.5 액션→카드 진입 조건

문서 계획:

- 액션 진입 후 20초 미만에는 카드 모드 진입 불가
- 20초 이상이고 반경 내 유효한 적이 있어야 대상 선택 가능
- 20초는 자동 전환 시간이 아니라 수동 요청 해금 시간

실제 구현:

- `_actionSecondsBeforeCardMode = 20f`
- `_targetSearchRadius = 8f`
- 전환 중이 아니고, 시간이 충족되고, 후보 적이 있어야 진입 가능
- Action HUD에 남은 시간, 적 감지 필요 여부, `TAB` 안내 표시

근거:

- `Assets/Scripts/Battle/BattleModePolicy.cs`
- `Assets/Scripts/Battle/BattleModeController.cs`
- `Assets/Tests/EditMode/BattleModePolicyTests.cs`

### 4.6 카드→액션 수동 복귀

문서 계획:

- 완료 턴 3회 이상
- 현재 에너지 3 이상
- 카드 또는 적 행동 처리 중이 아님
- 전환 요청 성공 시 에너지 3 소비
- 실패 시 에너지 변화 없음

실제 구현:

- 플레이어 카드 단계 조건까지 포함한 복귀 정책
- 전환 commit이 비용 검증과 차감을 한 번만 실행
- 중복 요청과 처리 중 요청 거부
- 액션 복귀 시 카드 UI·입력·대상·시간 상태 정리

### 4.7 선택 적 사망과 전투 종료

문서 계획:

- 선택 적 사망 후 다른 적 생존 시 무비용 액션 복귀
- 모든 적 사망 시 Victory
- 플레이어 사망 시 Defeat
- terminal 이후 전투 입력과 탄환 처리 차단

실제 구현:

- 카드 효과 처리 중 사망 이벤트는 pending 상태로 기록하고 처리 완료 후 판정
- 생존 적이 있으면 자동 복귀 commit 사용
- 마지막 적 사망 또는 플레이어 사망 시 `BattleResolving`
- terminal latch가 이후 action update와 projectile hit를 차단
- Defeat에서는 활성 탄환을 즉시 풀로 반환하고 Victory에서는 `main` 정책에 따라 자연 소멸

현재 terminal 상태에서 게임이 멈추는 것은 M3 범위에서는 의도된 동작이다. 다만 상위 상태 흐름이 요구하는 `BattleEnded → RewardGenerating`은 아직 연결되지 않았다.

### 4.8 비선택 적 suppression

문서 계획:

- 카드 모드 동안 선택하지 않은 생존 적 정지
- 액션 복귀 시 이전 상태에서 재개

실제 구현:

- 참조 카운트 기반 `EnemySimulationClock` suppression lease
- 중복 lease와 중복 `Dispose`에 안전
- 정지 중 `BurstFireSchedule`을 tick하지 않아 공격 진행점 보존
- 이동 정책과 `Rigidbody2D` 속도도 suppression 및 terminal 동안 정지
- 복귀 후 중단 지점부터 공격 스케줄과 이동 정책 진행

`origin/main` 병합 후 현재 구현은 고정 포탑뿐 아니라 Chase·Territory 이동 정책과 Aimed·Fan·Ring 탄막을 포함한다. suppression은 공격 스케줄, 탄환 생성, 이동 정책 tick과 물리 속도를 함께 정지한다. 실시간 상태 효과 로직은 아직 없으므로 해당 시스템까지 검증했다고 확대 해석하면 안 된다.

### 4.9 실제 카드 콘텐츠와 개발 Scene

문서 계획:

- `CONTENT-004` 실제 카드 최소 5장
- `Dev_Integration.unity` 개발 검증 Scene
- `Game.unity` 보호

실제 구현:

| 카드 | 비용 | 효과 | 데모 덱 수량 |
|---|---:|---|---:|
| Basic Attack | 1 | 피해 5 | 3 |
| Basic Defense | 1 | Block 5 | 2 |
| Extra Draw | 1 | 2장 드로우 | 2 |
| Heavy Attack | 2 | 피해 10 | 3 |
| Heavy Defense | 2 | Block 10 | 2 |

`Dev_Integration.unity`에는 다음이 직렬화돼 있다.

- 액션·카드 전투 Controller
- 플레이어와 적 2기
- 20초 진입 대기와 반경 8m
- 실제 카드 에셋으로 구성된 12장 덱
- 시작 Hand 5 / Draw 7
- 플레이어·선택 적 체력바와 Block HUD

Scene과 콘텐츠는 `M3IntegrationSceneBuilder`로 다시 생성할 수 있다.

## 5. 기존 계획보다 추가로 구현됐거나 코드에서 더 구체화된 사항

다음 항목은 상위 기획 문서의 기능명보다 구현이 더 구체적이거나, 기존 진행 문서에 세부 계약이 충분히 드러나지 않은 사항이다.

| 추가 구현 또는 구체화 | 실제 보장 |
|---|---|
| 카드 세션 생성 실패 rollback | 첫 턴 시작 또는 HUD 연결 실패 시 완료 턴, resolving, 액션 경과 시간과 기존 전투 상태 복원 |
| idempotent 세션 종료 | `CardModeSession.Dispose()` 중복 호출이 안전하며 `BlockRuntime` 구독, 현재 적 의도와 resolving 상태를 정리; HUD listener는 `Unbind()`에서 별도 해제 |
| 지연 사망 callback 세대 검사 | 이전 카드 세션에서 늦게 도착한 대상 사망 이벤트를 session generation으로 무시 |
| 참조 카운트 suppression | 여러 정지 요청을 독립 lease로 관리하고 중복 해제 방지 |
| 공격 스케줄 진행점 보존 | suppression 중 schedule tick을 멈추므로 복귀 시 처음부터 재시작하지 않음 |
| terminal projectile 차단 | 이후 hit 및 action elapsed update를 거부; Defeat는 pool을 즉시 비우고 Victory는 자연 소멸 유지 |
| HUD 대상 listener 교체 | 선택 적 변경 시 이전 적의 체력 이벤트를 해제하고 새 적에만 구독 |
| HUD 수명주기 방어 | Disable, Re-enable, Unbind, Destroy에서 hand·deck·combatant listener 정리 및 현재값 복원 |
| HUD 참조 엄격 검증 | `requireCombatantHud`가 켜진 M3 Scene은 체력 Text·Slider와 Block 참조 5개가 없으면 bind/생성 검증 실패 |
| Slider 범위 보정 | 체력 Slider에 현재값을 0~최대 체력 범위로 clamp |
| 기존 개발 Scene 규칙 통합 | `Dev_CoreCard`도 동일한 `CardModeSessionInitializer`를 사용해 세션 생성 규칙 이중화 방지 |
| 카드 영역 총합 표시 | Draw·Hand·Discard·Exhaust 합계를 `Total`로 표시하고 12장 보존 테스트 |

## 6. 문서와 실제 구현 사이의 차이

### 6.1 실제 카드 5종의 구성

`CONTENT_DATA.md`는 MVP 카드 4·5번을 둔화와 강화/버프로 제안한다. 현재 실제 에셋은 Heavy Attack과 Heavy Defense다.

따라서:

- 실제 카드 에셋 5종이라는 수량 기준: 완료
- `CONTENT_DATA.md`의 지정 카드 구성 기준: 불일치
- 상태 이상 카드와 액션 연동 카드 기준: 미완료

### 6.2 “카드 10~12장”의 의미

`GAME_DESIGN.md`의 시간이 남을 경우 구현 항목인 “카드 10~12장”은 서로 다른 카드 정의 수로 읽힐 수 있다. 현재 구현은 5개 정의를 중복 배치한 12장 데모 시작 덱이다.

현재 상태를 “카드 콘텐츠 12종 완료”로 표현하면 안 된다.

### 6.3 방어도 유지 시간

`CONTENT_DATA.md` 일부 문구는 방어도 유지 시간이 결정 필요라고 남아 있지만 이후 문서는 카드 1턴 = 액션 3초를 확정했다.

현재 코드는 카드 턴 단위 만료만 구현한다. 액션 3초와 공통 `StatusTimingConfig` 계약은 아직 구현되지 않았다.

### 6.4 비선택 적 정지 범위

상위 문서는 이동, 공격, AI, 탄막, 상태 효과, 물리 위치까지 모두 정지하도록 요구한다. 현재 구현은 공격 스케줄·탄환 생성과 Chase·Territory 이동 정책 및 `Rigidbody2D` 속도를 같은 suppression 계약으로 정지한다.

실시간 상태 효과가 추가되면 같은 suppression 계약에 연결하는 후속 작업이 필요하다.

### 6.5 테스트 계획의 체크 상태와 현재 재현성 결함

`TEST_PLAN.md`의 제출 전 체크리스트는 아직 미체크 상태지만 기존 실행 기록에는 다음 결과가 있다.

- EditMode 309/309
- PlayMode 61/61
- `Dev_Integration` Scene issue 0
- Play/Stop Console error/warning 0
- Windows Development Build 성공

이 수치는 M3 브랜치의 기존 검증 기록이며, Web 제출 Gate 통과를 의미하지 않는다.

이번 감사에서 전체 테스트를 다시 실행한 결과는 기존 기록과 달랐다.

- EditMode: 309/309 통과
- PlayMode: 58/61 통과, 3개 실패

실패한 테스트:

- `M3IntegrationScenePlayModeTests.SelectedTargetDeath_TransitionsToSurvivorThenVictory`
- `M3IntegrationScenePlayModeTests.PlayerDeath_CleansCardSessionAndRemainsTerminal`
- `M3IntegrationScenePlayModeTests.ThreeCompletedTurnsAndFullEnergy_AllowManualActionReturn`

세 테스트 모두 기능 assertion 이전에 `SceneManager.LoadSceneAsync("Dev_Integration")`가 실패했다. 현재 `ProjectSettings/EditorBuildSettings.asset`에는 `SampleScene.unity`만 있고 `Dev_Integration.unity`는 활성 Build Profile 또는 shared scene list에 포함되지 않는다.

따라서 기존 `61/61` 기록은 당시 Editor/Build Settings 상태에서는 유효했지만 현재 커밋된 브랜치만으로 재현되지 않는다. 다음 중 하나를 커밋 가능한 계약으로 확정해야 한다.

- `Dev_Integration.unity`를 테스트가 사용하는 Build Profile 또는 shared scene list에 등록
- PlayMode 테스트가 Build Settings에 의존하지 않는 Editor 전용 Scene 로드 경로 사용

### 6.6 전체 전투 흐름

현재 구현은 Victory/Defeat를 판정하고 `BattleResolving`에서 terminal simulation을 유지한다. 문서의 전체 흐름은 이후 `BattleEnded`, 보상 생성·선택·적용, 다음 방 또는 GameClear까지 요구한다.

따라서:

- M3 전투 terminal 판정: 구현
- M6/M7 전체 게임 흐름: 미완료

## 7. 아직 구현되지 않았거나 추가 검증이 필요한 사항

### 7.1 M3 인수 검증

- `Dev_Integration` Scene 테스트의 Build Profile/shared scene 등록 누락 해결
- 실제 `TAB`, 마우스 대상 선택, 카드 클릭, 턴 버튼을 잇는 전체 입력 E2E
- Victory와 Defeat 각각의 카드 통합 경로를 여러 frame 동안 검증
- 카드 세션 생성, HUD bind, 전환 처리의 실패 주입
- 관련 컴포넌트 Disable, Destroy, Scene unload 시 전체 cleanup
- 이동형 적과 상태 효과가 포함된 비선택 적 suppression 검증

### 7.2 상태 이상

- `ApplyStatus` 효과 실행
- 화상, 둔화, 약화
- 중첩과 단위 진행률
- 카드 1턴↔액션 설정 초 환산
- Pause·전환 중 시간 정지

### 7.3 Block

- `StatusTimingConfig`
- 액션 모드 기준 3초 만료
- `UnitProgressSeconds`
- 카드 턴과 액션 시간 사이 진행률 유지
- Pause·전환 연출 중 진행 정지

### 7.4 콘텐츠와 전체 게임

- `CONTENT_DATA.md`가 요구하는 둔화·강화/버프 카드
- 소멸 카드의 Exhaust 이동 API와 `CARD-E-009`
- 운영 `Game.unity` 승격
- 보상 3개 생성·선택·적용
- 일반 전투 2회, 보스, GameOver, GameClear
- WebGL 빌드
- Chrome·Edge 실행
- 실제 배포 URL 검증

## 8. 테스트와 검증 근거

기존 브랜치 보고서에 기록된 전체 검증:

| 검증 | 기록 |
|---|---|
| Unity EditMode | 309/309 통과 |
| Unity PlayMode | 61/61 통과 |
| Scene validation | issue 0, missing script 0, broken prefab 0 |
| Play/Stop smoke | Console error/warning 0 |
| Windows Development Build | 성공 |
| 독립 코드 검토 | 승인 |
| 독립 안전성 검토 | 승인 |

이번 진행 감사에서 새로 실행한 결과:

| 검증 | 결과 |
|---|---|
| Unity EditMode | 309/309 통과, 1.682초 |
| Unity PlayMode | 58/61 통과 |
| PlayMode 실패 원인 | `Dev_Integration` Build Profile/shared scene 미등록으로 Scene 로드 실패 3건 |
| `origin/main` 병합 컴파일 | Runtime, Editor, EditMode test, PlayMode test assembly 모두 오류 0 |

실패는 카드 전투 assertion에서 발견된 동작 회귀가 아니라 Scene 테스트의 실행 전제 누락이다. 하지만 현재 브랜치를 checkout한 환경에서 전체 테스트가 통과하지 않는다는 점은 동일하므로 인수 Gate의 실제 결함으로 기록한다.

PR 충돌 해결 후 별도 Unity BatchMode 검증은 로컬 Package Manager의 `path undefined` 오류로 코드 컴파일 전에 중단됐다. 대신 정상 Editor가 생성한 프로젝트 참조를 사용해 네 assembly를 직접 컴파일했으며 오류는 없었다. 따라서 위 309/309와 58/61은 병합 전 Unity Test Runner 결과이고, 병합 후 전체 Test Runner 재실행은 여전히 필요하다.

테스트 코드와 과거 통과 기록을 포함해 확인한 자동화 근거:

- 카드 세션 초기화·재진입·rollback·Dispose
- 19.99초/20초 경계와 대상 후보 조건
- 3턴/에너지 3 전환 조건과 원자적 비용 차감
- suppression 참조 카운트와 공격 스케줄 진행점 보존
- terminal latch의 후속 update·hit 차단
- 카드 에셋 5종과 정확한 12장 분포
- Hand 5 / Draw 7 및 카드 영역 총합 보존
- HUD 체력·Block 즉시 갱신과 listener 수명주기
- 대상 사망 후 생존 적 액션 복귀, 마지막 적 Victory, 플레이어 Defeat

## 9. 최종 판정

현재 브랜치는 다음 상태다.

> M3 카드 전투 최소 루프, 재진입 세션, 양방향 핵심 전환, 선택 적 사망 분기, 비선택 적의 공격·이동 suppression, 실제 카드 5종으로 구성한 12장 데모 덱, 체력·Block HUD, 전용 개발 Scene 및 자동화 회귀는 구현됐다.

동시에 다음 경계가 남아 있다.

> 실제 입력 기반 인수 검증, 이동형 적까지 포함한 완전한 1:1 격리, 상태 이상과 액션 시간 기반 Block, 운영 Scene, 보상·다음 전투·보스·클리어, Web 배포는 아직 완료되지 않았다.

따라서 가장 정확한 상태 표기는 다음과 같다.

- **M3 핵심 기능 구현:** 완료
- **M3 개발 Scene 구성:** 구현 완료
- **M3 개발 Scene 자동화 재현성:** 부분 완료
- **M3 엄격 인수 Gate:** 부분 완료
- **M3를 포함한 전체 MVP 수직 슬라이스:** 부분 완료
- **제출 및 Web 배포 Gate:** 미완료
