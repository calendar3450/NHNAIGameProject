# GAME_STATE_FLOW.md

## 0. 문서 정보

| 항목 | 내용 |
|---|---|
| 문서 상태 | 초안 |
| 버전 | 1.4.0 |
| 최종 수정 시간 | 2026-08-09 01:46 KST |
| 관련 문서 | `COMBAT_RULES.md`, `TECH_ARCHITECTURE.md`, `MVP_CARD_SPECIFICATION.md`, `TEST_PLAN.md`, `CARD_MODE_DEMO_UI_FLOW_SPEC.md` |
| 담당자 | 이서영 |
| 필수 공유 대상 | 민정기 (액션 투사체 Slow, 보스 행동·탄막 불변, 복귀·완료 상태 전환) |

---

## 1. 문서 목적

이 문서는 게임 전체와 전투 내부에서 발생하는 상태를 정의하고, 각 상태가 어떤 조건에서 다른 상태로 전환되는지를 명세한다.

이 문서는 다음 질문에 답하는 것을 목적으로 한다.

- 현재 게임은 어떤 상태인가?
- 해당 상태에서 플레이어는 어떤 입력을 사용할 수 있는가?
- 어떤 조건이 충족되면 다음 상태로 이동하는가?
- 상태 전환 중 어떤 데이터와 오브젝트가 유지되거나 비활성화되는가?
- 카드 모드와 액션 모드는 어떤 방식으로 진입하고 종료되는가?

구체적인 피해 계산, 카드 비용, 적 행동 규칙은 `COMBAT_RULES.md`에서 정의한다.  
상태 머신의 클래스 구조와 구현 책임은 `TECH_ARCHITECTURE.md`에서 정의한다.

---

## 2. 상태 설계 원칙

### 2.1 단일 전투 상태 공유

카드 모드와 액션 모드는 서로 다른 전투가 아니다.

두 모드는 동일한 전투 컨텍스트를 공유하며, 다음 값은 모드 전환 시 유지되어야 한다.

- 플레이어 현재 체력과 최대 체력
- 적 현재 체력과 최대 체력
- 플레이어와 적의 상태 이상
- 카드 덱의 전투 중 영구 상태와 소멸 상태
- 현재 에너지
- `WeaponInventory.EquippedWeaponId`와 총기 전투 상태
- 현재 카드 세션이 보존하는 장착 무기 ID 스냅샷
- 현재 전투에 참여 중인 적 목록
- 카드 모드 진입 후 경과 턴 수
- 액션 모드 진입 후 경과 시간
- 현재 방과 런 진행 상태

### 2.2 상태 전환 중 입력 잠금

모드 전환, 전투 시작, 전투 종료, 보상 적용처럼 상태가 변경되는 동안에는 중복 입력을 차단해야 한다.

전환 상태에서는 기본적으로 다음 입력을 비활성화한다.

- 카드 선택 및 사용
- 턴 종료
- 카드 모드 진입 대상 선택
- 이동
- 조준
- 사격
- 대시
- 모드 전환 재요청

### 2.3 전환 조건 중앙 관리

상태 전환 가능 여부는 UI가 직접 판단하지 않는다.

UI는 전환 요청만 전달하고, 실제 가능 여부는 전투 상태를 관리하는 시스템에서 판정한다.

### 2.4 상태 진입과 종료 처리 분리

각 상태는 최소한 다음 단계를 가진다.

```text
Enter
→ Update 또는 Active
→ Exit
```

- `Enter`: 입력, UI, 카메라, 오브젝트 활성 상태 설정
- `Active`: 해당 상태의 실제 게임 진행
- `Exit`: 이벤트 구독, 임시 효과, 입력 상태 정리

---

## 3. 전체 상태 계층

```text
GameState
├── Boot
├── MainMenu
├── Tutorial
├── Run
│   ├── RunInitializing
│   ├── RoomEntering
│   ├── RoomExploration
│   ├── EncounterPreparing
│   ├── Battle
│   │   ├── BattleInitializing
│   │   ├── ActionMode
│   │   ├── CardTargetSelection
│   │   ├── ModeTransitionToCard
│   │   ├── CardMode
│   │   ├── ModeTransitionToAction
│   │   ├── BattleResolving
│   │   └── BattleEnded
│   ├── Reward
│   │   ├── RewardGenerating
│   │   ├── RewardSelection
│   │   ├── RewardApplying
│   │   ├── RewardCompleted
│   │   ├── BossRewardGenerating
│   │   └── BossRewardSelection
│   ├── RoomCompleted
│   ├── FloorCompleted
│   └── FloorTransition
├── Pause
└── GameOver
```

---

## 4. 최상위 게임 흐름

```text
Boot
→ MainMenu
→ Tutorial
→ RunInitializing
→ RoomEntering
→ RoomExploration 또는 BattleInitializing
→ Battle
→ Reward
→ RoomCompleted
→ 다음 방 또는 보스
→ FloorCompleted
→ FloorPortal
→ RunProgress.TryCompleteCurrentFloor() 정확히 1회
→ Game Scene 단일 reload
→ 다음 절차 층의 RunInitializing
```

플레이어가 사망하면 현재 전투 모드와 관계없이 다음 흐름으로 이동한다.

```text
AnyBattleState
→ BattleResolving
→ GameOver
```

현재 실제 Scene 흐름은 다음과 같다. 튜토리얼 완료 이력이 있으면 `Tutorial`만 건너뛴다.

```text
MainMenu
→ Tutorial
→ RunInitializing
→ Game의 절차적 방 탐색·전투·보상
→ 보스 전투와 보상
→ FloorPortal
→ 다음 Game 절차 층
```

---

## 5. Boot 상태

### 5.1 진입 조건

- 게임 실행
- Scene 로드 완료

### 5.2 처리 내용

- 전역 시스템 초기화
- 데이터 검증 및 로딩
- 입력 시스템 초기화
- 오디오 시스템 초기화
- 필수 설정과 참조 검증
- 지원 플랫폼 확인
- 초기 Scene 준비

### 5.3 종료 조건

초기화가 정상적으로 완료되면 `MainMenu`로 이동한다.

```text
Boot
→ 초기화 완료
→ MainMenu
```

초기화에 실패하면 사용자에게 오류를 표시하고 게임 진행을 차단한다.

---

## 6. MainMenu 상태

### 6.1 활성 입력

- 게임 시작
- 설정
- 게임 종료

### 6.2 비활성 시스템

- 전투 입력
- 카드 입력
- 적 AI
- 탄환 업데이트
- 보상 입력

### 6.3 상태 전환

```text
MainMenu
→ 게임 시작
→ 첫 실행이면 Tutorial, 완료 이력이 있으면 RunInitializing
```

MVP에서는 저장 및 이어하기를 지원하지 않는다.

---

## 7. RunInitializing 상태

### 7.1 처리 내용

- 플레이어 초기 상태 생성
- 시작 체력 설정
- 시작 덱 생성
- `WeaponInventory` 생성과 표준 무기 등록
- 저격총(`weapon.sniper`)을 시작 총기로 지급·장착
- 현재 층 초기화
- 방 진행 상태 초기화
- 전투 통계 초기화
- 런 전용 보상 풀 준비

### 7.2 종료 조건

초기화가 끝나면 첫 번째 방으로 이동한다.

```text
RunInitializing
→ RoomEntering
```

---

## 8. RoomEntering 상태

### 8.1 처리 내용

- 플레이어 위치 설정
- 방 구조와 적 배치
- 방 타입 확인
- 출구와 전투 트리거 설정
- 카메라 위치 설정
- 기존 방의 임시 오브젝트 정리

### 8.2 상태 전환

적이 즉시 등장하는 MVP 전투 방:

```text
RoomEntering
→ BattleInitializing
```

탐색이 존재하는 방:

```text
RoomEntering
→ RoomExploration
```

---

## 9. RoomExploration 상태

### 9.1 기본 조작

방 탐색 중 기본 조작은 액션 방식으로 처리한다.

- 이동
- 마우스 조준
- 사격
- 대시
- 방 이동
- 상호작용

### 9.2 카드 모드 진입 가능 여부

전투 중이며 카드 모드 진입 조건을 만족하면, 플레이어는 주변 적 중 한 명을 선택해 카드 모드에 진입할 수 있다.

### 9.3 상태 전환

적과 전투가 시작되면:

```text
RoomExploration
→ EncounterPreparing
→ BattleInitializing
```

모든 전투와 보상이 끝난 후 출구를 사용하면:

```text
RoomExploration
→ RoomCompleted
```

---

## 10. EncounterPreparing 상태

### 10.1 처리 내용

- 그래프 거리 band와 `WalkableCells.Count`로 전체 예산·파동·적 구성을 확정
- 모든 합법적 출입구 진입 영역의 합집합과 정적 위험을 제외해 초기 파동 전체의 원자 배치 가능성 검증
- 실제 플레이어 위치와 현재 동적 점유를 반영해 초기 파동 전체 재검증
- 검증 성공 뒤에만 방 출구 잠금과 적 전투 상태 활성화
- 초기 파동 생성·초기화·공유 등록을 모두 성공시킨 뒤 플레이어와 적 목록 확정
- 전투 시작 연출
- 전투 중 사용될 공유 상태 준비

일반 후보 검증에 실패하면 적 생성·출구 잠금·`BattleContext` 시작 없이 기존 제한
후보 재시도와 재인증된 16개 안전 Seed fallback으로 이동한다. fallback도 실패하면
예산·거리·안전을 완화하지 않고 조우를 취소하며 진단 가능한 재시도 오류를 표시한다.

### 10.2 종료 조건

```text
EncounterPreparing
→ BattleInitializing
```

초기 파동의 일부 생성·등록 실패는 전체 batch를 rollback하고 이 상태를 종료하지 않는다.

---

## 11. BattleInitializing 상태

### 11.1 처리 내용

- `BattleContext` 생성 또는 초기화
- 플레이어 런타임 상태 연결
- 원자 등록이 완료된 초기 적과 계획·예약 증원 snapshot 연결
- 덱과 버린 카드 덱 준비
- 시작 손패 준비
- 에너지 초기화
- 적 행동 및 행동 패턴 준비
- 카드 모드 진입 쿨다운 상태 초기화
- 액션 모드 진입 시간 초기화
- 전투 UI와 HUD 초기화

`BattleContext`는 EncounterPreparing의 원자 배치·등록이 성공한 뒤에만 시작한다.

### 11.2 전투 시작 모드

전투는 기본적으로 액션 모드에서 시작한다.

```text
BattleInitializing
→ ActionMode
```

플레이어는 액션 전투 도중 일정 반경 내 적을 선택해 카드 모드로 진입한다.

---

## 12. ActionMode 상태

## 12.1 상태 개요

액션 모드는 실시간 탑다운 슈팅 상태이다.

플레이어는 직접 이동하고, 적을 조준하고, 총을 발사하며, 탄막과 공격을 대시로 회피한다.

## 12.2 활성 입력

- 이동
- 조준
- 사격
- 대시
- 카드 모드 진입 요청
- 일시정지

## 12.3 활성 시스템

- 플레이어 이동
- 총기 발사
- 탄환 이동과 충돌
- 적 이동과 행동
- 적 탄막
- 실시간 상태 이상
- 피격 및 피해 처리
- 사망 판정
- 액션 모드 경과 시간 측정

## 12.4 액션 모드 경과 시간

액션 모드에 진입하면 경과 시간을 측정한다.

카드 모드로 전환된 이후 다시 액션 모드로 돌아온 경우에도 새로운 액션 모드 진입 시점부터 시간을 측정한다.

카드 모드 진입 가능 여부에는 다음 조건이 적용된다.

```text
액션 모드 진입 후 20초 미만
→ 카드 모드 전환 불가

액션 모드 진입 후 20초 이상
→ 카드 모드 전환 요청 가능

다음 카드 모드 진입 1회 면제 보유
→ 20초 미만이어도 카드 모드 전환 요청 가능
```

20초는 자동 전환 시간이 아니다.

20초가 지나거나 면제를 보유해도 액션 모드는 계속 유지되며, 플레이어가 직접 카드 모드 진입을 요청해야 한다.

면제는 각 방의 전투가 처음 시작될 때 부여한다. 카드 모드에서 선택 적을 처치하고 다른 생존 적 또는 미소환 예약이 있으면 액션 모드 자동 복귀 시 다시 부여한다. 공유 완료 Gate로 Victory가 결정되면 부여하지 않는다.

## 12.5 카드 모드 진입 요청

플레이어는 자신의 위치를 기준으로 일정 반경 내에 존재하는 적 중 한 명을 선택하여 카드 모드 진입을 요청한다.

진입 흐름:

```text
ActionMode
→ 카드 모드 진입 요청
→ 액션 모드 경과 시간 또는 다음 1회 면제 확인
→ 주변 대상 탐색
→ CardTargetSelection
```

### 진입 실패 조건

다음 조건에서는 카드 모드로 진입할 수 없다.

- 액션 모드 진입 후 20초가 지나지 않았고 다음 1회 면제도 없음
- 일정 반경 내 선택 가능한 적이 없음
- 플레이어가 사망 상태임
- 전투 종료 처리 중임
- 모드 전환 중임
- 일시정지 상태임

## 12.6 종료 조건

카드 모드 진입:

```text
ActionMode
→ CardTargetSelection
→ ModeTransitionToCard
```

실제 생존 적과 미소환 예약이 모두 없음:

```text
ActionMode
→ BattleResolving
```

플레이어 사망:

```text
ActionMode
→ BattleResolving
→ GameOver
```

---

## 13. CardTargetSelection 상태

## 13.1 상태 개요

카드 모드로 진입할 대상 적을 선택하는 상태이다.

대상 선택 중에는 불릿 타임이 적용되어 액션 전투의 시간이 느려진다.

## 13.2 진입 조건

- 액션 모드 진입 후 20초 이상 경과 또는 다음 1회 면제 보유
- 플레이어가 카드 모드 진입을 요청
- 일정 반경 내 선택 가능한 적이 한 명 이상 존재

## 13.3 불릿 타임

대상 선택 상태에 진입하면 다음 시스템의 시간 배율을 감소시킨다.

- 적 이동
- 적 탄환
- 적 공격 애니메이션
- 플레이어 탄환
- 기타 실시간 전투 오브젝트

플레이어 UI 조작과 대상 선택 커서는 정상 속도로 동작해야 한다.

불릿 타임의 정확한 시간 배율은 추후 수치 문서에서 정의한다.

## 13.4 대상 선택 규칙

- 플레이어 위치를 기준으로 일정 반경 내 적만 선택 가능
- 사망한 적은 선택 불가
- 타깃 불가능 상태의 적은 선택 불가
- 선택 가능한 적은 시각적으로 강조
- 플레이어는 한 명의 적을 선택
- 선택을 취소하면 액션 모드로 복귀

## 13.5 상태 전환

적 선택 성공:

```text
CardTargetSelection
→ ModeTransitionToCard
→ CardMode 진입 성공
→ 다음 1회 면제 소비
```

선택 취소:

```text
CardTargetSelection
→ ActionMode
```

대상 선택 취소 또는 카드 세션 시작 실패로 `CardMode` 진입이 완료되지 않으면 보유한 면제를 소비하지 않는다.

선택 중 대상이 사망하거나 유효 범위를 벗어남:

```text
CardTargetSelection
→ 대상 목록 재평가
→ 선택 가능 대상 없음
→ ActionMode
```

---

## 14. ModeTransitionToCard 상태

## 14.1 처리 내용

- 대상 적 확정
- 중복 전환 요청 차단
- 액션 입력 비활성화
- 카드 입력 비활성화
- 불릿 타임 종료 또는 전환 연출용 시간 제어
- 전투 카메라 전환
- 카드 UI 활성화 준비
- 선택 대상 중심으로 카드 전투 정보 구성
- 카드 모드 턴 카운터 초기화
- 액션 모드 경과 시간 측정 종료
- 전환 사운드 및 시각 효과 실행

## 14.2 공유 상태

다음 값은 변경하지 않는다.

- 플레이어 체력, Block과 남은 수명·부분 진행
- 적 체력
- 상태 이상
- 전투에 참여 중인 적 목록
- 총기와 장비 상태
- 현재 런 상태

## 14.3 종료 조건

전환 연출과 UI 준비가 완료되면 카드 모드로 이동한다.

```text
ModeTransitionToCard
→ CardMode
```

---

## 15. CardMode 상태

## 15.1 상태 개요

카드 모드는 선택한 적을 주요 대상으로 진행하는 턴제 전투 상태이다.

카드 모드 진입 시점부터 카드 모드 경과 턴 수를 계산한다.

액션 모드 전환 버튼은 카드 모드 진입 후 3턴이 지나야 활성화된다.

## 15.2 카드 모드 진입 처리

- 선택 대상 적을 주요 타깃으로 설정
- 현재 방과 월드 전투 오브젝트의 위치는 유지하고 액션 시뮬레이션을 정지
- 현재 방을 어둡게 처리하고 기존 캐릭터 Sprite를 재사용한 카드 전용 플레이어·적 View 활성화
- 카드 UI와 플레이용 HUD 활성화, Debug HUD는 기본 비활성
- 액션 HUD 축소 또는 비활성화
- 실시간 액션 입력 비활성화
- 액션 전투 오브젝트 정지 또는 비활성화
- 카드 모드 턴 카운터를 0으로 초기화
- 이전 카드 세션의 손패·드로우 더미·버린 카드 더미 정리
- `WeaponInventory.EquippedWeaponId`를 현재 세션용으로 한 번 스냅샷
- 소멸 카드를 제외한 영구 전투 덱의 `card.slot.basic_attack` 수가 런타임 최소 1장인지 검증
- 현재 영구 덱에 남은 기본 공격 슬롯만 스냅샷 무기의 구체 공격 카드로 치환하고 원본 영구 덱은 유지
- 구체화된 전체 세션 덱과 카드 매핑 검증
- 검증된 세션 덱 셔플
- 기본 손패 새로 드로우
- 에너지를 카드 모드 시작값으로 초기화
- 적 의도 표시

위 세션 생성은 원자적이다. `EquippedWeaponId`가 `null` 또는 빈 값이면
오류를 기록하고 Inventory를 저격총(`weapon.sniper`) 장착 상태로 복구한 뒤 저격총 카드로
진행한다. 저격총이 등록되지 않았거나 저격총 카드 매핑이 유효하지 않으면
복구를 포함한 상태 변경을 남기지 않고 카드 모드 진입을 실패시킨다.
그 밖의 미등록·중복 무기 ID, 슬롯 수 오류와 매핑 누락도 fallback 없이
실패시키며, 부분 덱·손패·에너지·턴 상태를 남기지 않고 액션 모드로
복귀한다.

현재 세션은 진입 시 장착 무기 스냅샷을 끝까지 유지한다. 세션 도중
Inventory의 장착 ID가 변경되어도 현재 카드와 덱을 다시 치환하지 않고,
다음 카드 모드 진입부터 새 장착 ID를 반영한다.

## 15.3 카드 턴 흐름

```text
CardTurnStart
→ 턴 시작 효과
→ 에너지 회복
→ 카드 드로우
→ 적 의도 표시
→ PlayerCardPhase
```

플레이어 행동:

```text
PlayerCardPhase
├── 카드 사용
├── 대상 선택
├── 카드 효과 처리
├── 턴 종료
└── 액션 모드 전환 요청
```

턴 종료 시:

```text
TurnEndRequested
→ 사용하지 않은 손패 처리
→ EnemyActionPhase.Windup
→ 현재 의도 0.2~0.35초 강조 후 숨김
→ impact에서 적 행동 타격과 반응 효과를 순서대로 해결
→ 같은 적 행동 종료 화상 틱·상태 감소·사망·완료 턴을 1회 해결
→ EnemyActionPhase.ResolvedAndPresenting
→ 타격별 방어도·체력·상태 결과를 총 1초 안에 순차 표시
→ EnemyActionPhase.PresentationCompleted
├── 비terminal: Block 단위 처리 후 다음 CardTurnStart
└── terminal: BattleResolving
```

`EnemyActionPhase`는 새로운 최상위 전투 상태가 아니라 `CardMode` 내부 phase다.

```text
EnemyActionPhase
├── Windup
├── ResolvedAndPresenting
└── PresentationCompleted
```

- `Windup` 진입부터 카드 사용, 턴 종료, 더미 모달 열기, 모드 전환 요청을 차단한다.
- impact에서 행동 타격을 해결한 뒤 화염 방패 같은 타격 반응을 먼저 해결하고, 같은 적 행동 종료 화상 틱과 상태 감소를 처리한 다음 승패를 확정한다. 치명타와 반응이 겹쳐 양측이 모두 사망하면 패배다.
- 위 행동·반응·턴 종료 효과·사망·완료 턴을 한 번 해결한 뒤에는 표시 callback이 피해·Block·상태·사망·턴 수를 다시 계산하지 않는다.
- 다단 행동은 한 번의 해결에서 반환된 타격 결과를 원래 순서대로 재생한다.
- Pause 중에는 연출 시계와 입력 잠금을 유지하고 Resume 후 남은 구간부터 진행한다.
- 비terminal 결과는 표시 완료 후 다음 `CardTurnStart`로 진행한다.
- terminal 결과는 표시 완료 후 `BattleResolving`으로 진행한다.
- 해결 전 데이터 오류는 카드 세션 정리 경로로 이동해 입력·카메라·월드 정지를 복원하고 `ActionMode`로 안전 복귀한다.
- impact 이후 표시만 실패하면 행동을 재실행하지 않고 최종 상태를 즉시 반영한 뒤 표시 완료 경로를 실행한다.

### 15.3.1 카드 모드 보조 UI 입력 상태

더미 목록 모달은 `CardMode` 안의 UI overlay이며 별도 게임 상태나 Pause가 아니다.

- 모달이 열리면 카드 사용, 턴 종료, 모드 전환 요청을 잠근다.
- 닫기 버튼, `Esc`, 모달 바깥 클릭으로 닫는다.
- 더미 목록은 읽기 전용 스냅샷만 사용하고 실제 덱 순서나 카드 상태를 변경하지 않는다.
- 목록이 viewport를 넘으면 마스크된 세로 스크롤로 마지막 항목까지 탐색하며, 짧은 목록은 scrollbar를 숨기고 다시 열 때 상단으로 복귀한다.
- 적 행동 연출과 전환·전투 결과 처리 중에는 새 모달을 열지 않는다.

Debug HUD는 전투 상태와 독립된 표시 토글이다. 모든 데모 빌드에서 기본 OFF이며 `F8` 입력으로 전환하고, 토글이 전투 상태나 플레이용 HUD를 변경하지 않는다.

## 15.4 카드 모드 경과 턴

카드 모드 진입 직후 경과 턴은 0이다.

플레이어 턴과 적 행동이 모두 종료된 시점을 한 턴 완료로 정의한다.

```text
카드 모드 진입
→ 경과 턴 0

첫 번째 턴 종료
→ 경과 턴 1

두 번째 턴 종료
→ 경과 턴 2

세 번째 턴 종료
→ 경과 턴 3
→ 액션 모드 전환 버튼 활성화
```

## 15.5 액션 모드 전환 조건

다음 조건을 모두 만족해야 한다.

- 카드 모드 경과 턴이 3 이상
- 현재 에너지가 3 이상
- 모드 전환 중이 아님
- 카드 또는 적 행동 효과를 처리 중이지 않음
- 플레이어가 생존 상태
- 전투 종료 처리 중이 아님

## 15.6 액션 모드 전환 비용

액션 모드 전환 요청이 승인되면 에너지 3을 소비한다.

```text
현재 에너지 3 이상
→ 전환 승인
→ 에너지 3 차감
→ ModeTransitionToAction
```

에너지 3 미만이면 전환 요청은 거부되고 카드 모드가 유지된다.

## 15.7 종료 조건

액션 모드 수동 전환:

```text
CardMode
→ 전환 조건 확인
→ 에너지 3 소비
→ ModeTransitionToAction
```

선택 대상 적 처치 후 다른 생존 적이 존재:

```text
CardMode
→ ModeTransitionToAction
→ ActionMode
```

실제 생존 적과 미소환 예약이 모두 없음:

```text
CardMode
→ BattleResolving
```

플레이어 사망:

```text
CardMode
→ BattleResolving
→ GameOver
```

---

## 16. ModeTransitionToAction 상태

## 16.1 처리 내용

- 중복 전환 요청 차단
- 카드 입력 비활성화
- 액션 입력 비활성화
- 카드 UI 정리
- 전투 카메라 복귀
- 실시간 전투 오브젝트 활성화
- 액션 HUD 활성화
- 액션 모드 경과 시간 초기화
- 전환 사운드 및 시각 효과 실행
- 카드 모드 턴 카운터 종료

## 16.2 공유 상태

다음 값은 유지한다.

- 플레이어 체력과 방어도
- 적 체력
- 상태 이상
- 카드 덱과 버린 카드 덱
- 카드 모드에서 사용한 카드 결과
- `WeaponInventory`와 현재 장착 무기 ID
- 종료되는 카드 세션의 장착 무기 ID 스냅샷은 폐기하고 다음 진입에서 다시 생성
- 현재 탄창, 유한 예비 탄약, 재장전 진행 상태, 발사 쿨다운
- 전투 참여 적 목록
- 카드 모드에서 변경된 적 상태
- 활성 방 조우에 귀속된 계획 파동, 예약 증원과 직전 실제 소환 이후 처치 기준점

## 16.3 종료 조건

전환 연출과 액션 전투 활성화가 끝나면 액션 모드로 이동한다.

```text
ModeTransitionToAction
→ ActionMode
```

---

## 17. 카드 모드 대상과 전투 범위

카드 모드는 선택한 적 한 명과 진행하는 1:1 대결이다.

### 17.1 선택 대상

- 카드 모드 진입 시 플레이어는 유효한 적 한 명을 선택한다.
- 단일 대상 카드와 적 의도는 선택한 적만을 대상으로 한다.
- MVP에서는 전체 적 대상 카드를 구현하지 않는다.

### 17.2 비선택 적

카드 모드에 참여하지 않은 다른 모든 생존 적은 다음 행동을 멈춘다.

- 이동
- 공격
- 탄막 생성
- AI 의사결정
- 실시간 상태 효과 처리
- 물리적 위치 변경

비선택 적의 체력과 상태는 보존하며, 액션 모드로 복귀하면 같은 위치에서 다시 활성화한다.

### 17.3 선택 대상 사망

선택한 적이 사망하면 공유 전투 완료 Gate와 다음 증원 자격을 함께 확인한다.

```text
다른 생존 적이 존재하거나 미소환 예약이 존재
→ 카드 입력 차단
→ 다음 소환 가능 파동 하나만 예약
→ ModeTransitionToAction
→ ActionMode
→ 안전 위치 평가 후 예약 파동 소환
→ 다음 카드 모드 진입 1회 면제 부여
```

```text
실제 생존 적 0, 미소환 예약 0
→ BattleResolving
```

카드 모드에서 다른 적으로 즉시 대상을 교체하여 1:1 대결을 연속 진행하지 않는다.

---

## 18. BattleResolving 상태

## 18.1 진입 조건

- 실제 생존 적 0과 미소환 예약 0을 공유 완료 Gate가 확인
- 플레이어 사망
- 보스 사망
- 전투 강제 종료
- 치명적인 오류 또는 안전 종료

## 18.2 처리 내용

- 카드 입력 비활성화
- 액션 입력 비활성화
- 적 AI 중지
- 모든 활성 탄환 정리
- 대기 중인 피해와 상태 효과 처리 종료
- 사망 결과 확정
- 전투 통계 기록
- 보상 발생 여부 판정
- 전환 타이머와 턴 카운터 정리

## 18.3 동시 사망

플레이어와 마지막 적이 같은 처리 단계에서 사망한 경우의 우선순위는 `COMBAT_RULES.md`에서 확정한다.

MVP 임시 기준:

```text
플레이어 체력이 0이면 적 처치 여부와 관계없이 GameOver
```

## 18.4 상태 전환

플레이어 사망:

```text
BattleResolving
→ GameOver
```

일반 전투 승리:

```text
BattleResolving
→ BattleEnded
→ RewardGenerating
```

보스 전투 승리:

```text
BattleResolving
→ BattleEnded
→ BossRewardGenerating
→ BossRewardSelection
→ FloorCompleted
→ FloorPortal
```

---

## 19. BattleEnded 상태

### 19.1 처리 내용

- 전투 종료 이벤트 발행
- 전투 임시 상태 정리
- 카드와 액션 UI 종료
- 방 출구 상태 갱신
- 보상 데이터 준비

### 19.2 상태 전환

일반 전투:

```text
BattleEnded
→ RewardGenerating
```

보스 전투:

```text
BattleEnded
→ FloorCompleted
```

---

## 20. Reward 상태

## 20.1 RewardGenerating

처리 내용:

- 보상 후보 3개 생성
- 카드와 총기 확률 적용
- 보상 중복과 유효성 검사
- 보상 UI 데이터 구성

현재 기본 확률:

```text
카드 95%
총기 5%
```

보상 확률의 정확한 계산 방식은 `CONTENT_DATA.md`에서 정의한다.

상태 전환:

```text
RewardGenerating
→ RewardSelection
```

## 20.2 RewardSelection

활성 입력:

- 보상 후보 확인
- 보상 하나 선택

비활성 입력:

- 이동
- 사격
- 대시
- 카드 사용
- 턴 종료
- 모드 전환

한 번 선택한 후에는 다른 보상을 선택할 수 없다.

```text
RewardSelection
→ 보상 선택
→ RewardApplying
```

## 20.3 RewardApplying

카드 보상:

- 플레이어 덱에 카드 추가

총기 보상:

- 장착 또는 보유 총기 상태 변경

능력 강화:

- 해당 런타임 능력치 변경

적용이 끝나면:

```text
RewardApplying
→ RewardCompleted
```

## 20.4 RewardCompleted

- 보상 UI 종료
- 방 출구 활성화
- 다음 방 이동 가능

```text
RewardCompleted
→ RoomCompleted
```

## 20.5 보스 보상

보스 처치 후에도 보상 후보를 표시한다. 후보는 5개 중 1개를 선택하며 1칸은 총기 확정, 나머지 4칸은 일반 전투와 같은 카드 95%·총기 5%를 사용한다.

```text
BossRewardGenerating
→ 후보 5개 생성(총기 1개 보장)
→ BossRewardSelection
→ 1개 선택 및 적용
→ FloorCompleted
→ FloorPortal 활성화
```

---

## 21. RoomCompleted 상태

### 21.1 처리 내용

- 현재 방 완료 기록
- 전투와 보상 오브젝트 정리
- 출구 활성화
- 다음 방 또는 보스 방 결정

### 21.2 상태 전환

다음 일반 방:

```text
RoomCompleted
→ RoomEntering
```

보스 방:

```text
RoomCompleted
→ RoomEntering
→ BossBattle
```

보스 처치 후:

```text
RoomCompleted
→ FloorCompleted
```

---

## 22. FloorCompleted 상태

### 22.1 처리 내용

- 층 보스 처치 확인
- 현재 층 완료 기록
- Boss 보상 완료 뒤 `FloorPortal` 활성화
- 다음 층 전환 준비

### 22.2 상태 전환

```text
FloorCompleted
→ FloorPortal
→ RunProgress.TryCompleteCurrentFloor() 정확히 1회
→ Game Scene 단일 reload
→ 다음 절차 층의 RoomEntering
```

### 22.3 층 이월 상태 (RunProgress)

층 전환은 씬 재로드로 수행하므로 다음 값만 `RunProgress`에 실어 다음 층이 이어받는다.

- 보유 덱 (보상으로 획득한 카드 포함)
- 플레이어 현재 체력
- 무기 인벤토리: 등록된 무기 ID 목록 + 장착 무기 ID
- 장착 무기의 남은 탄약 (탄창·예비 — 값이 없으면 가득 찬 탄창으로 시작)

---

## 23. GameOver 상태

### 23.1 진입 조건

- 플레이어 체력 0
- 런 실패 조건 충족

### 23.2 처리 내용

- 모든 전투 입력 차단
- 적 AI 및 탄환 중지
- 사망 연출
- 게임오버 UI 표시
- 현재 런 종료

### 23.3 활성 입력

- 다시 시작
- 메인 메뉴로 이동

### 23.4 상태 전환

```text
GameOver
→ 다시 시작
→ RunInitializing
```

```text
GameOver
→ 메인 메뉴
→ MainMenu
```

---

## 24. FloorPortal과 다음 층 전환

### 24.1 진입 조건

- Boss 처치
- Boss 보상 선택·적용 완료

### 24.2 처리 내용

- `FloorPortal` 활성화
- 플레이어 진입을 한 번만 수락
- `RunProgress.TryCompleteCurrentFloor()`로 현재 층 완료 pending, carry와 층 증가를 정확히 한 번 커밋
- 현재 체력·덱·런 진행을 보존한 채 `Game` Scene을 단일 모드로 reload
- 다음 층의 절차 계획 생성과 플레이 가능 commit에서 이전 층 시간·등급·점수 확정
- 명시적 일시정지와 Scene 생성·로딩 동안 활성 시간 누적 중지

### 24.3 상태 전환

```text
FloorCompleted
→ FloorPortal
→ RunProgress.TryCompleteCurrentFloor()
→ Game Scene reload
→ 다음 플레이 가능 층 commit
→ 이전 층 기록 확정과 새 층 활성 시간 시작
```

현재 흐름에는 `GameClear` 상태가 없다. 모든 새 게임은 1층 무한 런으로 시작하고 사망만 점수 결산을 만들며, 일시정지 메뉴의 메인 이동은 결과·저장 없이 런을 포기한다.

---

## 25. Pause 상태

### 25.1 진입 조건

- 플레이어가 일시정지 요청
- 브라우저 포커스 상실
- 시스템 안전 중지 요청

### 25.2 처리 내용

- 현재 활성 상태 저장
- 플레이어 입력 차단
- 적 AI 중지
- 탄환 및 실시간 전투 중지
- 카드 효과 처리 중지
- 일시정지 UI 표시

### 25.3 복귀

```text
Pause
→ Resume
→ 이전 상태
```

카드 대상 선택 중 포커스를 잃은 경우, 복귀 후 대상 선택을 유지할지 취소할지는 추후 결정한다.

MVP 권장안:

```text
CardTargetSelection 중 포커스 상실
→ Pause
→ 재개 시 CardTargetSelection 유지
```

---

## 26. 상태별 입력 활성화 표

| 상태 | 이동 | 조준/사격 | 대시 | 카드 사용 | 턴 종료 | 카드 모드 요청 | 액션 모드 요청 |
|---|---:|---:|---:|---:|---:|---:|---:|
| `RoomExploration` | O | O | O | X | X | 조건부 | X |
| `ActionMode` | O | O | O | X | X | 조건부 | X |
| `CardTargetSelection` | X | X | X | X | X | X | X |
| `ModeTransitionToCard` | X | X | X | X | X | X | X |
| `CardMode` | X | X | X | O | O | X | 조건부 |
| `ModeTransitionToAction` | X | X | X | X | X | X | X |
| `BattleResolving` | X | X | X | X | X | X | X |
| `RewardSelection` | X | X | X | X | X | X | X |
| `Pause` | X | X | X | X | X | X | X |

---

## 27. 핵심 상태 전환 표

| 현재 상태 | 조건 | 다음 상태 |
|---|---|---|
| `Boot` | 초기화 완료 | `MainMenu` |
| `MainMenu` | 첫 게임 시작 | `Tutorial` |
| `MainMenu` | 튜토리얼 완료 이력 후 게임 시작 | `RunInitializing` |
| `Tutorial` | 튜토리얼 완료 | `RunInitializing` |
| `RunInitializing` | 런 준비 완료 | `RoomEntering` |
| `RoomEntering` | 전투 방 준비 완료 | `BattleInitializing` |
| `BattleInitializing` | 전투 준비 완료 | `ActionMode` |
| `ActionMode` | 20초 이상 경과 또는 다음 1회 면제 보유 후 카드 진입 요청 | `CardTargetSelection` |
| `ActionMode` | 실제 생존 적 0, 미소환 예약 0 | `BattleResolving` |
| `CardTargetSelection` | 적 선택 성공 | `ModeTransitionToCard` |
| `CardTargetSelection` | 선택 취소 | `ActionMode` |
| `ModeTransitionToCard` | 전환 완료 | `CardMode` |
| `CardMode` | 3턴 경과, 에너지 3 이상, 전환 요청 | `ModeTransitionToAction` |
| `CardMode` | 선택 적 사망, 다른 적 또는 다음 증원 존재 | 다음 파동 하나 예약 후 `ModeTransitionToAction` |
| `CardMode` | 실제 생존 적 0, 미소환 예약 0 | `BattleResolving` |
| `ModeTransitionToAction` | 전환 완료 | `ActionMode` |
| `BattleResolving` | 플레이어 사망 | `GameOver` |
| `BattleResolving` | 일반 전투 승리 | `BattleEnded` |
| `BattleEnded` | 보상 존재 | `RewardGenerating` |
| `RewardGenerating` | 보상 생성 완료 | `RewardSelection` |
| `RewardSelection` | 보상 선택 | `RewardApplying` |
| `RewardApplying` | 적용 완료 | `RewardCompleted` |
| `RewardCompleted` | 방 종료 준비 완료 | `RoomCompleted` |
| `RoomCompleted` | 다음 방 존재 | `RoomEntering` |
| `RoomCompleted` | 층 보스 처치 | `FloorCompleted` |
| `FloorCompleted` | Boss 보상 완료 | `FloorPortal` |
| `FloorPortal` | 플레이어 진입 | `TryCompleteCurrentFloor` 정확히 1회 후 `Game` reload와 다음 `RunInitializing`; 플레이 가능 commit에서 이전 층 기록 확정 |

---

## 28. MVP 수직 슬라이스 상태 흐름

MVP에서 가장 먼저 검증해야 하는 상태 흐름은 다음과 같다.

```text
MainMenu
→ RunInitializing
→ BattleInitializing
→ ActionMode
→ 20초 경과
→ CardTargetSelection
→ 적 선택
→ ModeTransitionToCard
→ CardMode
→ 카드 공격
→ 3턴 경과
→ 에너지 3 소비
→ ModeTransitionToAction
→ ActionMode
→ 총기 공격
→ 적 처치
→ BattleResolving
→ BattleEnded
→ RewardGenerating
→ RewardSelection
→ RewardApplying
→ RewardCompleted
```

기존 기획 검증 흐름은 다음과 같이 확장된다.

```text
적 체력 100
→ 액션 모드에서 전투 시작
→ 20초 이상 경과
→ 주변 적 선택
→ 카드 모드 진입
→ 카드 공격으로 적 체력 60
→ 카드 모드에서 3턴 경과
→ 에너지 3 소비
→ 액션 모드 전환
→ 적 체력 60 유지
→ 총으로 적 처치
→ 보상 선택
```

---

## 29. 예외 상황

### 29.1 카드 대상 선택 중 적 사망

- 대상 유효성을 다시 검사
- 다른 선택 대상이 있으면 선택 상태 유지
- 선택 가능한 적이 없으면 액션 모드로 복귀
- 실제 생존 적과 미소환 예약이 모두 0이면 `BattleResolving`

### 29.2 모드 전환 중 플레이어 사망

- 전환 연출 중단
- 입력 차단 유지
- `BattleResolving`으로 이동
- 이후 `GameOver`

### 29.3 모드 전환 중 적 사망

- 전환 완료 전 실제 생존 적과 미소환 예약이 모두 0이면 전환 취소 후 `BattleResolving`
- 예약 파동이 있으면 전환을 완료하고 액션 모드에서 소환을 시도

### 29.4 카드 효과 처리 중 적 사망

- 남은 카드 효과 처리 정책은 `COMBAT_RULES.md`에서 정의
- 선택 적이 사망하면 카드 입력 즉시 차단
- 예약 가능 파동이 있으면 하나만 예약하고 액션 복귀, 없고 공유 완료 Gate가 참이면 `BattleResolving`

### 29.5 액션 모드에서 남은 탄환

전투 종료 또는 카드 모드 진입 시 탄환은 다음 확정 규칙으로 처리한다:

- 카드 모드 진입 시 활성 탄환과 적 공격 패턴의 런타임 상태를 보존하고 정지
- 카드 모드와 전환 연출 중 탄환 이동, 수명, 패턴 타이머 정지
- 액션 모드 재진입 시 중단 지점부터 재개
- 전투 종료 시 모든 탄환 즉시 풀로 반환

### 29.6 에너지 3 미만에서 전환 요청

- 전환 실패
- 카드 모드 유지
- 실패 피드백 표시
- 에너지 차감 없음

### 29.7 3턴 이전 전환 요청

- 전환 실패
- 카드 모드 유지
- 남은 턴 수 표시
- 에너지 차감 없음

---

## 30. 추가 확정이 필요한 설계 항목

다음 항목만 `COMBAT_RULES.md` 또는 후속 기획 결정이 필요하다.

### 30.3 카드 모드 재진입 손패 처리

완료 턴 계산은 확정되었다. 플레이어 행동과 선택 적의 행동이 모두 끝난 시점에 완료 턴을 1 증가한다.

카드 모드에 진입하거나 재진입할 때마다 카드 세션을 처음부터 시작한다.

- 이전 손패, 드로우 더미, 버린 카드 더미를 정리
- 현재 `WeaponInventory.EquippedWeaponId`를 새 세션 스냅샷으로 생성
- 소멸 카드를 제외한 영구 전투 덱에서 선택 DeckProfile이 선언한 기본 공격 슬롯만 스냅샷 무기의 구체 카드로 치환
- 구체화된 세션 덱 검증과 셔플 후 기본 드로우 수만큼 새 손패 생성
- 에너지 초기화
- 완료 턴 0 초기화

이전 세션의 구체 공격 카드는 영구 덱에 역기록하지 않는다. 같은 세션
도중의 장착 변경은 덱을 바꾸지 않으며 다음 재진입부터 반영한다.

### 30.6 총기 상태 유지

- `WeaponInventory.EquippedWeaponId`가 장착 권위이며 `WeaponRuntime`은 탄약·재장전·쿨다운만 유지한다.
- 카드 세션의 장착 무기 ID는 진입 시 스냅샷이며 세션 종료 시 폐기한다.
- 탄창과 유한 예비 탄약을 유지한다.
- 카드 모드 중 재장전과 발사 쿨다운은 계속 진행한다.
- 카드 공격은 에너지만 소비하며 탄약, 재장전과 발사 쿨다운을 검사하거나 변경하지 않는다.
- 액션 모드 재진입 시 완료된 재장전과 쿨다운 상태를 반영한다.
- Pause와 전환 연출 중에는 관련 시간이 진행되지 않는다.
- 런 시작 시 저격총(`weapon.sniper`)을 기본 장착한다. 실제 무기 획득·교체 UI와 액션 공격 방식은 후속 액션 작업 범위다.

### 30.7 동시 사망 우선순위

플레이어와 마지막 적이 같은 처리 단계에서 사망하면 플레이어 패배로 확정한다.

---

## 31. 문서 연계

각 상태의 진입 조건, 종료 조건, 입력 활성화 규칙과 예외 전환은 `TEST_PLAN.md`의 EditMode·PlayMode 또는 수동 테스트 항목과 연결하여 검증한다. 이 문서는 테스트의 기대 결과를 정의하는 기준 문서로 사용한다.


### `GAME_DESIGN.md`

- 게임의 콘셉트
- 핵심 재미
- MVP 범위
- 전체 진행 구조

### `COMBAT_RULES.md`

- 카드 턴 규칙
- 적 행동 규칙
- 피해 계산
- 상태 이상
- 전환 비용과 세부 전투 규칙

### `TECH_ARCHITECTURE.md`

- 상태 머신 구현 방식
- 상태 소유권
- Scene과 Controller 구조
- 이벤트 흐름

### `DEVELOPMENT_PLAN.md`

- 각 상태 구현 순서
- 기능 의존 관계
- 마일스톤
- 완료 조건

### `TEST_PLAN.md`

- 각 상태의 진입 및 종료 테스트
- 잘못된 전환 요청 테스트
- 모드 전환 중 예외 테스트
- Web 빌드 상태 복구 테스트

---

## 32. 초안 상태

현재 확정된 핵심 규칙:

- 전투는 액션 모드에서 시작
- 액션 모드 진입 후 20초 이상 지나야 카드 모드 진입 가능
- 각 방의 첫 전투와 카드 모드 적 처치 후에는 다음 카드 모드 성공 진입 1회에 한해 20초 조건 면제
- 카드 모드 진입 시 플레이어 반경 내 적 한 명 선택
- 대상 선택 중 불릿 타임 적용
- 카드 모드는 선택 적과 1:1로 진행하며 비선택 적은 정지
- 선택 적 사망 시 다른 적이 남아 있으면 액션 모드로 자동 복귀
- 플레이어 사망을 우선하고, 실제 생존 적과 미소환 예약이 모두 0일 때만 전투 종료
- 카드 모드 진입 후 3턴이 지나야 액션 모드 전환 버튼 활성화
- 액션 모드 전환 시 에너지 3 소비
- 액션 모드와 카드 모드는 체력과 전투 상태 공유

본 문서는 초안이며, `COMBAT_RULES.md`와 콘텐츠 규칙이 확정되면 미확정 항목을 갱신한다.

---


## 33. 지속 효과 및 총기 타이머 상태 흐름

### 33.1 액션 모드

- 상태 이상 단위 타이머 진행
- 방어도 유지 타이머 진행
- 재장전과 발사 쿨다운 진행
- 화상의 `UnitProgressSeconds`를 누적하고 3초마다 `현재 중첩 × 3`의 `DamageCause.Status`, `RespectBlock` 피해를 적용
- 화상 피해 해결 후 중첩을 1 감소시키고 0이면 제거
- 큰 delta로 여러 단위가 완료되면 피해와 감소를 단위별로 순차 처리하며 대상 사망 시 중단
- 둔화가 적용된 적의 탄환은 발사 시점에 감소된 속도와 피해를 스냅샷하며, 비행 중 둔화가 끝나거나 재적용되어도 바뀌지 않음

### 33.2 카드 모드

- 카드 턴의 지정된 상태 효과 처리 시점마다 단위 1개 처리
- 적 행동 종료 시 화상 `현재 중첩 × 3` 피해를 적용한 뒤 중첩 1 감소
- 화상 피해는 Block을 먼저 소모하되 상태 피해이므로 공격 시도와 가시 같은 반응형 효과를 발생시키지 않음
- 둔화의 남은 지속 단위 1 감소
- 방어도 남은 단위 감소 후 0이면 즉시 제거
- 재장전과 발사 쿨다운은 실시간 타이머로 계속 진행

화상을 재적용하면 적용량을 기존 중첩에 더하되 최대 5로 제한하고
`UnitProgressSeconds`를 보존한다. 둔화 재적용은 지속시간을 더하고 부분
진행도를 보존하며 상한이 없다. 모드 전환에서도 두 상태의 부분 진행
시간을 그대로 보존한다.

약화는 MVP 이후 후보이므로 현재 지속 효과 처리 흐름에는 포함하지 않는다.

### 33.3 전환과 Pause

```text
ModeTransitionToCard
ModeTransitionToAction
Pause
```

위 상태에서는 상태 이상, 방어도, 재장전, 발사 쿨다운의 시간 진행을 모두
정지한다. 화상 중첩과 상태 효과의 부분 `UnitProgressSeconds`도 보존하며
전환 또는 Pause 중에는 피해를 발생시키지 않는다.

---

## 34. 카드 패턴과 보상 진행 흐름

### 34.1 카드 모드 진입 전 원자적 검증

`CardTargetSelection`에서 대상이 정해지면 `ModeTransitionToCard`로 이동하기
전에 영구 덱·장착 무기와 함께 선택 적의 카드 패턴 전체를 검증한다.

```text
CardTargetSelection
→ 덱·무기·카드 패턴 전체 검증
→ 성공: ModeTransitionToCard
→ 실패: 선택 UI와 불릿 타임 정리 후 ActionMode 유지
```

패턴 검증은 공통 순환 길이 2~5, 비어 있거나 중복된 단계 ID, 공격값,
준비 행동의 무효과, Block 수명·상한, Slow/Burn 외 상태와 복합 행동 순서를
검사한다. 일반 적 콘텐츠는 정확히 2~4단계, `boss.warlord`는 정확히
5단계여야 한다. `ModeSeal`은 양수 `ModeSealCardTurns`와 피해·타수·Block·
상태 값 없음만 허용한다. 실패하면 카드 세션·손패·에너지·suppression·
cooldown bypass, 액션 경과 시간과 공유 전투 상태를 바꾸지 않는다.

실제 새 런과 `Game.unity`는 고정 common 10장을 사용한다. 14장
아키타입 프로필과 선택기는 `Dev_CardGame` 비교 흐름에서만 동작한다.

### 34.2 적별 카드 진행과 행동 해결

카드 모드 세션 턴 카운터는 진입마다 초기화하지만 적 인스턴스의
`CardPatternCursor`와 `CurrentCardActionId`는 초기화하지 않는다. 저장된
커서가 없는 첫 진입만 1단계로 시작하고, 같은 적 재진입과 액션 모드
전환을 지나 보존한다. 액션 행동 ID·패턴 진행 위치와는 공유하지 않는다.
단, `boss.warlord`의 성공한 수동 복귀만 아래 34.3의 초기화 예외를 사용한다.

```text
PlayerCardPhase
→ 플레이어 행동 창 정상 종료 및 플레이어 Slow 1 감소
→ 플레이어 Burn 발동(Block 우선)·1스택 감소·사망 판정
→ 생존 시 EnemyCardTurnTransaction snapshot 계산
→ HP·Block·상태·gameplay reaction 일괄 commit
→ 플레이어 Block 수명 1 감소
→ 카드 커서와 완료 행동 수 정확히 1회 증가
→ observer event 발행 및 결과 연출
→ 다음 PlayerCardPhase
```

적 행동으로 플레이어에게 새로 적용된 Burn은 같은 적 행동 직후 발동하지
않고 다음 플레이어 행동 창 종료에 처음 발동한다. 적 Block 수명은 정상
플레이어 행동 창 종료에, 플레이어 Block 수명은 정상 적 행동 창 종료에
1 감소한다. 준비·Block·상태 전용 행동도 정상 상대 행동 창으로 센다.

해결 중 예외는 적 행동이 만든 변경, 반응, 카드 커서와 완료 행동 수만
롤백한다. 같은 플레이어 행동 창에서 이미 확정된 카드 사용, 플레이어
Slow 감소와 Burn 결과는 보존하고 카드 세션을 종료하여 에너지 비용 없이
`ActionMode`로 복귀한다. 표시 callback 예외는 성공한 commit을 재실행하거나
되돌리지 않는다.

세 번의 적 행동이 완료되고 기존 에너지 조건이 충족되면 다음
`PlayerCardPhase`에 네 번째 의도를 공개한 상태로 수동 복귀할 수 있다.
수동 복귀는 공개 중인 의도와 커서를 전진시키지 않으며 복귀 조작부는
완료 행동 수와 에너지 부족·해결 중 같은 비활성 사유를 표시한다.

### 34.3 보스 봉인과 수동 복귀 예외

`boss.warlord`는 1단계 기관총 연사부터 5단계 강한 탄막까지 현재 단계를
항상 표시한다. 성공한 적 행동 commit만 커서와 현재 의도를 다음 단계로
이동한다.

```text
4단계 모드 전환 봉인 commit
→ 기존 봉인 tick 해당 없음
→ 새 카드 봉인 2회 활성화(시전 턴 제외)
→ 5단계 강한 탄막 표시, 복귀 사유 `모드 전환 봉인 · 2턴`
→ 5단계 commit: 2 → 1
→ 다음 순환 1단계 기관총 연사 표시, `모드 전환 봉인 · 1턴`
→ 1단계 commit: 1 → 0
→ 2단계 유도탄 집중사격 PlayerCardPhase에서 기존 수동 복귀 gate 재검사
```

기존 봉인 tick과 현재 `ModeSeal` 활성화는 적 행동, 완료 행동 수, 카드 커서,
`CurrentCardActionId`와 같은 transaction에 속한다. 계산·commit 실패 시 모두
복원하며 표시 callback 실패는 성공한 결과를 되돌리거나 재실행하지 않는다.

세 적 행동 완료와 에너지 조건을 통과한 보스 수동 복귀 요청이 commit까지
성공하면 에너지를 한 번 소비하고, 선택 대상을 정리하기 전에 보스
`CardPatternCursor`와 `CurrentCardActionId`를 1단계로 함께 초기화한다.
실패·취소된 수동 복귀, 해결 예외에 따른 자동 복귀, 대상 사망과 전투 종료
정리는 커서를 초기화하지 않는다. 일반 적의 성공 수동 복귀도 기존 커서를
보존한다. 대상 사망, 자동 복귀와 terminal 전투 정리는 카드 행동이 만든
활성 봉인만 제거하여 다음 전투에 남기지 않는다.

### 34.4 보상 기회 완료 카운터

각 보상 기회는 고유 completion token을 가진다. 보상 선택, 명시적
건너뛰기 또는 열지 않은 상자 포기로 보상 흐름이 정상 종료될 때만 해당
token을 완료하고 `RunProgress.CompletedRewardOpportunityCount`를 정확히
1 증가시킨다. 패널 표시나 보상 적용의 기술적 실패는 정상 완료가 아니다.
중복 callback과 이전 기회의 지연 callback은 무시한다.

카운터는 새 런에서 0으로 초기화하고 층 전환에서 보존한다. 완료 횟수
0~3은 초반 적, 4~7은 초반·중반 적, 8 이상은 모든 구간 적을 출현 가능
풀로 반환한다. 실제 적 조합과 배치 수는 후속 절차적 레벨 생성이 결정한다.

---

## 35. 절차적 1층 방 탐색 흐름

`Dev_ProceduralLevel.unity`에서 런을 시작하면 `RunProgress`가 재현용 내부 Seed를
기록하고 로딩 상태에 진입한다. 로딩 중에는 월드·HUD·미니맵을 숨기고 입력을 막은 채
같은 Seed에 대해 고정된 후보 시도 횟수 안에서 15~20방 1층 계획을 생성·검증한다.
후보가 소진되면 추가 탐색 반복 대신 Seed에 따라 달라지는 검증 완료 fallback 계획을
선택한다. geometry·Collider·안개·미니맵 참조가 모두 유효할 때만 플레이 상태를
원자적으로 공개하며, fallback도 실패하면 재시도 가능한 오류 상태로 전환한다.

방 역할은 시작방 1개, 보스 직행 일반 전투방 6개, 분기 일반 전투방 6~11개,
안전 상자방 1개, 보스방 1개다. 모든 방과 통로는 양방향 연결이며 모든 방은 시작방에서
도달 가능하다. 시작→보스 최단 경로는 일반 전투방 6개를 정확히 경유한다. 연결은
안정적인 connection ID와 양 끝 door ID를 소유하고 방향은 속성으로만 기록하므로,
같은 벽면에 서로 다른 이웃으로 향하는 문이 여러 개 있어도 독립적으로 왕래한다.
격자상 인접해도 연결이 없으면 문이 생기지 않는다.

```text
미진입 방(안개)
  → 통로 이동(지나간 셀 영구 공개, 출발 방이 current 유지)
  → 방 내부 진입(목적 방이 current, 방 내부·테두리 벽 공개)
  → 일반 전투방: 문 잠금 → 최초 적 및 증원 처치 → 문 해제 → 일반 보상
  → 안전 상자방: 고급 상자 열기 또는 이탈 포기 → 탐색 계속
  → 보스방: 직전 일반 전투방의 문 해제 후 입장 → 보스 처치 → 고급 보상 완료 → 출구 활성화
```

미진입 방·Backdrop·미통과 통로는 안개로 가린다. 방 내부에 진입하면 복합방 전체의
이동 가능 바닥과 테두리 벽을 정확한 cell 경계로 공개하고, 클리어한 방은 항상 공개
상태를 유지한다. 벽 바깥 Backdrop과 통로 방향의 3~4타일 페이드는 표현 전용이며,
방문·충돌·미니맵 판정을 넓히지 않는다. 통로는 플레이어가 실제로 지난 cell 또는
segment를 영구 공개한다.

영구 탐색 상태는 `current`, `entered/visited`, `cleared`, 공개된 corridor cell/segment와
탐색 revision을 저장한다. 현재 방의 graph 이웃에서 파생하는 임시 `AdjacentPreview`와
`HardRevealedCells`의 소유권은 유지한다. 미니맵은 이 상태를 변경하지 않고 모든 visited
방과 각 visited 방의 직접 graph 이웃을 합쳐 1-hop frontier를 계산한다. 방문한 방은 실제
방 실루엣으로 표시하고 미확인 방은 크기·형태를 숨긴다. 일반 미확인 방은 `?`, 보스와
안전 상자는 각각 의미 이미지로 표시한다. 연결선은 실제 graph edge의 양 끝이 표시 범위이고
최소 한쪽이 visited일 때만 전체 corridor geometry로 표시하며 preview끼리의 edge는 숨긴다.

`ActionBattleController.ActiveRoom`이 non-null이 되는 조우 준비 시점부터 액션·카드·전환·
승패 정산을 포함해 해당 방의 전체 전투 수명 동안 미니맵을 숨긴다. 준비 실패, 승리 정리,
floor 재생성 abort처럼 `ActiveRoom`이 null이 되면 다음 표시 frame까지 같은 탐색 snapshot으로
복원한다. 패배처럼 active 방을 유지하는 결과에서는 계속 숨긴다.

방 사이 이동은 연결이 소유한 실제 corridor와 양 끝 문을 통해서만 가능하다. 플레이어가
corridor에 있는 동안 출발 방이 `current`를 유지하고 미니맵 플레이어 표식만 corridor를
따라 이동한다. 표식은 회전이나 facing을 나타내지 않는 원형 점이다. 목적지 방 내부 trigger를
통과할 때 `current`가 바뀌고 미확인 표식과 특수 방 의미 이미지는 실제 실루엣으로 전환된다.
미클리어 전투방이면 해당 방의 모든 출입문이 같은 프레임에
전투 잠금 상태가 된다. 보스는 분기 방 클리어 여부와 무관하게 보스 직전 일반 전투방을
클리어해 연결 문이 열린 뒤 바로 입장 가능하다.

일반 전투방은 최초 진입에만 문을 잠그며, 실제 생존 적과 계획·예약되었으나 미소환인
증원이 모두 0인 공유 완료 Gate를 전투 종료 조건으로 사용한다. 잠금·클리어 후
해제·열림은 시각 상태와 Collider 상태가 같은
프레임에 일치해야 한다. 문은 전투 종료 즉시 먼저 열고, 보상은 이동 가능한 상태에서
선택·건너뛰기·미개봉 이탈할 수 있다. 모든 일반 전투방은 기존 일반 보상 1회를 제공해 안전 상자와
합친 보스 전 보상 기회가 13~18회가 된다. 안전 상자방은 전투 없이 출입 가능하며,
열지 않고 이탈하면 해당 보상 기회만 정상 포기 처리한다. 보상 UI 또는 적용의 기술적
실패는 완료로 집계하지 않고 상자를 다시 열 수 있어야 한다.

### 35.1 일반 조우 계획·증원 상태 흐름

Early/Mid/Late는 9.3의 완료 보상 기회 수가 아니라 `CONTENT_DATA.md` 9.4에서 확정한
시작방 최단 그래프 거리 분위수 band다. 완료 보상 기회 수는 적 풀의 출현 자격만
정하고, 실제 방의 면적×진행도 예산과 파동은 9.4가 정한다.

```text
방 계획 생성
→ WalkableCells.Count로 5단계 크기 분류
→ 그래프 거리 band와 함께 전체 예산·1~2회 증원 구성
→ 모든 합법적 출입구 진입 영역과 정적 위험을 제외해 초기 파동 원자 배치 검증
→ 실패: 기존 제한 후보 재시도
→ 후보 소진: 새 조우 validator로 재인증한 16개 안전 Seed fallback
→ fallback 실패: 예산·안전 완화 없이 재시도 가능한 오류와 조우 취소
```

실제 방 진입 시 현재 플레이어 위치와 동적 점유를 포함해 초기 파동 전체를 다시
검사한다. 전부 배치할 수 없으면 적 생성·문 잠금·`BattleContext` 시작 전에 원자적으로
거절한다. 증원은 동적 점유로 안전 후보가 부족하면 예약을 유지하고, 전체 파동의
생성·초기화·공유 상태 등록이 성공할 때만 예약을 소비한다.

```text
Planned
→ 처치로 Eligible
→ 카드 모드이면 PendingMode
→ 액션 복귀 완료 뒤 PendingPlacement
→ 안전 위치 확보 뒤 Spawning
→ 실제 일괄 등록 성공 뒤 Rearming 또는 Exhausted
→ 조우 취소·플레이어 사망·런 종료·Scene 종료·비정상 이탈·controller teardown이면 Cancelled
```

2회 증원 조우는 초기 파동 목표에서 계산한 동일한 생존 임계값을 `Planned`와
`Rearming`에서 모두 검사한다. 직전 증원이 실제 등록된 뒤 발생한 새 처치가 그 임계값
이하를 만들 때만 다음 파동을 활성화한다. 카드 모드에서 여러 처치가 누적되어도 복귀 시
다음 파동 하나만 소환하며, 액션·카드 전환과 일시정지는 같은 예약을 유지한다. 취소된
예약은 새 조우에 승계하지 않는다.

## 36. 카드 제거 보상 상태 흐름

```text
Offering
→ SelectingRemoval: 제거 후보 선택
→ ConfirmingRemoval: 안정 인덱스와 카드 이름을 표시하고 최종 확인
→ Resolving: 덱 참조·인덱스·최소 기본 공격 슬롯을 재검증
→ Closed: 카드 제거와 보상 완료가 함께 정확히 한 번 성공
```

- 제거 후보 선택만으로 보상을 완료하지 않는다. 선택 취소와 최종 확인 취소는 덱·완료 토큰을 바꾸지 않고 같은 활성 offer의 최초 후보 목록으로 돌아간다.
- 기술 실패, stale 인덱스·카드 참조, 최소 기본 공격 슬롯 위반 또는 중복 입력은 부분 변경 없이 같은 후보로 복구한다.
- 시작 프로필은 기본 공격 슬롯 최소 4장을 검증한다. 런타임 카드 세션과 층 이월은 현재 영구 덱의 기본 공격 슬롯 최소 1장을 유지해야 하므로 영구 덱은 비어 있을 수 없다. 이 귀결 외에 총 덱 최소 장수는 요구하지 않는다. `WouldEmptyDeck`은 enum과 UI 메시지 호환을 위한 예약 결과로 현재 producer가 없으며, 실제 거부는 단일 기본 공격 슬롯 제거의 `LastBasicAttackSlot`과 기본 공격 슬롯이 없는 손상 덱의 `NoBasicAttackSlot`에서 발생한다. `CardsPerTurn = 5`는 최대 드로우 요청량이고 실제 존재하는 카드만 드로우한다.
- 일반 전투 15%, 보스 100%, 안전 상자 50% 판정으로 offer당 제거 후보를 최대 1개 생성한다. 보스·안전 상자의 총기 보장 슬롯은 이 상태 흐름과 별도로 유지한다.

## 37. 변경 이력

| 버전 | 날짜 | 변경 내용 | 작성자 |
|---|---|---|---|
| 1.4.0 | 2026-08-09 01:46 KST | 기본 무한 런, 원자적 층 완료·전환, 로딩 제외 활성 시간과 사망/무점수 포기 상태 흐름 반영 | 이서영 |
| 1.3.1 | 2026-08-09 00:50 KST | 보스 카드 모드 전환·봉인 흐름과 최신 공용 화상 상태 흐름 변경 이력의 병합 정합 | 이서영 |
| 1.3.0 | 2026-08-08 16:10 KST | 보스 5단계 커서, 봉인 `2→1→0`, 성공 수동 복귀만 1단계 초기화하는 예외와 카드 봉인 정리 흐름 확정 | 이서영 |
| 1.3.0 | 2026-08-08 19:30 KST | 카드·액션 공용 화상 피해를 중첩당 3으로 동기화하고 기존 발동·감소·전환 순서를 유지 | 이서영 |
| 1.2.0 | 2026-08-08 07:50 KST | 카드 제거 상태 흐름 위에 모든 visited 방의 1-hop frontier, preview-preview edge 비표시, 특수 방 의미 이미지와 `ActiveRoom` 수명 기반 미니맵 전환 통합 | 이서영 |
| 1.1.2 | 2026-08-07 18:36 KST | producer가 없는 `WouldEmptyDeck`을 호환용 예약 결과로 정정하고 실제 제거 거부 상태를 `LastBasicAttackSlot`·`NoBasicAttackSlot`으로 명시 | 이서영 |
| 1.1.1 | 2026-08-07 14:45 KST | 런타임 기본 공격 슬롯 최소 1장의 빈 덱 금지 귀결과 `WouldEmptyDeck` 방어 경계를 명확화 | 이서영 |
| 1.1.0 | 2026-08-07 05:17 KST | 카드 제거 선택·최종 확인·취소·기술 실패 복구와 정확히 한 번 완료 상태 흐름, 런타임 최소 1슬롯 진입 계약 반영 | 이서영 |
| 1.0.1 | 2026-08-07 02:25 KST | 실제 새 런의 Scene 기준을 최종 `Game.unity`로 정정 | 이서영 |
| 1.0.0 | 2026-08-06 22:45 KST | 실제 MainMenu·Tutorial·Game 진입과 Boss 보상·FloorPortal·단일 AdvanceFloor·Game reload 다음 층 흐름 반영, 현재 GameClear 제거 | 이서영 |
| 0.9.1 | 2026-08-06 KST | `Planned`와 `Rearming`이 같은 고정 생존 임계값을 검사하는 반복 증원 전환 명시 | 이서영 |
| 0.9.0 | 2026-08-06 KST | 그래프 거리 band 기반 일반 조우, 카드 처치 예약·액션 복귀 소환, 공유 완료 Gate, 원자 배치와 16개 안전 Seed fallback 흐름 동기화 | 이서영 |
| 0.1.0 | 2026-07-22 | 초기 뼈대 작성 | 이서영 |
| 0.1.1 | 2026-07-23 | 문서 정보 및 변경 이력 형식 추가 | 이서영 |
| 0.2.0 | 2026-07-27 | 카드 전용 View 진입, 적 행동 내부 phase·1초 표시 gate, 보조 UI 입력 잠금과 오류 복구 흐름 추가 | 이서영 |
| 0.3.0 | 2026-07-27 20:15 KST | 권총 기본 장착, 장착 무기별 세션 덱 원자적 치환과 스냅샷 수명주기, 화상 모드별 진행 흐름 확정 | 이서영 |
| 0.4.0 | 2026-07-31 14:50 KST | 기본 공격 슬롯 3장, 화상 중첩 틱, 둔화 누적·탄환 스냅샷과 화염 방패 반응 후 승패 확정 순서를 카드 상세 명세와 동기화 | 이서영 |
| 0.4.1 | 2026-07-31 15:13 KST | 카드 모드 전환 시 공유 Block의 남은 수명과 부분 진행 보존을 명시 | 이서영 |
| 0.5.0 | 2026-08-01 KST | 선택 DeckProfile의 슬롯 수 검증과 프로필 기반 세션 치환 흐름 반영 | 이서영 |
| 0.5.1 | 2026-08-01 16:07 KST | 더미 viewport 스크롤 상태와 일반 3·보스 5 보상의 95%·5% 전환 계약 동기화 | 이서영 |
| 0.6.0 | 2026-08-02 12:35 KST | 카드 패턴 진입 전 검증, 적별 커서와 원자적 행동·롤백, 수동 복귀 보존, 보상 기회 exactly-once 흐름 확정 | 이서영 |
| 0.7.0 | 2026-08-04 KST | 절차적 방의 영구 탐색 상태와 임시 인접 미리보기, corridor 기반 이동·방별 문 잠금·월드 어두운 윤곽 계약 확정 | 이서영 |
| 0.8.0 | 2026-08-04 KST | 15~20방 원자적 로딩, 복합방·통로 공개, 미니맵 이동 전환, 다중 문 상태와 보스 보상 후 출구 흐름 확정 | 이서영 |
