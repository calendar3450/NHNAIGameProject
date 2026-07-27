# M3 카드 전투 구현 현황 및 2026-07-24 통합 결과

## 0. 문서 정보

| 항목 | 내용 |
|---|---|
| 문서 상태 | 역사적 구현 기준본 |
| 버전 | 1.1.2 |
| 큰 기능 단위 | M3 카드 모드 구현 |
| 최초 작성일 | 2026-07-23 |
| 최종 수정 시간 | 2026-07-28 01:25 KST |
| 담당자 | 이서영 |
| 관련 작업 범위 | `CARD-001`~`CARD-009`, `CONTENT-004`, `MODE-006/007/010/011` |
| 검증 Scene | `Assets/Scenes/Development/Dev_Integration.unity` |
| 대체 문서 | [M3_CARD_MODE_INTEGRATED_PROGRESS_2026-07-24.md](../2026-07-24/M3_CARD_MODE_INTEGRATED_PROGRESS_2026-07-24.md) |

## 1. 보고 기준

- 최초 작성일: 2026-07-23 (KST)
- 구현 현황 기준일: 2026-07-24 (KST)
- 범위: M3 카드 전투를 중심으로 한 `CARD-001`~`CARD-008`, 관련 테스트, 개발 검증 Scene, 방어도 수명주기
- 병합 기준:
  - PR #8: `CARD-001` 카드 정적 데이터
  - PR #9: `CARD-002`~`CARD-005` 덱·드로우·에너지·공격 카드 흐름
  - PR #10: `CARD-006`~`CARD-008`, 카드 검증 Scene, 카드 턴 방어도 만료
- 테스트 상태: 사용자 확인 기준 전체 EditMode 및 PlayMode 테스트 통과
- 제외: 로컬에만 존재하는 Font, Render Pipeline, `ProjectSettings`, `.omc` 변경

판정은 다음 기준을 사용한다.

| 판정 | 의미 |
|---|---|
| 완료 | 작업 ID의 런타임 계약과 관련 자동화 테스트가 구현됨 |
| 부분 완료 | 핵심 일부는 구현됐지만 문서가 요구하는 전체 모드·시간·Scene 통합이 남음 |
| 미완료 | 구현 또는 요구 테스트의 근거가 없음 |
| 보류 | 문서에서 MVP 제외 시 보류를 허용한 항목 |

문서 충돌 시 [COMBAT_RULES.md](../../COMBAT_RULES.md), [GAME_STATE_FLOW.md](../../GAME_STATE_FLOW.md), [TECH_ARCHITECTURE.md](../../TECH_ARCHITECTURE.md), [CONTENT_DATA.md](../../CONTENT_DATA.md), [DEVELOPMENT_PLAN.md](../../DEVELOPMENT_PLAN.md), [TEST_PLAN.md](../../TEST_PLAN.md) 순서를 적용했다.

---

## 2. 금일 구현 커밋

| 작업 | 커밋 | 주요 내용 |
|---|---|---|
| CARD-001 | `4ac5360` | `CardData`, `CardEffectData`, enum, 데이터 검증 |
| CARD-002 | `32155f1` | `CardRuntime`, `DeckRuntime`, 네 카드 영역 소유권 |
| CARD-003 | `05f22c9` | 드로우, 버림 재활용, 셔플, 손패 정리 |
| CARD-004 | `e3c0a6a` | 에너지 최대값·소비·회복·변경 이벤트 |
| CARD-005 | `974c8c1` | 공격 카드 검증과 공통 피해 파이프라인 연결 |
| CARD-006 | `2c9dcf4` | 방어 카드와 공통 `PlayerState.Block` 연결 |
| CARD-DEV-001 | `a2b8e46` | 카드 런타임 통합 검증 Scene과 Controller |
| CARD-007 | `ac4661d` | 드로우 카드, 턴 종료, 적 행동, 다음 턴 준비 |
| CARD-008 | `13c2112` | 카드 View·손패·전투 HUD와 입력 연결 |
| BLOCK-001 일부 | `e9eacf2` | 조절 가능한 카드 턴 단위 방어도 만료 |
| 검증 확장 | `f826fe7` | 12장 덱, 카드 수 보존, 3×1~3 적 의도 검증 |

---

## 3. CARD 작업 ID별 현황

| ID | 문서 계획 | 현재 구현 | 테스트 근거 | 판정 |
|---|---|---|---|---|
| CARD-001 | 카드 정적 데이터 정의 | `CardData`, `CardEffectData`, 타입·대상·희귀도·효과 enum, `TryValidate` 구현 | `CardDataTests` | 완료 |
| CARD-002 | 런타임 카드와 덱 영역 | 독립 `CardRuntime` 생성, Draw·Hand·Discard·Exhaust 단일 소유, 읽기 전용 공개 | `CardRuntimeTests`, `DeckRuntimeTests` | 완료 |
| CARD-003 | 손패 및 드로우 | Fisher–Yates 셔플, 드로우, 버림 더미 재활용, 단일 카드 버림, 전체 손패 버림, 변경 이벤트 | `DeckRuntimeFlowTests` | 완료 |
| CARD-004 | 에너지 | 기본 3/3, 사용자 지정 최대값, 원자적 비용 소비, 턴 시작 회복, 에너지 이벤트 | `DeckRuntimeEnergyTests` | 완료 |
| CARD-005 | 공격 카드 | 사전검증 후 비용 차감 → `CardEffectResolver` → `DamageResolver` → 버림 이동, 실패 시 상태 불변 | `CardBattleControllerTests` | 완료 |
| CARD-006 | 방어 카드 | Self 방어 카드가 공통 `PlayerState.Block`을 증가시키며 에너지·손패·버림 흐름 공유 | `CardDefenseFlowTests` | 완료 |
| CARD-007 | 턴 종료와 적 행동 | 드로우 카드, 2단계 턴 종료, 적 공격·방어 행동, 완료 턴 증가, 다음 턴 에너지 회복·드로우, 처리 잠금 | `CardDrawFlowTests`, `CardTurnControllerTests`, `EnemyCardActionResolverTests` | 완료 |
| CARD-008 | 카드 UI | `CardView`, `CardHandPresenter`, `CardBattleHudPresenter`, 카드 Prefab, 클릭·턴 버튼·HUD 이벤트 연결 | `CardViewTests`, `CardHandPresenterTests`, `CardBattleHudPresenterTests`, `CardUiGeneratedAssetTests` | 완료 |

`CARD-008`은 작업 ID 기준으로 완료됐지만 현재 연결 대상은 `Dev_CoreCard.unity`다. 실제 게임 Scene인 `Game.unity` 통합은 수행하지 않았다.

### 3.1 구현된 핵심 흐름

```text
카드 턴 시작
→ 에너지 최대값 회복
→ 최대 5장 드로우
→ 적 의도 표시
→ 플레이어 카드 사용
→ 남은 손패 버림
→ 적 행동
→ 승패 및 완료 턴 판정
→ 방어도 유지 턴 감소
→ 다음 카드 턴 시작
```

공격 카드는 문서의 핵심 이벤트 흐름과 동일하게 `CardBattleController → CardEffectResolver → DamageResolver → EnemyState`를 사용한다. 방어 카드와 적 공격도 별도 카드용 체력·방어도 상태를 만들지 않고 공통 `PlayerState`와 `EnemyState`를 사용한다.

---

## 4. 테스트 계획 대비 현황

### 4.1 덱과 손패

| 테스트 ID | 상태 | 근거 또는 남은 내용 |
|---|---|---|
| CARD-E-001~003 | 완료 | 5장 드로우, 버림 재활용, 부족 시 가능한 수만 드로우 |
| CARD-E-004~006 | 완료 | 카드 사용 시 손패 제거·버림 이동, 턴 종료 시 전체 손패 버림 |
| CARD-E-007~008 | 완료 | 셔플 시 인스턴스 보존, 중복 정의의 독립 런타임 인스턴스 |
| CARD-E-009 | 보류 | `ExhaustPile` 영역은 존재하지만 소멸 카드 이동 API와 효과는 MVP 범위에서 제외 |

### 4.2 에너지

| 테스트 ID | 상태 | 근거 또는 남은 내용 |
|---|---|---|
| CARD-E-020~025 | 완료 | 턴 시작 회복, 비용 0·1·3, 부족·실패 시 상태 불변 |
| CARD-E-026~027 | 완료 | 완료 턴 3회 이후 에너지 3을 정확히 한 번 소비하는 MODE-007 전환 검증 |

### 4.3 카드 효과

| 테스트 ID | 상태 | 근거 또는 남은 내용 |
|---|---|---|
| CARD-E-030 | 완료 | 공격 카드가 선택된 동일 `EnemyState`의 체력을 감소 |
| CARD-E-031 | 완료 | 방어 카드가 동일 `PlayerState.Block`을 증가 |
| CARD-E-032 | 완료 | 드로우 카드가 실제 가능한 수만큼 손패를 증가 |
| CARD-E-033 | 미완료 | `ApplyStatus` 타입은 데이터에 존재하지만 상태 이상 적용은 미지원 |
| CARD-E-034~036 | 완료 | 비선택 적, 대상 없음, 사망 대상 요청의 안전 실패 |

### 4.4 카드 턴

| 테스트 ID | 상태 | 근거 또는 남은 내용 |
|---|---|---|
| CARD-E-040~045 | 완료 | 초기 완료 턴 0, 첫째~셋째 턴 카운트, 적 행동 전후 증가 시점 |
| CARD-E-046 | 완료 | 카드 모드 재진입마다 새 세션으로 덱·손패·에너지·턴·적 의도를 초기화 |

### 4.5 테스트 자동화 작업

`TEST-002`의 덱·카드·에너지 EditMode 테스트는 CARD-001~007 구현과 함께 분산 작성되었다. 데이터 검증, 덱 소유권, 드로우·셔플, 에너지, 공격·방어·드로우 카드, 턴·적 행동의 정상·실패·경계 조건이 각각 자동화되어 있으므로 `TEST-002`는 완료로 판정한다.

UI와 Scene 연결은 PlayMode 테스트로 별도 검증했다.

- 카드 데이터 표시와 클릭 수명주기
- 손패 View 풀 재사용과 순서 유지
- 에너지·턴 단계에 따른 입력 활성화
- 비활성화·재활성화 시 이벤트 및 버튼 중복 방지
- 12개 카드 인스턴스의 영역 간 총합 보존
- Reset과 재초기화 시 이전 상태 구독 해제
- 카드와 탄환이 동일한 적 체력을 사용하는 통합 경로
- `Dev_Integration`의 3턴/에너지 복귀, 생존 적 자동 복귀, Victory/Defeat 및 cleanup

---

## 5. M3 전체 완료 조건 대비 현황

### 5.1 정량 구분

- `CARD-001`~`CARD-009`: **9/9 구현 완료**
- [DEVELOPMENT_PLAN.md](../../DEVELOPMENT_PLAN.md)의 M3 핵심 기능 목록: **17/17 구현 완료**
- M3 Playable Integration 핵심 구현 및 자동화 회귀: **완료**
- M3 Playable Integration 엄격한 인수 Gate: **부분 완료**
- 상태 이상 시간 환산과 액션 시간 기반 방어도 만료를 포함한 M3 전체 Gate: **부분 완료**

카드 런타임, 실제 카드 콘텐츠, 액션↔카드 전환, 비선택 적 정지, 대상 사망 복귀 및 승패 cleanup의
상태 전이는 `Dev_Integration.unity` 기반 자동화로 검증했다. 실제 입력 E2E, terminal 경로별 10-frame
불변성, 실패 주입 및 수명주기 cleanup은 엄격한 인수 Gate의 후속 검증이다. 상태 이상과 방어도 시간
환산은 별도의 기능 후속 범위다.

### 5.2 M3 완료를 막는 항목

| 후속 ID | 상태 | 필요한 작업 |
|---|---|---|
| CONTENT-004 | 완료 | 실제 `CardData`·`CardEffectData` 에셋 5종 생성 및 `M3IntegrationContentTests` 검증 |
| MODE-006 | 완료 | 완료 턴 3회와 플레이어 카드 단계 조건을 전환 정책에 연결 |
| MODE-007 | 완료 | 에너지 3 확인 및 원자적 1회 차감 후 액션 모드 전환 |
| MODE-010 | 완료 | 비선택 생존 적의 발사 스케줄·탄환 생성을 suppression lease로 정지하고 cleanup에서 복구 |
| MODE-011 | 완료 | 선택 적 사망 후 생존 적이 있으면 무비용 액션 복귀, 전멸이면 승리 우선 |
| CARD-009 | 완료 | 매 진입 새 세션으로 덱·손패·에너지·완료 턴·적 의도 초기화 |
| 상태 이상 카드 | 미완료 | CONTENT-006/STATUS 계약과 연계한 `ApplyStatus` 효과 실행 |
| 소멸 카드 | 보류 | MVP 포함 여부 확정 후 Exhaust 이동 API와 CARD-E-009 구현 |

CONTENT-004 완료 근거는 메모리 테스트 데이터가 아니라 `Assets/ScriptableObjects/Cards/`와
`Assets/ScriptableObjects/CardEffects/`의 실제 에셋이다.

---

## 6. BLOCK-001 현황

`BlockRuntime`은 다음 카드 턴 단위 동작을 제공한다.

- 기본 유지 시간 1턴
- 생성자 인자를 통한 유지 턴 수 조절
- 적 행동 완료 후 유지 단위 감소
- 유지 단위가 끝나면 남은 방어도를 0으로 제거
- 피해로 방어도가 모두 소진되면 만료 처리 종료
- 추가 방어도 획득 시 전체 방어도 풀의 유지 시간을 다시 최대값으로 갱신

따라서 CARD-006과 카드 턴에서 필요한 방어도 만료는 구현되었다. 그러나 [TECH_ARCHITECTURE.md](../../TECH_ARCHITECTURE.md)의 전체 `BlockRuntime` 계약과 비교하면 다음이 남아 있다.

- `StatusTimingConfig` 단일 시간 설정
- `UnitProgressSeconds`
- 액션 모드 기준 3초 진행
- 모드 전환 연출 및 Pause 중 시간 정지
- 카드 턴과 액션 시간 사이의 진행량 환산

결론적으로 BLOCK-001은 **부분 완료**다. 테스트 계획 기준으로 카드 턴에 대응하는 BLOCK-E-001~004의 핵심 동작은 검증했지만, BLOCK-E-005의 공통 단위 시간 설정과 BLOCK-P-006은 아직 완료되지 않았다.

---

## 7. 기존 문서에 없던 확정·추가 사항

### 7.1 CARD-DEV-001 통합 검증 Scene

공식 작업표에는 없지만 `Dev_CoreCard.unity`를 CORE-005와 CARD-001~008의 통합 검증 Scene으로 확장했다.

- Scene YAML은 직접 편집하지 않고 `Core005DevSceneBuilder`로 생성
- 공통 플레이어·적 상태와 카드·탄환 피해 경로 검증
- 공격·방어·드로우 카드 및 턴 종료·적 행동 수동 조작
- 체력, 방어도, 에너지, Draw·Hand·Discard·Exhaust 표시
- 실제 카드 에셋 대신 PlayMode 메모리 객체 사용

문서 보정 시 `CARD-DEV-001`을 개발 도구 또는 검증 자동화 작업으로 추가할 필요가 있다.

### 7.2 검증 덱 12장과 카드 총합

초기 5장만 사용하면 버림 더미 재활용과 카드 수 보존을 충분히 관찰하기 어려워 검증 덱을 12장으로 확장했다.

- UI에 전체 카드 수와 네 영역별 수를 함께 표시
- 턴 진행과 버림 재활용 후에도 총 12개 `CardRuntime` 인스턴스 보존
- 실제 콘텐츠 에셋 수 또는 시작 덱 규칙을 12장으로 확정한 것은 아님

### 7.3 임시 적 공격 의도

개발 검증용 적 공격 의도를 매 플레이어 턴마다 다음 중 하나로 선택하도록 했다.

- 피해 3 × 1회
- 피해 3 × 2회
- 피해 3 × 3회

주입 가능한 `IRandomProvider`를 사용하며 HUD 의도 표시와 실제 타격 횟수가 일치한다. 이는 실제 적 행동 데이터의 가중치 선택이나 M8 콘텐츠 정책을 확정한 것이 아니다.

### 7.4 카드 방어도 유지 규칙

기존 문서의 “카드 1턴 = 액션 3초”를 카드 런타임에 적용하면서 다음 세부 동작이 추가로 확정됐다.

- 카드 모드 기본 유지 시간은 1턴
- 유지 턴 수는 생성자 및 개발 Controller의 직렬화 값으로 조절 가능
- 추가 방어도 획득 시 새로 얻은 양만이 아니라 현재 전체 방어도의 유지 시간이 갱신됨
- 적 행동 종료 후 다음 플레이어 단계가 열리기 전에 만료 처리

이 세부 규칙은 이후 `COMBAT_RULES.md`, `GAME_STATE_FLOW.md`, `TECH_ARCHITECTURE.md`, `TEST_PLAN.md` 정합성 작업에서 명문화할 필요가 있다.

### 7.5 카드 UI 수명주기 규칙

UI의 중복 입력과 이전 상태 잔존 구독을 방지하기 위해 다음 동작을 구현 기준으로 확정했다.

- `Bind` 시 기존 런타임 상태 및 클릭 요청 해제
- 비활성화 시 이벤트와 버튼 리스너 해제
- 재활성화 시 현재 상태를 다시 표시하되 중복 구독하지 않음
- Reset·재초기화 시 이전 `PlayerState`, `EnemyState`, `DeckRuntime`, 턴 Controller와 HUD 연결 해제
- 유효하지 않은 재초기화 요청은 기존 정상 세션을 훼손하지 않음

---

## 8. 결론과 다음 권장 순서

현재 버전은 `Dev_Integration.unity`에서 액션 전투 → 카드 대상 선택 → 실제 카드 5종 사용 →
3턴 진행 → 에너지 3 기반 액션 복귀 → 재진입, 대상 사망 자동 복귀, Victory/Defeat cleanup을
검증할 수 있다.

다음 후속 순서를 권장한다.

1. `FOLLOWUP-M3-ACCEPTANCE` 실제 입력 E2E, terminal 10-frame, 실패 주입·수명주기 cleanup
2. STATUS/CONTENT-006 상태 이상 카드와 카드 턴↔액션 시간 환산
3. BLOCK-001의 액션 시간 3초 만료·Pause·전환 통합
4. 운영 Scene 승격 및 Web 빌드 smoke

---

## 9. 2026-07-24 Playable Integration Tranche

`codex/feat/m3-playable-integration` 브랜치에서 다음 M3 통합 핵심 기능을 구현했다.

- `CARD-009`: 카드 모드 진입마다 새 `CardModeSession`을 생성해 완료 턴 0, 에너지 3, 첫 손패 5장, 새 적 의도로 초기화
- `CONTENT-004`: 실제 `CardData`·`CardEffectData` 에셋 5종 추가
- `MODE-006/007`: 완료 턴 3회, 에너지 3, 플레이어 카드 단계, 처리·전환 잠금 조건과 원자적 비용 차감 연결
- `MODE-010`: 비선택 적의 발사 스케줄과 탄환 생성을 suppression lease로 정지하고 복귀 시 진행점 복원
- `MODE-011`: 선택 대상 사망을 카드 처리 이후로 지연하고, 생존 적 존재 시 무비용 액션 복귀·전멸 시 승리 판정 우선
- `Dev_Integration.unity`: 실제 액션 전투, 적 2기, 카드 HUD, 실제 카드 에셋을 연결한 전용 개발 검증 Scene

검증 Scene은 `Game.unity`와 분리했다. `Assets/Scenes/Development/Dev_Integration.unity`가 통합 검증 대상이며,
`Game.unity`는 이 tranche에서 생성하거나 수정하지 않는다.

Unity MCP Test Runner 전체 검증 결과:

```text
EditMode: 309 passed, 0 failed, 0 skipped
PlayMode: 61 passed, 0 failed, 0 skipped
```

`Dev_Integration.unity` Scene 검증 결과(이번 Unity MCP 작업 세션 관찰):

- Scene validation: missing script 0, broken prefab 0, issue 0
- Play/Stop smoke: `ActionBattleController`와 `BattleModeController` 활성, `Time.timeScale == 1`
- 카드 모드 smoke: 실제 적 2기, 카드 세션 활성, 플레이어·적 체력바와 Block 표시, 실제 손패 5장·Draw 7장·총 12장 HUD 표시
- 액션 모드 hint: 카드 진입까지 남은 초와 반경 8 내 적 감지 여부 표시
- 생존 적 자동 복귀, 마지막 적 Victory, 플레이어 Defeat, 3턴/에너지 수동 복귀 PlayMode 테스트 통과
- 프로젝트 Play/Stop Console error 및 warning 0
- Game View 합성 캡처에서 발생한 MCP 패키지 자체 PlayerLoop 오류는 프로젝트 검증에서 제외하고
  Console을 초기화한 뒤 스크린샷 없는 Play/Stop으로 재검증

다음 항목은 후속 작업이며, `FOLLOWUP-M3-ACCEPTANCE` 완료 전까지 Playable Integration Tranche를
완전 완료로 선언하지 않는다. 나머지 두 기능 후속 작업 완료 전까지 M3 전체 Gate도 부분 완료로 유지한다.

- `FOLLOWUP-M3-ACCEPTANCE`: 실제 입력 E2E, Victory/Defeat별 10-frame 불변성, 실패 주입 및 Disable/Destroy/Scene unload cleanup
- `FOLLOWUP-M3-STATUS`: 취약·강화 등 상태 이상 적용과 카드 턴↔액션 시간 환산
- `FOLLOWUP-M3-BLOCK`: 카드 방어도의 액션 모드 3초 만료, Pause 및 전환 시간 처리

---

## 8. 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 1.0.0 | 2026-07-24 KST | 이서영 | 2026-07-23 구현 현황과 2026-07-24 통합 결과 및 후속 Gate를 기록 |
| 1.1.0 | 2026-07-27 13:58 KST | 이서영 | 표준 문서 정보와 버전·수정 시간·담당자를 포함한 변경 이력 추가 |
| 1.1.1 | 2026-07-27 14:07 KST | 이서영 | 카드 모드 구현 기록의 실제 담당자 이름을 반영 |
| 1.1.2 | 2026-07-28 01:25 KST | 이서영 | 날짜별 폴더 이동에 맞춰 상위 명세와 대체 문서 상대 링크를 갱신 |
