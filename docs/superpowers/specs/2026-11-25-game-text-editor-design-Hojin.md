# 게임 글 편집 도구 — 설계 초안 (2026-11-25)

- 요청: 사용자 "기획자를 위해 한글이 든 SO를 한눈에 보고 글을 고칠 수 있는 Tool". 이어서 "게임에서 사용하는 SO만", "분류는 한국어 제목(Table 이름)", "엑셀/CSV 내보내기 없이 SO를 고쳐 저장", "설계 작성".
- GT-a 조회와 GT-b 편집·저장의 Unity 확인을 기다린다. 여러 SO의 문구를 오가며 작성한 뒤 [모두 적용]을 한 번 누르면 SO별로 검사하고 즉시 저장한다. 실패한 SO의 원고는 고쳐서 다시 적용할 수 있다. 사용 화면 예시는 §3, 저장·충돌·Undo 기준은 GT6~GT7에 있다. [단계별 계획과 확인 기록](../plans/2026-11-25-game-text-editor-plan-Hojin.md)
- 조사 방법: 에셋 전수 훑기(스크립트)와 코드 정적 추적. Unity에서 실행해 확인한 것은 없다.
- 범위 원칙: 새 에디터 파일만 더한다. SO 코드·SO 에셋·asmdef·게임 코드는 고치지 않는다.

## 1. 지금 상태 (2026-11-25 코드·에셋 대조)

- **한글이 든 SO.** `Assets` 전체에서 217개다. 16개는 개발용 특성 미리보기 프리셋(`Assets/ProjectL/Editor/CombatPreview/Presets`)이고, 나머지 201개가 `Assets/ProjectL/DataBaseSO`에 있다.
- **게임이 읽는 SO.** Boot가 쓰는 카탈로그 `DataBaseSO/DatabaseCatalogSO.asset`에서 참조를 따라가 닿는 것은 201개 중 191개다. 닿지 않는 10개는 §2.4에 적었다.
- **형식 접근.** DB SO 클래스는 대부분 `internal`이고 글 필드는 `private`다. 도구 어셈블리 `ProjectL.Tool.Editor`는 Systems를 참조하지 않는다.
- **기존 도구의 방식.** 전투 스테이지 편집(SO 모드)과 유닛 통합 에디터는 같은 조건에서 돈다. 형식은 클래스 이름으로 찾고, 값은 `SerializedObject`로 읽고 쓰고, 검사는 Framework의 공개 `DatabaseItem.GetData()`를 부른다(`CombatStageSoAssets.cs:24`, `UnitAuthoringAssets.cs`).
- **토큰.** 설명 글에는 `{중첩당출혈피해}`·`{0}`·`{amount}` 같은 토큰이 있다(19개 클래스, 약 210줄). 등록되지 않은 토큰이나 짝이 맞지 않는 중괄호는 `DescriptionTemplate`이 예외로 막는다. 허용 토큰 표(`TraitDescriptionBindings` 등)는 View 쪽 `internal`이라 도구가 읽지 못한다.
- **저장 형태.** Unity가 저장한 파일은 한글이 `\uXXXX`다. 손이나 스크립트로 쓴 한글 그대로인 줄이 80여 개 에셋에 섞여 있다. Unity는 둘 다 읽는다.
- **실시간 반영.** 에디터 재생 중 DB SO를 고치면 `DataBaseLiveReload`가 받아 반영한다(반영 시점은 `viewDocs/db-so-live-reload-guide.md`). `SerializedObject`로 고친 값도 같은 길로 간다.

## 2. 범위

기준은 사용자 결정이다. **게임이 실제로 화면에 내보내는 글만 넣는다.** 마우스를 올리거나 눌러야 나오는 글도 넣는다.

### 2.1 분류와 넣는 글

분류 제목은 "한국어 제목(SO 클래스 이름들)" 꼴이다.

| 분류 제목 | 에셋 수 | 넣는 글 칸 |
|---|---|---|
| 특성(TraitVisualDataSO) | 50 | displayName, description, additionalEffectDescription, growthName, growthDescription, rankDescriptionFormat, trailDescription, activations[].bodyText.overrideText |
| 유닛(UnitVisualDataSO, UnitStatusVisualDataSO) | 49 | displayName, description / displayName, descriptionTemplate |
| 아이템(ConsumableItemVisualDataSO, ConsumableItemDataSO, ArtifactViewDataSO) | 24 | displayName, description, activationTexts[].effectText / displayName / displayName, description |
| 스테이지 화면 글(StageOfferTextDataSO, RecoveryOptionVisualDataSO, TutorialDefinitionDataSO) | 12 | eventName, eventDescription, goldFormat, priceFormat, selectButtonText, completedButtonText, unavailableButtonText, exitButtonText, lines[].format(쓰는 종류만), defaultErrorText, errors[].text / displayName, description / steps[].explanationText, practiceGuideText, blockedInputText |
| 지형·오브젝트(TerrainVisualDataSO, ObjectVisualDataSO) | 12 | displayName, description |
| 기믹(WhiteFlameVisualDataSO, MeteorVisualDataSO, LavaEruptionVisualDataSO, LavaChainVisualDataSO, RockfallVisualDataSO, HaboobVisualDataSO, PlatformVisualDataSO, RailwayVisualDataSO) | 8 | 이름과 경고·호버 설명 전부(19칸) |
| 보스(BossPatternVisualDataSO, Stage1BossVisualDataSO, TailBossVisualDataSO) | 7 | displayName, description, friendlyFireDescription / 경고 칸 이름·설명 넷 / 경고·꼬리 칸 이름·설명 넷 |
| 스킬·병과(PlayerSkillVisualDataSO, CategoryVisualDataSO) | 3 | displayName, description, comparison 넷, upgrades[]의 같은 여섯 / lobbedDescription |

표의 수는 조사 당시 한글이 들어 있던 24개 클래스의 에셋 165개다. 글 칸은 약 80종이다. GT2에 따라 빈 칸도 보이는 등록 클래스의 에셋은 카탈로그 참조 기준 170개다(유닛 분류 50개, 스킬·병과 분류 7개). 창의 분류 수는 현재 카탈로그에서 다시 센다. 화면에 나오는 곳과 근거는 §9에 있다.

### 2.2 빼는 글

| 클래스 · 칸 | 뺀 이유 | 근거 |
|---|---|---|
| TraitVisualDataSO · rankValueFormat, rankEffectFormat | 읽는 곳이 `TrainingTraitValueFormatter` 하나이고, 그 호출자 `TrainingCardContentBuilder`를 만드는 코드가 없다. 부트 검사만 한다. 에셋 21개에 글이 남아 있다 | `Assets` 전체 `.cs`에서 `TrainingCardContentBuilder`는 자기 파일에만 나온다 |
| StageOfferTextDataSO · backButtonText | 읽는 코드 없음 | `BackButtonText`는 정의 파일에만 나온다 |
| StageOfferTextDataSO · lines[] 중 종류 UnitDetails, TrainingEmpty, TrainingTraitPrompt, TrainingMaxRank, TrainingDetails, TrainingRank, TrainingUnitTraits, TrainingUnitNoTrait | 앞 넷은 `FormatLine` 호출이 없고, 뒤 넷은 위의 죽은 클래스만 읽는다 | `StageOfferLineKind.<종류>` 사용처 0곳 |
| TutorialDefinitionDataSO · displayName | Buffer까지만 가고 화면에서 읽지 않는다(비우면 DB 생성은 실패하는 필수 칸) | `TutorialDefinitionInfo.DisplayName`을 읽는 곳 없음 |
| TailBossVisualDataSO · patternDescription | 읽는 코드 없음, 에셋도 비어 있음 | `CombatEnvironmentText.cs:253` 주석뿐 |
| TraitVisualDataSO · enhancedGrowthName, enhancedGrowthDescription (숨긴 칸) | 코드는 살아 있다. 레벨업 단계가 '강화'일 때 증강 팝업이 읽는다(`TraitGrowthPopupModelBuilder.cs:93`). 지금은 병과 성장 에셋 4개의 단계 8개가 모두 '획득'이라 화면에 안 나온다 | `CategoryTraitProgression_*.asset`의 `kind` 값이 모두 1 |
| TraitGrowthDefinitionDataSO · displayName, enhancedName, description, enhancedDescription | 이름은 특성 외형의 성장 이름이 비었을 때만 대신 나오는데, 지금 29개 모두 채워져 있다. 설명 둘은 화면 쪽에서 읽지 않는다 | `TraitGrowthPopupModelBuilder.cs:103`, View에서 choice의 `.Description` 사용처 0곳 |

마지막 두 줄은 "지금 데이터로는 안 나오는 글"이다. 쓰게 되면 제외 목록에서 그 줄을 지운다(GT3).

### 2.3 조건부로만 나오는 글

칸은 넣지만, 에셋에 따라 화면에 안 나올 수 있다. 1차는 가리지 않고 보여 준다(Q-GT7).

- `BossPatternVisual_Stage1Stomp`(발구르기)는 `hideInUnitInfo`가 켜져 있어 이름·설명이 안 나온다.
- `friendlyFireDescription`은 지형 분쇄·꼬리 휩쓸기에서 아군 피해가 켜졌을 때만 붙는다.
- `UnitVisualDataSO.description`은 구조물·장애물 외형에서만 나온다(지금 글이 든 것도 그 넷뿐).
- `trailDescription`은 먼지 연막, `lobbedDescription`은 Cannon 줄만 읽는다.
- `StageOfferTextDataSO`는 쓰는 곳(target)에 따라 일부 칸을 읽지 않는다(예: 증강 줄의 eventDescription, 훈련 줄의 selectButtonText).
- `PlayerSkillVisualDataSO`의 기본 줄 shortTitle·category는 강화 줄이 없는 가지에서만 나온다.

### 2.4 범위 밖 (보고만)

- **코드에 적힌 글.** 아이템 효과 설명 본문(가방·장착 칸 호버, 상점 카드 본문)은 `Data/InGame/Table/Item/Authoring/*ItemAuthoring.cs`의 C# 문자열이다(10개). 전투 안내 문구(`CombatActionNotice.cs` 등)도 코드다. 이 도구로 고칠 수 없다.
- **프리팹·씬의 UI 글자.** 45개 파일에 한글이 있다.
- **카탈로그에 닿지 않는 SO 10개.** 지우지 않는다.
  - 엑셀 원본 표 4개: `CharacterMasterDataTableSO`, `DescriptionMasterDataTableSO`, `ObstacleMasterDataTableSO`, `StageMasterDataTableSO`
  - 표에 등록되지 않은 항목 6개: `TraitGrowth_Bleeding`, `TraitGrowth_LavaCannon`, `TraitGrowth_Rampage`, `TraitVisual_MoveAttackDiscount`, `UnitStatusVisual_Acceleration`, `UnitStatusVisual_ArmorBreak`
- **엑셀/CSV 내보내기·가져오기.** 하지 않는다(사용자 결정).

## 3. 목표 모습

메뉴 `ProjectL > 게임 글 편집`으로 창 하나를 연다.

```
[전체에서 검색   출혈 / Bleeding / description …               ] [새로 고침]
┌ 분류 ──────────────────────┐┌ 글 목록 ────────────────────────────────────────┐
│ 전체                       ││ ▼ 출혈  (TraitVisual_Bleeding)                   │
│ 특성(TraitVisualDataSO)  50 ││    이름         출혈                              │
│ 유닛(UnitVisualDataSO, …) 49││  ▸ 설명         공격한 적에게 출혈을 최대 5중첩…  │
│ 아이템(…)                24 ││    성장 설명    공격으로 실제 적중한 생존 적에게… │
│ 스테이지 화면 글(…)      12 ││ ▼ 가속  (TraitVisual_Acceleration)               │
│ 기타(…)                     ││    …                                             │
└─────────────────────────────┘└──────────────────────────────────────────────────┘
┌ 고치기 ───────────────────────────────────────────────────────────────────────┐
│ 특성 › 출혈 › 설명                                 TraitVisual_Bleeding         │
│ [출혈 아이콘] 사용 화면 · 덱 편집 › 유닛 정보 › 특성 설명                      │
│ [실제 화면 축소판 · 설명 위치 강조]                            [크게 보기]     │
│ ┌────────────────────────────────────────────────────────────────────────────┐ │
│ │ 공격한 적에게 출혈을 최대 5중첩까지 쌓습니다.                              │ │
│ │ 중첩당 출혈 피해는 {중첩당출혈피해}입니다.                                 │ │
│ └────────────────────────────────────────────────────────────────────────────┘ │
│ 토큰: {중첩당출혈피해}  — 지우거나 이름을 바꾸면 적용되지 않습니다             │
│ 미저장 SO 3개 · 문구 4개                          [원고 목록]     [실패 SO 0개] │
│ 수정 중 · 다른 문구로 이동해도 원고가 유지됩니다.                               │
│                             [되돌리기 (Ctrl+Z)]      [모두 적용 (Ctrl+Enter)] │
└────────────────────────────────────────────────────────────────────────────────┘
```

- 첫 화면의 검색 범위는 **전체**다. 예를 들어 기획자가 `출혈`을, 개발자가 `bleeding`을 입력해도 같은 **출혈 (TraitVisual_Bleeding)** 묶음이 나온다. 그 안에서 **설명** 줄을 누르면 본문을 바로 편집할 수 있다.
- 예를 들어 출혈 SO의 이름·설명과 다른 두 SO의 설명까지 고치면 하단에 **미저장 SO 3개 · 문구 4개**가 보인다. [원고 목록]으로 네 칸 중 하나를 다시 열어 검토한 뒤 [모두 적용]을 누른다.
- 출혈 설명에 토큰이 빠져 있다면 다른 두 SO의 저장은 끝나고 출혈의 이름·설명 두 원고가 남는다. 첫 오류 칸이 열리고 하단에 성공·실패 SO 수가 표시된다. [실패 SO 1개]에서 SO 이름, 칸 이름, 필드 경로와 사유를 읽고 [열기]로 이동한다. 빠진 토큰을 복구해 다시 적용하면 남은 두 칸을 함께 저장한다.

**사용 화면 예시 — 웨이드의 ‘끌어오기’ 설명.** 덱 편집에서 웨이드의 유닛 정보를 열면 오른쪽 ‘유닛 고유 특성’ 카드에 밧줄 아이콘과 ‘끌어오기’가 나오고, 제목 바로 아래 두 줄이 효과 설명이다. 아래는 프로젝트 UI 가이드에 있는 실제 화면이다. 편집기에서는 이 전체 화면 위에 **설명 두 줄**을 테두리와 ‘설명’ 표지로 짚고, 편집 대상 이름 옆에는 해당 SO가 참조하는 밧줄 아이콘을 보여 준다. 이름 칸을 고르면 강조 위치도 제목으로 옮긴다.

![웨이드의 유닛 정보 전체 화면. 오른쪽 특성 카드에서 밧줄 아이콘 옆 끌어오기 제목 아래에 효과 설명이 보인다.](../../ui-guide/assets/unit-info.png)

## 4. 설계

### GT1 대상 SO = 카탈로그에서 닿는 DB SO

- 프로젝트의 `DatabaseCatalogSO`(Framework 공개 형식) 에셋 하나를 찾고, `EditorUtility.CollectDependencies`로 닿는 객체를 모은다. 그중 `ProjectL.Systems.DataBaseSystem.Data.` 네임스페이스의 `ScriptableObject` 주 에셋만 남긴다.
- 카탈로그가 없거나 둘 이상이면 예외로 멈추고 창에 이유를 보인다.
- 표에 등록하면 다음 새로 고침부터 나타나고, 빼면 사라진다. 도구는 "쓰는 SO" 목록을 따로 갖지 않는다.
- 창을 열거나 새로 고침할 때 카탈로그 목록을 구성한다. 결과 그리기와 검색은 모아 둔 행을 사용한다. 선택·저장 때의 대상 재확인, 외부 변경 뒤 갱신은 GT6~GT7을 따른다.

### GT2 글 칸 = 인스펙터에 보이는 문자열 필드 − 제외 목록

- SO마다 `SerializedObject`의 보이는 속성(`NextVisible`)을 훑어 문자열 필드를 모은다. `[HideInInspector]` 필드는 여기서 빠진다(숨긴 미사용 문구).
- 제외 목록(GT3)에 든 칸과 줄을 뺀다.
- 분류 표에 있는 클래스는 남은 문자열 칸을 모두 보인다(빈 칸 포함).
- 분류 표에 없는 클래스는 한글이 든 문자열 칸이 하나라도 있을 때만 "기타(클래스 이름)"으로 보인다(Q-GT6). 새 SO 종류가 생겨도 빠지지 않고, 영문 식별자만 든 SO는 섞이지 않는다.

### GT3 규칙 표는 파일 하나

`GameTextRules` 한 파일이 아래 넷의 원본이다. 화면·모으기 코드는 이 표를 읽기만 한다.

| 표 | 내용 |
|---|---|
| 분류 | 차례대로 (제목, 클래스 이름들). §2.1 그대로 |
| 제외 칸 | (클래스, 배열 번호를 뺀 필드 경로, 이유). §2.2 |
| 제외 줄 | (클래스, 배열 경로, 종류 칸 이름, 뺄 종류 이름들, 이유). `StageOfferTextDataSO`의 lines가 쓴다. 종류는 번호가 아니라 enum 이름으로 맞춘다 |
| 칸 이름표 | 필드 이름 → 한국어 이름(displayName → 이름, description → 설명, growthDescription → 성장 설명 등). 없으면 Unity 표시 이름을 쓴다(Q-GT5) |

- 제외 항목마다 이유와 확인한 날짜를 주석으로 적는다. 게임이 그 칸을 다시 읽게 되면 그 줄을 지운다.
- 표에 없는 새 칸은 기본으로 보인다. 쓰는 글이 조용히 빠지는 쪽보다 안 쓰는 글이 하나 더 보이는 쪽이 안전하다.

### GT4 화면

- 분류 목록, 글 목록, 고치기 칸 셋이다(§3).
- 글 목록은 에셋별로 묶는다. 묶음 제목은 그 에셋의 대표 이름(`displayName`·`eventName` 칸 값, 없으면 에셋 파일 이름)과 에셋 이름이다.
- 검색창에는 한글·영문 예시를 보인다. 검색 대상은 분류의 한국어 제목·영문 클래스명, 에셋의 대표 이름·파일명, 칸의 한국어 이름·영문 필드명(경로), 실제 본문이다. 각 검색어는 부분 일치로 찾고 영문 대소문자는 구분하지 않는다. 공백으로 나눈 검색어는 한 결과 줄의 여러 항목에 걸쳐 모두 일치할 수 있다. `bleeding 설명`과 `출혈 description`이 모두 출혈의 설명 줄을 찾는 방식이다. 영문은 실제 에셋·필드 식별자와 본문을 검색한다.
- 분류를 고르면 검색창 옆에 현재 범위와 결과 수를 보인다. 좁힌 범위에서 0건이면 **[전체에서 찾기]**, 전체에서도 0건이면 **[검색어 지우기]**를 바로 제공한다. 다른 칸·SO로 이동하거나 검색·분류·사용 화면을 바꿔도 원고는 남는다. 현재 검색 결과에 없는 원고도 [원고 목록]에서 다시 열 수 있다.
- 배열 안의 글은 줄마다 번호를 붙이고, 같은 원소에 `kind` 칸이 있으면 그 종류 이름을 함께 보인다(예: "줄 [UnitLevel]").
- 결과는 한글 이름과 한 줄 미리보기를 먼저 보여 주고 영문 식별자는 보조 글씨로 둔다. 결과 행 전체를 클릭할 수 있게 하고 선택 표시를 붙인다. 긴 본문은 편집 칸에서 줄바꿈해 전부 읽는다. 목록은 보이는 행만 그린다.
- 편집 칸 아래에는 미저장 SO 수·문구 수, [원고 목록], [실패 SO N개]와 [모두 적용 (Ctrl+Enter)]을 둔다. 실패 수는 에셋별로 센다. 실패 목록은 원인을 확인할 칸마다 SO 이름·칸·필드 경로·사유와 [열기]를 표시한다. 원고 전체와 실패 목록을 전환하거나 스크롤해 임의의 칸으로 이동할 수 있다.
- 주요 버튼 높이는 32포인트 이상, 결과 행은 28포인트 이상을 기준으로 한다. Dark·Light 모두 선택·오류·저장 상태를 글자로 구분한다. 좁은 창에서는 분류를 상단 선택기로 바꾸고 긴 원고 목록은 팝업에 표시한다.
- 결과 목록과 아래 편집 영역 사이의 가로 손잡이를 위로 끌면 편집 영역이, 아래로 끌면 목록이 커진다. 목록에 두 줄과 편집 영역의 하단 작업 버튼이 보일 공간을 확보하고, 마지막으로 정한 비율은 작업자 PC의 Unity 환경설정에 기억한다.
- 창의 미저장 표시(`hasUnsavedChanges`)는 전체 원고 목록을 기준으로 한다. 창을 닫을 때 남은 원고가 있으면 Unity에서 모두 저장·변경 버리기·취소를 고른다. 모두 저장에서 일부만 성공하면 창이 열린 채 실패한 SO의 원고가 남는다. 취소하면 원고를 계속 편집한다. 변경 버리기를 선택하면 남은 원고를 정리하며, 메모리 적용 후 디스크 쓰기 대기 중인 SO는 안전하게 되돌릴 수 있는지 먼저 확인한다.

### GT5 고치기와 토큰 지키기

- 토큰은 `{…}` 꼴이다(`{{`·`}}`는 글자). 이름 토큰과 번호 토큰을 같은 규칙으로 본다.
- [모두 적용]에서 각 원고가 통과해야 할 토큰 조건은 둘이다.
  1. 중괄호 짝이 맞는다.
  2. 고친 글의 토큰 **종류**가 고치기 전과 같다. 같은 토큰을 여러 번 쓰거나 순서를 바꾸는 것은 된다.
- 조건에 걸린 칸에는 빠지거나 새로 생긴 토큰을 표시한다. 같은 SO의 다른 칸까지 함께 보류하는 기준은 GT6에 둔다(Q-GT4).
- 이 규칙으로 도구는 토큰 표를 몰라도 새 오타를 막는다. 토큰을 더하거나 빼야 하는 변경은 개발자가 인스펙터에서 한다.

### GT6 적용·검사·저장

1. [모두 적용]은 창에 보관된 모든 원고를 SO별로 묶는다. 선택 중인 칸이나 검색 범위는 대상 수에 영향을 주지 않는다. 미저장 원고가 0개일 때는 버튼을 비활성화한다.
2. 각 SO의 카탈로그 등록과 쓰기 권한, 외부의 미저장 수정, 각 칸의 원본 값·배열 원소·토큰(GT5)을 확인한다. 읽기 전용·원본 변경·대상 삭제 등으로 하나라도 확인에 실패하면 해당 SO의 모든 원고를 남기고 다음 SO로 넘어간다.
3. SO 하나를 메모리에 복제해 그 SO의 수정 칸을 모두 넣은 뒤 `DatabaseItem.GetData()`를 한 번 호출한다. 복제본은 검사 후 해제한다. 여러 칸을 함께 썼을 때 실패하는 조합도 이 단계에서 막는다. 전체 DB 차원의 검증은 기존 부트가 담당한다.
4. 실제 반영 직전에 SO의 디스크·메모리 상태와 원본 칸을 다시 대조한다. 확인된 칸은 하나의 `SerializedObject`에 반영해 `ApplyModifiedProperties`로 해당 SO의 Undo 한 건을 기록하고, **`AssetDatabase.SaveAssetIfDirty(대상 SO)`**로 즉시 디스크에 쓴다. 수정한 칸이 여럿이어도 해당 SO는 한 번만 저장한다. 다른 창의 dirty 에셋을 포함하는 전역 저장은 호출하지 않는다.
5. 디스크 쓰기를 확인한 SO만 원고 목록에서 뺀다. 검사·저장 실패가 있으면 다른 SO의 처리를 이어가고, 성공·실패 SO 수를 표시한 뒤 첫 실패 원고를 연다. [실패 SO N개]에서 각 실패 대상과 이유를 확인할 수 있다. 문제를 고치고 [모두 적용]하면 목록에 남은 원고만 처리한다.
6. 메모리에 여러 칸을 반영한 뒤 파일 쓰기만 실패하면 그 SO 전체를 저장 대기로 보관한다. 해당 SO의 칸은 원고를 복사할 수 있고, 재시도는 같은 원고·같은 원본 상태를 확인해 디스크 쓰기만 수행한다. 이때 Undo를 더 만들지 않는다. 저장 대기 묶음을 버릴 때도 SO 단위로 복구해 외부 변경을 덮어쓰지 않는다.

### GT7 바깥에서 바뀐 값 따라가기

- `Undo.undoRedoPerformed`와 `EditorApplication.projectChanged`(0.5초 뒤 한 번)에 목록 값을 다시 읽는다.
- 열어 둔 칸은 원본 충돌을 편집란에 표시하고, 나머지 원고도 일괄 적용 시 모두 대조한다. 같은 SO에 외부 미저장 변경이 있으면 그 SO의 원고를 보관한다. 원문이 바뀐 칸은 작성한 글을 복사한 뒤 [되돌리기]로 새 원문을 읽을 수 있다. 재컴파일 후에도 창에 보관된 원고·대상·원본 기준을 되살린다.
- Unity Undo/Redo 한 번은 저장한 SO 한 개의 모든 수정 칸을 함께 복원한다. 기록된 작업을 식별해 그 SO의 복원 결과만 디스크에 쓴다. 다른 도구의 Undo/Redo 알림은 표시만 갱신한다. 디스크 원본이나 외부 값이 달라졌으면 쓰기를 멈추고 실패 사유를 표시한다.
- 재생 중 적용은 막지 않는다. 반영은 기존 실시간 반영 기능이 맡고 도구는 따로 하지 않는다.

### GT8 파일 배치

모두 `Assets/ProjectL/Script/Tool/Editor/`의 새 파일이고 네임스페이스는 `ProjectL.Tool.Editor`다.

| 파일 | 책임 |
|---|---|
| `GameTextWindow.cs`, `GameTextWindow.Editing.cs`, `GameTextWindow.Queue.cs` | 창 수명·검색·선택, 한글 입력·단축키, 원고 보관과 적용 결과, 원고·실패 목록에서 칸 열기 |
| `GameTextCatalog.cs` | 모으기 결과(분류 → 에셋 → 글 줄). 화면은 이것만 읽는다 |
| `GameTextRules.cs` | 분류·제외·이름표(GT3) |
| `GameTextUsage.cs`, `GameTextUsage.Stage.cs` | 선택한 글 칸·조건에 대응하는 사용 화면, 여는 방법, 화면 예시와 문구 위치, 아이콘 참조 경로(GT10) |
| `GameTextUsagePreview.cs`, `GameTextPicture.cs`, `GameTextPictureWindow.cs` | 사용처와 Sprite 표시, 화면 사진·강조 위치 그리기, 이동 가능한 확대 창과 각 창의 텍스처 해제 |
| `GameTextTokens.cs` | 토큰 뽑기·비교(순수 함수) |
| `GameTextDraft.cs` | 칸별 원고·대상 이름·오류와 편집 기준 보관 |
| `GameTextAssets.cs` | SO별 모든 원고의 원본·배열 원소 대조, 복제본 검사, 메모리 반영·파일 저장과 재시도 |
| `GameTextUndo.cs` | 도구의 Undo 그룹·대상 식별, 복원된 값의 디스크 저장과 쓰기 실패 재시도 |
| `Tool/게임 글 편집 사용법.md` | 기획자용 사용법 |

asmdef는 그대로다(`Framework` 참조가 이미 있다).

### GT9 단축키는 적게 둔다

전투 스테이지 편집 도구의 단축키(Esc 선택 해제, Delete 지우기, R 회전, Ctrl+C·V 복사·붙여넣기, Ctrl+A 전체 선택)는 마우스로 맵을 만지며 같은 동작을 되풀이하기 때문에 있다. 이 도구는 키보드로 글을 치는 도구라 사정이 다르다.

- **글자 하나짜리 단축키는 두지 않는다.** R·Delete 같은 키는 글을 치는 동안 겹친다. 편집 도구도 글 입력 중에는 단축키를 끈다(`CombatLayoutWindow.SoMode.cs:1769`).
- **복사·붙여넣기·전체 선택은 따로 만들지 않는다.** 입력 칸이 이미 한다.
- **둘 것은 글 여러 줄을 손을 떼지 않고 넘기는 데 필요한 것뿐이다.**

| 키 | 동작 | 받는 때 |
|---|---|---|
| Ctrl+Enter | [모두 적용]과 같은 동작. 일반 Enter는 줄바꿈 | 고치기 칸 |
| Ctrl+Z | 현재 칸에 미적용 원고가 있으면 그 원고를 버리고 원문을 다시 읽는다. 현재 칸에 원고가 없으면 Unity Undo를 한 번 실행한다 | 창에 포커스가 있을 때 |
| Ctrl+S | 창 전체의 미저장 원고에 [모두 적용]. 원고가 0개면 추가 쓰기 없음 | 창에 포커스가 있을 때, 처리한 키는 Unity 전체 저장으로 전파하지 않음 |
| Ctrl+F | 검색 칸으로 | 창에 포커스가 있을 때 |
| ↑ · ↓, Enter | 글 줄 옮기기, 고른 줄의 고치기 칸으로 | 글 목록에 포커스가 있을 때만 |

- **되돌리기는 Esc가 아니라 Ctrl+Z다**(2026-11-25 사용자 결정). 고치기 칸에서 Esc는 아무 일도 하지 않는다. Unity 입력 칸은 Esc를 누르면 스스로 글을 되돌리므로, 창이 Esc를 먼저 받아 넘기지 않는다.
- 일반 원고에서 Ctrl+Z는 현재 칸만 정리한다. 단, 파일 쓰기 대기 중인 SO의 여러 칸은 확인을 거쳐 함께 되돌린다(GT6). 현재 칸에 원고가 없어 Unity Undo를 실행할 때도 다른 칸의 원고는 유지한다. 저장한 결과의 Undo 단위는 GT7을 따른다.
- 버튼에는 [모두 적용 (Ctrl+Enter)], [되돌리기 (Ctrl+Z)]를 표시한다. 현재 칸에 미적용 원고가 없으면 [Unity 실행 취소 (Ctrl+Z)]를 표시한다. 사용법 문서에도 표로 둔다.
- 한글 IME 조합 중 Enter와 방향키는 글 입력에 맡긴다. 저장·되돌리기는 조합 중인 글자 확정 후 다시 시도하도록 안내하고, 본문의 Esc는 작성한 글을 보존한다.
- "적용하고 다음 줄로"처럼 더 필요한 키는 써 본 뒤 더한다.

### GT10 이 문구가 보이는 곳

- 글을 선택하면 편집 칸의 **사용 화면**에 한국어 화면 경로, 게임에서 여는 동작, 정확히 어느 제목·본문·버튼에 나오는지 표시한다. 옆에 실제 화면 축소판을 두고 대상 위치를 테두리와 짧은 이름으로 표시한다. **[크게 보기]**로 전체 구도를 확대해도 선택과 원고는 유지한다. 좁은 창에서는 경로와 작은 아이콘을 남기고 사진을 접어 본문과 [모두 적용]을 가리지 않는다.
- [화면 크게 보기]를 누르면 제목 표시줄을 끌어 옮길 수 있는 보조 창이 열린다. 편집 창에서 다른 문구를 선택해도 확대 창은 열어 둔 사진과 강조 위치를 유지한다. 다른 사진이나 칸에서 다시 확대하면 같은 창에서 내용이 바뀌고 위치와 크기는 유지된다.
- 사용처는 **SO 종류와 글 필드 경로**로 고른다. 배열의 종류, 획득·강화 단계 등 게임이 조건을 구분하는 곳은 그 조건도 함께 본다. 같은 문구를 여러 화면이 읽으면 확인된 사용처를 모두 따로 선택할 수 있게 한다. 화면 선택은 사진과 경로만 바꾼다. 반대로 한 SO 안의 서로 다른 글 칸에는 각자의 사용처를 연결한다.
- 스크린샷은 실제 프로젝트 캡처를 화면별로 공유한다. 한 사진에서 칸마다 다른 위치를 표시할 수 있도록 강조 영역은 이미지에 대한 상대 좌표로 보관한다. 같은 배치의 다른 유닛으로 찍은 사진이면 **‘배치 예시 · 웨이드’**처럼 캡처 대상을 밝힌다. 사진은 위치 안내용이며 수정 중인 글이 실시간으로 사진에 합성되지는 않는다.
- 아이콘은 선택한 항목에서 해당 UI가 사용하는 **실제 Sprite**를 읽어 표시한다. 스프라이트 시트에서는 사용 중인 조각을 표시한다. 전용 아이콘이 없는 버튼 문구 등은 화면과 위치 안내로 충분하다. 사진이 아직 없으면 화면 경로·동작·확인된 아이콘을 먼저 보여 준다. 사용처 자체가 확인되지 않은 칸은 **‘사용 화면 미확인’**으로 표시하고 편집·저장은 계속할 수 있다.
- GT-a에서는 §9의 코드 근거를 필드별로 대조해 연결한다. 기존 [공용 유닛 상세창 캡처](../../ui-guide/assets/unit-info.png) 등은 프로젝트의 `docs/ui-guide/assets`에서 읽고, 해당 화면을 선택할 때만 이미지를 불러온다. 현재 게임 문구·아이콘의 원본은 각 SO다. 위치 안내를 위해 게임 SO·프리팹에 편집기 전용 필드를 추가하지 않는다.

| 편집한 글 칸 | 기획자에게 보여줄 위치와 조건 | 시각 자료 |
|---|---|---|
| 끌어오기 · 설명 (`description`) | 덱 편집 › 웨이드 유닛 정보 › 유닛 고유 특성. ‘끌어오기’ 제목 아래 설명에 표시 | §3 실제 캡처의 본문 영역과 `TraitVisual_Pull`의 밧줄 아이콘 |
| 출혈 · 설명 (`description`) | 덱 편집 › 출혈을 보유한 유닛 정보 › 특성 카드 본문 | 선택한 출혈 아이콘. 웨이드 캡처를 사용하면 공용 카드 배치 예시로 표시 |
| 출혈 · 성장 설명 (`growthDescription`) | 스테이지 선택 › 레벨업 증강 선택. 출혈이 일반 획득 후보로 나올 때 해당 카드 본문에 표시 | 같은 출혈 아이콘과 증강 선택 화면 예시. 캡처가 없으면 후보 등장 조건을 표시 |

근거는 `UnitCardTraitContent.Read`의 특성 아이콘·효과 설명 조립, `TraitGrowthPopupModelBuilder`의 일반 획득 후보 설명 선택, [UI 가이드의 공용 유닛 상세창 항목](../../ui-guide/catalog.js)이다. §3의 사진은 이 가이드에 등록된 2026-11-19 캡처다.

## 5. 원칙 점검

- **SSOT.** 게임 문구의 원본은 각 SO다. 에디터 창은 SO 식별자와 필드 경로별로 미저장 원고를 하나씩 보관하고 성공한 SO의 원고를 제거한다. 편집란·원고 목록·실패 안내가 이 원고와 오류를 함께 읽는다. "쓰는 SO"의 기준은 카탈로그 하나, 분류·제외·이름표는 `GameTextRules` 하나다. "게임 코드가 그 칸을 안 읽는다"는 사실의 원본은 게임 코드이므로 제외 목록이 낡을 수 있다(§6).
- **SOLID.** 모으기·규칙·토큰·직렬화·화면을 나눈다. 새 분류나 제외는 규칙 표만 고친다. 화면은 SO 형식을 모른다.
- **FW 계약.** 에디터 전용 도구이고 런타임 System·Service에 등록하지 않는다. Framework·Systems 코드를 고치지 않고, 내부 구현을 우회하지 않는다(공개 `DatabaseItem.GetData`와 Unity 직렬화만 쓴다).
- **기능 변경의 독립성.**

| 변경 | 고칠 곳 | 확인할 것 |
|---|---|---|
| 새 SO 종류에 분류 제목 주기 | `GameTextRules` 분류 표 한 줄 | 그 분류가 목록에 나오는지 |
| 안 쓰던 칸을 게임이 다시 읽음 | `GameTextRules` 제외 한 줄 삭제 | 그 칸이 나오는지 |
| 토큰 규칙 바꿈 | `GameTextTokens` | 적용 막힘·통과 |
| 여러 칸의 검사·저장·재시도 조건을 바꿈 | `GameTextAssets` | 같은 SO의 칸을 함께 저장·보류하고 다른 SO는 독립적으로 처리하는지 |
| 화면 배치 바꿈 | `GameTextWindow` | 화면만 |
| 게임 화면에서 문구 위치·사용 조건이 바뀜 | GT10 사용처 항목과 해당 화면 예시 | 같은 SO의 다른 문구를 선택했을 때 위치·아이콘이 맞는지 |
| SO 필드 이름이 바뀜 | 제외·이름표에 그 이름이 있으면 그 줄 | 그 칸 |

- **성능.** 카탈로그 수집은 GT1, 외부 변경 갱신은 GT7을 따른다. 사용 화면 이미지는 선택할 때 불러와 재사용한다. 목록 스크롤과 검색 키 입력은 이미 모아 둔 글을 사용한다.

## 6. 한계와 위험

- **제외 목록이 낡을 수 있다.** 게임이 그 칸을 다시 읽기 시작해도 도구는 모른다. 항목마다 이유·날짜를 적고, 관련 화면을 고칠 때 함께 본다. 원본 쪽에 표시를 두는 안(안 쓰는 필드에 `[HideInInspector]`를 붙이거나 지움)은 SO 코드 변경이라 이번 범위에서 뺐다.
- **첫 저장의 git 차이.** 한글 그대로 적힌 에셋을 도구로 저장하면 그 에셋의 한글 줄이 모두 `\uXXXX`로 바뀐다. 동작은 같다.
- **검사 범위.** 토큰과 `GetData()` 검사를 통과해도 전체 DB 검사(부트)와 같지는 않다. 틀 숫자 자리(`{0}`·`{1}`)를 지우는 것은 토큰 종류 규칙이 막는다.
- **조건부 글.** §2.3의 글은 고쳐도 화면에 안 보일 수 있다.
- **코드에 적힌 글.** 아이템 효과 본문 등은 이 도구 밖이다(§2.4).
- **조사 방법.** §2의 판정은 코드 정적 추적이다. 프리팹 연결이나 실행 화면으로 확인하지 않았다.

## 7. 결정

**사용자가 정한 것 (2026-11-25)**
- 게임이 쓰는 SO·글만 넣는다.
- 분류는 "한국어 제목(SO 클래스 이름들)" 꼴이다.
- **Q-GT3 확정.** 여러 SO와 칸을 오가며 원고를 모은 뒤 [모두 적용] 한 번으로 SO별 검사와 즉시 저장을 진행한다. 일부 SO가 실패하면 성공분은 저장하고 실패 SO의 원고·사유를 남겨 다시 적용한다. 저장 및 Undo 단위는 GT6~GT7을 따른다. 엑셀/CSV 교환은 범위 밖이다.
- 하나의 검색창에서 한글과 영어로 찾는다. 검색 필드와 일치 예시는 GT4에 둔다.
- 글을 고칠 때 사용되는 UI를 알아볼 수 있도록 화면 전체에서 문구의 위치와 함께 쓰이는 아이콘을 안내한다(GT10).
- 단축키는 GT9의 다섯 가지를 둔다. 고치던 글 되돌리기는 Esc가 아니라 Ctrl+Z다.

**결정 대기**

| ID | 물음 | 권장 |
|---|---|---|
| Q-GT1 | 도구 이름·메뉴 | A `ProjectL > 게임 글 편집` |
| Q-GT2 | 화면 구성 | A 분류 → 에셋별 글 목록 → 아래 고치기 칸 / B 에셋 × 칸 표 |
| Q-GT4 | 토큰 종류가 바뀐 글 | A 적용을 막음 / B 경고만 |
| Q-GT5 | 칸 한국어 이름표 | A 둠(없는 칸은 Unity 표시 이름) / B 두지 않음 |
| Q-GT6 | 분류 표에 없는 SO | A 한글 든 칸이 있을 때만 "기타"로 보임 / B 보이지 않음 |
| Q-GT7 | 조건부 글(§2.3) | A 그대로 보임 / B 조건까지 걸러 안 보임(규칙이 늘어남) |

권장은 모두 A다.

**설계에서 정한 것 (확인 대상)**
- P1 제외 규칙의 자리는 도구 안 표다(SO 코드는 고치지 않음).
- P2 "지금 데이터로는 안 나오는 글"(§2.2 끝 두 줄)은 뺀다.
- P3 고치기 전 글에 없던 토큰은 넣을 수 없다. 빈 칸에 토큰을 새로 넣는 일도 인스펙터에서 한다.
- P4 대표 이름은 `displayName`·`eventName` 칸 값이고, 없으면 에셋 파일 이름이다.
- P5 재생 중에도 적용을 막지 않는다.
- P6 새 시험 코드는 만들지 않는다. 확인은 Unity에서 직접 한다.

## 8. Phase와 인수 기준

| Phase | 내용 | Unity 확인 |
|---|---|---|
| GT-a 보기 (코드 반영) | 규칙 표, 분류·결과·한글/영문 검색, 사용 화면·문구 위치·아이콘(GT10) | §2.1의 빈 칸을 포함한 등록 범위 확인. 처음 쓰는 작업자가 설명 없이 `출혈`, `BLEEDING`, `출혈 description`으로 같은 에셋의 설명을 찾는지, 0건에서 전체 검색으로 돌아가는지 확인. Dark·Light와 최소 창 크기에서 클릭 영역과 글 잘림 확인 |
| GT-b 고치기 (일괄 적용, Unity 확인 대기) | 여러 원고 보관, SO별 검사·즉시 저장, 실패 목록·재시도, Undo/Redo, 외부 충돌, 단축키(GT9) | 3개 SO 중 한 SO의 한 칸에 토큰 오류를 두어 다른 2개 SO만 저장되는지 확인. 실패 SO의 정상 칸도 원고로 남고, 오류 수정 후 그 SO의 모든 칸이 함께 저장되는지 확인. SO별 Undo/Redo, 외부 dirty 에셋 보호, 창 닫기·재컴파일·한글 조합은 계획의 GT-b Unity 확인 절차를 따른다 |
| GT-c 문서 | 사용법 문서, 설계 구현 메모, 묶음 끝 검토 | 기획자 사용법에 §3처럼 실제 화면에서 위치를 찾는 예를 한 건 포함 |

GT-a의 사용 화면 확인에서는 처음 쓰는 작업자가 ‘끌어오기 · 설명’을 선택한 뒤 **게임의 어느 화면, 어느 카드, 어느 문구가 바뀌는지** 짚을 수 있어야 한다. ‘출혈 · 설명’과 ‘출혈 · 성장 설명’을 번갈아 골라 같은 아이콘에 서로 다른 화면 안내가 붙는지 확인한다. 사용처가 여러 곳인 칸, 사진 없는 칸, 아이콘 없는 칸도 확인한다. GT-b에서는 사진을 확대하거나 다른 사용 화면·검색·문구로 이동한 뒤, 원고 전체를 다시 열어 입력이 보존되고 일괄 적용 대상과 일치하는지 확인한다.

Phase마다 멈추고 보고한다.

## 9. 조사 근거 — 넣는 글이 화면에 나오는 곳

| 클래스 | 화면에 나오는 곳 | 근거 |
|---|---|---|
| TraitVisualDataSO | 유닛 정보창·덱 상세의 특성 이름·설명, 레벨업 카드(성장 이름·설명), 훈련소 등급 설명, 먼지 연막 칸 호버, 발동 때 몸 위 글자 | `UnitCardTraitContent.cs:192`, `TraitGrowthPopupModelBuilder.cs:94`, `TrainingRankDescription.cs:38`, `CombatTraitFeedbackPlayback.cs:135` |
| UnitVisualDataSO | 유닛 HUD·정보창·덱 카드·훈련소 이름, 구조물 정보창·장애물 호버 설명 | `FieldUnitPresenter.cs:606`, `CombatUnitInfoView.cs:259` |
| UnitStatusVisualDataSO | 상태 아이콘 호버 제목·본문 | `CombatUnitStatuses.cs:45` |
| ConsumableItemVisualDataSO | 가방·장착 칸 호버 제목, 상점 카드 그림 호버 본문, 발동 때 머리 위 글 | `PackUI.cs:167`, `ItemShopOfferContentBuilder.cs:28`, `CombatMomentCuePlayback.cs:137` |
| ConsumableItemDataSO | 상점 아이템 카드 제목 | `ShopDefinitionAdapter.cs:38` → `ItemShopOfferContentBuilder.cs:25` |
| ArtifactViewDataSO | 아티팩트 팝업 상세 이름·설명 | `ArtifactBoardRefresher.cs:62`·`:91` |
| StageOfferTextDataSO | 팝업 제목·버튼·골드·가격·카드 줄·오류 안내, 맵 건물 호버 | `StageOfferLayoutView.cs:163`, `StageNodeHoverInfo.cs:139` |
| RecoveryOptionVisualDataSO | 회복 카드 제목·본문 | `RecoveryPopupModelBuilder.cs:51` |
| TutorialDefinitionDataSO | 튜토리얼 설명 상자, 실습 안내, 막힌 조작 안내 | `TutorialViewUIDisplay.cs:87`·`:101`·`:186` |
| 지형·오브젝트·기믹 10종 | 전투 중 칸 호버 제목·본문, 일부는 상태 설명의 출처 이름 | `CombatEnvironmentText.cs`, `CombatEnvironmentDescriptionFactory.cs` |
| RailwayVisualDataSO | 열차 경고 안내 문구, 선로 칸 호버 | `FieldRailwayPresenter.cs:152` |
| BossPatternVisualDataSO | 보스를 고른 유닛 정보창의 패턴 칸 호버 | `CombatBossPatternTexts.cs:92` |
| Stage1BossVisualDataSO, TailBossVisualDataSO | 보스 경고 칸·꼬리 칸 호버 | `CombatEnvironmentText.cs:242`·`:260` |
| PlayerSkillVisualDataSO | 스킬 버튼 호버, 유닛 카드, 로비 메인 카드, 보스 보상 강화 카드 | `CombatActionPanel.cs:298`, `PlayerSkillUpgradeLayout.cs:72` |
| CategoryVisualDataSO | 곡사 칸 호버 설명 | `UnitCardTraitContent.cs:66` |
