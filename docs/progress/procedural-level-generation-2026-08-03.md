# 절차적 1층 생성 진행 기록

## 문서 정보

- 문서 상태: 통합·시각 회귀 수정 및 완료 Gate 통과
- 버전: 1.4.0
- 큰 기능 단위: 절차적 1층 생성
- 최초 작성일: 2026-08-03
- 최종 수정 시간: 2026-08-04 KST
- 담당자: 이서영
- 관련 브랜치 또는 작업 범위: `feature/procedural-level-generation`

## 현재 구현

- `Dev_Integration.unity`를 복사하거나 숨기지 않고 빈 Scene 기반 Editor builder로 `Dev_ProceduralLevel.unity`를 생성했다. Edit 상태 root는 Camera, Light, Systems, BattleRoot, UIRoot, RewardServiceRoot, ProceduralLevelRoot의 7개뿐이며 legacy `WorldRoot`, `Room1`, `TempleTilemapRoot`는 없다.
- Seed로 재현되는 15방 계획을 구현했다. 구성은 시작 1, 직행 전투 6, 분기 전투 6, 안전 상자 1, 보스 1이며 시작→보스 최단 경로는 7간선이다.
- 하나의 정수 cell 기하 계획에서 가변 방 bounds, 문 socket, corridor, 바닥·벽·구덩이, 전투 trigger, 초기 적·증원·상자 anchor를 생성한다. Tilemap과 Physics2D Collider는 같은 cell 집합을 사용한다.
- validator는 그래프와 corridor 일대일 대응, 양쪽 door socket 접속, corridor 연속성·중복/합류 금지, 관계없는 방 관통 금지, wall envelope, player footprint clearance, 필수 anchor 접근성·pit 비중첩, 균형형 크기와 좌하단 시작·우상단 보스를 검사한다.
- 모든 생성 pit에 실제 `HazardPit`을 붙이고 player를 명시 주입한다. 기존 개발 Scene pit은 `Start`에서 한 번만 player를 캐시해 `Update`의 Find 호출 없이 호환한다.
- 시작방을 포함한 방 재진입이 current/visited/cleared와 일치한다. 미클리어 전투방은 내부 진입 뒤 문을 잠그고, 거리 1~2/3~4/5 이상에 2/3/4명의 약한 적과 없음/중반/후반 상위 적을 배치하며, 계획된 증원까지 전멸한 뒤에만 문을 연다.
- 미진입 방 fog는 바닥보다 앞, 외곽 벽과 실제 문보다 뒤에 표시한다. 첫 진입 뒤 fog가 제거되고 클리어 방은 계속 밝다. 미니맵은 current, visited, current의 실제 인접 방만 표시하며 1280×720과 1920×1080 기준 최소 110px cell을 사용한다.
- Scene에는 권위 `deck.starter.common`의 10장 덱, 일반 보상표, 보스·안전 상자용 5후보 고급 보상표와 5개 UI slot을 연결했다. 안전 상자 기술 실패는 completion으로 집계하지 않고 새 token으로 재시도할 수 있다.
- 층 재생성은 의존성과 새 plan 후보를 먼저 검증한 뒤 기존 보상·전투·pit 연출을 취소하고 runtime 등록을 교체한다. 이전 Room event와 stale generation callback은 새 층 상태를 변경하지 못한다.
- 절차적 Scene의 카드 UI를 최신 공용 카드 HUD hierarchy로 교체하고 `BattleModeController`와 `CardDuelRunner`에 같은 HUD를 연결했다. 플레이어는 `SoldierVisual`·`SoldierAimVisual`과 총구 참조를 사용하며, 사망 시 기존 게임오버 흐름과 패널이 표시된다.
- Temple Tile의 bottom-center pivot을 cell별 transform으로 보정해 sprite bounds 중심과 Physics cell 중심을 맞췄다. 전체 floor bounds 바깥 24 cell까지 collision 없는 wall backdrop을 floor 뒤에 채워 카메라 단색 배경이 노출되지 않게 했다.
- 문은 방 내부 socket이 아니라 각 방향 외벽선에 놓이고 북·동·남·서 외향 법선에서 닫힌 위치로 이동한다. 보스 문 marker도 같은 외벽선 위치를 사용한다.
- `ProceduralLevelSceneBuilder`의 private reflection helper 호출을 같은 Editor assembly의 typed `internal` 호출로 교체했다. Scene 직렬화 주입 경로와 생성 결과는 유지했다.

## 현재 검증

- Unity 컴파일: 성공.
- 이번 회귀 수정 집중 EditMode: 최신 카드 HUD·Soldier visual·게임오버 직렬화와 기하 규칙을 포함해 15/15 통과.
- 전체 EditMode: 최종 코드 기준 920/920 통과, 실패·건너뜀 0.
- 집중 PlayMode: materialization, backdrop bounds, tile pivot 보정, 네 방향 door 시작·종료, 전용 Scene, 실제 카드 모드 5장 hand bind, HP 0→게임오버, 방 전투와 stale Room 격리 10/10 통과.
- 전체 PlayMode: 최종 코드 기준 155/155 통과. `BlockHudPresenter.Initialize`의 선택 인자를 reflection fixture가 보충하도록 수정해 기존 SetUp 실패 9개도 해소했다.
- helper API 리팩터링 집중 검증: Scene builder 재생성 성공, 구조 EditMode 2/2, 전용 Scene PlayMode 3/3 통과 후 전체 EditMode 920/920과 PlayMode 155/155를 다시 확인했다.
- Console: 전체 테스트 로그를 지우고 `Dev_ProceduralLevel`을 다시 연 유휴 상태에서 Error 0을 확인했다.
- 시각 확인: 1200x675 Game View에서 Soldier 표시, wall backdrop의 화면 채움, 최신 카드 HUD hierarchy, 동쪽 문의 외벽선 정렬을 캡처했다.
- 사용자 수동 테스트: 실제 플레이에서 이동·문 잠금/해제·카드 모드·플레이어 스프라이트와 애니메이션·wall backdrop·HP 0 게임오버가 정상 동작함을 확인했다.
- Scene 보호: `Dev_Integration.unity`와 `Game.unity`의 tracked diff는 없다.
- Web 빌드·브라우저 검증: 미실행. 현재 요청 범위에서 명시되지 않은 선택 검증이다.

## 완료 Gate

- Unity 컴파일, 전체 EditMode 920/920, 전체 PlayMode 155/155, 유휴 Console Error 0을 확인했다.
- 사용자가 실제 플레이 수동 테스트에서 이번 회귀 수정 범위가 정상 동작함을 확인했다.
- Web 빌드·브라우저 검증은 이번 요청 범위에 포함되지 않은 선택 검증으로 미실행이다.

## 선택 후속 작업

- Web 빌드·브라우저 검증은 사용자가 명시적으로 요청할 때 실행한다.
- 실제 Temple asset 기반 sprite bounds/collider 자동 비교와 Soldier 8방향 입력 애니메이션 자동화는 수동 검증을 보완하는 선택 테스트 작업이다.
- 스테이징·커밋·push·Pull Request는 별도 사용자 승인 전에는 수행하지 않는다.

## 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 0.1.0 | 2026-08-03 KST | 이서영 | 초기 절차 생성 구현 기록 |
| 0.7.0 | 2026-08-04 KST | 이서영 | 과거 Dev_Integration 기반 겹침 회귀 진단 기록 |
| 1.0.0 | 2026-08-04 KST | 이서영 | 빈 Scene 기반 단일 기하 원본 재구현, 보상·탐색·전투·검증 결과와 남은 Gate 반영 |
| 1.1.0 | 2026-08-04 KST | 이서영 | 최신 카드·Soldier·게임오버 연결 복구, 타일 피벗·배경 wall·문 외벽선 수정과 회귀 검증 반영 |
| 1.2.0 | 2026-08-04 KST | 이서영 | 사용자 수동 플레이 검증과 완료 Gate PASS 반영 |
| 1.3.0 | 2026-08-04 KST | 이서영 | 필수 완료 범위와 선택 후속 작업·기술 부채 구분 |
| 1.4.0 | 2026-08-04 KST | 이서영 | Scene builder private reflection 의존성 제거와 typed internal helper 검증 반영 |
