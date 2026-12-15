"""PB-a 눈 점검 페이지(G0)를 만든다: 손 각본마다 두 판, 적 턴마다 판 그림과 지금 두는 명령. 값과 판정은 싣지 않는다.

판 고르는 법은 그림을 보기 전에 정했다(설계 문서 §10.2): 상대 plan8:c1, 씨앗 143, 스테이지를 번호 순서로 보아 각본이 끝까지 간
첫 두 판. 둘이 안 되면 시작된 판으로 채운다. 판은 저장된 기록을 다시 돌려 얻고, 명령은 tac_play.jsonl에서 읽는다.
어느 쪽이든 서로 맞지 않으면 멈춘다.

사용(LLMTest에서): python results/playstyle/20261215_pba/page_build.py <도장_접두>
  이 폴더에 pba_data.json과 index.html(자료를 안에 넣은 것), publish/(게시용 두 파일)을 쓴다.
"""
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))

from sim.analysis import distance_field  # noqa: E402
from sim.main_focus import initial_state, same_log  # noqa: E402
from sim.playstyle import replay_steps  # noqa: E402
from sim.tac_ai import class_reach  # noqa: E402
from sim.tac_play import RING, load_book, order_text, PLAYBOOKS  # noqa: E402
from sim.targeting import Side  # noqa: E402

HERE = Path(__file__).resolve().parent
SIM = Path("results/sim")
PLAYER, SEED = "plan8:c1", 143
BOOKS = ("lure_assault", "regroup_assault", "withdraw_regroup", "guard_base", "guard_or_lure")


def unit_row(unit) -> list:
    return [unit.uid, "P" if unit.side is Side.PLAYER else "E", unit.defn.category.name, unit.cell[0], unit.cell[1], unit.hp, unit.max_hp]


def enemy_actions(start, segment) -> list:
    """적 유닛의 이동과 공격. 맞은 유닛의 자리는 그때의 자리다."""
    at, out = {uid: unit.cell for uid, unit in start.units.items()}, []
    for entry in segment:
        uid, unit = entry.get("uid"), start.units.get(entry.get("uid"))
        if entry["type"] == "move" and entry.get("path") and uid in at:
            at[uid] = tuple(entry["path"][-1])
        if unit is None or unit.side is not Side.ENEMY:
            continue
        if entry["type"] == "move" and entry.get("path"):
            out.append({"t": "move", "id": uid, "path": [list(cell) for cell in entry["path"]]})
        elif entry["type"] in ("attack", "self_destruct"):
            hits = [[at[hit["target"]][0], at[hit["target"]][1], bool(hit.get("killed"))] for hit in entry.get("hits", [])
                    if hit.get("kind", "unit") == "unit" and hit["target"] in at]
            out.append({"t": "attack", "id": uid, "x": at[uid][0], "y": at[uid][1], "hits": hits})
    return out


def battle(folder: Path, path: Path) -> dict:
    data = json.loads(path.read_text(encoding="utf-8"))
    record = data["record"]
    turns, _, final = replay_steps(initial_state(record), data["actions"][:-1])
    if not same_log(final, data["actions"][-1]["log"]):
        raise SystemExit(f"[맞지 않음] 다시 돌린 기록이 저장 기록과 다릅니다: {path}")
    rows = [json.loads(line) for line in (folder / "tac_play.jsonl").read_text(encoding="utf-8").splitlines()]
    rows = {row["round"]: row for row in rows if (row["stage"], row["player"], row["seed"]) == (record["stage"], PLAYER, SEED)}
    if sorted(rows) != [turn.round for turn in turns]:
        raise SystemExit(f"[맞지 않음] 각본 기록의 라운드와 적 턴이 다릅니다: {path}")
    # 라운드 → 그 명령이 그 턴을 끝으로 끝난 까닭
    ended = {}
    for run in record["planner"]["enemy"]["play"]["runs"]:
        for step in run["steps"]:
            if step["turns"]:
                ended[step["from"] + step["turns"] - 1] = step["end"]
    out, seen = [], 0
    for turn in turns:
        row = rows[turn.round]
        entries = turn.start.log[seen:]
        came = [[list(cell) for cell in entry["path"]] for entry in entries if entry["type"] == "move" and entry.get("path")
                and turn.start.units[entry["uid"]].side is Side.PLAYER]
        seen = len((turn.handed or turn.end).log)
        reaches = class_reach(turn.end, Side.PLAYER)
        before = class_reach(turn.start, Side.PLAYER)
        count = lambda state, found: sum(any(u.cell in r.cells for r in found) for u in state.living(Side.ENEMY))
        base = [cell for s in turn.end.structures.values() if s.alive for cell in s.cells]
        word = (row["order"] or "").split(" ")[0]
        home = distance_field(turn.end, base) if word == "guard" else {}
        out.append({
            "round": turn.round, "play": row["play"], "order": row["order"], "held": row["held"], "started": row["started"], "bait": row["bait"],
            "end": ended.get(turn.round), "facts": {key: row["facts"][key] for key in (
                "unitsThatCanAct", "canAttack", "frontToRear", "inPlayersReach", "playersThatCanReachHeadquarters")},
            "in": [count(turn.start, before), count(turn.end, reaches)], "over": turn.handed is None,
            "units": [unit_row(u) for u in turn.end.living()], "acts": enemy_actions(turn.start, turn.segment), "came": came,
            "reach": sorted({y * 100 + x for r in reaches for x, y in r.cells}),
            "ring": sorted(y * 100 + x for (x, y), steps in home.items() if 0 < steps <= RING),
            "hq": [list(cell) for cell in base], "cliffs": [list(cell) for cell in sorted(turn.end.cliffs)]})
    stage = turns[0].start.board.stage
    return {"stage": record["stage"].replace("Combat_LD_", ""), "outcome": record["outcome"], "rounds": record["rounds"],
            "w": stage.width, "h": stage.height, "terrain": [[p.cell[0], p.cell[1], p.terrain.kind.name] for p in stage.terrain],
            "turns": out}


def main() -> None:
    sys.stdout.reconfigure(encoding="utf-8")
    prefix, records = sys.argv[1], []
    for name in BOOKS:
        book = load_book(PLAYBOOKS / f"{name}.json")
        found = []
        for folder in sorted(SIM.glob(f"{prefix}_{name}_g*")):
            for path in (folder / "battles").glob(f"*__{PLAYER.replace(':', '-')}__{SEED}.json"):
                play = json.loads(path.read_text(encoding="utf-8"))["record"]["planner"]["enemy"]["play"]
                if play["started"]:
                    found.append((play["done"] == 0, path.name, folder, path))
        picked = sorted(found, key=lambda item: item[:2])[:2]
        battles = [battle(folder, path) for _, _, folder, path in sorted(picked, key=lambda item: item[1])]
        records.append({"book": name, "aim": book["aim"],
                        "plays": [{"when": play["when"], "plan": [order_text(step) for step in play["plan"]]} for play in book["plays"]],
                        "battles": battles})
        print(name, [(b["stage"], b["outcome"], b["rounds"], " ".join((t["order"] or "-").replace(" ", "") for t in b["turns"])) for b in battles])
    text = "[\n" + ",\n".join(json.dumps(record, ensure_ascii=False, separators=(",", ":")) for record in records) + "\n]\n"
    assert "</" not in text and "<!--" not in text
    template = (HERE / "page_template.html").read_bytes().decode("utf-8")
    assert template.count("__DATA__") == 1 and "\r" not in template
    publish = HERE / "publish"
    publish.mkdir(exist_ok=True)
    (HERE / "pba_data.json").write_bytes(text.encode("utf-8"))
    (HERE / "index.html").write_bytes(template.replace("__DATA__", text).encode("utf-8"))
    (publish / "index.html").write_bytes(template.replace("__DATA__", "").encode("utf-8"))
    (publish / "pba_data.json").write_bytes(text.encode("utf-8"))
    print("바이트", {str(p.relative_to(HERE)): p.stat().st_size for p in (HERE / "index.html", publish / "index.html", publish / "pba_data.json")})


if __name__ == "__main__":
    main()
