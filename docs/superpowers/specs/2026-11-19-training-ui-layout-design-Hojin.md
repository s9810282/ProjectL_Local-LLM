# 훈련소 유닛 목록·특성 2칸 배치 시안 — Hojin (2026-11-19)

상태: **사용자 배치 승인 및 구현 반영(2026-11-19), Unity 기본 진입·선택·닫힘 확인, 사용자 배치 검토 대기.** 기존 두루마리 안에 구현하며 화면 제목은 **훈련소**다. Core는 수정하지 않는다. 정확한 최대 단계 문구는 §4의 공개 데이터 대기 항목으로 남긴다.

## 1 요청과 화면 구성

- 기존 독립 `Training/TrainingUI.prefab` 안의 두루마리 콘텐츠를 수정한다. 다른 상점·회복·레벨업 TraitGrowthUI에는 디자인 변경을 전파하지 않는다.
- 왼쪽은 보유 유닛 목록, 오른쪽 위는 선택한 유닛의 특성 2칸, 오른쪽 아래는 선택한 특성의 현재 효과·강화 후 효과를 함께 보여 준다. 화면을 유닛 선택/특성 선택 단계로 통째로 교체하지 않는다.
- 유닛 목록 **왼쪽**에 세로 Scrollbar를 둔다. 휠·드래그·스크롤바 입력을 지원하고 Viewport 밖의 행은 마스크로 가린다.
- 확정 출전 덱 유닛을 `RunDeckSnapshot.OrderedIds` 순으로 먼저 표시하고, 나머지 보유 유닛은 기존 보유 목록 순으로 뒤에 둔다. `CharacterInstanceId`로 중복을 제거한다. 메인 캐릭터를 목록에 두 번 생성하지 않는다. 오른쪽 선택 유닛 초상화는 같은 유닛의 상세 표시이므로 목록 중복과 다르다.
- 특성 카드를 눌러 미리 보고 하단 오른쪽 강화 버튼으로 제출한다. 하단 왼쪽은 나가기, 하단에는 보유 골드와 강화 비용을 확인할 수 있는 자리를 둔다.
- `선택됨`, `이번 이벤트에서 1회 강화 가능` 문구와 도장은 넣지 않는다. 선택 표시는 테두리로 표현한다. 이 문구를 생략하는 것이 Core의 방문당 구매 제한을 변경하는 뜻은 아니다.
- 최대 단계 카드는 화면에 남기되 어둡게 표시하고 선택·강화 입력을 받지 않는다. 고유 특성은 현재 운영 데이터에서 훈련 대상이 아니므로 강화 카드로 배치하지 않는다.
- 새 레이어 이미지는 UI 작업자가 제공할 예정이다. 시안 이미지는 완성 에셋으로 사용하지 않는다. 같은 역할의 배경·프레임·등급 배지는 같은 Sprite를 연결하고 선택 테두리·비활성 Tint를 별도 상태로 표현한다.

## 2 시안과 구현 방식

검토한 방향:

1. 기존 유닛/특성 단계 전환 유지: 각 단계의 배치는 바꿀 수 있지만 유닛 목록과 특성 비교를 동시에 보는 요청에 맞지 않는다.
2. **훈련소 안에 목록과 상세를 함께 배치:** 사용자 시안과 일치한다. 기존 훈련소 등록 단위는 유지하고 내부 표시·선택 부품을 분리한다. 일반 상점의 모델에 새 레이아웃 분기를 계속 추가하지 않는다.

시안은 두 번째 방향을 보여 준다. 대략 왼쪽 31%, 오른쪽 66%를 사용하고 사이에 여백을 둔다. 비율·색·여백은 검토용이며 사용자 피드백 후 확정한다. 초기 유닛은 확정 출전 순서의 첫 유닛, 특성은 해당 유닛의 첫 훈련 후보를 선택한다. 후보에 없는 특성에는 자동으로 선택하지 않는다.

권장 오브젝트 이름:

```text
TrainingUI                         등록 화면, UIId.Training
  Layout
    ScrollPanelPresentation        기존 두루마리 개폐 연출
      …/ScrollContentFrame
        Title / Prompt
        OwnedUnitScroll
          Viewport/Rows            UnitRow0~6, 미리 배치
          LeftScrollbar
        SelectedUnitPortrait / SelectedUnitName / TraitHeader
        TraitSlot1 / TraitSlot2
        TraitEffectComparison      Current/NextDescriptionScroll
        GoldText / ExitButton / UpgradeButton / PriceText
        ErrorPanel
```

공유 이미지 연결은 `UnitRowBackground`, `UnitPortraitFrame`, `TraitCardBackground`, `TraitIconBacking`, `RankBadge`, `SelectionOutline`, `DetailBackground`, `ButtonBackground`처럼 역할별로 나눈다. Unity 레이어와 그림 파일의 레이어를 혼동하지 않는다. 같은 Sprite를 쓰는 것과 다른 상점의 프리팹을 다시 중첩하는 것은 별개다.

## 3 확인한 Core·Buffer 사실

- `Application/Shop/TrainingRules.Choices`는 카탈로그의 `IsTrainable`이 참이고 현재 등급에서 더 올릴 수 있는 특성만 공개한다. `DeadHand`는 명시적으로 제외하며 사용 불가 특성도 제외한다.
- `TraitGrowthDefinition.IsTrainable`은 `MaxRank > 1`이다. 출처가 고유라는 이유만으로 모두 금지하는 규칙은 없지만, 현재 Playerable 유닛 SO의 고유 특성은 훈련 정의가 없거나 등급 확장이 없고, `DeadHand`는 위 제외 조건에 걸린다. 따라서 **현재 데이터 기준** 고유 특성은 훈련소 강화 대상이 아니다.
- 운영 성장 단계는 레벨 2·3에 특성 획득을 두고 있다. 두 강화 칸은 이 두 획득 자리의 표현으로 설계한다. Core가 새 후보를 더 제공하는 경우 View에서 조용히 잘라 버리지 않고 계약/구성을 검증한다.
- 모든 특성의 최대 등급이 3은 아니다. 현재 `DustScreen`, `Sacrifice`는 Rank2까지만 정의한다. View에 `rank >= 3`을 최대 단계 판정으로 넣지 않는다.
- `OwnedCharacterStatsSnapshot.TraitRanks`는 현재 등급을 공개하지만 최대 등급은 공개하지 않는다. `CurrentShopData.TrainingChoices`에는 이미 최대 단계인 특성이 없다. 후보에서 빠졌다는 이유만으로 최대 단계라고 추측하면 훈련 불가/미구현 특성과 구분되지 않는다.
- 확정 덱 순서는 기존 `IRunDeckReadSink`에서 읽을 수 있다. 정렬 때문에 Core의 보유 순서나 덱을 수정하지 않는다.

## 4 최대 단계 표시의 데이터 의존성

기존 Core 전달 문서 §72의 최대 등급 공개 요청에 훈련소 용도를 추가한다. 최대 단계인 카드까지 안전하게 그리려면 보유 특성별 현재/최대 등급과 훈련 대상 여부·불가 사유, 표시용 제목·설명을 Core/Buffer에서 받아야 한다. 현재 `TrainingChoices`의 구매 후보 의미는 유지하고, 구매 가능 여부는 Core 답을 따른다. 훈련비·강화 효과·최대 등급을 View DB에서 다시 계산하지 않는다.

Core 코드 수정은 이번 승인 범위가 아니다. 시안과 계층 준비는 가능하지만 최대 단계 카드의 실데이터 연결까지 완료했다고 보고하지 않는다. 구체 계약은 Core 응답을 받은 뒤 구현 계획에 반영한다.

## 5 제목·설명 원본과 입력/수명

- 훈련 특성 제목·기본 설명: 현재처럼 TraitGrowth SO → Core 스냅샷의 Name/Description을 사용한다.
- 아이콘·수치 문장 형식: 기존 TraitVisual SO와 Core가 제공한 수치를 사용한다. 현재/다음 설명을 나눌 때도 SO를 원본으로 유지한다.
- 화면 제목·버튼·빈 상태·최대 단계 등 UI 문구: 기존 StageOfferText 계열 SO에서 관리한다. 게임 C#에 한국어 UI 문구를 직접 넣지 않는다. 시안의 문구와 40G/250G 등 숫자는 배치 예시이며 운영 값 확정이 아니다.
- `TrainingUI` 하나만 UIBase 등록 단위다. UIId.Training / StageScreenRoot / Exclusive를 유지하며 개폐는 IUISystemService를 거친다. 내부 목록·카드·비교 패널은 위젯이다.
- 버튼은 UIInputBinding/IUIInputReceiver를 사용하고, 선택 상태는 선택 유닛 ID·특성 키 한 곳에서 소유한다. 프리팹 배치와 Core 요청 제출 책임을 분리한다. 재사용·방문 변경·닫기/씬 이탈에서 선택·입력 수명을 정리한다.
- 결과 확인 전 구매 완료로 표시하거나 화면을 닫지 않는다. 기존 방문·요청 번호 검증과 결과 후 나가기 흐름은 유지한다.

## 6 승인 뒤 계획과 검증

1. 시안 피드백 반영 및 배치 확정. 레이어 이미지가 도착하면 같은 배치에서 Sprite만 교체한다.
2. 구현 Task 계획: 전용 표시 모델/선택 연결, Unity 계층, SO 문구, 조립/수명, 정적 확인을 나눈다. Core 의존 항목은 응답 전 완료로 처리하지 않는다.
3. 실제 Unity 표시 스크린샷으로 사용자 재검사. 요청 범위에서 표시를 확인하며, Test 코드·MSBuild·자동 EditMode는 실행하지 않는다.

시안 제출 당시에는 **컴파일 미확인**이었다. 승인 뒤 구현·실제 Unity 검수는 [구현 계획](../plans/2026-11-19-training-ui-layout-plan-Hojin.md)의 최신 기록을 따른다. Core·DeckCardList·CombatUnitInfo·다른 상점 프리팹은 이번 구현에서도 수정하지 않는다. 커밋·push 없음.

## 7 제출 시안 v1

- 도구: 내장 image_gen. 사용자 참조 이미지를 바탕으로 검토용 시안을 생성했다. 실제 Unity 스크린샷이 아니다.
- 이미지: `C:/Users/Hyeon2-400/.codex/generated_images/01a18455-d92b-7e42-8b8f-af8ba87db553/exec-724b8fe2-9e88-418d-bd17-af45d7dd6ee9.png`. 대화에 원본 표시. 게임 리소스로 연결하지 않았다.
- 육안 확인: 왼쪽 목록 바깥쪽 내부에 세로 바 1개, 서로 다른 유닛 행 4개, 오른쪽 특성 2칸, 최대 단계 카드의 어두운 표시, 두 효과 설명 영역, 나가기/강화 버튼을 확인했다. 금지한 두 문구와 도장은 없다.
- 이후 사용자 승인: 이 배치로 기존 두루마리 안에 구현하고, 제목을 훈련소로 표시하며 실제 Unity 스크린샷으로 재검사한다. 이미지의 제목·프레임은 게임에 그대로 넣지 않는다.
