# 상용 SRPG·턴제 전술 게임의 룰 기반 적 AI 구조(게임별 해부 사례)

조사 기준일: 2026-12-02. 아래 표기를 따른다.

- 출처 종류 꼬리표: `[개발자 1차]` 개발자가 직접 쓴 글·문서 / `[발표 보도]` 개발자 발표·인터뷰를 언론이 정리한 글 / `[리버스]` 커뮤니티의 리버스 엔지니어링·설정 파일·관찰 정리 / `[관찰]` 플레이어·기자의 플레이 관찰 / `[분석]` 제3자 분석 글.
- "미확인"이라고 적은 것은 검색 결과 요약에만 나왔고 본문을 직접 열어 확인하지 못한 내용이다. 사실로 쓰지 말 것.
- 본문을 연 출처도 요약 도구를 거쳐 읽었다. 수치(점수·임계값·확률)를 보고서나 발표에 그대로 인용하기 전에 원문 페이지에서 한 번 더 대조하기를 권한다.
- 각 게임 블록의 (1)~(6)은 과제의 여섯 항목이다: (1) 의사결정 구조 (2) 공격 대상·이동 칸 규칙 (3) 여러 유닛의 행동 순서 (4) 난이도별 차이 (5) 약점·악용 패턴 (6) 설계 의도. 블록 끝의 "옮겨 쓸 점"은 조사자의 추론이다.
- 원문 문장을 그대로 옮기지 않고 한국어로 풀어 썼다. 설정 키·식별자만 원문 그대로 적었다.

## Fire Emblem 시리즈(특히 GBA 3부작과 그 뒤 작품): AI1/AI2 스크립트 구조, 공격 대상 선택 점수식, 행동 유형 분류는 어떻게 되어 있나?

### Takeaway

GBA Fire Emblem은 유닛마다 AI 바이트 네 개(AI1 주 행동 스크립트, AI2 보조·이동 스크립트, AI3 회복 임계값+대상 선택 가중치 줄, AI4 예외)를 주고, "AI1이 실패하면 AI2로 넘어가는" 두 단 구조 위에서 무기-대상 조합마다 TP라는 점수(처치 50점 고정, 기대 피해·반격 위험·대상 잔여 HP·주변 아군·적 위협 범위 항의 가중 합)를 매겨 가장 높은 것을 고른다(커뮤니티 리버스 엔지니어링 문서 기준). Fire Emblem Heroes는 점수 합산이 아니라 "전투 결과 → 디버프 → 피해 비 → …"식의 사전식 우선순위와 고정된 동점 깨기로 완전히 결정적으로 움직이며, 어느 유닛이 먼저 움직일지도 같은 우선순위로 정한다.

### Cited Findings

#### Fire Emblem GBA 3부작 — 封印の剣(FE6, 2002) / 烈火の剣(FE7, 2003) / 聖魔の光石(FE8, 2004)

출처는 모두 `[리버스]`다. FEUniverse 포럼의 "[FE7] The Official AI Documentation Thread"(본문 Crazycolorz5 2014-07-29, 실험 Gryz 2014-08, 포인터 추적 Agro 2014-08, AI3 값 정리 FlamingZelda 2019-06-04). 개발사(Intelligent Systems)의 공식 설명은 찾지 못했다.

- (1) 실행 흐름: 회복 모드인 유닛은 회복 행동을 먼저 시도 → 아니면 AI1(주)을 실행하고 성공하면 그 유닛 차례 끝 → AI1이 실패하면 AI2(보조)를 실행 → AI2도 실패하면 문 열쇠·락픽·해독제 사용 검토 → 그것도 없으면 아무것도 하지 않는다. — [FEUniverse AI 문서](https://feuniverse.us/t/fe7-the-official-ai-documentation-thread/348)
- (1) "AI1은 행동(공격·지팡이·훔치기), AI2는 이동"이라는 역할 나눔은 개발사가 지킨 관례일 뿐 기계적인 규칙은 아니라고 문서가 적는다. — [FEUniverse AI 문서](https://feuniverse.us/t/fe7-the-official-ai-documentation-thread/348)
- (1) 스크립트 형식: 명령 하나가 16바이트(opcode, 확률, 라벨/goto, 데이터, 루틴 포인터, 데이터 포인터). opcode에는 조건 분기(<, ≤, ==, ≥, >, != 여섯 가지), 루틴 실행, AI 교체 후 실행, 무조건 goto, 특정 캐릭터가 범위에 있으면 공격, 범위 내 공격(확률 붙음), 이동 없이 행동, 지정 칸으로 이동, 지정 캐릭터에게 이동, 마을 약탈·파괴, 적에게 이동(특정 유닛 무시형 / 최대한 접근형), 무작위 이동, 탈출, 벽 공격, 라벨이 있다. 명령은 순서대로 돌다가 플래그가 서면 끝나고 대부분의 행동은 실행을 끝낸다. — [FEUniverse AI 문서](https://feuniverse.us/t/fe7-the-official-ai-documentation-thread/348)
- (1) AI1(주) 값의 예: 0x00 행동 100% / 0x01 행동 80%(아니면 아무것도 안 하고 종료) / 0x02 행동 50% / 0x03 이동 없이 행동 100% / 0x04 이동 없이 80% / 0x05 이동 없이 50% / 0x06 아무것도 안 함(항상 실패 → AI2로 넘어감) / 0x0C 이동력의 절반 안에 있을 때만 행동 / 0x0D 리더의 사정권에 적이 들어오면 AI를 [0,0]으로 교체 / 0x0E HP 50% 이하 아군에게 회복 지팡이 / 0x10 자물쇠 열기·훔치기 뒤 탈출 AI로 교체 / 0x07~0x0A·0x12·0x13은 특정 캐릭터를 공격하지 않거나 특정 캐릭터만 공격(이벤트용). — [FEUniverse AI 문서](https://feuniverse.us/t/fe7-the-official-ai-documentation-thread/348)
- (1) AI2(보조) 값의 예: 0x00 적에게 이동 / 0x03 아무것도 안 함 / 0x04 산적 AI(약탈 뒤 AI1·AI2를 0으로) / 0x05 도적 AI(약탈 뒤 탈출) / 0x06 대기하다가 "확장 범위(이동력×2)" 안에 적이 들어오면 AI2를 0x00으로 교체 / 0x09 무작위 이동 / 0x0C 탈출 지점으로 이동 / 0x0D~0x11·0x21·0x22 특정 캐릭터에게 이동 / 0x13~0x1A·0x1D·0x1E 고정 좌표로 이동 / 0x1B 벽·장애물 파괴 / 0x1C 길이 막혀 있어도 최대한 접근 / 0x1F·0x20 한 턴 대기 뒤 AI 교체. 0x00 유닛은 지형에 길이 막히면 제자리에 서고 0x1C 유닛은 막는 지형까지 붙는다. — [FEUniverse AI 문서](https://feuniverse.us/t/fe7-the-official-ai-documentation-thread/348)
- (1) AI3은 비트 1~3이 회복 행동, 비트 4~8이 대상 선택 행동이고 두 값을 더해 쓴다. 회복 모드 진입/해제 임계값: 0x00 HP 50% 미만 진입·100%에서 해제 / 0x01 30% 미만·80% 이상 / 0x02 10% 미만·50% 이상 / 0x03 80% 미만·100% / 0x04 회복 모드 없음. 회복 모드 유닛은 물러나서 회복 아이템을 쓰거나, 회복 지팡이 유닛 쪽 또는 요새로 물러난다. 물러남은 적 사정권 밖에 머물 수 있을 때만 한다. AI4 0x20은 회복 모드에서도 물러나지 않게 한다. — [FEUniverse AI 문서](https://feuniverse.us/t/fe7-the-official-ai-documentation-thread/348)
- (2) 공격 대상 선택(TP 점수): 무기-대상 조합마다 점수를 내어 합이 가장 큰 것을 고른다. AI3의 대상 선택 값이 "TP 보정 표"의 한 줄을 고르고, 그 줄이 아래 항마다의 배수다. — [FEUniverse AI 문서](https://feuniverse.us/t/fe7-the-official-ai-documentation-thread/348)
  - [0] 피해: 처치 가능하면 50. 아니면 (공격자 명중 × 피해)/100 × 배수, 상한 40.
  - [1] 방어자 잔여 HP: (20 − 방어자 잔여 HP)를 0 이상으로 자르고 × 배수(약한 대상일수록 높음).
  - [2] 주변 아군: 공격 위치에서 1/2/3칸 거리의 아군마다 +3/+2/+1, 상한 10.
  - [3] 방어자 병종: FE6 전용 표 값, 상한 20(FE7에서는 사실상 안 쓰임).
  - [4] 턴 수: 현재 턴 × 배수.
  - [5] 반격: 방어자가 반격할 수 없거나 무기가 부서질 수 있으면 +10. 아니면 −(방어자 명중 × 피해)/100, 상한 40.
  - [6] 적 사정권 벌점: 적들의 (가장 강한 무기 공격력)/2의 합을 8로 나눈 값, 상한 20.
  - [7] 공격자 잔여 HP: −(20 − 공격자 잔여 HP), 0 이상으로 자르고 × 배수.
  - 최종: 합이 0 이하면 [0]의 결과를 점수로 쓰고, 아니면 합에 40을 곱한다(문서 요약 그대로이며 원문 재확인 필요). 동점이면 인벤토리에서 아래쪽 무기, 그다음 배치 목록에서 뒤쪽 유닛.
- (2) AI3 대상 선택 값의 뜻(FlamingZelda 정리, Gryz의 작업과 FE6 관찰 기반): 0x00 받는 피해와 명중을 함께 무겁게 보는 줄(보스 같은 "똑똑한" 적용) / 0x08 피해 우선(표준) / 0x10 받는 피해 우선(살아남으려는 유닛, NPC Jaffar) / 0x20 명중 우선(FE7에서는 미사용) / 0x28 궁병용. FE7에서는 0x08이 표준이고, FE6에서는 0x00이 대부분의 적군 표준이며 0x10은 지팡이 유닛, 0x28은 거의 모든 활 유닛에 쓰인다. 0x28의 정확한 동작은 작성자도 미확정이라고 적었다. — [FEUniverse AI 문서 #181](https://feuniverse.us/t/fe7-the-official-ai-documentation-thread/348/181)
- (2) 지팡이·훔치기 우선순위: 지팡이 → 훔치기 → 공격/발리스타. 쓸 수 있는 지팡이가 여럿이면 랭크가 가장 높은 것, 동점이면 인벤토리 아래쪽. 상태 이상 지팡이는 대상이 쓸 수 있는 무기(수면·광란)나 지팡이(침묵)를 가졌고 시작 위치에서 명중 5 이상일 때만 쓴다. — [FEUniverse AI 문서](https://feuniverse.us/t/fe7-the-official-ai-documentation-thread/348)
- (2) 장별로 AI가 쓸 수 있는 아이템을 막는 배열이 있다(문 열쇠는 일부 장에서 금지). — [FEUniverse AI 문서](https://feuniverse.us/t/fe7-the-official-ai-documentation-thread/348)
- (5) 미확인: "사정권에 적이 있으면 피해 0에 반격으로 죽더라도 공격한다", "처치 가능성을 가장 높게 쳐서 명중이 낮아도 HP 낮은 유닛을 노린다"는 서술은 TV Tropes 요약에서만 보았고 본문은 열지 못했다(403). — [TV Tropes](https://tvtropes.org/pmwiki/pmwiki.php/ArtificialStupidity/FireEmblem)
- 미확인: "AI1이 범위 내 공격이면 AI2가 이동 금지여도 이동해서 공격한다"는 FEBuilder FAQ 설명은 검색 요약에서만 보았다. — [FEUniverse FAQ](https://feuniverse.us/t/ultraxblades-febuilder-help-faq/19565/25)
- 옮겨 쓸 점(추론): TP 식은 "공격 한 번"의 평가항 목록으로 그대로 견줄 수 있다 — 처치 보너스가 비처치 기대 피해 상한(40)보다 항상 크게(50) 잡혀 있고, 반격 기대 피해는 같은 단위로 빼고, 반격 없는 공격에는 고정 보너스(+10)를 준다. AI3의 "가중치 줄 고르기"는 성향 프리셋과 같은 장치이고, 회복 모드의 진입·해제 임계값이 다른 것(50% 미만에 들어가 100%에 나옴)은 겁 성향이 턴마다 오락가락하지 않게 하는 이력(hysteresis) 장치로 쓸 만하다.

#### Fire Emblem Heroes(2017~)

출처는 `[리버스]`다. 커뮤니티 사이트 "Mia's AI Manipulation Instructional Academy"의 Text Guide와 Glossary(관찰로 역산한 규칙이며, 작성자 스스로 틀릴 수 있다고 밝힘. 작성일 표기는 확인하지 못함).

- (1) 구조: 점수 합산이 아니라 단계별 절차 + 사전식(lexicographic) 우선순위다. 턴 평가를 시작할 때 장애물 목록 세 개(아군 칸, 적 칸, 블록 칸)와 "이동 순서 목록"을 만들고, 위협 판정(누가 적을 위협하는가 / 누가 위협받는가)을 한 뒤, 전투 전 보조 → 공격 → 전투 후 보조 → 이동 단계를 돌며, 어떤 행동이든 한 번 실행되면 위협 판정으로 돌아가 다시 평가한다. 행동할 유닛이 없으면 턴 종료. — [FEH AI Text Guide](https://vervefeh.github.io/FEH-AI/textguide.html)
- (2) 공격 평가의 동점 깨기 순서: 전투 결과(승 > 무 > 패) → 적에게 디버프를 거는가 → 피해 비 → 오의 게이지 증가 → 슬롯 순서. 피해 비는 (순 가한 피해 × 3) − 순 받은 피해다. — [FEH AI Glossary](https://vervefeh.github.io/FEH-AI/glossary.html)
- (2) 공격 칸 고르기 순서: 방어 지형 칸 → 적 위협이 가장 적은 칸(위협 = 적 이동력 + 사거리) → 순간이동이 필요한 칸 → 특수 지형(비행 전용 > 숲 > 참호 ≥ 일반) → 이동 비용이 적은 칸 → 칸 우선순위(좌하단부터 줄 단위로 번호). — [FEH AI Text Guide](https://vervefeh.github.io/FEH-AI/textguide.html), [FEH AI Glossary](https://vervefeh.github.io/FEH-AI/glossary.html)
- (2) 이동 단계: 무기 가진 유닛은 "추격 우선도"가 가장 높은 적을 쫓는다. 추격 우선도 = 잠재 피해 − 5 × 턴 거리(그 적에게 닿는 데 걸리는 턴 수). 쫓을 적이 없으면 가장 가까운 아군 쪽으로 간다. 대상에게 직접 닿지 못하면 공격할 수 있는 가장 가까운 칸으로 길을 잡는다. 지금 칸이 이미 가장 좋으면 그 유닛은 "이동 양보(cede move)" 상태가 된다. 가는 길을 블록이 막으면 블록을 부순다. — [FEH AI Text Guide](https://vervefeh.github.io/FEH-AI/textguide.html), [FEH AI Glossary](https://vervefeh.github.io/FEH-AI/glossary.html)
- (2) 보조(지원) 평가의 동점 깨기: 적을 위협하는가 → 보이는 능력치 합 → 회복량(회복 보조) → 버프량과 거리(응원 보조). 아군을 밀거나 당기는 이동 보조로 막힌 아군의 공격 길을 열어 주는 "공격형 이동 보조"와, 근접 적이 아군에게 가는 길을 몸으로 막는 "길막(bodyblocking)" 규칙이 따로 있다. — [FEH AI Glossary](https://vervefeh.github.io/FEH-AI/glossary.html)
- (3) 행동 순서: 누가 먼저 행동하는지도 우선순위 목록으로 정한다 — 전투 결과 → 디버프 → 상태 이상 부여 → 피해 비 → 이동 범위(기마 > 보병·비행 > 중장) → 오의 게이지 → 무기 유무 → 거리 → 보조 종류 → 보조 유무 → 근접이 원거리보다 먼저 → 슬롯 순서. 이동 순서 목록은 보조 있는 유닛, 근접·원거리·무기 없음 순, 적과의 최단 거리, 낮은 슬롯 번호로 정렬하고 그 턴 동안 유지한다. — [FEH AI Glossary](https://vervefeh.github.io/FEH-AI/glossary.html), [FEH AI Text Guide](https://vervefeh.github.io/FEH-AI/textguide.html)
- (5) 사이트 이름 자체가 "AI 조종 강의"다. 규칙이 결정적이고 동점 깨기가 고정(슬롯 순서·칸 번호)이라 플레이어가 배치와 슬롯으로 적의 행동을 유도할 수 있다는 것이 이 문서의 전제다. — [FEH AI Glossary](https://vervefeh.github.io/FEH-AI/glossary.html)
- 미확인: 일본어 공략 글이 FEH의 적을 "대기형(위험 범위에 들어오면 움직임)·돌격형·부동형"으로 나눈다는 내용은 검색 요약에서만 보았다(본문 403). — [altema](https://altema.jp/fe-heroes/tekiai)
- 옮겨 쓸 점(추론): 여러 유닛의 순서를 "가장 좋은 전투 결과를 낼 유닛부터"로 정하고 행동 하나가 끝날 때마다 다시 평가하는 방식은 빔 탐색에서 유닛 순서 후보를 줄이는 휴리스틱으로 쓸 수 있다. 고정 동점 깨기(슬롯·칸 번호)는 측정 재현성에는 좋지만 플레이어가 악용할 수 있는 예측 가능성을 만든다는 점도 같이 온다. "피해 비 = 3×가한 피해 − 받은 피해"는 가한 피해와 받은 피해의 가중 비를 한 숫자로 고정한 사례다.

### Inferences

- GBA 문서의 AI1/AI2 값을 조합하면 흔히 말하는 행동 유형이 나온다: 제자리 사수형(AI1 0x03 이동 없이 행동 + AI2 0x03), 사정권 진입 반응형(AI1 0x00 행동 + AI2 0x03 — 닿는 대상이 있을 때만 움직임), 확장 범위 진입 시 돌격 전환형(AI2 0x06, 이동력×2), 무조건 돌격형(AI1 0x00 + AI2 0x00), 약탈·도주형(AI2 0x04·0x05·0x0C). 이 분류 이름은 문서의 값 설명에서 조사자가 묶은 것이다.
- TP 식의 구조상 예상되는 약점: 처치 가능하면 50점이 고정으로 붙으므로 HP가 낮은 미끼에 끌린다. 반격 못 하는 대상에 +10이 붙으므로 무기를 뺀 유닛이나 사거리가 안 맞는 유닛이 미끼가 된다. 적 사정권 벌점 상한이 20이라 처치 보너스보다 작아서 위험 지역 안으로도 들어온다. 이것은 식에서 끌어낸 추론이고, 실제 플레이 관찰로 뒷받침하는 열린 출처는 확보하지 못했다.
- GBA는 "가중 합 점수", FEH는 "사전식 우선순위"로 같은 시리즈 안에서도 방식이 갈린다. 사전식은 설명과 예측이 쉽고 가중 합은 성향을 줄 하나로 바꾸기 쉽다.

### Gaps

- GBA에서 적 유닛들 사이의 행동 순서를 정하는 규칙은 이 문서에서 찾지 못했다(동점 처리에 배치 목록 순서가 쓰인다는 것만 확인).
- 이동 목적지 칸을 고르는 세부 식(공격할 칸 후보 중 어느 칸에 서는가)은 TP의 [2]·[6] 항 외에는 확인하지 못했다. fireemblem8u 디컴파일 저장소의 AI 소스는 열어 보지 않았다.
- 난이도(하드 모드)에 따라 AI 스크립트나 가중치가 달라지는지 확인하지 못했다.
- 3DS 이후 작품(Awakening, Fates, Three Houses, Engage)의 AI 문서는 찾지 못했다. Three Houses·Engage가 "어느 적이 누구를 노리는지" 선으로 보여 준다는 내용은 검색 요약에서만 보았고 본문(primagames, 403)을 열지 못했다.
- Intelligent Systems 개발자가 적 AI의 설계 의도를 밝힌 인터뷰·발표는 찾지 못했다.

## Final Fantasy Tactics / Tactics Ogre / Advance Wars / Disgaea / 슈퍼로봇대전 / Triangle Strategy / Unicorn Overlord 등 일본 SRPG에서 알려진 AI 규칙은 무엇인가?

### Takeaway

이 묶음에서 개발자가 구조를 직접 공개한 것은 Tactics Ogre: Reborn(CEDEC 2023, 스퀘어 에닉스 長谷川誠)뿐이고, 그 구조는 "이동 가능한 모든 칸 × 그 칸에서 가능한 모든 행동"을 전수 평가해 `칸 평가값 + 행동 평가값 − 비용`이 최대인 것을 고르는 한 턴짜리 가중 합이며 성격은 계수 묶음으로 표현한다. FFT·Disgaea·슈퍼로봇대전·Triangle Strategy는 열어 볼 수 있는 신뢰할 만한 AI 문서를 확보하지 못했고, Advance Wars는 플레이 관찰과 팬 클론의 설계 문서만 확인했다.

### Cited Findings

#### Tactics Ogre: Reborn(2022) — 기반은 Tactics Ogre: 運命の輪(PSP, 2010)

출처는 `[발표 보도]`다. CEDEC 2023 강연 "『タクティクスオウガ リボーン』のAI実装事例"(스퀘어 에닉스 프로그래머 長谷川誠)을 4Gamer(箭本進一, 2023-08-29), GameBusiness.jp(2023-09-04), Classmethod 개발 블로그(2023-09-01)가 정리했다. 발매 전 공식 자료는 RPG Site(Josh Torres, 2022-10-05)가 인용했다.

- (1) 구성 요소는 갬빗(ガンビット, 룰 기반), 시뮬레이션 기반 AI, 액션 스킬 결정(룰 기반), 평가 파라미터다. AI가 조종하는 단위는 유닛 하나이고 판단은 한 턴 단위이며, 게임 전체를 지휘하는 메타 AI는 쓰지 않는다. 여러 턴 앞을 읽지 않는다. 기본 틀은 2010년 PSP판(運命の輪)에서 이어받았다. — [4Gamer](https://www.4gamer.net/games/647/G064793/20230829045/), [GameBusiness.jp](https://www.gamebusiness.jp/article/2023/09/04/22168.html)
- (1) 갬빗은 스토리상 특수 상황을 재현할 때만 쓴다. 예: 특정 네임드 유닛끼리 같은 맵에 있으면 서로만 노린다, 붙잡힌 유닛은 도망만 생각한다. — [4Gamer](https://www.4gamer.net/games/647/G064793/20230829045/), [GameBusiness.jp](https://www.gamebusiness.jp/article/2023/09/04/22168.html)
- (1) 평가 순서는 갬빗(방향 정하기) → 시뮬레이션 기반 AI(이동·액션 명령 고르기) → 액션 스킬 결정이고, 각 액션의 평가 파라미터 값은 기획자가 정한다. — [Classmethod](https://dev.classmethod.jp/articles/cedec2023_tactics_ogre_reborn_ai/)
- (2) 탐색: 이동 가능한 모든 칸과 그 칸에서 할 수 있는 모든 행동을 전수 평가하고 총점이 가장 높은 것을 고른다. 총점 = 칸(이동) 평가값 + 액션 평가값 − 비용 평가값. — [4Gamer](https://www.4gamer.net/games/647/G064793/20230829045/), [Classmethod](https://dev.classmethod.jp/articles/cedec2023_tactics_ogre_reborn_ai/)
- (2) 거리 평가(거리 맵): 목표(적·아군·아이템·전선 등)를 시작점으로 너비 우선 탐색해 각 칸까지의 걸음 수를 구하고, 내 현재 위치와의 차이로 "목표에 얼마나 가까워졌는가"를 칸마다 낸다. 자기를 시작점으로 하면 유한한 이동 범위 안에서 방향 구별이 안 되므로 목표를 시작점으로 한다. 오를 수 있는 높이와 내릴 수 있는 높이가 달라서 탐색 방향을 뒤집어 계산한다(안 그러면 못 오르는 길을 갈 수 있다고 잘못 본다). — [4Gamer](https://www.4gamer.net/games/647/G064793/20230829045/), [GameBusiness.jp](https://www.gamebusiness.jp/article/2023/09/04/22168.html)
- (2) 무기에 따른 거리 평가: 근접 무기만 있으면 적에게 인접한 칸이 최고 평가, 활·마법이 있으면 적에게서 사거리만큼 떨어진 칸이 최고 평가다. 원거리 유닛이 무턱대고 붙지 않고 절벽 너머에서 쏘는 식의 움직임이 여기서 나오며, 발표자는 거리 맵을 이 움직임을 위해 만들었다고 설명했다. — [4Gamer](https://www.4gamer.net/games/647/G064793/20230829045/), [GameBusiness.jp](https://www.gamebusiness.jp/article/2023/09/04/22168.html)
- (2) 위치 평가 맵: 보호도 맵(지켜야 할 대상 주변을 높게), 빈사 리더도 맵(쓰러뜨리면 클리어인 빈사 적 리더 주변을 높게 — 몰아치는 움직임), 호위도 맵(방어가 낮은 유닛이 혼자 있을 때 그 주변을 높게 — 감싸는 움직임), 근접·원거리 피해 위험도 맵(적이 한 턴에 이동해서 공격할 수 있는 칸을 낮게 — 위험 지대 회피, 내구가 낮은 유닛이 거리를 두는 원인). 칸의 이동 평가값 = 각 맵 값 × 평가 파라미터 계수의 합. — [4Gamer](https://www.4gamer.net/games/647/G064793/20230829045/), [GameBusiness.jp](https://www.gamebusiness.jp/article/2023/09/04/22168.html)
- (2) 액션 평가: 결과 요소마다 계수를 곱해 더한다(가한 HP 피해, 걸린 디버프, 반격으로 받는 피해 등). 기사에 실린 예는 "17 피해 + 혼란 부여, 대신 반격으로 75 피해"인 공격이다. 버프·디버프 76종 가운데 11종에만 기본 계수를 두었다. 비용 평가는 다음 행동까지의 대기 시간(WT) × 계수에 MP·아이템 소비를 더한 것이다. — [4Gamer](https://www.4gamer.net/games/647/G064793/20230829045/), [GameBusiness.jp](https://www.gamebusiness.jp/article/2023/09/04/22168.html)
- (2) 성격은 계수 차이로 표현한다. 반격 계수를 0으로 두면 반격을 신경 쓰지 않고 계속 공격하는 유닛이 되고, 호위 평가 계수를 높이면 동료를 지키는 유닛이 된다. 발표자는 식은 단순하고 "무엇을 점수화할지(평가 요소 설계)"가 핵심이라고 말했다. — [4Gamer](https://www.4gamer.net/games/647/G064793/20230829045/), [GameBusiness.jp](https://www.gamebusiness.jp/article/2023/09/04/22168.html)
- (3) 행동 순서: 이 게임은 진영 턴이 아니라 적·아군 구분 없이 WT(웨이트 턴) 순서로 유닛이 하나씩 행동한다. AI는 자기 차례인 유닛 하나의 한 턴만 정한다. — [GameBusiness.jp](https://www.gamebusiness.jp/article/2023/09/04/22168.html)
- (6) 발매 전 공식 자료: 적이 좁은 길·넓은 평지 같은 지형을 인식하고 그 정보로 전선이 어디인지 판단해 교전하기 좋은 지점을 고른다. 아군 AI 설정은 Fierce Attacker / Stalwart Defender / Distant Striker / Ardent Mender 네 가지다. — [RPG Site](https://rpgsite.net/news/13350-tactics-ogre-reborn-reveals-various-system-upgrades-enhancements-and-revamps-it-will-be-receiving-that-improve-upon-tactics-ogre-let-us-cling-together)
- 옮겨 쓸 점(추론): 평가식 구조(맵 값 × 계수의 합 + 액션 결과 × 계수 − 비용)와 "성격 = 계수 묶음"이 지금 만드는 가중치·성향 프리셋과 거의 같은 꼴이라 직접 비교 대상으로 가장 좋다. 차이는 Tactics Ogre가 유닛 하나씩·한 턴만 본다는 점이고, 여러 유닛을 한꺼번에 계획하는 빔 탐색은 그 위에 얹은 것이라고 설명할 수 있다. "원거리 유닛은 사거리만큼 떨어진 칸이 0점(최고)"인 거리 맵과 "적이 한 턴에 와서 때릴 수 있는 칸" 위험도 맵은 역할 성향·기믹 위험 예측과 같은 종류의 항이다.

#### Final Fantasy Tactics(1997)

- 미확인: FFHacktics 포럼 글의 검색 요약에 따르면 (a) 지정 대상만 쫓는 AI 설정이 있고 그 유닛도 HP가 낮아지면 안전한 곳으로 물러난다, (b) Oil·Innocent·Poison 같은 상태 이상은 더 나은 행동이 없을 때가 아니면 거의 쓰지 않는다, (c) AI는 점수가 가장 높은 액션을 실행한 뒤 이동을 정한다는 서술이 있다. 포럼과 위키 모두 403으로 본문을 열지 못했다. — [FFHacktics 포럼](https://ffhacktics.com/smf/index.php?msg=207569), [FFHacktics 위키: Usable Ability Setting/ENTD AI Calculations](https://ffhacktics.com/wiki/Usable_Ability_Setting/ENTD_AI_Calculations)
- 옮겨 쓸 점(추론): 확인된 사실이 없어 옮길 근거가 없다. 필요하면 위 두 링크를 브라우저로 직접 열어 확인해야 한다.

#### Advance Wars(2001) / Advance Wars 2(2003) / Advance Wars 1+2: Re-Boot Camp(2023)

- (5) `[관찰]` Re-Boot Camp의 CPU는 APC(수송 장갑차)를 보면 더 뻔한 대상을 두고도 APC를 노린다. 그래서 싼 APC를 도시·숲에 두어 미끼로 쓸 수 있다. — [Gamereactor(David Caballero, 2023-04-21)](https://www.gamereactor.eu/advance-wars-12-reboot-camp-cadet-guide-strategical-tips-and-tricks-1260093/)
- (5) `[관찰]` CPU 보병은 무방비인 상대 본부가 가까이 있어도 가는 길의 도시를 점령하느라 멈춘다. 다리 같은 병목에서 CPU 포병 앞을 막으면 CPU는 길을 틔우려 포병을 빼지 않고 크게 다칠 때까지 버티다가 수리하러 물러난다. CPU는 다친 유닛을 잘 합치지 않는다. — [Gamereactor](https://www.gamereactor.eu/advance-wars-12-reboot-camp-cadet-guide-strategical-tips-and-tricks-1260093/)
- (1)(3) `[개발자 1차]`(팬 클론) Advance Wars를 본뜬 오픈소스 게임 Commander Wars의 AI 문서: 행동 하나를 실행할 때마다 처음부터 다시 검사하며 순서는 점령 → 간접 공격 → 직접 공격이다. 유닛마다 다익스트라 탐색으로 가장 가까운 "할 일"(공격할 유닛, 수송기, 건물)을 찾아 그쪽으로 간다. CO 파워 사용 같은 일부 선택은 결정 트리, 유닛 생산은 입력 14개의 점수 함수로 한다. 미래 상태를 시뮬레이션하지 않고 실제 맵 상태에서 계산하며 큰 맵(50×50)에서 느려진다. 원작 CPU의 로직을 확인해 주는 자료는 아니다. — [Commander Wars AI Concepts](https://github-wiki-see.page/m/Robosturm/Commander_Wars/wiki/AI-Concepts)
- 미확인: "첫 작품 AI가 20턴 무렵 총공격으로 바뀐다", "보병을 최소 다섯은 유지한다"는 서술은 검색 요약(TV Tropes, Let's Play 글)에서만 보았다.
- 옮겨 쓸 점(추론): 특정 유닛 종류에 고정 가산점을 주면(수송 유닛 집착) 값싼 미끼에 통째로 낚인다. 대상 가치를 종류가 아니라 "그 대상을 잡아서 얻는 것 대비 이쪽이 쓰는 것"으로 재야 하고, 미끼 상황을 측정 시나리오에 넣어 볼 만하다. 병목을 막은 자기 유닛을 빼지 않는 문제는 유닛 하나씩 평가하는 방식의 전형적 약점이고 여러 유닛을 한꺼번에 계획하면 고칠 수 있는 종류다.

#### Unicorn Overlord(2024)

- (1) `[발표 보도]` 플레이어가 캐릭터마다 "작전(Tactics)"을 짠다. 작전은 스킬의 우선순위 목록이고 스킬마다 발동 조건을 두 개까지 붙일 수 있으며 위에서부터 검사한다. 작전을 안 짜면 정면의 적을 공격한다. 대상 지정 예: HP가 가장 낮은 적을 노리게 해 처치 시 회복 효과를 살린다. 조건이 좁은 스킬을 위에 두라고 안내한다. — [GoNintendo(2024-02-16, ATLUS·Vanillaware 자료 정리)](https://www.gonintendo.com/contents/32056-unicorn-overlord-characters-and-battle-tactics-detailed)
- 미확인: 개발진이 전투 시스템을 "전략성과 알기 쉬움을 함께 추구한 결과"라고 말했다는 인터뷰는 검색 요약에서만 보았다. — [Destructoid](https://www.destructoid.com/unicorn-overlord-devs-talk-history-card-games-and-that-delicious-food/)
- 옮겨 쓸 점(추론): 전투가 자동이고 칸 이동이 없어 구조는 그대로 옮기기 어렵다. 다만 "조건 두 개 + 우선순위 목록"은 플레이어가 읽고 이해할 수 있는 규칙 표현의 사례로, 적 의도 표시의 설명 문구(왜 이 대상을 골랐는가)를 만들 때 참고할 수 있다.

#### Triangle Strategy(2022)

- 미확인: 공략 사이트 요약에 따르면 Hard는 적 AI 수준이 가장 높은 설정이라고 소개되고, 다른 공략은 난이도가 주로 적 레벨을 바꾼다고 적는다(서로 강조점이 다름). 본문을 열지 않았다. — [Pro Game Guides](https://progameguides.com/project-triangle-strategy/what-are-the-difficulty-differences-in-triangle-strategy), [Samurai Gamers](https://samurai-gamers.com/triangle-strategy/difficulty-modes-2/)

### Inferences

- 일본 SRPG의 AI 내부가 공개된 경로는 두 가지뿐이었다: 개발자 학회 발표(CEDEC — Tactics Ogre: Reborn)와 해킹 커뮤니티 문서(FEUniverse, FFHacktics). 영어권 GDC 발표나 포스트모템으로 SRPG 적 AI를 다룬 것은 이번 조사에서 찾지 못했다.
- Tactics Ogre: Reborn의 사례는 "상용 SRPG도 한 턴짜리 탐욕적 가중 합으로 충분히 출시한다"는 근거가 된다. 발표자가 강조한 것도 탐색 깊이가 아니라 평가 요소 설계였다.
- Tactics Ogre의 갬빗(스토리용 강제 규칙)과 GBA Fire Emblem의 "특정 캐릭터를 공격하지 않음" AI1 값은 같은 필요에서 나온 것이다 — 일반 평가식 위에 시나리오 예외를 덮어쓰는 층.

### Gaps

- Final Fantasy Tactics: FFHacktics 위키·포럼이 자동 접근을 막아(403) AI 루틴 문서를 열지 못했다. GameFAQs의 Auto-Battle 가이드에 대략의 행동 우선순위가 있다는 언급만 검색에서 보았다.
- Disgaea: 적 AI 규칙을 다룬 문서를 찾지 못했다(검색 결과는 전투 기본 가이드뿐).
- 슈퍼로봇대전: 영어·일본어 검색 모두 적의 대상 선택 규칙을 해석한 문서를 찾지 못했다(결과는 명중·피해 공식과 플레이 요령뿐).
- Triangle Strategy: 대상 선택 규칙에 관한 자료를 찾지 못했다.
- Unicorn Overlord: 적 부대가 플레이어와 같은 작전 시스템을 쓰는지, 적 작전을 누가 어떻게 짰는지 확인하지 못했다.
- Advance Wars 원작 CPU의 내부 로직(리버스 엔지니어링 문서나 개발자 설명)은 찾지 못했다. 확인한 것은 2023년 리메이크의 플레이 관찰과 팬 클론 문서뿐이다.
- Tactics Ogre: Reborn 강연에서 전선 인식(좁은 길·평지 판단)의 구체적 계산법, 계수의 실제 수치, 前作의 구체적 문제점은 기사에 없었다. CEDiL의 강연 자료 원본은 열어 보지 않았다.

## XCOM: Enemy Unknown / XCOM 2 / Gears Tactics / Mario + Rabbids / Marvel's Midnight Suns 같은 서구권 턴제 전술 게임은 적 AI를 어떻게 만들었나?

### Takeaway

XCOM: Enemy Unknown은 "먼저 칸을 점수 매겨 이동하고, 그다음 능력을 점수 매겨 고르는" 유틸리티 방식에 종족별 편향을 얹었고, XCOM 2는 설정 파일로 드러난 행동 트리(능력 선택) + 대상 점수 노드 + 이동 가중치 프로필 구조이며 난이도는 AI를 바꾸기보다 동시 교전 수 제한과 플레이어 쪽 명중 보정으로 조절한다. Gears Tactics는 유닛별 행동 트리 위에 목표 플래너와 "실행 순서를 정하는" 전술 플래너를 얹은 세 층 구조로, 적 턴을 플레이어가 따라갈 수 있게 하는 "전술적 명료성"을 설계 기둥으로 삼았다.

### Cited Findings

#### XCOM: Enemy Unknown(2012)

출처는 `[발표 보도]`다. GDC 2013 AI Summit의 AI 포스트모템 세션에서 Firaxis의 Alex Cheng이 발표했고 MCV/DEVELOP(2013-03-25), GAME Watch(佐藤カフジ, 2013-03-26), GameBusiness.jp(2013-04-01)가 정리했다.

- (1) 구조: 유틸리티 기반 점수 방식. 가능한 행동 모두에 점수를 매긴다. 병사와 같은 "2행동" 체계이며 외계인은 매 턴 이동을 먼저 고려하고 능력은 그다음에 고려한다. — [MCV/DEVELOP](https://mcvuk.com/development-news/gdc-13-inside-x-coms-hidden-movement/), [GAME Watch](https://game.watch.impress.co.jp/docs/news/20130326_593186.html)
- (2) 이동: 갈 수 있는 칸을 열거해 점수를 매기고 가장 높은 칸으로 간다. 이미 가장 좋은 칸에 있으면 이동을 끝낸다. 점수 요소는 엄폐가 잘 되는가, 현재 위치에서의 거리, 측면을 잡을 수 있는 병사 수, 대상과의 가까움, 공격할 수 있는 대상 수, 적을 정면에 둘 수 있는가, 되도록 적을 하나만 시야에 두는가(너무 많이 보이면 반격을 많이 받으므로)다. 격자 기반이라 탐색할 칸 수가 적게 유지된다. — [MCV/DEVELOP](https://mcvuk.com/development-news/gdc-13-inside-x-coms-hidden-movement/), [GAME Watch](https://game.watch.impress.co.jp/docs/news/20130326_593186.html), [GameBusiness.jp](https://www.gamebusiness.jp/article/2013/04/01/7776.html)
- (2) 능력 선택: 쓸 수 있는 능력마다 점수를 매기고, 점수가 높은 쪽으로 치우친 무작위로 하나를 고른다(MCV 보도). 종족 고유 스킬에는 초기 점수를 높게 준다. 행동 평가는 공격·방어·자산의 세 관점으로 가중한다(GAME Watch 보도, 도판 설명 기준). — [MCV/DEVELOP](https://mcvuk.com/development-news/gdc-13-inside-x-coms-hidden-movement/), [GAME Watch](https://game.watch.impress.co.jp/docs/news/20130326_593186.html); 능력 선택이 "가중 무작위"인지 "최고점 선택"인지는 보도가 엇갈린다 — GameBusiness.jp는 가장 점수 높은 행동을 고른다고 적었다. [GameBusiness.jp](https://www.gamebusiness.jp/article/2013/04/01/7776.html)
- (2) 종족별 차이는 엄폐·시야·측면·능력 구성이라는 같은 변수의 가중을 바꿔서 만든다. 근접 유닛은 엄폐를 무시하고 병사와의 가까움을 우선한다. Sectopod 같은 엘리트는 엄폐보다 공격을 우선해 피해를 가장 많이 줄 위치를 잡는다. Ethereal은 뒤에 머물며 Muton 호위를 두고 사이오닉으로 공격한다. — [MCV/DEVELOP](https://mcvuk.com/development-news/gdc-13-inside-x-coms-hidden-movement/), [GameBusiness.jp](https://www.gamebusiness.jp/article/2013/04/01/7776.html)
- (6) 설계 목표: 원작 X-COM: UFO Defense의 느낌을 지키고 종족마다의 능력과 움직임이 자연스럽게 느껴지게 하는 것. 2행동 체계의 단순함이 종족 고유 스킬을 돋보이게 하려는 것이라고 보도되었다. — [GameBusiness.jp](https://www.gamebusiness.jp/article/2013/04/01/7776.html), [MCV/DEVELOP](https://mcvuk.com/development-news/gdc-13-inside-x-coms-hidden-movement/)
- 미확인: "특수 유틸리티 규칙과 가중치로 약 17개의 AI 행동 묶음을 만들었다", "능력을 방어·공격·무형 가치로 평가한다"는 PC Gamer 기사 내용은 검색 요약에서만 보았고 본문은 잘려서 읽지 못했다. 같은 기사는 발표자 이름을 Alex Chang으로 적었다는 요약도 있어 표기가 엇갈린다. — [PC Gamer](https://www.pcgamer.com/gdc-2013-the-ai-tricks-behind-xcom-assassins-creed-3-and-warframe), [GDC Vault 세션](https://gdcvault.com/play/1018058)
- 옮겨 쓸 점(추론): "이동 먼저 → 능력" 순서와 "칸 점수 요소 가중을 종족마다 다르게"는 역할 성향을 가중치 줄로 표현하는 것과 같은 방식이다. "되도록 적을 하나만 시야에 둔다"는 항은 반격·집중 사격 위험을 칸 평가에 넣는 간단한 방법이고, "이미 최선 칸이면 이동 안 함"은 불필요한 이동을 없애 의도 표시를 깔끔하게 한다.

#### XCOM 2(2016) / War of the Chosen(2017)

- (1) `[리버스]` AI는 설정 파일(XComAI.ini)에 적힌 행동 트리다. 노드는 `+Behaviors=(BehaviorName=..., NodeType=..., Child[n]=...)` 꼴이고 노드 종류에 Selector(자식을 순서대로 시도해 하나가 성공할 때까지), Sequence(자식 모두 성공해야 함), RandSelector/RandFilter(Param 가중 무작위), Inverter, Condition, StatCondition, Action이 있다. `SelectAbility-StandardShot`, `IsAbilityAvailable-...`처럼 접미사로 특정 능력에 묶는다. 예: `TryKillShot`은 Sequence, `AdventRedFallbackAction`은 Selector로 `RandOverwatch75` 다음 `DoCower`를 자식으로 둔다. 확인한 파일은 모드 Long War of the Chosen의 설정이며 본편 형식을 그대로 확장한 것이다(값은 모드가 바꾼 것일 수 있음). — [LWOTC XComAI.ini](https://raw.githubusercontent.com/long-war-2/lwotc/master/LongWarOfTheChosen/Config/XComAI.ini)
- (2) `[리버스]` 대상 점수: 점수 노드를 이어 붙여 누적 합을 낸다. `TargetScoreHitChance`, `TargetScoreHealth` 같은 기본 점수 노드와 고정 값을 더하는 `AddToTargetScore_N`이 있다. 측면을 잡은 대상에 가산점을 주는 `ScoreTargetIfFlanked ... AddToTargetScore_50`이 있고(LWOTC에서는 방패 없는 대상일 때만), LWOTC는 명중 0%인 사격에 −1000을 주는 노드를 더했다. — [LWOTC XComAI.ini](https://raw.githubusercontent.com/long-war-2/lwotc/master/LongWarOfTheChosen/Config/XComAI.ini)
- (2) `[리버스]` 이동 목적지: 이름 붙은 가중치 프로필(`m_arrMoveWeightProfile`)을 쓴다. 필드는 `fCoverWeight`, `fDistanceWeight`, `fFlankingWeight`, `fEnemyVisWeight`, `fAllyVisWeight`, `fCloseModifier`, `fFarModifier`. 예: `SniperMove`는 엄폐 0.0, 거리 1.0, 측면 0.0. 엄폐 점수 상수로 `CALC_NO_COVER_FACTOR=-6.0f`, `CALC_FULL_COVER_FACTOR=4.0f`가 있다. — [LWOTC XComAI.ini](https://raw.githubusercontent.com/long-war-2/lwotc/master/LongWarOfTheChosen/Config/XComAI.ini)
- (4) `[리버스]` 난이도별 "최대 교전 적 수": Rookie 4, Veteran 6, Commander 6, Legend 제한 없음(본편, 설정 파일에서 뽑았다고 밝힌 위키). 숨은 명중 보조는 Rookie 큼, Veteran 조금, Commander 약간, Legend 없음. 그 밖의 차이는 체력·비용·연구 시간·강한 적의 등장 시기다. LWOTC 설정에는 `MaxEngagedEnemies[0] = 12 ; Rookie`, 다른 난이도는 −1(제한 없음)로 적혀 있다. — [UFOpaedia: Difficulty (XCOM2)](https://ufopaedia.org/index.php/Difficulty_(XCOM2)), [LWOTC XComAI.ini](https://raw.githubusercontent.com/long-war-2/lwotc/master/LongWarOfTheChosen/Config/XComAI.ini)
- (6) `[발표 보도]` Jake Solomon은 낮은 난이도에서 표시된 명중률을 플레이어에게 유리하게 손보는 장치가 여럿 있다고 말했다. 이유는 표시된 숫자에 대한 플레이어의 심리적 느낌에 맞추려는 것이고, 85% 사격을 여러 번 빗나가면 게임이 벌주는 것처럼 느껴지기 때문이라고 했다. 속편의 중심 목표로는 "예측 불가능성"을 들었고 그 대가로 경험이 고르지 않게 되는 것을 받아들여야 한다고 했다. — [Game Developer(2016-03-01)](https://www.gamedeveloper.com/design/jake-solomon-explains-the-careful-use-of-randomness-in-i-xcom-2-i-)
- 미확인: "본편 AI는 다른 쏠 대상이 없을 때가 아니면 공황 상태 유닛을 노리지 않는다", "빗나갈 때마다 숨은 명중 보너스가 쌓인다(난이도별 수치)"는 서술은 Steam·포럼 글의 검색 요약에서만 보았고 글끼리 수치도 엇갈린다. r/xcom2mods의 AI.ini 안내서(본편 DefaultAI.ini에 Firaxis 개발자 주석이 들어 있다고 소개)는 미러가 열리지 않았다.
- 옮겨 쓸 점(추론): 난이도를 "AI를 멍청하게"가 아니라 "한 번에 교전하는 적의 수 제한"으로 내린 것은 계획 AI의 평가식을 건드리지 않고 난이도를 만드는 방법이다. 능력 선택은 트리(조건 우선순위), 대상은 점수 누적, 이동은 가중치 프로필로 셋을 서로 다른 장치로 나눈 구조는 "성향 프리셋 = 이동 프로필 + 대상 점수 보정"으로 옮겨 볼 수 있다. 마지막 자식으로 두는 폴백(경계 75% 아니면 웅크림)은 할 일이 없을 때의 기본 행동을 명시하는 예다.

#### Gears Tactics(2020)

출처는 `[분석]`(1차 발표 기반)이다. Tommy Thompson(AI and Games)의 Game Developer 글(2021-04-29)이며, Splash Damage의 리드 AI 프로그래머 Matthias Siemonsmeier가 Unreal Fest Online 2020에서 한 강연 "Make It Fast: Simultaneous AI Actions in Gears Tactics"를 바탕으로 한다.

- (1) 세 층 구조: (a) 유닛 AI — 로커스트마다 종류와 특성에 맞춘 행동 트리로 자기 행동 포인트를 쓰며 다른 유닛은 고려하지 않는다. (b) 목표 플래너 — 레벨 마크업으로 맵 단위 목표(거점 점령, 엄폐한 플레이어 몰아내기, 아군 치료·버프)를 정하고 역할을 배정한다(척탄병은 측면으로, Kantus는 버프할 아군 고르기). (c) 전술 플래너 — 고른 행동들의 실행 순서를 정한다. — [Game Developer](https://gamedeveloper.com/design/how-ai-helps-achieve-tactical-clarity-in-gears-tactics)
- (3) 행동 순서: 유닛 하나의 행동 묶음은 고정된 순서지만 다른 유닛의 묶음과 끼워 넣을 수 있다(부분 순서 계획). 한 유닛의 행동이 다른 유닛 행동의 전제 조건을 깨는 것을 "위협"으로 잡는다. 예: 두 드론이 같은 엄폐물을 노리면 뒤 드론이 먼저 엄폐물을 차지하고 앞 드론이 그 뒤에 움직이도록 순서를 잡는다. — [Game Developer](https://gamedeveloper.com/design/how-ai-helps-achieve-tactical-clarity-in-gears-tactics)
- (3) 동시 행동: Combo Move Analyser가 행동을 합치고 재배열해 병렬로 실행되는 "콤보 무브"를 만든다(Wretch 무리가 함께 달림, 드론 분대가 함께 엄폐로 전진, 한 대상 집중 사격). 계획은 실행과 나란히 돌아가며, 1분 넘게 걸릴 턴이 30초 안에 끝난다고 글은 적는다. — [Game Developer](https://gamedeveloper.com/design/how-ai-helps-achieve-tactical-clarity-in-gears-tactics)
- (3) 끼어들기 처리: 플레이어의 경계 사격(overwatch)·지뢰·엄폐물 파괴가 계획을 끊으면 가능한 끼어들기를 미리 다 예측하지 않고, 행동 포인트가 남은 영향받은 유닛만 다시 계획한다. — [Game Developer](https://gamedeveloper.com/design/how-ai-helps-achieve-tactical-clarity-in-gears-tactics)
- (6) 설계 의도: "전술적 명료성(Tactical Clarity)"이 설계 기둥이다. 플레이어가 적 턴마다 공격이 어디서 오고 유닛이 어떻게 움직이며 가장 큰 위협이 무엇인지 따라갈 수 있어야 한다. 유닛을 콤보로 묶으면 카메라 이동이 줄어든다. 명령을 내리는 것처럼 보이는 "지휘관" 연출은 근처 유닛에 애니메이션만 입힌 것으로 실제 조율과는 무관하다. — [Game Developer](https://gamedeveloper.com/design/how-ai-helps-achieve-tactical-clarity-in-gears-tactics)
- 강연 소개문(검색 목록에서 확인, 본문 미열람): 빠른 적 턴, 플레이어가 알아볼 수 있는 명료함, 많은 처치 수, 어렵지만 풀 수 있는 도전을 목표로 한 AI라고 소개한다. — [Unreal Engine 포럼의 강연 안내](https://forums.unrealengine.com/t/talks-and-demos-make-it-fast-simultaneous-ai-actions-in-gears-tactics-unreal-fest-online-2020/610548)
- 옮겨 쓸 점(추론): 이번에 조사한 상용 게임 가운데 "여러 유닛의 실행 순서"를 명시적인 계획 문제(전제 조건 충돌 = 위협)로 다룬 유일한 사례다. 빔 탐색으로 뽑은 여러 유닛 계획을 실행 순서로 풀 때 "같은 칸·같은 대상을 두고 생기는 전제 조건 충돌"을 검사하는 것과, 기믹이나 반응 행동으로 계획이 깨졌을 때 "남은 유닛만 다시 계획"하는 것이 그대로 대응한다. 적 의도 표시는 Gears의 명료성 기둥과 같은 목표(적 턴을 읽을 수 있게)를 턴 전에 달성하는 방법이라고 설명할 수 있다.

#### Mario + Rabbids Kingdom Battle(2017) / Sparks of Hope(2022)

- 적 AI의 의사결정 구조를 다룬 발표·글은 찾지 못했다. 찾은 GDC 발표는 애니메이션 파이프라인(GDC 2018)과 절차적 전투 생성(GDC 2023)이다.
- 미확인: GDC 2023 발표 소개 글에 "제한된 적 아키타입 묶음으로 적 목록을 만들었고 전투 의도(battle intention) 50개를 만들어 각 항목을 무작위로 두거나 레벨 디자이너가 정하게 했다"는 내용이 있다는 것은 검색 요약에서만 보았다. 이것은 적의 판단이 아니라 조우 구성에 관한 것이다. — [Ubisoft News](https://news.ubisoft.com/en-us/article/3NxX4lLLU7pkebcFDaoOen/gdc-2023-how-mario-rabbids-sparks-of-hope-improved-procedural-generation-with-layered-battles)

#### Marvel's Midnight Suns(2022)

- (4)(6) `[발표 보도]` Jake Solomon은 이 게임이 플레이어를 아래로 누르는 압력을 피한다고 말했다. 영웅은 거의 빗나가지 않고, 도전은 피해·제어·지원 능력을 최대로 쓰는 데서 나온다. 가장 높은 난이도들은 "점점 더 큰 샌드백"을 세우는 방식으로 만든다. XCOM은 영구 사망과 확률 명중 때문에 선택에 무게가 있었고, Midnight Suns는 능력 사용은 확실하게 하되 무작위는 카드 뽑기에 두었다. — [Game Developer(Bryant Francis, 2022-12-02)](https://gamedeveloper.com/design/design-lessons-from-the-making-of-marvel-s-midnight-suns)
- 미확인: "플레이어가 전장의 우월한 쪽이고 적이 플레이어를 두려워하게 하려고 엄폐 메커닉을 뺐다"는 Firaxis의 설명은 검색 요약에서만 보았다. — [Unreal Engine 개발자 인터뷰](https://www.unrealengine.com/en-US/developer-interviews/firaxis-games-talks-about-designing-and-developing-the-superhero-tactical-experience-of-marvel-s-midnight-suns)
- 옮겨 쓸 점(추론): 난이도를 AI의 영리함이 아니라 적의 체력·수("더 큰 샌드백")로 올린 사례다. 룰 기반 AI와 LLM AI를 "더 똑똑한가"만으로 비교하지 말고 플레이어가 느끼는 압력의 종류로도 비교할 수 있다는 근거로 쓸 수 있다.

### Inferences

- 서구권 세 사례(XCOM EU, XCOM 2, Gears Tactics)는 모두 "유닛 하나의 판단"은 단순한 점수·트리로 두고, 차별화는 종족·유닛 종류별 가중치와 그 위의 조율 층(Gears)이나 조우 제한(XCOM 2의 교전 수 제한)으로 만든다.
- XCOM 계열에서 "난이도"는 AI 판단 품질보다 플레이어 쪽 보정(명중 보조)과 동시에 싸우는 적의 수로 조절된다. 확인한 자료 안에서는 난이도에 따라 평가 가중치를 바꾼다는 증거가 없다.
- XCOM EU의 능력 선택이 가중 무작위라면(MCV 보도), 같은 상황에서도 행동이 달라지므로 "의도 표시"와는 잘 맞지 않는 설계다. 의도를 미리 보여 주는 게임들(Into the Breach, Slay the Spire)은 표시 시점에 무작위를 끝내 놓는다.

### Gaps

- XCOM: Enemy Unknown의 GDC Vault 원본 영상·슬라이드는 열어 보지 않았다. 행동 묶음 수(17개라는 요약), 난이도별 차이, 의도적 제한은 확인하지 못했다.
- XCOM 2 본편 DefaultAI.ini 원문과 Firaxis 주석은 직접 확인하지 못했다(확인한 것은 모드 설정 파일). 본편의 대상 점수 수치는 따라서 미확정이다.
- Gears Tactics에서 유닛이 대상과 엄폐 위치를 어떻게 점수 매기는지, 난이도별 차이는 글에 없었다. Unreal Fest 강연 영상은 보지 않았다.
- Mario + Rabbids 두 작품과 Midnight Suns의 적 AI 판단 규칙, Midnight Suns가 적의 다음 대상을 화면에 표시하는 방식에 관한 자료는 찾지 못했다.
- AI and Games(Tommy Thompson)의 XCOM 관련 글·영상은 검색에서 찾지 못했다.

## Into the Breach, Slay the Spire, Invisible Inc., Banner Saga, Battle Brothers, Darkest Dungeon처럼 "적의 다음 행동을 미리 보여 주는" 또는 단순 규칙으로 깊이를 만든 게임은 어떤 규칙을 쓰고, 개발자는 왜 그렇게 설계했다고 말했나?

### Takeaway

Into the Breach의 적 AI는 "칸마다 대상 점수(적 유닛 5, 건물 5, 아군 −2) + 별도의 위치 점수, 최고점들 가운데 무작위"라는 아주 단순한 탐욕 규칙이고 조율·앞수 읽기를 일부러 하지 않으며, 난이도는 최선 수를 고르는 빈도와 스폰 수로 조절한다 — 개발자들은 "모든 죽음이 내 탓으로 느껴지게" 하려고 적 공격을 전부 예고했다고 말한다. Slay the Spire(의도 아이콘 + 반복 제한 붙은 확률 패턴), Invisible, Inc.(6단계 경보를 UI로 예고), Battle Brothers(적 종류별 유틸리티 + 가중 무작위, 좀비는 일부러 멍청하게)도 "적을 최적으로 만들기"보다 "읽을 수 있고 종류마다 다르게"를 목표로 삼았다.

### Cited Findings

#### Into the Breach(2018)

- (1)(2) `[개발자 1차]` "Into the Breach AI"라는 제목의 공개 문서(작성자 이름·날짜 표기 없음, 본인을 "팀의 유일한 프로그래머"라고 밝힘)가 적 AI의 기본 절차를 적는다: ① 선택지 모으기 — 유닛이 갈 수 있는 모든 칸과 각 칸에서 무기가 겨눌 수 있는 모든 칸. ② 점수 매기기 — 맞히는 대상마다 점수. 대부분의 적은 적 유닛(플레이어 메크) 5점, 건물 5점, 아군 유닛 −2점을 쓴다. ③ 고르기 — 점수로 정렬해 최고점들 가운데 무작위로 고른다. — [Into the Breach AI 문서](https://docs.google.com/document/d/1OPRNzAVQNgPtP35HzhV2ZzEqE1eCdXbWA7lEZXDdMHQ/mobilebasic)
- (2) `[개발자 1차]` 위치 점수는 대상 점수에 그냥 더하지 않고 따로 둔다. 위치 점수가 음수면 그 선택지는 즉시 버린다(위험한 칸·이동). 대상 점수가 0보다 큰 선택지가 하나도 없으면 위치 점수로 순위를 매긴다. 근접 유닛은 아무것도 때릴 수 없을 때에만 적에게 가까이 가도록 가중한다. — [Into the Breach AI 문서](https://docs.google.com/document/d/1OPRNzAVQNgPtP35HzhV2ZzEqE1eCdXbWA7lEZXDdMHQ/mobilebasic)
- (2) `[개발자 1차]` 음의 가중을 주는 것: 위험한 칸(불, 구덩이, 다른 적의 공격이 떨어질 칸), 맵 가장자리(크게 감점하지만 위험을 피하려면 갈 수 있음), 같은 위치·같은 대상의 반복, 아군을 맞히는 공격. — [Into the Breach AI 문서](https://docs.google.com/document/d/1OPRNzAVQNgPtP35HzhV2ZzEqE1eCdXbWA7lEZXDdMHQ/mobilebasic)
- (3) `[개발자 1차]` 행동 순서와 조율: 적은 턴 대기열 순서로 하나씩 결정하고, 앞선 적이 겨눈 칸은 뒤의 적에게 "위험한 칸"으로 취급된다. 그 밖의 조율은 없다 — 다른 적과 협력하거나 공격을 분산하지 않고, 건물과 메크 사이에 공격을 배분하지 않고, 플레이어의 무기나 그 판이 풀 수 있는지를 따지지 않고, 체스 AI처럼 앞수를 계획하지 않는다. — [Into the Breach AI 문서](https://docs.google.com/document/d/1OPRNzAVQNgPtP35HzhV2ZzEqE1eCdXbWA7lEZXDdMHQ/mobilebasic)
- (4) `[개발자 1차]` 난이도: AI가 "두 번째로 좋은" 선택지들에서도 고를 수 있게 해 두고, 어려운 난이도일수록 최선 선택이 더 자주 나오게 한다. 가장 중요한 균형 도구는 스폰 관리다 — 게임이 칼날 위에 있어서 유닛 하나가 더 나오면 퍼즐이 풀 수 없게 되고, 플레이어가 적을 많이 잡으면 이후 스폰이 늘어난다. — [Into the Breach AI 문서](https://docs.google.com/document/d/1OPRNzAVQNgPtP35HzhV2ZzEqE1eCdXbWA7lEZXDdMHQ/mobilebasic)
- (6) `[개발자 1차]` 설계 이유: 걱정거리는 "어려움"이 아니라 "풀 수 없는 상태"다. 구현·유지·확장이 쉬운 단순한 해법을 선호하고 "충분히 좋은" 것을 목표로 했다. 어색한 구석·지형은 AI에게 피하는 법을 가르치기보다 손으로 만든 맵에서 없애는 편이 쉽다. — [Into the Breach AI 문서](https://docs.google.com/document/d/1OPRNzAVQNgPtP35HzhV2ZzEqE1eCdXbWA7lEZXDdMHQ/mobilebasic)
- (6) `[발표 보도]` Justin Ma: FTL의 경험에서 예고된 적 공격을 핵심 메커닉으로 삼았고, 모든 죽음이 플레이어 자신의 잘못으로 느껴지는 게임을 만들고 싶었다. 적 공격이 전부 예고되고 내 공격에 무작위가 없으면 게임이 퍼즐처럼 느껴진다. 적 하나가 더해지면 전투가 "재미있는 도전"에서 "완전히 불가능"으로 바뀐다. 약간 쉬운 쪽으로 기울어도 게임은 재미있다. — [Game Developer: Road to the IGF(Joel Couture, 2018-02-23)](https://gamedeveloper.com/game-platforms/road-to-the-igf-subset-games-i-into-the-breach-i-)
- (6) `[발표 보도]` Matthew Davis: 플레이어가 적을 항상 조작할(밀고 옮길) 수 있어야 하고, 옮길 수 없는 적은 막을 수 없는 힘이 된다. 메크만 노리게 했을 때는 메크가 걸어 나가면 그만이라 위협이 하찮았고, 적이 도시(건물)를 노리게 한 것이 핵심 메커닉에 맞았다. 플레이어 선택지가 거의 없어지는 건물 배치(대각선·L자)는 맵 설계에서 피한다. Justin Ma: 모든 상황에서 같은 선택이 답이면 플레이어는 결정 위계만 따르는 로봇이 된다. — [Game Developer: Reimagining failure(Alex Wiltshire, 2018-02-28)](https://gamedeveloper.com/design/reimagining-failure-in-strategy-game-design-in-i-into-the-breach-i-)
- `[발표 보도]` Matthew Davis의 GDC 2019 강연 영상이 공개되어 있다(초기 안부터 최종 밸런스까지의 설계 과정, 잘라 낸 콘텐츠, 무작위를 얼마나 쓸지). 소개 글에는 적 AI 내용이 없고 영상은 보지 않았다. — [Game Developer(2019-04-30)](https://gamedeveloper.com/design/video-how-subset-games-designed-i-into-the-breach-i-)
- 옮겨 쓸 점(추론): 의도 표시 기능이 있는 게임에서 적 AI가 얼마나 단순해도 되는지 보여 주는 가장 직접적인 근거다. 그대로 옮길 수 있는 장치: 위치 점수를 대상 점수와 따로 두고 음수면 탈락시키는 "거부권", 앞선 유닛이 겨눈 칸을 뒤 유닛의 위험 칸으로 넘기는 순차 처리(기믹 위험 예측과 같은 표에 넣을 수 있음), 반복 감점, 난이도를 "최선 수를 고르는 빈도"로 조절하는 것(빔 탐색에서는 상위 k개 계획 가운데 뽑는 확률로 대응). 반대로 이 게임이 일부러 안 한 것(조율, 앞수, 공격 분산)이 지금 만드는 계획 AI가 더하는 부분이므로, "의도를 보여 주는 게임에서 조율하는 적은 퍼즐을 풀 수 없게 만들 위험이 있다"는 경고도 같이 가져와야 한다.

#### Slay the Spire(2019, 얼리 액세스 2017)

- (6) `[발표 보도]`(Wikipedia가 Rock Paper Shotgun 2018-02-19 Alex Wiltshire 글을 인용) 처음에는 적의 다음 행동을 보여 주지 않았는데 영구 사망이 있는 로그라이크 성격과 잘 맞지 않았다. 그래서 대상을 골라 다음 행동을 미리 보는 "Next Turn" 방식을 만들었고, 뒤에 적의 다음 수를 아이콘으로 나타내는 "Intents" 방식으로 바뀌었다. Giovannetti는 숫자로 플레이어를 압도할까 걱정했지만 플레이테스트에서 숫자를 보여 주는 쪽이 더 몰입되고 기호 뜻을 외울 필요도 없다는 결과가 나왔다. — [Wikipedia: Slay the Spire](https://en.wikipedia.org/wiki/Slay_the_Spire); 원 기사는 접근이 막혀 직접 열지 못했다. [Rock Paper Shotgun](https://www.rockpapershotgun.com/why-revealing-all-is-the-secret-of-slay-the-spires-success)
- (1)(2) `[리버스]`(커뮤니티 위키) 적 하나의 패턴 예 — Jaw Worm: 수는 Chomp(공격 11), Bellow(힘 +3, 방어 6), Thrash(공격 7 + 방어 5). 첫 턴은 항상 Chomp. 그 뒤는 직전 수에 따라 확률이 달라진다 — Chomp 뒤 Bellow 59%/Thrash 41%, Bellow 뒤 Thrash 56%/Chomp 44%, Thrash 뒤 Bellow 45%/Thrash 30%/Chomp 25%, Thrash를 두 번 연속 썼으면 Bellow 64%/Chomp 36%. — [Slay the Spire Wiki: Jaw Worm](https://slaythespire.wiki.gg/wiki/Jaw_Worm)
- (4) `[리버스]` 난이도(Ascension)는 패턴이 아니라 수치를 올린다: Ascension 2 이상에서 Chomp 12·Bellow 힘 +4, Ascension 17 이상에서 Bellow 힘 +5·방어 9. — [Slay the Spire Wiki: Jaw Worm](https://slaythespire.wiki.gg/wiki/Jaw_Worm)
- (6) `[발표 보도]` Giovannetti: 서로 다른 전략을 저마다의 방식으로 시험하는 폭넓은 적들을 원했다. — [Game Developer: Road to the IGF(Joel Couture, 2020-01-22)](https://www.gamedeveloper.com/disciplines/road-to-the-igf-mega-crit-games-i-slay-the-spire-i-)
- 옮겨 쓸 점(추론): 카드 배틀이라 대상·칸 규칙은 옮길 것이 없다. 옮길 것은 두 가지다 — (a) 의도 표시는 아이콘만이 아니라 숫자(피해량)까지 보여 줄 때 반응이 더 좋았다는 플레이테스트 결과, (b) "같은 수를 연속으로 몇 번까지만"이라는 반복 제한을 확률 표에 넣어 예측 가능하면서도 단조롭지 않게 한 것.

#### Invisible, Inc.(2015)

- (2)(6) `[개발자 1차]` Klei의 테크니컬 디자이너 James Lantz가 쓴 글: 경보는 0~6단계이고 각 단계에 효과 없는 하위 눈금 5칸이 있어 5칸이 다 차야 단계가 바뀐다. 경보는 경비를 죽이거나 경비가 시체를 보면 오르고 매 턴 끝에도 오른다. 처음에는 20~30단계 경보를 시험했지만 UI가 불분명하고 결과가 무작위처럼 느껴졌다. 단계별 결과가 정해져 있다(예: 2단계에서 방화벽 +1, 3단계에서 순찰 하나가 더 건물에 들어옴). — [Game Developer: Game Design Deep Dive(James Lantz, 2015-06-01)](https://gamedeveloper.com/design/game-design-deep-dive-alarm-systems-in-klei-s-i-invisible-inc-i-)
- (6) `[개발자 1차]` 다음 경보 단계의 결과를 툴팁으로 미리 알려 주고, 세계관 설정·추가 UI·튜토리얼을 더해 경보가 플레이어에게 분명하고 예측 가능하게 했다. 이름도 "ALARM"에서 "SECURITY LEVEL"로 바꿨다. 그래도 많은 플레이어에게 불공평하게 느껴지는 문제는 다 풀지 못했다고 적는다. 경보의 목적은 X-COM·FTL·Spelunky 같은 시간 압박이고, 매 수가 흥미로운 맞바꿈이 되게 하며 영화 같은 긴장을 만드는 것이다. 압박이 중장기 계획에서 오므로 개별 시작 상황의 난도는 낮출 수 있었다. — [Game Developer: Game Design Deep Dive](https://gamedeveloper.com/design/game-design-deep-dive-alarm-systems-in-klei-s-i-invisible-inc-i-)
- `[개발자 1차]` 같은 저자의 GDC 2015 Independent Games Summit 강연 "Designing Procedural Stealth for Invisible Inc."가 있다(절차적 스텔스 설계의 구상부터 완성까지, 새 메커닉을 만들 때 만난 숨은 함정). 세션 소개만 확인했고 영상은 보지 않았다. — [GDC Vault](https://gdcvault.com/play/1021919/Designing-Procedural-Stealth-for-Invisible)
- (1)(2) `[분석]`(개발자가 아닌 블로거의 글) 경비는 의심하기 전까지 정해진 경로를 순찰하고, 소리는 항상 조사하며, 한번 의심하면 계속 의심 상태로 남아 엄폐물 뒤까지 뒤진다. 경비가 플레이어를 보고 외치면 같은 방의 근처 경비가 조사하러 돈다. 보안 단계는 내려가지 않는다. 플레이어는 자원을 써서 경비의 이동을 예측해 볼 수 있다. — [Game Developer 블로그(Brock Granger, 2019-02-05)](https://www.gamedeveloper.com/design/lesson-the-problems-of-modern-stealth-design-and-how-invisible-inc-solves-them)
- 옮겨 쓸 점(추론): 적 개체의 AI보다 "시간이 갈수록 오르는 압박을 단계로 끊고, 다음 단계에 무엇이 오는지 미리 알려 준다"는 예고 방식이 옮길 점이다. 환경 기믹의 위험 예고(다음 턴에 무엇이 터지는가)를 UI로 보여 줄 때 단계 수를 적게(6단계) 잡고 다음 한 단계만 알려 준 결정, 그리고 그렇게 해도 "불공평하다"는 반응이 남았다는 솔직한 기록이 참고가 된다.

#### Battle Brothers(2017, 얼리 액세스 2015)

- (1) `[개발자 1차]` 개발 블로그 #27(Rap, 2014-09-24): AI는 상대 유틸리티를 쓰는 유틸리티 기반이다. 적 종류마다 가능한 행동(behavior)이 여럿 있고 현재 상황에서 각 행동의 유틸리티 점수를 낸다. 해골 병사 예시에서 Chop 3, Split Shield 9, Shieldwall 5. 유틸리티가 2 이하인 행동은 버리고, 남은 것에서 가중 무작위로 하나를 고른다(높을수록 잘 뽑히지만 남은 것은 무엇이든 뽑힐 수 있음). 그래서 AI 행동에 늘 예측 못 할 요소가 남는다고 적는다. — [Battle Brothers Dev Blog #27](https://battlebrothersgame.com/?p=1150)
- (2) `[개발자 1차]` 점수의 재료: Chop은 명중률과 피해가 높을수록 오른다. Split Shield는 상대를 맞히기 어렵고 상대 방패가 낡았을수록 오른다. Shieldwall은 지형이 불리하거나 수적으로 밀릴 때 오른다. 해골은 지형과 높이 이점을 고려하고, 화살을 맞거나 수적으로 밀리면 방패벽을 치고, 돌격하지 않고 방어하기 좋은 자리를 지키기도 한다. — [Battle Brothers Dev Blog #27](https://battlebrothersgame.com/?p=1150)
- (6) `[개발자 1차]` 설계 의도: 적이 능력치 몇 개로만 달라지는 것을 원하지 않았고, 고유 스킬과 AI 행동으로 구별되게 했다. 게임 세계 안에서 그 존재에 어울리는 행동을 흉내 내는 "시뮬레이션주의" 접근이다. 좀비는 일부러 AI를 깎았다 — 늪에 빠졌든 높이가 불리하든 수적으로 밀리든 신경 쓰지 않는다. 고블린은 매복과 치고 빠지기를 좋아하고 해골은 매복이나 긴 우회 기동을 하지 않는다. — [Battle Brothers Dev Blog #27](https://battlebrothersgame.com/?p=1150)
- (2)(6) `[개발자 1차]` 개발 블로그 #44(Jaysen, 2015-07-02): 언데드가 아닌 적은 이길 수 없다고 판단하면 전장을 떠날 수 있다. 판단 재료는 살아 있는 아군 수, 이미 쓰러진 수, 남은 플레이어 병력 수다. 플레이어처럼 맵 가장자리까지 가야 빠져나가므로 플레이어가 가로막을 수 있다. 수적으로 밀려도 처음부터 도망치지는 않고, 후퇴는 마지막 남은 몇몇을 위한 것이다. 이유는 숲 맵에서 마지막 적을 쫓아다니는 것이 재미없었고 세계관에도 맞기 때문이다. 임계값은 아직 조정 중이라고 적었다. — [Battle Brothers Dev Blog #44](https://battlebrothersgame.com/dev-blog-44-retreating-enemies)
- 옮겨 쓸 점(추론): "적 종류마다 행동 묶음과 점수 재료를 다르게"는 성향 프리셋과 같은 목적이고, 개발자가 그 목적을 "최적 플레이"가 아니라 "종류마다 다르게 느껴지게"라고 분명히 적었다는 점이 발표용 근거가 된다. 낮은 점수 잘라내기(2 이하 탈락) 뒤 가중 무작위는 빔 탐색 결과에서 계획을 뽑을 때 다양성을 주는 방법으로 대응한다. 겁 성향의 후퇴는 "처음부터가 아니라 마지막 몇 명일 때만"으로 묶어 지루한 추격전을 피한 사례다.

#### Banner Saga(2014)

- 적 AI의 판단 규칙을 다룬 개발자 자료나 리버스 문서를 찾지 못했다.
- 미확인: 검색 요약에 따르면 이 게임은 선공 수치 없이 양쪽이 유닛 수와 무관하게 한 번씩 번갈아 행동하고, 한쪽이 한 명만 남으면 상대가 살아 있는 유닛 수만큼 연달아 행동하는 "Pillage" 상태가 된다. Steam 토론 글은 AI가 플레이어 유닛을 하나씩 집중 공격해 죽이는데 그것이 오히려 플레이어에게 턴 이득을 준다고 주장한다. 리뷰와 포럼 글이며 본문은 열지 않았다. — [GameBanshee 리뷰](https://gamebanshee.com/4w9h), [Steam 토론](https://steamcommunity.com/app/237990/discussions/0/627456486625549149)

#### Darkest Dungeon(2016)

- 적 AI(몬스터 "brain") 규칙을 다룬 문서를 열어 확인하지 못했다. 검색에서 나온 공식 문서는 Darkest Dungeon 2의 모더 가이드(2025-06-13 갱신)였고 몬스터의 스킬·대상 선택에 관한 내용이 없었다. — [DD2 Modder Guide](https://docs.google.com/document/d/1ga3FNrL3eGDRMFekLx9-RKhTDLMxPO603XzXcZa8O78/mobilebasic)
- 미확인: 한 모드의 설명에 "몬스터 AI 전부가 base.monster_brains.json 파일 하나에 들어 있다"고 적혀 있다는 것은 검색 요약에서만 보았다(1편). — [Nexus Mods 모드 문서](https://www.nexusmods.com/darkestdungeon/mods/179?tab=docs)

### Inferences

- 의도를 미리 보여 주는 게임일수록 적 개체의 판단은 단순하고(Into the Breach: 조율·앞수 없음, Slay the Spire: 확률 패턴), 깊이는 조우 구성(스폰 수, 적 조합)과 플레이어의 대응 수단에서 나온다. 개발자들이 든 이유도 "공정하게 느껴지게"(Subset), "정보가 있어야 결정이 의미 있다"(Mega Crit), "분명하고 예측 가능하게"(Klei)로 같은 방향이다.
- Into the Breach 문서의 경고("문제는 어려움이 아니라 풀 수 없음")는 의도 표시 + 조율하는 적 AI 조합에 직접 해당한다. 여러 유닛을 한꺼번에 최적화하는 계획 AI는 플레이어가 한 턴에 막을 수 없는 조합을 만들 수 있으므로, 강도 조절 수단(최선 계획을 고르는 빈도, 한 턴에 위협하는 유닛 수 상한 같은 것)이 따로 필요할 수 있다.
- 무작위의 위치가 게임마다 다르다. Into the Breach와 Slay the Spire는 "무엇을 할지"를 무작위로 뽑되 플레이어 턴 전에 확정해 보여 주고, Battle Brothers와 XCOM EU는 실행 순간에 가중 무작위로 뽑는다. 의도 표시를 하려면 앞쪽 방식이어야 한다.
- "Into the Breach AI" 문서의 작성자는 Subset Games의 프로그래머 Matthew Davis로 보이지만(팀의 유일한 프로그래머라는 자기소개, Game Developer 기사가 Davis를 공동 디자이너 겸 프로그래머로 소개), 문서에 이름이 없어 단정할 수 없다.

### Gaps

- Banner Saga와 Darkest Dungeon은 확인된 AI 규칙 자료가 없다. Darkest Dungeon 1편의 몬스터 brain 파일 형식은 게임 데이터 파일을 직접 보아야 확인할 수 있다.
- Slay the Spire의 의도 표시 도입 경위는 Wikipedia를 거쳐 확인했고 원 기사(Rock Paper Shotgun)는 열지 못했다. GDC 2019의 Giovannetti 강연은 확인하지 않았다.
- Invisible, Inc. 경비 개체의 상태(순찰·조사·추적) 규칙은 개발자 자료가 아니라 블로거 분석으로만 확인했다. Klei 포럼의 관련 글은 403으로 열지 못했다.
- Battle Brothers 개발 블로그의 AI 글은 "Part 1"이고 Part 2는 찾지 못했다. 여러 유닛의 조율(전략 층)이 있는지는 이 글에 없었다.
- Into the Breach에서 "예고할 공격을 고르는 시점"과 "예고 뒤 플레이어가 적을 밀었을 때의 재계산 없음" 같은 세부는 문서 요약에 없었다. GDC 2019 강연 영상은 보지 않았다.

## 여러 게임에 공통으로 나타나는 규칙 패턴은 무엇이고, 게임마다 다른 점은 무엇인가?

### Takeaway

확인된 사례들에 공통인 뼈대는 "칸 점수 + 행동 점수(처치 보너스, 기대 피해, 반격·위험 감점)의 가중 합을 유닛 하나씩 한 턴만 본다"는 것이고, 성격·종족·역할은 거의 예외 없이 가중치 묶음(줄·프로필·계수)을 바꿔서 만든다. 갈리는 지점은 고르는 방식(최고점 대 가중 무작위 대 사전식 우선순위), 유닛 사이 조율의 유무(대부분 없음, Gears Tactics만 명시적 순서 계획), 난이도를 어디서 조절하는가(평가식이 아니라 조우·보정·선택 빈도)다.

### Cited Findings

#### 공통 패턴

- 두 단 구조("할 수 있는 행동을 먼저, 없으면 이동"): GBA Fire Emblem은 AI1(행동)이 실패하면 AI2(이동)로 넘어간다 — [FEUniverse](https://feuniverse.us/t/fe7-the-official-ai-documentation-thread/348). FEH는 보조 → 공격 → 보조 → 이동 단계를 돈다 — [FEH Text Guide](https://vervefeh.github.io/FEH-AI/textguide.html). Battle for Wesnoth(오픈소스)의 기본 AI는 후보 행동마다 고정 점수가 있어 전투(100,000)가 목표 지점으로 이동(20,000)보다 항상 먼저다 — [Wesnoth RCA AI](https://wiki.wesnoth.org/RCA_AI). XCOM EU는 반대로 이동을 먼저, 능력을 다음에 본다 — [MCV/DEVELOP](https://mcvuk.com/development-news/gdc-13-inside-x-coms-hidden-movement/).
- 처치 가능한 대상 우선: Fire Emblem TP는 처치 시 50점 고정으로 비처치 상한 40보다 크다 — [FEUniverse](https://feuniverse.us/t/fe7-the-official-ai-documentation-thread/348). FEH는 전투 결과(승 > 무 > 패)가 첫 번째 기준이다 — [FEH Glossary](https://vervefeh.github.io/FEH-AI/glossary.html). XCOM 2 설정에는 `TryKillShot` 시퀀스가 있다 — [LWOTC XComAI.ini](https://raw.githubusercontent.com/long-war-2/lwotc/master/LongWarOfTheChosen/Config/XComAI.ini). Tactics Ogre: Reborn은 빈사 적 리더 주변 칸을 높게 치는 맵이 있다 — [4Gamer](https://www.4gamer.net/games/647/G064793/20230829045/).
- 반격·받는 피해를 같은 단위로 감점: Fire Emblem TP [5]항(반격 기대 피해를 빼고, 반격 없으면 +10) — [FEUniverse](https://feuniverse.us/t/fe7-the-official-ai-documentation-thread/348). FEH 피해 비 = 3×가한 피해 − 받은 피해 — [FEH Glossary](https://vervefeh.github.io/FEH-AI/glossary.html). Tactics Ogre: Reborn은 반격으로 받는 피해에 계수를 곱해 액션 점수에 넣는다 — [4Gamer](https://www.4gamer.net/games/647/G064793/20230829045/). Wesnoth는 점수의 음수 기여 전부에 (1 − aggression)을 곱한다(기본 aggression 0.4, 1이면 음수 기여가 사라짐) — [Wesnoth AiWML](https://wiki.wesnoth.org/AiWML).
- 약한 대상 노림: Fire Emblem TP [1]항(20 − 대상 잔여 HP) — [FEUniverse](https://feuniverse.us/t/fe7-the-official-ai-documentation-thread/348). XCOM 2에는 대상 체력 점수 노드(`TargetScoreHealth`)가 있다 — [LWOTC XComAI.ini](https://raw.githubusercontent.com/long-war-2/lwotc/master/LongWarOfTheChosen/Config/XComAI.ini).
- 위험한 칸 회피(위협 범위·기믹): Tactics Ogre: Reborn의 근접·원거리 피해 위험도 맵 — [GameBusiness.jp](https://www.gamebusiness.jp/article/2023/09/04/22168.html). FEH의 "적 위협이 가장 적은 칸" 기준 — [FEH Glossary](https://vervefeh.github.io/FEH-AI/glossary.html). Fire Emblem TP [6]항(적 사정권 벌점) — [FEUniverse](https://feuniverse.us/t/fe7-the-official-ai-documentation-thread/348). Into the Breach는 불·구덩이·다른 적의 공격 칸을 음수 위치 점수로 두고 음수면 탈락시킨다 — [Into the Breach AI 문서](https://docs.google.com/document/d/1OPRNzAVQNgPtP35HzhV2ZzEqE1eCdXbWA7lEZXDdMHQ/mobilebasic). XCOM 2의 엄폐 계수(무엄폐 −6.0, 완전 엄폐 4.0) — [LWOTC XComAI.ini](https://raw.githubusercontent.com/long-war-2/lwotc/master/LongWarOfTheChosen/Config/XComAI.ini).
- 성격·역할 = 가중치 묶음: Fire Emblem의 AI3가 TP 보정 표의 줄을 고른다(표준/보스/생존 우선/궁병) — [FEUniverse #181](https://feuniverse.us/t/fe7-the-official-ai-documentation-thread/348/181). Tactics Ogre: Reborn의 평가 파라미터 계수(반격 계수 0 = 겁 없는 유닛) — [4Gamer](https://www.4gamer.net/games/647/G064793/20230829045/). XCOM 2의 이동 가중치 프로필 — [LWOTC XComAI.ini](https://raw.githubusercontent.com/long-war-2/lwotc/master/LongWarOfTheChosen/Config/XComAI.ini). XCOM EU의 종족별 편향 — [GameBusiness.jp](https://www.gamebusiness.jp/article/2013/04/01/7776.html). Battle Brothers의 적 종류별 행동 묶음 — [Dev Blog #27](https://battlebrothersgame.com/?p=1150). Wesnoth의 aggression(기본 0.4)·caution(기본 0.25)·retreat_factor(기본 0.25, 대략 이 HP 비율에서 다친 유닛이 물러남) — [Wesnoth AiWML](https://wiki.wesnoth.org/AiWML).
- 행동 유형(대기·반응·돌격·사수): GBA Fire Emblem의 AI2 0x06(이동력×2 범위에 적이 들어오면 돌격으로 전환), AI1 0x03(이동 없이 행동), AI2 0x00(적에게 이동) — [FEUniverse](https://feuniverse.us/t/fe7-the-official-ai-documentation-thread/348). Battle Brothers의 해골은 돌격 대신 방어하기 좋은 자리를 지키기도 한다 — [Dev Blog #27](https://battlebrothersgame.com/?p=1150).
- 다쳤을 때 물러남(임계값): Fire Emblem AI3 회복 모드(진입/해제 임계값이 다름) — [FEUniverse](https://feuniverse.us/t/fe7-the-official-ai-documentation-thread/348). Wesnoth의 다친 유닛 후퇴 후보 행동(점수 192,000으로 전투보다 높음)과 retreat_factor — [Wesnoth RCA AI](https://wiki.wesnoth.org/RCA_AI), [Wesnoth AiWML](https://wiki.wesnoth.org/AiWML). Battle Brothers는 마지막 생존자만 후퇴 — [Dev Blog #44](https://battlebrothersgame.com/dev-blog-44-retreating-enemies).
- 시나리오 예외를 덮어쓰는 층: Tactics Ogre: Reborn의 갬빗(특정 네임드끼리만 싸움, 포로는 도망만) — [4Gamer](https://www.4gamer.net/games/647/G064793/20230829045/). GBA Fire Emblem의 특정 캐릭터 공격 금지·전용 AI1 값과 장별 아이템 금지 배열 — [FEUniverse](https://feuniverse.us/t/fe7-the-official-ai-documentation-thread/348).
- 한 턴만 본다(앞수 없음): Tactics Ogre: Reborn — [4Gamer](https://www.4gamer.net/games/647/G064793/20230829045/). Into the Breach — [Into the Breach AI 문서](https://docs.google.com/document/d/1OPRNzAVQNgPtP35HzhV2ZzEqE1eCdXbWA7lEZXDdMHQ/mobilebasic). Commander Wars(팬 클론)도 미래 상태를 시뮬레이션하지 않는다 — [Commander Wars AI Concepts](https://github-wiki-see.page/m/Robosturm/Commander_Wars/wiki/AI-Concepts).

#### 게임마다 다른 점

- 고르는 방식: 최고점 선택(Tactics Ogre: Reborn — [4Gamer](https://www.4gamer.net/games/647/G064793/20230829045/), GBA Fire Emblem TP — [FEUniverse](https://feuniverse.us/t/fe7-the-official-ai-documentation-thread/348)) / 사전식 우선순위와 고정 동점 깨기(FEH — [FEH Glossary](https://vervefeh.github.io/FEH-AI/glossary.html)) / 최고점들 가운데 무작위, 쉬운 난이도에서는 차선도 섞음(Into the Breach — [AI 문서](https://docs.google.com/document/d/1OPRNzAVQNgPtP35HzhV2ZzEqE1eCdXbWA7lEZXDdMHQ/mobilebasic)) / 낮은 점수 탈락 뒤 가중 무작위(Battle Brothers — [Dev Blog #27](https://battlebrothersgame.com/?p=1150)) / 행동 자체에 확률을 붙임(GBA Fire Emblem AI1 0x01·0x02의 80%·50% — [FEUniverse](https://feuniverse.us/t/fe7-the-official-ai-documentation-thread/348)) / 직전 수에 따른 확률 표(Slay the Spire — [Wiki](https://slaythespire.wiki.gg/wiki/Jaw_Worm)).
- 여러 유닛의 순서와 조율: 유닛 하나씩 따로 판단하고 조율 없음(Tactics Ogre: Reborn — [4Gamer](https://www.4gamer.net/games/647/G064793/20230829045/), Into the Breach는 앞 유닛이 겨눈 칸만 뒤 유닛에 넘김 — [AI 문서](https://docs.google.com/document/d/1OPRNzAVQNgPtP35HzhV2ZzEqE1eCdXbWA7lEZXDdMHQ/mobilebasic)) / 가장 좋은 결과를 낼 유닛부터, 행동마다 재평가(FEH — [FEH Glossary](https://vervefeh.github.io/FEH-AI/glossary.html), Wesnoth도 행동 하나마다 후보를 다시 평가 — [Wesnoth RCA AI](https://wiki.wesnoth.org/RCA_AI)) / 일 종류 순서(점령 → 간접 → 직접, Commander Wars — [AI Concepts](https://github-wiki-see.page/m/Robosturm/Commander_Wars/wiki/AI-Concepts)) / 목표 플래너 + 부분 순서 계획으로 실행 순서를 정하고 전제 조건 충돌을 해소(Gears Tactics — [Game Developer](https://gamedeveloper.com/design/how-ai-helps-achieve-tactical-clarity-in-gears-tactics)).
- 난이도를 조절하는 곳: 최선 수를 고르는 빈도와 스폰 수(Into the Breach — [AI 문서](https://docs.google.com/document/d/1OPRNzAVQNgPtP35HzhV2ZzEqE1eCdXbWA7lEZXDdMHQ/mobilebasic)) / 동시 교전 적 수 상한과 플레이어 명중 보조(XCOM 2 — [UFOpaedia](https://ufopaedia.org/index.php/Difficulty_(XCOM2)), [Game Developer](https://www.gamedeveloper.com/design/jake-solomon-explains-the-careful-use-of-randomness-in-i-xcom-2-i-)) / 적의 수치(Slay the Spire Ascension — [Wiki](https://slaythespire.wiki.gg/wiki/Jaw_Worm)) / 더 큰 샌드백(Midnight Suns — [Game Developer](https://gamedeveloper.com/design/design-lessons-from-the-making-of-marvel-s-midnight-suns)). 확인한 자료 안에서 "난이도에 따라 평가 가중치 자체를 바꾼다"고 밝힌 게임은 없었다.
- 플레이어에게 보여 주는 것: 다음 턴의 공격 칸 전부(Into the Breach — [Game Developer](https://gamedeveloper.com/game-platforms/road-to-the-igf-subset-games-i-into-the-breach-i-)) / 다음 수의 종류와 숫자(Slay the Spire — [Wikipedia](https://en.wikipedia.org/wiki/Slay_the_Spire)) / 다음 경보 단계의 결과(Invisible, Inc. — [Game Developer](https://gamedeveloper.com/design/game-design-deep-dive-alarm-systems-in-klei-s-i-invisible-inc-i-)) / 미리 보여 주지는 않지만 적 턴 실행을 따라가기 쉽게 묶음(Gears Tactics — [Game Developer](https://gamedeveloper.com/design/how-ai-helps-achieve-tactical-clarity-in-gears-tactics)).
- 설계 의도의 표현: 공정함과 "내 탓"(Into the Breach — [Game Developer](https://gamedeveloper.com/game-platforms/road-to-the-igf-subset-games-i-into-the-breach-i-)) / 종류마다 다르게 느껴지게, 세계관에 맞게, 일부는 일부러 멍청하게(Battle Brothers — [Dev Blog #27](https://battlebrothersgame.com/?p=1150)) / 종족 개성과 원작의 느낌(XCOM EU — [GameBusiness.jp](https://www.gamebusiness.jp/article/2013/04/01/7776.html)) / 적 턴의 명료함과 빠르기(Gears Tactics — [Game Developer](https://gamedeveloper.com/design/how-ai-helps-achieve-tactical-clarity-in-gears-tactics)) / 벌주는 느낌을 피하려는 숨은 보정(XCOM 2 — [Game Developer](https://www.gamedeveloper.com/design/jake-solomon-explains-the-careful-use-of-randomness-in-i-xcom-2-i-)).

#### 보조 사례(상용 대작이 아니거나 인접 사례)

- Battle for Wesnoth(오픈소스, 헥스 기반 진영 턴제): 기본 AI(RCA AI)는 후보 행동 목록의 점수를 매 행동마다 다시 내어 최고점 후보를 실행하고, 유효한 행동이 없어질 때까지 되풀이한다. 후보와 기본 점수는 다친 유닛 후퇴 192,000, 독 퍼뜨리기 190,000, 모병 180,000, 전투 100,000, 치유사 배치 96,000, 마을 60,000, 목표로 이동 20,000, 아무 적에게나 이동 1,000 등이다. 목표 이동의 대상 점수는 기본 가치(적 리더 3, 마을 1), 가는 이동 비용, 가는 길에 유닛이 위험에 노출되는지를 반영한다. — [Wesnoth RCA AI](https://wiki.wesnoth.org/RCA_AI)
- Heralds of the Order(인디, Archean Games 개발 블로그, 2019년경): 유틸리티 방식으로 행동마다 0~1 정규화 점수를 내고 배수로 선호를 조절한다. 가장 중요한 고려는 위험 맵이고, 유닛마다 자기 편에는 양, 상대에게는 음의 영향 영역을 투영하는 영향 맵으로 칸의 유리함을 본다. 행동 트리는 낮은 수준의 판단이 아니라 턴 시작 때 조건을 따라 내려가 그 턴의 "행동(behaviour)"을 고르는 높은 수준 전략에만 쓴다. 작성자는 스스로 AI 전문가가 아니라고 밝혔다. — [Heralds of the Order devlog](https://archeangames.itch.io/heralds-of-the-order/devlog/97239/our-take-on-grid-based-tactics-ai-overview)

### Inferences

- 지금 만드는 AI(평가식 가중치 + 빔 탐색 + 성향 프리셋 + 기믹 위험 예측 + 의도 표시)를 사례에 놓으면: 평가식과 성향 프리셋은 Tactics Ogre: Reborn·GBA Fire Emblem·XCOM 2와 같은 계열의 표준 장치이고, 기믹 위험 예측은 Into the Breach의 "위험 칸 음수 점수 + 앞 유닛이 겨눈 칸 넘기기"와 Tactics Ogre의 위험도 맵에 대응하며, 의도 표시는 Into the Breach·Slay the Spire 계열이다. 여러 유닛을 한꺼번에 탐색으로 계획하는 부분은 확인한 상용 사례 가운데 Gears Tactics(플래너)만이 비슷한 문제를 다루고, 나머지는 유닛 하나씩 탐욕적으로 판단한다 — 즉 이 부분이 사례들보다 더 나아간 지점이자, 사례에서 검증된 선례가 가장 적은 지점이다.
- 성향 프리셋 넷을 사례의 장치로 옮기면: 겁 = 받는 피해·위험도 계수를 키움 + 회복 모드 임계값(Fire Emblem AI3, Wesnoth caution·retreat_factor) / 기회 = 처치 보너스와 약한 대상 항을 키움(Fire Emblem TP [0]·[1], FEH 전투 결과 우선) / 역할 = 무기 사거리에 맞춘 거리 평가와 호위·보호 맵(Tactics Ogre), 유닛 종류별 이동 프로필(XCOM 2) / 돌격 = 반격·위험 감점을 0으로(Tactics Ogre 반격 계수 0, Wesnoth aggression 1, XCOM EU 근접 유닛의 엄폐 무시).
- 사례에서 반복해서 드러난 약점은 대부분 "유닛 하나씩, 고정 가산점" 구조에서 나온다: 미끼에 끌림(Advance Wars의 APC, Fire Emblem TP의 처치·무반격 보너스), 병목에서 서로 길을 막음(Advance Wars 포병), 결정적 동점 깨기를 플레이어가 조종함(FEH). 여러 유닛 공동 계획은 앞의 둘을 줄일 수 있지만, 계획이 결정적이면 세 번째(예측·조종 가능성)는 그대로 남는다.
- 개발자들이 밝힌 목표는 한 번도 "가장 강한 AI"가 아니었다. 읽을 수 있음(Gears, Klei), 공정하게 느껴짐(Subset, Firaxis), 종류마다 다름(Battle Brothers, Firaxis XCOM EU), 평가 요소 설계의 단순함(Square Enix)이었다. 룰 기반 대 LLM 비교의 평가 기준에 "승률" 말고 "예측 가능성·설명 가능성·성향 구별됨"을 넣을 근거가 된다.

### Gaps

- 공통 패턴 목록은 본문을 열어 확인한 사례(GBA Fire Emblem, FEH, Tactics Ogre: Reborn, XCOM EU, XCOM 2, Gears Tactics, Into the Breach, Slay the Spire, Invisible Inc., Battle Brothers, Wesnoth 등)에만 근거한다. FFT, Disgaea, 슈퍼로봇대전, Triangle Strategy, Banner Saga, Darkest Dungeon, Mario + Rabbids는 빠져 있어서 "SRPG 전반의 공통"이라고 일반화하기에는 표본이 치우쳐 있다.
- "위협 범위에 들어와야 움직이는 유형"의 분류 이름(대기형·돌격형·부동형)을 개발사가 직접 쓴 자료는 찾지 못했다. Fire Emblem의 AI 값에서 묶어 낸 분류와 미확인 FEH 공략 글이 전부다.
- Game AI Pro에 실린 턴제 전술 사례 장은 확인하지 못했다. 검색에서 나온 것은 Game AI Pro 3의 "Hierarchical Portfolio Search in Prismata"(David Churchill, Michael Buro — 턴제 전략 카드 게임, 스크립트 묶음 위의 탐색)인데 PDF를 읽을 수 없어 내용은 미확인이다. 격자 전술은 아니지만 "룰 스크립트 묶음 + 탐색" 구조라 빔 탐색과 견줄 만한 후보다. — [AIIDE 2015 논문 페이지](https://ojs.aaai.org/index.php/AIIDE/article/view/12787)
- 사전식 우선순위(FEH)와 가중 합(Tactics Ogre, Fire Emblem TP) 가운데 어느 쪽이 플레이어에게 더 "읽기 쉬운지"를 비교한 자료는 찾지 못했다.
- 여러 출처가 자동 접근을 막았다(FFHacktics, TV Tropes, Rock Paper Shotgun, Klei 포럼, PC Gamer 본문, Reddit 위키 미러, web.archive.org). 이 링크들은 사람이 브라우저로 열면 추가 사실을 얻을 가능성이 높다.
