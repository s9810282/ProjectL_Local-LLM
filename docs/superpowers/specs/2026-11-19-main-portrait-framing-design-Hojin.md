# 캐릭터별 메인 초상화 위치·배율 — 2026-11-19

## 승인 범위

공통으로 초상화를 올리면 에블린의 모자가 잘리는 문제를 해결한다. 사용자가 캐릭터별 설정 제안을 승인했다. Codex 단독으로 현재 작업 폴더에서 구현한다.

- 프레임과 마스크는 기존 GlobalUICanvas를 공유한다.
- UnitVisualDataSO에 메인 초상화 전용 위치(Vector2)와 배율(float)을 둔다. 위치는 PortraitViewport 중앙 기준 anchoredPosition이며 +Y는 위쪽이다. 배율 1은 프리팹의 기본 크기다.
- 에블린(Akimbo·legacy MainCharacter)은 (0,-30), 로즈(Sniper)는 (0,0), 배율은 모두 1로 설정한다. 미설정 에셋의 기본값은 (0,-30), 1이다.
- 기존 MainCharacterPortrait가 이미지와 함께 설정을 적용한다. 동일 키 캐시를 유지하며 매 프레임 Transform을 갱신하지 않는다. 배율은 최초 프리팹 scale 기준으로 계산하여 교체할 때 누적되지 않는다.
- 이 설정은 왼쪽 상단 메인 초상화 전용이다. 덱 카드·상세창 이미지와 Core는 변경하지 않는다. 실행 중 SO 편집의 실시간 반영은 범위 밖이며 재생을 다시 시작해 확인한다.

## 규약 검토

- SSOT: 캐릭터별 값은 View SO 한 곳, 프레임 구성은 GlobalUICanvas 한 곳. 코드에서 캐릭터별 상수를 분기하지 않는다.
- SRP/OCP: 외형 데이터와 표시 적용을 분리하고 새 캐릭터도 데이터로 설정한다. LSP: 기존 UI/조회 계약을 유지한다. ISP/DIP: 기존 IUnitVisualTableQuery를 사용하며 서비스 추가·루트 재등록이 없다.
- FW/UI: MainCharactorUI : GlobalUIBase의 등록·UIId·정책·씬 수명은 그대로다. 내부 초상화 배치 설정이며 별도 UI나 입력을 추가하지 않는다.
- 필수 값은 기존 UnitVisualTable 생성 시 Validate 경로에서 검사한다. 위치는 유한수, 배율은 유한한 양수여야 한다.
- 기능 독립성: UnitVisualDataSO·MainCharacterPortrait·해당 SO 3개만 구현 변경한다. Factory/Group 조립, HP·골드·덱·유닛 정보 UI는 그대로다.

## 검증 범위

diff와 기존 등록/소비 경로를 검토하고, 허용된 Unity 실제 재생에서 에블린→로즈→에블린 교체 및 캡처를 진행한다. 시험 코드·시험 도우미·MSBuild·EditMode·커밋·push는 사용자 지시에 따라 하지 않는다. 별도 컴파일 및 DataBaseAssetTests 미확인을 기록한다.
