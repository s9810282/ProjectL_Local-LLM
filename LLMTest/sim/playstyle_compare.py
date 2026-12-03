"""플레이 성격 지표 짝 비교·판정과 스테이지별 값. 설계 docs/2026-11-18-enemy-playstyle-consistency-design.md §5,
점검 docs/2026-11-18-enemy-playstyle-knobs-design.md §7(F1·F3).

사용:
  python -m sim.playstyle_compare compare <기준 playstyle 폴더> <새 값 폴더> [...]
  python -m sim.playstyle_compare stages <playstyle 폴더> [--md <파일>]
  python -m sim.playstyle_compare profile 기준=<폴더> A=<폴더> B=<폴더> C=<폴더> [--md <파일>]   (처음 것이 기준)
  python -m sim.playstyle_compare intent 기준=<폴더> [복제=<폴더>] A_<이름>=<폴더> B_<이름>=<폴더> C_<이름>=<폴더> ... [--md <파일>]
  python -m sim.playstyle_compare prototype 기준=<폴더> [가중치=<폴더> ...] 의도=<폴더> [--md <파일>]

- 같은 판은 하나로 센다(F1): 조합(스테이지 × 상대) 안에서 기록이 같은 판은 씨앗이 가장 작은 것만 남긴다.
  짝 비교(드러남)는 기준·새 값이 **둘 다** 같은 짝을 하나로, 절대 기준·자연스러움·하한은 **새 값만으로** 같은 판을 하나로
  센다(2026-11-19 검토 M3: 짝 기준으로 세면 새 값의 같은 판이 여러 번 들어간다).
- 스테이지·상대 묶음은 검정하지 않고 "모은 값이 성격 쪽인가"만 본다. 모든 스테이지·모든 상대가 성격 쪽이어야 "늘 그러함".
- 하한(F3)은 승률이 아니라 판이 망가지지 않았나: 시간 초과 비율과 적이 한 번도 공격하지 않은 판. 승률은 보고만 한다.
- 절대 기준(F2, 2026-11-18 사용자 결정): 성격의 기준 지표가 **모든 스테이지에서** 정한 선을 만족해야 통과.
  안정 운영형은 피할 수 있었는데 노출 C2v ≤ 0.25(2026-11-19 사용자 결정, 손잡이 설계 §13.10·§14: 피할 칸이 없던 노출은
  스테이지 생김새이지 AI의 선택이 아니다).
- 자연스러움(2026-11-19 사용자 결정): 성격과 상관없이 모든 스테이지에서 제자리 D2 < 0.1,
  칠 수 없을 때 접근 D3 ≥ 0.75(싸움을 피하지 않는다, §12), 칠 수 있는데 안 침 D1 ≤ 0.15(공격을 피하지 않는다, §14).
- 하한의 "한 번도 공격 안 한 판"은 같은 씨앗의 기준에도 똑같이 있는 판이면 세지 않는다(§14: 판·상대의 생김새).
  판정 = 드러남(기준과 짝 비교) + 절대 기준 + 자연스러움 + 하한. 스테이지·상대별 "기준보다 성격 쪽" 수는 참고로만 낸다.
  판정 뒤에는 통과 후보의 판 셋을 턴마다 따라가 본 기록을 문서에 붙여야 통과로 적는다(§12, 도구 밖).
- 자연스러움 상대별(첫 수 민감 판 측정 계획 TP-13): 판별 값은 상대 셋의 분자·분모를 합친 것이라 판 길이로 무게가 달린다.
  그래서 상대별 분자/분모를 함께 낸다(`stages`의 둘째 표, `compare`의 못 미친 곳). 선을 못 넘은 상대가 하나뿐이면
  "상대 하나에서만"이다. 분모가 0인 상대는 세지 않는다. 판정 선은 그대로다.
- 성격 세팅(2026-12-02, 설계 docs/2026-12-02-enemy-personas-role-and-rush-design.md, 계획 TP-10~TP-12):
  - 드러남은 (판, 플레이어) 묶음째로 판정한다. 묶음마다 같은 짝을 하나로 센 판의 지표를 기준·새 값 따로 모아
    성격 쪽 +1·반대 −1·같음 0, 부호 뒤집기 정확 검정(outcome_compare.flip_p) p < 0.05. 판 단위 부호 검정은 참고로 남긴다.
  - 집단 돌입형 절대 기준 = 전체 B3 ≥ 0.6, 그리고 B3가 기준보다 높은 판이 15판 중 12판 이상(같은 비율 RUSH_HIGHER).
  - 역할 정적형 = A* 드러남, 그리고 A5·A6이 묶음째로 성격 쪽(별동대 `:z`를 켠 값이면 A9도). 절대 기준은 없다.
  - profile: 성격 기록 여럿을 대표 지표·자연스러움·적 승률로 나란히 놓고, 기준과의 차이와 묶음째 판정을 붙인다(설계 PA4).
- 의도 판정 `intent`(2026-12-02, 설계 docs/2026-12-02-enemy-intent-evaluation-design.md EV1~EV3, 계획 EV-c, 선은 계획 §7.2에서 확정):
  - 항목 표는 INTENT_SHARED·INTENT_PERSONAS 한 곳(계획 TP-6). 옛 명령 compare·profile·stages는 그대로 둔다.
  - R1 선: 성격 핵심 항목은 전체 값이 선 안 + 15판 중 12판 이상 선 안. 공통 항목의 망가짐 선은 15판 모두. 새 값만으로 같은 판은 하나로.
  - R2 기준 비교(묶음째, clusters): 기준이 R1을 넘으면("안") 반대 쪽으로 뚜렷하지 않으면 통과, 기준이 밖이면 성격 쪽으로 뚜렷해야
    통과. 공통 항목은 늘 "나빠지지 않음"이다. 선이 None인 공통 항목(D4)은 R2만 본다(계획 Q-EVb2).
  - S7 하한은 compare와 같다(시간 초과 ≤ 0.10, 기준에 없던 "한 번도 공격 안 한 판" 0).
  - S8 구별됨: 그 열의 대표 지표가 기준과 다른 성격의 모든 열보다 성격 쪽인 스테이지 ≥ 12/15. 대표 지표가 둘이면(역할 정적형
    A9·A11) 스테이지마다 지표별 순위(1 = 가장 성격 쪽, 같은 값이면 같은 순위)를 평균해 가장 작은 열이 이긴다(Q-EVb4).
    다른 성격의 열이 하나라도 없으면 판정 못함(기록 없음)이고 통과하지 않는다.
  - 열 이름의 첫 글자(A·B·C, 그다음 '_' 또는 끝)가 그 열이 볼 성격이다. `기준`은 비교 대상, `복제`는 값만 싣는다.
  - 통과(도구) = 공통 모두 + 하한 + 그 성격 핵심 모두 + 구별됨. 눈 점검(EV4)은 도구 밖이다.
- 의도 층 실증 판정 `prototype`(2026-12-03, 설계 docs/2026-12-03-enemy-intent-layer-prototype-design.md §3, 계획 TP-14):
  - 판정은 `의도` 열에만 한다. `기준`은 비교 대상이고 그 밖의 열(예: `가중치`)은 값만 싣는다. 선은 재기 전에 설계에서 정했다.
  - P1 때를 맞추나: 돌입 파도 B7이 기준보다 묶음째로 성격 쪽(p < 0.05)이고 전체 0.60 이상 + 값이 있는 스테이지의 12/15 이상.
  - P2 모이나: 뭉침 B1·홀로 앞섬 B2의 묶음 검정. 보고만 한다.
  - P3 돌입 중에는 자연스러운가: 돌입 턴만 센 D1r ≤ 0.35, D3r ≥ 0.75(값이 있는 스테이지 모두).
  - P4 멈추지 않나: D2 < 0.10·D6 ≤ 0.25(스테이지 모두), 시간 초과 ≤ 0.10, 적이 한 번도 공격하지 않은 판 0.
  - 실증됨 = P1 + P3 + P4.
"""

from __future__ import annotations

import argparse
import csv
import math
import sys
from collections import defaultdict
from pathlib import Path

if __package__ in (None, ""):
    sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
    __package__ = "sim"

from .intent import is_word_token  # noqa: E402
from .outcome_compare import flip_p  # noqa: E402
from .playstyle import ALL_METRICS, FEW_ATTACKS, METRICS, ROLE_PARTS, STREAK_TURNS  # noqa: E402

# 드러남을 보는 지표. C의 잃은 적은 판 길이에 끌리지 않는 "적 턴당 잃은 적"(Q-PK6 A).
# 안정 운영형의 노출은 공격하지 않은 유닛의 것(2026-11-19 사용자: 공격해서 노출되는 것은 어쩔 수 없다).
PERSONAS = {"A 역할 정적형": ("Astar",), "B 집단 돌입형": ("B1", "B3"), "C 안정 운영형": ("C1t", "C2n")}
# 절대 기준(모든 스테이지에서): 성격 → (지표, 선). 방향은 METRICS(클수록 = 선 이상, 작을수록 = 선 이하).
# 안정 운영형은 공격하지 않은 유닛 가운데 잡히지 않는 칸으로 갈 수 있었던 유닛의 노출(C2v)을 본다(§14).
# 집단 돌입형은 2026-12-02부터 아래 RUSH_*(성격 세팅 계획 TP-11), 역할 정적형은 절대 기준 없이 ROLE_SUPPORT(TP-12).
ABSOLUTE = {"C 안정 운영형": ("C2v", 0.25)}
RUSH_LINE = ("B3", 0.6)      # 집단 돌입형: 전체(같은 판은 하나로) B3 ≥ 0.6
RUSH_HIGHER = 12 / 15        # 집단 돌입형: B3가 기준보다 높은 스테이지가 이 비율 이상(15판이면 12판)
ROLE_SUPPORT = ("A5", "A6")  # 역할 정적형: A* 드러남과 함께 묶음째로 성격 쪽이어야 하는 지표. 별동대(z)를 켠 값이면 A9도
CLUSTER_P = 0.05             # 묶음째 판정의 유의 수준(TP-10)
# 칠 수 없을 때 접근 D3의 선(None이면 값만 내고 판정하지 않는다). 0.75 = 지금 적(기준·행동 규칙 붙인 기준, 씨앗 0~7·8~15)의
# 가장 나쁜 스테이지 값(P22 0.78~0.81)보다 조금 아래: 지금 적만큼은 다가가야 한다. 후보 값의 스테이지 값을 보기 전에 정했다(손잡이 설계 §12.2).
D3_LINE = 0.75
# 칠 수 있는데 안 침 D1의 선. 0.15 = 새 기준(행동 규칙 + 고친 판 값)의 가장 나쁜 스테이지(0.10)보다 조금 위(§14).
D1_LINE = 0.15
# 자연스러움(성격 공통): 모든 스테이지에서 (지표, 선, 선과 같으면 못 미침인가).
# 제자리 D2 < 0.1(2026-11-19 사용자). 칠 수 없을 때 접근 D3 ≥ 선(싸움을 피하지 않는다, 손잡이 설계 §12).
# 칠 수 있는데 안 침 D1 ≤ 선(공격을 피하지 않는다, §14).
NATURAL = (("D2", 0.1, True), ("D3", D3_LINE, False), ("D1", D1_LINE, False))
TIMEOUT_CAP = 0.10       # 하한: 시간 초과 비율(F3)
ROLE_NAMES = [name for parts in ROLE_PARTS.values() for name in parts]

# ---------------------------------------------------------------- 의도 판정 표(계획 §7.2에서 확정한 선, 2026-12-02)
# 공통 항목: (항목, 지표, 망가짐 선, 선과 같으면 못 미침인가). 선 None = 망가짐 선 없이 R2(나빠지지 않음)만(Q-EVb2).
# S5 자멸의 선은 게임 AI 복제로 잡았다(Q-EVb3). S7 하한·S8 구별됨은 따로, S9 기믹은 시뮬레이터 범위 밖.
INTENT_SHARED = (
    ("S1 싸울 의지", "D1", 0.35, False),
    ("S2 다가감", "D3", 0.75, False),
    ("S3 멈추지 않음", "D2", 0.10, True),
    ("S4 처치를 놓치지 않음", "D4", None, False),
    ("S5 자멸하지 않음", "D5", 0.05, False),
    ("S6 흔들리지 않음", "D6", 0.25, False),
)
# 성격: 글자 → (이름, 핵심 [(지표, 선)], 참고 지표, 대표 지표).
INTENT_PERSONAS = {
    "A": ("A 역할 정적형",
          (("A1", 0.85), ("A2", 0.85), ("A9", 0.50), ("A5", 0.85), ("A11", 1.00), ("A7", 0.95), ("A8", 0.03), ("A12", 1.00)),
          ("A3", "A4", "A6"), ("A9", "A11")),
    "B": ("B 집단 돌입형", (("B1", 2.53), ("B2", 0.37), ("B7", 0.60), ("B8", 0.80), ("B5", 0.07)),
          ("B3", "B4", "B6"), ("B7",)),
    "C": ("C 안정 운영형", (("C1t", 0.74), ("C2v", 0.25), ("C3", 0.27), ("C4", 0.36), ("C5", 0.55)),
          ("C1", "C2n", "C2a"), ("C2v",)),
}
INTENT_STAGE_SHARE = 12 / 15     # 핵심 항목 R1·구별됨 S8: 15판이면 12판

# ---------------------------------------------------------------- 의도 층 실증 판정의 선(설계 2026-12-03 §3, 재기 전에 정함)
PROTO_WAVE = ("B7", 0.60)                                 # P1: 돌입 파도
PROTO_GATHER = ("B1", "B2")                               # P2: 뭉침·홀로 앞섬(보고만)
PROTO_RUSH_NATURAL = (("D1r", 0.35), ("D3r", 0.75))        # P3: 돌입 턴만 센 자연스러움(값이 있는 스테이지 모두)
PROTO_FLOOR = (("D2", 0.10, True), ("D6", 0.25, False))    # P4: (지표, 선, 선과 같으면 못 미침) — 스테이지 모두
PROTO_VALUES = ("B7", "B1", "B2", "B8", "B5", "D1", "D3", "D1r", "D3r", "D2", "D5", "D6")   # 값 표에 싣는 지표


def load(folder: Path) -> dict:
    rows = {}
    with open(folder / "battles.csv", encoding="utf-8-sig") as f:
        for r in csv.DictReader(f):
            key = (r["stage"], int(r["seed"]), r["player"])
            if key in rows:
                raise SystemExit(f"같은 판이 두 번: {key} ({folder})")
            rows[key] = r
    return rows


def distinct_keys(keys: list, *tables: dict) -> list:
    """조합(스테이지 × 상대) 안에서 모든 표의 판 열쇠(game)가 같은 것은 씨앗이 가장 작은 것 하나만(F1)."""
    seen, kept = set(), []
    for key in sorted(keys):
        mark = (key[0], key[2]) + tuple(table[key]["game"] for table in tables)
        if mark not in seen:
            seen.add(mark)
            kept.append(key)
    return kept


# ---------------------------------------------------------------- 값
def value(row: dict, name: str) -> float | None:
    """판 하나의 지표 값. 분모가 0이면 None. 그 지표 칸이 없는 옛 기록(예: A9 전)도 None."""
    if name == "Astar":
        return float(row["Astar"]) if row["Astar"] not in ("", "None") else None
    if f"{name}_den" not in row:
        return None
    den = float(row[f"{name}_den"])
    return float(row[f"{name}_num"]) / den if den else None


def pooled(rows: list[dict], name: str) -> float | None:
    """여러 판을 모은 값(분자 합 ÷ 분모 합). A*는 모은 역할 지표로 다시 계산한다(판마다의 평균이 아님)."""
    if name == "Astar":
        scores = []
        for parts in ROLE_PARTS.values():
            values = []
            for part in parts:
                v = pooled(rows, part)
                if v is not None:
                    values.append(v if METRICS[part][0] > 0 else 1 - v)
            if values:
                scores.append(sum(values) / len(values))
        return sum(scores) / len(scores) if scores else None
    if any(f"{name}_den" not in r for r in rows):     # 그 지표 칸이 없는 옛 기록
        return None
    num = sum(float(r[f"{name}_num"]) for r in rows)
    den = sum(float(r[f"{name}_den"]) for r in rows)
    return num / den if den else None


def sign_p(a: int, b: int) -> float:
    n = a + b
    if n == 0:
        return 1.0
    tail = sum(math.comb(n, i) for i in range(min(a, b) + 1)) / 2 ** n
    return min(1.0, 2 * tail)


# ---------------------------------------------------------------- 짝 비교
def clusters(base: dict, new: dict, keys: list, name: str) -> tuple[int, int, int, float]:
    """묶음째 드러남(성격 세팅 계획 TP-10): (판, 플레이어) 묶음마다 keys(같은 짝은 하나로 센 판)의 지표를 기준·새 값 따로 모아
    성격 쪽 +1·반대 −1·같음 0. (성격 쪽 묶음 수, 반대, 같음, 부호 뒤집기 정확 검정 p). 어느 쪽이든 값이 없는 묶음은 뺀다."""
    direction = ALL_METRICS[name][0]
    groups = defaultdict(list)
    for k in keys:
        groups[(k[0], k[2])].append(k)
    signs = []
    for ks in groups.values():
        a = pooled([base[k] for k in ks], name)
        b = pooled([new[k] for k in ks], name)
        if a is None or b is None:
            continue
        diff = direction * (b - a)
        signs.append(1 if diff > 1e-12 else -1 if diff < -1e-12 else 0)
    return signs.count(1), signs.count(-1), signs.count(0), flip_p(signs)


def cluster_toward(metric: dict) -> bool:
    """묶음째로 성격 쪽인가: 성격 쪽 묶음이 더 많고 p < CLUSTER_P."""
    toward, away, _, p = metric["clusters"]
    return toward > away and p < CLUSTER_P


def knob(name: str, letter: str) -> float:
    """계획 AI 이름(plan4:…)에서 그 글자 설정의 값(없으면 0)."""
    for part in name.split(":")[1:]:
        if is_word_token(part):     # 낱말 토큰(의도 층 `rush`)은 글자 설정이 아니다
            continue
        if part[:1] == letter:
            try:
                return float(part[1:])
            except ValueError:
                return 0.0
    return 0.0


def uses_detachment(rows: dict) -> bool:
    """그 기록의 적이 별동대(z)를 켰나."""
    return any(knob(r.get("enemy", ""), "z") > 0 for r in rows.values())


def pairs(base: dict, new: dict, keys: list, name: str) -> tuple[int, int, int]:
    direction = ALL_METRICS[name][0]
    toward = away = same = 0
    for k in keys:
        a, b = value(base[k], name), value(new[k], name)
        if a is None or b is None:
            continue
        diff = direction * (b - a)
        if diff > 1e-12:
            toward += 1
        elif diff < -1e-12:
            away += 1
        else:
            same += 1
    return toward, away, same


def grouped(base: dict, new: dict, keys: list, name: str, index: int) -> tuple[int, int, list]:
    """묶음(스테이지 index 0, 상대 index 2)마다 모은 값이 성격 쪽인 묶음 수, 묶음 수, 성격 쪽이 아닌 묶음 이름."""
    direction = ALL_METRICS[name][0]
    groups = defaultdict(list)
    for k in keys:
        groups[k[index]].append(k)
    toward, against = 0, []
    for label, ks in sorted(groups.items()):
        a = pooled([base[k] for k in ks], name)
        b = pooled([new[k] for k in ks], name)
        if a is not None and b is not None and direction * (b - a) > 1e-12:
            toward += 1
        else:
            against.append(label.replace("Combat_LD_", ""))
    return toward, len(groups), against


def absolute(rows: dict, keys: list, name: str, line: float, strict: bool = False) -> tuple[int, int, list]:
    """스테이지마다 모은 값이 선을 만족하는 스테이지 수, 스테이지 수, 못 미친 스테이지 [(이름, 값)].
    strict면 선과 같은 값은 못 미친 것으로 본다("미만")."""
    direction = ALL_METRICS[name][0]
    groups = defaultdict(list)
    for k in keys:
        groups[k[0]].append(k)
    met, missed = 0, []
    for label, ks in sorted(groups.items()):
        v = pooled([rows[k] for k in ks], name)
        if v is not None and meets(v, name, line, strict):
            met += 1
        else:
            missed.append((label.replace("Combat_LD_", ""), v))
    return met, len(groups), missed


def meets(v: float, name: str, line: float, strict: bool = False) -> bool:
    """값이 선을 만족하나(METRICS의 방향, strict면 선과 같은 값은 못 미침)."""
    gap = ALL_METRICS[name][0] * (v - line)
    return gap > 1e-12 if strict else gap >= -1e-12


def player_breakdown(rows: dict, keys: list, name: str, line: float, strict: bool = False) -> dict:
    """스테이지(짧은 이름)마다 상대별 [(상대, 분자, 분모, 값, 선을 만족하나)]. 분모 0이면 값·만족이 None(TP-13)."""
    groups = defaultdict(lambda: defaultdict(list))
    for k in keys:
        groups[k[0].replace("Combat_LD_", "")][k[2]].append(rows[k])
    out = {}
    for stage, players in sorted(groups.items()):
        entries = []
        for player, items in sorted(players.items()):
            num = sum(float(r[f"{name}_num"]) for r in items)
            den = sum(float(r[f"{name}_den"]) for r in items)
            v = num / den if den else None
            entries.append((player.replace("player-", ""), num, den, v, None if v is None else meets(v, name, line, strict)))
        out[stage] = entries
    return out


def spread_note(entries: list) -> str:
    """판별 값이 선을 못 넘었을 때 상대별로는 어떤가."""
    missing = [e[0] for e in entries if e[4] is False]
    if not missing:
        return "상대별로는 모두 넘음"
    if len(missing) == 1:
        return f"상대 하나에서만: {missing[0]}"
    return f"상대 {len(missing)}개에서: {', '.join(missing)}"


def count_text(num: float, den: float) -> str:
    return f"{num:g}/{den:g}"


def stage_values(rows: dict, keys: list, name: str) -> list:
    """스테이지마다 모은 값 [(이름, 값)]."""
    groups = defaultdict(list)
    for k in keys:
        groups[k[0]].append(k)
    return [(label.replace("Combat_LD_", ""), pooled([rows[k] for k in ks], name)) for label, ks in sorted(groups.items())]


def never_attacked(row: dict) -> bool:
    """적 턴이 있었는데 적이 한 번도 공격하지 않은 판."""
    return int(row["turns"]) > 0 and row["turns"] == row["idle_turns"]


def broken(rows: dict, keys: list) -> tuple[float, int, float, float, float, float]:
    """(시간 초과 비율, 적이 한 번도 공격하지 않은 판 수, 적 승률, 공격 없는 적 턴 비율, 거의 안 싸우고 진 판 비율,
    공격을 계속 피한 판 비율).
    거의 안 싸우고 진 판 = 플레이어가 이겼고 적이 판 전체에서 공격한 유닛 턴이 FEW_ATTACKS 이하(보고만).
    공격을 계속 피한 판 = 한 유닛이 STREAK_TURNS턴 이상 이어서 칠 수 있는데 안 친 판(보고만)."""
    if not keys:
        return 0.0, 0, 0.0, 0.0, 0.0, 0.0
    timeout = sum(rows[k]["outcome"] == "timeout" for k in keys) / len(keys)
    never = sum(never_attacked(rows[k]) for k in keys)
    win = sum(rows[k]["outcome"] == "enemy_win" for k in keys) / len(keys)
    turns = sum(int(rows[k]["turns"]) for k in keys)
    idle = sum(int(rows[k]["idle_turns"]) for k in keys) / turns if turns else 0.0
    meek = sum(rows[k]["outcome"] == "player_win" and int(rows[k]["attacks"]) <= FEW_ATTACKS for k in keys) / len(keys)
    streaky = sum(int(rows[k]["streak"]) >= STREAK_TURNS for k in keys) / len(keys)
    return timeout, never, win, idle, meek, streaky


def compare(base: dict, new: dict) -> dict:
    shared = sorted(set(base) & set(new))
    keys = distinct_keys(shared, base, new)          # 드러남: 기준·새 값이 둘 다 같은 짝은 하나로
    own = distinct_keys(shared, new)                 # 절대 기준·자연스러움·하한: 새 값만으로 같은 판은 하나로(M3)
    result = {"pairs": len(shared), "distinct": len(keys), "own": len(own), "metrics": {}, "personas": {}}
    for name in METRICS:
        t, w, s = pairs(base, new, keys, name)
        result["metrics"][name] = dict(base=pooled([base[k] for k in keys], name),
                                       new=pooled([new[k] for k in keys], name),
                                       toward=t, away=w, same=s, p=sign_p(t, w),
                                       clusters=clusters(base, new, keys, name),
                                       stages=grouped(base, new, keys, name, 0),
                                       players=grouped(base, new, keys, name, 2))
    result["base_broken"] = broken(base, distinct_keys(shared, base))
    result["new_broken"] = broken(new, own)
    timeout = result["new_broken"][0]
    # 한 번도 공격 안 한 판은 같은 판(스테이지·씨앗·상대)의 기준에도 그랬으면 세지 않는다: 판·상대의 생김새다.
    result["fresh_never"] = sum(never_attacked(new[k]) and not never_attacked(base[k]) for k in own)
    floor = timeout <= TIMEOUT_CAP and result["fresh_never"] == 0
    # 자연스러움: 조건마다 (지표, 선, 선과 같으면 못 미침인가, 만족한 스테이지 수·스테이지 수·못 미친 곳).
    # 선이 None이면 판정하지 않고 값만 낸다.
    result["natural"] = [(name, line, strict, absolute(new, own, name, line, strict) if line is not None
                          else (None, None, stage_values(new, own, name)))
                         for name, line, strict in NATURAL]
    is_natural = all(line is None or met[0] == met[1] for _, line, _, met in result["natural"])
    result["natural_players"] = {name: player_breakdown(new, own, name, line, strict)
                                 for name, line, strict in NATURAL if line is not None}
    result["is_natural"] = is_natural
    for persona, names in PERSONAS.items():
        metrics = [result["metrics"][n] for n in names]
        shown = all(cluster_toward(m) for m in metrics)                                   # 묶음째(TP-10)
        shown_battle = all(m["toward"] > m["away"] and m["p"] < 0.05 for m in metrics)     # 판 단위(참고)
        steady = all(m["stages"][0] == m["stages"][1] and m["players"][0] == m["players"][1] for m in metrics)
        checks = []                         # (이름, 넘었나, 설명)
        met = None
        if persona.startswith("B"):         # 집단 돌입형(TP-11)
            name, line = RUSH_LINE
            overall = pooled([new[k] for k in own], name)
            higher, total, _ = result["metrics"][name]["stages"]
            needed = math.ceil(total * RUSH_HIGHER - 1e-9)
            met = (overall, higher, needed, total)
            checks.append(("절대 기준", overall is not None and meets(overall, name, line) and higher >= needed,
                           f"전체 {name} {fmt(overall)} ≥ {line}, 기준보다 높은 판 {higher}/{total} (≥ {needed})"))
        elif persona.startswith("A"):       # 역할 정적형(TP-12)
            support = ROLE_SUPPORT + (("A9",) if uses_detachment(new) else ())
            for name in support:
                m = result["metrics"][name]
                t, w, s, p = m["clusters"]
                checks.append((f"{name} 묶음째", cluster_toward(m), f"묶음 {t}/{w}/{s} (p {p:.3f})"))
        else:                               # 안정 운영형: 모든 스테이지 절대 기준
            name, line = ABSOLUTE[persona]
            met = absolute(new, own, name, line)
            missed = ", ".join(f"{label} {fmt(v)}" for label, v in met[2]) or "없음"
            checks.append(("절대 기준", met[0] == met[1],
                           f"{name} ≤ {line} 스테이지 {met[0]}/{met[1]}, 못 미친 곳: {missed}"))
        passed = shown and all(ok for _, ok, _ in checks) and floor and is_natural
        result["personas"][persona] = dict(shown=shown, shown_battle=shown_battle, steady=steady, floor=floor,
                                           natural=is_natural, absolute=met, checks=checks, passed=passed)
    return result


def fmt(v) -> str:
    return "-" if v is None else f"{v:.3f}"


def print_compare(folder: Path, res: dict) -> None:
    tb, nb, wb, ib, mb, sb = res["base_broken"]
    tn, nn, wn, in_, mn, sn = res["new_broken"]
    print(f"== {folder.name}  (짝 {res['pairs']} 중 서로 다른 짝 {res['distinct']}, 새 값의 서로 다른 판 {res['own']})")
    print(f"  하한: 시간 초과 {tb:.3f} → {tn:.3f}, 한 번도 공격 안 한 판 {nb} → {nn}(기준에 없던 판 {res['fresh_never']})  "
          f"| 보고만: 적 승률 {wb:.3f} → {wn:.3f}, 공격 없는 적 턴 {ib:.3f} → {in_:.3f}, "
          f"거의 안 싸우고 진 판 {mb:.3f} → {mn:.3f}, 공격을 계속 피한 판({STREAK_TURNS}턴 이상) {sb:.3f} → {sn:.3f}")
    for name, line, strict, met in res["natural"]:
        sign = ((">" if METRICS[name][0] > 0 else "<") if strict else ("≥" if METRICS[name][0] > 0 else "≤"))
        if line is None:
            values = [v for _, v in met[2] if v is not None]
            low = f"스테이지 최소 {min(values):.3f}, 최대 {max(values):.3f}" if values else "값 없음"
            print(f"  자연스러움: {METRICS[name][1]} {name} — 선 미정({low})")
            continue
        players = res["natural_players"][name]
        missed = ", ".join(
            f"{label} {fmt(v)}({spread_note(players[label])}; "
            + " · ".join(f"{e[0]} {count_text(e[1], e[2])}" for e in players[label]) + ")"
            for label, v in met[2]) or "없음"
        print(f"  자연스러움: {METRICS[name][1]} {name} {sign} {line} 스테이지 {met[0]}/{met[1]}  못 미친 곳: {missed}")
    for persona, verdict in res["personas"].items():
        mark = "통과" if verdict["passed"] else "아님"
        checks = "; ".join(f"{label} {'넘음' if ok else '못 넘음'}({text})" for label, ok, text in verdict["checks"])
        print(f"  {persona}: {mark} (드러남 묶음째 {verdict['shown']}, 판 단위 참고 {verdict['shown_battle']}, "
              f"하한 {verdict['floor']}, 자연스러움 {verdict['natural']})  {checks}")
    for name, m in res["metrics"].items():
        direction = "↑" if METRICS[name][0] > 0 else "↓"
        against = ",".join(m["stages"][2]) if m["stages"][2] else "없음"
        ct, cw, cs, cp = m["clusters"]
        print(f"    {name:5} {METRICS[name][1]:20}{direction}  {fmt(m['base'])} → {fmt(m['new'])}  "
              f"묶음 {ct}/{cw}/{cs} (p {cp:.3f})  짝 {m['toward']}/{m['away']}/{m['same']} (p {m['p']:.3f})  "
              f"스테이지 {m['stages'][0]}/{m['stages'][1]} 상대 {m['players'][0]}/{m['players'][1]}  반대·같음: {against}")


# ---------------------------------------------------------------- 성격 프로필(설계 PA4, 계획 Tc.2)
PROFILE_ROWS = ("Astar", "A5", "A6", "A9", "B1", "B2", "B3", "B4", "C1t", "C2v", "C3", "D1", "D2", "D3")


def profile(named: list[tuple[str, dict]]) -> tuple[list[str], list[list]]:
    """성격 기록 여럿(처음 것이 기준)을 한 표로. 칸 = 새 값만으로 같은 판을 하나로 센 모은 값, 기준 밖 칸에는
    (기준과의 차이, 묶음째 판정 표시: ▲ 묶음째로 성격 쪽 p < 0.05, ▽ 묶음째로 반대 쪽 p < 0.05). 끝에 적 승률과 성격 판정."""
    if len(named) < 2:
        raise ValueError("기준과 견줄 성격 기록이 하나 이상 있어야 합니다")
    base_name, base = named[0]
    own = {name: distinct_keys(list(rows), rows) for name, rows in named}
    results = {name: compare(base, rows) for name, rows in named[1:]}
    header = ["지표", "방향"] + [name for name, _ in named]
    table = []
    for metric in PROFILE_ROWS:
        direction = "↑" if METRICS[metric][0] > 0 else "↓"
        base_value = pooled([base[k] for k in own[base_name]], metric)
        row = [f"{metric} {METRICS[metric][1]}", direction, fmt(base_value)]
        for name, rows in named[1:]:
            value_ = pooled([rows[k] for k in own[name]], metric)
            if value_ is None:
                row.append("-")
                continue
            m = results[name]["metrics"][metric]
            toward, away, _, p = m["clusters"]
            mark = "▲" if cluster_toward(m) else ("▽" if away > toward and p < CLUSTER_P else "")
            gap = "" if base_value is None else f"{value_ - base_value:+.3f}"
            row.append(f"{value_:.3f} ({gap}{mark})")
        table.append(row)
    wins = [f"{broken(rows, own[name])[2]:.3f}" for name, rows in named]
    table.append(["적 승률(같은 판은 하나로, 보고만)", "", *wins])
    for persona in PERSONAS:
        cells = []
        for name, _ in named[1:]:
            verdict = results[name]["personas"][persona]
            cells.append(("통과" if verdict["passed"] else "아님") + ("" if verdict["shown"] else "(드러남 아님)"))
        table.append([f"판정: {persona}", "", "-", *cells])
    return header, table


# ---------------------------------------------------------------- 의도 판정(설계 EV1~EV3, 계획 EV-c)
def persona_letter(name: str) -> str | None:
    """열 이름 첫 글자가 볼 성격(A_x1h1 → A). 기준·복제·그 밖은 None."""
    if name[:1] in INTENT_PERSONAS and (len(name) == 1 or name[1] in "_-"):
        return name[:1]
    return None


def needed_stages(total: int) -> int:
    return math.ceil(total * INTENT_STAGE_SHARE - 1e-9)


def present_line(rows: dict, keys: list, name: str, line: float, strict: bool = False) -> tuple[int, int, list]:
    """absolute와 같되, 그 지표의 분모가 없는 스테이지(값 없음)는 세지 않는다(계획 §7.2의 선 표와 같은 규칙).
    옛 판정(compare)은 absolute를 그대로 쓴다."""
    met, total, missed = absolute(rows, keys, name, line, strict)
    empty = sum(1 for _, v in missed if v is None)
    return met, total - empty, [(label, v) for label, v in missed if v is not None]


def core_line(rows: dict, keys: list, name: str, line: float) -> dict:
    """R1: 전체 값이 선 안이고 (값이 있는) 스테이지의 12/15 이상이 선 안인가."""
    overall = pooled([rows[k] for k in keys], name)
    met, total, missed = present_line(rows, keys, name, line)
    ok = overall is not None and meets(overall, name, line) and met >= needed_stages(total)
    return dict(value=overall, met=met, total=total, missed=missed, ok=ok)


def cluster_away(metric_clusters: tuple) -> bool:
    toward, away, _, p = metric_clusters
    return away > toward and p < CLUSTER_P


def judge_intent(base: dict, new: dict, letter: str | None) -> dict:
    """한 열의 의도 판정. letter가 None이면 공통 항목과 하한만 본다."""
    shared = sorted(set(base) & set(new))
    keys = distinct_keys(shared, base, new)          # R2: 기준·새 값이 둘 다 같은 짝은 하나로
    own = distinct_keys(shared, new)                 # R1·하한: 새 값만으로 같은 판은 하나로
    base_own = distinct_keys(list(base), base)       # 기준 위치: 기준만으로
    result = {"shared": [], "core": [], "reference": []}
    for label, name, line, strict in INTENT_SHARED:
        cl = clusters(base, new, keys, name)
        met = present_line(new, own, name, line, strict) if line is not None else None
        line_ok = met is None or met[0] == met[1]
        result["shared"].append(dict(label=label, name=name, line=line, strict=strict, met=met, clusters=cl,
                                     value=pooled([new[k] for k in own], name), line_ok=line_ok,
                                     not_worse=not cluster_away(cl), ok=line_ok and not cluster_away(cl)))
    timeout = broken(new, own)[0]
    fresh_never = sum(never_attacked(new[k]) and not never_attacked(base[k]) for k in own)
    result["floor"] = dict(timeout=timeout, fresh_never=fresh_never, ok=timeout <= TIMEOUT_CAP and fresh_never == 0)
    if letter is not None:
        _, core, reference, _ = INTENT_PERSONAS[letter]
        for name, line in core:
            base_r1 = core_line(base, base_own, name, line)
            new_r1 = core_line(new, own, name, line)
            cl = clusters(base, new, keys, name)
            r2 = (not cluster_away(cl)) if base_r1["ok"] else cluster_toward({"clusters": cl})
            result["core"].append(dict(name=name, line=line, base=base_r1, new=new_r1, clusters=cl,
                                       inside=base_r1["ok"], r2=r2, ok=new_r1["ok"] and r2))
        for name in reference:
            result["reference"].append(dict(name=name, value=pooled([new[k] for k in own], name),
                                            clusters=clusters(base, new, keys, name)))
    return result


def stage_map(rows: dict, name: str) -> dict:
    """스테이지 → 모은 값(같은 판은 하나로)."""
    keys = distinct_keys(list(rows), rows)
    groups = defaultdict(list)
    for k in keys:
        groups[k[0]].append(rows[k])
    return {stage: pooled(items, name) for stage, items in groups.items()}


def distinct_wins(column: str, named: list[tuple[str, dict]], base: dict) -> dict:
    """S8 구별됨: column의 대표 지표가 기준과 다른 성격의 모든 열보다 성격 쪽인 스테이지 수.
    대표가 둘 이상이면 스테이지마다 지표별 순위(1 = 가장 성격 쪽, 같은 값은 같은 순위)를 평균해 가장 작아야 이긴다."""
    letter = persona_letter(column)
    names = INTENT_PERSONAS[letter][3]
    own_rows = dict(named)[column]
    rivals = [("기준", base)] + [(n, rows) for n, rows in named if persona_letter(n) not in (None, letter)]
    present = {persona_letter(n) for n, _ in named if persona_letter(n) is not None}
    if present != set(INTENT_PERSONAS):
        return dict(ok=False, wins=None, total=None, note="판정 못함(기록 없음: 다른 성격 열이 모두 있어야 함)")
    entries = [(column, own_rows)] + rivals
    maps = {n: [stage_map(rows, name) for name in names] for n, rows in entries}
    stages = sorted(set().union(*(m[0].keys() for m in maps.values())))
    wins = total = 0
    for stage in stages:
        values = {n: [m[i].get(stage) for i in range(len(names))] for n, m in maps.items()}
        if any(v is None for v in values[column]):
            continue
        total += 1
        contenders = {n: v for n, v in values.items() if all(x is not None for x in v)}
        ranks = {n: 0.0 for n in contenders}
        for i, name in enumerate(names):
            direction = ALL_METRICS[name][0]
            for n, v in contenders.items():
                better = sum(1 for m, w in contenders.items() if m != n and direction * (w[i] - v[i]) > 1e-12)
                ranks[n] += (1 + better) / len(names)
        if all(ranks[column] < ranks[n] - 1e-12 for n in contenders if n != column):
            wins += 1
    needed = needed_stages(total) if total else 0
    return dict(ok=total > 0 and wins >= needed, wins=wins, total=total, needed=needed, note="")


def intent(named: list[tuple[str, dict]]) -> dict:
    """의도 판정 전체: named = [(이름, 판 표)], `기준`이 하나 있어야 한다. `복제`는 값만."""
    base = dict(named).get("기준")
    if base is None:
        raise ValueError("`기준=<폴더>`가 있어야 합니다")
    columns = [(n, rows) for n, rows in named if n != "기준"]
    judged = [(n, rows) for n, rows in columns if n != "복제"]
    out = {"base_own": distinct_keys(list(base), base), "columns": {}}
    for name, rows in columns:
        letter = persona_letter(name) if name != "복제" else None
        verdict = judge_intent(base, rows, letter)
        if letter is not None:
            verdict["distinct"] = distinct_wins(name, judged, base)
            verdict["passed"] = (all(item["ok"] for item in verdict["shared"]) and verdict["floor"]["ok"]
                                 and all(item["ok"] for item in verdict["core"]) and verdict["distinct"]["ok"])
        verdict["letter"] = letter
        out["columns"][name] = verdict
    return out


def _mark_shared(item: dict) -> str:
    line = "" if item["line_ok"] else "✗선"
    worse = "" if item["not_worse"] else "▽"
    return (line + worse) or "✓"


def _mark_core(item: dict) -> str:
    toward, away, _, p = item["clusters"]
    move = "▲" if toward > away and p < CLUSTER_P else ("▽" if away > toward and p < CLUSTER_P else "·")
    return f"{'선✓' if item['new']['ok'] else '선✗'}{move}{'' if item['ok'] else ' 걸림'}"


def intent_text(named: list[tuple[str, dict]], result: dict) -> str:
    """사람이 읽는 표(마크다운): 공통 항목 표, 성격마다 핵심·참고 표, 판정 표."""
    base = dict(named)["기준"]
    base_own = result["base_own"]
    columns = list(result["columns"])
    lines = ["의도 판정(같은 판은 하나로 모은 값). 공통: ✓ 통과 · ✗선 망가짐 선(15판 모두)을 못 넘음 · ▽ 기준보다 묶음째로 나빠짐(p < 0.05).",
             "핵심: 선✓/선✗ = R1(전체 + 12/15) · ▲/▽/· = 기준과 묶음째 비교(성격 쪽/반대 쪽/뚜렷하지 않음) · 걸림 = 그 항목에서 걸림.",
             "기준 위치: 안 = 기준이 이미 R1을 넘어 '나빠지지 않음'만 봄, 밖 = 성격 쪽으로 뚜렷이 움직여야 함.", ""]
    header = ["항목", "지표", "선", "기준"] + columns
    table = []
    for index, (label, name, line, strict) in enumerate(INTENT_SHARED):
        sign = "없음(R2만)" if line is None else f"{'<' if strict else ('≥' if ALL_METRICS[name][0] > 0 else '≤')} {line:.2f}"
        row = [label, name, sign, fmt(pooled([base[k] for k in base_own], name))]
        for column in columns:
            item = result["columns"][column]["shared"][index]
            row.append(f"{fmt(item['value'])} {_mark_shared(item)}")
        table.append(row)
    floor_row = ["S7 판이 망가지지 않음", "하한", "시간 초과 ≤ 0.10, 새 공격 없는 판 0", "-"]
    for column in columns:
        f = result["columns"][column]["floor"]
        floor_row.append(f"{f['timeout']:.3f}/{f['fresh_never']} {'✓' if f['ok'] else '✗'}")
    table.append(floor_row)
    lines += ["### 공통 항목", "", markdown(header, table), ""]
    for letter, (persona, core, reference, representative) in INTENT_PERSONAS.items():
        cols = [c for c in columns if result["columns"][c]["letter"] == letter]
        if not cols:
            continue
        header = ["지표", "방향", "선", "기준(위치)"] + cols
        table = []
        for index, (name, line) in enumerate(core):
            first = result["columns"][cols[0]]["core"][index]
            arrow = "↑" if ALL_METRICS[name][0] > 0 else "↓"
            row = [f"{name} {ALL_METRICS[name][1]}", arrow, f"{'≥' if ALL_METRICS[name][0] > 0 else '≤'} {line:.2f}",
                   f"{fmt(first['base']['value'])} {first['base']['met']}/{first['base']['total']} ({'안' if first['inside'] else '밖'})"]
            for column in cols:
                item = result["columns"][column]["core"][index]
                t_, w_, s_, p_ = item["clusters"]
                row.append(f"{fmt(item['new']['value'])} {item['new']['met']}/{item['new']['total']} {_mark_core(item)} ({t_}/{w_}/{s_}, p {p_:.3f})")
            table.append(row)
        for index, name in enumerate(reference):
            arrow = "↑" if ALL_METRICS[name][0] > 0 else "↓"
            row = [f"(참고) {name} {ALL_METRICS[name][1]}", arrow, "-", fmt(pooled([base[k] for k in base_own], name))]
            for column in cols:
                item = result["columns"][column]["reference"][index]
                t_, w_, s_, p_ = item["clusters"]
                row.append(f"{fmt(item['value'])} ({t_}/{w_}/{s_}, p {p_:.3f})")
            table.append(row)
        distinct_row = [f"S8 구별됨(대표 {'·'.join(representative)})", "", "12/15", "-"]
        for column in cols:
            d = result["columns"][column]["distinct"]
            distinct_row.append(d["note"] or f"{d['wins']}/{d['total']} {'✓' if d['ok'] else '✗'}")
        table.append(distinct_row)
        lines += [f"### {persona}", "", markdown(header, table), ""]
    header = ["열", "성격", "판정(도구)", "걸린 곳"]
    table = []
    for column in columns:
        verdict = result["columns"][column]
        letter = verdict["letter"]
        if letter is None:
            stuck = [i["name"] for i in verdict["shared"] if not i["ok"]] + ([] if verdict["floor"]["ok"] else ["하한"])
            table.append([column, "-", "(값만)", ", ".join(stuck) or "없음"])
            continue
        stuck = [i["name"] for i in verdict["shared"] if not i["ok"]] + ([] if verdict["floor"]["ok"] else ["하한"])
        stuck += [i["name"] for i in verdict["core"] if not i["ok"]]
        if not verdict["distinct"]["ok"]:
            stuck.append("S8")
        table.append([column, INTENT_PERSONAS[letter][0], "통과" if verdict["passed"] else "아님", ", ".join(stuck) or "없음"])
    lines += ["### 판정", "", markdown(header, table), "", "눈 점검(설계 EV4)은 도구 밖이다. 통과 = 위 판정 + 눈 점검."]
    return "\n".join(lines)


# ---------------------------------------------------------------- 의도 층 실증 판정(설계 2026-12-03 §3, 계획 TP-14)
def judge_prototype(base: dict, new: dict) -> dict:
    """의도 층 실증 판정 P1~P4. new = 의도 열. 같은 판을 하나로 세는 법은 의도 판정(judge_intent)과 같다:
    기준과의 묶음 비교는 둘 다 같은 짝을 하나로, 선 판정과 하한은 새 값만으로 같은 판을 하나로."""
    shared = sorted(set(base) & set(new))
    keys = distinct_keys(shared, base, new)
    own = distinct_keys(shared, new)
    name, line = PROTO_WAVE
    cl = clusters(base, new, keys, name)
    wave = core_line(new, own, name, line)
    toward = cluster_toward({"clusters": cl})
    p1 = dict(name=name, line=line, clusters=cl, toward=toward, new=wave, ok=toward and wave["ok"])
    p2 = []
    for metric in PROTO_GATHER:
        metric_clusters = clusters(base, new, keys, metric)
        p2.append(dict(name=metric, value=pooled([new[k] for k in own], metric), clusters=metric_clusters,
                       toward=cluster_toward({"clusters": metric_clusters})))
    p3 = []
    for metric, metric_line in PROTO_RUSH_NATURAL:
        met, total, missed = present_line(new, own, metric, metric_line)
        p3.append(dict(name=metric, line=metric_line, value=pooled([new[k] for k in own], metric), met=met, total=total,
                       missed=missed, ok=total > 0 and met == total))
    floor = []
    for metric, metric_line, strict in PROTO_FLOOR:
        met, total, missed = present_line(new, own, metric, metric_line, strict)
        floor.append(dict(name=metric, line=metric_line, strict=strict, value=pooled([new[k] for k in own], metric),
                          met=met, total=total, missed=missed, ok=met == total))
    timeout, never = broken(new, own)[:2]
    p4 = dict(lines=floor, timeout=timeout, never=never,
              ok=all(item["ok"] for item in floor) and timeout <= TIMEOUT_CAP and never == 0)
    p3_ok = all(item["ok"] for item in p3)
    return dict(p1=p1, p2=p2, p3=p3, p3_ok=p3_ok, p4=p4, proven=p1["ok"] and p3_ok and p4["ok"],
                battles=len(own), pairs=len(keys))


def _missed_text(missed: list) -> str:
    return ", ".join(f"{label} {fmt(v)}" for label, v in missed) or "없음"


def prototype_text(named: list[tuple[str, dict]]) -> str:
    """의도 층 실증의 값 표와 판정 표(마크다운). named에 `기준`과 `의도`가 있어야 한다. 그 밖의 열은 값만 싣는다."""
    table_of = dict(named)
    base, new = table_of.get("기준"), table_of.get("의도")
    if base is None or new is None:
        raise ValueError("`기준=<폴더>`와 `의도=<폴더>`가 있어야 합니다")
    result = judge_prototype(base, new)
    own_keys = {name: distinct_keys(list(rows), rows) for name, rows in named}
    lines = ["의도 층 실증 판정(같은 판은 하나로 모은 값). 판정은 `의도` 열에만 한다. 선은 재기 전에 정했다(설계 §3).",
             "괄호 = 기준과 묶음째 비교(성격 쪽/반대 쪽/같음 묶음 수, 부호 뒤집기 p). ▲ 묶음째로 성격 쪽 · ▽ 반대 쪽 · · 뚜렷하지 않음(p < 0.05).", ""]
    header = ["지표", "방향"] + [name for name, _ in named]
    table = []
    for metric in PROTO_VALUES:
        row = [f"{metric} {ALL_METRICS[metric][1]}", "↑" if ALL_METRICS[metric][0] > 0 else "↓"]
        for name, rows in named:
            text = fmt(pooled([rows[k] for k in own_keys[name]], metric))
            if name != "기준" and text != "-":
                shared = sorted(set(base) & set(rows))
                toward, away, same, p = clusters(base, rows, distinct_keys(shared, base, rows), metric)
                if toward + away + same:
                    mark = "▲" if toward > away and p < CLUSTER_P else ("▽" if away > toward and p < CLUSTER_P else "·")
                    text += f" {mark} ({toward}/{away}/{same}, p {p:.3f})"
            row.append(text)
        table.append(row)
    for label, index in (("적 승률", 2), ("시간 초과 비율", 0)):
        table.append([label, ""] + [f"{broken(rows, own_keys[name])[index]:.3f}" for name, rows in named])
    table.append(["적이 한 번도 공격하지 않은 판", ""] + [str(broken(rows, own_keys[name])[1]) for name, rows in named])
    table.append(["판 수(같은 판은 하나로)", ""] + [str(len(own_keys[name])) for name, _ in named])
    lines += ["### 값", "", markdown(header, table), ""]

    p1, p4 = result["p1"], result["p4"]
    toward, away, same, p = p1["clusters"]
    verdicts = [["P1 때를 맞추나", f"{p1['name']} 기준보다 묶음째 성격 쪽(p < 0.05) + 전체 ≥ {p1['line']:.2f} + 12/15",
                 f"묶음 {toward}/{away}/{same}, p {p:.3f} · 전체 {fmt(p1['new']['value'])} · 스테이지 {p1['new']['met']}/{p1['new']['total']}"
                 f" (못 미친 곳: {_missed_text(p1['new']['missed'])})",
                 "넘음" if p1["ok"] else "걸림"]]
    gather = " · ".join(f"{i['name']} {fmt(i['value'])} ({i['clusters'][0]}/{i['clusters'][1]}/{i['clusters'][2]}, p {i['clusters'][3]:.3f})"
                        f"{' 성격 쪽' if i['toward'] else ''}" for i in result["p2"])
    verdicts.append(["P2 모이나", "B1·B2가 기준보다 묶음째 성격 쪽", gather, "(보고만)"])
    rush = " · ".join(f"{i['name']} {fmt(i['value'])}, 스테이지 {i['met']}/{i['total']} (못 미친 곳: {_missed_text(i['missed'])})"
                      for i in result["p3"])
    verdicts.append(["P3 돌입 중에는 자연스러운가", "D1r ≤ 0.35 · D3r ≥ 0.75(값이 있는 스테이지 모두)", rush,
                     "넘음" if result["p3_ok"] else "걸림"])
    floor = " · ".join(f"{i['name']} {fmt(i['value'])}, 스테이지 {i['met']}/{i['total']} (못 미친 곳: {_missed_text(i['missed'])})"
                       for i in p4["lines"])
    verdicts.append(["P4 멈추지 않나", "D2 < 0.10 · D6 ≤ 0.25(스테이지 모두) · 시간 초과 ≤ 0.10 · 공격 없는 판 0",
                     f"{floor} · 시간 초과 {p4['timeout']:.3f} · 공격 없는 판 {p4['never']}", "넘음" if p4["ok"] else "걸림"])
    lines += ["### 판정", "", markdown(["항목", "넘는 조건", "값", "판정"], verdicts), "",
              f"**실증됨 = P1 + P3 + P4 → {'실증됨' if result['proven'] else '아님'}**"]
    return "\n".join(lines)


# ---------------------------------------------------------------- 스테이지별 값
STAGE_COLUMNS = ("Astar", "A1", "A2", "A3", "A4", "A5", "A6", "A7", "A8", "A9",
                 "B1", "B2", "B3", "B4", "B5", "C1", "C1t", "C2", "C2n", "C2a", "C2v", "C3", "C4", "D1", "D2", "D3")


def stage_table(rows: dict) -> tuple[list[str], list[list]]:
    """스테이지마다(같은 판은 하나로) 지표를 모은 값. 마지막 세 줄은 전체·최소·최대."""
    keys = distinct_keys(list(rows), rows)
    groups = defaultdict(list)
    for k in keys:
        groups[k[0]].append(k)
    header = ["스테이지", "판"] + list(STAGE_COLUMNS)
    table = []
    for stage, ks in sorted(groups.items()):
        table.append([stage.replace("Combat_LD_", ""), len(ks)] + [pooled([rows[k] for k in ks], n) for n in STAGE_COLUMNS])
    body = [row[2:] for row in table]
    table.append(["전체", len(keys)] + [pooled([rows[k] for k in keys], n) for n in STAGE_COLUMNS])
    for label, pick in (("최소", min), ("최대", max)):
        table.append([label, ""] + [pick((r[i] for r in body if r[i] is not None), default=None)
                                   for i in range(len(STAGE_COLUMNS))])
    return header, table


def natural_table(rows: dict) -> tuple[list[str], list[list]]:
    """스테이지마다 자연스러움 판별 값과 상대별 분자/분모(같은 판은 하나로, TP-13). 선이 정해진 지표만."""
    keys = distinct_keys(list(rows), rows)
    groups = defaultdict(list)
    for k in keys:
        groups[k[0].replace("Combat_LD_", "")].append(k)
    natural = [(name, line, strict) for name, line, strict in NATURAL if line is not None]
    header = ["스테이지"]
    for name, line, strict in natural:
        sign = ((">" if METRICS[name][0] > 0 else "<") if strict else ("≥" if METRICS[name][0] > 0 else "≤"))
        header.append(f"{name} ({sign} {line})")
    breakdowns = {name: player_breakdown(rows, keys, name, line, strict) for name, line, strict in natural}
    table = []
    for stage, ks in sorted(groups.items()):
        row = [stage]
        for name, line, strict in natural:
            v = pooled([rows[k] for k in ks], name)
            entries = breakdowns[name][stage]
            parts = " · ".join(f"{e[0]} {count_text(e[1], e[2])}" for e in entries)
            if v is None:
                row.append(f"- ({parts})")
            elif meets(v, name, line, strict):
                row.append(f"{v:.3f} ({parts})")
            else:
                row.append(f"**{v:.3f} 못 넘음, {spread_note(entries)}** ({parts})")
        table.append(row)
    return header, table


def markdown(header: list[str], table: list[list]) -> str:
    def cell(v):
        if v is None:
            return "-"
        return f"{v:.2f}" if isinstance(v, float) else str(v)
    lines = ["| " + " | ".join(header) + " |", "|" + "---|" * len(header)]
    lines += ["| " + " | ".join(cell(v) for v in row) + " |" for row in table]
    return "\n".join(lines)


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="플레이 성격 지표 짝 비교·스테이지별 값")
    sub = parser.add_subparsers(dest="command", required=True)
    cmp_parser = sub.add_parser("compare")
    cmp_parser.add_argument("base", type=Path)
    cmp_parser.add_argument("new", type=Path, nargs="+")
    stage_parser = sub.add_parser("stages")
    stage_parser.add_argument("folder", type=Path)
    stage_parser.add_argument("--md", type=Path, default=None)
    profile_parser = sub.add_parser("profile")
    profile_parser.add_argument("named", nargs="+", help="이름=폴더(처음 것이 기준)")
    profile_parser.add_argument("--md", type=Path, default=None)
    intent_parser = sub.add_parser("intent")
    intent_parser.add_argument("named", nargs="+", help="기준=폴더 [복제=폴더] A_이름=폴더 B_이름=폴더 C_이름=폴더 ...")
    intent_parser.add_argument("--md", type=Path, default=None)
    proto_parser = sub.add_parser("prototype")
    proto_parser.add_argument("named", nargs="+", help="기준=폴더 [가중치=폴더 ...] 의도=폴더")
    proto_parser.add_argument("--md", type=Path, default=None)
    args = parser.parse_args(argv)
    if args.command == "compare":
        base = load(args.base)
        for folder in args.new:
            print_compare(folder, compare(base, load(folder)))
    elif args.command == "intent":
        named = []
        for item in args.named:
            name, sep, folder = item.partition("=")
            if not sep:
                raise SystemExit(f"이름=폴더 꼴이어야 합니다: {item}")
            named.append((name, load(Path(folder))))
        text = intent_text(named, intent(named))
        if hasattr(sys.stdout, "reconfigure"):
            sys.stdout.reconfigure(encoding="utf-8")
        print(text)
        if args.md:
            args.md.write_bytes((text + "\n").encode("utf-8"))     # Windows에서도 LF로
    elif args.command == "prototype":
        named = []
        for item in args.named:
            name, sep, folder = item.partition("=")
            if not sep:
                raise SystemExit(f"이름=폴더 꼴이어야 합니다: {item}")
            named.append((name, load(Path(folder))))
        text = prototype_text(named)
        if hasattr(sys.stdout, "reconfigure"):
            sys.stdout.reconfigure(encoding="utf-8")
        print(text)
        if args.md:
            args.md.write_bytes((text + "\n").encode("utf-8"))     # Windows에서도 LF로
    elif args.command == "profile":
        named = []
        for item in args.named:
            name, sep, folder = item.partition("=")
            if not sep:
                raise SystemExit(f"이름=폴더 꼴이어야 합니다: {item}")
            named.append((name, load(Path(folder))))
        text = ("성격 프로필(같은 판은 하나로 모은 값, 괄호 = 기준과의 차이·▲ 묶음째로 성격 쪽·▽ 반대 쪽, p < 0.05):\n\n"
                + markdown(*profile(named)))
        print(text)
        if args.md:
            args.md.write_bytes((text + "\n").encode("utf-8"))     # Windows에서도 LF로
    else:
        rows = load(args.folder)
        text = (markdown(*stage_table(rows)) + "\n\n자연스러움 상대별(같은 판은 하나로, 분자/분모):\n\n"
                + markdown(*natural_table(rows)))
        print(text)
        if args.md:
            args.md.write_bytes((text + "\n").encode("utf-8"))     # Windows에서도 LF로
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
