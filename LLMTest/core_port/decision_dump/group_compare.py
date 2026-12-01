"""두 내보내기(기준 → 새)를 기믹 묶음별로 짝 비교한다(기믹 경고 읽기 계획 Tc.3).

메인이 쓰러진 라운드의 짝 비교(부호 검정), 턴 도중 다시 세운 계획 수, 공격 없는 각본(Hold·Advance)에서 잃은 적을
전체·낙석 판·토네이도 판·하붑 판·하붑 아닌 판으로 나눠 낸다. 기믹이 둘인 판(P30·P31·P34)은 두 묶음에 다 든다.
(2026-12-01 GF-c 기록의 groups_vs_gfb.txt는 하붑 묶음을 더하기 전 판이라 "그 밖(P20·P21·P22·P27·P28·P33)" 묶음이 있다.)

사용(LLMTest에서):
    python core_port/decision_dump/group_compare.py <기준 폴더> <새 폴더>
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))
import core_compare as cc  # noqa: E402

GROUPS = {
    "낙석 판(P25·P26·P30·P32·P34)": {"P25", "P26", "P30", "P32", "P34"},
    "토네이도 판(P23·P24·P29·P30·P31)": {"P23", "P24", "P29", "P30", "P31"},
    "하붑 판(P27·P28·P31·P33·P34)": {"P27", "P28", "P31", "P33", "P34"},
    "하붑 아닌 판": {"P20", "P21", "P22", "P23", "P24", "P25", "P26", "P29", "P30", "P32"},
}
base, new = (Path(a) for a in sys.argv[1:3])
tb, tn = cc.run_table(base), cc.run_table(new)
hb, hn = cc.hazard_table(base), cc.hazard_table(new)
k2s = {key: name.replace("Combat_LD_", "") for name, key in cc.stage_keys().items()}
keys = sorted(set(tb) & set(tn))
print(f"{base.name} → {new.name}")
for label, stages in [("전체", None)] + list(GROUPS.items()):
    ks = [k for k in keys if stages is None or k2s[k[0]] in stages]
    faster = sum(tn[k]["kill_round"] < tb[k]["kill_round"] for k in ks)
    slower = sum(tn[k]["kill_round"] > tb[k]["kill_round"] for k in ks)
    rb = sum(tb[k]["replans"] for k in ks)
    rn = sum(tn[k]["replans"] for k in ks)
    lost_b = sum(len(hb[k]["deaths"]) for k in hb if stages is None or k2s[k[0]] in stages)
    lost_n = sum(len(hn[k]["deaths"]) for k in hn if stages is None or k2s[k[0]] in stages)
    hp_b = sum(hb[k]["hp"] for k in hb if stages is None or k2s[k[0]] in stages)
    hp_n = sum(hn[k]["hp"] for k in hn if stages is None or k2s[k[0]] in stages)
    avg_b = sum(tb[k]["kill_round"] for k in ks) / max(1, len(ks))
    avg_n = sum(tn[k]["kill_round"] for k in ks) / max(1, len(ks))
    print(f"- {label}: 판 {len(ks)}, 더 빠름 {faster} 대 더 늦음 {slower}(p {cc.sign_p(faster, slower):.3f}), "
          f"평균 라운드 {avg_b:.2f} → {avg_n:.2f}, 턴 도중 다시 세운 계획 {rb} → {rn}, "
          f"공격 없는 판에서 잃은 적 {lost_b} → {lost_n}기·체력 {hp_b} → {hp_n}")
diff = [(k2s[k[0]], k[1], tb[k]["kill_round"], tn[k]["kill_round"]) for k in keys if tb[k]["kill_round"] != tn[k]["kill_round"]]
print("달라진 판:", diff)
