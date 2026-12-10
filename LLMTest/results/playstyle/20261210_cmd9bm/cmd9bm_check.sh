#!/bin/bash
# 9B 지휘관 본 측정의 기록 확인. 값(승패)은 찍지 않는다.
#   1) 설정 여덟의 저장된 판을 다시 돌려 같은지(4B 때의 도구 rbd_recheck.py. 값 도구가 읽는 자료 values/ 도 여기서 생긴다)
#   2) LLM 지휘관의 판을 저장한 답만으로 다시 두어 수가 같은지(cmd9bm_replay.py)
# 사용(LLMTest에서): bash results/playstyle/20261210_cmd9bm/cmd9bm_check.sh <LLM 도장> <룰 쪽 도장>
set -u
LLM=$1
CPU=$2
D=results/playstyle/20261210_cmd9bm
export PYTHONIOENCODING=utf-8
echo "[$(date +%H:%M:%S)] 기록 확인 시작"
python results/playstyle/20261203_il/il_bound.py "$D/cpu_recheck.tsv" \
    python results/playstyle/20261207_rbd/rbd_recheck.py "$D/values" \
    tac=${CPU}_cmd9bm_tac reck=${CPU}_cmd9bm_reck caut=${CPU}_cmd9bm_caut rand=${CPU}_cmd9bm_rand \
    rule=${CPU}_cmd9bm_rule table=${CPU}_cmd9bm_table game=${CPU}_cmd9bm_game llm=${LLM}_cmd9bm_llm \
    2> "$D/recheck.err" | tr -d '\r' > "$D/recheck.txt"
echo "[$(date +%H:%M:%S)] 다시 돌리기 끝: 종료 코드 ${PIPESTATUS[0]}"
LLM_RUNNER_CONFIG=config/llm_runner.9b.json python results/playstyle/20261203_il/il_bound.py "$D/cpu_replay.tsv" \
    python "$D/cmd9bm_replay.py" ${LLM}_cmd9bm_llm --jobs 4 \
    2> "$D/replay.err" | tr -d '\r' > "$D/replay.txt"
echo "[$(date +%H:%M:%S)] 저장한 답으로 다시 두기 끝: 종료 코드 ${PIPESTATUS[0]}"
