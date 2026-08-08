# 보스 카드 패턴 구현 진행 기록

## 문서 정보

- 문서 상태: 구현 및 승인된 집중 검증 완료
- 버전: 1.0.1
- 큰 기능 단위: 카드 모드 보스 패턴
- 최초 작성일: 2026-08-09
- 최종 수정 시간: 2026-08-09 00:50 KST
- 담당자: 이서영
- 필수 공유 대상: 민정기
- 관련 브랜치 또는 작업 범위: `feature/card-mode-boss-patterns`, 승인 계획 U1-U6와 주 체크아웃 Unity 통합

## 구현 내용

- `boss.warlord`에 액션 모드와 별도 소유권을 갖는 5단계 카드 패턴을 연결했다.

| 단계 | 행동 ID | 표시명 | 카드 효과 |
|---:|---|---|---:|
| 1 | `boss.warlord.machine-gun` | 기관총 연사 | 1 × 9 = 9 피해 |
| 2 | `boss.warlord.homing-volley` | 유도탄 집중사격 | 5 × 2 = 10 피해 |
| 3 | `boss.warlord.precision-strike` | 유도탄 정밀 타격 | 14 × 1 = 14 피해 |
| 4 | `boss.warlord.mode-seal` | 모드 전환 봉인 | 피해 없이 카드 적 행동 2회 봉인 |
| 5 | `boss.warlord.strong-barrage` | 강한 탄막 | 4 × 5 = 20 피해 |

- 봉인 시전 턴은 지속 시간에서 제외한다. 4단계 직후 2턴, 5단계 직후 1턴, 다음 1단계 직후 0턴이 된다.
- 카드 세션이 만든 봉인만 세션 정리 시 해제하며, 실패한 원자적 커밋은 피해·상태·cursor·봉인 소유권을 함께 복구한다.
- 성공한 수동 액션 모드 복귀만 보스 cursor를 1단계로 초기화한다. 취소·실패·자동/종료 복귀와 일반 적은 기존 cursor 정책을 유지한다.
- Game 카드 HUD에 행동명 한 줄과 `모드 전환 봉인 · N턴` 사유를 표시하고 `boss.warlord` 전용 초상화 및 봉인 아이콘을 연결했다.
- `Dev_BossCardBattle` 개발 Scene을 추가했다. 고정 seed `12345`, 기존 화상/방어도 덱 선택, 선택 전 보스 비활성, 선택 후 보스 활성화와 즉시 카드 모드 cooldown bypass를 제공한다. Build Settings에는 추가하지 않았다.
- 기존 보스 액션 모드의 HP 300, ActionList 순서와 수치 2×6/4×3/3×17, 탄막 Prefab 및 `BossModeSealCaster`는 변경하지 않았다.

## Unity Inspector 및 자산 연결

- `Enemy_BossWarlord.asset`의 `CardPattern`만 신규 `EnemyCardPattern_BossWarlord.asset`에 연결했다.
- 실제 `NormalEnemyEncounterCatalog.asset`의 Boss Prefab은 기존 `BossWarlord.prefab → Enemy_BossWarlord.asset` 체인을 그대로 사용한다.
- `Assets/Scenes/Game.unity`에는 기존 intent presenter 아래 행동명 TMP 참조만 Unity 생성기로 추가했다.
- 개발 Scene은 `Dev_CardGame`을 Unity AssetDatabase로 복제한 뒤 실제 BossWarlord Prefab과 bootstrap을 연결했다.

## 자동 검증 결과

- 최종 C# 재컴파일: 성공, Editor 컴파일 유휴 상태 확인
- 최종 Unity Console: error 0, warning 0
- EditMode:
  - `BossWarlordCardPatternContentTests` 3/3
  - `BossWarlordCardPatternRuntimeTests` 5/5
  - `CardTurnControllerTests` 37/37
  - `EnemyCardActionResolverTests` 22/22
  - `CardModeDemoPresentationTests` 22/22
  - `CardUiGeneratedAssetTests` 18/18
  - `NormalEnemyCardPatternContentTests.NormalPatterns_RemainTwoToFourSteps` 1/1
  - `ProceduralCombatPromotionSceneStructureTests.Game_UsesSharedEncounterAssetsWithoutLegacyScenePools` 1/1
- PlayMode:
  - `CardModeCombatantHudPresenterTests` 9/9
  - `CardBattleHudPresenterTests` 16/16
  - `BossCardBattleDevScenePlayModeTests` 2/2
- 기존 `NormalEnemyCardPatternContentTests` 전체 실행은 2/3이었다. `enemy.monk` 자산 HP 40과 기존 테스트 기대값 60의 불일치는 승인 base `8f71374`에도 동일해 이번 변경의 회귀가 아니다.
- 액션 모드 3개 행동 자산, Boss Prefab, 기존 액션 콘텐츠 builder의 전후 SHA-256이 일치했다.

## 시각 및 수동 검증

- 개발 Scene 카메라 렌더는 1920×1080과 1280×720에서 캡처했다.
- Pipeline 카메라 캡처는 Screen Space Overlay deck selector를 포함하지 않아 두 덱 버튼의 시각 배치 판정에는 사용하지 않았다.
- PlayMode 테스트에서 화상 덱 선택 뒤 보스 활성화, 단일 Boss room 연결, 고정 seed, cooldown bypass를 검증했다.
- 빠른 코드 리뷰에서 발견된 carried deck 자동 시작 문제를 수정했다. 개발 Scene은 조기 `RunProgress.ResetRun()`과 이번 Scene의 명시적 selector 이벤트를 모두 요구하며, carried deck 회귀 테스트를 포함해 2/2를 통과했다.
- 실제 카드 5턴 전투와 두 덱의 체감 밸런스는 개발 Scene을 이용한 후속 사용자 플레이테스트 항목이다.

## 최신 `main` 병합 재검증

- 최신 `origin/main`을 일반 merge하고 공식 문서 5개의 버전·변경 이력 충돌만 병합 정합했다. 코드·Unity 자산 충돌은 없었다.
- `main`의 화상 중첩당 3 피해 계약에 따라 `CardTurnControllerTests.CompleteEnemyTurn_ResolvesEnemyActionBeforeBurnTick`의 기존 기대값을 `96`에서 `94`로 정정했다. 프로덕션 코드는 변경하지 않았다.
- merge 결과 컴파일은 `failed=false`로 확인했다. 비동기 PlayMode fixture 전환 중 Pipeline `TestResultCollector`의 중복 완료 `InvalidOperationException` 1건이 발생했지만 두 fixture의 terminal 결과는 각각 2/2와 16/16이었고, 정리 cursor 502 이후 신규 warning·error는 0건이다.
- 직접 영향 EditMode는 `BossWarlordCardPatternContentTests` 3/3, `EnemyCardActionResolverTests` 22/22, `CardTurnControllerTests` 37/37을 통과했다.
- 직접 영향 PlayMode는 `BossCardBattleDevScenePlayModeTests` 2/2, `CardBattleHudPresenterTests` 16/16을 통과했다.
- 테스트가 다시 생성한 `NanumGothic SDF.asset` TMP 캐시 변경은 기능 범위에서 제외하고 정확한 파일만 복원했다.

## 미실행 검증과 사유

- 전체 EditMode·PlayMode suite: 승인된 경량 절차에 따라 미실행
- Web 빌드·브라우저 검증: 요청 범위가 아니므로 미실행
- Player build 및 Build Settings 변경: 개발 Scene은 전용 하네스이며 배포 대상이 아니므로 해당 없음
- Screen Space Overlay 버튼의 수동 시각 승인: 자동 카메라 캡처 한계로 미완료, 런타임 연결은 PlayMode 테스트로 확인

## 남은 위험과 TODO

- 5단계 총 피해 53과 봉인 회피 전략은 첫 확정 밸런스다. 실제 화상/방어도 덱 플레이 뒤 단계별 피해 또는 봉인 지속 시간만 별도 조정할 수 있다.
- `enemy.monk` HP 테스트 fixture 불일치는 별도 기존 작업으로 정리한다.
- Unity가 저장한 Scene의 빈 `m_Name`·`m_text` 줄에는 trailing whitespace가 남지만 보호 파일 정책상 YAML을 직접 편집하지 않았다.
- 테스트 러너와 TMP 동적 폰트가 만든 기능 외 tracked 변경은 커밋 대상에서 제외했다.

## 권장 커밋 메시지

- `feat(card): 보스 카드 패턴 및 전용 검증 씬 구현`

## 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 1.0.1 | 2026-08-09 00:50 KST | 이서영 | 최신 main 병합 정합, 화상 기대값 교정과 직접 영향 EditMode·PlayMode 재검증 결과 기록 |
| 1.0.0 | 2026-08-09 00:14 KST | 이서영 | 5단계 보스 카드 패턴, 봉인·초기화 정책, Game HUD, 개발 Scene과 집중 검증 결과 기록 |
