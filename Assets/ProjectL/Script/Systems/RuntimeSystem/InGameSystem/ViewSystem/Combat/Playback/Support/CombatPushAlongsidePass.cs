using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Movement;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>
    /// 밀림과 함께 가는 피격(넉백 피격 연출, 임시 — 2026-11-11 사용자 "피격과 동시에 밀림")의 통과 규칙입니다(피격 구조 정리 설계 HC3).
    /// 그 유닛의 밀림 걸음과, 피격과 밀림 사이에 끼는 그 유닛의 사실·특성 발동 사건을 막지 않습니다. 맞는 순간 함께 밀리기 시작합니다
    /// (같은 유닛 사건은 차례로 재생돼, 끼인 사건이 막히면 밀림 걸음도 그 뒤로 밀립니다 — 2026-11-11 진단 로그).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 기다리는 것: 그 유닛의 다른 캐릭터 사건(피격·사망·재배치 — 반응·유닛 실행을 열어 이 실행과 다툼), 행동 사건, 공격 출처를 여는 사건.
    /// 자세를 빌리지 않습니다(걸음 배치와 함께 못 씀). 필드가 없는 기본 규칙은 <see cref="Instance"/> 하나를 함께 씁니다(설계 P2).
    /// </para>
    /// <para>
    /// 그 유닛의 낭떠러지 추락(<see cref="CombatFallEvent"/>)에는 늘 끊깁니다(2026-11-27 사용자 "도착 즉시 추락"). 끊지 않으면 추락 사건(캐릭터 사건이 아니라 통과)은
    /// 도착하자마자 소리·큐를 내는데, 그 뒤 추락 사망(캐릭터 사건이라 기다림)은 이 실행(피격 클립)이 끝날 때까지 기다려 떨어지는 모습이 소리보다 늦었습니다.
    /// 추락은 그 유닛의 밀림 걸음 뒤에만 오고, 밀림 걸음은 이 피격 사건의 완료를 기다리므로, 밀림 지연(완료를 실행 안 항목이 알림)과 함께 써도
    /// 끊기는 때는 이미 완료를 알린 뒤입니다.
    /// </para>
    /// <para>
    /// 작렬로 날아가는 유닛의 피격만은 그 유닛이 얽힌 부딪힘의 피격·사망 사건에 끊깁니다(<see cref="CutByCollisions"/>, 2026-11-24 사용자 "벽 바로 앞에서 박으면 몇 초 뒤에 터짐").
    /// 부딪힘 피해는 이 실행을 기다리지 않고(통과), 시작하며 이 실행을 끊은 뒤 새 피격을 냅니다 — 연발 앞 탄의 접촉 피격(<see cref="CombatNextHitPass"/>)과 같은 꼴입니다.
    /// 그래서 날아간 유닛이 벽에 닿는 순간 부딪힘 피해가 나고, 가까운 벽이면 바로, 먼 벽이면 그만큼 날아간 뒤입니다. 다른 밀림(넉백·충격 볼트 등)은 지금처럼 기다립니다.
    /// 부딪힘 피해는 날아간 유닛의 걸음이 끝난 뒤에야 시작하므로(같은 유닛 사건 차례, 날아감 묶음 뒤의 부딪힘 묶음) 걸음 도중에 끊기지 않습니다.
    /// </para>
    /// </remarks>
    internal sealed class CombatPushAlongsidePass : ICombatRunSubjectPass
    {
        internal static readonly CombatPushAlongsidePass Instance = new(null);

        // 이 실행을 끊는 작렬 부딪힘의 피해 근원 열쇠들입니다. 기본 규칙(Instance)은 null이라 부딪힘에는 끊기지 않습니다(추락에는 늘 끊김).
        private readonly CombatEventSubjects.OriginKey[] _cutKeys;

        private CombatPushAlongsidePass(CombatEventSubjects.OriginKey[] cutKeys)
        {
            _cutKeys = cutKeys;
        }

        /// <summary>
        /// 작렬로 날아가는 유닛의 밀림과 함께 가는 피격 규칙입니다(클래스 설명). 그 유닛이 얽힌 부딪힘의 피해 근원 열쇠(<see cref="CombatKnockbackLeadIns.TryGetCrashCollisions"/>)를
        /// 받고, 그 열쇠의 피격·사망 사건에 끊깁니다. 끊길 수 있어 사건 완료를 실행이 알리는 시작(밀림 지연)에는 쓰지 않습니다(<see cref="Cuttable"/>).
        /// </summary>
        internal static CombatPushAlongsidePass CutByCollisions(IReadOnlyList<CombatEventSubjects.OriginKey> keys)
        {
            if (keys == null) throw new ArgumentNullException(nameof(keys));
            if (keys.Count == 0) throw new ArgumentException("[CombatPushAlongsidePass] 끊는 부딪힘 열쇠가 없습니다.", nameof(keys));
            var copy = new CombatEventSubjects.OriginKey[keys.Count];
            for (int i = 0; i < copy.Length; i++)
                copy[i] = keys[i];
            return new CombatPushAlongsidePass(copy);
        }

        public bool Passes(CombatEvent item)
        {
            if (item == null || CombatEventTypeTable.IsActionStart(item) || CombatEventTypeTable.OpensAttackSource(item))
                return false;
            if (IsCutBy(item))
                return true;
            return item is not CombatCharacterEvent character ||
                CombatCharacterHits.IsHealthRecovery(character) ||
                character.Kind == CombatEventKind.Moved && !CombatMovementKinds.IsSelfDriven(CombatMovementKinds.Of(character));
        }

        public bool IsCutBy(CombatEvent item)
        {
            // 그 유닛의 추락입니다(주체가 같은 실행에만 묻습니다 — 추락 사건의 주체 = 떨어지는 유닛).
            if (item is CombatFallEvent)
                return true;
            if (_cutKeys == null || item is not CombatCharacterEvent character || !CombatCharacterHits.RestartsHit(character) ||
                !CombatEventSubjects.TryGetOriginKey(character, out CombatEventSubjects.OriginKey key))
                return false;
            for (int i = 0; i < _cutKeys.Length; i++)
            {
                if (_cutKeys[i].Equals(key))
                    return true;
            }
            return false;
        }

        // 추락에는 늘 끊기므로 모든 규칙이 끊길 수 있습니다. 이 실행은 사건 완료 통지 없이 시작합니다(밀림 지연도 완료는 실행 안 항목이 알림).
        public bool Cuttable => true;

        public bool ForbidsPose => true;
    }
}
