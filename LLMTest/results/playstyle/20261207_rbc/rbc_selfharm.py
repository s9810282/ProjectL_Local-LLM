"""D5(제 편 피해·추락) 진단: 저장된 판 기록에서 적 턴 중 적 유닛의 추락과 제 편을 맞힌 공격을 찾아, 어떻게 일어났는지 본다.

사용(LLMTest에서): python results/playstyle/20261207_rbc/rbc_selfharm.py <접두> [...]
  접두 = results/sim 아래 폴더 이름의 앞부분(접두_g* 폴더를 모두 읽는다).
추락은 바로 앞 사건으로 가른다: 제 이동의 끝 칸 / 제 이동의 도중 칸 / 다른 사건(무너짐·밀려남 등) 뒤.
"""
from collections import Counter
import json
from pathlib import Path
import sys

sys.stdout.reconfigure(encoding="utf-8")


def main():
    for prefix in sys.argv[1:]:
        kinds, lines, battles, turns = Counter(), [], 0, 0
        for folder in sorted(Path("results/sim").glob(prefix + "_g*")):
            if not folder.is_dir():
                continue
            for path in sorted((folder / "battles").glob("*.json")):
                battles += 1
                log = json.loads(path.read_text(encoding="utf-8"))["actions"][-1]["log"]
                side_of, side, rnd, harmed = {}, None, 0, False
                for index, entry in enumerate(log):
                    if entry["type"] == "turn_begin":
                        if side == "enemy":
                            turns += 1
                        side, rnd = entry["side"], entry["round"]
                        continue
                    if entry["type"] in ("move", "attack") and "uid" in entry:
                        side_of.setdefault(entry["uid"], side)
                    if entry["type"] == "reinforce":
                        side_of[entry["uid"]] = "enemy"
                    if side != "enemy":
                        continue
                    if entry["type"] == "fall" and side_of.get(entry["uid"], "enemy" if "Undead" in entry["unit"] or "Demon" in entry["unit"] or "Gravekeeper" in entry["unit"] else "player") == "enemy":
                        before = log[index - 1]
                        cell = tuple(entry["cell"])
                        if before["type"] == "move" and before["uid"] == entry["uid"]:
                            path_cells = [tuple(c) for c in before["path"]]
                            how = "제 이동의 끝 칸" if path_cells[-1] == cell else "제 이동의 도중 칸"
                        elif before["type"] == "collapse":
                            mover = next((e for e in reversed(log[:index - 1]) if e["type"] in ("move", "attack", "knockback", "pull")), None)
                            own = mover is not None and mover["type"] == "move" and mover["uid"] == entry["uid"]
                            if own:
                                path_cells = [tuple(c) for c in mover["path"]]
                                how = "제 이동 뒤 무너짐: " + ("끝 칸" if path_cells[-1] == cell else "도중 칸")
                            else:
                                how = f"무너짐 뒤(앞 사건 {mover['type'] if mover else '없음'}"
                                how += f", {mover.get('unit')})" if mover else ")"
                        else:
                            how = f"{before['type']} 뒤({before.get('unit')})"
                        kinds["추락: " + how] += 1
                        lines.append(f"  {path.stem} {rnd}라운드 추락 {entry['unit']} 칸 {cell} — {how}")
                    if entry["type"] == "attack" and side_of.get(entry["uid"]) != "player":
                        for hit in entry.get("hits", []):
                            if hit.get("kind", "unit") != "unit" or hit.get("damage", 0) <= 0:
                                continue
                            name = hit["name"]
                            if any(word in name for word in ("Undead", "Demon", "Gravekeeper")):
                                kinds["제 편 맞힘"] += 1
                                others = [h["name"] + ("(쓰러짐)" if h.get("killed") else "") for h in entry["hits"] if h is not hit]
                                lines.append(f"  {path.stem} {rnd}라운드 {entry['unit']}가 {name}를 맞힘(피해 {hit['damage']}), 함께 맞은 것 {others}")
        print(f"# {prefix}: {battles}판")
        for kind, count in kinds.most_common():
            print(f"- {kind}: {count}")
        print("\n".join(lines))
        print()


if __name__ == "__main__":
    main()
