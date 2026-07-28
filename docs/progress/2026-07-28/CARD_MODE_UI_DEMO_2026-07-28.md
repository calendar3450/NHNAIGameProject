# 카드 모드 UI 데모 구현 진행 보고서

## 문서 정보

| 항목 | 내용 |
|---|---|
| 문서 상태 | 다중 턴 더미 수정·PlayMode 수동 검증 완료 |
| 버전 | 1.2.2 |
| 큰 기능 단위 | 카드 모드 UI 데모 |
| 최초 작성일 | 2026-07-28 |
| 최종 수정 시간 | 2026-07-28 18:49 KST |
| 담당자 | 이서영 |
| 관련 브랜치 또는 작업 범위 | `feature/card-mode-demo-ui`, `CARD-DEMO-001`~`CARD-DEMO-010`, `CARD-DEMO-FOLLOWUP-001`~`007` |
| 필수 공유 대상 | 민정기 |

## 1. 현재 결과

`CARD_MODE_DEMO_UI_FLOW_SPEC.md`의 `CARD-DEMO-001`~`010` 구현을
`Dev_Integration.unity`에 연결했다. 현재 방과 공유 전투 상태를 유지하면서
카드 모드 전용 1:1 전투 화면, 자동 적 턴, 손패·더미, 상태·의도·Block,
피격 피드백과 개발용 Debug HUD를 제공한다.

`Game.unity`는 수정하지 않았다. Scene, Prefab과 `.meta`는 직접 YAML 편집하지
않고 Unity Editor와 일회성 Editor 생성기로 반영했다.

추가 UI 회귀 점검에서 확인한 12개 항목도 같은 큰 기능 문서에 통합했다.
제목 안전 영역과 Energy 배치, 적 definition ID 기반 portrait, tooltip 최상위
정렬, 다음 턴 의도 재표시, Block 전이 문구, 양쪽 더미 상시 접근과 카드 뒷면,
상태·Block·피격 UI 배치, 액션 HUD 모드 분리, 피격 숫자 유지 시간을 수정했다.

후속 점검 7건에서는 첫 카드 사용 전 실제 pointer 더미 접근, 적 의도 영역
전용 tooltip, Block 자연 만료와 피해 흡수의 원인 분리, 둔화 카드의 실제
TMP inline Sprite 렌더, 적 턴 빈 손패 문구 억제, 액션·카드 적 portrait 일치,
카드 모드의 TAB·버튼 액션 복귀를 수정했다. 카드 모드 진입 커밋이
`GameplayCard` InputActionMap을 직접 활성화하게 해 대상 선택 단계의
부수 상태에 의존하지 않도록 했다.

## 2. 작업 ID별 구현

| ID | 구현 결과 |
|---|---|
| `CARD-DEMO-001` | 현재 방 암전 위에 플레이어·선택 적 전투원 View와 양측 체력 HUD 연결 |
| `CARD-DEMO-002` | 적 행동 Catalog, 의도 아이콘·수치·tooltip, 행동 popup 연결 |
| `CARD-DEMO-003` | 양측 Block 방패·수치·변화 강조 Presenter 연결 |
| `CARD-DEMO-004` | 적 행동 해결과 턴 완료를 분리하고 unscaled 1초 자동 연출·입력 잠금 구현 |
| `CARD-DEMO-005` | 부채꼴 손패, hover 상승·확대, 한글 카드명·자동 설명·실제 원화 연결 |
| `CARD-DEMO-006` | 드로우·버린 더미 수량과 카드명별 목록 모달, 모달 중 전투 입력 잠금 구현 |
| `CARD-DEMO-007` | 기본 OFF, F8 일괄 토글 Debug HUD 구현 |
| `CARD-DEMO-008` | 상태 변경 이벤트와 읽기 전용 snapshot, 상태 Catalog·HUD·tooltip 구현 |
| `CARD-DEMO-009` | `CardEffectData` 기반 한글 설명과 둔화·화상 TMP inline Sprite 연결 |
| `CARD-DEMO-010` | `DamageResult` 기반 흔들림·붉은 flash·Block/체력 피해 숫자 피드백 구현 |
| `CARD-DEMO-FOLLOWUP-001` | 첫 카드 사용 전 draw·discard 실제 pointer click과 modal 표시 복구 |
| `CARD-DEMO-FOLLOWUP-002` | 적 의도 Presenter의 pointer 범위를 intent root로 한정하고 비의도 영역 tooltip 차단 |
| `CARD-DEMO-FOLLOWUP-003` | Block 변경 원인을 Gain·DamageAbsorbed·Expired로 분리하고 자연 만료 감소 연출 제거 |
| `CARD-DEMO-FOLLOWUP-004` | 둔화·화상 inline glyph의 원본 Sprite 참조와 생성 CardView의 둔화 설명 렌더 복구 |
| `CARD-DEMO-FOLLOWUP-005` | PlayerCardPhase의 실제 빈 손패에서만 안내 문구 표시 |
| `CARD-DEMO-FOLLOWUP-006` | normal·territory·chaser portrait를 액션 모드 Golem·Watcher·Boss 대표 Sprite와 통일 |
| `CARD-DEMO-FOLLOWUP-007` | 완료 턴·에너지 안내, 액션 모드 버튼과 실제 TAB 복귀, 입력 맵·HUD 복원 연결 |

## 3. 생성 에셋과 데이터 연결

- `Assets/Editor/CardModeDemo/CardModeDemoAssetBuilder.cs`가 필수 HUD, 아이콘,
  카드 프레임과 공용 UI Sprite를 결정적으로 생성하고 Import 설정을 적용한다.
- `CardModeVisualStyle`, `IntentPresentationCatalog`,
  `StatusEffectPresentationCatalog`, `EnemyCardViewCatalog`를 생성했다.
- 기존 `NanumGothic SDF.asset` 대신 데모 전용
  `NanumGothic CardDemo SDF.asset`과 `CardModeInlineStatus.asset`을 생성했다.
- 사용자가 제공한 권총·소총·화염방사기·방어·드로우·둔화 원화를 각
  플레이 카드에 연결했다. 원본 이미지는 덮어쓰지 않았다.
- 카드 표시명을 권총 사격, 소총 사격, 화염 방사, 기본 방어, 추가 드로우,
  둔화로 연결했다.
- 별도 `CardModeAssetManifest.asset` 대신 누락·Import·Catalog 연결을 검사하는
  `CardUiGeneratedAssetTests`를 사용한다.
- `CardModeUI.spriteatlasv2`는 필수가 아닌 Web 성능 Gate로 남겼다.

## 4. Scene과 Prefab

- `Assets/Editor/CardModeDemo/CardModeDemoSceneBuilder.cs`는
  `Game/Setup/5. Build Card Mode Demo UI Scene` 메뉴로 `CardView.prefab`과
  `Dev_Integration.unity`의 `M3CardBattlePanel` 자식 UI를 재생성한다.
- 생성기는 반복 실행 가능하며 기존 루트, `BattleModeController`,
  `CardDuelRunner` 연결을 유지한다.
- Unity 검사 결과 `Dev_Integration.unity` Missing Script는 0개다.
- Unity Console 컴파일 오류는 0개다.

## 5. 자동화 검증

2026-07-28 18:11 KST 최신 Unity Test Runner 결과:

| 범위 | 결과 | 비고 |
|---|---:|---|
| 전체 EditMode | 611/611 통과 | Block 변경 원인, portrait·inline Sprite 생성 계약 포함 |
| 후속 실제 입력 집중 PlayMode | 3/3 통과 | 첫 카드 전 더미, TAB 복귀 임계값, 비의도 영역·의도 영역 hover 포함 |
| 전체 PlayMode | 102/102 통과 | 입력 맵·HUD 복원, 빈 손패 phase, 실제 TMP 렌더와 기존 통합 회귀 포함 |

Unity Console을 전체 테스트 종료 후 비우고 idle 상태에서 다시 확인한 결과
오류와 경고는 0개다.

다중 턴 더미 수정 후 추가한 실제 pointer PlayMode는 단독 1/1 및 관련 입력
집중 5/5가 통과했다. 이후 전체 PlayMode에서 MCP 실행 중 Game View focus에
따라 같은 fixture의 입력 테스트가 불안정한 사실을 확인해 fixture가
`InputSettings.BackgroundBehavior.IgnoreFocus`를 테스트 동안만 적용하고
원복하도록 보강했다. 이 마지막 테스트 harness 보강 이후 사용자가 Unity
Test Runner에서 PlayMode를 다시 실행해 이상 없음을 확인했다. 이 실행의
세부 테스트 개수와 결과 파일은 Codex가 직접 수집하지 않았으므로 사용자
수동 검증 결과로 구분해 기록한다.

## 6. 시각 검증

Unity Game View 1280×623에서 현재 방, 플레이어·적 대표 Sprite, 양측 체력,
한글 카드명·설명, 실제 카드 원화, 부채꼴 손패, 더미, 턴 종료 버튼과 상태
inline Sprite 표시를 확인했다. 제목이 화면 안에 있고 Energy와 겹치지 않으며,
적 portrait가 정상 Sprite로 표시되고, 방어도 frame이 HP bar를 감싸며,
카드 사용 후 버린 더미에 카드 뒷면이 보이는 것을 최종 Game View 캡처로
확인했다. 빈 더미의 empty Sprite와 최초 클릭 가능 여부는 PlayMode 회귀
테스트로 확인했다. 검증용 캡처는 커밋 범위에 포함하지 않았다.

2026-07-28 18:46 KST 사용자 수동 검증에서 첫째·둘째·셋째
`PlayerCardPhase` 시작 직후 카드를 사용하지 않고 draw·discard 더미를
각각 열 수 있음을 확인했다. 적 턴에는 더미가 잠기고 다음 플레이어 턴에는
카드 사용 없이 다시 활성화되며, 검증 중 Unity Console 오류는 0건이었다.

## 7. 남은 위험과 TODO

- 1920×1080, 1280×720 두 기준 해상도의 최종 수동 캡처·클릭 경로 검증
- Web 빌드에서 한글 glyph, TMP inline Sprite, 9-slice와 batching 성능 검증
- 피격, 완전 Block, Block+체력 피해 분기의 최종 시각 검증
- Web 프로파일링 결과에 따라 `CardModeUI.spriteatlasv2` 생성 여부 결정
- 캐릭터·상태·더미 묶음은 현재 반복 가능한 Scene 생성기 조립 방식이다.
  개별 재사용 Prefab 계약이 반드시 필요한지 검토하고 필요 시 분리

## 8. 기존 로컬 변경 보존

작업 시작 시 이미 수정되어 있던 `Packages/manifest.json`,
`Packages/packages-lock.json`, `ProjectSettings/EditorBuildSettings.asset`은
이 작업 범위에 포함하거나 되돌리지 않았다.

기존 `Assets/Art/Fonts/NanumGothic SDF.asset`도 의도적으로 편집하지 않고
전용 Font Asset을 생성했으나, Unity Editor 실행 중 디스크 내용 hash가 작업
시작 기준에서 변경되었다. 따라서 이 파일은 커밋 범위에서 제외하고 사용자가
별도로 확인해야 한다.

## 9. 실제 커밋 분리

공유 Presenter 타입과 직렬화 참조가 중간 커밋에서 깨지지 않도록 런타임과
해당 테스트를 하나의 컴파일 가능한 묶음으로 유지하고, 생성 에셋·Scene,
상위 명세, progress 기록을 별도 커밋으로 분리했다.

1. `5ae0747 feat(card-ui): add card mode demo presenters`
2. `34a4f0a feat(card-ui): generate and wire demo assets`
3. `e1265cd docs(card-ui): align demo specifications`
4. `docs(card-ui): record demo implementation status`

## 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 1.0.0 | 2026-07-28 15:28 KST | 이서영 | `CARD-DEMO-001`~`010` 구현, 생성 에셋·Scene 연결, 자동화·시각 검증과 잔여 Gate 기록 |
| 1.1.0 | 2026-07-28 16:57 KST | 이서영 | UI 회귀 12건 수정, 604 EditMode·97 PlayMode 전체 통과와 1280×623 Game View 재검증 기록 |
| 1.2.0 | 2026-07-28 18:11 KST | 이서영 | 후속 버그·기능 7건 수정, 실제 pile·hover·TAB 입력 보강, 611 EditMode·102 PlayMode 전체 통과 기록 |
| 1.2.1 | 2026-07-28 18:46 KST | 이서영 | 적 턴 완료 후 pile interactable 갱신 race 수정, 3턴 실제 pointer 수동 검증 및 Console 오류 0건 기록 |
| 1.2.2 | 2026-07-28 18:49 KST | 이서영 | 최종 테스트 harness 보강 후 사용자 PlayMode 재실행 이상 없음 기록 |
