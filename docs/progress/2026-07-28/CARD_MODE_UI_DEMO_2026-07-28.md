# 카드 모드 UI 데모 구현 진행 보고서

## 문서 정보

| 항목 | 내용 |
|---|---|
| 문서 상태 | 구현 완료 · 제한적 검증 잔여 |
| 버전 | 1.0.0 |
| 큰 기능 단위 | 카드 모드 UI 데모 |
| 최초 작성일 | 2026-07-28 |
| 최종 수정 시간 | 2026-07-28 15:28 KST |
| 담당자 | 이서영 |
| 관련 브랜치 또는 작업 범위 | `feature/card-mode-demo-ui`, `CARD-DEMO-001`~`CARD-DEMO-010` |
| 필수 공유 대상 | 민정기 |

## 1. 현재 결과

`CARD_MODE_DEMO_UI_FLOW_SPEC.md`의 `CARD-DEMO-001`~`010` 구현을
`Dev_Integration.unity`에 연결했다. 현재 방과 공유 전투 상태를 유지하면서
카드 모드 전용 1:1 전투 화면, 자동 적 턴, 손패·더미, 상태·의도·Block,
피격 피드백과 개발용 Debug HUD를 제공한다.

`Game.unity`는 수정하지 않았다. Scene, Prefab과 `.meta`는 직접 YAML 편집하지
않고 Unity Editor와 일회성 Editor 생성기로 반영했다.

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

2026-07-28 최신 Unity Test Runner 결과:

| 범위 | 결과 | 비고 |
|---|---:|---|
| 전체 EditMode | 594/594 통과 | 생성 에셋 validator와 설정형 windup 포함 |
| 카드 UI 집중 PlayMode | 26/26 통과 | CardView, 손패, HUD, Debug, 전투원 HUD |
| 실제 키보드·마우스·HUD 단독 E2E | 1/1 통과 | domain reload 후 실행, 자동 적 행동 총 1초 완료 포함 |
| 전체 PlayMode | 92/96 통과 | 아래 synthetic input 순서 의존 4건 실패 |

전체 PlayMode에서 다음 `M3IntegrationScenePlayModeTests` 4건이 실패했다.

- `DebugWeaponHotkey_FlamethrowerResolvesNextCardSession`
- `DebugWeaponHotkey_PistolRestoresAuthority`
- `DebugWeaponHotkeys_EquipAuthorityAndLockDuringCardSession`
- `KeyboardMouseAndHudButtons_CompleteCardModeInputPath`

마지막 실제 입력 E2E는 단독 실행에서 통과했고, 앞의 세 실패도 기대 무기
대신 기본 권총이 유지되는 synthetic keyboard 입력 미수신 형태다. 따라서
현재 증거는 전체 실행에서 Input System 장치 상태가 격리되지 않는 순서 의존
문제를 가리키지만, 원인 확정과 수정은 별도 진단 대상으로 남긴다. 이 브랜치
작업 전 기준은 85/88이었고 같은 테스트 클래스의 synthetic keyboard 계열
3건이 이미 실패했다.

## 6. 시각 검증

Unity Game View 1468×714에서 현재 방, 플레이어·적 대표 Sprite, 양측 체력,
한글 카드명·설명, 실제 카드 원화, 부채꼴 손패, 더미, 턴 종료 버튼과 상태
inline Sprite 표시를 확인했다.

검증 캡처:
`C:\Users\24joh\.codex\visualizations\2026\07\28\019fa704-b5d5-7e30-903e-e1a2b38e3943\card_mode_demo_final.png`

## 7. 남은 위험과 TODO

- 1920×1080, 1280×720 두 기준 해상도의 최종 수동 캡처·클릭 경로 검증
- Web 빌드에서 한글 glyph, TMP inline Sprite, 9-slice와 batching 성능 검증
- 드로우·버린 더미 모달의 전체 수동 입력 경로 검증
- 피격, 완전 Block, Block+체력 피해 분기의 최종 시각 검증
- 전체 PlayMode synthetic Input System 장치 격리 실패 4건 정리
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
