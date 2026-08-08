# 카드 공격·화상 밸런스 진행 기록

## 문서 정보

- 문서 상태: 구현 및 변경 범위 중심 루트 검증 완료
- 버전: 0.1.2
- 큰 기능: 카드 공격·화상 밸런스
- 최초 작성일: 2026-08-08
- 최종 수정 시간: 2026-08-08 22:16 KST
- 담당자: 이서영
- 필수 공유 대상: 민정기
- 관련 브랜치 또는 작업 범위: `feature/card-attack-balance`, 플레이어 공격 카드 13종·공용 화상·카드 설명·Game 카탈로그

## 구현 및 데이터 결과

- 무기 기본 공격 카드의 직접 피해를 저격총/소총/화염방사기/샷건/유탄발사기/권총 순서로 `12/10/3/9/15/5`로 조정했다.
- 화염방사기 기본 공격은 대상이 직접 피해 뒤 생존한 경우 화상 1을 부여하는 기존 효과 순서를 유지한다.
- 기존 `card.snipe`의 ID와 원화는 유지하고 표시명을 `결정적 한 발`, 설명을 `신중하게 노린 한 발로 피해를 20 줍니다.`로 변경했다.
- Slow, Incendiary Round, Ignite는 카드 고유 산식 뒤 최종 배율 1.5와 내림을 적용한다. Incinerate는 소비 화상당 7 피해를 사용한다. Shield Bash와 Shield Throw는 각각 `3 + Block`, `Block × 2`를 최종 카드 피해로 사용하며, 무기 기본 공격 6종과 `card.snipe`는 확정 최종 수치와 배율 1을 사용한다.
- 최종 직접 피해 계산 순서는 카드 고유 산식과 내림 -> 카드별 최종 배율과 내림 -> Slow와 내림 -> 대상 보정·방어도·무적으로 통일했다.
- 기존 직렬화 데이터에서 `FinalDamageMultiplier`가 0이면 배율 1로 해석한다. 음수·NaN·Infinity와 정수 오버플로는 사전 검증에서 거부한다.
- 화상 공용 피해를 중첩당 2에서 3으로 조정했다. 카드 턴, 액션 시간, 플레이어, 적, 즉시 발동, 의도·HUD 예측이 `StatusEffects.BurnDamagePerStack`을 공유한다.
- 플레이 가능한 카드 19종의 설명을 실제 `Effects`에서 다시 생성했다. 복합 카드 9종의 설명은 계산에 필요한 수치·조건을 남기고 간결하게 축약했다. 방탄판 강화의 카드 전용 획득 상한은 제거하고 다음 턴 유지 설명만 표시한다.
- 권총은 저격총과 다른 확정 피해를 사용하므로 Unity가 생성한 전용 `card.basic_attack.handgun.damage` 효과 자산과 참조를 사용한다.
- 제한적 authoring 메뉴는 카드·효과·카탈로그·상태 표시 자산만 저장하며 일반·보스 보상 풀은 변경하지 않는다.

## 확정 경계값

- Shield Bash: Block `0/2/5/12` -> 피해 `3/5/8/15`, Block 유지
- Shield Throw: Block `1/2/5/12` -> 피해 `2/4/10/24`, Block 전부 소모
- Incinerate: Burn `1/2/3/4/5` -> 피해 `7/14/21/28/35`, Burn 선소모
- Incinerate Burn 5 + 플레이어 Slow 1 -> 카드 단계 35, Slow 적용 뒤 26
- Ballistic Plate Upgrade: Block 5 획득, 선언 수명 2단위, 획득 상한 없음
- Burn 3 -> 공용 Status 피해 9
- Ignite + Burn 3, 무방어 HP 100 적 -> 직접 피해 3 뒤 즉시 화상 9, HP 88

## 현재 Unity 검증

- Unity: 6000.5.4f1, Unity CLI 1.0.0-beta.3, Pipeline 0.4.0-exp.1
- 프로젝트/Editor: `C:\UnityProject\NHNAIGameProject`, 단일 연결 Editor PID 35408, `Assets/Scenes/Game.unity` 활성·loaded·dirty false, Play Mode stopped
- 컴파일: 성공, `failed=false`, 최종 상태 `up_to_date`
- Console: 최종 유휴 상태 오류 0, 경고 0
- 관련 EditMode: 11개 픽스처 166/166 통과
  - 신규 피해 산술 23, 카드 해석 28, 콘텐츠 5, 무기 콘텐츠 1, 설명 9, 상태 이상 37, 적 의도 4, 적 턴 트랜잭션 12, 화염 방패 6, 카드 프레젠테이션 20, M3 통합 콘텐츠 21
- 방패 산식 간략화 후 직접 영향 EditMode 4개 픽스처 65/65 재통과
  - 카드 해석 28, 신규 피해 산술 23, 콘텐츠 5, 설명 9
- 관련 PlayMode: 3개 픽스처 23/23 통과
  - 상태 진행 6, 카드 HUD 16, `Game.unity` 카드 밸런스·카탈로그 배선 1
- 방패 산식 간략화 후 `Game.unity` 카드 밸런스 PlayMode 1/1을 재통과했다.
- 설명 축약·소각·방탄판 조정 후 직접 영향 EditMode `MvpCardContentTests` 5/5와 `MvpCardResolutionTests` 28/28, Game PlayMode 1/1을 통과했다.
- `Game.unity` PlayMode fixture에서 여섯 무기 매핑, `결정적 한 발`, 방탄판 무상한 데이터와 설명, 방패 밀치기·던지기 수식 데이터와 설명, Incinerate Burn 5 + Slow 1 예측 26을 확인했다.
- 최초 C# 컴파일과 제한적 카드 authoring 뒤 점화 동사 불일치를 발견해 생성기 문구를 교정하고 같은 제한 메뉴로 재생성했다. 최종 컴파일 상태는 성공이며 Console 오류는 0건이다.
- 보상 자산 SHA-256은 authoring 전후 동일했다.
  - Normal: `B94DB24F92EC6F1DE86196F135A74AB5B50FCA913425273BEAEE727D4A5A1EC5`
  - Boss: `074C2C90B7B22731EE326538B042D58DFFAF78D50D85BF1704C1D5F0C551DDF4`
- `card.snipe` 원화 SHA-256은 `5B494746B8ADBEAD4BBC41B492A9BF4F7947CE75ABE55E95BAC8254A391B4637`로 유지됐다.

## 코드 리뷰 결과

- correctness, 프로젝트 규칙, 테스트, 유지보수성, 적대적 경계 관점의 읽기 전용 리뷰를 수행했다.
- 기존 `M3IntegrationContentTests`의 기본 공격 기대값 `4/7/2` 잔존을 `12/10/3`으로 교정하고 픽스처 21/21을 재검증했다.
- `CONTENT_DATA.md`의 보상 제외 문구와 콘텐츠 수량 요약에 남은 기본 공격 3종 표기를 6종으로 교정했다.
- 인계 계획에 남은 이전 수치안과 일괄 1.5배 계약을 사용자 후속 확정안으로 교정했다.
- 독립 cross-model 리뷰는 현재 Windows 환경에 필수 Bash 실행기가 없어 시작하지 못했고, 로컬 적대적 리뷰로 대체했다.
- 신규 권총 피해 자산과 신규 테스트는 현재 untracked이므로 이후 커밋 시 Unity 생성 `.meta`와 함께 명시적으로 포함해야 한다.

## 비례 검증 기준과 생략 항목

- 이번 변경은 순수 C# 규칙, Editor 생성기, ScriptableObject 수치·참조, 기존 Game 카탈로그 배선에 한정했다.
- 변경 경로 컴파일, 관련 EditMode/PlayMode, Game 씬 배선, 보상 불변, Console, 코드 리뷰를 필수 기준으로 사용했다.
- 전체 프로젝트 EditMode/PlayMode, Player/WebGL 빌드, 브라우저, 별도 해상도·시각 검토는 변경 범위에 비해 과한 검증으로 판단해 실행하지 않았다.
- 실제 전투의 처치 턴, 첫 턴 처치율, 적 화상에 대한 생존 여유는 자동 PASS 기준으로 사용하지 않았다. 이번 확정 수치는 첫 밸런스 패스이며 후속 플레이테스트에서 체감 기준으로 재조정할 수 있다.

## 남은 전달 주의사항

- 현재 변경은 커밋·push·PR을 수행하지 않은 working tree 상태다.
- 커밋 시 `card.basic_attack.handgun.damage.asset`과 `.meta`, 신규 EditMode/PlayMode 테스트와 각 `.meta`를 누락하지 않는다.
- Test Runner 또는 동적 TMP 사용으로 남은 폰트 자산 변경은 이전 사용자 WIP와 분리해 보존하며 이번 기능 변경으로 스테이징하지 않는다.

## 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 0.1.2 | 2026-08-08 22:16 KST | 이서영 | 복합 카드 9종 설명 축약, 소각 소비 화상당 7 피해, 방탄판 강화 획득 상한 제거와 최소 검증 결과 반영 |
| 0.1.1 | 2026-08-08 21:20 KST | 이서영 | 방패 밀치기·방패 던지기 산식과 설명·경계값을 사용자 확정안으로 간략화하고 영향 범위 재검증 |
| 0.1.0 | 2026-08-08 20:15 KST | 이서영 | 카드 공격 13종·화상3·설명 생성·Game 배선 구현과 비례 Unity 검증 및 리뷰 결과 기록 |
