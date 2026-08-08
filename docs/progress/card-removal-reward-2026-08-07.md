# 카드 제거 보상 진행 기록

## 문서 정보

- 문서 상태: v4 candidate 정규화 완료, root integration-validation 대기
- 버전: 0.6.0
- 큰 기능 단위: 카드 제거 보상
- 최초 작성일: 2026-08-07
- 최종 수정 시간: 2026-08-07 18:36 KST
- 담당자: 이서영
- 필수 공유 대상: 민정기
- 관련 브랜치 또는 작업 범위: `feature/card-removal-reward-delivery-v4`, task `card-removal-reward-delivery-v4`, v3 source `35218719a604550aeeac53d141bfc536abbdb1db`

## 현재 상태 요약

- v4 전달 브랜치는 기준 commit `ac23bd3310fe615b688096907f178517b1a6a3c5` 위에 v3 source `35218719a604550aeeac53d141bfc536abbdb1db`의 source-different allowed blob 49개를 재구성했다. allowed 목록의 `BasicAttackDeckResolver.cs`는 기준과 source blob이 이미 같아 전체 허용 경로는 50/50 content equality다.
- 공식 문서 8종의 기능 계약을 유지하면서 `docs/COMBAT_RULES.md`, `docs/GAME_STATE_FLOW.md`, `docs/TECH_ARCHITECTURE.md`에서 producer가 없는 `WouldEmptyDeck`을 실제 방어 거부로 서술한 부분을 enum·UI 호환용 예약 결과로 정정했다.
- v3 source의 root-finalization 16개 blob은 v4 전달 브랜치의 마지막 별도 commit으로 재구성하며, `Game.unity`·policy asset·보상 테이블·Unity 생성 `.meta`의 source content identity를 유지한다.
- 루트 총괄이 v3 source와 동일한 기능·finalization 콘텐츠에서 확인한 증거는 Unity 6000.5.4f1 compile `failed=false`, active/loaded/clean `Game.unity`, `RewardFlowController` serialized reference 10개 resolve, runtime smoke의 enabled `RewardFlowController`와 `CardDuelRunner` 존재, Console Error/Exception 0이다.
- 같은 root 검증에서 EditMode 228/228, PlayMode `CardDuelRunnerProfilePlayModeTests` 1/1, `CardRemovalPanelPresenterTests` 9/9, `RewardFlowCardRemovalPlayModeTests` 17/17, `RewardPanelResponsiveTests` 5/5, `MvpCardIntegrationPlayModeTests` 최종 8/8이 통과했다. 최초 Mvp fixture 7/8 뒤 실패 method 격리 재실행 1/1과 전체 fixture 재실행 8/8 통과를 함께 기록한다.
- 사용자 수동 검증은 일반 방 클리어 뒤 보상 상자·키보드·마우스 진행 흐름을 통과했다. 초기 실패는 외부 overlay 적용 뒤 stale in-memory `Game.unity`를 디스크에서 재로드하지 않은 상태로 판정됐고, 재로드 뒤 재발하지 않았다.
- v4 candidate는 Unity를 호출하지 않는 managed worktree에서 content identity와 전달 이력만 정규화하므로, 최종 SHA의 root integration-validation과 `unity-completion-gate` 판정은 루트 총괄에 남긴다.

## 현재 diff에서 확인한 구현 작성 범위

### 영구 덱과 카드 세션

- `PermanentDeckRemovalPolicy`가 안정 인덱스와 예상 `CardData` 참조를 기준으로 제거 가능 여부와 실패 사유를 계산하도록 작성되었다.
- `PlayerDeck`에는 제거 준비·적용·commit·rollback transaction과 mutation 잠금이 추가되었고, 실패 시 원래 인덱스와 순서를 복원하는 경로가 작성되었다.
- `DeckRuntime`에는 draw pile, hand, discard pile의 정확한 카드 인스턴스를 대상으로 하는 영구 제거 transaction과 commit 이후 source index 정리·관찰자 통지가 작성되었다.
- `CardDeckProfileData`의 시작 프로필 검증과 `CardModeSessionInitializer`·`CardDuelRunner`의 런타임 진입 조건이 분리되었고, 층 이월은 현재 덱과 프로필 ID를 전달하도록 변경되었다.

### 보상 후보와 완료 흐름

- `RewardSourceKind`, `RewardRemovalPolicyData`, `CardRemovalOfferPolicy`가 일반 전투·보스·안전 상자 출처별 제거 후보 판정을 담당하도록 작성되었다.
- `RewardCandidate`, `RewardSlotKind`, `RewardRoller`가 선택 가능한 카드 제거 후보를 보상 슬롯에 최대 1개 포함할 수 있도록 확장되었다.
- `RewardFlowController`에는 최초 후보 snapshot 유지, 제거 선택·확인·취소, 덱 transaction과 보상 완료 토큰의 순서 제어, 실패 rollback, 중복 입력 차단, 출처별 후속 callback 재시도 경계가 작성되었다.
- `RunProgress`에는 완료 토큰을 소비하지 않는 사전 검증과 현재 run generation 조회가 추가되었다.

### 콘텐츠와 UI

- 일반·보스 보상 콘텐츠 builder와 `RewardTableData`에는 승인된 획득 풀 구성, 금지 카드와 중복 ID 검증이 작성되었다.
- `RewardPanelPresenter`와 `RewardSlotView`에는 카드 제거 슬롯 표시·선택과 명시적 navigation/focus가 추가되었다.
- 신규 `CardRemovalPanelPresenter`와 `CardRemovalEntryView`에는 안정 인덱스별 카드 행, 제거 불가 사유, 최종 확인, 취소, keyboard focus, 실패 배너와 반응형 scroll UI 코드가 작성되었다.
- `CardRemovalRewardScenePatcher`에는 기존 보상 UI를 보존하면서 제거 overlay와 정책 참조를 `Game.unity`에 멱등 연결하는 authoring 절차가 작성되었고, 루트 authoring 결과가 최종 후보에 통합되었다.

## v3 source와 동일 콘텐츠의 root 검증 증거

다음 결과는 v3 source `35218719a604550aeeac53d141bfc536abbdb1db`와 동일한 기능·root-finalization 콘텐츠를 루트 총괄이 주 체크아웃에서 검증한 증거다. v4 managed worktree에서는 Unity를 재실행하지 않았으며 최종 SHA의 integration-validation은 별도 Gate로 남긴다.

- Unity 6000.5.4f1 compile `failed=false`; `Game.unity` active/loaded/clean; Console Error/Exception 0
- `RewardFlowController` serialized reference 10개 resolve; runtime smoke에서 `RewardFlowController` enabled 및 `CardDuelRunner` 존재
- EditMode 전체 지정 범위 228/228 통과
- PlayMode: `CardDuelRunnerProfilePlayModeTests` 1/1, `CardRemovalPanelPresenterTests` 9/9, `RewardFlowCardRemovalPlayModeTests` 17/17, `RewardPanelResponsiveTests` 5/5 통과
- `MvpCardIntegrationPlayModeTests`는 최초 전체 fixture 7/8 뒤 실패 method 격리 재실행 1/1 통과, 이어 전체 fixture 재실행 8/8 통과
- 사용자 수동 검증: 일반 방 클리어 뒤 보상 상자·키보드·마우스 진행 흐름 통과. 최초 실패는 외부 overlay 뒤 stale in-memory `Game.unity` 재로드 누락이 원인이었고 디스크 재로드 뒤 재발하지 않음
- 검증 사례에는 마지막 기본 공격 슬롯·빈 덱·중복 참조·stale index/reference, transaction rollback·중복 확인, 작은 덱 draw/recycle, 출처별 후보 경계, 동일 후보 취소 복귀, 완료 exactly-once, UI focus·keyboard·반응형 배치가 포함된다.

## 공식 문서 동기화 상태

현재 원자적 문서 번들에서 다음 상위 문서의 카드 제거 보상 변경을 대조했다.

- `docs/COMBAT_RULES.md`
- `docs/GAME_STATE_FLOW.md`
- `docs/TECH_ARCHITECTURE.md`
- `docs/CONTENT_DATA.md`
- `docs/MVP_CARD_SPECIFICATION.md`
- `docs/DEVELOPMENT_PLAN.md`
- `docs/TEST_PLAN.md`
- `docs/GAME_DESIGN.md`

확률, 시작 프로필과 런타임 최소 조건의 분리, 획득 풀 경계, 무기-카드 매핑, 취소·기술 실패 복구, 제거와 보상 완료의 원자성은 문서 우선순위에 따라 상호 일치한다. 구현·검증 현황은 이 progress 문서에서 별도로 관리하며 상위 명세의 요구사항을 변경하지 않는다.

## Unity authoring과 Inspector 연결

| 항목 | 상태 | 현재 근거 |
|---|---|---|
| `Assets/Editor/CardRemovalRewardScenePatcher.cs` | 통합 완료 | 최종 후보에 멱등 authoring 진입점 포함 |
| `Assets/ScriptableObjects/Rewards/RewardRemovalPolicy.asset` | v4 finalization 포함 | v3 source 값 `0.15/1.0/0.5`와 blob 동일성 확인 대상 |
| 신규 C#·테스트의 Unity 생성 `.meta` | v4 finalization 포함 | v3 source의 Unity 생성 `.meta`를 마지막 commit으로 전달 |
| `Assets/Scenes/Game.unity` 제거 UI·정책 배선 | v4 finalization 포함 | v3 source의 `_removalPolicy`·`_cardRemovalPanel` 배선과 blob 동일성 확인 대상 |
| 일반·보스 `RewardTableData` | v4 finalization 포함 | v3 source의 root-finalization blob을 마지막 commit으로 전달 |

Scene·asset·`.meta`는 보조 worktree에서 직접 편집하거나 authoring하지 않았다. v3 source에서 루트 총괄이 주 체크아웃의 승인된 Unity authoring 경로로 생성·검증한 16개 blob만 v4 마지막 root-finalization commit으로 재구성하며, 최종 SHA 재검증은 루트 총괄이 수행한다.

## 검증 상태

| 검증 항목 | 상태 | 비고 |
|---|---|---|
| allowed 콘텐츠 대조 | 완료 | v3 source와 다른 49개 blob 적용; base와 이미 같은 1개를 포함해 50/50 확인 |
| Unity authoring (`Game.unity`, policy asset, `.meta`) | v4 finalization 포함 | v3 source의 16개 blob을 마지막 commit으로 재구성; 보조 worktree authoring 없음 |
| Unity 컴파일 | root 증거 완료, v4 Gate 대기 | source 동일 콘텐츠에서 `failed=false`; 최종 SHA integration-validation 대기 |
| Unity Console | root 증거 완료, v4 Gate 대기 | source 동일 콘텐츠에서 Error/Exception 0; 최종 SHA 재확인 대기 |
| EditMode 테스트 | root 증거 완료, v4 Gate 대기 | 지정 범위 228/228; 최종 SHA integration-validation 대기 |
| PlayMode 테스트 | root 증거 완료, v4 Gate 대기 | 1/1·9/9·17/17·5/5 및 Mvp 최종 8/8; 최종 SHA 재확인 대기 |
| `Game.unity` 참조 검증 | root 증거 완료, v4 Gate 대기 | 10개 serialized reference resolve와 runtime smoke 확인; 최종 SHA 재확인 대기 |
| 전체 EditMode·PlayMode suite | 미실행 | 지정된 집중·영향 범위 fixture만 실행 |
| 1280×720·1920×1080 시각 검증 | 미실행 | 양 해상도 visual capture 없음 |
| 보상 출처·취소·실패·다음 전투/층 수동 검증 | 부분 실행 | 일반 방 클리어 뒤 보상 상자·키보드·마우스 흐름 통과; boss/safe-chest 전 경로 미실행 |
| 독립 정적 코드 리뷰 | 기존 후보 완료 | 현재 test·문서 보강 범위는 루트 재검토 필요 |
| 후속 `M3IntegrationContentTests` | root 증거에 포함 | production 정책 확률과 Game serialized 배선을 포함한 EditMode 228/228에 포함 |
| `unity-completion-gate` | 대기 | v4 최종 SHA integration-validation 전 PASS를 주장하지 않음 |
| WebGL 빌드·브라우저 검증 | 미실행 | 현재 증거 범위에 포함되지 않음 |

## 남은 검증 범위와 위험

- 전체 EditMode·PlayMode suite를 실행하지 않았으므로 지정 fixture 밖의 전역 회귀는 현재 증거로 판단하지 않는다.
- WebGL 빌드·브라우저 검증을 실행하지 않아 플랫폼별 동작은 확인되지 않았다.
- 카드 제거 overlay의 1280×720·1920×1080 가독성과 양 해상도 capture는 미실행이다.
- 일반 방 보상 흐름 외 boss/safe-chest 전 경로 수동 검증은 미실행이다.
- v4는 전달 이력과 문서를 정규화했으므로 최종 SHA의 컴파일·Console·집중 테스트·Game 참조 identity를 root integration-validation에서 확인해야 한다.

## 완료 Gate 전 후속

1. v4 candidate를 ValidationCommit 없이 export하고 루트 총괄에 `ROOT_REQUEST integration-validation`을 반환한다.
2. 루트 총괄이 정확한 최종 SHA에서 Unity 컴파일·Console·집중 EditMode/PlayMode·production Game 참조를 재검증한다.
3. 재검증 증거와 미실행 범위를 대조해 `unity-completion-gate`를 판정한다.

## 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 0.6.0 | 2026-08-07 18:36 KST | 이서영 | v4 source/content identity 정규화, `WouldEmptyDeck` producer 부재 문서 교정, root 자동·수동 증거와 미실행 범위 및 integration-validation 대기 상태 반영 |
| 0.5.0 | 2026-08-07 15:39 KST | 이서영 | 전달 브랜치 정규화, production 정책 확률·Game serialized 배선 회귀 test 보강, root-finalization과 현재 후보 Unity 재검증 대기 상태 반영 |
| 0.4.0 | 2026-08-07 15:00 KST | 이서영 | 최종 후보 `ea3a834` 65개 경로 hash 일치, recompile `failed=false`, `M3IntegrationContentTests` 19/19, clean 단일 활성 `Game.unity`, 최신 Console Log 10·Error 0과 완료 Gate 최종 판정 진행 상태 반영 |
| 0.3.0 | 2026-08-07 14:45 KST | 이서영 | 루트 후보 `c041f07`의 65개 경로 hash 일치, Unity 6000.5.4f1 compile/up-to-date, clean `Game.unity` 배선·보상 테이블, 집중 EditMode 225/225·PlayMode 40/40, Console Error 0과 후속 Game 배선 test 재실행 대기 반영 |
| 0.2.0 | 2026-08-07 07:06 KST | 이서영 | 루트 제공 최종 독립 정적 리뷰에서 기존 P1/P2 5건 해소와 새 P0~P2 없음 확인, Unity 검증·완료 Gate 대기 상태 유지 |
| 0.1.0 | 2026-08-07 06:55 KST | 이서영 | 현재 diff의 코드·테스트 작성 사실, 공식 문서 8종 정합성, Unity authoring·컴파일·Console·자동·수동 검증의 루트 통합 대기 상태 기록 |
