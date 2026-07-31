# MVP 카드 구현 진행 기록

## 문서 정보

| 항목 | 내용 |
|---|---|
| 문서 상태 | 카드 아키타입 시작 덱의 개발 Scene 구현·집중 검증 완료, 수동 비교와 최신 통합 Scene 승격 대기 |
| 버전 | 0.5.1 |
| 큰 기능 단위 | MVP 카드 14종 및 공통 카드 규칙 |
| 최초 작성일 | 2026-07-31 |
| 최종 수정 시간 | 2026-08-01 02:04 KST |
| 담당자 | 이서영 |
| 관련 브랜치 또는 작업 범위 | `docs/mvp-card-specification`, U1-U9 구현·통합 검증 |
| 필수 공유 대상 | 민정기 |

## 1. 구현 결과

- 승인된 논리 카드 14종과 고정 콘텐츠 ID를 생성했다.
- 공통 카드 실행 경계에서 전체 효과를 선검증하고 정의 순서대로 해결한 뒤
  에너지와 카드 영역을 한 번만 정산하도록 통합했다.
- 효과 해결 중 현재 카드 정산을 예약하여 공격 반응 콜백의 재진입 덱 변이를
  거절한다.
- 화상을 최대 5중첩으로 변경하고 일반 틱, 즉시 발동, 전체 소비, 부분 시간
  진행 보존을 구현했다.
- 둔화 지속시간 누적과 투사체 발사 시점 속도·피해 스냅샷을 구현했다.
- 일반 Block 획득이 더 긴 수명을 줄이지 않게 하고, 방탄판 강화의 수명 연장과
  방어도 기반 피해·소비 공식을 구현했다.
- 화염 방패의 첫 공격 반응, 같은 적 행동 종료 화상 틱, 치명타 이후 반응 해결
  순서를 구현했다.
- 시작 덱을 기본 공격 슬롯 3장, 기본 방어 3장, 추가 드로우 1장,
  할로포인트 탄 1장의 8장으로 구성했다.
- `Dev_Integration.unity`를 Unity Editor 경로로 복제한
  `Dev_CardGame.unity`에서 카드 소유 범위만 구성했다.
- 최신 `origin/main`을 병합한 뒤 `Dev_Integration.unity`의 카드 HUD를
  기존 Editor 생성기로 복구하고, 두 카드 진입점에 동일한 3/3/1/1 시작 덱을
  승격했다.
- 실제 TAB·적 선택·카드 클릭·턴 종료·다음 턴과 Victory·Defeat 세션 정리를
  `Dev_CardGame` 전용 PlayMode fixture로 고정했다.
- 신규 MVP 카드 10종이 일반·보스 보상 풀에서 제외된 상태를 실제 에셋
  대상으로 검증한다.

## 2. 주요 변경 파일

- 카드 실행·상태 규칙:
  `Assets/Scripts/Cards/`, `Assets/Scripts/Core/Runtime/`,
  `Assets/Scripts/Enemies/EnemyProjectileSnapshotPolicy.cs`
- 생성기와 콘텐츠:
  `Assets/Editor/MvpCardContentBuilder.cs`,
  `Assets/Editor/MvpCardValidationSceneBuilder.cs`,
  `Assets/ScriptableObjects/Cards/`,
  `Assets/ScriptableObjects/CardEffects/`
- 검증 Scene:
  `Assets/Scenes/Development/Dev_CardGame.unity`,
  `Assets/Scenes/Development/Dev_Integration.unity`
- 통합 생성기:
  `Assets/Editor/M3/M3IntegrationSceneBuilder.cs`
- 테스트:
  `Assets/Tests/EditMode/`, `Assets/Tests/PlayMode/`
- 공식 문서:
  `docs/MVP_CARD_SPECIFICATION.md`, `docs/CONTENT_DATA.md`,
  `docs/CARD_MODE_DEMO_UI_FLOW_SPEC.md`, `docs/TECH_ARCHITECTURE.md`,
  `docs/DEVELOPMENT_PLAN.md`, `docs/TEST_PLAN.md`

## 3. 현재 검증

검증 환경은 Unity `6000.5.4f1`,
`C:\UnityProject\NHNAIGameProject`에 연결된 Editor다.

| 검증 | 결과 | 현재 근거 |
|---|---|---|
| 최종 스크립트 컴파일 | 통과 | 강제 스크립트 새로고침 후 Editor idle, 컴파일 오류 0 |
| MVP 규칙 집중 EditMode | 64/64 통과 | 시작 덱·기본 공격 resolver·투사체 snapshot·mode seal 집중 검증 |
| M3 콘텐츠 집중 EditMode | 15/15 통과 | 8장 구성, 참조, 잘못된 Scene·덱 및 통합 Scene 덮어쓰기 거부 검증 |
| `Dev_Integration` 집중 PlayMode | 22/22 통과 | 실제 키보드·마우스, 더미 버튼, 8장 세션과 통합 상태 검증 |
| 전체 EditMode | 741/741 통과 | 2026-07-31 23:06 KST 최종 실행 |
| 전체 PlayMode | 110/110 통과 | 2026-07-31 23:07 KST 최종 실행 |
| `Dev_Integration` Scene 검증 | 통과 | 누락 스크립트 0, 깨진 Prefab 0, 총 문제 0 |
| 테스트 후 유휴 Console | 통과 | 최종 검증 후 Error/Exception 0 |
| 시각 검증 | 통과 | 기존 `Dev_CardGame` 1920×1080·1280×720 및 승격된 `Dev_Integration` 1280×720 Overlay 캡처 확인 |
| Web 빌드·브라우저 | 미실행 취급 | 사용자 명시 요청이 없으므로 완료 Gate에서 제외 |
| 수동 14종 카드 검증 | 미실행 | 자동화 검증으로 대체 승인을 받지 않았으므로 완료 Gate 잔여 항목 |

Web 빌드 생략 지시 전에 시작된 Development 및 Release WebGL 빌드는 성공했지만,
최종 재진입 보호 수정 이전 스냅샷이므로 현재 완료 근거로 사용하지 않는다.
앞으로 Web 빌드가 포함된 검증은 사용자가 현재 작업에서 명시적으로 요청한
경우에만 수행한다.

## 4. 리뷰 결과

- 공격 해결 콜백이 손패 카드를 버리면 외부 카드 정산이 실패하는 고위험
  재진입 문제를 발견하고 덱 정산 예약으로 수정했다.
- 기존 화상 3중첩에 화염 방패 반응이 합산되는 경계와 기본 방어가 2단위
  Block 수명을 보존하는 경계를 추가했다.
- `BlockRuntime` 설명을 실제 수명 보존 규칙과 일치시켰다.
- 수정 후 미해결 Critical 또는 High 코드 리뷰 항목은 없다.
- 후속 코드 리뷰의 네 지적은 실제 Room trigger 사용, 정상 PlayerLoop 입력,
  치명 피해 전 활성 세션 확인, 주입 가능한 presentation clock으로 모두
  해결했다. 적대적 재검토에서도 새 P0/P1은 발견되지 않았다.
- 잔여 위험은 `DamageResolver.AttackResolved` 구독자가 예외를 던질 때의
  정책이 아직 명시되지 않은 점과 실제 `EnemyController` 발사 배선의 직접
  통합 테스트가 정책 테스트보다 좁은 점이다.
- `M3IntegrationScenePlayModeTests.KeyboardAndMouse_StartEightCardIntegrationSession`
  으로 통합 Scene의 실제 입력·5장 손패·3장 드로우 더미를 고정했다.
- UI 클릭 helper의 포인터 이동을 절대 좌표로 교체하고, 합성 장치로 제한한
  `InputActionAsset.devices`를 `finally`에서 원상복구해 테스트 순서 의존성을
  제거했다.
- 기존 M3 전체 생성 메뉴가 `Dev_ActionEnemy`를 통합 경로에 저장할 수 있던
  위험을 발견했다. `Dev_Integration`이 존재하면 전체 재생성을 즉시 거부하고
  카드 전용 생성·승격 메뉴를 안내하도록 수정했으며 거부 테스트를 추가했다.
- 통합 Scene의 카드 사용을 실제 포인터로 수행해 에너지와 버림 더미 정산을
  검증하고, 카드 진입 전에 `timeScale=0`을 주입하던 위양성 경로를 제거했다.
- 최종 검증 중 Editor가 비활성 상태였던 전체 PlayMode 1회에서 기존 M3 UI
  3건과 신규 입력 1건이 함께 실패했다. 전역 입력 장치 비활성화를 제거하고
  테스트 소유 InputActionAsset만 합성 장치로 제한한 뒤 신규 fixture 3회 연속
  3/3 및 전체 PlayMode 110/110 재통과를 확인했다.

## 5. 통합 승격 Gate

최신 `origin/main` `afb7792b7110f1b8b0bcad110b4b098fdb34269b`을
merge commit `acc179b`로 병합했다. 최신 Scene에서 빠졌던 카드 HUD 참조는
`Game/Setup/5. Build Card Mode Demo UI Scene`으로 복구하고,
`Game/Setup/7. Promote MVP Cards to Integration Scene`으로 8장 시작 덱을
승격했다.

- `Assets/Scenes/Development/Dev_Integration.unity`: 카드 HUD와 8장 덱 승격
- `Assets/Scenes/Development/Dev_ActionEnemy.unity`: 변경하지 않음
- `Assets/Scenes/Game.unity`: 변경하지 않음

U9 통합 승격은 완료됐다. 다만 카드 작업 범위 밖인 `Dev_ActionEnemy.unity`와
해당 Scene의 4슬롯 기대 PlayMode 테스트가 남아 있으므로 resolver의 레거시
4슬롯 호환을 제거하는 엄격한 R29 3슬롯 전용화는 완료하지 않았다.

## 6. 작업 공간과 전달 상태

- 기존 폰트, 타일, 패키지, ProjectSettings 등 무관 변경은 보존했다.
- main 병합 전 충돌 가능 폰트 2종의 사용자 버전은
  `stash@{0}: codex-u9-merge-overlap-2026-07-31`에 보존했다.
- 구현 본체와 후속 검증·문서 커밋은 `90948db`까지 원격
  `docs/mvp-card-specification` 브랜치에 push됐다. 기존 명세 PR #43은
  병합됐지만 이 구현 커밋을 포함하는 열린 PR은 재확인 시점에 없었다.
- 비교 덱 구성과 밸런스 플레이는 카드 구현 이후 단계로 유지한다.

## 7. 카드 아키타입 시작 덱 후속 작업

- 기존 공통 8장 시작 덱을 기본 공격 슬롯 4장, 기본 방어 4장, 추가 드로우
  1장, 할로포인트 탄 1장의 공통 10장 프로필로 개정했다.
- 방밀과 화상 아키타입은 공통 프로필에 고유 카드 4종을 각 1장씩 더한
  14장 프로필로 구현했다.
- 프로필은 기본 공격 슬롯 수를 데이터로 선언한다. 현재 비교값은 4이며
  resolver는 1·4·5 슬롯 성공과 선언값 불일치를 자동 테스트로 검증한다.
- `CardDuelRunner`가 런당 프로필을 한 번만 선택하고, 같은 프로필 재선택은
  덱을 다시 만들지 않으며 다른 프로필 선택은 거부한다. 따라서 획득 카드와
  층간 이동 덱이 보존된다.
- `Dev_CardGame`에 방밀·화상·초기화 버튼을 연결했다. 일반 플레이는 매 세션
  새 무작위 seed를 사용하고 결정적 비교 테스트만 seed `12345`를 명시한다.
  실제 Input System 포인터 선택, 선택 후 버튼 잠금, 14장 덱 생성, 기본 공격
  4장 치환, 명시적 고정 seed 덱 순서 재현, 층 이동 요약 복원을 PlayMode로
  검증했다.
- 현재 실행 결과는 프로필·resolver·session·런 상태 집중 EditMode 79/79,
  생성기 경계 집중 EditMode 2/2, 개발 Scene 집중 PlayMode 11/11 통과다.
  `Dev_CardGame` Scene 검증은 Missing Script 0, Broken Prefab 0, 총 문제 0이며
  검증 후 유휴 Console은 Error/Exception 0이다.
- `M3IntegrationContentTests`는 15개 중 14개가 통과했다. 남은 1개는 아직
  승격하지 않은 `Dev_Integration`의 기존 raw 8장 배열을 정확히 검출한다.
- 최신 `origin/main` `99c8d7f`도 `Dev_Integration.unity`를 변경한다. 현재
  작업 트리의 같은 Scene 변경과 겹치므로 이를 보존할 커밋 또는 명시적 stash
  승인 전에는 병합과 카드 참조 승격을 진행하지 않는다.
- 방밀 5회, 화상 5회, 화염방사기 화상 5회의 실제 플레이 비교는 미실행이다.
  자동 테스트 결과를 밸런스 검증 결과로 간주하지 않는다.
- Web 빌드는 사용자 명시 요청이 없어 생략했다.

## 8. 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 0.1.0 | 2026-07-31 19:01 KST | 이서영 | MVP 카드 구현, 자동 검증, 리뷰 수정, 통합 승격 차단 및 Web 생략 정책 기록 |
| 0.2.0 | 2026-07-31 20:07 KST | 이서영 | 보상 풀·실제 입력·승패 회귀, 전체 684/684·109/109, 두 해상도 검증과 현재 Git·잔여 Gate 반영 |
| 0.3.0 | 2026-07-31 20:58 KST | 이서영 | 코드 리뷰 지적 해결, 입력 장치 격리와 반복 안정성 검증, 최종 전체 684/684·109/109 및 Scene·Console 재검증 반영 |
| 0.3.1 | 2026-07-31 21:09 KST | 이서영 | U5·U7·U8 후속 변경의 분리 커밋과 원격 push 완료, 열린 구현 PR 없음 상태 반영 |
| 0.4.0 | 2026-07-31 22:56 KST | 이서영 | 최신 main 병합, `Dev_Integration` 카드 HUD·8장 덱 승격, 입력 테스트 안정화, 전체 738/738·110/110 및 잔여 Gate 반영 |
| 0.4.1 | 2026-07-31 23:08 KST | 이서영 | 코드 리뷰의 통합 Scene 덮어쓰기·실제 카드 hitbox·전환 clock 위양성 수정과 최종 전체 741/741·110/110 반영 |
| 0.5.0 | 2026-08-01 01:33 KST | 이서영 | 공통 10장과 방밀·화상 14장 프로필, 조정 가능한 슬롯 계약, 개발 Scene 선택 UI 및 현재 검증·통합 대기 상태 반영 |
| 0.5.1 | 2026-08-01 02:04 KST | 이서영 | 개발 Scene의 고정 seed 기본값으로 손패·드로우가 반복되던 문제를 수정하고 무작위 기본값·명시적 결정 테스트를 반영 |
