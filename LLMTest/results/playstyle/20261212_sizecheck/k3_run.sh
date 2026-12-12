#!/bin/bash
# 9B의 한계인가 — K3(27B, 지시문 v2)을 조정용 76개에 묻는다(설계 docs/2026-12-12-commander-model-size-check.md §2 · §12).
# 27B는 GPU 12GB에 다 올라가지 않아 일부가 CPU에서 돈다. ollama의 CPU 스레드를 6으로 묶는다(논리 코어 16개).
# 출력이 이미 있으면 멈춘다(덮어쓰지 않는다). 끝나면 모델을 GPU에서 내린다.
# 사용(LLMTest에서): bash results/playstyle/20261212_sizecheck/k3_run.sh <GPU 기록을 임시로 받을 파일>
GPU_RAW=$1
if [ -z "$GPU_RAW" ]; then echo "사용: k3_run.sh <GPU 임시 파일>"; exit 2; fi
D=results/playstyle/20261212_sizecheck
C=results/playstyle/20261211_cmdplan
BOUND=results/playstyle/20261203_il/il_bound.py
MODEL=hf.co/unsloth/Qwen3.5-27B-GGUF:Q4_K_M
NAME=k3_27b
OUT=$D/answers_$NAME.jsonl
if [ -e "$OUT" ]; then echo "이미 있습니다: $OUT"; exit 2; fi
export PYTHONIOENCODING=utf-8
nvidia-smi --query-gpu=timestamp,temperature.gpu,power.draw,utilization.gpu,memory.used --format=csv -l 10 > "$GPU_RAW" &
GPU_PID=$!
echo "[$(date +%H:%M:%S)] 시작 $NAME $MODEL"
python $BOUND "$D/cpu_$NAME.tsv" python $D/size_gate.py ask "$C/order_boards_tune.jsonl" "$OUT" "$MODEL" battle.order.v2.txt --threads 6 2> "$D/$NAME.err" | tr -d '\r' > "$D/$NAME.txt"
CODE=${PIPESTATUS[0]}
curl -s http://localhost:11434/api/generate -d "{\"model\":\"$MODEL\",\"keep_alive\":0}" > /dev/null
kill $GPU_PID 2>/dev/null
tr -d '\r' < "$GPU_RAW" > "$D/gpu_$NAME.csv"
if [ "$CODE" = "0" ]; then
  python $C/order_gate.py report "$OUT" | tr -d '\r' > "$D/${NAME}_report.txt"
  python $C/order_side.py "$OUT" | tr -d '\r' > "$D/${NAME}_side.txt"
fi
echo "[$(date +%H:%M:%S)] 끝 종료 코드 $CODE"
exit $CODE
