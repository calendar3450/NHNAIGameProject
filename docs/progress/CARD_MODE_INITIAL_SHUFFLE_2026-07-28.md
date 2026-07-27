# 카드 모드 세션 초기 셔플 진행 보고서

## 문서 정보

| 항목 | 내용 |
|---|---|
| 문서 상태 | 구현·자동 검증 완료 |
| 버전 | 1.0.0 |
| 큰 기능 단위 | 카드 모드 세션 초기 셔플 |
| 최초 작성일 | 2026-07-28 |
| 최종 수정 시간 | 2026-07-28 00:02 KST |
| 담당자 | 이서영 |
| 관련 브랜치 | `feature/weapon-based-basic-attack` |
| 관련 작업 범위 | `CARD-009`, `WEAPON-CARD-004` 후속 수정 |

## 1. 문제

- 세션용 `DeckRuntime`이 치환 완료된 카드 배열을 입력 순서 그대로
  DrawPile에 넣었다.
- 첫 손패를 뽑기 전에 셔플하지 않아 매 카드 세션에서 같은 첫 손패가
  등장했다.
- 기존 `UnityRandomProvider`는 Unity 전역 RNG를 감싸므로 세션마다 독립
  Seed와 난수 스트림을 명시적으로 소유하지 않았다.

## 2. 구현

### 2.1 초기 셔플

- `CardModeSessionInitializer`가 장착 무기 기반 덱 치환을 완료한 뒤
  `DeckRuntime`을 생성한다.
- 생성 직후 `ShuffleDrawPile()`을 호출한 다음 `CardTurnController`를
  구성하고 첫 `StartTurn()`에서 5장을 뽑는다.
- 셔플은 복사본에서 준비한 뒤 commit하므로 RNG 오류가 발생해도 덱과
  전투 상태를 부분 변경하지 않는다.

### 2.2 세션 RNG

- `SessionRandomProvider`는 생성될 때마다 프로세스 로컬 단조 증가 Seed를
  받고 독립 `System.Random`을 소유한다.
- `BattleModeController`, `CardDuelRunner`, 개발용
  `CardRuntimeDemoController`의 모든 카드 세션 진입 경로가 매 진입마다
  새 `SessionRandomProvider`를 만든다.
- 연속 세션이 같은 Seed로 시작하지 않는 것은 보장한다.
- 서로 다른 Seed가 우연히 같은 셔플 배열을 만드는 것은 정상적인 랜덤
  결과로 허용하며 강제 재셔플하지 않는다.
- 명시 Seed 생성자는 테스트와 향후 리플레이에 사용할 수 있다.

## 3. 자동 검증 결과

| 검증 | 결과 |
|---|---|
| Unity 컴파일 | 오류 0건 |
| 초기 셔플·Seed 집중 EditMode | 16/16 통과 |
| 전체 EditMode | 556/556 통과 |
| 전체 PlayMode | 83/83 통과 |
| 독립 리뷰 | P1/P2 없음, 승인 |

전체 PlayMode 중 기존 마우스·키보드 입력 테스트는 Unity Editor 포커스가
없는 실행에서 간헐적으로 실패했다. 단독 재실행과 테스트 동안 Editor
포커스를 유지한 최종 전체 실행에서는 통과했다.

## 4. 수동 확인 절차

1. `Dev_ActionEnemy` 또는 `Dev_Integration`을 Play한다.
2. 같은 장착 무기와 같은 영구 덱으로 카드 모드에 진입해 첫 손패를
   기록한다.
3. 카드 모드를 종료하고 새 세션에 다시 진입한다.
4. 첫 손패가 초기 덱 배열의 고정 역순으로 나오지 않는지 확인한다.
5. 서로 다른 Seed라도 우연히 같은 배열이 나올 수 있으므로 한 번의 동일
   결과만으로 실패로 판단하지 않는다.

## 5. 남은 위험과 TODO

- 프로세스 재시작 후 Seed 수열은 새 기준값에서 다시 시작한다.
- 리플레이 기능을 구현할 때는 `SessionRandomProvider.Seed`를 전투 기록에
  저장하고 명시 Seed 생성자로 복원해야 한다.
- Unity Editor 포커스에 민감한 기존 통합 입력 테스트는 별도 테스트 안정화
  작업이 필요하다.

## 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 1.0.0 | 2026-07-28 00:02 KST | 이서영 | 첫 드로우 전 초기 셔플, 세션별 Seed RNG와 전체 검증 결과 기록 |
