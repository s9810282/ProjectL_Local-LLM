# 메인 초상화 프레임 교체 — 2026-11-19

## 요청과 적용

- 사용자 제공 `Portrait_Frame.png`를 왼쪽 상단 메인 초상화에 적용했다.
- 입력 파일은 작업 중 Downloads에서 `C:/Users/Hyeon2-400/Desktop/UI/11_19/Portrait_Frame.png`로 이동되어 해당 원본을 사용했다. PNG 내용은 수정하지 않았다.
- 공용 리소스: `Assets/ProjectL/Sprites/GlobalUI/Portrait_Frame.png` 및 `.meta`.
- 공용 저작 위치: `Assets/ProjectL/Prefabs/UI/GlobalUICanvas.prefab`의 `Portrait`.
- 프레임은 원본 비율을 유지하는 Simple Image로 연결했다. `PortraitViewport`의 RectMask2D 안에 기존 `Portrait_Head`를 배치해 테두리와 별 장식을 가리지 않도록 했다. 외부 HUD 위치·HP·골드 배치는 유지했다.

## 규약·범위 검수

- 기존 `MainCharactorUI : GlobalUIBase`의 UIId.MainCharactor 등록·표시·씬 전환 수명을 유지했다. 새 마스크는 해당 화면의 내부 표시 요소이며 별도 UI 등록이나 입력을 갖지 않는다.
- 프레임/초상화 장식 Image는 Raycast Target을 껐다. 기존 portrait Image fileID와 런타임 연결을 유지했으며 인포 버튼을 추가하지 않았다.
- SSOT: 로비 선택/Run 확정 메인의 이미지 원본은 기존 UnitVisual.InfoIcon, 프레임 배치 원본은 GlobalUICanvas 하나다.
- SOLID/FW: 기존 표시 수명·좁은 조회 계약·서비스/Factory/Group 조립을 변경하지 않았다. 이미지 에셋/배치 변경만으로 완료했으며 새 추상화·상태·서비스를 추가하지 않았다.
- 기능 독립성: 이번 프레임 변경은 GlobalUICanvas와 전용 이미지에 한정된다. HP·골드·Core 규칙·공용 UnitInfoPanel을 수정하지 않았다. C# 변경 없음.

## 확인 결과

- 실제 Unity 재생: Boot → Lobby → StageSelect. 두 화면에서 메인 캐릭터와 새 프레임 표시, 금색 테두리/별 장식, HP·골드 배치를 확인했다. 종료 후 Boot 편집 상태로 돌아왔으며 시작 설정은 변경하지 않았다.
- 프리팹 내부 fileID 중복 0, 끊어진 로컬 참조 0, 원본 PNG 바이트 동일, git diff --check 통과.
- 별도 컴파일 미확인(C# 변경 없음). MSBuild·시험 코드·EditMode·커밋·push 실행 없음. 전투 화면과 다른 메인 캐릭터 선택은 이번 재생에서 확인하지 않았다.
- [로비 실제 캡처](../screenshots/2026-11-19-main-portrait-frame-lobby.png)
- [스테이지 선택 실제 캡처](../screenshots/2026-11-19-main-portrait-frame-stage.png)

## 로즈 상단 여백 보정 — 같은 날 후속

- 사용자 캡처에서 로즈가 아래로 치우쳐 모자 위쪽 여백이 크게 보였다. 원본 비교 결과 로즈는 에블린보다 이미지 안의 모자 위치가 낮고, 직전 공통 배치의 Y=-30이 이를 더 아래로 밀었다.
- `PortraitViewport/Portrait_Head`의 Anchored Position Y만 -30에서 0으로 올렸다. 캐릭터별 분기·SO/원본 이미지·크기·마스크·프레임·Core·C# 변경은 없다.
- Unity에서 에블린을 확인한 뒤 실제 로비 교체 UI로 로즈를 선택해 상단 여백 축소와 얼굴 표시를 확인했다. 재생 종료 후 Boot 편집 상태로 복귀했다. 별도 컴파일 미확인(C# 변경 없음).
- [로즈 위치 보정 캡처](../screenshots/2026-11-19-main-portrait-rose-aligned.png)
- [에블린 위치 보정 캡처](../screenshots/2026-11-19-main-portrait-evelyn-aligned.png)

## 캐릭터별 보정으로 대체 — 같은 날 후속

공통 Y=0은 에블린의 모자 윗부분을 잘라 사용자가 지적했다. 공통 이동에 의존하던 위 보정은 [캐릭터별 위치·배율 구현](2026-11-19-main-portrait-framing-plan-Hojin.md)으로 대체했다. 공유 프리팹은 유지하고 메인 초상화의 런타임 위치를 View SO에서 에블린 Y=-30, 로즈 Y=0으로 적용한다. 최신 캡처·검증 범위는 해당 기록을 따른다.
