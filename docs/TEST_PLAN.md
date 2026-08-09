# TEST_PLAN.md

## 0. 문서 정보

| 항목 | 내용 |
|---|---|
| 문서 상태 | 초안 |
| 버전 | 2.5.1 |
| 최종 수정일 | 2026-08-10 03:05 KST |
| 관련 문서 | `COMBAT_RULES.md`, `TECH_ARCHITECTURE.md`, `GAME_STATE_FLOW.md`, `MVP_CARD_SPECIFICATION.md`, `DEVELOPMENT_PLAN.md`, `CARD_MODE_DEMO_UI_FLOW_SPEC.md`, `ENDLESS_SCORE_REQUIREMENTS.md` |
| 담당자 | 이서영 |
| 필수 공유 대상 | 민정기 (보스 액션 행동·탄막 불변 및 액션 회귀 검토) |

---

## 1. 문서 목적

이 문서는 하이브리드 덱빌딩 액션 로그라이크 PC Web 데모의 테스트 전략, 자동화 범위, 테스트 케이스, 회귀 기준, 릴리스 검증 절차를 정의한다.

테스트의 최우선 목표는 다음 핵심 전투 흐름이 항상 정상적으로 작동하는지 검증하는 것이다.

```text
액션 모드
→ 20초 경과
→ 주변 적 선택
→ 카드 모드 진입
→ 카드 전투 3턴 진행
→ 에너지 3 소비
→ 액션 모드 복귀
→ 공유 체력 유지
→ 적 처치
→ 보상 선택
```

테스트는 Unity Editor 환경의 자동화 테스트를 중심으로 구성하고, Web 빌드에서만 확인 가능한 항목은 수동 테스트로 보완한다.

---

## 2. 테스트 목표

### 2.1 핵심 목표

1. 카드와 액션 모드가 동일한 전투 상태를 사용하는지 검증한다.
2. 모드 전환 조건이 정확히 적용되는지 검증한다.
3. 상태 전환 중 입력 중복과 상태 손실이 없는지 검증한다.
4. 카드 전투와 액션 전투의 기본 루프가 독립적으로 정상 동작하는지 검증한다.
5. 전체 전투, 보상, 다음 전투, 보스, 클리어 흐름을 검증한다.
6. Chrome과 Edge Web 빌드에서 진행 차단 문제가 없는지 검증한다.
7. 주요 기능 수정 후 기존 기능이 깨지지 않았는지 회귀 테스트한다.

### 2.2 자동화 목표

가능한 기능 대부분을 자동화한다.

자동화 우선순위:

1. 공통 상태와 피해 처리
2. 모드 전환 조건
3. 카드 턴과 덱 처리
4. 전투 종료
5. 보상과 진행
6. 액션 충돌과 오브젝트 풀
7. UI 상태와 입력 맵
8. 예외 및 실패 조건

수동 테스트는 다음 항목에 집중한다.

- 조작감
- 시각적 전환 연출
- 탄막 가독성
- 사운드
- 브라우저별 입력
- 실제 Web 성능
- 전체 데모 플레이 경험

---

## 3. 테스트 환경

| 구분 | 환경 |
|---|---|
| 주 실행 환경 | Unity Editor |
| 자동화 도구 | Unity Test Framework |
| EditMode | 순수 C# 로직과 데이터 |
| PlayMode | Scene, MonoBehaviour, 입력, 충돌, UI |
| Web 수동 테스트 | PC Chrome, Edge |
| 입력 장치 | 키보드, 마우스 |
| 목표 플랫폼 | PC Web |
| 해상도 | 프로젝트 권장 해상도 및 창 크기 변경 |
| 빌드 유형 | Development Build, Release Candidate |

---

## 4. 테스트 계층

## 4.1 EditMode 테스트

Unity Scene이나 프레임 진행이 필요 없는 로직을 검증한다.

주요 대상:

- `PlayerState`
- `EnemyState`
- `BattleContext`
- `DeckRuntime`
- `CardRuntime`
- `WeaponRuntime`
- `DamageResolver`
- `CardEffectResolver`
- `StatusEffectService`
- `BattleModePolicy`
- 상태 전환 조건
- 보상 생성
- 전투 종료 판정

특징:

- 빠른 실행
- 높은 반복성
- 기능 구현 시 함께 작성
- 대부분의 성공·실패 조건 포함

## 4.2 PlayMode 테스트

Unity 오브젝트와 Scene 연결이 필요한 기능을 검증한다.

주요 대상:

- `Game.unity` 초기화
- Controller 연결
- 액션 이동
- 발사와 충돌
- 대시 무적
- 탄환 풀
- 카드 UI
- 입력 맵 전환
- 카메라 전환
- 불릿 타임
- 모드 전환 연출
- 전투 종료 후 UI
- Pause와 포커스 처리

## 4.3 수동 통합 테스트

자동화하기 어렵거나 플레이 감각이 중요한 부분을 검증한다.

- 마우스 조준 감각
- 대시 반응성
- 탄막 회피 가능성
- 카드 UI 가독성
- 불릿 타임 중 대상 선택
- 카메라 연출
- 피격과 사망 피드백
- 사운드
- 보스 난이도
- 전체 플레이 시간

## 4.4 Scene 단계별 검증 원칙

Scene 기반 기능은 다음 단계로 검증한다.

```text
필요 시 현재 Game.unity 기반 작업별 임시 Scene
→ 기능 단위 PlayMode 테스트
→ 승인된 Game.unity 반영 또는 기존 배선 사용 확인
→ Game.unity Smoke Test
→ 사용자 요청 시 PC Web 빌드 테스트
```

규칙:

- 순수 C# 기능은 개발 Scene 없이 EditMode 테스트와 기존 `Game.unity` 진입 경로 검증을 사용한다.
- Scene 연결이 필요한 경우에만 루트 총괄이 현재 `Game.unity` 기반 임시 Scene을 만들고 단일 소유한다.
- 특수 Dev Scene의 테스트는 해당 하네스 목적만 증명하며 최종 통합 통과로 간주하지 않는다.
- 직렬화 배선 변경이 없으면 무의미한 `Game.unity` 저장이나 Scene diff를 만들지 않는다.
- 개발용 Scene의 디버그 오브젝트가 `Game.unity`에 포함되지 않았는지 통합 테스트에서 확인한다.
- 통합 후에는 Scene 참조 누락, 중복 Controller, 중복 EventSystem, 중복 Camera, 테스트 전용 오브젝트 잔존 여부를 검사한다.

## 4.5 Web 빌드 테스트

Unity Editor와 Web 런타임 차이를 검증한다.

- 브라우저 입력
- 화면 좌표
- 오디오 재생
- 포커스 상실
- 메모리 사용
- 로딩
- 프레임 안정성
- 외부 배포 URL

---

## 5. 테스트 ID 규칙

```text
<영역>-<유형>-<번호>
```

영역:

```text
CORE   공통 상태
DMG    피해
CARD   카드
ACT    액션
MODE   모드 전환
STATE  상태 머신
ENEMY  적
POOL   오브젝트 풀
REWARD 보상
FLOW   게임 진행
UI     UI
WEB    Web 빌드
REG    회귀
```

유형:

```text
E EditMode
P PlayMode
M Manual
W Web
```

예:

```text
MODE-E-001
CARD-P-003
WEB-W-005
```

---

## 6. 자동화 테스트 작성 원칙

### 6.1 기능과 테스트 동시 작성

핵심 로직은 구현 완료 후 별도로 테스트를 추가하지 않는다.

다음 작업은 같은 작업 단위로 처리한다.

```text
기능 구현
→ 정상 조건 테스트
→ 실패 조건 테스트
→ 경계값 테스트
→ 커밋
```

### 6.2 Given-When-Then

테스트 이름과 구조는 가능한 다음 형식을 따른다.

```text
Given_상태
When_행동
Then_기대결과
```

예:

```csharp
EnterActionMode_WhenElapsedTimeIsLessThan20Seconds_ReturnsFalse()
```

### 6.3 테스트 독립성

- 실행 순서에 의존하지 않는다.
- 전역 Singleton 상태를 공유하지 않는다.
- 테스트 종료 시 생성 오브젝트를 정리한다.
- 랜덤 테스트는 Seed를 고정한다.
- 시간 기반 테스트는 실제 20초를 기다리지 않고 주입 가능한 시간 값을 사용한다.

### 6.4 실패 메시지

테스트 실패 시 원인을 알 수 있도록 구체적인 메시지를 사용한다.

---

## 7. 공통 상태 테스트

## 7.1 `PlayerState`

| ID | 테스트 | 기대 결과 |
|---|---|---|
| CORE-E-001 | 초기 체력 생성 | 현재 체력이 최대 체력과 동일 |
| CORE-E-002 | 피해 적용 | 피해량만큼 체력 감소 |
| CORE-E-003 | 과도한 피해 | 체력이 0 아래로 내려가지 않음 |
| CORE-E-004 | 회복 | 회복량만큼 체력 증가 |
| CORE-E-005 | 과도한 회복 | 최대 체력 초과 없음 |
| CORE-E-006 | 체력 0 | `IsDead == true` |
| CORE-E-007 | 체력 변경 이벤트 | 변경 시 이벤트 1회 발생 |
| CORE-E-008 | 0 피해 | 체력 변화 없음 |
| CORE-E-009 | 음수 피해 | 거부 또는 예외 정책 일치 |

## 7.2 `EnemyState`

| ID | 테스트 | 기대 결과 |
|---|---|---|
| CORE-E-010 | 적 상태 생성 | 데이터의 최대 체력 적용 |
| CORE-E-011 | 카드 피해 | 체력 감소 |
| CORE-E-012 | 총알 피해 | 같은 체력 값 감소 |
| CORE-E-013 | 사망 처리 | 사망 이벤트 1회 |
| CORE-E-014 | 사망 후 추가 피해 | 중복 사망 이벤트 없음 |
| CORE-E-015 | 상태 이상 목록 | 적용·제거 정상 |

## 7.3 `BattleContext`

| ID | 테스트 | 기대 결과 |
|---|---|---|
| CORE-E-020 | 전투 초기화 | 플레이어와 적 목록 연결 |
| CORE-E-021 | 선택 대상 지정 | 유효 적만 지정 |
| CORE-E-022 | 사망 적 선택 | 거부 |
| CORE-E-023 | 모드 변경 | 현재 모드 갱신 |
| CORE-E-024 | 전투 종료 | 결과가 한 번만 확정 |
| CORE-E-025 | 실제 생존 적 0·미소환 예약 0 | 승리 조건 true |
| CORE-E-026 | 일부 적 생존 또는 미소환 예약 존재 | 승리 조건 false |
| CORE-E-027 | 플레이어와 마지막 실제 적 동시 사망 | 예약 수와 무관하게 패배 우선, 결과 1회 확정 |

---

## 8. 피해 처리 테스트

## 8.1 공통 피해 경로

| ID | 테스트 | 기대 결과 |
|---|---|---|
| DMG-E-001 | 카드 피해 요청 | `DamageResolver`를 통해 적용 |
| DMG-E-002 | 총알 피해 요청 | 동일 Resolver를 통해 적용 |
| DMG-E-003 | 방어도 존재 | 방어도 우선 차감 |
| DMG-E-004 | 방어도보다 큰 피해 | 남은 피해만 체력에 적용 |
| DMG-E-005 | 피해 0 | 체력 변화 없음 |
| DMG-E-006 | 여러 타격 | 타격 수만큼 개별 처리 |
| DMG-E-007 | 마지막 타격 사망 | 사망 이벤트 1회 |
| DMG-E-008 | 상태 이상 동반 | 피해 후 상태 적용 |
| DMG-E-009 | 잘못된 대상 | 안전 실패 |

## 8.2 공유 체력 핵심 테스트

```text
Given 적 체력 100
When 카드 피해 40
Then 적 체력 60

When 액션 총알 피해 10
Then 같은 EnemyState의 체력 50

When 카드 모드로 복귀
Then 카드 UI에서도 체력 50
```

자동화 ID:

```text
DMG-P-010
```

---

## 9. 카드 시스템 테스트

## 9.1 덱과 손패

| ID | 테스트 | 기대 결과 |
|---|---|---|
| CARD-E-001 | 전투 시작 드로우 | 손패 5장 |
| CARD-E-002 | 덱 5장 미만 | 버린 카드 셔플 후 보충 |
| CARD-E-003 | 덱과 버린 카드 부족 | 가능한 수만 드로우 |
| CARD-E-004 | 카드 사용 | 손패에서 제거 |
| CARD-E-005 | 카드 사용 후 | 버린 카드 덱 이동 |
| CARD-E-006 | 턴 종료 | 남은 손패 버림 |
| CARD-E-007 | 셔플 | 카드 수 보존 |
| CARD-E-008 | 중복 카드 | 개별 인스턴스로 처리 |
| CARD-E-009 | 소멸 카드 | 버린 카드가 아닌 소멸 덱 이동 |

소멸 카드가 MVP에서 제외되면 해당 테스트는 보류한다.

## 9.2 에너지

| ID | 테스트 | 기대 결과 |
|---|---|---|
| CARD-E-020 | 턴 시작 | 에너지 최대값으로 회복 |
| CARD-E-021 | 비용 1 카드 | 에너지 1 감소 |
| CARD-E-022 | 비용 3 카드 | 에너지 3 감소 |
| CARD-E-023 | 에너지 부족 | 카드 사용 실패 |
| CARD-E-024 | 사용 실패 | 에너지 변화 없음 |
| CARD-E-025 | 비용 0 카드 | 에너지 변화 없음 |
| CARD-E-026 | 액션 전환 | 에너지 3 차감 |
| CARD-E-027 | 전환 실패 | 에너지 차감 없음 |

## 9.3 카드 효과

| ID | 테스트 | 기대 결과 |
|---|---|---|
| CARD-E-030 | 공격 카드 | 대상 체력 감소 |
| CARD-E-031 | 방어 카드 | 플레이어 방어도 증가 |
| CARD-E-032 | 드로우 카드 | 손패 증가 |
| CARD-E-033 | 상태 이상 카드 | 대상에게 상태 적용 |
| CARD-E-034 | 비선택 적 대상 카드 요청 | 사용 불가 또는 안전 실패 |
| CARD-E-035 | 대상 없음 | 사용 불가 또는 안전 실패 |
| CARD-E-036 | 적 사망 카드 사용 | 대상 검증 실패 |
| CARD-E-037 | 할로포인트 탄 정상 사용 | 공격 피해 3 후 대상 생존 시 Slow 1 적용, 에너지 차감과 카드 이동 각 1회 |
| CARD-E-037A | 할로포인트 탄으로 적용한 Slow 1 | 카드 모드 적 행동 1회 또는 액션 모드 활성 시간 3초 유지 |
| CARD-E-038 | 잘못된 상태 ID·0 이하 지속시간 | 안전 실패하고 에너지·카드 영역·상태 불변 |
| CARD-E-039 | 0 피해 경계값 | 기본 피해 1에 둔화 적용 시 최종 피해 0, Block·체력 불변, 공격 시도 이벤트 1회 |
| CARD-P-040 | 둔화 HUD | 선택 적의 둔화, 남은 턴, 감소된 의도가 즉시 표시 |

## 9.4 카드 턴

| ID | 테스트 | 기대 결과 |
|---|---|---|
| CARD-E-040 | 카드 모드 진입 | 완료 턴 0 |
| CARD-E-041 | 첫 턴 종료 | 완료 턴 1 |
| CARD-E-042 | 두 번째 턴 종료 | 완료 턴 2 |
| CARD-E-043 | 세 번째 턴 종료 | 완료 턴 3 |
| CARD-E-044 | 적 행동 처리 전 | 턴 수 증가하지 않음 |
| CARD-E-045 | 적 행동 완료 후 | 턴 수 1 증가 |
| CARD-E-046 | 카드 모드 재진입 | 완료 턴 0 초기화 |

---

## 10. 액션 시스템 테스트

## 10.1 이동과 조준

| ID | 테스트 | 형태 | 기대 결과 |
|---|---|---|---|
| ACT-P-001 | 이동 입력 | PlayMode | 캐릭터 위치 변화 |
| ACT-P-002 | 입력 없음 | PlayMode | 위치 유지 |
| ACT-P-003 | 대각선 이동 | PlayMode | 속도 정규화 |
| ACT-P-004 | 조준 입력 | PlayMode | 무기 방향 갱신 |
| ACT-P-005 | 카드 모드 | PlayMode | 액션 이동 입력 무시 |
| ACT-P-006 | 전환 상태 | PlayMode | 이동 불가 |

## 10.2 사격

| ID | 테스트 | 기대 결과 |
|---|---|---|
| ACT-P-010 | 발사 입력 | 탄환 활성화 |
| ACT-P-011 | 발사 쿨다운 | 연속 과발사 차단 |
| ACT-P-012 | 탄환 적 충돌 | 적 피해 |
| ACT-P-013 | 탄환 벽 충돌 | 풀 반환 |
| ACT-P-014 | 탄환 수명 종료 | 풀 반환 |
| ACT-P-015 | 카드 모드 | 발사 입력 무시 |
| ACT-P-016 | 적 사망 후 | 추가 피해 처리 정책 일치 |

## 10.3 대시

| ID | 테스트 | 기대 결과 |
|---|---|---|
| ACT-P-020 | 대시 입력 | 대시 시작 |
| ACT-P-021 | 대시 중 탄환 충돌 | 피해 없음 |
| ACT-P-022 | 대시 종료 후 충돌 | 피해 적용 |
| ACT-P-023 | 쿨다운 중 대시 | 실패 |
| ACT-P-024 | 카드 모드 | 대시 입력 무시 |

## 10.4 적 탄막

| ID | 테스트 | 기대 결과 |
|---|---|---|
| ACT-P-030 | 적 패턴 실행 | 탄환 생성 |
| ACT-P-031 | 탄환 플레이어 충돌 | 플레이어 피해 |
| ACT-P-032 | 같은 탄환 중복 충돌 | 중복 피해 없음 |
| ACT-P-033 | 전투 종료 | 모든 탄환 비활성화 |
| ACT-P-034 | 카드 모드 진입 | 탄환 처리 정책 일치 |
| ACT-P-035 | Pause | 탄환 이동 정지 |

---

## 11. 오브젝트 풀 테스트

| ID | 테스트 | 기대 결과 |
|---|---|---|
| POOL-E-001 | 초기화 | 지정 수량 생성 |
| POOL-P-002 | Spawn | 비활성 객체 재사용 |
| POOL-P-003 | Despawn | 풀로 반환 |
| POOL-P-004 | 반복 발사 | 객체 수 불필요 증가 없음 |
| POOL-P-005 | 풀 부족 | 정책에 따라 확장 또는 실패 |
| POOL-P-006 | 확장 | 경고 로그 기록 |
| POOL-P-007 | 전투 종료 | 모든 활성 객체 반환 |
| POOL-P-008 | 재사용 | 이전 속도·대상·상태 초기화 |
| POOL-P-009 | 카드 전환 | 적 탄환 정리 정책 적용 |

성능 테스트:

```text
적 탄환 200개 이상 반복 활성화/반환
→ 예외 없음
→ 누수 없음
→ 심각한 프레임 저하 없음
```

---

## 12. 모드 전환 테스트

## 12.1 액션 → 카드

| ID | 조건 | 기대 결과 |
|---|---|---|
| MODE-E-001 | 경과 19.99초 | 진입 불가 |
| MODE-E-002 | 경과 20.00초 | 시간 조건 통과 |
| MODE-E-003 | 경과 20초 이상, 적 없음 | 진입 불가 |
| MODE-E-004 | 경과 20초 이상, 적 존재 | 대상 선택 진입 |
| MODE-E-005 | 플레이어 사망 | 진입 불가 |
| MODE-E-006 | 전환 중 | 요청 거부 |
| MODE-E-007 | 전투 종료 중 | 요청 거부 |
| MODE-E-008 | 경과 0초, 적 존재, 다음 1회 면제 보유 | 시간 조건 통과 |
| MODE-E-009 | 경과 0초, 적 없음 또는 전환 중, 면제 보유 | 진입 불가 |
| MODE-E-010 | 면제 Grant·Consume 반복 | 멱등 동작, 성공 진입 1회만 면제 |

PlayMode:

| ID | 테스트 | 기대 결과 |
|---|---|---|
| MODE-P-010 | 진입 요청 | 불릿 타임 활성 |
| MODE-P-011 | 대상 후보 | 반경 내 적만 표시 |
| MODE-P-012 | 대상 선택 | `ModeTransitionToCard` |
| MODE-P-013 | 선택 취소 | `ActionMode` 복귀 |
| MODE-P-014 | 대상 사망 | 후보 재평가 |
| MODE-P-015 | 후보 모두 제거 | `ActionMode` 복귀 |
| MODE-P-016 | 전환 완료 | 카드 입력만 활성 |
| MODE-P-017 | 전환 완료 | 액션 입력 비활성 |
| MODE-P-018 | 전환 후 | 액션 경과 시간 측정 종료 |
| MODE-P-019 | 불릿 타임 종료 | 시간 배율 정상 복구 |
| MODE-P-019A | 카드 모드 진입 완료 | 활성 탄환과 적 패턴 상태 보존 및 정지 |
| MODE-P-019B | 카드 모드 진입 완료 | 비선택 적 전부 정지 |
| MODE-P-019C | 방 첫 전투, 경과 20초 미만 | 실제 TAB 요청으로 대상 선택 진입 |
| MODE-P-019D | 면제 보유 후 카드 모드 진입 성공 | 면제 소비 |
| MODE-P-019E | 면제 보유 후 대상 선택 취소 또는 세션 시작 실패 | 면제 보존 |
| MODE-P-019F | 면제 없는 수동 액션 복귀, 경과 20초 미만 | 재진입 불가 |
| MODE-P-019G | 면제 보유 중 카드 진입 힌트 갱신 | 시간은 `ready`, 생존 후보가 있을 때 TAB 진입 안내 |

## 12.2 카드 → 액션

| ID | 조건 | 기대 결과 |
|---|---|---|
| MODE-E-020 | 완료 턴 0 | 전환 불가 |
| MODE-E-021 | 완료 턴 1 | 전환 불가 |
| MODE-E-022 | 완료 턴 2 | 전환 불가 |
| MODE-E-023 | 완료 턴 3, 에너지 3 | 전환 가능 |
| MODE-E-024 | 완료 턴 3, 에너지 2 | 전환 불가 |
| MODE-E-025 | 완료 턴 4 이상 | 전환 가능 |
| MODE-E-026 | 적 행동 처리 중 | 전환 불가 |
| MODE-E-027 | 전환 중 | 요청 거부 |

PlayMode:

| ID | 테스트 | 기대 결과 |
|---|---|---|
| MODE-P-030 | 성공 요청 | 에너지 3 차감 |
| MODE-P-031 | 실패 요청 | 에너지 유지 |
| MODE-P-032 | 전환 완료 | 액션 입력 활성 |
| MODE-P-033 | 전환 완료 | 카드 입력 비활성 |
| MODE-P-034 | 전환 완료 | 액션 시간 0부터 시작 |
| MODE-P-035 | 상태 유지 | 적 체력 유지 |
| MODE-P-036 | 상태 유지 | 플레이어 체력 유지 |
| MODE-P-037 | 상태 유지 | 상태 이상 유지 |
| MODE-P-038 | 선택 적 사망, 다른 적 생존 | 에너지 비용 없이 액션 자동 복귀 |
| MODE-P-039 | 카드 모드에서 선택 적 사망, 다른 적 생존 | 액션 시간 0, 다음 카드 진입 1회 면제 |
| MODE-P-039A | 카드 모드에서 마지막 적 사망 | Victory 우선, 면제 미부여 |

## 12.3 중복 전환

| ID | 테스트 | 기대 결과 |
|---|---|---|
| MODE-P-040 | 전환 버튼 연속 입력 | 전환 1회 |
| MODE-P-041 | 양방향 요청 동시 발생 | 하나만 처리 |
| MODE-P-042 | 전환 중 Pause | 안전 정지 |
| MODE-P-043 | 전환 중 적 사망 | 전투 종료 우선 |
| MODE-P-044 | 전환 중 플레이어 사망 | GameOver 우선 |

---

## 13. 불릿 타임 테스트

| ID | 테스트 | 기대 결과 |
|---|---|---|
| MODE-P-050 | 대상 선택 진입 | 시간 배율 감소 |
| MODE-P-051 | UI 입력 | 정상 속도로 동작 |
| MODE-P-052 | 적 탄환 | 느려짐 |
| MODE-P-053 | 선택 취소 | 정상 시간 복구 |
| MODE-P-054 | 선택 성공 | 전환 정책에 따라 복구 |
| MODE-P-055 | Pause 진입 | Pause 우선 |
| MODE-P-056 | GameOver | 시간 배율 정상화 |
| MODE-P-057 | 예외적 종료 | 시간 배율 정상화 |

---

## 14. 상태 머신 테스트

## 14.1 정상 전환

| ID | 현재 상태 | 조건 | 다음 상태 |
|---|---|---|---|
| STATE-E-001 | `BattleInitializing` | 초기화 완료 | `ActionMode` |
| STATE-E-002 | `ActionMode` | 카드 진입 승인 | `CardTargetSelection` |
| STATE-E-003 | `CardTargetSelection` | 대상 선택 | `ModeTransitionToCard` |
| STATE-E-004 | `ModeTransitionToCard` | 전환 완료 | `CardMode` |
| STATE-E-005 | `CardMode` | 액션 진입 승인 | `ModeTransitionToAction` |
| STATE-E-006 | `ModeTransitionToAction` | 전환 완료 | `ActionMode` |
| STATE-E-007 | 전투 상태 | 실제 생존 적 0·미소환 예약 0 | `BattleResolving` |
| STATE-E-008 | `BattleResolving` | 일반 승리 | `BattleEnded` |
| STATE-E-009 | `BattleEnded` | 보상 존재 | `RewardGenerating` |

## 14.2 잘못된 전환

| ID | 테스트 | 기대 결과 |
|---|---|---|
| STATE-E-020 | 허용되지 않은 상태 전환 | 거부 |
| STATE-E-021 | 같은 상태 중복 진입 | 정책에 따라 무시 |
| STATE-E-022 | `Exit` 없이 전환 | 발생하지 않음 |
| STATE-E-023 | 전환 중 새 전환 | 거부 |
| STATE-E-024 | 전투 종료 후 모드 요청 | 거부 |

## 14.3 Enter/Exit 정리

| ID | 테스트 | 기대 결과 |
|---|---|---|
| STATE-P-030 | ActionMode Enter | 액션 입력 활성 |
| STATE-P-031 | ActionMode Exit | 액션 입력 비활성 |
| STATE-P-032 | CardMode Enter | 카드 UI 활성 |
| STATE-P-033 | CardMode Exit | 카드 UI 비활성 |
| STATE-P-034 | TargetSelection Exit | 불릿 타임 정리 |
| STATE-P-035 | BattleEnded Enter | 전투 입력 전체 차단 |

---

## 15. 적 시스템 테스트

| ID | 테스트 | 기대 결과 |
|---|---|---|
| ENEMY-E-001 | 행동 데이터 선택 | 유효 행동 반환 |
| ENEMY-E-002 | 가중치 행동 | Seed 기준 결과 재현 |
| ENEMY-E-003 | 카드 의도 | 데이터 수치와 일치 |
| ENEMY-P-004 | 액션 패턴 | 지정 탄막 실행 |
| ENEMY-P-005 | 카드 모드 진입 | 선택 적만 카드 행동 가능 |
| ENEMY-P-005A | 카드 모드 진입 | 비선택 적 이동·공격·탄막 정지 |
| ENEMY-P-005B | 액션 모드 복귀 | 비선택 적 같은 위치에서 재활성화 |
| ENEMY-P-006 | 액션 복귀 | 패턴 재시작 정책 일치 |
| ENEMY-P-007 | 적 사망 | AI와 충돌 비활성 |
| ENEMY-P-008 | 일반 적 11종 | 고유 카드 패턴 데이터와 액션 데이터 분리 사용 |
| ENEMY-P-009 | 보스 | 패턴 순환 정상 |
| ENEMY-P-010 | 보스 사망 | 클리어 흐름 진입 |

---

## 16. 상태 이상 테스트

필수 상태 이상 2종(둔화·화상)을 기준으로 작성한다.

| ID | 테스트 | 기대 결과 |
|---|---|---|
| CORE-E-040 | 상태 적용 | 목록 추가 |
| CORE-E-041 | 재적용 | 중첩 정책 일치 |
| CORE-E-042 | 지속 종료 | 제거 |
| CORE-E-043 | 카드 모드 효과 | 규칙에 맞게 처리 |
| CORE-E-044 | 액션 모드 효과 | 규칙에 맞게 처리 |
| CORE-E-045 | 모드 전환 | 상태 유지 |
| CORE-E-046 | 사망 시 | 불필요한 틱 중단 |
| CORE-E-047 | UI 이벤트 | 아이콘 갱신 |
| CORE-E-048 | 둔화 대상의 카드 모드 공격 | 기본 피해의 75%를 내림 처리해 적용 |
| CORE-E-049 | 둔화 재적용 | 남은 턴이 합산되고 감소율은 25% 유지 |
| CORE-E-050 | 마지막 지속 턴 처리 | 적 행동 후 둔화가 제거됨 |
| CORE-E-051 | 둔화 부분 진행 중 재적용 | 남은 지속시간 합산, 부분 진행도 보존, 상한 없음 |
| CORE-E-052 | 둔화 탄환 발사 | 발사 시점의 감소된 속도·피해를 스냅샷 |
| CORE-E-053 | 발사 후 둔화 종료·재적용 | 이미 발사된 탄환의 속도·피해 불변 |
| CORE-E-054 | 화상 재적용 | 적용량 합산, 최대 5, 부분 진행도 보존 |
| CORE-E-055 | 화상 틱 | 현재 중첩의 3배 피해 후 중첩 1 감소 |
| CORE-E-056 | 화염 방패와 적 공격 | 타격 반응 해결 후 같은 적 행동 종료 화상 첫 틱 |
| CORE-E-057 | 치명타와 화염 방패 반응 | 반응 해결 후 승패 확정, 동시 사망은 패배 |
| CORE-E-058 | 기존 화상 3인 공격자의 화염 방패 반응 | 화상 2를 더해 5로 제한, 행동 종료 피해 15 후 화상 4 |
| CORE-E-059 | 수명 2단위 Block에 수명 1 일반 Block 획득 | Block 값 증가, 기존 부분 진행과 남은 수명 2단위 유지 |

현재 필수 상태 이상은 둔화와 화상 2종이다. 대상이 적이면 기존 적 공격과
적 투사체 피해·속도 정책을, 대상이 플레이어이면 직접 피해 공격 카드와
새 플레이어 투사체 피해만 감소하고 속도는 유지하는 정책을 분리해 검증한다.
화상은 적 대상의 적 행동 종료 틱과 플레이어 대상의 플레이어 턴 종료
선발동, 액션 3초 단위, 최대 5중첩·부분 진행 보존과 Block 우선 흡수를 검증한다.

---

## 17. 전투 종료 테스트

| ID | 테스트 | 기대 결과 |
|---|---|---|
| FLOW-E-001 | 마지막 실제 적 카드 피해 사망, 예약 없음 | 승리 |
| FLOW-P-002 | 마지막 실제 적 총알 사망, 예약 없음 | 승리 |
| FLOW-E-003 | 상태 이상으로 마지막 실제 적 사망, 예약 없음 | 승리 |
| FLOW-P-004 | 액션 모드에서 적 일부 생존 | 전투 유지 |
| FLOW-P-004A | 카드 대상 적 사망, 다른 적 생존 | 액션 모드 자동 복귀 |
| FLOW-P-004B | 카드 대상 적 사망, 실제 생존 적·예약 모두 0 | 전투 승리 |
| FLOW-P-004C | 마지막 실제 적 사망, 미소환 예약 존재 | 승리·문 해제 차단 |
| FLOW-P-005 | 플레이어 사망 | GameOver |
| FLOW-P-006 | 전투 종료 | 입력 차단 |
| FLOW-E-007 | 화염 방패 반응 중 양측 치명 | 반응을 끝까지 해결한 뒤 패배 |
| FLOW-P-007 | 전투 종료 | 탄환 정리 |
| FLOW-P-008 | 전투 종료 | 적 AI 정지 |
| FLOW-P-009 | 승리 | 보상 화면 |
| FLOW-P-010 | 보스 승리·보상 완료 | FloorPortal 활성화, 진입 시 `TryCompleteCurrentFloor()` 정확히 1회와 Game reload; 다음 플레이 가능 층에서 이전 기록 확정 |
| FLOW-P-011 | 종료 이벤트 | 1회 발생 |
| FLOW-P-012 | 사망 후 피해 | 결과 변경 없음 |
| FLOW-E-013 | 플레이어와 마지막 적 동시 사망 | 플레이어 패배 |

---

## 18. 보상 테스트

## 18.1 생성

| ID | 테스트 | 기대 결과 |
|---|---|---|
| REWARD-E-001 | 보상 생성 | 후보 3개 |
| REWARD-E-002 | 카드 확률 | 설정된 가중치 적용 |
| REWARD-E-003 | 총기 확률 | 설정된 가중치 적용 |
| REWARD-E-004 | 고정 Seed | 동일 결과 재현 |
| REWARD-E-005 | 유효 데이터 부족 | 안전한 대체 처리 |
| REWARD-E-006 | 잘못된 데이터 | 오류 로그와 제외 |

확률 검증은 단일 실행 결과가 아니라 충분한 반복 샘플로 허용 오차 내 분포를 검사한다.
일반 전투의 각 슬롯은 독립적으로 카드 95%, 총기 5% 확률을 적용하므로
세 슬롯 모두 같은 유형이 등장할 수 있다. 보스 보상은 후보 5개 중 총기
후보 1개를 보장하고 나머지 4개에 같은 95%·5% 규칙을 적용한다.

## 18.2 선택과 적용

| ID | 테스트 | 기대 결과 |
|---|---|---|
| REWARD-P-010 | 하나 선택 | 1회 적용 |
| REWARD-P-011 | 중복 클릭 | 중복 적용 없음 |
| REWARD-P-012 | 카드 선택 | 덱에 추가 |
| REWARD-P-013 | 총기 선택 | 장비 상태 반영 |
| REWARD-P-014 | 선택 후 | 나머지 선택 불가 |
| REWARD-P-015 | 적용 완료 | 다음 방 진입 가능 |
| REWARD-P-016 | 둔화·화상 카드 설명 | 보상 슬롯에서는 TMP `<sprite>` 태그가 제거되고 한글 키워드·조사·수치는 유지 |
| REWARD-P-017 | 태그 없는 카드 설명 | 원본 설명 문자열을 그대로 표시 |
| REWARD-E-018 | 보상 슬롯 Prefab 시각 계약 | `RewardCandidateSlotView.prefab`이 `CardView.prefab`의 224×336 프레임·원화 영역·비용 배지·설명 패널·TMP 타이포그래피를 공유하고 상속 `CardView`는 비활성 |
| REWARD-E-019 | Game 보상 슬롯 배선 | `Game.unity`의 5개 슬롯과 `_slots` 배열이 모두 공용 Reward Variant를 순서대로 참조 |
| REWARD-P-018 | 현대 슬롯 재바인딩 | 카드→총기/제거→카드 전환에서 비용 배지·텍스트·원화가 잔상 없이 복구되고 클릭 1회당 최신 후보 1회만 전달 |
| REWARD-E-020 | 보스 보상 생성 | 후보 5개 생성, 총기 후보 1개 보장 |
| REWARD-P-021 | 보스 보상 선택 | 1개 적용 후 FloorPortal 활성화 |

---

## 19. 전체 게임 흐름 테스트

## 19.1 Editor 통합 자동화

가능한 범위에서 테스트 전용 Scene 또는 Fixture를 사용한다.

```text
FLOW-P-020
게임 초기화
→ 일반 전투 시작
→ 적 처치
→ 보상 선택
→ 다음 전투 진입
```

```text
FLOW-P-021
일반 전투 1
→ 보상
→ 일반 전투 2
→ 보상
→ 보스
→ 클리어
```

실제 입력 전체를 자동화하기 어렵다면 Controller API를 통해 상태를 진행하되, 각 Scene 연결은 PlayMode에서 검증한다.

## 19.2 핵심 수직 슬라이스

```text
REG-P-001
적 체력 100
→ 액션 모드 시작
→ 20초 조건 충족
→ 적 선택
→ 카드 모드 진입
→ 카드 피해 40
→ 적 체력 60
→ 카드 3턴 완료
→ 에너지 3 소비
→ 액션 모드 복귀
→ 총알 피해 10
→ 적 체력 50
→ 적 처치
→ 보상
```

이 테스트는 가장 중요한 자동화 회귀 테스트다.

---

## 20. UI 테스트

| ID | 테스트 | 기대 결과 |
|---|---|---|
| UI-P-001 | 체력 변경 | HUD 갱신 |
| UI-P-002 | 에너지 변경 | 카드 HUD 갱신 |
| UI-P-003 | 손패 변경 | 카드 View 수 갱신 |
| UI-P-004 | 적 의도 변경 | 표시 갱신 |
| UI-P-005 | 액션 20초 이전 | 카드 전환 UI 비활성 |
| UI-P-006 | 액션 20초 이후 | 카드 전환 UI 활성 |
| UI-P-007 | 카드 3턴 이전 | 액션 전환 버튼 비활성 |
| UI-P-008 | 카드 3턴 이후 | 조건부 활성 |
| UI-P-009 | 에너지 부족 | 비활성 또는 실패 표시 |
| UI-P-010 | 전환 중 | 모든 전투 버튼 비활성 |
| UI-P-011 | 보상 선택 | 하나만 선택 |
| UI-P-012 | GameOver | 전투 UI 비활성 |
| UI-P-013 | FloorPortal | Boss 보상 완료 전 비활성, 완료 후 활성 |

시각적 품질은 수동 테스트로 검증한다.

---

## 21. 입력 테스트

| ID | 테스트 | 기대 결과 |
|---|---|---|
| UI-P-020 | ActionMode | Action 입력 맵 활성 |
| UI-P-021 | CardMode | Card 입력 맵 활성 |
| UI-P-022 | Transition | Gameplay 입력 비활성 |
| UI-P-023 | Reward | UI 입력만 활성 |
| UI-P-024 | Pause | 전투 입력 비활성 |
| UI-P-025 | 빠른 연속 입력 | 중복 처리 없음 |
| UI-P-026 | 상태 변경 프레임 입력 | 잘못된 상태 명령 없음 |

---

## 22. Pause와 포커스 테스트

| ID | 테스트 | 기대 결과 |
|---|---|---|
| STATE-P-050 | 액션 중 Pause | 이동과 탄환 정지 |
| STATE-P-051 | 카드 중 Pause | 카드 입력 정지 |
| STATE-P-052 | 대상 선택 중 Pause | 선택 상태 보존 |
| STATE-P-053 | Resume | 이전 상태 복귀 |
| STATE-P-054 | 포커스 상실 | Pause 요청 |
| STATE-P-055 | 포커스 복귀 | 자동 전투 재개 없음 |
| STATE-P-056 | GameOver 중 포커스 | 결과 상태 유지 |

---

## 22.1 Scene 통합 보호 테스트

| ID | 테스트 | 기대 결과 |
|---|---|---|
| STATE-P-060 | 승인된 특수 Dev Scene 로드 | 명시된 하네스 목적의 필수 참조 정상 |
| STATE-P-061 | Game 기반 임시 Scene 로드 | 기준 Game 참조 보존과 작업별 추가 연결 정상 |
| STATE-P-062 | 임시 Scene 격리 검사 | 다른 작업의 통합 지점·최종 인수 증거로 사용되지 않음 |
| STATE-P-063 | Game Scene 최종 로드 | 필수 Controller와 HUD 참조 정상 |
| STATE-P-064 | Game Scene 중복 시스템 검사 | Camera, EventSystem, 주요 Controller 중복 없음 |
| STATE-P-065 | Game Scene 테스트 잔존물 검사 | Debug·Test 전용 오브젝트 없음 |
| REG-P-020 | Game 핵심 통합 흐름 | 액션→카드→액션 흐름 통과 |
| REG-P-021 | Game 통합 Smoke | 실제 Game Scene에서 핵심 흐름 통과 |

## 23. Web 빌드 테스트

## 23.1 브라우저

필수:

- 최신 안정 버전 Chrome
- 최신 안정 버전 Edge

권장:

- 다른 PC 1대 이상
- 다른 해상도 1개 이상

## 23.2 Web 테스트 케이스

| ID | 테스트 | 기대 결과 |
|---|---|---|
| WEB-W-001 | URL 접속 | 정상 로딩 |
| WEB-W-002 | 게임 시작 | `Game.unity` 진입 |
| WEB-W-003 | WASD | 정상 이동 |
| WEB-W-004 | 마우스 조준 | 화면 좌표 일치 |
| WEB-W-005 | 클릭 사격 | 정상 발사 |
| WEB-W-006 | 카드 UI 클릭 | 정확한 카드 선택 |
| WEB-W-007 | 창 크기 변경 | UI 깨짐 없음 |
| WEB-W-008 | 전체 화면 | 입력 좌표 정상 |
| WEB-W-009 | 탭 전환 | Pause |
| WEB-W-010 | 탭 복귀 | 명시적 재개 |
| WEB-W-011 | 오디오 | 정책에 따라 재생 |
| WEB-W-012 | 게임오버 | 재시작 가능 |
| WEB-W-013 | 클리어 | 메인 메뉴 이동 |
| WEB-W-014 | 새로고침 | 초기 상태 정상 |
| WEB-W-015 | 브라우저 콘솔 | 치명적 오류 없음 |

## 23.3 장시간 테스트

```text
WEB-W-020
10~20분 연속 플레이
→ 메모리 급증 없음
→ 탄환 풀 누수 없음
→ 입력 지연 누적 없음
→ 상태 전환 오류 없음
```

---

## 24. 성능 테스트

MVP에서 절대 수치보다 회귀 여부를 중점으로 본다.

### 24.1 측정 항목

- 평균 FPS
- 최저 FPS
- GC Alloc
- 활성 탄환 수
- 풀 확장 횟수
- 메모리 증가
- 전환 시 프레임 드롭
- 보스 탄막 프레임

### 24.2 테스트 상황

1. 일반 전투
2. 적 탄환 100개
3. 적 탄환 200개 이상
4. 플레이어 연속 사격
5. 불릿 타임 진입과 해제
6. 카드와 액션 반복 전환
7. 보스 패턴
8. 10분 플레이

### 24.3 실패 기준

- 진행이 불가능할 정도의 프레임 저하
- 전환 후 지속적인 성능 저하
- 탄환 수가 줄어도 메모리나 오브젝트 수가 회복되지 않음
- 반복 전환마다 활성 오브젝트 증가
- 브라우저 탭 크래시

---

## 25. 회귀 테스트 세트

## 25.1 Smoke Test

모든 기능 병합 후 실행한다.

```text
REG-P-010
1. Game Scene 로드
2. 플레이어와 적 초기화
3. 총알로 적 피해
4. 카드 모드 진입
5. 카드 사용
6. 액션 복귀
7. 적 처치
8. 보상 화면
```

목표 실행 시간:

- Editor 자동화: 수 분 이내
- 수동 Smoke: 5분 이내

## 25.2 Daily Regression

매일 작업 종료 전 실행한다.

- 전체 EditMode
- 핵심 PlayMode
- Smoke Test
- PC Web 빌드 실행
- Chrome 1회 플레이

## 25.3 Release Regression

기능 동결 이후 매일 실행한다.

```text
메인 메뉴
→ 전투 1
→ 카드·액션 전환
→ 보상
→ 전투 2
→ 보상
→ 보스
→ 게임오버 경로
→ 재시작
→ 보스 처치
→ 클리어
```

Chrome과 Edge에서 각각 수행한다.

---

## 26. 테스트 실행 시점

| 시점 | 실행 테스트 |
|---|---|
| 작은 로직 변경 | 관련 EditMode |
| 기능 완료 | 관련 EditMode + PlayMode |
| 브랜치 병합 전 | 전체 EditMode + 관련 PlayMode |
| `develop` 병합 후 | Smoke Test |
| 매일 종료 | Daily Regression, Web은 사용자 명시 요청 시 실행 |
| 마일스톤 Gate | 해당 Gate 전체 |
| 기능 동결 후 | 전체 자동화 + Release Regression |
| 제출 전 | 외부 URL 전체 플레이 |

---

## 27. 마일스톤별 테스트 Gate

## Gate A — 공통 상태

필수 통과:

- `CORE-E-*`
- `DMG-E-*`
- 체력 UI PlayMode
- 공유 체력 통합 테스트

## Gate B — 액션과 카드 독립 루프

필수 통과:

- `ACT-P-*`
- `CARD-E-*`
- 적 처치
- 플레이어 사망
- 덱 셔플

## Gate C — 모드 전환

필수 통과:

- `MODE-E-*`
- `MODE-P-*`
- `STATE-*`
- 불릿 타임
- 입력 맵
- 체력 유지

## Gate D — 게임 루프

필수 통과:

- `FLOW-*`
- `REWARD-*`
- 보스
- 게임오버
- 클리어

## Gate E — 제출

필수 통과:

- 전체 자동화
- Chrome
- Edge
- Release Regression
- 외부 URL
- P0 버그 0건
- 진행 차단 P1 버그 0건

---

## 28. 결함 심각도

## P0 — Blocker

- 게임 실행 불가
- Web 빌드 실패
- 전투 진행 불가
- 모드 전환 불가
- 공유 체력 손실
- 브라우저 크래시
- 클리어 또는 게임오버 불가

## P1 — Critical

- 피해 계산 오류
- 전환 조건 오류
- 입력 중복
- 보상 적용 오류
- 적 AI 또는 턴 정지
- 탄환 풀 누수
- UI와 실제 상태 불일치

## P2 — Major

- 일부 카드 오류
- 특정 총기 오류
- 일시적인 카메라 문제
- 사운드 누락
- 작은 성능 저하
- 비핵심 UI 문제

## P3 — Minor

- 텍스트 정렬
- 작은 VFX 문제
- 경미한 밸런스
- 오탈자

---

## 29. 버그 보고 형식

```markdown
## BUG-001 카드 전환 후 적 체력 초기화

심각도:
P0

환경:
Unity Editor / PlayMode

빌드 또는 커밋:
<commit hash>

사전 조건:
적 체력 100, 카드 전환 가능 상태

재현 절차:
1. 총알로 적에게 40 피해
2. 카드 모드 진입
3. 적 체력 확인

실제 결과:
적 체력이 100으로 표시됨

기대 결과:
적 체력 60 유지

재현율:
5/5

로그:
<관련 로그>

스크린샷 또는 영상:
<첨부>
```

---

## 30. 테스트 데이터와 Fixture

## 30.1 테스트 전용 데이터

테스트는 실제 게임 콘텐츠 변경에 과도하게 의존하지 않도록 전용 데이터를 사용한다.

예:

```text
TestCard_Damage6
TestCard_Block5
TestEnemy_Health100
TestWeapon_Damage10
TestStatus_Burn
```

## 30.2 Test Builder

권장 Builder:

```text
PlayerStateBuilder
EnemyStateBuilder
BattleContextBuilder
DeckBuilder
DamageRequestBuilder
```

목적:

- 테스트 준비 코드 감소
- 기본값 통일
- 테스트 의도 명확화

## 30.3 테스트 Scene

현재 기본 원칙은 4.4절을 따른다. 아래 `Development/` 목록은 기존 역사적 Scene이며
고정 테스트 단계가 아니다. 장기 보존되는 자동화 전용 Fixture Scene은 목적과 소유권을
명확히 하여 `Assets/Tests/Scenes/`에 둔다.

```text
Assets/Scenes/Development/
├── Dev_CoreCard.unity
├── Dev_ActionEnemy.unity
└── Dev_Integration.unity

Assets/Tests/Scenes/
├── BattleTestScene.unity
├── ActionTestScene.unity
├── CardTestScene.unity
└── FlowTestScene.unity
```

Scene YAML을 AI가 직접 편집하지 않는다.

필요 시 Editor Script 또는 사용자 Inspector 설정으로 구성한다.

---

## 31. 자동화 제외 또는 제한 항목

다음은 완전 자동화보다 수동 검증이 더 적절하다.

- 재미
- 조작감
- 카드 선택의 전략성
- 탄막 난이도
- 전환 연출 만족도
- 사운드 품질
- 시각적 가독성
- 실제 브라우저 체감 성능
- 여러 해상도에서의 최종 UI 품질

그러나 해당 기능의 상태 변경과 기본 동작은 가능한 한 PlayMode 테스트로 자동화한다.

---

## 32. 확정 규칙 전용 회귀 테스트

다음 규칙은 Pending이 아니며 필수 자동화 대상으로 관리한다.

### 카드 모드 1:1 격리 규칙

- 선택 적만 카드 행동 수행
- 비선택 적 이동·공격·탄막 정지
- 선택 적 사망 후 다른 적 생존 시 액션 자동 복귀
- 실제 생존 적과 미소환 예약이 모두 0일 때 전투 종료

관련 테스트:

```text
MODE-P-019B
MODE-P-038
ENEMY-P-005
ENEMY-P-005A
ENEMY-P-005B
FLOW-P-004A
FLOW-P-004B
```

### 카드 모드 진입 시 탄환

- 활성 탄환과 적 패턴 실행 상태를 보존하고 정지
- 액션 복귀 시 중단 지점부터 재개
- 전투 종료 시에만 풀로 반환

관련 테스트:

```text
ACT-P-034
POOL-P-009
MODE-P-019A
```

### 실제 Pending 테스트

다음 규칙만 확정 전까지 `Explicit` 또는 별도 Pending 카테고리로 관리한다.

- 무기 선택 UI·액션 공격 방식과 확정 직접 피해(권총 5, 소총 8,
  화염방사기 3) 및 실제 탄약·연사·분사 밸런스

---

## 33. 테스트 코드 폴더 구조

```text
Assets/Tests/
├── EditMode/
│   ├── Core/
│   ├── Damage/
│   ├── Cards/
│   ├── BattleMode/
│   ├── StateMachine/
│   ├── Rewards/
│   └── Fixtures/
│
├── PlayMode/
│   ├── Action/
│   ├── Cards/
│   ├── BattleMode/
│   ├── UI/
│   ├── Flow/
│   ├── Pooling/
│   └── Fixtures/
│
└── Scenes/
```

---

## 34. 제출 전 최종 체크리스트

### 자동화

- [ ] 전체 EditMode 통과
- [ ] 전체 PlayMode 통과
- [ ] 핵심 수직 슬라이스 통과
- [ ] 실패하거나 무시된 핵심 테스트 없음
- [ ] Pending 테스트 사유 기록

### Editor

- [ ] Console 오류 없음
- [ ] 경고 검토
- [ ] 일반 전투 2회
- [ ] 보스
- [ ] 게임오버
- [ ] 재시작
- [ ] 클리어

### Web

- [ ] Chrome
- [ ] Edge
- [ ] 외부 URL
- [ ] 키보드
- [ ] 마우스
- [ ] 창 크기 변경
- [ ] 포커스 상실
- [ ] 오디오
- [ ] 브라우저 콘솔
- [ ] 10분 이상 플레이

### 릴리스

- [ ] P0 0건
- [ ] 진행 차단 P1 0건
- [ ] 제출 URL 확인
- [ ] 백업 빌드 보관
- [ ] Git 태그 또는 커밋 기록

---


## 35. 테스트 코드 구현 규칙

> 이 문서의 샘플 클래스명은 테스트 구조를 설명하기 위한 예시다. 실제 구현에서는 `TECH_ARCHITECTURE.md`에 확정된 클래스명과 책임을 우선한다.

## 35.1 테스트 파일명

테스트 파일은 기본적으로 다음 형식을 사용한다.

```text
<대상 클래스명>Tests.cs
```

예:

```text
PlayerStateTests.cs
EnemyStateTests.cs
DamageResolverTests.cs
DeckRuntimeTests.cs
BattleModePolicyTests.cs
ProjectilePoolTests.cs
BattleFlowTests.cs
```

하나의 테스트 파일에는 원칙적으로 하나의 주요 대상 클래스 또는 하나의 명확한 기능 영역만 포함한다.

다음처럼 서로 관련이 없는 기능을 하나의 테스트 파일에 함께 작성하지 않는다.

```text
PlayerStateAndRewardAndProjectileTests.cs
```

## 35.2 테스트 메서드 이름

테스트 메서드는 다음 형식 중 하나를 사용한다.

```text
<대상메서드>_When<조건>_<기대결과>
```

또는:

```text
Given<사전조건>_When<행동>_Then<기대결과>
```

예:

```csharp
ApplyDamage_WhenDamageIsGreaterThanHealth_HealthBecomesZero()

CanEnterCardMode_WhenElapsedTimeIsLessThan20Seconds_ReturnsFalse()

GivenThreeCompletedTurns_WhenEnergyIsThree_ThenActionModeCanBeEntered()
```

테스트 이름만 읽어도 실패한 규칙을 알 수 있어야 한다.

## 35.3 기본 테스트 구조

테스트는 Arrange, Act, Assert 순서로 작성한다.

```csharp
[Test]
public void ApplyDamage_WhenHealthIs100AndDamageIs40_HealthBecomes60()
{
    // Arrange
    var enemy = new EnemyState(maxHealth: 100);

    // Act
    enemy.ApplyDamage(40);

    // Assert
    Assert.That(enemy.CurrentHealth, Is.EqualTo(60));
}
```

각 테스트는 하나의 핵심 동작만 검증한다.

하나의 테스트에서 지나치게 많은 규칙을 동시에 확인하지 않는다.

## 35.4 EditMode 테스트 규칙

EditMode 테스트는 다음과 같은 순수 로직에 사용한다.

- 체력과 피해
- 카드 비용
- 드로우와 셔플
- 에너지
- 상태 전환 조건
- 20초 제한
- 3턴 제한
- 전투 종료 판정
- 보상 생성
- 상태 이상 계산

기본 어트리뷰트:

```csharp
[Test]
```

여러 경계값을 검사할 때는 `TestCase`를 사용한다.

```csharp
using NUnit.Framework;

public sealed class BattleModePolicyTests
{
    [TestCase(0f, false)]
    [TestCase(19.99f, false)]
    [TestCase(20f, true)]
    [TestCase(25f, true)]
    public void CanEnterCardMode_DependsOnElapsedTime(
        float elapsedSeconds,
        bool expected)
    {
        var policy = new BattleModePolicy();

        bool result = policy.CanEnterCardMode(
            elapsedSeconds: elapsedSeconds,
            candidateCount: 1,
            isTransitioning: false,
            isPlayerDead: false,
            isBattleResolving: false);

        Assert.That(result, Is.EqualTo(expected));
    }
}
```

## 35.5 PlayMode 테스트 규칙

PlayMode 테스트는 Unity 프레임, `GameObject`, `MonoBehaviour`, Collider, UI, Scene 연결이 필요한 기능에 사용한다.

기본 어트리뷰트:

```csharp
[UnityTest]
```

반환형:

```csharp
IEnumerator
```

예:

```csharp
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class ProjectilePoolTests
{
    private GameObject _root;
    private ProjectilePool _pool;

    [SetUp]
    public void SetUp()
    {
        _root = new GameObject("ProjectilePool_TestRoot");
        _pool = _root.AddComponent<ProjectilePool>();
        _pool.Initialize(initialSize: 10);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_root);
    }

    [UnityTest]
    public IEnumerator DespawnedProjectile_IsReused()
    {
        Projectile first = _pool.Spawn();
        _pool.Despawn(first);

        yield return null;

        Projectile second = _pool.Spawn();

        Assert.That(second, Is.SameAs(first));
    }
}
```

## 35.6 생성 오브젝트 정리

테스트가 생성한 객체는 반드시 정리한다.

- EditMode의 임시 `ScriptableObject`
- 테스트용 `GameObject`
- 임시 Prefab 인스턴스
- 이벤트 구독
- 변경한 `Time.timeScale`
- 테스트용 Scene 오브젝트

기본적으로 `TearDown` 또는 `UnityTearDown`을 사용한다.

```csharp
[TearDown]
public void TearDown()
{
    if (_createdObject != null)
    {
        Object.DestroyImmediate(_createdObject);
    }

    Time.timeScale = 1f;
}
```

테스트 종료 후 상태가 남아 다른 테스트에 영향을 주어서는 안 된다.

## 35.7 실제 시간 대기 금지

20초 전환 제한을 검증하기 위해 테스트에서 실제 20초를 기다리지 않는다.

금지 예:

```csharp
yield return new WaitForSeconds(20f);
```

권장 예:

```csharp
bool result = policy.CanEnterCardMode(
    elapsedSeconds: 20f,
    candidateCount: 1,
    isTransitioning: false,
    isPlayerDead: false,
    isBattleResolving: false);
```

시간 측정 로직은 가능한 한 다음처럼 분리한다.

```csharp
public sealed class BattleModePolicy
{
    public bool CanEnterCardMode(
        float elapsedSeconds,
        int candidateCount,
        bool isTransitioning,
        bool isPlayerDead,
        bool isBattleResolving)
    {
        return elapsedSeconds >= 20f
            && candidateCount > 0
            && !isTransitioning
            && !isPlayerDead
            && !isBattleResolving;
    }
}
```

Unity `Time` 값이 반드시 필요한 시스템은 시간 공급자를 사용한다.

```csharp
public interface ITimeProvider
{
    float DeltaTime { get; }
    float UnscaledDeltaTime { get; }
}
```

런타임 구현:

```csharp
public sealed class UnityTimeProvider : ITimeProvider
{
    public float DeltaTime => Time.deltaTime;
    public float UnscaledDeltaTime => Time.unscaledDeltaTime;
}
```

테스트 구현:

```csharp
public sealed class FakeTimeProvider : ITimeProvider
{
    public float DeltaTime { get; set; }
    public float UnscaledDeltaTime { get; set; }
}
```

## 35.8 랜덤 테스트 규칙

보상 생성과 적 행동 선택처럼 랜덤이 포함되는 기능은 재현 가능해야 한다.

다음 중 하나를 사용한다.

- 고정 Seed
- `IRandomProvider`
- 테스트용 Fake Random

```csharp
public interface IRandomProvider
{
    int Range(int minInclusive, int maxExclusive);
    float Value { get; }
}
```

테스트에서 Unity 전역 랜덤 상태에 직접 의존하지 않는다.

예:

```csharp
public sealed class FixedRandomProvider : IRandomProvider
{
    private readonly float _value;

    public FixedRandomProvider(float value)
    {
        _value = value;
    }

    public int Range(int minInclusive, int maxExclusive)
    {
        return minInclusive;
    }

    public float Value => _value;
}
```

확률 분포 검증 시에는 충분한 반복 횟수와 허용 오차를 사용한다.

단일 랜덤 결과만으로 95%와 5% 확률이 정확하다고 판정하지 않는다.

## 35.9 테스트 데이터 규칙

자동화 테스트는 실제 게임 밸런스 데이터에 과도하게 의존하지 않는다.

권장 테스트 데이터:

```text
TestEnemy_Health100
TestCard_Damage40
TestCard_Block5
TestWeapon_Damage10
TestStatus_Burn
TestRewardTable_Default
```

테스트 데이터의 목적은 규칙 검증이며 실제 밸런스 검증이 아니다.

실제 콘텐츠 데이터 변경으로 핵심 로직 테스트가 불필요하게 실패하지 않도록 한다.

## 35.10 Builder와 Fixture

반복되는 테스트 준비 코드는 Builder 또는 Fixture로 분리한다.

예:

```csharp
public sealed class EnemyStateBuilder
{
    private int _maxHealth = 100;

    public EnemyStateBuilder WithMaxHealth(int maxHealth)
    {
        _maxHealth = maxHealth;
        return this;
    }

    public EnemyState Build()
    {
        return new EnemyState(_maxHealth);
    }
}
```

사용:

```csharp
EnemyState enemy = new EnemyStateBuilder()
    .WithMaxHealth(100)
    .Build();
```

권장 Builder:

```text
PlayerStateBuilder
EnemyStateBuilder
BattleContextBuilder
DeckRuntimeBuilder
DamageRequestBuilder
RewardTableBuilder
```

Builder는 테스트 가독성을 높이는 범위에서만 사용한다.

단순한 객체 하나를 만들기 위해 불필요한 Builder를 추가하지 않는다.

## 35.11 이벤트 테스트

이벤트는 발생 여부와 횟수를 함께 검증한다.

```csharp
[Test]
public void ApplyDamage_WhenHealthChanges_RaisesHealthChangedOnce()
{
    var enemy = new EnemyState(maxHealth: 100);
    int eventCount = 0;
    int receivedHealth = -1;

    enemy.HealthChanged += health =>
    {
        eventCount++;
        receivedHealth = health;
    };

    enemy.ApplyDamage(40);

    Assert.That(eventCount, Is.EqualTo(1));
    Assert.That(receivedHealth, Is.EqualTo(60));
}
```

특히 다음 이벤트의 중복 발생을 검사한다.

- 사망 이벤트
- 전투 종료 이벤트
- 보상 선택 이벤트
- 상태 전환 완료 이벤트

## 35.12 예외와 로그 테스트

잘못된 데이터나 필수 참조 누락이 예상되는 경우 다음을 명확히 결정한다.

- 예외 발생
- 요청 거부
- 오류 로그
- 경고 로그
- 안전한 기본값 사용

Unity 로그를 검증할 때는 `LogAssert`를 사용한다.

```csharp
using UnityEngine;
using UnityEngine.TestTools;

[Test]
public void Initialize_WhenDataIsMissing_LogsError()
{
    LogAssert.Expect(
        LogType.Error,
        "EnemyData is required.");

    var controller = new GameObject("Enemy").AddComponent<EnemyController>();
    controller.Initialize(null);
}
```

예상하지 않은 오류 로그가 발생하면 PlayMode 테스트가 실패하도록 유지한다.

## 35.13 부동소수점 비교

실수 값은 직접 동일 비교하지 않는다.

금지:

```csharp
Assert.That(actual, Is.EqualTo(0.3f));
```

권장:

```csharp
Assert.That(actual, Is.EqualTo(0.3f).Within(0.0001f));
```

적용 대상:

- 시간
- 위치
- 속도
- 카메라 보간
- 불릿 타임 배율
- 확률 누적값

## 35.14 테스트 카테고리

실행 범위를 나누기 위해 카테고리를 사용할 수 있다.

```csharp
[Category("Core")]
[Category("BattleMode")]
[Category("Smoke")]
[Category("Regression")]
[Category("Slow")]
```

예:

```csharp
[Test]
[Category("BattleMode")]
public void CanEnterActionMode_WhenThreeTurnsAndThreeEnergy_ReturnsTrue()
{
    // ...
}
```

권장 실행 그룹:

```text
Core
Cards
Action
BattleMode
Flow
Smoke
Regression
Slow
```

`Slow` 테스트는 일반 기능 개발 중에는 선택 실행하고, 기능 동결 이후 전체 실행한다.

## 35.15 비결정적 테스트 금지

실행할 때마다 성공과 실패가 달라지는 테스트는 허용하지 않는다.

주요 원인:

- 랜덤 Seed 미고정
- 프레임 수에 지나치게 민감
- 실제 시간 대기
- 실행 순서 의존
- 전역 Singleton 상태 잔존
- Scene 오브젝트 검색 순서 의존

비결정적 테스트가 발견되면 단순 재실행으로 통과시키지 않고 원인을 수정한다.

## 35.16 테스트 코드 샘플: 카드에서 액션 전환

```csharp
using NUnit.Framework;

public sealed class ActionModeTransitionPolicyTests
{
    [TestCase(2, 3, false)]
    [TestCase(3, 2, false)]
    [TestCase(3, 3, true)]
    [TestCase(4, 3, true)]
    public void CanEnterActionMode_DependsOnTurnsAndEnergy(
        int completedTurns,
        int currentEnergy,
        bool expected)
    {
        var policy = new BattleModePolicy();

        bool result = policy.CanEnterActionMode(
            completedTurns: completedTurns,
            currentEnergy: currentEnergy,
            isResolvingAction: false,
            isTransitioning: false,
            isPlayerDead: false);

        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void RequestEnterActionMode_WhenApproved_ConsumesThreeEnergy()
    {
        var deck = new DeckRuntime(maxEnergy: 3);
        deck.RefreshEnergy();

        var controller = new CardModeTransitionService();

        bool result = controller.TryConsumeActionModeCost(deck);

        Assert.That(result, Is.True);
        Assert.That(deck.CurrentEnergy, Is.EqualTo(0));
    }

    [Test]
    public void RequestEnterActionMode_WhenEnergyIsInsufficient_DoesNotConsumeEnergy()
    {
        var deck = new DeckRuntime(maxEnergy: 3);
        deck.SetEnergyForTest(2);

        var controller = new CardModeTransitionService();

        bool result = controller.TryConsumeActionModeCost(deck);

        Assert.That(result, Is.False);
        Assert.That(deck.CurrentEnergy, Is.EqualTo(2));
    }
}
```

`SetEnergyForTest`처럼 테스트 전용 공개 API를 무분별하게 추가하지 않는다.

가능하면 생성자, 정상적인 상태 변경 메서드, Builder를 통해 상태를 준비한다.

## 35.17 테스트 코드 샘플: 카드와 액션 공유 체력

```csharp
using NUnit.Framework;

public sealed class SharedEnemyStateTests
{
    [Test]
    public void CardAndProjectileDamage_ModifyTheSameEnemyState()
    {
        var enemy = new EnemyState(maxHealth: 100);
        var damageResolver = new DamageResolver();

        damageResolver.Resolve(
            new DamageRequest(
                sourceId: "Card",
                target: enemy,
                baseDamage: 40));

        Assert.That(enemy.CurrentHealth, Is.EqualTo(60));

        damageResolver.Resolve(
            new DamageRequest(
                sourceId: "Projectile",
                target: enemy,
                baseDamage: 10));

        Assert.That(enemy.CurrentHealth, Is.EqualTo(50));
    }
}
```

이 테스트는 카드 모드와 액션 모드가 별도의 체력을 만들지 않는다는 핵심 아키텍처를 검증한다.

## 35.18 테스트 코드 샘플: 상태 전환 중 중복 입력

```csharp
using NUnit.Framework;

public sealed class BattleStateMachineTests
{
    [Test]
    public void RequestTransition_WhenAlreadyTransitioning_RejectsSecondRequest()
    {
        var stateMachine = new BattleStateMachine();
        stateMachine.SetStateForTest(BattleState.ActionMode);

        bool first = stateMachine.TryBeginTransition(
            BattleState.ModeTransitionToCard);

        bool second = stateMachine.TryBeginTransition(
            BattleState.ModeTransitionToCard);

        Assert.That(first, Is.True);
        Assert.That(second, Is.False);
        Assert.That(
            stateMachine.CurrentState,
            Is.EqualTo(BattleState.ModeTransitionToCard));
    }
}
```

실제 구현에서는 테스트 전용 상태 설정 메서드 대신 Builder나 초기화 경로 사용을 우선한다.

## 35.19 테스트 실행 방법

Unity Editor:

```text
Window
→ General
→ Test Runner
```

실행 순서:

```text
1. EditMode 탭
2. Run All
3. 실패 테스트 수정
4. PlayMode 탭
5. Run All
6. Smoke 카테고리 실행
7. 수동 Web 테스트
```

기능 개발 중에는 관련 테스트만 실행할 수 있다.

병합 전에는 최소한 다음을 실행한다.

```text
전체 EditMode
+ 관련 PlayMode
+ Smoke
```

기능 동결 이후에는 전체 EditMode와 전체 PlayMode를 실행한다.

## 35.20 테스트 코드 완료 조건

테스트 코드는 다음 조건을 충족해야 완료로 인정한다.

- 테스트 이름으로 검증 목적을 이해할 수 있음
- 정상 조건을 검증함
- 실패 조건을 검증함
- 주요 경계값을 검증함
- 테스트 간 상태 공유가 없음
- 실제 20초 대기 같은 불필요한 지연이 없음
- 랜덤 결과가 재현 가능함
- 생성 객체와 시간 배율을 정리함
- 예상하지 않은 로그와 예외가 없음
- 반복 실행 시 동일한 결과가 나옴
- 해당 기능 코드와 함께 커밋됨

---

## 36. 완료 기준

테스트 계획이 MVP 수준에서 이행되었다고 판단하려면 다음을 만족해야 한다.

- 핵심 Domain 로직에 EditMode 테스트가 존재한다.
- 주요 상태 전환에 자동화 테스트가 존재한다.
- 카드와 액션 공유 체력 테스트가 존재한다.
- 액션 20초 조건 테스트가 존재한다.
- 카드 3턴과 에너지 3 조건 테스트가 존재한다.
- 오브젝트 풀의 반복 사용 테스트가 존재한다.
- 전투 종료와 보상 흐름 PlayMode 테스트가 존재한다.
- 전체 수직 슬라이스 회귀 테스트가 존재한다.
- Chrome과 Edge 수동 테스트가 완료되었다.
- 제출 전 모든 핵심 자동화 테스트가 통과한다.
- P0 버그가 없다.
- 진행을 막는 P1 버그가 없다.

---

## 37. 초안 상태

현재 확정된 테스트 방향:

- Unity Editor 중심
- 가능한 기능 대부분 자동화
- 전투 핵심 흐름 최우선
- 순수 로직은 EditMode
- Unity 연결은 PlayMode
- Web 차이는 수동 테스트
- 핵심 수직 슬라이스를 대표 회귀 테스트로 사용
- 매일 Editor Daily Regression을 수행하며 Web 빌드와 Smoke Test는 사용자가 명시적으로 요청한 경우에만 수행

규칙은 확정됐지만 구현·검증이 Pending인 항목:

- 유한 예비 탄약·탄창·재장전의 Scene 통합
- 확정된 동시 사망 우선순위의 통합 회귀

본 문서는 `COMBAT_RULES.md`, `CONTENT_DATA.md`, 실제 구현 구조가 확정되면 테스트 ID와 기대 결과를 갱신한다.

---


## 36. 신규 확정 규칙 테스트

### 36.1 총기 탄약과 재장전

| ID | 테스트 | 기대 결과 |
|---|---|---|
| WEAPON-E-001 | 탄창 탄약 소모 | 발사마다 현재 탄창 1 감소 |
| WEAPON-E-002 | 탄창 0 | 발사 실패 |
| WEAPON-E-003 | 재장전 완료 | 예비 탄약에서 탄창으로 필요한 수만큼 이동 |
| WEAPON-E-004 | 예비 탄약 부족 | 남은 탄약만 탄창에 이동 |
| WEAPON-E-005 | 탄창·예비 탄약 모두 0 | 재장전 실패 |
| WEAPON-E-006 | 높은 테스트용 예비 탄약 | 핵심 수직 슬라이스 동안 탄약 고갈 없음 |
| WEAPON-P-010 | 카드 모드 중 재장전 | 타이머 진행 후 재장전 완료 |
| WEAPON-P-011 | 카드 모드 중 발사 쿨다운 | 액션 복귀 시 쿨다운 완료 상태 반영 |
| WEAPON-P-012 | 전환 연출 중 | 재장전·쿨다운 시간 정지 |
| WEAPON-P-013 | Pause 중 | 재장전·쿨다운 시간 정지 |

### 36.2 방어도 유지 시간

| ID | 테스트 | 기대 결과 |
|---|---|---|
| BLOCK-E-001 | 방어도 생성 | 수치와 유지 시간 설정 |
| BLOCK-E-002 | 유지 시간 미만 | 방어도 유지 |
| BLOCK-E-003 | 유지 시간 도달 | 남은 방어도 즉시 0 |
| BLOCK-E-004 | 피해로 먼저 소진 | 타이머 종료 |
| BLOCK-E-005 | 단위 시간 설정 변경 | 변경값 기준으로 만료 |
| BLOCK-P-006 | 전환 연출/Pause | 유지 시간 감소 없음 |

### 36.3 버프·디버프 중첩과 단위 시간

| ID | 테스트 | 기대 결과 |
|---|---|---|
| STATUS-E-001 | 중첩 3 적용 | 남은 지속 단위 3 |
| STATUS-E-002 | 카드 턴 1회 처리 | 중첩 1 감소 |
| STATUS-E-003 | 액션 기본 3초 경과 | 중첩 1 감소 |
| STATUS-E-004 | 액션 단위 시간 5초 설정 | 5초마다 중첩 감소 |
| STATUS-E-005 | 모드 전환 | 중첩과 단위 진행률 유지 |
| STATUS-E-006 | Pause/전환 연출 | 단위 진행률 정지 |
| STATUS-E-007 | 초→턴 환산 | `ceil(남은 시간 / 단위 시간)` 적용 |

화상:

| ID | 테스트 | 기대 결과 |
|---|---|---|
| STATUS-E-010 | 적 대상 Burn의 적 행동 종료 | `Status`·`RespectBlock`으로 현재 중첩의 3배 피해 후 중첩 1 감소 |
| STATUS-E-010A | 플레이어 대상 Burn의 턴 종료 요청 | 적 행동 전에 현재 중첩의 3배 피해 후 1 감소, 사망 시 적 행동 없음 |
| STATUS-E-010B | 적 행동이 플레이어에게 새 Burn 부여 | 같은 행동 직후 발동하지 않고 다음 플레이어 턴 종료에 첫 발동 |
| STATUS-E-011 | 액션 3초 완료 | `Status`·`RespectBlock`으로 현재 중첩의 3배 피해 후 중첩 1 감소 |
| STATUS-E-012 | 중첩 0 | 효과 제거 및 추가 피해 없음 |
| STATUS-E-013 | 재적용 | 적용량 합산, 최대 5, `UnitProgressSeconds` 보존 |
| STATUS-E-014 | Block 보유 | Block을 먼저 소모하고 남은 값만 체력 피해 |
| STATUS-E-015 | 가시 hook 존재 | `DamageCause.Status`이므로 공격 반응 미발동 |
| STATUS-E-016 | Pause·전환 연출 | 단위 진행과 피해 없음 |
| STATUS-E-017 | 큰 delta | 완료한 단위 수만큼 순서대로 피해·감소, 중복 없음 |

둔화:

| ID | 테스트 | 기대 결과 |
|---|---|---|
| STATUS-E-020 | 적 대상 Slow | 적 카드 공격과 신규 적 탄환의 속도·피해 감소 계속 적용 |
| STATUS-E-020A | 플레이어 대상 Slow | 직접 피해 공격 카드와 신규 플레이어 탄환 피해만 감소, 투사체 속도 불변 |
| STATUS-E-021 | 단위 완료 | 중첩 1 감소, 효과 계속 적용 |
| STATUS-E-022 | 마지막 중첩 감소 | 효과 즉시 제거 |
| STATUS-E-023 | 재적용 | 지속 단위 합산, 부분 진행 보존, 상한 없음 |
| STATUS-E-024 | 투사체 발사 | 발사 시 감소된 속도·피해 스냅샷 |

### 36.4 카드 모드 재진입

| ID | 테스트 | 기대 결과 |
|---|---|---|
| CARD-E-060 | 카드 모드 재진입 | 이전 손패 유지 안 함 |
| CARD-E-061 | 재진입 | 소멸 제외 전투 덱 전체 재구성 |
| CARD-E-062 | 재진입 | 셔플 후 기본 손패 새로 드로우 |
| CARD-E-063 | 재진입 | 에너지 시작값으로 초기화 |
| CARD-E-064 | 재진입 | 완료 턴 0 초기화 |
| CARD-E-065 | 소멸 카드 존재 | 재구성 덱에 포함되지 않음 |

### 36.5 장착 무기 기반 기본 공격 치환

| ID | 테스트 | 기대 결과 |
|---|---|---|
| WEAPON-CARD-E-001 | Inventory 초기화 | 저격총(`weapon.sniper`) 등록·기본 장착 |
| WEAPON-CARD-E-002 | 등록 무기 장착 | `EquippedWeaponId` 변경 이벤트 정확히 1회 |
| WEAPON-CARD-E-003 | 미등록 ID | 변경 실패와 기존 장착 유지 |
| WEAPON-CARD-E-004 | null·blank ID | 오류 후 저격총(`weapon.sniper`)으로 복구 |
| WEAPON-CARD-E-005 | 저격총 등록 누락 | fallback·세션 진입 실패, 상태 부분 변경 없음 |
| WEAPON-CARD-E-006 | 저격총 매핑 누락 | fallback·세션 진입 실패, 상태 부분 변경 없음 |
| WEAPON-CARD-E-010 | 저격총 snapshot | 현재 영구 덱의 슬롯이 비용 1·피해 12 저격총 카드로 치환 |
| WEAPON-CARD-E-011 | 소총 snapshot | 프로필 슬롯 4장이 비용 1·피해 10 소총 카드로 치환 |
| WEAPON-CARD-E-012 | 화염방사기 snapshot | 프로필 슬롯 4장이 비용 1·피해 3+화상 1 카드로 치환 |
| WEAPON-CARD-E-012A | 샷건·유탄발사기·권총 snapshot | 비용 1·피해 9/15/5의 각 고유 카드로 치환하고 ID·태그·원화 참조 유지 |
| WEAPON-CARD-E-013 | 영구 덱·출력 보존 | 입력 덱 불변, 출력 세션 덱의 비슬롯 참조·상대 순서와 원래 슬롯 위치를 유지하고 슬롯 참조만 교체 |
| WEAPON-CARD-E-014 | 세션 중 장착 변경 | 현재 세션 불변, 다음 진입부터 새 카드 반영 |
| WEAPON-CARD-E-015 | 슬롯 수 경계 | 시작 프로필 4장 미만은 실패, 런타임 1장 이상은 성공하고 0장은 실패, 총 덱 최소 없음 |
| WEAPON-CARD-E-016 | Catalog 중복·누락 | 부분 세션 없이 원자적 진입 실패 |
| WEAPON-CARD-E-017 | 보상 후보 | 기본 방어·슬롯·모든 기본 공격 계열을 제외하고 추가 드로우·둔화·신규 MVP 카드 10종의 정확한 12종 포함 |
| WEAPON-CARD-E-018 | 카드 공격 전후 | 탄창·예비 탄약·재장전·쿨다운 불변 |
| CARD-E-070 | 복합 효과 선검증 실패 | 에너지·카드 영역·체력·Block·상태 불변 |
| CARD-E-071 | 화염 즉시 피해 후 생존 | 피해 3 후 화상 적용, 자원 정산 1회 |
| CARD-E-072 | 화염 즉시 피해로 사망 | 화상 미적용, 자원 정산 1회 |
| CARD-E-073 | 공격 해결 콜백 중 직접 덱 변이 시도 | 공개 덱 변이는 거절되고 바깥 카드 정산은 1회 완료 |
| CARD-E-074 | `Dev_CardGame` 실제 입력 | TAB·적 선택·카드 버튼·턴 종료 후 다음 플레이어 턴 시작 |
| CARD-E-075 | `Dev_CardGame` 전투 종료 | Victory·Defeat에서 카드 세션과 억제 lease가 정리되고 결과가 안정적으로 유지 |
| DAMAGE-E-001 | 기본 피해 1 | 보정 없이 최종 피해 1 |
| DAMAGE-E-002 | 피해 1·둔화 ×0.75 | 버림 후 최종 피해 0, Block·체력 불변 |
| DAMAGE-E-003 | `0 × 5` Attack | 결과·공격 시도 이벤트와 가시 hook 각각 5회, payload의 Source·Target·HitIndex·Request·Result 및 발행 순서 일치 |
| DAMAGE-E-004 | 무적 Attack | `FinalDamage`·`BlockedDamage`·`HealthDamage` 0, 공격 시도·가시 hook 1회 |
| DAMAGE-E-005 | Status·Environment 0 피해 | 공격 시도·가시 hook 없음 |
| DAMAGE-E-006 | `IgnoreBlock` | Block 보존, 체력 직접 피해, 현재 콘텐츠 사용 없음 |
| DAMAGE-E-007 | 사망·invalid 대상 Attack | 대상 상태 불변, 공격 시도 이벤트·가시 hook 0회, Resolver 실패 정책 일치 |
| DAMAGE-E-008 | `DamageCause` 생략 호출 | 하위 호환 기본값 `Attack`, 공격 시도·가시 hook 1회 |
| DAMAGE-E-009 | 완전 Block Attack 5 | `FinalDamage=5`, `BlockedDamage=5`, `HealthDamage=0`, 공격 시도·가시 hook 1회 |
| DAMAGE-E-010 | 카드 고유 최종 배율 | 고정·Block·화상 공식의 카드 단계 계산 뒤 배율 적용·내림, `0`은 1로 호환 |
| DAMAGE-E-011 | 잘못된 최종 배율·오버플로 | 음수·비유한 값·오버플로를 첫 상태 변경 전에 거부하고 전체 상태 불변 |
| DAMAGE-E-012 | 카드 배율과 Slow 순서 | 카드 단계 내림 뒤 Slow 0.75를 별도로 적용해 내림 |

| ID | 테스트 | 형태 | 기대 결과 |
|---|---|---|---|
| WEAPON-CARD-P-001 | 공식 진입 상태 | PlayMode | 공식 6종 무기 카드와 null/blank 저격총 fallback 표시 |
| WEAPON-CARD-P-002 | 진입 오류 | PlayMode | 액션 모드·입력·덱·턴 상태 복원 |
| WEAPON-CARD-P-003 | 개발 Scene 구성 | PlayMode | 레거시 `card.basic_attack` 없이 선택 프로필 슬롯 4장 사용 |

### 36.5.1 MVP 카드 구현 집중 검증

| ID | 테스트 | 기대 결과 |
|---|---|---|
| MVP-CARD-E-001 | 방패 밀치기 Block 0/2/5/12 | 피해 3/5/8/15, Block 유지 |
| MVP-CARD-E-002 | 방패 던지기 Block 1/2/5/12 | 피해 2/4/10/24 시도 후 Block 0 |
| MVP-CARD-E-003 | 방패 던지기 Block 0 | 사용 거부, 에너지·손패·대상 불변 |
| MVP-CARD-E-004 | 방탄판 강화 | Block 5와 선언 수명 2를 상한 없이 한 grant로 적용 |
| MVP-CARD-E-005 | 연료 투입 전 화상 snapshot | 첫 사용 드로우 0, 기존 화상 시 드로우 1 |
| MVP-CARD-E-006 | 점화 | 직접 피해 후 즉시 화상, 중첩·부분 진행 불변 |
| MVP-CARD-E-007 | 소각 | 화상 선소비 후 1~5스택 피해 7/14/21/28/35, 방지되어도 복구 없음 |
| MVP-CARD-E-007A | 소각 화상 5·플레이어 Slow 1 | 카드 피해 35 뒤 Slow 적용으로 26, 화상은 소비 |
| MVP-CARD-E-008 | 화염 방패 다단·치명 공격 | 첫 타격 반응 1회, 같은 행동 종료 틱 후 결과 평가 |
| MVP-CARD-E-009 | 화염 방패 0 피해·무적·완전 Block | 유효 Attack 시도에 모두 반응 |
| MVP-CARD-E-010 | 적 행동 표시 순서 | Hit→Reaction→ActionEndStatus 불변 목록 |
| MVP-CARD-E-011 | 콘텐츠 에셋 | 확정 ID·비용·대상·효과 순서·수치 일치 |
| MVP-CARD-P-001 | 투사체 발사 snapshot | 비행 중 피해·속도가 후속 둔화 변경으로 변하지 않음 |
| MVP-CARD-P-002 | `Dev_CardGame` Scene | 카메라·2D 광원, 선택 가능한 방밀·화상 14장 프로필 참조 |

### 36.5.2 아키타입 시작 덱 비교 검증

| ID | 조건 | 모드 | 기대 결과 |
|---|---|---|---|
| ARCHDECK-E-001 | 공통 프로필 평탄화 | EditMode | 4/4/1/1의 10장, 기본 공격 슬롯 선언 4 |
| ARCHDECK-E-002 | 방밀 프로필 평탄화 | EditMode | 공통 10장과 방밀 카드 4종 각 1장, 합계 14 |
| ARCHDECK-E-003 | 화상 프로필 평탄화 | EditMode | 공통 10장과 화상 카드 4종 각 1장, 합계 14 |
| ARCHDECK-E-004 | 선언 슬롯과 실제 슬롯 불일치 | EditMode | 부분 `PlayerDeck`·세션 없이 실패 |
| ARCHDECK-E-005 | 층 전환 | EditMode | 카드 목록, 프로필 ID와 기대 슬롯 수를 함께 보존 |
| ARCHDECK-P-001 | 실제 런·`Game.unity` 프로필 미선택 | PlayMode | common 10장으로 카드 진입, 구체 기본 공격 4장 |
| ARCHDECK-P-002 | Dev_CardGame 방밀 선택 후 포인터 진입 | PlayMode | 14장, 구체 기본 공격 4장, 슬롯 카드 0장 |
| ARCHDECK-P-003 | Dev_CardGame 화상 선택 후 포인터 진입 | PlayMode | 14장, 구체 기본 공격 4장, 슬롯 카드 0장 |
| ARCHDECK-P-004 | 활성 런 중 프로필 변경 | PlayMode | 변경 거부, `PlayerDeck`과 보상 누적 불변 |
| ARCHDECK-P-005 | 전체 reset과 Scene reload | PlayMode | 기본 전투 상태 복원 후 다른 프로필 1회 생성 |
| ARCHDECK-M-001 | 동일 권총·적·초기 상태·seed로 각 덱 5회 | 수동 | 승패·턴·피해·Block·사용 불가 횟수 비교표 기록 |
| ARCHDECK-M-002 | 화상 덱과 화염방사기 5회 | 수동 | 동일 무기 비교와 분리한 시너지 결과 기록 |

### 36.6 카드 모드 데모 UI·상태 흐름

기준 명세는 `CARD_MODE_DEMO_UI_FLOW_SPEC.md`이며 계획 ID `CARD-DEMO-001`~`010`과 아래 테스트 ID를 혼용하지 않는다.

#### EditMode — 순수 규칙과 결과 계약

| ID | 테스트 | 기대 결과 |
|---|---|---|
| CARD-E-100 | 적 행동 Sequence 정상 진행 | 해결과 연출 완료 명령을 각각 정확히 1회 요청 |
| CARD-E-101 | 1초 이전·완료 경계 | 이전에는 다음 턴 미시작, 완료 후에만 전환 |
| CARD-E-102 | Pause와 Resume | Pause delta 0, Resume 후 남은 연출 계속 |
| CARD-E-103 | 중복 턴 종료 | 행동·피해·완료 턴 중복 없음 |
| CARD-E-104 | 다단 행동 | 한 번 해결된 ordered `DamageResult`를 원래 순서로 반환 |
| CARD-E-105 | 해결 전 오류 | 상태 불변과 안전한 카드 세션 중단 결과 |
| CARD-E-106 | impact 이후 표시 실패 | 행동 재실행 없이 완료 경로 진행 |
| CARD-E-107 | 카드 설명 Generator 기본 타입 | Damage·GainBlock·Draw·ApplyStatus 한글 형식, 최종 피해·공식 내림, 효과 순서 일치 |
| CARD-E-107A | 비기본 GainBlock 설명 | 방탄판 강화에 Block 5·상한 12·최소 수명 2가 모두 표시되고 기본 방어·티타늄 방패는 짧은 형식 유지 |
| CARD-E-107B | 플레이 가능 카드 설명 전수 | 무기 6종과 지속 카드 13종의 실제 `Effects` 기반 설명 생성 성공, 대상·순서·상태·소비 누락 없음 |
| CARD-E-108 | 상태 설명 inline Sprite | 내부 ID 대신 한글명과 대응 Sprite token 생성 |
| CARD-E-109 | 소수 Duration 경계 | Resolver와 Generator가 같은 `ceil(Duration)` 턴 사용 |
| CARD-E-110 | 미지원 `ModifyActionMode` | 의미 추측 없이 콘텐츠 검증 실패 |
| STATUS-E-100 | 상태 표시 정렬 | 버프 우선, 디버프 후순위, 그룹 내 `DisplayPriority` 내림차순 |
| STATUS-E-101 | 상태 카운터 모드 | 강도·지속 시간·병행 형식이 데이터와 일치 |
| STATUS-E-102 | 상태 변경 이벤트 | 적용·재적용·감소·제거마다 정확히 한 번 발행 |
| STATUS-E-103 | 상태 아이콘 피드백 | 새 적용은 생성, 재적용은 pulse 신호만 생성하고 변화량 popup 없음 |
| UI-E-100 | 피해 피드백 분기 | 체력 피해·완전 Block·0 피해가 서로 다른 표시 신호 생성 |
| UI-E-101 | Block 피해 표시 | 획득·보강과 피해 흡수 모두 현재 총량만 표시하고, 감소 `-N`·산술 text는 표시하지 않으며 체력 피해 popup은 유지 |
| UI-E-105 | Block 깨짐 분기 | 직접 공격이 Block을 일부 흡수하고 체력 피해도 주면 깨진 방패가 0.18초 이내 표시되고, 완전 Block·상태·환경 피해·만료·소비에는 표시되지 않음 |
| UI-E-102 | 더미 스냅샷 그룹화 | 같은 `CardData`를 묶고 원본 순서·상태 불변 |
| UI-E-103 | 보상 3개·5개 반응형 배치 | 1920×1080·1280×720에서 중앙 정렬, 외곽 24px·간격 12px 이상, 슬롯 겹침 없음 |
| UI-E-104 | 간결 의도 tooltip | 공격·방어·준비·상태 exact 문장과 고정 수치 영역의 단발·다단·복합·Block 형식 일치 |
| UI-E-105 | 일반 적 초상 catalog | 일반 적 11종 ID가 각 action idle 첫 frame을 조회하고 fallback·중복·누락 없음 |
| REWARD-E-100 | 카드 보상 풀 | 일반·보스 `CardPool`이 승인된 12종을 정확히 포함하고 재생성에도 확률·총기 풀 불변 |
| ART-E-100 | 신규 원화 ID·경로 매핑 | 신규 카드 13종이 카탈로그의 정확한 `CardData.Id → Artwork 경로`와 일치 |
| ART-E-101 | 원화 파일·Sprite 고유성 | 13개 PNG와 Sprite 경로·GUID가 모두 서로 다름 |
| ART-E-102 | 원화 규격과 Import | 각 파일 512×336, Sprite/Single, PPU 100, Point, mipmap Off, compression None, Full Rect, alpha transparency On, Clamp, sRGB |
| ART-E-103 | 정상 카드 fallback 배제 | 실제 플레이 원화 대상 19종의 `Artwork`가 비어 있지 않고 `art_card_missing`을 참조하지 않음 |
| ART-E-104 | Builder 누락 입력 원자성 | 대상 PNG 또는 CardData 하나가 누락되면 오류를 보고하고 모든 대상 `CardData.Artwork`가 실행 전 상태를 보존 |
| ART-E-105 | Builder 재실행 안정성 | 두 번 실행해도 파일 GUID·Sprite 경로·`CardData.Artwork` 참조가 변하지 않음 |

#### PlayMode — View·입력·수명주기

| ID | 테스트 | 기대 결과 |
|---|---|---|
| UI-P-100 | 카드 모드 전용 View | 현재 방·월드 Transform 유지, 암전, 기존 idle Sprite 기반 좌우 View 표시 |
| UI-P-101 | 양측 체력·Block HUD | `현재 / 최대` 상시 표시와 체력바 바깥쪽 방패 생성·강조·현재 Block 총량 |
| UI-P-102 | 적 의도 | 선택 적 위 아이콘·수치, 추상 tooltip, 0.2~0.35초 강조 후 행동 전환 |
| UI-P-103 | 상태 HUD 배치 | 체력바 아래 Sprite, 버프·디버프 정렬, 폭 초과 시 다음 줄 |
| UI-P-104 | 공용 tooltip | 0.2초 후 대상 위, 화면 경계 보정, 한 번에 하나, exit/disable 시 제거 |
| UI-P-105 | 상태 적용·재적용 | 새 아이콘 확대와 기존 아이콘 pulse만 표시 |
| UI-P-106 | 손패 layout·hover | 하단 부채꼴, 대상 카드만 상승·1.15배·최상단, siblings 고정 |
| UI-P-107 | 카드 필수 정보 | 비용·한글명·Generator 설명·일러스트 표시, legacy 설명 불일치에도 Generator 우선 |
| UI-P-108 | 더미 hover·모달 | 수량 tooltip, 카드명별 묶음, 드로우 순서 비공개 |
| UI-P-109 | 더미 모달 입력 잠금 | 카드·턴 종료·모드 전환 차단, 닫기·Esc·외부 클릭, 전체 Pause 없음 |
| UI-P-110 | 적 행동 자동 진행 | 턴 종료 후 추가 입력 없이 1초 연출과 다음 턴 진행 |
| UI-P-111 | 다단 피격 표시 | 한 번 계산된 결과를 타격별 순차 재생 |
| UI-P-112 | 피격 결과 분기 | 체력 피해는 shake+red, 완전 Block은 shake+shield, 0 피해는 무연출 |
| UI-P-113 | Disable·종료·재진입 | Sprite 원상복구, callback·이벤트 구독 잔존 없음 |
| UI-P-114 | Debug HUD | 모든 데모 빌드에서 기본 OFF, F8 전환, 전투 상태 불변 |
| UI-P-115 | 해상도 경계 | 1920×1080·1280×720에서 잘림·겹침·클릭 영역 오류 없음 |
| UI-P-116 | 적 행동 1초 gate 입력 잠금 | 카드 사용·턴 종료·더미 열기·모드 전환이 모두 차단되고 gate 완료 후 복구 |
| UI-P-117 | 더미 모달 오버플로 | 긴 목록을 마스크 안에서 휠·드래그로 세로 탐색하고 재개방 시 최상단으로 복귀 |
| UI-P-118 | 보상 3개·5개 화면 | 두 기준 해상도에서 이름·설명·유형 최소 폰트, 원화 비율, 클릭 영역이 카드 경계를 넘지 않음 |
| UI-P-119 | Block 흡수 뒤 만료 | 수명 1 Block 5가 피해 4를 흡수하면 1을 0.25초 표시한 뒤 숨기고 자연 만료는 즉시 숨김 |
| UI-P-120 | 비활성 복귀 tooltip | hover·keyboard focus에서 resolving→phase→lock→turn→energy 우선 사유를 표시하고 exit·활성화·disable에 숨김 |
| UI-P-121 | 카드 상단 HUD | 중앙 제목 없음, 좌측 `현재 턴 N`, 기존 energy icon 중앙 현재값과 상세 tooltip이 두 기준 해상도에서 정상 |
| UI-P-122 | Block 깨짐 HUD | 직접 관통 공격에서만 깨진 방패가 최대 0.18초 보이고, Block 재획득·unbind·전투 종료 뒤 stale Sprite가 남지 않음 |
| ART-P-100 | 손패 직접 바인딩 | 승인된 신규 `CardData` 배열을 presenter에 직접 공급했을 때 13종 모두 전용 Artwork를 표시 |
| ART-P-101 | View 재사용 후 Artwork 교체 | 같은 CardView를 서로 다른 신규 카드에 재바인딩해도 이전 Sprite가 남지 않음 |
| ART-P-102 | 더미 모달 Artwork | 신규 카드가 128×84 preserve-aspect 영역에서 올바른 Sprite로 표시되고 fallback이 나타나지 않음 |

#### 통합·수동 Gate

| ID | 테스트 | 기대 결과 |
|---|---|---|
| FLOW-P-100 | `Dev_CardGame` 실제 입력 E2E | 카드 진입→카드 사용→자동 적 행동→다음 턴→Victory/Defeat 진행 |
| FLOW-P-101 | terminal 적 행동 | 마지막 시각 결과 후에만 `BattleResolving` 전환 |
| FLOW-P-102 | 해결 전 오류 복구 | 공유 상태·입력·카메라·비선택 적 정지 복원 후 안전 복귀 |
| FLOW-P-103 | 카드 대상 사망·rollback | overlay와 입력 잠금 해제, 월드 시각 상태 복원 |
| FLOW-P-104 | `Game.unity` 실제 보상 성장 | 아키타입 선택기 없이 전투 보상 카드 선택이 `PlayerDeck`에 추가되고 다음 전투에서 유지 |
| WEB-P-100 | Web Debug HUD·pointer | Development Web과 Release Web 양쪽에서 기본 OFF·F8, hover 지연, 모달 외부 클릭과 화면 경계 보정 정상 |
| ART-M-100 | 신규 원화 blind contact sheet | 기존 신규 10종과 총기 기본 공격 3종의 카드 행동을 모두 정확히 식별하고 혼동 쌍 0건 |
| ART-M-101 | 1920×1080 손패·모달 검증 | 방밀·화상 손패와 더미 모달에서 잘림·뭉개짐·fallback·잘못된 원화 0건 |
| ART-M-102 | 1280×720 손패·모달 검증 | 축소 해상도에서도 핵심 행동 식별 가능, hover 확대와 클릭 영역 이상 0건 |

Web 빌드는 기본 검증 범위에 포함하지 않는다. 사용자가 명시적으로 요청한 경우에만 `WEB-P-100`과 플랫폼 빌드 검증을 추가 실행한다.

`Dev_CardGame.unity`는 아키타입 선택 비교용 역사적 특수 하네스로 재사용할 수 있다.
그 결과는 카드 비교만 증명한다. 통합 playable 완료는 선택기를 제외한 실제 카드 참조와
보상 성장 흐름을 `Game.unity`에서 검증한 뒤에만 판정한다.

---

## 38. 일반 적 카드 패턴 집중 검증

### 38.1 EditMode

| ID | 테스트 | 기대 결과 |
|---|---|---|
| ENEMY-CARD-E-001 | 11종 콘텐츠 | 각 적이 고유한 2~4단계 고정 순환과 승인 HP·수치를 가짐 |
| ENEMY-CARD-E-002 | 패턴 전체 검증 | 빈·중복 ID, 잘못된 길이·공격값·준비 효과·Block 수명/상한·신규 상태·복합 순서 거부 |
| ENEMY-CARD-E-003 | 적별 커서 | 첫 진입 1단계, 성공 commit 뒤 1회 전진, 재진입 보존, 액션 커서와 독립 |
| ENEMY-CARD-E-004 | 준비 행동 | 고정 영역에 `준비 중`을 표시하고, 피해·Block·상태 없이 행동을 소비한 뒤 다음 의도만 공개 |
| ENEMY-CARD-E-005 | 결계 승려 Block 12에서 Block 7 | actual +0, 결과 12/12·수명 2, 성공 및 커서 전진 |
| ENEMY-CARD-E-006 | Block 수명 2 뒤 수명 1 grant | amount만 증가하고 수명·부분 진행 유지 |
| ENEMY-CARD-E-007 | 플레이어 Burn 3 선사망 | 6 상태 피해·1 감소 뒤 사망, 적 행동·커서 전진 없음 |
| ENEMY-CARD-E-008 | 적 복합 공격 | 공격 모두 해결 뒤 생존 플레이어에게 상태 1회, 사망 시 상태 없음 |
| ENEMY-CARD-E-009 | 플레이어 Slow와 1×5 | 타격별 내림으로 0×5, 최소 피해 보정 없음 |
| ENEMY-CARD-E-010 | 적 행동 transaction 예외 | 적 행동 변경·반응·커서·완료 수 rollback, 기존 카드·플레이어 창 결과 보존 |
| ENEMY-CARD-E-011 | intent forecast | 보정 후 Block 적용 전 타격당 피해·타수·총합을 계산하되 표시에는 타격당 피해·타수만 사용, 준비 후속 수치 비공개 |
| ENEMY-CARD-E-012 | 보상 기회 token | 선택·skip·포기 각각 exactly-once, 실패·중복·지연 callback 미증가 |
| ENEMY-CARD-E-013 | 출현 경계 | 3/4와 7/8에서 초반→중반→후반 eligibility 정확히 확장 |
| ENEMY-CARD-E-014 | 덱 역할 | 실제 common 10장과 Dev_CardGame 비교 14장 두 프로필 분리 |
| ENEMY-CARD-E-015 | 모드 환산 | Block·Slow 1단위=3초, Burn 스택·부분 진행 보존, 전환 즉시 발동 없음 |
| ENEMY-CARD-E-016 | 일반 적 초상 mapping | 11종 정의 ID가 고유 idle 첫 frame과 일치하고 fallback을 사용하지 않음 |
| ENEMY-CARD-E-017 | 플레이어 Burn 1 제거·재적용 | 상태 없는 행동은 1→0, Burn 1 행동은 Removed 뒤 새 Applied와 새 source의 최종 1 |
| ENEMY-CARD-E-018 | 의도 표시 역할 분리 | 고정 수치 영역은 한 줄로 제한하고 다단 공격은 `N × H`, Block은 실제 획득량 `+A`, 준비는 `준비 중`만 표시하며 tooltip은 범주별 한 문장만 표시 |

### 38.2 PlayMode와 통합

| ID | 테스트 | 기대 결과 |
|---|---|---|
| ENEMY-CARD-P-001 | 진입 전 패턴 실패 | 카드 비용·세션·공유 상태 변경 없이 ActionMode 유지 |
| ENEMY-CARD-P-002 | 해결 중 예외 | 카드 세션 종료 후 무비용 ActionMode 복귀, 같은 적 재진입 의도 보존 |
| ENEMY-CARD-P-003 | 세 행동 뒤 수동 복귀 | 네 번째 의도 공개, 복귀 시 미실행·커서 보존, 비활성 사유 표시 |
| ENEMY-CARD-P-004 | 플레이어 Slow 액션 발사 | 새 투사체 직접 피해만 ×0.75 스냅샷, 속도·비행 중 투사체 불변 |
| ENEMY-CARD-P-005 | 실제 보상 성장 | `Game.unity`의 10장 시작 덱이 보상 뒤 11장으로 성장 |
| ENEMY-CARD-P-006 | 필수 HUD | intent·Block·Slow·Burn·복귀 사유가 아이콘·동작과 hover tooltip으로 갱신 |
| ENEMY-CARD-P-007 | 수동 발견 회귀 | 11종 초상, Burn 제거·새 적용 pulse, Block 10→4와 5→1→숨김, 간결 tooltip과 상단 HUD 정상 |

### 38.3 수동·시각 Gate

- 승인된 특수 카드 하네스: 11종 순환, 준비, Block·Burn·Slow, forecast와
  방밀·화상 14장 프로필 비교를 확인한다.
- `Game.unity`: 실제 common 10장, 10→11 보상 성장, 진입 실패,
  수동 복귀·재진입과 플레이어 Slow의 액션 피해를 확인한다.
- 1280×720과 1920×1080에서 11종 초상, 아이콘, 고정 라벨, 애니메이션,
  hover·focus tooltip, 좌측 현재 턴과 energy icon 중앙 수치가 겹치거나 색상에만
  의존하지 않는지 확인한다.
- Block 10→4와 수명 1의 5→1→숨김이 감소 popup·산술 text 없이 표시되고,
  피해 없는 자연 만료는 즉시 숨는지 확인한다.
- 적 의도 고정 수치가 할당 영역에서 두 줄 이상으로 줄바꿈되지 않고, 다단
  공격 총합과 Block 결과·상한·수명이 표시되지 않는지 확인한다.

위 항목은 승인 Product Contract의 AE1~AE21을 함께 증명한다. 카드 패턴의
직접 피해는 액션 직접 피해·적 최대 HP와 같은 `1.1^(floor - 1)` 배율을 기대하고,
상태 피해·수치·지속시간은 고정값을 기대한다.

### 38.4 `boss.warlord` 카드 패턴 집중 검증

#### EditMode·콘텐츠 검증

| ID | 테스트 | 기대 결과 |
|---|---|---|
| BOSS-CARD-E-001 | 보스 기본 콘텐츠 | `boss.warlord`, HP 300, `card-pattern.boss-warlord`, 페이즈 없음, 정확히 5단계 |
| BOSS-CARD-E-002 | 단계 identity·순서·수치 | `boss.warlord.machine-gun` `1×9`, `boss.warlord.homing-volley` `5×2`, `boss.warlord.precision-strike` `14×1`, `boss.warlord.mode-seal` 2회, `boss.warlord.strong-barrage` `4×5`를 정확한 순서로 고정 |
| BOSS-CARD-E-003 | 순환 피해 | 단계별 원시 피해 `9/10/14/0/20`, 합계 53, 봉인 단계 피해·타수 0 |
| BOSS-CARD-E-004 | 길이 경계 | generic 2~5 허용·6 거부, 일반 적은 정확히 2~4 유지, 보스는 정확히 5만 허용 |
| BOSS-CARD-E-005 | `ModeSeal` 필드 검증 | 양수 `ModeSealCardTurns`와 damage/hit/Block/status 없음만 허용하며 공격 단계의 seal 값은 거부 |
| BOSS-CARD-E-006 | 결정적 runtime 커서 | 최초 `0`, 성공 commit마다 `0→1→2→3→4→0`, 읽기·사망·검증 실패는 전진 없음 |
| BOSS-CARD-E-007 | 봉인 transaction·rollback | 기존 봉인 tick 뒤 현재 ModeSeal 활성화, fault 시 봉인·HP·Block·상태·반응·완료 수·커서·현재 의도 전부 복원 |
| BOSS-CARD-E-008 | 봉인 시간선 | 4단계 직후 2, 5단계 `2→1`, 다음 1단계 `1→0`, 다음 2단계 PlayerCardPhase에서 기존 gate 통과 가능 |
| BOSS-CARD-E-009 | 성공 수동 복귀 초기화 | 3회 완료·에너지 충족 보스 수동 복귀 commit만 에너지 1회 소비 후 커서와 현재 카드 행동을 1단계로 초기화 |
| BOSS-CARD-E-010 | 초기화 제외 경로 | 실패·취소 수동 복귀, 자동·사망·terminal 정리는 보스 커서를 보존하고 일반 적 성공 복귀도 기존 커서를 보존 |
| BOSS-CARD-E-011 | 카드 봉인 수명주기 | 선택 보스 사망·자동 복귀·전투 종료에서 카드 소유 봉인만 제거하고 고립된 봉인이 남지 않음 |
| BOSS-CARD-E-012 | 액션 모드 불변 회귀 | ActionList 순서와 `enemy.warlord.machine_gun 2×6`, `enemy.warlord.homing_volley 4×3`, `enemy.warlord.seal_barrage 3×17`, 세 BulletPattern 참조·값, 이동과 `BossModeSealCaster` 불변 |

#### HUD·PlayMode·Game 통합

| ID | 테스트 | 기대 결과 |
|---|---|---|
| BOSS-CARD-P-001 | Game 진입 경로 | `Game.unity` 실제 보스 선택에서 카드 모드 진입, 5단계 순환, 봉인, 수동 복귀·재진입과 사망 정리 동작 |
| BOSS-CARD-P-002 | 현재 단계 HUD | 현재 한국어 행동명은 전용 한 줄, 수치는 별도 한 줄이며 성공 commit 뒤에만 다음 단계로 갱신 |
| BOSS-CARD-P-003 | 봉인 의도 literal | 이름 `모드 전환 봉인`, 값 `2턴`, tooltip `2회의 적 행동 동안 액션 모드 전환을 봉인합니다.`, `icon_intent_harmful.png` 정확히 사용 |
| BOSS-CARD-P-004 | 활성 봉인 복귀 사유 | `모드 전환 봉인 · 2턴`→`모드 전환 봉인 · 1턴`→0에서 기존 복귀 사유/활성 상태 복원 |
| BOSS-CARD-P-005 | 보스 초상화 | 실제 `boss.warlord` 초상화를 해석하고 `enemy-boss-1` 또는 일반 fallback을 사용하지 않음 |
| BOSS-CARD-P-006 | 콘텐츠 fail-fast | 봉인 icon·보스 초상화·패턴 참조가 누락되면 fallback 없이 콘텐츠 검증 실패, 비용·세션·공유 상태 불변 |
| BOSS-CARD-P-007 | 기존 gate 결합 | 3회 완료·에너지 조건과 봉인 상태를 함께 검사하고, 봉인 0인 2단계 PlayerCardPhase에서만 성공 복귀 가능 |
| BOSS-CARD-P-008 | 액션 회귀 실행 | 카드 모드 추가 뒤에도 기존 보스 액션 행동·탄막·봉인 시전 실행 결과가 변경되지 않음 |

#### 수동·시각 Gate

- `1280×720`과 `1920×1080`에서 다섯 한국어 행동명과 값이 한 줄 안에서
  겹치거나 줄바꿈되지 않고 필요 시 기존 HUD 폭 안에서 auto-size되는지 확인한다.
- 봉인 icon·tooltip, 활성 봉인 `2턴→1턴→해제`, 실제 보스 초상화와 성공
  수동 복귀 뒤 다음 진입의 기관총 연사 표시를 확인한다.
- `Game.unity` 실제 진입에서 액션 모드 기관총·유도탄·봉인 탄막의 수치,
  탄환 수·궤적·행동 순서와 `BossModeSealCaster`가 카드 값에 맞춰 바뀌지
  않았는지 확인한다.

---

## 39. 절차적 1층 생성 집중 검증

### 39.1 EditMode

| ID | 대상 | 기대 결과 |
|---|---|---|
| DUNGEON-E-001 | 같은 Seed 계획 생성 | 15~20방 역할·연결 ID·그래프 거리·난이도·footprint·문·통로·장애물·anchor snapshot이 동일 |
| DUNGEON-E-002 | 계획 검증기 | 시작 1, 직행 일반 6, 분기 일반 6~11, 안전 상자 1, 보스 1과 전체 도달성·양방향 연결·외접 비율 1.4:1 이하를 만족 |
| DUNGEON-E-003 | 보스 직행 경로 | 시작→보스 최단 거리가 7간선이고 C1~C6 전투방 6개를 경유 |
| DUNGEON-E-004 | 거리 계층 분위수와 면적 예산 | 같은 거리 방은 같은 Early/Mid/Late band이고 전체 분포가 3:4:3 목표의 계층별 ±1방이며 `WalkableCells.Count` 5구간×3 band의 8~24 전체 적 예산을 정확히 결정 |
| DUNGEON-E-005 | 1~2회 증원 추적 | Early 또는 소형 이하는 1회, Mid·Late 중형 이상은 2회이며 실제 생존 적 또는 미소환 예약이 남으면 전투 완료가 발생하지 않음 |
| DUNGEON-E-006 | 런타임 Room 등록 | 중복 등록은 중복 event 구독·중복 스폰을 만들지 않음 |
| DUNGEON-E-007 | 안전 상자 token | 선택·skip·이탈은 정확히 한 번 완료, 기술 실패는 완료하지 않음 |
| DUNGEON-E-008 | geometry Seed 재현·다양성 | 같은 Seed는 graph·footprint·문·corridor·hazard·anchor가 같고 독립 고정 Seed corpus는 구조 분포·중복률 기록을 생성 |
| DUNGEON-E-009 | 전역 layout validator | room/corridor 교차, 비간선 floor 접촉, wall 틈, 막힌 anchor, pit/spawn 중첩, player 폭 미달 통로와 불가능한 난이도 계층을 거절 |
| DUNGEON-E-010 | 정확한 projection | plan의 floor/wall/pit cell 집합과 runtime Tilemap·Collider·Hazard bounds가 항목별로 일치 |
| DUNGEON-E-011 | 탐색 privacy | current/visited/cleared와 실제 통과 corridor만 영구 저장하고 현재 인접 `AdjacentPreview`는 이동 뒤 재계산 |
| DUNGEON-E-012 | 18장 상한 fixture | 10장 시작, 직행 카드 선택 6회 뒤 16장, 추가 카드 선택 2회 뒤 18장, 총기·skip은 카드 수 미증가 |
| DUNGEON-E-013 | 복합방 비율·유형 | 일반 전투방 80% 이상이 A~E형, F형 0개, E형 최대 3개이며 각 유형 최소 실루엣 조건을 만족 |
| DUNGEON-E-014 | 역할별 면적·장애물 | 장애물 적용 뒤 이동 가능 면적이 역할별 범위이고 장애물은 적용 전 바닥의 8~18%이며 모든 문→anchor 경로가 존재 |
| DUNGEON-E-015 | 문 identity·접근 영역 | 벽면당 2개·방당 6개 이하, 모서리 3셀·문 사이 벽 2셀·깊이 4 접근 영역을 만족하고 같은 벽 문도 독립 ID로 해석 |
| DUNGEON-E-016 | corridor 규칙 | 폭 2~4, 길이 2~20, 긴 통로 20% 이하, 보스 경로 장거리 연속 없음, 통로 내부 적·pit·장애물 없음 |
| DUNGEON-E-017 | 결정론적 예산·fallback | 동일 Seed의 후보 횟수·선택 결과가 동일하고 예산 소진 시 새 탐색 loop 없이 Seed별 검증 완료 fallback 선택 |
| DUNGEON-E-018 | 보상 기회 계산 | 일반 전투 12~17회와 안전 상자 1회를 합쳐 보스 전 completion 기회가 13~18회이며 보스 보상 완료 뒤에만 출구 활성화 |
| DUNGEON-E-019 | 안개 공개 집합 | 방 진입은 방·테두리 hard cell만 공개하고 fade가 판정을 넓히지 않으며 실제 통과 corridor cell/segment만 영구 공개 |
| DUNGEON-E-020 | 미니맵 탐색·가시성 | 표시 방은 모든 visited와 그 direct neighbour의 정확한 합집합이고 2-hop은 제외한다. 실제 edge 중 양 끝 visible·한쪽 이상 visited만 전체 corridor로 표시하며 preview-preview는 제외한다. 일반 preview `?`, Boss·SafeChest 의미 이미지, 무방향 원형 player를 검증하고 `ActiveRoom != null` 전체 수명에는 숨긴다. |
| DUNGEON-E-021 | 바닥 타일 가중 선택 | 같은 Seed·cell은 같은 타일을 선택하고 다른 Seed는 충분히 다른 분포를 만들며 35:24:18:12:8:3 목표 비율과 잘못된 가중치 거절을 검증 |
| DUNGEON-E-022 | 미니맵 축소 레이아웃 | 1280×720과 1920×1080에서 패널 434×314, 콘텐츠 407×257, 우측·상단 여백 20을 유지하고 제목 22·표식 20·표식 rect 28×28은 보존 |
| DUNGEON-E-023 | 면적 경계값 | `WalkableCells.Count` 775/776/819/820/847/848/881/882가 초소형/소형/중형/대형/초대형 경계에 정확히 배치 |
| DUNGEON-E-024 | 파동 분할 | 1회는 약 60/40, 2회는 약 50/25/25이고 정수 나머지는 초기 파동부터 배정되며 합계는 전체 예산과 동일 |
| DUNGEON-E-025 | 증원 임계·재무장 | 첫 파동은 초기 목표의 생존 50% 이하가 된 처치에서 자격을 얻고, 후속 파동도 같은 고정 임계값을 사용한다. 직전 증원 실제 등록 뒤 임계 초과 새 처치는 거부하고 임계값 이하가 되는 새 처치에서만 자격 획득 |
| DUNGEON-E-026 | 구성 역할 프로필 | `EnemyData.Id`, 이동 패턴, `ActionList`의 투사체 행동으로 프로필을 만들며 설정에 없는 개별 적 역할을 추론하지 않음 |
| DUNGEON-E-027 | 파동 구성 제약·공정성 | 고정형 최대 1/3, 투사체 가능 적 최소 1, 3체/6체 최소 2종/3종과 Mid·Late 상위 풀 몫을 절대 조건으로 만족한다. 엄격한 풀 소진과 충돌하면 부적격 후보를 연기하고 누적 사용 횟수·직전 파동·현재 파동 다양성·파생 Seed 순으로 반복을 최소화하며, 절대 조건 자체가 불가능하면 설정 오류 |
| DUNGEON-E-028 | 구성·위치 Seed 영역 분리 | 같은 dungeon Seed·방 ID·wave·spawn 순번과 후보 snapshot은 호출 순서와 무관하게 같은 구성·위치를 재현하며 한 영역의 호출이 다른 영역을 소비하지 않음 |
| DUNGEON-E-029 | 후보 균등 선택 | 대칭 후보와 고정 다수 Seed에서 정렬 순서·영역 편향이 사전 통계 허용 범위 안이며 모든 유효 후보가 동등 확률 |
| DUNGEON-E-030 | 안전 제외 | 벽·pit 인접 1셀, 모든 문 접근 4셀, 상자·출구 2셀, 플레이어 4셀, 적 중심 2셀과 최대 반경 0.5 unit을 위반한 후보 거절 |
| DUNGEON-E-031 | 다중 진입 정적 검증 | 모든 합법적 출입구 진입 영역 합집합과 적 간격을 적용해 초기 동시 배치 목표를 확보하지 못하면 입장 전 계획 거절 |
| DUNGEON-E-032 | 실제 입장 원자 검증 | 현재 플레이어 위치로 초기 파동 전체를 다시 검사하고 실패하면 적 생성·문 잠금·`BattleContext` 시작이 모두 0 |
| DUNGEON-E-033 | 동적 점유 대기 | 증원 후보 부족 시 안전·예산을 낮추지 않고 예약을 유지하며 적 사망·player cell 변경·0.25초 retry tick에서 재평가 |
| DUNGEON-E-034 | 파동 원자 등록·rollback | prefab·`EnemyData`·`ActionList`·collider·중복 사전 검증과 전체 생성·초기화·두 등록소 commit이 모두 성공해야 예약 소비, 중간 실패는 객체·등록을 전부 복구 |
| DUNGEON-E-035 | 카드 처치 예약 | 카드 모드 처치는 다음 파동 하나만 `PendingMode`로 만들고 복귀 완료 전 실제 생성 0, 복귀 뒤 안전 위치에서 정확히 한 파동 소환 |
| DUNGEON-E-036 | 예약 수명주기 | 모드 전환·Pause는 예약 유지, 플레이어 사망·런 종료·조우 취소·Scene 종료·비정상 이탈·controller teardown은 폐기, 새 조우 승계 0 |
| DUNGEON-E-037 | 안전 Seed 재인증 | 기존 8개 자동 승계 없이 topology·연결·상호작용·조우 구성·초기 원자 배치를 통과한 정확히 16개만 pool에 포함 |
| DUNGEON-E-038 | fail-closed fallback | 제한 후보와 16 Seed가 모두 실패하면 예산·간격·안전을 완화하거나 무한 재시도하지 않고 Seed·방 ID·크기·요구/가능 수·단계 오류 반환 |
| DUNGEON-E-039 | 꺾쇠 순수 계산 | 플레이어→적 직선과 48px inset rect 교점, 적 방향 회전, collider bounds가 rect에 닿는 순간 숨김을 상하좌우·모서리에서 검증 |
| DUNGEON-E-040 | 꺾쇠 중첩·설정 | 안정적인 적 ID 순서로 그대로 중첩하고 분산·군집 없음, 22px arm·4px 두께·64도·색/alpha·2px 외곽선의 중앙 설정 변경 반영 |
| DUNGEON-E-041 | 벽 역할·theme 검증 | Basic~LargeHole이 `temple_wall_0..5`와 정확히 대응하고 누락·중복·순서 오류는 fail-fast |
| DUNGEON-E-042 | 결정론적 벽 시각 계획 | 같은 plan·Seed·튜닝은 노후 군집, 장애물별 콘셉트·역할, 방향 metadata, 특수 역할, 언더레이와 identity transform이 동일하며 배경·안개는 Basic만 사용 |
| DUNGEON-E-043 | 확정 벽 튜닝·콘셉트 | 외곽 노후 24%, 4~8셀, 군집 5:3:1, 군집 밖 90:6:4와 `LargeHoleCoverage=0.0005`를 유지하고 내부 장애물 콘셉트 40:30:30 및 역할 표 80:12:8·30:60:10·30:10:60을 적용하며 주 역할 strict plurality와 Basic·Crack·Moss 전용을 검증 |
| DUNGEON-E-044 | 벽 geometry 불변 | 시각 계획 전후 floor/wall/walkable/pit/내부 장애물·예약 셀, topology, door blocker와 wall Collider snapshot이 동일 |
| DUNGEON-E-045 | 벽 identity·특수 역할 적격성 | 모든 Backdrop·방·통로·내부 장애물 벽의 right/up basis는 world right/up이고 음수 scale이 없으며, Collapsed는 inward North 하단, LargeHole은 inward South 상단에만 존재하고 East·West·null·door 제외 셀에는 둘 다 없음 |

### 39.2 PlayMode와 수동 Gate

- `Dev_ProceduralLevel.unity`를 승인된 절차 생성 특수 하네스로 사용할 때 생성 직후 15~20방, 일반 전투방 12~17개,
  C6→보스 연결과 보스 거리 7을 확인한다.
- 여러 고정 Seed의 모든 graph edge를 실제 Player collider 크기로 양방향 검사한다.
  열린 blocker는 통과하고 잠긴 blocker와 비간선 방향은 차단되어야 한다.
- 직사각형·A~E형 복합방의 실제 바닥·벽·Collider 실루엣이 plan cell과 일치하고,
  내부 neck·여러 문·긴 방에서도 방 중앙을 포함한 모든 이동 가능 영역을 통과한다.
- pit 보행 진입은 낙하·환경 피해·walkable 안전 위치 복귀를 만들고 대시 중에는
  낙하하지 않아야 한다. plan pit cell과 `HazardPit` 판정 영역은 일치해야 한다.
- 일반방 최초 진입 시 모든 문이 잠기고, 실제 생존 적과 계획·예약 미소환 증원이 모두
  0이 된 뒤에만 다시 열린다. 카드 모드 처치는 다음 파동 하나만 예약하고 액션 복귀 뒤
  실제 소환하며, 직전 증원 등록 전 누적 처치로 두 파동을 연쇄 소환하지 않는다.
- 초기 파동은 실제 플레이어 위치와 모든 합법적 출입구의 진입 영역을 포함해 전체를
  원자 검증한다. 증원은 동적 점유가 해소될 때까지 일부 소환 없이 대기하고, 생성·초기화·
  `RoomBattleTracker`·`BattleContext` 등록 중 하나라도 실패하면 batch 전체가 rollback된다.
- 문 sprite는 벽 연장선상에 있고 열림·전투 잠금·클리어 해제 상태가 Collider와 같은
  프레임에 일치하며, 보스 문은 색 없이도 일반 문과 구분되어야 한다.
- 이전 방문 방으로 되돌아갈 수 있고, 분기 미클리어 상태에서도 C6을 클리어하면 보스
  문으로 이동할 수 있다.
- 안전 상자방은 전투 없이 출입하며, 열지 않고 이탈하면 상자가 포기 처리되고,
  기술 실패 후에는 다시 열 수 있다.
- 미진입 방·Backdrop·통로는 안개 상태이며 방 진입 시 방·테두리가 선명해지고 벽
  바깥 3~4타일 fade가 자연스럽게 이어진다. 공개 판정 경계는 정확히 유지하고 지나간
  corridor는 영구 공개한다. 클리어방은 재방문해도 밝다.
- 미니맵은 모든 방문 방의 실제 실루엣과 각 방문 방의 1-hop frontier를 표시하며 과거
  분기로 돌아간 뒤에도 다른 visited 방의 frontier를 보존한다. 2-hop 방과 preview끼리의
  연결선은 표시하지 않고, 표시한 연결은 생성된 corridor cell 전체를 유지한다.
- 일반 미확인 방은 `?`, 보스와 안전 상자는 각각 `boss_warlord_idle_0`과 닫힌 보상 상자
  이미지로 표시한다. 특수 방 진입 revision에는 이미지가 남지 않고 visited 실루엣으로
  전환되며 marker pool을 재사용해도 이전 종류 이미지가 남지 않아야 한다.
- corridor 이동 중에는 출발 방이 current를 유지하고 무방향 원형 플레이어 점만 이동한다.
  `ActiveRoom != null`인 액션·카드·전환·승패 정산 전체 기간에는 즉시 숨김 상태이고 다음
  render frame까지 alpha 0이 된다. 승리·준비 실패·floor abort로 null이 되면 첫 표시 frame에
  숨김 중 이동한 최신 위치로 복원하며, active 방을 유지하는 패배에서는 계속 숨긴다.
- Edit/Play 상태 모두에서 legacy 방·타일맵·포털·직렬화 Room 참조가 0개이고 생성 root,
  탐색 상태와 Room event 구독이 재생성 뒤 한 세트만 남아야 한다.
- 생성 로딩 중 월드·HUD·미니맵이 보이지 않고 입력이 차단되며, 검증 완료 뒤 모두
  한 번에 활성화된다. 실패 시 부분 생성 월드를 노출하지 않고 재시도 가능한 오류를 보인다.
- 최종 자동·수동 인수는 `Assets/Scenes/Game.unity`에서 수행하고
  `Assets/Scenes/Development/Dev_ProceduralLevel.unity` 결과는 보조 회귀로만 사용한다.
  두 Scene에서 frozen Presenter 참조와 `BossRoomIcon`, `SafeChestRoomIcon`, `PlayerDot`
  구조·sprite·크기·비율 보존·raycast 비활성을 확인한다.
- 1280×720과 1920×1080에서 방·Backdrop·문·corridor·pit·보스 표식·미니맵과 액션 HUD의
  체력·탄약·재장전, 화염방사기 투사체, 플레이어 sprite·animation, 최신 카드 UI를 캡처한다.
  대표 직행의 Start 제어 가능 시점부터 보스 처치 보상 등장까지 10~15분과 생성 시간을
  Seed·경로·전투/보상 수·pause·사망·재시도 포함 여부와 함께 관찰 기록한다. 생성 2초는
  권장 관찰값이며 완료 실패 기준으로 사용하지 않는다.
- 1280×720과 1920×1080에서 활성 방의 화면 밖 실제 생존 적마다 action-mode 꺾쇠가
  플레이어-적 직선 위에 표시되고 적 bounds가 48px 표시 해제 여백에 닿는 순간 사라지는지
  확인한다. 초기 적과 화면 밖 증원에 동일하게 적용하고 카드 모드·사망 적·미소환 예약에는
  표시하지 않는다. 같은 방향은 ID 순서로 중첩하며 HUD/minimap 회피로 방향을 왜곡하지 않는다.
- 초소형 Early, 중형 Mid, 초대형 Late를 수동 플레이해 피할 가치가 있는 탄막과 전투
  압박 지속을 함께 기록한다. 액션 활성 전투 시간 Early 45~75초, Mid 60~90초,
  Late 90~120초는 관측 범위이며 벗어나도 자동 실패나 완료 차단으로 처리하지 않는다.
- 전체 최대 24체·예상 동시 최대 12체인 Late 조우에서 CPU frame time, projectile 수,
  화면 혼잡을 관측한다. 적 예산과 독립된 꺾쇠 pool은 30개를 유지하며 indicator와 pending
  retry가 warm-up 뒤 managed allocation 0 B/frame인지 확인한다. frame time 자체는 이번
  기능의 자동 합격 임계값이 아니다.
- 체력 0에서는 GameOver가 정상 진행되고 입력·전투가 멈춘 채 결과 UI가 표시된다.
- 특수 하네스에서 수행한 항목 중 실제 게임 경로에 적용되는 항목은 `Game.unity`에서 다시
  확인한다. 이 최종 확인 전에는 절차 전투 통합 완료로 판정하지 않는다.
- Web 빌드는 명시적 요청이 없으므로 이 기능의 완료 Gate에는 포함하지 않는다.

### 39.3 Temple 벽 시각 다양화 Gate

- `ProceduralWallVisualPolicyTests`는 역할 매핑·구성 오류·결정성·외곽 군집·희소 큰 구멍,
  네 지원 크기의 내부 장애물 콘셉트와 strict plurality를 검증한다. 강제 역할 fixture는
  내부 장애물에 Basic·Crack·Moss만 존재하고 Pillar·Collapsed·LargeHole이 없음을 확인한다.
- 같은 fixture에서 모든 결정의 quarter turn은 0이어야 한다. Collapsed는 inward North,
  LargeHole은 inward South에서만 허용하며 East·West·null과 door 제외 셀에는 둘 다 없어야 한다.
  LargeHole 목표는 기존 전체 방향 안전 후보 분모로 계산하고 South 비인접 가용량이 충분하면
  정확히 채우며 부족하면 가용량에서 멈춘다.
- `ProceduralLevelGeometryPlayModeTests`는 모든 wall과 Backdrop의 local right/up이 world
  right/up과 같고 reflection이 없으며 기존 sprite-center anchor translation을 유지하는지
  검증한다. Collapsed underlay도 identity이고 셀 집합은 최종 Collapsed와 정확히 같아야 한다.
  `WallUnderlayTilemap` sorting `-5`와 wall `-4`, Tilemap 셀, pit·door·Collider snapshot은 유지한다.
- 실제 `Game.unity` 진입 경로가 기존 theme와 materializer를 통해 새 정책을 소비하고
  여섯 역할 참조, 언더레이, 누락 참조와 Console 오류가 없는지 확인한다. 직렬화 변경은 만들지 않는다.
- 대표 고정 Seed에서 Basic·Crack·Moss 중심 내부 장애물, Backdrop·방·직선 및 dogleg 통로·door
  접합·오목 경계, South 상단 LargeHole과 North 하단 Collapsed 관찰 위치를 기록한다. 최종 미감은
  사용자가 일반 Game 카메라와 close crop으로 판정하며 자동 검증 결과로 시각 통과를 대신하지 않는다.
- Web 빌드·브라우저 검증은 명시적 요청이 없으면 실행하지 않으며 이 기능의 완료 Gate에
  포함하지 않는다.

## 40. Game 절차 전투 승격 검증 현황

### 40.1 현재 확인된 자동 결과

- 재컴파일: `completed`, `failed=false`
- EditMode:
  - `NormalEnemyEncounterCatalogTests` 16/16
  - `ProceduralLevelSceneStructureTests` 2/2
  - `ProceduralCombatPromotionSceneStructureTests` 4/4
  - `NormalEnemyEncounterPolicyTests` 26/26
  - `EnemyWaveCompositionPolicyTests` 18/18
  - `EnemySpawnPlacementPolicyTests` 17/17
  - `RoomSpawnPointTests` 17/17
  - `RoomReinforcementStateMachineTests` 8/8
  - `RoomBattleTrackerTests` 15/15
  - `OffscreenEnemyIndicatorMathTests` 10/10
  - `RunProgressTests` 33/33
- PlayMode:
  - `ProceduralCombatPromotionPlayModeTests` 2/2: Game smoke·indicator와 Boss 보상,
    portal, 단일 reload, 다음 계획, 체력 이월
  - `MainMenuPlayModeTests` 4/4: 첫 실행 `Tutorial` 경로 포함
  - `ProceduralLevelScenePlayModeTests` 9/9
  - `ProceduralRoomCombatPlayModeTests` 13/13
  - `OffscreenEnemyIndicatorPlayModeTests` 3/3: 결합 절차 테스트 뒤 재실행도 통과
  - 결합 `testName=Procedural` 31/31
  - 결합 순서 뒤 `ProjectileCollisionTests` 10/10

초기 test-first missing type compile red, delegate compile 문제, 적 1체 indicator assertion 오류,
`NewScene(Single)` 뒤 settings/catalog asset wrapper 무효화 문제는 구현 중간에 수정되었다.
마지막 항목은 Scene 생성 뒤 settings/catalog를 다시 로드하도록 해결했으며 위 현재 결과에는
남아 있는 실패로 집계하지 않는다.

### 40.2 검증 경계

- 현재 live Editor는 Play Mode 종료·컴파일 유휴 상태이며, Pipeline Console cursor
  `299959` 이후 새 error/exception은 0건이다. cursor 이전의 취소된 잘못된 전체-suite
  실행 로그는 현재 결과로 사용하지 않는다.
- 전체 EditMode·PlayMode suite는 실행하지 않았다. 위 집중 fixture가 승인된 필수 Gate다.
- 사용자가 실제 Game에서 1280×720·1920×1080 indicator 위치·표시 해제 여백·UI 비간섭,
  Early/Mid/Late 전투 밀도·탄막 압박, 최대 예산 상황의 플레이 성능과 전투 종료를 직접
  확인하고 수동 Gate 완료를 보고했다. 시간 범위는 관찰값이지 자동 합격 기준이 아니다.
- Web 빌드·브라우저 검증은 요청되지 않아 실행하지 않았다.

## 41. 카드 제거 보상 검증 계약

#### EditMode

| ID | 조건 | 기대 결과 |
|---|---|---|
| REMOVE-E-001 | 시작 프로필 기본 공격 슬롯 3장/4장 | 3장은 거부, 4장은 허용 |
| REMOVE-E-002 | 런타임 기본 공격 슬롯 2장 중 1장 제거 | 1장 유지, 총 덱 수와 무관하게 성공 |
| REMOVE-E-003 | 마지막 기본 공격 슬롯 제거 | 선택과 최종 확인에서 모두 거부, 덱 불변 |
| REMOVE-E-004 | 같은 `CardData` 참조가 여러 장인 덱의 안정 인덱스 선택 | 선택한 원래 인덱스의 정확한 복사본만 제거 |
| REMOVE-E-005 | 일반·보스·안전 상자 고정 난수 경계 | 각각 15%·100%·50%, 후보 최대 1 |
| REMOVE-E-006 | 보스·안전 상자 제거 성공 | 제거와 총기 보장 슬롯이 서로 다른 슬롯으로 공존 |
| REMOVE-E-007 | 적격 카드 없음 | 제거 확률을 소비하거나 슬롯을 비우지 않고 기존 후보 규칙으로 채움 |
| REMOVE-E-008 | 취소·stale 인덱스·예상 카드 불일치·기술 실패 | 동일 최초 후보 복구, 덱과 완료 토큰 불변 |
| REMOVE-E-009 | 정상 확인·중복 확인·중복 콜백 | 제거 1회와 완료 1회만 반영 |
| REMOVE-E-010 | 획득 풀 중앙 검증 | 정확한 12종이며 기본 방어와 모든 기본 공격 계열 없음 |
| REMOVE-E-011 | 공식 Catalog 검증 | 6종 매핑 일치, `weapon.pistol`·`card.basic_attack.pistol` 없음, null/blank만 `weapon.sniper` 복구 |
| REMOVE-E-012 | 실제 카드 View 바인딩 | 제거 항목이 production `CardView` 기반 Variant의 이름·비용·설명·전용 원화를 표시하고 선택 listener는 제거 View 하나만 소유 |
| REMOVE-E-013 | 중복 카드 인스턴스 | 같은 `CardData` 참조가 여러 장이면 합치지 않고 안정 덱 인덱스별 카드로 모두 표시 |
| REMOVE-E-014 | 반응형 카드 Grid | 1280×720은 4열, 1920×1080은 6열이며 첫 표시와 해상도 변경 모두 중앙 정렬·세로 Scroll·상단 초기화 유지 |
| REMOVE-E-015 | 비적격 카드 상태 | 제거 불가 카드도 보이되 클릭 불가, dim overlay와 정책 실패 사유를 표시하고 키보드 탐색에서 건너뜀 |
| REMOVE-E-016 | 25장 이상 확장 | 초기 24개 Prefab 인스턴스를 초과하면 같은 제거 카드 Variant를 복제하고 마지막 안정 인덱스까지 선택 가능 |
| REMOVE-E-017 | 카드 제거 보상 원화 Import | `art_reward_card_removal.png`가 512×336, Sprite/Single, Point, mipmap Off, Clamp, sRGB, 무압축 계약을 만족 |

#### PlayMode·수동

- 1~4장 덱에서 카드 세션 진입, 5장 최대 드로우와 버린 더미 재순환을 검증한다.
- 제거 선택, 카드 이름 최종 확인, 선택·확인 취소, 기술 실패 복구, 빠른 이중 확인을 검증한다.
- 제거 선택 화면에서 실제 카드 원화·이름·비용·설명, 중복 카드 개별 표시, 비적격 overlay, 포인터·키보드 focus를 검증한다.
- 1280×720 4열과 1920×1080 6열에서 카드 겹침·잘림 없이 세로 스크롤되고 재개방 시 최상단으로 복귀하는지 검증한다.
- 일반·보스·안전 상자에서 제거 슬롯과 총기 보장 슬롯의 배치 및 완료 후 다음 전투·층 이동을 검증한다.
- 카드 제거 보상 슬롯의 CardView 공용 194×126 원화 영역에 전용 원화가 표시되고 두 기준 해상도에서 카드 분해 의미가 식별되는지 검증한다.
- 일반·보스·안전 상자 보상에서 같은 카드를 손패와 비교해 프레임, 비용 배지, 설명 패널, 원화 위치, TMP 폰트·크기·정렬이 같고 3·5개 슬롯이 1920×1080 및 1280×720에서 겹치거나 늘어나지 않는지 검증한다.
- U1은 문서 전용이며 `behavior_changed=false`다. 자동·Unity 테스트는 의도적으로 실행하지 않고 `rg` 기반 정적 문서 검색만 수행한다.

## 42. 무한 런·사망 점수 검증 계약

| ID | 테스트 | 기대 결과 |
|---|---|---|
| ENDLESS-E-001 | 1층·4층 공통 배율 | 1층 1.0, 4층 `1.1^3`; HP와 액션·보스·카드 직접 피해에 기존 반올림으로 한 번만 적용 |
| ENDLESS-E-002 | 상태 피해 회귀 | 화상 등 상태 피해·수치·지속시간은 층과 무관 |
| ENDLESS-E-003 | 1~3층 시간표와 4층 이후 확장 | 5/8/12/15분, 7/11/16/20분, 9/14/20/27분 사용 후 등급별 3층 값 × `1.1^(floor-3)` |
| ENDLESS-E-004 | 고정 시간 점수 | S/A/B/C/제한 초과 완료가 `250/200/150/100/50`, 미완료가 0이며 등급 내부 보간 없음 |
| ENDLESS-E-005 | 미완료 층 사망 | 클리어·시간 0, 해당 층 처치 `2/6/20` 합계에 현재 층 배율을 한 번 적용 |
| ENDLESS-E-006 | Late·Boss 처치 | Early·Mid 비보스 2점, Late 비보스 6점, Boss 20점 우선, 모드 전환·중복 callback에도 한 번만 집계 |
| ENDLESS-E-007 | 층별 최종 산식 | `500 + 처치 + 시간` 뒤 `1 + (floor-1)×0.05`를 한 번 적용하고 최근접 정수 반올림, 전역 999 상한 없음 |
| ENDLESS-E-008 | 사망 봉인과 최고 기록 | 마지막 처치 뒤 한 번 봉인, 최고 총점·최고 도달 층 독립 갱신, read-back 실패 시 기존 기록 유지 |
| ENDLESS-E-009 | 대표 3층 계산 | 원점수 898, 배율 `×1.10`, 최종 점수 988 |
| ENDLESS-P-001 | 포털 전환과 clock | 포털 transaction 한 번, 로딩 제외, 다음 플레이 가능 층에서 이전 기록 확정과 새 clock 시작 |
| ENDLESS-P-002 | 무점수 포기 | Pause 메인 이동은 결과·최고 기록 저장 없이 transient run만 초기화 |
| ENDLESS-P-003 | 결과 화면 | 현재 결과와 독립 최고 기록, 전체 완료 층 스크롤, 0개 empty state, 저장 실패 상태와 버튼 latch |
| ENDLESS-E-010 | Tutorial 0층 원장 | 0층을 playable floor로 커밋하고 0→1 전환할 수 있으나 완료 층·처치·시간 점수를 만들지 않으며 적 배율은 1층 기준 |
| ENDLESS-P-004 | 층 전환 로딩 종료 Gate | 포털 진입 직후 reload를 시작하고 최소 표시 시간과 던전 생성 완료 중 늦은 조건까지 전환 UI 유지, 전환 중 일반 생성 문구 억제, 생성 오류는 표시 |
| ENDLESS-E-011 | 보스층 체력 회복 계산 | 현재 체력에 최대 체력의 50% 올림값을 더하고 최대 체력으로 제한하며 0층은 회복하지 않음 |
| ENDLESS-P-005 | 포털 체력 회복 이월 | 보스층 포털 진입 전 40/100 체력이 다음 층에서 90/100으로 시작 |

## 43. 변경 이력

| 버전 | 날짜 | 변경 내용 | 작성자 |
|---|---|---|---|
| 2.5.1 | 2026-08-10 03:05 KST | 손패 CardView 기반 보상 Variant, Game 5개 배선, 보상 태그 평문화·제거 원화·재바인딩·단일 클릭·두 해상도 시각 계약 추가 | 이서영 |
| 2.5.0 | 2026-08-09 23:00 KST | 보스층 완료 후 최대 체력 50% 회복 계산과 실제 포털 이월 검증 추가 | 이서영 |
| 2.4.0 | 2026-08-09 20:37 KST | Tutorial 0층 비점수 처리와 최소 표시 시간·던전 생성 완료 이중 Gate 및 일반 생성 문구 억제 검증 추가 | 이서영 |
| 2.3.0 | 2026-08-09 18:56 KST | 층별 `500 + 처치 2/6/20 + 고정 시간` 원점수, 5%p 층 배율·반올림·미완료 처리 검증 계약 반영 | 이서영 |
| 2.2.0 | 2026-08-09 01:46 KST | 무한 층 공통 배율, 시간·처치·층 우선 점수, 포털 clock, 사망 봉인·결과·무점수 포기 검증 계약 반영 | 이서영 |
| 2.1.3 | 2026-08-09 00:50 KST | 보스 카드 패턴 검증과 최신 카드 피해·효과·Temple 검증 변경 이력의 병합 정합 | 이서영 |
| 2.1.0 | 2026-08-08 16:10 KST | 보스 5단계 exact 콘텐츠·schema·rollback·봉인·커서·HUD·Game 경로와 액션 행동·탄막 불변 회귀 검증 행렬 추가 | 이서영 |
| 2.1.1 | 2026-08-08 21:05 KST | 방패 밀치기·방패 던지기 단일 산식과 새 경계값 검증 계약 반영 | 이서영 |
| 2.1.2 | 2026-08-08 22:10 KST | 소각 소비 화상당 7 피해와 방탄판 강화 무상한 획득 검증 계약 반영 | 이서영 |
| 2.1.0 | 2026-08-08 19:30 KST | 카드 공격 13종 수치·단계별 내림·오버플로 원자성, 화상 중첩당 3 피해, 19종 설명·방탄판 강화 전수 검증 계약 추가 | 이서영 |
| 2.0.1 | 2026-08-08 14:14 KST | 미니맵 최종 인수 Gate와 Temple 내부 장애물 콘셉트·identity·특수 역할 방향 회귀 Gate의 병합 정합 | 이서영 |
| 1.10.0 | 2026-08-08 12:41 KST | 내부 장애물 콘셉트·strict plurality, 전체 벽 identity, North Collapsed·South LargeHole와 geometry·door·Collider 회귀 Gate 반영 | 이서영 |
| 2.0.0 | 2026-08-08 07:50 KST | 카드 제거 최신 회귀 계약 위에 visited 1-hop frontier와 preview edge privacy, 보스·안전 상자 이미지, `ActiveRoom` 수명 및 Game 최종 인수 Gate 통합 | 이서영 |
| 1.9.5 | 2026-08-08 03:28 KST | 신규 총기 기본 공격 3종을 포함한 원화 13종·실제 플레이 19종 계약과 카드 제거 production CardView Variant·중복 인스턴스·반응형 Grid·비적격·25장 확장 검증 추가 | 이서영 |
| 1.9.4 | 2026-08-08 03:12 KST | 카드 제거·6종 매핑과 Temple 벽 basis·underlay 회귀 검증 계약의 병합 정합 | 이서영 |
| 1.9.3 | 2026-08-07 17:33 KST | 벽면 opening·Basic full basis 연속성과 floor underlay world-aligned 회귀 계약 분리 | 이서영 |
| 1.9.2 | 2026-08-07 15:39 KST | 방향성 벽의 열린 면·벽 진행 방향 보존과 Collapsed wall·underlay 동일 transform 회귀 계약 반영 | 이서영 |
| 1.9.1 | 2026-08-07 07:12 KST | Crack·Moss 전역 연결 성분 최대 3셀 회귀 계약과 강제 경계 fixture 반영 | 이서영 |
| 1.9.0 | 2026-08-07 05:17 KST | 카드 제거의 최소 슬롯·안정 인덱스·출처별 확률·12종 풀·복구·exactly-once·6종 매핑 검증 계약 추가 | 이서영 |
| 1.9.0 | 2026-08-07 06:42 KST | Temple 벽 역할·확정 튜닝·결정성·geometry 불변 자동 검증과 두 해상도 수동 시각 Gate 추가 | 이서영 |
| 1.8.0 | 2026-08-07 02:25 KST | 고정 Dev Scene 검증 단계를 제거하고 Game 기반 임시 Scene, 특수 하네스 범위와 `Game.unity` 최종 인수 Gate 정립 | 이서영 |
| 1.7.2 | 2026-08-07 00:01 KST | 사용자 직접 Game 수동 플레이·두 해상도 시각·최대 예산 성능 Gate 완료 반영 | 이서영 |
| 1.7.1 | 2026-08-06 23:38 KST | 리뷰 수정 뒤 실제 portal 물리 진입·Scene 정리 회귀 통과와 최종 유휴 Console cursor 이후 오류 0건 반영 | 이서영 |
| 1.7.0 | 2026-08-06 22:45 KST | 실제 Game 절차 전투 승격의 집중 EditMode·PlayMode 통과 결과, 해결된 중간 실패, 잔여 Console·수동·Web·전체 suite 경계 기록 | 이서영 |
| 1.6.1 | 2026-08-06 KST | 8~24 예산, 전체 최대 24·예상 동시 최대 12와 모든 증원의 고정 임계 경계 회귀 기대값 반영 | 이서영 |
| 1.6.0 | 2026-08-06 KST | 5×3 예산·1~2회 증원, 절대 구성 조건·사용 횟수 기반 유형 공정성, 결정론적 원자 배치, 16 Seed, 공유 완료 Gate, 카드 예약과 action 꺾쇠 자동·수동 기대값 동기화 | 이서영 |
| 0.9.1 | 2026-08-01 03:56 KST | Web 빌드를 사용자 명시 요청 시에만 수행하는 프로젝트 공통 정책으로 기존 일일 실행 문구를 동기화 | 이서영 |
| 0.9.0 | 2026-08-01 02:54 KST | 신규 MVP 카드 원화 10종의 정확한 ID·경로·고유성·Import·fallback 배제·Builder 원자성/재실행·직접 바인딩·두 해상도 시각 검증 계약 추가, Web 빌드는 명시 요청 시에만 수행하도록 범위 확정 | 이서영 |
| 0.1.0 | 2026-07-22 | 초기 뼈대 작성 | 이서영 |
| 0.1.1 | 2026-07-23 | 문서 정보 및 변경 이력 형식 추가 | 이서영 |
| 0.2.0 | 2026-07-24 | MVP 둔화 카드의 정상·실패·경계·HUD 테스트 계약 확정 | Codex |
| 0.3.0 | 2026-07-27 | 카드 데모 UI·적 행동 Presentation·자동 설명·상태·더미·피격의 EditMode·PlayMode·통합 Gate 추가 | 이서영 |
| 0.4.0 | 2026-07-27 20:15 KST | WeaponInventory·기본 공격 치환·복합 화상, 최소 피해 제거와 0 피해 Attack 반응, DamageCause·Block 정책 및 후속 액션 5/8/3 검증 범위 추가 | 이서영 |
| 0.5.0 | 2026-07-31 14:50 KST | 공통 시작 덱 8장, 화상 중첩·부분 진행 보존, 둔화 누적·탄환 스냅샷과 화염 방패 치명 반응 검증 범위를 카드 상세 명세와 동기화 | 이서영 |
| 0.5.1 | 2026-07-31 15:13 KST | 동시 사망 패배 규칙 확정에 따라 오래된 Pending 표기를 활성 테스트 기대값으로 교체 | 이서영 |
| 0.5.2 | 2026-07-31 15:19 KST | 화염 방패가 기존 화상에 합산된 뒤 같은 행동 종료 틱을 계산하는 경계 테스트 추가 | 이서영 |
| 0.5.3 | 2026-07-31 15:21 KST | 할로포인트 탄의 오래된 둔화 2턴 기대값을 피해 3 후 Slow 1 계약으로 교체 | 이서영 |
| 0.5.4 | 2026-07-31 15:23 KST | 일반 Block 획득이 기존의 더 긴 수명을 단축하지 않는 경계 테스트 추가 | 이서영 |
| 0.6.0 | 2026-07-31 17:38 KST | MVP 카드 집중 EditMode·PlayMode, ordered 반응 결과, `Dev_CardGame` 8장 Scene과 통합 승격 Gate 반영 | 이서영 |
| 0.6.1 | 2026-07-31 19:01 KST | 공격 해결 콜백의 재진입 덱 변이 거절과 단일 정산 회귀 테스트 추가 | 이서영 |
| 0.6.2 | 2026-07-31 20:07 KST | 신규 MVP 카드 보상 풀 제외와 `Dev_CardGame` 실제 입력·승패 통합 회귀 테스트 추가 | 이서영 |
| 0.7.0 | 2026-07-31 22:56 KST | `Dev_Integration` 8장·3슬롯 승격, 실제 입력 장치 필터 복원 및 전체 EditMode 738/738·PlayMode 110/110 회귀 결과 반영 | 이서영 |
| 0.7.1 | 2026-07-31 23:08 KST | 기존 통합 Scene 덮어쓰기 거부, 실제 카드 hitbox·전환 clock 검증 추가 및 최종 EditMode 741/741·PlayMode 110/110 반영 | 이서영 |
| 0.8.0 | 2026-08-01 KST | 프로필별 슬롯 검증과 방밀·화상 14장 선택·동일 조건 비교 테스트 계약 추가 | 이서영 |
| 1.0.0 | 2026-08-01 16:07 KST | 더미 오버플로, 3·5개 보상 UI, 정확한 13종 카드 풀과 Dev_CardGame·Dev_Integration Scene 역할 분리 검증 계약 추가 | 이서영 |
| 1.1.0 | 2026-08-02 12:35 KST | 11종 카드 패턴, 적별 커서·transaction, 대상별 상태, Block, 보상 eligibility, 10/14장과 필수 HUD 집중 검증 추가 | 이서영 |
| 1.1.1 | 2026-08-02 20:42 KST | 일반 적 11종 초상, Burn 제거·재적용, Block 감소 후 수치, 간결 tooltip과 상단 HUD 교정 검증 추가 | 이서영 |
| 1.1.2 | 2026-08-02 23:11 KST | 적 의도 한 줄 표시와 다단 공격 총합·Block 수명/결과 미표시 회귀 기대값 추가 | 이서영 |
| 1.1.3 | 2026-08-02 23:35 KST | 준비 의도 고정 영역의 `준비 중` 표시 회귀 기대값 추가 | 이서영 |
| 1.2.0 | 2026-08-03 KST | 의미별 적 의도 Sprite, 방패 위치·총량 표기와 직접 공격 관통 시 깨짐 피드백 검증 계약 추가 | 이서영 |
| 1.3.0 | 2026-08-04 KST | 절차적 geometry·player 폭 물리·HazardPit·탐색 privacy·legacy 0개·10→18장 및 두 해상도 검증 Gate 추가 | 이서영 |
| 1.4.0 | 2026-08-04 KST | 15~20방 복합 geometry·다중 문·거리 분위수·fallback·안개·미니맵·로딩·HUD 회귀 검증 Gate 확장 | 이서영 |
| 1.5.0 | 2026-08-05 KST | 바닥 타일 가중치 재현·분포·오류 입력과 두 해상도 미니맵 고정 크기 회귀 검증 추가 | 이서영 |
