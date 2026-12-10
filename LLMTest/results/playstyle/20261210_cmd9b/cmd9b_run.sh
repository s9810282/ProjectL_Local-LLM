#!/bin/bash
# 느린 층의 가름 실험을 9B로 다시 묻는다: 지시문 v1 x 씨앗 132의 상황판, 지시문 v2 x 씨앗 133의 상황판(4B 때와 같은 짝).
# 한 번에 하나씩 돈다(코어 10개 · 낮은 우선순위 · CPU 10초 기록). 한 번이 오류로 끝나면 거기서 멈춘다. 이미 있는 출력은 덮어쓰지 않는다.
# 사용(LLMTest에서): bash results/playstyle/20261210_cmd9b/cmd9b_run.sh <GPU 기록을 임시로 받을 파일>
#   GPU 기록은 nvidia-smi가 CRLF로 쓰므로 임시 파일에 받았다가 끝에 LF로 바꿔 이 폴더에 둔다.
D=results/playstyle/20261210_cmd9b
OLD=results/playstyle/20261209_rbm
GPU_RAW=$1
if [ -z "$GPU_RAW" ]; then echo "GPU 기록을 임시로 받을 파일을 주세요"; exit 2; fi
if [ -e "$D/gpu_gate.csv" ]; then echo "이미 돌린 폴더입니다(덮어쓰지 않는다): $D/gpu_gate.csv"; exit 2; fi
export LLM_RUNNER_CONFIG=config/llm_runner.9b.json
nvidia-smi --query-gpu=timestamp,temperature.gpu,power.draw,utilization.gpu,memory.used --format=csv -l 10 > "$GPU_RAW" &
GPU_PID=$!
code=0
for trio in "gate_seed132 battle.cmd.v1.txt gate_seed132_v1_9b" "gate_seed133_v2 battle.cmd.v2.txt gate_seed133_v2_9b"; do
  set -- $trio
  source=$1; prompt=$2; name=$3
  echo "[$(date +%H:%M:%S)] 시작 $name"
  python results/playstyle/20261203_il/il_bound.py "$D/cpu_$name.tsv" \
    python "$D/cmd9b_gate.py" ask "$OLD/$source" "$prompt" "$D/$name" 2> "$D/run_$name.err" | tr -d '\r' > "$D/run_$name.txt"
  code=${PIPESTATUS[0]}
  echo "[$(date +%H:%M:%S)] 끝 $name 종료 코드 $code"
  tail -4 "$D/run_$name.txt"
  if [ $code -ne 0 ]; then
    echo "멈춤: $name 이 오류로 끝났습니다"
    break
  fi
  python "$OLD/rbm_gate.py" report "$D/$name" 2> "$D/report_$name.err" | tr -d '\r' > "$D/report_$name.txt"
  echo "[$(date +%H:%M:%S)] 판정 보고서 $name 종료 코드 ${PIPESTATUS[0]}"
done
kill $GPU_PID 2>/dev/null
tr -d '\r' < "$GPU_RAW" > "$D/gpu_gate.csv"
echo "[$(date +%H:%M:%S)] 묶음 끝 종료 코드 $code"
exit $code
