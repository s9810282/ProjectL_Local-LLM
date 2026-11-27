# 텍스트 박스 시안 적용 — 설계·실행 계획 (2026-11-20)

## 승인된 디자인과 범위

사용자가 승인한 시안을 기존 UI에 적용하고 실제 Unity 화면을 캡처한다. Core는 수정하지 않는다.

- 배경 원본은 `Sprites/TextBox/TextBoxTemp.png` 하나를 참조한다. 작은 박스는 Sliced의 테두리 배율로 여백을 확보한다.
- 제목이 있는 공용 호버·병종 설명·상태 설명·버프 설명은 제목 양옆에 갈색 가로선과 작은 마름모 Image를 둔다. 2026-11-20 후속 지시로 점 없는 최초 시안을 대체했다. 장식은 Raycast를 받지 않으며 위치·크기는 RectTransform에서 수동 편집한다.
- 튜토리얼 설명·실습 안내·차단 안내, Notice, 비전투 오류 안내는 배경을 교체한다.
- 설정 확인·Notice 확인·덱 출전 확인은 기존 설정의 `5_225.png` 버튼 모양을 사용한다. 긍정 버튼은 초록, 부정 버튼은 빨강, 문자는 크림색이다. 출전/취소 등 기존 문구와 동작은 유지한다.
- 고정 카드·유닛 정보 전체 배경 및 현재 사용하지 않는 옛 HUD/Pack 설명창은 범위 밖이다.

## 구조·규약 검토

9개 기존 프리팹의 13개 박스 표현만 수정한다. 공용 HoverPannel 하나가 노드·전투 환경·특성·스킬 설명에 반영된다(SSOT). TitleLine은 기존 화면 내부 장식이며 새 UIId/서비스/Canvas를 만들지 않는다.

기존 Factory → Global UI Context → UISystem 등록/BindScene → 각 UI Open/Hide 경로와 부모·정책·수명은 유지한다. Button과 UIInputBinding의 참조·수신자·슬롯은 유지하고 Image 및 TargetGraphic만 보완한다. 별도 이벤트 구독이나 직접 Core 접근은 없다.

SOLID: 표현 책임만 프리팹에 두고(SRP), 기존 입력/표시 계약으로 확장하며(OCP), UIBase 계약을 유지하고(LSP), 새 소비자 인터페이스 없이(ISP), 기존 조립 의존성을 유지한다(DIP). FW-001/002의 등록 및 모듈 수명 변경은 없다. 관련 없는 기능 코드 수정 없이 각 프리팹에서 표현을 독립적으로 조절한다.

## Phase T — 시안 적용과 확인

- [x] 기존 프리팹·참조·배경·활성 사용처 확인.
- [x] 13개 배경, 4개 제목 장식, 3종 확인 버튼 적용.
- [x] 에셋 참조·중복 fileID·입력 연결·diff 정적 검수.
- [x] 사용자가 요청한 Unity 실행·대표 화면 캡처 및 필요한 표현 보정.
- [x] 결과·미확인 항목 기록 후 보고하고 중지.

시험 코드·시험 도우미·MSBuild·커밋·push는 수행하지 않는다. C# 컴파일 미확인과 실제 UI 실행 관찰 결과를 구분한다.

## Phase T 결과 — 2026-11-20

- 9개 프리팹의 배경 13곳이 같은 TextBoxTemp GUID를 참조한다. 제목선 8개(4쌍)는 Raycast를 받지 않는 내부 Image다. 새 UIId·Canvas·서비스·C# 코드는 없다.
- 기존 UIInputBinding·UIBase·GlobalUIBase 등 동작 컴포넌트는 작업 직전 파일과 동일하다. 새 참조 누락·중복 fileID·CanvasRenderer 중복은 최종 검사에서 0개다.
- 첫 재생에서 확인 버튼에 CanvasRenderer가 중복 추가된 것을 발견하여 기존 Renderer를 재사용하도록 보정했다. Unity Refresh 후 출전 확인 열기 → 취소 → 다시 열기 → 출전 → Combat 진입, Notice 예 → 전투 시작을 확인했다. 이후 구간 로그의 해당 Transform 오류와 Exception은 0개다.
- 실제 캡처: 스테이지 노드, 병종 툴팁, 덱 출전 확인, 설정 예/아니요, Global Notice, 전투 벽 설명, 튜토리얼 설명, 튜토리얼 실습 안내. 원본 8장과 모음은 `docs/superpowers/screenshots/2026-11-20-text-box-style/index.html`에 있다. Full HD(1920×1080) Game View를 에디터 화면 크기로 표시한 캡처이며 합성하지 않았다.
- 개별 버프/디버프 2종, 비전투 ErrorPanel 3종, 튜토리얼 별도 BlockedNotice는 배경·참조·여백을 에셋에서 확인했다. 해당 상태를 실제 게임에서 발생시킨 캡처와 다른 해상도 확인은 미실행이다.
- 실행 중 OptionCanvas는 원본 프리팹에서 비활성 상태여서 설정 확인창 캡처 중에만 활성화했다. 원본 활성 상태는 변경하지 않았다. 확인용 Play From Boot 덮어쓰기·튜토리얼 사용은 다시 껐고 시작 구간은 원래 NonCombat으로 돌렸다. 재생은 종료했다.
- 작업 도중 GlobalUICanvas의 초상화 블록 재배치·Canvas 활성값·기존 앵커 등 외부 편집이 관찰되어 그대로 보존했다. `git diff --check`의 공백 경고 2곳은 이 외부 직렬화 블록의 빈 필드 끝 공백이며 이번 장식 추가의 참조 문제는 아니다.
- Core·FieldCamera·Architecture·씬 파일은 수정하지 않았다. C# 변경 없음, **컴파일 미확인**. 사용자 인수는 아직 받지 않았다.

## 제목 장식 후속 변경 — 수동 배치 (2026-11-20)

- 사용자 요청: 길어진 선과 마름모를 유지하되 Horizontal Layout Group 자동 배치를 없애고 직접 위치·크기를 조절한다. 앞선 자동 배치 결정은 이번 지시로 대체한다.
- 대상은 앞서 장식을 넣은 GlobalUICanvas/HoverPannel, UnitInfoPanel/CategoryAbility/Panel, DeckUI/StatusTooltipPanel, HUD/BuffPanel 네 곳의 TitleRow다.
- [x] TitleRow의 HorizontalLayoutGroup과 직계 자식 5개의 LayoutElement 제거.
- [x] 저장된 너비가 0인 선·제목에 기본 너비와 좌우 대칭 위치를 지정. 기존 TitleRow 외곽·텍스트·이미지·참조는 유지.
- [x] 관련 없는 블록 보존·로컬 참조·입력 및 등록 컴포넌트 동일 여부 정적 검수.
- 새 C#·시험·서비스·UIId·Canvas를 추가하지 않으며 기존 UI 등록·바인딩·개폐 수명은 변경하지 않는다.

### 수동 배치 결과

- 4개 TitleRow의 HorizontalLayoutGroup 4개와 해당 자식의 LayoutElement 20개를 제거했다. 다른 목록·카드의 LayoutGroup은 유지했다.
- 자식 20개는 중앙 고정 앵커로 바꾸고 명시적인 Pos X/Y·Width/Height를 저장했다. 선과 마름모는 독립적으로 옮기고 크기를 바꿀 수 있으며 제목 내용에 따라 자동 이동하지 않는다.
- Global에 사용자가 저장한 Spacing 50을 확인했다. LayoutGroup 구동값은 자식의 파일 너비 0으로 저장되어 단순 제거 시 보이지 않으므로 좌우 대칭의 수동 기본 배치를 설정했다. 기존 TitleRow 외곽 및 본문·폰트·색상·입력·등록 참조는 유지했다.
- 정적 검수: 로컬 참조 누락·fileID 중복 0개. 대상 제목 장식의 레이아웃 컴포넌트 0개, 자식 20개 너비·높이는 모두 양수다. 자체 저장 결과는 제목 장식 범위 밖 기존 블록을 모두 보존했다.
- 저장 후 GlobalUICanvas/Portrait/PortraitViewport 세 블록의 외부 변경이 관찰되었다. 자체 저장 결과와 작업 전 내용을 대조해 우리의 변경이 아님을 확인하고 그대로 보존했다. UnitVisual·초상화 관련 파일은 수정하지 않았다.
- 이번 수동 배치의 Unity 재생·스크린샷 확인은 미실행, **컴파일 미확인**. 기존 09-combat-title-diamonds.png는 자동 배치 시점의 캡처이며 이번 수동 배치의 증거로 사용하지 않는다.

## Global 수동 배치의 다른 설명창 반영 — 2026-11-20

- 사용자 요청: Global에서 손수 조절한 선·마름모 배치를 다른 제목형 텍스트 박스에도 반영한다. 자동 배치 및 자동 동기화 기능은 추가하지 않는다.
- 원본 Global/HoverPannel: 선 위치 ±120·너비 100·두께 1.5, 마름모 위치 ±60·크기 6×6. Global 프리팹에는 쓰지 않았다.
- 대상 패널 너비에 맞춰 UnitInfoPanel 병종 설명(500/360), DeckUI 상태 설명(280/360), HUD 버프 설명(210/360)에 위치·길이·마름모 크기를 비례 적용했다. 선 두께는 모두 1.5다.
- 각 대상에서 장식 RectTransform 4개씩 총 12개의 AnchoredPosition·SizeDelta만 수정했다. 제목·본문·폰트·색상·입력·등록·표시 수명은 보존했다. SSOT의 기존 공용 프리팹 사용과 FW 등록 계약 변경은 없으며 장식은 각 프리팹에서 독립적으로 수동 편집한다.
- 정적 검수: 변경 전 스냅샷과 대조하여 위 12개 블록의 두 속성 외 변경 없음, 로컬 참조 누락·fileID 중복·대상 TitleRow의 LayoutGroup/LayoutElement 0개. Global 최신 파일은 적용 전후 동일하다.
- git diff --check는 HUD의 기존 Unity 직렬화 빈 필드 끝 공백 8곳을 보고했다. 해당 줄은 이번 작업 직전에도 존재하며 이번 수정은 해당 블록을 건드리지 않았다.
- Core·C# 코드 수정 없음. Unity 재생·스크린샷 확인 미실행, **컴파일 미확인**.

## Notice 예/아니요 색 복구 — 2026-11-22

- 사용자 보고: 확인 버튼의 초록·빨강이 빠져 보인다.
- 원인: 커밋 `6160ed099`(11-20)에서 GlobalUICanvas Notice의 `Y`·`N` 오브젝트에 이 시안의 초록·빨강 Image(`920112100`·`920112102`, 버튼 Target Graphic)와 흰 Image(`DeckEdit/1.png`의 `1_0`)가 한 오브젝트에 함께 들어갔다. Unity는 한 오브젝트에 Graphic을 둘 둘 수 없고, 같은 CanvasRenderer를 나눠 써서 나중 것(흰 Image)이 그려졌다. 설정 확인창·덱 출전 확인 버튼에는 중복이 없다(UI 프리팹·씬 전체 검사에서 이 둘뿐).
- [x] 흰 Image 둘(`1455018187379266847`·`35527393143184078`)과 오브젝트의 컴포넌트 목록 두 줄만 지웠다. 초록·빨강 Image, `5_225` 모양, 크림색 글자, Button·UIInputBinding·누름 연출은 그대로다.
- C# 변경 없음. Unity 재생 확인 대기: 턴 종료·배치 확인 Notice를 열면 예 = 초록, 아니요 = 빨강.
