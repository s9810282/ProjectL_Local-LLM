"""연구 전체 정리(docs/2026-12-15-research-results-overview.md)의 핵심 승수를 저장된 판 기록(battles.csv)에서 다시 센다. 새 판은 두지 않는다.

판정 함수는 sim/outcome_compare.py(묶음째 순열 검정)를 그대로 쓴다. 다섯 묶음을 합친 값과 "턴 계획 AI 대 새 룰"은
결과가 나온 뒤에 한 셈이라 참고다(미리 적은 선이 없다).
사용(LLMTest에서): python results/overview/20261215_recount/recount.py  → recount.txt
"""
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")
from sim.outcome_compare import compare, load  # noqa: E402

HERE = Path(__file__).resolve().parent
SETS = [("0~7", "20261202T000516Z_ms_game_g*", "20261207T101937Z_rbd_tac_g*"), ("8~15", "20261207T125058Z_rbi_game_g*", "20261207T172515Z_rbi_tac_g*"),
        ("26~33", "20261210T121300Z_cmd9bm_game_g*", "20261210T121300Z_cmd9bm_tac_g*"), ("143~150", "20261215T*_pbb_game_g*", "20261215T*_pbb_tac_g*"),
        ("151~158", "20261215T*_pbc_game_g*", "20261215T*_pbc_tac_g*")]
ONE = [("9B 지휘관", "20261210T102530Z_cmd9bm_llm_g*"), ("고정 작전(기준)", "20261210T121300Z_cmd9bm_tac_g*"), ("조건문 세 줄", "20261210T121300Z_cmd9bm_rule_g*"),
       ("무작위 전환", "20261210T121300Z_cmd9bm_rand_g*"), ("새 룰(90판)", "20261208T160916Z_rbe3_tac_g*"), ("새 룰 + 4B 무모", "20261208T161635Z_rbe3_lreck_g*"),
       ("새 룰 + 4B 신중", "20261208T161635Z_rbe3_lcaut_g*"), ("새 룰 + 계수 무모", "20261208T160916Z_rbe3_rreck_g*"), ("새 룰 + 계수 신중", "20261208T160916Z_rbe3_rcaut_g*"),
       ("복제 + 4B 무모", "20261205T063555Z_lbd_reckless_g*"), ("복제 + 4B 신중", "20261205T063555Z_lbd_cautious_g*")]


def wins(rows: dict, player: str | None = None) -> int:
    return sum(row["outcome"] == "enemy_win" for key, row in rows.items() if player in (None, key[2]))


def main() -> None:
    lines, old, new = ["[복제 → 새 룰] 적 승, 묶음째 순열 검정"], {}, {}
    for seeds, base, rule in SETS:
        a, b = load([base])[0], load([rule])[0]
        found = compare(a, b)
        assert len(a) == len(b) == found["pairs"] == 360 and not set(a) & set(old), seeds
        lines.append(f"씨앗 {seeds}: {wins(a)} → {wins(b)} / 360, 나아진 판 {found['better']} · 나빠진 판 {found['worse']}, p {found['cluster_p']:.4f}, {found['verdict']}")
        old.update(a), new.update(b)
    found = compare(old, new)
    lines.append(f"다섯 묶음 합: {wins(old)} → {wins(new)} / {len(old)} ({wins(old) / len(old):.1%} → {wins(new) / len(new):.1%}), p {found['cluster_p']:.4f}, 판 하나를 뺄 때 가장 큰 p {found['loo_p']:.4f}({found['loo_stage']}), {found['verdict']}")
    for player in sorted({key[2] for key in old}):
        part = compare(old, new, player)
        lines.append(f"  상대 {player}: {wins(old, player)} → {wins(new, player)} / {part['pairs']}, p {part['cluster_p']:.4f}")
    planner, rule = load(["20261202T000516Z_ms_i025vb_g*"])[0], load([SETS[0][2]])[0]
    found = compare(planner, rule)
    lines.append(f"\n[턴 계획 AI → 새 룰] 씨앗 0~7: {wins(planner)} → {wins(rule)} / {found['pairs']}, 나아진 판 {found['better']} · 나빠진 판 {found['worse']}, p {found['cluster_p']:.4f}, {found['verdict']}")
    lines.append("\n[한 무리씩]")
    for title, pattern in ONE:
        rows, enemy = load([pattern])
        lines.append(f"{title}({enemy}): {wins(rows)} / {len(rows)}")
    (HERE / "recount.txt").write_bytes(("\n".join(lines) + "\n").encode("utf-8"))
    print("\n".join(lines))


if __name__ == "__main__":
    main()
