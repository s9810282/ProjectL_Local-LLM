"""폭 정하기(LLM 단계 계획 docs/2026-12-04-llm-unit-choice-plan.md LB-b, TP-14). 저장된 기록만 읽는다.

규칙(재기 전에 계획에 적은 것 그대로):
  범위 안 무작위 `band<Δ>:rand`가 품질 선 둘을 넘는 **가장 넓은 Δ**를 쓴다. 넷 다 못 넘으면 Δ = 0, 넷 다 넘으면 320.
  ① 승패: 복제(`game`, 같은 씨앗으로 새로 돌린 것)보다 뚜렷이 약하지 않다(승패 묶음 비교. 12-04 가름 실험 G4와 같은 읽는 법).
  ② 자연스러움: 판을 모두 모은 전체 값이 선 안(칠 수 있는데 안 침 D1 ≤ 0.15, 제자리 D2 < 0.10, 칠 수 없을 때 접근 D3 ≥ 0.75. Q-F3).
함께 낸다(판정에 쓰지 않음): 폭마다 화면 후보가 둘 이상인 결정의 비율, 위협·걸음이 갈리는 결정의 비율, 스테이지별 자연스러움.

사용(LLMTest에서): python results/playstyle/20261204_lbb/lbb_width.py <측정 접두(예: 20261204T…Z_lbb)>
  기록: results/sim/<접두>_{game,b0,b20,b80,b320}_g*, 성격 지표 재집계: results/playstyle/20261204_lbb_{game,b0,b20,b80,b320}
"""
from collections import Counter
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "20261204_lb"))
sys.stdout.reconfigure(encoding="utf-8")

import lb_decisions as dec  # noqa: E402
from sim.outcome_compare import compare as outcome, load as load_outcome  # noqa: E402
from sim.playstyle_compare import NATURAL, absolute, distinct_keys, load as load_style, meets, pooled  # noqa: E402

SIM, STYLE = Path("results/sim"), Path("results/playstyle")
WIDTHS = (0, 20, 80, 320)
BATTLES = 90                     # 판 15 × 상대 셋 × 씨앗 둘


def records(prefix):
    out = {}
    for folder in sorted(SIM.glob(prefix + "_g*")):
        if folder.is_dir():
            for path in (folder / "battles").glob("*.json"):
                stage, _, player, seed = path.stem.split("__")
                out[(stage, player, int(seed))] = json.loads(path.read_text(encoding="utf-8"))["record"]
    return out


def wins(rows):
    count = Counter(r["outcome"] for r in rows.values())
    return f"적 승 {count['enemy_win']} · 플레이어 승 {count['player_win']} · 시간 초과 {count['timeout']} / {len(rows)}"


def natural(rows):
    """(전체 값이 셋 다 선 안인가, 글)."""
    keys = distinct_keys(list(rows), rows)
    ok, parts = True, []
    for metric, line, strict in NATURAL:
        if line is None:
            continue
        overall = pooled([rows[k] for k in keys], metric)
        met = absolute(rows, keys, metric, line, strict)
        inside = overall is not None and meets(overall, metric, line, strict)
        ok &= inside
        parts.append(f"{metric} {overall:.3f}{'' if inside else '(선 밖)'} · 스테이지 {met[0]}/{met[1]}")
    return ok, " / ".join(parts)


def main():
    prefix = sys.argv[1]
    base_rows = records(f"{prefix}_game")
    assert len(base_rows) == BATTLES, len(base_rows)
    base_ok, base_text = natural(load_style(STYLE / "20261204_lbb_game"))
    print(f"- 복제(game): {wins(base_rows)} · 자연스러움 {base_text} → 전체 값 {'선 안' if base_ok else '선 밖'}")
    base, _ = load_outcome([f"{prefix}_game_g*"])
    passed = {}
    for width in WIDTHS:
        tag = f"b{width}"
        rows = records(f"{prefix}_{tag}")
        assert len(rows) == BATTLES, (tag, len(rows))
        new, _ = load_outcome([f"{prefix}_{tag}_g*"])
        res = outcome(base, new)
        judged = res["verdict"] != "판정 못함"
        weaker = judged and res["cluster_worse"] > res["cluster_better"]
        stronger = judged and res["cluster_better"] > res["cluster_worse"]
        ok, text = natural(load_style(STYLE / f"20261204_lbb_{tag}"))
        passed[width] = (not weaker) and ok
        stats = dec.stats(dec.distinct(dec.load(f"{prefix}_{tag}")))
        loo = "-" if res["loo_p"] is None else format(res["loo_p"], ".4f")
        print(f"\n## Δ = {width} (band{width}:rand)")
        print(f"- {wins(rows)}")
        print(f"- ① 승패: 판정 {res['verdict']} — 묶음 {res['cluster_better']} 대 {res['cluster_worse']}(묶음 {res['clusters']}개), "
              f"묶음째 p {res['cluster_p']:.4f}, 판 하나 뺌 최대 p {loo} → "
              f"**{'뚜렷이 약하다' if weaker else '뚜렷이 세다' if stronger else '뚜렷이 약하지 않다'}**")
        print(f"- ② 자연스러움(전체 값): {text} → **{'선 안' if ok else '선 밖'}**")
        print(f"- **품질 선: {'넘음' if passed[width] else '못 넘음'}**")
        print(f"- 결정 {stats['decisions']} · 화면 후보 둘 이상 {dec.ratio(stats['multi'], stats['decisions'])} · "
              f"위협이 갈림 {dec.ratio(stats['threat_differs'], stats['decisions'])} · "
              f"걸음이 갈림 {dec.ratio(stats['steps_differs'], stats['decisions'])} · "
              f"잡힐 수 있는 후보가 목록에 있던 결정 {stats['dies_listed']}, 그런 후보를 고른 결정 {stats['dies_picked']} · "
              f"후보 둘 이상에서 룰과 같은 선택 {dec.ratio(stats['same_as_rule'], stats['multi'])}")
    widest = max((w for w in WIDTHS if passed[w]), default=None)
    print("\n## 규칙대로 고른 폭")
    print(f"- 품질 선을 넘은 폭: {[w for w in WIDTHS if passed[w]] or '없음'}")
    print(f"- **Δ = {0 if widest is None else widest}**" + (" (넷 다 못 넘어 0으로 한다)" if widest is None else ""))


main()
