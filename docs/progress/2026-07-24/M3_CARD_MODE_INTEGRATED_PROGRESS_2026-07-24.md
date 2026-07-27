# M3 카드 모드 통합 진행 보고서

## 0. 문서 정보

| 항목 | 내용 |
|---|---|
| 문서 상태 | 최신 통합본 |
| 버전 | 1.2.1 |
| 큰 기능 단위 | M3 카드 모드 통합 |
| 최초 작성일 | 2026-07-24 |
| 최종 수정 시간 | 2026-07-28 01:25 KST |
| 담당자 | 이서영 |
| 대상 브랜치 | `codex/card-status-slow`, `feature/weapon-based-basic-attack` |
| 관련 작업 범위 | `CARD-*`, 카드 전환·세션·통합 E2E, `WEAPON-CARD-*` 상위 계약 |
| 검증 Scene | `Assets/Scenes/Development/Dev_Integration.unity` |
| 운영 Scene 정책 | `Game.unity`는 수정하지 않음 |
| 관련 상위 문서 | `COMBAT_RULES.md`, `CONTENT_DATA.md`, `DEVELOPMENT_PLAN.md`, `TECH_ARCHITECTURE.md`, `TEST_PLAN.md` |
| 직전 상태 문서 | [M3_IMPLEMENTATION_STATUS_2026-07-23.md](../2026-07-23/M3_IMPLEMENTATION_STATUS_2026-07-23.md) |

> 이 문서는 2026-07-24에 분산되어 있던 M3 구현 보고서, 진행 감사,
> 카드 둔화 후속 보고서를 통합한 최신 기준 문서다. 구현 현황은 이 문서를
> 우선 참조하고, 전투 규칙·콘텐츠 수치·아키텍처 계약은 상위 명세 문서를 따른다.

> **2026-07-27 규칙 개정:** 아래의 단일 기본 공격 피해 5와 최소 피해 보정
> 검증 기록은 당시 구현 증거로만 유지한다. 활성 계약은 상위 명세 0.4/0.5의
> 시작 기본 공격 슬롯 4장, 무기별 세션 치환과 0 피해 허용 규칙이다.
> 새 계약의 구현·검증은 `WEAPON-CARD-001`~`004`에서 진행하며 아직 완료로
> 기록하지 않는다.

통합 대상은 다음 세 문서다.

- M3 Playable Integration 구현 진행 보고서
- M3 Playable Integration 현재 진행내역 감사
- M3 카드 둔화 후속 구현 보고서

---

## 1. 목적과 범위

M3의 목표는 액션 전투와 카드 전투를 하나의 개발용 Scene에서 연결해 아래
루프를 반복 검증할 수 있게 만드는 것이다.

```text
액션 전투
→ 카드 모드 진입 조건 충족
→ 적 선택 및 카드 전투
→ 카드 3턴 진행
→ 에너지 3을 소비하고 액션 모드 복귀
→ 카드 모드 재진입 시 새 세션 생성
→ 선택 적 사망 시 액션 복귀 또는 전체 적 사망 시 Victory
```

이번 통합 범위에는 카드 모드 세션, 카드 콘텐츠·HUD·손패 UI, 상태 이상
둔화, Room2·Room3 적 구성, 자동화 회귀 검증이 포함된다. 보상, 다음 전투,
운영 Scene, Web 배포는 범위 밖이다.

---

## 2. 최신 상태 요약

| 범위 | 판정 | 최신 상태 |
|---|---|---|
| `CARD-001`~`CARD-009` 카드 런타임 | 완료 | 덱 영역·셔플·에너지·공격·방어·드로우·턴·UI·재진입 세션 초기화 구현 |
| 카드 모드 세션 수명주기 | 완료 | 새 세션 생성, 실패 rollback, 구독 정리, 안전한 Dispose 구현 |
| 액션→카드 전환 | 부분 완료 | 20초·반경 8m·대상 선택·입력 전환·suppression 구현, 실제 입력 E2E는 후속 |
| 카드→액션 전환 | 기능 완료 | 완료 턴 3, 에너지 3, 처리 단계 조건, 원자적 비용 차감 구현 |
| 카드 콘텐츠 | 완료 | 공격·방어·드로우·둔화 4종, 시작 덱 12장(4/4/2/2) |
| 둔화 상태 이상 | 카드 모드 완료 | 피해 ×0.75, 2턴, 재적용 시 지속 턴 합산, HUD 표시 구현 |
| 액션 모드 둔화 | 부분 완료 | 탄환 속도 ×0.75 적용 경로 존재, 6초 만료와 시간 환산은 민정기 후속 |
| 방어도/보호막 | 부분 완료 | 공유 `PlayerState.Block` 계약 구현, 액션 3초 만료와 진행률 보존은 후속 |
| 통합 Scene | 완료 | Room2 3기, Room3 1기, HUD·전투 컨트롤러·카드 대상 연결 완료 |
| M3 전체 인수 Gate | 부분 완료 | 실제 입력 E2E, terminal 다중 frame, 실패 주입, Scene unload 검증 필요 |
| M6 이후 전체 게임 흐름 | 미완료 | 보상·다음 전투·보스 클리어·운영 Scene·Web 제출 Gate 미구현 |

---

## 3. 구현 결과

### 3.1 카드 모드 세션과 전환

- 매 카드 모드 진입마다 `CardModeSession`을 새로 생성한다.
- 전투 덱, 손패, 에너지, 완료 턴, 적 의도를 재초기화한다.
  - 시작 손패: 5장
  - 에너지: 3
  - 완료 턴: 0
  - 전체 덱: 12장
- 세션 생성 또는 첫 턴 시작 실패 시 이전 `BattleContext` 상태를 복구한다.
- 세션 종료 시 카드 런타임, HUD listener, Block 구독, 적 의도와 resolving
  상태를 정리한다.
- 액션 모드 복귀는 완료 턴 3 이상, 에너지 3 이상, `PlayerCardPhase`,
  처리·전환 중이 아님을 모두 만족할 때만 가능하다.
- 복귀 성공 시 에너지 3을 한 번만 소비하며, 실패 요청은 상태를 바꾸지 않는다.

### 3.2 적 정지·사망·terminal 처리

- 카드 모드에서 비선택 생존 적에는 참조 카운트 기반 suppression lease를 적용한다.
- suppression 중 이동, 공격 스케줄, 탄환 생성, `Rigidbody2D` 속도가 정지하고,
  복귀 시 공격 진행점과 이동 정책이 이어진다.
- 선택 적 사망 후 다른 적이 남으면 비용 없이 액션 모드로 복귀한다.
- 마지막 적 사망은 `Victory`, 플레이어 사망은 `Defeat`로 전이하며
  `BattleResolving`에서 terminal simulation을 유지한다.
- terminal latch는 이후 action update와 projectile hit를 차단한다.

### 3.3 카드 콘텐츠와 공유 상태

> 이 절의 기본 공격 1종 수치와 최소 피해 설명은 역사적 구현 snapshot이다.
> 현재 콘텐츠 계약으로 사용하지 않는다.

| 카드 | 비용 | 카드 모드 효과 | 시작 덱 수량 |
|---|---:|---|---:|
| 기본 공격 | 1 | 선택 적에게 피해 5 | 4 |
| 기본 방어 | 1 | 공유 Block 5 획득 | 4 |
| 추가 드로우 | 1 | 카드 2장 드로우 | 2 |
| 둔화 | 1 | 선택 적이 가하는 피해 ×0.75, 2턴 | 2 |

- 카드와 액션은 `PlayerState`, `EnemyState`, `BattleContext`, 전투 결과,
  상태 이상을 공유한다.
- 방어도와 보호막은 별도 효과가 아니며, 두 모드 모두 `PlayerState.Block`을
  사용한다.
- 둔화 재적용은 남은 지속 턴을 합산하고 배율은 중첩하지 않는다.
- 적 기본 공격은 콘텐츠 명세 `3 × 1`을 사용한다. 최소 기본 피해 3 보정 뒤
  둔화 ×0.75를 적용하므로, 기본 적의 카드 의도와 실제 피해는 모두 `3 → 2`다.

### 3.4 HUD와 손패 UI

- 카드 HUD는 플레이어/선택 적의 현재·최대 체력, 체력 Slider, Block,
  에너지, Draw·Hand·Discard·Exhaust·Total, phase, 적 의도를 표시한다.
- 둔화 적용 시 HUD는 남은 턴과 피해·탄속 감소 정보를 즉시 표시한다.
- HUD는 대상 변경, Disable/Re-enable, Unbind, Destroy에서 listener를
  교체·해제하고 현재값을 복원한다.
- 손패는 컨테이너 폭을 넘으면 카드 크기를 축소해 중앙 정렬한다.
- `CardHandPresenter`는 `HorizontalLayoutGroup`과 카드별 `RectTransform`을
  캐시해 `LateUpdate` 재배치 경로의 반복 `GetComponent`를 제거한다.

### 3.5 개발용 통합 Scene

`Dev_Integration.unity`는 Editor builder로 재생성 가능한 개발 검증 Scene이다.

| 방 | 적 구성 | 역할 |
|---|---|---|
| Room2 | 일반 포탑 2기, 영역형 적 1기 | 일반 전투·영역 추적·부채꼴 탄막 검증 |
| Room3 | 추적 적 1기 | 보스 역할·전방위 탄막 검증 |

- `ActionBattleController`는 Room2, Room3 순서로 두 방을 참조한다.
- 두 방의 활성 적은 카드 전환 대상 후보와 상태 생성에 포함된다.
- `BattleModeController`와 `CardDuelRunner`는 동일한 `M3CardBattlePanel` HUD와
  시작 덱을 참조한다.
- Action HUD는 카드 모드 진입까지 남은 20초, 반경 8m 내 적 감지, `TAB` 안내를
  임시 UX로 표시한다.

---

## 4. 검증 근거

### 4.1 최신 선택 회귀 결과

> 이 절의 테스트 결과는 당시 최소 피해 구현에 대한 실행 기록이다. 새 0 피해
> 계약의 검증 결과가 아니며 `WEAPON-CARD-*` 완료 후 별도 진행 문서에 기록한다.

| 구분 | 결과 | 대상 |
|---|---|---|
| EditMode | 71/71 통과 | `DamageResolverTests`, `DamageResolverInvincibilityTests`, `CardBattleControllerTests`, `EnemyCardActionResolverTests`, `StatusEffectsTests`, `M3IntegrationContentTests` |
| PlayMode | 18/18 통과 | `CardBattleHudPresenterTests`, `CardHandPresenterTests`, `M3IntegrationScenePlayModeTests` |
| 컴파일 | 오류 0 | Unity MCP refresh 후 Console 확인 |
| diff 검증 | 통과 | `git diff --check` |

카드 둔화 회귀는 정상·실패·경계·UI 경로를 포함한다.

- 정상: 에너지 차감, 상태 적용, 손패→버린 카드 이동, 이벤트 발행
- 실패: 잘못된 상태 ID, 0 지속시간, 에너지 부족 시 무변경
- 경계: 최소 기본 피해 3 뒤 둔화 적용, 지속 턴 overflow 거부
- UI: 둔화 카드 클릭 후 HUD 상태와 감소된 적 의도 갱신

### 4.2 과거 실행 기록과 재현성 경과

| 시점 | 기록 | 해석 |
|---|---|---|
| 최초 구현 보고 | EditMode 309/309, PlayMode 61/61, Windows Development Build 성공 | 당시 M3 개발 Scene 전체 검증 기록 |
| 진행 감사 | EditMode 309/309, PlayMode 58/61 | `Dev_Integration` Build Profile/shared scene 미등록으로 Scene 로드 전 실패 3건 확인 |
| 후속 통합 | M3 Scene PlayMode 3/3 포함 최신 선택 회귀 통과 | 통합 Scene 카드 세션 초기화와 대상 사망·수동 복귀 경로 재검증 |

과거 전체 실행 수치와 최신 선택 회귀 수치는 실행 범위가 다르므로 같은 Gate로
해석하지 않는다. 전체 Test Runner와 Web 제출 Gate 재실행은 여전히 후속이다.

### 4.3 수동 확인 절차

1. `Dev_Integration`에서 Room2 전투를 시작하고 카드 모드로 전환한다.
2. 카드 5장, 양측 체력, Block, phase가 표시되는지 확인한다.
3. 둔화 카드를 사용해 기본 적의 의도와 실제 HP 감소가 `3 → 2`로 일치하는지
   확인하고, 연속 사용 시 지속 턴이 누적되는지 확인한다.
4. 5장 이상 손패와 좁은 컨테이너에서도 카드가 화면 밖으로 나가지 않는지 확인한다.
5. Room2를 클리어해 Room3으로 이동하고, 두 적 유형에서 카드 전환·정지·복귀를
   확인한다.

---

## 5. 문서 정합성 결정

| 항목 | 최신 결정 |
|---|---|
| MVP 상태 이상 | `status.slow` 둔화와 `status.burn` 화상 2종 |
| 둔화 카드 모드 | 적이 가하는 피해 ×0.75, 2턴 |
| 둔화 액션 모드 | 적 탄환 속도 ×0.75, 명세 지속시간 6초 |
| 둔화 중첩 | 지속시간 합산, 배율 비중첩 |
| 화상 | 강도 4·기본 3단위, 카드 적 행동 종료/액션 3초마다 피해, Block 우선 |
| 보호막 | 별도 상태 이상이 아닌 공유 Block의 액션 모드 표현 |
| 카드 콘텐츠 | 영구 정의 4종·시작 덱 12장, 기본 공격 슬롯 4장을 세션 공격 3종 중 하나로 치환 |

위 표는 최신 상위 계약이며 `WEAPON-CARD-001`~`004` 구현·검증은 아직
완료되지 않았다. 과거 보고서의 Heavy Attack/Heavy Defense 5종 구성,
둔화 1종 한정과 “상태 이상 미완료” 판정은 최신 계약이 아니다. 과거
사실은 앞 절의 명시된 역사적 snapshot과 6절 업데이트 이력으로만 보존한다.

---

## 6. 남은 작업과 담당 경계

### 6.1 카드/통합 후속

- 실제 `TAB`, 마우스 대상 선택, 카드 클릭, 턴 버튼을 잇는 E2E 자동화
- Victory/Defeat의 다중 frame 불변성, 실패 주입, Scene unload cleanup 검증
- 이동형 적과 상태 효과가 포함된 비선택 적 suppression 확대 검증
- 전체 Unity Test Runner와 Build Profile/shared scene 계약 재검증

### 6.2 민정기 담당 액션 모드 후속

- 둔화의 6초 만료
- 카드 1턴↔액션 3초 시간 환산과 Pause·전환 중 시간 정지
- Block의 액션 모드 3초 만료와 모드 간 진행률 보존

### 6.3 M6 이후 전체 게임

- 보상 생성·선택·적용, 다음 전투, 운영 `Game.unity` 승격
- 보스·GameOver·GameClear 연결
- WebGL 빌드, Chrome·Edge 실행, 배포 URL 검증

---

## 7. 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 1.0.0 | 2026-07-24 KST | 이서영 | M3 구현 보고서·진행 감사·카드 둔화 후속 보고서를 통합하고 최신 카드 콘텐츠·둔화·통합 Scene·검증 상태를 정리 |
| 1.1.0 | 2026-07-27 13:58 KST | 이서영 | 문서 정보에 큰 기능 단위·담당자·최종 수정 시간을 보강하고 변경 이력을 표준화 |
| 1.1.1 | 2026-07-27 14:07 KST | 이서영 | 카드 모드 담당자와 민정기의 액션 모드 담당 경계를 명시 |
| 1.2.0 | 2026-07-27 20:15 KST | 이서영 | 단일 기본 공격·최소 피해 기록을 역사적 snapshot으로 표시하고 무기 기반 슬롯·0 피해 상위 계약으로 superseded 처리 |
| 1.2.1 | 2026-07-28 01:25 KST | 이서영 | 날짜별 폴더 이동에 맞춰 직전 상태 문서의 상대 링크를 갱신 |
