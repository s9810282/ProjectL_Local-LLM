# 메인 초상화 전용 마스크·확대 — 2026-11-20

**Goal:** 금색 프레임과 별을 보존하면서 캐릭터가 프레임 안쪽을 가득 채우도록 한다.
**Architecture:** 기존 PortraitViewport의 RectMask2D를 단일 Image + Mask로 교체한다. 캐릭터의 InfoIcon과 기존 View SO 위치·배율을 사용한다.
**Tech Stack:** Unity 6000.0.73f1, uGUI 2.0, PNG Sprite.
**Spec:** 아래 승인 설계. 사용자가 전용 마스크 한 장 방식과 별 보존·첨부 이미지처럼 확대를 명시적으로 승인했다.

## 승인 설계와 범위

- 프레임의 안쪽 팔각 윤곽을 불투명하게 채운 마스크 PNG 한 장을 추가한다. 프레임 밖과 별의 검은 외곽선 부분은 투명하게 비운다. 원본 Portrait_Frame.png는 보존한다.
- 프레임·안쪽 배경 위에 캐릭터를 표시하는 기존 계층을 유지한다. 마스크의 Show Mask Graphic은 끄고 Raycast Target도 끈다.
- 얼굴·상반신을 중심으로 확대한다. 첨부 예시처럼 모자 윗부분·옆부분 및 몸통 일부는 마스크 경계에서 잘릴 수 있다. 얼굴과 별의 식별성을 우선한다.
- 에블린(Akimbo·legacy MainCharacter)과 로즈(Sniper)의 기존 mainPortraitOffset/mainPortraitScale만 조정한다. 값은 원본 이미지와 시각 확인에 맞추어 이 기록에 확정한다.
- 신규 C#·셰이더·서비스·입력·Core 변경이 없는 표현 에셋 작업이다. 기존 사용자 변경, 특히 GlobalUICanvas의 텍스트 박스 변경을 보존한다.
- 시험 코드·MSBuild·EditMode·커밋·push를 실행하지 않는다. 재생 및 컴파일 확인은 사용자 Unity 확인과 구분한다.

## 대안과 선택

- 선택: 전용 모양 마스크 한 장. 기존 프레임 원본과 표시 계층을 유지하면서 별·모서리까지 정확히 피할 수 있다.
- 작은 RectMask2D 유지: 비용은 작지만 별 위에서 전체 하단이 잘려 요청한 꽉 찬 표현에 맞지 않는다.
- 투명한 프레임 전경 분리: 가능하지만 배경·프레임·별의 원본 분리가 추가로 필요하다. 이번에는 선택하지 않았다.

## Task 1 — 마스크와 프리팹

- [x] 수정 전 프리팹·SO와 기존 변경 목록을 작업용 Temp에 보관한다.
- [x] `Assets/ProjectL/Sprites/GlobalUI/Portrait_InnerMask.png`와 `.meta`를 만든다. 미리 그린 단색 도형이며 실행 중 생성하지 않는다.
- [x] `Assets/ProjectL/Prefabs/UI/GlobalUICanvas.prefab`의 PortraitViewport에 Image/Mask를 연결한다. 마스크와 프레임의 좌표를 맞추고 Portrait_Head의 fileID를 보존한다.
- [x] 원본 별·테두리에 캐릭터가 겹치지 않고 직사각형 절단 자국이 없는지 확인한다.

## Task 2 — 캐릭터별 구도와 검수

- [x] `Assets/ProjectL/DataBaseSO/ViewGroup/UnitVisual/Item/Playerable/UnitVisual_Akimbo.asset`, `UnitVisual_MainCharacter.asset`, `UnitVisual_Sniper.asset`의 위치·배율을 조정한다.
- [x] 에블린·로즈 모두 얼굴이 보이고 안쪽 공간을 충분히 채우는지 에셋 미리보기로 확인한다. 별·팔각 모서리·캐릭터 교체·다른 해상도·씬 공유의 확인 범위는 아래 기록에 구분한다.
- [x] 변경 전후 diff, 프리팹 로컬 참조, 원본 프레임 해시와 PNG/메타 연결을 검사한다.
- [x] 실제 실행 확인과 에셋 미리보기를 구분하여 결과와 사용자 확인 항목을 남긴다.

## 규약과 성능 검토

- SSOT: 캐릭터 원본은 InfoIcon, 위치·배율은 기존 View SO, 마스크 조립은 GlobalUICanvas 하나다.
- SOLID: 마스크 형태는 에셋, 캐릭터 선택·표시 적용은 기존 MainCharacterPortrait가 소유한다(S). 캐릭터별 코드 분기 없이 데이터를 조정한다(O). 기존 표시·조회 계약(L/I/D)을 유지한다.
- JMH/FW/UI: 기존 MainCharactorUI : GlobalUIBase 내부 표시 요소다. UIId·Policy·등록·Factory/Group·열기/닫기·씬 수명·해제를 변경하지 않으며 새 서비스나 UI 등록이 없다.
- 기능 독립성: 초상화 내부의 표현만 변경한다. 조립 경계는 공용 프리팹이며 HP·골드·입력·다른 화면 기능은 변경 대상이 아니다.
- 일반 Mask의 스텐실 렌더링 비용은 RectMask2D보다 늘어난다. 단일 고정 마스크이고 런타임 이미지 가공·추가 Update·픽셀 읽기·커스텀 머티리얼 생성 코드는 없다. 실제 프레임 성능은 실측하지 않는다.

## 실행 기록

- 시작: Unity는 Boot 편집 상태. CLI Pipeline 연결이 없어 자동 명령을 사용할 수 없다. 기존 사용자 변경 목록을 확인했다.
- 마스크: 원본 1254×1254 RGBA PNG(11,661 bytes), 단색 도형을 좌표로 제작했다. 원본 프레임과 같은 크기/중심이며 불투명 안쪽 영역에서 별의 외곽선과 프레임 바깥을 제외한다. AI 생성 이미지를 사용하지 않았다. Sprite Simple/Full Rect, mipmap 없음, 압축 없음, Read/Write 꺼짐. 작은 HUD 용도에 맞춰 최종 Import Max Size를 Default/Standalone 모두 512로 제한했다. 앞선 Unity 캡처는 이 최종 다운스케일 설정 전이므로 512 임포트의 경계 품질은 사용자 재생 확인에 포함한다.
- 프리팹: PortraitViewport 중앙 (0,0), 210×210. 기존 RectMask2D의 fileID를 Mask에 유지하고 CanvasRenderer·Image만 추가했다. Show Mask Graphic=false, Raycast Target=false. Portrait_Head의 fileID·원본 크기 230×230·base scale 1을 보존했다.
- 확정 구도: Akimbo·MainCharacter=(0,6), 1.35배; Sniper=(8,20), 1.2배. 확대 시 모자 위/옆과 몸통 일부는 의도적으로 잘린다. 위치·배율 적용은 기존 키 변경 캐시를 그대로 사용하며 C# 수정은 없다.
- [에셋 전후 미리보기](../screenshots/2026-11-20-main-portrait-mask/asset-preview.png): 두 캐릭터의 얼굴·상반신, 별과 테두리 보존을 검토했다. 원본 PNG와 배치값으로 렌더한 비교 이미지이며 Unity 실행 캡처가 아니다.
- Unity 확인: 프리팹 편집 화면은 PC Renderer의 스텐실 강제 설정이 켜진 Scene 렌더 경로에서 Mask가 적용되지 않는 모습이었다. 실제 저장된 GlobalUICanvas는 Screen Space Overlay다. Boot에 프리팹을 임시 배치하고 에블린의 확정 위치·배율을 해당 씬 인스턴스에만 입력하여 **재생하지 않은 Game 뷰**에서 팔각 경계·별 보존·확대를 확인했다. [편집 상태 Overlay 캡처](../screenshots/2026-11-20-main-portrait-mask/unity-overlay-edit-preview.png). 캡처의 흰 사각형·미초기화 HP/골드 문구는 임시 HUD 인스턴스의 기존 다른 표시 요소이며 이번 초상화 변경 대상이 아니다.
- 임시 검증 배치와 Transform 변경은 Undo로 모두 원복했다. Boot의 dirty 표시가 없어졌고 씬 파일 변경이 없음을 확인했다. Play·EditMode Test Runner·MSBuild는 실행하지 않았다. Render 설정도 수정하지 않았다.
- 저장 충돌 대응: 작업 도중 열린 Prefab Stage의 자동 저장이 외부 마스크 변경을 덮어쓴 것을 확인했다. Stage를 닫고 그 시점의 최신 프리팹(기존 텍스트 레이아웃 변경 포함)을 보관한 뒤 초상화 변경만 재적용했다. 이후 재열기/저장/닫기에도 Mask 연결이 유지됨을 확인했다.
- 구조 비교: 마지막 Editor 저장 직전 기준으로 기존 블록 3개(PortraitViewport GameObject/RectTransform/Mask)만 변경, 새 블록 2개(CanvasRenderer/Image), 제거 0개. 중복 fileID 0개, 새 끊어진 로컬 참조 0개. 기존 다른 UI의 미해결 로컬 참조 2개는 그대로다. 프레임 PNG SHA-256은 `DBCD44388EF6BE8FC022B050B5CF1257390E474843960F684F2036664580CC44`로 작업 전후 동일하다.
- 사용자 확인 항목: **컴파일 미확인**. 실제 로비의 에블린↔로즈 교체, StageSelect/Combat 공유 표시, 다른 해상도는 재생 확인이 필요하다. SO 값 변경에 따른 DataBaseAssetTests도 사용자 확인 항목이며 이번에 실행하지 않았다. 실제 프레임 시간·draw call 수는 측정하지 않았다.
- 최종 정적 검사: Unity가 재저장하면서 추가한 빈 필드의 행 끝 공백만 정리한 뒤 `git diff --check` 통과. 씬·C#·시험 파일 변경 없음. 커밋·push 없음.
