#!/bin/bash
# 9B의 한계인가 — K0 · K1 · K2를 차례로 묻는다(설계 docs/2026-12-12-commander-model-size-check.md §2 · §10). 한 번에 프로세스 하나다.
#   K0: 9B, 지시문 v2 / K1: 4B, 지시문 v2 / K2: 9B, 지시문 v2.read와 read 칸
# 출력이 이미 있는 실험은 건너뛴다(덮어쓰지 않는다). 모델을 바꿀 때마다 앞 모델을 GPU에서 내린다.
# 사용(LLMTest에서): bash results/playstyle/20261212_sizecheck/size_run.sh <GPU 기록을 임시로 받을 파일>
GPU_RAW=$1
if [ -z "$GPU_RAW" ]; then echo "사용: size_run.sh <GPU 임시 파일>"; exit 2; fi
D=results/playstyle/20261212_sizecheck
C=results/playstyle/20261211_cmdplan
BOUND=results/playstyle/20261203_il/il_bound.py
BOARDS=$C/order_boards_tune.jsonl
M9=hf.co/unsloth/Qwen3.5-9B-GGUF:Q4_K_M
M4=hf.co/unsloth/Qwen3.5-4B-GGUF:Q4_K_M
export PYTHONIOENCODING=utf-8
nvidia-smi --query-gpu=timestamp,temperature.gpu,power.draw,utilization.gpu,memory.used --format=csv -l 10 > "$GPU_RAW" &
GPU_PID=$!
unload() { curl -s http://localhost:11434/api/generate -d "{\"model\":\"$1\",\"keep_alive\":0}" > /dev/null; }
finish() { kill $GPU_PID 2>/dev/null; tr -d '\r' < "$GPU_RAW" > "$D/gpu_size.csv"; echo "[$(date +%H:%M:%S)] 끝 종료 코드 $1"; exit $1; }
run() {  # 이름 모델 지시문 [--read]
  NAME=$1; MODEL=$2; PROMPT=$3; shift 3
  OUT=$D/answers_$NAME.jsonl
  if [ -f "$OUT" ]; then echo "건너뜀 $NAME"; return 0; fi
  echo "[$(date +%H:%M:%S)] 시작 $NAME $MODEL $PROMPT $*"
  python $BOUND "$D/cpu_$NAME.tsv" python $D/size_gate.py ask "$BOARDS" "$OUT" "$MODEL" "$PROMPT" "$@" 2> "$D/$NAME.err" | tr -d '\r' > "$D/$NAME.txt"
  CODE=${PIPESTATUS[0]}
  unload "$MODEL"
  if [ "$CODE" != "0" ]; then echo "멈춤: $NAME 종료 코드 $CODE"; finish 1; fi
  python $C/order_gate.py report "$OUT" | tr -d '\r' > "$D/${NAME}_report.txt"
  python $C/order_side.py "$OUT" | tr -d '\r' > "$D/${NAME}_side.txt"
  echo "[$(date +%H:%M:%S)] 끝 $NAME"
}
run k0_9b $M9 battle.order.v2.txt
run k1_4b $M4 battle.order.v2.txt
run k2_9b_read $M9 battle.order.v2.read.txt --read
finish 0
