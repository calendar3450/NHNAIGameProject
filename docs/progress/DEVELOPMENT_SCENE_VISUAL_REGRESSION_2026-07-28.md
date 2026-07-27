# 개발 Scene 픽셀 아트 회귀 수정 보고서

## 문서 정보

| 항목 | 내용 |
|---|---|
| 문서 상태 | 구현·자동 검증 완료 |
| 버전 | 1.0.0 |
| 큰 기능 단위 | 개발 Scene 픽셀 아트 회귀 수정 |
| 최초 작성일 | 2026-07-28 |
| 최종 수정 시간 | 2026-07-28 00:48 KST |
| 담당자 | 이서영·민정기 |
| 관련 브랜치 | `feature/weapon-based-basic-attack` |
| 관련 작업 범위 | 액션·카드 통합 개발 Scene 시각 구성 |

## 1. 문제

- `Dev_ActionEnemy`와 `Dev_Integration`을 기반 생성기로 다시 저장하면서
  별도로 장착했던 픽셀 아트 표현 계층이 누락됐다.
- 사원 Tilemap 대신 충돌용 단색 바닥·벽 Sprite가 노출됐다.
- 플레이어와 적의 전용 Visual 대신 기본 `View` Sprite가 노출됐다.
- 기존 장착 도구에는 기반 Scene을 재생성하면 각각 다시 실행해야 한다는
  제약이 있었지만, 생성기가 이를 자동으로 호출하지 않았다.

## 2. 구현

### 2.1 공통 시각 장착 절차

`DevelopmentSceneVisualSetup`이 다음 절차를 한 번에 순서대로 실행한다.

1. 사원 바닥·벽 Tilemap과 문 Visual 생성
2. 플레이어 군인·무기·총구 Visual 장착
3. 정지형 적 골렘 포탑 Visual 장착
4. 이동형 일반 적 감시 코어 Visual 장착
5. 보스 신상 Visual 장착

장착기는 기존 오브젝트를 제거하고 다시 만드는 방식으로 구성되어 반복
실행해도 Visual 루트가 중복되지 않는다.

### 2.2 생성기 재발 방지

- `DevActionEnemySceneSetup`은 기반 전투 구성 완료 후, Scene 저장 전에
  공통 시각 장착 절차를 실행한다.
- `M3IntegrationSceneBuilder`도 카드 통합 구성 완료 후, Scene 저장 전에
  같은 절차를 실행한다.
- 충돌용 바닥·벽과 전투원 `View` 오브젝트는 물리·구조 호환을 위해
  유지하며 해당 Renderer만 비활성화한다.

### 2.3 적용 Scene

- `Assets/Scenes/Development/Dev_ActionEnemy.unity`
- `Assets/Scenes/Development/Dev_Integration.unity`

두 Scene 모두 다음 구성을 저장했다.

- `TempleTilemapRoot` 1개
- `SoldierVisual` 1개
- `GolemVisual` 2개
- `WatcherVisual` 1개
- `BossVisual` 1개

## 3. 자동·시각 검증

| 검증 | 결과 |
|---|---|
| Unity 컴파일 | 오류 0건 |
| 시각 구성 집중 EditMode | 3/3 통과 |
| 시각 구성 집중 PlayMode | 1/1 통과 |
| 전체 EditMode | 558/558 통과 |
| 전체 PlayMode | 87/87 통과 |
| Unity 카메라 캡처 | 사원 Tilemap과 군인 Sprite 표시 확인 |
| 독립 리뷰 | P1/P2 없음, 승인 가능 |

자동 테스트는 다음을 확인한다.

- 두 개발 Scene에 바닥·벽 Tilemap이 존재
- 충돌용 바닥 Renderer가 비활성화
- 플레이어 `SoldierAimVisual` 존재
- 골렘 2개, 감시 코어 1개, 보스 1개 Visual 컴포넌트 존재
- 플레이어와 적의 기본 `View` Renderer가 비활성화
- 기존 벽·구분벽 Collider의 월드 크기가 유지

## 4. Inspector 연결

별도 수동 연결은 필요하지 않다. Scene을 재생성하거나 복구할 때 다음
메뉴를 사용할 수 있다.

`Game > Setup > Visuals > Restore Active Development Scene Visuals`

## 5. 수동 테스트 절차

1. `Dev_ActionEnemy` 또는 `Dev_Integration`을 연다.
2. Scene 또는 Game View에서 단색 바닥·벽 대신 사원 Tilemap이 표시되는지
   확인한다.
3. Play 후 플레이어가 군인 Sprite로 표시되고 조준 방향과 대시 방향에
   따라 애니메이션이 바뀌는지 확인한다.
4. Room2에서 골렘 포탑 2개와 감시 코어 1개가 표시되는지 확인한다.
5. Room3에서 보스 신상 Sprite가 표시되는지 확인한다.
6. 방 경계와 문을 이동하며 기존 Collider가 통로를 막지 않는지 확인한다.

## 6. 남은 위험과 TODO

- 기존 개별 장착 스크립트는 Unity 6에서 obsolete 처리된 오브젝트 검색
  오버로드를 사용한다. 현재 동작에는 영향이 없지만 후속 정리가 필요하다.
- Scene 생성기 자체를 실행하는 검증은 기존 Scene 전체를 다시 작성하므로
  자동 테스트에서는 저장된 Scene 구성과 생성기 호출 연결을 검증한다.

## 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 1.0.0 | 2026-07-28 00:48 KST | 이서영·민정기 | 픽셀 아트 복구, 공통 장착기, 생성기 재발 방지와 검증 결과 기록 |
