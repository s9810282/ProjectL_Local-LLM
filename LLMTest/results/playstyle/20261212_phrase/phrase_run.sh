#!/bin/bash
# 문장 연구 — 두 순서 관문 넷(S1 신중, S2 과감, S3 보기 줄이기, S4 득실 먼저)을 차례로 묻고 보고를 만든다(설계 docs/2026-12-12-commander-prompt-phrasing-design.md §5).
# 출력이 이미 있는 판은 건너뛴다(덮어쓰지 않는다). 끝나면 모델을 GPU에서 내린다. 한 번에 프로세스 하나다.
# 사용(LLMTest에서): bash results/playstyle/20261212_phrase/phrase_run.sh <GPU 임시 파일>
GPU_RAW=$1
if [ -z "$GPU_RAW" ]; then echo "사용: phrase_run.sh <GPU 임시 파일>"; exit 2; fi
D=results/playstyle/20261212_phrase
BOUND=results/playstyle/20261203_il/il_bound.py
BOARDS=results/playstyle/20261211_cmdplan/order_boards_tune.jsonl
MODEL=hf.co/unsloth/Qwen3.5-9B-GGUF:Q4_K_M
export PYTHONIOENCODING=utf-8
nvidia-smi --query-gpu=timestamp,temperature.gpu,power.draw,utilization.gpu,memory.used --format=csv -l 10 > "$GPU_RAW" &
GPU_PID=$!
finish() { curl -s http://localhost:11434/api/generate -d "{\"model\":\"$MODEL\",\"keep_alive\":0}" > /dev/null; kill $GPU_PID 2>/dev/null; tr -d '\r' < "$GPU_RAW" > "$D/gpu_phrase.csv"; echo "[$(date +%H:%M:%S)] 끝 종료 코드 $1"; exit $1; }
run() {  # 이름 지시문 [도구 깃발…]
  NAME=$1; PROMPT=$2; shift 2; OUT=$D/answers_$NAME.jsonl
  if [ -f "$OUT" ]; then echo "건너뜀 $NAME"; return 0; fi
  echo "[$(date +%H:%M:%S)] 시작 $NAME $PROMPT $*"
  python $BOUND "$D/cpu_$NAME.tsv" python $D/phrase_gate.py ask "$BOARDS" "$OUT" "$MODEL" "$PROMPT" "$@" 2> "$D/$NAME.err" | tr -d '\r' > "$D/$NAME.txt"
  CODE=${PIPESTATUS[0]}; if [ "$CODE" != "0" ]; then echo "멈춤: $NAME 종료 코드 $CODE"; finish 1; fi
}
run s1 battle.order.v2.s1.txt
run s2 battle.order.v2.s2.txt
run s3 battle.order.v2.txt --single-n
run s4 battle.order.v2.s4.txt --fields danger,opening --aim-key outline
python $D/phrase_gate.py report results/playstyle/20261212_sizecheck/answers_k0_9b.jsonl \
  "S1 신중=$D/answers_s1.jsonl" "S2 과감=$D/answers_s2.jsonl" "S3 보기 줄이기=$D/answers_s3.jsonl" "S4 득실 먼저=$D/answers_s4.jsonl" \
  | tr -d '\r' > "$D/phrase_report.txt"
finish 0
