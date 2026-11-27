# 덱 UI 프리팹 정리 — 설계·작업 기록 (2026-11-19)

## 승인 범위와 원인

사용자 승인: 기획자가 수정한 디자인을 유지하면서 덱 UI를 `DeckEditUI.prefab`에 모으고, `StageSelect`에는 한 벌만 연결한다. Core는 수정하지 않는다.

공용 `ScrollPanelPresentation.prefab`에 덱 콘텐츠·상세창·출전 확인창이 들어갔고, 씬에는 이전 덱 콘텐츠가 별도로 남았다. 공용 두루마리를 쓰는 다른 화면에도 덱 UI가 상속된다. `UISystem.BindScene`은 비활성 UI도 등록하므로 숨김으로 해결할 수 없다. 중복 등록에서 초기화가 중단된 뒤의 `DeckCombatConfirm -> DeckEdit` 부모 오류는 부분 등록 상태에서 발생한 후속 오류다.

## 설계

- 공용 두루마리는 배경·펼침 연출·ContentRoot만 소유한다. 덱 전용 콘텐츠와 상세창 Canvas는 덱 프리팹이 소유하는 nested prefab 추가 객체로 옮긴다.
- 기획자의 위치·크기·이미지·문구와 슬롯·상세창 nested prefab 오버라이드를 보존한다. 덱 전용 두루마리 크기 설정도 DeckEditUI 안의 오버라이드로 옮긴다. 공용 기본값은 덱 콘텐츠가 들어가기 전 `ab8bee559` 기준으로 분리한다.
- StageSelect의 풀린 덱 루트와 내부 복사본을 DeckEditUI 프리팹 인스턴스 하나로 교체한다. 기존 부모·형제 순서와 StageScreenRoot의 덱 참조는 유지한다.
- UI 등록 단위는 기존 `DeckEdit -> StageSelect`, `DeckSlotInfo -> DeckEdit`(Parallel), `DeckCombatConfirm -> DeckEdit`를 유지한다. 위젯·버튼은 추가 등록하지 않는다.
- `BindScene` 등록, 기존 PopupViewScope/UISystem 개폐, UIInputBinding 입력, 씬 해제 수명을 유지한다. 중복 무시 코드나 새 서비스·수명 경로를 만들지 않는다.

## 규약 검토

- SSOT: 덱 레이아웃 원본을 DeckEditUI 한 곳으로 만든다. 규칙·런타임 상태는 변경하지 않는다.
- SOLID: 공용 연출과 덱 표현의 책임을 분리한다(S). 기존 UIBase/입력 계약과 확장점을 유지한다(O/L/I/D). 새 추상화는 추가하지 않는다.
- JMH/FW: Factory·Global Group·루트 Export·소비자 조회와 FW-001/002/003 서비스 조립은 변경하지 않는다. 기존 FW-008/009 UI 등록·이력 전제조건을 충족하도록 에셋을 정리한다.
- 기능 변경의 독립성: 이전에는 덱 편집이 공용 두루마리 사용자 전체에 전파됐다. 이후에는 DeckEditUI와 그 하위 전용 구성만 수정한다. 공용 펼침 연출을 바꾸는 경우에만 다른 팝업까지 확인한다.
- Core·FieldCamera·Architecture·DeckCardList·CombatUnitInfo·기존 사용자 변경은 범위 밖이다.

## Phase 1 — 에셋 소유권·씬 참조 정리

1. 현재 세 에셋의 원본을 메모리에 보관하고, 이동 대상·외부 참조를 확인한다.
2. 기획자 디자인을 DeckEditUI로 이동하고 공용 두루마리에서 분리한다.
3. StageSelect의 옛 덱 하위 트리를 프리팹 인스턴스 한 벌로 교체한다.
4. 직렬화 ID·참조·nested prefab·UI 등록 수·디자인 보존과 변경 범위를 정적으로 확인한다.
5. 결과를 기록하고 보고한다. 시험 코드·MSBuild·커밋·push는 하지 않는다. 컴파일·재생은 사용자 Unity 확인으로 남긴다.

진행 상태: Phase 1 에셋 정리·정적 검수 완료. 컴파일 미확인, Unity 재생·화면 확인 미실행.

## Phase 1 결과

- 공용 두루마리에 있던 덱 전용 직렬화 객체 176개를 DeckEditUI로 이동했다. 위치·크기·이미지·문구·중첩 슬롯/상세창 오버라이드는 참조 ID 이동과 YAML 공백 정리 외에 동일하다. 덱 두루마리의 1840×1020 크기와 여백도 덱 인스턴스 오버라이드로 보존했다.
- DeckEditUI의 기존 공개 직렬화 참조 ID를 유지하고, 중첩 DeckSlot·SlotInfoPannel의 원본 컴포넌트에 직접 연결했다. 공용 두루마리에는 덱 화면·상세창·확인창이 없다.
- StageSelect의 이전 덱 하위 직렬화 객체 198개를 제거하고 DeckEditUI 프리팹 인스턴스 한 벌로 교체했다. 기존 StageSelectPanel의 자식 순서와 StageScreenRoot.deckEditUI 참조 ID를 유지했다. 덱 밖의 씬 객체 56개는 변경하지 않았다.
- 중첩 프리팹을 펼친 파일 검사 결과: 변경 전 DeckEdit 1 / DeckSlotInfo 5 / DeckCombatConfirm 5 → 변경 후 각각 1개. 회복·상점·특성 성장에 덱 UI가 상속되는 원인도 제거됐다.
- 세 에셋의 직렬화 ID 중복·로컬 참조 누락 없음. 중첩 프리팹의 source ID·오버라이드 target·stripped instance 연결 확인. 덱 참조는 Panel 아래에 있고, 출전 확인창은 부모 Canvas를 공유한다. 별도 정렬 Canvas 하나는 상세창만 직접 감싼다. Inspector 버튼 영구 이벤트 연결은 없다.
- `git diff --check` 대상 세 에셋 통과. 에셋 재귀 참조 검사는 파일 정적 검사이며 Unity import/컴파일/재생 성공을 뜻하지 않는다.
- C#·Core·보호 영역·기존 FMOD 캐시 변경에는 손대지 않았다. 시험 코드·도우미·MSBuild·커밋·push 없음.

## Unity에서 남은 확인

1. 변경을 가져온 StageSelect 씬에서 DeckEditUI가 프리팹 인스턴스 하나인지 확인한다.
2. 정상 Boot 경로로 StageSelect에 진입해 중복 UIId 및 부모 UI 미등록 오류가 사라졌는지 확인한다.
3. 덱 열기 → 슬롯 상세 보기/닫기 → 전투 노드 출전 → 빈 덱 칸이 있을 때 확인창을 확인한다. 기획자 배치와 상세창 정렬도 확인한다.
4. 회복·상점·특성 성장 팝업에 덱 UI가 함께 나타나지 않는지 확인한다.

이후 덱 전용 배치는 `Assets/ProjectL/Prefabs/UI/Deck/DeckEditUI.prefab`에서 수정한다. 공용 ScrollPanelPresentation에는 덱 콘텐츠를 Apply하지 않는다.

## Phase 2 — Scene/Game 배치 차이 수정 (사용자 후속 요청)

사용자 첨부 화면: Scene에서는 맞지만 Game에서는 덱 제목·오른쪽 카드·확정/닫기 버튼이 잘린다. Scene의 디자인을 유지하도록 수정한다.

원인: `ScrollContentFit`이 재생 시 1920×1080 프레임을 안전 영역에 꽉 맞추면서 저작 배율 0.62를 약 0.70083으로 덮어쓴다. 덱 제목과 버튼 일부는 프레임 경계 밖에 저작돼 있다. 또한 Scene의 RevealViewport는 1340.3×775인데, 런타임 두루마리 여백으로 다시 계산하면 ContentRoot/마스크가 1345.6×760이 된다. CanvasScaler는 기존 1920×1080, Scale With Screen Size 설정이다.

설계·Task:

1. ScrollContentFit에 저작 배치 유지 옵션을 추가한다. 최초 활성화 때 위치·배율을 한 번 보관하고 기준 viewport 대비 비율만 적용한다. 프레임 크기·앵커·자식 위치는 유지한다. 다시 열 때 누적 축소되지 않도록 최초 기준을 재사용한다.
2. 이 옵션은 DeckEditUI만 켠다. 기준 viewport는 Scene의 1340.3×775로 두고, 두루마리 여백과 ContentRoot 미리보기 크기도 이 값에 맞춘다. 기존 다른 팝업의 기본 fit 동작은 유지한다.
3. 프리팹 ID·참조·저작 배치 보존과 화면 크기별 배율 계산을 정적으로 대조한다. 컴파일·재생은 사용자 Unity 확인으로 남긴다.

UI 등록·입력·부모/Policy·서비스 조립·Core 규칙은 변경하지 않는다. SSOT는 덱 프리팹의 저작 배치이며, 공통 위젯은 크기 대응만 담당한다. 기존 호출 계약과 기본 동작을 유지하는 선택 설정으로 덱 표현 수정의 영향 범위를 제한한다(SOLID·기능 독립성). FW 등록/수명 경로를 추가하지 않는다.

진행 상태: Phase 2 구현·정적 검수 완료. 컴파일 미확인, 실제 Unity 재생·화면 확인 미실행.

- `preserveAuthoredLayout`은 DeckEditUI만 활성화했다. 최초 위치·배율을 저장해 viewport 크기 비율을 적용하며, 기본 모드의 1920×1080 등 referenceSize 기반 fit 계산은 유지한다.
- 덱의 contentInset은 (102.65, 122.5)로 맞췄다. 1840×1020 종이에서 런타임 표시 영역도 Scene과 동일한 1340.3×775가 된다. ContentRoot 미리보기 크기도 동일하게 정리했다.
- 프리팹에서 바뀐 직렬화 객체는 두루마리 오버라이드와 ScrollContentFit 컴포넌트 두 개뿐이다. 각 카드·제목·버튼의 RectTransform, 이미지, 중첩 프리팹 오버라이드는 그대로다. 로컬 참조 누락·ID 중복 없음. 씬의 덱 UIId 세 종류는 계속 각각 1개다.
- 정적 계산에서 1920×1080·1280×720의 배율은 저작값 0.62를 유지한다. 1024×768·2560×1080·1080×1920에서는 종이와 콘텐츠가 같은 비율로 축소돼 제목과 오른쪽 버튼이 표시 영역 안에 남는다. 이 계산은 Unity 해상도별 실제 표시 검증을 대신하지 않는다.
- Core·로드아웃·다른 팝업 프리팹은 이번 Phase에서 수정하지 않았다. 시험 작성·MSBuild·커밋·push 없음.
- Unity 확인: 기존 재생을 종료한 뒤 다시 시작해 일반 덱 편집과 전투 출전의 제목/오른쪽 카드/버튼, 창을 닫았다 다시 열기, Game 해상도 변경을 확인한다. 이미 재생 중인 객체에는 프리팹 변경이 온전히 반영되지 않을 수 있다.

## Phase 3 — 대기 유닛 카드 잘림 수정 (사용자 후속 요청)

사용자 요청: 편성에서 내려온 유닛 카드가 대기 유닛 영역에서도 온전히 보이게 한다.

원인: OwnedScrollView의 Content에 1.5배 확대가 남아 있지만 LayoutOwnedSlots는 Viewport와 Content를 같은 배율로 계산한다. 카드 배경 높이는 170, 확대 후 255인데 마스크 높이는 225라 아래쪽이 잘린다. Viewport는 갈색 배경과 위치·크기도 다르다. 카드 루트 너비 150보다 실제 배경 너비 210이 커서 기존 간격 50과 좌우 여백 25도 부족하다.

설계·Task:

1. 대기 목록의 Content 배율을 1로 정리한다. 기존 바깥 배율 0.9와 내부 배율 1.5를 목록 루트의 1.35로 모아 카드의 실제 표시 크기를 유지한다. 목록 루트 범위는 현재 갈색 배경에 맞추고 배경 자체의 화면상 위치·크기·9-slice 배율은 보존한다.
2. Viewport를 목록 루트 내부 20 여백에 맞춘다. 카드 간격은 70, 배치 여백은 (40, 20)으로 정해 배경·이름·정보 버튼이 마스크 안에 들어가게 한다. 기존 슬롯 8개의 Scene 미리보기도 같은 런타임 배치 값으로 맞춘다.
3. 카드 0/1/여러 개, 가로 스크롤 양 끝의 경계와 참조를 정적으로 검사한다. 기존 카드 원본·C#·상위 덱 배치·씬·Core는 수정하지 않는다. UI 등록·부모·Policy·UIInputBinding·Factory/Group/Export/소비 경로·개폐 수명은 유지한다.

SSOT는 DeckEditUI 프리팹의 목록 설정과 기존 LayoutOwnedSlots다. 새 배치 계산·서비스를 추가하지 않는다. SOLID의 기존 책임/계약과 JMH/FW 조립 경로를 유지하고, 대기 목록 표시만 바뀌도록 영향 범위를 제한한다.

진행 상태: 에셋 수정·정적 검수 완료. 컴파일 미확인, Unity 재생·표시 확인 미실행.


Phase 3 결과:

- DeckEditUI의 대기 목록 루트·배경·Viewport·Content와 여백 설정, 기존 8개 카드의 미리보기 위치만 수정했다. OwnedUnitSlot 원본과 C#·씬·Core는 변경하지 않았다.
- 기존 배경 중심 (769.2, 94.49998), 크기 1575×315, 아트 배율 0.9와 카드 합성 배율 1.35를 유지했다(직렬화 소수점 오차 0.001 미만). Viewport는 약 1126.67×193.33이며 카드 배경은 세로 10~180 안에 들어간다. 이름·정보 버튼도 이 범위 안에 있다.
- 기존 LayoutOwnedSlots 계산으로 카드 0/1/5/6/8/12개와 가로 스크롤 시작·끝 경계를 대조했다. 첫·마지막 카드 바깥 테두리에 10 이상 여백이 남고 카드 간 배경 겹침이 없어졌다. 이는 파일 값의 정적 계산이며 Unity 실행 검증을 대신하지 않는다.
- 직렬화 객체 202개에서 ID 중복·로컬 참조 누락 없음. StageSelect의 DeckEdit/DeckSlotInfo/DeckCombatConfirm는 계속 각각 1개다. git diff --check 통과. 시험 코드·MSBuild·커밋·push 없음.
- 사용자 Unity 확인: 재생을 다시 시작하고 유닛 교체로 대기 목록에 내려온 카드의 초상화·이름·정보 버튼 전체 표시, 여러 카드의 가로 스크롤 양 끝, 필터 전환 후 표시를 확인한다.

## Phase 4 — 대기 유닛 병종 아이콘 정렬 (사용자 후속 요청)

사용자 요청: 대기 유닛의 병종 아이콘을 모두 왼쪽 위에 잘 보이게 정렬한다.

확인: OwnedUnitSlot의 Category는 PortraitMask 안에 있으며 모든 카드가 같은 RectTransform을 쓴다. 카드 외곽보다 작은 초상화 영역을 기준으로 배치돼 캐릭터와 겹친다. Heavy/Cannon/Rider의 Sprite 비율도 다른데 PreserveAspect가 꺼져 있다. 카드마다 별도 위치 오버라이드는 없다.

작업 범위: OwnedUnitSlot 프리팹의 Category를 초상화 마스크에서 분리하고 카드 왼쪽 위의 CategoryBadge 아래에 배치한다. Badge는 기존 카드 배경 Sprite를 재사용해 캐릭터와 대비를 확보하며, 카드 외곽에서 10 여백·50×50 크기로 고정한다. 아이콘은 안쪽 5 여백의 40×40 칸, 왼쪽 위 pivot과 PreserveAspect로 정렬한다. 초상화 뒤에 가려지지 않도록 뒤쪽 sibling에 둔다. 장식 Image는 RaycastTarget을 끈다.

SSOT는 OwnedUnitSlot 한 프리팹이다. 기존 categoryIcon 참조·SO 이미지 조회·UIWidgetBase·UIInputBinding·덱 화면 등록/수명·Factory/Group/Export/소비 경로를 유지한다. 새 UI 등록·C#·Core 변경은 없다. 기존 책임/계약과 SOLID·JMH/FW를 유지하며 편성 카드·상세 UI·다른 상점에 영향이 없도록 대기 카드 표시로 한정한다.

진행 상태: 프리팹 수정 및 정적 검수 완료. 컴파일 미확인, Unity 재생·표시 확인 미실행.


Phase 4 결과:

- OwnedUnitSlot의 초상화 마스크에서 Category를 분리하고, 초상화 다음 sibling인 CategoryBadge 아래로 옮겼다. 기존 카드 Sprite의 밝은 배경을 재사용하고 작은 배지에 맞게 9-slice 배율을 4로 설정했다. 기존 categoryIcon 직렬화 ID와 런타임 연결은 유지한다.
- Heavy/Cannon/Rider의 Sprite rect 비율로 계산한 표시 경계는 모두 카드 외곽 왼쪽·위 15에서 시작한다. 최대 40×40 칸 안에서 원본 비율을 유지한다. 배지와 아이콘은 카드/목록 마스크 경계 안에 있고, 장식 RaycastTarget은 껐다.
- 기존 직렬화 객체 4개 수정·배지 객체/컴포넌트 4개 추가. ID 중복·로컬 참조 누락·부모/자식 불일치 없음. 참조된 덱 프리팹의 병종별 위치 오버라이드가 없어 기존 카드 8개와 새로 생성하는 카드 모두 같은 원본을 따른다.
- C#·Core·SO·Sprite 원본·배치 카드·상세 UI는 변경하지 않았다. git diff --check 통과. 시험 작성·MSBuild·커밋·push 없음.
- 사용자 확인: Unity 재생을 다시 시작하고 Heavy/Cannon/Rider를 대기 목록에 놓아 왼쪽 위 정렬·캐릭터 대비·정보 버튼/카드 클릭을 확인한다.
