# 층 전환 로딩 진행 기록

## 문서 정보

- 문서 상태: 구현 및 기능 집중 검증 완료
- 버전: 1.0.0
- 큰 기능: 층 전환 로딩
- 최초 작성일: 2026-08-09
- 최종 수정 시간: 2026-08-09 KST
- 담당자: 이서영
- 필수 공유 대상: 민정기
- 관련 브랜치 또는 작업 범위: `feature/floor-transition-loading`, Game·Tutorial·검증 Scene의 층 전환 연출

## 구현 결과

- 포털 진입 직후 전체 화면 로딩 연출을 표시하고, 우측 하단에 `다음 층으로...` 문구와 로딩 전용 군인 걷기 애니메이션을 재생한다.
- 로딩 화면은 Inspector의 `_minimumTravelSeconds` 이상 유지되며, 절차적 던전 생성이 더 늦으면 실제 생성 완료 알림까지 계속 표시된다.
- 생성 완료 뒤 로딩 화면을 닫고 게임 화면 위에 현재 `N층`을 표시한 다음 페이드 아웃한다.
- 층 전환 중에는 기존 `GENERATING DUNGEON` 표시를 숨기되, 생성 오류와 재시도 UI는 계속 노출한다.
- Tutorial을 0층으로 취급하고 포털을 통해 Game 1층으로 전환한다. Tutorial의 진행 시간·처치·완료층은 점수 기록에 포함하지 않는다.
- `Game.unity`, `Tutorial.unity`, `Dev_EndlessFloorTransition.unity`에 전환 UI를 연결했다. 생성기는 기존 점수 밸런스 에셋을 읽기만 하며 값을 변경하지 않는다.

## 검증 결과

- Unity 컴파일: 성공, 오류 0.
- EditMode `ActiveRunClockTests`: 8/8 통과.
- EditMode `RunProgressTests`: 44/44 통과.
- EditMode `FloorTransitionSceneStructureTests`: 6/6 통과.
- PlayMode `FloorTransitionPresenterPlayModeTests`: 5/5 통과.
- Tutorial 포털에서 Game 1층으로 이동하는 실제 E2E 확인 완료. 전환 종료 뒤 던전 생성 완료, 1층 표시, Tutorial 점수 미기록을 확인했다.
- 최종 Unity Console 오류: 0.
- 전체 테스트 스위트, Web 빌드, Player 빌드: 미실행.

## 남은 위험 및 후속 작업

- 최신 `main`의 후속 Scene 변경과 병합 시 `Game.unity`, `Tutorial.unity`의 직렬화 충돌 여부를 확인해야 한다.
- 점수 기준 재개편은 이 작업 범위에 포함하지 않으며 별도 변경으로 유지한다.

## 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
| --- | --- | --- | --- |
| 1.0.0 | 2026-08-09 KST | 이서영 | 층 전환 로딩 구현·Scene 연결·검증 결과 기록 |
