# M3 카드 모드 진행 보고서 — 2026-07-27

## 0. 문서 정보

| 항목 | 내용 |
|---|---|
| 문서 상태 | 최신 완료본 |
| 버전 | 1.0.1 |
| 큰 기능 단위 | M3 카드 모드 |
| 최초 작성일 | 2026-07-27 |
| 최종 수정 시간 | 2026-07-27 14:07 KST |
| 담당자 | 이서영 |
| 관련 브랜치 | `codex/m3-followup-gates` |
| 관련 작업 범위 | 카드 모드 진입 쿨타임 예외, `MODE-012` |
| 검증 Scene | `Assets/Scenes/Development/Dev_Integration.unity` |
| 관련 상위 문서 | `COMBAT_RULES.md`, `GAME_STATE_FLOW.md`, `TECH_ARCHITECTURE.md`, `DEVELOPMENT_PLAN.md`, `TEST_PLAN.md` |

## 1. 구현 결과

- `BattleContext`가 다음 성공적인 카드 모드 진입 1회에 적용되는 `HasCardModeCooldownBypass` 상태를 소유한다.
- 각 방의 전투 컨텍스트를 생성할 때 액션 경과 시간은 0으로 유지하면서 최초 진입 면제를 부여한다.
- `BattleModePolicy`는 기존 호출 호환성을 유지하며, 면제가 있을 때도 생존 후보와 전환 잠금 조건을 그대로 검사한다.
- 면제는 카드 세션, 적 suppression, 카메라, HUD 및 최종 `CardMode` 상태가 모두 준비된 뒤 소비한다. 대상 선택 취소와 세션 시작 실패 rollback에서는 보존한다.
- 카드 모드에서 선택 적을 처치한 뒤 다른 적이 생존하면 액션 경과 시간을 0으로 초기화하고 면제를 다시 부여한다. 마지막 적 처치로 Victory가 결정되면 부여하지 않는다.
- 수동 액션 복귀는 면제를 부여하지 않으며 기존 20초 규칙을 따른다.

## 2. 문서 반영

- `COMBAT_RULES.md`
- `GAME_STATE_FLOW.md`
- `TECH_ARCHITECTURE.md`
- `DEVELOPMENT_PLAN.md`
- `TEST_PLAN.md`

위 문서에 방 최초 전투와 카드 적 처치 예외, 성공 시 소비, 취소·실패 보존, Victory 제외, 수동 입력 및 기존 안전 gate 유지 규칙을 반영했다.

## 3. 검증 결과

- Unity 컴파일 완료, Console C# 오류 0건.
- `BattleContextTests`, `BattleModePolicyTests`: 43 passed, 0 failed (job `fd204a096c614513a9fa0b7f861745f5`).
- 실제 Keyboard/Mouse 방 최초 즉시 진입: 1 passed, 0 failed (job `46de61618b4b40408c8e2fc57cf792e1`).
- 처치 후 연속 진입과 Victory 예외: 1 passed, 0 failed (job `698275d9098f4996a93de8276dfb2b3a`).
- `M3IntegrationScenePlayModeTests`: 9 passed, 0 failed (job `0eee0852e060481aba2b07ed124c658f`).
- 최종 전체 EditMode: 430 passed, 0 failed (job `4b2278c4d9474887a214570683739f58`).
- 최종 전체 PlayMode: 77 passed, 0 failed (job `dd555afd22fb44678139bee12f43c676`).
- `Dev_Integration` Scene validation issue 0, missing script 0, broken prefab 0.
- 최종 Console error 0, MODE-012 범위 `git diff --check` 통과.

첫 통합 class 실행에서 Unity Test Framework 내부 `PlayModeRunTask` NullReferenceException으로 러너가 중단되어 stuck job을 정리했다. 동일 class 재실행은 9/9 통과했다.

## 4. 완료 상태

- MODE-012 기능과 전체 회귀 gate가 모두 통과했다.
- Scene, Prefab, Inspector 연결 변경은 없다.

---

## 5. 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 1.0.0 | 2026-07-27 13:58 KST | 이서영 | MODE-012 작업 ID 단독 기록을 2026-07-27 카드 모드 큰 기능 단위 문서로 통합 |
| 1.0.1 | 2026-07-27 14:07 KST | 이서영 | 실제 카드 모드 담당자 이름을 문서 정보와 변경 이력에 반영 |
