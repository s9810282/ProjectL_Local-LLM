# 스테이지 선택 실패 안내를 공용 안내창 하나로 (2026-11-21)

상점·회복·특성 강화·훈련 화면이 각자 들고 있던 실패 문구 상자를 걷고, 이미 Global에 있는 공용 안내창으로 모았다.

- 사용자 지시: "권장대로 진행" (2026-11-21).
- 상태: C# 완료, **컴파일 미확인**, 새 시험 없음, 시험 변경 없음(바뀐 형식을 쓰는 시험 없음). 프리팹 정리 완료(Codex, §3.1, Unity 미확인), Unity 확인은 사용자(§4).

## 1. 바뀐 것

공용 안내창은 새로 만들지 않았다. `GlobalUICanvas.prefab`의 `NoticePannel`(`TextNoticeUI`, `UIId.Notice`, `PanelCanvas` 정렬 99)이 원래 있었다. 맵 진입 거절·덱 편집 안내가 이미 `StageMapViewNotice` → `IUITextPresentation.ShowNotice`(3초)로 이것을 쓰고 있었다. 이번에는 남은 화면 넷을 같은 길로 옮겼다.

| 화면 | 전 | 후 |
|---|---|---|
| 상점·훈련 (`ShopPopupController`) | `IStageOfferDisplay.ShowError` → 화면 안 `ErrorPanel` | `StageMapViewNotice.Show` |
| 회복 (`RecoveryPopupController`) | 같음 | 같음 |
| 특성 강화 (`TraitGrowthPopupController`) | 같음 | 같음 |

- `IStageOfferDisplay`에서 `ShowError`를 지웠다. 계약 주석에 "실패 안내는 공용 안내창으로"를 적었다.
- `StageOfferScreenUI.ShowError`를 지웠다.
- `StageOfferLayoutView`: `errorPanel`·`errorGroup`·`errorText`·`errorHoldSeconds`·`errorFadeSeconds`, 사라지기 `Update`·`HideError`·`ShowError`, 시간용 `Awake`, 검사 두 줄을 걷었다.
- `TrainingUI`: `errorPanel`·`errorText`·`errorGroup`, `ShowError`, 매 프레임 `Update`, 검사 세 줄, 정리 줄을 걷었다. 열려 있는 동안 매 프레임 돌던 `Update`가 없어졌다.
- 팝업 Factory 셋(`ShopPopupViewFactory`·`RecoveryPopupViewFactory`·`TraitGrowthPopupViewFactory`)이 `StageMapViewNotice`를 받아 컨트롤러에 넘긴다. 조립은 `StageMapSceneFactory`가 덱 편집과 같은 `p.Notice`로 한다. 안내 서비스는 Global Context(`global.UITextPresentation`)에서 오고, 새 서비스 등록·루트 노출은 없다.
- 안내 문구는 그대로다(`StageOfferTextData.ErrorOf`, 빈 문구는 DB 검사가 막음).

## 2. 화면에서 달라지는 점 (사용자 승인)

1. 문구 위치: 팝업 안 → 공용 안내창 자리.
2. 사라지기: 서서히 사라짐(상점 2초 + 0.5초, 훈련 2.5초) → 3초 뒤 바로 사라짐. 서서히 사라지게 하려면 `TextNoticeUI`(현강님 영역)를 고쳐야 해서 이번에는 하지 않았다.
3. 팝업을 닫아도 남은 시간 동안 문구가 떠 있다.
4. 시간 기준: 옛 상자는 실제 시간(`Time.unscaledDeltaTime`)으로 쟀다. 공용 안내는 지연 서비스가 게임 시간(`GameBootstrap`의 `Time.deltaTime`)으로 잰다. 옵션 창이 `timeScale = 0`으로 멈춘 동안에는 안내의 남은 시간도 멈춘다(Codex 검수 지적 1, 코드로 확인).

공용 안내창은 정렬 99(정렬 재정의 켜짐)라서 StageSelect 팝업보다 위에 뜬다. 상점·회복·증강·훈련 인스턴스는 모두 `StageSelectCanvas` 아래에 있고 따로 정렬 Canvas가 없어 씬 Canvas의 51을 따른다(Codex 검수 지적 2로 정정). 확인창(Y/N)이 응답을 기다리는 동안에는 공용 안내가 나오지 않는다(`UITextPresentation` 기존 규칙).

로비 아티팩트 팝업 상태 줄(`ArtifactPopupStatus`)은 "대기 중"·"편집 중"도 함께 보여 주는 줄이라 이번에 넣지 않았다.

## 3. Codex 프리팹 작업

허용 대상은 아래 세 프리팹뿐이다. `GlobalUICanvas.prefab`과 씬은 고치지 않는다.

| 프리팹 | 할 일 |
|---|---|
| `Assets/ProjectL/Prefabs/UI/StageOfferUI.prefab` | Layout 아래 `ErrorPanel`(자식 `ErrorText` 포함) 삭제, 저장 |
| `Assets/ProjectL/Prefabs/UI/TraitGrowth/TraitGrowthUI.prefab` | 같음 |
| `Assets/ProjectL/Prefabs/UI/Training/TrainingUI.prefab` | `ErrorPanel`(자식 `ErrorText` 포함) 삭제, 저장 |

- 세 프리팹 모두 `ErrorPanel`이 꺼진 채 저장돼 있다. 그래서 정리 전에도 화면에 남지 않는다. 정리는 쓰지 않는 오브젝트를 걷는 일이다.
- 저장하면 `StageOfferLayoutView`·`TrainingUI` 컴포넌트에 남은 옛 직렬화 값(`errorPanel` 등)도 함께 빠진다.
- `StageSelect.unity`의 프리팹 인스턴스 넷(상점·회복·증강·훈련)은 `ErrorPanel`·`ErrorText`를 덮어쓰지 않는다(정적 대조, 가리키는 줄 0). 씬 저장은 필요 없다.

### 3.1 실행 결과 (2026-11-21, 사용자 "정리해주세요")

Codex가 YAML로 직접 고쳤다(workspace-write, Unity 미실행). 실행 기록은 스크래치 폴더 `codex-prefab-20261121-notice`(`result.txt`·`events.jsonl`).

| 프리팹 | 지운 블록 | 부모 `m_Children`에서 뺀 줄 | 지운 옛 칸 |
|---|---|---|---|
| `StageOfferUI` | 9 (ErrorPanel: GameObject·RectTransform·CanvasRenderer·Image·CanvasGroup, ErrorText: GameObject·RectTransform·CanvasRenderer·TextMeshProUGUI) | `ScrollContentFrame`의 ErrorPanel 한 줄 | `errorPanel`·`errorGroup`·`errorText`·`errorHoldSeconds`·`errorFadeSeconds` |
| `TraitGrowthUI` | 9 (같은 구성) | 같음 | 같음 |
| `TrainingUI` | 9 (같은 구성) | 같음 | `errorPanel`·`errorText`·`errorGroup` |

Claude 대조(정적): 블록 수 97→88·95→86·644→635, 바뀐 줄은 지운 줄만(추가 0), 끊긴 로컬 참조 0(고치기 전에도 0), `Error`로 시작하는 이름 0, 옛 칸 0. 이 프리팹을 가리키는 곳은 `StageSelect.unity`뿐이고 지운 오브젝트를 덮어쓰지 않는다. 같은 시각 작업 트리의 FMOD 캐시·이벤트 목록·글꼴 에셋 변경은 Codex 실행 전(10:07~10:14)에 생긴 것으로 이번 작업 대상이 아니다.

## 4. 사용자 확인 목록 (Unity)

1. 컴파일.
2. StageSelect 상점에서 구매가 거절되는 경우를 만든다(만들 수 있을 때) → 공용 안내창에 거절 문구, 3초 뒤 사라짐, 팝업은 열린 채.
3. 훈련소에서 강화가 거절되는 경우 → 같은 안내.
4. 회복에서 거절되는 선택 → 같은 안내.
5. 특성 강화에서 거절되는 선택 → 같은 안내, 제안이 다시 그려짐.
6. 2~5 가운데 거절을 만들 수 없는 화면은 "미확인"으로 남긴다.
7. 안내가 떠 있는 동안 팝업을 닫아도 오류 없이 3초 뒤 사라짐.
8. 안내가 떠 있는 동안 옵션 창을 열면 안내가 사라지지 않고 남고, 옵션을 닫으면 남은 시간 뒤에 사라짐.
9. Codex 정리 뒤 세 프리팹을 열어 `Missing` 참조·콘솔 경고가 없는지.

## 5. 현강님께 (미전달)

현강님이 소리 인자를 덧붙인 생성 줄 끝에 필수 안내 인자 `notice`를 더했다. 소리 동작은 바꾸지 않았다. 참고로 같은 묶음의 상점 쪽 변경도 함께 적는다(Codex 검수 지적 3).

- `StageMapSceneFactory`: 상점·회복·증강 Factory 생성 줄 끝 `p.Notice`.
- `ShopPopupViewFactory`: 생성자 끝 `notice`, 컨트롤러 생성 줄 `_audio` 다음 `_notice`.
- `RecoveryPopupViewFactory`·`TraitGrowthPopupViewFactory`: 생성자 `audio` 다음 `notice`, 컨트롤러 생성 줄 끝 `_notice`.
- `ShopPopupController`·`RecoveryPopupController`·`TraitGrowthPopupController`: 생성자 `audio` 다음 `notice`.
- `TraitGrowthPopupController.TryAcknowledgeLatestResult`: 성공 소리 줄 옆의 실패 줄이 `_notice.Show`로 바뀜(소리 줄은 그대로).

## 6. Codex 검수 (2026-11-21, 읽기 전용, 정적 대조만)

컴파일 오류 후보 없음, 높음·중간 0, 낮음 3(모두 이 문서). 셋 다 수용해 위에 반영했다.

| 지적 | 판정 | 반영 |
|---|---|---|
| 1 안내 3초가 게임 시간 기준이라 옵션 일시정지 중 멈춤 | 수용(지연 서비스가 `Time.deltaTime`으로 Tick, 코드 확인) | §2 4번, §4 8번 |
| 2 증강 화면 정렬 98은 지금 구성과 다름(씬 Canvas 51) | 수용 | §2 정정 |
| 3 현강님 메모에 상점 쪽 필수 인자 변경이 빠짐 | 수용 | §5 |

그 밖에 Codex가 정적으로 본 것: 지운 멤버를 부르는 곳·인자 불일치 없음(Editor·시험 포함), 실패 문구 선택과 표시 수명 검사 순서 유지, 확인창(`UIId.Notice` Y/N) 대기 중 안내는 버려지고 다시 나오지 않음(기존 규칙, StageSelect 옵션 확인창은 별도 `UIId.Confirm`이라 이번 네 화면과 겹치지 않음 — 실행 재현 안 함), §3 프리팹 목록 맞음·씬 덮어쓰기 0, 서비스는 Global Context 경유·루트 재등록 없음. 실행 기록: 스크래치 폴더 `codex-review-20261121-notice`(`result.txt`·`events.jsonl`), 세션 저장됨.
