# 카드 모드 신규 카드 원화 구현 진행 기록

## 문서 정보

| 항목 | 내용 |
|---|---|
| 문서 상태 | 범위 구현 및 자동화 완료 · 모달 시각/전체 회귀 Gate 미완료 |
| 버전 | 1.0.1 |
| 큰 기능 단위 | 카드 모드 신규 카드 원화 |
| 최초 작성일 | 2026-08-01 |
| 최종 수정 시간 | 2026-08-01 03:56 KST |
| 담당자 | 이서영 |
| 관련 브랜치 또는 작업 범위 | `docs/mvp-card-specification`, CARDART-012~021 |

## 구현 범위

- 방밀·화상 아키타입 신규 카드 10종의 장면형 픽셀 아트 원화를 512×336 PNG로 제작했다.
- `Assets/Art/UI/CardMode/Cards/Artwork/` 아래 승인된 파일명으로 저장하고 Unity가 생성한 `.meta`와 고유 GUID를 유지했다.
- `MvpCardArtworkBuilder`가 입력 전체를 먼저 검증한 뒤 Import 설정과 `CardData.Artwork` 연결을 적용하도록 구현했다.
- 신규 10개 `CardData`에 서로 다른 전용 Sprite를 연결했다.
- 손패 재바인딩, 10종 직접 손패 바인딩, 더미 모달 128×84 바인딩 검증을 추가했다.
- 이 작업에서는 Scene 또는 Prefab을 변경하지 않았다. 작업 트리의 `Dev_Integration.unity` 변경은 협업자 소유의 기존 변경이다.

## 검증 결과

| 검증 | 현재 결과 | 근거 |
|---|---|---|
| Unity 컴파일 | 통과 | Unity 6000.5.4f1, 최종 변경 후 idle |
| 범위 EditMode | 18/18 통과 | Artwork, MVP 콘텐츠, 생성 UI 에셋, 무기 공격 카드 |
| 범위 PlayMode | 15/15 통과 | CardView, CardHandPresenter, CardPileArtwork, Dev_CardGame 프로필 |
| Import·GUID·원자성 | 통과 | 10종 규격·GUID 고유성·2회 실행 멱등·누락 입력 시 참조 보존 |
| fallback 배제 | 통과 | 정상 플레이 원화 대상 16종에서 `art_card_missing` 0건 |
| 시각 검토 | 부분 실패 | 실제 손패와 10종 블라인드 식별은 통과, 실제 모달 1280×720에서 하단 항목 잘림 확인 |
| Unity Console | 오류 0건 | 테스트 종료 후 Console 정리 및 idle 재확인 |
| Web 빌드 | 미실행 | 사용자 명시 요청이 없는 Web 빌드는 생략하는 정책 적용 |

## 전체 회귀 예외

- 전체 EditMode는 762개 중 761개 통과, 1개 실패였다. 실패는 협업자 변경이 존재하는 `Dev_Integration.unity`의 8장 시작 덱과 기존 `M3IntegrationContentTests` 기대값 불일치이며 카드 원화 범위와 무관하다.
- 전체 PlayMode는 119개 중 109개 통과, 10개 실패였다. 모두 `Dev_Integration` 및 실제 Input System 통합 경로에 집중되어 있으며, 카드 원화 범위 테스트 15개는 최종 변경 후 전부 통과했다.
- 따라서 카드 원화 자체의 범위 검증은 통과했지만 저장소 전체 회귀 Gate는 현재 협업 변경이 정리될 때까지 통과로 판정하지 않는다.

## 시각 증거

- `.agent-work/reviews/2026-08-01-card-artwork-visual-review.md`
- `.agent-work/visuals/card-artwork/`
- `.agent-work/imagegen-staging/blind_contact_sheet.png`

## 남은 위험 또는 TODO

- 협업자가 `Dev_Integration`과 Input System 변경을 정리한 뒤 전체 EditMode·PlayMode 회귀를 다시 실행해야 한다.
- 실제 더미 모달을 연 1920×1080·1280×720 캡처와 직접 bind gallery 시각 검토가 남아 있다.
- `CardModeDemoSceneBuilder`의 모달 content는 590px 고정 높이이며 ScrollRect·마스크가 없어 신규 10종을 한 번에 표시하면 하단 항목이 잘린다. 원화 작업의 승인 파일 범위를 넘어서는 UI 구조 변경이므로 별도 승인 후 수정해야 한다.
- Web 플랫폼 검증은 사용자가 명시적으로 요청할 때 별도 수행한다.

## 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 1.0.1 | 2026-08-01 03:56 KST | 이서영 | 코드 리뷰 결과에 따라 실제 Scene 모달 템플릿 자동화로 교체하고 미실행 모달 캡처를 잔여 Gate로 정정 |
| 1.0.0 | 2026-08-01 03:56 KST | 이서영 | 신규 카드 원화 10종 제작·연결·자동화·시각 검증과 전체 회귀 예외 기록 |
