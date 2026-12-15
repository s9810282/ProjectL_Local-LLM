#!/bin/bash
# PB-c의 둘째 묶음: 싼 체의 판정 → 같은 각본 빼기 → 본 체(씨앗 152 ~ 158) → 지표 → F1 ~ F3 → G2 · G3. 규칙은 모두 설계 §10.7에 미리 적은 것이다.
# 사용(LLMTest에서): bash results/playstyle/20261215_pbc/run_second.sh
B=results/playstyle/20261215_pbb; D=results/playstyle/20261215_pbc; BACK=../20261215_pbc; IL=results/playstyle/20261203_il/il_bound.py
until [ -s $D/launch_base.json ]; do sleep 5; done
S=$(tr -d '\r\n' < $D/stamp.txt)
names() { ls $D/$1 | grep json | sed 's/.json//' | tr '\n' ' '; }
L=$(names llm); R=$(names rand)
[ -s $D/cheap_l.json ] || python $B/sieve.py cheap $S $L --out $BACK/cheap_l.json > $D/cheap_l.txt 2>&1 || exit 1
[ -s $D/cheap_r.json ] || python $B/sieve.py cheap $S $R --out $BACK/cheap_r.json > $D/cheap_r.txt 2>&1 || exit 1
python $D/verdict.py same $S $L --out $D/same_l.json > $D/same_l.txt 2>&1 || exit 1
python $D/verdict.py same $S $R --out $D/same_r.json > $D/same_r.txt 2>&1 || exit 1
LM=$(python $D/verdict.py next $D/cheap_l.json $D/same_l.json | tr -d '\r'); RM=$(python $D/verdict.py next $D/cheap_r.json $D/same_r.json | tr -d '\r')
echo "본 체로: L $LM | R $RM"
python $B/launch.py main $S --books $D/llm --books $D/rand --first-seed 151 --logs $D --max 8 --start-below 65 --log main $LM $RM > $D/launch_main.txt 2>&1 || exit 1
python $IL $D/cpu_values_base.tsv python $B/sieve.py values $S --data $D/values tac game > $D/values_base.txt 2>&1 || exit 1
python $IL $D/cpu_values_l.tsv python $B/sieve.py values $S --data $D/values $LM > $D/values_l.txt 2>&1 & A=$!
python $IL $D/cpu_values_r.tsv python $B/sieve.py values $S --data $D/values $RM > $D/values_r.txt 2>&1 & C=$!
wait $A || exit 1; wait $C || exit 1
python $B/sieve.py main $S --data $D/values --cheap $BACK/cheap_l.json --out $BACK/main_l.json $LM > $D/main_l.txt 2>&1 || exit 1
python $B/sieve.py main $S --data $D/values --cheap $BACK/cheap_r.json --out $BACK/main_r.json $RM > $D/main_r.txt 2>&1 || exit 1
python $D/verdict.py judge --l $D/cheap_l.json $D/same_l.json $D/main_l.json --r $D/cheap_r.json $D/same_r.json $D/main_r.json --asked 40 > $D/judge.txt 2>&1 || exit 1
cat $D/judge.txt
