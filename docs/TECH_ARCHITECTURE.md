# TECH_ARCHITECTURE.md

## 0. 문서 정보

| 항목 | 내용 |
|---|---|
| 문서 상태 | 구현 구조 반영 |
| 버전 | 2.2.0 |
| 최종 수정일 | 2026-08-09 20:37 KST |
| 관련 문서 | `COMBAT_RULES.md`, `GAME_STATE_FLOW.md`, `MVP_CARD_SPECIFICATION.md`, `DEVELOPMENT_PLAN.md`, `TEST_PLAN.md`, `CARD_MODE_DEMO_UI_FLOW_SPEC.md`, `ENDLESS_SCORE_REQUIREMENTS.md` |
| 담당자 | 이서영 |
| 필수 공유 대상 | 민정기 (액션 투사체 피해, 보스 행동·탄막 불변, 일반 조우 통합) |

---

## 1. 문서 목적

이 문서는 하이브리드 덱빌딩 액션 로그라이크의 Unity 기술 구조를 정의한다.

주요 목적은 다음과 같다.

- 카드 모드와 액션 모드가 하나의 전투 상태를 안전하게 공유하도록 한다.
- 각 시스템의 책임과 상태 소유권을 명확히 한다.
- Scene, Controller, Runtime State, Data의 관계를 정의한다.
- AI 코딩 도구와 개발자가 동일한 구조를 기준으로 기능을 구현하도록 한다.
- Unity Web 빌드에서 안정적으로 동작하는 구조를 유지한다.
- MVP 범위에서 과도한 추상화와 복잡한 디자인 패턴을 피한다.

구체적인 전투 규칙은 `COMBAT_RULES.md`에서 정의한다.  
게임 상태의 전환 조건은 `GAME_STATE_FLOW.md`에서 정의한다.  
실제 카드, 총기, 적 수치는 `CONTENT_DATA.md`에서 정의한다.

---

## 2. 기술 목표

### 2.1 핵심 기술 목표

1. 카드 모드와 액션 모드가 동일한 전투 상태를 공유한다.
2. 전투 모드 전환 시 Scene을 다시 로드하지 않는다.
3. 게임 상태와 표시 UI를 분리한다.
4. 정적 데이터와 런타임 상태를 분리한다.
5. 전투 규칙은 Unity 오브젝트 의존성을 최소화한다.
6. 탄환과 반복 생성 오브젝트는 풀링한다.
7. Web 빌드에서 불필요한 메모리 할당과 GC를 최소화한다.
8. 기능 단위로 독립적인 테스트가 가능해야 한다.
9. AI 에이전트가 작은 변경 단위로 안전하게 수정할 수 있어야 한다.

### 2.2 MVP 우선 원칙

다음보다 단순하고 검증 가능한 구조를 우선한다.

- 범용 프레임워크
- 복잡한 서비스 로케이터
- 대규모 의존성 주입 프레임워크
- 지나치게 세분화된 인터페이스
- 모든 콘텐츠를 포괄하는 범용 효과 그래프
- 필요하지 않은 네트워크 동기화
- 저장 및 직렬화 호환 구조

---

## 3. 확정된 기술 결정

### 3.1 단일 전투 Scene

카드 모드와 액션 모드는 하나의 `Game.unity` Scene 안에서 전환한다.

```text
Game.unity
├── WorldRoot
├── BattleRoot
├── PlayerRoot
├── EnemyRoot
├── ProjectileRoot
├── CardModeRoot
├── ActionModeRoot
├── UIRoot
├── CameraRoot
└── SystemsRoot
```

전환 시 Scene을 교체하지 않고 다음을 변경한다.

- 활성 입력 맵
- HUD와 카드 UI 활성 상태
- 카메라 구도
- 적과 탄환의 시간 진행 상태
- 카드 전투 Controller 활성 상태
- 액션 전투 Controller 활성 상태
- 전환 연출

### 3.2 권장 아키텍처 패턴

MVP에서는 다음을 결합한 구조를 사용한다.

- 계층형 구조
- 상태 머신
- 이벤트 기반 UI 갱신
- 데이터와 런타임 상태 분리
- Controller 중심 조정
- 순수 C# 로직 우선
- Unity `MonoBehaviour`는 Scene과 생명주기 연결 담당

이를 본 문서에서는 **계층형 이벤트 기반 상태 머신 구조**라고 부른다.

### 3.3 전역 Singleton 최소화

전역 Singleton은 최소화한다.

허용 가능한 후보:

- `GameBootstrap`
- `AudioManager`
- 필요 시 `SceneLoader`

전투 상태와 런 상태는 전역 Singleton으로 직접 노출하지 않는다.

`BattleContext`, `RunState`는 해당 런과 전투를 소유하는 상위 Controller가 생성하고 참조를 전달한다.

### 3.4 `Game.unity` 단일 권위와 작업별 개발 Scene

`Assets/Scenes/Game.unity`는 최종 게임 구성, 통합, 인수 검증의 단일 권위 Scene이다.
순수 C# 규칙·서비스·테스트 작업에는 개발 Scene을 만들거나 지정하지 않는다.
`MainMenu.unity`나 `Tutorial.unity` 자체를 변경하는 작업은 해당 배포 Scene도 별도로 검증한다.

Scene 계층이나 직렬화 연결을 반복 수정해야 할 때는 루트 총괄이 승인된 Unity authoring
경로로 현재 `Game.unity`를 복제하여 작업 패킷에 지정된 임시 개발 Scene을 만든다. 파일
시스템 복사나 YAML 직접 편집은 사용하지 않는다. 임시 Scene은 작업별로 소유자를 한 명만
두고, 다른 작업의 공용 통합 지점으로 사용하지 않는다.

확정 규칙:

- 임시 개발 Scene은 현재 `Game.unity`의 구조와 참조를 기준으로 시작한다.
- 임시 배치, 테스트 Fixture, 디버그 UI는 최종 게임 콘텐츠가 아니며 PR에 포함하지 않는다.
- 검증된 GameObject·Component·serialized reference만 `Game.unity`에 다시 적용한다.
- `Game.unity` 수정과 Unity 검증은 루트 총괄 한 명이 순차 수행한다.
- `Game.unity` 반영 후 핵심 PlayMode 회귀와 참조 검증을 통과해야 인수·PR 준비 상태다.
- Web 빌드 Smoke Test는 사용자가 명시적으로 요청한 경우에만 추가한다.

`Game.unity`의 형식이 목적에 근본적으로 맞지 않는 독립 하네스(예: 코어 카드 전용
검증)는 승인 패킷에 목적·소유자·보존 여부를 적고 새 Scene을 만들거나 기존 특수 Dev
Scene을 재사용할 수 있다. 이 예외 Scene도 최종 게임 동작의 증거가 아니며, 기능은 결국
`Game.unity`에 반영해 검증한다.

#### 기존 Development Scene의 역사적 용도

아래 Scene은 삭제 대상이 아니지만 현재 개발 흐름의 고정 단계나 담당자별 기본 Scene도
아니다. 기존 Editor 생성기와 테스트가 경로를 참조할 수 있으므로 관련 기능을 수정할 때
의존성을 감사한 뒤, 승인된 특수 하네스로 재사용하거나 후속 마이그레이션한다.

| Scene | 역사적 용도 | 현재 취급 |
|---|---|---|
| `Dev_CoreCard.unity` | 코어 전투 상태, 카드 전환, 카드 HUD의 집중 검증 | Game 구조가 부적합한 코어·카드 특수 하네스로만 명시적 재사용 |
| `Dev_ActionEnemy.unity` | 이동, 총기, 적, 투사체, 액션 HUD의 집중 검증 | 액션·적 특수 하네스로만 명시적 재사용 |
| `Dev_Integration.unity` | 카드·액션을 `Game.unity` 반영 전에 합치던 중간 통합 Scene | 퇴역한 통합 기준; 역사 조사 외에는 새 통합 대상으로 사용하지 않음 |
| `Dev_CardGame.unity` | 카드 UI, 아키타입 비교 덱, 보상 흐름 데모 | Game과 다른 카드 비교 하네스가 필요할 때만 명시적 재사용 |
| `Dev_NewMobShowcase.unity` | 신규 적 외형·동작의 전시와 시각 확인 | 적 쇼케이스 목적의 특수 하네스로만 명시적 재사용 |
| `Dev_ProceduralLevel.unity` | 절차 레벨 생성, 지형, 탐색·미니맵의 독립 검증 | 절차 생성 특수 하네스로만 명시적 재사용 |

이 구조는 Git 브랜치나 worktree 격리를 대체하지 않는다. 보조 worktree는 Unity를 호출하거나
Scene을 수정하지 않고, 루트 총괄만 Scene 생성·승격·검증을 수행한다.

---

## 4. 상위 계층 구조

```text
Presentation Layer
- UI
- Camera
- Animation
- Audio
- VFX

Gameplay Controller Layer
- GameFlowController
- RunController
- BattleController
- BattleModeController
- CardBattleController
- ActionBattleController
- RewardController

Domain / Runtime Layer
- RunState
- BattleContext
- PlayerState
- EnemyState
- DeckRuntime
- WeaponRuntime
- StatusEffectRuntime
- BattleStateMachine

Static Data Layer
- CardData
- EnemyData
- EnemyActionData
- EnemyCardPatternData
- WeaponData
- StatusEffectData
- RewardTableData
- BulletPatternData

Infrastructure Layer
- Input
- Object Pool
- Scene Loading
- Save Stub
- Logging
- Web Platform Handling
```

### 4.1 의존 방향

권장 의존 방향:

```text
Presentation
↓
Controller
↓
Runtime / Domain
↓
Static Data
```

Infrastructure는 Controller와 Presentation에서 필요에 따라 사용한다.

금지되는 의존:

- `PlayerState`가 UI를 직접 참조
- `EnemyState`가 `EnemyView`를 직접 참조
- `CardData`가 Scene 오브젝트를 참조
- 탄환이 카드 UI를 직접 갱신
- 카드 효과가 카메라 Controller를 직접 호출
- UI가 체력이나 에너지를 직접 수정

---

## 5. Scene 구조

## 5.1 권장 Scene 목록

```text
Assets/Scenes/
├── Bootstrap.unity
├── MainMenu.unity
├── Tutorial.unity
├── Game.unity
├── Result.unity
└── Development/
    ├── Dev_<Task>.unity   # 필요한 경우의 Game 기반 작업별 임시 Scene
    └── Dev_*.unity        # 3.4절의 역사적·특수 목적 하네스
```

### `Bootstrap.unity`

책임:

- 전역 시스템 초기화
- 필수 데이터 검증
- 플랫폼 설정
- 메인 메뉴로 이동

포함 후보:

- `GameBootstrap`
- `AudioManager`
- `SceneLoader`
- `PlatformService`

### `MainMenu.unity`

책임:

- 게임 시작
- 설정
- 종료
- Web 빌드 환경에서 지원 가능한 메뉴 처리

### `Game.unity`

책임:

- 방 탐색
- 액션 전투
- 카드 전투
- 모드 전환
- 보상 선택
- 일반 전투와 보스 전투
- MVP 런 진행

### `Result.unity`

선택 사항이다.

MVP에서는 `Game.unity` 내 결과 UI로 대체할 수 있다.

별도 Scene으로 둘 경우:

- 게임오버
- 클리어
- 런 결과

를 표시한다.

---

## 6. `Game.unity` Hierarchy 권장안

```text
Game
├── SystemsRoot
│   ├── GameFlowController
│   ├── RunController
│   ├── BattleController
│   ├── BattleModeController
│   ├── CardBattleController
│   ├── ActionBattleController
│   ├── RewardController
│   ├── InputRouter
│   └── PauseController
│
├── WorldRoot
│   ├── RoomRoot
│   ├── ObstaclesRoot
│   ├── InteractionRoot
│   └── SpawnPoints
│
├── BattleRoot
│   ├── PlayerRoot
│   ├── EnemyRoot
│   ├── ProjectileRoot
│   ├── PoolRoot
│   └── EffectsRoot
│
├── CardModeRoot
│   ├── CardModeCameraAnchor
│   ├── CardPresentationRoot
│   └── CardTargetPresentation
│
├── ActionModeRoot
│   ├── ActionCameraAnchor
│   └── ActionPresentationRoot
│
├── CameraRoot
│   ├── MainCamera
│   ├── CameraController
│   └── TransitionCameraController
│
└── UIRoot
    ├── CommonHUD
    ├── ActionHUD
    ├── CardHUD
    ├── CardTargetSelectionUI
    ├── RewardUI
    ├── PauseUI
    ├── GameOverUI
    └── ClearUI
```

### 6.1 활성화 원칙

`GameObject.SetActive`를 무분별하게 중첩 호출하지 않는다.

상위 Controller가 상태 진입 시 필요한 View와 Controller의 활성 상태를 일괄 관리한다.

예:

```text
ActionMode 진입
- ActionHUD 활성
- CardHUD 비활성
- PlayerActionController 활성
- CardInputController 비활성
- ActionCamera 활성
```

```text
CardMode 진입
- ActionHUD 비활성 또는 축소
- CardHUD 활성
- PlayerActionController 비활성
- CardInputController 활성
- CardCamera 활성
```

---

## 7. 상태 머신 구조

## 7.1 상태 계층

상태 머신은 두 단계로 분리한다.

### 상위 게임 상태 머신

```text
Boot
MainMenu
Tutorial
Run
Pause
GameOver
```

### 전투 상태 머신

```text
BattleInitializing
ActionMode
CardTargetSelection
ModeTransitionToCard
CardMode
ModeTransitionToAction
BattleResolving
BattleEnded
```

### 7.2 상태 인터페이스 권장안

```csharp
public interface IGameState
{
    void Enter();
    void Tick(float deltaTime);
    void Exit();
}
```

필요 시 다음을 추가할 수 있다.

```csharp
public interface IFixedTickableState
{
    void FixedTick(float fixedDeltaTime);
}
```

### 7.3 상태 전환 책임

상태 객체는 다음 상태를 직접 생성하지 않는다.

상태 전환은 `StateMachine` 또는 해당 상위 Controller가 담당한다.

```text
State
→ 전환 요청
→ StateMachine 조건 검증
→ 현재 State.Exit()
→ 다음 State.Enter()
```

### 7.4 전환 재진입 방지

모드 전환 요청에는 잠금 상태를 둔다.

```text
IsTransitioning == true
→ 추가 전환 요청 거부
```

상태 전환 중 오류가 발생하더라도 입력 잠금이 영구적으로 유지되지 않도록 `finally` 또는 안전 복구 경로를 둔다.

---

## 8. 핵심 Runtime 상태

## 8.1 `RunState`

런 전체에서 유지되는 상태를 소유한다.

```text
RunState
- CurrentFloor
- CurrentRoom
- PlayerState
- DeckRuntime
- WeaponInventory
- AcquiredRewards
- RunStatistics
- IsDeathResultFinalized
```

책임:

- 전투 사이에 유지되는 데이터 보관
- 현재 방과 층 진행 정보 관리
- 덱과 장비의 영속 상태 관리
- 전투 결과 반영

소유하지 않는 것:

- Scene 오브젝트 참조
- UI 참조
- 활성 탄환
- 카메라 상태

## 8.2 `BattleContext`

현재 전투의 공유 상태를 소유한다.

```text
BattleContext
- PlayerState reference
- EnemyStates
- SelectedCardTarget
- IsCardDuelActive
- FrozenNonSelectedEnemies
- CurrentBattleMode
- CardModeCompletedTurns
- ActionModeElapsedTime
- HasCardModeCooldownBypass
- BattleResult
- RewardGranted
- ActiveStatusEffects
- BattleStatistics
```

책임:

- 카드와 액션 모드에서 공유되는 전투 상태 제공
- 현재 전투 대상과 참여 적 관리
- 전투 종료 판정에 필요한 상태 제공
- 모드 전환 상태 기록
- 다음 카드 모드 성공 진입 1회의 20초 잠금 면제 상태 소유

## 8.3 `PlayerState`

```text
PlayerState
- MaxHealth
- CurrentHealth
- Block
- StatusEffects
- TemporaryModifiers
- IsDead
```

책임:

- 체력
- 방어도
- 상태 이상
- 공통 전투 능력치
- 사망 판정

소유하지 않는 것:

- Transform
- Animator
- 입력
- Sprite
- UI

## 8.4 `EnemyState`

```text
EnemyState
- EnemyId
- DefinitionId
- MaxHealth
- CurrentHealth
- Block
- StatusEffects
- CurrentAction
- IsDead
- RuntimeModifiers
```

책임:

- 적 공통 전투 상태
- `EnemyId`로 방·인스턴스별 런타임 전투 대상을 식별
- `DefinitionId`로 원본 `EnemyData.Id`를 보존하고 정적 콘텐츠·View catalog를 조회
- 카드 모드와 액션 모드의 체력 공유
- 현재 행동 데이터 참조
- 상태 이상 관리

## 8.5 `DeckRuntime`

```text
DeckRuntime
- DrawPile
- Hand
- DiscardPile
- ExhaustPile
- CurrentEnergy
- MaxEnergy
```

책임:

- 드로우
- 셔플
- 손패
- 버린 카드
- 에너지
- 카드 인스턴스의 전투 중 상태

## 8.6 `WeaponRuntime`

```text
WeaponRuntime
- CurrentMagazineAmmo
- MagazineCapacity
- CurrentReserveAmmo
- MaxReserveAmmo
- ReloadState
- ReloadElapsedTime
- FireCooldown
- TemporaryModifiers
```

`WeaponRuntime`은 탄약, 재장전과 발사 쿨다운만 소유한다. 현재 장착 무기의
ID나 카드 선택 권위는 소유하지 않는다.

예비 탄약은 유한하다. 테스트용 `WeaponData`는 `MaxReserveAmmo`를 충분히 크게 설정하여 일반 기능 테스트 중 탄약 고갈이 핵심 흐름을 방해하지 않게 한다. 카드 모드 중에도 재장전과 발사 쿨다운은 진행하며, Pause와 모드 전환 연출 중에는 정지한다.

## 8.7 `WeaponInventory`

```text
WeaponInventory
- RegisteredWeaponIds
- EquippedWeaponId
- TryEquip(weaponId)
- OnEquippedWeaponChanged
```

- `EquippedWeaponId`는 현재 장착 무기의 단일 권위 값이다.
- 런 시작 시 `weapon.sniper`를 등록·장착한다.
- `null` 또는 빈 ID는 정상 미장착 상태가 아니라 복구 대상 오류다.
- 미장착 오류는 등록된 저격총으로 복구한다. 저격총 등록 또는 카드 매핑이
  없으면 상태를 부분 변경하지 않고 카드 모드 진입을 실패시킨다.
- 현재 구현에서는 전투 조립자가 순수 C# 인스턴스를 소유·주입한다.
  `RunState`가 구현되면 동일 객체의 소유 위치만 `RunState`로 이동한다.

---

## 9. Static Data 구조

정적 콘텐츠 데이터는 `ScriptableObject`로 관리한다.

## 9.1 `CardData`

```text
CardData
- Id
- DisplayName
- Description (기존 직렬화 호환·개발 확인용)
- Cost
- CardType
- TargetType
- Effects
- Rarity
- Tags
- Artwork
```

플레이어용 효과 설명은 `Description` 원문이 아니라 `Effects`를 입력으로 하는 `CardEffectDescriptionGenerator` 결과를 사용한다. 기존 필드명은 호환성을 위해 유지한다.

## 9.2 `CardEffectData`

```text
CardEffectData
- EffectType
- BaseValue
- Duration
- StackCount
- StatusEffectId
- TargetRule
- Multiplier
- FinalDamageMultiplier
```

MVP에서는 `EffectType` 기반의 단순 Resolver를 사용한다.

초기 지원 후보:

- Damage
- GainBlock
- Draw
- ApplyStatus

`ModifyActionMode` enum 값은 현재 Resolver와 세부 데이터 계약이 없으므로 플레이 가능한 데모 카드에서 지원하지 않는다. 콘텐츠 검증은 이를 오류로 처리하며, UI가 의미를 추측해 설명을 생성하지 않는다.

`ApplyStatus.Duration`은 UI와 Resolver가 공유하는 순수 정규화 규칙에서 `ceil(Duration)` 턴으로 변환한다. Resolver와 카드 설명 Generator가 반올림 공식을 각각 소유해서는 안 된다.

`Multiplier`는 Block·화상 같은 효과별 원본 공식을 계산한다.
`FinalDamageMultiplier`는 그 카드 고유 계산 결과에 적용하는 마지막 카드 단계
배율이며 `0`은 기존 ScriptableObject 호환을 위해 `1`로 정규화한다.
`CardEffectResolver`의 공용 계산 API가 공식 계산과 카드 배율의 단계별 내림,
유한값·오버플로 검증을 소유하고 `CardCombatForecast`와
`CardEffectDescriptionGenerator`도 같은 결과를 사용한다. 그 뒤 Slow 같은
공통 전투 배율과 대상 Block·무적 처리는 기존 `DamageResolver`가 소유한다.

카드가 여러 효과를 가지면 모든 효과를 먼저 검증하고 `Effects` 순서대로
실행한다. 하나라도 유효하지 않으면 에너지, 카드 영역과 대상 상태를
변경하지 않는다. 앞 효과로 대상이 사망하면 남은 대상 효과는 실행하지
않고, 에너지 차감과 버린 더미 이동은 성공한 카드 처리당 한 번만 수행한다.

## 9.3 `EnemyData`

```text
EnemyData
- Id
- DisplayName
- MaxHealth
- ActionList                 // 액션 모드 전용
- CardPattern                // EnemyCardPatternData
- RewardTier
- ViewPrefab
```

## 9.4 `EnemyActionData`

```text
EnemyActionData
- Id
- IntentType
- DamagePerHit
- HitCount
- BlockAmount
- StatusEffects
- BulletPatternData
- SelectionWeight
```

`EnemyActionData`는 액션 모드 행동과 탄막만 정의한다. 카드 모드 행동은
`EnemyCardPatternData`가 별도로 소유하며 두 데이터의 수치와 진행 위치를
자동 동기화하지 않는다.

## 9.4.1 `EnemyCardPatternData`

```text
EnemyCardPatternData
- Id
- Steps[2..5]
- ResetCursorOnSuccessfulManualExit // 기본 false, 보스 전용 opt-in

EnemyCardPatternStepData
- Id
- DisplayName               // 선택적 한국어 의도 이름
- ActionType                 // Attack, Block, Prepare, ApplyStatus, AttackThenStatus, ModeSeal
- DamagePerHit
- HitCount
- BlockAmount
- BlockLifetimeUnits
- BlockCap
- StatusEffectId
- StatusAmount
- ModeSealCardTurns          // ModeSeal 전용 양수 카드 적 행동 횟수
```

공통 schema는 2~5단계를 표현하지만 콘텐츠별 경계는 별도로 검증한다. 일반
적은 정확히 2~4단계이고 `boss.warlord`는 정확히 5단계다. `ModeSeal`은
`ModeSealCardTurns > 0`만 가지고 피해, 타수, Block과 상태 필드는 비어야 한다.
기존 직렬화 enum 값은 유지하고 `ModeSeal`은 마지막 새 값으로 추가한다.

## 9.5 `WeaponData`

```text
WeaponData
- Id
- DisplayName
- Damage
- FireRate
- ProjectileSpeed
- Spread
- MagazineCapacity
- MaxReserveAmmo
- ReloadTime
- ProjectilePrefab
- StatusEffect
- ActionTags
```

## 9.6 `StatusEffectData`

```text
StatusEffectData
- Id
- DisplayName
- Description
- Polarity
- DurationType
- BaseDuration
- StackRule
- CardModeBehavior
- ActionModeBehavior
- Icon
- InlineSpriteName
- DisplayPriority
- CounterDisplayMode
```

MVP 상태 이상은 중첩과 단위 시간 기반으로 구현한다. 중첩 1개는 카드 1턴 또는 기본 액션 3초에 대응하며, 액션 단위 시간은 설정값으로 조절한다.

`CounterDisplayMode`는 강도, 지속 시간 또는 두 값의 병행 표시를 지정한다. 런타임의 효과 강도와 남은 지속 시간은 의미가 다른 값이며 미래 효과에서는 별도 필드로 제공한다. 현재 `status.slow`의 `StackCount`는 효과 강도가 아니라 남은 지속 단위로 해석한다.

`status.burn`은 현재 중첩과 단위 진행도만 필요하다. 재적용은 적용량을
기존 중첩에 더해 최대 5로 제한하고 `UnitProgressSeconds`를 보존한다.
`status.slow` 재적용도 남은 지속 단위를 더하고 부분 진행도를 보존하며
상한을 두지 않는다.

## 9.7 `BasicAttackCardCatalog`

```text
BasicAttackCardCatalog
- BasicAttackSlotCard
- WeaponMappings[]
  - WeaponId
  - AttackCard
```

`WeaponData`는 `CardData`를 직접 참조하지 않는다. Catalog는 저격총·소총·
화염방사기·샷건·유탄발사기·권총의 구체 `CardData`를 영구 참조하지만, 해당 카드는 영구
`PlayerDeck`이나 보상 풀에 들어가지 않고 카드 세션에서만 사용한다.

순수 C# `BasicAttackDeckResolver`는 영구 덱과 장착 ID snapshot을 입력받아
`card.slot.basic_attack` 참조만 구체 카드로 교체한 새 목록을 반환한다.
입력 목록과 ScriptableObject는 변경하지 않는다. 미등록·중복 ID, 잘못된
슬롯, 카드 매핑 누락은 세션 생성 전 검증 오류다.

---

## 10. Runtime과 View 분리

각 게임플레이 엔티티는 상태와 표시를 분리한다.

### 플레이어

```text
PlayerState
- 체력과 상태

PlayerActionController
- 이동, 조준, 사격, 대시

PlayerView
- 애니메이션, 스프라이트, 피격 연출

PlayerPresenter 또는 PlayerBinder
- State 이벤트를 View에 반영
```

### 적

```text
EnemyState
- 체력과 상태

EnemyController
- 액션 AI와 행동 실행

EnemyView
- 애니메이션, 피격, 사망 연출

EnemyPresenter 또는 EnemyBinder
- State와 View 연결
```

### 카드

```text
CardData
- 정적 정의

CardRuntime
- 전투 중 카드 인스턴스

CardView
- UI 표시

CardBattleController
- 카드 사용 요청과 효과 처리

CardEffectDescriptionGenerator
- CardEffectData 순서 기반 한글 설명 token 생성
- StatusEffectData의 한글명과 inline Sprite 식별자 결합
- 지원하지 않는 효과의 콘텐츠 검증 실패 반환
```

### 카드 모드 전투원 View

```text
CardCombatantView
- 기존 PlayerView/EnemyView의 대표 idle Sprite 참조
- 카드 전용 프레임
- 피격·방어 표시 전용 Transform과 시각 상태

CardCombatantHudPresenter
- PlayerState 또는 선택 EnemyState 이벤트 구독
- 현재/최대 체력, Block, 상태 효과를 View에 반영
```

- 월드 플레이어·적 GameObject와 `CardCombatantView`는 동일한 Runtime State를 표시한다.
- 카드 모드 진입 시 월드 Transform을 카드 구도로 이동하지 않는다.
- 카드 전용 View는 정적 idle 이미지를 기본으로 사용하고 공격·피격·방어 순간에만 이동·흔들림·flash를 적용한다.
- Presenter는 Bind/Unbind와 Disable/Destroy에서 이벤트와 animation callback을 해제하고 원래 Sprite 상태를 복원한다.

---

## 11. Controller 책임

## 11.1 `GameFlowController`

책임:

- 게임 전체 상태 전환
- MainMenu, Tutorial, Run, GameOver와 층 reload 연결
- Scene 전환 요청
- Pause 진입과 복귀

## 11.2 `RunController`

책임:

- `RunState` 생성과 종료
- 방 진행
- 일반 전투와 보스 전투 순서
- 전투 결과를 런 상태에 반영
- 다음 방과 최종 클리어 판정

## 11.3 `BattleController`

책임:

- `BattleContext` 생성
- 전투 참여자 초기화
- 전투 상태 머신 소유
- 전투 종료 판정
- 카드와 액션 Controller 조정
- 보상 상태로 전환 요청

소유하지 않는 것:

- 카드 UI 세부 렌더링
- 플레이어 이동 구현
- 탄환 이동
- 카드 효과별 세부 계산

## 11.4 `BattleModeController`

책임:

- 현재 모드 관리
- 카드 진입 가능 여부 확인
- 액션 진입 가능 여부 확인
- 전환 쿨다운과 턴 제한 확인
- 방 첫 전투와 카드 모드 적 처치 후의 다음 1회 쿨다운 면제 적용
- 성공적인 `CardMode` 진입 후 면제 소비
- 전환 중 입력 잠금
- 카메라와 UI 전환 조정
- `GAME_STATE_FLOW.md`의 전환 상태 실행

## 11.5 `CardBattleController`

책임:

- 카드 턴 진행
- 에너지 회복
- 드로우
- 카드 사용
- 턴 종료
- 적 의도 표시
- 선택 적과의 1:1 대결 관리
- 비선택 적 정지 요청
- 선택 적 사망 시 자동 액션 복귀 요청
- 카드 모드 턴 카운트
- 카드 효과 Resolver 호출

적 행동 해결과 다음 턴 시작은 분리된 명령이어야 한다.

```text
RequestEndTurn
→ EnemyActionPhase 진입과 입력 잠금

ResolveEnemyAction
→ 검증과 행동·턴 종료 효과·승패·완료 턴 1회 계산
→ ordered hit/status/block result 반환
→ 다음 턴을 시작하지 않음

CompleteEnemyActionPresentation
→ 비terminal이면 다음 CardTurnStart
→ terminal이면 BattleResolving 요청
```

기존 동기식 `CompleteEnemyTurn()`이 필요하면 위 두 단계를 순서대로 호출하는 개발·테스트 호환 wrapper로만 유지하며 플레이어 UI는 직접 호출하지 않는다.

### 11.5.1 카드 턴 Presentation Coordinator

- 순수 C# Presentation Sequence와 주입형 Clock이 Windup, impact, 결과 표시, 완료 gate를 소유한다.
- `MonoBehaviour` Coordinator는 Sequence가 요청한 Controller 명령과 View 애니메이션만 연결한다.
- 운영 `Bind`는 Unity clock을 사용하고, 검증은 clock을 명시적으로 받는 지원
  오버로드를 사용한다. 테스트가 private 필드나 wall clock을 우회하지 않는다.
- Sequence는 적 행동 해결과 연출 완료를 각각 정확히 한 번 요청한다.
- 기본 표시 시간은 1초이며 Pause 중 clock delta는 0이다.
- 카드 사용, 턴 종료, 더미 모달, 모드 전환 잠금은 phase와 overlay 상태를 함께 검사한다.

## 11.6 `ActionBattleController`

책임:

- 액션 전투 활성화와 정지
- 액션 모드 경과 시간 측정
- 적 AI 활성화
- 탄막 활성화
- 카드 진입 대상 검색 요청
- 액션 모드 관련 상태 이벤트 발행

## 11.7 `RewardController`

책임:

- 보상 후보 생성
- 보상 선택 검증
- 선택 결과 적용
- 중복 선택 차단
- 일반 전투 슬롯별 카드 95%·총기 5% 후보 생성
- 보스 전투는 후보 5개 중 총기 후보 1개를 보장하고 나머지 4개에 카드 95%·총기 5% 적용
- 다음 방 또는 게임 클리어 진행 요청

---

## 12. 입력 구조

## 12.1 입력 시스템

Unity Input System 사용을 권장한다.

입력 맵 후보:

```text
GameplayAction
- Move
- Aim
- Fire
- Dash
- RequestCardMode
- Pause

GameplayCard
- SelectCard
- ConfirmTarget
- EndTurn
- RequestActionMode
- Cancel

UI
- Navigate
- Submit
- Cancel
- Point
- Click
```

## 12.2 `InputRouter`

`InputRouter`가 현재 상태에 따라 활성 입력 맵을 전환한다.

```text
ActionMode
→ GameplayAction 활성
→ GameplayCard 비활성

CardMode
→ GameplayAction 비활성
→ GameplayCard 활성

Transition
→ 양쪽 Gameplay 입력 비활성
→ UI 입력만 제한적으로 활성
```

UI는 입력 이벤트를 Controller 요청으로 변환한다.

UI에서 상태를 직접 변경하지 않는다.

---

## 13. 카드 대상 선택 구조

## 13.1 대상 검색

카드 진입 요청 시 플레이어 위치를 기준으로 반경 검색을 수행한다.

권장 방식:

```text
Physics.OverlapSphereNonAlloc
또는
등록된 활성 적 목록의 거리 계산
```

적 수가 적은 MVP에서는 `BattleContext.EnemyStates`와 View 위치를 순회하는 방식도 허용한다.

매 프레임 전체 검색은 피하고, 카드 진입 요청 시점에만 실행한다.

## 13.2 대상 선택 데이터

```text
CardTargetSelectionContext
- CandidateEnemies
- CurrentHoveredTarget
- SelectedTarget
- SelectionRadius
```

## 13.3 불릿 타임

불릿 타임은 전역 `Time.timeScale`에만 의존하지 않는 방향을 권장한다.

이유:

- UI 입력은 정상 속도로 유지해야 함
- Web 환경에서 일시정지와 혼동 가능
- 카드 대상 선택 취소 시 복구 안정성 필요

MVP 구현안:

```text
Time.timeScale 감소
+ UI는 unscaled time 사용
+ 전환 종료 시 원래 값 복구
```

추후 필요하면 적과 탄환 전용 시간 배율 시스템으로 확장한다.

필수 안전 규칙:

- 대상 선택 취소
- 전환 성공
- Pause
- GameOver
- Exception

어떤 경로에서도 `Time.timeScale`이 원래 값으로 복구되어야 한다.

---

## 14. 피해 처리 구조

## 14.1 공통 피해 요청

카드와 액션은 동일한 피해 처리 경로를 사용한다.

```text
CardEffect / ProjectileHit
→ DamageRequest
→ DamageResolver
→ Target State
→ HealthChanged
→ DeathCheck
```

### `DamageRequest`

```text
DamageRequest
- SourceId
- TargetId
- BaseDamage
- DamageType
- DamageCause
- DamageBlockPolicy
- HitIndex
- Tags
- AppliedStatusEffects
- AttackerDamageMultiplier
```

### `DamageResult`

```text
DamageResult
- RequestedDamage
- FinalDamage
- BlockedDamage
- HealthDamage
- RemainingHealth
- IsKilled
```

`DamageCause`는 `Attack`, `Status`, `Environment`를 구분한다.
`DamageBlockPolicy`는 `RespectBlock`, `IgnoreBlock`을 구분한다. 기존
호출부의 기본값은 각각 `Attack`, `RespectBlock`이다. 피해 속성인
`DamageType`과 피해 발생 원인인 `DamageCause`는 별도 개념이다.

## 14.2 피해 처리 원칙

- 카드와 총알이 별도의 체력 시스템을 사용하지 않는다.
- 최소 기본 피해와 최소 최종 피해 보정은 사용하지 않는다.
- 처리 순서는 `기본 피해 → 공격자 배율 → 대상 배율 → 버림 → Block → 체력`이다.
- 배율·버림 결과 0은 유효한 `FinalDamage`다. 기본 피해 1의 5연속 공격이
  둔화되면 각 타격은 `0`, 전체 표기는 `0 × 5`다.
- View 충돌은 피해 요청을 만들 뿐 체력을 직접 수정하지 않는다.
- 모든 사망 판정은 상태 변경 이후 한 경로로 처리한다.
- UI는 `HealthChanged` 이벤트를 받아 표시만 갱신한다.
- 피격 연출은 회복과 완전 Block을 구분할 수 있도록 `DamageResult`를 포함한 읽기 전용 전투 피드백 이벤트를 구독한다.
- 체력 피해는 shake와 붉은 flash, 완전 Block은 shake와 방패 반응, 0 피해는 무연출 신호로 변환한다.
- 다단 행동의 ordered `DamageResult`는 표시에서 소비할 뿐 다시 Resolver에 전달하지 않는다.
- `DamageCause.Attack`은 0 피해, 무적과 완전 Block이어도 타격마다
  `DamageRequest`와 `DamageResult`를 포함한 공격 시도 이벤트를 발생시킨다.
  이미 사망했거나 유효하지 않은 대상 요청은 이벤트를 발생시키지 않는다.
- 공격 시도 이벤트 payload는 `Source`, `Target`, 타격 순서를 나타내는
  `HitIndex`, 해당 `DamageRequest`와 해결된 `DamageResult`를 포함한다.
  다단 공격은 해결 순서대로 `HitIndex`를 부여하고 같은 순서로 발행한다.
- 가시 같은 `피격 시 발동` 규칙은 `Attack`에만 반응한다. 화상은
  `DamageCause.Status`, 함정·낙하는 `Environment`이며 공격 반응을
  발동하지 않는다.
- `RespectBlock`은 Block을 먼저 소모한다. `IgnoreBlock`은 Block을
  보존하고 체력에 직접 적용하며 현재 콘텐츠에서는 사용하지 않는다.

---

## 15. 상태 이상 구조

## 15.1 `StatusEffectRuntime`

```text
StatusEffectRuntime
- StatusEffectId
- StackCount
- Strength
- RemainingUnits
- UnitProgressSeconds
- SourceId
```

`RemainingUnits`는 둔화처럼 지속시간을 소비하는 효과의 남은 단위를,
`StackCount`는 화상의 현재 중첩을 소유한다. `UnitProgressSeconds`는 모드
전환 후에도 다음 단위 경계까지의 부분 진행도를 보존한다. `Strength`는
강도 개념이 필요한 상태를 위한 기존 필드로 유지하며, 현재 둔화와 화상은
0을 사용한다. 이전 생성자의 `stackCount` 인자는 직렬화 호환을 위해
`RemainingUnits`로 이관된다.

### 15.2 처리 Controller

`StatusEffectController` 또는 각 State 내부 컨테이너가 상태 이상을 처리한다.

MVP 권장:

- `PlayerState`와 `EnemyState`가 상태 이상 목록 소유
- `StatusEffectService`가 적용, 제거, 틱 처리
- Runtime은 `StatusEffectId`와 수치만 소유하고 Sprite·한글명·설명을 참조하지 않음
- Presenter가 `StatusEffectId`로 `StatusEffectData` 또는 동등한 Presentation Catalog를 조회
- 외부에는 읽기 전용 상태 컬렉션을 제공
- 새 적용, 재적용, 단위 감소, 제거 논리 변경마다 `OnStatusEffectsChanged` 계열 이벤트를 정확히 한 번 발행
- UI는 상태 변경 이벤트를 구독하고 `Update`에서 상태 목록을 polling하지 않음

### 15.3 MVP 처리 정책

MVP 상태 이상은 단위 시간과 중첩 기반으로 처리한다.

- 기본 단위는 카드 모드 1턴, 액션 모드 3초이다.
- 액션 단위 시간은 `StatusTimingConfig.ActionSecondsPerUnit` 같은 설정값으로 조절 가능해야 한다.
- 둔화의 중첩 1개가 지속 단위 1개를 의미한다.
- 화상은 단위 완료 시 `현재 중첩 × 3`의 `DamageCause.Status`,
  `DamageBlockPolicy.RespectBlock` 피해를 준 뒤 중첩을 1 감소시킨다.
- 둔화와 약화는 중첩이 남아 있는 동안 효과를 유지하고 단위 완료 시 중첩을 1 감소시킨다.
- 모드 전환 시 남은 지속 단위·화상 중첩과 현재 단위 진행률을 유지한다.
- 화상 재적용은 적용량을 더해 최대 5로 제한하고 현재 단위 진행률을 보존한다.
- 둔화 재적용은 지속 단위를 더하고 현재 단위 진행률을 보존하며 상한은 없다.
- 둔화가 적용된 적의 투사체는 발사 시점의 속도와 피해를 스냅샷한다.
- Pause와 모드 전환 연출 중에는 단위 진행률이 증가하지 않는다.

---

## 16. 적 행동과 탄막 구조

## 16.1 모드별 행동 데이터

`EnemyActionData`와 `EnemyState.CurrentActionId`는 액션 행동·탄막과 액션
진행만 소유한다. `EnemyCardPatternData`는 카드 전용 2~5단계 고정 순환을
소유하고 `EnemyState.CardPatternCursor`와 `CurrentCardActionId`는 적
인스턴스별 카드 진행을 소유한다. 일반 적 콘텐츠는 이 공통 schema 안에서
2~4단계를 유지한다. 두 모드는 HP, Block, Slow와 Burn만 공유하며 행동
데이터와 진행 위치는 공유하지 않는다. 카드 값은 액션 `ActionList`,
`EnemyActionData`, `BulletPattern`에 자동 동기화되지 않는다.

## 16.2 `EnemyPatternController`

책임:

- 현재 `EnemyActionData` 참조
- 탄막 패턴 실행
- 패턴 중단
- 카드 모드 진입 시 정지
- 액션 모드 복귀 시 새 패턴 또는 기존 패턴 처리

탄막 처리는 다음 MVP 확정 규칙을 사용한다:

- 카드 모드 진입 시 활성 탄환과 적 패턴 실행 상태를 보존하고 정지
- 카드 모드와 전환 연출 중 탄환 위치, 속도, 수명, 패턴 타이머 정지
- 액션 모드 재진입 시 보존된 탄환과 패턴을 중단 지점부터 재개
- 전투 종료 시에만 활성 탄환을 풀로 반환

---

## 17. 오브젝트 풀링

## 17.1 풀링 대상

필수:

- 플레이어 탄환
- 적 탄환

권장:

- 피격 이펙트
- 사망 이펙트
- 데미지 숫자
- 반복 생성되는 간단한 VFX

## 17.2 풀 구조

```text
PoolService
├── PlayerProjectilePool
├── EnemyProjectilePool
└── VfxPool
```

### 인터페이스 예시

```csharp
public interface IPoolable
{
    void OnSpawned();
    void OnDespawned();
}
```

### 반환 조건

- 충돌
- 수명 종료
- 화면 또는 전투 범위 이탈
- 전투 종료
- Scene 종료

### 확장 정책

초기 풀 크기:

```text
플레이어 탄환: 50~100
적 탄환: 150~300
```

정확한 값은 성능 테스트 후 조정한다.

풀이 부족하면 제한적으로 확장하되, 확장 횟수를 로그로 기록한다.

---

## 18. 이벤트 구조

## 18.1 이벤트 사용 원칙

이벤트는 상태 변경 알림과 Presentation 갱신에 사용한다.

이벤트를 시스템 간 무제한 호출 경로로 사용하지 않는다.

### 권장 이벤트

```text
OnHealthChanged
OnBlockChanged
OnStatusEffectsChanged
OnEnergyChanged
OnHandChanged
OnEnemyIntentChanged
OnBattleModeChanged
OnCardModeAvailabilityChanged
OnActionModeAvailabilityChanged
OnBattleEnded
OnRewardGenerated
OnRewardSelected
```

## 18.2 Command와 Event 구분

Command:

```text
RequestEnterCardMode
RequestEnterActionMode
RequestPlayCard
RequestEndTurn
RequestSelectReward
```

Event:

```text
BattleModeChanged
CardPlayed
HealthChanged
EnemyDied
BattleEnded
```

Command는 행동 요청이다.  
Event는 이미 발생한 사실의 통지다.

---

## 19. UI 연결 구조

## 19.1 UI 책임

UI는 다음만 담당한다.

- 상태 표시
- 입력 수집
- Controller에 요청 전달
- 연출
- 오류와 불가 사유 표시

UI가 직접 수행하지 않는 것:

- 체력 감소
- 카드 비용 차감
- 턴 증가
- 상태 전환
- 보상 적용

## 19.2 UI Presenter 후보

```text
CommonHudPresenter
ActionHudPresenter
CardHudPresenter
CardCombatantHudPresenter
EnemyIntentPresenter
StatusEffectHudPresenter
CardPilePresenter
CombatHitFeedbackPresenter
DebugHudTogglePresenter
TooltipPresenter
CardTargetSelectionPresenter
RewardPresenter
GameResultPresenter
```

각 Presenter는 필요한 Runtime 상태와 이벤트를 구독한다.

## 19.3 카드 모드 UI Presenter 계약

| 책임 | 소유자 | 계약 |
|---|---|---|
| 좌우 카드 전투원 View | `CardCombatantHudPresenter` | 기존 Sprite 재사용, 현재/최대 체력과 Block·상태 표시 |
| 적 의도 | `EnemyIntentPresenter` | 현재 카드 패턴 단계와 `EnemyIntentForecast` 읽기 전용, 아이콘·수치·tooltip·행동 전환 강조 |
| 상태 효과 행 | `StatusEffectHudPresenter` | 버프 우선, `DisplayPriority` 내림차순, 체력바 폭 기준 줄바꿈 |
| 카드 설명 | `CardEffectDescriptionGenerator` | `CardEffectData`에서 최종 피해·공식·상한·수명을 포함한 한글 문장 전체 자동 생성 |
| 손패 | `CardHandPresenter`, `CardView` | 하단 중앙 완만한 부채꼴, 카드 수 증가 시 겹침 확대, hover 대상만 상승·1.15배·최상단 |
| 더미 | `CardPilePresenter`, `CardPileModalPresenter` | 읽기 전용 snapshot, 같은 `CardData` 묶음, 순서 비공개, 마스크된 세로 ScrollRect와 모달 재개방 시 최상단 초기화 |
| 보상 | `RewardPanelPresenter`, `RewardSlotView` | 일반 3개·보스 5개 후보를 가용 폭 중앙에 배치하고 24px 외곽 여백·12px 간격·최소 폰트 크기를 보장 |
| 피격 | `CombatHitFeedbackPresenter` | `DamageResult` 기반 shake·flash·방패 및 수치 표시 |
| Debug HUD | `DebugHudTogglePresenter` | 기본 OFF, F8, 표시 상태만 소유 |
| 공용 설명 | `TooltipPresenter` | hover 0.2초, 대상 위, 화면 경계 보정, 한 번에 하나 |

상태 아이콘의 새 적용은 생성·확대, 재적용은 기존 아이콘 pulse만 실행하며 변화량 popup을 만들지 않는다. Block 획득은 별도 전투 피드백으로 0→양수일 때 방패 생성, 기존 값 증가 시 강조하고 두 경우 모두 방패색 `+N`을 표시한다.

더미 모달은 전체 Pause를 요청하지 않고 카드 사용·턴 종료·모드 전환 명령만 잠근다. 닫기·`Esc`·외부 클릭은 overlay를 닫을 뿐 덱 상태를 변경하지 않는다.

## 19.4 화면 밖 적 방향 꺾쇠

`OffscreenEnemyIndicatorPresenter`는 액션 모드에서 현재 활성 방의 실제 생존 적 snapshot만
읽는 UI다. 전투 상태를 변경하지 않으며 카드 모드, 사망한 적, 계획·예약되었으나 미소환인
적에는 표시하지 않는다. 액션 복귀 시 같은 조우 상태를 다시 평가한다.

순수 계산은 플레이어와 적의 투영 위치, 적 collider bounds, camera pixel rect와 중앙
설정 snapshot을 받아 표시 여부·교점·회전을 반환한다. reference resolution 1920×1080의
첫 기본값은 테두리 안쪽 여백 48px, 한쪽 arm 22px, 두께 4px, 전체 벌어짐 64도,
`#FF5A4F`/alpha 95%, 2px 어두운 외곽선/alpha 70%다. 플레이어→적 직선과 표시 해제
rect의 교점에 끝을 두고 적을 향하게 하며, 투영된 적 bounds가 rect에 닿는 순간 숨긴다.

HUD·미니맵을 피하려고 위치나 방향을 왜곡하지 않는다. 같은 방향의 표시는 안정적인 적
ID 순서로 중첩하고 분산·군집·수 배지를 만들지 않는다. action gameplay 표시 위,
카드·modal UI 아래의 고정 계층에 최대 30개를 미리 풀링한다.

---

## 20. 카메라 구조

## 20.1 단일 Main Camera 권장

MVP에서는 하나의 Main Camera를 유지하고 카메라 파라미터와 앵커를 전환한다.

```text
ActionMode
- 플레이어 추적
- 직교 탑다운 구도

CardMode
- 선택 대상과 플레이어 중심 구도
- 카드 UI 가독성 확보

Transition
- 보간 이동
- 줌 또는 연출
```

Cinemachine 사용 여부는 프로젝트 패키지 상황에 따라 결정한다.

이미 패키지가 포함되어 있다면 사용 가능하다.  
새 패키지 추가가 필요하다면 MVP에서는 자체 보간 Controller를 우선 검토한다.

---

## 21. 시간 제어

## 21.1 시간 종류

```text
Scaled Time
- 액션 전투
- 적 이동
- 탄환

Unscaled Time
- UI
- 전환 연출 일부
- 불릿 타임 선택 UI
- Pause UI
```

## 21.2 시간 제어 책임

`TimeController` 또는 `BattleModeController`가 시간 배율을 중앙 관리한다.

여러 시스템이 `Time.timeScale`을 직접 수정하지 않는다.

```text
RequestBulletTime
RequestPause
RequestResume
RequestNormalTime
```

우선순위 예:

```text
GameOver > Pause > ModeTransition > BulletTime > Normal
```

---

## 22. Web 빌드 고려사항

## 22.1 필수 원칙

- 탄환 풀링
- 반복적인 `Instantiate`와 `Destroy` 최소화
- `Update`에서 `Find` 계열 호출 금지
- 매 프레임 LINQ 금지
- 매 프레임 문자열 생성 최소화
- 반복적인 `GetComponent` 최소화
- 단순 Collider 사용
- 실시간 그림자 최소화
- 파티클 수 제한
- 텍스처와 오디오 크기 제한

## 22.2 브라우저 포커스

포커스 상실 시:

```text
OnApplicationFocus(false)
→ Pause 요청
→ 액션과 탄환 정지
→ 입력 비활성화
```

포커스 복귀 시 자동 재개하지 않고, 사용자가 명시적으로 재개하도록 하는 것을 권장한다.

## 22.3 비동기 처리

Web 환경에서 별도 스레드에 의존하는 구조를 피한다.

Unity Coroutine 또는 Unity가 지원하는 비동기 흐름을 제한적으로 사용한다.

## 22.4 로깅

개발 빌드에서는 다음을 로깅한다.

- 상태 전환
- 잘못된 전환 요청
- 풀 확장
- 데이터 ID 중복
- 필수 참조 누락
- 예상하지 못한 상태 진입

릴리스 빌드에서는 로그 양을 줄인다.

---

## 23. 폴더 구조

```text
Assets/
├── Art/
├── Audio/
├── Materials/
├── Prefabs/
│   ├── Characters/
│   ├── Enemies/
│   ├── Projectiles/
│   ├── Cards/
│   ├── UI/
│   └── VFX/
│
├── Scenes/
│   ├── Bootstrap.unity
│   ├── MainMenu.unity
│   └── Game.unity
│
├── ScriptableObjects/
│   ├── Cards/
│   ├── Enemies/
│   ├── EnemyActions/
│   ├── Weapons/
│   ├── StatusEffects/
│   ├── BulletPatterns/
│   └── Rewards/
│
├── Scripts/
│   ├── Core/
│   │   ├── StateMachine/
│   │   ├── Runtime/
│   │   ├── Events/
│   │   └── Time/
│   │
│   ├── GameFlow/
│   ├── Battle/
│   ├── Cards/
│   ├── Action/
│   ├── Enemies/
│   ├── Weapons/
│   ├── StatusEffects/
│   ├── Rewards/
│   ├── UI/
│   ├── Infrastructure/
│   └── Utilities/
│
├── Editor/
└── Tests/
    ├── EditMode/
    └── PlayMode/
```

---

## 24. Assembly Definition 권장안

프로젝트 규모가 작을 경우 초기에는 Assembly Definition을 최소화한다.

MVP 권장:

```text
Game.Core
Game.Runtime
Game.Presentation
Game.Tests.EditMode
Game.Tests.PlayMode
```

더 단순하게 시작해야 한다면:

```text
Game
Game.Tests.EditMode
Game.Tests.PlayMode
```

컴파일 경계가 개발 속도를 방해하면 세분화하지 않는다.

---

## 25. 테스트 가능성 설계

## 25.1 EditMode 대상

- `PlayerState`
- `EnemyState`
- `DeckRuntime`
- 피해 계산
- 카드 비용
- 전환 조건
- 턴 카운트
- 액션 모드 시간 조건
- 보상 확률 로직
- 상태 머신 전환 조건

## 25.2 PlayMode 대상

- Scene 연결
- UI 활성 상태
- 입력 맵 전환
- 카메라 전환
- 탄환 충돌
- 오브젝트 풀
- 전환 연출
- Pause와 포커스 복구

## 25.3 순수 C# 우선

가능한 로직은 `MonoBehaviour`에서 분리한다.

예:

```text
BattleModeController MonoBehaviour
→ BattleModePolicy 순수 C#
```

`BattleModePolicy`:

```text
CanEnterCardMode(elapsedTime, candidateCount, isTransitioning, hasCooldownBypass)
CanEnterActionMode(completedTurns, currentEnergy, isResolving)
```

이렇게 하면 EditMode에서 쉽게 테스트할 수 있다.

---


## 25.4 시간 의존성의 테스트 가능성

게임 규칙 클래스는 `Time.time`, `Time.deltaTime`, `Time.unscaledDeltaTime`을 직접 읽지 않는 것을 원칙으로 한다.

권장 방식:

1. Controller가 현재 경과 시간을 계산해 순수 로직에 값으로 전달한다.
2. Unity 시간 접근이 필요한 경우 `ITimeProvider`를 주입한다.
3. 테스트에서는 `FakeTimeProvider`로 원하는 시간을 즉시 설정한다.

```csharp
public interface ITimeProvider
{
    float DeltaTime { get; }
    float UnscaledDeltaTime { get; }
}
```

```csharp
public sealed class UnityTimeProvider : ITimeProvider
{
    public float DeltaTime => Time.deltaTime;
    public float UnscaledDeltaTime => Time.unscaledDeltaTime;
}
```

다음 방식은 피한다.

```csharp
if (Time.time - _enteredAt >= 20f)
{
    // 카드 모드 허용
}
```

대신 전환 정책에는 계산된 값을 전달한다.

```csharp
bool canEnter = _battleModePolicy.CanEnterCardMode(
    elapsedSeconds,
    candidateCount,
    isTransitioning,
    hasCooldownBypass);
```

이를 통해 액션 모드의 20초 조건과 다음 1회 면제를 실제 20초 대기 없이 EditMode에서 검증할 수 있다.

## 25.5 랜덤 의존성의 테스트 가능성

보상 생성, 적 행동 선택, 카드 셔플처럼 결과가 랜덤한 기능은 재현 가능한 난수 공급자를 사용한다.

```csharp
public interface IRandomProvider
{
    int Range(int minInclusive, int maxExclusive);
    float Value { get; }
}
```

런타임에서는 Unity 난수를 감싼 구현을 사용하고, 테스트에서는 고정값 또는 고정 Seed 구현을 사용한다.

원칙:

- Domain 로직이 `UnityEngine.Random`을 직접 호출하지 않는다.
- 랜덤 결과를 만드는 Service 또는 Controller에 `IRandomProvider`를 전달한다.
- 자동화 테스트는 고정 Seed로 동일한 결과를 재현한다.
- 확률 분포 테스트는 충분한 반복 횟수와 허용 오차를 사용한다.
- 테스트 실행 순서에 따라 전역 랜덤 상태가 달라지지 않아야 한다.

## 25.6 입력 의존성의 테스트 가능성

게임 규칙과 상태 머신은 키보드, 마우스, Input Action을 직접 읽지 않는다.

입력 흐름:

```text
Unity Input System
→ InputRouter
→ Command 또는 Request
→ Gameplay Controller
→ Domain Policy 및 StateMachine
```

예:

```text
Space 입력
→ RequestEnterCardMode
→ BattleModeController
→ BattleModePolicy.CanEnterCardMode(...)
```

원칙:

- `PlayerState`, `BattleContext`, `BattleModePolicy`는 Input System을 참조하지 않는다.
- UI 버튼과 키 입력은 동일한 Command 경로를 사용한다.
- 테스트는 실제 키를 누르지 않고 Command를 직접 전달해 규칙을 검증할 수 있어야 한다.
- 실제 Input Action 연결과 입력 맵 활성화 여부만 PlayMode 테스트에서 확인한다.
- 모드 전환 중에는 `InputRouter`가 Gameplay 입력을 차단하고, 이 상태를 PlayMode 테스트로 검증한다.

## 25.7 테스트 대역 사용 범위

Fake, Stub, Mock은 다음과 같이 외부 상태를 제어해야 할 때만 사용한다.

- 시간
- 랜덤
- 입력 Command
- 오브젝트 풀
- Scene 전환
- 오디오 재생
- 저장 또는 플랫폼 서비스

모든 클래스에 인터페이스를 추가하지 않는다. 단순 값 객체나 직접 생성 가능한 순수 클래스는 실제 구현을 사용한다.

## 25.8 테스트 코드와 런타임 코드의 경계

- 테스트 전용 코드는 `Assets/Tests/` 아래에 둔다.
- 런타임 Assembly가 테스트 Assembly를 참조해서는 안 된다.
- `SetStateForTest`, `SetEnergyForTest` 같은 테스트 전용 공개 API는 가능한 한 만들지 않는다.
- 필요한 상태는 생성자, Builder, 정상적인 공개 메서드로 준비한다.
- 테스트 편의를 위해 런타임 캡슐화를 무너뜨리지 않는다.
- 테스트 Fixture와 Builder는 테스트 Assembly 안에 둔다.


## 26. 에러 처리와 검증

## 26.1 런타임 검증

필수 참조는 `Awake` 또는 초기화 시점에 검증한다.

예:

- `BattleController`
- `BattleModeController`
- `PlayerActionController`
- HUD 참조
- 카메라 참조
- 풀 참조

참조가 없으면 명확한 오류를 출력하고 해당 기능을 중단한다.

## 26.2 데이터 검증

Editor Validator 후보:

- ID 중복
- 카드 비용 음수
- 적 최대 체력 0 이하
- 탄막 데이터 누락
- 카드 효과 배열 비어 있음
- Prefab 참조 누락
- 상태 이상 순환 참조

## 26.3 Null 방어

무조건적인 null 무시는 피한다.

선택적 참조와 필수 참조를 구분한다.

---

## 27. AI 에이전트 작업 규칙

### 27.1 주 수정 경로

```text
Assets/Scripts/
Assets/Editor/
Assets/Tests/
```

### 27.2 직접 수정 금지

```text
Library/
Temp/
Logs/
obj/
Build/
Builds/
```

다음 파일은 YAML로 직접 수정하지 않는다.

```text
*.unity
*.prefab
*.meta
```

Scene 구성이 필요한 경우:

1. 사용자에게 Inspector 연결 절차 설명
2. `Assets/Editor/`에 설정용 Editor Script 작성
3. 기존 Scene 참조를 깨지 않는 범위에서 작업

추가 Scene 작업 규칙:

- 순수 C# 작업에는 개발 Scene을 지정하지 않는다.
- Scene 연결이 필요하면 루트 총괄이 현재 `Game.unity` 기반 작업별 임시 Scene을 만들고
  경로·소유자·검증·폐기 여부를 작업 결과에 기록한다.
- 승인된 연결은 같은 작업 범위에서 `Game.unity`에 반영하거나 기존 배선 사용을 확인한다.
- 특수 Dev 하네스는 3.4절의 예외 조건을 충족한 경우에만 사용한다.

### 27.3 변경 단위

- 한 번에 하나의 기능
- 관련 파일만 수정
- 요청하지 않은 대규모 리팩터링 금지
- 기존 `[SerializeField]` 이름 임의 변경 금지
- 패키지 버전 무단 변경 금지
- 컴파일 가능한 상태로 종료
- 테스트 절차와 Inspector 연결 방법 설명

---

## 28. 권장 핵심 클래스 목록

```text
GameBootstrap
GameFlowController
RunController
BattleController
BattleModeController
BattleStateMachine
CardBattleController
ActionBattleController
RewardController
PauseController
InputRouter
TimeController

RunState
BattleContext
PlayerState
EnemyState
DeckRuntime
CardRuntime
WeaponRuntime
StatusEffectRuntime

CardData
CardEffectData
EnemyData
EnemyActionData
WeaponData
StatusEffectData
BulletPatternData
RewardTableData

DamageResolver
CardEffectResolver
StatusEffectService
TargetSelectionService
CardDuelIsolationService
RewardGenerationService

PlayerActionController
EnemyController
EnemyPatternController
Projectile
ProjectilePool
PoolService

CommonHudPresenter
ActionHudPresenter
CardHudPresenter
RewardPresenter
CameraController
```

모든 클래스를 처음부터 만들 필요는 없다.

MVP 구현 순서에 따라 필요한 클래스부터 추가한다.

---

## 29. 핵심 이벤트 흐름

## 29.1 카드 피해

```text
CardView
→ RequestPlayCard
→ CardBattleController
→ CardEffectResolver
→ DamageResolver
→ EnemyState.ApplyDamage
→ OnHealthChanged
→ EnemyPresenter / HUD 갱신
→ DeathCheck
```

## 29.2 총알 피해

```text
Projectile Collision
→ DamageRequest
→ DamageResolver
→ EnemyState.ApplyDamage
→ OnHealthChanged
→ EnemyPresenter / HUD 갱신
→ DeathCheck
```

## 29.3 액션에서 카드 전환

```text
RequestEnterCardMode
→ BattleModeController
→ 20초 조건 또는 다음 1회 면제 확인
→ TargetSelectionService
→ CardTargetSelection
→ ModeTransitionToCard
→ InputRouter 전환
→ TimeController 복구
→ CardBattleController 활성화
→ CardMode
→ 면제 보유 시 소비
```

대상 선택 취소 또는 카드 세션 시작 실패로 `CardMode` 진입이 완료되지 않으면 면제를 보존한다. 카드 모드에서 선택 적을 처치하고 다른 생존 적이 있을 때만 자동 액션 복귀 후 면제를 다시 부여하며, Victory에서는 부여하지 않는다.

## 29.4 카드에서 액션 전환

```text
RequestEnterActionMode
→ BattleModeController
→ 3턴 조건 확인
→ 에너지 3 확인
→ 에너지 차감
→ ModeTransitionToAction
→ CardBattleController 비활성화
→ ActionBattleController 활성화
→ InputRouter 전환
→ ActionMode
```

## 29.5 전투 종료

```text
EnemyState IsDead
→ 조우 귀속 증원 상태기 갱신
→ BattleContext와 RoomBattleTracker의 공유 완료 Gate
→ 플레이어 사망이면 패배 우선
→ 실제 생존 적 0 + 계획·예약 미소환 증원 0
→ BattleResolving
→ ProjectilePool Clear
→ 입력 비활성화
→ BattleEnded
→ RewardController
```

카드 모드의 처치는 다음 파동 하나를 `PendingMode`로 예약할 수 있으나 실제 생성은
액션 복귀 완료 뒤에만 수행한다. 직전 증원이 실제 등록된 뒤 발생한 새 사망 이벤트만
다음 파동을 재활성화한다. 두 완료 소비자는 별도 조건을 계산하지 않고 같은 조우 완료
snapshot을 조회한다.

---

## 30. 기술적 오픈 이슈

다음 항목은 후속 문서 또는 구현 전 결정이 필요하다.

### 30.1 카드 모드 중 적 범위

```text
선택한 적 한 명만 카드 모드에 참여한다.
비선택 생존 적은 이동, 공격, AI, 탄막 생성을 모두 중지한다.
선택 적 사망 시 다른 적이 남아 있으면 액션 모드로 자동 복귀한다.
실제 생존 적과 미소환 예약이 모두 0일 때만 전투를 종료한다.
```

### 30.2 카드 모드 진입 시 탄환

```text
활성 탄환과 적 패턴 상태를 보존한 채 정지하고,
액션 복귀 시 중단 지점부터 이어서 진행한다.
전투 종료 시에만 탄환을 풀로 반환한다.
```

### 30.3 카드 모드 중 월드 상태

- 적 Transform 위치 정지
- 플레이어 Transform 위치 정지
- 물리 시뮬레이션 정지 또는 관련 Rigidbody Sleep
- 카드 복귀 시 같은 위치에서 재개

### 30.4 카드 모드 첫 턴

- 진입 즉시 손패 5장과 에너지 3 준비
- 카드 모드 경과 턴은 0부터 시작
- 플레이어와 적 행동이 모두 끝나면 1턴 증가

### 30.5 상태 이상

- 기본 단위는 카드 1턴과 액션 3초이며 액션 단위 시간은 설정값으로 조절한다.
- 둔화는 `RemainingUnits`를 남은 지속 단위로 사용한다.
- 화상은 `StackCount`와 `UnitProgressSeconds`로 중첩과 부분 액션 진행을
  보존하며 `RemainingUnits`를 사용하지 않는다.
- 화상은 단위마다 현재 중첩 기반 피해를 주고, 둔화는 남은 지속 단위 동안 효과를
  유지한다. 약화는 후속 후보로 현재 처리 대상이 아니다.

### 30.6 총기 탄약

- `WeaponInventory.EquippedWeaponId`가 장착 권위이며 런 시작값은
  `weapon.sniper`다.
- 유한한 예비 탄약과 탄창을 사용한다.
- 테스트 데이터는 예비 탄약 최대치를 높게 설정한다.
- 카드 모드 중 재장전과 발사 쿨다운은 진행한다.
- 카드 공격은 탄약·재장전·발사 쿨다운을 검사하거나 변경하지 않는다.
- Pause와 전환 연출 중에는 관련 타이머를 정지한다.
- 실제 무기 선택 UI와 액션 공격 방식은 액션 담당 후속 작업이다.

### 30.7 Scene 지속 상태

현재 단일 `Game.unity`에서 MVP 전체 런을 수행하는 것으로 가정한다.

여러 층으로 확장할 경우:

- 같은 Scene에서 방 재구성
- Additive Scene
- 방 Scene 로드

중 하나를 추후 결정한다.

---

## 31. MVP 최소 아키텍처

최초 수직 슬라이스에 필요한 최소 구성은 다음과 같다.

```text
BattleController
BattleModeController
CardBattleController
ActionBattleController
InputRouter

BattleContext
PlayerState
EnemyState
DeckRuntime

CardData
EnemyData
EnemyActionData
WeaponData

DamageResolver
CardEffectResolver

PlayerActionController
EnemyController
ProjectilePool

CommonHUD
ActionHUD
CardHUD
```

최초 검증 흐름:

```text
Game.unity 로드
→ BattleContext 생성
→ ActionMode
→ 방 첫 전투 면제로 즉시 요청 또는 20초 경과
→ 주변 적 선택
→ CardMode
→ 카드 피해
→ 3턴 경과
→ 에너지 3 소비
→ ActionMode
→ 총알 피해
→ 적 사망
→ 보상
```

이 흐름이 안정적으로 동작하기 전에는 다음을 추가하지 않는다.

- 복잡한 유물 시스템
- 여러 층
- 절차 생성
- 복합 상태 이상
- 범용 능력 그래프
- 저장 및 이어하기
- 복잡한 총기 인벤토리

---

## 32. 완료 기준

기술 구조가 MVP 기준으로 완료되었다고 판단하려면 다음을 만족해야 한다.

- 카드와 액션이 동일한 `PlayerState`, `EnemyState`를 사용한다.
- 모드 전환 시 Scene을 다시 로드하지 않는다.
- 체력과 상태가 모드 전환 후 유지된다.
- 전환 중 중복 입력이 차단된다.
- UI가 Runtime State를 직접 수정하지 않는다.
- 카드와 탄환 피해가 동일한 피해 처리 경로를 사용한다.
- 탄환이 풀링된다.
- 카드 진입 20초 조건과 다음 1회 면제가 중앙에서 검증된다.
- 액션 진입 3턴 및 에너지 3 조건이 중앙에서 검증된다.
- 상태 전환 로그를 통해 흐름을 추적할 수 있다.
- EditMode 및 PlayMode 테스트가 가능한 구조다.
- Chrome과 Edge Web 빌드에서 동작한다.
- Unity Console에 신규 오류가 없다.
- 일반 조우의 승리와 방 완료가 실제 생존 적 0·미소환 예약 0의 같은 Gate를 사용한다.
- 16개 안전 Seed가 강화된 조우 validator를 통과하고 원자 배치 실패가 fail-closed로 끝난다.
- 꺾쇠와 증원 재평가가 warm-up 뒤 steady-state managed allocation 0 B/frame을 유지한다.

---

## 33. 초안 상태

현재 확정된 기술 결정:

- 카드와 액션은 하나의 `Game.unity` Scene에서 전환
- 전투 상태는 `BattleContext`를 중심으로 공유
- 플레이어와 적 상태를 View와 분리
- ScriptableObject는 정적 콘텐츠 데이터에 사용
- 계층형 이벤트 기반 상태 머신 구조 적용
- 전역 Singleton 최소화
- 카드와 총알 피해 처리 경로 통합
- 탄환 오브젝트 풀링
- Unity Input System 기반 입력 맵 분리 권장
- UI는 상태 표시와 요청 전달만 담당
- 카드 모드는 선택 적과 1:1로 진행하고 비선택 적은 정지
- 선택 적 사망 시 남은 적이 있으면 액션 모드 자동 복귀
- 카드 모드 진입 시 활성 탄환과 적 패턴 상태 보존 및 정지
- 액션 복귀 시 보존된 탄환과 패턴 이어서 진행
- 상태 이상은 조절 가능한 단위 시간과 중첩 기반으로 처리
- 유한 예비 탄약, 탄창, 재장전 사용
- 카드 모드 재진입 시 전투 덱을 재구성하고 새 손패 드로우

현재 미확정인 핵심 기술 항목:

- 무기 선택 UI·액션 공격 방식과 세 무기의 실제 탄약 밸런스 수치
- 약화의 피해 감소율과 지속 수치
- 복수 층 확장 시 Scene 관리 방식

본 문서는 MVP 기술 초안이며, `COMBAT_RULES.md`, `CONTENT_DATA.md`, `DEVELOPMENT_PLAN.md` 확정 후 갱신한다.

---


## 34. 확정 규칙 구현 보강

### 34.1 `StatusTimingConfig`

```text
StatusTimingConfig
- ActionSecondsPerUnit = 3.0
- PauseDuringTransition = true
- PauseDuringGamePause = true
```

상태 이상, 방어도 유지 시간, 카드·액션 모드 시간 환산은 이 설정을 단일 기준으로 사용한다. 도메인 로직에 `3f`를 직접 하드코딩하지 않는다.

### 34.2 방어도 런타임

```text
BlockRuntime
- CurrentAmount
- RemainingUnits
- UnitProgressSeconds
```

방어도 유지 시간이 끝나면 남은 수치를 즉시 0으로 만들고 `OnBlockChanged`를 한 번 발행한다.

`보호막`은 액션 모드에서 사용하는 표시 용어이며 별도 Runtime이나
`StatusEffectData`를 만들지 않는다. 두 모드는 동일한
`PlayerState.Block`과 `BlockRuntime`을 사용한다.

### 34.3 카드 모드 세션 초기화

`CardBattleController.EnterCardMode()`는 다음 순서를 보장한다.

```text
이전 손패 정리
→ EquippedWeaponId snapshot
→ 프로필이 선언한 수량의 card.slot.basic_attack 검증·치환
→ 전체 세션 덱 검증
→ 셔플
→ 기본 손패 드로우
→ 에너지 초기화
→ 완료 턴 0 설정
→ 적 의도 준비
```

이를 `CardModeSessionInitializer` 같은 순수 C# 서비스로 분리해 EditMode 테스트가 가능하도록 한다.

치환은 영구 덱을 변경하지 않는다. 카드 공격은 장착 무기를 카드 선택
키로만 사용하며 탄약, 재장전과 발사 쿨다운을 검사하거나 변경하지 않는다.
현재 세션은 진입 snapshot을 유지하고 이후 장착 변경은 다음 진입부터
반영한다. 검증·fallback에 실패하면 부분 세션이나 부분 덱을 남기지 않고
이전 액션 모드 상태를 복원한다.

기존 `Dev_ActionEnemy.unity`의 raw 배열 데이터는 역사적 Scene 호환을 위한
한시적 입력으로만 허용한다. 실제 `Game.unity`와 승인된 특수 카드 하네스의 새 콘텐츠는
`CardDeckProfileData`가 선언한 슬롯 수를 사용하며 최초 방밀·화상 프로필은 4슬롯
계약을 사용한다.

### 34.4 공통 카드 실행 경계

`CardBattleController.TryPlayCard`가 모든 신규 카드의 단일 진입점이다.
`CardEffectResolver`는 카드 전체, 대상, 비용 외 조건, 공식 범위와 드로우
준비를 먼저 검증한 뒤 정의된 효과 순서로 실행한다. `DeckRuntime`은 준비된
드로우, 에너지, 손패 제거와 버린 더미 이동을 하나의 정산으로 커밋한다.
효과 해결 중에는 현재 카드 정산을 예약하고 공개 덱 변이 요청을 거절한다.
정산 커밋과 예약 해제까지 완료한 뒤 관찰자에게 변경을 통지하므로 공격 반응
콜백도 손패·에너지·더미의 부분 정산 상태를 만들 수 없다.

기존 `TryPlayAttackCard`, `TryPlayDefenseCard`, `TryPlayDrawCard`,
`TryPlayStatusCard`는 기존 단일 분류 카드 호출자를 위한 호환 래퍼다.
신규 복합 카드는 공통 진입점을 사용한다.

### 34.5 Block 연산 소유권

`BlockRuntime.Grant`는 Block 추가량, 선택적 상한과 선언 수명을 함께 받아
획득량과 공용 수명을 한 번에 결정한다. 수명은
`max(현재, 선언 수명)`으로 갱신하고 선언 수명이 현재 이상일 때만 부분
진행을 초기화한다. `ConsumeAll`은 카드 효과 전량 소비를 수행한다.
Block 기반 피해는 카드 해결 시작 시 현재 Block을 스냅샷한다.

### 34.6 화상 반응과 적 행동 표시 순서

`CardAttackReactionRuntime`은 카드 세션이 반응 예약을 소유하되 적 행동
중 live `DamageResolver` observer로 상태를 직접 바꾸지 않는다. 화염 방패
반응은 `EnemyCardTurnTransaction`의 gameplay 계산에 포함되어 다음 적
행동의 첫 유효 `Attack` 뒤 화상 2 적용과 반응 소비를 함께 커밋한다.
적 행동 종료 시 미사용 반응 만료와 적 대상 Burn 발동을 같은 transaction
결과에 포함한 뒤 전투 결과를 평가한다.

`EnemyActionResult.ResolutionSteps`는 `EnemyHit`, `AttackReaction`,
`ActionEndStatus`를 실제 해결 순서대로 보존하는 불변 표시 투영이다.
기존 `DamageResults`는 호환 뷰로 유지한다.

### 34.7 적 투사체 둔화 스냅샷

`EnemyProjectileSnapshotPolicy`는 발사 시점의 둔화 여부로 피해와 속도를
각각 ×0.75 후 계산하며 피해는 내림한다. `EnemyController`는 한 발사
묶음에 대해 이 값을 한 번 계산하여 `ProjectileLaunchData`에 저장한다.
비행 중인 투사체는 이후 상태 변화를 읽지 않는다.

### 34.8 카드 검증 Scene 버퍼 (역사적 구현)

다음 내용은 2026-07-31~2026-08-01 카드 데모 tranche에서 사용한 역사적 구성이다.
현재 Scene 권위와 작업 절차는 3.4절을 따른다. 당시 카드 구현과 Scene 연결의 기준은
`Assets/Scenes/Development/Dev_CardGame.unity`다. 이 Scene은
`Dev_Integration.unity`를 Unity Editor로 복제한 뒤 카드 전용 생성기가
4 기본 공격 슬롯, 4 기본 방어, 추가 드로우 1, 할로포인트 탄 1의
공통 10장과 아키타입 카드 4장을 합친 14장 프로필을 연결한다.

`Dev_ActionEnemy.unity`는 카드 작업 수정 범위가 아니다.
방밀·화상 프로필을 미리 선택하는 `CardDeckProfileSelector`는
`Dev_CardGame.unity`에만 둔다. `Dev_Integration.unity`는 협업자의 최신
`main` 변경을 대조·병합한 뒤 더미·보상 UI와 12종 카드 보상 풀을 반영하며,
실제 보상 선택이 `PlayerDeck`에 카드를 추가해 다음 전투로 이어지는 흐름을
검증한다. 액션 전용 구성은 재생성하거나 `Dev_ActionEnemy.unity`에서 복사하지
않는다. 통합 반영 전에는 변경된 `main`과의 Scene·Builder·테스트 충돌을
읽기 전용으로 감사하고 사용자 결정을 받는다.

---

## 35. 카드 패턴 구현 소유권

### 35.1 카드 패턴 검증과 런타임

`EnemyCardPatternValidator`는 카드 모드 상태를 변경하기 전에 패턴 전체의
순환 길이, 단계 ID, 공격값, 준비 행동 무효과, Block 수명·상한,
Slow/Burn 허용 상태와 복합 순서를 검증한다. `EnemyCardPatternRuntime`은
`EnemyState.CardPatternCursor`를 읽고 현재 단계를 제공하되 커서를 직접
전진시키지 않는다. 성공한 적 행동 transaction만 커서를 한 번 전진시킨다.

Validator의 generic 길이 범위는 2~5다. 일반 적 콘텐츠 검증은 정확히
2~4단계, `boss.warlord` 콘텐츠 검증은 정확히 5단계를 추가로 요구한다.
`ModeSeal`은 양수 duration과 비적용 필드 없음, 공격 단계는 seal 필드 없음이
필수다. `ResetCursorOnSuccessfulManualExit`은 기본 false이며 보스 패턴만 true다.

### 35.2 Block 전투 수명 소유권

`CombatantBlockRuntimeRegistry`는 전투 수명 동안 플레이어와 각 적마다
정확히 하나의 `BlockRuntime`을 소유한다. 카드 세션은 비소유 참조만
사용하고 세션 종료나 모드 전환에는 폐기하지 않으며 전투 종료에만
폐기한다.

Block grant는 획득량, 선택적 상한과 선언 수명을 한 원자 연산으로 처리한다.
수명은 `max(현재 남은 수명, 선언 수명)`이며 같거나 긴 선언은 실제 획득량이
0이어도 부분 진행을 초기화한다. 더 짧은 선언은 수명과 진행을 변경하지
않는다. Block이 0이면 수명과 진행도 0으로 초기화한다. 플레이어 수명은
정상 적 행동 창 뒤, 적 수명은 정상 플레이어 행동 창 뒤 감소한다.

### 35.3 적 행동 transaction과 event 경계

`EnemyCardTurnTransaction`은 적 행동과 화염 방패 같은 gameplay reaction을
snapshot 복제본에서 하나의 결과로 계획한다. 검증이 끝난 결과만 transaction
전용 mutation 경로로 live HP, Block, 상태, 반응, 카드 커서와 완료 수에
일괄 커밋한다. gameplay reaction은 observer callback이 아니라 transaction
계산 입력이다.

커밋 전에는 live 상태 변경 event를 발행하지 않는다. 성공 뒤 UI와 전투
결과 observer 알림만 event buffer에서 한 번 발행하고 observer 예외는
기록하되 성공한 gameplay commit을 롤백하지 않는다. 계산·커밋 실패는 적
행동이 바꾼 상태, 반응, 커서와 완료 수만 복원하며 이미 확정된 카드 사용과
플레이어 행동 창 결과는 유지한다.

카드 행동 봉인은 `BattleContext` snapshot에 포함한다. 성공한 적 행동은 기존
카드 봉인을 먼저 1회 tick하고, 현재 단계가 `ModeSeal`이면 같은 commit
후처리에서 새 `ModeSealCardTurns`를 활성화한다. `EnemyCardActionResolver`는
`ModeSeal`을 피해·Block·상태 없는 결과로만 해석하고 공유 봉인을 직접
변경하지 않는다. 계산·commit 실패는 봉인 snapshot, 커서, 현재 카드 행동과
완료 행동 수를 함께 복원한다.

### 35.4 의도 forecast와 HUD

`EnemyIntentForecast`는 카드 행동 resolver와 같은 순수 계산 정책을
사용한다. 공격은 공격자 상태 보정과 타격별 내림을 반영한 타격당 피해,
타수와 총합을 제공하되 대상 Block, 예상 HP 피해와 예상 Block 소모는
계산하지 않는다. Block·상태 행동은 상한 반영 실제 결과, 수명·지속과
복합 해결 순서를 제공한다. Presenter는 forecast를 표시만 하고 전투 상태를
변경하지 않는다.

보스 단계의 선택적 `DisplayName`은 전용 한 줄 TMP 레이블에, forecast 값은
별도 한 줄 값 레이블에 표시한다. `ModeSeal`은 이름 `모드 전환 봉인`, 값
`2턴`, tooltip `2회의 적 행동 동안 액션 모드 전환을 봉인합니다.`와
`Assets/Art/UI/CardMode/Icons/icon_intent_harmful.png`를 명시적으로 해석한다.
활성 봉인의 복귀 사유 formatter는 `모드 전환 봉인 · N턴`을 반환하고 0이면
기존 복귀 formatter로 위임한다. 보스 초상화나 봉인 icon 누락은 fallback이
아니라 콘텐츠 검증 오류다.

### 35.5 콘텐츠 Builder와 Scene 경계

`NormalEnemyCardPatternContentBuilder`는
`Assets/ScriptableObjects/EnemyCardPatterns/`의 11개 카드 패턴,
`EnemyData.CardPattern` 참조와 승인된 세 HP 변경을 멱등 생성·갱신한다.
기존 액션 `ActionList`, 탄막 asset과 액션 적 builder는 변경하지 않는다.
Scene, ScriptableObject와 `.meta`는 Unity Editor 결과만 사용한다.

보스 카드 콘텐츠 authoring은 `card-pattern.boss-warlord`,
`EnemyData.CardPattern`과 카드 UI catalog만 생성·갱신한다. 기존
`BossWarlordContentBuilder.Build()`를 재실행하거나 HP, 액션 `ActionList`, 세
`EnemyActionData`, `BulletPattern`, 이동, prefab과 `BossModeSealCaster`를
다시 쓰지 않는다. 카드 행동의 봉인은 카드 턴 commit이 소유하고, 선택 대상
사망·자동 복귀·전투 종료 정리가 카드 소유 봉인만 제거한다. 성공한 보스
수동 복귀 commit만 선택 대상 정리 전에 커서와 `CurrentCardActionId`를
1단계로 초기화하며 실패·자동·terminal 경로와 일반 적은 초기화하지 않는다.

실제 새 런과 `Game.unity`는 `deck.starter.common` 고정 10장을 사용한다.
`deck.starter.block`과 `deck.starter.burn`의 14장 프로필 및
`CardDeckProfileSelector`는 `Dev_CardGame` 개발 비교 흐름에서만 유지한다.

---

## 36. 절차적 1층 생성 소유권

`DungeonPlanGenerator`와 `DungeonLayoutValidator`는 Unity API·시간·입력에 의존하지
않는 순수 C# topology·geometry 규칙을 소유한다. 입력 Seed가 같으면 방 역할, 연결,
그래프 거리, 난이도 계층, room footprint, door socket, corridor, wall·pit·장애물 cell과
spawn·chest anchor가 같아야 한다. 후보 선택에는 경과 시간을 사용하지 않고 단계별
시도 횟수를 고정한다. 후보 예산을 소진하면 새 탐색 반복 없이 Seed가 선택하는
매개변수형 규칙 또는 여러 검증 완료 artifact 중 하나로 fallback한다.

`DungeonFloorPlan`은 그래프와 정수 tile cell geometry의 단일 권위다. 각 Room은
`BaseFloorCells`, `BlockedCells`, `WalkableCells`, `BoundaryWallCells`, `DoorSockets`,
`ReservedApproachCells`와 역할·복합방 유형을 소유한다. 이동 가능한 바닥 면적은
`WalkableCells`의 수로 계산한다. A~E형 복합방도 하나의 Room ID·전투 상태·탐색 상태를
사용하며, F형 분리 군집은 생성하지 않는다.

각 graph edge는 안정적인 connection ID, 양 끝 room ID·door ID, corridor cell을
소유한다. Cardinal 방향은 속성일 뿐 식별자가 아니며 한 벽면의 여러 문을 구분할 수
있어야 한다. validator는 방 수·역할 수·전체 도달성·보스 최단 경로뿐 아니라 전체 던전
외접 비율, 일반 전투방 복합형 비율, 유형별 최대 수, 역할별 이동 가능 면적, 장애물 점유율,
문 모서리 여유·문 간격·접근 영역, 내부 neck 폭, corridor 폭·길이·연속 장거리 제한,
전역 occupancy, 비간선 floor 접촉, room/corridor 교차와 player-footprint flood-fill을
검사한다.

난이도는 완성된 graph의 시작방 최단 거리 계층을 정렬한 뒤 일반 전투방 수를 약 3:4:3의
하·중·상 분위수로 나누어 `DungeonFloorPlan`에 불변 room-band map으로 기록한다.
같은 거리의 방을 서로 다른 계층으로 쪼개지 않으며 목표 비율에서 각 계층 ±1방까지
허용한다. 이 조건을 만족할 수 없는 graph 후보는 geometry 투영 전에 거절한다.

이 room-band map의 하·중·상은 일반 조우의 Early/Mid/Late다. 완료 보상 기회 수는
`NormalEnemyEncounterPolicy`가 사용할 수 있는 적 풀만 넓히며 실제 방 진행도 band를
대체하지 않는다. `NormalEnemyEncounterSettings` 하나가 5×3 전체 적 예산, 파동 분할과
발동 기준, 고정형 상한, 상위 풀 몫, 다양성 하한, 배치 여백·간격, 재시도 주기와
꺾쇠 시각값을 소유한다. Coordinator는 이를 검증된 불변 `NormalEnemyEncounterTuning`
snapshot으로 변환해 Unity API에 의존하지 않는 순수 정책에 전달한다. Scene·Prefab이나
테스트에 별도 수치표를 복제하지 않는다.

적 구성 프로필은 중앙 설정과 현재 콘텐츠의 `EnemyData.Id`, 이동 패턴,
`ActionList`의 투사체 공격 가능 여부로 만든다. 확인되지 않은 개별 적 분류를 이름으로
발명하지 않는다. 구성 난수와 위치 난수는 dungeon Seed·안정적인 room ID·wave index 및
spawn 순번에서 서로 다른 domain으로 파생하고 `string.GetHashCode`나 floor 공용 RNG를
사용하지 않는다. 총수, 진행 풀 몫, 고정형 최대 1/3, 투사체 가능 적 최소 1,
3체/6체의 최소 2종/3종을 모두 만족하지 못하면 약한 적으로 조용히 대체하지 않고
설정 오류로 거절한다.

유형 순환은 위 절대 조건과 분리한 공정성 목표다. 가능한 경우 풀 전체를 사용하기 전
같은 `EnemyData.Id`를 반복하지 않되, 절대 조건 때문에 현재 파동에서 부적격인 후보는
이후로 연기한다. 반복이 필요하면 조우 내 누적 사용 횟수, 직전 파동 미등장, 현재 파동의
신규 유형, 파생 Seed 순으로 결정한다. 이 우선순위는 밸런스 표 변경으로 엄격한 풀 소진이
불가능해져도 특정 적 유형이나 투사체 적 하나에 선택이 집중되는 것을 막는다.

`EnemySpawnPlacementPolicy`는 벽·pit 인접, 모든 합법적 출입구의 진입 접근 영역,
상자·출구, 플레이어와 다른 적의 점유 반경을 제외한 전체 후보를 안정적으로 정렬한 뒤
독립 파생 Seed로 동등 확률 선택한다. 계획 검증은 모든 합법적 출입구 진입 영역의
합집합을 사용하고, 실제 입장은 현재 플레이어 위치로 초기 파동 전체를 다시 검사한다.
목표 수를 모두 확보한 뒤에만 instantiate하며 초기 실패는 전투 잠금과 `BattleContext`
시작 전에 방을 원자적으로 거절한다. 증원 실패는 부분 소환 없이 예약 상태로 대기한다.

일반 후보는 기존 제한 재시도만 사용한다. `DungeonSafeLayoutProvider`는 topology,
walkability, 연결성, 상호작용 지점, 조우 구성과 초기 파동 원자 배치를 모두 통과한
안전 Seed 16개를 소유하며 기존 8개도 같은 기준으로 재인증한다. pool까지 실패하면
예산·거리·안전을 완화하거나 무한 재시도하지 않고 진단 정보를 기존 재시도 가능 오류
흐름에 전달한다.

`ProceduralLevelMaterializer`는 plan을 Temple floor/wall/pit Tilemap과 wall Collider,
`HazardPit`, Room trigger, corridor, 문턱 blocker와 spawn anchor로 투영한다. Tilemap은
표현이며 geometry plan이 권위다. wall sprite와 wall Collider, door sprite와 door
Collider는 동일 cell과 동일 상태 snapshot에서 생성한다. corridor 바닥·측벽은 연결이
한 번 소유하고, 전투 blocker는 Room이 자기 door ID에 대응하는 인스턴스만 제어한다.
모든 pit은 기존 발 위치 판정, 보행 낙하·환경 피해·안전 위치 복귀·대시 통과 계약을
유지한다. 화면에 노출되는 비플레이 영역도 Backdrop wall로 채워 배경 틈을 남기지 않는다.
바닥 Tilemap의 표현 타일은 `ProceduralLevelTheme`가 타일별 정수 가중치를 함께 소유하고,
전역 `UnityEngine.Random` 상태를 변경하지 않는 Seed·cell 좌표 해시 선택기로 결정한다.
같은 Seed와 cell은 같은 타일을 선택하며 wall·pit·Collider와 plan geometry에는 영향을 주지 않는다.

`ProceduralWallVisualPolicy`는 `DungeonFloorPlan`, 생성 Seed와 확정 튜닝을 입력으로 받아
각 벽 셀의 역할, 안쪽 방향과 언더레이 여부를 결정하는 순수 C# 시각 계획을 소유한다.
같은 입력은 같은 계획을 만들며 Unity Tilemap이나 `TileBase`를 참조하지 않는다.
외곽 벽은 기존 aged cluster와 비군집 마모 순서를 유지하되 Collapsed를
`InwardDirection.North`, LargeHole을 `InwardDirection.South`에만 허용한다. 방향 metadata는
역할 적격성과 진단을 위해 보존하고 모든 결정의 `QuarterTurnsCounterClockwise`는 0이다.
각 `DungeonRoomGeometryPlan.InteriorWalls`의 `DungeonCellRect`는 독립적으로 Basic, Crack,
Moss 콘셉트 하나를 선택한다. 정책은 외곽 처리를 마친 뒤 장애물별 역할을 최종 덮어써
내부 결과를 외곽 component cap과 분리하고 주 역할의 strict plurality를 보장한다.
`ProceduralLevelTheme`는 Basic부터 LargeHole까지 `temple_wall_0..5` 여섯 이름과 순서를
검증하고, 누락·중복·순서 오류를 조용히 대체하지 않고 fail-fast한다.

`ProceduralLevelMaterializer`는 이 계획을 기존 `WallTilemap`에 투영하고 Collapsed 셀에만
희소 `WallUnderlayTilemap`을 만든다. 언더레이 sorting order는 `-5`로 floor보다 위,
wall의 `-4`보다 아래다. Materializer는 역할이나 방향에서 회전·반사를 파생하지 않고
Backdrop, 방 외벽, 통로벽과 내부 장애물의 모든 wall visual을 unit scale과 identity
rotation으로 그린다. 기존 sprite-center anchor translation은 유지한다. floor visual인
Collapsed 언더레이도 기존 바닥 가중치로 선택한 타일을 identity로 그린다. 이 단계는
`FloorCells`, `WallCells`, `WalkableCells`, pit, topology, door opening·예약 셀, 내부 장애물과
wall Collider를 변경하지 않는다. Backdrop과 안개에는 Basic만 사용한다. Pillar 역할과
theme 슬롯은 호환성을 위해 유지하지만 시각 정책은 내부 장애물에 Pillar를 배정하지 않는다.

`ProceduralLevelCoordinator`는 `Game.unity`와 승인된 절차 생성 특수 하네스에서 생성·정리 수명주기와
기존 전투·보상 서비스 연결과 원자적 활성화만 조정한다. 로딩 중 생성 root와 gameplay
HUD를 비활성 상태로 구성하고 Tilemap·Collider·trigger·안개·미니맵 참조 검증이 끝난
뒤 한 번에 활성화한다. fallback도 실패하면 진단 정보를 보존한 재시도 가능 오류를
표시한다. 권장 2초는 계측값이며 timeout이나 완료 Gate로 사용하지 않는다.

탐색 상태는 일반 C# `RoomExplorationState`가 `current`, `entered/visited`, `cleared`,
공개 corridor cell/segment와 revision을 소유하고, `AdjacentPreview`는 current graph
이웃에서 파생한다. room trigger는 목적 방 내부 진입 시에만 current를 변경한다.
안개 presenter는 정확한 hard cell 공개 집합과 별개로 벽 바깥 3~4타일 alpha fade를
렌더링한다. `ProceduralMinimapPolicy`는 상태를 변경하지 않고 모든 visited 방과 각 visited
방의 직접 이웃을 합쳐 표시 방을 계산한다. 실제 graph edge의 양 끝이 표시되고 최소 한쪽이
visited인 경우에만 corridor 전체 geometry를 snapshot에 포함해 preview끼리의 연결은 감춘다.

`ProceduralMinimapPresenter`는 revision 기반 snapshot을 캐시하고 방문 방 실루엣, 일반
미확인 `?`, 보스·안전 상자 의미 이미지와 corridor 위 플레이어 위치를 표시한다. 기존
serialized `Text _markerTemplate`, `Text _playerMarker`와 `ConfigureUi(..., Text, Text)` 계약은
유지하고, 의미 이미지와 원형 player dot은 해당 Text의 고정 이름 자식 `Image`로 배선한다.
플레이어 표식은 위치만 읽고 facing·입력·회전을 사용하지 않는다. `ActionBattleController.ActiveRoom`
이 non-null인 전체 수명 동안 canvas를 숨기고 null이 되는 첫 표시 frame에 최신 플레이어 위치와
같은 탐색 snapshot을 복원한다. 미니맵은 해상도에 따라 비례 확대하지 않는 434×314 canvas
unit 패널과 407×257 콘텐츠 영역을 사용하고 화면 우측·상단에서 각각 20 canvas unit 여백을
유지한다.

안개·조명·미니맵·문 presenter는 같은 plan·탐색 snapshot을 읽으며 전투·보상 상태를
복제하지 않는다. 문 표현은 열림·전투 잠금·클리어 후 해제를 색 이외의 형태로도
구분하고 Collider 상태와 같은 프레임에 갱신한다. 보스 door와 미니맵 marker도 색각에
의존하지 않는 silhouette 또는 icon을 사용한다. 최종 배선과 런타임 검증 권위는
`Assets/Scenes/Game.unity`이며 `Dev_ProceduralLevel.unity`는 보조 회귀 하네스다. 기존 Scene의
미니맵 hierarchy를 보존하는 Editor authoring helper와 빈 Dev Scene builder는 같은 이미지
계약을 멱등 적용하고 Scene 저장은 호출자가 소유한다. `Dev_Integration.unity` 복사, legacy
world 숨김 또는 튜토리얼 전환을 가정하지 않는다.

`ActionBattleController`는 런타임 생성 Room을 중복 없이 등록·해제하고, 현재 방의
조우 귀속 증원 상태기를 조정한다. 상태 순서는
`Planned → Eligible → PendingMode/PendingPlacement → Spawning → Rearming/Exhausted`이며
취소는 `Cancelled`로 끝난다. 액션 복귀, 적 사망, 플레이어 cell 변경에서 즉시 배치를
재평가하고 pending 동안만 기본 0.25초 주기로 재평가한다. Update에서 Find·LINQ·반복
GetComponent를 사용하지 않고 캐시와 버퍼를 재사용한다. 상태기는 초기 파동에서 계산한
생존 임계값을 조우 동안 보존하고 `Planned`와 `Rearming`의 사망 이벤트에 동일하게 적용한다.

새 파동은 prefab·`EnemyData`·`ActionList`·collider·중복을 전체 사전 검증하고 모든
객체를 생성·초기화한 뒤 `RoomBattleTracker`와 `BattleContext`에 원자적으로 일괄 등록한다.
하나라도 실패하면 객체와 두 등록소 변경을 모두 rollback하고 예약을 소비하지 않는다.
복구 불가능한 콘텐츠 오류는 조우를 취소해 진단 오류 경로로 전달한다.

`BattleContext`와 `RoomBattleTracker`는 실제 생존 적과 미소환 예약 수를 포함한 동일한
완료 snapshot을 조회한다. 플레이어 사망 우선은 유지하며 두 값이 모두 0일 때만 승리,
문 해제와 보상을 허용한다. Room은 수명주기·문·파동 순서를 조정하고 조우 band,
예산·적 구성·보상 규칙을 직접 결정하지 않는다. 플레이어 사망·런 종료·조우 취소·전투
Scene 종료·비정상 이탈·controller teardown은 예약을 폐기하며 새 조우가 승계하지 않는다.

`RewardFlowController`는 일반 전투 보상과 안전 상자 보상 모두의 completion token을
정상 종료 경로에서 정확히 한 번만 완료한다. 안전 상자는 기존 보스급 테이블을 재사용하고,
기술 실패는 token을 완료하지 않으며 재시도를 허용한다. 보스는 기존 고급 보상 완료
후에만 출구 활성화 신호를 낸다.

절차적 Scene에서도 `PlayerState`, `EnemyState`, `BattleContext`, 상태 이상과 전투 결과는
기존 공유 런타임이 단일 권위다. Scene 전용 bridge는 이를 복제하지 않는다. 특수 하네스용
builder는 현재 `Game.unity`의 액션 HUD 체력·탄약·재장전 UI, 화염방사기 투사체 sprite,
플레이어 sprite·animation, 최신 카드 모드 UI 및 GameOver 흐름을 누락 없이 대조해 연결한다.

## 37. 실제 Game 절차 전투 승격 구조

실제 플레이 진입 흐름은 `MainMenu.unity → Tutorial.unity → Game.unity`다. 튜토리얼을
이미 완료한 런은 `MainMenu.unity`에서 `Game.unity`로 바로 진입할 수 있다.
`Dev_ProceduralLevel.unity`를 포함한 `Development/` Scene은 개발자 테스트 전용이며 실제
게임 진행 Scene을 대체하지 않는다.

`Assets/ScriptableObjects/Combat/NormalEnemyEncounterCatalog.asset`은 `Game.unity`와
`Dev_ProceduralLevel.unity`가 공유하는 일반 조우 콘텐츠 자산이다. 이 catalog는
Early/Mid/Late pool membership과 일반 적·Boss prefab 연결만 소유한다. 안정적인 적 ID와
고정형·이동형 분류는 각 `EnemyData`, 투사체 공격 가능 여부는 각 `ActionList`가 소유한다.
`NormalEnemyEncounterSettings`는 기존 5×3 예산, 파동, 배치와 indicator 수치의 조정 가능한
단일 원천을 계속 담당한다. `ProceduralLevelCoordinator`는 catalog와 settings를 검증한 뒤
runtime profile·prefab map을 파생하며 누락·중복·잘못된 연결은 임의 대체 없이 fail-closed한다.

`ProceduralCombatPromotionSceneSetup`은 `Game.unity` 전용 멱등 delta patcher다. 기존 전투,
무기, HUD, 미니맵, 보상, Pause와 GameOver 시스템을 재생성하지 않고 settings/catalog를
연결하며, `ActionHUD` 아래에서 비활성 `M3CardBattlePanel` 바로 앞에
`OffscreenEnemyIndicators`를 추가한다. 기존 Camera에 `AudioListener`가 없을 때만 하나를
추가하고 모든 indicator `Image`의 raycast를 끈다.

공식 authoring 진입점 `Build Dev And Promote Procedural Combat`은 기존 또는 메모리상의
3/3/4+Boss catalog 후보와 공유 settings로 Game patch plan을 먼저 검증한다. 이 검증이
통과한 경우에만 Dev Scene과 catalog를 생성·저장하고 Game delta를 적용한다. Dev만 먼저
저장하는 독립 메뉴 경로는 제공하지 않는다.

현재 층 완료는 Boss 보상 완료 뒤 `FloorPortal` 활성화, 플레이어 진입,
`RunProgress.TryCompleteCurrentFloor()`의 pending 완료·carry·층 증가 원자적 커밋,
`Game.unity` 단일 reload, 다음 플레이 가능 층 commit 순서다. 다음 층 commit이 이전 층
활성 시간·등급·점수를 확정하고 새 층 clock을 시작한다. `GameClear` 없이 사망 전까지 반복하며
공유 체력·덱·런 진행 소유권을 바꾸지 않는다.

Tutorial은 `RunProgress`의 0층으로 시작한다. Tutorial의 `EndlessRunFlowController`는 0층을 포털 transaction에 필요한 플레이 가능 층으로 커밋하지만 active-time tick을 호출하지 않으며, `RunProgress`도 0층 처치와 완료 층 기록을 제외한다. 0층 적 수치 조회는 1층 배율로 clamp하고, Tutorial 포털 완료는 0→1 전환으로 Game 첫 절차 층에 진입한다.

`FloorTransitionPresenter`는 포털 진입 시 unscaled 전환 시작 시각을 보존하고 fade-in 직후 Scene reload를 실행한다. 절차적 생성은 남은 최소 표시 시간과 병행하며, `ProceduralLevelCoordinator`의 생성 성공 통지와 Inspector의 `_minimumTravelSeconds`가 모두 충족된 뒤에만 오버레이를 fade-out한다. 전환 중 `ProceduralLevelLoadingPresenter`의 일반 생성 문구는 렌더링하지 않되 생성 오류는 숨기지 않는다.

## 38. 카드 제거 보상 소유권과 원자성

- `PermanentDeckRemovalPolicy`는 안정 인덱스, 예상 `CardData` 참조, 기본 공격 슬롯 최소 1장을 순수 C#으로 검증한다. 이 런타임 불변조건의 결과로 영구 덱은 비어 있을 수 없지만, 그 외의 총 덱 장수 하한은 두지 않는다. 실제 제거 거부는 단일 기본 공격 슬롯의 `LastBasicAttackSlot`과 기본 공격 슬롯이 없는 손상 덱의 `NoBasicAttackSlot`이 담당한다. `WouldEmptyDeck`은 enum과 UI 메시지 호환을 위해 남긴 예약 결과로 현재 producer가 없다. 시작 프로필의 기본 공격 슬롯 최소 4장 검증은 `CardDeckProfileData`에만 적용한다.
- `CardRemovalOfferPolicy`는 보상 출처와 제거 적격 여부를 입력받아 일반 15%, 보스 100%, 안전 상자 50%를 한 번 판정하고 제거 후보를 최대 1개 예약한다. 총기 보장 슬롯은 별도 예약이다.
- `RewardFlowController`는 최초 후보 목록, 안정 인덱스, 활성 보상 토큰을 단일 컨텍스트로 소유한다. `CardRemovalPanelPresenter`는 표시와 입력 전달만 담당하며 `PlayerDeck`을 직접 변경하지 않는다.
- `RunProgress`의 보상 transaction gate가 제거와 완료를 하나의 원자적 command로 처리한다. 취소·기술 실패·stale 입력은 변경 없이 같은 후보를 복원하고, 중복 입력·콜백은 exactly-once guard로 거절한다.
- `BasicAttackCardCatalog`의 공식 매핑은 sniper/rifle/flamethrower/shotgun/grenade_launcher/handgun 6종이다. `weapon.pistol`과 `card.basic_attack.pistol`은 폐기하며, null/blank weapon ID만 `weapon.sniper`로 복구한다.

## 39. 무한 런 소유권

- `Game.unity`의 얇은 flow adapter가 `EndlessRunBalanceSettings`를 검증해 새 런 동안 고정된 불변 balance snapshot을 `RunProgress`에 설치하고 활성 clock tick만 위임한다. 누락·오류 설정은 적 생성과 피해 계산 전에 fail-closed한다.
- `RunProgress`는 generation·현재 층·pending 완료·층별 처치 통계·완료 층 원점수와 배율 적용 결과·사망 결과의 단일 권위다. UI와 PlayerPrefs adapter는 스냅샷을 소비할 뿐 원장을 직접 변경하지 않는다.
- `ProceduralLevelCoordinator`는 다음 플레이 가능 층 commit, `FloorPortal`은 층 완료 transaction, `RoomBattleTracker`는 `EnemyState` 참조 기반 분류 처치, `GameOverFlowController`는 사망 결과 봉인, `PauseMenuController`는 무점수 포기만 발행한다.
- 적 최대 HP, 액션·보스·카드 직접 피해와 카드 intent는 공통 `EndlessEnemyScalingPolicy`를 사용한다. 상태 피해는 이 정책을 사용하지 않는다.
- 로컬 최고 총점과 최고 도달 층은 독립 값이지만 하나의 versioned PlayerPrefs payload로 저장하며 Set/Save 뒤 즉시 read-back 일치까지를 저장 성공으로 본다. `ResetRun`은 이 payload를 지우지 않는다.
- 점수 계산기는 층 클리어·처치·고정 시간 등급 원점수와 선형 층 배율을 분리해 계산하고, 배율을 마지막에 한 번 적용한 최근접 정수 결과를 불변 층 기록으로 반환한다. 전역 부가 점수 cap은 두지 않는다.

## 40. 변경 이력

| 버전 | 날짜 | 변경 내용 | 작성자 |
|---|---|---|---|
| 2.2.0 | 2026-08-09 20:37 KST | Tutorial 0층 원장 경계와 최소 시간·생성 완료 이중 Gate 기반 전환 Presenter 소유권 반영 | 이서영 |
| 2.1.0 | 2026-08-09 18:56 KST | 층별 처치 원장, 원점수와 최종 배율 결과의 불변 기록 및 전역 부가 점수 cap 제거 소유권 반영 | 이서영 |
| 2.0.0 | 2026-08-09 01:46 KST | 무한 런 composition root, 런 원장·층 transaction·공통 배율·사망 봉인·단일 최고 기록 payload 소유권 반영 | 이서영 |
| 1.9.1 | 2026-08-09 00:50 KST | 보스 카드 패턴·봉인 구조와 최신 카드 피해·화상 계산 구조 변경 이력의 병합 정합 | 이서영 |
| 1.9.0 | 2026-08-08 16:10 KST | 카드 패턴 공통 2~5·일반 2~4 schema, `ModeSeal` transaction·정리 소유권, 보스 수동 복귀 초기화와 HUD·액션 데이터 격리 계약 추가 | 이서영 |
| 1.9.0 | 2026-08-08 19:30 KST | `FinalDamageMultiplier`와 공용 직접 피해 계산 소유권, 단계별 내림·호환 규칙, 화상 중첩당 3 피해와 효과 기반 설명 책임 동기화 | 이서영 |
| 1.8.1 | 2026-08-08 14:14 KST | 미니맵 presentation 구조와 Temple 내부 장애물 콘셉트·전체 벽 identity 구조의 병합 정합 | 이서영 |
| 1.8.0 | 2026-08-08 12:41 KST | 내부 장애물별 Basic·Crack·Moss 콘셉트 소유권, 전체 벽 identity 투영과 North Collapsed·South LargeHole 적격성 반영 | 이서영 |
| 1.8.0 | 2026-08-08 07:50 KST | 카드 제거·Temple 최신 구조 위에 visited 1-hop 미니맵 정책, preview edge privacy, frozen Text와 자식 의미 Image, `ActiveRoom` 가시성 및 Game 최종 authoring 경계 통합 | 이서영 |
| 1.7.3 | 2026-08-08 03:12 KST | 카드 제거 원자성·6종 Catalog와 Temple 벽 basis·underlay 구조 계약의 병합 정합 | 이서영 |
| 1.7.2 | 2026-08-07 18:36 KST | `WouldEmptyDeck`을 producer 없는 호환용 예약 결과로 정정하고 실제 제거 거부 소유권을 `LastBasicAttackSlot`·`NoBasicAttackSlot`으로 명시 | 이서영 |
| 1.7.1 | 2026-08-07 14:45 KST | 런타임 기본 공격 슬롯 최소 1장의 빈 덱 금지 귀결과 `WouldEmptyDeck` 방어 검증의 소유권 경계 명확화 | 이서영 |
| 1.7.0 | 2026-08-07 05:17 KST | 카드 제거 정책·offer·UI·transaction 소유권, 안정 인덱스와 exactly-once 경계, 공식 6종 Catalog 계약 반영 | 이서영 |
| 1.7.2 | 2026-08-07 17:33 KST | 벽면 opening·인접 벽 무늬 동일 basis와 floor underlay world-aligned 계약 분리 | 이서영 |
| 1.7.1 | 2026-08-07 15:39 KST | 방향성 Collapsed wall·underlay 동일 transform과 벽 진행 무늬 연속성 계약 반영 | 이서영 |
| 1.7.0 | 2026-08-07 06:42 KST | 결정론적 `ProceduralWallVisualPolicy`, 벽 역할 fail-fast 검증과 `WallUnderlayTilemap` 투영·geometry 불변 소유권 추가 | 이서영 |
| 1.6.0 | 2026-08-07 02:25 KST | `Game.unity` 단일 최종 권위, 작업별 Game 복제 Scene, 특수 하네스 예외와 기존 Dev Scene 역사·현재 취급 정립 | 이서영 |
| 1.5.1 | 2026-08-06 23:38 KST | Game 선행 preflight 뒤 Dev·catalog·Game을 적용하는 단일 authoring 진입점과 최초 catalog bootstrap 원자성 보강 | 이서영 |
| 1.5.0 | 2026-08-06 22:45 KST | 실제 MainMenu·Tutorial·Game 흐름, 공유 일반 조우 catalog 소유권, Game 멱등 delta patch와 다음 층 reload 계약 동기화 | 이서영 |
| 1.4.1 | 2026-08-06 KST | 조우 귀속 상태기의 고정 생존 임계값 보존과 `Planned`·`Rearming` 공통 적용 책임 명시 | 이서영 |
| 1.4.0 | 2026-08-06 KST | 중앙 조우 설정·절대 조건과 유형 공정성 정책, 역할 프로필·독립 Seed, 원자 안전 배치·16 Seed fallback, 증원 상태기·공유 완료 Gate와 action 전용 꺾쇠 소유권 동기화 | 이서영 |
| 0.1.0 | 2026-07-22 | 초기 뼈대 작성 | 이서영 |
| 0.1.1 | 2026-07-23 | 문서 정보 및 변경 이력 형식 추가 | 이서영 |
| 0.2.0 | 2026-07-24 | 공격자 피해 배율과 방어도·보호막의 공유 Block 계약 명시 | Codex |
| 0.3.0 | 2026-07-27 | 카드 전용 View, 적 행동 Presentation Sequence, 자동 카드 설명과 전투·상태 UI Presenter 책임 추가 | 이서영 |
| 0.4.0 | 2026-07-27 20:15 KST | WeaponInventory 권위, 무기별 기본 공격 세션 치환, 화상·복합 효과, 0 피해 공격 시도와 피해 원인·Block 정책 계약 추가 | 이서영 |
| 0.5.0 | 2026-07-28 16:36 KST | `EnemyState`의 런타임 `EnemyId`와 콘텐츠 `DefinitionId` 소유권 및 View catalog 매핑 기준 분리 | 이서영 |
| 0.6.0 | 2026-07-31 14:50 KST | 화상 중첩·부분 진행 보존, 둔화 누적·투사체 스냅샷을 카드 상세 명세와 동기화하고 구체 런타임 이관은 구현 계획으로 유보 | 이서영 |
| 0.7.0 | 2026-07-31 17:38 KST | 공통 카드 실행·원자적 드로우 정산, 세션 반응, Block 연산, 투사체 스냅샷과 `Dev_CardGame` 버퍼 소유권 구현 구조 반영 | 이서영 |
| 0.7.1 | 2026-07-31 19:01 KST | 카드 효과 해결 중 덱 정산 예약과 재진입 공개 변이 거절 경계를 명시 | 이서영 |
| 0.7.2 | 2026-07-31 20:07 KST | 상태 런타임 필드의 구현 완료 의미와 둔화·화상 소유권을 현재 코드에 맞게 확정 | 이서영 |
| 0.7.3 | 2026-07-31 20:58 KST | 적 턴 Presentation Coordinator의 운영 clock과 테스트 주입 오버로드 경계를 명시 | 이서영 |
| 0.8.0 | 2026-07-31 22:56 KST | 최신 `main` 기반 `Dev_Integration` 카드 HUD·3슬롯 승격 완료와 `Dev_ActionEnemy` 단독 4슬롯 예외 경계 반영 | 이서영 |
| 0.9.0 | 2026-08-01 KST | CardDeckProfileData 권위와 방밀·화상 14장 프로필·4슬롯 통합 경계 반영 | 이서영 |
| 0.9.1 | 2026-08-01 16:07 KST | 더미·보상 UI 계약, 95%·5% 보상 생성, Dev_CardGame 전용 아키타입 선택과 실제 보상 중심 Dev_Integration 경계를 동기화 | 이서영 |
| 1.0.0 | 2026-08-02 12:35 KST | 카드 전용 패턴·커서, Block registry, 적 행동 transaction/event buffer, forecast와 11종 콘텐츠 Builder 소유권 확정 | 이서영 |
| 1.1.0 | 2026-08-04 KST | 절차적 1층 topology·geometry 단일 권위, Tilemap·물리 materializer, 탐색 snapshot과 빈 전용 Scene 소유권 확정 | 이서영 |
| 1.2.0 | 2026-08-04 KST | 복합 cell footprint·다중 문 identity·거리 분위수, 결정론적 fallback, 원자적 로딩과 안개·미니맵·HUD 소유권 확장 | 이서영 |
| 1.3.0 | 2026-08-05 KST | Seed·cell 기반 바닥 타일 가중 선택과 고정 크기 미니맵 레이아웃 소유권 추가 | 이서영 |
