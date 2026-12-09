"""RB-g 결정 기록 페이지의 자료. 설계 docs/2026-12-10-decision-page-and-wrapup-design.md.

저장된 기록만 읽는다(새 측정 없음, LLM 실행 없음). 시뮬레이터는 판 기록을 다시 돌리는 데만 쓴다.
판: P22·P25·P30·P34 × 상대 plan8:c1 × 씨앗 25(RB-e의 눈 점검 페이지가 재기 전에 정해 둔 네 스테이지) × LLM 무모·신중, 판 전체.
결정마다: 그 유닛이 결정하기 직전의 판, 범위 안 후보 묶음(룰의 점수와 항 분해, LLM이 두 순서에서 매긴 점수), 룰의 선택, 둔 수.
기록끼리 맞지 않으면 멈춘다: 다시 돌린 판 기록, 결정과 행동의 순서, 고르기 기록, 요청 기록.
느린 층: 가름 실험 두 번의 상황판과 두 순서의 답.

사용(LLMTest에서): python <이 파일> <LLM 무모의 접두> <LLM 신중의 접두> <느린 층 v2 폴더> <느린 층 v1 폴더> <출력>
출력은 JSON 배열 하나이고 기록 하나가 한 줄이다(meta, battle × 8, slow × 2).
"""
from collections import Counter
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))

from sim import look  # noqa: E402
from sim.main_focus import initial_state, same_log  # noqa: E402
from sim.playstyle import replay_steps  # noqa: E402
from sim.rules import Attack, Move  # noqa: E402
from sim.targeting import Side  # noqa: E402

STAGES = ("P22", "P25", "P30", "P34")
PLAYER, SEED = "plan8:c1", 25
TERMS = ("gain", "will", "next", "loss", "together", "advance", "place")
DOCTRINE = {"aggressive": "a", "balanced": "b", "defensive": "d"}


class Mismatch(SystemExit):
    pass


def stop(text: str):
    raise Mismatch("[맞지 않음] " + text)


def rows(folder: Path, name: str, stage: str) -> list[dict]:
    """그 판의 줄만, 적힌 순서대로."""
    out = []
    with (folder / name).open(encoding="utf-8") as handle:
        for line in handle:
            row = json.loads(line)
            if row["stage"] == stage and row["player"] == PLAYER and row["seed"] == SEED:
                out.append(row)
    return out


def board(state) -> dict:
    return {"u": [[u.uid, "P" if u.side is Side.PLAYER else "E", u.defn.category.name, u.cell[0], u.cell[1], u.hp, u.max_hp]
                  for u in state.living()],
            "hq": [list(cell) for s in state.structures.values() if s.alive for cell in s.cells],
            "cl": [list(cell) for cell in sorted(state.cliffs)]}


def aim_json(aim):
    return list(aim) if isinstance(aim, tuple) else aim


def action_name(move: bool, attack: bool) -> str:
    return ("move_attack" if attack else "move") if move else ("attack" if attack else "wait")


def action_text(group: dict) -> str:
    """요청 기록의 후보 이름(sim/tac_llm.py의 _action_text와 같은 글)."""
    text = f"{group['action']} {group['cell']}"
    if group["action"] in ("attack", "move_attack"):
        text += f" -> {group['aim']}"
    return text + (f" (+{group['n'] - 1})" if group["n"] > 1 else "")


def with_terms(group: dict, top: list[dict], counts: Counter) -> dict:
    """고르기 기록의 묶음 한 줄에 결정 기록의 항 분해와 맞히는 대상을 붙인다(상위 여섯에 있을 때만)."""
    move, attack = group["action"] in ("move", "move_attack"), group["action"] in ("attack", "move_attack")
    found = next((o for o in top if o["cell"] == group["cell"] and o["aim"] == group["aim"]
                  and o["move"] == move and o["attack"] == attack), None)
    counts["groups"] += 1
    counts["groupsWithTerms"] += found is not None
    out = {"cell": group["cell"], "aim": group["aim"], "action": group["action"], "n": group["n"], "total": group["total"],
           "hitN": group["hits"], "steps": group["steps"], "att": group["attackers"], "lost": group["lost"],
           "die": group["canDie"], "shared": group["shared"], "next": group["strikeNext"],
           "terms": None, "hits": None, "fwd": None, "rev": None}
    if found is not None:
        if found["total"] != group["total"]:
            stop(f"묶음의 합 {group['total']}과 결정 기록의 합 {found['total']}이 다릅니다")
        out["terms"] = [found["terms"][key] for key in TERMS]
        out["hits"] = found["facts"]["hits"]
    return out


def from_summary(option: dict, max_hp: int) -> dict:
    """고르는 자리에 오지 않은 결정(이기는 수, 이어 두는 수)의 한 줄: 결정 기록의 둔 후보."""
    facts = option["facts"]
    return {"cell": option["cell"], "aim": option["aim"], "action": action_name(option["move"], option["attack"]), "n": 1,
            "total": option["total"], "hitN": len(facts["hits"]), "steps": None, "att": facts["reach"],
            "lost": facts["lost"] * max_hp // 1000, "die": facts["lethal"], "shared": facts["shared"],
            "next": facts["strikeNext"], "terms": [option["terms"][key] for key in TERMS], "hits": facts["hits"],
            "fwd": None, "rev": None}


def battle(tag: str, label: str, pattern: str, short: str, counts: Counter) -> dict:
    stage = "Combat_LD_" + short
    path = look.find_battle(look.RESULTS, pattern, stage, PLAYER, SEED)
    folder = path.parent.parent
    data = json.loads(path.read_text(encoding="utf-8"))
    record, actions = data["record"], data["actions"]
    turns, all_steps, final = replay_steps(initial_state(record), actions[:-1])
    if not same_log(final, actions[-1]["log"]):
        stop(f"다시 돌린 기록이 저장 기록과 다릅니다: {path}")
    decisions = rows(folder, "tac_decisions.jsonl", stage)
    picks = iter(rows(folder, "tac_pick.jsonl", stage))
    requests = iter(rows(folder, "tac_llm_requests.jsonl", stage))
    by_round: dict[int, list[dict]] = {}
    for row in decisions:
        by_round.setdefault(row["round"], []).append(row)
    if sorted(by_round) != sorted(turn.round for turn in turns if turn.round in by_round) or len(by_round) > len(turns):
        stop(f"{short} {tag}: 결정 기록의 라운드와 적 턴이 맞지 않습니다")

    boards, board_index, out_turns, out = [], {}, [], []
    kinds = Counter()
    for turn, steps in zip(turns, all_steps):
        place, made = 0, []
        for row in by_round.get(turn.round, []):
            chosen = row["chosen"]
            played = None
            if chosen["move"] or chosen["attack"]:                    # 이 결정이 행동 하나를 낸다
                if place >= len(steps):
                    stop(f"{short} {tag} {turn.round}라운드: 결정에 맞는 행동이 없습니다(유닛 {row['uid']})")
                state, action = steps[place]
                place += 1
                if action.uid != row["uid"]:
                    stop(f"{short} {tag} {turn.round}라운드: 결정의 유닛 {row['uid']}과 행동의 유닛 {action.uid}이 다릅니다")
                if chosen["move"]:
                    if not isinstance(action, Move) or list(action.path[-1]) != chosen["cell"]:
                        stop(f"{short} {tag} {turn.round}라운드 유닛 {row['uid']}: 둔 칸이 결정과 다릅니다")
                    played = {"path": [list(cell) for cell in action.path]}
                else:
                    if not isinstance(action, Attack) or aim_json(action.aim) != chosen["aim"]:
                        stop(f"{short} {tag} {turn.round}라운드 유닛 {row['uid']}: 둔 공격이 결정과 다릅니다")
            else:                                                     # 가만히 있기로 했다: 다음 행동 직전의 판이 그때의 판이다
                state = steps[place][0] if place < len(steps) else turn.end
            unit = state.units[row["uid"]]
            if (unit.use.name == "MOVED") != row["moved"] or state.round != row["round"]:
                stop(f"{short} {tag} {turn.round}라운드 유닛 {row['uid']}: 다시 세운 판의 유닛 상태가 결정 기록과 다릅니다")
            key = json.dumps(board(state), separators=(",", ":"))
            if key not in board_index:
                board_index[key] = len(boards)
                boards.append(json.loads(key))

            item = {"round": row["round"], "uid": row["uid"], "unit": row["unit"], "cat": unit.defn.category.name,
                    "at": list(unit.cell), "moved": row["moved"], "options": row["options"], "b": board_index[key],
                    "played": played, "fwdPick": None, "revPick": None}
            if row["how"] == "continued" or row["win"]:
                item.update(kind="skip", why="win" if row["win"] else "continued",
                            groups=[from_summary(chosen, unit.max_hp)], rule=0, picked=0)
                if row["how"] != "continued" and row["chosen"] != row["rule"]:
                    stop(f"{short} {tag}: 이기는 수의 결정에서 둔 수가 룰의 선택과 다릅니다")
            else:
                pick = next(picks, None)
                if pick is None or (pick["round"], pick["uid"], pick["moved"]) != (row["round"], row["uid"], row["moved"]):
                    stop(f"{short} {tag} {turn.round}라운드 유닛 {row['uid']}: 고르기 기록의 줄이 결정 기록과 맞지 않습니다")
                groups = [with_terms(group, row["top"], counts) for group in pick["groups"]]
                took = pick["groups"][pick["picked"]]
                if took["cell"] != chosen["cell"] or took["aim"] != chosen["aim"]:
                    stop(f"{short} {tag} {turn.round}라운드 유닛 {row['uid']}: 고른 묶음과 둔 수가 다릅니다")
                names = [action_text(group) for group in pick["groups"]]
                if len(set(names)) != len(names):
                    stop(f"{short} {tag} {turn.round}라운드 유닛 {row['uid']}: 후보 이름이 겹칩니다")
                how = pick["how"]
                if how in ("adopted", "disagree"):
                    chose = {}
                    for order in ("fwd", "rev"):
                        req = next(requests, None)
                        if req is None or (req["round"], req["uid"], req["order"]) != (row["round"], row["uid"], order):
                            stop(f"{short} {tag} {turn.round}라운드 유닛 {row['uid']}: 요청 기록({order})이 맞지 않습니다")
                        if req["error"] or sorted(req["aliases"].values()) != sorted(names):
                            stop(f"{short} {tag} {turn.round}라운드 유닛 {row['uid']}: 요청의 후보가 고르기 기록과 다릅니다")
                        for place_, (alias, text) in enumerate(req["aliases"].items()):
                            groups[names.index(text)][order] = req["scores"][place_]
                        chose[order] = names.index(req["aliases"][req["choice"]])
                        if names.index(req["aliases"][req["ruleAlias"]]) != pick["rule"]:
                            stop(f"{short} {tag} {turn.round}라운드 유닛 {row['uid']}: 요청의 룰 후보가 고르기 기록과 다릅니다")
                    same = chose["fwd"] == chose["rev"]
                    if same != (how == "adopted") or (same and chose["fwd"] != pick["picked"]) or (not same and pick["picked"] != pick["rule"]):
                        stop(f"{short} {tag} {turn.round}라운드 유닛 {row['uid']}: 두 순서의 답이 고르기 기록의 갈래와 다릅니다")
                    item.update(fwdPick=chose["fwd"], revPick=chose["rev"])
                    kind = "split" if not same else ("same" if pick["picked"] == pick["rule"] else "differ")
                elif how == "single":
                    kind = "single"
                else:
                    stop(f"{short} {tag}: 모르는 갈래 {how}")
                item.update(kind=kind, why="", groups=groups, rule=pick["rule"], picked=pick["picked"],
                            cut=pick["cut"], listed=pick["listed"])
            kinds[item["kind"]] += 1
            made.append(len(out))
            out.append(item)
        if place != len(steps):
            stop(f"{short} {tag} {turn.round}라운드: 결정에 맞지 않는 적 행동이 {len(steps) - place}개 남았습니다")
        if made:
            out_turns.append({"round": turn.round, "d": made})
    if next(picks, None) is not None or next(requests, None) is not None:
        stop(f"{short} {tag}: 쓰이지 않은 고르기 기록이나 요청 기록이 남았습니다")
    if len(out) != len(decisions):
        stop(f"{short} {tag}: 결정 {len(decisions)}개 가운데 {len(out)}개만 맞췄습니다")
    definition = turns[0].start.board.stage
    counts.update({"decisions": len(out), **{"kind_" + key: value for key, value in kinds.items()}})
    return {"kind": "battle", "id": f"{tag}-{short.lower()}", "persona": tag, "label": label, "stage": short,
            "player": PLAYER, "seed": SEED, "enemy": record["enemy"].replace("enemy-", ""), "outcome": record["outcome"],
            "rounds": record["rounds"], "w": definition.width, "h": definition.height,
            "terrain": [[p.cell[0], p.cell[1], p.terrain.kind.name] for p in definition.terrain],
            "counts": dict(kinds), "turns": out_turns, "decisions": out, "boards": boards}


def slow(folder: Path, tag: str) -> dict:
    lists = [json.loads(line) for line in (folder / "lists.jsonl").read_text(encoding="utf-8").splitlines()]
    picks = {row["list"]: row for row in (json.loads(line) for line in (folder / "picks.jsonl").read_text(encoding="utf-8").splitlines())}
    run = json.loads((folder / "run.json").read_text(encoding="utf-8"))
    made = []
    for row in sorted(lists, key=lambda r: (r["stage"], r["player"], r["round"], r["list"])):
        pick, view = picks[row["list"]], row["situation"]
        orders = {o["order"]: o for o in pick["orders"]}
        if set(orders) != {"fwd", "rev"} or any(o["error"] for o in orders.values()):
            stop(f"느린 층 {tag} 상황판 {row['list']}: 두 순서의 답이 온전하지 않습니다")
        own, player = view["own"], view["player"]
        made.append([row["stage"].replace("Combat_LD_", ""), row["player"], row["round"],
                     own["units"], own["hp"], own["maxHp"], player["units"], player["hp"], player["maxHp"],
                     view["thisTurn"]["canAttack"], view["thisTurn"]["canAttackMain"], view["thisTurn"]["canKill"],
                     view["nextPlayerTurn"]["reachable"], view["nextPlayerTurn"]["canDie"], view["distance"],
                     DOCTRINE[orders["fwd"]["doctrine"]], DOCTRINE[orders["rev"]["doctrine"]],
                     DOCTRINE[row["rules"]["3"]], DOCTRINE[row["table"]],
                     orders["fwd"]["scores"], orders["rev"]["scores"][::-1]])      # 점수는 무모 · 기준 · 신중 순서로 맞춘다
    return {"kind": "slow", "id": tag, "prompt": run["prompt"], "seed": run["seed"], "n": len(made), "rows": made}


def main():
    reckless, cautious, slow_v2, slow_v1, out = sys.argv[1], sys.argv[2], Path(sys.argv[3]), Path(sys.argv[4]), Path(sys.argv[5])
    sys.stdout.reconfigure(encoding="utf-8")
    counts = Counter()
    battles = []
    for tag, label, prefix in (("reckless", "LLM 무모", reckless), ("cautious", "LLM 신중", cautious)):
        for short in STAGES:
            one = battle(tag, label, prefix + "_g*", short, counts)
            battles.append(one)
            print(label, short, one["outcome"], f"{one['rounds']}라운드", "결정", len(one["decisions"]), one["counts"], "판 그림", len(one["boards"]))
    slows = [slow(slow_v2, "v2"), slow(slow_v1, "v1")]
    for one in slows:
        table = Counter((row[15], row[16]) for row in one["rows"])
        print("느린 층", one["id"], one["prompt"], "상황판", one["n"], "정해진 순서", dict(Counter(r[15] for r in one["rows"])),
              "뒤집은 순서", dict(Counter(r[16] for r in one["rows"])), "두 순서가 같은 것", sum(v for (a, b), v in table.items() if a == b))
    meta = {"kind": "meta", "terms": list(TERMS), "stages": list(STAGES), "player": PLAYER, "seed": SEED,
            "counts": dict(counts), "sources": {"reckless": reckless, "cautious": cautious,
                                                "slowV2": slow_v2.as_posix(), "slowV1": slow_v1.as_posix()}}
    lines = [json.dumps(record, ensure_ascii=False, separators=(",", ":")) for record in [meta, *battles, *slows]]
    out.write_bytes(("[\n" + ",\n".join(lines) + "\n]\n").encode("utf-8"))
    print("합", dict(counts))
    print("바이트", out.stat().st_size)


if __name__ == "__main__":
    main()
