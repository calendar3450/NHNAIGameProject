# CONTENT_DATA — 콘텐츠 수치 및 데이터 명세

> 카드, 총기, 적, 보스, 탄막, 상태 이상, 보상의 **실제 수치와 데이터 값**을 정의하는 단일 기준점이다.
> 규칙(계산 방식·전환 조건)은 `COMBAT_RULES.md`, 구현 구조는 `TECH_ARCHITECTURE.md`를 따른다.

## 0. 문서 정보


| 항목     | 내용                                                          |
| ------ | ----------------------------------------------------------- |
| 문서 상태  | 초안 (뼈대)                                                     |
| 버전     | 0.1.0                                                       |
| 최종 수정일 | 2026-07-22                                                  |
| 관련 문서  | `GAME_DESIGN.md`, `COMBAT_RULES.md`, `TECH_ARCHITECTURE.md` |
| 담당자    | 민정기, 이서영                                                    |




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
| `WeaponData`        | 총기 1종       | `ScriptableObjects/Weapons/`        |
| `EnemyData`         | 적 1종        | `ScriptableObjects/Enemies/`        |
| `EnemyActionData`   | 적 행동(의도+탄막) | `ScriptableObjects/EnemyActions/`   |
| `BulletPatternData` | 탄막 패턴       | `ScriptableObjects/BulletPatterns/` |
| `StatusEffectData`  | 상태 이상 1종    | `ScriptableObjects/StatusEffects/`  |
| `RewardTableData`   | 보상 확률 테이블   | `ScriptableObjects/Rewards/`        |


---



## 3. 카드 데이터



### 3.1 카드 공통 필드


| 필드            | 타입 예시  | 설명                   |
| ------------- | ------ | -------------------- |
| `cardId`      | ID     | 카드 식별자               |
| `displayName` | string | 표시 이름                |
| `cost`        | `int`  | 사용 비용 (0~3)          |
| `cardType`    | enum   | 공격 / 방어 / 유틸 / 디버프   |
| `effectList`  | 목록     | `CardEffectData` 참조  |
| `targetType`  | enum   | 단일 대상 / 자신 / 전체      |
| `actionLink`  | ID     | 액션 모드 연동 효과 (없으면 비움) |
| `rarity`      | enum   | 일반 / 희귀 (MVP는 일반만)   |




### 3.2 MVP 카드 목록 (최소 5장)


| cardId | 이름     | 비용  | 종류  | 효과 (카드 모드)  | 액션 모드 연동      | 상태    |
| ------ | ------ | --- | --- | ----------- | ------------- | ----- |
| 1      | 기본 공격  | 1   | 공격  | 피해 5        | 없음            | 임시 확정 |
| 2      | 기본 방어  | 1   | 방어  | 방어도 5       | 보호막으로 유지 (3초) | 임시 확정 |
| 3      | 추가 드로우 | 1   | 유틸  | 카드 2장 드로우   | 없음            | 임시 확정 |
| 4      | 둔화     | 1   | 디버프 | 적 둔화 2턴     | 적 탄환 속도 감소    | 임시 확정 |
| 5      | 강화/버프  | 1   | 유틸  | 공격력 TODO 증가 | 탄막 피해 증가      | 임시 확정 |


> 참고: 방어 카드의 "보호막 유지 3초"는 `COMBAT_RULES.md` 11.1과 정합. 방어도 유지 시간은 아직 **결정 필요**.



### 3.3 카드 효과(`CardEffectData`) 항목


| 필드                | 설명                          |
| ----------------- | --------------------------- |
| `effectType`      | 피해 / 방어도 / 드로우 / 상태부여 / 에너지 |
| `magnitude`       | 수치                          |
| `hitCount`        | 다단히트 횟수                     |
| `statusEffectId`  | 부여할 상태 이상 (해당 시)            |
| `statusMagnitude` | 상태 이상 강도/지속                 |


---



## 4. 총기 데이터



### 4.1 총기 공통 필드


| 필드              | 타입 예시   | 설명                          |
| --------------- | ------- | --------------------------- |
| `weaponId`      | ID      | 총기 식별자                      |
| `displayName`   | string  | 표시 이름                       |
| `damagePerShot` | `int`   | 1발 피해                       |
| `fireRate`      | `float` | 초당 발사 수                     |
| `projectileId`  | ID      | 발사 탄환 (`BulletPatternData`) |
| `ammoModel`     | enum    | 무한 / 탄창+재장전 (결정 필요)         |
| `magazineSize`  | `int`   | 탄창 크기 (해당 시)                |
| `reloadTime`    | `float` | 재장전 시간 (해당 시)               |


> 탄약 모델(무한/탄창)은 `COMBAT_RULES.md` 7.3의 미결 항목이며 **결정 필요**.



### 4.2 MVP 총기 목록


| weaponId | 이름     | 1발 피해 | 연사   | 탄약 모델 | MVP 여부 |
| -------- | ------ | ----- | ---- | ----- | ------ |
| 1        | 기본 총기  | 5     | 3/s  | 기본    | 필수     |
| 2        | 추가 총기1 | TODO  | TODO | TODO  | 선택     |
| 3        | 추가 총기2 | TODO  | TODO | TODO  | 선택     |


---



## 5. 적 데이터



### 5.1 적 공통 필드


| 필드              | 타입 예시   | 설명                   |
| --------------- | ------- | -------------------- |
| `enemyId`       | ID      | 적 식별자                |
| `displayName`   | string  | 표시 이름                |
| `maxHp`         | `int`   | 최대 체력                |
| `actionList`    | 목록      | `EnemyActionData` 참조 |
| `actionPattern` | enum    | 행동 선택 방식 (순환 / 랜덤 등) |
| `moveSpeed`     | `float` | 액션 모드 이동 속도          |




### 5.2 MVP 일반 적 (2종)


| enemyId | 이름    | 최대 체력 | 행동 패턴 수 | 상태   |
| ------- | ----- | ----- | ------- | ---- |
| TODO    | 일반 적1 | TODO  | TODO    | TODO |
| TODO    | 일반 적2 | TODO  | TODO    | TODO |




### 5.3 적 행동(`EnemyActionData`)

필드 정의는 `COMBAT_RULES.md` 10절 기준.


| actionId | 소속 적 | 행동 이름 | 피해 × 횟수 | 방어도  | 상태부여 | 탄막 패턴ID | 상태   |
| -------- | ---- | ----- | ------- | ---- | ---- | ------- | ---- |
| TODO     | TODO | TODO  | TODO    | TODO | TODO | TODO    | TODO |


> 하나의 `EnemyActionData`가 **카드 의도**와 **액션 탄막**을 동시에 정의한다. (카드 표현: 민정기 / 탄막 구현: 이서영)

---



## 6. 보스 데이터



### 6.1 보스 기본


| 필드       | 값    | 상태    |
| -------- | ---- | ----- |
| `bossId` | TODO | TODO  |
| 최대 체력    | TODO | TODO  |
| 페이즈 수    | TODO | 결정 필요 |
| 패턴 수     | 2~3  | 임시 확정 |


> 보스 페이즈 전환은 `DEVELOPMENT_PLAN.md` 기준 "시간 남으면 구현"이나, `COMBAT_RULES.md` 승리 조건은 최종 페이즈를 전제한다. **MVP 페이즈 유무를 먼저 확정할 것.**



### 6.2 보스 패턴


| patternId | 이름   | 피해 × 횟수 | 탄막 패턴ID | 페이즈  | 상태   |
| --------- | ---- | ------- | ------- | ---- | ---- |
| TODO      | TODO | TODO    | TODO    | TODO | TODO |


---



## 7. 탄막 패턴 데이터 (`BulletPatternData`)


| 필드             | 설명      |
| -------------- | ------- |
| `patternId`    | 패턴 식별자  |
| `bulletCount`  | 발사 탄환 수 |
| `bulletSpeed`  | 탄환 속도   |
| `spreadAngle`  | 확산 각도   |
| `fireInterval` | 발사 간격   |
| `damagePerHit` | 피격당 피해  |




### MVP 탄막 목록 (2~3종)


| patternId | 이름   | 탄환 수 | 속도   | 피해   | 상태   |
| --------- | ---- | ---- | ---- | ---- | ---- |
| TODO      | TODO | TODO | TODO | TODO | TODO |


---



## 8. 상태 이상 데이터 (`StatusEffectData`)

규칙(중첩·전환 시 유지·턴↔초 변환)은 `COMBAT_RULES.md` 13절 기준. 여기서는 **수치만** 정의한다.


| statusId | 이름  | 카드 모드 값 | 액션 모드 값 | 중첩 방식 | MVP 여부 |
| -------- | --- | ------- | ------- | ----- | ------ |
| TODO     | 취약  | TODO    | TODO    | TODO  | 필수     |
| TODO     | 둔화  | TODO턴   | TODO초   | TODO  | 필수 후보  |
| TODO     | 화상  | TODO/턴  | TODO/초  | TODO  | 선택     |
| TODO     | 약화  | TODO턴   | TODO초   | TODO  | 선택     |
| TODO     | 보호막 | TODO    | 피해량 기준  | 합산    | 필수     |


> `GAME_DESIGN.md`·`DEVELOPMENT_PLAN.md`는 MVP 상태 이상 **1종**을 명시하나, `COMBAT_RULES.md`는 여러 종을 기술한다. **MVP 포함 종 수를 확정할 것.** (참고: `TEST_PLAN.md`는 MVP 상태 이상으로 "취약"을 상정)

---



## 9. 보상 테이블 (`RewardTableData`)



### 9.1 일반 전투 보상


| 항목       | 값              | 상태    |
| -------- | -------------- | ----- |
| 후보 개수    | 3              | 확정    |
| 카드 확률    | 75%            | 임시 확정 |
| 총기 확률    | 25%            | 임시 확정 |
| 확률 적용 단위 | 슬롯별 (후보 3칸 각각) | 임시 확정 |
| 중복 보상 허용 | 가능             | 확정    |
| 건너뛰기 허용  | 가능             | 확정    |


> 확률 적용 단위는 `DEVELOPMENT_PLAN.md` 20절이 "슬롯별"로 정의 → `COMBAT_RULES.md` 14.4의 TODO를 이 값으로 맞출 것.



### 9.2 보스 보상


| 항목    | 값     | 상태    |
| ----- | ----- | ----- |
| 등급    | 높은 등급 | 임시 확정 |
| 후보 개수 | TODO  | TODO  |
| 구성    | TODO  | TODO  |


---



## 10. MVP 콘텐츠 수량 요약


| 콘텐츠   | MVP 목표     | 상태    |
| ----- | ---------- | ----- |
| 카드    | 최소 5장      | 임시 확정 |
| 총기    | 기본 1 (+2)  | 임시 확정 |
| 일반 적  | 2종         | 확정    |
| 보스    | 1종         | 확정    |
| 탄막 패턴 | 2~3종       | 임시 확정 |
| 보스 패턴 | 2~3종       | 임시 확정 |
| 상태 이상 | 1종 (결정 필요) | 결정 필요 |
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

- [ ] MVP 상태 이상 종 수 확정 (1종 vs 다종)
- [ ] 보스 페이즈 유무 및 페이즈 수
- [ ] 총기 탄약 모델 (무한 / 탄창+재장전)
- [ ] 카드 5장의 구체 수치(비용·피해·방어도)
- [ ] 일반 적 2종의 체력·행동 패턴 수치
- [ ] 탄막 패턴 2~3종의 탄환 수·속도·피해
- [ ] 보스 체력·패턴 수치
- [ ] 보스 보상 구성

---



## 13. 변경 이력


| 버전    | 날짜         | 변경 내용    | 작성자 |
| ----- | ---------- | -------- | --- |
| 0.1.0 | 2026-07-22 | 초기 뼈대 작성 | 민정기 |


