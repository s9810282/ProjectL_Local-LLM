# Run 종료 후 로비 메인 유지 계획 — Hojin (2026-11-19)

설계: [로비 메인 유지](../specs/2026-11-19-lobby-return-main-design-Hojin.md). 한 Phase로 직접 구현하고 정적 검수 후 보고한다.

## Phase RM-a

- [x] `LobbyReturnMain.cs/.meta`: 실제 Run 메인의 관찰·초기화 후 기억·덱/로스터 캐시·실패 검증.
- [x] `LobbyMainSelection`: 선택 가능한 복귀 메인을 초기값으로 받되, 미지정이면 기존 Core 기본값 유지.
- [x] `LobbyViewSystem`: 기존 Compose에서 관찰자 조립, 기존 Tick으로 관찰, 씬 연결 때 초기값 주입. 현재 리팩토링 변경 보존.
- [x] 옛 선택 설계에 새 정책 링크 추가. diff·호출 경로·GUID·보호 영역 정적 검수.

## 검증과 인계

- 새 시험·시험 도우미·MSBuild·자동 재생을 작성/실행하지 않는다. 컴파일 미확인.
- Unity 확인: 기본값과 다른 메인으로 출발 → Stage 여정 포기 → 로비 모델/초상화/덱 선택 일치. 전투 패배·전투 포기도 같은 확인. 이후 다른 메인으로 출발해 다음 복귀에 새 메인이 남는지 확인.
- 최초 Lobby와 Play From Boot 직접 진입 후 복귀, 한 로비에서 선택을 다시 바꾸는 동작도 확인한다.

## 실행 기록

- 시작 시 LobbyViewSystem 및 여러 로비 파일에 기존 리팩토링 변경이 있다. LobbyMainSelection에는 기존 변경이 없다. 기존 System 작업본을 별도 비교 기준으로 보관했다.
- 원인 확인: `LobbyMainSelection` 생성자가 매번 기본 메인으로 초기화했다. Stage 포기는 Run/덱/로스터를 지우며 전투 종료는 전투 개체만 비우고 보유 기록을 유지한다. 따라서 복귀 후 조회에만 의존하지 않고 Run 중 실제 메인을 기억한다.
- 조립·수명 확인: 기존 InGame View Factory가 등록한 LobbyViewSystem은 씬 Scope 유무와 무관하게 Tick을 받는다. Initialize의 Compose에서 Buffer ReadSink 셋을 주입한 관찰자를 만들고, Tick과 Attach에서 읽는다. 새 서비스 등록·UI 바인딩 변경 없음.
- 기존 변경 보존: 작업 시작 당시 LobbyViewSystem과 비교한 차이는 필드, Compose 주입, Tick 관찰, Attach 초기값 네 묶음뿐이다. 다른 리팩토링 내용은 그대로다.
- 정적 확인: 신규 meta GUID 검색 결과 1개, 선택 생성자 호출자 1개를 갱신했다. 관련 시험 호출자는 검색 결과 없다. Core·DeckCardList·CombatUnitInfo diff 없음.
- 성능: 정상 Tick에서 Run/덱 참조와 로스터 버전만 비교하고, 덱/로스터 변경 때만 Dictionary 보유 조회를 한다. 새 Update·이벤트·매 프레임 목록 순회/할당은 없다. Profiler 실측은 하지 않았다.
- 상태: 코드와 문서 반영 완료, 컴파일 미확인. Unity에서 포기·패배·메인 재선택·개발 직접 시작 후 복귀 확인 대기. 시험 코드·MSBuild·자동 재생·커밋·push 없음.
