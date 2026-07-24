# M3 Playable Integration 구현 진행 보고서

## 1. 작업 개요

| 항목 | 내용 |
|---|---|
| 작업일 | 2026-07-24 |
| 작업 브랜치 | `codex/feat/m3-playable-integration` |
| 검증 Scene | `Assets/Scenes/Development/Dev_Integration.unity` |
| 운영 Scene 정책 | `Game.unity`는 생성하거나 수정하지 않음 |
| 구현 상태 | 요청된 M3 핵심 플레이 루프 및 임시 UX 구현 완료 |

이번 작업은 기존 액션 전투와 카드 전투를 하나의 개발용 Scene에서 연결하고, 다음 흐름을 반복해서 확인할 수 있게 만드는 것을 목표로 했다.

```text
액션 전투
→ 카드 모드 진입 조건 충족
→ 적 선택 및 카드 전투
→ 카드 3턴 진행
→ 에너지 3을 소비하고 액션 모드 복귀
→ 카드 모드 재진입 시 새 세션 생성
→ 선택 적 사망 시 액션 복귀 또는 전체 적 사망 시 Victory
```

## 2. 구현 결과

### 2.1 카드 모드 세션 수명주기

- 카드 모드에 진입할 때마다 새로운 `CardModeSession`을 생성한다.
- 덱, 손패, 에너지, 완료 턴, 적 의도를 새로 초기화한다.
- 세션 생성 실패 시 이전 `BattleContext` 상태로 되돌린다.
- 세션 종료 시 이벤트 구독과 카드 런타임 참조를 정리한다.

재진입 초기 상태:

- 완료 턴: `0`
- 에너지: `3`
- 시작 손패: `5장`
- 전체 덱: `12장`

### 2.2 카드 모드에서 액션 모드로 복귀

수동 복귀에는 다음 조건이 모두 필요하다.

| 조건 | 요구값 |
|---|---|
| 완료 턴 | 3턴 이상 |
| 현재 에너지 | 3 이상 |
| 카드 단계 | `PlayerCardPhase` |
| 카드 처리 | 진행 중이 아님 |
| 모드 전환 | 진행 중이 아님 |

복귀가 성공하면 에너지 3을 한 번만 소비한다. 조건 검증이나 전환이 실패하면 에너지와 모드 상태를 변경하지 않는다.

### 2.3 비선택 적 시뮬레이션 정지

- 카드 모드 진입 시 선택하지 않은 생존 적에 simulation suppression lease를 적용한다.
- 정지된 적은 이동, 공격 스케줄 진행, 탄환 생성을 수행하지 않는다.
- 액션 모드 복귀, 대상 사망, 승패 확정, 컴포넌트 종료 시 동일한 정리 경로로 lease를 반환한다.
- 중복 정지와 중복 해제가 발생해도 참조 카운트가 안전하게 유지된다.

### 2.4 대상 사망과 승패 처리

| 상황 | 결과 |
|---|---|
| 선택 적 사망, 다른 적 생존 | 에너지 비용 없이 `ActionMode` 복귀 |
| 마지막 적 사망 | `Victory`, `BattleResolving` 유지 |
| 플레이어 사망 | `Defeat`, `BattleResolving` 유지 |

모든 적 처리 후 게임이 멈추는 terminal 동작은 의도된 기존 동작으로 유지했다. 대신 정리 과정에서 `Time.timeScale`, 카드 세션, 입력, 적 suppression 상태가 잘못 남지 않도록 보강했다.

### 2.5 실제 카드 콘텐츠와 12장 데모 덱

지속성 `CardData`와 `CardEffectData` 에셋 5종을 추가했다.

| 카드 ID | 비용 | 효과 | 덱 수량 |
|---|---:|---|---:|
| `card.basic_attack` | 1 | 선택 적에게 피해 5 | 3 |
| `card.basic_defense` | 1 | Block 5 획득 | 2 |
| `card.extra_draw` | 1 | 카드 2장 드로우 | 2 |
| `card.heavy_attack` | 2 | 선택 적에게 피해 10 | 3 |
| `card.heavy_defense` | 2 | Block 10 획득 | 2 |

첫 손패 5장 이후 Draw pile에 7장이 남으므로 드로우 효과와 다음 손패 구성을 확인할 수 있다. 카드가 Draw, Hand, Discard, Exhaust 영역을 이동해도 총 12장이 보존되는지 테스트한다.

### 2.6 카드 모드 진입 UX

Action HUD에 임시 진입 안내를 추가했다.

- 카드 모드 진입까지 남은 20초 countdown
- 반경 8m 안의 적 감지 여부
- 시간과 적 조건이 모두 충족되면 `TAB: enter card mode` 표시

이 표시는 카드 모드 진입 가능 시점을 수동 플레이에서 파악하기 어렵던 문제를 해결하기 위한 임시 UX다.

### 2.7 카드 전투 HUD

카드 전투 패널에 다음 상태를 추가했다.

- 플레이어 현재/최대 체력 Text 및 Slider
- 선택 적 현재/최대 체력 Text 및 Slider
- 플레이어 현재 Block
- 에너지와 Draw/Hand/Discard/Exhaust 카드 수

체력과 Block은 `PlayerState`와 `EnemyState` 이벤트가 발생하는 즉시 갱신된다. 선택 대상 변경, HUD 비활성화, 재활성화, Unbind, Destroy 경로에서 이벤트 구독을 안전하게 교체하거나 해제한다.

`requireCombatantHud` 직렬화 플래그를 사용해 기존 개발용 HUD 호환성을 유지하면서 `Dev_Integration`에서는 신규 체력·Block 참조 5개를 필수로 검증한다.

### 2.8 개발용 통합 Scene

`Assets/Scenes/Development/Dev_Integration.unity`에는 다음 구성을 연결했다.

- 실제 액션 전투 컨트롤러
- 플레이어와 적 2기
- 액션 HUD와 카드 전투 HUD
- 카드 입력 맵과 CardView prefab
- 실제 카드 에셋으로 구성된 12장 덱
- 플레이어/적 체력바와 Block 표시

Scene은 Editor builder로 다시 생성할 수 있다.

```text
Game/Setup/3. Create M3 Integration Content and Dev Scene
```

## 3. 주요 변경 파일

신규 핵심 파일:

- `Assets/Scripts/Cards/CardModeSession.cs`
- `Assets/Scripts/Cards/CardModeSessionInitializer.cs`
- `Assets/Scripts/Enemies/EnemySimulationClock.cs`
- `Assets/Editor/M3/M3IntegrationSceneBuilder.cs`
- `Assets/Scenes/Development/Dev_Integration.unity`
- `Assets/Tests/EditMode/CardModeSessionTests.cs`
- `Assets/Tests/EditMode/M3IntegrationContentTests.cs`
- `Assets/Tests/PlayMode/M3IntegrationScenePlayModeTests.cs`
- `Assets/ScriptableObjects/Cards/`
- `Assets/ScriptableObjects/CardEffects/`

주요 수정 파일:

- `Assets/Scripts/Battle/ActionBattleController.cs`
- `Assets/Scripts/Battle/BattleModeController.cs`
- `Assets/Scripts/Battle/BattleModePolicy.cs`
- `Assets/Scripts/Cards/CardTurnController.cs`
- `Assets/Scripts/Enemies/EnemyController.cs`
- `Assets/Scripts/UI/Cards/CardBattleHudPresenter.cs`
- 관련 EditMode 및 PlayMode 테스트

## 4. 검증 결과

| 검증 | 결과 |
|---|---|
| Unity EditMode | 309/309 통과 |
| Unity PlayMode | 61/61 통과 |
| Scene validation | issue 0, missing script 0, broken prefab 0 |
| Play/Stop smoke | Console error/warning 0 |
| Windows Development Build | 성공 |
| 독립 코드 검토 | 승인 |
| 독립 안전성 검토 | 승인 |
| `git diff --check` | 통과 |

런타임 확인 결과 카드 모드 진입 직후 다음 값이 표시된다.

```text
Player HP 100 / 100
Enemy HP 30 / 30
Block 0
Energy 3 / 3
Total 12 | Draw 7 | Hand 5
```

## 5. 이번 커밋에서 제외할 변경

다음 변경은 M3 구현과 별개의 사용자 또는 도구 설정이므로 커밋 범위에서 제외한다.

- `Assets/Art/Fonts/NanumGothic SDF.asset`
- `Packages/manifest.json`
- `Packages/packages-lock.json`
- `ProjectSettings/Packages/com.unity.ai.assistant/Settings.json`
- `ProjectSettings/UnityConnectSettings.asset`
- `.omc/` 실행 상태, 테스트 결과 텍스트 및 스크린샷

`Game.unity`는 이번 작업에서 변경하지 않았다.

## 6. 남은 후속 범위

이번 요청 범위는 완료됐지만 M3 전체 계획에는 다음 후속 작업이 남아 있다.

- 실제 키보드·마우스 입력 전체 경로 E2E 자동화
- Victory/Defeat 이후 다중 frame 불변성 통합 검증 확대
- 상태 이상 카드와 카드 턴↔액션 시간 환산
- 카드에서 얻은 Block의 액션 모드 시간 기반 만료
- 운영 Scene 승격과 배포 대상 빌드 검증
