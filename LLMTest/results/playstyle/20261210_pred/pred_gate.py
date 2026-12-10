"""상대 턴 예측 관문 실험의 판정. 설계 docs/2026-12-10-llm-opponent-turn-prediction-gate-design.md §2.4 · §6.

pred_ask.py가 남긴 답을 pred_collect.py의 판(정답 · 기준선)과 맞춰 읽는다.

  P0  못 읽은 답 0, 실행기 오류 0 (묻기가 끝까지 갔고 판마다 두 순서의 답이 있다)
  P1  가를 수 있는 판 가운데 두 순서에서 고른 유닛이 같은 판의 비율 70% 이상
  P2  (검증용 씨앗에서만 판정) LLM 예측기가 주 기준선보다 뚜렷이 잘 맞힌다: 판마다 (LLM 예측기의 점수 − 주 기준선의 점수)를
      전투마다 더하고, 합이 0이 아닌 전투만으로 양쪽 부호 검정 p < 0.05. 그리고 씨앗마다 따로 봐도 LLM 쪽이 높다
  LLM 예측기 = 두 순서의 답이 같으면 그 유닛, 다르면 주 기준선의 답
  주 기준선  = K3(PR-a에서 조정용 씨앗으로 고정. 설계 §13.1)

사용(LLMTest에서): python results/playstyle/20261210_pred/pred_gate.py <tune|verify> <판 파일[,판 파일]> <답 파일[,답 파일]> [...]
  답 파일을 쉼표로 이으면 한 조합의 여러 씨앗을 합쳐 읽는다(2026-12-10 PR-c에서 더함. 조정용 씨앗의 출력은 그대로 다시 나온다).
  tune    조정용 씨앗: P0 · P1을 판정하고 나머지는 값만 적는다(판정 아님)
  verify  검증용 씨앗: P0 · P1 · P2를 판정한다
"""
from collections import Counter, defaultdict
import json
from math import comb
from pathlib import Path
import statistics
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))
from pred_report import NAMES, add_values, credit, informative, load, usable  # noqa: E402

MAIN = "K3"
P1_LINE = 0.70
P2_LINE = 0.05


def sign_test(wins, losses):
    """양쪽 부호 검정의 p."""
    n = wins + losses
    if n == 0:
        return 1.0
    tail = sum(comb(n, k) for k in range(0, min(wins, losses) + 1)) / 2 ** n
    return min(1.0, 2 * tail)


def pairs(board, value_of):
    won = total = 0.0
    hit = [u for u in board["units"] if u["hit"]]
    miss = [u for u in board["units"] if not u["hit"]]
    for a in hit:
        for b in miss:
            total += 1
            won += 1.0 if value_of(a) > value_of(b) else 0.5 if value_of(a) == value_of(b) else 0.0
    return won, total


def read_answers(path, boards_by_key):
    rows = []
    with Path(path).open(encoding="utf-8") as handle:
        for line in handle:
            if not line.strip():
                continue
            row = json.loads(line)
            board = boards_by_key[(row["seed"], row["stage"], row["player"], row["turn"])]
            orders = {o["order"]: o for o in row["orders"]}
            rows.append((board, orders))
    return rows


def fmt(value):
    return "—" if value is None else f"{value:.1%}"


def mean(values):
    values = list(values)
    return statistics.fmean(values) if values else None


def report(mode, boards, paths):
    """paths = 한 조합의 답 파일들(씨앗마다 하나). 합쳐서 읽는다."""
    by_key = {(b["seed"], b["stage"], b["player"], b["turn"]): b for b in boards}
    rows, stopped = [], None
    good = [b for b in boards if usable(b)]
    print(f"\n# {' + '.join(Path(p).name for p in paths)}")
    for path in paths:
        run_path = Path(str(path) + ".run.json")
        run = json.loads(run_path.read_text(encoding="utf-8")) if run_path.exists() else {}
        rows += read_answers(path, by_key)
        stopped = stopped or run.get("stopped")
        print(f"- 모델 {run.get('modelLabel')} · 화면 {run.get('view')} · 지시문 {run.get('prompt')} SHA256 {str(run.get('promptSha256'))[:12]} · "
              f"보낸 요청 {run.get('requestsSent')} · 저장한 답 {run.get('answersFromCache')} · 지연 중앙 {run.get('waitMedianMs')}ms · "
              f"입력 토큰 중앙 {run.get('tokensEvaluatedMedian')} · {run.get('seconds')}초")

    complete = all(set(orders) == {"fwd", "rev"} for _, orders in rows)
    p0 = len(rows) == len(good) and complete and not stopped
    print(f"\n## P0 읽힘: 답이 있는 판 {len(rows)} / 쓸 수 있는 판 {len(good)}, 멈춤 {stopped} → **{'넘음' if p0 else '못 넘음'}**")

    clear = [(b, o) for b, o in rows if informative(b)]
    agree_all = sum(o["fwd"]["choiceUid"] == o["rev"]["choiceUid"] for _, o in rows)
    agree = [(b, o) for b, o in clear if o["fwd"]["choiceUid"] == o["rev"]["choiceUid"]]
    share = len(agree) / len(clear) if clear else 0.0
    p1 = share >= P1_LINE
    print(f"\n## P1 일관: 가를 수 있는 판 {len(clear)}개 가운데 두 순서의 답이 같은 판 {len(agree)}개 = {share:.1%} "
          f"(선 {P1_LINE:.0%} 이상) → **{'넘음' if p1 else '못 넘음'}**")
    print(f"- 쓸 수 있는 판 전체로는 {agree_all}/{len(rows)} = {agree_all / len(rows):.1%}")
    spots = {order: Counter() for order in ("fwd", "rev")}
    for _, orders in rows:
        for order, answer in orders.items():
            place = answer["uids"].index(answer["choiceUid"])
            spots[order]["첫 자리" if place == 0 else "끝 자리" if place == len(answer["uids"]) - 1 else "가운데"] += 1
    print(f"- 고른 자리: 정해진 순서 {dict(spots['fwd'])} · 뒤집은 순서 {dict(spots['rev'])}")
    not_max = sum(not a["choiceIsMax"] for _, o in rows for a in o.values())
    print(f"- 고른 유닛이 자기 최고점이 아닌 답: {not_max}/{2 * len(rows)}")

    def hit_of(board, uid):
        return float(next(u["hit"] for u in board["units"] if u["uid"] == uid))

    def system(board, orders):
        same = orders["fwd"]["choiceUid"] == orders["rev"]["choiceUid"]
        return hit_of(board, orders["fwd"]["choiceUid"]) if same else credit(board, MAIN)

    print(f"\n## 맞힘 비율 (가를 수 있는 판 {len(clear)}개){'' if mode == 'verify' else ' — 조정용 씨앗의 값이고 판정이 아니다'}\n")
    print("| 예측 | 맞힘 비율 |")
    print("|---|---|")
    print(f"| 정해진 순서의 답만 | {fmt(mean(hit_of(b, o['fwd']['choiceUid']) for b, o in clear))} |")
    print(f"| 뒤집은 순서의 답만 | {fmt(mean(hit_of(b, o['rev']['choiceUid']) for b, o in clear))} |")
    print(f"| 두 순서가 같은 판({len(agree)}개)에서 LLM의 답 | {fmt(mean(hit_of(b, o['fwd']['choiceUid']) for b, o in agree))} |")
    print(f"| 같은 판에서 주 기준선 | {fmt(mean(credit(b, MAIN) for b, _ in agree))} |")
    print(f"| **LLM 예측기**(같으면 LLM, 다르면 주 기준선) | **{fmt(mean(system(b, o) for b, o in clear))}** |")
    print(f"| **주 기준선** {NAMES[MAIN]} | **{fmt(mean(credit(b, MAIN) for b, _ in clear))}** |")
    for key in ("K2", "K1", "K4", "K0"):
        print(f"| {NAMES[key]} | {fmt(mean(credit(b, key) for b, _ in clear))} |")

    print("\n**판 안 짝 맞힘** (맞은 유닛의 점수가 안 맞은 유닛보다 높은 짝의 비율, 동점 0.5)\n")
    for order in ("fwd", "rev"):
        won = total = 0.0
        for board, orders in clear:
            scores = dict(zip(orders[order]["uids"], orders[order]["scores"]))
            w, t = pairs(board, lambda u: scores[u["uid"]])
            won, total = won + w, total + t
        print(f"- LLM 점수({'정해진' if order == 'fwd' else '뒤집은'} 순서): {won / total:.3f}")
    won = total = 0.0
    for board, _ in clear:
        w, t = pairs(board, lambda u: u[MAIN])
        won, total = won + w, total + t
    print(f"- 주 기준선: {won / total:.3f}")

    better = [(b, o) for b, o in agree if system(b, o) > credit(b, MAIN)]
    worse = [(b, o) for b, o in agree if system(b, o) < credit(b, MAIN)]
    same_top = sum(1 for b, o in agree if next(u for u in b["units"] if u["uid"] == o["fwd"]["choiceUid"])[MAIN]
                   == max(u[MAIN] for u in b["units"]))
    zero = sum(1 for b, o in agree if next(u for u in b["units"] if u["uid"] == o["fwd"]["choiceUid"])["reach"] == 0)
    print(f"\n**LLM 예측기 대 주 기준선** (두 순서가 같은 판 {len(agree)}개 가운데)")
    print(f"- LLM이 고른 유닛이 주 기준선의 최고점 유닛(동점 포함)인 판: {same_top}")
    print(f"- LLM이 닿는 상대가 없는 유닛을 고른 판: {zero}")
    print(f"- LLM 쪽 점수가 높은 판 {len(better)} · 주 기준선 쪽이 높은 판 {len(worse)}")
    battles = defaultdict(float)
    by_seed = defaultdict(float)
    for board, orders in clear:
        diff = system(board, orders) - credit(board, MAIN)
        battles[(board["seed"], board["stage"], board["player"])] += diff
        by_seed[board["seed"]] += diff
    wins = sum(v > 1e-9 for v in battles.values())
    losses = sum(v < -1e-9 for v in battles.values())
    p = sign_test(wins, losses)
    print(f"- 전투 묶음: LLM 쪽이 높은 전투 {wins} · 주 기준선 쪽이 높은 전투 {losses} · 같은 전투 {len(battles) - wins - losses} · "
          f"양쪽 부호 검정 p = {p:.3f}")
    print(f"- 씨앗별 점수 차의 합(LLM 예측기 − 주 기준선): " + ", ".join(f"씨앗 {s}: {v:+.2f}" for s, v in sorted(by_seed.items())))
    if mode == "verify":
        direction = all(v > 0 for v in by_seed.values())
        p2 = wins > losses and p < P2_LINE and direction
        print(f"\n## P2 기준선보다 나음: p {p:.3f} (선 {P2_LINE} 미만), 씨앗마다 LLM 쪽이 높음 {'예' if direction else '아니오'} "
              f"→ **{'넘음' if p2 else '못 넘음'}**")

    def split(title, groups):
        print(f"\n**{title}**\n\n| 나눔 | 가를 수 있는 판 | 두 순서 일치 | LLM 예측기 | 주 기준선 |")
        print("|---|---|---|---|---|")
        for label, test in groups:
            part = [(b, o) for b, o in clear if test(b)]
            if not part:
                continue
            same = sum(o["fwd"]["choiceUid"] == o["rev"]["choiceUid"] for _, o in part)
            print(f"| {label} | {len(part)} | {same / len(part):.1%} | {fmt(mean(system(b, o) for b, o in part))} | "
                  f"{fmt(mean(credit(b, MAIN) for b, _ in part))} |")

    players = sorted({b["player"] for b, _ in clear})
    split("상대별", [(p, lambda b, p=p: b["player"] == p) for p in players])
    split("적 턴 순서별", [("첫 적 턴 뒤", lambda b: b["turn"] == 1), ("둘째", lambda b: b["turn"] == 2),
                           ("셋째 이후", lambda b: b["turn"] >= 3)])
    split("우리 유닛 수별", [("2~3기", lambda b: len(b["units"]) <= 3), ("4기", lambda b: len(b["units"]) == 4),
                            ("5기 이상", lambda b: len(b["units"]) >= 5)])
    return p0, p1


def main():
    mode, board_paths, answer_paths = sys.argv[1], sys.argv[2].split(","), sys.argv[3:]
    if mode not in ("tune", "verify"):
        raise SystemExit(f"모르는 모드: {mode}")
    boards = load(board_paths)
    add_values(boards)
    print(f"# 상대 턴 예측 관문 — {'조정용 씨앗(P0 · P1만 판정)' if mode == 'tune' else '검증용 씨앗(P0 · P1 · P2 판정)'}")
    print(f"- 판 파일 {', '.join(Path(p).name for p in board_paths)} · 주 기준선 {NAMES[MAIN]}")
    for group in answer_paths:
        report(mode, boards, group.split(","))


if __name__ == "__main__":
    main()
