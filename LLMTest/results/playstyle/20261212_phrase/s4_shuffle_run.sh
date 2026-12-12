#!/bin/bash
# S4를 순서 섞기로 확인(설계 docs/2026-12-12-commander-prompt-phrasing-design.md §5의 3). 한 번에 프로세스 하나다.
# 출력이 이미 있으면 멈춘다(덮어쓰지 않는다). 끝나면 모델을 GPU에서 내리고 보고를 만든다.
# 사용(LLMTest에서): bash results/playstyle/20261212_phrase/s4_shuffle_run.sh <GPU 임시 파일>
GPU_RAW=$1
if [ -z "$GPU_RAW" ]; then echo "사용: s4_shuffle_run.sh <GPU 임시 파일>"; exit 2; fi
D=results/playstyle/20261212_phrase
BOUND=results/playstyle/20261203_il/il_bound.py
OUT=$D/answers_s4_shuffle.jsonl
if [ -e "$OUT" ]; then echo "이미 있습니다: $OUT"; exit 2; fi
export PYTHONIOENCODING=utf-8
nvidia-smi --query-gpu=timestamp,temperature.gpu,power.draw,utilization.gpu,memory.used --format=csv -l 10 > "$GPU_RAW" &
GPU_PID=$!
echo "[$(date +%H:%M:%S)] 시작 s4_shuffle"
python $BOUND "$D/cpu_s4_shuffle.tsv" python $D/s4_shuffle.py results/playstyle/20261211_cmdplan/order_boards_tune.jsonl "$OUT" 2> "$D/s4_shuffle.err" | tr -d '\r' > "$D/s4_shuffle.txt"
CODE=${PIPESTATUS[0]}
curl -s http://localhost:11434/api/generate -d '{"model":"hf.co/unsloth/Qwen3.5-9B-GGUF:Q4_K_M","keep_alive":0}' > /dev/null
kill $GPU_PID 2>/dev/null
tr -d '\r' < "$GPU_RAW" > "$D/gpu_s4_shuffle.csv"
if [ "$CODE" = "0" ]; then
  python results/playstyle/20261212_shuffle/shuffle_gate.py report "$OUT" "$D/answers_s4.jsonl" | tr -d '\r' > "$D/s4_shuffle_report.txt"
fi
echo "[$(date +%H:%M:%S)] 끝 종료 코드 $CODE"
exit $CODE
