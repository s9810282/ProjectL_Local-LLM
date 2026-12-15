"""싼 체(F3)를 지난 수를 "돌입으로 끝나는 계획"의 몫으로 나눠 센다. 결과를 본 뒤의 셈이고 판정이 아니다(다른 세션의 지적, 2026-12-15).

마지막 명령이 돌입이면 한 턴만 두어도 그 각본은 끝까지 간 것으로 센다(설계 §10.2의 8). 그래서 돌입으로 끝나는 각본은 싼 체의 "끝까지 감"에 유리하다.
  갈래: 묶음의 각본이 모두 돌입으로 끝남 / 섞임 / 하나도 없음
  단계: 시작된 판이 절반 이상(조건의 몫) → 그 가운데 끝까지 간 각본이 절반 이상(명령의 몫)
사용(LLMTest에서): python results/playstyle/20261215_pbc/ending.py  → ending.txt, ending.json
"""
import json
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.stdout.reconfigure(encoding="utf-8")
from verdict import fisher, read  # noqa: E402

GROUPS = [("L", "L(9B)", "llm"), ("R", "R(고르게)", "rand"), ("S", "R′(실제 값)", "seen")]
KINDS = ["모두 돌입으로 끝남", "섞임", "하나도 없음"]


def kind(book: dict) -> str:
    ends = [play["plan"][-1]["order"] == "assault" for play in book["plays"]]
    return KINDS[0] if all(ends) else KINDS[1] if any(ends) else KINDS[2]


def main() -> None:
    out, lines = {}, []
    for key, title, folder in GROUPS:
        path = HERE / f"cheap_{key.lower()}.json"
        if not path.exists():
            lines.append(f"{title}: 아직 없음")
            continue
        cheap = read(path)
        kinds = {name: kind(read(HERE / folder / f"{name}.json")) for name in cheap}
        table = {k: [sum(cheap[n]["pass"] for n in cheap if kinds[n] == k), sum(v == k for v in kinds.values())] for k in KINDS}
        started = [n for n in cheap if cheap[n]["share"] >= 0.5]
        done = [n for n in started if cheap[n]["finish"] >= 0.5]
        assert len(done) == sum(f["pass"] for f in cheap.values()), "단계로 나눈 수가 싼 체의 판정과 다르다"
        split = {word: [sum(n in done for n in started if (kinds[n] != KINDS[2]) == has), sum((kinds[n] != KINDS[2]) == has for n in started)]
                 for word, has in (("돌입으로 끝나는 것이 있음", True), ("없음", False))}
        out[key] = {"kinds": table, "checked": len(cheap), "started": len(started), "done": len(done), "split": split}
        lines.append(f"{title} 검사를 지난 {len(cheap)}개: " + ", ".join(f"{k} {a}/{b}" for k, (a, b) in table.items())
                     + f" | 시작된 판이 절반 이상 {len(started)}, 그 가운데 끝까지 {len(done)} (" + ", ".join(f"{k} {a}/{b}" for k, (a, b) in split.items()) + ")")
    for other in ("R", "S"):
        if other not in out:
            continue
        a, b = out["L"], out[other]
        lines.append(f"L 대 {other} 피셔(양쪽): 시작 {a['started']}/40 대 {b['started']}/40 p {fisher(a['started'], b['started'], 40, 40):.3f}"
                     f" | 시작된 것 가운데 끝까지 {a['done']}/{a['started']} 대 {b['done']}/{b['started']} p {fisher(a['done'], b['done'], a['started'], b['started']):.3f}"
                     f" | 시작되고 돌입으로 끝나는 것이 있는 것끼리 {' 대 '.join('/'.join(map(str, s['split']['돌입으로 끝나는 것이 있음'])) for s in (a, b))} p {fisher(a['split']['돌입으로 끝나는 것이 있음'][0], b['split']['돌입으로 끝나는 것이 있음'][0], a['split']['돌입으로 끝나는 것이 있음'][1], b['split']['돌입으로 끝나는 것이 있음'][1]):.3f}"
                     f" | 섞임끼리 p {fisher(a['kinds'][KINDS[1]][0], b['kinds'][KINDS[1]][0], a['kinds'][KINDS[1]][1], b['kinds'][KINDS[1]][1]):.3f}"
                     f" | 싼 체 전체 p {fisher(a['done'], b['done'], 40, 40):.3f}")
    text = "\n".join(lines) + "\n"
    (HERE / "ending.txt").write_bytes(text.encode("utf-8"))
    (HERE / "ending.json").write_bytes((json.dumps(out, ensure_ascii=False, indent=1) + "\n").encode("utf-8"))
    print(text)


if __name__ == "__main__":
    main()
