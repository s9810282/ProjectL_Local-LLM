"""C: 9B가 확신할 때만 9B의 명령을 쓰면 — 저장된 답으로만 센다(2026-12-12, 새 물음 없음, 판정 아님).

확신의 정의(세기 전에 정함)
  가. 두 순서 일치: 정해진 순서와 뒤집은 순서의 첫 명령 낱말이 같은 판
  나. 순서 섞기 쏠림: 회전 n가지 가운데 가장 많은 첫 명령의 몫 s가 0.75 이상인 판
비교할 룰(세기 전에 정함)
  R1 늘 돌입(지금 룰 AI tac이 하는 것: 나아가 칠 수 있는 상대를 친다)
  R2 본진에 닿는 상대가 있으면 본진 지키기, 아니면 돌입
곁 값: 확신한 판의 9B 명령을 가장 잘 맞히는 한 줄 조건(본 뒤에 고른 것이라 사후 값)

사용(LLMTest에서): python results/playstyle/20261212_fix9b/c_count.py
"""
from collections import Counter
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.tac_order import WORDS, word  # noqa: E402

KO = {"assault": "돌입", "regroup": "집결", "withdraw": "후퇴", "lure": "유인", "guard": "본진 지키기"}
TWO_TUNE = Path("results/playstyle/20261212_sizecheck/answers_k0_9b.jsonl")      # ollama 9B, 조정용 76
SHUFFLE = Path("results/playstyle/20261212_shuffle/answers_s9b.jsonl")            # ollama 9B, 회전, 조정용 76
TWO_GATE = Path("results/playstyle/20261211_cmdplan/order_answers_gate_v2.jsonl")  # LlamaLib 9B, 본 315(씨앗 141 · 142)


def jsonl(path: Path) -> list[dict]:
    return [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines() if line.strip()]


def pct(part: int, whole: int) -> str:
    return f"{part}/{whole} = {part / whole:.1%}" if whole else "0/0"


def key(r: dict) -> tuple:
    return (r["stage"], r["player"], r["seed"], r["round"])


def hq(r: dict) -> bool:
    return bool(r["formation"]["playersThatCanReachHeadquarters"])


def main_hit(r: dict) -> bool:
    return bool(r["situation"]["thisTurn"]["canAttackMain"])


def r1(r: dict) -> str:
    return "assault"


def r2(r: dict) -> str:
    return "guard" if hq(r) else "assault"


def two_choice(r: dict) -> str | None:
    plans = [a["plan"] for a in r["answers"]]
    if None in plans or word(plans[0][0]) != word(plans[1][0]):
        return None
    return word(plans[0][0])


def shuffle_choice(r: dict) -> tuple[str | None, float]:
    firsts = Counter(word(a["plan"][0]) for a in r["answers"] if a["plan"])
    n = sum(firsts.values())
    top, count = firsts.most_common(1)[0]
    return (top if count / n >= 0.75 else None), count / n


def describe(name: str, rows: list[dict], picks: dict) -> None:
    sure = [r for r in rows if picks[key(r)]]
    print(f"### {name}\n")
    print(f"- 9B가 확신한 판: {pct(len(sure), len(rows))}. 나머지 {len(rows) - len(sure)}개 판은 룰이 정한다")
    if not sure:
        print()
        return
    chosen = Counter(picks[key(r)] for r in sure)
    print("- 확신한 판의 9B 명령: " + ", ".join(f"{KO[w]} {chosen[w]}" for w in WORDS))
    for rule_name, rule in (("R1 늘 돌입", r1), ("R2 본진 위협이면 본진 지키기, 아니면 돌입", r2)):
        same = sum(picks[key(r)] == rule(r) for r in sure)
        print(f"- {rule_name}와 같은 판: {pct(same, len(sure))} → 9B가 룰과 다른 명령을 내는 판은 전체의 {pct(len(sure) - same, len(rows))}")
    by = Counter((("본진 위협" if hq(r) else "본진 안전") + " · " + ("메인 칠 수 있음" if main_hit(r) else "메인 못 침"), picks[key(r)]) for r in sure)
    print("- 판의 사정별: " + "; ".join(f"{c} → {KO[w]} {n}" for (c, w), n in sorted(by.items())))
    best = None
    for cond_name, cond in (("본진 위협", hq), ("메인 칠 수 있음", main_hit)):
        for yes in WORDS:
            for no in WORDS:
                hit = sum(picks[key(r)] == (yes if cond(r) else no) for r in sure)
                if best is None or hit > best[0]:
                    best = (hit, f"{cond_name}이면 {KO[yes]}, 아니면 {KO[no]}")
    print(f"- (사후) 확신한 판의 9B 명령을 가장 잘 맞히는 한 줄 조건: \"{best[1]}\" {pct(best[0], len(sure))}\n")


def main() -> None:
    two = jsonl(TWO_TUNE)
    shuffle = {key(r): r for r in jsonl(SHUFFLE)}
    gate = jsonl(TWO_GATE)
    print("# C: 9B가 확신할 때만 9B의 명령을 쓰면 — 저장된 답으로 센 것\n")
    print("판정이 아니다. 확신의 정의와 비교할 룰은 세기 전에 정했다(파일 머리말).\n")
    print("## 조정용 76개(씨앗 139, ollama 9B, 지시문 v2)\n")
    describe("가. 두 순서 일치", two, {key(r): two_choice(r) for r in two})
    shuffle_picks = {k: shuffle_choice(r)[0] for k, r in shuffle.items()}
    describe("나. 순서 섞기 쏠림 0.75 이상", two, shuffle_picks)
    both = {key(r): (two_choice(r) if two_choice(r) and two_choice(r) == shuffle_picks[key(r)] else None) for r in two}
    describe("가 · 나 둘 다", two, both)
    print("## 본 315개(씨앗 141 · 142, LlamaLib 9B, 지시문 v2) — 두 순서 일치만\n")
    describe("가. 두 순서 일치", gate, {key(r): two_choice(r) for r in gate})


if __name__ == "__main__":
    main()
