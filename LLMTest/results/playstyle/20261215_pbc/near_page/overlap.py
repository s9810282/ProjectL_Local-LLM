"""아깝게 떨어진 셋(l03, l28, l35)과 기준 룰이 서로 똑같이 둔 판의 수(씨앗 151 ~ 158, 360판). 결과를 본 뒤의 셈이고 판정이 아니다.
사용(LLMTest에서): python results/playstyle/20261215_pbc/near_page/overlap.py  → overlap.txt
"""
from itertools import combinations
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(Path.cwd()), str(HERE.parents[1] / "20261215_pbb")]
sys.stdout.reconfigure(encoding="utf-8")
import sieve  # noqa: E402

stamp = (HERE.parent / "stamp.txt").read_text(encoding="utf-8").strip()
found = {}
for name in ("tac", "l03", "l28", "l35"):
    found[name] = {}
    for folder in sorted(sieve.SIM.glob(f"{stamp}_{name}_g*")):
        found[name].update(sieve.moves(folder))
    assert len(found[name]) == 360, (name, len(found[name]))
lines = [f"{a} = {b}: 360판 가운데 {sum(found[a][k] == found[b][k] for k in found[a])}판이 적의 수까지 같다" for a, b in combinations(found, 2)]
both = [k for k in found["l03"] if found["l03"][k] != found["tac"][k] and found["l28"][k] != found["tac"][k]]
lines.append(f"l03과 l28이 둘 다 기준 룰과 다르게 둔 {len(both)}판 가운데 {sum(found['l03'][k] == found['l28'][k] for k in both)}판이 서로 같다")
(HERE / "overlap.txt").write_bytes(("\n".join(lines) + "\n").encode("utf-8"))
print("\n".join(lines))
