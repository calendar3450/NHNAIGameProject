# 카드 모드 데모 그래픽 에셋 카탈로그 — 임시 문서

## 0. 문서 정보

| 항목 | 내용 |
|---|---|
| 문서 상태 | 신규 MVP 카드 원화 연결 완료 · 신규 총기 기본 공격 및 카드 제거 보상 원화 제작 완료, Unity 연결·시각 검증 대기 |
| 버전 | 0.8.1 |
| 최초 작성일 | 2026-07-27 |
| 최종 수정일 | 2026-08-09 23:55 KST |
| 담당자 | 이서영 |
| 기준 문서 | `CARD_MODE_DEMO_UI_FLOW_SPEC.md` 0.8.0 |
| 대상 기준 해상도 | 1920 × 1080 |
| 보조 검증 해상도 | 1280 × 720 |
| 기본 신규 에셋 경로 | `Assets/Art/UI/CardMode/` |

이 문서는 카드 모드 데모 UI 구현 전에 필요한 Sprite와 그래픽 관련 Unity 에셋을 한곳에 정의하는 임시 제작 목록이다. 실제 파일명, 크기, 용도, 재사용 여부와 Codex의 생성 가능성을 명시한다.

에셋 제작이 시작되면 이 문서의 `제작 상태`를 갱신한다. 구현 완료 사실이나 Unity 연결·검증 결과는 같은 날짜의 카드 모드 progress 문서에 별도로 기록한다.

---

## 1. 범위

### 1.1 포함

- 현재 방을 사용하는 카드 전용 1:1 전투 화면
- 플레이어·선택 적 카드 View
- 양측 체력·Block·상태 효과 HUD
- 적 의도와 행동 표시
- 카드 프레임, 비용 배지, 카드 일러스트
- 드로우·버린 더미와 목록 모달
- tooltip, 버튼, fallback 표시
- TMP 한글 Font Asset과 inline Sprite Asset
- Sprite Atlas 및 Presentation Catalog

### 1.2 제외

- 액션 모드 전용 Sprite와 탄막 에셋
- 신규 플레이어·적 캐릭터 원화 또는 애니메이션
- 별도 카드 전투 배경 일러스트
- 사운드와 음악
- Scene·Prefab·코드 구현
- 최종 출시용 로고와 브랜딩

현재 방과 기존 월드 오브젝트는 이동하지 않고 정지·암전한다. 따라서 별도의 1920 × 1080 카드 전투 배경은 만들지 않는다.

---

## 2. 생성 가능성 등급

| 등급 | 이 문서에서의 의미 |
|---|---|
| **Best** | 공식 이미지 생성 skill, Unity MCP 또는 기존 프로젝트 에셋 재사용만으로 생성·가공·연결할 수 있다. |
| **Good** | 생성은 가능하지만 정확한 픽셀 크기, 투명 가장자리, 9-slice, atlas 또는 스타일 통일을 위해 로컬 후처리·CLI·Unity Editor 설정이 추가로 필요하다. |
| **Impossible** | 화면 캡처 반복, 불안정한 시각 추정, 커널·네트워크 수준의 별도 구현이 필수여서 신뢰성 있게 제공할 수 없다. |

등급은 미술 품질의 우열이 아니라 현재 Codex 도구로 제작 파이프라인을 수행할 수 있는지를 뜻한다.

---

## 3. 공통 제작 및 Import 규격

### 3.1 시각 방향

- 기존 캐릭터·환경의 저해상도 pixel-art 스타일을 기준으로 한다.
- UI는 어두운 청회색 패널을 기반으로 하고 체력, Block, 비용, 위험 상태만 고채도 색으로 구분한다.
- 텍스트를 bitmap 안에 굽지 않는다. 모든 한글과 숫자는 TMP로 표시한다.
- emoji, Unicode 기호, Unity 기본 UI Sprite는 최종 데모 에셋으로 사용하지 않는다.

#### 3.1.1 공통 색상 토큰

다음 색상은 카드 모드 데모 UI와 모든 카드 원화가 함께 사용하는 기준값이다. 별도 합의 전까지 HEX 값을 임의로 변형하지 않으며, Unity 색상 설정에도 같은 sRGB 값을 사용한다.

| 요소 | 토큰 | HEX | RGB | 적용 역할 |
|---|---|---|---|---|
| 외곽선 색상 | `Outline` | `#151A24` | 21, 26, 36 | 카드, 아이콘, 패널과 주요 실루엣의 최외곽선 |
| 패널 기본색 | `PanelBase` | `#283244` | 40, 50, 68 | 카드 프레임, tooltip, modal의 주 표면 |
| 패널 밝은 면 색상 | `PanelLight` | `#3B4A62` | 59, 74, 98 | 위·왼쪽 면과 선택·hover 전 단계의 밝은 면 |
| 패널 그림자 색상 | `PanelShadow` | `#1C2330` | 28, 35, 48 | 아래·오른쪽 면, 홈과 내부 그림자 |
| 체력 색상 | `Health` | `#D94A4A` | 217, 74, 74 | 체력 fill과 체력 피해 숫자 |
| Block 색상 | `Block` | `#4FA3C7` | 79, 163, 199 | 방패 프레임, Block 수치와 흡수 숫자 |
| 금색 강조색 | `GoldAccent` | `#E6B84A` | 230, 184, 74 | 카드 비용, 중요 선택선과 희소 강조 |
| 위험 색상 | `Danger` | `#FF6B4A` | 255, 107, 74 | 공격 의도, 경고와 치명적 위험 강조 |
| Buff 프레임 색상 | `BuffFrame` | `#4EBF78` | 78, 191, 120 | 이로운 효과 아이콘의 공용 프레임 |
| Debuff 프레임 색상 | `DebuffFrame` | `#9B5DE5` | 155, 93, 229 | 해로운 효과 아이콘의 공용 프레임 |

- 카드 일러스트는 장면 표현을 위해 보조색을 사용할 수 있지만, 주요 실루엣 외곽선은 `Outline`을 우선 사용한다.
- `ui_card_back.png`는 `PanelBase`, `PanelLight`, `PanelShadow`, `Outline`, `GoldAccent`만으로 1차 시안을 만든다.
- 밝기 상태는 원본 bitmap을 여러 장 만들지 않고 Unity tint로 처리한다. 원본 색상 토큰은 normal 상태를 뜻한다.
- 색각 구분을 색상 하나에 의존하지 않는다. 체력은 막대, Block은 방패, Buff와 Debuff는 서로 다른 프레임 실루엣을 함께 사용한다.

#### 3.1.2 외곽선과 모서리 픽셀 규칙

기본 외곽선은 **최종 표시 기준 2px**의 단색 hard edge다. anti-alias, 반투명 외곽선, blur와 sub-pixel 선은 사용하지 않는다.

| 원본 종류 | 원본 기준 외곽선 | 축소 후 목표 |
|---|---:|---:|
| 512×336 카드 일러스트 | 주요 피사체 5px | 카드 표시에서 약 2px |
| 256×384 카드 프레임 | 2px | 2px |
| 192×256 카드 뒷면·더미 | 4px | 96×128 표시에서 2px |
| 64×64 상태·의도 아이콘 | 2px | 48px 표시에서 1~2px |
| 9-slice 패널 | 최외곽 2px | 확대 후에도 2px 유지 |

카드 프레임, 카드 뒷면과 직사각형 패널의 모서리는 둥근 곡선 대신 **2단 계단형 컷**을 사용한다. 크기에 따라 전체형과 축소형 중 하나만 적용한다.

```text
전체형 좌상단 원본 픽셀 마스크
0~3행 : 왼쪽 8px 투명
4~7행 : 왼쪽 4px 투명
8행~  : 왼쪽 0px 투명

축소형 좌상단 원본 픽셀 마스크
0~1행 : 왼쪽 4px 투명
2~3행 : 왼쪽 2px 투명
4행~  : 왼쪽 0px 투명
```

- 우상단·좌하단·우하단은 위 패턴을 수평·수직 대칭한다.
- 전체형 적용 ID: `HUD-001`, `CARDART-001`, `CARDART-002`, `COMMON-001`~`003`, `COMMON-005`, `COMMON-006`, `COMMON-010`, `COMMON-011`.
- 축소형 적용 ID: `HUD-003`~`006`, `COMMON-008`, `COMMON-009`.
- 그 밖의 원형·방패형·고유 실루엣 아이콘에는 직사각형 모서리 패턴을 적용하지 않는다.
- 전체형 9-slice는 코너 영역을 최소 8×8px, 축소형은 최소 4×4px로 보존하고 계단형 컷을 stretch 영역에 포함하지 않는다.
- `art_card_*.png`는 불투명 직사각형으로 납품해도 된다. 카드 프레임의 artwork mask가 모서리를 자르므로 일러스트 자체에는 계단형 alpha가 필요하지 않다.
- `ui_card_back.png`에는 위 계단형 alpha와 4px 원본 외곽선을 직접 적용한다.

### 3.2 신규 UI Sprite Import

| 항목 | 기본값 |
|---|---|
| Texture Type | Sprite (2D and UI) |
| Sprite Mode | Single, sheet만 Multiple |
| Pixels Per Unit | UI 100, 기존 월드 Sprite는 현재 20 유지 |
| Filter Mode | Point |
| Generate Mip Maps | Off |
| Compression | None |
| Mesh Type | Full Rect |
| Alpha Is Transparency | On |
| Wrap Mode | Clamp |
| Color Space | sRGB |

### 3.3 크기 해석

- `파일 크기`는 저장되는 bitmap의 pixel 크기다.
- `표시 크기`는 1920 × 1080 Canvas 기준 권장 크기다.
- 9-slice 에셋은 고정 표시 크기가 아니라 최소 기준 크기와 border를 정의한다.
- 카드 일러스트는 512 × 336으로 제작하고 카드 안에서는 약 200 × 131로 축소 표시한다.

### 3.4 투명 배경

- 아이콘, 프레임, pile, 효과 Sprite는 PNG alpha가 필수다.
- 카드 일러스트는 카드 창 안을 완전히 채우므로 불투명 PNG도 허용한다.
- 단순 불투명 pixel-art 대상은 이미지 생성 skill의 chroma-key 제거 경로로 제작 가능하다.
- 반투명 glow는 chroma-key보다 alpha gradient가 정확해야 하므로 로컬 후처리 또는 결정적 그래픽 제작을 사용한다.

### 3.5 사용자 제작 에셋 소유권과 인계 규격

다음 8개 이미지는 **사용자가 ComfyUI로 직접 생성**하고 지정 경로에 저장한다. Codex는 사용자의 별도 재생성 요청 없이 이 파일을 생성하거나 덮어쓰지 않으며, 전달 후 크기·alpha·색상·Unity Import와 실제 표시 결과만 검증한다.

| ID | 파일명 | 제작 주체 | 저장 경로 | 필수 인계 조건 |
|---|---|---|---|---|
| CARDART-005 | `art_card_basic_attack_pistol.png` | 사용자 (ComfyUI) | `Assets/Art/UI/CardMode/Cards/Artwork/` | 512×336, 글자 없음, 권총 단발 행동이 축소 후에도 식별됨 |
| CARDART-006 | `art_card_basic_defense.png` | 사용자 (ComfyUI) | `Assets/Art/UI/CardMode/Cards/Artwork/` | 512×336, 글자 없음, 방패·방어 행동이 명확함 |
| CARDART-007 | `art_card_extra_draw.png` | 사용자 (ComfyUI) | `Assets/Art/UI/CardMode/Cards/Artwork/` | 512×336, 글자 없음, 카드 추가 획득 의미가 명확함 |
| CARDART-008 | `art_card_slow.png` | 사용자 (ComfyUI) | `Assets/Art/UI/CardMode/Cards/Artwork/` | 512×336, 글자 없음, 둔화 상태 아이콘과 시각 언어가 연결됨 |
| CARDART-009 | `art_card_missing.png` | 사용자 (ComfyUI) | `Assets/Art/UI/CardMode/Cards/Artwork/` | 512×336, 글자 없음, 정상 원화로 오인되지 않는 fallback |
| CARDART-010 | `art_card_basic_attack_rifle.png` | 사용자 (ComfyUI) | `Assets/Art/UI/CardMode/Cards/Artwork/` | 512×336, 글자 없음, 소총의 강한 사격이 명확함 |
| CARDART-011 | `art_card_basic_attack_flamethrower.png` | 사용자 (ComfyUI) | `Assets/Art/UI/CardMode/Cards/Artwork/` | 512×336, 글자 없음, 화염 분사와 화상 의미가 명확함 |
| COMMON-001 | `ui_card_back.png` | 사용자 (ComfyUI) | `Assets/Art/UI/CardMode/Common/` | 192×256 RGBA, 2단 계단형 alpha, 원본 4px 외곽선 |

공통 인계 조건:

- PNG, sRGB, 지정 크기 그대로 저장하고 파일명 대소문자를 유지한다.
- 카드 일러스트에는 카드명·비용·효과 설명을 넣지 않는다.
- 피사체의 얼굴, 무기, 방패 등 핵심 정보는 가장자리 24px 안전 영역 안쪽에 둔다.
- 200×131 축소본에서 피사체와 행동이 식별되어야 한다.
- 첫 style sample은 `art_card_basic_attack_pistol.png`와 `ui_card_back.png`로 한다. 두 파일의 검수 후 같은 토큰과 외곽선 규칙을 나머지 6개 카드 일러스트에 적용한다.
- 검수 과정에서 팔레트를 변경하면 이 문서의 버전을 먼저 올리고, 이미 제작된 사용자 에셋을 동일 버전으로 함께 맞춘다.

### 3.6 Codex 제작 신규 MVP 카드 원화 규격

다음 10개 이미지는 기존 사용자 제작 에셋을 덮어쓰지 않는 별도 신규 원화다. 공식 이미지 생성 도구로 각 카드를 개별 생성하고, 중앙 32:21 crop과 nearest-neighbor resize를 거쳐 정확히 512×336 PNG로 저장한다.

| ID | 카드 ID | 카드명 | 파일명 | 축소 후 식별되어야 하는 핵심 행동 |
|---|---|---|---|---|
| CARDART-012 | `card.snipe` | 저격 | `art_card_snipe.png` | 조준경 너머의 정밀 사격과 단일 표적 |
| CARDART-013 | `card.flame_shield` | 화염 방패 | `art_card_flame_shield.png` | 불꽃에 감싸인 방패와 방어 반격 |
| CARDART-014 | `card.shield_bash` | 방패 밀치기 | `art_card_shield_bash.png` | 방패로 적을 강하게 밀치는 근접 충돌 |
| CARDART-015 | `card.shield_throw` | 방패 던지기 | `art_card_shield_throw.png` | 회전하며 날아가는 방패와 원거리 타격 |
| CARDART-016 | `card.titanium_shield` | 티타늄 방패 | `art_card_titanium_shield.png` | 중량감 있는 금속 방패를 세운 강화 방어 |
| CARDART-017 | `card.ballistic_plate_upgrade` | 방탄판 강화 | `art_card_ballistic_plate_upgrade.png` | 방탄판을 장착·보강하는 강화 행동 |
| CARDART-018 | `card.incendiary_round` | 소이탄 | `art_card_incendiary_round.png` | 탄환 충돌과 동시에 번지는 화염 |
| CARDART-019 | `card.fuel_injection` | 연료 투입 | `art_card_fuel_injection.png` | 연료 주입으로 화염 장비를 증폭하는 행동 |
| CARDART-020 | `card.ignite` | 점화 | `art_card_ignite.png` | 이미 묻은 연료나 불씨를 즉시 점화하는 행동 |
| CARDART-021 | `card.incinerate` | 소각 | `art_card_incinerate.png` | 대상을 집어삼키는 결정적 고열 화염 |

공통 제작 조건:

- 512×336, sRGB PNG, 불투명 허용, 카드명·비용·효과 문구·워터마크·UI 프레임 없음.
- 장면형 액션 구도를 사용하고 단일 상징물만 중앙에 놓은 아이콘형 구도는 사용하지 않는다.
- 핵심 피사체와 행동은 가장자리 24px 안전 영역 안에 두고 약 200×131 축소본에서도 서로 구분되어야 한다.
- 기존 `art_card_basic_attack_pistol.png`, `art_card_basic_defense.png`, `art_card_basic_attack_flamethrower.png`를 스타일 참조로 사용하되 복제하거나 덮어쓰지 않는다.
- 주요 실루엣은 원본 기준 약 5px의 단단한 `Outline` 외곽선을 사용하고 blur 또는 sub-pixel 선을 사용하지 않는다.
- 첫 스타일 기준은 `art_card_shield_bash.png`와 `art_card_incendiary_round.png`다. 두 원화가 각각 방밀·화상 계열의 시각 언어를 확정한 뒤 나머지 8종을 제작한다.
- 중앙 crop이 24px 안전 영역이나 핵심 행동을 훼손하면 수동 편향 crop으로 보정하지 않고 해당 이미지를 한 번 재생성한다.
- 10종을 섞은 blind contact sheet에서 카드 행동을 모두 정확히 식별하고 혼동 쌍이 없어야 한다.

### 3.7 Codex 제작 신규 총기 기본 공격 원화 규격

다음 3개 이미지는 신규 총기 기본 공격 카드의 전용 원화다. 3.6과 같은 Import·후처리 규격을 사용하되, 축소 상태에서 무기 실루엣과 공격 방식이 서로 즉시 구분되어야 한다.

| ID | 카드 ID | 카드명 | 파일명 | 축소 후 식별되어야 하는 핵심 행동 |
|---|---|---|---|---|
| CARDART-022 | `card.basic_attack.shotgun` | 산탄총 기본 공격 | `art_card_basic_attack_shotgun.png` | 짧은 총열의 산탄총과 넓게 퍼지는 다수 탄환 |
| CARDART-023 | `card.basic_attack.sniper` | 저격총 기본 공격 | `art_card_basic_attack_sniper.png` | 긴 조준경 저격총과 좁고 강한 단일 탄도 |
| CARDART-024 | `card.basic_attack.grenade_launcher` | 유탄 발사기 기본 공격 | `art_card_basic_attack_grenade_launcher.png` | 굵은 유탄 발사기, 비행 유탄과 범위 폭발 |

- 세 원화는 각각 512×336, 글자·워터마크·UI 프레임 없음, Point 필터 기준으로 제작한다.
- 산탄·정밀 단발·폭발 범위라는 공격 방식이 200×131 축소본에서도 혼동되지 않아야 한다.
- 기존 권총·소총·화염 방사 기본 공격 원화를 덮어쓰거나 공유하지 않는다.

---

## 4. 기존 재사용 에셋

새 그림을 생성하지 않고 현재 프로젝트 파일을 그대로 사용한다.

| ID | 논리 이름 | 기존 파일 | 파일/프레임 크기 | 권장 표시 크기 | 역할 | 제작 상태 | 생성 가능성 |
|---|---|---|---:|---:|---|---|---|
| REUSE-001 | `card_player_idle` | `Assets/Art/Sprites/Soldier/soldier_idle_side_sheet.png` | 80×20 / 20×20 | 200~280px 높이 | 좌측 플레이어 대표 idle. 필요 시 `flipX`로 우측을 향하게 함 | 존재 | **Best** |
| REUSE-002 | `card_enemy_watcher_idle` | `Assets/Art/Sprites/Enemies/watcher_core_idle_sheet.png` | 64×16 / 16×16 | 180~240px 높이 | 소형 선택 적 카드 View | 존재 | **Best** |
| REUSE-003 | `card_enemy_golem_idle` | `Assets/Art/Sprites/Enemies/golem_turret_idle_sheet.png` | 96×24 / 24×24 | 220~300px 높이 | 중형 선택 적 카드 View | 존재 | **Best** |
| REUSE-004 | `card_enemy_boss_idle` | `Assets/Art/Sprites/Enemies/boss_idol_idle_sheet.png` | 128×32 / 32×32 | 260~360px 높이 | 보스 선택 적 카드 View | 존재 | **Best** |
| REUSE-005 | `card_character_shadow` | `Assets/Art/Sprites/Soldier/shadow_blob.png` | 16×6 | 캐릭터 폭의 60~80% | 카드 전용 캐릭터 접지 그림자 | 존재 | **Best** |
| REUSE-006 | `card_room_floor` | `Assets/Art/Sprites/Environment/temple_floor_sheet.png` | 120×20 / 20×20 tile | 현재 방 크기에 맞춤 | 현재 방 바닥의 실제 데모 Sprite | 존재·Scene 연결 완료 | **Good** |
| REUSE-007 | `card_room_wall` | `Assets/Art/Sprites/Environment/temple_wall_sheet.png` | 120×20 / 20×20 tile | 현재 방 크기에 맞춤 | 현재 방 벽의 실제 데모 Sprite | 존재·Scene 연결 완료 | **Good** |
| REUSE-008 | `card_room_door` | `Assets/Art/Sprites/Environment/temple_door.png` | 20×120 | 현재 출입구 크기에 맞춤 | 현재 방 식별 요소 | 존재·Scene 연결 완료 | **Good** |
| REUSE-009 | `font_korean_main` | `Assets/Art/Fonts/NanumGothic-Regular.ttf` | vector font | TMP 크기별 사용 | 한글 원본 Font | 존재 | **Best** |
| REUSE-010 | `font_korean_sdf` | `Assets/Art/Fonts/NanumGothic SDF.asset` | 1024×1024 atlas | TMP 크기별 사용 | 기존 한글 UI용 TMP Font Asset | 존재·데모에서는 전용 Font로 대체 | **Good** |

`NanumGothic SDF.asset`은 Dynamic 모드지만 현재 사전 등록된 한글이 제한적이다. 데모 전체 문구의 glyph가 Web에서도 깨지지 않도록 정적 atlas를 보강하거나 검증된 Dynamic 정책을 확정해야 한다.

현재 `Dev_Integration.unity`의 방 바닥·벽·문은 위 temple Sprite가 아니라 Unity 내장 사각형 기반 표시를 사용한다. 따라서 REUSE-006~008은 “파일이 존재한다”는 의미의 재사용 후보이며, 그래픽 완료를 위해서는 개발 Scene의 실제 방 View에 연결하고 시각 검증해야 한다.

---

## 5. 신규 필수 Sprite

### 5.1 전투원 프레임과 체력·Block HUD

기본 경로: `Assets/Art/UI/CardMode/Hud/`

| ID | 파일명 | 파일 크기 | 표시 크기 | 9-slice / Alpha | 역할 | 제작 상태 | 생성 가능성 |
|---|---|---:|---:|---|---|---|---|
| HUD-001 | `ui_cardmode_combatant_frame.png` | 128×128 | 300×360 | L/R/T/B 16 / alpha | 양측 카드 View 공용 프레임. 플레이어·적 색상은 tint로 구분 | 제작·연결 완료 | **Good** |
| HUD-003 | `ui_cardmode_health_bg.png` | 64×16 | 320×40 | L/R 8, T/B 4 / alpha | 체력바 어두운 배경 | 제작·연결 완료 | **Good** |
| HUD-004 | `ui_cardmode_health_fill.png` | 64×16 | 최대 304×24 | L/R 8, T/B 4 / alpha | 붉은 체력 fill | 제작·연결 완료 | **Good** |
| HUD-005 | `ui_cardmode_health_frame.png` | 64×16 | 320×40 | L/R 8, T/B 4 / alpha | 양측 체력바 외곽선 | 제작·연결 완료 | **Good** |
| HUD-006 | `ui_cardmode_block_frame.png` | 96×24 | 352×56 | L/R 12, T/B 6 / alpha | 체력바를 감싸는 Block 방패 | 제작·연결 완료 | **Good** |
| HUD-007 | `ui_cardmode_block_glow.png` | 384×96 | 384×96 | 고정 / alpha gradient | Block 생성·추가·흡수 강조 | 제작·연결 완료 | **Good** |
| HUD-008 | `ui_cardmode_status_buff_frame.png` | 72×72 | 48×48 | 고정 / alpha | Buff 아이콘 보조 프레임 | 제작·연결 완료 | **Good** |
| HUD-009 | `ui_cardmode_status_debuff_frame.png` | 72×72 | 48×48 | 고정 / alpha | Debuff 아이콘 보조 프레임 | 제작·연결 완료 | **Good** |

체력 수치, Block `+N/-N`, 체력 피해 `-N`은 TMP로 표시하므로 숫자 bitmap은 만들지 않는다.

### 5.2 적 의도와 상태 효과 아이콘

기본 경로: `Assets/Art/UI/CardMode/Icons/`

| ID | 파일명 | 파일 크기 | 표시 크기 | Alpha | 역할 | 제작 상태 | 생성 가능성 |
|---|---|---:|---:|---|---|---|---|
| ICON-001 | `icon_intent_attack.png` | 64×64 | 48~64px | 필수 | 칼 형태 공격 의도 | 제작·연결 완료 | **Good** |
| ICON-002 | `icon_intent_defense.png` | 64×64 | 48~64px | 필수 | 방패 형태 방어 의도 | 제작·연결 완료 | **Good** |
| ICON-003 | `icon_intent_harmful.png` | 64×64 | 48~64px | 필수 | 해로운 효과 의도 fallback | 제작·연결 완료 | **Good** |
| ICON-004 | `icon_intent_beneficial.png` | 64×64 | 48~64px | 필수 | 이로운 효과 의도 fallback | 제작·연결 완료 | **Good** |
| ICON-006 | `icon_status_slow.png` | 64×64 | HUD 48px, inline 24~32px | 필수 | 둔화 HUD·의도·카드 설명 공용 원본 | 제작·연결 완료 | **Good** |
| ICON-007 | `icon_status_burn.png` | 64×64 | HUD 48px, inline 24~32px | 필수 | 화상 HUD·카드 설명 공용 원본 | 제작·연결 완료 | **Good** |
| ICON-009 | `icon_energy.png` | 64×64 | 40~48px | 필수 | 카드 비용·현재 에너지 공용 표식 | 제작·연결 완료 | **Good** |

복합 의도용 별도 bitmap은 만들지 않는다. 관련 의도 아이콘을 UI에서 나란히 조합한다.
잘못된 의도·상태 매핑은 범주별 fallback을 따로 만들지 않고 `COMMON-012` 공용 누락 아이콘과 Buff/Debuff 프레임을 조합한다.

### 5.3 카드 프레임과 일러스트

기본 경로:

- UI: `Assets/Art/UI/CardMode/Cards/`
- 일러스트: `Assets/Art/UI/CardMode/Cards/Artwork/`

| ID | 파일명 | 파일 크기 | 표시 크기 | Alpha | 역할 | 제작 상태 | 생성 가능성 |
|---|---|---:|---:|---|---|---|---|
| CARDART-001 | `ui_card_frame_common.png` | 256×384 | 기본 256×384 | 필수 | 모든 데모 카드 공용 프레임 | 제작·연결 완료 | **Good** |
| CARDART-002 | `ui_card_description_panel.png` | 64×32 | 약 192×96 | 필수, border 8 | 카드 효과 설명 배경 | 제작·연결 완료 | **Good** |
| CARDART-003 | `ui_card_cost_badge.png` | 64×64 | 48×48 | 필수 | 비용 숫자 배경 | 제작·연결 완료 | **Good** |
| CARDART-005 | `art_card_basic_attack_pistol.png` | 512×336 | 200×131 | 불투명 허용 | 권총 사격 카드 필수 일러스트 | 사용자 제작·연결 완료 | **Good** |
| CARDART-006 | `art_card_basic_defense.png` | 512×336 | 200×131 | 불투명 허용 | 기본 방어 카드 필수 일러스트 | 사용자 제작·연결 완료 | **Good** |
| CARDART-007 | `art_card_extra_draw.png` | 512×336 | 200×131 | 불투명 허용 | 추가 드로우 카드 필수 일러스트 | 사용자 제작·연결 완료 | **Good** |
| CARDART-008 | `art_card_slow.png` | 512×336 | 200×131 | 불투명 허용 | 둔화 카드 필수 일러스트 | 사용자 제작·연결 완료 | **Good** |
| CARDART-009 | `art_card_missing.png` | 512×336 | 200×131 | 불투명 허용 | Artwork 누락 개발용 fallback | 사용자 제작·fallback 연결 완료 | **Good** |
| CARDART-010 | `art_card_basic_attack_rifle.png` | 512×336 | 200×131 | 불투명 허용 | 소총 사격 카드 필수 일러스트 | 사용자 제작·연결 완료 | **Good** |
| CARDART-011 | `art_card_basic_attack_flamethrower.png` | 512×336 | 200×131 | 불투명 허용 | 화염 방사 카드 필수 일러스트 | 사용자 제작·연결 완료 | **Good** |
| CARDART-012 | `art_card_snipe.png` | 512×336 | 손패 194×126 / 모달 128×84 | 불투명 허용 | 저격 전용 원화 | Codex 제작·연결 완료 | **Good** |
| CARDART-013 | `art_card_flame_shield.png` | 512×336 | 손패 194×126 / 모달 128×84 | 불투명 허용 | 화염 방패 전용 원화 | Codex 제작·연결 완료 | **Good** |
| CARDART-014 | `art_card_shield_bash.png` | 512×336 | 손패 194×126 / 모달 128×84 | 불투명 허용 | 방패 밀치기 전용 원화 | Codex 제작·연결 완료 | **Good** |
| CARDART-015 | `art_card_shield_throw.png` | 512×336 | 손패 194×126 / 모달 128×84 | 불투명 허용 | 방패 던지기 전용 원화 | Codex 제작·연결 완료 | **Good** |
| CARDART-016 | `art_card_titanium_shield.png` | 512×336 | 손패 194×126 / 모달 128×84 | 불투명 허용 | 티타늄 방패 전용 원화 | Codex 제작·연결 완료 | **Good** |
| CARDART-017 | `art_card_ballistic_plate_upgrade.png` | 512×336 | 손패 194×126 / 모달 128×84 | 불투명 허용 | 방탄판 강화 전용 원화 | Codex 제작·연결 완료 | **Good** |
| CARDART-018 | `art_card_incendiary_round.png` | 512×336 | 손패 194×126 / 모달 128×84 | 불투명 허용 | 소이탄 전용 원화 | Codex 제작·연결 완료 | **Good** |
| CARDART-019 | `art_card_fuel_injection.png` | 512×336 | 손패 194×126 / 모달 128×84 | 불투명 허용 | 연료 투입 전용 원화 | Codex 제작·연결 완료 | **Good** |
| CARDART-020 | `art_card_ignite.png` | 512×336 | 손패 194×126 / 모달 128×84 | 불투명 허용 | 점화 전용 원화 | Codex 제작·연결 완료 | **Good** |
| CARDART-021 | `art_card_incinerate.png` | 512×336 | 손패 194×126 / 모달 128×84 | 불투명 허용 | 소각 전용 원화 | Codex 제작·연결 완료 | **Good** |
| CARDART-022 | `art_card_basic_attack_shotgun.png` | 512×336 | 손패 194×126 / 제거 카드 224×336 | 불투명 허용 | 산탄총 기본 공격 전용 원화 | Codex 제작 완료·Unity 연결 대기 | **Good** |
| CARDART-023 | `art_card_basic_attack_sniper.png` | 512×336 | 손패 194×126 / 제거 카드 224×336 | 불투명 허용 | 저격총 기본 공격 전용 원화 | Codex 제작 완료·Unity 연결 대기 | **Good** |
| CARDART-024 | `art_card_basic_attack_grenade_launcher.png` | 512×336 | 손패 194×126 / 제거 카드 224×336 | 불투명 허용 | 유탄 발사기 기본 공격 전용 원화 | Codex 제작 완료·Unity 연결 대기 | **Good** |
| REWARDART-001 | `art_reward_card_removal.png` | 512×336 | 보상 CardView 원화 영역 194×126 | 불투명 허용 | 카드 한 장이 붉은 디지털 입자로 분해되는 카드 제거 보상 전용 원화 | Codex 제작 완료·Unity Import 및 실제 보상 연결 검증 대기 | **Good** |

논리 카드 14종과 무기별 세션 확장을 합친 실제 플레이 원화 대상은 19종이다.
기존 6종과 신규 MVP 10종은 전용 원화가 연결되어 있으며, 신규 총기 기본 공격 3종은 본 작업에서 연결한다.
공용 기본 공격 슬롯 `card.slot.basic_attack`과 레거시 `card.basic_attack`은
직접 플레이 원화 대상이 아니므로 연결하지 않는다. 카드 타입별 프레임은
필수가 아니며 공용 프레임 tint로 대체한다.

`REWARDART-001`은 특정 `CardData` 원화가 아니며
`Assets/Resources/Sprites/Rewards/`에서 카드 제거 보상 슬롯이 공용으로 로드한다.
글자·숫자·UI 프레임을 포함하지 않고 194×126 축소 상태에서도 카드 영구 제거 의미가 식별되어야 한다.

### 5.4 더미, tooltip과 모달

기본 경로: `Assets/Art/UI/CardMode/Common/`

| ID | 파일명 | 파일 크기 | 표시 크기 | 9-slice / Alpha | 역할 | 제작 상태 | 생성 가능성 |
|---|---|---:|---:|---|---|---|---|
| COMMON-001 | `ui_card_back.png` | 192×256 | 96×128 | 고정 / alpha | 드로우 더미 카드 뒷면 | 사용자 제작·연결 완료 | **Good** |
| COMMON-002 | `ui_pile_discard.png` | 192×256 | 96×128 | 고정 / alpha | 흐트러진 버린 카드 더미 | 제작·연결 완료 | **Good** |
| COMMON-003 | `ui_pile_empty.png` | 192×256 | 96×128 | 고정 / alpha | 빈 더미 outline | 제작·연결 완료 | **Good** |
| COMMON-005 | `ui_tooltip_panel.png` | 96×96 | 240~420px 가변 | border 16 / alpha | 상태·의도·더미 공용 tooltip | 제작·연결 완료 | **Good** |
| COMMON-006 | `ui_modal_panel.png` | 128×128 | 최대 760×720 | border 24 / alpha | 더미 카드 목록 모달 | 제작·연결 완료 | **Good** |
| COMMON-007 | `icon_modal_close.png` | 48×48 | 32×32 | 고정 / alpha | 모달 닫기 버튼 | 제작·연결 완료 | **Good** |
| COMMON-008 | `ui_scroll_track.png` | 16×64 | 16×가변 | 세로 border 6 / alpha | 카드 목록 scrollbar track | 제작·연결 완료 | **Good** |
| COMMON-009 | `ui_scroll_thumb.png` | 16×32 | 16×가변 | 세로 border 6 / alpha | 카드 목록 scrollbar thumb | 제작·연결 완료 | **Good** |
| COMMON-010 | `ui_turn_end_button.png` | 128×64 | 160×72 | border 16 / alpha | 턴 종료 버튼 normal 상태 | 제작·연결 완료 | **Good** |
| COMMON-011 | `ui_action_popup_panel.png` | 96×48 | 320×96 | border 12 / alpha | 적 행동 표시용 popup 배경 | 제작·연결 완료 | **Good** |
| COMMON-012 | `icon_missing_asset.png` | 64×64 | 용도별 32~64px | 필수 | Sprite 누락 개발용 fallback | 제작·연결 완료 | **Good** |

턴 종료 버튼의 hover·pressed·disabled는 별도 bitmap 4장을 만들기보다 하나의 9-slice Sprite와 색상·밝기 상태로 표현한다.

### 5.5 선택적 polish Sprite

다음 항목은 기능 완료에 필수는 아니며 일정이 허용될 때 추가한다.

| ID | 파일명 | 파일 크기 | 역할 | 제작 상태 | 생성 가능성 |
|---|---|---:|---|---|---|
| POLISH-001 | `fx_cardmode_attack_slash_sheet.png` | 384×64, 64×64 × 6 | 공격 impact slash | 선택 | **Good** |
| POLISH-002 | `fx_cardmode_hit_spark_sheet.png` | 384×64, 64×64 × 6 | 체력 피해 impact spark | 선택 | **Good** |
| POLISH-003 | `ui_debug_panel.png` | 64×64, border 12 | Debug HUD 가독성 배경 | 선택 | **Good** |
| POLISH-004 | `ui_pile_hover_glow.png` | 224×288 | 더미 hover의 추가 glow. 기본 hover는 scale·tint로 처리 가능 | 선택 | **Good** |
| POLISH-005 | `ui_card_hover_glow.png` | 288×416 | 카드 hover의 추가 glow. 필수 상승·1.15배 동작에는 불필요 | 선택 | **Good** |

---

## 6. Sprite가 필요하지 않은 연출

다음 표현은 새 bitmap 없이 코드와 기존 Sprite로 구현한다.

| 표현 | 구현 방식 | 별도 에셋 필요 여부 | Codex 처리 가능성 |
|---|---|---|---|
| 현재 방 암전 | 전체 화면 검정 `Image` alpha 또는 카메라 overlay | 불필요 | **Best** |
| 캐릭터 흔들림 | 카드 전용 View Transform 위치 애니메이션 | 불필요 | **Best** |
| 붉은 flash | `Image.color` 또는 캐릭터별 인스턴스 시각 상태 | 불필요 | **Best** |
| Block 생성·재강조 | `HUD-006/007` scale·alpha pulse | 추가 sheet 불필요 | **Best** |
| 상태 새 적용·재적용 | 원본 상태 아이콘 scale-up / pulse | 추가 sheet 불필요 | **Best** |
| 의도 전환 강조 | 현재 의도 아이콘 0.2~0.35초 scale·alpha | 추가 sheet 불필요 | **Best** |
| 카드 hover | 해당 카드 RectTransform 상승·1.15배 확대 | 불필요 | **Best** |
| 체력·Block popup 숫자 | TMP 색상·위치·alpha 애니메이션 | 숫자 Sprite 불필요 | **Best** |
| `VS` 표시 | TMP 텍스트 | 불필요 | **Best** |
| 모달 바깥 dim | 반투명 검정 `Image` | 불필요 | **Best** |

공용 Material 에셋을 직접 변경하지 않는다. 카드 전용 View가 `UI.Image`라면 별도 hit-flash Material은 필수가 아니며, 필요한 경우에도 캐릭터별 인스턴스 상태로 제어한다.

---

## 7. Unity에서 생성해야 하는 비-Bitmap 에셋

| ID | 권장 파일명 | 타입 | 역할 | 필수도 | 선행 조건 | 제작 상태 | 생성 가능성 |
|---|---|---|---|---|---|---|---|
| UNITYASSET-001 | `CardModeUI.spriteatlasv2` | Sprite Atlas | 카드 모드 UI Sprite batching | 권장·Web 성능 Gate에서 결정 | 신규 Sprite 완료 | 미제작·Web 성능 확인 후 결정 | **Good** |
| UNITYASSET-002 | `CardModeInlineStatus.asset` | TMP Sprite Asset | 카드 설명의 inline 상태 Sprite | TMP inline renderer 선택 시 필수 | `icon_status_slow.png`, `icon_status_burn.png` | 제작·연결 완료 | **Good** |
| UNITYASSET-003 | `CardModeVisualStyle.asset` | ScriptableObject 또는 설정 에셋 | 색상, 표시 크기, popup 색상, 연출 시간 | 조건부·동등한 설정 객체 허용 | 구현 타입 정의 | 제작·연결 완료 | **Good** |
| UNITYASSET-004 | `IntentPresentationCatalog.asset` | Presentation Catalog | 의도 범주와 Sprite 매핑 | Catalog 소유 방식 선택 시 필수 | 소유 위치 결정 | 제작·연결 완료 | **Good** |
| UNITYASSET-005 | `StatusEffectPresentationCatalog.asset` | Presentation Catalog | 상태 ID와 한글명·설명·Sprite·priority 매핑 | 별도 Catalog 방식 선택 시 필수 | 구현 타입 정의 | 제작·연결 완료 | **Good** |
| UNITYASSET-006 | `CardModeAssetManifest.asset` | 검증용 Catalog | 필수 Sprite 누락 검사 | 권장·동등한 validator 허용 | 구현 타입 정의 | 동등한 `CardUiGeneratedAssetTests` 구현 완료 | **Good** |
| UNITYASSET-007 | `NanumGothic CardDemo SDF.asset` | TMP Font Asset | 데모 한글 문구가 포함된 검증용 atlas | 기존 SDF 보강을 선택하지 않을 때 필수 | 최종 문구 목록 | 제작·연결 완료 | **Good** |
| UNITYASSET-008 | `EnemyCardViewCatalog.asset` | Presentation Catalog | `EnemyData.Id`와 정확한 대표 idle sub-Sprite 매핑 | 필수·현재 `EnemyData` 구조 기준 | 데모 대상 적 확정 | 제작·연결 완료 | **Good** |

이 항목은 이미지 생성만으로 끝나지 않으며 Unity Editor에서 import, slicing, atlas packing과 직렬화 참조 설정이 필요하다. Scene·Prefab YAML을 직접 편집하지 않고 Unity MCP 또는 일회성 `Assets/Editor` 스크립트로 생성한다.

조건부 항목은 선택한 구현 경로에서만 필수다. 동등한 설정 객체·validator·inline renderer·기존 Font Asset 보강 경로를 선택했다면 별도 파일을 중복 생성하지 않는다.

현재 `EnemyData`에는 카드 View Sprite 필드가 없으므로 `EnemyCardViewCatalog`가 다음 키를 반드시 가져야 한다.

| EnemyData.Id | 대표 Sprite 후보 | 상태 |
|---|---|---|
| `enemy-normal-1` | `watcher_core_idle_0`, `golem_turret_idle_0` 중 하나 | 시각 승인 필요 |
| `enemy-territory-1` | `golem_turret_idle_0` 우선 | 시각 승인 필요 |
| `enemy-chaser-1` | `watcher_core_idle_0` 우선 | 시각 승인 필요 |

최종 매핑은 구현 전에 하나로 확정한다. Catalog 항목이 없거나 정확한 sub-Sprite가 지정되지 않으면 `COMMON-012`를 표시하고 데모 에셋 Gate를 실패시킨다. `boss_idol_idle_0`은 보스 데이터가 실제 데모 대상에 포함될 때 별도 항목으로 등록한다.

---

## 8. Codex 생성 가능성 결론

### 8.1 전체 판정: Good

필요한 bitmap을 생성하고 프로젝트로 가져오는 것은 가능하다. 공식 이미지 생성 skill은 새 이미지, 참조 기반 변형, 여러 개의 개별 에셋 생성과 단순 투명 배경 후처리를 지원한다. Unity 에셋 import와 연결은 Unity MCP 경로를 사용할 수 있다.

다만 다음 과정은 이미지 한 번 생성만으로 완결되지 않는다.

- 기존 16~32px 캐릭터와 어울리는 pixel-art 스타일 통일
- 정확한 64px 아이콘 downscale와 pixel cleanup
- 9-slice border가 깨지지 않는 대칭 프레임 제작
- 반투명 glow alpha 정리
- Sprite Atlas, TMP Sprite Asset, 한글 SDF atlas 생성
- Unity import 설정과 실제 1280 × 720 / 1920 × 1080 검증

이 후처리 때문에 전체 파이프라인은 `Best`가 아니라 `Good`이다.

CARDART-005~011과 COMMON-001은 기술적으로 Codex가 `Good` 수준으로 생성·후처리할 수 있지만, 제작 소유권이 사용자에게 확정되었으므로 Codex의 기본 생성 대상에서는 제외한다. Codex 담당 범위는 전달 파일의 규격 검사, Unity Import, 연결과 시각 검증이다. CARDART-012~024는 Codex 생성·후처리·Unity 연결 대상으로 분리한다.

### 8.2 항목별 집계

| 등급 | 해당 항목 | 결론 |
|---|---|---|
| Best | 연결이 이미 존재하는 캐릭터·폰트 재사용, Transform/tint 기반 연출 | 바로 수행 가능 |
| Good | 신규 Sprite 전부, 사용자 제작 card art 7종·card back 1종의 검수, Codex 제작 card art 13종, 9-slice, atlas, TMP와 Catalog | 생성 또는 검수 가능하나 후처리·Unity 설정·시각 검수 필요 |
| Impossible | 없음 | 현재 정의된 필수 에셋 중 생성 불가능한 항목 없음 |

### 8.3 보장할 수 없는 것

Codex는 나머지 에셋 파일과 여러 후보를 만들 수 있지만, 아트 디렉터의 최종 취향 승인까지 자동으로 보장할 수는 없다. Codex 제작분은 최소 한 장의 카드 프레임과 한 개의 의도 아이콘을 style sample로 승인받은 뒤 같은 기준으로 확장한다. 사용자 제작분은 3.5절의 두 sample을 먼저 검수한다.

---

## 9. 권장 제작 순서

| 순서 | 묶음 | 이유 |
|---:|---|---|
| 1 | 공식 문서의 ID·경로·표시·검증 계약 갱신 | 생성 전에 승인 기준을 고정 |
| 2 | `art_card_shield_bash`, `art_card_incendiary_round` | 방밀·화상 계열의 스타일 기준 확정 |
| 3 | CARDART-012~021 중 나머지 8종 | 승인된 두 스타일 기준으로 카드별 개별 생성 |
| 4 | CARDART-022~024 신규 총기 3종 | 무기 실루엣과 산탄·정밀 단발·범위 폭발의 공격 방식 분리 |
| 4 | 32:21 중앙 crop, 512×336 nearest-neighbor 후처리 | 동일한 최종 크기와 픽셀 경계 보장 |
| 5 | 전용 Builder로 Import와 `CardData.Artwork` 원자적 연결 | 누락 입력에서 부분 연결 방지 |
| 6 | 자동화 테스트와 blind contact sheet | 경로·고유성·fallback·행동 식별 검증 |
| 7 | 1920×1080 / 1280×720 런타임 시각 검증 | 손패·모달의 실제 표시 결과 확정 |

각 묶음은 다음 순서로 처리한다.

```text
사용자 또는 Codex가 소유한 style sample 생성
→ 사용자 시각 승인
→ 같은 묶음의 나머지 에셋 생성
→ alpha·pixel 크기 후처리
→ Unity import와 slicing
→ 1280×720 / 1920×1080 시각 검증
→ Catalog와 CardData 연결
```

---

## 10. 에셋 완료 Gate

- [x] CARDART-012~024가 지정된 파일명과 경로에 정확히 하나씩 존재한다.
- [ ] 사용자 제작 카드 일러스트 7종이 3.5절의 크기·안전 영역·외곽선 규격을 만족한다.
- [ ] 사용자 제작 `ui_card_back.png`가 3.1.2와 3.5절의 전체형 모서리·alpha·외곽선 규격을 만족한다.
- [ ] UI와 사용자 제작 에셋이 3.1.1의 동일한 색상 토큰 버전을 사용한다.
- [x] 기존 플레이 가능한 카드 일러스트 6종이 각 `CardData.Artwork`에 연결된다.
- [ ] 신규 카드 일러스트 13종이 각 대상 `CardData.Artwork`에 고유 Sprite로 연결된다. 기존 10종은 완료됐고 신규 총기 3종은 Unity 연결 검증 대기다.
- [ ] 정상 플레이 원화 대상 19종에서 `art_card_missing` fallback 사용이 0건이다. 신규 총기 3종 연결 뒤 재검증한다.
- [ ] CARDART-012~024의 GUID·경로가 서로 다르고 Builder를 두 번 실행해도 GUID·경로·연결이 변하지 않는다. 신규 총기 3종 Unity 검증이 남았다.
- [x] 신규 원화 파일 또는 대상 CardData 하나가 누락되면 Builder가 어떤 CardData도 부분 변경하지 않는다.
- [x] 플레이어와 현재 데모 대상 적의 대표 idle Sprite가 카드 View에 연결된다.
- [x] `EnemyCardViewCatalog`가 실제 데모 적 ID를 정확한 `*_idle_0` sub-Sprite에 매핑한다.
- [x] 현재 방이 Unity 내장 사각형이 아니라 승인된 실제 room Sprite로 표시된다.
- [x] 공격·방어·해로운 효과·이로운 효과 의도에 Sprite가 존재한다.
- [x] `status.slow`가 HUD와 카드 inline 설명에서 같은 원본 아이콘을 사용한다.
- [x] `status.burn`이 HUD와 화염 방사 inline 설명에서 같은 원본 아이콘을 사용한다.
- [ ] 체력·Block 프레임이 두 기준 해상도에서 늘어나거나 깨지지 않는다.
- [ ] tooltip과 modal의 9-slice 모서리가 변형되지 않는다.
- [ ] CARDART-012~024가 Sprite/Single, PPU 100, Point, mipmap Off, compression None, Full Rect, Alpha Is Transparency On, Clamp, sRGB 규격과 일치한다. 신규 총기 3종 Import 검증이 남았다.
- [ ] 신규 10종이 손패 194×126과 실제 더미 모달 128×84에서 잘림·혼동 없이 표시된다. 손패 시각 검토, 마스크된 세로 ScrollRect, COMMON-008·009 연결, 모달 재개방 상단 초기화와 사용자 휠·드래그 플레이 검증은 통과했으며 두 해상도 캡처가 남았다.
- [ ] TMP 한글 문구가 Web에서 대체 문자나 빈 사각형 없이 표시된다.
- [ ] Sprite Atlas와 TMP Sprite Asset에서 누락·중복 이름이 없다.
- [x] fallback Sprite가 개발 오류에는 표시되지만 데모 완료 검증은 실패시킨다.
- [x] Unity Console 오류 0건, missing Sprite 참조 0건이다.

---

## 11. 구현 결정과 남은 검증

- 의도 Sprite는 `IntentPresentationCatalog`가 소유한다.
- 카드 일러스트는 사용자가 제공한 장면형 이미지를 그대로 연결했다.
- 일반·추격 적은 watcher, 영역 적은 golem, 보스는 boss 대표 idle Sprite로 매핑했다.
- 기존 Font를 덮어쓰지 않고 `NanumGothic CardDemo SDF.asset`을 별도로 생성했다.
- 선택적 slash·spark Sprite는 첫 구현에서 제외하고 Transform·tint 피드백을 사용했다.
- `CardModeUI.spriteatlasv2` 생성 여부는 Web 프로파일링 뒤 확정한다.
- 신규 원화는 장면형 액션 구도를 사용하며 방밀·화상 계열 안에서도 각 카드의 행동을 서로 다르게 구성한다.
- 1920×1080과 1280×720에서 TMP glyph·9-slice·atlas 필요성과 신규 카드 원화를 수동 검증한다.
- Web 빌드 검증은 사용자가 명시적으로 요청한 경우에만 수행한다.

공통 팔레트, 기본 외곽선과 모서리 픽셀 패턴은 0.2.0에서 확정했다. 첫 사용자 sample은 이 규격의 적용 결과를 검수하는 단계이며, 변경이 필요하면 개별 파일만 예외 처리하지 않고 문서 버전과 전체 대상 에셋을 함께 갱신한다.

기존 구현 결정은 생성기와 Catalog에 반영되었다. CARDART-022~024는 제작을 완료했으며 Import·CardData 연결·카드 제거 화면 및 두 기준 해상도 검증 순서로 진행한다.

---

## 12. 변경 이력

| 버전 | 날짜 | 담당자 | 변경 내용 |
|---|---|---|---|
| 0.8.1 | 2026-08-09 23:55 KST | 이서영 | 보상 슬롯의 손패 CardView 시각 셸 공유에 맞춰 카드 제거 원화 표시 영역을 194×126으로 동기화 |
| 0.8.0 | 2026-08-09 23:00 KST | 이서영 | 카드 제거 보상 전용 원화 REWARDART-001의 장면·규격·Resources 경로와 Unity 검증 대기 상태 추가 |
| 0.7.0 | 2026-08-08 03:28 KST | 이서영 | 신규 총기 기본 공격 3종 CARDART-022~024의 제작 규격·경로·19종 fallback 배제 및 Unity 연결 Gate 추가 |
| 0.5.1 | 2026-08-01 03:56 KST | 이서영 | CARDART-012~021 제작·Import·CardData 연결과 범위 자동화 결과, 손패 시각 통과 및 실제 모달 overflow 잔여 Gate 반영 |
| 0.6.0 | 2026-08-01 16:07 KST | 이서영 | 더미 모달에 COMMON-008·009 Scrollbar 에셋, 마스크된 세로 스크롤과 재개방 상단 초기화 연결 결과 반영 |
| 0.6.1 | 2026-08-01 KST | 이서영 | 사용자 마우스 휠·Scrollbar 드래그와 실제 플레이 수동 검증 성공 결과 반영 |
| 0.5.0 | 2026-08-01 02:54 KST | 이서영 | 신규 MVP 카드 원화 10종의 ID·파일명·장면형 제작 규격·Import·원자적 연결·고유성·fallback 배제·두 해상도 검증 Gate 확정 |
| 0.4.0 | 2026-07-28 15:28 KST | 이서영 | 결정적 Unity 생성기로 필수 UI Sprite·Catalog·전용 TMP Font·inline Sprite를 제작하고 사용자 카드 원화 및 Scene 연결 상태와 잔여 Web Gate 반영 |
| 0.3.0 | 2026-07-27 20:15 KST | 이서영 | 단일 기본 공격 원화를 권총·소총·화염방사기 원화로 분리하고 화상 아이콘·inline Sprite·완료 Gate 추가 |
| 0.2.0 | 2026-07-27 17:38 KST | 이서영 | 사용자 ComfyUI 제작 에셋 6종의 소유권·인계 규격을 정의하고 공통 색상, 외곽선 두께와 모서리 픽셀 패턴 확정 |
| 0.1.0 | 2026-07-27 | 이서영 | 카드 모드 데모에 필요한 재사용·신규 Sprite, Unity 에셋, 규격, 제작 순서와 Codex 생성 가능성 초안 작성 |
