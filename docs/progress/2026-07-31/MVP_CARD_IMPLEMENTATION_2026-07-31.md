# MVP 카드 구현 진행 기록

## 문서 정보

| 항목 | 내용 |
|---|---|
| 문서 상태 | 자동 회귀·해상도 검증 완료, 카드별 수동 검증 및 U9 대기 |
| 버전 | 0.3.1 |
| 큰 기능 단위 | MVP 카드 14종 및 공통 카드 규칙 |
| 최초 작성일 | 2026-07-31 |
| 최종 수정 시간 | 2026-07-31 21:09 KST |
| 담당자 | 이서영 |
| 관련 브랜치 또는 작업 범위 | `docs/mvp-card-specification`, U1-U8 구현 및 U9 통합 승격 Gate |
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
  `Assets/Scenes/Development/Dev_CardGame.unity`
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
| 후속 집중 EditMode | 36/36 통과 | 기본 공격 resolver와 실제 보상 풀 에셋 검증 |
| 신규 Scene 통합 PlayMode | 3/3 통과 | 입력 장치 격리 후 3회 연속 통과, 실제 입력·자동 적 턴·Victory·Defeat |
| 전체 EditMode | 684/684 통과 | 2026-07-31 20:48 KST 최종 실행 |
| 전체 PlayMode | 109/109 통과 | 2026-07-31 20:57 KST 최종 실행 |
| `Dev_CardGame` Scene 검증 | 통과 | 누락 스크립트 0, 깨진 Prefab 0, 총 문제 0 |
| 테스트 후 유휴 Console | 통과 | 테스트 기대 오류 로그를 지운 뒤 Error/Exception 0 |
| 1920×1080·1280×720 시각 검증 | 통과 | 기본 팬과 1280×720 hover 캡처에서 UI 화면 내 유지·전체 카드 내용 확인 |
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
- `M3IntegrationScenePlayModeTests.KeyboardMouseAndHudButtons_CompleteCardModeInputPath`
  단독 실행은 적 선택 클릭에서 두 차례 실패했으나, 같은 실제 입력 경로의
  신규 `Dev_CardGame` 테스트와 최종 전체 PlayMode 109/109에서는 통과했다.
  기능 실패로 재현되지는 않았지만 단독 입력 테스트의 간헐성은 잔여 위험이다.
- 최종 검증 중 Editor가 비활성 상태였던 전체 PlayMode 1회에서 기존 M3 UI
  3건과 신규 입력 1건이 함께 실패했다. 전역 입력 장치 비활성화를 제거하고
  테스트 소유 InputActionAsset만 합성 장치로 제한한 뒤 신규 fixture 3회 연속
  3/3 및 전체 PlayMode 109/109 재통과를 확인했다.

## 5. 통합 승격 Gate

최신 `origin/main`은 `afb7792b7110f1b8b0bcad110b4b098fdb34269b`이며,
구현 기준 이후 `Dev_Integration.unity`가 크게 변경됐다. 협업자 Scene을
덮어쓰지 않도록 U9 승격을 차단했다.

- `Assets/Scenes/Development/Dev_Integration.unity`: 변경하지 않음
- `Assets/Scenes/Development/Dev_ActionEnemy.unity`: 변경하지 않음
- `Assets/Scenes/Game.unity`: 변경하지 않음

최신 main 통합 기준을 조정한 뒤 검증된 카드 참조만 좁게 승격해야 한다.
협업 Scene의 기존 4슬롯 데이터를 3슬롯으로 갱신하기 전까지 resolver의
레거시 4슬롯 호환 입력을 제거할 수 없으므로, 엄격한 R29 3슬롯 전용화도
U9와 함께 남아 있다.

## 6. 작업 공간과 전달 상태

- 기존 폰트, 타일, 패키지, ProjectSettings 등 무관 변경은 보존했다.
- 구현 본체와 후속 검증·문서 커밋은 `90948db`까지 원격
  `docs/mvp-card-specification` 브랜치에 push됐다. 기존 명세 PR #43은
  병합됐지만 이 구현 커밋을 포함하는 열린 PR은 재확인 시점에 없었다.
- 비교 덱 구성과 밸런스 플레이는 카드 구현 이후 단계로 유지한다.

## 7. 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 0.1.0 | 2026-07-31 19:01 KST | 이서영 | MVP 카드 구현, 자동 검증, 리뷰 수정, 통합 승격 차단 및 Web 생략 정책 기록 |
| 0.2.0 | 2026-07-31 20:07 KST | 이서영 | 보상 풀·실제 입력·승패 회귀, 전체 684/684·109/109, 두 해상도 검증과 현재 Git·잔여 Gate 반영 |
| 0.3.0 | 2026-07-31 20:58 KST | 이서영 | 코드 리뷰 지적 해결, 입력 장치 격리와 반복 안정성 검증, 최종 전체 684/684·109/109 및 Scene·Console 재검증 반영 |
| 0.3.1 | 2026-07-31 21:09 KST | 이서영 | U5·U7·U8 후속 변경의 분리 커밋과 원격 push 완료, 열린 구현 PR 없음 상태 반영 |
