#!/bin/sh
# LB-0 고정 상황 기준선 다시 재기(계획 docs/2026-12-04-llm-unit-choice-plan.md §2 LB-0). 저장소 루트에서 돌린다.
# 실행 13개를 차례로 돌리고, 실행마다 콘솔 출력을 <이름>.log에 둔다. 결과 폴더는 도구가 results/llm_compare/<UTC>에 만든다.
OUT=LLMTest/results/llm_baseline/20261204_lb0
run() {
  name=$1; shift
  python LLMTest/tools/run_llm_compare.py "$@" > "$OUT/$name.log" 2>&1
  echo "$name exit $? $(date +%H:%M:%S)"
}
run R_basic_file --prompt basic --order file
run R_basic_reverse --prompt basic --order reverse
run R_guide_file --prompt guide --order file
run R_guide_reverse --prompt guide --order reverse
run V_basic_file --fixtures LLMTest/validation_fixtures --prompt basic --order file
run V_basic_reverse --fixtures LLMTest/validation_fixtures --prompt basic --order reverse
run V_guide_file --fixtures LLMTest/validation_fixtures --prompt guide --order file
run V_guide_reverse --fixtures LLMTest/validation_fixtures --prompt guide --order reverse
run F_basic_file --fixtures LLMTest/rule_fixtures_v2 --prompt basic --order file
run F_basic_reverse --fixtures LLMTest/rule_fixtures_v2 --prompt basic --order reverse
run F_guide_file --fixtures LLMTest/rule_fixtures_v2 --prompt guide --order file
run F_guide_reverse --fixtures LLMTest/rule_fixtures_v2 --prompt guide --order reverse
run R_basic_file_repeat --prompt basic --order file
