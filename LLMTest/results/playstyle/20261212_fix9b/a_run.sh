#!/bin/bash
# A: 명령을 하나씩 따로 물어 점수 받기 — 정의 정순과 역순을 차례로 묻고 보고를 만든다(설계 docs/2026-12-12-commander-separate-scoring.md §3 · §4 · §8).
# 출력이 이미 있는 묶음은 건너뛴다(덮어쓰지 않는다). 끝나면 모델을 GPU에서 내린다. 한 번에 프로세스 하나다.
# 사용(LLMTest에서): bash results/playstyle/20261212_fix9b/a_run.sh <GPU 임시 파일>
GPU_RAW=$1
if [ -z "$GPU_RAW" ]; then echo "사용: a_run.sh <GPU 임시 파일>"; exit 2; fi
D=results/playstyle/20261212_fix9b
BOUND=results/playstyle/20261203_il/il_bound.py
BOARDS=results/playstyle/20261211_cmdplan/order_boards_tune.jsonl
MODEL=hf.co/unsloth/Qwen3.5-9B-GGUF:Q4_K_M
export PYTHONIOENCODING=utf-8
nvidia-smi --query-gpu=timestamp,temperature.gpu,power.draw,utilization.gpu,memory.used --format=csv -l 10 > "$GPU_RAW" &
GPU_PID=$!
finish() { curl -s http://localhost:11434/api/generate -d "{\"model\":\"$MODEL\",\"keep_alive\":0}" > /dev/null; kill $GPU_PID 2>/dev/null; tr -d '\r' < "$GPU_RAW" > "$D/gpu_a.csv"; echo "[$(date +%H:%M:%S)] 끝 종료 코드 $1"; exit $1; }
for pair in "a_fwd battle.order.score.v1.txt" "a_rev battle.order.score.v1.rev.txt"; do
  set -- $pair; NAME=$1; PROMPT=$2; OUT=$D/answers_$NAME.jsonl
  if [ -f "$OUT" ]; then echo "건너뜀 $NAME"; continue; fi
  echo "[$(date +%H:%M:%S)] 시작 $NAME $PROMPT"
  python $BOUND "$D/cpu_$NAME.tsv" python $D/score_gate.py ask "$BOARDS" "$OUT" "$MODEL" "$PROMPT" 2> "$D/$NAME.err" | tr -d '\r' > "$D/$NAME.txt"
  CODE=${PIPESTATUS[0]}; if [ "$CODE" != "0" ]; then echo "멈춤: $NAME 종료 코드 $CODE"; finish 1; fi
done
python $D/score_gate.py report "$D/answers_a_fwd.jsonl" "$D/answers_a_rev.jsonl" | tr -d '\r' > "$D/a_report.txt"
finish 0
