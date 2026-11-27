using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>
    /// 한 결과에서 가시 폭탄 부착물을 미리 붙일 피격 사건들입니다(2026-11-18 사용자 "부착물이 생기는 타이밍을 피격 시로").
    /// Core는 부착 사건(<see cref="CombatThornBombAttachedEvent"/>)을 연쇄가 다 끝난 뒤에 내고, 그 사건은 주체가 없어 순차 재생에서
    /// 앞 사건(피격 반응·사망·넉백·연쇄 폭발)이 모두 끝날 때까지 기다립니다. 그래서 그 폭탄을 붙인 공격이 대상을 맞히는 사건이 시작될 때 먼저 붙입니다.
    /// 부착 사건은 지금처럼 재생되고, 이미 붙은 폭탄이면 부착물 표시가 아무것도 하지 않습니다. 사건 Presenter가 결과 시작에 채우고 취소·결과 끝에 비웁니다.
    /// </summary>
    /// <remarks>
    /// 맞히는 사건 = 부착 사건과 같은 행동 구간(<see cref="CombatEventTypeTable.IsActionStart"/>로 나뉨)에서 그보다 앞에 있고,
    /// 주체가 폭탄 대상이며, 피해 근원 중 가해자가 폭탄 출처(<see cref="ThornBombSnapshot.SourceId"/>)인 첫 사건입니다.
    /// 기본 공격이 먼저 맞고 연쇄 폭발은 그 뒤라 첫 사건이 부착을 낳은 맞음입니다. 맞는 사건을 못 찾으면 부착 사건 때 붙입니다(지금과 같음).
    /// 결과의 사건 참조(위치 보정 전 원본)로 묻습니다.
    /// </remarks>
    internal sealed class CombatThornBombAttachMoments
    {
        private readonly Dictionary<CombatEvent, List<ThornBombSnapshot>> _byHit = new();

        /// <summary>결과 하나의 목록을 새로 채웁니다.</summary>
        internal void Begin(CombatResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            _byHit.Clear();
            IReadOnlyList<CombatEvent> events = result.Events;
            int segmentStart = 0;
            for (int i = 0; i < events.Count; i++)
            {
                CombatEvent item = events[i];
                if (CombatEventTypeTable.IsActionStart(item))
                {
                    segmentStart = i;
                    continue;
                }
                if (item is not CombatThornBombAttachedEvent attached) continue;
                CombatEvent hit = FindHit(events, segmentStart, i, attached.Bomb);
                if (hit == null) continue;
                if (!_byHit.TryGetValue(hit, out List<ThornBombSnapshot> bombs))
                    _byHit.Add(hit, bombs = new List<ThornBombSnapshot>(1));
                bombs.Add(attached.Bomb);
            }
        }

        /// <summary>그 사건(결과의 원본)이 시작될 때 붙일 폭탄들을 꺼냅니다. 꺼낸 목록은 이 결과에서 다시 나오지 않습니다.</summary>
        internal bool TryTake(CombatEvent e, out IReadOnlyList<ThornBombSnapshot> bombs)
        {
            if (e != null && _byHit.Remove(e, out List<ThornBombSnapshot> found))
            {
                bombs = found;
                return true;
            }
            bombs = null;
            return false;
        }

        /// <summary>목록을 비웁니다(재생 취소·결과 끝).</summary>
        internal void Clear() => _byHit.Clear();

        private static CombatEvent FindHit(IReadOnlyList<CombatEvent> events, int from, int before, ThornBombSnapshot bomb)
        {
            for (int j = from; j < before; j++)
            {
                CombatEvent candidate = events[j];
                if (!CombatEventTypeTable.TryGetSubject(candidate, out var subject) || subject != bomb.TargetId) continue;
                if (!CombatEventTypeTable.TryGetOrigins(candidate, out IReadOnlyList<CombatDamageOrigin> origins)) continue;
                for (int k = 0; k < origins.Count; k++)
                {
                    if (origins[k]?.CreditedCharacterId is { } credited && credited == bomb.SourceId)
                        return candidate;
                }
            }
            return null;
        }
    }
}
