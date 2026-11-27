# Play From Boot 비전투 직접 진입 계획 — Hojin (2026-11-19)

> 실행: 이 대화에서 직접 수행한다. 사용자 지시대로 다른 에이전트·시험 코드·MSBuild·자동 재생·커밋·push는 사용하지 않는다.

**목표:** 비전투 루트 SO를 지정하면 새 Run과 실제 방문 상태로 해당 UI까지 진입한다.

**설계:** [비전투 직접 진입](../specs/2026-11-19-play-from-boot-noncombat-design-Hojin.md)

## Phase NC-a

- [x] `DevStageRootLookup`에 등록된 비전투 루트 검사 추가. 기존 Combat 상세 SO 조회는 유지.
- [x] `DevNoncombatEntry.cs`와 `.meta`: 그래프의 지정 노드/시작 연결 검사, 준비 대기, StageView Submit 1회, 대응 결과 검사.
- [x] `GameBootstrap`: NonCombat 설정, 지정 배치/새 Run 준비, Stage 수명 전환, 개발 진입 객체 Tick/해제 연결.
- [x] `GameBootstrapEditorOverrides`: NonCombat 값 3, 별도 루트 GUID 저장/읽기.
- [x] `PlayFromBootSettingsWindow`: NonCombat 선택과 루트/노드/로드아웃 편집, 기존 Chapter 2 저장 호환, 사용 안내.
- [x] 정적 변경 검수 및 사용 순서 기록. Phase 종료 보고.

## 검수 중점

1. 동일 상세 SO를 사용하는 두 챕터가 선택한 루트로 정확히 구분되는지.
2. 로딩·인트로·입력 대기 중 중복 요청이나 조기 팝업 개방이 없는지.
3. 사라진 GUID·전투/보스 루트·유효하지 않은 노드의 오류가 숨겨지지 않는지.
4. Lobby·Chapter 1·Chapter 2·Combat 저장값과 동작이 유지되는지.
5. Core 및 다른 작업 중인 파일·씬·SO를 수정하지 않았는지.

## 실행 기록

- 시작: 기존 변경을 확인했다. 이 작업 대상 Boot/Editor/Dev 파일에는 시작 시 로컬 변경이 없었다.
- 컴파일·재생은 사용자 Unity 확인 대상이며 현재 컴파일 미확인.
- 구현: 기존 4파일 수정, `DevNoncombatEntry.cs/.meta` 추가. 같은 객체는 대기 → Submit 1회 → 대응 결과 확인만 맡으며, 결과 입력을 삭제하지 않는다. StageMapEntryObserver가 기존 착지·정리·팝업 복원을 수행한다.
- 준비 경로: `FrameworkRuntimeFactory`는 개발 조건에서 `includeDevelopmentTools: true`를 전달하고, `InGameViewSystemFactory`가 `DevelopmentTools`를 내부 Builder에 등록/모듈 추가한 뒤 ViewGroup이 같은 객체를 보관한다. Bootstrap은 `SystemGroupsService.InGame.ViewGroup.DevelopmentTools`와 `BufferSystemKey.Buffer`로 필요한 계약을 꺼내 주입한다. 등록 변경 없음.
- 호환 검수: 기존 Start 저장값 0/1/2 유지, 새 NonCombat 3, 창에서만 쓰는 Chapter 2 표시값 4는 Stage=1/ChapterKey=2로 저장. 기존 전투의 상세 SO 조회/개발 소스/진입 분기 본체는 유지한다. 비전투 실행 외에는 사라진 비전투 GUID를 사용하지 않는다.
- 에셋 확인: Chapter 1 루트 `Stage_Recovery`(1301), `Stage_Shop`(1201), `Stage_Enhancement`(1202)와 Chapter 2 루트 2203/2202/2204가 현재 루트 표에 등록돼 있다. `Stage_Shop_Item`(1203)은 미등록이라 사용 예시에서 뺐다. DB·씬·프리팹은 변경하지 않았다.
- 정적 확인: 변경 diff 공백 검사 통과. 신규 meta GUID 중복 없음. Core diff 없음. 기존 DeckCardList·CombatUnitInfo·CombatSceneDisplayFactory 등의 변경은 이 작업에서 편집하지 않았다.
- 제한: 컴파일 미확인. Unity 임포트·실제 화면·구매·회복·강화·반복 재생·기존 Combat 회귀는 사용자 확인 대기다.

## Unity 확인 순서

1. `ProjectL > Play From Boot 설정...`에서 Play From Boot와 덮어쓰기를 켠다.
2. Start Life Cycle을 `NonCombat (비전투)`, Dev Loadout Key를 유효한 키(기본 1), Dev Node Id를 2로 둔다.
3. `Assets/ProjectL/DataBaseSO/InGameGroup/Stage/Root`의 위 루트 중 하나를 Dev Noncombat Stage에 넣고 재생한다.
4. 맵 준비·인트로·한 번의 자동 이동 뒤 해당 UI가 열리고 실제 선택/나가기가 가능한지 확인한다. 회복은 새 Run이 최대 체력이면 회복 불가가 정상이며 상점 상품은 운영 추첨을 따른다.
5. 재생을 멈춰 루트를 바꾸고 반복한다. Chapter 2 루트도 그 맵으로 들어가는지 확인한다.
6. 기존 Chapter 2·Combat 설정으로 돌아가 저장 선택과 기존 진입을 확인한다. 특성 성장 상태 생성은 이번 옵션에 포함하지 않았다.
