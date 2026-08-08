# 카드 제거 보상 진행 기록

## 문서 정보

- 문서 상태: 기능·그래픽·UI 보완 및 루트 검증 완료
- 버전: 0.4.0
- 큰 기능: 카드 제거 보상
- 최초 작성일: 2026-08-08
- 최종 수정 시간: 2026-08-08 16:14 KST
- 담당자: 이서영
- 필수 공유 대상: 민정기
- 관련 브랜치 또는 작업 범위: `feature/card-removal-reward-root`, `bugfix/card-removal-ui-visuals`, 카드 제거 선택 UI·TMP 한글·hover 강조·기본 공격 슬롯 원화·전용 검증 Scene

## 구현 및 통합 결과

- 카드 제거는 `PlayerDeck`의 준비·적용·커밋·롤백 경계에서만 영구 덱을 변경하며, 현재 카드 세션의 `DeckRuntime`을 직접 변경하지 않는다.
- 제거가 완료된 뒤 새 카드 세션을 만들면 최신 `PlayerDeck`에서 `DeckRuntime`을 다시 구성한다. 제거된 고유 카드는 다음 세션의 손패·드로우·버림·소멸 pile에 포함되지 않는다.
- 보상 완료 외부 콜백은 커밋 뒤 구독자별로 한 번만 호출한다. 콜백 하나가 예외를 던져도 다른 구독자는 실행하며 프레임 단위 재시도는 하지 않는다.
- 카드 제거 예약 슬롯과 보장 총기 슬롯의 합이 전체 보상 슬롯을 넘는 `RewardTableData`는 사전 검증에서 거부한다.
- 카드 제거 목록은 작성된 24개 행을 넘어서는 덱에서도 런타임 행을 확장하며 원래 덱 인덱스와 카드 참조를 유지한다.
- 취소 입력은 직접 키보드 폴링 대신 Unity EventSystem의 `ICancelHandler` 경로를 사용한다. 선택된 행·확인·취소 버튼의 릴레이를 통해 키보드 Escape와 게임패드 B가 같은 취소 콜백으로 전달된다.
- `CardRemovalRewardScenePatcher`는 기존 생산 Prefab 인스턴스가 있어도 내부 참조와 UI 구성을 다시 보정한 뒤 Prefab에 적용한다.
- `Assets/Scenes/Game.unity`의 기존 카드 제거 보상 배선은 유지됐고, 생산 `CardRemovalOverlay.prefab`에는 표준 취소 입력 릴레이가 반영됐다.

## 코드 리뷰 결과

- 로컬 다중 관점 리뷰에서 확인된 8건을 독립 검증했고 모두 유효 판정했다.
- 완료 콜백 반복 전달, 보상 슬롯 조합 오류, 24행 제한, 다음 세션 재구성 공백, 생산 Prefab 동작 검증 공백, 입력 의존성, 기존 Prefab 복구 공백을 구현 또는 테스트로 보완했다.
- `RewardFlowController`의 완료 알림 책임을 `RewardCompletionNotifier`로 분리하고 반복 전달 상태를 제거했다.
- 외부 모델 리뷰는 코드 diff 외부 전송 승인이 없어 실행하지 않았으며 로컬 적대적 리뷰로 대체했다.

## 현재 Unity 검증

- Unity: 6000.5.4f1, 주 체크아웃 `C:\UnityProject\NHNAIGameProject`
- 컴파일: 성공, `failed=false`
- EditMode: `RewardTableDataTests` 27/27, `RewardRollerTests` 25/25, `M3IntegrationContentTests` 21/21
- PlayMode: `RewardFlowCardRemovalPlayModeTests` 14/14, `CardRemovalPanelPresenterTests` 13/13, `MvpCardIntegrationPlayModeTests` 9/9
- 신규 단일 회귀: 기존 오버레이 복구 1/1, 다음 카드 세션 재구성 1/1
- 패처 멱등성: 두 번째 실행에서 `Game.unity`, 생산 Prefab, 제거 정책 자산 SHA-1이 모두 유지됨
- 생산 Prefab: 실제 직렬화된 행·확인·취소·실패 배너 동작 검증 통과

## 사용자 수동 검증

- 카드 제거 보상이 실제 플레이에서 등장하는 것을 확인했다.
- 제거 보상으로 선택한 카드가 이후 카드 모드의 덱에서 제외되는 것을 확인했다.
- 샷건, 저격총, 유탄 발사기의 기본 공격 카드 매핑이 실제 카드 모드에서 적용되는 것을 확인했다.
- 기능 흐름은 수동 검증을 통과했지만 그래픽·UI 품질은 완료 기준에 미달한다.

## 그래픽·UI 보완 결과

- 카드 제거 선택 화면을 production `CardView.prefab` 기반 제거 전용 카드 Prefab과 반응형 grid로 교체했다. 이름·비용·설명·실제 `CardData.Artwork`를 카드 형태로 표시한다.
- 중복 카드는 영구 덱의 물리 인스턴스별로 모두 나열하고 기존 안정 인덱스를 유지한다. 제거 불가 카드는 카드 정보를 보존한 채 실패 사유 overlay를 표시한다.
- 25장 덱까지 동적 확장, 1280×720 4열·1920×1080 6열, 세로 스크롤, 첫 적격 카드 focus와 focus 강조를 검증했다.
- 샷건, 저격총, 유탄 발사기 기본 공격 카드에 서로 다른 512×336 전용 원화를 제작하고 승인 Import 설정과 `CardData.Artwork` 참조를 적용했다.
- `CardRemovalRewardScenePatcher`를 두 번 실행해 production Prefab과 기존 `Game.unity` 인스턴스의 참조 복구·최상단 sibling 순서·멱등성을 확인했다. `Game.unity`에는 불필요한 Scene diff가 생기지 않았다.
- 1920×1080 실제 Game 진입 경로에서 25장 카드 grid, 원화·텍스트·비활성 사유·focus 강조·스크롤을 시각 확인했다. 1280×720은 자동 배치·bounds 검증으로 확인했으며 별도 정지 화면은 남기지 않았다.
- 카드 UI 전용 `NanumGothic CardDemo SDF`를 Dynamic·Multi Atlas·빌드 시 동적 데이터 유지 설정으로 보정하고, 실제 카드명·설명·생성 설명·제거 불가 사유의 한글 glyph를 저장했다. 복구 메뉴를 두 번 실행해 같은 SHA-256과 Console 오류 없음도 확인했다.
- hover와 keyboard focus는 카드 전체 색상을 바꾸지 않고 raycast를 막지 않는 4px 금색 테두리만 표시하도록 변경했다.
- 기본 공격 슬롯의 missing artwork는 승인된 1안에 따라 권총 원화로 고정했다. 전체 카드 원화 연결 도구의 샷건·저격총·유탄 발사기 매핑도 현재 전용 원화를 보존하도록 정정했다.
- `Assets/Scenes/Development/Dev_CardRemovalSelection.unity`와 전용 controller를 추가해 20개 카드, 중복 카드, 비활성 사유, 확인·취소·재열기 흐름을 빠르게 검증할 수 있게 했다. Scene 생성기는 열린 Scene의 미저장 변경을 먼저 사용자에게 확인한다.
- 1280×720 및 1920×1080 전용 Scene 캡처에서 한글, 권총 원화, 테두리 강조, 스크롤과 버튼 bounds를 시각 검토했다.
- `Game.unity`는 변경하지 않았고, 기존 production `CardRemovalOverlay.prefab` 참조와 Game 진입 배선은 `M3IntegrationContentTests`에서 유지됨을 확인했다.

## 자동 회귀 및 남은 확인

- 최종 전체 EditMode는 1,237건 중 1,236건 통과했다. 잔여 1건은 기존 `enemy.monk` 체력 기대값 60과 현재 값 40의 불일치다.
- 최종 전체 PlayMode는 223건 중 205건 통과했다. 카드 제거·보상 흐름·신규 원화·반응형 제거 UI 관련 신규 실패는 0건이다. 잔여 18건은 기존 무기 카탈로그 fixture, 카드 손 배치·hover 기대값, Dev Scene 무기·아키타입 기대값 불일치로 분리했다.
- 집중 EditMode는 `CardArtworkAssetTests` 4/4, `WeaponAttackCardContentTests` 1/1, `CardUiGeneratedAssetTests` 17/17, `M3IntegrationContentTests` 21/21을 통과했다.
- 집중 PlayMode는 `CardRemovalPanelPresenterTests` 13/13, `RewardFlowCardRemovalPlayModeTests` 14/14, `CardPileArtworkTests` 1/1을 통과했다. 기존 `CardViewTests` hover 즉시 위치 기대 1건은 기능 범위 밖 baseline으로 유지했다.
- 이번 시각 보완의 최종 집중 검증은 `CardArtworkAssetTests` 5/5, `CardUiGeneratedAssetTests` 19/19, `CardRemovalSelectionDevSceneAssetTests` 1/1, `M3IntegrationContentTests` 21/21, `CardRemovalPanelPresenterTests` 15/15, `CardRemovalSelectionDevScenePlayModeTests` 1/1, `RewardFlowCardRemovalPlayModeTests` 14/14를 통과했다.
- WebGL 빌드와 브라우저 검증은 이번 승인 범위에 포함되지 않아 실행하지 않았다.
- Test Runner가 변경한 성능 테스트 파일과 TMP 폰트 자산은 기능 변경과 분리해 보존 중이며, 사용자 승인 없이 되돌리거나 스테이징하지 않는다.

## 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 0.4.0 | 2026-08-08 16:14 KST | 이서영 | TMP 한글 영속화, 테두리 hover/focus, 권총 기본 공격 원화, 전용 검증 Scene과 최종 집중 검증 기록 |
| 0.3.0 | 2026-08-08 04:47 KST | 이서영 | 실제 카드 기반 제거 UI, 무기 원화 3종, production Prefab·Game 통합과 최종 회귀·시각 검증 기록 |
| 0.2.0 | 2026-08-08 02:47 KST | 이서영 | 사용자 수동 기능 검증, 전체 회귀 결과, 그래픽·UI 후속 보완 범위 기록 |
| 0.1.0 | 2026-08-08 02:10 KST | 이서영 | 루트 통합, 리뷰 결함 보완, Unity 회귀 및 패처 멱등성 결과 기록 |
