# DEVELOPMENT_PLAN.md

## 0. 문서 정보

| 항목 | 내용 |
|---|---|
| 문서 상태 | 구현·검증 결과 반영 |
| 버전 | 1.6.3 |
| 최종 수정일 | 2026-08-08 14:14 KST |
| 관련 문서 | `GAME_DESIGN.md`, `TECH_ARCHITECTURE.md`, `GAME_STATE_FLOW.md`, `TEST_PLAN.md`, `CARD_MODE_DEMO_UI_FLOW_SPEC.md` |
| 담당자 | 이서영 |
| 필수 공유 대상 | 민정기 (액션 투사체, 일반 조우 배치·증원·꺾쇠 통합 및 회귀 검토) |

---

## 1. 문서 목적

이 문서는 2인 개발팀이 2026년 8월 10일까지 PC Web 데모를 완성하기 위한 구현 순서, 작업 단위, 역할 분담, 마일스톤, 완료 조건을 정의한다.

본 계획의 최우선 목표는 정식 로그라이크 전체를 구현하는 것이 아니라 다음 핵심 경험을 검증 가능한 형태로 완성하는 것이다.

```text
액션 모드 전투
→ 주변 적 선택
→ 카드 모드 진입
→ 카드 공격 및 턴 진행
→ 3턴 후 에너지 3을 소비해 액션 모드 복귀
→ 공유 체력 유지
→ 카드 대상 적 사망 시 남은 적이 있으면 액션 모드 복귀
→ 실제 생존 적과 미소환 예약이 모두 0
→ 보상 3개 중 1개 선택
```

---

## 2. 프로젝트 조건

| 항목 | 내용 |
|---|---|
| 개발 인원 | 2명 |
| 목표 플랫폼 | PC Web 빌드 |
| 엔진 | Unity 6 |
| 언어 | C# |
| 마감 | 2026년 8월 10일 |
| 남은 개발 기간 | 19일 |
| 우선 브라우저 | Chrome, Edge |
| 목표 결과물 | 플레이 가능한 Web 데모 |
| MVP 진행 | 일반 전투 2회 → 보스 → 클리어 |

---

## 3. 개발 원칙

### 3.1 수직 슬라이스 우선

카드 시스템과 액션 시스템을 각각 완성한 뒤 통합하지 않는다.

다음 최소 흐름을 가장 먼저 완성한다.

```text
액션 이동
→ 적 피격
→ 카드 모드 진입
→ 카드 1장 사용
→ 액션 모드 복귀
→ 적 처치
```

이 흐름이 작동한 뒤 카드, 총기, 적, 연출을 확장한다.

### 3.2 핵심 시스템 우선순위

1. 공통 전투 상태
2. 액션 전투 최소 루프
3. 카드 전투 최소 루프
4. 모드 전환
5. 전투 종료
6. 보상과 다음 전투
7. 보스
8. 콘텐츠 추가
9. 연출과 사운드
10. Web 안정화

### 3.3 기능 동결

마감 3일 전부터 새로운 핵심 기능을 추가하지 않는다.

```text
2026-08-07
→ 기능 동결
→ 버그 수정, 연출, 성능, 배포만 수행
```

### 3.4 매일 Web 빌드 확인

Unity Editor에서만 개발을 진행하지 않는다.

- 최소 하루 한 번 Web 빌드
- 주요 마일스톤 완료 시 즉시 Web 빌드
- Chrome과 Edge에서 모두 실행
- 브라우저 콘솔 오류 확인

### 3.5 작업 단위 최소화

하나의 작업은 다음 조건을 만족해야 한다.

- 한 가지 기능을 구현
- 독립적으로 테스트 가능
- 한 번의 Git 커밋으로 완료 가능
- 기존 기능을 깨지 않음
- 담당자와 완료 조건이 명확함

---

## 4. 역할 분담 권장안

팀원의 숙련도와 선호 분야가 확정되지 않았으므로, 다음 분담을 초기 권장안으로 사용한다.

## 4.1 개발자 A — 코어·카드·통합 담당

주요 책임:

- 공통 런타임 상태
- 전투 상태 머신
- 카드 전투
- 모드 전환
- 전투 종료
- 보상 흐름
- 통합 테스트
- Web 빌드 및 배포

주요 코드 영역:

```text
Assets/Scripts/Core/
Assets/Scripts/Battle/
Assets/Scripts/Cards/
Assets/Scripts/Rewards/
Assets/Scripts/GameFlow/
Assets/Tests/
```

## 4.2 개발자 B — 액션·적·프레젠테이션 담당

주요 책임:

- 플레이어 이동과 조준
- 사격과 대시
- 적 AI
- 탄막 패턴
- 오브젝트 풀링
- 카메라
- UI 연결
- 피격 피드백
- 사운드와 VFX

주요 코드 영역:

```text
Assets/Scripts/Action/
Assets/Scripts/Enemies/
Assets/Scripts/Weapons/
Assets/Scripts/UI/
Assets/Art/
Assets/Audio/
Assets/Prefabs/
```

## 4.3 공동 책임

- `Game.unity` 통합
- 데이터 연결
- 브라우저 테스트
- 주요 버그 수정
- 보스 전투
- 최종 데모 검증

## 4.4 병렬 작업 규칙

동일 파일을 동시에 수정하지 않는다.

공유 파일 후보:

- `BattleController.cs`
- `BattleModeController.cs`
- `Game.unity`
- 공통 UI Prefab
- Input Action Asset

공유 파일을 수정할 때는 작업 시작 전에 담당자를 지정한다.

### 4.4.1 Scene 운영

`Assets/Scenes/Game.unity`를 최종 게임 통합과 인수 검증의 단일 기준으로 사용한다.
기능 종류나 개발자에 따라 고정 Dev Scene을 배정하지 않는다.

운영 규칙:

1. 순수 C# 규칙·서비스·테스트 작업은 개발 Scene 없이 진행한다.
2. Scene 연결이 필요하면 루트 총괄이 현재 `Game.unity`를 승인된 Unity authoring 경로로
   작업별 임시 Scene에 복제한다. 정확한 경로와 단일 소유자는 작업 패킷에 기록한다.
3. 임시 Scene에는 최소한의 테스트 Fixture만 추가하며 다른 작업의 통합 지점으로 쓰지 않는다.
4. 검증된 공용 Prefab·데이터·GameObject·Component·serialized reference를
   `Game.unity`에 반영한다. 기존 배선을 그대로 소비하는 순수 C# 변경은 Scene 파일 diff를
   만들지 않고 `Game.unity` 실제 진입 경로에서 동작만 검증한다.
5. 루트 총괄은 `Game.unity` 반영 또는 기존 배선 사용을 확인한 뒤 관련 회귀, 참조 무결성,
   Console을 검증한다. PC Web 빌드는 사용자가 요청한 경우에만 수행한다.
6. 임시 Scene은 원칙적으로 PR에서 제외하고 정리한다. 장기 보존할 특수 하네스는 목적,
   소유자, 재사용 전 검증 절차를 명시적으로 승인받는다.

기존 `Dev_CoreCard`, `Dev_ActionEnemy`, `Dev_Integration`, `Dev_CardGame`,
`Dev_NewMobShowcase`, `Dev_ProceduralLevel`은 과거 tranche 또는 특수 검증을 위해 생성된
Scene이다. 현재 고정 개발 단계가 아니며 상세 역사는 `TECH_ARCHITECTURE.md` 3.4절을 따른다.
기존 경로를 하드코딩한 Editor 도구는 새 작업의 기본 도구로 사용하지 않고, 실행 전 대상
Scene과 저장 경로를 감사해 명시적으로 승인된 경우에만 사용한다.

---

## 5. 브랜치 및 Git 작업 규칙

## 5.1 브랜치

권장 구조:

```text
main
develop
feature/<작업-ID>-<기능명>
fix/<작업-ID>-<버그명>
```

예:

```text
feature/core-001-player-state
feature/action-003-player-shoot
fix/battle-012-transition-lock
```

## 5.2 커밋

한 커밋에는 하나의 기능 또는 하나의 버그 수정만 포함한다.

권장 형식:

```text
feat: implement shared player health state
fix: prevent duplicate mode transition
test: add card mode cooldown tests
docs: update battle state flow
```

## 5.3 병합 조건

- 컴파일 오류 없음
- Unity Console 신규 오류 없음
- 담당 기능 테스트 완료
- Inspector 연결 방법 공유
- Web 빌드에 영향을 주는 경우 브라우저 실행 확인
- 공유 상태 회귀 테스트 수행

---

## 6. MVP 범위

## 6.1 반드시 구현

### 게임 흐름

- 메인 메뉴
- 게임 시작
- 일반 전투 2회
- 보상 선택
- 보스 전투
- 게임오버
- 게임 클리어

### 공통 전투

- 카드와 액션 상호작용 최소 1개: 카드 방어도가 액션 모드 보호막으로 유지

- 플레이어 공통 체력
- 적 공통 체력
- 피해 처리
- 사망 판정
- 카드·액션 체력 공유
- 상태 이상 3종의 공통 구조 및 MVP 적용 대상 최소 1종

### 액션 모드

- 이동
- 마우스 조준
- 사격
- 대시
- 적 탄환
- 적 피격
- 플레이어 피격
- 탄환 오브젝트 풀링
- 액션 진입 후 20초 제한

### 카드 모드

- 주변 적 탐색
- 불릿 타임 대상 선택
- 현재 영구 덱의 기본 공격 슬롯 1장 이상(총 덱 최소 없음)
- 손패
- 에너지 3
- 드로우 덱
- 버린 카드 덱
- 카드 사용
- 턴 종료
- 적 행동
- 3턴 제한
- 에너지 3을 소비한 액션 전환

### 콘텐츠

- 플레이어 1명
- 일반 적 11종(카드 전용 고정 순환; 액션 탄막 콘텐츠는 기존 범위 유지)
- 보스 1종
- 권총·소총·화염방사기 3종(실제 액션 공격은 액션 담당 후속)
- 일반 탄막 2~3개
- 보스 패턴 2~3개
- 카드 보상
- 기본 사운드
- 피격 피드백

### 플랫폼

- PC Web 빌드
- Chrome 실행
- Edge 실행
- 웹 배포

## 6.2 시간이 남으면 구현

- 카드 10~12장
- 카드 강화
- 추가 카드와 액션 상호작용 1개
- 보스 페이즈 전환
- 간단한 튜토리얼
- 화면 흔들림
- 추가 파티클
- 간단한 설정 메뉴

## 6.3 제외

- 여러 플레이어 캐릭터
- 층별 고유 콘텐츠 세트와 무한 층 종료 정책
- 범용 절차적 맵 편집 도구 (현재는 같은 생성 계약으로 다음 층을 reload)
- 저장 및 이어하기
- 온라인 기능
- 모바일 Web
- 복잡한 인벤토리
- 유물 시스템
- 영구 성장
- 상점
- 랜덤 이벤트
- 복잡한 스토리
- 여러 보스
- 완전한 3D 애니메이션

---

## 7. 핵심 마일스톤

# M0. 프로젝트 기반 확정

목표:

- 두 명이 충돌 없이 작업 가능한 Unity 프로젝트 상태 확보
- 즉시 Web 빌드 가능한 기반 확보

작업:

- Unity 버전 고정
- Git과 Git LFS 확인
- `.gitignore`, `.gitattributes` 확인
- 폴더 구조 생성
- Input System 설정
- `Bootstrap`, `MainMenu`, `Game` Scene 생성
- 역사적 초기 기반으로 `Development/Dev_CoreCard`, `Dev_ActionEnemy`, `Dev_Integration` Scene 생성
- 현재는 `Game.unity` 단일 최종 기준과 작업별 임시 Scene 운영 규칙 적용
- 최초 빈 Web 빌드
- Chrome과 Edge 실행 확인

완료 조건:

- 해당 기능의 핵심 정상·실패·경계 조건을 검증하는 자동화 테스트가 작성되어야 한다.
- 순수 로직은 EditMode, Scene·입력·충돌·UI 연결은 PlayMode 테스트로 검증한다.
- 관련 자동화 테스트가 모두 통과해야 기능 완료로 인정한다.

- 두 개발자 모두 프로젝트 실행 가능
- Scene 진입 가능
- Web 빌드가 브라우저에서 실행됨
- Git clone 후 누락 파일 없음

---

# M1. 공통 전투 상태

목표:

카드와 액션이 동일한 체력과 전투 상태를 사용한다.

작업:

- `PlayerState`
- `EnemyState`
- `BattleContext`
- `DamageRequest`
- `DamageResolver`
- 체력 변경 이벤트
- 사망 판정
- 최소 HUD 연결

완료 조건:

- 해당 기능의 핵심 정상·실패·경계 조건을 검증하는 자동화 테스트가 작성되어야 한다.
- 순수 로직은 EditMode, Scene·입력·충돌·UI 연결은 PlayMode 테스트로 검증한다.
- 관련 자동화 테스트가 모두 통과해야 기능 완료로 인정한다.

```text
적 체력 100
→ 테스트 피해 40
→ 적 체력 60
→ UI에 60 표시
```

추가 조건:

- 카드와 액션에서 별도 체력 필드 금지
- 체력 0 미만 방지
- 최대 체력 초과 방지
- EditMode 테스트 통과

---

# M2. 액션 전투 최소 루프

목표:

플레이어가 실제로 적을 공격하고 피격될 수 있다.

작업:

- WASD 이동
- 마우스 조준
- 사격
- 총알 충돌
- 적 체력 감소
- 적 기본 탄환
- 플레이어 피격
- 대시
- 대시 무적
- 탄환 풀링
- 액션 HUD

완료 조건:

- 해당 기능의 핵심 정상·실패·경계 조건을 검증하는 자동화 테스트가 작성되어야 한다.
- 순수 로직은 EditMode, Scene·입력·충돌·UI 연결은 PlayMode 테스트로 검증한다.
- 관련 자동화 테스트가 모두 통과해야 기능 완료로 인정한다.

```text
플레이어 이동
→ 조준
→ 총알 발사
→ 적 피격
→ 적 체력 감소
→ 적 사망
```

성능 조건:

- 발사마다 `Instantiate`와 `Destroy` 사용 금지
- 100개 이상의 탄환 반복 테스트에서 심각한 GC 스파이크 없음

---

# M3. 카드 전투 최소 루프

목표:

선택한 한 명의 적과 1:1 턴제 카드 전투가 가능하다. 카드 모드 동안 비선택 생존 적은 완전히 정지한다.

작업:

- `CardData`
- `CardRuntime`
- `DeckRuntime`
- 드로우
- 손패
- 버린 카드
- 셔플
- 에너지
- 공격 카드
- 방어 카드
- 드로우 카드
- 카드 사용
- 턴 종료
- 적 의도
- 적 행동
- 비선택 적 정지 및 액션 복귀 시 재활성화
- 선택 적 사망 시 남은 적이 있으면 액션 모드 자동 복귀

완료 조건:

- 해당 기능의 핵심 정상·실패·경계 조건을 검증하는 자동화 테스트가 작성되어야 한다.
- 순수 로직은 EditMode, Scene·입력·충돌·UI 연결은 PlayMode 테스트로 검증한다.
- 관련 자동화 테스트가 모두 통과해야 기능 완료로 인정한다.

```text
카드 모드 시작
→ 카드 5장 드로우
→ 에너지 3
→ 공격 카드 사용
→ 적 체력 감소
→ 턴 종료
→ 적 행동
→ 다음 턴 시작
```

---

# M4. 액션 → 카드 전환

목표:

액션 모드에서 주변 적을 선택하여 카드 모드로 진입한다.

작업:

- 액션 모드 경과 시간 측정
- 20초 이전 진입 차단
- 방 첫 전투의 다음 카드 모드 진입 1회 20초 면제
- 카드 모드 적 처치 후 다른 적 생존 시 다음 카드 모드 진입 1회 20초 면제
- 성공적인 카드 모드 진입 시 면제 소비, 취소·실패 시 보존
- 주변 적 반경 검색
- 대상 강조
- 불릿 타임
- 대상 선택
- 선택 취소
- 전환 입력 잠금
- 카메라 전환
- 카드 UI 활성화
- 액션 입력 비활성화

완료 조건:

- 해당 기능의 핵심 정상·실패·경계 조건을 검증하는 자동화 테스트가 작성되어야 한다.
- 순수 로직은 EditMode, Scene·입력·충돌·UI 연결은 PlayMode 테스트로 검증한다.
- 관련 자동화 테스트가 모두 통과해야 기능 완료로 인정한다.

```text
액션 모드 시작
→ 면제 없고 20초 이전 요청 실패
→ 방 첫 전투는 즉시 요청 가능
→ 20초 이후 요청 성공
→ 불릿 타임
→ 주변 적 선택
→ 카드 모드 진입
```

예외 조건:

- 주변 적 없음
- 선택 중 적 사망
- 선택 취소
- 전환 중 중복 요청

---

# M5. 카드 → 액션 전환

목표:

카드 모드에서 3턴을 진행한 후 에너지 3을 소비해 액션 모드로 복귀한다.

작업:

- 카드 모드 턴 카운트
- 3턴 이전 버튼 비활성화
- 전환 가능 UI
- 에너지 3 검증
- 에너지 차감
- 카드 입력 잠금
- 액션 오브젝트 활성화
- 카메라 복귀
- 액션 모드 시간 초기화

완료 조건:

- 해당 기능의 핵심 정상·실패·경계 조건을 검증하는 자동화 테스트가 작성되어야 한다.
- 순수 로직은 EditMode, Scene·입력·충돌·UI 연결은 PlayMode 테스트로 검증한다.
- 관련 자동화 테스트가 모두 통과해야 기능 완료로 인정한다.

```text
카드 모드 진입
→ 1턴
→ 2턴
→ 3턴
→ 전환 버튼 활성화
→ 에너지 3 소비
→ 액션 모드 복귀
```

실패 조건:

- 3턴 이전 요청
- 에너지 부족
- 적 행동 처리 중 요청
- 전환 중 중복 요청

---

# M6. 통합 수직 슬라이스

목표:

게임의 핵심 재미를 처음부터 끝까지 검증한다.

필수 흐름:

```text
전투 시작
→ ActionMode
→ 카드 모드 진입
→ 카드 피해
→ 액션 복귀
→ 총기 피해
→ 카드 대상 적 사망 시 남은 적이 있으면 액션 복귀
→ 실제 생존 적과 미소환 예약이 모두 0
→ 보상
```

완료 조건:

- 해당 기능의 핵심 정상·실패·경계 조건을 검증하는 자동화 테스트가 작성되어야 한다.
- 순수 로직은 EditMode, Scene·입력·충돌·UI 연결은 PlayMode 테스트로 검증한다.
- 관련 자동화 테스트가 모두 통과해야 기능 완료로 인정한다.

- 체력 공유 정상
- 상태 초기화 없음
- 입력 중복 없음
- 전환 중 오류 없음
- 전투 종료 정상
- 보상 화면 진입
- Web 빌드에서 동일 동작

이 마일스톤 전에는 대규모 콘텐츠 추가를 금지한다.

---

# M7. 보상과 진행

목표:

전투가 반복 가능한 게임 구조를 만든다.

작업:

- 보상 후보 3개 생성
- 카드 95%, 총기 5% 기본 확률
- 하나만 선택
- 카드 덱 추가
- 총기 상태 반영
- 다음 전투 진입
- 전투 1 → 보상 → 전투 2 연결
- 게임오버
- 보스 처치 시 높은 등급 보상 후보 생성
- 높은 등급 보상 확인 후 클리어 화면

완료 조건:

- 해당 기능의 핵심 정상·실패·경계 조건을 검증하는 자동화 테스트가 작성되어야 한다.
- 순수 로직은 EditMode, Scene·입력·충돌·UI 연결은 PlayMode 테스트로 검증한다.
- 관련 자동화 테스트가 모두 통과해야 기능 완료로 인정한다.

```text
전투 승리
→ 보상 3개
→ 1개 선택
→ 다음 전투
```

---

# M8. 콘텐츠 확장

목표:

데모를 구성할 최소 콘텐츠를 채운다.

작업:

- MVP 논리 카드 14종, 무기별 세션 공격 카드 3종, 실제 common 10장과 개발 비교용 방밀·화상 14장 프로필
- 권총·소총·화염방사기 3종(표준 ID·카드 매핑 선행, 실제 액션 공격 후속)
- 일반 적 11종의 카드 전용 2~4단계 고정 순환(보스 패턴·절차 생성 후속)
- 상태 이상 공통 구조와 필수 2종(둔화·화상), 약화는 후속 후보
- 일반 탄막 2~3종
- 보스 1종
- 보스 패턴 2~3종

완료 조건:

- 해당 기능의 핵심 정상·실패·경계 조건을 검증하는 자동화 테스트가 작성되어야 한다.
- 순수 로직은 EditMode, Scene·입력·충돌·UI 연결은 PlayMode 테스트로 검증한다.
- 관련 자동화 테스트가 모두 통과해야 기능 완료로 인정한다.

- 각 콘텐츠가 데이터 기반으로 생성됨
- 하드코딩된 적 전용 체력 또는 카드 로직 없음
- 모든 콘텐츠가 Web 빌드에서 동작

---

# M9. 피드백과 연출

목표:

기능 데모가 아니라 플레이 가능한 게임처럼 느껴지게 한다.

작업:

- 카드 사용 피드백
- 총기 발사 효과
- 플레이어 피격 효과
- 적 피격 효과
- 카드 모드 Block 생성·강조와 방어도·체력 피해 수치 분리
- 상태 효과 아이콘 생성·재적용 강조
- 적 사망 효과
- 모드 전환 연출
- 불릿 타임 연출
- 기본 사운드
- 보상 선택 연출
- 게임오버와 클리어 연출

우선순위:

1. 피격 여부 가독성
2. 위험 탄막 가독성
3. 모드 전환 명확성
4. 사운드
5. 추가 VFX

---

# M10. Web 안정화와 배포

목표:

제출 가능한 Web 데모 완성.

작업:

- Chrome 테스트
- Edge 테스트
- 브라우저 포커스 처리
- 창 크기 변경
- 입력 좌표 검증
- 오디오 재생 검증
- 장시간 플레이
- 메모리 확인
- 브라우저 콘솔 오류 제거
- 빌드 크기 점검
- 배포
- 제출 URL 검증

완료 조건:

- 해당 기능의 핵심 정상·실패·경계 조건을 검증하는 자동화 테스트가 작성되어야 한다.
- 순수 로직은 EditMode, Scene·입력·충돌·UI 연결은 PlayMode 테스트로 검증한다.
- 관련 자동화 테스트가 모두 통과해야 기능 완료로 인정한다.

- 새 브라우저 세션에서 실행 가능
- 첫 전투부터 클리어까지 진행 가능
- 진행 차단 버그 없음
- Chrome과 Edge에서 조작 가능
- 제출 URL 외부 접근 가능

---

## 8. 19일 일정안

정확한 시작 날짜를 2026년 7월 23일로 가정한다.

| 날짜 | 목표 | 핵심 결과 |
|---|---|---|
| 7/23 | M0 프로젝트 기반 | 양쪽 개발 환경과 첫 Web 빌드 |
| 7/24 | M1 공통 상태 | 공유 체력과 피해 처리 |
| 7/25~7/27 | M2 액션 루프 | 이동·사격·대시·탄막 |
| 7/25~7/27 | M3 카드 루프 | 드로우·에너지·카드·적 턴 |
| 7/28~7/29 | M4 액션→카드 | 20초·적 선택·불릿 타임 |
| 7/30 | M5 카드→액션 | 3턴·에너지 3·복귀 |
| 7/31 | M6 통합 슬라이스 | 카드와 액션 통합 전투 |
| 8/1~8/2 | M7 보상과 진행 | 전투 2회와 보상 연결 |
| 8/3~8/4 | M8 적·카드 콘텐츠 | 일반 적 11종 카드 순환, 카드, 총기 |
| 8/5 | 보스 구현 | 보스와 패턴 |
| 8/6 | 전체 흐름 | 시작부터 클리어 |
| 8/7 | 기능 동결 | 신규 핵심 기능 중단 |
| 8/8 | 버그·Web 최적화 | 회귀 및 브라우저 테스트 |
| 8/9 | 최종 배포 후보 | 제출 빌드 검증 |
| 8/10 | 제출 | 데모 제출 및 백업 |

### 8.1 병렬 진행

7월 25일부터 두 개발자는 병렬로 작업한다.

```text
개발자 A
- 공통 상태
- 카드 전투
- 상태 머신
- 모드 전환 통합

개발자 B
- 액션 이동
- 사격
- 적 AI
- 탄막과 풀링
```

7월 28일부터 매일 통합 시간을 확보한다.

---

## 9. 일별 작업 운영

## 9.1 하루 시작

- 전날 빌드 확인
- 막힌 작업 공유
- 당일 작업 ID 지정
- 공유 파일 담당 지정
- 완료 목표 1개 설정

## 9.2 하루 중간

- 기능 최소 단위가 작동하면 즉시 커밋
- 장시간 브랜치 격리 금지
- 공통 상태 변경은 즉시 공유
- 임시 하드코딩은 TODO와 제거 날짜 기록

## 9.3 하루 종료

- `develop` 통합
- Unity 컴파일 확인
- 핵심 흐름 수동 테스트
- Web 빌드
- 다음 날 위험 요소 기록

---

## 10. 작업 항목 형식

모든 작업은 다음 형식을 사용한다.

```markdown
## CORE-001 PlayerState 구현

담당:
개발자 A

목적:
플레이어 체력을 카드와 액션에서 공유한다.

선행 작업:
- M0 완료

구현 범위:
- 최대 체력
- 현재 체력
- 피해
- 회복
- 사망 판정
- 변경 이벤트

제외 범위:
- 상태 이상
- 방어도 연출

예상 수정 파일:
- PlayerState.cs
- DamageResolver.cs
- PlayerStateTests.cs

완료 조건:

- 해당 기능의 핵심 정상·실패·경계 조건을 검증하는 자동화 테스트가 작성되어야 한다.
- 순수 로직은 EditMode, Scene·입력·충돌·UI 연결은 PlayMode 테스트로 검증한다.
- 관련 자동화 테스트가 모두 통과해야 기능 완료로 인정한다.
- 체력 0 미만 방지
- 최대 체력 초과 방지
- 변경 이벤트 발생
- EditMode 테스트 통과
- Unity Console 오류 없음
```

---

## 11. 초기 작업 백로그

## 11.1 기반

| ID | 작업 | 담당 권장 | 선행 |
|---|---|---|---|
| SETUP-001 | Unity 버전 및 패키지 고정 | 공동 | 없음 |
| SETUP-002 | Git/LFS/ignore 검증 | 공동 | 없음 |
| SETUP-003 | 폴더 및 Scene 기반 구성 | A | SETUP-001 |
| SETUP-004 | Input System 액션 맵 생성 | B | SETUP-001 |
| SETUP-005 | 최초 PC Web 빌드 | A | SETUP-003 |
| SETUP-006 | Game 기반 작업별 임시 Scene 운영 규칙 구성 | 공동 | SETUP-003 |
| SETUP-007 | `Game.unity` 최종 통합·인수 절차 문서화 | A | SETUP-006 |

## 11.2 공통 상태

| ID | 작업 | 담당 권장 | 선행 |
|---|---|---|---|
| CORE-001 | PlayerState | A | SETUP |
| CORE-002 | EnemyState | A | CORE-001 |
| CORE-003 | BattleContext | A | CORE-001, CORE-002 |
| CORE-004 | DamageResolver | A | CORE-001, CORE-002 |
| CORE-005 | 체력 HUD 이벤트 연결 | B | CORE-003 |

## 11.3 액션

| ID | 작업 | 담당 권장 | 선행 |
|---|---|---|---|
| ACT-001 | 플레이어 이동 | B | SETUP-004 |
| ACT-002 | 마우스 조준 | B | ACT-001 |
| ACT-003 | 기본 총기 발사 | B | ACT-002 |
| ACT-003A | 탄창·유한 예비 탄약·재장전 | B | ACT-003 |
| ACT-003B | 카드 모드 중 재장전·쿨다운 진행 | B | ACT-003A, MODE-001 |
| ACT-003C | 권총 5·소총 8·화염방사기 3 및 화상 4의 실제 액션 공격 | 민정기 | ACT-003A, WEAPON-CARD-001 |
| ACT-003D | 세 무기 획득·선택 UI와 `EquippedWeaponId` 연결 | 민정기 | ACT-003C |
| ACT-004 | 탄환 풀 | B | ACT-003 |
| ACT-005 | 적 피격 연결 | B | CORE-004 |
| ACT-006 | 대시 | B | ACT-001 |
| ACT-007 | 적 기본 탄막 | B | ACT-004 |
| ACT-008 | 플레이어 피격 | B | CORE-004, ACT-007 |

## 11.4 카드

| ID | 작업 | 담당 권장 | 선행 |
|---|---|---|---|
| CARD-001 | CardData | A | SETUP |
| CARD-002 | DeckRuntime | A | CARD-001 |
| CARD-003 | 손패 및 드로우 | A | CARD-002 |
| CARD-004 | 에너지 | A | CARD-002 |
| CARD-005 | 공격 카드 | A | CORE-004 |
| CARD-006 | 방어 카드 | A | CORE-001 |
| CARD-007 | 턴 종료와 적 행동 | A | CARD-003 |
| CARD-008 | 카드 UI | 공동 | CARD-003 |

### 11.4.1 장착 무기 기반 기본 공격 치환 tranche

이 tranche는 카드 데모 UI보다 먼저 완료한다. 카드와 액션이 공유하는 장착
ID 계약을 변경하므로 이서영·민정기 공동 범위이며, 실제 액션 무기 공격과
선택 UI는 포함하지 않는다.

| ID | 작업 | 담당자 | 선행 | 구현 상태 | 검증 상태 |
|---|---|---|---|---|---|
| WEAPON-CARD-001 | 최소형 `WeaponInventory`, 저격총 기본 장착과 오류 fallback | 이서영·민정기 | WEAPON-001 | 구현 완료 | EditMode 검증 완료 |
| WEAPON-CARD-002 | `BasicAttackCardCatalog`와 현재 영구 덱 슬롯 세션 치환 Resolver | 이서영 | WEAPON-CARD-001, CARD-009 | 구현 완료 | EditMode 검증 완료 |
| WEAPON-CARD-003 | 권총·소총·화염방사기 카드, 복합 효과, 기존 화상 런타임 연결과 0 피해 공격 시도 계약 | 이서영 | WEAPON-CARD-002, STATUS-003 | 구현 완료 | EditMode·PlayMode 검증 완료 |
| WEAPON-CARD-004 | 카드 진입 통합, 레거시·보상 마이그레이션, 테스트와 액션 담당 인계 | 이서영·민정기 | WEAPON-CARD-003 | 구현 완료 | EditMode·PlayMode·개발 Scene 검증 완료 |

실제 `WeaponData` 3종, 투사체, 연사·분사, 무기 선택 UI는 액션 담당 후속
작업이다. 구현 완료 시 `docs/progress/2026-07-27/WEAPON_BASED_BASIC_ATTACK_2026-07-27.md`
에 API, 검증 결과와 후속 연결 절차를 기록한다.

### 11.4.2 카드 모드 데모 UI·상태 흐름 tranche

`CARD-DEMO-*`는 기존 `CARD-*` 최소 루프를 대체하지 않고 실제 데모 프레젠테이션과 자동 흐름을 완성하는 후속 작업이다. 작업 기준은 `CARD_MODE_DEMO_UI_FLOW_SPEC.md`다.

| ID | 작업 | 담당자 | 선행 | 구현 상태 | 검증 상태 |
|---|---|---|---|---|---|
| CARD-DEMO-001 | 정지·암전된 현재 방 위의 카드 전용 1:1 View와 양측 체력 HUD | 이서영 | CARD-008, MODE-010, WEAPON-CARD-004 | 구현 완료 | Scene·시각 검증 완료 |
| CARD-DEMO-002 | 적 의도 아이콘·수치·추상 tooltip과 행동 전환 강조 | 이서영 | CARD-DEMO-001, CARD-007 | 구현 완료 | Catalog·Scene 검증 완료 |
| CARD-DEMO-003 | 양측 Block 방패 생성·강조·수치·획득 popup | 이서영 | CARD-DEMO-001, CARD-006 | 구현 완료 | EditMode·PlayMode 검증 완료 |
| CARD-DEMO-004 | 적 행동 1회 해결, 1초 순차 연출, 입력 잠금과 오류 복구 | 이서영 | CARD-007, CARD-DEMO-002 | 구현 완료 | EditMode·단독 E2E 검증 완료 |
| CARD-DEMO-005 | 하단 부채꼴 손패, 1.15배 hover, 한글 카드 정보와 일러스트 | 이서영 | CARD-008 | 구현 완료 | PlayMode·시각 검증 완료 |
| CARD-DEMO-006 | 좌·우 더미 tooltip, 카드명별 묶음 모달과 전투 입력 잠금 | 이서영 | CARD-DEMO-005 | 구현 완료 | snapshot·Scene 검증 완료, 수동 전체 경로 잔여 |
| CARD-DEMO-007 | 모든 데모 빌드의 기본 OFF·F8 Debug HUD | 이서영 | CARD-008 | 구현 완료 | PlayMode 검증 완료 |
| CARD-DEMO-008 | 상태 표시 데이터·변경 이벤트, 양측 상태 HUD·tooltip·아이콘 연출 | 이서영 | CARD-DEMO-001, STATUS-002, STATUS-004 | 구현 완료 | EditMode·PlayMode 검증 완료 |
| CARD-DEMO-009 | 전체 데모 `CardEffectData` 자동 한글 설명과 상태 inline Sprite | 이서영 | CARD-DEMO-005, CARD-DEMO-008 | 구현 완료 | EditMode·시각 검증 완료, Web 검증 잔여 |
| CARD-DEMO-010 | `DamageResult` 기반 양측 피격·완전 Block·피해 수치 연출 | 이서영 | CORE-004, CARD-DEMO-001, CARD-DEMO-003 | 구현 완료 | Mapper·Scene 검증 완료, 분기별 수동 검증 잔여 |

권장 구현 순서는 `001 → 002·003·005·007 → 004·006·008·010 → 009 → 통합 검증`이다. M9의 플레이어·적 피격 효과와 `CARD-DEMO-010`은 같은 카드 모드 결과물을 가리키며 중복 구현하지 않는다.

### 11.4.3 카드 모드 일반 적 패턴 tranche

일반 적 카드 패턴은 액션 탄막과 행동 계열만 공유하고 데이터와 진행
위치를 분리한다. 보스 패턴은 후속 범위이며, 승인된 절차적 1층 생성은 아래 독립 tranche에서 진행한다.

| ID | 작업 | 담당자 | 선행 | 구현 상태 | 검증 상태 |
|---|---|---|---|---|---|
| CARD-ENEMY-001 | 카드 전용 패턴 데이터·적별 커서·진입 전 전체 검증 | 이서영 | CARD-007, MODE-005 | 구현 예정 | EditMode·진입 실패 PlayMode |
| CARD-ENEMY-002 | 단일 Block 수명·상한·전투 수명 registry | 이서영 | CARD-006, STATUS-002 | 구현 예정 | EditMode·PlayMode |
| CARD-ENEMY-003 | 원자적 적 행동, 대상별 Burn·Slow 순서와 rollback | 이서영 | CARD-ENEMY-001, CARD-ENEMY-002 | 구현 예정 | EditMode·PlayMode |
| CARD-ENEMY-004 | 일반 적 11종 2~4단계 콘텐츠와 HP 3종 조정 | 이서영 | CARD-ENEMY-003 | 구현 예정 | 콘텐츠 EditMode |
| CARD-ENEMY-005 | 보상 기회 카운터와 0~3/4~7/8+ 출현 정책 | 이서영 | FLOW-002 | 구현 예정 | EditMode |
| CARD-ENEMY-006 | 실제 common 10장·개발 비교 14장 경로 분리 | 이서영 | CARD-ENEMY-005 | 구현 예정 | EditMode·통합 PlayMode |
| CARD-ENEMY-007 | 플레이어 Slow 액션 투사체 피해 스냅샷 | 이서영·민정기 | STATUS-004, ACT-003C | 구현 예정 | EditMode·PlayMode·액션 회귀 |
| CARD-ENEMY-008 | intent forecast·복귀 사유·Slow/Burn/Block 피드백 | 이서영 | CARD-ENEMY-003, CARD-DEMO-002 | 구현 예정 | EditMode·PlayMode·시각 |
| CARD-ENEMY-009 | 승인된 특수 하네스 검증, `Game.unity` 최종 통합·전체 회귀와 progress 기록 | 이서영 | CARD-ENEMY-004~008 | 구현 예정 | 전체 EditMode·PlayMode·수동 |

권장 구현 순서는 `001 → 002 → 003 → 004`, `005 → 006`, `007`,
`003·004 → 008`, 마지막 `009`다. 카드 패턴 피해의 층별 배율은 열린
질문이며 현재 tranche는 고정 카드 피해를 구현한다.

### 11.4.4 절차적 1층 생성 tranche

| ID | 작업 | 담당자 | 선행 | 구현 상태 | 검증 상태 |
|---|---|---|---|---|---|
| DUNGEON-001 | 기존 15방 Seed topology·정수 cell geometry·layout validator 기반 | 이서영 | CARD-ENEMY-005 | 구현 진행 | EditMode 예정 |
| DUNGEON-002 | Temple Tilemap·wall Collider·HazardPit materializer | 이서영·민정기 | DUNGEON-001 | 구현 예정 | EditMode·PlayMode 예정 |
| DUNGEON-003 | Room trigger·문턱 blocker·기존 거리 조우·증원 anchor 통합 | 이서영·민정기 | DUNGEON-002 | 구현 예정 | EditMode·PlayMode 예정 |
| DUNGEON-004 | 탐색 snapshot·안개·미니맵·보스 문 표현 | 이서영 | DUNGEON-001 | 구현 예정 | EditMode·PlayMode·시각 예정 |
| DUNGEON-005 | 빈 `Dev_ProceduralLevel` Scene builder와 전체 Gate | 이서영 | DUNGEON-002~004 | 구현 예정 | 전체 회귀·수동 예정 |
| DUNGEON-006 | 15~20방 복합 footprint·다중 문·가변 corridor와 공간 validator 확장 | 이서영·민정기 | DUNGEON-001~005 | 확장 예정 | EditMode·PlayMode 예정 |
| DUNGEON-007 | 거리 계층 분위수·13~18회 보상·결정론적 후보 예산과 Seed fallback | 이서영 | DUNGEON-006 | 확장 예정 | EditMode 예정 |
| DUNGEON-008 | corridor 영구 공개·3~4타일 안개 fade·실루엣 미니맵·문 상태 표현 | 이서영·민정기 | DUNGEON-006 | 확장 예정 | EditMode·PlayMode·시각 예정 |
| DUNGEON-009 | 원자적 로딩·Scene builder 멱등성·액션 HUD·화염방사기·전체 회귀 Gate | 이서영·민정기 | DUNGEON-007~008 | 확장 예정 | 전체 회귀·수동 예정 |
| DUNGEON-010 | 공식 6문서의 2/3/4·단일 증원 계약을 5×3 예산·1~2회 증원으로 동기화 | 이서영 | 승인 Product Contract | 문서 반영 | 문서 검색 예정 |
| DUNGEON-011 | 중앙 조우 설정·불변 tuning, 면적/파동/구성·독립 파생 Seed 순수 정책 | 이서영 | DUNGEON-010 | 구현 예정 | EditMode 예정 |
| DUNGEON-012 | 모든 합법적 출입구·동적 점유를 포함한 원자 배치와 16개 재인증 Seed fallback | 이서영 | DUNGEON-011, DUNGEON-007 | 구현 예정 | EditMode·생성 PlayMode 예정 |
| DUNGEON-013 | Coordinator·Room의 파동 materialization, 전체 사전 검증·일괄 등록·rollback | 이서영·민정기 | DUNGEON-011~012 | 구현 예정 | EditMode·PlayMode 예정 |
| DUNGEON-014 | 카드 처치 예약·액션 복귀 소환·재무장·취소 상태기와 공유 완료 Gate | 이서영·민정기 | DUNGEON-013 | 구현 예정 | EditMode·PlayMode 예정 |
| DUNGEON-015 | action 전용 읽기 전용 화면 밖 적 꺾쇠와 최대 30개 pool | 이서영·민정기 | DUNGEON-013~014 | 구현 예정 | EditMode·PlayMode·시각 예정 |
| DUNGEON-016 | 8~24 리밸런스, 반복 임계 회귀, 컴파일·Console·focused/회귀 테스트·두 해상도·최대 전체 24체/동시 12체 성능 관측과 progress | 이서영·민정기 | DUNGEON-010~015 | 구현 진행 | 완료 Gate 예정 |
| DUNGEON-017 | 공용 일반 조우 catalog, Coordinator 전환, Dev 갱신, 실제 Game 멱등 delta 승격과 다음 층 통합 | 이서영 | DUNGEON-010~016 | 구현·집중 자동 검증 완료 | 수동 Game·시각·성능 대기 |
| DUNGEON-018 | Temple 벽 역할별 결정론적 시각 계획, Collapsed 언더레이와 Game 시각 다양화 | 이서영 | DUNGEON-002, DUNGEON-009 | 구현 완료 | 집중 EditMode·PlayMode, Game·두 해상도 시각 검증 완료 |
| DUNGEON-019 | 모든 visited 방의 1-hop 미니맵 frontier, preview edge privacy, 특수 방 의미 이미지와 `ActiveRoom` 가시성 | 이서영 | DUNGEON-004, DUNGEON-008, DUNGEON-017 | 후보 구현 완료 | 루트 Game authoring·Unity 자동/수동 Gate 대기 |
| DUNGEON-020 | 내부 벽 장애물 40:30:30 콘셉트, 전체 벽 identity와 상단 LargeHole·하단 Collapsed 적격성 | 이서영 | DUNGEON-018 | 구현 완료 | 자동·사용자 Game 시각 검증 완료 |

기존 기반의 권장 구현 순서는 `001 → 002 → 003·004 → 005`이며, 승인된 공간 확장은
`006 → 007·008 → 009` 순서다. `Dev_Integration.unity`는 수정하지 않는다. `Game.unity`는
`DUNGEON-017`의 승인된 전용 멱등 delta patch로 settings/catalog/indicator만 승격했으며
기존 시스템은 보존한다. Seed 입력 UI와 범용 던전 편집기는 제외한다.

전투 밀도·적 배치 확장은 `010 → 011 → 012 → 013 → 014 → 015 → 016` 순서다.
Early/Mid/Late는 `CONTENT_DATA.md` 9.4의 그래프 거리 분위수 band를 사용하며 완료 보상
횟수 기반 풀 eligibility와 혼합하지 않는다. 기존 적 체력·공격력, 카드 피해와 무기
화력은 변경하지 않는다.

필수 완료 Gate는 중앙 수치 원천과 5×3 예산, 1~2회 증원·후속 재무장, 구성 제약,
결정론적 배치, 모든 합법적 출입구·실제 입장 재검증, 16개 안전 Seed, 원자 일괄 등록과
rollback, 플레이어 사망 우선의 공유 완료 Gate, 취소·teardown 정리, action 전용 꺾쇠의
두 해상도 검증이다. Early 45~75초, Mid 60~90초, Late 90~120초와 전체 최대 24체·예상
동시 최대 12체의 frame time은 수동 관측으로 기록하며 자동 완료 임계값으로 사용하지
않는다. 30개 indicator pool은 적 예산과 독립된 여유 용량으로 유지한다. indicator와
pending retry의 warm-up 후 managed allocation 0 B/frame, pool 상한, Console 오류 없음은 필수다.

`DUNGEON-018`은 기존 tranche가 정확히 포괄하지 않은 벽 시각 다양화 단위다. 확정된
여섯 역할과 시각 전용 정책·언더레이만 추가하며 방 topology, floor/wall geometry,
Collider, 장애물 생성과 통행 규칙을 확장하지 않는다. 관련 집중 자동 검증과 실제
`Game.unity` Seed 42의 두 해상도 수동 시각 검토를 완료했으며 Web 빌드·브라우저 검증은
요청 범위가 아니어서 실행하지 않았다.

`DUNGEON-019`는 탐색 상태의 `HardRevealedCells`, `AdjacentPreviewRoomIds`와 revision
소유권을 바꾸지 않고 미니맵 presentation 정책만 확장한다. 일반 C# 정책·Presenter·Editor
authoring helper와 EditMode·PlayMode 테스트는 feature 후보에서 함께 관리한다. 최종
`Game.unity`의 기존 Text 참조를 유지한 자식 이미지 배선과 실제 Game 진입 검증은 루트
Unity finalization이 소유하며, `Dev_ProceduralLevel.unity`는 보조 회귀 하네스로만 사용한다.

`DUNGEON-020`은 `DUNGEON-018`의 완료 이력을 다시 쓰지 않는 후속 시각 정책 단위다. 각 내부
벽 장애물은 Basic·Crack·Moss 콘셉트를 독립적으로 선택하고, Backdrop·방·통로·내부 장애물의
모든 벽은 identity 방향을 사용한다. LargeHole은 inward South 상단, Collapsed는 inward North
하단에만 허용하며 Pillar 역할과 theme 매핑은 유지하되 자동 배정은 제거한다. Scene·Prefab·
Material·theme와 geometry·door·Collider는 변경하지 않는다. 자동 검증과 실제 Game 미감에
대한 사용자 시각 판정을 완료했다.

## 11.5 모드 전환

| ID | 작업 | 담당 권장 | 선행 |
|---|---|---|---|
| MODE-001 | BattleModeController | A | CORE-003 |
| MODE-002 | 액션 경과 시간 20초 | A | MODE-001 |
| MODE-003 | 주변 적 검색 | B | ACT-001 |
| MODE-004 | 불릿 타임 대상 선택 | 공동 | MODE-002, MODE-003 |
| MODE-005 | 카드 진입 전환 | A | CARD-003, MODE-004 |
| MODE-006 | 카드 턴 3회 카운트 | A | CARD-007 |
| MODE-007 | 에너지 3 액션 전환 | A | CARD-004, MODE-006 |
| MODE-008 | 카메라/UI 전환 | B | MODE-005, MODE-007 |
| MODE-009 | 입력 맵 전환 | B | SETUP-004, MODE-001 |
| MODE-010 | 카드 모드 비선택 적 정지 | B | MODE-005 |
| MODE-011 | 카드 대상 사망 시 액션 자동 복귀 | A | MODE-005, FLOW-001 |
| MODE-012 | 방 첫 전투·카드 대상 처치 후 다음 1회 카드 진입 쿨타임 면제 | A | MODE-002, MODE-005, MODE-011 |

## 11.6 진행과 콘텐츠

| ID | 작업 | 담당 권장 | 선행 |
|---|---|---|---|
| FLOW-001 | 전투 종료 | A | CORE-003 |
| FLOW-002 | 보상 3개 생성 | A | FLOW-001 |
| FLOW-003 | 보상 UI | B | FLOW-002 |
| FLOW-004 | 다음 전투 이동 | A | FLOW-002 |
| FLOW-005 | 보스 높은 등급 보상 및 클리어 연결 | A | CONTENT-003, FLOW-002 |
| CONTENT-001 | 일반 적 1 | B | ACT-007 |
| CONTENT-002 | 일반 적 2 | B | CONTENT-001 |
| CONTENT-003 | 보스 | 공동 | CONTENT-002 |
| CONTENT-004 | 카드 정의 4종 및 시작 덱 12장 | A | CARD-005 |
| CONTENT-005 | 총기 추가 | B | ACT-003 |
| CONTENT-006 | 상태 타이밍 공통 구조 | A | CORE-003 |
| CONTENT-006A | 화상 콘텐츠 데이터·수치 설정(`STATUS-003` 런타임 사용) | A | STATUS-003 |
| CONTENT-006B | 둔화 구현 | A | CONTENT-006 |
| CONTENT-006C | 약화 구현 | A | CONTENT-006 |
| CONTENT-007 | 시간 만료형 방어도 | A | CONTENT-006 |

---


## 11.7 테스트 자동화

| ID | 작업 | 담당 권장 | 선행 |
|---|---|---|---|
| TEST-001 | 공통 상태 및 피해 EditMode 테스트 | A | CORE-004 |
| TEST-002 | 덱·카드·에너지 EditMode 테스트 | A | CARD-007 |
| TEST-003 | 이동·탄환·대시 PlayMode 테스트 | B | ACT-008 |
| TEST-004 | 양방향 모드 전환 PlayMode 테스트 | 공동 | MODE-009 |
| TEST-005 | 핵심 수직 슬라이스 회귀 테스트 | 공동 | M6 |
| TEST-006 | 보상·다음 전투·클리어 흐름 테스트 | A | FLOW-004 |
| TEST-007 | Chrome·Edge 수동 회귀 테스트 | 공동 | Web 빌드 |

테스트 작업은 기능 개발 이후 한꺼번에 처리하지 않는다. 각 기능 담당자가 구현과 동시에 관련 테스트를 작성하고, `TEST-005`처럼 여러 시스템을 연결하는 통합 테스트만 별도 작업으로 관리한다.

## 12. 마일스톤 Gate

각 마일스톤은 Gate를 통과해야 다음 단계로 이동한다.

## Gate A — 공통 상태

- 카드와 액션이 같은 체력을 참조
- 테스트 피해 정상
- UI 갱신 정상

## Gate B — 독립 루프

- 액션으로 적 처치 가능
- 카드로 적 처치 가능
- 두 루프 각각 독립적으로 완료

## Gate C — 모드 전환

- 액션→카드
- 카드→액션
- 전환 조건
- 입력 잠금
- 체력 유지

## Gate D — 게임 루프

- 전투
- 보상
- 다음 전투
- 보스
- 클리어

## Gate E — 제출

- Web 배포
- Chrome/Edge
- 회귀 테스트
- 진행 차단 버그 없음

---

## 13. 완료 정의

기능 하나가 완료되려면 다음 조건을 모두 충족해야 한다.

- C# 컴파일 오류 없음
- Unity Console 신규 오류 없음
- `NullReferenceException` 가능성 점검
- Inspector 연결 방법 문서화
- 기능 구현과 함께 관련 자동화 테스트 코드 작성
- 정상 조건, 실패 조건, 주요 경계값 자동화 테스트 포함
- 순수 로직은 EditMode 테스트 통과
- Unity 오브젝트·Scene·입력·충돌이 관련되면 PlayMode 테스트 통과
- 기존 Smoke 및 관련 회귀 테스트 통과
- 자동화하기 어려운 조작감·연출은 수동 테스트 절차 작성
- 카드·액션 공유 상태 유지
- Web에서 지원되는 API만 사용
- 불필요한 프레임 할당 없음
- 기능 코드와 테스트 코드를 같은 작업 또는 연속된 커밋으로 제출
- 다른 개발자가 테스트를 재현 가능

---

## 14. 버그 우선순위

## P0 — 즉시 수정

- 게임 실행 불가
- Web 빌드 실패
- 전투 진행 불가
- 모드 전환 불가
- 저장되지 않는 공유 체력
- 클리어 또는 게임오버 진입 불가
- 브라우저 크래시

## P1 — 기능 동결 전 수정

- 카드나 총알 피해 오류
- 입력 중복
- 전환 쿨다운 오류
- 보상 적용 오류
- 적 AI 정지
- 탄환 풀 누수
- UI와 실제 상태 불일치

## P2 — 제출 전 가능한 만큼 수정

- 연출 불일치
- 사운드 누락
- 미세한 카메라 문제
- 텍스트 정렬
- 작은 밸런스 문제

## P3 — 데모 이후

- 추가 콘텐츠
- 코드 정리
- 확장 구조
- 편의 기능

---

## 15. 위험 관리

| 위험 | 영향 | 대응 |
|---|---|---|
| 카드·액션 통합 지연 | 핵심 데모 실패 | 7/31 이전 수직 슬라이스 강제 |
| 두 개발자의 공유 파일 충돌 | 작업 손실 | 공유 파일 담당 지정 |
| 보스 제작 지연 | 최종 흐름 미완성 | 일반 적 패턴 재조합으로 단순 보스 제작 |
| Web 성능 문제 | 제출 실패 | 첫날부터 Web 빌드, 탄환 풀링 |
| 콘텐츠 제작 과다 | 핵심 기능 지연 | 카드 5장·적 2종 우선 |
| 전투 규칙 변경 | 재작업 | Decision Log와 미확정 규칙 격리 |
| Scene/Prefab 충돌 | Git 병합 문제 | Scene 작업별 배타 소유권, 필요 시 Game 기반 임시 Scene, 루트 총괄의 Game 통합 단일화 |
| UI 과투자 | 일정 초과 | 기능 가독성만 우선 |
| 상태 이상 복잡도 | 통합 버그 | 공통 단위 시간·중첩 엔진을 먼저 만들고 실제 효과는 우선순위대로 적용 |
| 총기 시스템 확장 | 일정 초과 | 유한 예비 탄약과 단순 재장전만 구현하고 테스트 데이터는 예비 탄약을 크게 설정 |

---

## 16. 일정 지연 시 컷 순서

일정이 밀리면 다음 순서로 제거한다.

1. 카드 강화
2. 추가 카드
3. 추가 총기
4. 보스 페이즈 전환
5. 튜토리얼
6. 화면 흔들림
7. 추가 파티클
8. 두 번째 일반 적의 고유 기믹
9. 두 번째 일반 전투의 차별화 연출

제거하면 안 되는 항목:

- 카드·액션 전환
- 공유 체력
- 액션 20초 조건
- 카드 3턴 및 에너지 3 조건
- 적 선택과 불릿 타임
- 보상
- 게임오버
- 보스 또는 최종 전투
- Web 빌드

---

## 17. 데모 제출 기준

제출 빌드는 다음 흐름을 중단 없이 완료할 수 있어야 한다.

```text
URL 접속
→ 게임 시작
→ 일반 전투 1
→ 카드와 액션 전환
→ 보상 선택
→ 일반 전투 2
→ 보상 또는 강화
→ 보스
→ 클리어
```

필수 검증:

- 외부 PC에서 URL 접속
- Chrome
- Edge
- 키보드와 마우스
- 브라우저 새로고침
- 전체 화면 또는 권장 해상도
- 포커스 상실 후 복구
- 오디오
- 게임오버 후 재시작
- 클리어 후 메인 메뉴

---

## 18. 최종 3일 운영

## 8월 7일 — 기능 동결

- 신규 핵심 기능 금지
- 전체 회귀 테스트
- 남은 P0/P1 목록 확정
- 제출 기능 범위 확정

## 8월 8일 — 안정화

- P0 전부 수정
- P1 우선 수정
- Chrome/Edge 반복 테스트
- 성능과 메모리 점검
- 사운드와 피드백 정리

## 8월 9일 — 릴리스 후보

- Release Candidate 빌드
- 외부 환경 테스트
- 제출 URL 생성
- 백업 빌드 보관
- 치명적 버그만 수정

## 8월 10일 — 제출

- 최종 URL 검증
- 제출 자료 확인
- 빌드와 소스 태그
- 제출 후 버전 고정

---

## 19. 문서 연계

### `GAME_DESIGN.md`

- MVP 기능 범위
- 게임의 핵심 재미
- 진행 구조

### `GAME_STATE_FLOW.md`

- 구현해야 할 상태
- 상태 전환 조건
- 예외 흐름

### `TECH_ARCHITECTURE.md`

- Scene 구조
- 클래스 책임
- 상태 소유권
- 이벤트 흐름

### `TEST_PLAN.md`

- 각 작업의 테스트 방법
- 마일스톤 Gate 검증
- Web 회귀 테스트

### `CONTENT_DATA.md`

- 실제 카드, 총기, 적, 보스 수치
- 콘텐츠 제작 범위

---

## 20. 초안 상태

현재 확정된 계획:

- 2인 공동 개발
- PC Web 데모
- 2026년 8월 10일 제출
- 19일 개발 기간
- 단일 `Game.unity` Scene
- 액션 전투로 시작
- 액션 20초 후 카드 진입 가능, 단 방 첫 전투와 카드 모드 적 처치 후 다음 1회는 즉시 요청 가능
- 카드 진입 시 주변 적 선택과 불릿 타임
- 카드 모드는 선택한 적과 1:1로 진행하며 비선택 적은 정지
- 카드 대상 사망 시 다른 적이 남아 있으면 액션 모드로 자동 복귀
- 플레이어 사망을 우선하고 실제 생존 적과 미소환 예약이 모두 0일 때만 전투 종료
- 일반 보상은 슬롯별 카드 95%·총기 5%, 보스 보상은 후보 5개 중 총기 1개 보장
- 카드 3턴 후 에너지 3으로 액션 복귀
- 수직 슬라이스 우선
- 기능 동결 3일
- 매일 Web 빌드

추후 확정이 필요한 항목:

- 두 개발자의 실제 숙련도와 최종 담당
- 아트·사운드 에셋 확보 방식
- 배포 플랫폼
- 정확한 Unity 버전
- 무기 선택 UI·액션 공격 방식과 세 무기의 실제 탄약·연사·분사 밸런스

---


## 21. 신규 확정 규칙 작업 반영

이 절의 날짜가 붙은 tranche·Scene 상태는 당시 구현과 검증을 보존한 역사적 기록이다.
현재 Scene 운영과 완료 기준은 4.4.1절을 우선하며, 과거 Dev Scene 경로를 새 작업의 기본
경로로 해석하지 않는다.

### 21.1 추가 필수 작업

```text
WEAPON-001 WeaponRuntime 탄창·예비 탄약
WEAPON-002 ReloadPolicy 및 카드 모드 타이머 진행
STATUS-001 StatusTimingConfig
STATUS-002 중첩 기반 StatusEffectRuntime
STATUS-003 화상 런타임·모드별 tick
STATUS-004 둔화
STATUS-005 약화
BLOCK-001 시간 만료형 방어도
CARD-009 카드 모드 세션 재초기화
```

### 21.2 M3 Playable Integration Tranche 진행 상태 (역사적 기록, 2026-07-24)

- 완료: `CARD-009`, `CONTENT-004`, `MODE-006`, `MODE-007`, `MODE-010`, `MODE-011`
- 통합 검증 Scene: `Assets/Scenes/Development/Dev_Integration.unity`
- 검증 Scene은 `Game.unity`와 분리하며, 운영 Scene 승격은 별도 통합 작업으로 수행
- Unity MCP Test Runner: EditMode 309/309, PlayMode 61/61 통과
- `Dev_Integration.unity` 작업 세션 관찰: missing script 0, broken prefab 0, Console error/warning 0
- 수동 플레이 UX 보강: 카드 진입 20초 countdown·적 감지 hint, 카드 HUD Block·플레이어/선택 적 체력바, 12장 데모 덱
- 엄격한 인수 Gate: 부분 완료 — 실제 입력 E2E, Victory/Defeat별 10-frame 불변성, 실패 주입·수명주기 cleanup이 남음
- 후속: 인수 검증(`FOLLOWUP-M3-ACCEPTANCE`), 상태 이상 시간 환산(`FOLLOWUP-M3-STATUS`), 방어도 액션 3초 만료(`FOLLOWUP-M3-BLOCK`)
- 위 후속 항목 완료 전까지 M3 전체 Gate는 부분 완료로 유지

### 21.3 담당 권장

- 개발자 A: 상태 타이밍, 화상·둔화·약화, 방어도, 카드 세션 초기화
- 개발자 B: 탄창, 예비 탄약, 재장전, 총기 UI
- 공동: 카드 모드 중 타이머 진행과 전환/Pause 정지 통합

### 21.4 일정 처리

기존 M2와 M3에 포함해 병렬 구현한다. 신규 기능으로 별도 후순위 처리하지 않는다.

- M2: 총기 탄약 및 재장전
- M3: 카드 세션 재초기화, 방어도, 상태 이상 공통 구조
- M6: 모드 전환 중 지속 상태 및 재장전 통합 검증

### 21.5 카드 모드 데모 UI tranche 상태 (역사적 기록, 2026-07-28)

- 계획 ID: `CARD-DEMO-001`~`CARD-DEMO-010`
- 선행 Gate: `WEAPON-CARD-004` 구현·검증 완료
- 구현 상태: 전 항목 구현 완료
- 검증 상태: EditMode 전체 통과, UI 집중 PlayMode와 단독 입력 E2E 통과. 전체 PlayMode의 기존 계열 synthetic keyboard 순서 의존 실패와 Web·두 기준 해상도 수동 검증은 잔여
- 기준 명세: `CARD_MODE_DEMO_UI_FLOW_SPEC.md` 0.5.0
- 개발·통합 Scene: `Dev_CoreCard.unity`, `Dev_Integration.unity`
- `Dev_Integration.unity`에서 실제 입력, 실제 에셋, Scene 전환, PlayMode와 수동 절차가 통과해야 playable 완료로 판정
- 별도 통합 승인 전에는 `Game.unity`를 수정하지 않음

### 21.6 무기 기반 기본 공격 tranche 상태 (2026-07-27)

- 계획 ID: `WEAPON-CARD-001`~`WEAPON-CARD-004`
- 문서 상태: 구현·검증 결과 반영 완료
- 구현 상태: 전 항목 구현 완료
- 검증 상태: Unity Test Runner EditMode 553/553, PlayMode 83/83 통과
- 브랜치: `feature/weapon-based-basic-attack`
- 실제 액션 무기 구현과 `WeaponData` 3종 제작은 범위 밖
- 상세 구현 범위와 액션 담당 인계:
  `docs/progress/2026-07-27/WEAPON_BASED_BASIC_ATTACK_2026-07-27.md`

### 21.7 카드 세션 초기 셔플 수정 상태 (2026-07-28)

- 관련 범위: `CARD-009`, `WEAPON-CARD-004`
- 구현 상태: 세션 덱 치환 직후, 첫 손패 드로우 전 초기 셔플 적용 완료
- RNG 상태: 운영 카드 세션마다 서로 다른 Seed의 독립 RNG 생성
- 검증 상태: Unity Test Runner EditMode 556/556, PlayMode 83/83 통과
- 동일 Seed 재사용은 방지하지만 서로 다른 Seed가 우연히 같은 카드 배열을
  만드는 것은 정상 결과로 허용
- 상세 기록:
  `docs/progress/2026-07-28/CARD_MODE_SESSION_DEMO_SUPPORT_2026-07-28.md`

### 21.8 임시 무기 전환 단축키 상태 (2026-07-28)

- 목적: 실제 무기 선택 UI 구현 전에 무기별 기본 공격 카드 치환을 수동 검증
- 입력: 액션 모드에서 `1` 권총, `2` 소총, `3` 화염방사기
- 적용 범위: Unity Editor 및 Development Build 전용
- 권위 상태: 성공한 입력은 `WeaponInventory.EquippedWeaponId`를 변경하고,
  다음 카드 모드 세션이 현재 영구 덱에 남은 기본 공격 슬롯 수만큼 해당 무기의 기본 공격 카드를 사용
- 입력 잠금: 카드 모드, 대상 선택, 모드 전환 중에는 장착 무기 변경을 무시
- 범위 제외: 실제 액션 공격력·탄약·연사·분사 동작은 변경하지 않음
- 검증 상태: 단축키 집중 PlayMode 3/3, 전체 EditMode 556/556,
  전체 PlayMode 86/86 통과
- 상세 기록:
  `docs/progress/2026-07-28/CARD_MODE_SESSION_DEMO_SUPPORT_2026-07-28.md`

### 21.9 개발 Scene 픽셀 아트 회귀 수정 상태 (2026-07-28)

- 대상 Scene: `Dev_ActionEnemy.unity`, `Dev_Integration.unity`
- 복구 범위: 사원 바닥·벽·문 Tilemap, 플레이어 군인, 골렘 포탑,
  감시 코어, 보스 신상 Sprite Visual
- 기본 도형 처리: 충돌용 바닥·벽과 전투원 `View`는 유지하되 Renderer 비활성화
- 재발 방지: 액션 Scene 생성기와 M3 통합 Scene 생성기가 저장 전에 공통
  픽셀 아트 장착 절차를 자동 실행
- 문 크기 후속 수정: 충돌용 부모 Scale의 상속을 자식 `DoorVisual`에서
  역보정해 월드 크기 `1 × 6` 유지, 닫힘 이동도 6 월드 유닛으로 고정
- 검증 상태: 시각 구성 집중 EditMode 3/3, 집중 PlayMode 1/1,
  문 크기·충돌 집중 EditMode 3/3, 문 이동 집중 PlayMode 1/1,
  전체 EditMode 560/560 통과, 전체 PlayMode 88/88 통과 1회 후
  최종 재실행 84/88(기존 Input System 입력 시뮬레이션 4건 실패)
- 상세 기록:
  `docs/progress/2026-07-28/DEVELOPMENT_SCENE_VISUAL_REGRESSION_2026-07-28.md`

### 21.10 MVP 카드 구현과 Scene 버퍼 (역사적 기록, 2026-07-31)

- 공통 카드 실행 경로, 화상 중첩, Block 기반 연산, 화염 방패 반응,
  둔화 투사체 발사 스냅샷 구현
- 확정 콘텐츠 ID로 논리 카드 14종 생성, 기본 방어·모든 기본 공격 계열을 제외하고 추가 드로우·둔화와 신규 카드 10종의 정확한 12종을 일반·보스 카드 획득 풀에 포함
- 공통 골격: 기본 공격 슬롯 4, 기본 방어 4, 추가 드로우 1,
  할로포인트 탄 1의 10장. 방밀·화상 카드 4장을 각각 더한 14장 덱 2종
- 카드 검증 Scene:
  `Assets/Scenes/Development/Dev_CardGame.unity`
- `Dev_ActionEnemy.unity`는 수정하지 않으며 기존 raw 배열 데이터는 한시적
  resolver 호환 입력으로 유지
- 아키타입 선택기는 `Dev_CardGame.unity` 전용이며 방밀·화상 14장 고정
  프로필 비교에만 사용
- `Dev_Integration.unity`에는 아키타입 선택기를 승격하지 않고 더미·보상 UI,
  12종 카드 보상 풀, 실제 보상 선택이 `PlayerDeck`에 누적되는 흐름만 통합
- 통합 전 최신 `main`과의 Scene·Builder·테스트 충돌을 읽기 전용으로
  감사하고 사용자 결정 뒤 별도 통합 작업을 수행
- `Dev_CardGame` 실제 입력·턴 순환·승패 자동 검증과 1920×1080,
  1280×720 정지 화면 검증, U9 최신 통합 Scene 승격을 완료
- 방밀·화상 프로필의 동일 조건 실제 플레이와 카드 범위 밖
  `Dev_ActionEnemy` raw 배열 호환 제거는 별도 Gate로 유지

---

## 22. Game 절차 전투 승격 현재 상태

- 실제 플레이 진입은 `MainMenu → Tutorial → Game`이며 Development Scene은 개발자 테스트 전용이다.
- `NormalEnemyEncounterCatalog.asset` 하나를 Game과 `Dev_ProceduralLevel`이 공유하고,
  Coordinator는 catalog와 기존 `NormalEnemyEncounterSettings.asset`에서 runtime profile·map을
  파생한다. 잘못된 데이터는 fail-closed한다.
- Game 전용 delta patcher는 기존 시스템을 보존하며 `ActionHUD`의 비활성
  `M3CardBattlePanel` 바로 앞에 `OffscreenEnemyIndicators`를 연결한다. 기존 Camera에는 없을
  때만 `AudioListener` 하나를 추가하고 indicator Image raycast를 모두 끈다.
- Boss 보상 완료 뒤 `FloorPortal → AdvanceFloor()` 정확히 1회 → Game 단일 reload → 다음
  절차 층으로 진행한다. `GameClear`와 무한 층 종료 정책은 이번 범위가 아니다.
- 집중 자동 Gate와 최종 유휴 Console 검사는 통과했다. Pipeline Console cursor
  `299959` 이후 새 error/exception은 0건이다. 전체
  EditMode·PlayMode suite와 Web 빌드·브라우저 검증은 실행하지 않았다.
- 남은 완료 Gate는 실제 Game에서 1280×720·1920×1080 indicator 위치·해제 여백·UI
  비간섭, Early/Mid/Late 전투 밀도·탄막 압박·시간 관찰, 최대 예산 성능 관측이다. 시간
  범위는 관찰값이며 자동 합격 기준이 아니다.

## 23. 카드 제거 보상 구현 tranche

| ID | 작업 | 담당자 | 선행 | 구현 상태 | 검증 상태 |
|---|---|---|---|---|---|
| CARD-REMOVE-001 | 공식 문서 8종의 시작 4슬롯·런타임 1슬롯, 12종 풀, 출처별 확률과 6종 매핑 동기화 | 이서영 | 없음 | 명세 반영 | 정적 문서 검증 |
| CARD-REMOVE-002 | 영구 덱 안정 인덱스 제거 정책과 1슬롯 하한, 1~4장 세션 진입 | 이서영 | CARD-REMOVE-001 | 구현 완료 | 기존 후보 통과, 정규화 후보 재실행 대기 |
| CARD-REMOVE-003 | 일반 15%·보스 100%·안전 상자 50%, 최대 1 제거 후보와 총기 별도 슬롯 | 이서영 | CARD-REMOVE-001 | 구현 완료 | 기존 후보 통과, 정규화 후보 재실행 대기 |
| CARD-REMOVE-004 | 최종 확인 UI, 동일 후보 취소·기술 실패 복구, 제거·완료 exactly-once transaction | 이서영 | CARD-REMOVE-002~003 | 구현 완료 | 기존 후보 통과, 정규화 후보 재실행 대기 |
| CARD-REMOVE-005 | 공식 6종 Catalog와 `weapon.pistol` 폐기, `Game.unity` 연결·완료 Gate | 이서영·민정기 | CARD-REMOVE-002~004 | 구현 완료, root-finalization 재적용 대기 | production 배선 회귀 test 작성, Unity 재실행·완료 Gate·수동 검증 대기 |

구현 순서는 공식 문서 동기화, 순수 영구 덱 규칙, 보상 생성, 보상 transaction·UI,
Unity authoring과 통합 검증 순이다. U1 문서 변경은 동작을 바꾸지 않으므로 자동·Unity
테스트를 의도적으로 실행하지 않고 정적 문서 검색만 수행한다.

정규화 후보의 `M3IntegrationContentTests`는 production
`RewardRemovalPolicy.asset`의 일반·보스·안전 상자 확률 `0.15/1.0/0.5`와
`Game.unity`의 `RewardFlowController._removalPolicy`, `_cardRemovalPanel` serialized
참조를 직접 검사한다. 이 회귀 test와 root-finalization을 포함한 현재 후보는 루트 Unity
재검증 전이므로 통과 상태로 기록하지 않는다.

## 24. 변경 이력

| 버전 | 날짜 | 변경 내용 | 작성자 |
|---|---|---|---|
| 1.6.3 | 2026-08-08 14:14 KST | 최신 main의 DUNGEON-019 미니맵 계약을 보존하고 Temple 벽 후속 작업을 DUNGEON-020으로 정합화 | 이서영 |
| 1.6.2 | 2026-08-08 14:03 KST | DUNGEON-020 사용자 Game 시각 승인과 최종 완료 상태 반영 | 이서영 |
| 1.6.1 | 2026-08-08 13:26 KST | DUNGEON-020의 Unity 자동 검증 완료와 사용자 Game 시각 판정 대기 상태 반영 | 이서영 |
| 1.6.0 | 2026-08-08 12:41 KST | DUNGEON-018 이력을 보존한 내부 장애물 콘셉트·전체 벽 identity 후속 DUNGEON-020 추가 | 이서영 |
| 1.6.0 | 2026-08-08 07:50 KST | 카드 제거 보상 최신 통합 기준 위에 DUNGEON-019 미니맵 navigation 후보와 Game 최종 authoring·검증 대기 Gate 정합화 | 이서영 |
| 1.5.3 | 2026-08-08 03:12 KST | 카드 제거 tranche와 DUNGEON-018 Temple 벽 시각 다양화 구현·검증 기록의 병합 정합 | 이서영 |
| 1.5.2 | 2026-08-07 15:39 KST | production 제거 정책 값·Game serialized 배선 회귀 test 보강과 정규화 후보 root-finalization·Unity 재검증 대기 상태 반영 | 이서영 |
| 1.5.1 | 2026-08-07 14:45 KST | CARD-REMOVE-002~005 구현과 집중 자동·Game 배선 검증 결과, 완료 Gate·수동 검증 잔여 상태 반영 | 이서영 |
| 1.5.0 | 2026-08-07 05:17 KST | 카드 제거 보상의 명세·덱 규칙·offer·transaction·UI·Unity 통합 의존 tranche와 문서 전용 검증 상태 추가 | 이서영 |
| 1.5.0 | 2026-08-07 06:42 KST | 기존 tranche와 겹치지 않는 DUNGEON-018 Temple 벽 시각 다양화 구현·검증 완료 단위 추가 | 이서영 |
| 1.4.0 | 2026-08-07 02:25 KST | 고정 Dev Scene 분업·중간 통합 단계를 폐지하고 `Game.unity` 기준 작업별 임시 Scene, 특수 하네스와 역사 기록 경계 반영 | 이서영 |
| 1.3.1 | 2026-08-06 23:38 KST | 원자적 Game 선행 preflight authoring 경로와 최종 유휴 Console 0건 확인 반영 | 이서영 |
| 1.3.0 | 2026-08-06 22:45 KST | DUNGEON-017 공용 catalog·실제 Game delta 승격·다음 층 흐름과 집중 자동 통과·잔여 수동 Gate 반영 | 이서영 |
| 1.2.1 | 2026-08-06 KST | 8~24 일반 조우 리밸런스, 전체 최대 24·예상 동시 최대 12와 30개 indicator pool 분리 반영 | 이서영 |
| 1.2.0 | 2026-08-06 KST | 5×3 일반 조우, 안전 배치·16 Seed, 원자 파동, 공유 완료 Gate와 화면 밖 꺾쇠의 의존 순서·완료 Gate 추가 | 이서영 |
| 0.1.0 | 2026-07-22 | 초기 뼈대 작성 | 이서영 |
| 0.1.1 | 2026-07-23 | 문서 정보 및 변경 이력 형식 추가 | 이서영 |
| 0.2.0 | 2026-07-24 | MVP 카드 구성을 4종·12장 시작 덱으로 확정 | 이서영 |
| 0.3.0 | 2026-07-27 | `CARD-DEMO-001`~`010` 데모 UI·상태 흐름 tranche와 구현·검증 상태, M3·M9 연결 추가 | 이서영 |
| 0.4.0 | 2026-07-27 20:15 KST | `WEAPON-CARD-001`~`004` 무기 기반 기본 공격 선행 tranche, 공동 담당과 5/8/3 액션 공격·선택 UI 후속 인계 범위 추가 | 이서영 |
| 0.4.1 | 2026-07-27 23:28 KST | `WEAPON-CARD-001`~`004` 구현 완료, 전체 EditMode·PlayMode 및 개발 Scene 검증 결과 반영 | 이서영 |
| 0.4.2 | 2026-07-27 23:45 KST | 개발 Scene 재생성으로 확대된 벽 Collider와 투명 가장자리 Sprite 회귀 수정, 전체 검증 수치 갱신 | 이서영 |
| 0.4.3 | 2026-07-28 00:02 KST | 카드 세션 첫 드로우 전 초기 셔플과 세션별 고유 Seed RNG 적용 및 전체 검증 결과 반영 | 이서영 |
| 0.4.4 | 2026-07-28 00:25 KST | Editor·Development Build용 1/2/3 임시 무기 전환, 카드 세션 입력 잠금과 검증 결과 반영 | 이서영 |
| 0.4.5 | 2026-07-28 00:48 KST | 개발 Scene의 타일맵·전투원 픽셀 아트 복구와 생성기 재발 방지 연결, 전체 검증 결과 반영 | 이서영 |
| 0.4.6 | 2026-07-28 01:11 KST | 방 사이 문 Sprite의 부모 Scale 상속과 닫힘 이동 거리 회귀 수정, 전체 검증 결과 반영 | 이서영 |
| 0.4.7 | 2026-07-28 01:25 KST | progress 문서를 날짜별 폴더로 재구성하고 같은 큰 기능의 세션 셔플·임시 무기 전환 보고서를 통합 | 이서영 |
| 0.4.8 | 2026-07-28 01:35 KST | 문서 담당자와 변경 이력을 실제 문서 수정자 기준으로 정정하고 필수 공유 대상을 분리 | 이서영 |
| 0.4.9 | 2026-07-28 15:28 KST | `CARD-DEMO-001`~`010` 구현 완료와 자동화·Scene·시각 검증 결과 및 잔여 Web·수동 Gate 반영 | 이서영 |
| 0.5.0 | 2026-07-31 17:38 KST | MVP 논리 카드 14종, 3슬롯·8장 시작 덱과 `Dev_CardGame` 버퍼 구현·통합 승격 순서 반영 | 이서영 |
| 0.5.1 | 2026-07-31 20:07 KST | `Dev_CardGame` 실제 입력·승패 자동 검증과 두 승인 해상도 시각 검증 결과 및 잔여 Gate 반영 | 이서영 |
| 0.6.0 | 2026-07-31 22:56 KST | 최신 `main` 병합 후 `Dev_Integration` 카드 HUD·8장 시작 덱 승격, 전체 회귀와 잔여 수동·엄격 3슬롯 Gate 반영 | 이서영 |
| 0.7.0 | 2026-08-01 KST | 방밀·화상 14장 시작 덱 프로필과 4슬롯 비교 플레이 tranche 반영 | 이서영 |
| 0.8.0 | 2026-08-01 16:07 KST | 13종 카드 보상 풀, 더미·보상 UI, Dev_CardGame 전용 아키타입 선택과 사용자 결정 전 U6 충돌 감사 Gate 반영 | 이서영 |
| 0.9.0 | 2026-08-02 12:35 KST | `CARD-ENEMY-001`~`009` 일반 적 카드 패턴·진행·상태·UI·통합 구현 tranche 추가 | 이서영 |
| 1.0.0 | 2026-08-04 KST | 독립 Scene의 절차적 1층 DUNGEON-001~005 tranche와 여러 층·범용 생성 제외 경계 추가 | 이서영 |
| 1.1.0 | 2026-08-04 KST | 복합 공간·거리 분위수·안개·미니맵·결정론적 fallback·UI 회귀를 DUNGEON-006~009 확장 tranche로 추가 | 이서영 |
