#!/bin/bash
# PR-b의 묻기: 조정용 씨앗의 판을 모델 × 화면 조합마다 차례로 묻는다(한 번에 하나, 코어 10개 · 낮은 우선순위 · CPU 10초 기록).
# 사용(LLMTest에서): bash results/playstyle/20261210_pred/pred_b_run.sh <판 파일> <씨앗 이름표> <지시문 판(v1|v2)> <조합...>
#   조합 = 4b_a 4b_b 9b_a 9b_b. 출력 이름에 지시문 판이 v1이 아니면 붙는다.
# 한 조합이 오류로 끝나면 거기서 멈춘다. 이미 있는 출력은 덮어쓰지 않는다(pred_ask.py가 멈춘다).
D=results/playstyle/20261210_pred
BOARDS=$1
TAG=$2
VERSION=$3
shift 3
SUFFIX=""
if [ "$VERSION" != "v1" ]; then SUFFIX="_$VERSION"; fi
GPU="$D/gpu_ask_${TAG}${SUFFIX}_$(date +%H%M%S).csv"
nvidia-smi --query-gpu=timestamp,temperature.gpu,power.draw,utilization.gpu,memory.used --format=csv -l 10 > "$GPU" &
GPU_PID=$!
code=0
for combo in "$@"; do
  model=${combo%_*}
  view=${combo#*_}
  if [ "$model" = "4b" ]; then config=config/llm_runner.json; else config=config/llm_runner.9b.json; fi
  name="${model}_${view}_${TAG}${SUFFIX}"
  echo "[$(date +%H:%M:%S)] 시작 $name"
  python results/playstyle/20261203_il/il_bound.py "$D/cpu_ask_$name.tsv" \
    python "$D/pred_ask.py" "$BOARDS" "$view" "$config" "prompts/battle.predict.$VERSION.$view.txt" "$D/answers_$name.jsonl" \
    > "$D/ask_$name.txt" 2> "$D/ask_$name.err"
  code=$?
  echo "[$(date +%H:%M:%S)] 끝 $name 종료 코드 $code"
  tail -2 "$D/ask_$name.txt"
  if [ $code -ne 0 ]; then
    echo "멈춤: $name 이 오류로 끝났습니다"
    break
  fi
done
kill $GPU_PID 2>/dev/null
echo "[$(date +%H:%M:%S)] 묶음 끝 종료 코드 $code"
exit $code
