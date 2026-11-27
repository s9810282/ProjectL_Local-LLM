using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>결과 안에서 각 접촉을 같은 사슬의 다음 정산과 짝짓습니다. 정산마다 한 회차가 닫힙니다.</summary>
    internal sealed class CombatLavaChainPaths
    {
        private readonly Dictionary<CombatLavaChainContactEvent, CombatLavaChainEvent> _byContact = new();

        internal void Begin(CombatResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            Clear();
            Dictionary<StageGimmickId, List<CombatLavaChainContactEvent>> pending = null;
            // 결과마다 부르므로 인터페이스 열거자 할당을 피해 색인으로 돕니다.
            IReadOnlyList<CombatEvent> events = result.Events;
            for (int i = 0; i < events.Count; i++)
            {
                CombatEvent item = events[i];
                if (item is CombatLavaChainContactEvent contact)
                {
                    pending ??= new Dictionary<StageGimmickId, List<CombatLavaChainContactEvent>>();
                    if (!pending.TryGetValue(contact.GimmickId, out var contacts))
                        pending.Add(contact.GimmickId, contacts = new List<CombatLavaChainContactEvent>());
                    contacts.Add(contact);
                }
                else if (item is CombatLavaChainEvent { Step: LavaChainGimmickStep.Retracted } chain &&
                    pending != null && pending.TryGetValue(chain.Final.Id, out var batch))
                {
                    for (int j = 0; j < batch.Count; j++)
                        _byContact.Add(batch[j], chain);
                    pending.Remove(chain.Final.Id);
                }
            }
            if (pending != null && pending.Count > 0)
                throw new InvalidOperationException("[CombatLavaChainPaths] 같은 결과에 정산이 없는 용암 사슬 접촉입니다.");
        }

        internal CombatLavaChainEvent For(CombatLavaChainContactEvent contact) => _byContact[contact];

        internal void Clear() => _byContact.Clear();
    }
}
