/* 경로·영향 범위 목록의 원본. 이미지는 실제 캡처를 수정하지 않고 사용합니다. */
window.UI_GUIDE = {
  updated: '2026-11-20',
  categories: [
    {id:'all',name:'전체 UI',symbol:'▦'},
    {id:'common',name:'공통',symbol:'◇'},
    {id:'lobby',name:'로비',symbol:'⌂'},
    {id:'stage',name:'스테이지 선택',symbol:'♧'},
    {id:'combat',name:'전투',symbol:'⚔'},
    {id:'tutorial',name:'튜토리얼',symbol:'?'}
  ],
  items: [
    {
      id:'deck-edit',category:'stage',title:'덱 편집 · 전투 출전',description:'출전 유닛, 대기 유닛, 확정·출전 버튼이 있는 두루마리 화면.',
      file:'Assets/ProjectL/Prefabs/UI/Deck/DeckEditUI.prefab',node:'DeckEditUI\n└ Panel',type:'prefab',shared:true,
      image:'deck.png',caption:'사용자 제공 실제 덱 편집 화면. 출전 모드도 같은 원본을 사용합니다.',
      scope:['덱 편집','전투 출전'],steps:['전체 위치·크기와 버튼 배치는 DeckEditUI에서 수정합니다.','개별 유닛 카드는 DeckSlot 또는 OwnedUnitSlot 원본을 엽니다.','상세 정보창의 디자인은 공용 UnitInfoPanel에서 수정합니다.'],note:'덱 편집과 출전은 별도 프리팹이 아닙니다. 표시되는 버튼은 사용 모드에 따라 바뀝니다.',related:['deck-slot','owned-slot','unit-info','deck-confirm'],tags:'덱 편집 출전 스테이지 진입 확정 닫기 대기 후보'
    },
    {
      id:'training',category:'stage',title:'훈련소',description:'보유 유닛 목록, 강화할 특성 두 칸, 현재·강화 후 효과와 구매 버튼.',
      file:'Assets/ProjectL/Prefabs/UI/Training/TrainingUI.prefab',node:'TrainingUI\n└ Layout\n  └ ScrollPanelPresentation\n    └ SlideRoot / RevealViewport / ContentRoot\n      └ ScrollContentFrame',type:'prefab',shared:false,
      image:'training.png',caption:'2026.11.19 실제 Unity 캡처. 이후 효과 설명·비용 배치가 추가 수정되었습니다.',scope:['훈련소'],
      steps:['유닛 목록은 OwnedUnitScroll / Viewport / Rows의 UnitRow0~6에서 수정합니다.','특성 두 칸은 TraitSlot1과 TraitSlot2입니다.','현재·다음 효과 배경은 CurrentEffectBackground / NextEffectBackground에서 찾습니다.'],note:'다른 상점과 독립된 프리팹입니다. 내부의 두루마리와 카드 디자인도 이 프리팹 안에서 수정합니다. 특성 제목·설명 데이터는 기존 SO를 사용합니다.',related:['unit-info','info-button','trait-growth'],tags:'훈련소 특성 강화 강화상점 골드 효과 비교'
    },
    {
      id:'unit-info',category:'common',title:'공용 유닛 상세 정보',description:'초상화, 레벨, 능력치, 이동·공격 범위와 특성 설명을 보여주는 창.',
      file:'Assets/ProjectL/Prefabs/UI/InfoPanel/UnitInfoPanel.prefab',node:'UnitInfoPanel',type:'prefab',shared:true,
      image:'unit-info.png',caption:'2026.11.19 실제 공용 유닛 상세창 캡처.',scope:['덱 편집','전투 출전','비전투 보유 유닛 정보','특성·증강 획득'],
      steps:['공통 배경과 이미지·텍스트 배치는 이 원본에서 수정합니다.','병종 설명 팝업은 CategoryAbility / Panel입니다.','SlotInfoPannel과 NonCombatUnitInfoUI는 각 화면에 연결하는 용도로 유지합니다.'],note:'전투 중 선택 유닛의 작은 UnitInfo HUD는 DeckUI 내부에 있어 이 프리팹과 별개입니다.',related:['category-tooltip','combat-unit-info','info-button'],tags:'유닛 정보 상세 인포 SlotInfoPannel NonCombatUnitInfoUI 레벨 체력 방어력'
    },
    {
      id:'global',category:'common',title:'공통 HUD · 메인 초상화',description:'왼쪽 위 메인 캐릭터 초상화, 체력·재화와 전역 UI의 원본.',
      file:'Assets/ProjectL/Prefabs/UI/GlobalUICanvas.prefab',node:'GlobalUICanvas\n└ Portrait\n  └ PortraitViewport\n    └ Portrait_Head',type:'prefab',shared:true,
      image:'lobby.png',caption:'2026.11.19 로비 캡처. 왼쪽 위 초상화는 GlobalUICanvas 소속입니다.',scope:['로비','스테이지 선택','전투'],
      steps:['프레임과 공통 배치는 GlobalUICanvas의 Portrait에서 수정합니다.','캐릭터 이미지가 보이는 영역은 PortraitViewport / Portrait_Head입니다.','캐릭터별 위치·크기 보정은 기존 UnitVisual SO 설정을 사용합니다.'],note:'프레임·공통 배치와 캐릭터별 초상화 보정은 수정 위치가 다릅니다.',related:['settings','world-tooltip','notice'],tags:'초상화 메인 캐릭터 체력 골드 재화 프레임 에블린 로즈 Global'
    },
    {
      id:'settings',category:'common',title:'설정창',description:'단축키, 음향, 여정 포기와 게임 종료 메뉴.',
      file:'Assets/ProjectL/Prefabs/UI/GlobalUICanvas.prefab',node:'GlobalUICanvas\n└ OptionCanvas\n  └ Option\n    └ OptionPannel',type:'prefab',shared:true,
      image:'settings.png',caption:'사용자 제공 설정창 캡처. 당시 앞에 보이던 튜토리얼 안내의 정렬은 후속 수정되었습니다.',scope:['로비','스테이지 선택','전투'],
      steps:['기본 설정 화면은 OptionPannel에서 수정합니다.','키 설정은 Pannel / KeySetting, 확인창은 Confirm / ConfirmPannel입니다.','OptionUI의 Opened Sorting Order는 99를 유지합니다.'],note:'튜토리얼은 정렬 98, 열린 설정창은 99입니다. 캡처는 정렬 수정 전 참고 화면입니다.',related:['settings-confirm','tutorial'],tags:'설정 옵션 단축키 음향 소리 여정 포기 종료'
    },
    {
      id:'world-tooltip',category:'common',title:'노드 · 지형 설명 박스',description:'스테이지 노드와 전투의 벽·구조물·기믹을 호버할 때 나오는 공용 설명.',
      file:'Assets/ProjectL/Prefabs/UI/GlobalUICanvas.prefab',node:'GlobalUICanvas\n└ PanelCanvas\n  └ HoverTarget\n    └ HoverPannel\n      ├ TitleRow\n      └ Description',type:'prefab',shared:true,
      image:'environment.png',caption:'사용자 제공 실제 전투 벽 설명 캡처. 제목 장식은 이후 수동 배치로 변경했습니다.',scope:['스테이지 노드 호버','전투 지형·구조물·기믹 설명','공용 호버 설명'],
      steps:['배경은 HoverPannel, 본문은 Description입니다.','제목 양옆 선·마름모는 TitleRow 아래에서 RectTransform으로 직접 조절합니다.'],note:'다른 프리팹의 TitleRow와 자동 동기화되는 구조는 아닙니다.',related:['category-tooltip','status-tooltip','buff-tooltip'],tags:'텍스트 박스 툴팁 호버 벽 노드 기믹 구조물 마름모 선 제목 설명'
    },
    {
      id:'shop',category:'stage',title:'회복 · 일반 상점',description:'회복, 용병 고용소 등 비전투 제안 화면의 공용 두루마리 레이아웃.',
      file:'Assets/ProjectL/Prefabs/UI/StageOfferUI.prefab',node:'StageOfferUI\n└ ScrollPanelPresentation (중첩 프리팹)',type:'prefab',shared:true,
      image:'shop.png',caption:'사용자 제공 용병 고용소 캡처. 같은 공용 레이아웃을 쓰는 화면의 참고 이미지입니다.',scope:['회복','일반 상점·용병 고용 제안'],
      steps:['제목, 보유 골드, 떠난다 버튼 등 공통 레이아웃을 수정합니다.','선택 카드의 내부 배치는 StageEventOfferDescriptionCard를 엽니다.','StageSelect 씬에서 Shop·Recovery 인스턴스로 각각 연결됩니다.'],note:'훈련소는 TrainingUI로 분리되어 있습니다.',related:['offer-card','training','scroll'],tags:'회복 상점 아이템 용병 고용소 선택한다 떠난다 StageOfferUI Recovery Shop'
    },
    {
      id:'trait-growth',category:'stage',title:'특성 · 증강 획득',description:'레벨업 후 특성을 선택하는 화면. 훈련소 강화 화면과 구분됩니다.',
      file:'Assets/ProjectL/Prefabs/UI/TraitGrowth/TraitGrowthUI.prefab',node:'TraitGrowthUI',type:'prefab',shared:false,
      scope:['레벨업 특성·증강 선택'],steps:['화면 전체 배치는 TraitGrowthUI에서 수정합니다.','선택 카드 디자인은 공용 StageEventOfferDescriptionCard를 사용합니다.','유닛 정보 버튼으로 여는 상세 디자인은 UnitInfoPanel입니다.'],note:'전체 화면은 독립이지만, 카드 원본 변경은 회복·상점 카드에도 영향을 줍니다.',related:['offer-card','unit-info','training'],tags:'증강 특성 획득 레벨업 TraitUI TraitGrowthUI'
    },
    {
      id:'deck-slot',category:'stage',title:'출전 유닛 카드',description:'덱 상단 Main · Heavy · Rider · Cannon 네 편성 슬롯.',
      file:'Assets/ProjectL/Prefabs/UI/Deck/DeckSlot.prefab',node:'DeckSlot',type:'prefab',shared:true,image:'deck.png',caption:'덱 편집 상단 네 카드의 위치 참고 화면.',scope:['덱 편집 상단 슬롯','전투 출전 상단 슬롯'],steps:['카드 안의 초상화·병종·능력치·교체 버튼을 수정합니다.','네 카드 전체의 줄 배치는 DeckEditUI에서 수정합니다.'],related:['deck-edit','owned-slot'],tags:'출전 등록 편성 메인 헤비 라이더 캐논 교체 카드'
    },
    {
      id:'owned-slot',category:'stage',title:'대기 유닛 카드',description:'출전에서 빠진 유닛을 보여주는 하단 후보 목록의 작은 카드.',
      file:'Assets/ProjectL/Prefabs/UI/Deck/OwnedUnitSlot.prefab',node:'OwnedUnitSlot',type:'prefab',shared:true,image:'reserve.png',caption:'사용자 제공 대기 유닛 카드 캡처. 병종 아이콘 위치 조정 전 참고 화면입니다.',scope:['덱 편집 후보 목록','전투 출전 후보 목록'],steps:['작은 카드의 초상화·이름·병종 아이콘·정보 버튼을 수정합니다.','목록 영역의 크기는 DeckEditUI의 대기 유닛 Scroll View에서 수정합니다.'],related:['deck-edit','deck-slot'],tags:'대기 후보 보유 유닛 내려놓기 병종 아이콘'
    },
    {
      id:'offer-card',category:'common',title:'회복 · 상점 · 증강 카드',description:'설명과 가격, 선택 버튼을 표시하는 공용 선택 카드.',
      file:'Assets/ProjectL/Prefabs/UI/StageEventOfferDescriptionCard.prefab',node:'StageEventOfferDescriptionCard\n(기본 원본: StageEventOfferCard.prefab)',type:'prefab',shared:true,image:'shop.png',caption:'공용 카드가 배치된 용병 고용소 참고 화면.',scope:['회복','일반 상점·용병 고용','특성·증강 획득'],steps:['설명이 있는 카드의 배치는 StageEventOfferDescriptionCard에서 수정합니다.','기본 원본 StageEventOfferCard를 바꾸면 이를 상속하는 카드에도 영향을 줄 수 있습니다.'],note:'덱 카드 DeckSlot·OwnedUnitSlot 및 훈련소 전용 카드는 별개입니다.',related:['offer-card-base','shop','trait-growth'],tags:'선택 카드 상품 가격 구매 선택한다 설명'
    },
    {
      id:'offer-card-base',category:'common',title:'선택 카드 기본 원본',description:'설명형 선택 카드가 상속하는 기본 프리팹.',
      file:'Assets/ProjectL/Prefabs/UI/StageEventOfferCard.prefab',node:'StageEventOfferCard',type:'prefab',shared:true,scope:['StageEventOfferDescriptionCard를 사용하는 화면'],steps:['설명형 카드의 공통 기반을 바꿀 때 사용합니다.','특정 카드 외형만 수정하려면 설명형 프리팹에서 먼저 해당 속성을 확인하세요.'],note:'Variant에서 Override한 값은 기본 원본 변경을 따르지 않습니다.',related:['offer-card'],tags:'Variant 카드 원본 기본 공용'
    },
    {
      id:'scroll',category:'common',title:'공용 두루마리',description:'종이와 양옆 말린 부분, 펼침 영역의 공통 표현.',
      file:'Assets/ProjectL/Prefabs/UI/Common/ScrollPanelPresentation.prefab',node:'ScrollPanelPresentation\n└ SlideRoot\n  └ RevealViewport\n    └ ContentRoot',type:'prefab',shared:true,image:'deck.png',caption:'공용 두루마리를 사용하는 덱 편집 화면.',scope:['연결된 덱 편집','회복·상점','특성·증강 선택'],steps:['두루마리 자체의 표현은 이 프리팹에서 수정합니다.','화면별 안쪽 내용은 각 화면 프리팹에서 수정합니다.'],note:'훈련소는 내부 두루마리가 독립 복사본입니다. TrainingUI 안에서 수정하세요. 각 인스턴스의 Override 범위는 별도 확인합니다.',related:['deck-edit','shop','trait-growth','training'],tags:'스크롤 두루마리 종이 Scroll_End 배경'
    },
    {
      id:'lobby-deck',category:'lobby',title:'로비 메인 캐릭터 선택',description:'여정을 시작할 메인 캐릭터를 선택하는 로비 패널.',
      file:'Assets/ProjectL/Prefabs/UI/Lobby/LobbyDeckPanel.prefab',node:'LobbyDeckPanel\n└ Panel\n  └ Frame\n    └ Details / Portrait',type:'prefab',shared:false,scope:['로비 캐릭터 선택'],steps:['로비 선택 패널과 내부 초상화·텍스트 배치를 수정합니다.'],note:'왼쪽 위 상시 초상화는 GlobalUICanvas이며 이 선택 패널과 별개입니다.',related:['global','lobby-artifact'],tags:'로비 메인 선택 덱 시작 캐릭터'
    },
    {
      id:'lobby-artifact',category:'lobby',title:'로비 아티팩트 팝업',description:'아티팩트 관리 팝업 전체는 Lobby 씬에 직접 구성되어 있습니다.',
      file:'Assets/Scenes/Lobby.unity',node:'LobbyCanvas\n└ ArtifactPopupPanel',type:'scene',shared:false,scope:['로비 아티팩트 관리'],steps:['Lobby 씬을 열고 Hierarchy의 LobbyCanvas / ArtifactPopupPanel을 찾습니다.','전체 배치와 버튼은 이 씬 오브젝트에서 수정합니다.'],note:'화면 전체를 담은 별도 원본 프리팹은 없습니다.',related:['lobby-deck'],tags:'로비 아티팩트 관리 팝업 씬'
    },
    {
      id:'lobby-screen',category:'lobby',title:'로비 화면 구성',description:'로비 Canvas와 아티팩트 팝업 등 씬에 저작한 UI의 시작 위치.',
      file:'Assets/Scenes/Lobby.unity',node:'LobbyCanvas',type:'scene',shared:false,image:'lobby.png',caption:'2026.11.19 실제 로비 캡처. 배경의 3D 오브젝트와 UI는 별개입니다.',scope:['로비'],steps:['Lobby 씬의 LobbyCanvas 아래에서 UI를 찾습니다.','메인 캐릭터 선택 패널은 LobbyDeckPanel 원본, 상시 초상화는 GlobalUICanvas 원본을 사용합니다.'],related:['lobby-deck','lobby-artifact','global'],tags:'로비 배경 전체 화면'
    },
    {
      id:'deck-confirm',category:'stage',title:'덱 출전 확인창',description:'출전 전 표시하는 덱 내부 확인 텍스트 박스.',
      file:'Assets/ProjectL/Prefabs/UI/Deck/DeckEditUI.prefab',node:'DeckEditUI 내부\n└ ScrollContentFrame\n  └ CombatConfirm',type:'prefab',shared:false,scope:['덱 전투 출전 확인'],steps:['DeckEditUI 안의 CombatConfirm을 찾아 배경·본문·버튼을 수정합니다.'],note:'Global의 NoticePannel과 별도입니다. 독립된 DeckCombatConfirm 프리팹 파일을 찾을 필요가 없습니다.',related:['deck-edit','notice'],tags:'텍스트 박스 확인 출전 취소 DeckCombatConfirm CombatConfirm'
    },
    {
      id:'combat-deck',category:'combat',title:'전투 손패 UI',description:'전투 중 손패 카드 목록과 선택 유닛 정보를 담는 전투용 DeckUI.',
      file:'Assets/ProjectL/Prefabs/UI/DeckUI.prefab',node:'DeckUI\n├ DeckPannel\n└ UnitInfo',type:'prefab',shared:false,image:'combat-tutorial.png',caption:'사용자 제공 실제 전투 화면. 전투용 UI의 위치 참고 이미지입니다.',scope:['전투 손패·유닛 정보'],steps:['손패 목록은 DeckPannel, 선택 유닛의 요약 정보는 UnitInfo입니다.'],note:'덱 편집·출전 화면은 Deck/DeckEditUI.prefab입니다. 이름이 비슷하지만 다른 화면입니다.',related:['hand-card','combat-unit-info','status-tooltip'],tags:'전투 덱 손패 DeckUI DeckPannel 카드'
    },
    {
      id:'hand-card',category:'combat',title:'전투 손패 카드',description:'전투에서 사용하는 개별 유닛 카드의 원본.',
      file:'Assets/ProjectL/Prefabs/UI/UnitCard.prefab',node:'UnitCard',type:'prefab',shared:true,scope:['전투 손패 카드'],steps:['전투 카드 내부 이미지·텍스트를 수정합니다.','손패 전체 배치는 DeckUI에서 수정합니다.'],related:['combat-deck'],tags:'전투 손패 유닛 카드 UnitCard'
    },
    {
      id:'combat-unit-info',category:'combat',title:'전투 선택 유닛 정보',description:'선택 유닛의 레벨·HP·이동/공격·특성·버프를 보여주는 요약 HUD.',
      file:'Assets/ProjectL/Prefabs/UI/DeckUI.prefab',node:'DeckUI\n└ UnitInfo\n  ├ UnitIcon / Level\n  ├ StatusIconArea\n  └ StatusTooltipPanel',type:'prefab',shared:false,scope:['전투 선택 유닛 정보'],steps:['DeckUI의 UnitInfo 아래에서 배치를 수정합니다.','버프·디버프 설명창은 StatusTooltipPanel입니다.'],note:'비전투의 전체 유닛 상세창 UnitInfoPanel과 구분하세요.',related:['unit-info','status-tooltip','combat-deck'],tags:'유닛 정보 전투 HUD HP AP LV 공격 방어 특성'
    },
    {
      id:'hud',category:'combat',title:'필드 유닛 HUD',description:'필드 유닛에 표시되는 체력과 버프 아이콘·설명 패널.',
      file:'Assets/ProjectL/Prefabs/UI/CombatOnly/HUD/HUD.prefab',node:'HUD\n└ BuffIconRoot\n  └ BuffPanel',type:'prefab',shared:true,scope:['전투 필드의 유닛 HUD'],steps:['HUD 전체의 크기·배치는 이 원본에서 수정합니다.','버프 설명 박스는 BuffIconRoot / BuffPanel, 개별 아이콘은 BuffIcon 원본입니다.'],related:['buff-icon','buff-tooltip'],tags:'필드 체력바 HUD 버프 디버프'
    },
    {
      id:'buff-icon',category:'combat',title:'버프 아이콘',description:'필드 HUD의 BuffIconRoot에 표시되는 개별 버프 아이콘.',
      file:'Assets/ProjectL/Prefabs/UI/CombatOnly/HUD/BuffIcon.prefab',node:'BuffIcon',type:'prefab',shared:true,scope:['필드 유닛 HUD의 버프 아이콘'],steps:['아이콘의 표시 크기와 구성은 이 원본에서 수정합니다.','호버 설명 패널은 HUD 원본 안에 있습니다.'],related:['hud','buff-tooltip'],tags:'버프 디버프 아이콘 호버'
    },
    {
      id:'combat-reward',category:'combat',title:'전투 결과창',description:'일반 승리·패배·최종 승리 화면을 한 프리팹에서 편집합니다.',
      file:'Assets/ProjectL/Prefabs/UI/CombatOnly/CombatResultUI.prefab',node:'CombatResultUI\n├ BattleResultPanel\n│ ├ VictoryPanel\n│ │ └ Dividers\n│ └ SharedConfirmButton\n└ RunSummaryPanel\n  ├ Frame\n  └ Dividers',type:'prefab',shared:true,scope:['일반 승리','전투 패배','최종 승리','전투 포기'],steps:['일반 승리의 명성·골드·참전 유닛 경험치는 VictoryPanel에서, 구분선과 중앙 마름모는 VictoryPanel / Dividers에서 수정합니다. 확인 버튼은 SharedConfirmButton입니다.','전투 중 포기를 확정하면 일반 패배와 같은 패배 화면이 열립니다.','패배와 최종 승리의 제목·처치 수·획득 명성·사용 골드·확인 버튼은 RunSummaryPanel / Frame에서, 구분선은 RunSummaryPanel / Dividers에서 수정합니다.'],related:['reward-slot'],tags:'전투 승리 패배 포기 보상 종료 결과 최종 승리 최종 패배 엔딩 CombatEnd'
    },
    {
      id:'reward-slot',category:'combat',title:'유닛 보상 칸',description:'전투 보상창의 Charactor1~4가 사용하는 개별 유닛 표시 칸.',
      file:'Assets/ProjectL/Prefabs/UI/CharactorReward.prefab',node:'CharactorReward',type:'prefab',shared:true,scope:['전투 보상 유닛 슬롯'],steps:['개별 초상화·레벨 등의 배치는 이 프리팹에서 수정합니다.','네 슬롯의 위치는 CombatResultUI 프리팹의 VictoryPanel / RewardPanel에서 수정합니다.'],related:['combat-reward'],tags:'보상 캐릭터 초상화 Charactor1 Charactor2'
    },
    {
      id:'tutorial',category:'tutorial',title:'튜토리얼 안내',description:'단계 설명, 실습 목표, 막힌 조작 안내와 강조 표시.',
      file:'Assets/ProjectL/Prefabs/UI/Tutorial/TutorialUI.prefab',node:'TutorialUI (Canvas)\n└ TutorialUI\n  ├ ExplanationBox\n  ├ PracticeGuide\n  └ BlockedNotice',type:'prefab',shared:false,image:'combat-tutorial.png',caption:'사용자 제공 전투 실습 안내 캡처. 오른쪽 위 설명 박스가 PracticeGuide입니다.',scope:['전투 튜토리얼'],steps:['단계별 설명 박스는 ExplanationBox입니다.','오른쪽 위 실습 안내는 PracticeGuide, 제한 안내는 BlockedNotice입니다.','제목 없는 박스의 배경은 해당 Image에서 교체합니다.'],note:'Canvas 정렬은 98로 설정되어 열린 설정창(99) 뒤에 표시됩니다. 안내 문구는 튜토리얼 정의 데이터를 따릅니다.',related:['settings','world-tooltip'],tags:'튜토리얼 설명 실습 차단 안내 텍스트 박스'
    },
    {
      id:'notice',category:'common',title:'공용 알림 · 확인창',description:'Global에서 표시하는 알림 본문과 예/아니요 버튼.',
      file:'Assets/ProjectL/Prefabs/UI/GlobalUICanvas.prefab',node:'GlobalUICanvas\n└ PanelCanvas\n  └ NoticePannel',type:'prefab',shared:true,scope:['공용 Notice 알림·확인'],steps:['NoticePannel의 배경·본문·버튼을 수정합니다.'],note:'덱 출전 확인창은 DeckEditUI 내부의 CombatConfirm입니다.',related:['settings-confirm','deck-confirm'],tags:'텍스트 박스 알림 확인 예 아니요 Notice'
    },
    {
      id:'settings-confirm',category:'common',title:'설정 예 · 아니요 확인창',description:'여정 포기·종료·설정 저장 확인에 사용하는 설정 내부 패널.',
      file:'Assets/ProjectL/Prefabs/UI/GlobalUICanvas.prefab',node:'GlobalUICanvas\n└ OptionCanvas / Option / OptionPannel\n  └ Confirm\n    └ ConfirmPannel',type:'prefab',shared:true,scope:['설정 내부 확인창'],steps:['ConfirmPannel의 배경·본문·긍정/부정 버튼을 수정합니다.'],related:['settings','notice'],tags:'텍스트 박스 확인 예 아니요 저장 포기 종료 Confirm'
    },
    {
      id:'category-tooltip',category:'common',title:'병종 설명 박스',description:'공용 유닛 상세창의 병종 아이콘에서 표시하는 설명.',
      file:'Assets/ProjectL/Prefabs/UI/InfoPanel/UnitInfoPanel.prefab',node:'UnitInfoPanel\n└ CategoryAbility\n  └ Panel\n    └ TitleRow',type:'prefab',shared:true,scope:['공용 유닛 상세창의 병종 설명'],steps:['Panel 배경과 본문을 수정합니다.','선·마름모·제목은 TitleRow 아래에서 수동으로 조절합니다.'],note:'Global의 TitleRow를 수정해도 이 TitleRow는 자동 변경되지 않습니다.',related:['unit-info','world-tooltip'],tags:'텍스트 박스 병종 특성 설명 마름모 선 제목'
    },
    {
      id:'status-tooltip',category:'combat',title:'선택 유닛 버프 설명 박스',description:'UnitInfo의 버프·디버프 아이콘을 호버할 때 표시하는 제목과 설명.',
      file:'Assets/ProjectL/Prefabs/UI/DeckUI.prefab',node:'DeckUI\n└ UnitInfo\n  └ StatusTooltipPanel\n    └ TitleRow',type:'prefab',shared:false,scope:['전투 UnitInfo 상태 아이콘'],steps:['StatusTooltipPanel의 배경·제목·설명을 수정합니다.','선·마름모는 TitleRow에서 수동 조절합니다.'],related:['combat-unit-info','buff-tooltip'],tags:'텍스트 박스 버프 디버프 상태 설명 호버'
    },
    {
      id:'buff-tooltip',category:'combat',title:'필드 HUD 버프 설명 박스',description:'유닛 HUD의 BuffIconRoot 아이콘을 호버할 때 나타나는 설명.',
      file:'Assets/ProjectL/Prefabs/UI/CombatOnly/HUD/HUD.prefab',node:'HUD\n└ BuffIconRoot\n  └ BuffPanel\n    └ TitleRow',type:'prefab',shared:true,scope:['필드 유닛 HUD 버프 설명'],steps:['BuffPanel의 배경·제목·설명을 수정합니다.','선·마름모는 TitleRow에서 수동 조절합니다.'],related:['hud','buff-icon','status-tooltip'],tags:'텍스트 박스 버프 디버프 설명 HUD BuffPanel'
    },
    {
      id:'info-button',category:'common',title:'보유 유닛 정보 버튼',description:'훈련소 보유 목록과 특성 선택에서 재사용하는 작은 인포 버튼.',
      file:'Assets/ProjectL/Prefabs/UI/InfoPanel/OwnedUnitInfoButton.prefab',node:'OwnedUnitInfoButton',type:'prefab',shared:true,scope:['훈련소 보유 목록','특성·증강 선택의 유닛 정보'],steps:['정보 버튼 자체의 이미지는 이 프리팹에서 수정합니다.','화면 안 위치는 해당 화면에 배치된 인스턴스에서 확인합니다.'],note:'덱 슬롯 내부 정보 버튼은 DeckSlot·OwnedUnitSlot 안에서 확인하세요.',related:['training','trait-growth','unit-info'],tags:'인포 유닛 정보 버튼 i 아이콘'
    }
  ]
};
