# CONTENT_DATA — 콘텐츠 수치 및 데이터 명세

> 카드, 총기, 적, 보스, 탄막, 상태 이상, 보상의 **실제 수치와 데이터 값**을 정의하는 단일 기준점이다.
> 규칙(계산 방식·전환 조건)은 `COMBAT_RULES.md`, 구현 구조는 `TECH_ARCHITECTURE.md`를 따른다.

## 0. 문서 정보


| 항목     | 내용                                                          |
| ------ | ----------------------------------------------------------- |
| 문서 상태  | 초안 (갱신)                                                     |
| 버전     | 0.6.1                                                       |
| 최종 수정일 | 2026-07-31 20:07 KST                                       |
| 관련 문서  | `GAME_DESIGN.md`, `COMBAT_RULES.md`, `TECH_ARCHITECTURE.md`, `MVP_CARD_SPECIFICATION.md`, `CARD_MODE_DEMO_UI_FLOW_SPEC.md` |
| 담당자    | 이서영                                                    |
| 필수 공유 대상 | 민정기 (액션 무기·탄막 데이터 계약) |




### 데이터 상태 표기

- **확정**: 구현 기준으로 사용한다.
- **임시 확정**: MVP 구현 기준으로 사용하되 플레이 테스트 후 변경할 수 있다.
- **결정 필요**: 구현 전 반드시 결정한다.
- **TODO**: 값 자체가 아직 비어 있다.

---



## 1. 문서 목적

이 문서는 다음 항목의 실제 데이터 값을 관리한다.

- 카드별 비용·효과·수치
- 총기별 발사·피해·탄약 수치
- 적·보스의 체력·행동 패턴·탄막
- 상태 이상별 지속·배율 수치
- 보상 테이블과 확률
- MVP에 포함할 콘텐츠 목록과 개수

수치가 바뀌면 이 문서를 먼저 갱신하고, ScriptableObject 값을 맞춘다.

---



## 2. 공통 데이터 스키마

각 콘텐츠는 아래 ScriptableObject로 정의한다. (필드 상세는 `TECH_ARCHITECTURE.md` 9절 기준)


| ScriptableObject    | 정의 대상       | 담당 폴더                               |
| ------------------- | ----------- | ----------------------------------- |
| `CardData`          | 카드 1장       | `ScriptableObjects/Cards/`          |
| `CardEffectData`    | 카드 효과 단위    | `ScriptableObjects/Cards/`          |
| `WeaponData`        | 총기 3종       | `ScriptableObjects/Weapons/`        |
| `EnemyData`         | 적 1종        | `ScriptableObjects/Enemies/`        |
| `EnemyActionData`   | 적 행동(의도+탄막) | `ScriptableObjects/EnemyActions/`   |
| `BulletPatternData` | 탄막 패턴       | `ScriptableObjects/BulletPatterns/` |
| `StatusEffectData`  | 상태 이상 2종    | `ScriptableObjects/StatusEffects/`  |
| `RewardTableData`   | 보상 확률 테이블   | `ScriptableObjects/Rewards/`        |


> **명명 규칙(중요):** 필드명은 `TECH_ARCHITECTURE.md` 9절을 단일 기준(SSOT)으로 하며 **PascalCase**를 사용한다(C# `public` 필드 관례). 식별자는 타입 접두사 없이 `Id`로 통일한다.
> `BulletPatternData`·`RewardTableData`는 TECH 9절에 필드 정의가 없어 **이 문서가 원본**이다.

---



## 3. 카드 데이터



### 3.1 카드 공통 필드 (`CardData`)


| 필드            | 타입 예시  | 설명                  |
| ------------- | ------ | ------------------- |
| `Id`          | ID     | 카드 식별자              |
| `DisplayName` | string | 표시 이름               |
| `Description` | string | 기존 직렬화 호환·개발 확인용 텍스트. 플레이어용 효과 설명의 기준은 아님 |
| `Cost`        | `int`  | 사용 비용 (0~3)         |
| `CardType`    | enum   | 공격 / 방어 / 유틸 / 디버프  |
| `TargetType`  | enum   | 단일 대상 / 자신 / 전체     |
| `Effects`     | 목록     | `CardEffectData` 참조 |
| `Rarity`      | enum   | 일반 / 희귀 (MVP는 일반만)  |
| `Tags`        | 목록     | 분류 태그               |
| `Artwork`     | 참조     | 카드 아트. 데모 카드에서는 필수이며 누락 시 명시적 대체 이미지와 검증 오류 제공 |


> `ModifyActionMode` enum 값은 남아 있지만 현재 Resolver와 구체적 데이터 계약이 없으므로 데모 카드에서 미지원이다. 플레이 가능한 카드에 포함되면 콘텐츠 검증 실패로 처리하며, 의미를 추측해 설명이나 동작을 만들지 않는다.

플레이어용 카드 효과 설명은 `CardData.Description`을 직접 표시하지 않고 `Effects` 순서대로 `CardEffectData`를 해석해 전체 자동 생성한다.

| 효과 타입 | 한글 자동 생성 기본 형식 |
|---|---|
| `Damage` | `적에게 N 피해를 줍니다.` |
| `GainBlock` | `방어도를 N 얻습니다.` |
| `Draw` | `카드를 N장 뽑습니다.` |
| `ApplyStatus` | 지속 시간만 있으면 `적에게 효과명{효과 Sprite}를 N턴 동안 적용합니다.`, 강도와 지속 시간이 있으면 `적에게 효과명{효과 Sprite} S를 N턴 동안 적용합니다.` |

- 대상 표현은 실제 `TargetRule`에 맞춰 생성한다.
- 여러 효과는 `Effects` 순서를 유지해 효과당 한 문장을 생성한다.
- `ApplyStatus`의 표시 턴은 Resolver와 공유하는 `ceil(Duration)` 정규화 결과다.
- 강도를 가진 상태 효과의 `S`는 런타임에 실제 적용할 정규화된 효과 강도다. 화염 방사의 화상 문장은 `적에게 화상{화상 Sprite} 1을 적용합니다.`로 생성한다.
- 상태 효과 이름과 inline Sprite는 `StatusEffectId`로 조회한 `StatusEffectData` 또는 동등한 Presentation Catalog의 표시 데이터를 사용한다.
- 지원하지 않는 타입·대상 또는 상태 매핑 누락은 콘텐츠 검증 실패다.



### 3.2 MVP 논리 카드 14종과 공통 시작 덱 8장


영구 덱에는 공용 기본 공격 슬롯 3장을 저장하고 카드 모드 세션 생성 시
장착 무기 snapshot에 대응하는 구체 카드로 치환한다.

| Id | 이름 | 비용 | 종류 | 효과 (카드 모드) | 영구 시작 덱 수량 | 보상 | 상태 |
|---|---|---:|---|---|---:|---|---|
| `card.slot.basic_attack` | 기본 공격 슬롯 | 사용 불가 | 슬롯 | 세션 생성 전 무기별 카드로 치환 | 3 | 제외 | 확정 |
| `card.basic_defense` | 기본 방어 | 1 | 방어 | 공유 Block 5 획득, 부분 진행 초기화, 수명 `max(현재, 1)` | 3 | 포함 | 확정 |
| `card.extra_draw` | 추가 드로우 | 1 | 유틸 | 카드 2장 드로우 | 1 | 포함 | 확정 |
| `card.slow` | 할로포인트 탄 | 1 | 공격·디버프 | 공격 피해 3 후 생존 대상에게 둔화 1 적용 | 1 | 포함 | 구현 |

| 무기 ID | 세션 전용 카드 ID | 한글명 | 비용 | 효과 | 영구 덱·보상 |
|---|---|---|---:|---|---|
| `weapon.pistol` | `card.basic_attack.pistol` | 권총 사격 | 1 | 단일 피해 4 | 포함하지 않음 |
| `weapon.rifle` | `card.basic_attack.rifle` | 소총 사격 | 1 | 단일 피해 7 | 포함하지 않음 |
| `weapon.flamethrower` | `card.basic_attack.flamethrower` | 화염 방사 | 1 | 즉시 피해 2 후 생존 대상에게 화상 1 적용 | 포함하지 않음 |

레거시 `card.basic_attack`은 활성 시작 덱, 보상과 Scene 생성 경로에서
사용하지 않는다. 기본 공격 슬롯은 시작 덱의 3장으로만 제한하며 이번
범위에서 추가 획득할 수 없다.

기본 공격의 무기별 세션 정의를 하나의 논리 카드로 계산하면 MVP 카드는
14종이다. 아래 카드는 확정 콘텐츠 ID로 구현되었으며 이번 범위에서는
보상 풀에 편입하지 않는다. 비용과 핵심 콘텐츠 수치는 이 문서가 중앙
기준이며, 효과 순서·사용 조건·경계값은
`MVP_CARD_SPECIFICATION.md`를 따른다.

| 명세 ID | 카드 | 비용 | 계열 | 핵심 콘텐츠 수치 | 콘텐츠 ID | 보상 풀 |
|---|---|---:|---|---|---|---|
| `CARD-SPEC-005` | 저격 | 2 | 공통/지원 | 공격 피해 11 | `card.snipe` | 제외 |
| `CARD-SPEC-006` | 화염 방패 | 1 | 공통/지원 | Block 4, 반응 화상 2 | `card.flame_shield` | 제외 |
| `CARD-SPEC-007` | 방패 밀치기 | 1 | 방어도 | 피해 `2 + floor(Block × 0.75)` | `card.shield_bash` | 제외 |
| `CARD-SPEC-008` | 방패 던지기 | 2 | 방어도 | 피해 `floor(Block × 1.5)`, Block 전량 소비 | `card.shield_throw` | 제외 |
| `CARD-SPEC-009` | 티타늄 방패 | 2 | 방어도 | Block 12 | `card.titanium_shield` | 제외 |
| `CARD-SPEC-010` | 방탄판 강화 | 1 | 방어도 | Block 5, 수명 +1, 최대 2단위 | `card.ballistic_plate_upgrade` | 제외 |
| `CARD-SPEC-011` | 소이탄 | 2 | 화상 | 공격 피해 5, 화상 2 | `card.incendiary_round` | 제외 |
| `CARD-SPEC-012` | 연료 투입 | 1 | 화상 | 화상 1, 조건부 드로우 1 | `card.fuel_injection` | 제외 |
| `CARD-SPEC-013` | 점화 | 1 | 화상 | 공격 피해 2, 조건부 화상 즉시 발동 1회 | `card.ignite` | 제외 |
| `CARD-SPEC-014` | 소각 | 2 | 화상 | 소비 화상 스택당 공격 피해 5 | `card.incinerate` | 제외 |


> `방어도(Block)`와 `보호막`은 별도 효과가 아니다. 두 모드 모두
> `PlayerState.Block`을 공유하며, 카드 모드에서는 방어도, 액션 모드에서는
> 보호막으로 표현한다. 별도 `StatusEffectData`를 생성하지 않는다.



### 3.3 카드 효과 (`CardEffectData`)


| 필드                 | 설명                                                         |
| ------------------ | ---------------------------------------------------------- |
| `EffectType`       | Damage / GainBlock / Draw / ApplyStatus와 승인된 Block·화상 연산 |
| `BaseValue`        | 기본 수치                                                      |
| `Duration`         | 지속(턴/초)                                                    |
| `StackCount`       | 화상 적용·반응 중첩 수                                         |
| `Multiplier`       | Block·화상 기반 피해 공식 배율                                  |
| `Limit`            | Block 수명 연장 상한                                             |
| `StatusEffectId`   | 부여할 상태 이상 ID. 런타임과 표시 Catalog의 연결 키 |
| `TargetRule`       | 적용 대상 규칙                                                   |

현재 Resolver는 `Damage`, `GainBlock`, `Draw`, `ApplyStatus`,
`DamageFromBlock`, `ConsumeBlock`, `ExtendBlockLifetime`,
`ArmAttackReaction`, `DrawIfStatusPresentAtStart`, `TriggerStatus`,
`ConsumeStatusForDamage`를 지원한다. `ModifyActionMode`는 미지원이다.

복합 카드는 모든 효과를 선검증하고 목록 순서대로 실행한다. 화염 방사는
피해 2를 먼저 적용하고 대상이 생존하면 `status.burn`을 적용한다. 피해로
사망하면 화상은 적용하지 않으며 에너지와 카드 이동은 성공 시 한 번만
정산한다.


---



## 4. 총기 데이터



### 4.1 총기 공통 필드 (`WeaponData`)


| 필드                 | 타입 예시   | 설명              |
| ------------------ | ------- | --------------- |
| `Id`               | ID      | 총기 식별자          |
| `DisplayName`      | string  | 표시 이름           |
| `Damage`           | `int`   | 1발 피해           |
| `FireRate`         | `float` | 초당 발사 수         |
| `ProjectileSpeed`  | `float` | 탄속              |
| `Spread`           | `float` | 확산 각도           |
| `ProjectilePrefab` | 참조      | 발사 탄환 프리팹       |
| `StatusEffect`     | 참조      | 부여 상태 이상 (해당 시) |
| `ActionTags`       | 목록      | 액션 연동 태그        |


> **확정 계약:** 액션 무기는 유한 예비 탄약, 탄창과 재장전을 사용한다.
> 이번 브랜치는 이 동작이나 `WeaponData` 3종을 구현하지 않는다.
> `AmmoModel`을 둘지, `MagazineSize`·`ReloadTime`을 어느 데이터에 둘지와
> 같은 직렬화 필드 배치는 액션 담당 후속 구현에서 TECH 9.5와 함께 확정한다.



### 4.2 표준 총기 식별자


| Id | 이름 | 액션 모드 확정 수치 | WeaponData 상태 |
|---|---|---|---|
| `weapon.pistol` | 권총 | 직접 피해 5 | `Weapon_Basic.asset` (연사 3, 탄창 12, 재장전 1.2초) |
| `weapon.rifle` | 소총 | 직접 피해 8 | `Weapon_Rifle.asset` (연사 6, 탄창 30, 재장전 1.8초 — 피해 외 임시 확정) |
| `weapon.flamethrower` | 화염방사기 | 즉시 피해 3, 화상 부여 스택은 후속 결정 | `Weapon_Flamethrower.asset` (연사 10, 탄창 60, 재장전 2초 — 피해 외 임시 확정, 화상 부여는 후속) |

런 초기 장착 ID는 `weapon.pistol`이며, 소총·화염방사기는 보상(9.1/9.2)으로
획득한다. 획득 시 즉시 장착되고 탄창은 가득 찬 상태로 시작한다. 액션 공격
수치 5/8/3과 카드 세션 공격 수치 4/7/2는 별도 콘텐츠 값이며 서로 자동
동기화하지 않는다. 화염방사기 분사는 투사체 플립북 연출(불꽃 프레임 4장,
표현 전용)로 구현되었고, 명중 시 화상 부여는 후속 작업이다.


---



## 5. 적 데이터



### 5.1 적 공통 필드 (`EnemyData`)


| 필드            | 타입 예시  | 설명                   |
| ------------- | ------ | -------------------- |
| `Id`          | ID     | 적 식별자                |
| `DisplayName` | string | 표시 이름                |
| `MaxHealth`   | `int`  | 최대 체력                |
| `ActionList`  | 목록     | `EnemyActionData` 참조 |
| `RewardTier`  | enum   | 보상 등급                |
| `ViewPrefab`  | 참조     | 표시 프리팹               |


> **TECH 미정의 필드 제안:** 액션 모드 이동을 위한 `MoveSpeed`, 행동 선택 방식을 위한 `ActionSelection`(순환/랜덤)이 필요하다. 사용 확정 시 `TECH_ARCHITECTURE.md` 9.3에 추가한다.



### 5.2 MVP 일반 적 (2종)


| Id  | 이름    | 최대 체력 | 행동 패턴 수 | 상태    |
| --- | ----- | ----- | ------- | ----- |
| 1   | 일반 적1 | 30    | 3       | 임시 확정 |
| 2   | 일반 적2 | 50    | 3       | 임시 확정 |




### 5.3 적 행동 (`EnemyActionData`)

필드는 `TECH_ARCHITECTURE.md` 9.4를 기준으로 한다.


| 필드                  | 설명             |
| ------------------- | -------------- |
| `Id`                | 행동 식별자         |
| `IntentType`        | 공격 / 방어 / 상태부여 |
| `DamagePerHit`      | 1회 피해          |
| `HitCount`          | 타격 횟수          |
| `BlockAmount`       | 방어 행동의 Block 획득량 |
| `StatusEffects`     | 부여 상태 이상       |
| `BulletPatternData` | 액션 모드 탄막 패턴 참조 |
| `SelectionWeight`   | 행동 선택 가중치      |

카드 모드 의도 표시에 필요한 데이터는 다음을 제공해야 한다.

- 공격: 칼 Sprite와 `DamagePerHit`, `HitCount`
- 방어: 방패 Sprite와 `BlockAmount`
- 상태 부여: 대응 상태 Sprite와 표시 가능한 지속 단위 또는 중첩 수
- tooltip 범주: 공격, 방어, 해로운 효과, 이로운 효과

의도 Sprite를 `EnemyActionData`가 직접 참조할지 공용 Presentation Catalog가 `IntentType`을 매핑할지는 구현 전에 하나로 확정한다. 어느 방식을 선택하더라도 플레이어용 tooltip에는 정확한 행동명이나 추가 수치를 저장하지 않는다.


> 필드명과 소유권은 `TECH_ARCHITECTURE.md` 9.4의 PascalCase 계약을 따른다. 의도 Sprite의 직접 소유 여부만 아래 Presentation 매핑 결정으로 남긴다.


| Id  | 소속 적 | 행동 이름 | 피해 × 횟수 | 상태부여 | 탄막 패턴ID | 상태    |
| --- | ---- | ----- | ------- | ---- | ------- | ----- |
| 1   | 일반   | 일반 공격 | 3*1     |      | 1       | 임시 확정 |


> 하나의 `EnemyActionData`가 **카드 의도**와 **액션 탄막**을 동시에 정의한다. (카드 표현: 이서영 / 탄막 구현: 민정기)

---



## 6. 보스 데이터



### 6.1 보스 기본

보스도 `EnemyData`로 정의하며 아래 값을 사용한다.


| 항목    | 값   | 상태    |
| ----- | --- | ----- |
| `Id`  | 1   | 임시 확정 |
| 최대 체력 | 150 | 임시 확정 |
| 페이즈 수 | 2   | 결정 필요 |
| 패턴 수  | 2~3 | 임시 확정 |


> 보스 페이즈 전환은 `DEVELOPMENT_PLAN.md` 기준 "시간 남으면 구현"이나, `COMBAT_RULES.md` 승리 조건은 최종 페이즈를 전제한다. **MVP 페이즈 유무를 먼저 확정할 것.**



### 6.2 보스 패턴 (추가 예정)


| Id  | 이름      | 피해 × 횟수 | 탄막 패턴ID | 페이즈 | 상태    |
| --- | ------- | ------- | ------- | --- | ----- |
| 1   | 보스 기본공격 | 3*2     | 1       | 1   | 임시 확정 |


---



## 7. 탄막 패턴 데이터 (`BulletPatternData`)

> **MVP 단계에서는 상세 정의를 보류한다.** 탄막은 값보다 손맛(속도·간격·회피 가능성)이 중요해 엔진에서 직접 조정하는 편이 낫고, TECH 9절에도 필드 정의가 없다. `EnemyActionData`가 참조하는 **이름만 유지**하고, 실제 필드와 수치는 액션 모드에서 첫 패턴을 만들 때 이 절을 채운다.

- 담당: 민정기 (액션 탄막 구현)
- 참조: `EnemyActionData.BulletPatternData`, `WeaponData.ProjectilePrefab`
- MVP 목표: 일반 탄막 2~3종 (수치는 구현 시 확정)

---



## 8. 상태 이상 데이터 (`StatusEffectData`)

규칙(중첩·전환 시 유지·턴↔초 변환)은 `COMBAT_RULES.md` 13절 기준. 여기서는 **필드와 수치만** 정의한다.

### 8.1 상태 이상 공통 필드


| 필드                   | 설명                   |
| -------------------- | -------------------- |
| `Id`                 | 상태 이상 식별자            |
| `DisplayName`        | 표시 이름                |
| `Description`        | tooltip용 한글 상세 설명 |
| `Polarity`           | Buff / Debuff |
| `DurationType`       | 지속 방식 (턴 / 초 / 피격횟수) |
| `BaseDuration`       | 기본 지속값               |
| `StackRule`          | 중첩 규칙                |
| `CardModeBehavior`   | 카드 모드 동작             |
| `ActionModeBehavior` | 액션 모드 동작             |
| `Icon`               | 체력바 아래 HUD용 Sprite |
| `InlineSpriteName`   | 카드 설명 inline Sprite 식별자 |
| `DisplayPriority`    | 같은 Buff/Debuff 그룹 내부 정렬 우선순위 |
| `CounterDisplayMode` | 강도, 지속 시간 또는 두 값의 표시 방식 |


> MVP 상태 이상은 **둔화와 화상** 2종으로 확정한다. 둔화가 적용된 적은 카드
> 모드에서 자신이 가하는 피해가 25% 감소하고, 액션 모드에서는 자신이
> 발사하는 탄환의 속도와 피해가 각각 25% 감소한다. 둔화 1은 카드 모드
> 적 행동 1회 또는 액션 모드 3초다. 재적용 시 지속시간을 합산하고 부분
> 진행도를 보존하며 상한은 없다. 감소 배율은 중첩하지 않는다.

표시 카운터 규칙:

- 지속 시간만 있으면 `{Sprite} × N턴`
- 강도만 있으면 `{Sprite} {작은 강도 숫자}`
- 둘 다 있으면 `{Sprite} {작은 강도 숫자} × N턴`
- 현재 `status.slow`의 `StackCount`는 강도가 아니라 남은 지속 단위다.

버프를 먼저, 디버프를 다음에 표시하며 각 그룹은 `DisplayPriority` 내림차순이다. 새 적용과 재적용의 표시 변화량 popup 데이터는 정의하지 않는다.



### 8.2 상태 이상 수치


| Id | 이름 | 카드 모드 값 | 액션 모드 값 | 중첩 방식 | MVP 여부 |
|---|---|---|---|---|---|
| `status.slow` | 둔화 | 가하는 피해 ×0.75, 둔화 1당 적 행동 1회 | 발사 시 탄환 속도·피해 ×0.75, 둔화 1당 3초 | 지속시간 합산·부분 진행 보존·상한 없음, 배율 비중첩 | 필수 |
| `status.burn` | 화상 | 적 행동 종료마다 `중첩 × 2` 피해 후 중첩 1 감소 | 3초마다 `중첩 × 2` 피해 후 중첩 1 감소 | 적용량 합산, 최대 5, 부분 진행 보존 | 필수 |


화상 피해는 `DamageCause.Status`, `DamageBlockPolicy.RespectBlock`을
사용한다. Block을 먼저 소모하고 가시 같은 `Attack` 반응 효과를 발동하지
않는다. 모드 전환과 Pause 중에는 진행하지 않는다.

> MVP 상태 이상은 둔화와 화상 2종이다. 보호막은 상태 이상이 아니라 공유
> `Block`의 액션 모드 표현이다.

---



## 9. 보상 테이블 (`RewardTableData`)

> TECH 9절에 필드 정의가 없어 **이 문서가 원본**이다.



### 9.1 일반 전투 보상


| 항목          | 값              | 상태    |
| ----------- | -------------- | ----- |
| 후보 개수       | 3              | 확정    |
| 카드 확률       | 95%            | 임시 확정 |
| 총기 확률       | 5%             | 임시 확정 |
| 확률 적용 단위    | 슬롯별 (후보 3칸 각각) | 임시 확정 |
| 보상 내 중복 허용  | 불가능            | 확정    |
| 소지 총기 재등장   | 불가능 — 이미 획득한 총기는 풀에서 제외 | 확정 |
| 건너뛰기 허용     | 가능             | 확정    |
| 지급 방식       | 클리어된 방 중앙에 보상 상자 등장 → 접촉 시 선택 패널 | 확정 |

`card.slot.basic_attack`, 레거시 `card.basic_attack`과 세 무기별 세션 전용
기본 공격 카드는 일반·보스 카드 보상 풀에서 제외한다.


> 확률 적용 단위는 `DEVELOPMENT_PLAN.md` 20절이 "슬롯별"로 정의 → `COMBAT_RULES.md` 14.4의 TODO를 이 값으로 맞출 것.



### 9.2 보스 보상


| 항목          | 값                          | 상태    |
| ----------- | -------------------------- | ----- |
| 후보 개수       | 5                          | 확정    |
| 총기 확정 슬롯    | 1 (위치는 5칸 중 무작위)           | 확정    |
| 나머지 4칸      | 슬롯별 카드 95% / 총기 5% (9.1 동일) | 확정    |
| 총기 풀        | 소총 · 화염방사기 (구현된 총기만)       | 임시 확정 |
| 총기 세트 내 중복  | 불가능 (카드와 동일 규칙)            | 확정    |
| 소지 총기 재획득   | 불가능 — 이미 획득한 총기는 풀에서 제외 (전부 보유 시 확정 슬롯도 해제·빈칸 강등) | 확정 |
| 건너뛰기 허용     | 가능                         | 확정    |

일반 전투(9.1)의 총기 5% 슬롯도 같은 총기 풀에서 지급한다 (확정 슬롯 0).
보상은 방 클리어 즉시 열리지 않는다 — 클리어된 방 중앙에 보상 상자(`RewardChest`)가
등장하고, 플레이어가 상자에 접촉해야 선택 패널이 열린다 (마지막 적 처치 직후
사격 클릭이 보상 오선택으로 이어지는 것을 방지).
총기 풀이 세트 안에서 소진되면 남는 총기 슬롯은 빈칸(???)으로 유지된다.
데이터: `RewardTable_Boss.asset` (`SlotCount 5`, `GuaranteedGunSlots 1`,
`GunPool = [Weapon_Rifle, Weapon_Flamethrower]`).


---



## 10. MVP 콘텐츠 수량 요약


| 콘텐츠   | MVP 목표     | 상태    |
| ----- | ---------- | ----- |
| 카드    | 논리 카드 14종, 공통 시작 덱 8장, 기본 공격 세션 정의 3종 | 명세 확정·일부 ID 후속 |
| 총기    | 표준 ID 3종, 실제 WeaponData는 후속 | 확정/후속 |
| 일반 적  | 2종         | 확정    |
| 보스    | 1종         | 확정    |
| 탄막 패턴 | 2~3종       | 임시 확정 |
| 보스 패턴 | 2~3종       | 임시 확정 |
| 상태 이상 | 2종 (둔화·화상) | 확정 |
| 상호작용  | 1~2개       | 임시 확정 |


---



## 11. 초기 밸런스 참조

플레이어·전환 관련 밸런스 값은 `COMBAT_RULES.md` 16절이 원본이다. 콘텐츠 수치는 그 값을 기준으로 조정한다.


| 참조 항목      | 값    | 원본                   |
| ---------- | ---- | -------------------- |
| 플레이어 최대 체력 | 100  | `COMBAT_RULES.md` 16 |
| 기본 에너지     | 3    | `COMBAT_RULES.md` 16 |
| 기본 드로우     | 5    | `COMBAT_RULES.md` 16 |
| 카드→액션 비용   | 3    | `COMBAT_RULES.md` 16 |
| 최대 동시 탄환   | 100개 | `COMBAT_RULES.md` 16 |


---



## 12. 미결정 항목 (구현 전 확정 필요)

- [ ] 의도 Sprite 소유 위치를 `EnemyActionData` 직접 참조 또는 공용 Presentation Catalog 중 하나로 확정
- [ ] 확정된 유한 예비 탄약·탄창·재장전 계약을 표현할 `WeaponData` 필드 배치
- [ ] `EnemyData` `MoveSpeed`·`ActionSelection` 필드 추가 여부
- [ ] 보스 페이즈 유무 및 페이즈 수
- [ ] 일반 적 2종의 행동 패턴 수치
- [ ] 탄막 패턴 2~3종의 탄환 수·속도·피해
- [ ] 보스 체력·패턴 수치
- [ ] 보스 보상 구성
- [ ] 액션 모드 화염방사기의 화상 부여 스택
- [ ] 카드 구현 이후 비교 플레이용 방어도·화상 덱 구성과 밸런스 기준

---



## 13. 변경 이력


| 버전    | 날짜         | 변경 내용                                              | 작성자 |
| ----- | ---------- | -------------------------------------------------- | --- |
| 0.1.0 | 2026-07-22 | 초기 뼈대 작성                                           | 민정기 |
| 0.1.1 | 2026-07-22 | 필드명을 `TECH_ARCHITECTURE.md` 9절 기준(PascalCase)으로 정합 | 민정기 |
| 0.2.0 | 2026-07-24 | MVP 카드 4종·12장 덱, 둔화 1종, 방어도와 보호막의 동일 Block 계약 확정 | 이서영 |
| 0.3.0 | 2026-07-27 | 카드 설명 자동 생성, 의도 표시 데이터, 상태 효과 Presentation 필드와 `ModifyActionMode` 미지원 정책 추가 | 이서영 |
| 0.4.0 | 2026-07-27 20:15 KST | 장착 무기 기반 기본 공격 슬롯·세션 카드 4/7/2, 후속 액션 공격 5/8/3, 보상 제외, 표준 무기 ID와 화상 4·3단위 계약 추가 | 이서영 |
| 0.4.1 | 2026-07-28 01:35 KST | 문서 작성 담당자와 액션 데이터 필수 공유 대상을 분리 | 이서영 |
| 0.5.0 | 2026-07-31 14:50 KST | MVP 논리 카드 14종과 공통 시작 덱 8장, 화상 중첩·둔화 누적 규칙 및 미결정 콘텐츠 ID를 카드 상세 명세와 동기화 | 이서영 |
| 0.6.0 | 2026-07-31 17:38 KST | 확정 카드 ID, 생성된 콘텐츠, 신규 효과 데이터 필드와 보상 풀 제외 상태 반영 | 이서영 |
| 0.5.1 | 2026-07-31 15:17 KST | 신규 카드 비용과 핵심 수치를 중앙 콘텐츠 기준에 추가하고 카드 상세 명세와의 권위 순환 제거 | 이서영 |
| 0.5.2 | 2026-07-31 15:23 KST | 기본 방어의 Block 획득이 기존의 더 긴 수명을 단축하지 않는 콘텐츠 계약 반영 | 이서영 |
| 0.6.1 | 2026-07-31 20:07 KST | 확정 완료된 신규 카드 ID·보상 풀 제외 항목을 미결정 목록에서 제거 | 이서영 |

