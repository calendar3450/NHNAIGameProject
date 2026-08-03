# 카드 모드 일반 적 패턴 진행 기록

## 문서 정보

| 항목 | 내용 |
|---|---|
| 문서 상태 | 구현·검증 완료 |
| 버전 | 1.0.0 |
| 큰 기능 단위 | 카드 모드 일반 적 패턴 |
| 최초 작성일 | 2026-08-02 |
| 최종 수정 시간 | 2026-08-03 KST |
| 담당자 | 이서영 |
| 필수 공유 대상 | 민정기(플레이어 `Slow`의 액션 투사체 직접 피해 감소 및 액션 모드 회귀 검토) |
| 관련 브랜치 또는 작업 범위 | `feature/card-mode-enemy-patterns`, 승인 계획 U1-U16 |

## 1. 구현 결과

- 일반 적 11종에 적 정체성별 2~4단계 고정 순환 카드 패턴과 액션 진행과 분리된 카드 진행 커서를 추가했다.
- 패턴 전체를 카드 모드 진입 전에 검증하고, 해결 중 실패 시 live state를 원자적으로 복구하며 정상 해결 직후에만 커서를 한 번 전진시킨다.
- 모든 Block은 단일 수치·수명을 공유한다. 장기 Block은 amount를 더하고 수명을 `Max`로 연장하며, 수명 만료와 피해 흡수 presentation을 gameplay 상태와 분리했다.
- 플레이어 Burn은 적 행동 전에 발동한다. Burn 1 제거 후 같은 행동의 새 Burn 1 적용을 별개 source event로 처리한다.
- 플레이어 Slow는 직접 피해 카드와 발사 시점 액션 투사체 직접 피해를 25% 감소시키며 최소 피해를 보정하지 않는다.
- 보상 행동 창 정상 종료를 exactly-once로 집계하고, 초반 0~3회·중반 4~7회·후반 8회 이상 출현 자격 정책을 구현했다. 절차적 레벨 생성 연결은 후속 범위다.
- 실제 플레이 시작 덱은 공용 10장으로 고정하고 14장 프로필은 개발 비교용으로 보존했다.
- 다음 행동 의도에는 공격 보정 후 피해, Block, Slow/Burn, 준비 행동을 표시하고 상세 설명은 간결한 hover/focus 툴팁으로 분리했다.
- 액션 복귀 버튼의 진행도와 비활성 사유를 표시하고, 패턴 진입 실패 시 비용 없이 액션 모드로 복귀한다.

## 2. 수동 발견 교정 반영

- 청동거상, 석조현무, 저주받은 수행자, 결계 승려, 냉기 향로, 발리스타 석상을 포함한 일반 적 11종을 기존 idle sprite catalog에 연결했다.
- 플레이어 Burn이 1에서 0이 된 뒤 잔류하는 것처럼 보이던 제거·재적용 순서를 분리했다.
- Block 피해 흡수 시 별도 감소 수치 popup을 제거하고 감소 후 값만 표시한 뒤 수명 만료로 숨기도록 했다.
- 의도 툴팁을 공격·방어·준비·상태별 한 문장으로 줄였다.
- 비활성 복귀 툴팁을 pointer와 keyboard focus에서 모두 열 수 있도록 했다.
- 중앙 `CARD MODE` 제목을 제거하고 현재 턴을 좌측 상단, 에너지를 기존 아이콘 중앙에 표시했다. 최초 캡처에서 에너지 수치 대비가 부족해 흰색 수치와 어두운 outline으로 교정했다.
- 의도 고정 수치를 한 줄로 제한했다. 다단 공격은 `N × H`만 표시하고
  총합 `= T`를 제거했으며, Block은 실제 획득량 `+A`만 표시하고 결과값·상한·수명을 제거했다.
- 준비 행동은 후속 수치를 숨긴 채 의도 고정 영역에 `준비 중`을 한 줄로 표시한다.
- 신규 intent 픽셀 아트, 방패 HUD와 파괴 sprite 등은 `.agent-work/plans/2026-08-02-001-feat-card-mode-combat-hud-visual-polish-plan.md`에 후속 작업으로 분리했다.

## 2.1 카드 모드 전투 HUD 시각 개선

- 공격, 방어, 준비, Slow, Burn 의도를 각기 다른 64×64 픽셀 아트 Sprite로 catalog에 연결하고, 매핑 실패는 `?` 아이콘·빈 수치·오류 tooltip으로 안전하게 표시한다.
- 공격, 의도 방어, 정상 Block, 파손 Block은 생성한 원본 Sprite sheet에서 각각 분리한 HUD Sprite를 사용한다. 직접 공격이 Block을 일부 흡수하면서 체력까지 관통할 때만 파손 방패를 0.18초 표시하며, 상태 피해·만료·소비에는 표시하지 않는다.
- `Dev_CoreCard` 공유 HUD를 Unity Editor 생성기로 재생성해 양측 Block 방패 Sprite 참조를 확인했다. EditMode의 총량, 직접 공격 분기, 0.18초 경계 규칙 검사는 통과했다.
- 공격·방어·정상/파손 Block Sprite를 하나의 생성 원본에서 분리해 `Dev_CoreCard`와 `Dev_Integration` 모두에 연결했다. Block 수치는 방패 하단의 별도 영역으로 옮기고 상태 표기를 추가 하향해 서로 겹치지 않게 했다. `Dev_CoreCard`에는 `Shield Break Preview` 개발 버튼을 추가해 Block 5와 직접 피해 8의 관통·파손 Sprite를 즉시 수동 확인할 수 있게 했다.
- 생성 원본의 체크무늬 배경은 불투명 픽셀이어서 단색 크로마키 생성·알파 변환 원본으로 교체했다. 네 HUD Sprite의 네 모서리 알파 0을 EditMode 회귀 검사로 고정했다.
- 1024×768·1280×720·1920×1080 전체 수동 시각 Gate와 실제 PlayMode 상호작용은 이번 실행 시점에 아직 완료하지 않았다.

## 3. 코드 리뷰 결과

- correctness, project standards, testing, maintainability, adversarial 리뷰를 수행했다.
- 복합 의도 보조 상태, 비활성 버튼 keyboard focus, 런타임 Block 방어 검증, 에너지 tooltip target, Burn source 순서, tooltip ownership과 불필요한 popup 지연을 교정했다.
- 독립 validator 재검증 후 중요도 P0/P1 미해결 finding은 없다.
- 대형 클래스 분리 제안은 현재 명세 위반이 아닌 구조 개선이므로 이번 범위에서 제외했다.

## 4. 현재 Unity 검증

| 검증 | 결과 | 현재 증거 |
|---|---|---|
| 최종 컴파일 | 통과 | 최종 의도 formatter·테스트 수정 후 Unity refresh/compile 오류 0 |
| focused EditMode | 18/18 통과 | 준비 의도 delta job `c677a0070d6c41078da4ad864e1df6d8` |
| focused PlayMode | 18/18 통과 | job `41dcf595b1924f72aecabb5cefcdf52f` |
| 전체 EditMode | 878/878 통과 | job `ee3cf173963f4061b79705b210ed79cd` |
| 전체 PlayMode | 144/144 통과 | job `a5af6570f7524a82ba632ce9e0901036` |
| Console | 통과 | 테스트 후 예상 negative-test 로그를 구분하고 유휴 상태 error 0 |
| `Dev_CardGame` 참조 | 통과 | total issue 0, missing script 0, broken prefab 0 |
| `Dev_CoreCard` 참조 | 통과 | total issue 0, missing script 0, broken prefab 0 |
| `Dev_Integration` 참조 | 통과 | total issue 0, missing script 0, broken prefab 0 |
| 1280×720 HUD | 통과 | `.agent-work/evidence/dev-corecard-hd.png` |
| 1920×1080 HUD | 통과 | `.agent-work/evidence/dev-corecard-fullhd.png` |
| 다단 공격 의도 | 통과 | `.agent-work/evidence/dev-corecard-intent-single-line.png`, `2 × 2` 한 줄·총합 없음 |
| Block 의도 | 통과 | `.agent-work/evidence/dev-corecard-intent-block-gain-only.png`, `+5`만 표시 |
| 준비 의도 | 통과 | `.agent-work/evidence/dev-corecard-intent-prepare.png`, `준비 중` 한 줄 표시·후속 수치 없음 |
| Web 빌드·브라우저 | 미실행 | 사용자 미요청 및 승인 계획 제외 |

두 기준 해상도에서 중앙 제목 제거, 좌측 상단 턴, 에너지 아이콘 중앙 수치, 우측 상단 다음 의도와 카드·체력 HUD의 무겹침을 확인했다.

## 5. 현재 완료 판정

`unity-completion-gate`는 `PASS`다. 사용자가 수정 후 수동 검증으로 다음 항목의 통과를 확인했다.

1. 일반 적 11종 초상 전체 순환.
2. 성화 혼불의 Burn 1 제거 후 새 Burn 1 재적용 pulse.
3. Block 10→4 및 수명 1의 5→1→숨김 시간 순서.
4. 비활성 액션 복귀의 hover/keyboard focus 사유 툴팁.

추가로 보고된 의도 overflow, Block 수명 표기, 다단 공격 총합 표기는 formatter와 한 줄 TMP 설정으로 교정했다. 준비 행동의 `준비 중` 문구까지 현재 Play Mode 캡처에서 확인했다. commit, push, PR은 요청되지 않아 수행하지 않았다.

## 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 0.1.0 | 2026-08-02 14:19 KST | 이서영 | U1-U8 구현 사실과 U9 검증 대기 기록 |
| 0.2.0 | 2026-08-02 15:42 KST | 이서영 | 정적 코드 리뷰 수정과 Unity MCP 차단 상태 반영 |
| 0.3.0 | 2026-08-02 18:35 KST | 이서영 | Unity 컴파일, focused/full 테스트와 Scene 참조 결과 반영 |
| 0.4.0 | 2026-08-02 18:53 KST | 이서영 | 리뷰 후 불완전 검증과 당시 완료 Gate 실패 반영 |
| 0.5.0 | 2026-08-02 22:15 KST | 이서영 | 최종 878/878·144/144, 세 Scene 참조 0건, 두 해상도 캡처, 에너지 대비 교정과 수동 상호작용 잔여 Gate 반영 |
| 0.6.0 | 2026-08-02 23:25 KST | 이서영 | 사용자 수동 검증 4건 통과, 의도 한 줄·공격 총합·Block 수명/결과 표기 교정, 최종 전체 878/878·144/144와 완료 Gate PASS 반영 |
| 0.7.0 | 2026-08-02 23:45 KST | 이서영 | 준비 의도 `준비 중` 표시와 캡처, 최종 전체 878/878·144/144 및 세 Scene 참조 재검증 반영 |
| 0.8.0 | 2026-08-03 KST | 이서영 | 카드 모드 전투 HUD 시각 개선 구현 중간 결과와 현재 검증 범위를 기록 |
| 0.9.0 | 2026-08-03 KST | 이서영 | 생성 원본 Sprite sheet 실제 연결, Block 수치 하단 배치와 두 개발 Scene 회귀 검증 반영 |
| 1.0.0 | 2026-08-03 KST | 이서영 | HUD Sprite 불투명 배경을 크로마키 알파 원본으로 교체하고 투명 모서리 회귀 검사 추가 |
