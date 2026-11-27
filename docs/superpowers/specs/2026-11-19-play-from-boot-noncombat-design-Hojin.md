# Play From Boot 비전투 직접 진입 설계 — Hojin (2026-11-19)

## 요청과 범위

전투 직접 시작처럼 회복·상점·강화 스테이지를 Play From Boot에서 지정해 바로 확인한다. Core·DeckCardList·CombatUnitInfo는 수정하지 않는다. 새 시험 코드·MSBuild·자동 재생·커밋·push는 하지 않는다.

## 접근 방식

- 화면만 직접 여는 방식은 실제 방문·가격·선택 상태가 준비되지 않아 사용하지 않는다.
- 이번 구현은 기존 `ChapterStagePin`과 정상 노드 입력 경로를 사용한다. 새 Run → 지정 루트의 맵에 스테이지 배치 → StageSelect 로딩/인트로 완료 → 노드 요청 1회 → 기존 이동·팝업 표시 순서다. 잠깐의 맵 연출은 유지한다.
- 상세 SO는 챕터 1·2가 공유한다. 따라서 전투의 상세 SO 조회를 일반화하지 않고, 비전투는 `StageRootDataSO`를 직접 지정해 맵·키를 단일하게 결정한다.

## 설정과 동작

1. `Start Life Cycle`에 `NonCombat (비전투)`를 추가한다. 저장값 0 Lobby·1 Stage·2 Combat은 유지하고 3을 추가한다. Chapter 2는 기존대로 Stage + StageChapterKey=2이며 창 내부 표시값만 옮긴다.
2. `Dev Noncombat Stage`는 DB 카탈로그에 등록된 Regular 루트 SO다. 회복(EventStageDetail), 상점(ShopStageDetail), 강화(EnhancementStageDetail)를 지원한다.
3. 맵은 루트에서 읽고 `Dev Loadout Key`, `Dev Node Id`, 기존 시작 아이템을 적용한다. 기본 노드 2처럼 시작점에서 이어진 노드여야 한다. 다른 노드로 조용히 대체하지 않는다.
4. 에디터 설정은 별도의 GUID 키로 저장한다. 미지정·사라진 에셋·미등록·다른 종류·보스·연결되지 않은 노드는 명시적 오류로 멈춘다. 비전투를 쓰지 않을 때 그 GUID 오류는 기존 시작을 막지 않는다.
5. Bootstrap이 개발 준비와 수명을 소유한다. `DevNoncombatEntry`는 기존 DevelopmentTools의 준비 여부와 Buffer를 읽어 StageView 명령을 한 번 제출하고 수락/거절을 확인한다. 입력 정리·착지·팝업 열기는 기존 StageMap 소유자에게 둔다.
6. 릴리스 빌드에서 NonCombat 시작은 허용하지 않는다. 기존 개발 전투 경로의 설정·소스·진입 판단을 유지한다.

## 제한

- 체력·골드·특성 성장 상태를 조작하지 않는다. 새 Run의 체력이 가득 차면 회복 불가가 정상이다.
- 특성 성장은 독립 스테이지가 아니다. 성장 상태를 만드는 개발 기능은 이번 범위가 아니다.
- 실제 상품 추첨과 강화 가능 여부는 운영 Core/DB 규칙을 그대로 따른다.

## 규약과 변경 독립성

- SSOT: 맵/키/종류는 루트 SO, 진행/결과는 기존 Buffer, 팝업 수명은 기존 Scope다. 개발 객체는 요청 번호만 기억한다.
- SOLID: 설정 저장·부트 조립·일회 진입을 분리한다. 기존 계약을 좁게 주입하고 새 서비스/Builder/전역 검색을 만들지 않는다.
- FW: 기존 FrameworkRuntimeFactory → InGameViewSystemFactory → ViewGroup.DevelopmentTools 경로와 BufferSystemKey.Buffer 조회를 재사용한다. 기존 모듈이 UI 등록 후 표시하며 외부 SetActive·UI 직접 Open 호출을 추가하지 않는다.
- 비전투 대기/요청 변경은 DevNoncombatEntry, 옵션 변경은 Boot/Editor에 한정한다. StageMap·팝업·전투 조립 변경이 필요하지 않다.
