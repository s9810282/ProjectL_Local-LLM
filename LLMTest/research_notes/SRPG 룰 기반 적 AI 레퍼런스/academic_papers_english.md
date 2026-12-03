# 턴제 전술·전략 게임 AI 영어권 학술 논문 (룰 기반·스크립트·휴리스틱 탐색 중심)

조사 시점은 2026년 12월이다. 아래 표시는 논문마다 "어디까지 직접 확인했는지"를 뜻한다.

- 「전문」: 원문 PDF를 받아 글자로 풀어 본문과 표를 처음부터 끝까지 읽었다.
- 「부분」: 원문 PDF에서 초록·방법·실험·결론 부분을 골라 읽었다(전체는 아니다).
- 「요약 경유」: arXiv HTML 본문을 가져오기 도구의 소형 모델이 읽고 뽑아 준 값이다. 원문과 직접 대조하지 않았으므로 숫자를 옮겨 쓰기 전에 원문 표를 다시 봐야 한다.
- 「초록」: arXiv API, Semantic Scholar API, 기관 저장소 페이지에서 초록만 확인했다.
- 「서지」: Crossref 서지 레코드만 확인했다. 내용은 확인하지 못했다.

서지 확인에 쓴 곳: Crossref API(검색 응답으로 확인했고, 아래 링크는 같은 레코드의 DOI별 주소다), arXiv API, Semantic Scholar API(일괄 조회 응답으로 확인했고, 링크는 같은 레코드의 논문별 주소다), CEUR-WS 권 목차, 저자·학회 PDF. AAAI 디지털 라이브러리(ojs.aaai.org)와 DBLP는 봇 차단 때문에 열지 못했고, AAAI 논문은 cdn.aaai.org의 PDF로 대신 확인했다.

"RTS"라고 표시한 논문은 실시간 전략 게임 논문이지만 방법이 턴제 다유닛 전투에 옮겨지는 것만 넣었다.

## 한 턴에 여러 유닛을 움직이는 게임에서 행동 조합을 다루는 방법은 무엇이 있나? 각 방법은 룰 기반 스크립트와 어떻게 결합되고, 탐욕·스크립트 기준선 대비 결과는 어땠나?

### Takeaway

확인한 논문들은 조합 행동 공간을 세 갈래로 다룬다. (가) 턴을 유닛 행동 하나씩으로 쪼개 차례로 고르기(탐욕, 유닛별 트리, 유닛 순서 고정 알파베타), (나) 턴 전체를 한 덩어리로 놓고 고쳐 나가기(Online Evolutionary Planning, Evolutionary MCTS, 표본 추출 몬테카를로), (다) 행동 대신 스크립트를 고르기(Portfolio Greedy Search, Portfolio Online Evolution, Portfolio RHEA, Hierarchical Portfolio Search, Portfolio MCTS). 행동 하나씩 고르는 탐욕 기준선은 단독으로는 약했지만(Hero Academy에서 OEP가 탐욕을 90% 이김), 더 센 방법의 시작 해·수리 규칙·상대 모형으로 거의 항상 다시 쓰였다.

### Cited Findings

#### [1-1] Justesen, Mahlmann, Risi, Togelius (2018). Playing Multiaction Adversarial Games: Online Evolutionary Planning Versus Tree Search. IEEE Transactions on Games 10(3), 281–291. 「부분: III~IX절 직접 읽음」

- 서지: DOI 10.1109/TCIAIG.2017.2738156 — [Crossref](https://api.crossref.org/works/10.1109/TCIAIG.2017.2738156), [저자 PDF](https://njustesen.github.io/njustesen/publications/justesen2017playing.pdf)
- 대상: Hero Academy 복제판(Hero AIcademy). 9×5 격자, 턴마다 행동점 5점을 유닛들에 자유롭게 나눠 쓴다. 행동 하나의 분기 수는 평균 60, 한 턴은 60^5 ≈ 7.78×10^8로 추정했다. 실험에서는 숨은 정보와 무작위를 껐다 — [저자 PDF](https://njustesen.github.io/njustesen/publications/justesen2017playing.pdf)
- 방법(기준선): Greedy Action은 행동 하나마다 1수 앞을 전부 보고 평가식이 가장 높은 것을 고르기를 5번 한다. Greedy Turn은 5수 깊이 우선 탐색으로 한 턴 전체를 보고(전치표 사용, 행동 정렬이 중요) 잎 상태를 같은 평가식으로 잰다 — [저자 PDF](https://njustesen.github.io/njustesen/publications/justesen2017playing.pdf)
- 방법(트리 탐색): Vanilla MCTS는 트리 한 층이 행동 하나다. Non-exploring MCTS는 탐색 상수 C=0에 결정적 롤아웃을 쓴다. Bridge-Burning MCTS는 시간 예산을 행동 수만큼의 구간으로 나누고, 구간이 끝날 때마다 루트에서 가장 좋은 가지 하나만 남기고 나머지를 영구히 잘라 낸다 — [저자 PDF](https://njustesen.github.io/njustesen/publications/justesen2017playing.pdf)
- 방법(OEP): 유전자열 하나가 한 턴의 행동 5개다. 개체 수 100, 생존율 0.5, 변이 확률 0.1, 균등 교차. 교차·변이로 불법 행동이 생기면 다른 부모의 행동이나 무작위 합법 행동으로 고친다. 적합도는 정적 평가식(양쪽 유닛 가치의 차이)이다 — [저자 PDF](https://njustesen.github.io/njustesen/publications/justesen2017playing.pdf)
- 평가식: 유닛 가치 v(u) = 체력 + 최대체력×up(u) + 장비 보너스×up(u) + 칸 보너스×(up(u)−1). up(u)는 쓰러진 유닛이면 0, 아니면 2다. 장비·칸 보너스는 직업별 표로 준다(예: Knight가 Assault 칸에 서면 120) — [저자 PDF](https://njustesen.github.io/njustesen/publications/justesen2017playing.pdf)
- 행동 정렬 규칙: 공격·주문은 줄 피해량, 치유는 회복량, 이동은 특수 칸이면 30점 아니면 0점, 적을 제거하면 최대체력의 2배 점수를 준다. 트리 탐색과 롤아웃이 이 순서를 쓴다 — [저자 PDF](https://njustesen.github.io/njustesen/publications/justesen2017playing.pdf)
- 실험 설계: 방법 쌍마다 100판(선공 50, 후공 50), 맵 1개, 턴당 6초, 프로세서 1개. 100라운드 안에 승자가 없으면 무승부이고 무승부는 반승이다. 100판에서 62% 이상이면 Wilcoxon 부호 순위 검정으로 유의수준 0.05에서 유의하다고 적었다 — [저자 PDF](https://njustesen.github.io/njustesen/publications/justesen2017playing.pdf)
- 결과(표 II, OEP 행): OEP의 승률은 Greedy Action 상대 90.0%, Greedy Turn 상대 80.5%, Vanilla MCTS 상대 98%, Non-exploring MCTS 상대 42.0%, BB-MCTS 상대 52.0%다 — [저자 PDF](https://njustesen.github.io/njustesen/publications/justesen2017playing.pdf)
- 결과(표 II, 그 밖): Non-exploring MCTS는 Greedy Action 상대 98.0%, Greedy Turn 상대 77.0%, Vanilla MCTS 상대 100%, BB-MCTS 상대 80.0%, OEP 상대 58.0%다. Vanilla MCTS는 Greedy Action 상대 48.5%로 탐욕과 같은 수준이다. Greedy Turn은 Greedy Action 상대 64.0%다. 모든 방법이 무작위에 100% 이겼다 — [저자 PDF](https://njustesen.github.io/njustesen/publications/justesen2017playing.pdf)
- 표 주의: PDF에서 뽑은 표 II에는 서로 마주 보는 칸이 맞지 않는 곳이 두 군데 있다(Greedy Turn 대 Vanilla MCTS가 88.0%와 22.0%, Greedy Action 대 OEP가 2.0%와 90.0%). 글자 추출 문제인지 원문 오식인지 가리지 못했다 — [저자 PDF](https://njustesen.github.io/njustesen/publications/justesen2017playing.pdf)
- 탐색 효율: 턴당 평가한 "서로 다른 결과 상태" 수는 Greedy Turn 579,912개, OEP 9,344개, MCTS 201개다. MCTS는 턴당 평균 258,488회 반복했는데도 잎의 평균 깊이가 4.86수여서 상대 턴에 겨우 들어갔다. OEP는 턴당 3,693세대를 돌았지만 빨리 국소 최적에 머물렀다 — [저자 PDF](https://njustesen.github.io/njustesen/publications/justesen2017playing.pdf)
- 행동 수 변화: 턴당 행동점을 1, 3, 5, 10, 15, 20, 25로 바꾸고 예산을 2000ms로 줄였을 때, 행동점 10 이상에서는 OEP가 세 MCTS 변형 모두에게 55% 이상 이겼다 — [저자 PDF](https://njustesen.github.io/njustesen/publications/justesen2017playing.pdf)
- 사람 상대: 기록 111판 중 끝까지 간 55판에서 사람이 41판(80%)을 이겼고, 중도 포기 판을 평가식으로 판정해 넣은 85판에서는 사람이 54판(63.5%)을 이겼다. 초보는 13/26, 중급은 12/13, 고수는 16/16을 이겼다 — [저자 PDF](https://njustesen.github.io/njustesen/publications/justesen2017playing.pdf)
- 한계(저자 기술): OEP는 상대 턴을 고려하지 않는다. 적은 세대 만에 수렴해 전역 최적인지 국소 최적인지 알 수 없다. 맵이 하나다. 사람 실험의 참가자 수는 모른다 — [저자 PDF](https://njustesen.github.io/njustesen/publications/justesen2017playing.pdf)
- 옮겨 쓸 점: 빔 탐색 계획 AI의 기준선으로 "유닛 행동 하나씩 탐욕"과 "한 턴 전수(또는 정렬 후 깊이 우선)"를 같이 두면 이 논문의 표와 같은 모양으로 견줄 수 있다. 승률과 함께 "턴당 평가한 서로 다른 결과 상태 수"를 재면 빔 폭을 늘린 효과를 설명하기 쉽다.

#### [1-2] Justesen, Mahlmann, Togelius (2016). Online Evolution for Multi-action Adversarial Games. Applications of Evolutionary Computation (EvoApplications 2016), LNCS, 590–603. 「서지」

- 서지: DOI 10.1007/978-3-319-31204-0_38. [1-1]의 학회 판이다 — [Crossref](https://api.crossref.org/works/10.1007/978-3-319-31204-0_38)
- 내용은 열어 보지 못했다. 방법과 결과는 저널 판 [1-1]로 확인했다.

#### [1-3] Baier, Cowling (2018). Evolutionary MCTS for Multi-Action Adversarial Games. IEEE CIG 2018, 1–8. 「초록」

- 서지: DOI 10.1109/CIG.2018.8490403 — [Crossref](https://api.crossref.org/works/10.1109/CIG.2018.8490403)
- 초록: MCTS의 트리 탐색과 진화 알고리즘의 "행동열 전체 최적화"를 합친 EMCTS를 제안했고, Hero Academy에서 OEP와 이 논문이 만든 개선판 OEP를 여러 시간 설정과 턴당 행동 수에서 이겼다고 적었다 — [Semantic Scholar](https://api.semanticscholar.org/graph/v1/paper/DOI:10.1109/CIG.2018.8490403?fields=title,abstract,venue,year,authors)
- 수치는 확인하지 못했다. 알고리즘 설명은 후속 논문 [1-4]에서 확인했다.

#### [1-4] Baier, Cowling (2018). Evolutionary MCTS with Flexible Search Horizon. AIIDE 2018, 14(1), 2–8. 「전문」

- 서지: DOI 10.1609/aiide.v14i1.13023 — [Crossref](https://api.crossref.org/works/10.1609/aiide.v14i1.13023), [AAAI PDF](https://cdn.aaai.org/ojs/13023/13023-52-16540-1-2-20201228.pdf)
- 대상: Hero Academy 복제판. 행동점을 2~15로 바꿔 가며 시험했다. 상태마다 가능한 행동은 30~60개이고 행동점 5인 턴의 분기 수를 30^5 ≈ 2.4×10^6 ~ 60^5 ≈ 7.8×10^8로 적었다(30^5을 직접 계산하면 2.43×10^7이라서 원문의 앞 숫자는 오식으로 보인다) — [AAAI PDF](https://cdn.aaai.org/ojs/13023/13023-52-16540-1-2-20201228.pdf)
- EMCTS 구조: 트리의 마디는 "한 턴 전체 행동열", 간선은 "행동 하나를 다른 합법 행동으로 바꾸는 변이"다. 루트는 Greedy Action으로 만든 완성된 턴에서 시작하고, 변이로 뒤 행동이 불법이 되면 Greedy Action으로 고친다. 롤아웃 없이 잎에서 평가식을 부른다. 교차는 쓰지 않는다 — [AAAI PDF](https://cdn.aaai.org/ojs/13023/13023-52-16540-1-2-20201228.pdf)
- 가지 자르기: EMCTS 트리의 분기 수는 행동점당 약 30(행동점 범위에서 60~450)이라서, 1초 탐색을 40구간으로 나누고 구간마다 루트의 가장 좋은 변이를 확정하는 bridge burning을 쓴다. 탐색 상수는 C=0이다 — [AAAI PDF](https://cdn.aaai.org/ojs/13023/13023-52-16540-1-2-20201228.pdf)
- FH-EMCTS: 유전자열 길이 h를 한 턴의 행동 수보다 길게 잡아 다음 턴까지 본다. 상대 행동은 탐색하지 않고 상대 모형(Greedy Action)이 항상 다시 채운다. 비용을 줄이려고 Greedy Action이 정적 행동 순서의 상위 10개만 보게 했다 — [AAAI PDF](https://cdn.aaai.org/ojs/13023/13023-52-16540-1-2-20201228.pdf)
- 평가식: 모든 알고리즘이 같은 수작업 선형 평가식(유닛 체력, 장비, 특수 칸)을 쓴다 — [AAAI PDF](https://cdn.aaai.org/ojs/13023/13023-52-16540-1-2-20201228.pdf)
- 실험 설계: 턴당 1초, 비교마다 1000판(선공 500, 후공 500), 200턴 안에 승자가 없으면 무승부로 반승 처리. 조정 실험은 비교마다 400판 — [AAAI PDF](https://cdn.aaai.org/ojs/13023/13023-52-16540-1-2-20201228.pdf)
- 결과(표 1): FH-EMCTS의 기존 EMCTS 상대 승률(%)은 행동점 2부터 15까지 차례로 85, 69, 64, 62, 61, 57, 58, 61, 60, 60, 59, 61, 59, 62다. 가장 좋았던 탐색 길이 h는 차례로 15, 7, 8, 10, 8, 9, 9, 11, 12, 13, 14, 13, 14, 15다 — [AAAI PDF](https://cdn.aaai.org/ojs/13023/13023-52-16540-1-2-20201228.pdf)
- 결과 해석(저자): 한 턴 너머를 보는 효과는 행동 수가 적을 때 크고, 행동 수가 많을 때는 이번 턴을 놓칠 위험 때문에 h를 턴 길이와 같게 두는 편이 나았다. 행동 수가 많을 때의 이득은 주로 더 빠른 행동 모형에서 왔다 — [AAAI PDF](https://cdn.aaai.org/ojs/13023/13023-52-16540-1-2-20201228.pdf)
- 기준선 전체 비교: FH-EMCTS가 Greedy Action, BB-MCTS, Non-exploring MCTS, greedy OEP, 기존 EMCTS를 모든 행동점에서 유의하게 이겼다고 적었지만 수치는 그림으로만 있다. 저자는 "Greedy Action이 단독으로는 약해도 시작 해·수리·상대 모형으로는 충분했다"고 썼다 — [AAAI PDF](https://cdn.aaai.org/ojs/13023/13023-52-16540-1-2-20201228.pdf)
- 한계(저자 기술): 숨은 정보와 무작위를 무시했다. 평가식이 수작업이다. 상대 행동은 고정 모형에서 나온다. 게임이 하나다 — [AAAI PDF](https://cdn.aaai.org/ojs/13023/13023-52-16540-1-2-20201228.pdf)
- 옮겨 쓸 점: "탐욕으로 만든 한 턴 계획에서 시작해 유닛 행동 하나씩 바꿔 보는" 구조는 빔 탐색 결과를 뒤에서 다듬는 단계로 붙일 수 있다. 플레이어 응수를 값싼 각본(탐욕) 모형으로 채워 한 턴 너머를 보는 방식은 유닛 수가 적은 판에서만 이득이 컸다는 점을 실험 설계에 반영할 만하다.

#### [1-5] Churchill, Buro (2015). Hierarchical Portfolio Search: Prismata's Robust AI Architecture for Games with Large Search Spaces. AIIDE 2015, 11(1), 16–22. 「전문」

- 서지: DOI 10.1609/aiide.v11i1.12787 — [Crossref](https://api.crossref.org/works/10.1609/aiide.v11i1.12787), [AAAI PDF](https://cdn.aaai.org/ojs/12787/12787-52-16304-1-2-20201228.pdf)
- 대상: 상용 턴제 전략 게임 Prismata(2인, 교대 턴, 한 턴에 여러 행동, 완전 정보, 초기 무작위 뒤 결정적). 한 턴의 합법 행동 조합이 수백만에 이를 수 있다고 적었다 — [AAAI PDF](https://cdn.aaai.org/ojs/12787/12787-52-16304-1-2-20201228.pdf)
- 방법: 턴을 전술 국면(방어, 능력 사용, 구매, 돌파)으로 나누고 국면마다 "부분 플레이어(Partial Player)" 여러 개가 부분 수를 하나씩 제안한다. 국면별 제안의 교차곱이 그 턴의 후보 수가 되고, 상위 탐색(반복 심화 알파베타 또는 UCT)이 그 후보들 사이에서 고른다. 잎 평가는 양쪽이 같은 정책으로 끝까지 두는 대칭 플레이아웃이다 — [AAAI PDF](https://cdn.aaai.org/ojs/12787/12787-52-16304-1-2-20201228.pdf)
- 난이도 만들기: 가장 센 Master(부분 플레이어 12개 포트폴리오, UCT 3000ms)를 만든 뒤 Docile(공격 안 함), Random, Easy(방어 선택이 나쁨), Medium(포트폴리오에서 무작위로 고름), Expert(2수 고정 깊이 알파베타)를 설정 파일에서 부분 플레이어 조합만 바꿔 15분 안에 만들었다고 적었다 — [AAAI PDF](https://cdn.aaai.org/ojs/12787/12787-52-16304-1-2-20201228.pdf)
- 결과(난이도 사다리, 표 2): 쌍마다 10,000판, 결정당 100ms, 점수는 승률+무승부율/2. 행 승률(%)은 UCT100이 AB100 52.1, Expert 67.3, Medium 96.4, Easy 99.7, Random 99.9. Expert는 Medium 90.7, Easy 98.9, Random 99.8. Medium은 Easy 85.9, Random 97.4. Easy는 Random 86.3. 의도한 순서대로 섰다 — [AAAI PDF](https://cdn.aaai.org/ojs/12787/12787-52-16304-1-2-20201228.pdf)
- 결과(시간, 표 3): 쌍마다 1,000판. 평균 승률은 AB3000ms 71.8%, UCT3000ms 64.7%, AB1000ms 59.3%, UCT1000ms 50.9%, UCT100ms 28.3%, AB100ms 24.8%다. 같은 포트폴리오를 쓸 때 긴 시간에서는 알파베타가 UCT를 앞섰다(AB3k 대 UCT3k 58.9%) — [AAAI PDF](https://cdn.aaai.org/ojs/12787/12787-52-16304-1-2-20201228.pdf)
- 결과(사람 상대): Master 봇을 사람 랭크전에 48시간 몰래 넣어 약 200판을 두었고, 10단계 중 6단계(7단계까지 48%)에 올라 사람 상위 25% 안이라고 적었다. 고수는 이 AI를 100% 이긴다 — [AAAI PDF](https://cdn.aaai.org/ojs/12787/12787-52-16304-1-2-20201228.pdf)
- 한계: 포트폴리오가 내놓지 않는 수는 볼 수 없다. 고수 연습 상대로는 부족하다(설문 평균 3.78/7). 본문은 "난이도가 다른 게임보다 세다" 문항 평균을 5.43으로, 그림은 5.34로 적어 서로 다르다 — [AAAI PDF](https://cdn.aaai.org/ojs/12787/12787-52-16304-1-2-20201228.pdf)
- 옮겨 쓸 점: "이동 후보 생성기, 공격 대상 생성기, 기믹 회피 생성기"가 각각 제안 몇 개를 내고 그 조합만 빔 탐색이 보는 구조의 근거 논문이다. 난이도와 성향을 생성기 조합의 설정으로 만들고, 프리셋들이 의도한 세기 순서로 서는지 총당 대전으로 확인한 절차를 그대로 따를 수 있다.

#### [1-6] Churchill, Buro (2013). Portfolio greedy search and simulation for large-scale combat in StarCraft. IEEE CIG 2013, 1–8. 「서지」 (RTS)

- 서지: DOI 10.1109/CIG.2013.6633643 — [Crossref](https://api.crossref.org/works/10.1109/CIG.2013.6633643)
- 원문은 열지 못했다. 다른 논문의 설명으로 확인한 내용: PGS는 유닛마다 스크립트를 배정하고, 언덕 오르기로 내 배정을 먼저 고친 뒤 상대 배정을 고치기를 되풀이하는 탐욕 탐색이다 — [Dockhorn 외 2021 PDF](https://arxiv.org/pdf/2104.10429)
- PGS의 번갈아 고치기는 수렴하지 않고 돌 수 있다는 후속 지적이 있다(Moraes 외 2018을 인용한 설명) — [Dockhorn 외 2021 PDF](https://arxiv.org/pdf/2104.10429)
- 옮겨 쓸 점: 유닛별 "성향 스크립트 배정"을 탐색 대상으로 삼는 가장 단순한 형태다. 플레이어 쪽을 고정 각본으로 두면 번갈아 고치기의 순환 문제는 생기지 않는다.

#### [1-7] Dockhorn, Hurtado-Grueso, Jeurissen, Xu, Perez-Liebana (2021). Portfolio Search and Optimization for General Strategy Game-Playing. IEEE CEC 2021, 2085–2092. 「전문」

- 서지: DOI 10.1109/CEC45853.2021.9504824, arXiv:2104.10429 — [Crossref](https://api.crossref.org/works/10.1109/CEC45853.2021.9504824), [arXiv PDF](https://arxiv.org/pdf/2104.10429)
- 대상: Stratega의 턴제·격자·다유닛·다행동 2인 게임 세 가지. Kings(상대 왕 처치), Pushers(밀어서 구멍에 빠뜨림, 공격 없음), Healers(턴마다 전원 피해, 치유로 오래 버팀). 저자는 Stratega가 Fire Emblem이나 StarCraft 같은 게임을 만들 수 있다고 소개했다 — [arXiv PDF](https://arxiv.org/pdf/2104.10429)
- 스크립트 6개: Attack Closest(사거리 안 가장 가까운 적 공격, 없으면 접근), Attack Weakest, Run Away(알려진 적 전체와의 거리를 최대화하는 칸으로), Run To Friends(아군 전체와의 거리를 최소화하는 칸으로), Use Special Ability, Random — [arXiv PDF](https://arxiv.org/pdf/2104.10429)
- 방법: PGS(유닛별 스크립트 배정을 언덕 오르기), POE(배정을 진화, 적합도는 고정 길이 플레이아웃 뒤 평가식, 상대 행동은 고정 스크립트에서 뽑음), PRHEA(스크립트열을 진화하고 "남은 행동이 있는 유닛 중 ID가 가장 낮은 유닛"에 차례로 적용), MO-PRHEA(NSGA-II로 전력 평가식과 평균 거리 두 목표), S-PRHEA(배정과 배정 변경 시점을 따로 인코딩) — [arXiv PDF](https://arxiv.org/pdf/2104.10429)
- 평가식: 유닛의 전력과 체력을 보는 평가식 하나를 쓴다. 큰 맵에서 서로를 못 찾아 무승부가 많아서 "적과의 평균 거리"를 둘째 평가식으로 넣었다 — [arXiv PDF](https://arxiv.org/pdf/2104.10429)
- 자동 조정: N-Tuple Bandit Evolutionary Algorithm으로 알고리즘·게임마다 매개변수 조합 100개를 평가했다. 조합 하나의 적합도는 룰 기반 에이전트 상대 20판이고 승 3점, 무 1점이다. 100턴이 지나면 무승부다. 승패가 날 때까지 평균 턴 수는 Kings 29.07, Healers 6.27, Pushers 3.48이다 — [arXiv PDF](https://arxiv.org/pdf/2104.10429)
- 결과(룰 기반 상대 20판, 승/무/패): Kings에서 PRHEA 20/0/0, MO-PRHEA 20/0/0, S-PRHEA 16/0/4, POE 16/0/4, PGS 7/9/4. Healers에서 PRHEA 20/0/0, MO-PRHEA 17/0/3, S-PRHEA 18/1/1, POE 17/0/3, PGS 18/1/1. Pushers에서 PRHEA 3/17/0, MO-PRHEA 2/6/12, S-PRHEA 2/11/7, POE 3/8/9, PGS 2/13/5 — [arXiv PDF](https://arxiv.org/pdf/2104.10429)
- 결과(총당, 쌍마다 200판 = 시드 1~100 × 자리 바꿔 2번, 에이전트당 800판의 승/무/패): Kings에서 PRHEA 691/68/41, MO-PRHEA 545/154/101, PGS 244/199/357, S-PRHEA 82/154/564, POE 68/165/567. Pushers에서 PRHEA 750/35/15, PGS 337/46/417. Healers에서 PRHEA 686/18/96, PGS 457/31/312 — [arXiv PDF](https://arxiv.org/pdf/2104.10429)
- 관찰: 조정 결과 Kings에서는 개체군을 쓰는 알고리즘 모두가 개체 수 1(1+1 진화)을 골랐고 대부분 Run Away·Run To Friends·Random 스크립트를 뺐다. Pushers는 밀기 전용 스크립트가 없어서 성적이 낮았다 — [arXiv PDF](https://arxiv.org/pdf/2104.10429)
- 관찰: 같은 스크립트 전체를 주고 룰 기반 상대 1000판에서 스크립트 사용 비율을 재 "포트폴리오 사용 프로필"을 그렸더니 알고리즘과 게임에 따라 프로필이 달랐다 — [arXiv PDF](https://arxiv.org/pdf/2104.10429)
- 한계: 스크립트가 단순하다. 조정 상대가 룰 기반 에이전트 하나다. 룰 기반 상대 성적은 20판이라 표본이 작다. S-PRHEA와 POE가 서로 간 대전에서 약한 이유는 밝히지 못했다 — [arXiv PDF](https://arxiv.org/pdf/2104.10429)
- 옮겨 쓸 점: 성향을 "스크립트(또는 평가 항목) 사용 비율 프로필"로 재서 그림으로 보이는 방법을 그대로 쓸 수 있다. 시드마다 자리를 바꿔 두 번 두는 총당 설계와, 조정에 쓴 상대와 다른 상대로 다시 재는 절차도 옮길 수 있다.

#### [1-8] Fujiki, Ikeda, Viennot (2015). A platform for turn-based strategy games, with a comparison of Monte-Carlo algorithms. IEEE CIG 2015, 407–414. 「전문」

- 서지: DOI 10.1109/CIG.2015.7317962 — [Crossref](https://api.crossref.org/works/10.1109/CIG.2015.7317962), [JAIST 저장소 PDF](https://dspace02.jaist.ac.jp/dspace/bitstream/10119/12992/1/21679.pdf)
- 대상: TUBSTAP. Advance Wars: Days of Ruin을 줄인 규칙. 사각 격자, 유닛 6종, 체력 1~10, 한 턴에 자기 유닛 전부를 아무 순서로 한 번씩 움직임, 반격 있음, 지형 방어, 무작위 없음. 피해는 상성 계수, 공격자 체력, 지형 방어 계수, 방어자 체력으로 정해지는 결정적인 분수식이다(PDF에서 뽑은 글자로는 분모의 범위가 분명하지 않아 식을 옮기지 않았다) — [JAIST 저장소 PDF](https://dspace02.jaist.ac.jp/dspace/bitstream/10119/12992/1/21679.pdf)
- 문제 규모: 유닛 6개가 수 10개씩만 가져도 순서까지 세면 한 턴의 행동이 7억 2천만 가지다. 트리를 "유닛 행동마다 마디"로 짜거나 "한 턴 전체 행동마다 마디"로 짜는 두 방식을 구분했다 — [JAIST 저장소 PDF](https://dspace02.jaist.ac.jp/dspace/bitstream/10119/12992/1/21679.pdf)
- 방법: UCT(유닛 행동마다 마디), UCT+Progressive Widening(공격 행동을 먼저 후보에 넣음), Attack Action Search(공격만으로 된 길이 l 이하의 행동열을 전부 만들어 평가식으로 고름), Depth-Limited Monte-Carlo(한 턴 전체 행동을 m개 무작위로 뽑고 각각 d턴짜리 시뮬레이션 n번의 평균으로 평가), DLMC+AAS(무작위 표본에 AAS의 최선 공격열을 하나 더 넣음) — [JAIST 저장소 PDF](https://dspace02.jaist.ac.jp/dspace/bitstream/10119/12992/1/21679.pdf)
- 평가식: g(s) = (내 유닛 체력 합 − 상대 유닛 체력 합) × B. 보병은 계수 0.2, 포병은 0.5를 곱하고, 한쪽이 전멸한 종국이면 B=2다. 시뮬레이션에서는 공격할 수 있으면 항상 공격한다(순수 무작위면 턴 제한 안에 승부가 안 나서) — [JAIST 저장소 PDF](https://dspace02.jaist.ac.jp/dspace/bitstream/10119/12992/1/21679.pdf)
- 실험 설계: 맵 1개, 대전마다 1000판(선공 500, 후공 500), 무승부는 반승, 수 하나에 약 3초가 되게 매개변수를 맞춤(DLMC는 표본 200·시뮬레이션 100, DLMC+AAS는 180·90, UCT는 시뮬레이션 6000, d=2, l=4) — [JAIST 저장소 PDF](https://dspace02.jaist.ac.jp/dspace/bitstream/10119/12992/1/21679.pdf)
- 결과(표 V, 행이 열을 이긴 비율 %): UCT+PW는 UCT 상대 62.5. DLMC는 UCT 상대 41, UCT+PW 상대 33.1. DLMC+AAS는 UCT 상대 60, UCT+PW 상대 56.2, DLMC 상대 65.5 — [JAIST 저장소 PDF](https://dspace02.jaist.ac.jp/dspace/bitstream/10119/12992/1/21679.pdf)
- 결과(첫 수만 바꾸기, 표 VI): 첫 수만 시험 알고리즘이 두고 나머지는 전부 UCT+PW가 두게 해 1000판을 쟀다. 선공 승률은 DLMC 71.8%, DLMC+AAS 72.8%, UCT 53%, UCT+PW 45.4%이고 후공 승률은 차례로 37.9%, 48.5%, 47.2%, 52.3%다 — [JAIST 저장소 PDF](https://dspace02.jaist.ac.jp/dspace/bitstream/10119/12992/1/21679.pdf)
- 결론(저자): 전술적 이동 수와 공격 수는 따로 만들고 다르게 다뤄야 한다. 공격 탐색만으로는 물러나는 수를 못 찾고, 무작위 표본만으로는 결정적인 공격 조합을 놓친다 — [JAIST 저장소 PDF](https://dspace02.jaist.ac.jp/dspace/bitstream/10119/12992/1/21679.pdf)
- 한계: 맵이 하나다. 룰 기반 기준선과는 견주지 않았다. 사람 상대 평가가 없다 — [JAIST 저장소 PDF](https://dspace02.jaist.ac.jp/dspace/bitstream/10119/12992/1/21679.pdf)
- 옮겨 쓸 점: "첫 수만 바꿔 끼우고 나머지는 같은 AI가 두는" 실험은 첫 수에 민감한 판을 재는 설계로 바로 쓸 수 있다. 빔 후보를 만들 때 공격 조합은 빠짐없이, 이동 조합은 추려서 넣는 비대칭도 이 논문이 근거다.

#### [1-9] Sato, Ikeda (2016). Three types of forward pruning techniques to apply the alpha beta algorithm to turn-based strategy games. IEEE CIG 2016, 1–8. 「부분: 초록·서론·기법·최종 실험 직접 읽음」

- 서지: DOI 10.1109/CIG.2016.7860427 — [Crossref](https://api.crossref.org/works/10.1109/CIG.2016.7860427), [JAIST 저장소 PDF](https://dspace.jaist.ac.jp/dspace/bitstream/10119/14276/1/22778.pdf)
- 대상: TUBSTAP. 유닛 N개가 행동 M개씩이면 한 턴(1수)을 다 보는 데 잎이 N!·M^N개 필요하고, M=30·N=6이면 약 5,200억 개다 — [JAIST 저장소 PDF](https://dspace.jaist.ac.jp/dspace/bitstream/10119/14276/1/22778.pdf)
- 기법 1(유닛 순서 고정): 유닛에 ID를 매기고 정순·역순 같은 정해진 순서 패턴 몇 개로만 움직이게 한다. 순서 2개·4개만 써도 승률 하락은 대부분 10% 미만이었고 계산 시간은 순서 2개에서 10배 넘게 줄었다 — [JAIST 저장소 PDF](https://dspace.jaist.ac.jp/dspace/bitstream/10119/14276/1/22778.pdf)
- 기법 2(행동 골라 만들기): 이동 칸을 "다음 턴에 어느 적 유닛에게 공격받을 수 있는가"가 같은 것끼리 묶고 묶음마다 하나만 남긴다(지형 방어가 높은 칸, 전체 유닛 중심에 가까운 칸 순). 공격은 목표 유닛별로 묶고 "다음 턴에 나를 칠 수 있는 적 수"가 가장 적은 것 하나만 남긴다 — [JAIST 저장소 PDF](https://dspace.jaist.ac.jp/dspace/bitstream/10119/14276/1/22778.pdf)
- 기법 3(움직이는 유닛 수 제한): 한 번의 탐색에 참여하는 유닛 수를 제한하고 얕은 탐색을 되풀이한다 — [JAIST 저장소 PDF](https://dspace.jaist.ac.jp/dspace/bitstream/10119/14276/1/22778.pdf)
- 최종 구성: 2수 깊이 알파베타, 순서 패턴 2개(정순·역순), 아군은 추린 이동·공격을 만들고 상대는 이동 없이 추린 공격만 만든다. 아군 5개·상대 10개 유닛이 탐색에 참여한다. 세 기법이 없으면 1분 안에 1수도 못 본다 — [JAIST 저장소 PDF](https://dspace.jaist.ac.jp/dspace/bitstream/10119/14276/1/22778.pdf)
- 실험 설계: 2016년 TUBSTAP 대회(GAT2016) 1위 M-UCT와 2위 DLMC-PW55를 상대로 맵 5개에서 맵마다 200판(선공 100, 후공 100), 무승부 반승, 행동당 약 10초 — [JAIST 저장소 PDF](https://dspace.jaist.ac.jp/dspace/bitstream/10119/14276/1/22778.pdf)
- 결과(표 III): 1위 상대 평균 승률 74%(95% 신뢰구간 ±2.7), 맵별 92, 70, 34, 96, 79%. 2위 상대 평균 78%(±2.6), 맵별 86, 59, 80, 97, 72%. 1위 상대로는 맵 5개 중 4개에서, 2위 상대로는 전부에서 유의하게 앞섰다고 적었다 — [JAIST 저장소 PDF](https://dspace.jaist.ac.jp/dspace/bitstream/10119/14276/1/22778.pdf)
- 한계(저자 기술): 전방 가지치기라서 중요한 수를 놓칠 위험이 있다. 맵에 따라 성적이 크게 다르다(한 맵은 34%). 매개변수를 고른 실험은 지면 때문에 뺐다. 다른 게임에서 통한다는 보장이 없다 — [JAIST 저장소 PDF](https://dspace.jaist.ac.jp/dspace/bitstream/10119/14276/1/22778.pdf)
- 옮겨 쓸 점: 유닛 순서를 두세 가지 패턴으로 고정해 빔을 돌리는 방식의 가장 직접적인 근거다. 이동 칸을 "다음 턴에 누구에게 맞는가"로 묶어 대표 칸만 남기는 규칙은 위험 예측 지도와 바로 이어진다. 맵별 승률과 신뢰구간을 따로 적는 보고 형식도 따를 만하다.

#### [1-10] Lelis (2020). Planning Algorithms for Zero-Sum Games with Exponential Action Spaces: A Unifying Perspective. IJCAI-20 Survey Track, 4892–4898. 「부분: 초록·결론 직접 읽음」 (주로 RTS)

- 서지: DOI 10.24963/ijcai.2020/681 — [Crossref](https://api.crossref.org/works/10.24963/ijcai.2020/681), [IJCAI PDF](https://www.ijcai.org/proceedings/2020/0681.pdf)
- 내용: 함께 행동하는 구성 요소 수에 따라 행동 공간이 지수로 커지는 영합 게임의 계획 알고리즘을 정리하고, NaïveMCTS의 한 변형(GEX)으로 PGS, Stratified Strategy Selection, POE, Nested-Greedy Search를 같은 틀의 사례로 설명했다. 세 방법(SSS, PGS, POE)은 안쪽 국소 탐색만 다르다고 정리했다 — [IJCAI PDF](https://www.ijcai.org/proceedings/2020/0681.pdf)
- 한계: 서베이이고 새 실험 수치는 없다. 새로 조합한 알고리즘의 구현과 평가는 뒤 과제로 남겼다 — [IJCAI PDF](https://www.ijcai.org/proceedings/2020/0681.pdf)
- 옮겨 쓸 점: 빔 탐색을 "유닛별 후보를 차례로 고정해 가는 국소 탐색"으로 놓으면 이 틀 안에서 PGS·POE와 나란히 설명할 수 있어 발표 때 위치를 잡기 쉽다.

#### [1-11] 스크립트 기반 탐색의 RTS 원전들 「초록 또는 서지」 (RTS)

- Ontañón (2013). The Combinatorial Multi-Armed Bandit Problem and Its Application to Real-Time Strategy Games. AIIDE 9(1), 58–64. 초록: 분기 수가 큰 게임을 위해 Naive Sampling과 NaiveMCTS를 제안했고 분기 수가 커질수록 다른 알고리즘보다 유의하게 좋았다고 적었다 — [Crossref](https://api.crossref.org/works/10.1609/aiide.v9i1.12681), [Semantic Scholar](https://api.semanticscholar.org/graph/v1/paper/DOI:10.1609/aiide.v9i1.12681?fields=title,abstract,venue,year,authors)
- Ontañón (2017). Combinatorial Multi-armed Bandits for Real-Time Strategy Games. Journal of Artificial Intelligence Research 58, 665–702. 서지만 확인했다 — [Crossref](https://api.crossref.org/works/10.1613/jair.5398)
- Barriga, Stanescu, Buro (2015). Puppet Search: Enhancing Scripted Behavior by Look-Ahead Search with Applications to Real-Time Strategy Games. AIIDE 11(1), 9–15. 초록: 스크립트가 "선택 지점"을 탐색에 드러내고, 스크립트와 선택의 조합을 한 수로 삼아 적대 탐색을 한다. StarCraft 봇으로 구현했더니 2014년 AIIDE 대회 봇들을 상대로 자신이 쓰는 개별 스크립트 모두와 같거나 나았다 — [Crossref](https://api.crossref.org/works/10.1609/aiide.v11i1.12779), [Semantic Scholar](https://api.semanticscholar.org/graph/v1/paper/DOI:10.1609/aiide.v11i1.12779?fields=title,abstract,venue,year,authors)
- Barriga, Stanescu, Buro (2018). Game Tree Search Based on Nondeterministic Action Scripts in Real-Time Strategy Games. IEEE Transactions on Games 10(1), 69–77. 서지만 확인했다 — [Crossref](https://api.crossref.org/works/10.1109/TCIAIG.2017.2717902)
- Churchill, Saffidine, Buro (2012). Fast Heuristic Search for RTS Game Combat Scenarios. AIIDE 8(1), 112–117. 초록: 지속 시간이 있는 수를 위한 알파베타로 8대8 전투까지 탐색 한 번에 5ms 안에 흔한 전투 스크립트들을 이겼다. 전투 스크립트를 수 정렬과 플레이아웃 평가에 썼고, 흔한 전투 스크립트가 쉽게 공략당한다는 증거를 보였다 — [Crossref](https://api.crossref.org/works/10.1609/aiide.v8i1.12527), [Semantic Scholar](https://api.semanticscholar.org/graph/v1/paper/DOI:10.1609/aiide.v8i1.12527?fields=title,abstract,venue,year,authors)
- Wang, Chen, Li, Holmgård, Togelius (2016). Portfolio Online Evolution in StarCraft. AIIDE 12(1), 114–120. 서지만 확인했다 — [Crossref](https://api.crossref.org/works/10.1609/aiide.v12i1.12862)
- Moraes, Mariño, Lelis (2018). Nested-Greedy Search for Adversarial Real-Time Games. AIIDE 14(1), 67–73. 서지만 확인했다 — [Crossref](https://api.crossref.org/works/10.1609/aiide.v14i1.13017)
- Lelis (2017). Stratified Strategy Selection for Unit Control in Real-Time Strategy Games. IJCAI 2017, 3735–3741. 서지만 확인했다. 다른 논문의 설명으로는 유닛을 종류로 묶고 종류마다 스크립트 하나를 배정해 탐색 공간을 더 줄인다 — [Crossref](https://api.crossref.org/works/10.24963/ijcai.2017/522), [Perez-Liebana 외 2021 PDF](https://arxiv.org/pdf/2104.08641)
- 옮겨 쓸 점: 스크립트를 "탐색의 수 정렬"과 "잎 평가(플레이아웃 정책)" 두 곳에 쓰는 것이 이 계열의 공통 결합 방식이다. 유닛을 역할별로 묶어 묶음마다 성향을 배정하는 SSS식 축소는 유닛 수가 많은 판의 빔 폭을 줄이는 선택지다.

#### [1-12] 턴제 전술 게임의 계산 복잡도 「초록 앞부분」

- Gao (2019). The Computational Complexity of Fire Emblem Series and similar Tactical Role-Playing Games. arXiv:1909.07816. Fire Emblem을 단순화한 판의 계산 복잡도를 다루는 논문이다. 초록 앞부분과 서지만 확인했고 결과(복잡도 등급)는 확인하지 못했다 — [arXiv](https://arxiv.org/abs/1909.07816)

### Inferences

- 확인한 논문 어디에도 "빔 탐색"이라는 이름으로 한 턴 다유닛 계획을 평가한 것은 없었다. 가장 가까운 것은 Greedy Turn(정렬 후 깊이 우선), Bridge-Burning(구간마다 최선 가지만 남김), 유닛 순서 고정 알파베타다. 빔 탐색은 Bridge-Burning에서 "남기는 가지 수를 1에서 k로 늘린 것"으로 설명할 수 있다.
- 탐욕 기준선(유닛 행동 하나씩)은 세 논문에서 일관되게 약했지만 시작 해·수리·상대 모형으로 재사용됐다. 계획 AI를 평가할 때 "탐욕 대비 승률"은 최소한의 기준선이고, 여기서 차이가 안 나면 탐색이 평가식의 한계에 막힌 것으로 읽을 수 있다.
- 한 턴 너머를 보는 이득은 턴당 행동 수가 적을 때만 컸다(FH-EMCTS). 유닛이 많은 판에서는 예산을 이번 턴 조합에 쓰는 편이 낫다는 결과와 맞는다.
- 공격 조합과 이동 조합을 다르게 다루라는 결론이 TUBSTAP 두 논문에서 되풀이된다. 공격은 순서와 대상 조합이 결과를 가르고, 이동은 대부분 서로 비슷해 묶어 줄일 수 있기 때문이다.
- 스크립트 포트폴리오 방식은 "스크립트가 내놓지 않는 수는 못 본다"는 공통 한계가 있다(Prismata, Stratega Pushers). 기믹처럼 특수한 행동은 전용 생성기가 없으면 탐색이 아무리 넓어도 나오지 않는다.

### Gaps

- 빔 탐색을 턴제 다유닛 전투에 쓴 영어 학술 논문은 찾지 못했다. 검색어(arXiv API의 "turn-based tactics", "tactical RPG", "Advance Wars" 등)로는 나오지 않았다.
- Churchill & Buro (2013) PGS 원문은 저자 사이트 접속이 거부돼 읽지 못했다. 수치(유닛 수, 시간 제한, 승률)는 적지 않았다.
- Baier & Cowling CIG 2018 원문과 Justesen 외 2016 원문은 읽지 못했다.
- 인용으로만 확인한 것: Justesen의 2015년 석사 논문(Hero Academy 평가식과 행동 정렬의 전체 정의가 있다고 [1-4]가 가리킴), Moraes & Lelis의 비대칭 행동 추상화(A3N).
- 미확인(검색 요약만 봄): TUBSTAP에 안개를 넣고 MCTS를 시험한 2021년 AFIT 학위 논문.

## 턴제 전략 연구 플랫폼에서 룰 기반 에이전트는 어떻게 설계되었고, 탐색·학습 에이전트와 견주어 어떤 성적이었나?

### Takeaway

Tribes, Stratega, Bot Bowl 세 플랫폼 모두에서 도메인 지식을 넣은 단순 룰 기반 에이전트가 기본형 탐색·학습 에이전트와 같거나 그보다 셌다. 탐색이 룰 기반을 넘은 것은 가지치기나 스크립트 포트폴리오로 도메인 지식을 탐색 안에 넣은 뒤였다.

### Cited Findings

#### [2-1] Perez-Liebana, Hsu, Emmanouilidis, Khaleque, Gaina (2020). Tribes: A New Turn-Based Strategy Game for AI Research. AIIDE 2020, 16(1), 252–258. 「부분: 초록·에이전트·실험 4.1·결론 직접 읽음」

- 서지: DOI 10.1609/aiide.v16i1.7438 — [Crossref](https://api.crossref.org/works/10.1609/aiide.v16i1.7438), [저자 PDF](https://diego-perez.net/assets/pdf/papers/TribesAIIDE20.pdf)
- 대상: The Battle of Polytopia의 공개 재구현. 다인용, 확률적, 부분 관측, 기술 트리·경제·전투가 있는 턴제 전략이다. 실험은 11×11 맵, 2인, 완전 관측, 수도 점령 모드다 — [저자 PDF](https://diego-perez.net/assets/pdf/papers/TribesAIIDE20.pdf)
- 룰 기반(RB) 에이전트 설계: 전진 모형을 쓰지 않고 현재 상태만 본다. 가능한 행동마다 0~5점을 매겨 가장 높은 것을 실행하고 동점은 무작위로 깬다. 공격은 공격력·방어력·양쪽 체력으로 점수를 내고, 반격을 받게 되는 강한 상대 공격은 낮춘다. 이동은 더 센 적의 사거리에 들어가면 감점하고 약한 적·마을·적 도시에 다가가면 가점한다. 점령·유적 조사·베테랑 승급은 항상 최고점이다. 유닛 해산과 건물 파괴는 하지 않는다 — [저자 PDF](https://diego-perez.net/assets/pdf/papers/TribesAIIDE20.pdf)
- 룰 기반의 약점(저자 기술): 행동을 서로 독립으로 평가해서 전체 계획, 유닛 협동, 자원 관리가 없다 — [저자 PDF](https://diego-perez.net/assets/pdf/papers/TribesAIIDE20.pdf)
- 탐색 에이전트: One-Step Look Ahead, Monte Carlo, MCTS(롤아웃 없이 확장한 상태를 평가, 깊이 20), RHEA(개체 수 1, 길이 20). 공통 상태 평가식은 특징 7개(생산, 연구한 기술 수, 점수, 도시 수, 유닛 수, 처치한 적 수, 도시 레벨 합)의 변화량에 가중치 {5, 4, 0.1, 4, 2, 3, 2}를 곱한 선형 합이다 — [저자 PDF](https://diego-perez.net/assets/pdf/papers/TribesAIIDE20.pdf)
- 실험 설계: 쌍마다 500판(절차 생성 맵 25개 × 20번, 부족을 바꿔 10번씩), 결정마다 전진 모형 호출 2000번. 시간 대신 호출 수로 예산을 정해 하드웨어가 달라도 견줄 수 있게 했다 — [저자 PDF](https://diego-perez.net/assets/pdf/papers/TribesAIIDE20.pdf)
- 결과: RHEA가 1위로 MCTS를 63%, 룰 기반을 58.6% 이겼다. 룰 기반이 2위다. 모든 에이전트가 무작위에는 사실상 100% 이겼다. RHEA는 "꽤 잘하는" 사람 한 명에게 25판을 모두 졌다 — [저자 PDF](https://diego-perez.net/assets/pdf/papers/TribesAIIDE20.pdf)
- 결과(후속 논문이 옮긴 값): 원 논문에서 룰 기반은 MCTS를 56.2% 이겼다 — [Hsu & Perez-Liebana PDF](https://ceur-ws.org/Vol-2862/paper27.pdf)
- 한계: 탐색 에이전트는 큰 분기 수 때문에 상대 턴을 거의 시뮬레이션하지 못한다. 사람 비교는 한 명, 25판이다 — [저자 PDF](https://diego-perez.net/assets/pdf/papers/TribesAIIDE20.pdf)
- 옮겨 쓸 점: "행동별 점수표 방식의 룰 기반이 2위"라는 결과는 룰 기반 기준선을 진지하게 만들어야 한다는 근거다. 예산을 시간이 아니라 전진 모형 호출 수로 고정하는 방식은 CPU 사용량 제한 아래에서 재는 측정에 맞다.

#### [2-2] Hsu, Perez-Liebana (2020). MCTS Pruning in Turn-Based Strategy Games. AIIDE 2020 Workshops (CEUR-WS Vol-2862, paper27). 「부분: 초록·기준선·실험·결과 직접 읽음」

- 서지: Joint Proceedings of the AIIDE 2020 Workshops — [CEUR-WS 권 목차](https://ceur-ws.org/Vol-2862/), [PDF](https://ceur-ws.org/Vol-2862/paper27.pdf)
- 방법: Tribes의 MCTS에 hard pruning 또는 progressive widening을 넣고, 도메인 지식으로 이동 행동을 줄이는 move pruning을 더했다. OEP와 EMCTS는 턴당 행동 수가 고정이라고 가정해서 행동 수가 변하는 Tribes에는 그대로 쓰기 어렵다고 지적했다 — [PDF](https://ceur-ws.org/Vol-2862/paper27.pdf)
- 실험 설계: 쌍마다 5000판(시드 25개 × 200번, 자리 교대), 전진 모형 호출 2000번 — [PDF](https://ceur-ws.org/Vol-2862/paper27.pdf)
- 결과: 가지치기 없는 기본 MCTS는 룰 기반 상대 43.8%, RHEA 상대 37%였다. hard pruning + move pruning은 룰 기반 상대 56.9%, 기본 MCTS 상대 63.3%, RHEA 상대 57.8%다. progressive widening + move pruning은 차례로 57.8%, 62%, 57.7%다. move pruning을 뺀 hard pruning은 54.7%, 61.2%, 54.5%, progressive widening은 55.8%, 60.1%, 57.7%다 — [PDF](https://ceur-ws.org/Vol-2862/paper27.pdf)
- 관찰: 실행된 행동의 58.9%가 이동이었다. 이동은 그 자체로 보상이 거의 없어 탐색을 흩뜨린다 — [PDF](https://ceur-ws.org/Vol-2862/paper27.pdf)
- 한계: hard pruning과 progressive widening의 차이는 유의하지 않을 것 같다고 저자가 적었다. 매개변수는 승률이 가장 높은 설정을 골랐다 — [PDF](https://ceur-ws.org/Vol-2862/paper27.pdf)
- 옮겨 쓸 점: 이동 후보를 도메인 규칙으로 줄이는 것만으로 탐색이 룰 기반을 넘었다. 빔 후보를 만들 때 이동 칸을 먼저 추리는 단계의 근거다.

#### [2-3] Dockhorn, Hurtado-Grueso, Jeurissen, Perez-Liebana (2020). STRATEGA: A General Strategy Games Framework. AIIDE 2020 Workshops (CEUR-WS Vol-2862, paper30). 「부분: 초록·에이전트·실험 직접 읽음」

- 서지: Joint Proceedings of the AIIDE 2020 Workshops — [CEUR-WS 권 목차](https://ceur-ws.org/Vol-2862/), [PDF](https://ceur-ws.org/Vol-2862/paper30.pdf)
- 룰 기반 전투(RBC) 에이전트 설계: 공격을 적 유닛 하나에 모으고 아군은 위험 밖에 둔다. 결정할 때마다 먼저 목표 적을 정하고, 아군마다 "공격할 수 있나, 아군을 치유할 수 있나, 목표에 다가갈 수 있나"를 차례로 시험해 되는 행동을 실행한다. 목표는 고립 점수로 고른다. 고립 점수에는 그 적의 아군이 음으로, 그 적의 적이 양으로 기여하고, 기여량은 유닛 전력을 그 유닛에 닿는 데 걸리는 턴 수로 나눈 값이다. 공격·치유 대상은 전력이 높은 유닛을 우선한다 — [PDF](https://ceur-ws.org/Vol-2862/paper30.pdf)
- 룰 기반 밀기(RBP) 에이전트 설계: 유닛마다 적 옆 칸까지의 최단 경로를 구해 "경로 길이 + 거기서 적을 죽이는 데 걸릴 추정 시간"으로 점수를 매기고, 점수가 낮은 경로부터 "한 턴 따라가면 내 유닛이 위험해지는가"를 검사해 안전한 것을 배정한다 — [PDF](https://ceur-ws.org/Vol-2862/paper30.pdf)
- 평가식(Strength Difference Heuristic): 유닛 전력을 속성(최대 체력, 공격력, 이동 범위)을 유닛 종류 중 최댓값으로 나눈 것의 선형 합으로 잡는다. 현재 체력 같은 변하는 값은 넣지 않았다 — [PDF](https://ceur-ws.org/Vol-2862/paper30.pdf)
- 실험 설계: 게임 세 가지에서 룰 기반, RHEA, MCTS, OSLA의 총당. 대전마다 50판(무작위 초기 상태 25개 × 자리 바꿔 2번), 행동마다 전진 모형 호출 2000번, 30턴이 지나면 무승부. RHEA는 개체 수 1·길이 5·변이율 0.1, MCTS는 롤아웃 길이 3. 두 탐색 에이전트 모두 상대 턴을 건너뛰고 자기 행동열만 최적화한다 — [PDF](https://ceur-ws.org/Vol-2862/paper30.pdf)
- 결과: RBC의 평균 승률은 Kings 0.92, Healers 0.82다. MCTS와 RHEA는 OSLA는 이겼지만 RBC에는 상대가 되지 않았다. RBP는 OSLA 상대 1.00, RHEA 상대 0.74였지만 MCTS에는 0.46으로 졌다 — [PDF](https://ceur-ws.org/Vol-2862/paper30.pdf)
- 한계: 저자가 결과를 "순전히 예시용"이라고 적었다. 대전마다 50판이다 — [PDF](https://ceur-ws.org/Vol-2862/paper30.pdf)
- 옮겨 쓸 점: 고립 점수로 집중 공격 대상을 고르는 규칙은 평가식의 "협공" 항목으로 바로 옮길 수 있다. 현재 체력을 안 보는 평가식을 쓴 탐색이 룰 기반에 진 사례여서 평가식 항목 선택의 반면교사이기도 하다.

#### [2-4] Perez-Liebana, Dockhorn, Hurtado Grueso, Jeurissen (2020). The Design Of "Stratega": A General Strategy Games Framework. arXiv:2009.05643. 「전문」

- 서지: arXiv 사전 공개(7쪽), 학회 게재 정보는 arXiv에 없다 — [arXiv](https://arxiv.org/abs/2009.05643), [arXiv PDF](https://arxiv.org/pdf/2009.05643)
- 내용: n×m 격자, 유닛이 한 턴에 행동을 하나 이상 하고 플레이어가 유닛 전부를 조종한다. 타일·유닛·행동·승리 조건을 YAML로 정의한다. 유닛 진입이나 턴 종료에 걸리는 트리거·효과(턴 끝 전원 피해, 구멍에 들어가면 즉사)를 설정으로 넣을 수 있다 — [arXiv PDF](https://arxiv.org/pdf/2009.05643)
- 룰 기반 대비: 제공되는 룰 기반 에이전트는 전투, 특수 능력, 주변 환경 활용에 각각 초점을 둔 기준선이다. 초기 실험에서 MCTS와 RHEA의 성능은 표본 룰 기반 에이전트에 못 미쳤다고 적었다 — [arXiv PDF](https://arxiv.org/pdf/2009.05643)
- 옮겨 쓸 점: "턴 끝 피해, 밟으면 죽는 칸" 같은 환경 효과를 트리거로 정의해 전진 모형에 넣은 설계는 환경 기믹을 시뮬레이터에 넣는 방식의 참고가 된다.

#### [2-5] Stratega 후속(상태 추상화 MCTS) 「초록 또는 서지」

- Xu, Hurtado-Grueso, Jeurissen, Perez Liebana, Dockhorn (2022). Elastic Monte Carlo Tree Search with State Abstraction for Strategy Game Playing. IEEE CoG 2022, 369–376. 초록: 트리 마디를 상태 추상화로 묶었다가 반복 횟수 문턱에서 다시 푸는 방식으로 MCTS 기준선을 큰 차이로 이기고 트리 크기를 10분의 1로 줄였다고 적었다 — [Crossref](https://api.crossref.org/works/10.1109/CoG51982.2022.9893587), [arXiv](https://arxiv.org/abs/2205.15126)
- Xu, Perez-Liebana, Dockhorn (2024). Strategy Game-Playing with Size-Constrained State Abstraction. IEEE CoG 2024. 초록: 한 묶음에 넣는 마디 수의 상한을 두면 추상화를 중간에 버릴 필요가 없었고 전략 게임 3개에서 이전 방법을 앞섰다고 적었다 — [arXiv](https://arxiv.org/abs/2408.06202)
- Dockhorn, Hurtado-Grueso, Jeurissen, Xu, Perez-Liebana (2021). Game State and Action Abstracting Monte Carlo Tree Search for General Strategy Game-Playing. IEEE CoG 2021, 1–8. 서지만 확인했다 — [Crossref](https://api.crossref.org/works/10.1109/CoG52621.2021.9619029)
- 이 세 논문이 룰 기반 에이전트와 견준 수치를 실었는지는 확인하지 못했다.

#### [2-6] Justesen, Uth, Jakobsen, Moore, Togelius, Risi (2019). Blood Bowl: A New Board Game Challenge and Competition for AI. IEEE CoG 2019, 1–8. 「부분: 초록·복잡도·기준 에이전트·예비 결과 직접 읽음」

- 서지: DOI 10.1109/CIG.2019.8848063 — [Crossref](https://api.crossref.org/works/10.1109/CIG.2019.8848063), [저자 PDF](https://njustesen.github.io/njustesen/publications/justesen2019blood.pdf)
- 대상: Blood Bowl(완전 관측, 확률적, 턴제, 격자 판). 한 턴에 자기 말 전부를 여러 번 움직일 수 있다. 턴당 분기 수를 분석으로 10^50, 무작위 에이전트 측정으로 약 10^30, 스크립트 봇 GrodBot 측정으로 약 4.8×10^51로 추정했다 — [저자 PDF](https://njustesen.github.io/njustesen/publications/justesen2019blood.pdf)
- 스크립트 봇 GrodBot 설계: 걸음마다 모든 선수의 모든 가능한 수에 점수를 매겨 가장 높은 것을 실행하고, 턴 종료의 점수는 0이라서 양수인 수가 없으면 턴을 넘긴다. 수의 점수는 "성공 확률 × (목적의 가치에 규칙으로 보정한 값)"이다. 성공 확률은 확률을 비용으로 삼은 다익스트라 경로 탐색으로 구한다. 목적의 가치는 숙련자의 감으로 정한 뒤 자기 대전을 보며 손으로 조정했다. 저자는 실력을 신참 선수보다 조금 위로 추정했다 — [저자 PDF](https://njustesen.github.io/njustesen/publications/justesen2019blood.pdf)
- 결과: 무작위 에이전트끼리 350,000판에서 득점이 한 번도 없었다. GrodBot은 무작위 상대 10판을 모두 이겼고 판당 평균 4.2득점이었다. 강화학습(A2C)은 선수 1·3·5명의 축소판에서만 무작위 상대로 학습 결과를 보였다 — [저자 PDF](https://njustesen.github.io/njustesen/publications/justesen2019blood.pdf)
- 한계: GrodBot 평가는 10판이다. 전체 판 크기에서 학습 에이전트와 스크립트 봇을 견준 수치는 이 논문에 없다 — [저자 PDF](https://njustesen.github.io/njustesen/publications/justesen2019blood.pdf)
- 옮겨 쓸 점: "성공 확률 × 목적 가치"로 수의 점수를 내는 구조는 명중·기믹 발동 같은 확률 요소가 있는 판의 평가식 틀로 쓸 수 있다. 무작위 기준선이 아예 득점을 못 하는 게임에서는 무작위 대비 승률이 변별력이 없다는 점도 기준선 선택에 참고가 된다.

#### [2-7] Pezzotti (2021). MimicBot: Combining Imitation and Reinforcement Learning to win in Bot Bowl. arXiv:2108.09478. 「초록」

- 서지: arXiv 사전 공개 — [arXiv](https://arxiv.org/abs/2108.09478)
- 초록: 그때까지 어떤 기계 학습 방법도 도메인 지식을 쓴 스크립트 봇을 이기지 못했다고 적었다. 모방 학습과 강화학습을 섞은 MimicBot이 스크립트 에이전트를 꾸준히 이겼고 Bot Bowl III에서 우승했다 — [arXiv](https://arxiv.org/abs/2108.09478)
- 승률 수치는 초록에 없어 적지 않았다.
- 옮겨 쓸 점: 학습 기반 AI가 스크립트 봇을 넘는 데 대회 3회가 걸렸다는 경과는 "룰 기반 기준선이 얼마나 센가"를 발표에서 설명할 때 쓸 수 있다.

#### [2-8] TUBSTAP과 그 밖의 플랫폼 「위 항목 참조, 일부 초록」

- TUBSTAP의 두 논문 [1-8], [1-9]에는 룰 기반 에이전트와 견준 결과가 없다. 비교 상대는 몬테카를로 계열과 대회 상위 프로그램이다 — [JAIST 저장소 PDF](https://dspace02.jaist.ac.jp/dspace/bitstream/10119/12992/1/21679.pdf)
- Kimura, Ikeda (2020). High-performance Algorithms using Deep Learning in Turn-based Strategy Games. ICAART 2020, 555–562. 초록: 턴제 전략 게임에 AlphaZero식 방법을 쓰기 위해 탐색 트리로 신경망의 데이터 표현 문제를 풀었고, 학습에 쓰지 않은 새 맵에서 기존 알고리즘 상대 85% 넘는 승률을 냈다고 적었다. 기존 알고리즘이 무엇인지와 판 수는 초록에 없다 — [Crossref](https://api.crossref.org/works/10.5220/0008956105550562), [Semantic Scholar](https://api.semanticscholar.org/graph/v1/paper/DOI:10.5220/0008956105550562?fields=title,abstract,venue,year,authors)
- Saadat, Zhao (2022). Exploring Adaptive MCTS with TD Learning in miniXCOM. AIIDE Workshop on Experimental AI in Games (EXAG 2022). 초록: XCOM을 줄인 턴제 전술 게임 miniXCOM에서 사전 학습 없이 시간차 학습으로 적응하는 MCTS-TD를 보였고 상대에 대한 성적이 나아졌다고 적었다. 상대가 무엇인지는 초록에 없다 — [arXiv](https://arxiv.org/abs/2210.05014)
- Goodman, Risi, Lucas (2020). AI and Wargaming. arXiv:2009.08922. 초록: 워게임의 관점에서 게임 AI 최신 기술을 검토하고, 워게임이 보통의 AI 시험대와 다른 점과 거기에 맞는 기법을 묻는 서베이다 — [arXiv](https://arxiv.org/abs/2009.08922)
- 참고 서베이(서지만 확인): Ontañón 외 (2013), A Survey of Real-Time Strategy Game AI Research and Competition in StarCraft, IEEE TCIAIG 5(4), 293–311 — [Crossref](https://api.crossref.org/works/10.1109/TCIAIG.2013.2286295)
- 참고 서베이(서지만 확인): Świechowski 외 (2022), Monte Carlo Tree Search: a review of recent modifications and applications, Artificial Intelligence Review 56(3), 2497–2562 — [Crossref](https://api.crossref.org/works/10.1007/s10462-022-10228-y)

### Inferences

- 세 플랫폼의 룰 기반 에이전트는 구조가 같다. 가능한 행동마다 손으로 만든 점수를 매기고 가장 높은 것을 하나 실행한 뒤 다시 점수를 매긴다. 공통 약점도 같다. 행동을 서로 독립으로 봐서 유닛 협동이 없다. "평가식 가중치 + 빔 탐색으로 한 턴을 한꺼번에 계획"하는 방식은 바로 이 약점을 겨냥한 것이어서, 비교 실험에서 "행동별 점수표 탐욕" 에이전트를 기준선으로 두면 계획의 효과만 따로 보일 수 있다.
- 기본형 MCTS·RHEA가 룰 기반에 진 이유로 저자들이 든 것은 큰 분기 수, 상대 턴을 못 보는 얕은 탐색, 현재 체력을 안 보는 평가식이다. 탐색이 이긴 경우는 이동 가지치기(Tribes)나 스크립트 포트폴리오(Stratega, Tribes)를 넣은 뒤다. 즉 승부를 가른 것은 탐색 알고리즘의 종류보다 도메인 지식을 넣은 자리였다.
- 판 수는 대전마다 50판(Stratega 워크숍)에서 5000판(Tribes 가지치기)까지 다양하다. 55~60%대 승률 차이를 말하는 논문은 500판 이상을 썼다.

### Gaps

- Battle for Wesnoth를 쓴 영어 학술 논문은 확인하지 못했다. arXiv API의 "Battle for Wesnoth" 검색은 결과가 없었고 Crossref 검색도 관련 논문을 주지 않았다. 웹 검색에서 나온 것은 McGill 대학 석사 논문(2013, Wesnoth에서 AI 구성 요소를 진화)의 요약뿐이고 열어 보지 못했다(https://escholarship.mcgill.ca/downloads/bk128f395).
- Hero Academy 연구는 1장의 세 논문([1-1], [1-3], [1-4]) 외에 찾지 못했다. 이 게임에는 "룰 기반 에이전트"라고 부를 만한 것이 Greedy Action뿐이다.
- Bot Bowl 대회의 회차별 순위와 스크립트 봇 대 학습 봇의 승률 수치는 확인하지 못했다.
- Advance Wars 원작이나 Fire Emblem 원작을 직접 쓴 탐색·룰 기반 비교 논문은 찾지 못했다. Politecnico di Milano 학위 논문(ADAPTA를 Advance Wars 원작으로 확장)은 검색 요약만 봤다.

## 룰 기반 AI 자체를 개선·자동 조정한 연구는 무엇이 있나? 턴제 전술에 적용한 사례와 결과는?

### Takeaway

턴제 전술에 직접 적용한 것으로 확인한 사례는 영향력 지도의 가중치를 진화로 찾은 Bergsma & Spronck (2008)과, 스크립트 포트폴리오·탐색 매개변수를 NTBEA로 조정한 Stratega 연구, 스크립트 가중치를 MAP-Elites로 찾은 Tribes 연구다. 공통된 교훈은 한 상대에 맞춰 조정한 AI는 그 상대만 이기고 전술들 사이에 가위바위보 관계가 생긴다는 것이다.

### Cited Findings

#### [3-1] Bergsma, Spronck (2008). Adaptive Spatial Reasoning for Turn-based Strategy Games. AIIDE 2008, 4(1), 161–166. 「전문」

- 서지: DOI 10.1609/aiide.v4i1.18690 — [Crossref](https://api.crossref.org/works/10.1609/aiide.v4i1.18690), [AAAI PDF](https://cdn.aaai.org/AIIDE/2008/AIIDE08-027.pdf)
- 대상: Advance Wars를 줄인 자작 게임 Simple Wars. 2차원 타일 맵, 지형별 이동 비용과 방어 보너스, 유닛 3종(보병·전차·대전차)의 가위바위보 상성, 유닛마다 턴에 이동 한 번과 공격(또는 다른 행동) 한 번. 실험은 적 10기 격파가 목표이고 동시에 4기까지만 조종한다 — [AAAI PDF](https://cdn.aaai.org/AIIDE/2008/AIIDE08-027.pdf)
- 구조(ADAPTA): 전략 층이 자산(유닛·자원)을 경매로 전술 모듈들에 나눠 주고, 전술 모듈은 입찰 생성·효용 계산·행동 생성을 맡는다. 이 논문은 전투 담당인 Extermination 모듈만 다뤘다 — [AAAI PDF](https://cdn.aaai.org/AIIDE/2008/AIIDE08-027.pdf)
- 방법(영향력 지도): 타일마다 I(x, y) = Σ p(w(o), δ(o, x, y))로 값을 낸다. o는 게임 객체, δ는 거리 함수, p는 전파 함수다. 객체 종류별로 지도를 따로 만들고, 출력이 둘인 신경망이 층들을 합쳐 "그 칸으로 이동하고 싶은 정도" 지도와 "그 칸을 공격하고 싶은 정도" 지도를 동시에 만든다. 유닛은 갈 수 있는 칸 중 값이 가장 높은 칸을 고른다 — [AAAI PDF](https://cdn.aaai.org/AIIDE/2008/AIIDE08-027.pdf)
- 방법(자동 조정): 함수 꼴은 고정하고 신경망 가중치만 진화 알고리즘으로 찾는다. 적합도는 고정 상대와 양쪽 시작 위치에서 둔 판 결과의 평균이다 — [AAAI PDF](https://cdn.aaai.org/AIIDE/2008/AIIDE08-027.pdf)
- 실험 1(차례로 상대 바꾸기): 돌격 스크립트(가장 가까운 적에게 가서 가능하면 공격)를 첫 상대로 삼아 이기는 AI를 만들고, 그 AI를 다음 상대로 삼기를 10번 되풀이했다. 매번 직전 상대는 이겼다(반복별 최대 적합도 0.473, 0.326, 0.486, 0.286, 0.591, 0.500, 0.357, 0.302, 0.300, 0.457). 그러나 11개 AI를 서로 붙였더니 평균 성적은 반복이 지나도 오르지 않았다 — [AAAI PDF](https://cdn.aaai.org/AIIDE/2008/AIIDE08-027.pdf)
- 실험 1의 분석: 만들어진 AI는 세 전술로 나뉘었다. 방어(기지 근처에 모여 있다 건드리면 공격), 기지 공세, 유닛 공세. 돌격은 두 공세 전술을 이기지만 방어에 지고, 방어는 두 공세 전술에 진다. 어느 전술도 나머지를 지배하지 않았다 — [AAAI PDF](https://cdn.aaai.org/AIIDE/2008/AIIDE08-027.pdf)
- 실험 2(여러 상대 동시에): 돌격·방어·유닛 공세 세 상대를 목표 셋으로 놓고 SPEA2(파레토 지배 기반 다목적 진화)로 학습했다. 지배당하지 않는 개체 28개가 나왔고, 학습에 쓰지 않은 AI 8개로 시험했다. 가장 좋은 개체는 대회에서 다음 개체보다 평균 적합도가 약 25% 높았다. 이 개체는 적이 사거리에 들어올 때까지 기다렸다가 전 유닛을 한꺼번에 보내는, 학습 상대들에 없던 전술을 썼다 — [AAAI PDF](https://cdn.aaai.org/AIIDE/2008/AIIDE08-027.pdf)
- 한계(저자 기술 포함): 실험 2는 시간이 많이 들어 한 번만 돌렸다. 전투 모듈만 다뤘고 경매 층은 시험하지 않았다. 맵이 작고 상대가 스크립트와 생성된 AI뿐이다. 안개 실험 결과는 비슷했다고만 적었다 — [AAAI PDF](https://cdn.aaai.org/AIIDE/2008/AIIDE08-027.pdf)
- 옮겨 쓸 점: 평가식 가중치를 각본 플레이어 하나에 맞춰 조정하면 그 각본만 이기는 가중치가 나온다는 직접 증거다. 각본 플레이어 여러 종을 목표 여러 개로 두고 조정한 뒤, 조정에 쓰지 않은 각본으로 다시 재는 절차를 그대로 가져올 수 있다. 성향 프리셋끼리 가위바위보 관계가 생기는지 총당으로 확인하는 것도 같은 실험에서 나온다.

#### [3-2] Spronck, Ponsen, Sprinkhuizen-Kuyper, Postma (2006). Adaptive game AI with dynamic scripting. Machine Learning 63(3), 217–248. 「초록 요약」

- 서지: DOI 10.1007/s10994-006-6205-6 — [Crossref](https://api.crossref.org/works/10.1007/s10994-006-6205-6), [Maastricht 대학 연구 정보 페이지](https://cris.maastrichtuniversity.nl/en/publications/adaptive-game-ai-with-dynamic-scripting)
- 초록(가져오기 도구가 요약해 준 내용): 상용 게임의 온라인 학습은 계산 요건 넷(빠름, 효과, 강건함, 효율)과 기능 요건 넷(명료함, 다양함, 일관됨, 조절 가능함)을 채워야 한다고 주장한다. 적응형 규칙 기반에서 게임 AI를 즉석에서 만들어 내는 dynamic scripting을 제안했다. 모의 롤플레잉 게임에서 수작업 전술들을 상대로 시험했고, 사람 실력에 난이도를 맞추는 확장을 넣었으며, Neverwinter Nights에 구현했다 — [Maastricht 대학 연구 정보 페이지](https://cris.maastrichtuniversity.nl/en/publications/adaptive-game-ai-with-dynamic-scripting)
- 원문은 Springer 인증 리다이렉트 때문에 열지 못했다. 가중치 갱신 식과 수치 결과는 적지 않았다.
- 옮겨 쓸 점: 기능 요건 넷(명료함, 다양함, 일관됨, 조절 가능함)은 룰 기반 적 AI의 품질을 승률 밖에서 따지는 점검표로 쓸 수 있다.

#### [3-3] NTBEA로 에이전트 매개변수 조정 「초록, 적용 사례는 전문」

- Lucas, Liu, Perez-Liebana (2018). The N-Tuple Bandit Evolutionary Algorithm for Game Agent Optimisation. arXiv:1802.05991 (저자 코멘트: WCCI 2018 채택 최종본). 초록: 잡음이 크고 평가가 비싼 이산 조합 최적화용 알고리즘으로, 게임 기반 초매개변수 최적화 문제 두 개에서 격자 탐색과 분포 추정 알고리즘을 유의하게 앞섰다 — [arXiv](https://arxiv.org/abs/1802.05991)
- Kunanusont, Gaina, Liu, Perez-Liebana, Lucas (2017). The N-Tuple Bandit Evolutionary Algorithm for Automatic Game Improvement. arXiv:1705.01080 (저자 코멘트: CEC 2017). 초록: 표본을 뽑지 않은 점의 적합도를 모형으로 추정하고 밴딧 방식으로 탐험과 활용을 맞춘다 — [arXiv](https://arxiv.org/abs/1705.01080)
- 턴제 전술 적용: Stratega에서 알고리즘·게임마다 조합 100개를, 조합 하나당 룰 기반 상대 20판으로 평가했다. 결과로 게임마다 다른 포트폴리오와 매개변수가 나왔다 — [Dockhorn 외 2021 PDF](https://arxiv.org/pdf/2104.10429)
- 옮겨 쓸 점: 평가식 가중치를 이산 값 몇 개(예: 0, 0.25, 0.5, 0.75, 1)로 두고 잡음 많은 승률을 목표로 조정할 때 쓸 수 있는 알고리즘이다. 조합 하나에 20판이면 잡음이 크다는 점은 감안해야 한다.

#### [3-4] 스크립트 가중치를 MAP-Elites로 찾기 「전문, 상세는 [4-1]」

- Tribes에서 스크립트 57개 중 11개의 가중치를 값 5개로 두고(탐색 공간 5^11 ≈ 5×10^7) MAP-Elites로 찾았다. 행동 지표 두 개로 만든 격자의 칸마다 승률이 가장 높은 가중치 하나만 남긴다 — [Perez-Liebana 외 2021 PDF](https://arxiv.org/pdf/2104.08641)

#### [3-5] 손 조정 사례

- Bot Bowl의 GrodBot은 목적별 가치를 숙련자의 감으로 정한 뒤 자기 대전을 보며 손으로 조정했다 — [저자 PDF](https://njustesen.github.io/njustesen/publications/justesen2019blood.pdf)
- Tribes의 상태 평가식 가중치 {5, 4, 0.1, 4, 2, 3, 2}는 특징의 크기와 상대적 중요도를 나타내도록 조정했다고만 적혀 있다 — [저자 PDF](https://diego-perez.net/assets/pdf/papers/TribesAIIDE20.pdf)
- Hero Academy의 평가식은 수작업이고 기계 학습으로 고치는 것을 뒤 과제로 남겼다 — [AAAI PDF](https://cdn.aaai.org/ojs/13023/13023-52-16540-1-2-20201228.pdf)

### Inferences

- 확인한 턴제 전술 논문 대부분은 평가식 가중치를 손으로 정했다. 가중치를 자동 조정하고 그 과정을 보고한 것은 Bergsma & Spronck와 Stratega·Tribes의 QMUL 연구뿐이다. 평가식 가중치의 민감도(가중치를 흔들었을 때 승률이 얼마나 변하나)를 체계적으로 보고한 논문은 찾지 못했다.
- 자동 조정의 목표가 "고정 상대 승률" 하나일 때 과적합이 생긴다는 점은 Bergsma & Spronck의 실험 1이 가장 분명하게 보였다. Dockhorn 외 2021에서도 룰 기반 상대로 조정한 S-PRHEA·POE가 룰 기반은 이겼지만 서로 간 총당에서는 약했다.
- 영향력 지도는 "이동 선호 지도"와 "공격 선호 지도"를 따로 내는 형태로 쓰였다. 환경 기믹의 위험 예측을 지도 한 층으로 더하는 것은 이 구조의 자연스러운 확장이다.

### Gaps

- dynamic scripting을 격자 기반 턴제 전술 게임에 적용한 논문은 찾지 못했다. 웹 검색 결과는 원 논문과 격투 게임·RTS 변형뿐이었다.
- 사례 기반 추론·계획을 턴제 전략에 쓴 연구는 Bergsma & Spronck의 관련 연구 절에 인용된 것으로만 확인했다(Sánchez-Pelegrín 외 2005의 Civilization 복제판 CBR, Obradović 2006, Ulam 외 2004의 Freeciv 도시 방어, Hinrichs & Forbus 2007의 Freeciv HTN+유추 학습, Bryant & Miikkulainen 2007의 사람 예시 기반 신경 진화). 제목과 게재처는 직접 확인하지 못했다.
- 평가식 가중치를 진화로 조정한 카드 게임·보드 게임 연구는 범위(격자 다유닛 전투) 밖이라 조사하지 않았다.

## 적 AI의 "세기"가 아니라 "재미·사람다움·난이도 조절·성향"을 다룬 논문은 무엇이 있고, 무엇을 어떻게 측정했나? 게임 AI의 평가 방법론을 다룬 논문은?

### Takeaway

턴제 전략에서 성향을 직접 다룬 것은 Tribes의 Portfolio MCTS + MAP-Elites 논문으로, 성향을 행동 지표 두 개의 격자 위치로 정의하고 승률을 함께 유지했는지를 500판 검증으로 쟀다. 재미는 설문(Prismata 95명, Fire Emblem류 12명)으로 쟀는데 표본이 작거나 유의한 차이가 없었고, 평가 방법론은 보고 지침(Volz & Naujoks)과 Nash 평균(Balduzzi 외)이 있을 뿐 턴제 전술에 특화된 통계 지침 논문은 찾지 못했다.

### Cited Findings

#### [4-1] Perez-Liebana, Guerrero-Romero, Dockhorn, Xu, Hurtado, Jeurissen (2021). Generating Diverse and Competitive Play-Styles for Strategy Games. IEEE CoG 2021, 1–8. 「전문」

- 서지: DOI 10.1109/CoG52621.2021.9619094, arXiv:2104.08641 — [Crossref](https://api.crossref.org/works/10.1109/CoG52621.2021.9619094), [arXiv PDF](https://arxiv.org/pdf/2104.08641)
- 문제 설정: 승률만 높이는 연구와 달리 "서로 다른 플레이 스타일을 내면서 경쟁력을 유지"하는 것을 목표로 한다. 대상은 Tribes(턴제 전략, 턴 분기 수 평균이 초반 10^7, 종반 10^23)다 — [arXiv PDF](https://arxiv.org/pdf/2104.08641)
- 방법(스크립트): 스크립트 57개를 세 종류로 나눴다. wrapper(실행 방법이 하나뿐인 행동), best-choice(선택지 중 가장 좋은 것), style-choice(플레이 방식에 따라 다른 선택을 내놓는 것). 스크립트는 행동과 함께 그 행동의 가치 v(a) ∈ [0, 1]를 돌려준다 — [arXiv PDF](https://arxiv.org/pdf/2104.08641)
- 방법(Portfolio MCTS): 트리의 간선이 "스크립트를 행위자에 배정한 것"이다. Progressive Bias 항을 v(a) × w_σ / (1 + N(s, a))로 넣고, Progressive Unpruning으로 방문 수가 문턱을 넘으면 가치가 높은 마디 일부만 남겼다가 차츰 되살린다. 문턱과 남기는 수는 그때의 행동 수에 비례하게 했다 — [arXiv PDF](https://arxiv.org/pdf/2104.08641)
- 결과(세기, 표 I, 각 500판 = 맵 25개 × 20번, 자리 교대): 기본 MCTS 상대 승률은 P-MCTS 65.60%, P-MCTS(B) 65.40%, P-MCTS(PU) 68.60%다. RHEA 상대 승률은 기본 MCTS 37.00%, P-MCTS 56.40%, P-MCTS(B) 55.60%, P-MCTS(PU) 67.80%다. 턴 분기 수는 초반 10^3, 종반 10^10으로 줄었다 — [arXiv PDF](https://arxiv.org/pdf/2104.08641)
- 관찰: Progressive Unpruning을 넣으면 점수, 연구한 기술 비율 같은 지표는 낮아지는데 승률은 올랐다. 이기는 데 필요한 것은 상대 수도 점령뿐이기 때문이라고 저자가 해석했다 — [arXiv PDF](https://arxiv.org/pdf/2104.08641)
- 방법(성향 만들기): 스크립트 가중치 벡터를 MAP-Elites로 진화시킨다. 개체 하나를 맵 5개 × 4번 = 20판으로 평가하고, 대전 기록에서 행동 지표 두 개를 뽑아 격자의 칸을 정한다. 칸마다 승률이 가장 높은 개체(동률이면 평균 점수) 하나만 남긴다. 가중치는 연구·생산 스크립트 11개만 진화시키고 값은 0, 0.25, 0.5, 0.75, 1.0 다섯 가지다. 무작위 개체 40개로 시작해 500번 반복했다. 상대는 항상 기본 MCTS다 — [arXiv PDF](https://arxiv.org/pdf/2104.08641)
- 행동 지표 세 쌍: (공격 행동 수, 지원 유닛이 원거리 쪽인지 근접 쪽인지의 차), (방어 유닛 생산 수, 승리한 턴), (턴당 연구 진척의 기울기, 턴당 영토 확장의 기울기). 격자에 남은 개체는 차례로 30개, 23개, 14개다 — [arXiv PDF](https://arxiv.org/pdf/2104.08641)
- 결과(검증, 표 II): 격자의 반대쪽 모서리에서 두 개체씩 골라 500판(맵 25개)으로 다시 쟀다. 예: 공격 많고 원거리 지원인 개체는 진화 때 승률 60%·공격 12.6·지원 3.65였고 검증에서 55.2%·13.83·3.792였다. 방어 유닛을 거의 안 뽑고 일찍 이기는 개체는 75%·0.4·23.1턴이 검증에서 75.2%·0.8·22.9턴이었다. 반면 방어 유닛을 많이 뽑고 늦게 이기는 개체는 승리 턴이 39.5에서 21.6으로 크게 달라졌다 — [arXiv PDF](https://arxiv.org/pdf/2104.08641)
- 한계(저자 기술): "승리한 턴"처럼 승패에 묶인 지표는 이긴 판에서만 잴 수 있어 표본이 줄고(20판 중 12판) 분산이 커진다. 칸마다 지금까지의 최고 개체를 남기므로 진화 중 승률은 낙관적으로 치우친다. 어떤 지표가 원하는 행동을 잡아내는지는 사람이 골라야 한다. 상대가 한 종류다 — [arXiv PDF](https://arxiv.org/pdf/2104.08641)
- 응용(저자 제안): 격자의 서로 다른 칸에서 개체를 골라 상대 AI의 난이도 단계를 만들 수 있다 — [arXiv PDF](https://arxiv.org/pdf/2104.08641)
- 옮겨 쓸 점: 성향 프리셋을 "행동 지표 두 축의 좌표"로 정의하고, 프리셋마다 지표 값과 승률을 조정 때와 다른 큰 묶음에서 다시 재 표로 보이는 절차를 그대로 쓸 수 있다. 승패에 묶인 지표를 성향 축으로 쓰지 말라는 경고도 측정 설계에 바로 반영할 수 있다.

#### [4-2] Churchill, Buro (2015)의 사용자 설문 「전문, 서지는 [1-5]」

- 설계 목표: 상용 게임의 AI는 세기를 최대화하는 것이 아니라 사용자 경험이 목표이고, 새 플레이어 학습, 숙련자 연습, 다시 할 맛, 게임 변경에 대한 강건함을 설계 목표로 들었다 — [AAAI PDF](https://cdn.aaai.org/ojs/12787/12787-52-16304-1-2-20201228.pdf)
- 측정: 10일간 온라인 설문, 응답 95건, 7점 척도 6문항, 평균이 4를 넘으면 성공으로 봤다. 평균은 전반 경험 5.55, 새 플레이어 학습 도구 6.13, 숙련자 연습 도구 3.78, 난이도 단계가 설명과 맞는가 4.86, 비슷한 게임의 AI보다 즐거운가 5.47이다 — [AAAI PDF](https://cdn.aaai.org/ojs/12787/12787-52-16304-1-2-20201228.pdf)
- 사람다움의 간접 증거: 클릭 시간을 무작위로 준 봇이 랭크전 약 200판 동안 사람이 아니라는 지적을 받지 않았다 — [AAAI PDF](https://cdn.aaai.org/ojs/12787/12787-52-16304-1-2-20201228.pdf)
- 강건함: AI를 넣은 뒤 14개월 동안 유닛 밸런스 변경이 수십 번 있었지만 구조 변경이 필요 없었다 — [AAAI PDF](https://cdn.aaai.org/ojs/12787/12787-52-16304-1-2-20201228.pdf)
- 옮겨 쓸 점: 시뮬레이터 측정(세기 순서)과 사람 설문(경험)을 한 논문에서 같이 보고한 구성이 발표의 틀로 쓸 만하다.

#### [4-3] Smid, van der Putten, Plaat (2025). Mirror Mode in Fire Emblem: Beating Players at their own Game with Imitation and Reinforcement Learning. arXiv:2512.11902. 「초록 앞부분 직접, 본문은 요약 경유」

- 서지: arXiv 사전 공개(2025-12-10), 소속 LIACS, Leiden University. 학회 게재 정보는 확인하지 못했다 — [arXiv](https://arxiv.org/abs/2512.11902)
- 문제 설정(초록): 턴제 게임의 적 전략은 놀랍고 예측하기 어려워야 한다는 전제에서, 적 AI가 플레이어 자신의 전략을 흉내 내는 "Mirror Mode"를 제안했다 — [arXiv](https://arxiv.org/abs/2512.11902)
- 대상(요약 경유): Unity로 만든 Fire Emblem Heroes 단순화판, 6×8 격자, 팀당 유닛 4기 — [arXiv HTML](https://arxiv.org/html/2512.11902)
- 방법(요약 경유): 참가자의 플레이 기록으로 Behavioral Cloning과 GAIL을 PPO와 결합해 참가자마다 에이전트를 학습했다. 기준 적 AI는 "사거리 안에 목표가 있으면 공격하고 아니면 대기하거나 접근"하는 룰 기반 탐욕 AI다 — [arXiv HTML](https://arxiv.org/html/2512.11902)
- 측정과 결과(요약 경유): 전략 게임 경험자 12명(통제 6, 실험 6), 만족도 9문항 5점 척도와 면담. 만족도 차이는 유의하지 않았다(대응 t 검정 p = 0.2566, 0.1144). 학습된 에이전트는 공격을 거의 하지 않았고 방어적 행동의 모방만 잘됐다고 적었다. 행동 지표로는 처치, 사망, 공격, 이동, 상성 유리·불리 공격, 유효 공격, 승리를 셌다 — [arXiv HTML](https://arxiv.org/html/2512.11902)
- 한계(요약 경유): 표본이 작다. 공격 모방이 약했다. 학습 100만 스텝이 부족했을 수 있다 — [arXiv HTML](https://arxiv.org/html/2512.11902)
- 옮겨 쓸 점: SRPG 적 AI의 "성향"을 재는 행동 지표 목록(공격 수, 이동 수, 상성 유리 공격 수 등)을 참고할 수 있다. 룰 기반 탐욕 AI가 참가자에게 "매우 어렵다"고 느껴졌다는 보고(요약 경유)는 세기와 체감 난이도가 다르다는 사례다.

#### [4-4] Holmgård, Green, Liapis, Togelius (2019). Automated Playtesting With Procedural Personas Through MCTS With Evolved Heuristics. IEEE Transactions on Games 11(4), 352–362. 「부분: 초록·게임·페르소나 정의 직접 읽음」

- 서지: DOI 10.1109/TG.2018.2808198, arXiv:1802.06881 — [Crossref](https://api.crossref.org/works/10.1109/TG.2018.2808198), [arXiv PDF](https://arxiv.org/pdf/1802.06881)
- 대상: MiniDungeons 2. 결정적인 턴제 로그라이크, 10×20 타일 격자 — [arXiv PDF](https://arxiv.org/pdf/1802.06881)
- 방법: 페르소나를 효용 함수로 정의한다. 네 가지 원형(출구로 달리는 Runner, 몬스터를 죽이는 Monster Killer, 보물을 모으는 Treasure Collector, 다 하는 Completionist)을 설계 경험으로 정했다. 에이전트는 MCTS이고, 마디 선택 기준(UCB1)을 진화로 찾은 식으로 바꿨다 — [arXiv PDF](https://arxiv.org/pdf/1802.06881)
- 용도: 사람 피드백이 없을 때 레벨을 자동으로 시험하는 "합성 플레이테스터"다. 적 AI가 아니라 플레이어 모형이다 — [arXiv PDF](https://arxiv.org/pdf/1802.06881)
- 수치 결과는 읽은 범위에 없어 적지 않았다.
- 옮겨 쓸 점: 성향을 "평가식(효용 함수)의 차이"로 정의하는 방식은 가중치 프리셋과 같은 발상이다. 각본 플레이어 쪽을 원형 몇 개(돌격형, 수비형, 수집형)로 나눠 적 AI를 재는 상대 묶음을 만드는 데도 쓸 수 있다.
- 선행 논문(서지만 확인): Holmgård, Liapis, Togelius, Yannakakis (2014), Evolving personas for player decision modeling, IEEE CIG 2014, 1–8 — [Crossref](https://api.crossref.org/works/10.1109/CIG.2014.6932911)

#### [4-5] 난이도 조절과 사람다움 「초록 또는 서지」 (대부분 턴제 전술이 아님)

- Ishihara, Ito, Ishii, Harada, Thawonmas (2018). Monte-Carlo Tree Search for Implementation of Dynamic Difficulty Adjustment Fighting Game AIs Having Believable Behaviors. IEEE CIG 2018, 1–8. 초록: 난이도를 맞추려고 일부러 맞아 주는 부자연스러운 행동을 막기 위해 MCTS의 평가 함수에 "행동의 그럴듯함" 항을 넣고, 상황에 따라 그 항과 "실력 맞추기" 항의 균형을 바꾸는 매개변수를 넣었다. 격투 게임(실시간)이다 — [Crossref](https://api.crossref.org/works/10.1109/CIG.2018.8490376), [Semantic Scholar](https://api.semanticscholar.org/graph/v1/paper/DOI:10.1109/CIG.2018.8490376?fields=title,abstract,venue,year,authors)
- Ishii, Ito, Ishihara, Harada, Thawonmas (2018). Monte-Carlo Tree Search Implementation of Fighting Game AIs Having Personas. IEEE CIG 2018, 1–8. 초록: 페르소나(플레이 스타일)에 맞는 평가 함수와 룰렛 선택 기반 시뮬레이션을 MCTS에 넣었고, 관전자 참가자가 주어진 페르소나를 알아봤다고 적었다. 격투 게임(실시간)이다 — [Crossref](https://api.crossref.org/works/10.1109/CIG.2018.8490367), [Semantic Scholar](https://api.semanticscholar.org/graph/v1/paper/DOI:10.1109/CIG.2018.8490367?fields=title,abstract,venue,year,authors)
- Hunicke (2005). The case for dynamic difficulty adjustment in games. ACM SIGCHI ACE 2005, 429–433. 서지와 Semantic Scholar의 자동 요약만 확인했다. 요약은 동적 난이도 조절의 설계 요건을 살피고 Hamlet 시스템과 예비 평가를 제시한다고 적었다 — [Crossref](https://api.crossref.org/works/10.1145/1178477.1178573), [Semantic Scholar](https://api.semanticscholar.org/graph/v1/paper/DOI:10.1145/1178477.1178573?fields=title,tldr,venue,year,authors)
- Demediuk, Tamassia, Raffe, Zambetta, Li, Mueller (2017). Monte Carlo tree search based algorithms for dynamic difficulty adjustment. IEEE CIG 2017, 53–59. 서지만 확인했다 — [Crossref](https://api.crossref.org/works/10.1109/CIG.2017.8080415)
- Sephton, Cowling, Slaven (2015). An experimental study of action selection mechanisms to create an entertaining opponent. IEEE CIG 2015, 122–129. 서지만 확인했다. 내용(어떤 게임, 어떤 결과)은 확인하지 못했다 — [Crossref](https://api.crossref.org/works/10.1109/CIG.2015.7317939)
- Ikeda, Viennot (2013). Production of various strategies and position control for Monte-Carlo Go — Entertaining human players. IEEE CIG 2013, 1–8. 서지만 확인했다 — [Crossref](https://api.crossref.org/works/10.1109/CIG.2013.6633625)
- Devlin, Anspoka, Sephton, Cowling, Rollason (2016). Combining Gameplay Data with Monte Carlo Tree Search to Emulate Human Play. AIIDE 12(1), 16–22. 서지만 확인했다. Holmgård 외 논문은 이 연구가 카드 게임 Spades에서 사람 플레이 기록으로 MCTS를 치우치게 하고 상대 엔트로피로 플레이 스타일의 닮음을 쟀다고 소개했다 — [Crossref](https://api.crossref.org/works/10.1609/aiide.v12i1.12858), [Holmgård 외 PDF](https://arxiv.org/pdf/1802.06881)
- Zohaib (2018). Dynamic Difficulty Adjustment (DDA) in Computer Games: A Review. Advances in Human-Computer Interaction 2018, 1–12. 서지만 확인했다 — [Crossref](https://api.crossref.org/works/10.1155/2018/5681652)
- Ito (2026). Game AI Not Fun? A Scoping Review and Meta-Analysis on the Differences in Enjoyment between Human and Computer Opponents. arXiv:2607.24749 (저자 코멘트: IEEE CoG 2026 채택. arXiv API의 게재일은 2026-05-22로 나와 번호의 연월과 다르다). 초록: 사람 상대와 컴퓨터 상대의 즐거움을 견준 실증 연구 20편을 정리하고 그중 9편의 기준 비교를 3수준 메타 분석으로 합쳤더니, 컴퓨터 상대 조건에서 통계적으로 유의한 중~대 크기의 즐거움 감소가 나왔다 — [arXiv](https://arxiv.org/abs/2607.24749)
- 옮겨 쓸 점: 난이도를 낮출 때 "일부러 지는 티가 나는 행동"을 평가식 항으로 벌주는 발상(Ishihara 외)은 쉬운 성향 프리셋을 만들 때 쓸 수 있다. 상대가 AI라는 것을 아는 것만으로 즐거움이 줄어든다는 메타 분석은 사람 평가를 설계할 때 감안할 편향이다.

#### [4-6] Volz, Naujoks (2020). Towards Game-Playing AI Benchmarks via Performance Reporting Standards. IEEE CoG 2020, 764–771. 「부분: 초록·작업 흐름·보고 지침 발췌 직접 읽음」

- 서지: DOI 10.1109/CoG47356.2020.9231705, arXiv:2007.02742 — [Crossref](https://api.crossref.org/works/10.1109/CoG47356.2020.9231705), [arXiv PDF](https://arxiv.org/pdf/2007.02742)
- 주장: 게임 플레이 AI의 성능을 보고하는 표준 틀이 없어서 알고리즘의 강점과 약점에 대한 일반적 결론을 내기 어렵다. 사람 대 AI 이정표 경기는 해석할 수 있는 결과를 거의 주지 않는다 — [arXiv PDF](https://arxiv.org/pdf/2007.02742)
- 보고 지침의 뼈대: (1) 문제의 상세한 특성(플레이어 수, AI가 맡는 역할, 과제가 요구하는 능력, 전진 모형이나 사람 리플레이가 있는지), (2) AI 알고리즘의 복잡도(하드웨어·운영체제·소프트웨어, 넣은 사람 지식: 상태 평가 휴리스틱과 전문가가 고른 상수까지), (3) 성능 측정 방법 — [arXiv PDF](https://arxiv.org/pdf/2007.02742)
- 성능 측정 권고: 측정 지표는 AI의 용도에 따라 정한다(잘 두는 것이 목적이면 승률·평균 점수, 협동 상대면 사람 플레이와 닮은 정도). 게임과 알고리즘이 비결정적이므로 결과의 통계적 유의성 평가를 전달하는 것이 가장 중요한 기준의 하나다. 상대의 종류(환경이 주는 기준 AI, 경쟁 AI, 사람)와 시험 사례의 다양함이 어디서 오는지를 적는다. 상대 평가보다 절대적이고 용도에 맞는 지표를 권한다 — [arXiv PDF](https://arxiv.org/pdf/2007.02742)
- 기준선: 결과를 해석하려면 기준 성능을 정해야 하고, 사람 플레이어 몇 명과 기본 AI(무작위, MCTS, 강화학습)가 이상적이라고 적었다 — [arXiv PDF](https://arxiv.org/pdf/2007.02742)
- 한계(저자 기술): 지침은 추상적이고 여러 실험에 적용해 검증하는 것을 뒤 과제로 남겼다 — [arXiv PDF](https://arxiv.org/pdf/2007.02742)
- 옮겨 쓸 점: 측정 보고서에 "넣은 사람 지식(평가식 항목과 손으로 고른 상수)", "상대의 종류", "다양함의 출처(시드, 맵, 상대)"를 항목으로 적는 양식을 그대로 쓸 수 있다.

#### [4-7] Balduzzi, Tuyls, Perolat, Graepel (2018). Re-evaluating Evaluation. arXiv:1806.02643 (저자 코멘트: NIPS 2018 최종본). 「초록」

- 서지: arXiv — [arXiv](https://arxiv.org/abs/1806.02643)
- 초록: 에이전트 대 에이전트, 에이전트 대 과제 평가의 대수 구조를 분석하고 Nash averaging을 제안했다. 평가 자료에 중복이 있어도(쉬운 과제나 약한 에이전트를 많이 넣어도) 결과가 치우치지 않게 자동으로 맞춰 준다는 것이 핵심 장점이다 — [arXiv](https://arxiv.org/abs/1806.02643)
- 옮겨 쓸 점: 각본 플레이어 묶음에 비슷한 각본이 여럿 들어 있으면 평균 승률이 그쪽으로 치우친다. 상대 묶음을 짤 때 중복을 따져야 한다는 근거다.

#### [4-8] 읽은 논문들이 실제로 쓴 측정 절차 모음 「각 원문에서 직접 확인」

- Justesen 외 2018: 쌍마다 100판, 선후공 50판씩, 턴당 6초, 무승부 반승, Wilcoxon 부호 순위 검정(62% 이상이면 유의) — [저자 PDF](https://njustesen.github.io/njustesen/publications/justesen2017playing.pdf)
- Baier & Cowling 2018: 비교마다 1000판, 선후공 500판씩, 턴당 1초, 200턴 무승부 반승 — [AAAI PDF](https://cdn.aaai.org/ojs/13023/13023-52-16540-1-2-20201228.pdf)
- Fujiki 외 2015: 대전마다 1000판, 선후공 500판씩, 무승부 반승, 수당 시간이 같아지게 매개변수 조정, 자기 대전 승률도 표에 실음(49.7, 49.6, 53.1, 48.25%) — [JAIST 저장소 PDF](https://dspace02.jaist.ac.jp/dspace/bitstream/10119/12992/1/21679.pdf)
- Sato & Ikeda 2016: 맵 5개 × 200판, 선후공 100판씩, 선공·후공·합계 승률을 맵별로 95% 신뢰구간과 함께 보고 — [JAIST 저장소 PDF](https://dspace.jaist.ac.jp/dspace/bitstream/10119/14276/1/22778.pdf)
- Perez-Liebana 외 2020(Tribes): 쌍마다 500판(맵 25개 × 20번, 진영 교대), 예산은 전진 모형 호출 2000번, 승률과 함께 점수·기술·도시·생산을 보고 — [저자 PDF](https://diego-perez.net/assets/pdf/papers/TribesAIIDE20.pdf)
- Hsu & Perez-Liebana 2020: 쌍마다 5000판(시드 25개 × 200번) — [PDF](https://ceur-ws.org/Vol-2862/paper27.pdf)
- Dockhorn 외 2021: 쌍마다 200판(시드 1~100, 시드마다 자리를 바꿔 2번), 100턴 무승부, 승/무/패 수를 그대로 보고 — [arXiv PDF](https://arxiv.org/pdf/2104.10429)
- Churchill & Buro 2015: 쌍마다 10,000판(100ms)과 1,000판(시간 비교), 점수 = 승률 + 무승부율/2 — [AAAI PDF](https://cdn.aaai.org/ojs/12787/12787-52-16304-1-2-20201228.pdf)
- Perez-Liebana 외 2021: 500판 평균에 표준 오차를 괄호로 병기, 조정용 20판과 검증용 500판을 분리 — [arXiv PDF](https://arxiv.org/pdf/2104.08641)
- Karten 외 2025(PokéChamp, 요약 경유): 방법 쌍마다 최소 25판, 방법당 최소 100판으로 Elo를 계산 — [arXiv HTML](https://arxiv.org/html/2503.04094)

### Inferences

- 턴제 다유닛 게임 논문의 표준 절차는 "같은 시작 조건을 자리(선후공·진영)만 바꿔 두 번 두기"와 "무승부를 반승으로 세기"다. 같은 시드 묶음을 쓰는 짝 비교를 통계 검정까지 연결한 것은 Justesen 외(Wilcoxon)와 Sato & Ikeda(신뢰구간)뿐이고, 나머지는 승률만 적었다. 묶음째 판정이나 같은 시드 짝 검정을 명시하면 이 분야의 평균보다 엄격한 보고가 된다.
- 성향을 다룬 논문들은 성향을 (가) 평가식·효용 함수의 차이로 만들고 (나) 대전 기록에서 뽑은 행동 지표로 확인한다는 두 단계를 공유한다. 만드는 쪽과 재는 쪽을 분리해야 "가중치를 바꿨더니 실제 행동이 달라졌다"를 보일 수 있다.
- 재미를 사람에게 직접 물은 연구는 표본이 12명(Mirror Mode)에서 95건(Prismata)이고 대조군이 약하다. 졸업 과제 규모에서는 사람 평가보다 행동 지표와 승률의 조합이 방어하기 쉬운 근거다.
- 세기 지표와 진행 지표가 어긋날 수 있다(Tribes에서 가지치기를 넣자 점수는 내려가고 승률은 올랐다). 승률 외 지표를 평가식이 직접 보상하는 값으로 잡으면 순환 논리가 되므로, 평가식에 없는 행동 지표를 따로 두는 편이 안전하다.

### Gaps

- 적의 의도를 플레이어에게 미리 보이는 기능(의도 표시, 예고)의 효과를 턴제 게임에서 실험한 영어 학술 논문은 찾지 못했다. 웹 검색에서 나온 것은 개발자 기고문과 주변 연구뿐이다. 주변 연구는 검색 요약만 봤고 열지 않았다(시선 기반 에이전트가 상대 의도를 알려 주는 온라인 전략 게임 연구 doi:10.1007/978-3-030-29384-0_17, 전략 게임 AI에 대한 플레이어 기대를 다룬 2023년 Essex 대학 박사 논문, 잠입 게임에서 AI 행동 인식과 즐거움을 다룬 AIIDE 논문).
- 턴제 전술 게임의 AI 평가에 필요한 판 수, 검정 방법, 시드 짝 비교를 다룬 방법론 논문은 찾지 못했다. Volz & Naujoks는 일반 지침이고 구체적 판 수를 권하지 않는다.
- Sephton 외 2015, Demediuk 외 2017, Ikeda & Viennot 2013, Hunicke 2005, Zohaib 2018은 서지만 확인했다. 무엇을 어떻게 쟀는지는 적지 못했다.
- 미확인(검색 결과 제목만 봄): Khalifa 외, Modifying MCTS for Human-Like General Video Game Playing, IJCAI 2016(https://ijcai.org/proceedings/2016/358). Zook, Harrison, Riedl의 MCTS 계산 자원 제한으로 플레이어 실력을 흉내 낸 연구는 Holmgård 외의 인용으로만 확인했고 Crossref 검색에서 찾지 못했다.
- Elo를 턴제 전술 AI 평가에 쓴 논문은 PokéChamp(포켓몬 배틀) 외에 확인하지 못했다.

## (보조 질문) 2023~2026년에 LLM 에이전트를 턴제 전략·전술 게임에 붙이고 룰 기반·스크립트 AI를 기준선으로 견준 논문은 무엇이 있고, 룰 기반 기준선은 어떤 성적이었나?

### Takeaway

룰 기반 기준선과 직접 견준 것으로 확인한 사례는 포켓몬 배틀(1대1 턴제 전술)과 Slay the Spire(덱 빌딩)다. 포켓몬에서는 휴리스틱 봇이 아무 보강 없는 LLM(GPT-4의 승률 26%)과 이전 세대 LLM 에이전트(PokéLLMon의 승률 40%)를 이겼고, 탐색을 결합한 LLM 에이전트(PokéChamp의 승률 84%)만 가장 센 룰 기반 봇을 넘었다. 26%와 40%는 요약 경유 수치이고 두 논문의 휴리스틱 봇은 서로 다른 봇이다. 격자 기반 다유닛 전투에서 LLM과 룰 기반 AI를 견준 논문은 찾지 못했다.

### Cited Findings

- Hu, Huang, Liu (2024). PokeLLMon: A Human-Parity Agent for Pokemon Battles with Large Language Models. arXiv:2402.01118. 초록: 사람과의 온라인 대전에서 래더 승률 49%, 초청 대전 승률 56%. 설계는 문맥 내 강화학습, 지식 증강 생성, 일관된 행동 생성 세 가지다 — [arXiv](https://arxiv.org/abs/2402.01118)
- 같은 논문, 휴리스틱 봇 상대 승률(요약 경유): 사람 59.84%(254판), 무작위 1.2%(200판), 최대 위력 기술만 고르는 봇 10.40%(200판), LLaMA-2 8.00%(200판), GPT-3.5 4.00%(100판), GPT-4 26.00%(100판). 보강을 넣으면 문맥 내 강화학습 36.00%, 지식 증강 58.00%, 자기 일관성 64.00%(각 100판)다. 휴리스틱 봇은 poke-env의 것으로 능력치 강화 기술, 설치 기술, 상성을 고려한다 — [arXiv HTML](https://arxiv.org/html/2402.01118)
- 같은 논문, 약점(요약 경유): 단기 이익을 좇아 소모전 전략에 약하다(사람이 소모전을 쓴 16판에서 승률 18.75%, 안 쓴 89판에서 53.93%). 상대의 다음 수를 예측하지 않아 속임수에 넘어간다 — [arXiv HTML](https://arxiv.org/html/2402.01118)
- Karten, Nguyen, Jin (2025). PokéChamp: an Expert-level Minimax Language Agent. arXiv:2503.04094. 초록: LLM이 미니맥스 탐색의 세 모듈(행동 후보 추리기, 상대 모형, 가치 추정)을 맡는다. 추가 학습 없이 GPT-4o로 기존 최고 LLM 봇을 76%, 가장 센 룰 기반 봇을 84% 이겼다. 8B 매개변수의 Llama 3.1로도 GPT-4o 기반 PokéLLMon을 64% 이겼다. 온라인 래더 예상 Elo는 1300~1500이다 — [arXiv](https://arxiv.org/abs/2503.04094)
- 같은 논문, 룰 기반 봇(Abyssal) 상대 표(요약 경유, 9세대 OU): 승률은 PokéChamp(GPT-4o) 84%, PokéChamp(Llama 3.1 8B) 56%, PokéLLMon(GPT-4o) 40%, 한 수 앞 보기 봇 44%, 최대 위력 봇 16%, 무작위 0%. Elo는 PokéChamp(GPT-4o) 1268, Abyssal 1117, 한 수 앞 보기 1107, PokéLLMon(GPT-4o) 1020, 최대 위력 885, 무작위 399 — [arXiv HTML](https://arxiv.org/html/2503.04094)
- 같은 논문의 서술(요약 경유): 글자 기반 언어 에이전트는 게임 환경에서 하드코딩한 휴리스틱 봇보다 자주 못하다고 적었다. 한계로 버티기 전술과 잦은 교체에 약하고, 실전 래더 패배의 약 3분의 1이 턴 시간 초과였다고 적었다 — [arXiv HTML](https://arxiv.org/html/2503.04094)
- Angliss, Cui, Hu, Rahman, Stone (2025). VGC-Bench: Towards Mastering Diverse Team Strategies in Competitive Pokémon. arXiv:2506.10326 (저자 코멘트: AAMAS 2026). 초록: 휴리스틱, LLM, 행동 복제, 다중 에이전트 강화학습 기준 에이전트를 함께 제공하는 벤치마크다. 기준 에이전트 사이의 승률은 초록에 없다 — [arXiv](https://arxiv.org/abs/2506.10326)
- Qi 외 13명 (2024). CivRealm: A Learning and Reasoning Odyssey in Civilization for Decision-Making Agents. arXiv:2401.10568. 초록: Freeciv 기반 환경이고, 강화학습 에이전트는 미니 게임에서는 쓸 만했지만 전체 게임에서는 강화학습과 LLM 에이전트 모두 큰 진전을 내지 못했다 — [arXiv](https://arxiv.org/abs/2401.10568)
- 같은 논문(요약 경유, 본문 앞 10만 자만 읽음): LLM 에이전트는 유닛마다 LLM을 두는 BaseLang과 조언자 LLM을 위에 둔 Mastaba다. 읽은 범위에는 Freeciv 내장 룰 기반 AI와 견준 전체 게임 수치가 없었다. 약점으로 문맥 길이 제한 때문에 많은 유닛을 지역 관측만으로 조종하기 어렵다는 점을 들었다 — [arXiv HTML](https://arxiv.org/html/2401.10568)
- Wang 외 13명 (2025). Digital Player: Evaluating Large Language Models based Human-like Agent in Games. arXiv:2502.20807. 초록: 공개 전략 게임 Unciv 위에 사람 같은 에이전트를 연구하는 시험대(CivAgent)를 만들었다. 수치 추론과 장기 계획이 LLM 에이전트에게 어렵다고 적었다. 룰 기반과의 비교 수치는 초록에 없다 — [arXiv](https://arxiv.org/abs/2502.20807)
- Jin 외 7명 (2026). SAGA: Scene-Aware, Goal-Evolving Agents for Long-Horizon Strategy Game Planning. arXiv:2606.29932. 초록: 현재 LLM 에이전트의 약점으로 좌표만 보고 공간 관계를 추론하지 못한다는 점, 커지는 상태 전체를 한 프롬프트에 넣어 주의가 흩어진다는 점을 들었다. CivRealm에서 LLM 기준선 5개보다 평균 최종 점수가 높았다. 기준선은 LLM들이고 룰 기반이 아니다 — [arXiv](https://arxiv.org/abs/2606.29932)
- Liu 외 8명 (2026). Rome Wasn't Built in One Turn: Replay-Grounded Reward Signals for Long-Horizon Freeciv Agents. arXiv:2610.41264. 초록: 전략 게임 8개의 국면 쌍 가운데 8~68%에서 게임 내 점수가 높은 쪽이 결과는 더 나빴다("scoreboard trap") — [arXiv](https://arxiv.org/abs/2610.41264)
- Bateni, Whitehead (2024). Language-Driven Play: Large Language Models as Game-Playing Agents in Slay the Spire. FDG 2024, 1–10. 초록: Slay the Spire 단순화판에서 LLM 에이전트를 다른 게임 플레이 에이전트들과 견줬고, LLM은 최선의 수를 찾는 데 최적화돼 있지는 않지만 따로 학습하지 않고도 장기 계획이 낫다고 적었다 — [Crossref](https://api.crossref.org/works/10.1145/3649921.3650013), [Semantic Scholar](https://api.semanticscholar.org/graph/v1/paper/DOI:10.1145/3649921.3650013?fields=title,abstract,venue,year,authors)
- Lowe, Keemink (2026). SpireBench: Evaluating Long-Horizon Strategic Play of Agentic Models with Slay the Spire. arXiv:2610.12596. 초록: 최고 난이도에서 LLM 20개를 시험했더니 최신 모델은 휴리스틱 기준선을 이기고 평균적인 사람과 비슷했지만 고수에는 크게 못 미쳤다. 모델 간 차이는 단기 결정에서 났고 모두 중기 위험을 잘못 판단했다 — [arXiv](https://arxiv.org/abs/2610.12596)
- Ricci (2026). Age of LLM: A Strategic 1v1 Benchmark for Reasoning, Diplomacy and Reliability of Large Language Models under Fog of War. arXiv:2606.24391. 초록: 13×7 격자의 턴제 1대1에서 LLM 두 개가 맞붙는다. 추론 모델 15개, 54판, 행동 5,258개. 불법 행동의 약 58%가 안개·상태 오류였다. 표본이 작고 진영 교대를 하지 않아 순위는 예비적이라고 저자가 적었다. 룰 기반 기준선은 초록에 없다 — [arXiv](https://arxiv.org/abs/2606.24391)
- Duan 외 8명 (2024). GTBench: Uncovering the Strategic Reasoning Limitations of LLMs via Game-Theoretic Evaluations. arXiv:2402.12348. 초록: 보드·카드 게임 10종에서 LLM은 완전 정보·결정적 게임에서 실패하고 확률적 게임에서는 경쟁력이 있었다. Chain-of-Thought나 Tree-of-Thought 같은 추론 기법이 항상 돕지는 않았다 — [arXiv](https://arxiv.org/abs/2402.12348)
- Gallotta 외 6명 (2024). Large Language Models and Games: A Survey and Roadmap. IEEE Transactions on Games. 서지만 확인했다 — [Crossref](https://api.crossref.org/works/10.1109/TG.2024.3461510)
- 옮겨 쓸 점: 로컬 LLM AI와 견줄 때 기준선을 "무작위, 단순 휴리스틱(최대 피해), 룰 기반 계획 AI" 세 단으로 두면 PokéLLMon·PokéChamp의 표와 같은 모양이 된다. 재는 항목에 승률 외에 불법 행동 비율(Age of LLM), 턴당 응답 시간과 시간 초과 패배(PokéChamp), 소모전 같은 특정 각본에 대한 승률(PokéLLMon)을 넣을 근거가 된다.

### Inferences

- 확인한 범위에서 "보강 없는 LLM은 휴리스틱 봇보다 약하고, 탐색이나 지식 주입을 결합해야 넘는다"는 결과가 포켓몬 두 논문에서 일관된다. 로컬 소형 모델로 격자 다유닛 전투를 시키면 룰 기반 계획 AI가 이길 가능성이 높다고 예상할 근거이고, 이 예상(기대값)은 결과를 보기 전에 적어 둘 만하다.
- LLM 에이전트의 약점으로 되풀이된 것은 좌표로 된 공간 관계 추론, 많은 유닛의 동시 조종, 단기 이익 편향, 상태 추적 오류에서 나오는 불법 행동이다. 넷 다 격자 기반 다유닛 전투의 핵심 요구와 겹친다.
- PokéChamp의 구조(LLM이 행동 후보를 추리고 탐색이 고른다)는 1장의 스크립트 포트폴리오 방식에서 스크립트 자리에 LLM을 넣은 것과 같다. 룰 기반 빔 탐색의 "후보 생성기" 하나를 LLM으로 바꿔 보는 것이 가장 작은 비교 실험이 될 수 있다.
- 게임 내 점수가 결과를 잘 예측하지 못한다는 2026년 Freeciv 논문의 관찰은 4장의 "진행 지표와 승률이 어긋난다"는 Tribes 결과와 같은 방향이다.

### Gaps

- 격자 기반 다유닛 턴제 전술(SRPG류)에서 LLM 에이전트와 룰 기반·스크립트 AI를 직접 견준 논문은 찾지 못했다. arXiv API에서 "turn-based strategy"와 LLM 관련 어구를 함께 넣은 검색은 결과가 없었다.
- PokéLLMon, PokéChamp, CivRealm, Mirror Mode의 본문 수치는 가져오기 도구의 소형 모델이 읽어 준 값이다. 발표나 보고서에 쓰기 전에 원문 표와 대조해야 한다. PokéLLMon은 기준 GPT-4 승률이 표마다 26%, 36%, 58%로 다르게 나온다고 요약이 지적했는데 원문에서 확인하지 못했다.
- PokéChamp와 CivRealm의 게재 학회는 열어 본 arXiv 페이지에 없어 적지 않았다.
- 미확인(검색 요약만 봄): AdvGameBench(arXiv:2506.12012, 타워 디펜스·오토 배틀러·턴제 전투에서 LLM이 전략을 생성), STAR 벤치마크(arXiv:2603.09337), BattleAgentBench(arXiv:2408.15971은 초록만 확인했고 룰 기반 비교는 없었다).
- 실시간 전략 게임에 LLM을 붙여 내장 AI와 견준 논문들은 범위 밖이라 조사하지 않았다.
