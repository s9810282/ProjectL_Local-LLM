#!/bin/bash
# PR-c: 검증용 씨앗의 판을 모으고(상대 셋, run_battle과 견주는 확인 포함) 네 조합으로 한 번 묻는다. 한 번에 하나씩 돈다.
# 사용(LLMTest에서): bash results/playstyle/20261210_pred/pred_c_run.sh <씨앗> [<씨앗> ...]
# 어느 단계든 오류로 끝나면 거기서 멈춘다. 이미 있는 출력은 덮어쓰지 않는다.
D=results/playstyle/20261210_pred
for seed in "$@"; do
  echo "[$(date +%H:%M:%S)] 판 모으기 시작 씨앗 $seed"
  python results/playstyle/20261203_il/il_bound.py "$D/cpu_c_collect_seed$seed.tsv" \
    python "$D/pred_collect.py" "$seed" rush,plan8:c1,plan8:r0:c1 "$D/boards_seed$seed.jsonl" --verify \
    > "$D/c_collect_seed$seed.txt" 2> "$D/c_collect_seed$seed.err"
  code=$?
  echo "[$(date +%H:%M:%S)] 판 모으기 끝 씨앗 $seed 종료 코드 $code"
  head -2 "$D/c_collect_seed$seed.txt"
  tail -2 "$D/c_collect_seed$seed.txt"
  if [ $code -ne 0 ]; then
    echo "멈춤: 씨앗 $seed 의 판 모으기가 오류로 끝났습니다"
    exit $code
  fi
done
for seed in "$@"; do
  bash "$D/pred_b_run.sh" "$D/boards_seed$seed.jsonl" "seed$seed" v1 4b_a 4b_b 9b_a 9b_b
  code=$?
  if [ $code -ne 0 ]; then
    echo "멈춤: 씨앗 $seed 의 묻기가 오류로 끝났습니다"
    exit $code
  fi
done
echo "[$(date +%H:%M:%S)] PR-c 실행 끝"
