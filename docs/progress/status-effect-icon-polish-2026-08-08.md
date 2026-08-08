# 상태 효과 및 준비 의도 아이콘 개선 진행 기록

## 문서 정보

- 문서 상태: 구현·집중 검증·사용자 시각 검증 완료
- 버전: 1.0.0
- 큰 기능: 카드 모드 상태 효과 및 준비 의도 아이콘 개선
- 최초 작성일: 2026-08-08
- 최종 수정 시간: 2026-08-08 18:45 KST
- 담당자: 이서영
- 필수 공유 대상: 민정기
- 관련 브랜치 또는 작업 범위: `feature/status-effect-icon-polish`, Burn·Slow HUD와 Prepare 의도 아이콘 및 Slow 카드 설명

## 구현 결과

- `status.burn` HUD 아이콘을 불꽃 형태의 64×64 도트 Sprite로 교체했다.
- `status.slow` HUD와 플레이어 Slow 카드 전투 미리보기 아이콘을 족쇄 형태의 64×64 도트 Sprite로 교체했다.
- `IntentPresentationKey.Prepare` 아이콘을 고품질 도트 모래시계로 교체했다.
- 기존 PNG 경로와 `.meta` GUID, point filtering, mipmap off, PPU 100 계약을 유지했다.
- `CardModeDemoAssetBuilder` 재실행이 완성 아이콘과 기존 TMP inline Sprite Asset을 덮어쓰거나 재생성하지 않도록 보호했다.
- 할로우포인트 탄의 Slow 설명은 배경과 아이콘의 색상 대비 문제를 피하기 위해 inline Sprite를 제거하고 텍스트 전용으로 표시한다.
- Burn 설명의 inline Sprite, 상태 HUD, counter, pulse, tooltip과 플레이어 Slow 카드 전투 미리보기 Sprite는 유지했다.

## 자동 검증

- Unity: 6000.5.4f1, 주 체크아웃 `C:\UnityProject\NHNAIGameProject`
- 컴파일 상태: 최신 C#이 Unity에 import된 상태에서 `recompile` 결과 `up_to_date`, Console 컴파일 오류 없음
- EditMode `StatusEffectIconAssetTests`: 5/5 통과
- EditMode `CardEffectDescriptionGeneratorTests`: 5/5 통과
- PlayMode `M3IntegrationScenePlayModeTests.SlowCard_GeneratedPrefabRendersTextWithoutInlineStatus`: 1/1 통과
- `Game.unity`: active, loaded, dirty=false
- 전체 EditMode·PlayMode 회귀와 WebGL 빌드·브라우저 검증은 이번 단순 UI 자산·설명 범위에 포함하지 않아 미실행

## 사용자 수동 검증

- Burn 불꽃, Slow 족쇄, Prepare 모래시계의 식별성과 HUD 표시를 확인했다.
- 1920×1080 및 1280×720에서 겹침·눌림·잘림이 없음을 확인했다.
- 플레이어 Slow 상태에서 카드 전투 미리보기의 족쇄 표시를 확인했다.
- 할로우포인트 탄 설명을 최종 텍스트 전용 형태로 확인했다.

## 범위 및 보존

- Scene, Prefab, ScriptableObject, Material, Animator와 기존 아이콘 `.meta`는 변경하지 않았다.
- 중간 후보였던 `CardModeInlineStatus.png`의 Slow cell 변경은 최종 텍스트 전용 결정에서 사용하지 않으며 전달 커밋 범위에서 제외한다.
- Unity가 별도로 변경한 `Assets/Art/Fonts/NanumGothic SDF.asset`은 사용자 변경으로 보존하고 전달 커밋 범위에서 제외한다.

## 변경 이력

| 버전 | 수정 시간 | 담당자 | 변경 내용 |
|---|---|---|---|
| 1.0.0 | 2026-08-08 18:45 KST | 이서영 | 상태·의도 아이콘 교체, 생성기 보호, Slow 설명 텍스트 전용 결정과 집중·수동 검증 결과 기록 |
