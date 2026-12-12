#!/bin/bash
# 보기 순서를 섞어 다시 묻기 한 묶음(설계 docs/2026-12-12-commander-order-shuffle.md). 한 번에 프로세스 하나다.
# 출력이 이미 있으면 멈춘다(덮어쓰지 않는다). 끝나면 모델을 GPU에서 내리고 보고를 만든다.
# 사용(LLMTest에서): bash results/playstyle/20261212_shuffle/shuffle_run.sh <꼬리표> <ollama 모델> <두 순서 답 파일> <GPU 임시 파일> [CPU 스레드]
TAG=$1; MODEL=$2; PAIR=$3; GPU_RAW=$4; THREADS=$5
if [ -z "$TAG" ] || [ -z "$MODEL" ] || [ -z "$PAIR" ] || [ -z "$GPU_RAW" ]; then echo "사용: shuffle_run.sh <꼬리표> <모델> <두 순서 답> <GPU 임시 파일> [스레드]"; exit 2; fi
D=results/playstyle/20261212_shuffle
BOUND=results/playstyle/20261203_il/il_bound.py
OUT=$D/answers_$TAG.jsonl
if [ -e "$OUT" ]; then echo "이미 있습니다: $OUT"; exit 2; fi
EXTRA=""; if [ -n "$THREADS" ]; then EXTRA="--threads $THREADS"; fi
export PYTHONIOENCODING=utf-8
nvidia-smi --query-gpu=timestamp,temperature.gpu,power.draw,utilization.gpu,memory.used --format=csv -l 10 > "$GPU_RAW" &
GPU_PID=$!
echo "[$(date +%H:%M:%S)] 시작 $TAG $MODEL $EXTRA"
python $BOUND "$D/cpu_$TAG.tsv" python $D/shuffle_gate.py ask results/playstyle/20261211_cmdplan/order_boards_tune.jsonl "$OUT" "$MODEL" battle.order.v2.txt $EXTRA 2> "$D/$TAG.err" | tr -d '\r' > "$D/$TAG.txt"
CODE=${PIPESTATUS[0]}
curl -s http://localhost:11434/api/generate -d "{\"model\":\"$MODEL\",\"keep_alive\":0}" > /dev/null
kill $GPU_PID 2>/dev/null
tr -d '\r' < "$GPU_RAW" > "$D/gpu_$TAG.csv"
if [ "$CODE" = "0" ]; then
  python $D/shuffle_gate.py report "$OUT" "$PAIR" | tr -d '\r' > "$D/${TAG}_report.txt"
fi
echo "[$(date +%H:%M:%S)] 끝 종료 코드 $CODE"
exit $CODE
