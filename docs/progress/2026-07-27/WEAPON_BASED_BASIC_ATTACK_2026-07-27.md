# 장착 무기 기반 기본 공격 구현 진행 보고서

## 문서 정보

| 항목 | 내용 |
|---|---|
| 문서 상태 | 구현·자동 검증 완료 |
| 버전 | 1.0.3 |
| 큰 기능 단위 | 장착 무기 기반 카드 기본 공격 |
| 최초 작성일 | 2026-07-27 |
| 최종 수정 시간 | 2026-07-28 01:35 KST |
| 담당자 | 이서영 |
| 필수 공유 대상 | 민정기 (공동 계약·후속 액션 범위) |
| 관련 브랜치 | `feature/weapon-based-basic-attack` |
| 후속 데모 지원 | [카드 모드 세션 데모 지원](../2026-07-28/CARD_MODE_SESSION_DEMO_SUPPORT_2026-07-28.md) |
| 관련 작업 범위 | `WEAPON-CARD-001`~`004`, `CORE-004`, `STATUS-003` |
| 검증 Scene | `Dev_CoreCard.unity`, `Dev_ActionEnemy.unity`, `Dev_Integration.unity` |

## 1. 완료 범위

### 1.1 장착 무기 권위

- `WeaponInventory.EquippedWeaponId`를 현재 장착 무기의 단일 권위 값으로
  사용한다.
- 표준 ID는 `weapon.pistol`, `weapon.rifle`, `weapon.flamethrower`다.
- 현재 범위의 정상 초기 상태는 권총 등록·장착이다.
- 카드 세션은 진입 시 `WeaponInventorySnapshot`을 한 번 생성한다. 세션
  도중 장착 변경은 현재 세션을 바꾸지 않고 다음 진입부터 반영된다.
- 장착 ID가 비어 있으면 권총으로 해석하되, 세션과 UI 준비가 모두 끝난
  마지막 commit 단계에서만 권총 복구를 확정한다.
- 권총 자체가 미등록이거나 권총 카드 매핑이 없으면 카드 모드 진입을
  실패시키며 부분 세션을 남기지 않는다.

### 1.2 영구 덱과 세션 덱

- 영구 시작 덱은 `card.slot.basic_attack` 4장, 기본 방어 4장, 추가 드로우
  2장, 둔화 2장으로 총 12장이다.
- `BasicAttackDeckResolver`가 진입 snapshot에 따라 슬롯 4장의 같은 위치를
  해당 무기 카드 참조로 치환한다. 입력 영구 덱과 비슬롯 카드 순서는
  유지된다.
- 영구 덱에 슬롯이 정확히 4장이 아니거나 다른 `Slot` 카드가 있으면
  진입을 실패시킨다.
- 레거시 `card.basic_attack`, `card-basicattack` 및 무기별 구체 공격
  카드 3종은 영구 덱에 들어갈 수 없다.
- 기본 공격 슬롯은 시작 덱 4장으로만 제공한다. 슬롯, 레거시 기본 공격,
  세션 전용 무기 카드는 전투 보상 후보에서 모두 제외한다.

### 1.3 무기별 카드

| 장착 무기 | 세션 카드 | 비용 | 효과 |
|---|---|---:|---|
| 권총 | `card.basic_attack.pistol` | 1 | 피해 4 |
| 소총 | `card.basic_attack.rifle` | 1 | 피해 7 |
| 화염방사기 | `card.basic_attack.flamethrower` | 1 | 즉시 피해 2 후 생존한 적에게 화상 강도 4·3턴 |

- 카드 공격은 탄약을 소비하지 않고 카드 에너지만 1 소비한다.
- 화염방사기 카드는 피해와 상태 적용을 한 번의 복합 효과로 검증한 뒤
  순서대로 실행한다. 실패 시 에너지와 카드 pile 이동을 commit하지 않는다.

### 1.4 공유 피해·화상 기반

- 최소 피해 보정은 제거했다. 둔화 등 배율 계산 결과가 0이면 실제
  Block·체력 감소는 0이다.
- 피해량이 0이어도 `AttackResolved`를 통해 공격 시도와 타격 수를
  전달하므로 후속 가시·피격 시 발동 효과가 연결될 수 있다.
- 화상은 카드 모드에서 턴 단위, 액션 모드에서 3초 단위로 진행한다.
- 화상 피해 4는 기본적으로 Block에 먼저 흡수된다. `DamageBlockPolicy`로
  후속 방어구 무시 피해를 별도 추가할 수 있다.
- 화상 재적용은 강도 4, 남은 지속은
  `max(현재 남은 단위, 새 지속 3)`이며 `UnitProgressSeconds`를 0으로
  초기화한다.

## 2. Scene·Inspector 연결

- `Game/Setup/1. Create M2 Data Assets`가 슬롯 카드, 무기별 카드·효과,
  `BasicAttackCardCatalog`와 보상 풀을 생성·검증한다.
- `Game/Setup/2. Create Dev_ActionEnemy Scene`가 12장 영구 덱과 Catalog를
  `BattleModeController` 및 `CardDuelRunner`에 연결한다.
- `Game/Setup/3. Create M3 Integration Content and Dev Scene`가 같은
  구성으로 `Dev_Integration`을 생성한다.
- Build Settings에는 `Dev_CoreCard`, `Dev_ActionEnemy`, `Dev_Integration`을
  등록했다.
- `Game.unity`는 수정하지 않았다.

## 3. 자동 검증 결과

| 검증 | 결과 |
|---|---|
| Unity 컴파일 | 오류 0건 |
| 집중 EditMode: 세션·Resolver·콘텐츠·보상 | 통과 |
| `Dev_ActionEnemy` 실제 로드·권총 세션 치환 smoke | 통과 |
| 전체 EditMode | 553/553 통과 |
| 전체 PlayMode | 83/83 통과 |
| `Dev_CoreCard` Scene validation | 문제 0건 |
| `Dev_ActionEnemy` Scene validation | 문제 0건 |
| `Dev_Integration` Scene validation | 문제 0건 |

전체 수치는 독립 리뷰 보완과 씬 전환 수명주기 수정 후 최종 실행 결과다.

### 3.1 수동 플레이 회귀 수정

- 개발 Scene 생성기의 단색 사각형 표시 방식을 `Sliced`에서
  `Simple + Transform scale`로 바꾸면서 `BoxCollider2D`까지 확대되어 열린
  방 통로를 막는 문제가 발생했다.
- Collider의 로컬 크기를 Sprite 원본 크기에 맞춰 렌더 결과와 동일한
  월드 크기를 유지하도록 수정했다.
- 투명 테두리가 있는 Unity 기본 UI 배경 대신 완전 불투명한
  `dev_solid_rect` Sprite를 사용해 바닥·벽 가장자리 표시를 복구했다.
- EditMode에서 벽 렌더·Collider 크기를, PlayMode에서 Room1→Room2 열린
  통로에 비트리거 Collider가 없음을 회귀 테스트로 고정했다.

## 4. 수동 확인 절차

1. Unity에서 위 세 생성 메뉴를 순서대로 실행한다.
2. `Dev_ActionEnemy` 또는 `Dev_Integration`을 Play한다.
3. 플레이어의 `EquippedWeaponId`가 `weapon.pistol`인지 확인한다.
4. 카드 모드에 진입해 영구 슬롯 대신 권총 카드 4장이 세션 전체에
   존재하며 슬롯 카드는 0장인지 확인한다.
5. 테스트 또는 Inspector 연결을 통해 장착 ID를 소총·화염방사기로 바꾸고
   새 카드 세션에서 각각 소총 카드 4장, 화염방사기 카드 4장으로
   치환되는지 확인한다.
6. 카드 사용 전후 액션 무기 탄약 상태가 변하지 않고 에너지만 감소하는지
   확인한다.

수동 PlayMode 조작 검증은 이번 Codex 실행에서 별도로 수행하지 않았다.
실제 씬 로드와 입력 경로는 PlayMode 자동 테스트로 검증했다.

## 5. 액션 담당자 인계

민정기가 후속 액션 구현에서 사용할 연결점은 다음과 같다.

- 장착 조회·변경: `WeaponInventory.EquippedWeaponId`,
  `TryRegister`, `TryEquip`, `CreateSnapshot`
- 표준 ID: `StandardWeaponIds`
- 액션 전투의 권위 인스턴스: `ActionBattleController.WeaponInventory`
- 공유 피해 진입점: `ActionBattleController.DamageResolver`
- 공격 시도·결과 이벤트: `DamageResolver.AttackResolved`
- 화상 액션 진행: 현재 공유 화상 runtime의 3초 단위 tick

이번 브랜치에 포함하지 않은 액션 담당 후속 범위:

- 권총 5, 소총 8, 화염방사기 즉시 피해 3과 화상 4를 사용하는 실제 액션
  공격 구현
- 세 무기의 `WeaponData`, 투사체·연사·분사 동작
- 무기 획득·선택 UI와 `EquippedWeaponId` 연결
- 실제 무기별 Sprite, 사운드, VFX

후속 구현은 별도 작업 `ACT-003C`, `ACT-003D`로 진행하며 카드 수치
4/7/2와 액션 수치 5/8/3을 혼동하지 않는다.

## 6. 남은 위험과 TODO

- 현재 권총 외 실제 액션 무기 콘텐츠가 없어 정상 게임 흐름에서 소총과
  화염방사기를 장착하는 UI는 아직 없다.
- 카드 모드 데모 UI와 무기별 카드 일러스트 연결은 후속 `CARD-DEMO-*`
  범위다.
- 수동 PlayMode로 세 무기 장착 전환을 확인하려면 액션 선택 UI 또는
  개발용 장착 전환 도구가 추가로 필요하다.

## 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 1.0.0 | 2026-07-27 23:28 KST | 이서영 | `WEAPON-CARD-001`~`004` 구현·검증 결과와 액션 담당 인계 작성 |
| 1.0.1 | 2026-07-27 23:45 KST | 이서영 | 개발 Scene 벽 Collider 과대 확대와 바닥·벽 투명 가장자리 회귀 수정 및 553/553·83/83 검증 반영 |
| 1.0.2 | 2026-07-28 01:25 KST | 이서영 | 날짜별 폴더 이동과 후속 카드 모드 세션 데모 지원 문서 링크를 반영 |
| 1.0.3 | 2026-07-28 01:35 KST | 이서영 | 문서 작성 담당자와 필수 공유 대상을 구분하도록 문서 정보를 정리 |
